namespace Prismfront;

internal static class DeckStoreTests
{
    public static void Run()
    {
        EditCopies();
        var root = Directory.CreateTempSubdirectory("prismfront-");
        try
        {
            string folder = Path.Combine(root.FullName, "decks");
            var store = new DeckStore(folder);
            Check(store.Load(out int skipped).Count == 0 && skipped == 0, "new profile");
            string[] original = ["R01", "R01", "R02", "R02", "R03", "R03", "R17", "R07", "R17", "R17",
                "G01", "G01", "G02", "G02", "G04", "G04", "G18", "G09", "G18", "G18",
                "B01", "B01", "B04", "B04", "B06", "B06", "B01", "B08", "B16", "B16"];
            var classic = new SavedDeck("旧版疾袭", original.Select(id => "PF1_" + id).ToArray());
            store.Save(classic);
            var restored = new DeckDraft(store.Load(out skipped).Single().Cards);
            Check(skipped == 0 && restored.Ready && !restored.Changed && restored.Build().SequenceEqual(classic.Cards) &&
                restored.Copies("PF1_R26") == 0, "five-kind decks keep their counts and order without automatic upgrades");
            store.Hide(classic.Name);
            string[] cards = GameMatch.Presets.GetProperty("mixed").EnumerateArray().Select(c => c.GetString()!).ToArray();
            var first = new SavedDeck("../烈火:1", cards);
            var second = new SavedDeck("星光", cards.Reverse().ToArray(), "draw");
            Reject<InvalidDataException>(() => store.Save(second with { TowerSkill = "unknown" }));
            Reject<InvalidDataException>(() => store.Save(first with { Name = " " }));
            Reject<InvalidDataException>(() => store.Save(first with { Name = new('x', DeckStore.MaxNameLength + 1) }));
            var v1 = store.Save(first);
            store.Save(second);
            var loaded = new DeckStore(folder).Load(out skipped);
            Check(loaded.Count == 2 && skipped == 0 && loaded[0].Name == second.Name && loaded[1].Name == first.Name
                && loaded[1].Cards.SequenceEqual(cards) && loaded[0].TowerSkill == "draw" && loaded[1].TowerSkill == "shift",
                "newest first, names, tower skills and card order preserved");

            var edited = first with { Cards = second.Cards, TowerSkill = second.TowerSkill };
            Reject<InvalidDataException>(() => store.Save(first with { Cards = cards[1..] }));
            Check(store.Load(out _).Single(d => d.Name == first.Name).Cards.SequenceEqual(cards), "failed save kept original");
            var v2 = store.Save(edited);
            store = new DeckStore(folder);
            Check(store.Load(out skipped).Count == 2 && skipped == 0 && v1.Id != v2.Id &&
                store.History.Where(r => r.Deck.Name == first.Name).Select(r => r.Id).SequenceEqual([v2.Id, v1.Id]),
                "one current deck and both immutable revisions after restart");
            var restoredVersion = store.Save(store.History.Single(r => r.Id == v1.Id).Deck);
            Check(store.Load(out _)[0].Cards.SequenceEqual(cards) && store.History[0].Id == restoredVersion.Id
                && restoredVersion.Id != v1.Id && store.History[1].SameContents(v2), "restore appends a third version");
            store.Hide(first.Name);
            Check(store.Load(out _).Single().Name == second.Name && store.History.Count(r => r.Deck.Name == first.Name) == 3,
                "hiding a deck leaves every revision accessible");
            store.Save(first);
            Check(store.Load(out _).Count == 2, "a new revision brings a hidden deck back");

            CloudHistory(root.FullName, store, v1, v2);
            LegacyFiles(Path.Combine(root.FullName, "legacy"), first);
            UnfinishedDecks(Path.Combine(root.FullName, "drafts"));
        }
        finally { root.Delete(true); }
    }

