using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

internal sealed record Standing(string Name, int Rating = 1000, int Wins = 0, int Losses = 0, int Draws = 0, int Rank = 0);
internal sealed record Ranking(Standing Me, Standing[] Top, bool Queued, bool EmailBound = false, bool Draft = false);
internal sealed record RankedMatchInfo(Standing Me, Standing Opponent, int? Change = null, string? Reason = null);

internal static class RankedProtocol
{
    public const int Version = MatchAuthority.ProtocolVersion, Port = 27356, MaxName = 12, TopCount = 10;
    public const string Path = "/pvp";
    public const string NameHint = "昵称限 1 至 12 个汉字、英文字母、数字、短横线或下划线";

    internal static readonly JsonSerializerOptions SyncJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    public static bool ValidName(string name) => name.Length is >= 1 and <= MaxName
        && name.All(c => char.IsAsciiLetterOrDigit(c) || c is >= '\u4e00' and <= '\u9fff' or '-' or '_');

    public static string? Text(JsonNode? value) =>
        value is JsonValue v && v.TryGetValue<string>(out var text) ? text : null;

    public static bool ValidKey(string? key) => key is { Length: 64 } && key.All(char.IsAsciiHexDigit);

    public static JsonObject Parse(ReadOnlySpan<byte> bytes) =>
        JsonNode.Parse(bytes, documentOptions: new() { AllowDuplicateProperties = false, MaxDepth = 32 }) as JsonObject
            ?? throw new JsonException("Expected an object.");

    public static JsonNode Node<T>(T value) => JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web)!;
}
