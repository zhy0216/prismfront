using Microsoft.Extensions.Logging.Abstractions;
using Prismfront;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

var clock = new TestClock();
var brevo = new TestBrevo();
using var brevoHttp = new HttpClient(brevo);
var settings = new ConfigurationManager
{
    ["PRISMFRONT_MAIL_PROVIDER"] = "brevo",
    ["BREVO_API_KEY"] = TestBrevo.Key,
    ["PRISMFRONT_EMAIL_FROM"] = "test@example.org"
};
VerificationMail Brevo() => new(settings, NullLogger<VerificationMail>.Instance, brevoHttp);
if (args.Length == 0)
{
    await CheckBrevo();
    await CheckWorker();
    await CheckCodes();
    CheckAccounts();
    Console.WriteLine("ACCOUNT_TESTS_OK");
    return;
}

// Optional loopback fixture for Godot. Only this test executable can capture codes.
var options = new ConfigurationBuilder().AddCommandLine(args).Build();
if (!Uri.TryCreate(options["urls"], UriKind.Absolute, out var uri) || uri.Host != "127.0.0.1"
    || uri.Scheme != "http" || options["db"] is not { Length: > 0 } path || options["mailbox"] is not { Length: > 0 } file)
    throw new ArgumentException("Expected --urls=http://127.0.0.1:PORT --db=PATH --mailbox=PATH");
brevo.Deliver = code =>
{
    File.WriteAllText(file, code);
    clock.Advance(TimeSpan.FromMinutes(1)); // Allow the UI to test a second login without pausing.
};
var builder = WebApplication.CreateSlimBuilder();
builder.Configuration.Sources.Clear();
builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, uri.Port));
builder.Services.AddSingleton<TimeProvider>(clock);
builder.Services.AddSingleton(Brevo());
builder.Services.AddSingleton<EmailCodes>();
builder.Services.AddSingleton(_ => new Ladder(path, clock));
builder.Services.AddSingleton<RankedLobby>();
builder.Services.AddHostedService<MatchClock>();
var app = builder.Build();
app.Logger.LogWarning("Loopback test server with simulated email delivery");
app.UseWebSockets();
app.MapGet("/health", () => new { status = "ok", version = RankedProtocol.Version, bundle = GameMatch.BundleId });
app.Map(RankedProtocol.Path, RankedSocket.Handle);
await app.RunAsync();

static void Check(bool value, string label)
{
    if (!value) throw new InvalidOperationException(label);
}

