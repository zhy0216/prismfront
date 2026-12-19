using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Prismfront;

// A save is a complete, immutable revision. Keep its path stable even during
// upload: the browser may still be copying that file into IndexedDB.
internal sealed class DeckStore(string directory, bool cloud = false)
{
    public const int MaxNameLength = SavedDeck.MaxNameLength;
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private string RevisionPath(string id) => Path.Combine(directory, id + ".json");
    private string SyncedPath(string id) => Path.Combine(directory, "synced", id);
    private Dictionary<string, DeckRevision>? _pending;
    private string CursorPath => Path.Combine(directory, "cursor");
    private long _lastSavedAt;
    public DeckRevision[] History { get; private set; } = [];

    private static string NameHash(string name) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)));

    private static DeckRevision Read(FileInfo file)
    {
        byte[] bytes = File.ReadAllBytes(file.FullName);
        string id = Path.GetFileNameWithoutExtension(file.Name);
        if (id.Length == 64)
        {
            // Legacy files were named after the deck. Keep them untouched as
            // the first version, with a stable ID for repeated guest imports.
            var deck = JsonSerializer.Deserialize<SavedDeck>(bytes, Json)?.Validated();
            if (deck == null || NameHash(deck.Name) != id) throw new InvalidDataException("牌组存档不匹配");
            long savedAt = Math.Max(1, new DateTimeOffset(file.LastWriteTimeUtc).ToUnixTimeMilliseconds());
            byte[] hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { savedAt, deck }, Json));
            return new(new Guid(hash.AsSpan(0, 16)).ToString("N"), savedAt, deck);
        }
        var revision = JsonSerializer.Deserialize<DeckRevision>(bytes, Json);
        if (revision?.Id != id) throw new InvalidDataException("牌组版本不匹配");
        return revision.Validated();
    }

    private static FileInfo[] Files(string folder)
    {
        try { return new DirectoryInfo(folder).GetFiles("*.json"); }
        catch (DirectoryNotFoundException) { return []; }
    }

    public List<SavedDeck> Load(out int skipped)
    {
        skipped = 0;
        var revisions = new List<DeckRevision>();
        foreach (var file in Files(directory))
        {
            try { revisions.Add(Read(file)); }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
            {
                skipped++;
            }
        }
        History = revisions.DistinctBy(r => r.Id).OrderByDescending(r => r.SavedAt)
            .ThenByDescending(r => r.Id, StringComparer.Ordinal).ToArray();
        if (cloud)
            _pending = History.Reverse().Where(r => !File.Exists(SyncedPath(r.Id))).ToDictionary(r => r.Id);
        // Ignore implausible clock skew when allocating the next local timestamp.
        long tomorrow = DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeMilliseconds();
        _lastSavedAt = History.FirstOrDefault(r => r.SavedAt < tomorrow)?.SavedAt ?? 0;
        return History.DistinctBy(r => r.Deck.Name).Where(r => !File.Exists(HiddenPath(r.Id))).Select(r => r.Deck).ToList();
    }

    private static void Write(string path, byte[] bytes, bool replace = false)
    {
        string folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, Path.GetRandomFileName());
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, replace);
        }
        finally { File.Delete(temp); }
    }

    private void Append(DeckRevision revision)
    {
        Write(RevisionPath(revision.Id), JsonSerializer.SerializeToUtf8Bytes(revision, Json));
        if (_pending != null) _pending[revision.Id] = revision;
    }

    public DeckRevision Save(SavedDeck deck)
    {
        long now = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _lastSavedAt + 1);
        var revision = new DeckRevision(Guid.NewGuid().ToString("N"), now, deck).Validated();
        Append(revision);
        _lastSavedAt = now;
        return revision;
    }

    // Hiding the latest revision takes the whole name out of the local picker.
    // Loading any version from history and saving again makes it visible.
    private string HiddenPath(string id) => Path.Combine(directory, "hidden", id);
    public void Hide(string name)
    {
        var latest = History.FirstOrDefault(r => r.Deck.Name == name) ?? throw new InvalidDataException("找不到牌组");
        Write(HiddenPath(latest.Id), [], replace: true);
    }

    public int Import(DeckStore guest)
    {
        var names = guest.Load(out _).Select(d => d.Name).ToHashSet();
        int count = 0;
        foreach (var revision in guest.History.Where(r => names.Contains(r.Deck.Name)))
        {
            if (File.Exists(RevisionPath(revision.Id))) continue;
            Append(revision);
            count++;
        }
        return count;
    }

    public DeckRevision? Pending()
    {
        if (!cloud) return null;
        if (_pending == null) Load(out _);
        return _pending!.Values.FirstOrDefault();
    }

    private void Acknowledge(string id)
    {
        string path = SyncedPath(id);
        if (!File.Exists(path)) Write(path, []);
        _pending?.Remove(id);
    }

    public long Cursor => File.Exists(CursorPath) && long.TryParse(File.ReadAllText(CursorPath), out long cursor)
        && cursor > 0 ? cursor : 0;

    public bool Apply(DeckSyncPage page, DeckRevision? sent)
    {
        bool changed = false;
        foreach (var revision in page.Revisions)
        {
            // Older card sets may no longer be playable. Cache those versions
            // too and let Load filter them without blocking later pages.
            revision.ValidateMetadata();
            if (_pending != null && _pending.TryGetValue(revision.Id, out var local) && !revision.SameContents(local))
                throw new InvalidDataException("牌组版本冲突");
            if (!File.Exists(RevisionPath(revision.Id)))
            {
                Append(revision);
                changed = true;
            }
            Acknowledge(revision.Id);
        }
        // The upload may be acknowledged before its row appears in a later page.
        if (sent != null) Acknowledge(sent.Id);
        if (page.Cursor > Cursor) Write(CursorPath, Encoding.UTF8.GetBytes(page.Cursor.ToString()), replace: true);
        return changed;
    }
}
