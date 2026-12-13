using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private IEnumerable<int> ExerciseBreakthrough()
    {
        while (Age < .5f) yield return 0;
        Click(352, 836);
        yield return 0;
        Check(CurrentDeck.Name == "破阵" && IsPreset, "expansion shortcut");
        Click(517, 772);
        yield return 0;
        Click(450, 72);
        while (Age < .5f) yield return 0;
        Check(_page == Page.Guide && _keywordGuide, "keyword guide");
        Capture("keywords");
        Click(1380, 74);
        yield return 0;
        Check(_page == Page.Match && Watching && LessonCaption != null, "play lesson from guide");
        Back();
        yield return 0;
        Click(352, 836);
        while (Age < .85f) yield return 0;
        Check(_page == Page.Gallery && _showExpansion, "expansion gallery");
        for (int i = 0; i < 3; i++)
        {
            Click(575 + i * 225, 160);
            yield return 0;
            Check(_hits.Count(h => h.Card is { Collectible: true, Breakthrough: true }) == 5,
                "all new collectibles visible for faction");
            Capture("gallery-" + Factions[i] + "-new");
            if (i == 1)
            {
                var wolf = _hits.Single(h => h.Card?.Id == "PF1_WOLF").Box.GetCenter();
                Click(wolf.X, wolf.Y);
                yield return 0;
                Check(_detail is { Hero: false, Collectible: false }, "inspect summoned token");
                Capture("pup-detail");
                Back();
                yield return 0;
            }
        }
        Click(285, 72);
        yield return 0;
        Check(!_showExpansion && _hits.Any(h => h.Card?.Id == "PF1_HERO_BLUE"), "browse base collection");
        Back();
        yield return 0;
        Click(230, 664);
        while (Age < .5f) yield return 0;
        Check(_page == Page.DeckEditor && _showExpansion, "edit expansion preset");
        Capture("deck-breakthrough");
        Click(563, 170);
        yield return 0;
        Check(!_hits.Any(h => h.Card?.Id == "PF1_WOLF"), "tokens cannot be added");
        Click(1280, 345);
        yield return 0;
        Click(280, 72);
        yield return 0;
        Click(130, 340);
        yield return 0;
        Check(_editCards.Contains("PF1_G01") && _editCards.Count == 30 &&
            _hits.Any(h => h.Card is { Breakthrough: true } && h.Box.Position.X > 1100),
            "combine collections with the whole deck still visible");
        GameMatch.ValidateDeck(_editCards);
        Back();
        yield return 0;
        Click(940, 570);
        yield return 0;

        // Seed 7001 gives P1 the vanguard and Divided Tides, P2 the pack spell.
        Click(242, 510);
        while (Age < .8f) yield return 0;
        Check(_mode == "hotseat" && Required == 2, "start breakthrough");
        Click(101, 766, Lane(true, 0).GetCenter());
        yield return 0;
        Click(389, 766, Lane(true, 8).GetCenter());
        yield return 0;
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        yield return 0;
        Click(101, 766, Lane(true, 0).GetCenter());
        yield return 0;
        Click(245, 766, Lane(true, 8).GetCenter());
        yield return 0;
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        while (Busy) yield return 0;
        yield return 0;

        Vector2 Held(string key) => _hits.Single(h => h.Source > 0 && h.Card?.Id == key).Box.GetCenter();
        var horse = Held("PF1_R12");
        Click(horse.X, horse.Y, Lane(true, 4).GetCenter());
        while (Busy) yield return 0;
        yield return 0;
        Check(_quick && !_handover && Seat == 0 && CanPass, "quick retains the same hotseat");
        Capture("quick");
        var spell = Held("PF1_B15");
        Click(spell.X, spell.Y);
        while (Busy) yield return 0;
        yield return 0;
        Check(MyPrompt && BranchChoices().Select(c => c.Key).SequenceEqual(["draw", "guard"]), "spell branch buttons");
        var draw = BranchChoices().First().Box.GetCenter();
        var guard = BranchChoices().Last().Box.GetCenter();
        int hero = (int)View["slots"]![0]![0]!;
        _GuiInput(new InputEventMouseMotion { Position = draw });
        yield return 0;
        Check(_forecast!.Fallen.Contains(hero), "draw branch leaves hero exposed");
        _GuiInput(new InputEventMouseMotion { Position = guard });
        yield return 0;
        Check(!_forecast!.Fallen.Contains(hero), "guard branch saves hero");
        Capture("branch");
        Click(guard.X, guard.Y);
        yield return 0;
        Check(_handover && Seat == 1 && (int)Entity(hero)["armorLeft"]! == 2, "apply spell branch and hand over");
        Click(800, 575);
        while (Busy) yield return 0;
        yield return 0;
        var pack = Held("PF1_G17");
        _GuiInput(new InputEventMouseMotion { Position = pack });
        for (int i = 0; i < 10; i++) yield return 0;
        Check(_forecast!.Summons.Values.Select(s => s.Slot).SequenceEqual([1, 2]), "hover untargeted summon");
        Capture("pack-preview");
        Click(pack.X, pack.Y);
        yield return 0;
        Check(Zone(1, "board").Count(id => Face(id).Id == "PF1_WOLF") == 2 && _handover, "pack on board");
        Click(800, 575);
        while (Busy) yield return 0;
        yield return 0;
        Capture("pack-arrived");
        Go(Page.Home);
    }

    private IEnumerable<int> ExerciseCombatCues()
    {
        var game = new GameMatch("breakthrough");
        _mode = "pve";
        void Step(int side, JsonObject intent)
        {
            var batch = game.Submit(side, intent);
            Check(batch.Ok, batch.Reason);
            Receive(game.View(0), game.Legal(0), 0, game.ProjectEvents(0, batch.Events));
        }
        void Deploy(int seat, int first, int firstSlot, int second, int secondSlot) =>
            Step(seat, new() { ["t"] = "deploy", ["picks"] = new JsonArray(
                new JsonObject { ["hero"] = first, ["slot"] = firstSlot },
                new JsonObject { ["hero"] = second, ["slot"] = secondSlot }) });
        void Place(int side, string code, int slot)
        {
            var unit = game.Create(side, "PF1_" + code, "hand");
            Check(game.Move(unit.Id, "board", slot), "place " + code);
            game.Effects.Refresh(game);
            game.Effects.Play(game, unit.Id);
        }
        Deploy(0, 63, 3, 64, 7);
        Deploy(1, 66, 8, 68, 6);
        Advance(3);
        Place(0, "G14", 2);
        Place(0, "G13", 6);
        Place(1, "B12", 0);
        Place(1, "R13", 4);
        Place(0, "R14", 4);
        Place(0, "R12", 5);
        game.EventLog.Clear();
        Step(0, new() { ["t"] = "pass" });
        while (Age < .65f) yield return 0;
        yield return 0;
        Check(_forecast!.Attacks.Sum(l => l.Overflow) == 7 && _forecast.Fallen.Contains(_forecast.Summons.Single().Key),
            "forecast summoned casualty and three attackers on one feeble guard");
        Capture("taunt");
        Step(1, new() { ["t"] = "pass" });
        var wolf = _cues.Single(c => c.Kind == "unit_summoned");
        var strike = _cues.First(c => c.Kind == "struck");
        var armor = _cues.First(c => c.Kind == "armor_absorbed");
        var spill = _cues.First(c => c.Kind == "overflow");
        Check(wolf.End < strike.Begin && _cues.Any(c => c.Label == "穿刺" && c.Id == wolf.Id && c.Begin < strike.Begin)
            && armor.Begin <= spill.Begin, "combat cues follow trigger order");
        Advance(wolf.End + .1f);
        yield return 0;
        Capture("piercing");
        Advance(armor.Begin - _elapsed + .07f);
        yield return 0;
        Check((int)DisplayUnit(armor.Id)["armorLeft"]! == 0, "show spent armor before round refresh");
        Capture("armor");
        Advance(spill.Begin - _elapsed + .14f);
        yield return 0;
        Capture("overflow");
        Advance(4);
        Go(Page.Home);
    }
}
