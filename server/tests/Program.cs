using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Prismfront;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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
    await CheckRegistration();
    CheckAccounts();
    CheckDeckSync();
    CheckStorySync();
    CheckRoomCompatibility();
    CheckBotQueue();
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

static async Task CheckRegistration()
{
    var clock = new TestClock();
    var inbox = new TestBrevo();
    using var http = new HttpClient(inbox);
    var codes = new EmailCodes(new VerificationMail(new ConfigurationManager
    {
        ["BREVO_API_KEY"] = TestBrevo.Key,
        ["PRISMFRONT_EMAIL_FROM"] = "test@example.org"
    }, NullLogger<VerificationMail>.Instance, http), clock);
    string db = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    try
    {
        using var ladder = new Ladder(db, clock);
        var lobby = new RankedLobby(ladder, NullLogger<RankedLobby>.Instance);
        async Task<JsonObject> Verify(string email)
        {
            var challenge = (await codes.IssueAsync(email, "local", default)).Challenge!;
            var result = lobby.VerifyEmail(new() { ["challenge"] = challenge, ["code"] = inbox.Code }, codes);
            Check(codes.Redeem(challenge, inbox.Code) == null, "Choosing a name must not leave a reusable code");
            return result;
        }
        static string Ticket(JsonObject reply) => (string)reply["registration"]!;
        JsonObject Register(string ticket, string name) => lobby.VerifyEmail(new()
        {
            ["registration"] = ticket, ["name"] = name, ["key"] = RandomNumberGenerator.GetHexString(64)
        }, codes);

        string a = Ticket(await Verify("a@example.org")), b = Ticket(await Verify("b@example.org"));
        var invalid = Register(a, "bad name");
        Check((string?)invalid["nameError"] == RankedProtocol.NameHint && Register(a, "Other")["error"] != null,
            "Validate names on the server and consume each registration ticket once");
        a = Ticket(invalid);
        JsonObject[] results = new JsonObject[2];
        Parallel.Invoke(() => results[0] = Register(a, "星光ABC"), () => results[1] = Register(b, "星光abc"));
        var winner = results.Single(r => (bool?)r["created"] == true);
        var loser = results.Single(r => r["nameError"] != null);
        Check(((string)loser["nameError"]!).Contains("已被使用") && loser["key"] == null &&
            ladder.Login("星光Abc", Convert.FromHexString((string)winner["key"]!)) == (string)winner["name"]!,
            "Only one concurrent registration can own a case-insensitive name");
        Check(Register(a, "Other")["error"] != null && Register(b, "Other")["error"] != null,
            "Replaying a submitted ticket cannot sign in or create another account");
        Check((bool?)Register(Ticket(loser), "星光二号")["created"] == true, "Retry with a new name without another email");
        clock.Advance(TimeSpan.FromMinutes(1));
        var login = await Verify("A@example.org");
        Check((bool?)login["created"] == false && login["registration"] == null &&
            (string?)login["name"] == (results[0] == winner ? "星光ABC" : "星光二号"), "Returning email skips name selection");

        var pending = Ticket(await Verify("c@example.org"));
        clock.Advance(TimeSpan.FromMinutes(1));
        var replacement = Ticket(await Verify("c@example.org"));
        Check(Register(pending, "Other")["error"] != null, "Resending a code invalidates pending registration");
        clock.Advance(TimeSpan.FromMinutes(5));
        Check(Register(replacement, "Other")["error"] != null, "Expired registration cannot claim a name");
    }
    finally { File.Delete(db); }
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

static void CheckBotQueue()
{
    using var ladder = new Ladder(":memory:");
    long now = 0;
    var log = NullLogger<RankedLobby>.Instance;
    var lobby = new RankedLobby(ladder, log, milliseconds: () => now);
    void Advance(int ms) => lobby.Tick(now += ms);
    var key = RandomNumberGenerator.GetHexString(64);
    JsonObject last = new();
    RankedLobby.Player Login(string name) =>
        lobby.Login(new() { ["name"] = name, ["key"] = key }, packet => last = packet)!;
    var queue = new JsonObject { ["cmd"] = "queue", ["deck"] = JsonNode.Parse(GameMatch.Presets.GetProperty("red").GetRawText()) };
    // Even if a future internal caller tries to queue a bot, it must neither
    // pair with a second bot nor trigger a timed bot replacement for itself.
    var botA = new RankedLobby.Player("AI·棱镜1");
    var botB = new RankedLobby.Player("AI·棱镜2");
    lobby.Receive(botA, queue);
    lobby.Receive(botB, queue);
    lobby.Receive(botA, new() { ["cmd"] = "queueDraft" });
    Advance(60_001);
    Check(botA.Match == null && botB.Match == null && ladder.Read(botA.Name).Top.Length == 0,
        "two bots can never match, including via timeout");
    var a = Login("First");
    var b = Login("Second");
    lobby.Receive(a, queue);
    Advance(60_000);
    Check(lobby.BotWaitSeconds == 60 && a.Match == null, "give humans the full minute, including its boundary");
    lobby.Receive(b, queue);
    Advance(1000);
    Check(a.Match != null && a.Match == b.Match && a.Match.Game.Seq == 0, "a human always takes the open seat");
    lobby.Receive(b, new() { ["seq"] = 0, ["intent"] = new JsonObject { ["t"] = "concede" } });
    Check(ladder.Read(a.Name).Top.All(s => !s.IsBot), "a human match never creates a bot result");

    var human = Login("Third");
    lobby.Receive(human, queue);
    Advance(59_999);
    lobby.Receive(human, new() { ["cmd"] = "cancel" });
    lobby.Receive(human, queue);
    Advance(100);
    Check(human.Match == null, "an old deadline does not follow the player back into the queue");
    lobby.Leave(human);
    Advance(60_001);
    Check(human.Match == null, "a waiting disconnect cannot start a ranked game");
    human = Login("Third");
    lobby.Receive(human, queue);
    Advance(60_000);
    lobby.Receive(human, new() { ["cmd"] = "queueDraft" });
    lobby.Receive(human, new() { ["cmd"] = "board" });
    Advance(1);
    var match = human.Match!;
    Check(match.Game.Phase == "deploy", "refresh and duplicate queue preserve the original format and deadline");
    // The referee allocates the card IDs in deck order before shuffling.
    var botCards = match.Game.Zones["p1:hand"].Concat(match.Game.Zones["p1:deck"])
        .Order().Select(id => match.Game.Entities[id].CardId).ToArray();
    Check(Prismfront.Bot.BotProfile.Current.Decks.Any(deck =>
        deck.Cards.SequenceEqual(botCards) && deck.TowerSkill == match.Game.Players[1].TowerSkill),
        "ranked seats use a complete deck and its own tower skill from the packaged profile");
    var opponent = last["view"]!["ranked"]!["opponent"]!.Deserialize<Standing>(JsonSerializerOptions.Web)!;
    Check(opponent.IsBot && !RankedProtocol.ValidName(opponent.Name) && ladder.Login(opponent.Name, new byte[32]) == null,
        "bot identity cannot be claimed by a client");
    lobby.Leave(human);
    Advance(5000);
    Check(match.Game.Seq == 0, "bot cannot submit a queued decision while the game is paused");
    human = Login("Third");
    Advance(1000);
    Check(SpinWait.SpinUntil(() => { lobby.Tick(now); return match.Game.Seq == 1; }, 5000) &&
        match.Game.Deployed[1] && (int)last["view"]!["seq"]! == 0, "only the bot sees its private confirmation");
    lobby.Receive(human, new()
    {
        ["seq"] = 0, ["intent"] = MatchBot.Fallback(last["view"]!.AsObject(), last["legal"]!.AsObject())
    });
    Check(match.Game.Seq == 2 && match.Game.Phase == "actions", "accept the other seat's unmodified sequence");
    lobby.Leave(human);
    Advance(90_000);
    Advance(90_000);
    Check(human.Match == null && ladder.Read(human.Name).Me is { Rating: 984, Losses: 1 } &&
        ladder.Read(opponent.Name).Me is { Rating: 1016, Wins: 1 }, "one rated disconnect loss, then release both seats");
    human = Login("Third");
    lobby.Receive(human, queue);
    Advance(60_001);
    Check((string?)last["view"]!["ranked"]!["opponent"]!["name"] == opponent.Name &&
        (int)last["view"]!["ranked"]!["opponent"]!["rating"]! == 1016, "reuse the bot's actual rating");
    lobby.Receive(human, new() { ["seq"] = 0, ["intent"] = new JsonObject { ["t"] = "concede" } });

    var settings = new ConfigurationManager { ["PRISMFRONT_BOT_WAIT_SECONDS"] = "0" };
    var disabled = new RankedLobby(ladder, log, settings, () => now);
    var solo = disabled.Login(new() { ["name"] = "Solo", ["key"] = key }, _ => { })!;
    disabled.Receive(solo, new() { ["cmd"] = "queueDraft" });
    disabled.Tick(now += 3_600_000);
    Check(solo.Match == null, "zero disables bot matchmaking");
}

static void CheckRoomCompatibility()
{
    using var ladder = new Ladder(":memory:");
    var lobby = new RankedLobby(ladder, NullLogger<RankedLobby>.Instance);
    JsonObject first = new(), second = new();
    var modern = lobby.Login(new()
    {
        ["name"] = "Sun", ["key"] = RandomNumberGenerator.GetHexString(64), ["variableSlots"] = true
    }, packet => first = packet)!;
    var legacy = lobby.Login(new()
    {
        ["name"] = "Moon", ["key"] = RandomNumberGenerator.GetHexString(64)
    }, packet => second = packet)!;
    Check((bool?)first["lobby"]!["variableSlots"] == true && (bool?)second["lobby"]!["variableSlots"] == false,
        "Both endpoints must support variable board sizes");
    var create = new JsonObject
    {
        ["cmd"] = "createRoom", ["draft"] = false, ["settings"] = RankedProtocol.Node(MatchSettings.Standard with { Slots = 5 })
    };
    lobby.Receive(legacy, create);
    Check(second["status"] != null && second["room"] == null, "A legacy client cannot create a shorter board");
    lobby.Receive(legacy, new() { ["cmd"] = "rooms" });
    lobby.Receive(modern, create);
    int id = (int)first["room"]!["listing"]!["id"]!;
    lobby.Tick(Environment.TickCount64);
    Check((bool?)second["push"] == true && second["rooms"]!.AsArray().Count == 0, "Hide incompatible rooms in updates");
    lobby.Receive(legacy, new() { ["cmd"] = "joinRoom", ["id"] = id });
    Check(second["status"] != null && second["rooms"]!.AsArray().Count == 0, "Reject incompatible joins by id");

    create["settings"]!.AsObject().Remove("slots");
    lobby.Receive(legacy, create);
    var listing = second["room"]!["listing"]!;
    Check((int)listing["settings"]!["slots"]! == 7, "Omitted board size defaults to seven lanes");
    lobby.Receive(modern, new() { ["cmd"] = "leaveRoom", ["id"] = id });
    lobby.Receive(modern, new() { ["cmd"] = "joinRoom", ["id"] = (int)listing["id"]! });
    Check((string?)first["room"]!["guest"] == "Sun", "New and old clients can share a standard room");
}

static void CheckStorySync()
{
    var clock = new TestClock();
    string db = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    static JsonObject Save(string name, byte[] key, int cleared = 0, int? puzzles = null, int? heroPuzzles = null)
    {
        var save = new JsonObject { ["account"] = name, ["session"] = Convert.ToHexString(key), ["cleared"] = cleared };
        if (puzzles != null) save["puzzles"] = puzzles.Value;
        if (heroPuzzles != null) save["heroPuzzles"] = heroPuzzles.Value;
        return save;
    }
    try
    {
        byte[] guest = RandomNumberGenerator.GetBytes(32), first, phone, moon;
        using (var ladder = new Ladder(db, clock))
        {
            var lobby = new RankedLobby(ladder, NullLogger<RankedLobby>.Instance);
            Check(lobby.SyncStory(Save("Sun", guest, 1))["error"] != null &&
                ladder.Login("Sun", guest) == "Sun" && lobby.SyncStory(Save("Sun", guest, 2))["error"] != null,
                "Story sync cannot register a guest or use a guest key");
            first = ladder.LoginByEmail("sun@example.com", "Sun", guest)!.Value.Key;
            phone = ladder.LoginByEmail("sun@example.com", "", [])!.Value.Key;
            moon = ladder.LoginByEmail("moon@example.com", "Moon", RandomNumberGenerator.GetBytes(32))!.Value.Key;
            Check(lobby.SyncStory(Save("Moon", first, 7))["error"] != null &&
                lobby.SyncStory(Save("Sun", guest, 7))["error"] != null, "Story sync requires the right email session");
            foreach (string invalid in new[] { "null", "true", "\"5\"", "2.5", "-1", "11", "4294967297", "[]", "{}" })
            {
                var malformed = Save("Sun", first);
                malformed["cleared"] = JsonNode.Parse(invalid);
                Check(lobby.SyncStory(malformed)["error"] != null, "Reject invalid story progress " + invalid);
            }
            var badName = Save("Sun", first, 9);
            badName["account"] = JsonNode.Parse("\"\\ud800\"");
            Check(lobby.SyncStory(badName)["error"] != null, "Reject malformed account name");
            Check((int?)lobby.SyncStory(Save("Sun", first))["cleared"] == 0, "New account starts at zero");
            Check((int?)lobby.SyncStory(Save("SUN", first, 4))["cleared"] == 4 &&
                (int?)lobby.SyncStory(Save("Sun", phone, 2))["cleared"] == 4 &&
                (int?)lobby.SyncStory(Save("Sun", phone, 6))["cleared"] == 6 &&
                (int?)lobby.SyncStory(Save("Sun", first, 4))["cleared"] == 6,
                "New devices, offline wins and late retries share the furthest unlocked chapter");
            Check((int?)lobby.SyncStory(Save("Moon", moon))["cleared"] == 0, "Each account has its own progress");
        }
        // Reopen a populated database in the format shipped before puzzle mode.
        using (var previous = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db, Pooling = false }.ToString()))
        {
            previous.Open();
            using var command = previous.CreateCommand();
            command.CommandText = "ALTER TABLE story_progress DROP COLUMN puzzles";
            command.ExecuteNonQuery();
        }
        using (var ladder = new Ladder(db, clock))
        {
            var lobby = new RankedLobby(ladder, NullLogger<RankedLobby>.Instance);
            var upgraded = lobby.SyncStory(Save("Sun", phone));
            Check((int?)upgraded["cleared"] == 6 && (int?)upgraded["puzzles"] == 0 && (int?)upgraded["heroPuzzles"] == 0,
                "Upgrading a story save preserves the last chapter and starts with empty puzzle progress");
            var early = lobby.SyncStory(Save("Moon", moon, 0, 1 << 19, 1 << 9));
            Check((int?)early["cleared"] == 0 && (int?)early["puzzles"] == 1 << 19 && (int?)early["heroPuzzles"] == 1 << 9,
                "Both puzzle sets can be saved before starting the story");
            foreach (string invalid in new[] { "null", "true", "\"1\"", "2.5", "-1", "1048576", "4294967297", "[]", "{}" })
            {
                var malformed = Save("Sun", first, 10);
                malformed["puzzles"] = JsonNode.Parse(invalid);
                Check(lobby.SyncStory(malformed)["error"] != null, "Reject invalid solved puzzles " + invalid);
                malformed.Remove("puzzles");
                malformed["heroPuzzles"] = JsonNode.Parse(invalid);
                Check(lobby.SyncStory(malformed)["error"] != null, "Reject invalid hero puzzles " + invalid);
            }
            Check(lobby.SyncStory(Save("Sun", first, 10, 0, 1024))["error"] != null, "Only ten hero puzzle bits are defined");
            Check((int?)lobby.SyncStory(Save("MOON", moon, 9, 5))["puzzles"] == (1 << 19 | 5) &&
                (int?)lobby.SyncStory(Save("Moon", moon, 10))["puzzles"] == (1 << 19 | 5),
                "Out-of-order puzzle wins merge and survive clients without puzzle support");
            var newest = lobby.SyncStory(Save("Moon", moon, 10, 0, 1 << 9));
            var classic = lobby.SyncStory(Save("Moon", moon, 10, 5));
            var merged = lobby.SyncStory(Save("Moon", moon, 10, 0, 1));
            Check((int?)newest["puzzles"] == (1 << 19 | 5) && (int?)classic["heroPuzzles"] == 1 << 9 &&
                (int?)merged["heroPuzzles"] == (1 << 9 | 1), "keep both puzzle sets across old and new clients");
            var separate = lobby.SyncStory(Save("Sun", phone));
            Check((int?)separate["puzzles"] == 0 && (int?)separate["heroPuzzles"] == 0, "Puzzle saves are private to the account");
            ladder.Logout("Sun", SHA256.HashData(first));
            Check(lobby.SyncStory(Save("Sun", first, 9))["error"] != null, "Revoked session cannot save progress");
        }
        using var reopened = new Ladder(db, clock);
        var restored = new RankedLobby(reopened, NullLogger<RankedLobby>.Instance);
        Check((int?)restored.SyncStory(Save("Sun", phone))["cleared"] == 6, "Story survives a server restart");
        var returning = reopened.LoginByEmail("moon@example.com", "", [])!.Value.Key;
        var saved = restored.SyncStory(Save("Moon", returning));
        Check((int?)saved["puzzles"] == (1 << 19 | 5) && (int?)saved["heroPuzzles"] == (1 << 9 | 1),
            "Solved puzzles survive a server restart");
        clock.Advance(TimeSpan.FromDays(90));
        Check(restored.SyncStory(Save("Sun", phone, 9))["error"] != null, "Expired session cannot save progress");
        var renewed = reopened.LoginByEmail("sun@example.com", "", [])!.Value.Key;
        Check((int?)restored.SyncStory(Save("Sun", renewed))["cleared"] == 6 &&
            (int?)restored.SyncStory(Save("Sun", renewed, RankedProtocol.StoryChapters))["cleared"] == RankedProtocol.StoryChapters,
            "Story survives reauthentication and accepts the last chapter");
    }
    finally { File.Delete(db); }
}

