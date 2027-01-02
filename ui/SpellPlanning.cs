using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    // Reuse the rules' public-board trial for aiming. No card leaves the hand
    // and the other player sees nothing until the final choice is committed.
    private JsonObject? SpellPrompt(int id)
    {
        var card = Face(id);
        if (!card.Spell || !GameMatch.Definitions[card.Id].Play.RequiresChoice) return null;
        return GameMatch.Trial(View, id, 0)?.PendingInput;
    }

    private sealed record PlannedSpell(int Seat, int Source, int Sequence, JsonNode Choice, JsonNode? Second);
    private PlannedSpell? _plannedSpell;
    private sealed record SpellWarning(PlannedSpell Plan, string Message);
    private SpellWarning? _spellWarning;
    private bool AimingSpell => (string?)_cardPrompt?["kind"] == "select_target" && Active;

    // Include units and bases outside the legal options so a missed drop can
    // explain the restriction and leave the current choice intact.
    private int? HoveredSpellTarget()
    {
        if (!AimingSpell) return null;
        if (At(_pointer) is { Unit: > 0 } hit && Entity(hit.Unit)["slot"] != null) return hit.Unit;
        if (Nexus(true).HasPoint(_pointer)) return (int)View["players"]![Seat]!["baseId"]!;
        if (Nexus(false).HasPoint(_pointer)) return (int)View["players"]![1 - Seat]!["baseId"]!;
        return null;
    }

    private string SpellTargetName(int id)
    {
        var entity = Entity(id);
        string side = (int)entity["owner"]! == Seat ? "己方" : "敌方";
        return entity["slot"] is { } slot ? $"{side}第 {(int)slot + 1} 格的{Face(id).Name}" : side + "基地";
    }

    private (int Target, string Message)? HoveredSpellWarning()
    {
        if (HoveredSpellTarget() is not int id) return null;
        if (!Target(id)) return (id, $"「{Face(_selected).Name}」不能指定{SpellTargetName(id)}，请{PromptHint()}");
        if (_completePrediction && _forecast != null &&
            SpellRisk(_forecast.BeforeCombat, id, (int?)_cardPrompt!["firstTarget"]) is { } risk)
            return (id, risk);
        return null;
    }

    // Inspect only the spell's own effects on the selected targets. Combat
    // damage, counterattacks and hero passives have different sources.
    private string? SpellRisk(IEnumerable<JsonObject> effects, int target, int? first)
    {
        foreach (var effect in effects)
        {
            if ((int?)effect["source"] != _selected || (int?)effect["target"] is not int id ||
                (id != target && id != first)) continue;
            bool mine = (int)Entity(id)["owner"]! == Seat;
            string? result = (string?)effect["name"] switch
            {
                "damaged" when mine => $"将受到 {effect["amount"]} 点{((bool?)effect["piercing"] == true ? "透甲" : "")}伤害",
                "armor_absorbed" when mine => $"将失去 {effect["amount"]} 点护甲",
                "shield_broken" when mine => "将失去圣盾",
                "destroyed" when mine => $"将被{DestroyLabel(effect)}",
                "unit_removed" when mine && !Face(id).IsCopy => "将被永久移除，无法归队",
                "buffed" when !mine && effect["ench"] is { } key &&
                    Enchantment.FromSnapshot(key) is { Harmful: false } grant => $"将获得{BuffLabel(grant)}",
                "healed" when !mine => $"将恢复 {effect["amount"]} 点生命",
                "skill_refreshed" when !mine => $"将刷新{SkillKind(effect)}技能",
                "skill_cooled" when !mine => $"的{SkillKind(effect)}技能将加速 {effect["amount"]} 轮",
                _ => null
            };
            if (result != null) return SpellTargetName(id) + result;
        }
        return null;
    }

    private void ConfirmSpell(JsonNode choice)
    {
        if (!Active || _cardPrompt == null) return;
        if (!_cardPrompt["options"]!.AsArray().Any(v => JsonNode.DeepEquals(v, choice)))
        {
            if (AimingSpell) _audio.Play(Sound.Invalid);
            return;
        }
        var first = _cardPrompt["firstTarget"];
        var trial = GameMatch.Trial(View, _selected, 0)!;
        if (first != null) trial.Effects.Respond(first);
        trial.Effects.Respond(choice);
        if (trial.PendingInput != null)
        {
            _cardPrompt = trial.PendingInput;
            _hits.Clear();
            return;
        }
        var plan = new PlannedSpell(Seat, _selected, (int)View["seq"]! + 1, first ?? choice, first == null ? null : choice);
        if (AimingSpell && SpellRisk(trial.EventLog.OfType<JsonObject>(), (int)choice, (int?)first) is { } warning)
        {
            _spellWarning = new(plan, warning);
            _hits.Clear();
            return;
        }
        Play(_selected, 0, plan);
    }

    // Match the existing play_card → respond protocol, including remote matches.
    // Never answer a different, timed-out or reconnected prompt with a stale choice.
    private void SubmitPlannedChoice(JsonObject view, int seat)
    {
        var plan = _plannedSpell!;
        _plannedSpell = null;
        if (!_session.CanSubmit || seat != plan.Seat || (int)view["seq"]! != plan.Sequence ||
            view["pendingInput"] is not JsonObject prompt || (int?)prompt["source"] != plan.Source ||
            (int?)prompt["player"] != seat || !prompt["options"]!.AsArray().Any(v => JsonNode.DeepEquals(v, plan.Choice)))
            return;
        if (plan.Second != null) _plannedSpell = new(seat, plan.Source, plan.Sequence + 1, plan.Second, null);
        _session.Submit(new() { ["seq"] = plan.Sequence, ["t"] = "respond", ["chosen"] = plan.Choice.DeepClone() });
    }
}