async Task CheckBrevo()
{
    const string recipient = "player@example.org", code = "012345";
    Check(await Brevo().SendAsync(recipient, code, default) && brevo.Recipient == recipient && brevo.Code == code,
        "Brevo accepts a 201 with a message ID and preserves the leading zero");

    // Complete Cloudflare settings must not mask Brevo configuration or delivery errors.
    settings["PRISMFRONT_MAIL_URL"] = "https://example.org/internal/otp";
    settings["PRISMFRONT_MAIL_SECRET"] = RandomNumberGenerator.GetHexString(64);
    settings["PRISMFRONT_CF_ACCOUNT_ID"] = "test";
    settings["PRISMFRONT_CF_EMAIL_TOKEN"] = "offline";
    foreach (string? key in new[] { null, "", " ", "invalid\r\nheader" })
    {
        settings["BREVO_API_KEY"] = key;
        Check(!Brevo().Enabled, "Explicit Brevo requires a valid API key");
    }
    settings["BREVO_API_KEY"] = TestBrevo.Key;
    foreach (string? from in new[] { null, "", " ", "not-an-email", "a@example.org,b@example.org" })
    {
        settings["PRISMFRONT_EMAIL_FROM"] = from;
        Check(!Brevo().Enabled, "Brevo requires one sender address");
    }
    settings["PRISMFRONT_MAIL_PROVIDER"] = null;
    settings["PRISMFRONT_EMAIL_FROM"] = null;
    Check(!Brevo().Enabled, "Implicit Brevo also rejects an invalid sender without fallback");
    settings["PRISMFRONT_EMAIL_FROM"] = "test@example.org";
    settings["BREVO_API_KEY"] = "";
    Check(!Brevo().Enabled, "An empty Brevo key cannot silently switch providers");
    settings["BREVO_API_KEY"] = TestBrevo.Key;
    var automatic = Brevo();
    Check(await automatic.SendAsync(recipient, code, default) && brevo.Requests == 2,
        "With no provider selected, the Brevo key takes precedence");

    settings["PRISMFRONT_MAIL_DAILY_LIMIT"] = "1";
    var quotaClock = new TestClock();
    var limited = new EmailCodes(Brevo(), quotaClock);
    Check((await limited.IssueAsync(recipient, "one", default)).Challenge != null, "First daily request");
    quotaClock.Advance(TimeSpan.FromHours(23));
    Check((await limited.IssueAsync("other@example.org", "two", default)).Challenge == null && brevo.Requests == 3,
        "Global daily limit blocks attempts before reaching Brevo");
    quotaClock.Advance(TimeSpan.FromHours(1));
    Check((await limited.IssueAsync(recipient, "one", default)).Challenge != null, "Daily capacity returns after 24 hours");

    await automatic.CheckBrevoAsync(default);
    Check(brevo.SandboxRequests == 1 && brevo.Recipient == recipient, "Probe drops the test message");
    foreach (string ip in new[] { "192.0.2.5", "2001:db8::1" })
        Check(VerificationMail.BlockedAddress($"We have detected you are using an unrecognised IP address {ip}. If you")?.ToString() == ip,
            "Report only the blocked server IP");
    Check(VerificationMail.BlockedAddress("Invalid key") == null &&
        VerificationMail.BlockedAddress("unrecognised IP address someone@example.org") == null, "Ignore unrelated errors");

    foreach (var reply in new[]
    {
        (HttpStatusCode.OK, TestBrevo.Accepted),
        (HttpStatusCode.Unauthorized, """{"message":"unrecognised IP address 192.0.2.5."}"""),
        (HttpStatusCode.TooManyRequests, "{}"),
        (HttpStatusCode.Created, "{}"),
        (HttpStatusCode.Created, """{"messageId":null}"""),
        (HttpStatusCode.Created, """{"messageId":""}"""),
        (HttpStatusCode.Created, """{"messageId":" "}"""),
        (HttpStatusCode.Created, "malformed")
    })
    {
        brevo.Reply = reply;
        int before = brevo.Requests;
        Check(!await automatic.SendAsync(recipient, code, default) && brevo.Requests == before + 1,
            "Brevo must return 201 with a message ID, without retrying another provider");
    }
}

static async Task CheckWorker()
{
    const string url = "https://example.org/internal/otp";
    string secret = RandomNumberGenerator.GetHexString(64);
    var worker = new TestWorker(url, secret);
    using var client = new HttpClient(worker);
    var config = new ConfigurationManager();
    VerificationMail Relay(string endpoint, string? key)
    {
        config["PRISMFRONT_MAIL_URL"] = endpoint;
        config["PRISMFRONT_MAIL_SECRET"] = key;
        return new(config, NullLogger<VerificationMail>.Instance, client);
    }

    var relay = Relay(url, secret);
    await relay.CheckBrevoAsync(default);
    Check(worker.Requests == 0, "A Brevo check must not contact another transport");
    Check(relay.Enabled && await relay.SendAsync("player@example.org", "012345", default),
        "Worker-only delivery accepts a 204 response");
    Check(!await relay.SendAsync("player@example.org", "abc123", default) && worker.Requests == 1,
        "Only six-digit codes may be sent");

    // Even complete REST settings must not affect Worker dispatch or rescue an invalid relay.
    config["PRISMFRONT_CF_ACCOUNT_ID"] = "test";
    config["PRISMFRONT_CF_EMAIL_TOKEN"] = "offline";
    config["PRISMFRONT_EMAIL_FROM"] = "test@example.org";
    foreach (string invalid in new[] { " ", "/mail", "http://example.org/mail", "https://user@example.org/mail" })
        Check(!Relay(invalid, secret).Enabled, "Worker requires an absolute HTTPS endpoint");
    foreach (string? invalid in new[] { null, "", secret[..63], secret + "0", secret[..63] + "x" })
        Check(!Relay(url, invalid).Enabled, "Worker requires its own 64-digit hex secret");
    config["BREVO_API_KEY"] = TestBrevo.Key;
    config["PRISMFRONT_MAIL_PROVIDER"] = "unknown";
    Check(!Relay(url, secret).Enabled, "Unknown provider cannot silently select a transport");
    config["PRISMFRONT_MAIL_PROVIDER"] = "cloudflare";
    relay = Relay(url, secret);
    Check(await relay.SendAsync("player@example.org", "012345", default), "Explicit Cloudflare ignores the Brevo key");
    foreach (var status in new[] { HttpStatusCode.OK, HttpStatusCode.Redirect, HttpStatusCode.Unauthorized, HttpStatusCode.BadGateway })
    {
        worker.Status = status;
        int before = worker.Requests;
        Check(!await relay.SendAsync("player@example.org", "012345", default) && worker.Requests == before + 1,
            "Worker failure must not trigger REST delivery");
    }
}

