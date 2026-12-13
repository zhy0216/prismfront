namespace Prismfront;

internal static class DeckStoreTests
{
    public static void Run()
    {
        var root = Directory.CreateTempSubdirectory("prismfront-");
        try
        {
            string folder = Path.Combine(root.FullName, "decks");
            var store = new DeckStore(folder);
            Check(store.Load(out int skipped).Count == 0 && skipped == 0, "new profile");
            string[] cards = GameMatch.Presets.GetProperty("mixed").EnumerateArray().Select(c => c.GetString()!).ToArray();
            var first = new SavedDeck("../烈火:1", cards);
            var second = new SavedDeck("星光", cards.Reverse().ToArray());
            Reject<InvalidDataException>(() => store.Save(first with { Name = " " }, false));
            Reject<InvalidDataException>(() => store.Save(first with { Name = new('x', DeckStore.MaxNameLength + 1) }, false));
            store.Save(first, false);
            string path = Directory.GetFiles(folder).Single();
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-1));
            store.Save(second, false);
            var loaded = new DeckStore(folder).Load(out skipped);
            Check(loaded.Count == 2 && skipped == 0 && loaded[0].Name == second.Name && loaded[1].Name == first.Name
                && loaded[1].Cards.SequenceEqual(cards), "newest first, names and card order preserved");

            var edited = first with { Cards = second.Cards };
            Reject<IOException>(() => store.Save(edited, false));
            Reject<InvalidDataException>(() => store.Save(first with { Cards = cards[1..] }, true));
            Check(store.Load(out _).Single(d => d.Name == first.Name).Cards.SequenceEqual(cards), "failed save kept original");
            store.Save(edited, true);
            Check(store.Load(out _).Single(d => d.Name == first.Name).Cards.SequenceEqual(edited.Cards), "overwrite");

            // A legacy deck could have three copies of one card and one of another.
            var legacy = (string[])cards.Clone();
            legacy[2] = legacy[0];
            string legacyFile = System.Text.Json.JsonSerializer.Serialize(new { name = first.Name, cards = legacy });
            File.WriteAllText(path, legacyFile);
            Check(store.Load(out skipped).Single().Name == second.Name && skipped == 1, "skip incompatible deck");
            Reject<InvalidDataException>(() => store.Save(first, true));
            Check(File.ReadAllText(path) == legacyFile, "preserve the old file even on name collision");

            var other = Directory.GetFiles(folder).Single(p => p != path);
            File.Copy(other, path, true);
            Reject<InvalidDataException>(() => store.Save(first, true));
            Reject<InvalidDataException>(() => store.Delete(first.Name));
            File.WriteAllText(path, "{");
            Reject<InvalidDataException>(() => store.Save(first, true));
            Check(store.Load(out skipped).Single().Name == second.Name && skipped == 1, "damaged file isolated");
            store.Delete(second.Name);
            Check(Directory.GetFiles(folder).Single() == path && File.ReadAllText(path) == "{", "delete and temp cleanup");
        }
        finally { root.Delete(true); }
    }

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Deck store expected {typeof(T).Name}");
    }

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException($"Deck store failure: {reason}");
    }
}
