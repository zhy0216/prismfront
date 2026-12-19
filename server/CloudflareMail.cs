using System.Net;
using System.Text;
using System.Text.Json;

namespace Prismfront;

internal sealed class CloudflareMail
{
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
    private readonly ILogger<CloudflareMail> _log;
    private readonly Uri? _url;
    private readonly string? _token, _from;
    private readonly bool _worker;
    public bool Enabled => _url != null;

    public CloudflareMail(IConfiguration config, ILogger<CloudflareMail> log) : this(config, log, Sender) { }

    internal CloudflareMail(IConfiguration config, ILogger<CloudflareMail> log, HttpClient http)
    {
        _http = http;
        _log = log;
        var url = config["PRISMFRONT_MAIL_URL"];
        if (!string.IsNullOrEmpty(url))
        {
            // A misconfigured relay must never fall back to direct REST delivery.
            _worker = true;
            _token = config["PRISMFRONT_MAIL_SECRET"];
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
                && uri.IsWellFormedOriginalString() && uri.UserInfo == "" && uri.Fragment == ""
                && _token is { Length: 64 } && _token.All(char.IsAsciiHexDigit))
                _url = uri;
            return;
        }

        var account = config["PRISMFRONT_CF_ACCOUNT_ID"]?.Trim();
        _token = config["PRISMFRONT_CF_EMAIL_TOKEN"]?.Trim();
        _from = config["PRISMFRONT_EMAIL_FROM"]?.Trim();
        if (!string.IsNullOrEmpty(account) && !string.IsNullOrEmpty(_from)
            && !string.IsNullOrEmpty(_token) && _token.All(c => c is >= '!' and <= '~'))
            _url = new($"https://api.cloudflare.com/client/v4/accounts/{Uri.EscapeDataString(account)}/email/sending/send");
    }

    private sealed record Delivery(string[]? Delivered, string[]? Queued);
    private sealed record Response(bool Success, Delivery? Result);

    public async Task<bool> SendAsync(string email, string code, CancellationToken token)
    {
        if (!Enabled || code.Length != 6 || !code.All(char.IsAsciiDigit)) return false;
        var body = _worker ? JsonSerializer.Serialize(new { to = email, code }) : JsonSerializer.Serialize(new
        {
            from = _from, to = email, subject = "Prismfront 账号验证码",
            text = $"你的 Prismfront 验证码是 {code}，5 分钟内有效。\n\n仅用于注册、绑定邮箱或登录。请勿将验证码告诉他人。若非本人操作，请忽略此邮件。"
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Headers.Authorization = new("Bearer", _token);
        // Cloudflare requires Content-Length, so send a buffered JSON body.
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        try
        {
            using var response = await _http.SendAsync(request, token);
            if (_worker)
            {
                if (response.StatusCode == HttpStatusCode.NoContent) return true;
            }
            else if (response.IsSuccessStatusCode)
            {
                // HTTP 200 can also mean suppressed or permanently bounced.
                var bytes = await response.Content.ReadAsByteArrayAsync(token);
                if (JsonSerializer.Deserialize<Response>(bytes, JsonSerializerOptions.Web) is { Success: true, Result: { } result }
                    && (result.Delivered?.Contains(email, StringComparer.OrdinalIgnoreCase) == true
                        || result.Queued?.Contains(email, StringComparer.OrdinalIgnoreCase) == true))
                    return true;
            }
            _log.LogWarning("Cloudflare did not accept the verification email (HTTP {Status})", (int)response.StatusCode);
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException or JsonException)
        {
            if (!token.IsCancellationRequested)
                _log.LogWarning("Verification email failed ({Error})", ex.GetType().Name);
        }
        return false;
    }
}