async Task CheckCodes()
{
    var inbox = new TestMailbox();
    using var http = new HttpClient(inbox);
    var mail = new VerificationMail(new ConfigurationManager
    {
        ["PRISMFRONT_CF_ACCOUNT_ID"] = "test",
        ["PRISMFRONT_CF_EMAIL_TOKEN"] = "offline",
        ["PRISMFRONT_EMAIL_FROM"] = "test@example.org"
    }, NullLogger<VerificationMail>.Instance, http);
    var disabled = new EmailCodes(new VerificationMail(new ConfigurationManager(), NullLogger<VerificationMail>.Instance, http), clock);
    Check((await disabled.IssueAsync("a@example.org", "local", default)).Challenge == null && inbox.Code == "",
        "Missing delivery credentials disable email without contacting the provider");
    var codes = new EmailCodes(mail, clock);
    Task<(string? Challenge, string? Error)> Issue(string email = "me+game@example.com", string source = "local") =>
        codes.IssueAsync(email, source, default);

    foreach (string email in new[] { "a@b", "a@foo.co,b@bar.co", "A <a@foo.co>", "a@foo.co\r\nBcc:x@y.co" })
        Check((await Issue(email)).Error != null && inbox.Code == "", "Reject invalid recipients before sending");
    inbox.Suppressed = true;
    Check((await Issue("blocked@example.com")).Challenge == null, "HTTP 200 can still mean suppression");
    inbox.Suppressed = false;
    var first = (await Issue(" Me+Game@EXAMPLE.com ")).Challenge!;
    string firstCode = inbox.Code;
    Check(inbox.Recipient == "me+game@example.com" && first.Length == 32, "Normalize a single address");
    clock.Advance(TimeSpan.FromSeconds(59));
    Check((await Issue()).Error != null, "Resend cooldown");
    clock.Advance(TimeSpan.FromSeconds(1));
    var second = (await Issue()).Challenge!;
    Check(codes.Redeem(first, firstCode) == null, "Resend invalidates previous challenge");
    int successes = 0;
    Parallel.For(0, 16, _ =>
    {
        if (codes.Redeem(second, inbox.Code) == inbox.Recipient) Interlocked.Increment(ref successes);
    });
    Check(successes == 1, "Atomically consume the code once");
    clock.Advance(TimeSpan.FromMinutes(1));
    var locked = (await Issue()).Challenge!;
    string wrong = inbox.Code == "000000" ? "000001" : "000000";
    for (int i = 0; i < 5; i++) Check(codes.Redeem(locked, wrong) == null, "Reject incorrect codes");
    Check(codes.Redeem(locked, inbox.Code) == null, "Exhausted challenge");
    clock.Advance(TimeSpan.FromMinutes(1));
    var expired = (await Issue()).Challenge!;
    clock.Advance(TimeSpan.FromMinutes(5));
    Check(codes.Redeem(expired, inbox.Code) == null, "Five-minute expiry");
    Check((await Issue()).Challenge != null, "Fifth send");
    clock.Advance(TimeSpan.FromMinutes(1));
    Check((await Issue(source: "elsewhere")).Error != null, "Hourly quota across sources");
    clock.Advance(TimeSpan.FromHours(1));
    Check((await Issue()).Challenge != null, "Quota resets");
    for (int i = 1; i < 20; i++) Check((await Issue($"p{i}@example.com")).Challenge != null, "Different addresses");
    Check((await Issue("limit@example.com")).Error != null, "Source quota across addresses");
    Check((await Issue("limit@example.com", "elsewhere")).Challenge != null, "Independent source");
    for (int i = 21; i < 300; i++)
        Check((await Issue($"p{i}@example.com", $"peer{i}")).Challenge != null, "Within global quota");
    Check((await Issue("last@example.com", "new-peer")).Error != null, "Global quota across sources");
}

