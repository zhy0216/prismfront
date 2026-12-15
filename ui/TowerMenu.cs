using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private bool _towerOpen;
    private string? _towerSkill;
    private bool PickingMover => _towerSkill == "shift" && _selected == 0;
    private bool Recalling => _towerSkill == "recall";
    private bool QuickReady => (bool?)View["players"]![Seat]!["quickReady"] == true;

    private static (Glyph Icon, string Name, string Description) TowerInfo(string skill) => skill switch
    {
        "shift" => (Glyph.TowerShift, "调遣", "移动友军到任意己方格，有友军则互换。"),
        "purify" => (Glyph.Purify, "净化", "解除一名友军的负面效果，或驱散一名敌军的增益。"),
        "bounce" => (Glyph.Bounce, "弹回", "友方英雄返回复燃泉，随从回手，衍生随从消散。"),
        "recall" => (Glyph.Recall, "召回", "从复燃泉选一名英雄，放入空格或顶替己方英雄。"),
        "initiative" => (Glyph.Initiative, "抢先", "继续行动，本轮下一张牌或下一个技能获得迅捷。"),
        "draw" => (Glyph.TowerDraw, "抽卡", "从己方牌库抽 1 张牌。"),
        _ => throw new ArgumentOutOfRangeException(nameof(skill))
    };

    // Only submit complete, server-offered actions. A portrait can be selected
    // if at least one of its destinations is legal.
    private JsonObject? TowerIntent(string skill, int? unit = null, int? slot = null)
    {
        foreach (var row in Legal["actions"]!.AsArray())
            if ((string?)row!["t"] == "tower_skill" && row["intent"] is JsonObject intent &&
                (string?)intent["skill"] == skill && (int?)intent["unit"] == unit &&
                (slot == null || (int?)intent["slot"] == slot)) return intent;
        return null;
    }

    private JsonObject? TowerTarget(int unit) =>
        _towerSkill is "purify" or "bounce" ? TowerIntent(_towerSkill, unit) : null;

    private void PickTowerSkill(string skill)
    {
        if (!Active) return;
        _towerOpen = false;
        _hits.Clear();
        if (TowerIntent(skill) is { } instant) Send(instant.DeepClone().AsObject());
        else _towerSkill = skill;
    }

    private const int TowerRowStep = 68;
    private int TowerTop => 580 - Legal["towerSkills"]!.AsArray().Count * TowerRowStep;
    private Rect2 TowerRow(int index) => new(1060, TowerTop + 67 + index * TowerRowStep, 474, 62);

    private JsonObject? HoveredTowerIntent()
    {
        int i = 0;
        foreach (var option in Legal["towerSkills"]!.AsArray())
            if (TowerRow(i++).HasPoint(_pointer)) return TowerIntent((string)option!["skill"]!);
        return null;
    }

    private void TowerMenu()
    {
        _hits.Clear();
        _hits.Add(new(ScreenRect, Back));
        int top = TowerTop;
        var panel = new Rect2(1044, top, 506, 655 - top);
        _hits.Add(new(panel, null));
        DrawRect(ScreenRect, new("030b144c"));
        DrawStyleBox(_cardShadow, panel);
        Plate(panel, new("0b1c2a"), new("568485"));
        GradientBar(new(1045, top + 1, 504, 58), new("153b44"), new("102536"));
        Icon(Glyph.Tower, new(1077, top + 30), 27, Cyan);
        Hud("塔技能", 1131, top + 30, 22, Bright);
        Hud("本轮同一技能每用一次，费用再加 1", 1340, top + 31, 16, Muted, 302);
        var close = new Rect2(1497, top + 11, 38, 38);
        Icon(Glyph.Close, close.GetCenter(), 21, close.HasPoint(_pointer) ? Cyan : Bright);
        _hits.Add(new(close, Back));

        int i = 0;
        foreach (var option in Legal["towerSkills"]!.AsArray())
        {
            string skill = (string)option!["skill"]!;
            var (icon, label, text) = TowerInfo(skill);
            int cost = (int)option["cost"]!, uses = (int)option["uses"]!;
            var box = TowerRow(i++);
            float y = box.GetCenter().Y;
            bool enabled = Active && (bool)option["legal"]!;
            bool hover = enabled && box.HasPoint(_pointer);
            var tint = !enabled ? Slate : hover ? Bright : Cyan;
            Plate(box, hover ? new("1c494f") : enabled ? new("143243") : new("101f2e"),
                hover ? Cyan : enabled ? new("387276") : new("263c4b"));
            if (hover) DrawRect(new(box.Position, new(3, box.Size.Y)), Cyan);
            Icon(icon, new(1093, y), 36, tint);
            Hud(label, 1125, y - 12, 20, enabled ? Bright : Slate, 54, alignment: HorizontalAlignment.Left);
            string status = (string?)option["reason"] switch
            {
                "not_enough_crystals" => "光晶不足",
                "empty_deck" => "牌库已空",
                "no_target" when skill == "recall" => "暂无可召回的英雄或落点",
                "no_target" => "暂无可用目标",
                _ when uses > 0 => $"本轮已用 {uses} 次",
                _ => ""
            };
            Hud(status, 1183, y - 11, 15, enabled ? Gold : Muted, 245, alignment: HorizontalAlignment.Left);
            Hud(text, 1125, y + 13, 15, enabled ? Muted : Slate, 398, alignment: HorizontalAlignment.Left);
            Icon(Glyph.Crystal, new(1480, y - 11), 21, enabled ? Colors.White : Slate);
            Figure(cost, 1508, y - 11, 20, enabled ? uses > 0 ? Gold : Cyan : Slate);
            if (enabled) _hits.Add(new(box, () => PickTowerSkill(skill)));
        }
    }

    private void TowerCommand()
    {
        bool enabled = Active && CanPass;
        CommandButton(TowerButton, "", () => { _towerOpen = true; _hits.Clear(); }, enabled: enabled);
        Color tint = enabled ? Bright : new("7992a6");
        Icon(Glyph.Tower, new(1360, 694), 26, enabled ? Cyan : tint);
        Hud("塔 技 能", 1427, 694, 20, tint);
        DrawPolyline([new(1490, 697), new(1497, 690), new(1504, 697)], tint, 2, true);
    }

    private void TowerSelection(string skill)
    {
        var (icon, name, _) = TowerInfo(skill);
        var option = Legal["towerSkills"]!.AsArray().First(row => (string?)row!["skill"] == skill)!;
        Icon(icon, new(1367, 694), 28, Cyan);
        Hud(name, 1412, 694, 22, Cyan);
        Icon(Glyph.Crystal, new(1466, 694), 21);
        Figure((int)option["cost"]!, 1489, 694, 21, Bright);
    }
}
