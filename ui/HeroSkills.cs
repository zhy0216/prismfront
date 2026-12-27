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
        CommandButton(PassButton, LastReplayFrame ? "重新播放" : _index > 0 ? "继续预览" : "播放技能", PrimaryAction, true, !Busy, 24);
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

    private static string SkillHeading(HeroSkill skill, JsonNode? unit) => skill.IsActive
        ? $"主动 · {skill.Name}    {skill.Cost} 魔力    {skill.Timing}" : PassiveStatus(skill.Name, unit);

    private static string PassiveStatus(string name, JsonNode? unit)
    {
        string? status = (string?)unit?["cardId"] switch
        {
            "PF1_HERO_TEMPEST" => LightningStatus((int?)unit["passiveUses"] ?? 0, (int?)unit["passiveCooldown"] ?? 0),
            "PF1_HERO_FERRY" => (int?)unit["passiveUses"] > 0 ? "本轮已换防" : "换防就绪",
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

    private const float SkillSide = 34, SkillTop = 74;

    private static Rect2 SkillBox(Rect2 card, bool active, bool paired)
    {
        float k = card.Size.X / LaneWidth;
        float x = (LaneWidth - SkillSide) / 2;
        if (paired) x += (active ? 1 : -1) * (SkillSide / 2 + 2);
        return new(card.Position + new Vector2(x, SkillTop) * k, Vector2.One * (SkillSide * k));
    }

    private static Rect2 SkillBadge(Rect2 box)
    {
        float k = box.Size.X / SkillSide;
        // Include the vertical tips of the slightly taller mana diamond.
        return Center(box.End - Vector2.One * (6 * k), new Vector2(20, 22) * k);
    }

    private void SkillPainting(HeroSkill skill, Rect2 box, Color edge, float weight = 1, Color? tint = null)
    {
        DrawTextureRectRegion(_skillIcons, box, skill.Icon, tint);
        Plate(box, default, edge, weight);
    }

    private bool WrapSkillText(HeroSkill skill, float width) =>
        skill.Caption.Length == 2 && _sans.GetStringSize(skill.Text, fontSize: 16).X > width;

    // Give the painting the height of the whole entry, with no counters covering it.
    private void SkillEntry(HeroSkill skill, string heading, Rect2 icon, float width, int size, bool wrap)
    {
        var color = skill.IsActive ? Cyan : Gold;
        SkillPainting(skill, icon, color);
        float x = icon.End.X + 12, y = icon.GetCenter().Y;
        RulesText(heading, x, y - (wrap ? 23 : 14), size, color, width, false);
        if (wrap)
        {
            RulesText(skill.Caption[0], x, y, 18, Bright, width, false);
            RulesText(skill.Caption[1], x, y + 23, 18, Bright, width, false);
        }
        else RulesText(skill.Text, x, y + 14, 18, Bright, width, false);
    }

    private void UnitSkills(HeroProfile profile, Rect2 card, JsonNode unit, Hit? board)
    {
        // Forecasts and moving portraits only paint the icons. During aiming
        // the entire card, including both squares, belongs to the target.
        bool inspect = !Choosing && View["pendingInput"] == null && !BattleModal && (string?)View["phase"] == "actions";
        bool silenced = (bool?)unit["flags"]?["silenced"] == true;
        foreach (var skill in profile.Skills)
        {
            var box = SkillBox(card, skill.IsActive, profile.SkillCount == 2);
            int remaining = (int?)unit[skill.IsActive ? "skillCooldown" : "passiveCooldown"] ?? 0;
            bool ready = inspect && skill.IsActive && remaining == 0 && board is { Slot: >= 0 } && Active &&
                (bool?)SkillOption(board.Unit)?["legal"] == true;
            bool selected = skill.IsActive && (int?)_skillPrompt?["source"] == (int)unit["id"]!;
            bool hover = false;
            int? charge = !skill.IsActive && profile.Hero.Id == "PF1_HERO_TEMPEST" ? (int?)unit["passiveUses"] : null;
            if (inspect && board != null)
            {
                // The lower-right counter protrudes slightly beyond the square.
                var hit = board with
                {
                    Box = box, Skill = skill,
                    Extension = skill.IsActive || remaining > 0 ? SkillBadge(box) : null,
                    Click = ready ? () => PickSkill(board.Unit) : null
                };
                _hits.Add(hit);
                hover = !Busy && !_drag && hit.Contains(_pointer);
            }
            SkillTile(skill, box, ready, selected, hover, silenced, remaining, charge);
        }
    }

    private void SkillTile(HeroSkill skill, Rect2 box, bool ready, bool selected, bool hover, bool silenced,
        int remaining, int? charge)
    {
        float k = box.Size.X / SkillSide;
        var center = box.GetCenter();
        bool lit = selected || ready && hover;
        bool unavailable = skill.IsActive && !ready && !selected;
        Color edge = selected ? Ivory : ready ? Cyan : skill.IsActive ? Slate : Gold;
        if (ready || selected) Glow(center, 78 * k, 76 * k, Alpha(Ally, lit ? .82f : .46f));
        DrawRect(box.Grow(1.5f * k), Alpha(Shadow, .95f));
        Color tint = remaining > 0 || silenced ? new("687784") : unavailable ? new("bac7d4") : Colors.White;
        SkillPainting(skill, box, hover ? Bright : edge, (ready || selected ? 2 : 1.3f) * k, tint);
        if (lit)
        {
            float phase = _clock * .85f % 1;
            Flare(box.Position + Vector2.Right * (phase * box.Size.X), Cyan, 15 * k, Envelope(phase));
        }
        // Both counters leave the silhouette readable. A round gold timer
        // replaces the blue mana diamond until the skill comes off cooldown.
        if (remaining > 0)
        {
            var dial = SkillBadge(box).GetCenter();
            float start = -Mathf.Pi / 2;
            DrawCircle(dial, 10 * k, Shadow, antialiased: true);
            DrawCircle(dial, 8.5f * k, SlateEdge, false, 2 * k, true);
            DrawArc(dial, 8.5f * k, start, start + Mathf.Tau * Clamp((float)remaining / Math.Max(1, skill.Cooldown)),
                32, Gold, 2 * k, true);
            Hud(remaining.ToString(), dial.X, dial.Y, Math.Max(1, Mathf.RoundToInt(16 * k)), Ivory, 15 * k, true);
        }
        else if (skill.IsActive)
        {
            var cost = SkillBadge(box).GetCenter();
            Diamond(cost, 10 * k, ready || selected ? new("096b9f") : new("223a52"), ready ? Cyan : Slate, 1.08f, .22f);
            Hud(skill.Cost.ToString(), cost.X, cost.Y, Math.Max(1, Mathf.RoundToInt(15 * k)), Bright, 13 * k, true);
        }
        if (charge is int amount)
        {
            var counter = center + Vector2.Right * (31 * k);
            Plate(Center(counter, new Vector2(22, 24) * k), Ink, Steel);
            Hud(amount.ToString(), counter.X, counter.Y, Math.Max(1, Mathf.RoundToInt(17 * k)), Steel, 20 * k, true);
        }
    }

    private void PickSkill(int id)
    {
        if (!Active || Choosing || View["pendingInput"] != null || SkillOption(id) is not { } option ||
            (bool?)option["legal"] != true) return;
        if (option["options"] is not JsonArray choices)
        {
            CastSkill(id);
            return;
        }
        _skillPrompt = SkillPrompt(id, choices);
        _hits.Clear();
        _audio.Play(Sound.Pick);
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