void CheckAccounts()
{
    string db = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    byte[] guest = RandomNumberGenerator.GetBytes(32), other = RandomNumberGenerator.GetBytes(32);
    try
    {
        byte[] key;
        using (var ladder = new Ladder(db, clock))
        {
            Check(ladder.Login("Sun", guest) == "Sun" && ladder.Login("Moon", other) == "Moon", "Guests");
            ladder.Settle(new("Sun"), new("Moon"), 0);
            Check(ladder.LoginByEmail("me@example.com", "Sun", other) == null, "Cannot claim a guest by name");
            var account = ladder.LoginByEmail("me@example.com", "sun", guest)!.Value;
            Check(account.Created && account.Name == "Sun" && ladder.Login("Sun", guest) == null, "Retire guest key");
            key = account.Key;
        }
        using var reopened = new Ladder(db, clock);
        Check(reopened.Login("SUN", key) == "Sun" && reopened.Read("Sun").Me is { Rating: 1016, Wins: 1 },
            "Session and record survive restart");
        Check(reopened.LoginByEmail("another@example.com", "Sun", key) == null, "Prevent rebinding");
        var login = reopened.LoginByEmail("ME@example.com", "Moon", other)!.Value;
        Check(!login.Created && login.Name == "Sun" && reopened.Login("Moon", other) == "Moon"
            && reopened.Read("Moon").Me.Losses == 1, "Existing email leaves the current guest untouched");
        reopened.Logout("Sun", SHA256.HashData(key));
        Check(reopened.Login("Sun", key) == null && reopened.Login("Sun", login.Key) == "Sun", "Per-device logout");
        clock.Advance(TimeSpan.FromDays(89));
        Check(reopened.Login("Sun", login.Key) == "Sun", "Renew the session");
        clock.Advance(TimeSpan.FromDays(89));
        Check(reopened.Login("Sun", login.Key) == "Sun", "Sliding expiry");
        clock.Advance(TimeSpan.FromDays(90));
        Check(reopened.Login("Sun", login.Key) == null && reopened.Login("Sun", guest) == null, "Idle expiry");
        Check(reopened.LoginByEmail("me@example.com", "", []) is { Created: false, Name: "Sun" }, "Email recovery");
        var fresh = reopened.LoginByEmail("new@example.com", "Fresh", guest)!.Value;
        Check(fresh.Created && reopened.Login("Fresh", fresh.Key) == "Fresh" && reopened.Login("Fresh", guest) == null,
            "Registration without a previous guest login");
        Check(reopened.LoginByEmail("new@example.com", "Star", other) is { Created: false, Name: "Fresh" },
            "The same email cannot be used to register a second nickname");
    }
    finally { File.Delete(db); }
}

internal sealed class TestClock : TimeProvider
{
    private long _ticks;
    public void Advance(TimeSpan delta) => Interlocked.Add(ref _ticks, delta.Ticks);
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(Interlocked.Read(ref _ticks));
}

