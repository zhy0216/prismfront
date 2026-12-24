using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private bool PreviewingSkill => _recording?.IsSkillPreview == true;

    private void PreviewSkill(HeroProfile profile, int seat = 0)
    {
        if (profile.Active is not { } skill) return;
        var title = $"{profile.Hero.Name}   ·   {skill.Name}    {skill.Text}";
        var clip = Recording.PreviewSkill(profile.Hero.Id, title, seat);
        SelectHero(profile);
        Watch(clip, seat);
        _nextFrame = _clock + .7f;
    }

    // Follow the same faction and portrait order as the gallery.
    private HeroProfile[] PreviewHeroes() => _library.Heroes.Values.Where(h => h.Active != null)
        .OrderBy(h => Array.IndexOf(Factions, h.Hero.Faction)).ToArray();

    private void CyclePreview(int step)
    {
        var heroes = PreviewHeroes();
        int index = (Array.IndexOf(heroes, _profile) + heroes.Length + step) % heroes.Length;
        PreviewSkill(heroes[index], Seat);
    }

    private void SkillPreviewControls()
    {
        CommandButton(TowerButton, "返回图鉴", Back);
        CommandButton(PassButton, LastReplayFrame ? "重新播放" : "播放技能", PrimaryAction, true, !Busy, 24);
        DeckArrow(1328, 841, -1, () => CyclePreview(-1));
        DeckArrow(1524, 841, 1, () => CyclePreview(1));
        Hud(_profile.Hero.Name, 1426, 841, 19, _profile.Hero.Tint, 136);
    }

    private JsonNode? SkillOption(int hero) =>
        Legal["useSkill"]?.AsArray().FirstOrDefault(row => (int)row!["hero"]! == hero);

    private string CooldownStatus(int rounds) => $"冷却中  ·  第 {(int)View["round"]! + rounds} 轮恢复";

    private static string SkillKind(JsonObject effect) => (bool?)effect["passive"] == true ? "被动" : "主动";

    private static string CooldownLabel(JsonObject effect) => (string?)effect["name"] == "skill_refreshed"
        ? $"刷新{SkillKind(effect)}" : $"{SkillKind(effect)}−{effect["amount"]}轮";

    private static string PassiveStatus(string name, JsonNode? unit)
    {
        string? status = (string?)unit?["cardId"] switch
        {
            "PF1_HERO_TEMPEST" => LightningStatus((int?)unit["passiveUses"] ?? 0, (int?)unit["passiveCooldown"] ?? 0),
            _ when unit?["deploymentBuff"] != null => "归队时 +2 攻",
            _ when (int?)unit?["passiveCooldown"] > 0 => $"冷却 {unit["passiveCooldown"]} 轮",
            _ => null
        };
        return $"被动 · {name}" + (status == null ? "" : $"    {status}");
    }

    private static string LightningStatus(int charge, int cooldown) =>
        $"下次 {charge} 伤" + (cooldown > 0 ? $"    冷却 {cooldown} 轮" : "");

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
        bool hover = box.HasPoint(_pointer) && !_drag && !BattleModal;
        bool lit = selected || !Watching && hover && ready;
        var hue = MagicColor(ThemeOf(hero));
        if (lit) Glow(center, 202, 77, Alpha(hue, .57f));
        Plate(box, !ready ? new("132128") : lit ? new("1c474b") : new("143639"),
            !ready ? new("38505a") : lit ? new("9affe9") : new("318f84"));
        if (lit)
        {
            // Keep the cost and skill name clear as the highlight travels.
            float phase = _clock * .85f % 1;
            var edge = new Vector2(box.End.X, box.Position.Y);
            Ribbon(box.Position, edge, Vector2.Zero, Math.Max(phase - .57f, 0), phase, hue, 7, Envelope(phase));
            Flare(box.Position.Lerp(edge, phase), hue, 19, Envelope(phase));
        }
        Color text = ready ? lit ? Bright : new("92fff1") : new("7897a6");
        if (remaining > 0)
        {
            float scale = Math.Min(1, box.Size.X / 128);
            Hud(skill.Name, center.X - 31 * scale, center.Y, 17, text, 56 * scale);
            Hud("冷却", center.X + 14 * scale, center.Y, 14, Gold, 28 * scale);
            var dial = center + Vector2.Right * (46 * scale);
            DrawCircle(dial, 12, SlateEdge, false, 2.5f, true);
            float start = -Mathf.Pi / 2;
            DrawArc(dial, 12, start, start + Mathf.Tau * Clamp((float)remaining / skill.Cooldown), 32, Gold, 2.5f, true);
            Figure(remaining, dial.X, dial.Y, 16, Ivory);
        }
        else
        {
            Hud(skill.Name, center.X - 20, center.Y, 17, text, Math.Min(71, box.Size.X - 48));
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

    private bool SelectingSlot => (string?)Prompt?["kind"] == "select_slot";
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
