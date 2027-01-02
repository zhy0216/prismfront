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

    // A fourth-round position on the standard board, using live PF1 rules.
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
        foreach (string card in new[] { "B25", "R39", "G23", "B23", "G25", "R54" }) game.Create(0, "PF1_" + card, "hand");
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
        var guard = Place(1, "G07", 5);
        Place(0, "G23", 1);
        Place(0, "HERO_SPRING", 3).Damage = 2;
        Place(0, "HERO_FROST", 4);
        Place(0, "R03", 6);
        Place(0, "HERO_LIONESS", 0);
        game.Effects.RefreshStats();
        game.Effects.Play(guard.Id);
    }

    private IEnumerable<int> ExerciseUnitStatuses(bool fullSpeed = false)
    {
        var game = new GameMatch(opponentTowerSkill: "purify");
        TwilightPosition(game);
        int AtSlot(int side, int lane) => game.Slots[side][lane]!.Value;
        Entity Place(int seat, string key, int lane)
        {
            if (game.Slots[seat][lane] is int occupant) game.Move(occupant, "graveyard");
            var unit = game.Create(seat, "PF1_" + key, "hand");
            Check(game.Move(unit.Id, "board", lane), key);
            game.Effects.Play(unit.Id);
            return unit;
        }
        int target = AtSlot(1, 2), shield = AtSlot(1, 5), frost = AtSlot(0, 4);
        game.Move(shield, "board", 0);
        var storm = Place(1, "HERO_TEMPEST", 4).Id;
        game.Entities[storm].PassiveUses = 2;
        game.Entities[storm].PassiveCooldown = 1;
        var hunter = Place(0, "HERO_LIONESS", 3);
        Place(0, "B19", 6);
        Place(0, "WOLF", 0);
        Place(0, "G51", 5);
        var guard = Place(1, "G05", 5);
        guard.Enchantments.Add(new(GameMatch.EnchantmentDefinitions["PF1_FEEBLE_ENCH"], guard.Id));
        game.Effects.RefreshStats();
        game.EventLog.Clear();
        int seat = Arg("seat") == "1" ? 1 : 0;
        var frames = new List<ReplayFrame>();
        void Frame(string caption, params JsonObject[] actions)
        {
            var events = new JsonArray();
            foreach (var action in actions)
            {
                var result = game.Submit((int?)game.PendingInput?["player"] ?? game.Priority, action);
                Check(result.Ok, result.Reason);
                foreach (var e in result.Events) events.Add(e!.DeepClone());
            }
            frames.Add(new(game.View(seat), game.Legal(seat), game.ProjectEvents(seat, events), caption));
        }
        int cold = game.Zones["p0:hand"].Single(id => game.Entities[id].CardId == "PF1_B25");
        Check(game.Submit(0, new() { ["t"] = "use_skill", ["hero"] = hunter.Id, ["chosen"] = target }).Ok &&
            game.Submit(1, new() { ["t"] = "pass" }).Ok, "gain quickstrike and put the hunter's skill on cooldown");
        Frame("金盾抵挡一次伤害，紫色锁链表示沉默。第 6 格的擎天古木同时嘲讽和虚弱。");
        Frame("寒星命中棘冠亡后。星环表示晕眩，冰泉也随之触发。",
            new() { ["t"] = "play_card", ["card"] = cold }, new() { ["t"] = "respond", ["chosen"] = target });
        Frame("净化解除了晕眩。出击时，绯影猎姬的快攻会先结算。",
            new() { ["t"] = "pass" }, new() { ["t"] = "tower_skill", ["skill"] = "purify", ["unit"] = target });
        Frame("幼狼打破圣盾。新一轮开始，临时效果消失，沉默和蓄雷值保留。",
            new() { ["t"] = "pass" }, new() { ["t"] = "pass" });
        Watch(new Recording("statuses", "战场状态", frames), seat);
        _paused = true;
        _previewOn = false;
        void Hover(Vector2 p) => _GuiInput(new InputEventMouseMotion { Position = p });
        Hover(Vector2.Zero);
        StatusMark[] Marks(int id) => UnitMarks(Face(id), DisplayUnit(id)).ToArray();
        bool Has(int id, Glyph icon) => Marks(id).Any(m => m.Symbol == icon);
        Check(Marks(guard.Id).Select(m => m.Symbol).SequenceEqual([Glyph.Taunt, Glyph.Feeble]) &&
            Has(hunter.Id, Glyph.Quickstrike) && Has(hunter.Id, Glyph.Hunt), "separate marks for stacked conditions");
        Check(Marks(frost).Single().Aim == new Vector2(1, seat == 0 ? -1 : 1), "diagonal points toward the opposing row");
        while (Age < (fullSpeed ? 2.8f : .2f)) yield return 0;
        CheckSkillIcons();
        Capture("statuses");
        NextStep();
        Check(!Has(target, Glyph.Stun) && DisplayUnit(frost)["passiveCooldown"] == null && (int)DisplayUnit(storm)["passiveUses"]! == 2,
            "status and refund wait for spell contact");
        if (!fullSpeed) Advance(3);
        while (Busy) yield return 0;
        yield return 0; // Rebuild the hit areas after skipping the cast.
        Check(Has(target, Glyph.Stun) && (int?)DisplayUnit(frost)["passiveCooldown"] == 1 &&
            _hits.Any(h => h.Unit == storm && h.Skill?.Name == "蓄雷" && h.Click == null) &&
            _hits.Any(h => h.Unit == frost && h.Skill?.Name == "冰泉" && h.Click == null) &&
            PassiveStatus("蓄雷", DisplayUnit(storm)).Contains("冷却 1 轮"),
            "stun, refund and lightning cooldown are visible");
        if (fullSpeed) while (_elapsed < 2.6f) yield return 0;
        Capture("statuses-stun");
        var lane = Lane(seat == 1, 5);
        Hover(lane.Position + MarkCenters[0]);
        float until = _clock + (fullSpeed ? 1.05f : .3f);
        while (_clock < until) yield return 0;
        Check(_popover is { } panel && !panel.Box.Intersects(lane) && _keywords.Any(k => k.Word == "嘲讽") &&
            _keywords.Any(k => k.Word == "虚弱") && At(_pointer)?.Unit == guard.Id && _hoveredStatus == Glyph.Taunt,
            "marks share the card hit and explain both effects");
        Hover(lane.Position + MarkCenters[1]);
        yield return 0;
        Check(_hoveredStatus == Glyph.Feeble && _popover != null, "each badge highlights its own rule without closing the panel");
        Capture("statuses-help");
        if (fullSpeed) while (_clock < until + .8f) yield return 0;
        Hover(Vector2.Zero);
        NextStep();
        if (!fullSpeed) Advance(2);
        while (Busy || fullSpeed && _elapsed < 2.5f) yield return 0;
        Check(!Has(target, Glyph.Stun) && Has(shield, Glyph.DivineShield), "purify removes only the affected status");
        NextStep();
        float contact = _cues.Single(c => c.Id == shield && c.Kind == "shield_broken").Begin;
        Check(Has(shield, Glyph.DivineShield), "ward survives until contact");
        if (!fullSpeed) Advance(contact);
        while (_elapsed < contact) yield return 0;
        Check(!Has(shield, Glyph.DivineShield), "ward disappears on the blocked hit");
        if (!fullSpeed) Advance(5);
        while (Busy || fullSpeed && _elapsed < _duration + 1.5f) yield return 0;
        Check(!Has(hunter.Id, Glyph.Quickstrike) && Has(hunter.Id, Glyph.Hunt) && DisplayUnit(frost)["passiveCooldown"] == null &&
            PassiveStatus("蓄雷", DisplayUnit(storm)).Contains("下次 2 伤") && JsonNode.DeepEquals(View, game.View(seat)),
            "a new round readies lightning with the accumulated damage");
        Go(Page.Home);
    }

    private IEnumerable<int> ExerciseMinionReplacement()
    {
        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            TwilightPosition(game);
            foreach (int i in Enumerable.Range(0, game.Slots[0].Length).Where(i => game.Slots[0][i] == null))
                game.Move(game.Create(0, "PF1_BUD", "hand").Id, "board", i);
            game.Create(0, "PF1_R78", "hand");
            game.Create(0, "PF1_R12", "hand");
            game.Create(0, "PF1_R44", "hand");
            game.Effects.RefreshStats();
        });
        while (Age < .7f) yield return 0;
        var heroLane = Lane(true, 3);
        int spring = (int)View["slots"]![0]![3]!;
        BeginDrag(Held("PF1_R78"), heroLane.GetCenter());
        yield return 0;
        Check(Accepts(3) && ShowPrediction && Hint().Contains("原英雄回泉") && ForecastSlot(spring) == null &&
            !_forecast!.Fallen.Contains(spring) && _forecast.BeforeCombat.Any(e =>
                (int?)e["target"] == spring && (string?)e["destination"] == "fountain"),
            "a full row offers a hero slot and forecasts its return to the fountain");
        Capture("minion-over-hero");
        Release();
        Check((string?)Entity(spring)["zone"] == "p0:fountain" && DeploymentFace(spring).Health == 5 &&
            _history[^1].Detail.Contains("长春花母下轮归队") &&
            _cues.Single(c => c.Kind == "unit_bounced").Begin < _cues.Single(c => c.Kind == "unit_summoned").Begin,
            "the hero keeps wounds and leaves before the new minion arrives");
        while (Busy) yield return 0;
        yield return 0;
        var lane = Lane(true, 5);
        int bud = (int)View["slots"]![0]![5]!;
        BeginDrag(Held("PF1_R12"), lane.GetCenter());
        yield return 0;
        int rider = _selected;
        Check(Accepts(5) && Accepts(4) && Hint().Contains("英雄回泉") && ShowPrediction && _forecast!.Fallen.Contains(bud) &&
            ForecastSlot(bud) == null && ForecastSlot(rider) == lane && _previewLabels[bud].Single().Text == "破坏",
            "drag over a full row without marking the new minion as dead");
        Capture("minion-replace");
        Release();
        Check((int)View["slots"]![0]![5]! == rider && _history[^1].Detail.Contains("破坏灵芽") &&
            _cues.Single(c => c.Kind == "unit_died").Begin < _cues.Single(c => c.Kind == "unit_summoned").Begin,
            "the outgoing token shatters before the quick minion arrives");
        while (Busy) yield return 0;
        yield return 0;
        var hand = Held("PF1_R44");
        Click(hand.X, hand.Y);
        _GuiInput(new InputEventMouseMotion { Position = lane.GetCenter() });
        yield return 0;
        int eagle = _selected;
        Check(ShowPrediction && Hint() == "选择要吞噬的己方单位" && ForecastSlot(rider) == null &&
            _previewLabels[rider].Single().Text == "吞噬" &&
            (int)_forecast!.PreviewUnits[eagle]["tags"]!["atk"]! == 5 && _forecast.Resources[0].Drawn == 1,
            "click placement previews the devoured stats and blue draw");
        Capture("minion-devour");
        ClickBox(lane);
        Check(_handover && Prompt == null && (int)View["slots"]![0]![5]! == eagle &&
            _history[^1].Detail.Contains($"吞噬{Face(rider).Name}") && _history[^1].Title.Contains("蓝援") &&
            _cues.Single(c => c.Kind == "destroyed").Label == "吞噬" && _cues.Single(c => c.Kind == "buffed").Label == "+3/+3",
            "one click devours the occupant without another prompt");
        Go(Page.Home);
        yield return 0;
    }

    private IEnumerable<int> ExerciseFerry()
    {
        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            TwilightPosition(game);
            foreach (string zone in new[] { "p0:hand", "p0:board" })
                foreach (int id in game.Zones[zone].ToArray()) game.Move(id, "graveyard");
            foreach (var (code, at) in new[] { ("HERO_CHARIOT", 0), ("HERO_FERRY", 3), ("G75", 4), ("BUD", 6) })
                Check(game.Move(game.Create(0, "PF1_" + code, "hand").Id, "board", at), code);
            game.Create(0, "PF1_G78", "hand");
            game.Create(0, "PF1_R71", "hand");
            game.Effects.RefreshStats();
        });
        while (Age < .7f) yield return 0;
        var spell = Held("PF1_G78");
        Click(spell.X, spell.Y);
        yield return 0;
        foreach (var (at, destination) in new[] { (6, "graveyard"), (4, "hand") })
        {
            int previous = (int)View["slots"]![0]![at]!;
            _GuiInput(new InputEventMouseMotion { Position = Lane(true, at).GetCenter() });
            yield return 0;
            Check(ShowPrediction && _summonReplacements.Values.Single() == (previous, destination) &&
                ForecastSlot(previous) == null && !_forecast!.Fallen.Contains(previous),
                "return to shore distinguishes disappearing tokens and returning soldiers");
        }
        Capture("return-to-shore");
        Back();
        yield return 0;
        int scout = (int)View["slots"]![0]![4]!;
        BeginDrag(Held("PF1_R71"), Lane(true, 4).GetCenter());
        yield return 0;
        Check(ShowPrediction && Hint().Contains("换防就绪") && !_forecast!.Fallen.Contains(scout) &&
            _forecast.BeforeCombat.Any(e => (string?)e["name"] == "unit_bounced" && (int?)e["target"] == scout),
            "placing a minion forecasts the ferryman's first return");
        Capture("ferry-replace");
        Release();
        Check(_handover && _history.Any(entry => entry.Title.Contains("换防") && entry.Detail.Contains("苇舟斥候回手")) &&
            _cues.Single(c => c.Kind == "unit_bounced").Begin < _cues.Single(c => c.Kind == "unit_summoned").Begin,
            "the return is logged and animated before the new minion enters");
        Go(Page.Home);
        yield return 0;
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
        foreach (bool mine in new[] { false, true })
        {
            var box = Nexus(mine);
            int id = (int)View["players"]![mine ? Seat : 1 - Seat]!["baseId"]!;
            Check(box.GetCenter().X == ScreenRect.GetCenter().X && ScreenRect.Encloses(box.Grow(6)) &&
                Site(id) == box.GetCenter(), "base health, target frame and impact share the center line");
        }
        CheckSkillIcons();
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
        var expensive = _hits.Single(h => h.Hand && h.Card?.Id == "PF1_B23");
        Hover(expensive.Box.GetCenter());
        for (int i = 0; i < 9; i++) yield return 0;
        Check(expensive.Source == 0 && _popover != null && !ShowPrediction && CardBlockReason(_hoveredCard).Contains("还差 1 点"),
            "an unaffordable card explains how much more mana is needed");
        var skill = _hits.Single(h => h.Slot == 3 && h.Skill?.IsActive == true).Box.GetCenter();
        Check(!_popover!.Contains(skill), "hand help leaves the skill above it accessible");
        Capture("hand-low-mana");
        var claw = _hits.Single(h => h.Hand && h.Card?.Id == "PF1_R39");
        Check(claw.Source == 0, "no wounded enemy for claw");
        Hover(claw.Box.GetCenter());
        for (int i = 0; i < 7; i++) yield return 0;
        Check(_hoveredCard != 0 && At(skill) is { Skill.IsActive: true }, "raised art never steals a hero skill click");
        Hover(skill);
        yield return 0;
        Check(_hoveredCard == 0 && At(skill) is { Skill.IsActive: true }, "hand folds away over the skill icon");
        Check(_popover != null && _keywords.Any(k => k.Word == "冷却"), "skill hover exposes cooldown rules");
        Hover(Vector2.Zero);
        yield return 0;
        var enemy = Lane(false, 2).GetCenter();
        Hover(enemy);
        for (int i = 0; i < 9; i++) yield return 0;
        var heroPanel = _popover!.Box;
        Check(!heroPanel.Grow(10).HasPoint(skill), "opponent help leaves the next skill accessible");
        Hover(new(heroPanel.Position.X - 5, enemy.Y));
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
        Check(MyPrompt && ShowPrediction && _forecast!.BaseDamage.SequenceEqual([3, 8]) &&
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
        var growth = Held("PF1_G25");
        Hover(growth);
        for (int i = 0; i < 9; i++) yield return 0;
        Check(ShowPrediction && !Choosing && _forecast!.GroupTargets.Length == 2 &&
            _forecast.GroupTargets.All(id => !Face(id).Hero && (int)Entity(id)["owner"]! == Seat &&
                !_popover!.Box.Intersects(ForecastSlot(id)!.Value)), "preview both friendly minions without covering them");
        Capture("twilight-group");
        BeginDrag(growth, Lane(false, 5).GetCenter());
        yield return 0;
        Check(InstantSpellSelected && !MyPrompt && ShowPrediction && _forecast!.GroupTargets.Length == 2,
            "a group drag does not select a target");
        Hover(growth);
        Release();
        yield return 0;
        Check(!Choosing && JsonNode.DeepEquals(before, View), "returning a group spell to the hand cancels the drag");
        Click(growth.X, growth.Y, MenuButton.GetCenter());
        yield return 0;
        Check(!Choosing && !BattleModal && JsonNode.DeepEquals(before, View), "releasing over the toolbar cannot cast a spell");
        Select("R54");
        yield return 0;
        Check(Zone(Seat, "board").All(id => Target(id) == Face(id).Hero), "only friendly heroes can lead the assault");
        Tap(Lane(true, 0).GetCenter());
        yield return 0;
        Tap(Lane(true, 3).GetCenter());
        Check((int?)Prompt?["firstTarget"] == (int)View["slots"]![0]![0]! && HoveredSpellWarning()?.Message.Contains("敌军") == true &&
            JsonNode.DeepEquals(before, View), "a wrong second target keeps the first hero and spends nothing");
        Hover(enemy);
        yield return 0;
        Check(!Target(1) && !Target(2) && Zone(1, "board").All(Target) && ShowPrediction && HoveredSpellWarning() == null &&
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
            _history[0].Detail.Contains("棘冠亡后"),
            "history records one public play and one refund");
        Hover(new(613, 441));
        for (int i = 0; i < 9; i++) yield return 0;
        Check(At(_pointer) is { Card.Id: "PF1_B25" } play && _popover is { } spellHelp &&
            ScreenRect.Encloses(spellHelp.Box) && spellHelp.Box.Position.X > play.Box.End.X,
            "hover the spell portrait without covering the history");
        Hover(_keywords.Single(k => k.Word == "快速施法").Box.GetCenter());
        yield return 0;
        Check(_keyword?.Word == "快速施法" && At(_pointer)?.Card == _history[0].Card, "read a spell keyword from history");
        Capture("history-keyword");
        Hover(new(742, 493));
        for (int i = 0; i < 9; i++) yield return 0;
        Check(At(_pointer) is { Card.Id: "PF1_HERO_FROST", DetailUnit: 0 } && _popover != null &&
            _keywords.Any(k => k.Word == "冷却"), "hover the next action's title to read the hero's printed skills");
        Capture("history-hero");
        Press(Key.Space);
        Press(Key.Escape);
        yield return 0;
        Check(!BattleModal && CanPass, "modal blocks keyboard actions");
        int seq = (int)View["seq"]!;
        Select("G25");
        Check(_handover && !Choosing && View["pendingInput"] == null && (int)View["seq"]! == seq + 1 &&
            (int)View["players"]![0]!["crystals"]! == 3, "one click plays a whole-row spell exactly once");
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
        var home = Nexus(true);
        Check(At(home.Position) == null && At(new(home.GetCenter().X, home.Position.Y)) == null &&
            At(new(home.End.X, home.Position.Y)) == null, "the full hand leaves the base unobstructed");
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
        game.Entities[ally].Damage = 1;
        game.Move(rival, "board", 3);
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
        yield return 0;
        var returned = _hits.Single(h => h.HandId == ally);
        Check(_hits.Count(h => h.Hand && h.Card?.Id == returned.Card!.Id) == 2 &&
            UnitHealth(returned.Card!, Entity(returned.DetailUnit)) == 2,
            "the wounded doe can be distinguished from the untouched copy in hand");
        _GuiInput(new InputEventMouseButton
        {
            Position = returned.Box.GetCenter(), ButtonIndex = MouseButton.Right, Pressed = true
        });
        Check(_detailUnit == ally && _detail == returned.Card, "inspect the returned card with its remaining health");
        while (Age < PageFade) yield return 0;
        yield return 0;
        Capture("returned-minion");
        Back();
        Step(new() { ["t"] = "play_card", ["card"] = provost, ["slot"] = 3 });
        Advance(_cues.Single(c => c.Kind == "unit_bounced" && c.Id == rival).Begin + .12f);
        yield return 0;
        Check(Returning(rival) && Entity(rival) == null && _history[^1].Detail.Contains("长春花母下轮归队") &&
            _history[^1].Detail.Contains("弹开·回手"),
            "record both the replaced hero returning to the fountain and the opponent leaving for a hidden hand");
        Go(Page.Home);
        yield return 0;
        foreach (int step in ExerciseForecastPositions()) yield return step;
    }

    private IEnumerable<int> ExerciseForecastPositions()
    {
        string[] swaps = ["B01", "B27", "R49"];
        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            TwilightPosition(game);
            foreach (string zone in new[] { "p0:hand", "p0:board", "p1:board" })
                foreach (int id in game.Zones[zone].ToArray()) game.Move(id, "graveyard");
            void Place(int seat, string code, int slot) =>
                Check(game.Move(game.Create(seat, "PF1_" + code, "hand").Id, "board", slot), code);
            Place(0, "G03", 1);
            Place(0, "R43", 2);
            Place(0, "HERO_BLUE", 3);
            Place(0, "HERO_RIDER", 4);
            Place(0, "HERO_GREEN", 6);
            Place(1, "HERO_MOON", 0);
            Place(1, "HERO_RED", 1);
            Place(1, "G14", 5);
            foreach (string code in swaps.Concat(["B05", "R45", "B26", "R66"]))
                game.Create(0, "PF1_" + code, "hand");
            game.Effects.RefreshStats();
        });
        while (Age < .7f) yield return 0;
        int behemoth = (int)View["slots"]![0]![1]!, courier = (int)View["slots"]![0]![2]!;
        foreach (string code in swaps)
        {
            var spell = Held("PF1_" + code);
            Click(spell.X, spell.Y);
            yield return 0;
            ClickBox(Lane(true, 1));
            _GuiInput(new InputEventMouseMotion { Position = Lane(true, 2).GetCenter() });
            yield return 0;
            Check(AimingSpell && ShowPrediction && PreviewCards().Contains((courier, Lane(true, 1))) &&
                PreviewCards().Contains((behemoth, Lane(true, 2))) && _forecast!.Fallen.Contains(courier) &&
                !_forecast.Fallen.Contains(behemoth) && ForecastSlot(courier) == Lane(true, 1),
                $"{code} shows the casualty on the swapped portrait");
            if (code == "R49") Capture("forecast-swap");
            Back();
            yield return 0;
        }
        var erase = Held("PF1_B05");
        Click(erase.X, erase.Y);
        int caller = (int)View["slots"]![1]![0]!;
        _GuiInput(new InputEventMouseMotion { Position = Lane(false, 0).GetCenter() });
        yield return 0;
        Check(ShowPrediction && _forecast!.Fallen.Contains(caller) && _forecast.Summons.Count == 0 &&
            _summonReplacements.Count == 0 && ForecastSlot(caller) == Lane(false, 0),
            "the casualty marker stays on the slain caller and the matriarch waits until next round");
        Capture("forecast-vacancy");
        Back();
        yield return 0;
        var charge = Held("PF1_R45");
        Click(charge.X, charge.Y);
        _GuiInput(new InputEventMouseMotion { Position = Lane(true, 4).GetCenter() });
        yield return 0;
        Check(AimingSpell && ShowPrediction && _forecast!.Attacks.Any(a =>
                a is { Seat: 0, Slot: 4, Amount: 8 }) && _forecast.Resources[0].Drawn == 0,
            "charge previews four additional attack on the chosen hero");
        Back();
        yield return 0;
        int mother = (int)View["slots"]![1]![5]!;
        foreach (var (code, slot, label) in new[] { ("B26", 4, "左移 1 格"), ("R66", 6, "右移 1 格") })
        {
            BeginDrag(Held("PF1_" + code), Lane(true, 5).GetCenter());
            yield return 0;
            Check(ShowPrediction && _forecast!.Landing == 5 && ForecastSlot(mother) == Lane(false, slot) &&
                LandingLabel(Face(_selected).Id, slot - 5) == label, $"preview {code} displacing the opposing minion");
            Back();
            yield return 0;
        }
        Check(LandingLabel("PF1_B06", -1) == "跃迁", "moving to the first empty slot is a jump even one lane away");
        Go(Page.Home);
        yield return 0;
    }

    private IEnumerable<int> ExerciseSpellWarnings()
    {
        void Tap(Vector2 point) => Click(point.X, point.Y);
        void Press(Key key) => _Input(new InputEventKey { Keycode = key, Pressed = true });
        void Hover(Vector2 point) => _GuiInput(new InputEventMouseMotion { Position = point });
        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            TwilightPosition(game);
            game.Move(game.Slots[0][4]!.Value, "graveyard");
            game.Move(game.Create(0, "PF1_HERO_BLUE", "hand").Id, "board", 4);
            foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "deck");
            foreach (string key in new[] { "R17", "B25", "B13", "B08", "R40", "G18", "B54", "B20" })
                game.Create(0, "PF1_" + key, "hand");
            game.Create(1, "PF1_R17", "hand");
            game.Move(game.Slots[1][6]!.Value, "fountain");
            game.Effects.RefreshStats();
        });
        Hover(Vector2.Zero);
        while (Age < .7f) yield return 0;
        var before = View.DeepClone();
        var enemy = Lane(false, 2).GetCenter();
        var ally = Lane(true, 0).GetCenter();
        int hero = (int)View["slots"]![0]![0]!;
        Tap(Held("PF1_G18"));
        yield return 0;
        int empty = (int)Prompt!["options"]!.AsArray().Last()!;
        Hover(Lane(true, empty).GetCenter());
        yield return 0;
        Check(SelectingSlot && ShowPrediction && _completePrediction && _forecast!.GroupTargets.Length == 0 &&
            _forecast.Summons.Single().Value.Slot == empty, "preview the chosen sprout lane without a group buff");
        Back();
        yield return 0;
        Check(!Choosing && JsonNode.DeepEquals(before, View), "cancel the sprout without paying");
        Hover(Held("PF1_B54"));
        yield return 0;
        Check(ShowPrediction && _forecast!.Resources[Seat].Drawn == 2 && _forecast.GroupTargets.ToHashSet().SetEquals(Zone(1, "board")) &&
            _forecast.BeforeCombat.Any(e => (bool?)e["piercing"] == true && (int?)e["amount"] == 3),
            "a draw followed by a piercing wave highlights all enemies");
        var wipe = _hits.Single(h => h.Hand && h.Card?.Id == "PF1_B20");
        Hover(wipe.Box.GetCenter());
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover != null && wipe.Source == 0 && !ShowPrediction && CardBlockReason(_hoveredCard).Contains("目标"),
            "a selective group spell stays disabled with no silenced enemies");
        Capture("spell-no-target");
        Tap(wipe.Box.GetCenter());
        yield return 0;
        Check(!Choosing && _notice.Contains("目标") && JsonNode.DeepEquals(before, View), "an empty group cannot spend mana");
        var buff = Held("PF1_R17");
        Click(buff.X, buff.Y, enemy);
        yield return 0;
        Check(AimingSpell && !_drag && _notice == "" && Target(hero) && HoveredSpellWarning() is { } invalid &&
            invalid.Message.Contains("敌方") && invalid.Message.Contains("友方英雄") &&
            JsonNode.DeepEquals(before, View), "dropping a buff on an enemy explains the legal side and keeps aiming");
        Capture("spell-wrong-side");
        Tap(Nexus(false).GetCenter());
        yield return 0;
        Check(AimingSpell && HoveredSpellWarning()?.Message.Contains("敌方基地") == true && JsonNode.DeepEquals(before, View),
            "clicking the enemy base keeps the buff in hand");
        Tap(Lane(true, 1).GetCenter());
        yield return 0;
        Check(AimingSpell && HoveredSpellWarning()?.Message.Contains("友方英雄") == true, "a friendly minion is not a hero");
        Tap(Held("PF1_B25"));
        yield return 0;
        Hover(PortraitBox(false, 0, 1).GetCenter());
        yield return 0;
        Check(AimingSpell && At(_pointer)?.Unit == Zone(1, "fountain").Single() && HoveredSpellWarning() == null,
            "the portrait of a resting hero is not mistaken for a base");
        Tap(ally);
        yield return 0;
        Check(AimingSpell && HoveredSpellWarning() is { } warning && warning.Message.Contains("己方") &&
            warning.Message.Contains("敌军") && !Target(hero),
            "targeted damage warns on a friendly click");
        Tap(Nexus(true).GetCenter());
        yield return 0;
        Check(AimingSpell && HoveredSpellWarning()?.Message.Contains("己方基地") == true && JsonNode.DeepEquals(before, View),
            "clicking my own base also preserves the choice");
        var cold = Held("PF1_B25");
        Click(cold.X, cold.Y, Nexus(true).GetCenter());
        yield return 0;
        Check(AimingSpell && JsonNode.DeepEquals(before, View) && _history.Count == 0, "no action on an illegal base drop");

        // A friendly target taking damage requires a confirmation.
        Tap(Held("PF1_R40"));
        yield return 0;
        Tap(ally);
        yield return 0;
        Check(_spellWarning?.Message.Contains("透甲伤害") == true &&
            !Active && _plannedSpell == null && JsonNode.DeepEquals(before, View), "warning stays local");
        Capture("spell-damage-warning");
        Press(Key.Space);
        Press(Key.D);
        Press(Key.P);
        Check(_spellWarning != null && !_previewOn && _battlePanel == BattlePanel.None, "warning blocks board shortcuts");
        Press(Key.Escape);
        yield return 0;
        Check(AimingSpell && JsonNode.DeepEquals(before, View), "escape returns to the same spell for free");
        Tap(ally);
        yield return 0;
        _session.ArrangeUiTest(_ => { });
        yield return 0;
        Check(_spellWarning == null && !Choosing && JsonNode.DeepEquals(before, View), "a snapshot discards unconfirmed choices");

        // Feeble is implemented as an enchantment, but is harmful to the enemy.
        var feeble = Held("PF1_B13");
        Click(feeble.X, feeble.Y, enemy);
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        Check(_spellWarning == null && !Choosing && CanPass && (int)View["seq"]! == (int)before["seq"]! + 2,
            "a debuff and damage on an enemy commit without a warning");
        before = View.DeepClone();
        var pact = Held("PF1_R40");
        BeginDrag(pact, ally);
        yield return 0;
        Check(ShowPrediction && !BattleModal && HoveredSpellWarning()?.Target == hero, "preview friendly damage before dropping");
        Capture("spell-friendly-preview");
        Release();
        yield return 0;
        Check(_spellWarning?.Message.Contains("绯影猎姬") == true && _spellWarning.Message.Contains("1 点透甲伤害") &&
            JsonNode.DeepEquals(before, View), "mixed buff and self-damage requires confirmation before payment");
        Capture("spell-friendly-damage");
        Click(667, 596);
        yield return 0;
        Check(AimingSpell && Target(hero) && JsonNode.DeepEquals(before, View), "reselect preserves the hand and mana");
        var corner = Lane(true, 4).End - new Vector2(18, 22);
        Tap(corner);
        yield return 0;
        Tap(corner);
        yield return 0;
        Check(_spellWarning != null && JsonNode.DeepEquals(before, View), "a double click on a unit cannot confirm the warning");
        Press(Key.Escape);
        yield return 0;
        Tap(ally);
        yield return 0;
        Click(933, 596);
        while (Busy && !_handover) yield return 0;
        Check(_handover && _spellWarning == null && _plannedSpell == null && (int)View["seq"]! == (int)before["seq"]! + 2 &&
            (int)Entity(hero)["damage"]! == 1 && (int)View["players"]![0]!["crystals"]! == (int)before["players"]![0]!["crystals"]! - 1 &&
            _history.Count(h => h.Card?.Id == "PF1_R40") == 1, "confirm submits exactly one play and one response");
        // Switch perspectives and correct an invalid buff without picking the card again.
        yield return 0;
        Click(800, 575);
        while (Busy) yield return 0;
        yield return 0;
        Tap(Held("PF1_R17"));
        yield return 0;
        Tap(Lane(false, 0).GetCenter());
        yield return 0;
        Check(Seat == 1 && AimingSpell && HoveredSpellWarning()?.Message.Contains("敌方") == true,
            "the second seat sees the same warning for the first player's hero");
        Tap(Lane(true, 4).GetCenter());
        while (Busy && !_handover) yield return 0;
        Check(_handover && _spellWarning == null && (int)View["players"]![1]!["crystals"]! == 0 &&
            _history.Count(h => h.Card?.Id == "PF1_R17") == 1, "correcting the target casts a friendly buff immediately");
        Go(Page.Home);
        yield return 0;
    }

    private IEnumerable<int> ExerciseSynergyChoices()
    {
        void Tap(Vector2 point) => Click(point.X, point.Y);
        void Hover(Vector2 point) => _GuiInput(new InputEventMouseMotion { Position = point });
        int AtLane(int i) => (int)View["slots"]![0]![i]!;
        void Arrange(GameMatch game)
        {
            TwilightPosition(game);
            game.Players[0].Crystals = 8;
            game.Move(game.Slots[0][0]!.Value, "board", 2);
            game.Move(game.Slots[0][4]!.Value, "graveyard");
            game.Move(game.Create(0, "PF1_HERO_BLUE", "hand").Id, "board", 4);
            foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "deck");
            foreach (string key in new[] { "G18", "B06", "R37" }) game.Create(0, "PF1_" + key, "hand");
            game.Effects.RefreshStats();
        }
        Start("hotseat");
        _session.ArrangeUiTest(Arrange);
        while (Age < .7f) yield return 0;
        Tap(Held("PF1_G18"));
        yield return 0;
        Tap(Lane(true, 5).GetCenter());
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        Check(CanPass && Face(AtLane(5)).Id == "PF1_BUD" && (int)View["players"]![0]!["crystals"]! == 6 &&
            _history.Last(h => h.Card?.Id == "PF1_G18").Detail.Contains("第 6 格"),
            "the chosen slot is submitted and the quick spell retains priority");
        int bud = AtLane(5), walker = AtLane(4);
        BeginDrag(Held("PF1_B06"), Lane(true, 5).GetCenter());
        yield return 0;
        var planned = GameMatch.Predict(View, _selected, 5, choice: walker)!;
        Check(!ShowPrediction && Hint().Contains("破坏小兵") && planned.Fallen.Contains(bud),
            "the apprentice can replace a bud without previewing the bud's attack while awaiting a choice");
        Release();
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        Check(MyPrompt && Target(walker) && Target(AtLane(5)) && !Target(bud) && !Target((int)View["slots"]![1]![4]!),
            "the apprentice may move a hero or itself, excluding the replaced minion");
        Hover(Lane(true, 4).GetCenter());
        yield return 0;
        Check(ShowPrediction && (int)_forecast!.PreviewUnits[walker]["slot"]! == 0 &&
            _forecast.Summons.Single().Value.Slot == 4 && !_forecast.Fallen.Contains(bud) &&
            planned.Fallen.SetEquals(_forecast.Fallen.Append(bud)) && planned.Attacks.SequenceEqual(_forecast.Attacks),
            "preview the jump and echo without counting the bud's death twice");
        Capture("apprentice");
        Tap(Lane(true, 4).GetCenter());
        while (Busy && !_handover) yield return 0;
        Check(_handover && AtLane(0) == walker && Face(AtLane(4)).Id == "PF1_ECHO", "jump leaves an echo");
        Go(Page.Home);
        yield return 0;

        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            TwilightPosition(game);
            foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "deck");
            game.Create(0, "PF1_B33", "hand");
            game.Move(game.Slots[0][0]!.Value, "graveyard");
            game.Move(game.Slots[1][5]!.Value, "graveyard");
            game.Move(game.Slots[0][4]!.Value, "graveyard");
            game.Move(game.Create(0, "PF1_HERO_MIRROR", "hand").Id, "board", 4);
            game.Move(game.Slots[0][3]!.Value, "graveyard");
            game.Move(game.Create(0, "PF1_HERO_TEMPEST", "hand").Id, "board", 3);
            game.Move(game.Create(0, "PF1_HERO_MIRROR", "hand", new(1, new(3, 4, 0, 0))).Id, "board", 0);
            game.Move(game.Create(0, "PF1_HERO_MIRROR", "hand", new(2, new(3, 4, 0, 0))).Id, "board", 5);
            game.Effects.RefreshStats();
        });
        while (Age < .7f) yield return 0;
        var tide = Held("PF1_B33");
        Hover(tide);
        yield return 0;
        const string summary = "命中 1 名敌军 · 基地受击 2 次，共 4 伤";
        Check(ShowPrediction && _completePrediction && _prediction is { Mover: > 0 } cast &&
            ShattertideSummary(cast.Mover, Seat, _forecast!.BeforeCombat) == summary,
            "preview separates open lanes from the stormcaller's extra damage");
        Capture("shattertide");
        Tap(tide);
        while (Busy && !_handover) yield return 0;
        Check(_handover && (int)Entity(2)["damage"]! == 17 &&
            _history.Single(h => h.Card?.Id == "PF1_B33").Detail == summary,
            "one click logs the two separate hits and the base also takes one from the passive");
        Go(Page.Home);
        yield return 0;

        foreach (bool skip in new[] { false, true })
        {
            Start("hotseat");
            _session.ArrangeUiTest(Arrange);
            while (Age < .7f) yield return 0;
            int hero = AtLane(3);
            var fighter = Held("PF1_R37");
            Click(fighter.X, fighter.Y, Lane(true, 5).GetCenter());
            while (Busy || _pending.Count > 0) yield return 0;
            yield return 0;
            Check(MyPrompt && (bool)Prompt!["optional"]! && Target(hero) && !Target(AtLane(4)),
                "offer an optional transfer from a wounded hero");
            if (skip) ClickBox(PassButton);
            else
            {
                Tap(Lane(true, 3).GetCenter());
                while (Busy || _pending.Count > 0) yield return 0;
                yield return 0;
                Check((string?)Prompt?["kind"] == "select_amount" && PhaseLabel() == "选择点数" &&
                    AmountChoices().Select(c => c.Amount).SequenceEqual([1, 2]), "amount controls respect current damage");
                var first = AmountChoices().First().Box;
                Hover(first.GetCenter());
                yield return 0;
                Check(ShowPrediction && _forecast!.BeforeCombat.Any(e => (string?)e["name"] == "healed" &&
                    (int?)e["amount"] == 1), "preview one point of healing");
                Capture("fighter");
                ClickBox(first);
            }
            while (Busy && !_handover) yield return 0;
            Check(_handover && !MyPrompt && (int)Entity(hero)["damage"]! == (skip ? 2 : 1) &&
                (int)Entity(AtLane(5))["damage"]! == (skip ? 0 : 1), "commit or skip transfers only once");
            Go(Page.Home);
            yield return 0;
        }
    }

    private IEnumerable<int> ExerciseHistory()
    {
        Click(1077, 294);
        yield return 0;
        Check(_battlePanel == BattlePanel.History && _historyTop == LastHistoryPage && _historyTop > 0 &&
            _history.Any(h => h.Title == "战斗结算"), "open the completed match at its last action");
        Check(_hits.Where(h => h.Card != null).Select(h => h.Card)
            .SequenceEqual(_history.Skip(_historyTop).Select(h => h.Card).OfType<Card>()),
            "only visible actions with cards offer previews");
        Capture("twilight-log");
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = new(800, 450) });
        yield return 0;
        Check(_historyTop == LastHistoryPage - 1, "wheel scrolls one history item");
        Click(655, 741);
        yield return 0;
        Check(_historyTop == Math.Max(0, LastHistoryPage - 1 - HistoryRows), "previous history page");
        while (_historyTop > 0)
        {
            Click(655, 741);
            yield return 0;
        }
        var first = _hits.First(h => h.Card != null);
        _GuiInput(new InputEventMouseMotion { Position = first.Box.GetCenter() });
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover != null && At(_pointer)?.Card == _history[0].Card, "review the first deployment after the match");
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = _pointer });
        yield return 0;
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true, Position = _pointer });
        Check(_detail == first.Card && _historyTop == 0, "card details keep the underlying history in place");
        Back();
        yield return 0;
        Check(_battlePanel == BattlePanel.History && _detail == null, "return from card details to history");
        Back();
        yield return 0;
        Check(!BattleModal && View["winner"] != null && _page == Page.Match, "close history to return to result");
    }
}
