#if GODOT_WEB
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront.Bot;

[SupportedOSPlatform("browser")]
internal sealed partial class BrowserBot(JSObject match) : IDisposable
{
    [JSImport("globalThis.prismBot.open")]
    private static partial JSObject Open(int seed, int difficulty, string bundle, int rules);
    [JSImport("globalThis.prismBot.think")]
    private static partial Task<string?> Think(JSObject match, string view, string legal);
    [JSImport("globalThis.prismBot.close")]
    private static partial void Close(JSObject match);

    internal static BrowserBot? TryOpen(int seed, BotDifficulty difficulty)
    {
        try { return new(Open(seed, (int)difficulty, GameMatch.BundleId, GameMatch.RulesVersion)); }
        catch (JSException) { return null; }
    }

    internal async Task<JsonObject?> Choose(JsonObject view, JsonObject legal)
    {
        try
        {
            string? result = await Think(match, view.ToJsonString(), legal.ToJsonString());
            return result == null ? null : JsonNode.Parse(result) as JsonObject;
        }
        catch (Exception e) when (e is JSException or JsonException) { return null; }
    }

    public void Dispose()
    {
        Close(match);
        match.Dispose();
    }
}
#endif
