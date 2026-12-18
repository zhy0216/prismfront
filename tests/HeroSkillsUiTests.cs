using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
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
        Advance(3);
        yield return 0;
        ClickBox(PassButton);
        Check(Busy && LastReplayFrame && _elapsed == 0, "replay without leaving the preview");
        yield return 0;
        Click(1524, 841);
        Check(_profile != hero && !Busy && _sounds.Count == 0 && !LastReplayFrame,
            "next hero cancels the old animation and its sounds");
        yield return 0;
        _Input(new InputEventKey { Keycode = Key.Left, Pressed = true });
        Check(_profile == hero && PreviewingSkill, "previous hero wraps across factions");
        yield return 0;
        ClickBox(TowerButton);
        yield return 0;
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
            if (fullSpeed) while (!LastReplayFrame) yield return 0;
            else NextStep();
            Check(_cues.Single(c => c.Kind == "skill_used").Source == 63, $"public caster of {key}");
            if (key == "PF1_HERO_TEMPEST")
            {
                var links = _cues.Where(c => c.Kind == "bolt").ToArray();
                Check(links.Length == 3 && links[0].Via == 0 && links[0].Id == 66 &&
                    links[1].Id == (int)View["slots"]![1]![3]! && links[2].Id == (int)View["slots"]![1]![2]! &&
                    links[1].Via == links[0].Id && links[2].Via == links[1].Id &&
                    links[1].Begin == links[0].End && links[2].Begin == links[1].End,
                    "chain travels from the chosen hero to adjacent enemies and stops at the gap");
                var last = links[^1];
                var armor = _cues.Single(c => c.Id == last.Id && c.Kind == "armor_absorbed");
                var damage = _cues.Single(c => c.Id == last.Id && c.Kind == "damaged");
                Check(armor.Begin == last.End && damage.Begin == last.End && links.All(c => c.Source == 63) &&
                    (int)DisplayUnit(last.Id)["armorLeft"]! == 1, "a partial block shares one link and waits for contact");
            }
            if (key == "PF1_HERO_STAR")
            {
                var refund = _cues.Single(c => c.Kind == "crystal_gained");
                Check(refund.Source == 63 && refund.Amount == 3 && (int)Entity(refund.Id)["owner"]! == 0 &&
                    refund.ManaArrival < refund.End, "the whole stream flies back to the owner's mana display");
            }
            if (key == "PF1_HERO_RIDER")
                Check(_cues.Count(c => c.Kind == "unit_moved") == 2 &&
                    _cues.First(c => c.Kind == "struck").Begin >= _cues.Last(c => c.Kind == "unit_moved").End,
                    "the duel waits for both units to swap");
            if (key == "PF1_HERO_HERBALIST")
                Check(_cues.Single(c => c.Kind == "healed").Amount == 2 && _cues.Count(c => c.Kind == "bolt") == 1,
                    "the healing and permanent buff use one projectile");
            // A dash, swap or lightning chain can land later than a direct hit.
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
        Click(1119, 178);
        while (Age < .6f) yield return 0;
        yield return 0;
        Check(Presets[_lineup!.Player] == "shadowfire" &&
            DeckPortraits(_decks[_lineup.Player]).Select(c => c.Id).SequenceEqual(
                ["PF1_HERO_FROST", "PF1_HERO_SUN", "PF1_HERO_LIONESS"]), "select shadowfire from the preset list");
        Capture("shadowfire-lineup");
        Click(389, 788);
        yield return 0;
        Check(Watching && _recording?.Opening == ("shadowfire", 212), "play the selected deck's lesson");
        Go(Page.Home);
        yield return 0;

        void Hover(Vector2 point) => _GuiInput(new InputEventMouseMotion { Position = point });
        foreach (string code in new[] { "BLUE", "PANTHER", "TEMPEST", "GREEN", "LIONESS" })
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
                minion = Place(0, "G02", 3);
                enemy = Place(1, code == "LIONESS" ? "HERO_STAR" : code == "GREEN" ? "G02" : "G03", code == "GREEN" ? 3 : 6);
                if (code == "TEMPEST")
                {
                    game.Entities[caster].Charges = 2;
                    Place(1, "G02", 7);
                }
                game.Effects.RefreshStats();
            });
            Hover(Vector2.Zero);
            while (Age < .5f) yield return 0;
            var before = View.DeepClone();
            void Open() => ClickBox(_hits.Single(h => h.Skill && h.Unit == caster).Box);
            Open();
            yield return 0;
            Check(MyPrompt && !CanPass && !Target(1) && !Target(2), "aim skills locally without targeting bases");
            if (code is "PANTHER" or "TEMPEST")
            {
                var first = code == "PANTHER" ? Lane(true, 3) : Lane(false, 6);
                ClickBox(first);
                yield return 0;
                Check(_skillPrompt?["firstTarget"] != null && JsonNode.DeepEquals(before, View) &&
                    (code == "PANTHER" ? Target(enemy) : SelectingDirection), "first click only refines the legal choices");
                Back();
                yield return 0;
                Check(!MyPrompt && CanPass && JsonNode.DeepEquals(before, View), "cancel a compound skill for free");
                Open();
                yield return 0;
                ClickBox(first);
                yield return 0;
            }
            var finish = code switch
            {
                "BLUE" => Lane(true, 6),
                "GREEN" => Lane(true, 3),
                "TEMPEST" => BranchChoices().Single(b => b.Key == "right").Box,
                _ => Lane(false, 6)
            };
            Hover(finish.GetCenter());
            yield return 0;
            Check(ShowPrediction && _completePrediction && JsonNode.DeepEquals(View, before), $"{code} complete hover preview");
            if (code == "TEMPEST") Check(_forecast!.BeforeCombat.Count(e => (string?)e["name"] == "damaged") == 2,
                "rightward branch previews exactly two targets");
            else
            {
                int moved = code switch { "GREEN" => enemy, "PANTHER" => minion, _ => caster };
                Check(ForecastSlot(moved) == Lane(true, code == "GREEN" ? 3 : 6), $"{code} final lane in forecast");
            }
            Capture("skill-" + code.ToLowerInvariant());
            ClickBox(finish);
            yield return 0;
            Check(_handover && (int)View["seq"]! == (int)before["seq"]! + 1 && View["pendingInput"] == null &&
                (bool)Entity(caster)["skillUsed"]!, $"{code} sends one complete skill");
            Check(code switch
            {
                "GREEN" => (int)Entity(enemy)["owner"]! == 0 && Entity(minion)["slot"] == null,
                "PANTHER" => (int)Entity(minion)["slot"]! == 6 && (int)Entity(enemy)["damage"]! == 3,
                "TEMPEST" => Entity(caster)["charges"] == null && (int)Entity(enemy)["damage"]! == 2,
                "BLUE" => Face((int)View["slots"]![0]![4]!).Id == "PF1_ECHO" && (int)Entity(enemy)["damage"]! == 2,
                _ => (bool)Entity(caster)["flags"]!["quickstrike"]!
            }, $"{code} effect on both clients");
            Click(800, 575);
            Advance(.32f);
            yield return 0;
            Capture("skill-" + code.ToLowerInvariant() + "-cast");
            Go(Page.Home);
            yield return 0;
        }
    }

    private IEnumerable<int> ExerciseHeroSkills()
    {
        Vector2 ButtonFor(string name) => _hits.Single(h => h.Skill && h.Card!.Name == name).Box.GetCenter();
        yield return 0;
        foreach (int step in DeployHotseatCorners()) yield return step;
        var frost = ButtonFor("霜泉灵女");
        var enemy = Lane(false, 0).GetCenter();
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
        var scorch = ButtonFor("赤焰舞者");
        Click(scorch.X, scorch.Y);
        yield return 0;
        _GuiInput(new InputEventMouseMotion { Position = enemy });
        yield return 0;
        Check(!Target(2) && !Target(1) && Target(66) && _forecast!.Fallen.Contains(66), "preview the piercing ray on a unit");
        _Input(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        yield return 0;
        Check(!MyPrompt && CanPass && (int)View["seq"]! == before, "escape cancels unit targeting");
        BeginDrag(frost, Lane(true, 7).GetCenter());
        yield return 0;
        Check(Moving && _previewSlot == 7 && !MyPrompt, "dragging from the skill button still previews a shift");
        Back();
        Release();
        yield return 0;
        _GuiInput(new InputEventMouseMotion { Position = frost });
        yield return 0;
        Capture("skill-tooltip");
        Click(frost.X, frost.Y);
        yield return 0;
        Check(MyPrompt && !CanPass && Target(66) && !Target(63) && !CanShift(64) && View["pendingInput"] == null,
            "skill aiming is local, highlights enemies and blocks shift and pass");
        _GuiInput(new InputEventMouseMotion { Position = enemy });
        yield return 0;
        Check(_forecast!.Attacks.Count == 3 && _forecast.BeforeCombat.Any(e => (string?)e["name"] == "stunned"),
            "hover stun removes the target's strike");
        Capture("skill-aim");
        PrimaryAction();
        _GuiInput(new InputEventMouseButton { Position = enemy, ButtonIndex = MouseButton.Right, Pressed = true });
        yield return 0;
        Check(!MyPrompt && CanPass && (int)View["seq"]! == before && (int)View["players"]![0]!["crystals"]! == 5,
            "cancel a skill without spending or passing");
        Click(frost.X, frost.Y);
        yield return 0;
        Click(enemy.X, enemy.Y);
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
        var sun = ButtonFor("赤焰舞者");
        Click(sun.X, sun.Y);
        yield return 0;
        Check(!MyPrompt && (int)View["seq"]! == before + 1 && _notice.Contains("晕眩"), "stunned skill disabled");
        Check(_hits.Any(h => h.Hand && h.Card?.Id == "PF1_R25" && h.Source > 0),
            "the wellspring still unlocks the stunned dancer's spell");
        _session.ArrangeUiTest(game =>
        {
            game.DeployHero(game.Entities[68], 8);
            game.Create(1, "PF1_G23", "hand");
        });
        yield return 0;
        var blue = _hits.First(h => h.Hand && h.Card?.Id == "PF1_R25");
        Check(blue.ColorLocked && blue.Source == 0 && _hits.Any(h => h.Hand && h.Card?.Id == "PF1_G23" && h.Source > 0),
            "replacing the other blue hero leaves only the stunned dancer and locks blue cards");
        ClickBox(blue.Box);
        for (int i = 0; i < 9; i++) yield return 0;
        Check(!Choosing && (int)View["seq"]! == before + 1 && _notice.Contains("同色英雄已晕眩"),
            "clicking a locked card explains the stun without spending an action");
        Capture("stun-lock");
        Go(Page.Home);
        _deckIndex = Array.IndexOf(Presets, "spread");
        yield return 0;
        foreach (int step in DeployHotseatCorners()) yield return step;
        var thorns = ButtonFor("荆棘女爵");
        _GuiInput(new InputEventMouseMotion { Position = thorns });
        yield return 0;
        Check((string?)SkillOption(64)!["reason"] == "no_target", "thorn armor needs a friendly minion");
        var falcon = ButtonFor("赤隼统领");
        Click(falcon.X, falcon.Y);
        yield return 0;
        var right = BranchChoices().Last().Box;
        Check(At(right.End - new Vector2(12, 4))?.Box == right, "the cancel button leaves both directions clickable");
        Click(1444, 838);
        yield return 0;
        Check(!MyPrompt && CanPass && (bool)SkillOption(63)!["legal"]!, "cancel the branch with its own button");
        Click(falcon.X, falcon.Y);
        yield return 0;
        var left = BranchChoices().First().Box.GetCenter();
        _GuiInput(new InputEventMouseMotion { Position = left });
        yield return 0;
        Check(_forecast!.Attacks.Any(a => a is { Seat: 0, Slot: 0, Direction: 0, Open: false } && a.Amount == Face(63).Attack),
            "an off-board order previews a frontal attack without a diagonal aura");
        Capture("skill-direction");
        Click(left.X, left.Y);
        yield return 0;
        Check(_handover && (int)Entity(63)["tags"]!["direction"]! == 0, "the chosen branch keeps the frontal target");
        Click(800, 575);
        Advance(2);
        yield return 0;
        PrimaryAction();
        yield return 0;
        Check(_handover && Seat == 0, "pass back to inspect the caster");
        Click(800, 575);
        Advance(2);
        yield return 0;
        Check(SkillReason(SkillOption(63)).Contains("第 3 轮恢复") && (int)Entity(63)["skillCooldown"]! == 2,
            "the caster can see when the skill will be ready");
        Capture("skill-spent");
        Go(Page.Home);

        _deckIndex = Array.IndexOf(Presets, "mixed");
        yield return 0;
        foreach (int step in DeployHotseatCorners()) yield return step;
        var forge = ButtonFor("熔城督军");
        _GuiInput(new InputEventMouseMotion { Position = forge });
        yield return 0;
        Check(_forecast!.BeforeCombat.Count(e => (string?)e["name"] == "buffed" && (int?)e["target"] == 63) == 2,
            "preview tempering before committing the quick skill");
        Capture("skill-immediate");
        Click(forge.X, forge.Y);
        while (Busy) yield return 0;
        yield return 0;
        Check(!MyPrompt && Seat == 0 && (int)Entity(63)["armorLeft"]! == Face(63).Armor + 2 &&
            (int)Entity(63)["tags"]!["atk"]! == Face(63).Attack + 2,
            "immediate tempering keeps priority and affects only the castellan");
        Go(Page.Home);
    }
}
