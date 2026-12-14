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
        Back();
        yield return 0;
        var slot = Lane(true, 1).GetCenter();
        BeginDrag(horse, slot);
        yield return 0;
        Check(_forecast!.Attacks.Any(a => a is { Seat: 0, Slot: 1, Amount: 5, Open: true }),
            "preview combines a green bonus and the khan's red aura");
        Capture("alliance-entry");
        Release();
        while (Busy) yield return 0;
        yield return 0;
        Check(_quick && Seat == 0 && (int)Entity(5)["tags"]!["atk"]! == 5, "courser retains the turn");
        var dance = Held("PF1_G27");
        Click(dance.X, dance.Y);
        yield return 0;
        _GuiInput(new InputEventMouseMotion { Position = slot });
        yield return 0;
        Check(MyPrompt && _forecast!.Attacks.Any(a => a is { Seat: 0, Slot: 1, Amount: 7 }) &&
            _forecast.BeforeCombat.Count(e => (string?)e["name"] == "buffed") == 4,
            "red support previews both armor and attack for the horse and khan");
        Capture("alliance-dance");
        Click(slot.X, slot.Y);
        while (Busy && !_handover) yield return 0;
        Check(_handover && Seat == 1 && (int)Entity(5)["tags"]!["atk"]! == 7 &&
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
        Check(!MyPrompt && (int)View["seq"]! == before + 1 && _notice.Contains("眩晕"), "stunned skill disabled");
        Go(Page.Home);
        _deckIndex = Array.IndexOf(Presets, "spread");
        yield return 0;
        foreach (int step in DeployHotseatCorners()) yield return step;
        var thorns = ButtonFor("荆棘女爵");
        _GuiInput(new InputEventMouseMotion { Position = thorns });
        yield return 0;
        Check(_forecast!.BeforeCombat.Any(e => (string?)e["ench"] == "PF1_G16_ENCH"), "preview an immediate skill");
        Capture("skill-immediate");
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
        Check(_forecast!.Attacks.Any(a => a is { Seat: 0, Slot: 0, Direction: -1, Amount: 6, Open: true }),
            "preview diagonal skill and its attack aura");
        Capture("skill-direction");
        Click(left.X, left.Y);
        yield return 0;
        Check(_handover && (int)Entity(63)["tags"]!["direction"]! == -1, "commit a skill branch");
        Click(800, 575);
        Advance(2);
        yield return 0;
        Click(thorns.X, thorns.Y);
        yield return 0;
        Check(_handover && (int)Entity(67)["armorLeft"]! == 4 && Entity(67)["flags"]!["taunt"] != null,
            "immediate skill goes straight to the other seat");
        Click(800, 575);
        Advance(2);
        yield return 0;
        Check(SkillReason(SkillOption(63)).Contains("第 3 轮恢复") && (int)Entity(63)["skillCooldown"]! == 2,
            "the caster can see when the skill will be ready");
        Capture("skill-spent");
        Go(Page.Home);
    }
}
