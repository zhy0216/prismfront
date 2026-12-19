using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Prismfront;

// Shared across sockets on the single ranked server. A restart invalidates pending codes.
internal sealed class EmailCodes(VerificationMail mail, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private readonly Lock _gate = new();
    private readonly List<Dispatch> _dispatches = [];
    private readonly Queue<DateTimeOffset> _dailyRequests = new();

    private sealed class Dispatch(string email, string source, DateTimeOffset started)
    {
        public string Email { get; } = email;
        public string Source { get; } = source;
        public DateTimeOffset Started { get; } = started;
        public Verification? Active;
        public byte[]? RegistrationHash;
    }

    private sealed record Verification(string Challenge, byte[] Digest)
    {
        public int TriesLeft = 5;
    }

    public async Task<(string? Challenge, string? Error)> IssueAsync(string email, string source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        email = email.Trim(' ');
        if (!VerificationMail.ValidAddress(email)) return (null, "请填写有效的邮箱地址");
        if (!mail.Enabled) return (null, "此服务器尚未启用邮箱登录");
        email = email.ToLowerInvariant();

        // Reserve before awaiting delivery. Failed and cancelled sends still count
        // toward the rolling limits, which also bound the size of this list.
        Dispatch dispatch;
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            _dispatches.RemoveAll(d => now - d.Started >= TimeSpan.FromHours(1));
            if (_dispatches.Count >= 300 || _dispatches.Count(d => d.Source == source) >= 20
                || _dispatches.Count(d => d.Email == email) >= 5)
                return (null, "验证码请求过多，请稍后再试");
            if (_dispatches.Any(d => d.Email == email && now - d.Started < TimeSpan.FromMinutes(1)))
                return (null, "请间隔 60 秒再获取验证码");
            // Avoid queuing expired OTPs with a daily-quota provider. Retain only timestamps.
            if (mail.DailyLimit > 0)
            {
                while (_dailyRequests.TryPeek(out var oldest) && now - oldest >= TimeSpan.FromDays(1))
                    _dailyRequests.Dequeue();
                if (_dailyRequests.Count >= mail.DailyLimit)
                    return (null, "今日验证码发送已达上限，请稍后再试");
                _dailyRequests.Enqueue(now);
            }
            dispatch = new(email, source, now);
            _dispatches.Add(dispatch);
        }

        string code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        bool sent = await mail.SendAsync(email, code, token);
        token.ThrowIfCancellationRequested();
        if (!sent) return (null, "验证码发送失败，请稍后再试");

        lock (_gate)
        {
            // A late delivery cannot overwrite a more recent dispatch.
            if (clock.GetUtcNow() - dispatch.Started >= Lifetime || _dispatches.LastOrDefault(d => d.Email == email) != dispatch)
                return (null, "验证码已失效，请重新获取");
            foreach (var d in _dispatches)
            {
                if (d.Email != email) continue;
                d.Active = null;
                d.RegistrationHash = null;
            }
            string challenge = RandomNumberGenerator.GetHexString(32);
            dispatch.Active = new(challenge, Digest(challenge + code));
            return (challenge, null);
        }
    }

    private static byte[] Digest(string value) => SHA256.HashData(Encoding.ASCII.GetBytes(value));

    public string? Redeem(string challenge, string code, string? registration = null)
    {
        if (challenge.Length != 32) return null;
        lock (_gate)
        {
            var dispatch = _dispatches.LastOrDefault(d => d.Active?.Challenge == challenge);
            if (dispatch?.Active is not { } active) return null;
            bool expired = clock.GetUtcNow() - dispatch.Started >= Lifetime;
            bool valid = !expired && code.Length == 6 && code.All(char.IsAsciiDigit)
                && CryptographicOperations.FixedTimeEquals(active.Digest, Digest(challenge + code));
            if (valid || expired || --active.TriesLeft == 0) dispatch.Active = null;
            if (valid && registration != null) dispatch.RegistrationHash = Digest(registration);
            return valid ? dispatch.Email : null;
        }
    }

    // Each name attempt consumes its ticket. Only a failed attempt returns the
    // replacement to the client, without extending the original code's lifetime.
    public string? RedeemRegistration(string ticket, string replacement)
    {
        if (!RankedProtocol.ValidKey(ticket)) return null;
        byte[] hash = Digest(ticket);
        lock (_gate)
        {
            var dispatch = _dispatches.LastOrDefault(d => d.RegistrationHash is { } saved &&
                CryptographicOperations.FixedTimeEquals(saved, hash));
            if (dispatch == null || clock.GetUtcNow() - dispatch.Started >= Lifetime) return null;
            dispatch.RegistrationHash = Digest(replacement);
            return dispatch.Email;
        }
    }
}