internal sealed class TestBrevo : HttpMessageHandler
{
    public const string Key = "xkeysib-test-only";
    public const string Accepted = """{"messageId":"<test@example.org>"}""";
    public (HttpStatusCode Status, string Body) Reply = (HttpStatusCode.Created, Accepted);
    public int Requests, SandboxRequests;
    public string Recipient = "", Code = "";
    public Action<string>? Deliver;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Requests++;
        var content = request.Content!;
        var data = await content.ReadFromJsonAsync<JsonElement>(token);
        var sender = data.GetProperty("sender");
        var to = data.GetProperty("to");
        string text = data.GetProperty("textContent").GetString()!, html = data.GetProperty("htmlContent").GetString()!;
        Code = Regex.Match(text, @"(?<![0-9])[0-9]{6}(?![0-9])").Value;
        if (request.Method != HttpMethod.Post || request.RequestUri?.AbsoluteUri != "https://api.brevo.com/v3/smtp/email"
            || request.Headers.Contains("Authorization") || !request.Headers.TryGetValues("api-key", out var keys)
            || !keys.SequenceEqual([Key]) || content.Headers.ContentType?.MediaType != "application/json"
            || sender.GetProperty("email").GetString() != "test@example.org" || sender.GetProperty("name").GetString() != "Prismfront"
            || to.GetArrayLength() != 1 || Code.Length != 6 || !html.Contains(Code)
            || new[] { text, html, data.GetProperty("subject").GetString()! }.Any(s => !Regex.IsMatch(s, @"[\u4e00-\u9fff]")))
            throw new InvalidOperationException("Invalid Brevo request");
        var recipient = to[0].GetProperty("email").GetString()!;
        if (data.TryGetProperty("headers", out var headers))
        {
            if (recipient != "sandbox@example.com" || headers.GetProperty("X-Sib-Sandbox").GetString() != "drop")
                throw new InvalidOperationException("Invalid sandbox request");
            SandboxRequests++;
        }
        else
        {
            Recipient = recipient;
            Deliver?.Invoke(Code);
        }
        return new(Reply.Status) { Content = new StringContent(Reply.Body, Encoding.UTF8, "application/json") };
    }
}

internal sealed class TestWorker(string url, string secret) : HttpMessageHandler
{
    public int Requests;
    public HttpStatusCode Status = HttpStatusCode.NoContent;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Requests++;
        var content = request.Content!;
        var data = await content.ReadFromJsonAsync<JsonElement>(token);
        if (request.Method != HttpMethod.Post || request.RequestUri?.AbsoluteUri != url
            || request.Headers.Authorization?.ToString() != "Bearer " + secret || request.Headers.Contains("api-key")
            || content.Headers.ContentType?.MediaType != "application/json"
            || content.Headers.ContentLength is not (>= 1 and <= 2048)
            || data.EnumerateObject().Count() != 2 || data.GetProperty("to").GetString() != "player@example.org"
            || data.GetProperty("code").GetString() != "012345")
            throw new InvalidOperationException("Invalid Worker request");
        return new(Status);
    }
}

internal sealed class TestMailbox : HttpMessageHandler
{
    public string Recipient = "", Code = "";
    public bool Suppressed;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
        var data = body.RootElement;
        string code = Regex.Match(data.GetProperty("text").GetString()!, @"\b[0-9]{6}\b").Value;
        if (request.Method != HttpMethod.Post || request.Headers.Authorization?.ToString() != "Bearer offline"
            || request.RequestUri?.AbsoluteUri != "https://api.cloudflare.com/client/v4/accounts/test/email/sending/send"
            || data.GetProperty("from").GetString() != "test@example.org" || code.Length != 6)
            throw new InvalidOperationException("Invalid Cloudflare request");
        string email = data.GetProperty("to").GetString()!;
        if (!Suppressed)
        {
            Recipient = email;
            Code = code;
        }
        object result = Suppressed ? new { suppressed_recipients = new[] { email } } : new { queued = new[] { email } };
        return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, result }) };
    }
}
