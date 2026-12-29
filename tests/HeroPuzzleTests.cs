using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private static void VerifyHeroPuzzles(CardLibrary cards, HeroPuzzle[] challenges)
    {
        var local = new StoryProgress(10, 1 << 29 | 1);
        var legacy = new JsonObject { ["cleared"] = 10, ["puzzles"] = 5 };
        Check(RankedProtocol.TryStoryProgress(legacy, out var remote) && remote.Merge(local.ForServer(false)) == remote &&
            local.Merge(remote).Puzzles == (1 << 29 | 5) && local.Merge(remote).ForServer(false) == remote,
            "collect an older server's classic wins without losing hero progress or causing a sync loop");
        var all = new StoryProgress(10, RankedProtocol.PuzzleMask);
        Check(RankedProtocol.TryStoryProgress(all.ToPacket(), out var complete) && complete == all,
            "all thirty wins round-trip through the split save fields");
        var featured = new HashSet<string>();
        foreach (var challenge in challenges)
        {
            var positions = challenge.Positions;
            Check(challenge.Brief.Length is > 0 and <= 18 && challenge.Clue.Length is > 0 and <= 112 &&
                cards.All.ContainsKey(challenge.Cover) &&
                challenge.Puzzle.Hand.Length == 0 && challenge.Heroes.Length == 0 && challenge.Puzzle.Deck == null &&
                positions.Length == 3 && positions.Select(p => p.Lane).SequenceEqual(positions.Select(p => p.Lane).Distinct().Order()) &&
                positions.SelectMany(p => p.Offers).Select(o => o.Hero).Distinct().Count() == 12,
                $"{challenge.Title} has three different positions and twelve candidates");
            int[] order = positions.SelectMany(p => p.Draws ?? []).Order().ToArray();
            Check(order.SequenceEqual(Enumerable.Range(1, order.Length)), "fixed draw numbers form a continuous sequence");
            foreach (var p in positions)
            {
                Check(p.Lane is >= 1 and <= 7 && p.Offers.Length == 4 && p.Suggested is >= 1 and <= 4,
                    $"{challenge.Title} valid lane and suggestion");
                foreach (var offer in p.Offers)
                {
                    Check(cards.Heroes.ContainsKey(offer.Hero) && offer.Hand.Length > 0 &&
                        (offer.Deck?.Length ?? 0) == (p.Draws?.Length ?? 0) &&
                        offer.Hand.Concat(offer.Deck ?? []).All(c => cards.Get(c).HeroId == offer.Hero) &&
                        p.Health is not <= 0 && !(p.Health > GameMatch.Definitions[offer.Hero].Stats.Health),
                        $"{offer.Hero} offers only its own cards and can start on this lane");
                }
            }
            featured.UnionWith(challenge.Assemble(challenge.SuggestedPicks).Heroes);
            for (int i = 0; i < 64; ++i)
            {
                int[] picks = [i / 16, i / 4 % 4, i % 4];
                var lineup = challenge.Assemble(picks);
                Check(lineup.Puzzle.Targets == challenge.Puzzle.Targets,
                    $"{challenge.Title} lineup {i} keeps the objectives shown before picking heroes");
                var offers = positions.Select((p, col) => p.Offers[picks[col]]).ToArray();
                var run = new StoryRun(lineup.Puzzle);
                var game = run.Game;
                Check(lineup.Heroes.SequenceEqual(offers.Select(o => o.Hero)) &&
                    game.Zones["p0:hand"].Select(id => game.Entities[id].CardId).SequenceEqual(offers.SelectMany(o => o.Hand)) &&
                    game.Entities.Values.All(u => u.Slot == null || !u.IsDead), $"{lineup.Title} lineup {i} gets the displayed hand");
                for (int j = 0; j < positions.Length; ++j)
                {
                    var post = positions[j];
                    var unit = game.Entities[game.Slots[0][post.Lane - 1]!.Value];
                    Check(unit.CardId == offers[j].Hero && unit.IsStunned == post.Stunned &&
                        (post.Health == null || unit.CurrentHealth == post.Health), $"starting stats for {unit.CardId}");
                    foreach (var (draw, card) in (post.Draws ?? []).Zip(offers[j].Deck ?? []))
                        Check(game.Entities[game.Zones["p0:deck"][draw - 1]].CardId == card, $"draw {draw} belongs to {unit.CardId}");
                }
                Check(run.Submit(new() { ["t"] = "pass" }).Ok && Equals(game.Winner, 1), $"{lineup.Title} lineup {i} requires play");
            }
        }
        Check(featured.SetEquals(cards.Heroes.Keys), "all heroes feature in at least one winning lineup");
    }

    private void ClickOffer(int column, int row)
    {
        var point = OfferBox(column, row).Position + new Vector2(55, 55);
        Click(point.X, point.Y);
    }

    private IEnumerable<int> ChooseLineup(int[] picks)
    {
        for (int i = 0; i < picks.Length; ++i)
        {
            if (_puzzlePicks[i] != picks[i]) ClickOffer(i, picks[i]);
            yield return 0;
        }
        Check(LineupReady && _puzzlePicks.SequenceEqual(picks), "select three heroes");
        var hand = Challenge.Positions.SelectMany((p, i) => p.Offers[picks[i]].Hand).ToArray();
        ClickBox(LineupStart);
        yield return 0;
        while (Busy || _pending.Count > 0) yield return 0;
        Check(StoryBattle && Zone(Seat, "hand").Select(id => Face(id).Id).SequenceEqual(hand),
            "the chosen cards are actually dealt");
    }

    private IEnumerable<int> ExerciseLineupControls()
    {
        void Press(Key key) => _Input(new InputEventKey { Keycode = key, Pressed = true });
        Click(766, 66);
        yield return 0;
        Check(HeroCatalogue && _puzzleIndex == 20, "select the hero catalogue before solving any fixed puzzles");
        Capture("hero-map");
        Press(Key.Right);
        Press(Key.Down);
        yield return 0;
        Check(_puzzleIndex == 23, "move through the second grid by keyboard");
        ClickBox(PuzzleTile(29));
        yield return 0;
        Click(1248, 819);
        while (Age < .45f) yield return 0;
        Check(_page == Page.PuzzleLineup && _puzzleIndex == 29, "read the hardest puzzle before picking");
        Capture("hero-lineup");
        Press(Key.Enter);
        ClickBox(LineupStart);
        yield return 0;
        Check(_page == Page.PuzzleLineup && _session.Story == null, "an incomplete lineup cannot start");
        var offer = Challenge.Positions[0].Offers[0];
        _GuiInput(new InputEventMouseMotion { Position = OfferBox(0, 3).Position + new Vector2(70, 55) });
        float started = _clock;
        while (_clock - started < .35f) yield return 0;
        var neighbor = OfferBox(0, 2).Position + new Vector2(70, 55);
        Check(_popover?.Contains(neighbor) == true, "a hero tooltip opens above the bottom row");
        Capture("hero-tooltip");
        _GuiInput(new InputEventMouseMotion { Position = neighbor });
        ClickOffer(0, 2);
        yield return 0;
        Check(_puzzlePicks[0] == 2, "move to the next choice even when covered by the last tooltip");
        ClickOffer(0, 2);
        yield return 0;
        var firstDraw = _hits.First(h => h.Card?.Id == offer.Deck![0]);
        ClickBox(firstDraw.Box);
        yield return 0;
        Check(_detail?.Id == offer.Deck![0] && _puzzlePicks[0] == -1, "inspect a draw without making a selection");
        Capture("hero-card");
        Press(Key.Escape);
        yield return 0;
        Click(199, 395);
        yield return 0;
        Check(_detail?.Id == offer.Hero && _detailPreview?.CardId == offer.Hero && _puzzlePicks[0] == -1,
            "inspect a candidate's skills and actual initial stats");
        Press(Key.Escape);
        yield return 0;
        Press(Key.H);
        yield return 0;
        Check(_lineupHint == 1 && _puzzlePicks.All(i => i < 0), "a clue keeps the suggested lineup hidden");
        Capture("hero-clue");
        Click(665, 586);
        yield return 0;
        Press(Key.Key1);
        Check(_lineupHint == 2 && _puzzlePicks.All(i => i < 0), "view a reference lineup without committing");
        Click(665, 586);
        yield return 0;
        Check(_lineupHint == 0 && _puzzlePicks.SequenceEqual(Challenge.SuggestedPicks), "apply a suggestion on request");
        ClickOffer(0, _puzzlePicks[0]);
        yield return 0;
        Check(!LineupReady && _puzzlePicks[0] == -1, "toggle a pick off");
        Press(Key.Key1);
        Press(Key.Right);
        Press(Key.Key2);
        Press(Key.Right);
        Press(Key.Key3);
        yield return 0;
        int[] custom = [0, 1, 2];
        Check(_puzzlePicks.SequenceEqual(custom), "keyboard picks replace individual heroes");
        Capture("hero-custom");
        Press(Key.Enter);
        yield return 0;
        while (Age < .76f || Busy || _pending.Count > 0) yield return 0;
        var expected = Challenge.Assemble(custom);
        Check(StoryBattle && Level.Heroes.SequenceEqual(expected.Heroes) &&
            Zone(Seat, "hand").Select(id => Face(id).Id).SequenceEqual(expected.Puzzle.Hand), "play a custom lineup");
        var initial = View.DeepClone();
        Press(Key.D);
        yield return 0;
        Check(_battlePanel == BattlePanel.Decks && _hits.Where(h => h.Card != null).Select(h => h.Card!.Id)
            .SequenceEqual(expected.Puzzle.Deck!), "custom lineup changes all draws");
        Press(Key.D);
        yield return 0;
        ClickBox(PassButton);
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        Check((int?)View["winner"] == 1 && _storyProgress.SolvedCount == 0, "no credit for choosing heroes");
        Click(905, 582);
        yield return 0;
        Check(JsonNode.DeepEquals(initial, View), "retry preserves the chosen roster and cards");
        Press(Key.H);
        yield return 0;
        Click(660, 586);
        yield return 0;
        Click(660, 586);
        yield return 0;
        Check(_storyHint == 2 && _battlePanel == BattlePanel.StoryHint, "hints include a reference roster");
        Capture("hero-route");
        Click(660, 586);
        yield return 0;
        Check(_page == Page.PuzzleLineup && _puzzlePicks.SequenceEqual(custom) && _session.Story == null,
            "change heroes from the solution without overwriting the player's own picks");
        Press(Key.Enter);
        yield return 0;
        Press(Key.Escape);
        yield return 0;
        Click(683, 582);
        yield return 0;
        Check(_page == Page.PuzzleLineup && _puzzlePicks.SequenceEqual(custom), "change heroes from pause");
        Press(Key.Escape);
        yield return 0;
        Check(_page == Page.Puzzles && _puzzleIndex == 29, "return to the current puzzle tile");
        Press(Key.Tab);
        yield return 0;
        Check(!HeroCatalogue && _puzzleIndex == 0, "switch back to the fixed puzzles");
    }

    private IEnumerable<int> AlternateVictory()
    {
        Click(683, 582);
        yield return 0;
        Check(_page == Page.PuzzleLineup && LineupReady, "experiment with a different roster after winning");
        foreach (int frame in ChooseLineup([1, 2, 1])) yield return frame;
        StoryMove[] alternative = [new("G11", 3, -3), new("G75", 5), new("G26", 6), new("HERO_SPRING", 7),
            new("G23", 2), new("G10", 3), new("HERO_DUEL", 3), new("G25")];
        foreach (var move in alternative)
            foreach (int frame in PlayStoryMove(move)) yield return frame;
        if (View["winner"] == null) ClickBox(PassButton);
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        Check((int?)View["winner"] == 0, "puzzle 25 accepts a different roster, different cards and a different solution");
    }
}