    private static void UnfinishedDecks(string folder)
    {
        const string red = "PF1_HERO_RED", green = "PF1_HERO_GREEN", blue = "PF1_HERO_BLUE";
        var store = new DeckStore(folder);
        var draft = new DeckDraft { TowerSkill = "draw" };
        store.Save(draft.Snapshot("未完成"));
        var empty = store.Load(out int skipped).Single();
        Check(!empty.Playable && empty.Heroes.Length == 0 && empty.Cards.Length == 0 && skipped == 0,
            "empty drafts are distinct from broken saves");

        draft.ChangeHero(0, red);
        draft.ChangeHero(1, green);
        draft.ChangeHero(2, blue);
        foreach (var id in GameMatch.DefaultHeroCards(green)) draft.Adjust(green, id, -1);
        draft.Adjust(red, "PF1_R01", -1);
        var saved = store.Save(draft.Snapshot(empty.Name));
        store = new DeckStore(folder);
        var deck = store.Load(out skipped).Single();
        Check(skipped == 0 && !deck.Playable && deck.Cards.Length == 19 && deck.Heroes.SequenceEqual([red, green, blue]) &&
            store.History[0].SameContents(saved) && !saved.SameContents(saved with { Deck = deck with { DraftHeroes = [red, blue, green] } }),
            "persist the position of a hero with zero cards and include it in revision identity");
        Reject<InvalidDataException>(() => new GameMatch(deck: deck.Cards));
        Reject<InvalidDataException>(() => new GameMatch(opponentDeck: deck.Cards));

        var restored = new DeckDraft(deck);
        Check(!restored.Ready && !restored.Changed && restored.Total(green) == 0 && restored.TowerSkill == "draw" &&
            restored.Copies("PF1_R01") == 1, "reopen a draft with its exact allocation");
        Reject<InvalidDataException>(() => restored.Build());
        restored.ChangeHero(1, null);
        restored.ChangeHero(2, green);
        Check(restored.Total(green) == 0, "a previously empty hero stays empty on rejoining");
        restored.Reset(green);
        restored.Adjust(red, "PF1_R01", 1);
        var completed = store.Save(restored.Snapshot(deck.Name));
        Check(completed.Deck.Playable && completed.Deck.Cards.SequenceEqual(GameMatch.BuildDeck(red, blue, green)) &&
            store.Load(out skipped).Single().Playable && skipped == 0 && store.History.Length == 3,
            "completing a draft produces a playable revision and keeps the drafts");

        foreach (var invalid in new[]
        {
            deck with { DraftHeroes = [red, red, blue] }, deck with { DraftHeroes = [red, "unknown", blue] },
            deck with { DraftHeroes = [red, green, blue, "PF1_HERO_BREACH"] }, deck with { DraftHeroes = [blue] },
            deck with { Cards = [null!] }, deck with { Cards = ["PF1_WOLF"] }, deck with { Cards = ["unknown"] },
            deck with { Cards = ["PF1_R01", "PF1_R01", "PF1_R01", "PF1_R01"] },
            deck with { Cards = [.. GameMatch.DefaultHeroCards(red), "PF1_R01"] },
            deck with { Cards = completed.Deck.Cards }
        })
            Reject<InvalidDataException>(() => store.Save(invalid));
    }

    private static void CloudHistory(string root, DeckStore guest, DeckRevision v1, DeckRevision v2)
    {
        string path = Path.Combine(root, "account");
        var account = new DeckStore(path, cloud: true);
        var saved = account.Save(v1.Deck);
        account = new(path, cloud: true);
        Check(account.Pending()?.Id == saved.Id && account.Load(out _).Single().Name == saved.Deck.Name && account.Cursor == 0,
            "pending account saves survive offline restart");
        var page = new DeckSyncPage(12, [v1, saved], true);
        string file = Directory.GetFiles(path, "*.json", SearchOption.AllDirectories).Single();
        byte[] bytes = File.ReadAllBytes(file);
        Check(account.Apply(page, saved) && !account.Apply(page, saved) && account.Pending() == null, "merged once after retry");
        Check(File.ReadAllBytes(file).SequenceEqual(bytes), "upload acknowledgement never moves or rewrites an in-flight save");
        account = new(path, cloud: true);
        Check(account.Cursor == 12 && account.Load(out _).Count == 1 && account.History.Length == 2 && account.Pending() == null,
            "cursor advances after durable download");
        var other = account.Save(v2.Deck);
        Check(account.Apply(new(19, [v2], true), other) && account.Pending() == null &&
            !account.Apply(new(20, [other], false), null), "upload acknowledged before its download page");
        Check(account.Load(out _).Count == 1 && account.History.Length == 4, "all versions merge across devices");
        Check(account.Import(guest) == 3 && account.Import(guest) == 0 && account.Pending() != null &&
            account.Load(out _).Count == 2 && account.History.Length == 7, "import visible guest history once");
        Reject<InvalidDataException>(() => account.Apply(new(21, [v1 with { Id = "../invalid" }], false), null));
        Check(account.Cursor == 20, "do not checkpoint failed downloads");
        Check(new DeckStore(Path.Combine(root, "other"), cloud: true).Load(out _).Count == 0 &&
            guest.Load(out _).Count == 2 && guest.History.Length == 6, "guest and account directories stay separate");
    }

