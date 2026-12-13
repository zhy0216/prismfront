using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private bool _selectMover;
    private bool Moving => _selected > 0 && Entity(_selected)?["slot"] != null;
    private Forecast? _forecast;
    private readonly Dictionary<int, int> _previewRows = [];
    private int _previewSlot = -1;
    private (int Mover, int Slot, string? Choice, int Skill)? _prediction;
    private IEnumerable<(Rect2 Box, string Key, string Label)> BranchChoices()
    {
        var prompt = Prompt!;
        var source = Face((int)prompt["source"]!);
        var script = GameMatch.Cards.GetProperty(source.Id).GetProperty("script");
        var branches = (_skillPrompt == null ? script : script.GetProperty("active")).GetProperty("chooseOne");
        int index = 0;
        foreach (var option in prompt["options"]!.AsArray())
        {
            string key = (string)option!;
            var branch = branches.EnumerateArray().Single(b => b.GetProperty("id").ValueEquals(key));
            var box = _skillPrompt == null ? new Rect2(1321, 696 + 83 * index, 248, 60)
                : new Rect2(1321, 687 + 63 * index, 248, 51);
            index++;
            yield return (box, key, branch.GetProperty("text").GetProperty("zh").GetString()!);
        }
    }

    private void ResetPlanning()
    {
        _skillPrompt = null;
        _selectMover = false;
        _forecast = null;
        _previewSlot = -1;
        _prediction = null;
    }

    private bool CanShift(int unit, int? slot = null) =>
        _skillPrompt == null && Legal["shift"] is JsonArray moves && moves.Any(m => (int)m!["unit"]! == unit &&
            (slot == null || (int)m["slot"]! == slot));

    private string PromptHint()
    {
        var prompt = Prompt!;
        Card spell = Face((int)prompt["source"]!);
        if (_skillPrompt != null)
        {
            var skill = _library.Heroes[spell.Id].Active;
            return $"{spell.Name}   ·   {skill.Name}   ·   {skill.Text}   右键取消";
        }
        bool second = prompt["firstTarget"] != null;
        string hint = spell.Id switch
        {
            "PF1_B01" => second ? "选择另一名友军交换位置" : "选择第一名友军",
            "PF1_G11" => second ? "选择要攻击的敌军" : "选择出击的友军",
            "PF1_R04" => "悬停预览，点击选择斜攻方向",
            "PF1_B15" => "悬停预览，选择抽牌或护甲",
            _ => spell.Text + "   点击目标"
        };
        return spell.Name + "   ·   " + hint;
    }

    // Recalculate only on a new snapshot or a change of hovered destination.
    private void UpdateForecast()
    {
        if (Busy || Watching && (LessonCaption == null || LastReplayFrame) ||
            (string?)View["phase"] != "actions" || _confirm || _detail != null)
        {
            _forecast = null;
            _prediction = null;
            _previewSlot = -1;
            return;
        }
        int mover = 0, skill = (int?)_skillPrompt?["source"] ?? 0;
        _previewSlot = -1;
        JsonNode? choice = null;
        if (MyPrompt)
        {
            if ((string?)Prompt!["kind"] == "choose_one")
            {
                foreach (var branch in BranchChoices())
                    if (branch.Box.HasPoint(_pointer)) choice = branch.Key;
            }
            else
            {
                foreach (var option in Prompt["options"]!.AsArray())
                {
                    var entity = Entity((int)option!);
                    bool mine = (int)entity["owner"]! == Seat;
                    var rect = entity["slot"] is { } pos ? Lane(mine, (int)pos) : Nexus(mine);
                    if (rect.HasPoint(_pointer)) choice = option;
                }
            }
        }
        else if (_selected != 0)
        {
            for (int i = 0; i < 9; i++)
                if (Lane(true, i).HasPoint(_pointer) && Accepts(i))
                {
                    _previewSlot = i;
                    mover = _selected;
                }
        }
        else if (CanPass && !_selectMover && At(_pointer) is { Source: > 0, Card.Spell: true } hand)
            mover = hand.Source;
        else if (CanPass && At(_pointer) is { Skill: true } button && SkillOption(button.Unit)?["options"] == null)
            skill = button.Unit;
        var key = (mover, _previewSlot, choice?.ToString(), skill);
        if (_prediction == key) return;
        _prediction = key;
        _forecast = GameMatch.Predict(View, mover, _previewSlot, choice, skill);
        if (_forecast == null && (mover != 0 && _previewSlot < 0 || skill != 0)) _forecast = GameMatch.Predict(View);
    }

    private void ShiftMarker(Rect2 box, int lane)
    {
        int sign = lane - (int)Entity(_selected)["slot"]!;
        var p = box.GetCenter() + Vector2.Right * sign * (6 * Mathf.Sin(_clock * 5));
        for (int i = -1; i <= 1; i++)
        {
            var start = p + Vector2.Right * sign * (i * 16 - 6);
            DrawPolyline([start - Vector2.Down * 14, start + Vector2.Right * sign * 12, start + Vector2.Down * 14],
                Alpha(Aqua, .7f + .15f * i), 4, true);
        }
    }

    private void ForecastLayer()
    {
        if (_previewSlot >= 0)
        {
            if (Moving) Panel(Lane(true, (int)Entity(_selected)["slot"]!), Alpha(Shadow, .73f), default, 10);
            int landing = _forecast?.Landing ?? _previewSlot;
            var slot = Lane(true, landing);
            if (landing != _previewSlot)
            {
                var from = Lane(true, _previewSlot).GetCenter();
                DrawDashedLine(from, slot.GetCenter(), Aqua, 3, 10);
                Text("跃迁", from.X, from.Y + 27, 19, Aqua);
            }
            PaintCard(Face(_selected), slot, Entity(_selected), true);
            Panel(slot, Alpha(Aqua, .12f), Aqua, 10, 2);
        }
        if (_forecast == null) return;
        foreach (var spawn in _forecast.Summons.Values)
        {
            var box = Lane(spawn.Seat == Seat, spawn.Slot);
            PaintCard(_library.Get(spawn.Card), box, faded: true, summon: spawn);
            Panel(box, Alpha(Aqua, .08f), Aqua, 10, 2);
            var label = box.GetCenter() + Vector2.Up * 20;
            Panel(Center(label, new(85, 28)), Ink, Aqua);
            Text("将召唤", label.X, label.Y, 17, Aqua);
        }
        _previewRows.Clear();
        foreach (var effect in _forecast.BeforeCombat) PreviewEffect(effect);
        foreach (var line in _forecast.Attacks)
        {
            bool mine = line.Seat == Seat;
            int up = mine ? -1 : 1;
            float x = Lane(mine, line.Slot).GetCenter().X + 36 * up;
            var color = mine ? Aqua : Coral;
            var start = new Vector2(x, 317 - 16 * up);
            // Leave space for a second attacker striking the same lane head-on.
            var end = new Vector2(x + 132 * line.Direction, 317 + 16 * up);
            Vector2 vector = (end - start).Normalized();
            Vector2 normal = vector.Orthogonal();
            Vector2 root = end - 12 * vector;
            DrawLine(start, root, Shadow, 9, true);
            DrawLine(start, root, color, 4, true);
            DrawColoredPolygon([end + 2 * vector, root + normal * 9, root - normal * 9], Ink);
            DrawColoredPolygon([end, root + normal * 7, root - normal * 7], color);
            if (!line.Open && line.Overflow == 0) continue;
            if (line.Overflow > 0) color = Gold;
            Vector2 badge = start.Lerp(end, .28f);
            Glow(badge, 74, 66, Alpha(color, .42f + .12f * Mathf.Sin(4 * _clock)));
            DrawCircle(badge, 12, Ink);
            DrawCircle(badge, 12, color, false, 1.5f, true);
            Text((line.Open ? line.Amount : line.Overflow).ToString(), badge.X, badge.Y - 1, 16, line.Open ? Ivory : Gold);
        }
        foreach (int id in _forecast.Fallen)
        {
            if (ForecastSlot(id) is not Rect2 card) continue;
            float y = Entity(id)?["skillUsed"] != null ? card.Position.Y + 20 : card.End.Y - 73;
            var p = new Vector2(card.Position.X + 15, y);
            float radius = 14 + Mathf.Sin(_clock * 4);
            Diamond(p, radius + 3, new("7b1a25"), Coral);
            foreach (int s in new[] { 1, -1 })
            {
                var d = new Vector2(s * 5, 5);
                DrawLine(p - d, p + d, Ivory, 2.8f, true);
            }
        }
    }

    private Rect2? ForecastSlot(int id)
    {
        if (_forecast!.Summons.TryGetValue(id, out var spawn)) return Lane(spawn.Seat == Seat, spawn.Slot);
        var unit = Entity(id);
        if (unit == null) return null;
        int? pos = id == _selected && _previewSlot >= 0 ? _forecast.Landing : (int?)unit["slot"];
        return pos == null ? null : Lane((int)unit["owner"]! == Seat, pos.Value);
    }

    private void PreviewEffect(JsonObject effect)
    {
        if ((int?)effect["target"] is not int id || ForecastSlot(id) is not Rect2 slot) return;
        var p = slot.GetCenter();
        string? kind = (string?)effect["name"];
        if (kind == "unit_moved" && id != _selected)
        {
            var target = Lane((int)Entity(id)["owner"]! == Seat, (int)effect["toSlot"]!).GetCenter();
            Trail(p, target, Math.Sign(p.X - target.X) * 48, Aqua, _clock % 1);
            return;
        }
        string value = kind switch
        {
            "damaged" when (bool?)effect["piercing"] == true => $"穿刺−{effect["amount"]}",
            "damaged" => $"−{effect["amount"]}",
            "armor_absorbed" => $"甲−{effect["amount"]}",
            "healed" => $"+{effect["amount"]}",
            "buffed" => BuffLabel((string)effect["ench"]!),
            "stunned" => "眩晕",
            "silenced" => "沉默",
            "destroyed" => "消灭",
            "shield_broken" => "破盾",
            _ => ""
        };
        if (value == "") return;
        // A played spell and a combat-start trigger may hit the same card.
        int row = _previewRows.GetValueOrDefault(id);
        _previewRows[id] = row + 1;
        p.Y += (Entity(id)?["skillUsed"] != null ? -16 : 16) - 35 * row;
        if (_forecast!.Fallen.Contains(id)) p.X += 10;
        var hue = kind == "armor_absorbed" ? Steel : kind is "healed" or "buffed" && value != "羸弱" ? Aqua : Coral;
        Panel(Center(p, new(97, 32)), Alpha(Ink, .93f), hue, 8);
        Text(value, p.X, p.Y - 1, 19, hue, width: 88);
    }

    private static string BuffLabel(string key)
    {
        var ench = GameMatch.Enchantments.GetProperty(key);
        if (ench.TryGetProperty("flags", out var flags))
        {
            if (flags.EnumerateArray().Any(f => f.ValueEquals("feeble"))) return "羸弱";
            if (flags.EnumerateArray().Any(f => f.ValueEquals("taunt")))
                return ench.TryGetProperty("mods", out var stats) ? $"嘲讽 +{stats.GetProperty("armor")}甲" : "嘲讽";
        }
        if (!ench.TryGetProperty("mods", out var mods)) return "圣盾";
        if (mods.TryGetProperty("direction", out var direction)) return direction.GetInt32() < 0 ? "左斜攻" : "右斜攻";
        if (mods.TryGetProperty("armor", out var armor)) return $"+{armor} 护甲";
        if (!mods.TryGetProperty("atk", out var atk)) return $"+{mods.GetProperty("health")} 上限";
        return mods.TryGetProperty("health", out var hp) ? $"+{atk}/+{hp}" : $"+{atk} 攻击";
    }

    private void Aim(Vector2 point, float size)
    {
        float radius = size + 3 * Mathf.Sin(_clock * 5);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi / 2 + _clock * .9f;
            DrawArc(point, radius, angle, angle + .94f, 18, Shadow, 5, true);
            DrawArc(point, radius, angle, angle + .94f, 18, Ivory, 2.4f, true);
            Spark(point + Vector2.FromAngle(angle) * radius, 7, Gold);
        }
    }

    private void LossBadge(float y, int hp, int loss)
    {
        bool lethal = loss >= hp;
        var p = new Vector2(76, y);
        if (lethal) Glow(p, 200, 166, Alpha(Coral, .55f + .18f * Mathf.Sin(_clock * 5)));
        var color = loss > 0 ? Coral : Mist;
        Panel(Center(p, new(73, 61)), lethal ? new("701525") : Alpha(Ink, .94f), color, 10);
        Text(lethal ? "致命" : "预伤", p.X, y - 13, 16, lethal ? Ivory : color, false);
        Text(loss == 0 ? "0" : $"−{loss}", p.X, y + 10, 23, Ivory);
    }
}
