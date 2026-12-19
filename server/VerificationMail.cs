using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

internal sealed class VerificationMail
{
    private enum Transport { Brevo, CloudflareWorker, CloudflareRest }

    private static readonly HttpClient Sender = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(8),
        MaxResponseContentBufferSize = 65536
    };

    private readonly HttpClient _http;
    private readonly ILogger<VerificationMail> _log;
    private readonly Uri? _url;
    private readonly string? _token, _from;
    private readonly Transport _transport;
    public bool Enabled => _url != null;
    public int DailyLimit { get; }

    public VerificationMail(IConfiguration config, ILogger<VerificationMail> log) : this(config, log, Sender) { }

    internal VerificationMail(IConfiguration config, ILogger<VerificationMail> log, HttpClient http)
    {
        _http = http;
        _log = log;
        if (int.TryParse(config["PRISMFRONT_MAIL_DAILY_LIMIT"], out int limit) && limit > 0)
            DailyLimit = limit;
        // Select exactly one provider. Never send a failed request via a second
        // provider or forward a Brevo API key to a configurable endpoint.
        var provider = config["PRISMFRONT_MAIL_PROVIDER"]?.Trim().ToLowerInvariant();
        var brevoKey = config["BREVO_API_KEY"];
        _from = config["PRISMFRONT_EMAIL_FROM"]?.Trim();
        if (string.IsNullOrEmpty(provider)) provider = brevoKey != null ? "brevo" : "cloudflare";
        if (provider == "brevo")
        {
            _transport = Transport.Brevo;
            _token = brevoKey;
            if (ValidToken(_token) && _from != null && ValidAddress(_from))
                _url = new("https://api.brevo.com/v3/smtp/email");
            return;
        }
        if (provider != "cloudflare") return;

        var url = config["PRISMFRONT_MAIL_URL"];
        if (!string.IsNullOrEmpty(url))
        {
            // A misconfigured relay must never fall back to direct REST delivery.
            _transport = Transport.CloudflareWorker;
            _token = config["PRISMFRONT_MAIL_SECRET"];
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
                && uri.IsWellFormedOriginalString() && uri.UserInfo == "" && uri.Fragment == ""
                && _token is { Length: 64 } && _token.All(char.IsAsciiHexDigit))
                _url = uri;
            return;
        }

        _transport = Transport.CloudflareRest;
        var account = config["PRISMFRONT_CF_ACCOUNT_ID"]?.Trim();
        _token = config["PRISMFRONT_CF_EMAIL_TOKEN"]?.Trim();
        if (!string.IsNullOrEmpty(account) && !string.IsNullOrEmpty(_from) && ValidToken(_token))
            _url = new($"https://api.cloudflare.com/client/v4/accounts/{Uri.EscapeDataString(account)}/email/sending/send");
    }

    private static bool ValidToken(string? token) =>
        !string.IsNullOrEmpty(token) && token.All(c => c is >= '!' and <= '~');

    // Accept a single ASCII mailbox. Keep dots and plus tags intact across providers.
    internal static bool ValidAddress(string email)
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

    private sealed record Delivery(string[]? Delivered, string[]? Queued);
    private sealed record CloudflareResponse(bool Success, Delivery? Result);
    private sealed record BrevoResponse(string? MessageId);
    private sealed record BrevoError(string? Message);

    private string Payload(string email, string code, bool sandbox)
    {
        if (_transport == Transport.CloudflareWorker) return JsonSerializer.Serialize(new { to = email, code });
        const string subject = "Prismfront 账号验证码";
        const string note = "仅用于注册、绑定邮箱或登录。请勿将验证码告诉他人。若非本人操作，请忽略此邮件。";
        string text = $"你的 Prismfront 验证码是 {code}，5 分钟内有效。\n\n{note}";
        if (_transport == Transport.CloudflareRest)
            return JsonSerializer.Serialize(new { from = _from, to = email, subject, text });

        var body = JsonSerializer.SerializeToNode(new
        {
            sender = new { name = "Prismfront", email = _from },
            to = new[] { new { email } },
            subject,
            textContent = text,
            htmlContent = $"""
                <div lang="zh-CN" style="font-family:sans-serif;color:#18243b">
                  <p>你的 Prismfront 账号验证码</p>
                  <p style="font-size:32px;font-weight:bold;letter-spacing:4px">{code}</p>
                  <p>验证码 5 分钟内有效。</p>
                  <p>{note}</p>
                </div>
                """
        })!.AsObject();
        if (sandbox) body["headers"] = new JsonObject { ["X-Sib-Sandbox"] = "drop" };
        return body.ToJsonString();
    }

    private async Task<bool> Accepted(HttpResponseMessage response, string email, CancellationToken token)
    {
        if (_transport == Transport.CloudflareWorker) return response.StatusCode == HttpStatusCode.NoContent;
        if (!response.IsSuccessStatusCode) return false;
        var bytes = await response.Content.ReadAsByteArrayAsync(token);
        if (_transport == Transport.Brevo)
        {
            if (response.StatusCode != HttpStatusCode.Created) return false;
            var receipt = JsonSerializer.Deserialize<BrevoResponse>(bytes, JsonSerializerOptions.Web);
            return !string.IsNullOrWhiteSpace(receipt?.MessageId);
        }

        // Cloudflare HTTP 200 can also mean suppressed or permanently bounced.
        var reply = JsonSerializer.Deserialize<CloudflareResponse>(bytes, JsonSerializerOptions.Web);
        return reply is { Success: true, Result: { } result }
            && (result.Delivered?.Contains(email, StringComparer.OrdinalIgnoreCase) == true
                || result.Queued?.Contains(email, StringComparer.OrdinalIgnoreCase) == true);
    }

    // Test the deployed server's egress and key without delivering mail or issuing a challenge.
    public async Task CheckBrevoAsync(CancellationToken token)
    {
        if (_transport != Transport.Brevo || !Enabled) return;
        if (await SendAsync("sandbox@example.com", "000000", token, sandbox: true))
            _log.LogInformation("Brevo sandbox accepted the request");
    }

    internal static IPAddress? BlockedAddress(string message)
    {
        const string marker = "unrecognised IP address ";
        int start = message.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0) return null;
        var address = message[(start + marker.Length)..].Split(' ', 2)[0].TrimEnd('.');
        return IPAddress.TryParse(address, out var ip) ? ip : null;
    }

    public Task<bool> SendAsync(string email, string code, CancellationToken token) =>
        SendAsync(email, code, token, sandbox: false);

    private async Task<bool> SendAsync(string email, string code, CancellationToken token, bool sandbox)
    {
        if (!Enabled || code.Length != 6 || !code.All(char.IsAsciiDigit)) return false;
        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        if (_transport == Transport.Brevo) request.Headers.Add("api-key", _token);
        else request.Headers.Authorization = new("Bearer", _token);
        // Cloudflare requires Content-Length, so send a buffered JSON body.
        request.Content = new StringContent(Payload(email, code, sandbox), Encoding.UTF8, "application/json");
        try
        {
            using var response = await _http.SendAsync(request, token);
            if (await Accepted(response, email, token)) return true;
            if (_transport == Transport.Brevo && response.StatusCode == HttpStatusCode.Unauthorized)
            {
                // Never log a response body, email address, code or key.
                var body = await response.Content.ReadAsByteArrayAsync(token);
                var error = JsonSerializer.Deserialize<BrevoError>(body, JsonSerializerOptions.Web);
                if (error?.Message is { } message && BlockedAddress(message) is { } ip)
                    _log.LogWarning("Brevo blocked outbound IP {Address}", ip);
            }
            _log.LogWarning("{Transport} did not accept the verification email (HTTP {Status})",
                _transport, (int)response.StatusCode);
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException or JsonException)
        {
            if (!token.IsCancellationRequested)
                _log.LogWarning("Verification email failed ({Error})", ex.GetType().Name);
        }
        return false;
    }
}