    private static void LegacyFiles(string folder, SavedDeck first)
    {
        Directory.CreateDirectory(folder);
        var store = new DeckStore(folder);
        string path = Path.Combine(folder, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(first.Name))) + ".json");
        // A 3/1 split is legal even in files from an older release. Four is not.
        var legacy = (string[])first.Cards.Clone();
        legacy[2] = "PF1_R54";
        string saved = System.Text.Json.JsonSerializer.Serialize(new { name = first.Name, cards = legacy });
        File.WriteAllText(path, saved);
        var legacyDeck = store.Load(out int skipped).Single();
        Check(legacyDeck.Cards.SequenceEqual(legacy) && skipped == 0 && legacyDeck.TowerSkill == "shift",
            "missing skill defaults to shift without redistributing the existing split");
        string id = store.History.Single().Id;
        var next = store.Save(first);
        Check(store.Load(out skipped).Single().Cards.SequenceEqual(first.Cards) && store.History[1].Id == id &&
            File.ReadAllText(path) == saved, "saving over a legacy name retains the original file");
        legacy[3] = "PF1_R54";
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new { name = first.Name, cards = legacy }));
        Check(store.Load(out skipped).Count == 1 && skipped == 1, "skip incompatible deck");
        File.Copy(Path.Combine(folder, next.Id + ".json"), path, true);
        Check(store.Load(out skipped).Count == 1 && skipped == 1, "mismatched legacy file isolated");
        File.WriteAllText(path, "{");
        store.Save(first);
        Check(store.Load(out skipped).Count == 1 && skipped == 1 && File.ReadAllText(path) == "{" &&
            Directory.GetFiles(folder).Length == 3, "damaged file isolated, no overwrites or temp files");
    }

    private static void EditCopies()
    {
        const string red = "PF1_HERO_RED", blue = "PF1_HERO_BLUE", green = "PF1_HERO_GREEN", rhino = "PF1_HERO_BREACH";
        var draft = new DeckDraft();
        Check(!draft.Changed && !draft.Ready && draft.ChangeHero(0, red) && !draft.ChangeHero(1, red),
            "start empty and prevent duplicates");
        Check(draft.ChangeHero(1, green) && draft.ChangeHero(2, blue) && draft.Ready &&
            !draft.ChangeHero(3, rhino) && draft.Build().SequenceEqual(GameMatch.BuildDeck(red, green, blue)),
            "adding heroes fills all thirty cards");
        Check(draft.ChangeHero(1, blue) && GameMatch.DeckHeroes(draft.Build()).SequenceEqual([red, blue, green])
            && draft.ChangeHero(2, blue) && !draft.ChangeHero(1, green), "move a hero between opening and second round");
        Check(GameMatch.ExclusiveCards(red).SequenceEqual(["PF1_R01", "PF1_R07", "PF1_R27", "PF1_R02", "PF1_R17", "PF1_R26", "PF1_R03"]),
            "default order is cost then ID");
        draft.Adjust(red, "PF1_R03", 1);
        draft.Exchange(red, "PF1_R03", "PF1_B01");
        Check(!draft.Ready && draft.Total(red) == 11 && draft.Copies("PF1_R03") == 2 &&
            draft.CountError == (red, null, 1) && !draft.CanAdjust(red, "PF1_B01", 1),
            "a full group accepts an extra card but cannot take another hero's cards");
        Reject<InvalidDataException>(() => draft.Build());
        Reject<InvalidDataException>(() => draft.Snapshot("超出上限"));
        draft.Adjust(red, "PF1_R03", -1);
        draft.Exchange(red, "PF1_R07", "PF1_R02");
        draft.Exchange(red, "PF1_R07", "PF1_R01");
        Check(!draft.Ready && draft.Total(red) == 10 && draft.CountError == (red, "PF1_R07", 1) &&
            !draft.CanAdjust(red, "PF1_R02", -1), "a fourth copy is draft-only and counts cannot go negative");
        Reject<InvalidDataException>(() => draft.Build());
        Reject<InvalidDataException>(() => draft.Snapshot("同名超出上限"));
        draft.Exchange(red, "PF1_R01", "PF1_R07");
        Check(draft.Ready && draft.Copies("PF1_R07") == 3, "undo the fourth copy");
        draft.Adjust(red, "PF1_R17", -1);
        Check(!draft.Ready && draft.CountError == (red, null, -1), "a short group needs another card");
        draft.Adjust(blue, "PF1_B04", 1);
        Check(!draft.Ready && draft.Total(red) == 9 && draft.Total(blue) == 11 && draft.CountError == (blue, null, 1) &&
            draft.Heroes.Sum(draft.Total) == GameMatch.DeckSize, "thirty cards cannot mask unbalanced groups");
        Reject<InvalidDataException>(() => draft.Build());
        draft.Adjust(blue, "PF1_B04", -1);
        draft.Adjust(red, "PF1_R03", 1);
        draft.Exchange(red, "PF1_R03", "PF1_R01");
        Check(draft.Ready && draft.Copies("PF1_R03") == 3 && draft.Copies("PF1_R01") == 1, "manual and direct exchange");
        var custom = draft.Build().Reverse().ToArray();
        draft = new DeckDraft(custom);
        draft.Adjust(red, "PF1_R07", -1);
        draft.ChangeHero(0, rhino);
        Check(draft.Changed && !draft.Ready && draft.Total(red) == 9 && draft.Total(rhino) == 10,
            "replace only the chosen member");
        draft.ChangeHero(0, blue);
        draft.Adjust(red, "PF1_R07", 1);
        Check(!draft.Changed && draft.Build().SequenceEqual(custom), "undo restores original order and custom counts");
        draft.Reset(red);
        Check(draft.Changed && draft.Ready && GameMatch.ExclusiveCards(red).Select(draft.Copies)
            .SequenceEqual([2, 2, 2, 1, 1, 1, 1]), "reset one hero to the default distribution");
        draft.Exchange(red, "PF1_R01", "PF1_R17");
        Check(draft.Ready && !draft.Build().Contains("PF1_R17") && draft.Copies("PF1_R01") == 3,
            "custom builds can omit a card and take three of another");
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
