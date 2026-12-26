using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json.Nodes;
using Prismfront;
using Prismfront.Bot;

[SupportedOSPlatform("browser")]
public static partial class BotWorker
{
    public static void Main() { }

    private static RankedBot _bot = null!;

    [JSExport]
    public static void Begin(int seed, int difficulty, string bundle, int rules)
    {
        if (GameMatch.BundleId != bundle || GameMatch.RulesVersion != rules)
            throw new InvalidOperationException("The bot and game versions differ.");
        _bot = LocalBot.Create(seed, (BotDifficulty)difficulty);
    }

    [JSExport]
    public static string Choose(string view, string legal) =>
        _bot.Choose(JsonNode.Parse(view)!.AsObject(), JsonNode.Parse(legal)!.AsObject()).ToJsonString();
}
