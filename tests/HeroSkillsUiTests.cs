using Godot;

namespace Prismfront;

public partial class Front
{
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

    private IEnumerable<int> ExerciseHeroSkills()
    {
        Vector2 ButtonFor(string name) => _hits.Single(h => h.Skill && h.Card!.Name == name).Box.GetCenter();
        yield return 0;
        foreach (int step in DeployHotseatCorners()) yield return step;
        var frost = ButtonFor("霜潮女王");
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
        var signature = _hits.Single(hit => hit.Card?.Id == "PF1_B25").Box.GetCenter();
        Click(signature.X, signature.Y);
        yield return 0;
        Check(_detail is { Id: "PF1_B25", Signature: true } && (int)View["seq"]! == before,
            "hero detail links to the signature without spending an action");
        Capture("skill-signature");
        Back();
        yield return 0;
        var scorch = ButtonFor("焚日祭司");
        Click(scorch.X, scorch.Y);
        yield return 0;
        _GuiInput(new InputEventMouseMotion { Position = Nexus(false).GetCenter() });
        yield return 0;
        Check(Target(2) && !Target(1) && _forecast!.BaseDamage[1] == 2, "preview scorch on the enemy base");
        _Input(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        yield return 0;
        Check(!MyPrompt && CanPass && (int)View["seq"]! == before, "escape cancels base targeting");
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
            (int)Entity(64)["armorLeft"]! == 2 && (int)View["players"]![0]!["crystals"]! == 3,
            "one skill action spends once, applies ice armor and hands over");
        Click(800, 575);
        Advance(.27f);
        yield return 0;
        Check(_cues.Any(c => c.Kind == "skill_used") && _cues.Any(c => c.Kind == "skill_triggered"),
            "active and triggered skills have cues");
        Capture("skill-cast");
        Advance(.19f);
        yield return 0;
        Capture("skill-trigger");
        Advance(2);
        yield return 0;
        var sun = ButtonFor("焚日祭司");
        Click(sun.X, sun.Y);
        yield return 0;
        Check(!MyPrompt && (int)View["seq"]! == before + 1 && _notice.Contains("晕眩"), "stunned skill disabled");
        var red = _hits.First(h => h.Hand && h.Card?.Faction == "red");
        Check(red.ColorLocked && red.Source == 0 && _hits.Any(h => h.Hand && h.Card?.Faction == "blue" && h.Source > 0),
            "stunning the only red hero locks red cards and leaves blue cards playable");
        ClickBox(red.Box);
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