static void CheckDeckSync()
{
    var clock = new TestClock();
    string db = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    byte[] guest = RandomNumberGenerator.GetBytes(32), other = RandomNumberGenerator.GetBytes(32);
    string[] cards = GameMatch.Presets.GetProperty("mixed").Deserialize<string[]>()!;
    var original = new DeckRevision(Guid.NewGuid().ToString("N"), 2000, new("疾袭", cards));
    var edited = new DeckRevision(Guid.NewGuid().ToString("N"), 1000, new("疾袭", [.. cards.Reverse()], "draw"));
    JsonObject Request(string account, byte[] key, long after = 0, DeckRevision? upload = null) =>
        new() { ["account"] = account, ["session"] = Convert.ToHexString(key), ["after"] = after,
            ["revision"] = upload == null ? null : RankedProtocol.Node(upload) };
    static DeckSyncPage Page(JsonObject response) =>
        response["sync"]!.Deserialize<DeckSyncPage>(JsonSerializerOptions.Web)!;
    try
    {
        byte[] key;
        using (var ladder = new Ladder(db, clock))
        {
            var lobby = new RankedLobby(ladder, NullLogger<RankedLobby>.Instance);
            Check(lobby.SyncDecks(Request("Sun", other, upload: original))["error"] != null
                && ladder.Login("Sun", guest) == "Sun", "Sync cannot reserve a nickname");
            Check(lobby.SyncDecks(Request("Sun", guest))["error"] != null, "Guests cannot sync");
            key = ladder.LoginByEmail("sun@example.com", "Sun", guest)!.Value.Key;
            var moon = ladder.LoginByEmail("moon@example.com", "Moon", other)!.Value;
            Check(lobby.SyncDecks(Request("Sun", moon.Key))["error"] != null &&
                lobby.SyncDecks(Request("Sun", guest))["error"] != null, "Require an active session for this player");

            JsonObject? latest = null;
            var player = lobby.Login(new() { ["name"] = "Sun", ["key"] = Convert.ToHexString(key) }, m => latest = m)!;
            lobby.Receive(player, new() { ["cmd"] = "queue", ["deck"] = RankedProtocol.Node(cards) });
            Check(lobby.SyncDecks(Request("Sun", key, -1, original))["error"] != null, "Reject invalid cursor");
            var malformed = Request("Sun", key);
            malformed["revision"] = JsonNode.Parse("""{"id":"\ud800"}""");
            Check(lobby.SyncDecks(malformed)["error"] != null, "Reject malformed Unicode before storage");
            malformed = Request("Sun", key, upload: original);
            malformed["revision"]!["savedAt"] = "1000";
            Check(lobby.SyncDecks(malformed)["error"] != null, "Require integer milliseconds");
            foreach (var invalid in new[]
            {
                original with { Id = "invalid" }, original with { SavedAt = 0 }, original with { Deck = null! },
                original with { Deck = new(" ", cards) }, original with { Deck = new("疾袭", cards[1..]) },
                original with { Deck = new("疾袭", cards[1..], DraftHeroes: []) },
                original with { Deck = new("疾袭", [], DraftHeroes: ["unknown"]) },
                original with { Deck = new("疾袭", cards, "invalid") }
            })
                Check(lobby.SyncDecks(Request("Sun", key, upload: invalid))["error"] != null, "Reject invalid save");
            Check(Page(lobby.SyncDecks(Request("Sun", key))) is { Cursor: 0, Revisions.Length: 0, More: false },
                "Failed uploads leave no history");
            var first = Page(lobby.SyncDecks(Request("SUN", key, upload: original)));
            Check(first.Revisions.Single().Id == original.Id && first.Cursor > 0, "First save");
            var retry = Page(lobby.SyncDecks(Request("Sun", key, first.Cursor, original)));
            Check(retry.Cursor == first.Cursor && retry.Revisions.Length == 0 && !retry.More, "Retry after lost reply");
            Check(lobby.SyncDecks(Request("Sun", key, upload: edited with { Id = original.Id }))["error"] != null,
                "Cannot replace an existing revision");
            Check(Page(lobby.SyncDecks(Request("Moon", moon.Key))).Revisions.Length == 0
                && Page(lobby.SyncDecks(Request("Moon", moon.Key, upload: edited with { Id = original.Id })))
                    .Revisions.Single().Deck.TowerSkill == "draw", "History and revision IDs are per account");
            var next = Page(lobby.SyncDecks(Request("Sun", key, first.Cursor, edited)));
            Check(next.Cursor > first.Cursor && next.Revisions.Single().Id == edited.Id, "Late offline save");
            lobby.Receive(player, new() { ["cmd"] = "board" });
            Check((bool?)latest?["lobby"]?["queued"] == true, "Sync leaves the lobby and queue intact");
            ladder.Logout("Sun", SHA256.HashData(key));
            Check(lobby.SyncDecks(Request("Sun", key))["error"] != null, "Revoked session cannot sync");
        }

        using var reopened = new Ladder(db, clock);
        var restored = new RankedLobby(reopened, NullLogger<RankedLobby>.Instance);
        key = reopened.LoginByEmail("sun@example.com", "", [])!.Value.Key;
        var page = Page(restored.SyncDecks(Request("Sun", key)));
        Check(page.Revisions is [var a, var b] && a.Id == original.Id && b.Id == edited.Id
            && a.Deck.Cards.SequenceEqual(cards) && b.Deck.Cards.SequenceEqual(edited.Deck.Cards)
            && b.Deck.TowerSkill == "draw", "Another device recovers both same-name saves after restart");
        var expected = new List<string> { original.Id, edited.Id };
        for (int i = 0; i < 40; i++)
        {
            var copy = original with { Id = Guid.NewGuid().ToString("N") };
            expected.Add(copy.Id);
            page = Page(restored.SyncDecks(Request("Sun", key, page.Cursor, copy)));
        }
        var start = Page(restored.SyncDecks(Request("Sun", key)));
        var end = Page(restored.SyncDecks(Request("Sun", key, start.Cursor)));
        Check(start.More && !end.More && end.Cursor == page.Cursor &&
            start.Revisions.Concat(end.Revisions).Select(r => r.Id).SequenceEqual(expected), "Page without gaps or duplicates");
        clock.Advance(TimeSpan.FromDays(90));
        Check(restored.SyncDecks(Request("Sun", key))["error"] != null, "Expired session cannot sync");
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
