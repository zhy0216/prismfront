using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private IEnumerable<int> ExerciseBreakthrough()
    {
        while (Age < .5f) yield return 0;
        foreach (int step in OpenEditorDecks()) yield return step;
        ClickBox(MixedPresetBox(Array.IndexOf(Presets, "breakthrough")));
        yield return 0;
        Check(CurrentDeck.Name == "破阵" && IsPreset, "load expansion preset");
        Back();
        yield return 0;
        Click(257, 725);
        yield return 0;
        Click(450, 72);
        while (Age < .5f) yield return 0;
        Check(_page == Page.Guide && _keywordGuide && _hits.Count == 3, "keyword guide without replay links");
        Capture("keywords");
        Back();
        yield return 0;
        Click(352, 584);
        while (Age < .85f) yield return 0;
        Check(_page == Page.Gallery && _profile.Hero.Id == "PF1_HERO_BREACH", "expansion gallery");
        for (int i = 0; i < 3; i++)
        {
            Click(220 + i * 344, 160);
            yield return 0;
            Check(_hits.Count(h => h.Card is { Collectible: true } c && CurrentDeck.Cards.Contains(c.Id)) == 7,
                "all new collectibles visible for faction");
            Capture("gallery-" + Factions[i] + "-new");
            if (i == 1)
            {
                ClickBox(_hits.Single(h => h.Card?.Id == "PF1_G14").Box);
                yield return 0;
                _GuiInput(new InputEventMouseMotion { Position = _keywords.First(k => k.Word == "回合前").Box.GetCenter() });
                yield return 0;
                Check(_keyword?.Rule.Contains("无人部署") == true, "the pre-round tooltip explains empty deployments");
                Capture("pre-round-keyword");
                Back();
                yield return 0;
                var wolf = _hits.Single(h => h.Card?.Id == "PF1_WOLF").Box.GetCenter();
                _GuiInput(new InputEventMouseMotion { Position = wolf });
                for (int j = 0; j < 9; j++) yield return 0;
                Check(_popover != null && _keywords.Any(k => k.Word == "虚弱"), "gallery popover includes token rules");
                Click(wolf.X, wolf.Y);
                yield return 0;
                Check(_detail is { Hero: false, Collectible: false }, "inspect summoned token");
                Capture("pup-detail");
                _GuiInput(new InputEventMouseMotion { Position = _keywords.First(k => k.Word == "虚弱").Box.GetCenter() });
                yield return 0;
                Check(_keyword?.Rule.Contains("基地") == true && _popover == null, "inspect an inline gallery keyword");
                Capture("gallery-detail-keyword");
                _GuiInput(new InputEventMouseMotion { Position = new(476, 450) });
                for (int j = 0; j < 9; j++) yield return 0;
                Check(_popover != null && _keywords.All(k => _popover.Box.Encloses(k.Box)), "inspect the enlarged card");
                _GuiInput(new InputEventMouseMotion { Position = _keywords.First(k => k.Word == "召唤").Box.GetCenter() });
                yield return 0;
                Check(_keyword?.Word == "召唤" && _detail?.Id == "PF1_WOLF", "nested help on a gallery illustration");
                Capture("gallery-card-popover");
                Back();
                yield return 0;
            }
        }
        Click(156, 316);
        yield return 0;
        Check(_profile.Hero.Id == "PF1_HERO_BLUE" && _hits.Any(h => h.Card?.Id == "PF1_B01"), "browse base collection");
        Back();
        yield return 0;
        Click(352, 504);
        while (Age < .5f) yield return 0;
        Check(_page == Page.DeckEditor && _profile.Hero.Id == "PF1_HERO_BREACH", "edit expansion preset");
        Capture("deck-breakthrough");
        Click(770, 160);
        yield return 0;
        Check(!_hits.Any(h => h.Card?.Id == "PF1_WOLF"), "tokens cannot be added");
        ClickBox(StripHero(0));
        yield return 0;
        Click(1470, HeroGroupBox(2).Position.Y + 22);
        yield return 0;
        var deck = _composition.Build();
        Check(deck.Contains("PF1_G01") && !deck.Contains("PF1_G14") && deck.Contains("PF1_B15") &&
            _hits.Any(h => h.Card?.Id == "PF1_HERO_MIRROR" && DeckRows.HasPoint(h.Box.GetCenter())),
            "replace the whole green package without affecting the other two");
        Back();
        yield return 0;
        Click(940, 570);
        yield return 0;

        // Even without a copy the original can pay for Divided Tides.
        foreach (int step in DeployHotseatCorners()) yield return step;
        var solo = Held("PF1_B15");
        Click(solo.X, solo.Y);
        yield return 0;
        var envoy = Lane(true, (int)Entity(64)["slot"]!);
        _GuiInput(new InputEventMouseMotion { Position = envoy.GetCenter() });
        yield return 0;
        Check(AimingSpell && Target(64) && !Target(63) && !Target(67) && PromptHint().Contains("镜海使者") &&
            _completePrediction && _previewLabels[64].Single().Text == "移除本体", "the original is eligible without copies");
        ClickBox(envoy);
        yield return 0;
        Check(_spellWarning?.Message.Contains("永久移除") == true && (int)View["players"]![0]!["crystals"]! == 5,
            "choosing the original warns of permanent removal before spending mana");
        Capture("divided-tides-original");
        Click(933, 596);
        while (Busy && !_handover) yield return 0;
        yield return 0;
        Check(_handover && (int)View["players"]![0]!["crystals"]! == 2 &&
            (string?)Entity(64)["zone"] == "p0:graveyard" && (int)Entity(66)["damage"]! == 3 &&
            (int)Entity(67)["damage"]! == 3, "confirming removes the original and resolves the wave once");
        Go(Page.Home);
        yield return 0;

        // Seed 7001 gives P1 the vanguard and Divided Tides, P2 the pack spell for round two.
        foreach (int step in DeployHotseatCorners()) yield return step;
        var horse = Held("PF1_R12");
        Click(horse.X, horse.Y, Lane(true, 4).GetCenter());
        while (Busy) yield return 0;
        yield return 0;
        Check(_quick && !_handover && Seat == 0 && CanPass, "quick retains the same hotseat");
        Capture("quick");
        int copy = 0;
        _session.ArrangeUiTest(game =>
        {
            copy = game.Create(0, "PF1_HERO_MIRROR", "hand", new(1, new(3, 4, 0, 0))).Id;
            game.Move(copy, "board", 2);
        });
        yield return 0;
        CheckSkillIcons();
        var spell = Held("PF1_B15");
        Click(spell.X, spell.Y);
        yield return 0;
        Check(AimingSpell && Target(copy) && Target(64), "both the copy and the original can be removed");
        _GuiInput(new InputEventMouseMotion { Position = Lane(true, 2).GetCenter() });
        yield return 0;
        Check(_completePrediction && _forecast!.BeforeCombat.Any(e => (string?)e["name"] == "unit_removed") &&
            _forecast.BeforeCombat.Count(e => (string?)e["name"] == "damaged" && (bool?)e["piercing"] == true) == 2,
            "the wave removes the selected copy and pierces both opposing heroes");
        Capture("divided-tides");
        ClickBox(Lane(true, 2));
        while (Busy && !_handover) yield return 0;
        yield return 0;
        Check(_handover && Seat == 1 && (int)Entity(66)["damage"]! == 3 && (int)Entity(67)["damage"]! == 3 &&
            (string?)Entity(copy)["zone"] == "p0:graveyard", "resolve the wave and hand over");
        Click(800, 575);
        while (Busy) yield return 0;
        yield return 0;
        Check(!_hits.Any(h => h.Card?.Id == "PF1_G17" && h.Source != 0), "pack waits for the third hero");
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        yield return 0;
        PrimaryAction();
        while (Busy) yield return 0;
        yield return 0;
        Check(Seat == 0 && Required == 1 && Face(NextHero).Id == "PF1_HERO_MOON", "third hero arrives in round two");
        ClickBox(Lane(true, 3));
        yield return 0;
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        yield return 0;
        Check(Seat == 1 && Required == 1 && Zone(Seat, "fountain").Length == 3 &&
            FloatingHeroHits.Single().Source == NextHero, "only the debut floats while both opening heroes rest");
        Capture("deploy-resting");
        ClickBox(Lane(true, 0));
        yield return 0;
        PrimaryAction();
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
        // With the wolf caller in the opening pair, seed 12 can play the matriarch on round one.
        var game = new GameMatch(seedValue: 12, settings: MatchSettings.Standard with { Slots = 9 }, deck: GameMatch.BuildDeck(
            "PF1_HERO_BREACH", "PF1_HERO_MOON", "PF1_HERO_MIRROR"));
        _mode = "pve";
        void Step(int side, JsonObject intent)
        {
            var batch = game.Submit(side, intent);
            Check(batch.Ok, batch.Reason);
            Receive(game.View(0), game.Legal(0), 0, game.ProjectEvents(0, batch.Events));
        }
        void Place(int side, string code, int slot)
        {
            var unit = game.Create(side, "PF1_" + code, "hand");
            Check(game.Move(unit.Id, "board", slot), "place " + code);
            game.Effects.RefreshStats();
            game.Effects.Play(unit.Id);
        }
        Step(0, RulesTests.Deploy((63, 3), (64, 7)));
        Step(1, RulesTests.Deploy((66, 8), (67, 6)));
        Advance(3);
        int mother = game.Zones["p0:hand"].Single(id => game.Entities[id].CardId == "PF1_G14");
        Step(0, new() { ["t"] = "play_card", ["card"] = mother, ["slot"] = 2 });
        Advance(2);
        Step(1, new() { ["t"] = "pass" });
        Step(0, new() { ["t"] = "pass" });
        Advance(5);
        while (Age < .45f) yield return 0;
        Step(0, RulesTests.Deploy((65, 8)));
        Step(1, RulesTests.Deploy((68, 7)));
        var wolf = _cues.Single(c => c.Kind == "unit_summoned" && Face(c.Id).Id == "PF1_WOLF");
        Check(PhaseLabel() == "揭示部署" && wolf.Begin >= _cues.Where(c => c.Kind == "hero_deployed").Max(c => c.End),
            "the wolf arrives after the last hero is revealed");
        Advance(wolf.Begin + .22f);
        yield return 0;
        Check(PhaseLabel() == "回合前", "the pre-round summon has its own timing label");
        Capture("pre-round");
        Advance(3);
        Place(0, "G24", 1);
        Place(0, "G13", 6);
        Place(1, "B12", 0);
        Place(0, "R12", 5);
        Place(1, "G53", 4);
        Place(0, "R14", 4);
        int guard = game.Slots[1][4]!.Value;
        game.EventLog.Clear();
        Step(1, new() { ["t"] = "pass" });
        while (Age < .65f) yield return 0;
        yield return 0;
        Check(_forecast!.Attacks.Where(a => a.Seat == 0 && a.Slot + a.Direction == 4)
            .Select(a => a.Overflow).SequenceEqual([0, 4, 3]) &&
            _forecast.Attacks.Any(a => a is { Seat: 1, Slot: 8, Overflow: 1 }) &&
            _forecast.Fallen.Contains(wolf.Id) && _forecast.Summons.Count == 0,
            "forecast the wolf's death and distinguish the guard's overflow from the newly deployed envoy's");
        Capture("taunt");
        Step(0, new() { ["t"] = "pass" });
        var bud = _cues.Single(c => c.Kind == "unit_summoned" && Face(c.Id).Id == "PF1_BUD");
        var strike = _cues.Single(c => c.Kind == "struck" && c.Id == wolf.Id);
        var armor = _cues.First(c => c.Kind == "armor_absorbed" && c.Id == guard);
        var spill = _cues.First(c => c.Kind == "overflow" && c.Source == guard);
        Check(Face(strike.Source).Id == "PF1_B12" && armor.Begin <= spill.Begin,
            "the adept strikes normally in its first combat");
        Check(bud.Lane == wolf.Lane && bud.Begin >= _cues.Where(c => c.Begin < _preRoundAt)
            .Where(c => c.Kind is "struck" or "unit_died" or "hero_died").Max(c => c.End),
            "the post-combat bud must appear after the wolf dies and all strikes resolve");
        Advance(armor.Begin - _elapsed + .07f);
        yield return 0;
        Check((int)DisplayUnit(armor.Id)["armorLeft"]! == 0, "show spent armor before round refresh");
        Capture("armor");
        Advance(spill.Begin - _elapsed + .14f);
        yield return 0;
        Capture("overflow");
        Advance(bud.Begin - _elapsed + .22f);
        yield return 0;
        Check(PhaseLabel() == "战斗后" && bud.End <= _cues.Single(c => c.Kind == "round_began").Begin,
            "the survivor summons before the round changes");
        Capture("bud");
        var piercing = _cues.Single(c => c.Kind == "damaged" && c.Label == "透甲" && c.Id == bud.Id);
        Check(piercing.Source == strike.Source && piercing.Begin > _preRoundAt && _preRoundAt >= bud.End &&
            _cues.Single(c => c.Kind == "unit_died" && c.Id == bud.Id).Begin > piercing.Begin,
            "the adept pierces the new bud only after the round changes");
        Advance(piercing.Begin - _elapsed + .06f);
        yield return 0;
        Check(PhaseLabel() == "回合前", "the piercing beam lands before actions");
        Capture("piercing");
        Advance(4);
        Go(Page.Home);

        game = new GameMatch(towerSkill: "draw");
        _mode = "pve";
        Step(0, RulesTests.Deploy((63, 0), (64, 1)));
        Step(1, RulesTests.Deploy((66, 0), (67, 1)));
        Advance(3);
        Place(0, "B51", 5);
        Place(1, "R02", 3);
        Place(0, "G51", 3);
        int stone = game.Slots[0][3]!.Value;
        game.EventLog.Clear();
        Step(0, new() { ["t"] = "tower_skill", ["skill"] = "draw" });
        Advance(2);
        Step(1, new() { ["t"] = "pass" });
        while (Age < .65f) yield return 0;
        int hand = DisplayedCount(0, "hand"), deck = DisplayedCount(1, "deck");
        Step(0, new() { ["t"] = "pass" });
        Check(DisplayedCount(0, "hand") == hand && DisplayedCount(1, "deck") == deck,
            "the hand and opponent's deck stay unchanged during combat");
        Advance(_afterCombatAt + .1f);
        Check(PhaseLabel() == "战斗后" && (int)DisplayedRound["round"]! == 1 &&
            (int)DisplayedRound["players"]![0]!["towerUses"]! == 1 && (int)DisplayUnit(stone)["armorLeft"]! == 1 &&
            DisplayedCount(0, "hand") == hand + 1 && DisplayedCount(1, "deck") == deck,
            "only the scribe's draw and sentinel's extra armor appear before tower reset and normal draws");
        yield return 0;
        Capture("post-combat");
        Advance(3);
        Check((int)DisplayedRound["players"]![0]!["towerUses"]! == 0 && (int)DisplayUnit(stone)["armorLeft"]! == 2 &&
            DisplayedCount(0, "hand") == hand + 3 && DisplayedCount(1, "deck") == deck - 2,
            "the next round refreshes the tower, armor and hand");
        Go(Page.Home);

        game = new GameMatch("bastion", opponentDeck: GameMatch.BuildDeck(
            "PF1_HERO_RED", "PF1_HERO_ECLIPSE", "PF1_HERO_MOON"));
        _mode = "pve";
        Step(0, RulesTests.Deploy((63, 0), (64, 4)));
        while (Age < .45f) yield return 0;
        Step(1, RulesTests.Deploy((66, 6), (67, 4)));
        Advance(3);
        Place(0, "G39", 1);
        game.EventLog.Clear();
        Step(0, new() { ["t"] = "pass" });
        Step(1, new() { ["t"] = "pass" });
        Advance(5);
        Step(0, MatchBot.Fallback(game.View(0), game.Legal(0)));
        Step(1, MatchBot.Fallback(game.View(1), game.Legal(1)));
        var grant = _cues.Single(c => c.Id == 64 && c.Kind == "buffed");
        var eclipse = _cues.Single(c => c.Id == 64 && c.Kind == "armor_absorbed");
        Check(grant.Begin >= _cues.Where(c => c.Kind == "hero_deployed").Max(c => c.End) &&
            (int)DisplayUnit(64)["armorLeft"]! == 1, "only base armor is visible while heroes are being revealed");
        Advance(grant.Begin + .01f);
        Check(grant.Begin < eclipse.Begin && (int)DisplayUnit(64)["armorLeft"]! == 2,
            "the doe's armor lands before the opposing eclipse");
        Advance(eclipse.Begin - _elapsed + .01f);
        Check(PhaseLabel() == "回合前" && (int)DisplayUnit(64)["armorLeft"]! == 1,
            "eclipse spends one point of armor before the first action");
        Advance(3);
        Step(0, new() { ["t"] = "pass" });
        Step(1, new() { ["t"] = "pass" });
        var blocks = _cues.Where(c => c.Id == 64 && c.Kind == "armor_absorbed").ToArray();
        Check(blocks.Length == 2 && blocks[0].Begin < _preRoundAt && blocks[1].Begin > _preRoundAt,
            "combat and the following pre-round have separate armor hits");
        Advance(blocks[0].Begin + .01f);
        Check((int)DisplayUnit(64)["armorLeft"]! == 0, "the strike spends the last point of armor");
        var nextGrant = _cues.Single(c => c.Id == 64 && c.Kind == "buffed");
        Check(nextGrant.Begin >= _cues.Where(c => c.Kind is "round_began" or "card_drawn").Max(c => c.End),
            "with no deployments the next pre-round follows the round change and draw");
        Advance(_preRoundAt - _elapsed - .05f);
        Check((int)DisplayUnit(64)["armorLeft"]! == 1, "the armor bonus and its projectile count as one grant");
        Advance(nextGrant.Begin - _elapsed - .05f);
        Check((int)DisplayUnit(64)["armorLeft"]! == 1 && (int)DisplayUnit(64)["damage"]! == game.Entities[64].Damage,
            "retain the latest wounds and show only refreshed armor until the grant lands");
        Advance(nextGrant.Begin - _elapsed + .05f);
        Check(PhaseLabel() == "回合前" && (int)DisplayUnit(64)["armorLeft"]! == 2,
            "the next pre-round is separate from combat and restores the extra armor once");
        yield return 0;
        Capture("pre-round-armor");
        Advance(blocks[1].Begin - _elapsed + .01f);
        Check((int)DisplayUnit(64)["armorLeft"]! == 1, "the next eclipse spends armor only on impact");
        Advance(4);
        Go(Page.Home);
    }
}
