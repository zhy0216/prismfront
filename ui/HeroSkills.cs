using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private JsonNode? SkillOption(int hero) =>
        Legal["useSkill"]?.AsArray().FirstOrDefault(row => (int)row!["hero"]! == hero);

    private string CooldownStatus(int rounds) => $"冷却中  ·  第 {(int)View["round"]! + rounds} 轮恢复";

    private static string PassiveStatus(string name, JsonNode? unit)
    {
        string? status = (string?)unit?["cardId"] switch
        {
            "PF1_HERO_TEMPEST" => $"雷能 {(int?)unit["charges"] ?? 0}/3",
            "PF1_HERO_SUN" => $"本轮 {(int?)unit["passiveUses"] ?? 0}/3",
            _ when unit?["deploymentBuff"] != null => "归队时 +2 攻",
            _ when (int?)unit?["passiveCooldown"] > 0 => $"冷却 {unit["passiveCooldown"]} 轮",
            _ => null
        };
        return $"被动 · {name}" + (status == null ? "" : $"    {status}");
    }

    private string SkillReason(JsonNode? option) => (string?)option?["reason"] switch
    {
        "skill_used" or "skill_cooldown" => CooldownStatus((int)option["cooldown"]!),
        "not_enough_crystals" => "魔力不足",
        "no_target" => "暂无可用目标",
        "silenced" => "已沉默",
        "stunned" => "已晕眩",
        "wrong_player" or "awaiting_input" => "等待对手",
        _ => ""
    };

    private void SkillButton(int id, Rect2 card)
    {
        if (SkillOption(id) is not { } option) return;
        var hero = Face(id);
        if (_library.Heroes[hero.Id].Active is not { } skill) return;
        bool ready = (Watching || Active) && (bool)option["legal"]!;
        int remaining = (int?)option["cooldown"] ?? 0;
        bool selected = (int?)_skillPrompt?["source"] == id;
        var box = SkillBox(card);
        var center = box.GetCenter();
        bool hover = box.HasPoint(_pointer) && _detail == null && !_drag && !_historyOpen;
        bool lit = selected || !Watching && hover && ready;
        if (lit) Glow(center, 194, 69, Alpha(Ally, .3f));
        Plate(box, !ready ? new("132128") : lit ? new("1c474b") : new("143639"),
            !ready ? new("38505a") : lit ? new("9affe9") : new("318f84"));
        Color text = ready ? lit ? Bright : new("92fff1") : new("7897a6");
        Hud(skill.Name, center.X - 20, center.Y, 17, text, 71);
        if (remaining > 0) Hud($"冷却{remaining}", center.X + 31, center.Y, 15, Gold);
        else
        {
            Icon(Glyph.Crystal, center + new Vector2(18, 0), 19, ready ? Colors.White : Slate);
            Figure(skill.Cost, center.X + 33, center.Y, 16, ready ? new("b6f9ff") : text);
        }
        if (Watching)
        {
            _hits.Add(new(box, () => _detail = hero, hero, Unit: id, Skill: true));
            return;
        }
        _hits.Add(new(box, () =>
        {
            if (selected) { Back(); return; }
            if (!Active || View["pendingInput"] != null) return;
            if (!ready)
            {
                _audio.Play(Sound.Invalid);
                Notify($"{hero.Name}  ·  {skill.Name}  ·  {SkillReason(option)}");
                return;
            }
            _selected = 0;
            _cardPrompt = null;
            _towerSkill = null;
            if (option["options"] is not JsonArray choices)
            {
                CastSkill(id);
                return;
            }
            _skillPrompt = SkillPrompt(id, choices);
            _hits.Clear();
            _audio.Play(Sound.Pick);
        }, hero, Source: Active && !MyPrompt && CanShift(id) ? id : 0, Unit: id, Skill: true));
    }

    // Keep aiming local. Only an entire option from the public list can leave
    // the client, so cancelling after the first click never costs an action.
    private JsonObject SkillPrompt(int id, JsonArray choices, int? first = null)
    {
        var prompt = new JsonObject { ["source"] = id, ["player"] = Seat, ["firstTarget"] = first };
        if (choices[0] is JsonObject pick)
        {
            bool direction = first != null && pick["direction"] != null;
            string key = pick["slot"] != null ? "slot" : first == null ? "target" : "second";
            prompt["kind"] = direction ? "choose_one" : key == "slot" ? "select_slot" : "select_target";
            prompt["options"] = direction ? new JsonArray("left", "right") :
                new JsonArray(choices.Where(c => first == null || (int?)c!["target"] == first)
                    .Select(c => (int)c![key]!).Distinct().Select(n => (JsonNode?)n).ToArray());
        }
        else
        {
            prompt["kind"] = choices[0]!.GetValueKind() == System.Text.Json.JsonValueKind.String
                ? "choose_one" : "select_target";
            prompt["options"] = choices.DeepClone();
        }
        return prompt;
    }

    private bool SelectingSlot => (string?)_skillPrompt?["kind"] == "select_slot";
    private bool SelectingDirection => (string?)_skillPrompt?["kind"] == "choose_one" &&
        _skillPrompt["firstTarget"] != null;

    private JsonNode? SkillChoice(JsonNode choice)
    {
        int hero = (int)_skillPrompt!["source"]!;
        var options = SkillOption(hero)!["options"]!.AsArray();
        if (options[0] is not JsonObject) return choice;
        if (SelectingSlot) return options.First(c => (int)c!["slot"]! == (int)choice);
        if ((int?)_skillPrompt["firstTarget"] is not int first) return null;
        return options.First(c => (int)c!["target"]! == first && (SelectingDirection
            ? (int)c["direction"]! == (choice.GetValue<string>() == "left" ? -1 : 1)
            : (int)c["second"]! == (int)choice));
    }

    private void ChooseSkillTarget(JsonNode choice)
    {
        int hero = (int)_skillPrompt!["source"]!;
        if (SkillChoice(choice) is { } final) CastSkill(hero, final);
        else
        {
            _skillPrompt = SkillPrompt(hero, SkillOption(hero)!["options"]!.AsArray(), (int)choice);
            _hits.Clear();
            _audio.Play(Sound.Pick);
        }
    }

    private void CastSkill(int hero, JsonNode? chosen = null)
    {
        if (!Active || (bool?)SkillOption(hero)?["legal"] != true) return;
        var intent = new JsonObject { ["t"] = "use_skill", ["hero"] = hero };
        if (chosen != null) intent["chosen"] = chosen.DeepClone();
        Send(intent);
    }
}
