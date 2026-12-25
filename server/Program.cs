using Prismfront;

var builder = WebApplication.CreateBuilder(args);
if (string.IsNullOrEmpty(builder.Configuration["urls"]))
    builder.WebHost.UseUrls($"http://127.0.0.1:{builder.Configuration["PORT"] ?? RankedProtocol.Port.ToString()}");
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxConcurrentUpgradedConnections = RankedLobby.MaxPlayers;
    options.Limits.MaxRequestBodySize = 0;
});
string path = builder.Configuration["db"] ?? builder.Configuration["PRISMFRONT_DB"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "storage", "rankings.db");
builder.Services.AddSingleton(_ => new Ladder(path));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<VerificationMail>();
if (builder.Configuration["PRISMFRONT_BREVO_CHECK_ON_START"] == "1")
    builder.Services.AddHostedService<BrevoCheck>();
builder.Services.AddSingleton<EmailCodes>();
builder.Services.AddSingleton<RankedLobby>();
builder.Services.AddHostedService<MatchClock>();

var app = builder.Build();
// Open SQLite before accepting health checks so an unusable volume fails startup.
_ = app.Services.GetRequiredService<Ladder>();
// Validate the embedded policy and all five decks before serving any ranked games.
string botProfile = Prismfront.Bot.RankedBot.ProfileId;
app.UseWebSockets(new()
{
    KeepAliveInterval = TimeSpan.FromSeconds(10),
    KeepAliveTimeout = TimeSpan.FromSeconds(10)
});
app.MapGet("/health", (RankedLobby lobby) => new
{
    status = "ok", version = RankedProtocol.Version, bundle = GameMatch.BundleId,
    botWaitSeconds = lobby.BotWaitSeconds, botProfile
});
app.Map(RankedProtocol.Path, RankedSocket.Handle);
app.Run();

internal sealed class BrevoCheck(VerificationMail mail) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => mail.CheckBrevoAsync(stoppingToken);
}

internal sealed class MatchClock(RankedLobby lobby) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        while (await timer.WaitForNextTickAsync(stoppingToken)) lobby.Tick(Environment.TickCount64);
    }
}
