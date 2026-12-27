using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private void CheckSkillIcons()
    {
        foreach (int id in Zone(Seat, "board").Concat(Zone(1 - Seat, "board")))
        {
            var card = Face(id);
            var icons = _hits.Where(h => h.Unit == id && h.Skill != null).ToArray();
            if (!card.Hero || card.IsCopy)
            {
                Check(icons.Length == 0, $"no hero skills on {card.Name}");
                continue;
            }
            var profile = _library.Heroes[card.Id];
            var lane = Lane((int)Entity(id)["owner"]! == Seat, (int)Entity(id)["slot"]!);
            Check(icons.Select(h => h.Skill).SequenceEqual(new[] { profile.Passive, profile.Active }.OfType<HeroSkill>()),
                $"only the printed skills of {card.Name}, passive first");
            foreach (var icon in icons)
            {
                bool ready = !Watching && icon.Skill!.IsActive && (bool?)SkillOption(id)?["legal"] == true;
                Check((icon.Click != null) == ready && At(icon.Box.GetCenter()) == icon && lane.Encloses(icon.Box) &&
                    icon.Box.Size.X == icon.Box.Size.Y && icon.Box.End.Y < lane.Position.Y + lane.Size.Y * .63f,
                    $"square {icon.Skill!.Name} above {card.Name} with the right availability");
                if (icon.Skill.IsActive || Entity(id)["passiveCooldown"] != null)
                    Check(At(icon.Box.End + new Vector2(1, -6)) == icon, "the corner counter belongs to the same button");
                if (icon.Skill.IsActive && (int?)Entity(id)["skillCooldown"] is not > 0)
                    Check(At(icon.Box.End + new Vector2(-6, 4.5f) * (icon.Box.Size.X / SkillSide)) == icon,
                        "the bottom tip of the mana diamond belongs to the skill");
            }
            if (icons.Length == 1) Check(Mathf.IsEqualApprox(icons[0].Box.GetCenter().X, lane.GetCenter().X),
                $"single skill centered over {card.Name}");
            if (icons.Length == 2) Check(icons[0].Box.End.X < icons[1].Box.Position.X, "separate skill hit areas");
        }
    }

    private IEnumerable<int> ExerciseSkillPreview()
    {
        var hero = _profile;
        var scroll = _heroScroll;
        Click(1265, 74);
        Check(_page == Page.Match && Watching && PreviewingSkill && !Active && !LastReplayFrame,
            "gallery starts a read-only preview");
        while (!LastReplayFrame) yield return 0;
        Check(Busy && _recording!.Name == hero.Hero.Id, "selected hero casts automatically");
        Advance(.32f);
        yield return 0;
        Capture("gallery-skill");
        Advance(_duration);
        yield return 0;
        ClickBox(PassButton);
        Check(Busy && _index == 1 && _elapsed == 0 && _cues.Any(c => c.Kind == "skill_used") &&
            (LastReplayFrame || !_paused), "replay without leaving the preview");
        yield return 0;
        Click(1524, 841);
        Check(_profile != hero && !Busy && _sounds.Count == 0 && !LastReplayFrame,
            "next hero cancels the old animation and its sounds");
        yield return 0;
        _Input(new InputEventKey { Keycode = Key.Left, Pressed = true });
        Check(_profile == hero && PreviewingSkill, "previous hero wraps across factions");
        yield return 0;
        ClickBox(TowerButton);
        while (Age < .4f) yield return 0;
        Check(_page == Page.Gallery && _profile == hero && _heroScroll == scroll && _recording == null && _current == null,
            "return to the same gallery position with no match in progress");
    }

    private IEnumerable<int> ExerciseCasts(bool fullSpeed = false)
    {
        int seat = Arg("seat") == "1" ? 1 : 0;
        foreach (var profile in PreviewHeroes())
        {
            string key = profile.Hero.Id;
            PreviewSkill(profile, seat);
            var expected = _recording!.Frames[^1].View.DeepClone();
            if (fullSpeed) while (_index == 0) yield return 0;
            else NextStep();
            Check(_cues.Single(c => c.Kind == "skill_used").Source == 63, $"public caster of {key}");
            if (key == "PF1_HERO_STAR")
            {
                var refund = _cues.Single(c => c.Kind == "crystal_gained");
                Check(refund.Source == 63 && refund.Amount == 3 && (int)Entity(refund.Id)["owner"]! == 0 &&
                    refund.ManaArrival < refund.End, "the whole stream flies back to the owner's mana display");
            }
            if (key == "PF1_HERO_HERBALIST")
                Check(_cues.Single(c => c.Kind == "healed").Amount == 2 && _cues.Count(c => c.Kind == "bolt") == 1,
                    "the healing and permanent buff use one projectile");
            // A dash or swap can land later than a direct hit.
            float hit = Math.Max(.53f, (_cues.FindLast(c => c.Impact)?.Begin ?? 0) + .08f);
            foreach (float sample in new[] { .32f, hit })
            {
                if (fullSpeed) while (_elapsed < sample) yield return 0;
                else Advance(Math.Max(0, sample - _elapsed));
                yield return 0;
                Capture($"{key}-{(sample < .4f ? "cast" : "hit")}");
            }
            if (fullSpeed) while (_elapsed < _duration + .34f) yield return 0;
            else Advance(3);
            if (key == "PF1_HERO_ORACLE")
            {
                Check((int?)View["stars"]![0]!["slot"] == 4, "the oracle marks a slot on both screens");
                int marked = (int)View["slots"]![1]![4]!;
                if (fullSpeed) while (_index == 1) yield return 0;
                else NextStep();
                if (fullSpeed) while (Busy) yield return 0;
                else Advance(1);
                yield return 0;
                Capture("oracle-swap");
                int blocker = (int)View["slots"]![1]![4]!;
                Check((int?)View["stars"]![0]!["slot"] == 4 && blocker != marked, "the new blocker stands under the mark");
                if (fullSpeed) while (!LastReplayFrame) yield return 0;
                else NextStep();
                Check(_cues.Single(c => c.Kind == "star_fell").Id == blocker &&
                    _history.Any(h => h.Title.StartsWith("悬星落下")), "the star lands before combat and enters history");
                Advance(.24f);
                yield return 0;
                Capture("oracle-fall");
                if (fullSpeed) while (Busy) yield return 0;
                else Advance(_duration);
            }
            Check(!Busy && _sounds.Count == 0 && JsonNode.DeepEquals(View, expected), $"animation completes without mutating {key}");
        }
        Go(Page.Home);
    }

    private IEnumerable<int> ExerciseAlliance()
    {
        _deckIndex = Array.IndexOf(Presets, "concentrated");
        _seed = 1791;
        yield return 0;
        foreach (int step in DeployHotseatCorners()) yield return step;
        _seed = 7001;
        var horse = Held("PF1_R26");
        Check(_hits.Any(h => h.Card?.Id == "PF1_G26" && h.Source > 0) &&
            _hits.Any(h => h.Card?.Id == "PF1_B27" && h.ColorLocked),
            "missing blue support leaves a green play legal but blue cards stay locked");
        _GuiInput(new InputEventMouseMotion { Position = horse });
        for (int i = 0; i < 8; i++) yield return 0;
        Capture("alliance-hand");
        _GuiInput(new InputEventMouseButton { Position = horse, ButtonIndex = MouseButton.Right, Pressed = true });
        yield return 0;
        Check(_detail?.Id == "PF1_R26" && _detail.Support?.Faction == "green", "inspect green support on a red minion");
        Capture("alliance-detail");
        _GuiInput(new InputEventMouseMotion { Position = _keywords.First(k => k.Word == "绿援").Box.GetCenter() });
        yield return 0;
        Check(_keyword?.Rule.Contains("绿色英雄") == true, "inspect a support keyword in battle details");
        Capture("battle-detail-keyword");
        Back();
        yield return 0;
        var slot = Lane(true, 1).GetCenter();
        BeginDrag(horse, slot);
        yield return 0;
        Check(_forecast!.Attacks.Any(a => a is { Seat: 0, Slot: 1, Amount: 3, Open: true }),
            "green support empowers the courser in the preview");
        Capture("alliance-entry");
        Release();
        while (Busy) yield return 0;
        yield return 0;
        Check(_quick && Seat == 0 && (int)Entity(5)["tags"]!["atk"]! == 3, "courser retains the turn");
        var dance = Held("PF1_G27");
        Click(dance.X, dance.Y);
        yield return 0;
        _GuiInput(new InputEventMouseMotion { Position = slot });
        yield return 0;
        Check(MyPrompt && _forecast!.Attacks.Any(a => a is { Seat: 0, Slot: 1, Amount: 5 }) &&
            _forecast.BeforeCombat.Count(e => (string?)e["name"] == "buffed") == 4,
            "red support previews both armor and attack for the horse and khan");
        Capture("alliance-dance");
        Click(slot.X, slot.Y);
        while (Busy && !_handover) yield return 0;
        Check(_handover && Seat == 1 && (int)Entity(5)["tags"]!["atk"]! == 5 &&
            (int)Entity(63)["armorLeft"]! == 1, "red and green combo plays through hotseat handover");
        Check(_history.Any(item => item.Card?.Id == "PF1_R26" && item.Title.Contains("绿援")) &&
            _history.Any(item => item.Card?.Id == "PF1_G27" && item.Title.Contains("红援")),
            "the history marks the support color on each resolved play");
        Go(Page.Home);
    }

    private IEnumerable<int> ExerciseNewSkills()
    {
        yield return 0;
        foreach (int step in OpenAiLineup()) yield return step;
        Click(410, 647);
        yield return 0;
        ClickBox(MixedPresetBox(Array.IndexOf(Presets, "mixed")));
        while (Age < .6f) yield return 0;
        yield return 0;
        Check(Presets[_lineup!.Player] == "mixed" &&
            DeckPortraits(_decks[_lineup.Player]).Select(c => c.Id).SequenceEqual(
                ["PF1_HERO_BULL", "PF1_HERO_DUEL", "PF1_HERO_STAR"]), "select mixed from the preset list");
        Capture("mixed-lineup");
        Click(389, 788);
        yield return 0;
        Check(Watching && _recording?.Opening == ("mixed", 849), "play the selected deck's lesson");
        Go(Page.Home);
        yield return 0;

        Go(Page.Gallery);
        SelectHero(_library.Heroes["PF1_HERO_MIRROR"]);
        while (Age < .6f) yield return 0;
        Capture("mirror-gallery");
        foreach (var portrait in _profile.Tokens)
        {
            ClickBox(_hits.Single(h => h.Card == portrait).Box);
            yield return 0;
            Check(_detail == portrait && portrait.IsCopy, "open the matching skillless hero portrait");
            Capture(portrait == _profile.Tokens[0] ? "mirror-dawn" : "mirror-dusk");
            Back();
            yield return 0;
        }
        Go(Page.Home);
        yield return 0;

        void Hover(Vector2 point) => _GuiInput(new InputEventMouseMotion { Position = point });
        foreach (string code in new[] { "BLUE", "MIRROR", "TEMPEST", "GREEN", "LIONESS", "CHARIOT", "ORACLE" })
        {
            Start("hotseat");
            int caster = 0, minion = 0, enemy = 0;
            _session.ArrangeUiTest(game =>
            {
                for (int seat = 0; seat < 2; seat++)
                    Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "skill fixture");
                int Place(int side, string card, int at)
                {
                    var unit = game.Create(side, "PF1_" + card, "hand");
                    Check(game.Move(unit.Id, "board", at), "place skill fixture");
                    return unit.Id;
                }
                caster = Place(0, "HERO_" + code, 4);
                minion = Place(0, "G02", code == "GREEN" ? 2 : 3);
                enemy = Place(1, code == "LIONESS" ? "HERO_STAR" : code == "GREEN" ? "G51" : "G03", 6);
                game.Effects.RefreshStats();
            });
            Hover(Vector2.Zero);
            while (Age < .5f) yield return 0;
            CheckSkillIcons();
            if (code == "TEMPEST")
            {
                Check(SkillOption(caster) == null && _hits.Single(h => h.Skill != null && h.Unit == caster) is
                    { Skill.Name: "蓄雷", Click: null } &&
                    PassiveStatus("蓄雷", Entity(caster)).Contains("下次 1 伤"),
                    "the keeper starts at one damage without a cast button");
                Go(Page.Home);
                yield return 0;
                continue;
            }
            var before = View.DeepClone();
            ClickBox(_hits.Single(h => h.Skill?.IsActive == true && h.Unit == caster).Box);
            yield return 0;
            Check(MyPrompt && !CanPass && !Target(1) && !Target(2), "aim skills locally without targeting bases");
            if (code == "GREEN")
            {
                Check(Target(minion) && !Target(enemy), "pick a distant sacrifice first");
                ClickBox(Lane(true, 2));
                yield return 0;
                Check(!Target(minion) && Target(enemy) && JsonNode.DeepEquals(View, before),
                    "recruit across lanes, without paying for an unfinished choice");
            }
            var finish = code switch
            {
                "BLUE" or "MIRROR" or "CHARIOT" => Lane(true, 6),
                _ => Lane(false, 6)
            };
            Hover(finish.GetCenter());
            yield return 0;
            Check(ShowPrediction && _completePrediction && JsonNode.DeepEquals(View, before), $"{code} complete hover preview");
            if (code == "MIRROR")
            {
                var (id, copy) = _forecast!.PreviewUnits.Single();
                Check(ForecastSlot(id) == Lane(true, 6) && ForecastSlot(caster) == Lane(true, 4) &&
                    _library.ForUnit(copy).IsCopy, "preview draws a distinct hero in the chosen slot");
            }
            else if (code == "ORACLE")
            {
                Check(ForecastSlot(caster) == Lane(true, 4) && _forecast!.BeforeCombat.Any(e =>
                    (string?)e["name"] == "star_fell" && (int?)e["slot"] == 6 && (int?)e["target"] == enemy),
                    "the selected enemy lane predicts a fall without moving the caster");
            }
            else
            {
                int moved = code == "GREEN" ? enemy : caster;
                Check(ForecastSlot(moved) == Lane(true, code == "GREEN" ? 2 : 6), $"{code} final lane in forecast");
            }
            Capture("skill-" + code.ToLowerInvariant());
            ClickBox(finish);
            yield return 0;
            Check(_handover && (int)View["seq"]! == (int)before["seq"]! + 1 && View["pendingInput"] == null &&
                (bool)Entity(caster)["skillUsed"]!, $"{code} sends one complete skill");
            Check(code switch
            {
                "GREEN" => (int)Entity(enemy)["owner"]! == 0 && Entity(minion)["slot"] == null &&
                    (int)Entity(enemy)["slot"]! == 2 && (int)Entity(caster)["skillCooldown"]! == 2,
                "BLUE" => Face((int)View["slots"]![0]![4]!).Id == "PF1_ECHO" && (int)Entity(enemy)["damage"]! == 2,
                "MIRROR" => Face((int)View["slots"]![0]![6]!).IsCopy && (int)Entity(caster)["slot"]! == 4,
                "CHARIOT" => (int?)Entity(caster)["slot"] == 6 && (int?)Entity(enemy)["damage"] == 2,
                "ORACLE" => (int?)View["stars"]?[0]?["slot"] == 6 && (int?)Entity(enemy)["damage"] == 0,
                _ => (bool)Entity(caster)["flags"]!["quickstrike"]!
            }, $"{code} effect on both clients");
            Click(800, 575);
            Advance(.32f);
            yield return 0;
            Capture("skill-" + code.ToLowerInvariant() + "-cast");
            if (code == "MIRROR")
            {
                Advance(3);
                yield return 0;
                CheckSkillIcons();
            }
            Go(Page.Home);
            yield return 0;
        }
    }

    private IEnumerable<int> ExerciseHeroSkills()
    {
        Vector2 ButtonFor(string name) => _hits.Single(h =>
            h.Slot >= 0 && h.Skill?.IsActive == true && h.Card!.Name == name).Box.GetCenter();
        _mode = "hotseat";
        _session.Start(_mode, "", _seed, deck: GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_FROST", "PF1_HERO_SPRING"));
        _session.ArrangeUiTest(game =>
        {
            game.Entities[64].SkillCooldown = 0;
            for (int seat = 0; seat < 2; seat++)
                Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy skill lineup");
        });
        var enemy = Lane(false, 0).GetCenter();
        _GuiInput(new InputEventMouseMotion { Position = enemy });
        while (Age < .8f) yield return 0;
        CheckSkillIcons();
        var frost = ButtonFor("霜泉灵女");
        Check(_popover != null && !_popover.Contains(frost), "inspecting an enemy leaves the allied skill free");
        int before = (int)View["seq"]!;
        _GuiInput(new InputEventMouseButton { Position = frost, ButtonIndex = MouseButton.Right, Pressed = true });
        yield return 0;
        Check(_detail?.Id == "PF1_HERO_FROST" && !MyPrompt, "right-click a skill to inspect the hero");
        Capture("skill-detail");
        _GuiInput(new InputEventMouseMotion { Position = new(800, 351) });
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover != null && ScreenRect.Encloses(_popover.Box), "hero detail popover fits beside the artwork");
        _GuiInput(new InputEventMouseMotion { Position = _keywords.First(k => k.Word == "冷却").Box.GetCenter() });
        yield return 0;
        Check(_keyword?.Word == "冷却" && _popover != null, "read cooldown rules on the enlarged hero");
        Capture("skill-detail-keyword");
        Check(_hits.All(hit => hit.Card == null || hit.Card == _detail) && (int)View["seq"]! == before,
            "hero inspection shows only the hero and spends no action");
        Back();
        yield return 0;
        var passive = _hits.Single(h => h.Unit == 64 && h.Skill?.IsActive == false);
        var rival = _hits.Single(h => h.Unit == 66 && h.Skill?.IsActive == true);
        ClickBox(passive.Box);
        yield return 0;
        Check(!MyPrompt && !BattleModal && (int)View["seq"]! == before, "passives never spend an action");
        _GuiInput(new InputEventMouseMotion { Position = Vector2.Zero });
        yield return 0;
        Capture("skill-icons");
        ClickBox(rival.Box);
        yield return 0;
        Check(!MyPrompt && !BattleModal && (int)View["seq"]! == before, "opponent skills are read-only");
        var khan = ButtonFor("燎火汗王");
        _GuiInput(new InputEventMouseMotion { Position = khan });
        yield return 0;
        Check(At(khan) is { Click: null } && _popover != null && SkillReason(SkillOption(63)).Contains("第 3 轮恢复"),
            "a cooling skill has hover help but no click action");
        Capture("skill-cooldown");
        Click(khan.X, khan.Y);
        yield return 0;
        Check(!MyPrompt && (int)View["seq"]! == before && !BattleModal && _notice == "",
            "a cooling skill never casts or opens the underlying hero");
        _session.ArrangeUiTest(game => game.Players[0].Crystals = 1);
        yield return 0;
        Click(frost.X, frost.Y);
        yield return 0;
        Check(!MyPrompt && !BattleModal && (int)View["seq"]! == before && At(frost) is { Click: null } &&
            SkillReason(SkillOption(64)) == "魔力不足", "an unaffordable skill stays disabled off cooldown");
        _session.ArrangeUiTest(game =>
        {
            game.Players[0].Crystals = 5;
            game.Entities[64].BaseFlags.Add(UnitFlag.Silenced);
            game.Effects.RefreshStats();
        });
        yield return 0;
        Check(At(frost) is { Click: null } && SkillReason(SkillOption(64)) == "已沉默", "silence blocks a ready skill");
        _session.ArrangeUiTest(game =>
        {
            game.Entities[63].SkillCooldown = 0;
            game.Entities[64].BaseFlags.Remove(UnitFlag.Silenced);
            game.Effects.RefreshStats();
        });
        yield return 0;
        CheckSkillIcons();
        Click(khan.X, khan.Y);
        yield return 0;
        _GuiInput(new InputEventMouseMotion { Position = frost });
        yield return 0;
        Check(At(frost) is { Unit: 64, Skill: null } && !Target(2) && !Target(1) && !Target(66) && !Target(63) && Target(64) &&
            _forecast!.BeforeCombat.Any(e =>
            (string?)e["name"] == "struck" && (int?)e["source"] == 64 && (int?)e["target"] == 67),
            "aim at another ally's skill icon to preview its strike, excluding the caster");
        _Input(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        yield return 0;
        Check(!MyPrompt && CanPass && (int)View["seq"]! == before, "escape cancels unit targeting");
        BeginDrag(frost, Lane(true, 6).GetCenter());
        yield return 0;
        Check(Moving && _previewSlot == 6 && !MyPrompt, "dragging from the skill button still previews a shift");
        Back();
        Release();
        yield return 0;
        _GuiInput(new InputEventMouseMotion { Position = frost });
        yield return 0;
        Check(_popover != null && !_popover.Box.Intersects(Lane(true, 1)), "skill tooltip leaves its hero visible");
        Capture("skill-tooltip");
        Click(frost.X, frost.Y);
        yield return 0;
        Check(MyPrompt && !CanPass && Target(66) && !Target(63) && !CanShift(64) && View["pendingInput"] == null,
            "skill aiming is local, highlights enemies and blocks shift and pass");
        var enemySkill = rival.Box.GetCenter();
        _GuiInput(new InputEventMouseMotion { Position = enemySkill });
        yield return 0;
        Check(At(enemySkill) is { Unit: 66, Skill: null } && _forecast!.Attacks.Count == 3 &&
            _forecast.BeforeCombat.Any(e => (string?)e["name"] == "stunned"),
            "aiming at an enemy skill targets the unit and previews the stun");
        Capture("skill-aim");
        PrimaryAction();
        _GuiInput(new InputEventMouseButton { Position = enemy, ButtonIndex = MouseButton.Right, Pressed = true });
        yield return 0;
        Check(!MyPrompt && CanPass && (int)View["seq"]! == before && (int)View["players"]![0]!["crystals"]! == 5,
            "cancel a skill without spending or passing");
        Click(frost.X, frost.Y);
        yield return 0;
        Click(enemySkill.X, enemySkill.Y);
        yield return 0;
        Check(_handover && Seat == 1 && (int)View["seq"]! == before + 1 && (bool)Entity(64)["skillUsed"]! &&
            Entity(64)["passiveCooldown"] == null && (int)View["players"]![0]!["crystals"]! == 3,
            "the active skill spends once and hands over without triggering a refund");
        Click(800, 575);
        Advance(.27f);
        yield return 0;
        Check(_cues.Any(c => c.Kind == "skill_used") && _cues.Any(c => c.Kind == "stunned") &&
            !_cues.Any(c => c.Kind == "skill_triggered"), "only the spell trigger can restore crystals");
        Capture("skill-cast");
        Advance(.19f);
        yield return 0;
        Capture("skill-trigger");
        Advance(2);
        yield return 0;
        var stunned = ButtonFor("燎火汗王");
        Click(stunned.X, stunned.Y);
        yield return 0;
        Check(!MyPrompt && (int)View["seq"]! == before + 1 && At(stunned) is { Click: null } &&
            SkillReason(SkillOption(66)).Contains("晕眩"), "stunned skill disabled");
        _session.ArrangeUiTest(game =>
        {
            game.DeployHero(game.Entities[68], 6);
            game.Create(1, "PF1_G23", "hand");
            game.Create(1, "PF1_R01", "hand");
        });
        yield return 0;
        var red = _hits.First(h => h.Hand && h.Card?.Id == "PF1_R01");
        Check(red.ColorLocked && red.Source == 0 && _hits.Any(h => h.Hand && h.Card?.Id == "PF1_G23" && h.Source > 0),
            "the stunned khan cannot unlock red cards while green stays available");
        ClickBox(red.Box);
        for (int i = 0; i < 9; i++) yield return 0;
        Check(!Choosing && (int)View["seq"]! == before + 1 && _notice.Contains("同色英雄已晕眩"),
            "clicking a locked card explains the stun without spending an action");
        Capture("stun-lock");
        Go(Page.Home);
        _deckIndex = Array.IndexOf(Presets, "spread");
        yield return 0;
        foreach (int step in DeployHotseatCorners()) yield return step;
        _session.ArrangeUiTest(game => game.Entities[64].SkillCooldown = 0);
        yield return 0;
        var thorns = ButtonFor("棘冠亡后");
        _GuiInput(new InputEventMouseMotion { Position = thorns });
        yield return 0;
        Check(At(thorns) is { Click: null } && (string?)SkillOption(64)!["reason"] == "no_target",
            "thorn armor is disabled without a friendly minion");
        Check(SkillOption(63) == null && _hits.Single(h => h.Skill != null && h.Unit == 63) is
            { Skill.Name: "复燃", Click: null }, "the rider's only icon is a read-only passive");
        Go(Page.Home);

        _deckIndex = Array.IndexOf(Presets, "mixed");
        yield return 0;
        foreach (int step in DeployHotseatCorners()) yield return step;
        _session.ArrangeUiTest(game =>
        {
            game.Entities[63].SkillCooldown = 0;
            game.Entities[63].Damage = game.Entities[63].MaxHealth - 1;
        });
        yield return 0;
        var bull = ButtonFor("铜角可汗");
        _GuiInput(new InputEventMouseMotion { Position = bull });
        yield return 0;
        Check(_forecast!.Fallen.Contains(63) && At(bull) is { Click: not null, Skill.IsActive: true } &&
            _forecast.BeforeCombat.Count(e => (string?)e["name"] == "buffed" && (int?)e["target"] == 63) == 2,
            "armor, taunt and a casualty preview still leave the immediate skill clickable");
        Capture("skill-immediate");
        Click(bull.X, bull.Y);
        yield return 0;
        Check(_handover && Seat == 1 && (int)Entity(63)["armorLeft"]! == Face(63).Armor + 3 &&
            (bool)Entity(63)["flags"]!["taunt"]!, "the bull gains armor and taunt without a target");
        Click(800, 575);
        Advance(3);
        yield return 0;
        PrimaryAction();
        yield return 0;
        Check(_handover && Seat == 0, "pass back to inspect the caster");
        Click(800, 575);
        Advance(3);
        yield return 0;
        Check(SkillReason(SkillOption(63)).Contains("第 3 轮恢复") && (int)Entity(63)["skillCooldown"]! == 2,
            "the caster can see when the skill will be ready");
        Capture("skill-spent");
        Go(Page.Home);
    }
}
