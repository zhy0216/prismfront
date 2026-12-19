using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Prismfront;

// Shared across sockets on the single ranked server. A restart invalidates pending codes.
internal sealed class EmailCodes(CloudflareMail mail, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private readonly Lock _gate = new();
    private readonly List<Dispatch> _dispatches = [];

    private sealed class Dispatch(string email, string source, DateTimeOffset started)
    {
        public string Email { get; } = email;
        public string Source { get; } = source;
        public DateTimeOffset Started { get; } = started;
        public Verification? Active;
    }

    private sealed record Verification(string Challenge, byte[] Digest)
    {
        public int TriesLeft = 5;
    }

    // Accept a single ASCII mailbox. Keep dots and plus tags intact across providers.
    private static bool ValidAddress(string email)
    {
        int at = email.IndexOf('@');
        if (email.Length > 254 || at is < 1 or > 64) return false;
        string local = email[..at];
        if (local[0] == '.' || local[^1] == '.' || local.Contains("..")
            || !local.All(c => char.IsAsciiLetterOrDigit(c) || ".!#$%&'*+-/=?^_`{|}~".Contains(c))) return false;
        var labels = email[(at + 1)..].Split('.');
        return labels.Length >= 2 && labels[^1].Any(char.IsAsciiLetter)
            && labels.All(label => label.Length is >= 1 and <= 63 && label[0] != '-' && label[^1] != '-'
                && label.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'));
    }

    public async Task<(string? Challenge, string? Error)> IssueAsync(string email, string source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        email = email.Trim(' ');
        if (!ValidAddress(email)) return (null, "请填写有效的邮箱地址");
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
                if (d.Email == email) d.Active = null;
            string challenge = RandomNumberGenerator.GetHexString(32);
            dispatch.Active = new(challenge, Digest(challenge, code));
            return (challenge, null);
        }
    }

    private static byte[] Digest(string challenge, string code) =>
        SHA256.HashData(Encoding.ASCII.GetBytes(challenge + code));

    public string? Redeem(string challenge, string code)
    {
        if (challenge.Length != 32) return null;
        lock (_gate)
        {
            var dispatch = _dispatches.LastOrDefault(d => d.Active?.Challenge == challenge);
            if (dispatch?.Active is not { } active) return null;
            bool expired = clock.GetUtcNow() - dispatch.Started >= Lifetime;
            bool valid = !expired && code.Length == 6 && code.All(char.IsAsciiDigit)
                && CryptographicOperations.FixedTimeEquals(active.Digest, Digest(challenge, code));
            if (valid || expired || --active.TriesLeft == 0) dispatch.Active = null;
            return valid ? dispatch.Email : null;
        }
    }
}
