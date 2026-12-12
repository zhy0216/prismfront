using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private bool _selectMover;
    private bool Moving => _selected > 0 && Entity(_selected)?["slot"] != null;
    private Forecast? _forecast;
    private int _previewSlot = -1;
    private (int Mover, int Slot, string? Choice)? _prediction;
    private static readonly Rect2 LeftChoice = new(1321, 696, 248, 60), RightChoice = new(1321, 779, 248, 60);

    private void ResetPlanning()
    {
        _selectMover = false;
        _forecast = null;
        _previewSlot = -1;
        _prediction = null;
    }

    private bool CanShift(int unit, int? slot = null) =>
        Legal["shift"] is JsonArray moves && moves.Any(m => (int)m!["unit"]! == unit &&
            (slot == null || (int)m["slot"]! == slot));

    private string PromptHint()
    {
        var prompt = View["pendingInput"]!;
        Card spell = Face((int)prompt["source"]!);
        bool second = prompt["firstTarget"] != null;
        string hint = spell.Id switch
        {
            "PF1_B01" => second ? "选择另一名友军交换位置" : "选择第一名友军",
            "PF1_G11" => second ? "选择要攻击的敌军" : "选择出击的友军",
            "PF1_R04" => "悬停预览，点击选择斜攻方向",
            _ => spell.Text + "   点击目标"
        };
        return spell.Name + "   ·   " + hint;
    }

    // Recalculate only on a new snapshot or a change of hovered destination.
    private void UpdateForecast()
    {
        if (Busy || Watching || (string?)View["phase"] != "actions" || _confirm || _detail != null)
        {
            _forecast = null;
            _prediction = null;
            _previewSlot = -1;
            return;
        }
        int mover = 0;
        _previewSlot = -1;
        JsonNode? choice = null;
        if (MyPrompt)
        {
            if ((string?)View["pendingInput"]!["kind"] == "choose_one")
            {
                if (LeftChoice.HasPoint(_pointer)) choice = "left";
                if (RightChoice.HasPoint(_pointer)) choice = "right";
            }
            else
            {
                foreach (var option in View["pendingInput"]!["options"]!.AsArray())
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
        var key = (mover, _previewSlot, choice?.ToString());
        if (_prediction == key) return;
        _prediction = key;
        _forecast = GameMatch.Predict(View, mover, _previewSlot, choice);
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
            if (!line.Open) continue;
            Vector2 badge = start.Lerp(end, .28f);
            Glow(badge, 74, 66, Alpha(color, .42f + .12f * Mathf.Sin(4 * _clock)));
            DrawCircle(badge, 12, Ink);
            DrawCircle(badge, 12, color, false, 1.5f, true);
            Text(line.Amount.ToString(), badge.X, badge.Y - 1, 16, Ivory);
        }
        foreach (int id in _forecast.Fallen)
        {
            var unit = Entity(id);
            int? pos = id == _selected && _previewSlot >= 0 ? _forecast.Landing : (int?)unit["slot"];
            if (pos == null) continue;
            var card = Lane((int)unit["owner"]! == Seat, pos.Value);
            var p = new Vector2(card.End.X - 14, card.End.Y - 73);
            float radius = 14 + Mathf.Sin(_clock * 4);
            Diamond(p, radius + 3, new("7b1a25"), Coral);
            foreach (int s in new[] { 1, -1 })
            {
                var d = new Vector2(s * 5, 5);
                DrawLine(p - d, p + d, Ivory, 2.8f, true);
            }
        }
    }

    private void PreviewEffect(JsonObject effect)
    {
        if ((int?)effect["target"] is not int id || (int?)Entity(id)["slot"] is not int slot) return;
        bool mine = (int)Entity(id)["owner"]! == Seat;
        var p = Lane(mine, slot).GetCenter();
        string? kind = (string?)effect["name"];
        if (kind == "unit_moved" && id != _selected)
        {
            var target = Lane(mine, (int)effect["toSlot"]!).GetCenter();
            Trail(p, target, Math.Sign(p.X - target.X) * 48, Aqua, _clock % 1);
            return;
        }
        string value = kind switch
        {
            "damaged" => $"−{effect["amount"]}",
            "healed" => $"+{effect["amount"]}",
            "buffed" => BuffLabel((string)effect["ench"]!),
            "stunned" => "眩晕",
            "silenced" => "沉默",
            "destroyed" => "消灭",
            "shield_broken" => "破盾",
            _ => ""
        };
        if (value == "") return;
        p.Y += kind == "healed" ? -22 : 16;
        var hue = kind is "healed" or "buffed" ? Aqua : Coral;
        Panel(Center(p, new(77, 32)), Alpha(Ink, .93f), hue, 8);
        Text(value, p.X, p.Y - 1, 19, hue);
    }

    private static string BuffLabel(string key)
    {
        var ench = GameMatch.Enchantments.GetProperty(key);
        if (!ench.TryGetProperty("mods", out var mods)) return "圣盾";
        return mods.TryGetProperty("atk", out var atk) ? $"+{atk}/+{mods.GetProperty("health")}" : $"+{mods.GetProperty("health")} 上限";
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
