using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Prismfront;

internal sealed record SavedDeck(string Name, string[] Cards, string TowerSkill = GameMatch.DefaultTowerSkill)
{
    public SavedDeck Validated()
    {
        GameMatch.ValidateDeck(Cards);
        return this with { TowerSkill = GameMatch.DeckTowerSkill(TowerSkill) };
    }
}

internal sealed class DeckStore(string directory)
{
    public const int MaxNameLength = 16;
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    // Names are player input, never filesystem paths.
    private static string FileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.Any(char.IsControl)
            || name.EnumerateRunes().Count() > MaxNameLength)
            throw new InvalidDataException("牌组名称无效");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name))) + ".json";
    }

    private static SavedDeck Read(string path, string? expected = null)
    {
        SavedDeck? deck;
        try { deck = JsonSerializer.Deserialize<SavedDeck>(File.ReadAllBytes(path), Json); }
        catch (JsonException ex) { throw new InvalidDataException("牌组存档损坏", ex); }
        if (deck?.Cards == null || FileName(deck.Name) != Path.GetFileName(path)
            || expected != null && deck.Name != expected)
            throw new InvalidDataException("牌组存档不匹配");
        return deck.Validated();
    }

    public List<SavedDeck> Load(out int skipped)
    {
        skipped = 0;
        FileInfo[] files;
        try { files = new DirectoryInfo(directory).GetFiles("*.json"); }
        catch (DirectoryNotFoundException) { return []; }
        var decks = new List<SavedDeck>();
        foreach (var file in files.OrderByDescending(f => f.LastWriteTimeUtc).ThenBy(f => f.Name, StringComparer.Ordinal))
        {
            try { decks.Add(Read(file.FullName)); }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                skipped++;
            }
        }
        return decks;
    }

    public void Save(SavedDeck deck, bool overwrite)
    {
        var path = Path.Combine(directory, FileName(deck.Name));
        deck = deck.Validated();
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(deck, Json));
            if (overwrite) Read(path, deck.Name);
            File.Move(temp, path, overwrite);
        }
        finally { File.Delete(temp); }
    }

    public void Delete(string name)
    {
        var path = Path.Combine(directory, FileName(name));
        Read(path, name);
        File.Delete(path);
    }
}
