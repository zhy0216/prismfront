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
            store.Save(classic, false);
            var restored = new DeckDraft(store.Load(out skipped).Single().Cards);
            Check(skipped == 0 && restored.Ready && !restored.Changed && restored.Build().SequenceEqual(classic.Cards) &&
                restored.Copies("PF1_R26") == 0, "five-kind decks keep their counts and order without automatic upgrades");
            store.Delete(classic.Name);
            string[] cards = GameMatch.Presets.GetProperty("mixed").EnumerateArray().Select(c => c.GetString()!).ToArray();
            var first = new SavedDeck("../烈火:1", cards);
            var second = new SavedDeck("星光", cards.Reverse().ToArray(), "draw");
            Reject<InvalidDataException>(() => store.Save(second with { TowerSkill = "unknown" }, false));
            Reject<InvalidDataException>(() => store.Save(first with { Name = " " }, false));
            Reject<InvalidDataException>(() => store.Save(first with { Name = new('x', DeckStore.MaxNameLength + 1) }, false));
            store.Save(first, false);
            string path = Directory.GetFiles(folder).Single();
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-1));
            store.Save(second, false);
            var loaded = new DeckStore(folder).Load(out skipped);
            Check(loaded.Count == 2 && skipped == 0 && loaded[0].Name == second.Name && loaded[1].Name == first.Name
                && loaded[1].Cards.SequenceEqual(cards) && loaded[0].TowerSkill == "draw" && loaded[1].TowerSkill == "shift",
                "newest first, names, tower skills and card order preserved");

            var edited = first with { Cards = second.Cards };
            Reject<IOException>(() => store.Save(edited, false));
            Reject<InvalidDataException>(() => store.Save(first with { Cards = cards[1..] }, true));
            Check(store.Load(out _).Single(d => d.Name == first.Name).Cards.SequenceEqual(cards), "failed save kept original");
            store.Save(edited, true);
            Check(store.Load(out _).Single(d => d.Name == first.Name).Cards.SequenceEqual(edited.Cards), "overwrite");

            // A 3/1 split is legal even in files from an older release. Four is not.
            var legacy = (string[])cards.Clone();
            legacy[2] = "PF1_R11";
            File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new { name = first.Name, cards = legacy }));
            var legacyDeck = store.Load(out skipped).Single(d => d.Name == first.Name);
            Check(legacyDeck.Cards.SequenceEqual(legacy) && skipped == 0 && legacyDeck.TowerSkill == "shift",
                "missing skill defaults to shift without redistributing the existing split");
            legacy[3] = "PF1_R11";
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

    private static void EditCopies()
    {
        const string red = "PF1_HERO_RED", blue = "PF1_HERO_BLUE", green = "PF1_HERO_GREEN", falcon = "PF1_HERO_FALCON";
        var draft = new DeckDraft();
        Check(!draft.Changed && !draft.Ready && draft.ChangeHero(0, red) && !draft.ChangeHero(1, red),
            "start empty and prevent duplicates");
        Check(draft.ChangeHero(1, green) && draft.ChangeHero(2, blue) && draft.Ready &&
            !draft.ChangeHero(3, falcon) && draft.Build().SequenceEqual(GameMatch.BuildDeck(red, green, blue)),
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
        draft.Adjust(red, "PF1_R03", -1);
        draft.Exchange(red, "PF1_R07", "PF1_R02");
        draft.Exchange(red, "PF1_R07", "PF1_R01");
        Check(!draft.Ready && draft.Total(red) == 10 && draft.CountError == (red, "PF1_R07", 1) &&
            !draft.CanAdjust(red, "PF1_R02", -1), "a fourth copy is draft-only and counts cannot go negative");
        Reject<InvalidDataException>(() => draft.Build());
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
        draft.ChangeHero(0, falcon);
        Check(draft.Changed && !draft.Ready && draft.Total(red) == 9 && draft.Total(falcon) == 10,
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
