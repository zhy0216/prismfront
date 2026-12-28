using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

internal sealed record Standing(string Name, int Rating = 1000, int Wins = 0, int Losses = 0, int Draws = 0, int Rank = 0)
{
    public bool IsBot => RankedProtocol.IsBotName(Name);
}
internal sealed record Ranking(Standing Me, Standing[] Top, bool Queued, bool EmailBound = false, bool Draft = false,
    bool RoomsEnabled = false, bool VariableSlots = false);
internal sealed record RankedMatchInfo(Standing Me, Standing Opponent, int? Change = null, string? Reason = null);
internal sealed record CustomMatchInfo(int Id, string Me, string Opponent);

// Only the two occupants see the second player's name and readiness. Decks
// stay private until the normal per-seat game projections are available.
internal sealed record RoomListing(int Id, string Host, bool Draft, MatchSettings Settings, bool Full)
{
    public bool Valid() => Id > 0 && RankedProtocol.ValidName(Host) && RoomLimits.Valid(Settings);
}
internal sealed record RoomState(RoomListing Listing, string? Guest, int Pair, bool HostReady, bool GuestReady)
{
    public bool Ready(string name) => name == Listing.Host ? HostReady : GuestReady;
}

internal readonly record struct RoomLimit(int Min, int Max)
{
    public bool Allows(int value) => value >= Min && value <= Max;
}

internal static class RoomLimits
{
    public static readonly RoomLimit Health = new(1, 200), Bank = new(10, 3600), Bonus = new(0, 120),
        Action = new(10, 180), Preparation = new(10, 120), Slots = new(5, 11);

    public static bool Valid(MatchSettings settings) => Health.Allows(settings.BaseHp) &&
        Bank.Allows(settings.InitialBankSeconds) && Bonus.Allows(settings.RoundBonusSeconds) &&
        Action.Allows(settings.ActionSeconds) && Preparation.Allows(settings.PreparationSeconds) &&
        Slots.Allows(settings.Slots);
}

// Chapters are sequential. Each puzzle can be solved independently, so its
// position in the append-only catalogue owns one bit in the save.
internal readonly record struct StoryProgress(int Cleared, int Puzzles = 0)
{
    public bool Unlocked => Cleared == RankedProtocol.StoryChapters;
    public int SolvedCount => System.Numerics.BitOperations.PopCount((uint)Puzzles);
    // Keep the original 20-bit field readable by clients without the hero catalogue.
    public int ClassicPuzzles => Puzzles & RankedProtocol.ClassicPuzzleMask;
    public int HeroPuzzles => Puzzles >> RankedProtocol.ClassicPuzzleCount;
    public StoryProgress ForServer(bool supportsHeroes) => supportsHeroes ? this : new(Cleared, ClassicPuzzles);
    public JsonObject ToPacket() => new() { ["cleared"] = Cleared, ["puzzles"] = ClassicPuzzles, ["heroPuzzles"] = HeroPuzzles };
    public bool Solved(int index) => (Puzzles & (1 << index)) != 0;
    public StoryProgress Merge(StoryProgress other) => new(Math.Max(Cleared, other.Cleared), Puzzles | other.Puzzles);
}

internal static class RankedProtocol
{
    public const int Version = MatchAuthority.ProtocolVersion, Port = 27356, MaxName = 12, TopCount = 10;
    public const int StoryChapters = 10;
    public const int ClassicPuzzleCount = 20, ClassicPuzzleMask = (1 << ClassicPuzzleCount) - 1;
    public const int HeroPuzzleCount = 10, HeroPuzzleMask = (1 << HeroPuzzleCount) - 1;
    public const int PuzzleCount = ClassicPuzzleCount + HeroPuzzleCount, PuzzleMask = (1 << PuzzleCount) - 1;
    public const string Path = "/pvp";
    public const string NameHint = "昵称限 1 至 12 个汉字、英文字母、数字、短横线或下划线";

    // The separator is outside ValidName. The label is visible to older clients too.
    internal const string BotPrefix = "AI·";
    internal static bool IsBotName(string name) => name.StartsWith(BotPrefix, StringComparison.Ordinal);

    internal static readonly JsonSerializerOptions StrictJson = new()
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

    public static bool TryStoryProgress(JsonObject packet, out StoryProgress progress)
    {
        progress = default;
        if (packet["cleared"] is not JsonValue value || !value.TryGetValue<int>(out int cleared)
            || cleared is < 0 or > StoryChapters) return false;
        bool ReadBits(string key, int mask, out int bits)
        {
            bits = 0;
            return !packet.TryGetPropertyValue(key, out var field) ||
                field is JsonValue number && number.TryGetValue(out bits) && bits >= 0 && bits <= mask &&
                (bits == 0 || cleared == StoryChapters);
        }
        if (!ReadBits("puzzles", ClassicPuzzleMask, out int classic) ||
            !ReadBits("heroPuzzles", HeroPuzzleMask, out int heroes)) return false;
        progress = new(cleared, classic | heroes << ClassicPuzzleCount);
        return true;
    }

    public static JsonObject Parse(ReadOnlySpan<byte> bytes) =>
        JsonNode.Parse(bytes, documentOptions: new() { AllowDuplicateProperties = false, MaxDepth = 32 }) as JsonObject
            ?? throw new JsonException("Expected an object.");

    public static JsonNode Node<T>(T value) => JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web)!;
}
