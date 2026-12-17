using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class MatchSession
{
    // Put a local test session in a specific position, then go through the
    // normal projection, input, authority, and animation paths for every click.
    internal void ArrangeUiTest(Action<GameMatch> arrange)
    {
        if (SaveResults || _mode != "hotseat" || _authority == null) throw new InvalidOperationException();
        arrange(_authority.Game);
        _authority.Game.EventLog.Clear();
        _authority.Begin();
    }
}

public partial class Front
{
    private IEnumerable<int> ExerciseDeckTracker()
    {
        void Press(Key key) => _Input(new InputEventKey { Keycode = key, Pressed = true });
        while (Age < .5f) yield return 0;
        var before = View.DeepClone();
        ClickBox(DeploymentFill);
        yield return 0;
        var draft = _draft.ToArray();
        Click(230, 832);
        yield return 0;
        Check(_battlePanel == BattlePanel.Decks && !Active && !CanConfirmDeployment && _hits.All(h => h.Source == 0),
            "my deck button opens a read-only tracker");
        Capture("deck-tracker");
        foreach (bool mine in new[] { true, false })
        {
            var deck = View["deckLists"]![mine ? Seat : 1 - Seat]!;
            var hits = _hits.Where(h => h.Card != null && (h.Box.GetCenter().X < 800) == mine).ToArray();
            Check(hits.Where(h => h.Card!.Hero).Select(h => h.Card!.Id).SequenceEqual(deck["heroes"]!.AsArray().Select(id => (string)id!)) &&
                hits.Where(h => h.Card!.Collectible).Select(h => h.Card!.Id).SequenceEqual(deck["cards"]!.AsObject().Select(pair => pair.Key)) &&
                hits.All(h => At(h.Box.GetCenter()) == h && ScreenRect.Encloses(h.Box)), "each hero and card is reachable");
        }
        Press(Key.Space);
        var hero = _hits.First(h => h.Card?.Hero == true);
        _GuiInput(new InputEventMouseMotion { Position = hero.Box.GetCenter() });
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover?.Box.Position.X >= 800, "hero tooltip leaves the linked cards visible");
        Capture("tracker-hero");
        var last = _hits.Last(h => h.Card?.Collectible == true);
        _GuiInput(new InputEventMouseMotion { Position = last.Box.GetCenter() });
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover != null && ScreenRect.Encloses(_popover.Box) && !_popover.Box.Intersects(last.Box),
            "the last tracker row has a readable tooltip");
        Capture("tracker-hover");
        ClickBox(last.Box);
        yield return 0;
        Check(_detail == last.Card && _detailUnit == 0, "inspect the printed card in the opposing deck");
        Press(Key.Escape);
        yield return 0;
        Check(_detail == null && _battlePanel == BattlePanel.Decks, "return from card detail to the tracker");
        Click(80, 450);
        yield return 0;
        Check(!BattleModal && CanConfirmDeployment && _draft.SequenceEqual(draft) && JsonNode.DeepEquals(before, View),
            "closing the tracker preserves the draft and never commits the deployment");
        Click(1196, 59);
        yield return 0;
        Check(_battlePanel == BattlePanel.Decks, "the other deck opens the same tracker");
        Press(Key.D);
        yield return 0;
        Check(!BattleModal, "D closes the tracker");
    }

    // The same fourth-round position as plan-docs/battle-demo.js, using live PF1 rules.
    private static void TwilightPosition(GameMatch game)
    {
        while (game.Round < 4 || game.Phase == "deploy")
        {
            int seat = MatchBot.Actor(game);
            var step = MatchBot.Fallback(game.View(seat), game.Legal(seat));
            Check(game.Submit(seat, step).Ok, "reach the fourth action phase");
        }
        for (int side = 0; side < 2; side++)
        {
            game.Players[side].CrystalCap = 8;
            game.Players[side].Crystals = side == 0 ? 6 : 2;
            game.Entities[game.Players[side].BaseId].Damage = side == 0 ? 8 : 12;
            foreach (var id in game.Zones[$"p{side}:hand"].ToArray()) game.Move(id, "deck");
            foreach (var id in game.Zones[$"p{side}:board"].ToArray()) game.Move(id, "graveyard");
            foreach (var id in game.Zones[$"p{side}:fountain"].ToArray()) game.Move(id, "graveyard");
            var deck = game.Zones[$"p{side}:deck"];
            while (deck.Count > 19) game.Move(deck[0], "graveyard");
        }
        foreach (string card in new[] { "B25", "R25", "G23", "B23", "G25", "R09" }) game.Create(0, "PF1_" + card, "hand");
        for (int i = 0; i < 4; i++) game.Create(1, "PF1_R01", "hand");
        Entity Place(int seat, string key, int lane)
        {
            var unit = game.Create(seat, "PF1_" + key, "hand");
            Check(game.Move(unit.Id, "board", lane), key);
            return unit;
        }
        Place(1, "R02", 1);
        Place(1, "HERO_BRIAR", 2);
        Place(1, "HERO_RED", 4);
        Place(1, "HERO_VOID", 6);
        var guard = Place(1, "G07", 7);
        Place(0, "G23", 1);
        Place(0, "HERO_SPRING", 3).Damage = 2;
        Place(0, "HERO_FROST", 4);
        Place(0, "R23", 6);
        Place(0, "HERO_SUN", 8);
        game.Effects.RefreshStats();
        game.Effects.Play(guard.Id);
    }

    private IEnumerable<int> ExerciseTwilight()
    {
        void Hover(Vector2 p) => _GuiInput(new InputEventMouseMotion { Position = p });
        void Press(Key key) => _Input(new InputEventKey { Keycode = key, Pressed = true });
        void Tap(Vector2 p) => Click(p.X, p.Y);
        void Select(string name) => Tap(Held("PF1_" + name));
        Start("hotseat");
        _session.ArrangeUiTest(TwilightPosition);
        Hover(Vector2.Zero);
        while (Age < .7f) yield return 0;
        Check(!ShowPrediction && _forecast!.BaseDamage.SequenceEqual([6, 8]) && _forecast.Fallen.Count == 3 &&
            _forecast.Fallen.Contains((int)View["slots"]![0]![4]!),
            "twilight starting board with forecasts hidden");
        Capture("twilight");
        var before = View.DeepClone();
        Press(Key.P);
        yield return 0;
        Check(ShowPrediction, "P pins forecast");
        Capture("twilight-forecast");
        Tap(PreviewButton.GetCenter());
        yield return 0;
        Check(!ShowPrediction, "switch unpins forecast");
        Hover(PassButton.GetCenter());
        yield return 0;
        Check(ShowPrediction && !_previewOn, "pass hover forces preview");
        var skill = SkillBox(Lane(true, 3)).GetCenter();
        Hover(Held("PF1_R25"));
        for (int i = 0; i < 7; i++) yield return 0;
        Check(_hoveredCard != 0 && At(skill) is { Skill: true }, "raised art never steals a hero skill click");
        Hover(skill);
        yield return 0;
        Check(_hoveredCard == 0 && At(skill) is { Skill: true }, "hand folds away over the skill bar");
        Check(_popover != null && _keywords.Any(k => k.Word == "冷却"), "skill hover exposes cooldown rules");
        Hover(Vector2.Zero);
        yield return 0;
        var enemy = Lane(false, 2).GetCenter();
        Hover(enemy);
        for (int i = 0; i < 9; i++) yield return 0;
        var heroPanel = _popover!.Box;
        Hover(new(enemy.X, heroPanel.Position.Y - 5));
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover?.Box == heroPanel, "cross the gap to a unit popover slowly");
        Hover(_keywords.First(k => k.Word == "反伤").Box.GetCenter());
        yield return 0;
        Check(_keyword?.Word == "反伤" && _popover?.Box == heroPanel, "read a passive in the unit popover");
        Capture("unit-keyword");
        var cold = Held("PF1_B25");
        Hover(cold);
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_hoveredCard == At(cold)?.Source && !ShowPrediction, "focus the edge of the fan");
        Capture("twilight-hand");
        var handPanel = _popover!.Box;
        var quick = _keywords.Single(k => k.Word == "快速施法").Box.GetCenter();
        for (int i = 1; i <= 12; i++)
        {
            Hover(cold.Lerp(quick, i / 12f));
            yield return 0;
            Check(_popover?.Box == handPanel, "move diagonally from the fan across a unit to the popover");
        }
        Check(_keyword?.Word == "快速施法" && _hoveredCard == At(cold)?.Source, "read a keyword without folding the fan");
        var stun = _keywords.First(k => k.Word == "晕眩").Box.GetCenter();
        Hover(stun);
        yield return 0;
        Check(_keyword?.Word == "晕眩" && _keyword.Rule.Contains("无法解锁同色手牌"),
            "switch keywords and explain the hand restriction in the same panel");
        Capture("hand-keyword");
        Tap(stun);
        yield return 0;
        Check(!Choosing && _detail == null && _popover?.Box == handPanel, "reading does not select the unit below");
        Hover(Vector2.Zero);
        yield return 0;
        Check(_popover == null && _keyword == null, "leaving closes both panels");
        Tap(cold);
        Hover(enemy);
        yield return 0;
        Check(MyPrompt && ShowPrediction && _forecast!.BaseDamage.SequenceEqual([3, 9]) &&
            View["pendingInput"] == null && JsonNode.DeepEquals(View, before), "aiming a spell is local");
        Capture("twilight-target");
        Press(Key.Space);
        yield return 0;
        Check(MyPrompt && JsonNode.DeepEquals(View, before), "space never passes during aiming");
        Press(Key.D);
        yield return 0;
        Check(_battlePanel == BattlePanel.Decks && !ShowPrediction, "D opens the tracker over a local target choice");
        Press(Key.P);
        Press(Key.Escape);
        yield return 0;
        Check(MyPrompt && !_previewOn && JsonNode.DeepEquals(View, before), "tracker preserves aiming and blocks preview shortcuts");
        Tap(MenuButton.GetCenter());
        yield return 0;
        Check(_confirm && !Active, "menu takes priority over local targeting");
        Press(Key.Escape);
        yield return 0;
        Check(!_confirm && MyPrompt, "resume aiming after closing menu");
        Tap(PassButton.GetCenter());
        yield return 0;
        Check(!MyPrompt && !Choosing && JsonNode.DeepEquals(View, before), "cancel from the action button");
        Select("G25");
        yield return 0;
        Check(GroupSpell && Zone(Seat, "board").Count(Target) == 2 &&
            Zone(Seat, "board").All(id => Target(id) == !Face(id).Hero), "highlight only the two friendly minions");
        Hover(PassButton.GetCenter());
        yield return 0;
        Capture("twilight-group");
        Press(Key.Escape);
        yield return 0;
        Select("R09");
        yield return 0;
        Check(Zone(Seat, "board").All(id => Target(id) == Face(id).Hero), "only friendly heroes can lead the assault");
        Tap(Lane(true, 8).GetCenter());
        Hover(enemy);
        yield return 0;
        Check(!Target(1) && !Target(2) && Zone(1, "board").All(Target) && ShowPrediction &&
            _forecast!.BeforeCombat.Any(e => (string?)e["name"] == "struck"), "the hero can strike enemies across lanes");
        Capture("twilight-assault");
        Press(Key.Escape);
        yield return 0;
        BeginDrag(cold, enemy);
        yield return 0;
        Check(_drag && ShowPrediction && _forecast!.BaseDamage[0] == 3, "drag spells use the same predictions");
        Release();
        while (Busy) yield return 0;
        yield return 0;
        Check(_quick && Seat == 0 && CanPass && _plannedSpell == null && (int)View["players"]![0]!["crystals"]! == 6 &&
            (bool)Entity((int)View["slots"]![1]![2]!)["flags"]!["stunned"]!, "commit a dragged quick spell exactly once");
        Tap(LogButton.GetCenter());
        yield return 0;
        Check(_battlePanel == BattlePanel.History && !Active && _history.Count == 2 && _history[1].Title.Contains("冰泉") && _history[0].Card?.Id == "PF1_B25" &&
            _history[0].Detail.Contains("荆棘女爵"),
            "history records one public play and one refund");
        Press(Key.Space);
        Press(Key.Escape);
        yield return 0;
        Check(!BattleModal && CanPass, "modal blocks keyboard actions");
        Select("G25");
        yield return 0;
        Tap(PassButton.GetCenter());
        Check(_handover && (int)View["players"]![0]!["crystals"]! == 3, "confirm a whole-row spell");
        yield return 0;
        Tap(new(800, 575));
        while (Busy) yield return 0;
        yield return 0;
        Check(_history.Count == 3 && _history.All(row => row.Seat != Seat), "history follows the active seat");
        Go(Page.Home);
        yield return 0;

        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            TwilightPosition(game);
            game.Players[0].Crystals = game.Players[0].CrystalCap = 10;
            foreach (var id in game.Zones["p0:deck"].Take(8).ToArray()) game.Move(id, "hand");
            game.Create(0, "PF1_B01", "hand");
        });
        Hover(Vector2.Zero);
        while (Age < .7f) yield return 0;
        var fan = _hits.Where(h => h.Hand).ToArray();
        Check(fan.Length == 15 && fan.All(hit =>
        {
            var edge = hit.Box.GetCenter() + (Vector2.Left * 63).Rotated(hit.Rotation);
            return At(edge) == hit && edge.X > 315 && edge.X < TowerButton.Position.X;
        }), "each card has a reachable edge even with fifteen in hand");
        Capture("twilight-full-hand");
        before = View.DeepClone();
        var swap = fan[^1].Box.GetCenter();
        var left = Lane(true, 1).GetCenter();
        var right = Lane(true, 6).GetCenter();
        int first = (int)View["slots"]![0]![1]!, second = (int)View["slots"]![0]![6]!;
        Tap(swap);
        yield return 0;
        Tap(left);
        Hover(right);
        yield return 0;
        Check(MyPrompt && !Target(first) && Target(second) && ShowPrediction &&
            _forecast!.BeforeCombat.Count(e => (string?)e["name"] == "unit_moved") == 2,
            "preview a two-target spell after the first choice");
        Capture("twilight-swap");
        Press(Key.Escape);
        yield return 0;
        Check(!MyPrompt && _history.Count == 0 && JsonNode.DeepEquals(before, View), "cancel a partial swap");
        Tap(swap);
        yield return 0;
        Tap(left);
        yield return 0;
        Tap(right);
        while (Busy || _pending.Count > 0) yield return 0;
        Check(!_handover && Seat == 0 && CanPass && _plannedSpell == null && (int)View["seq"]! == (int)before["seq"]! + 3 &&
            (int)View["players"]![0]!["crystals"]! == 10 && (int)View["slots"]![0]![6]! == first &&
            (int)View["slots"]![0]![1]! == second && _history.Count == 2 && _history[1].Title.Contains("冰泉") && _history[0].Detail.Contains('→'),
            "one play plus two responses swap both allies, charge once and restore only one crystal");
        Go(Page.Home);
        yield return 0;

        // Keep the caster's perspective even after the opponent gets priority.
        _mode = "pve";
        var game = new GameMatch();
        TwilightPosition(game);
        int recall = game.Create(0, "PF1_B16", "hand").Id;
        int provost = game.Create(0, "PF1_B19", "hand").Id;
        int ally = game.Slots[0][1]!.Value, rival = game.Slots[1][1]!.Value;
        int hero = game.Slots[0][3]!.Value, wolf = game.Create(0, "PF1_WOLF", "hand").Id;
        game.Move(wolf, "board", 5);
        game.Entities[rival].BaseFlags.Add(UnitFlag.Silenced);
        game.Effects.RefreshStats();
        game.EventLog.Clear();
        Receive(game.View(0), game.Legal(0), 0, []);
        void Step(JsonObject intent)
        {
            var result = game.Submit(0, intent);
            Check(result.Ok, result.Reason);
            Receive(game.View(0), game.Legal(0), 0, game.ProjectEvents(0, result.Events));
        }
        Step(new() { ["t"] = "play_card", ["card"] = recall });
        Advance(2);
        foreach (var (id, label) in new[] { (hero, "下轮归队"), (wolf, "消散"), (ally, "弹开·回手") })
        {
            Hover(Lane(true, (int)Entity(id)["slot"]!).GetCenter());
            yield return 0;
            Check(ShowPrediction && _previewLabels[id].Any(l => l.Text == label) &&
                !_forecast!.Fallen.Contains(id) && _forecast.Resources[0].Drawn == 1,
                $"bounce preview distinguishes {label} from death and drawing");
        }
        Step(new() { ["t"] = "respond", ["chosen"] = ally });
        Check(Returning(ally) && _cues.Count(c => c.Kind == "card_drawn") == 1 &&
            _history.Single(item => item.Card?.Id == "PF1_B16").Detail.Contains("弹开·回手"), "one public return and one separate draw");
        Advance(.18f);
        yield return 0;
        Advance(2);
        Check(!Returning(ally) && Zone(0, "hand").Contains(ally), "returned ally joins the hand");
        Step(new() { ["t"] = "play_card", ["card"] = provost, ["slot"] = 1 });
        Advance(.42f);
        yield return 0;
        Check(Returning(rival) && Entity(rival) == null && _history[^1].Detail.Contains("弹开·回手"),
            "animate a public opponent leaving for a hidden hand");
        Go(Page.Home);
        yield return 0;
    }

    private IEnumerable<int> ExerciseHistory()
    {
        Click(1077, 294);
        yield return 0;
        Check(_battlePanel == BattlePanel.History && _historyTop == LastHistoryPage && _historyTop > 0 &&
            _history.Any(h => h.Title == "战斗结算"), "open the completed match at its last action");
        Capture("twilight-log");
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = new(800, 450) });
        yield return 0;
        Check(_historyTop == LastHistoryPage - 1, "wheel scrolls one history item");
        Click(655, 741);
        yield return 0;
        Check(_historyTop == Math.Max(0, LastHistoryPage - 1 - HistoryRows), "previous history page");
        Back();
        yield return 0;
        Check(!BattleModal && View["winner"] != null && _page == Page.Match, "close history to return to result");
    }
}
