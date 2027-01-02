using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private string? _towerSkill;
    private bool PickingMover => _towerSkill == "shift" && _selected == 0;
    private bool Recalling => _towerSkill == "recall";
    private bool QuickReady => (bool?)View["players"]![Seat]!["quickReady"] == true;

    private static (Glyph Icon, string Name, string Description) TowerInfo(string skill) => skill switch
    {
        "shift" => (Glyph.TowerShift, "调遣", "移动友军到任意己方格，有友军则互换。"),
        "purify" => (Glyph.Purify, "净化", "解除一名友军的负面效果，或驱散一名敌军的增益。"),
        "bounce" => (Glyph.Bounce, CardKeywords.Bounce, "保留属性。友方英雄回泉，小兵回手，衍生小兵消散。"),
        "recall" => (Glyph.Recall, "召回", "从泉水选一名英雄，放入空格或顶替己方英雄。"),
        "initiative" => (Glyph.Initiative, "抢先", "继续行动，本轮下次出牌或施放英雄技能获得快速施法。"),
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
        _hits.Clear();
        if (TowerIntent(skill) is { } instant) Send(instant.DeepClone().AsObject());
        else _towerSkill = skill;
    }

    private JsonNode TowerOption => Legal["towerSkills"]![0]!;

    private void TowerCommand()
    {
        var option = TowerOption;
        string skill = (string)option["skill"]!;
        bool enabled = Active && CanPass && (bool)option["legal"]!;
        CommandButton(TowerButton, "", () => PickTowerSkill(skill), enabled: enabled);
        TowerSelection(enabled ? Bright : Slate);
        if (!TowerButton.HasPoint(_pointer) || !Active) return;

        string status = (string?)option["reason"] switch
        {
            "tower_skill_used" => "本轮已用，下轮可用",
            "not_enough_crystals" => "魔力不足",
            "empty_deck" => "牌库已空",
            "no_target" when skill == "recall" => "暂无可召回的英雄或落点",
            "no_target" => "暂无可用目标",
            _ => "每轮可使用 1 次"
        };
        var panel = new Rect2(1076, 576, 474, 82);
        DrawStyleBox(_cardShadow, panel);
        Plate(panel, new("0b1c2a"), new("568485"));
        var (_, name, description) = TowerInfo(skill);
        Hud($"塔技能 · {name}", 1155, 599, 18, Cyan);
        Hud(status, 1393, 599, 16, enabled ? Muted : Gold, 284);
        Hud(description, 1313, 633, 17, Bright, 450);
    }

    private void TowerSelection(Color tint)
    {
        var option = TowerOption;
        var (icon, name, _) = TowerInfo((string)option["skill"]!);
        Icon(icon, new(1367, 694), 28, tint);
        Hud(name, 1412, 694, 22, tint);
        if ((int?)DisplayedRound["players"]![Seat]!["towerUses"] > 0)
        {
            Hud("已用", 1477, 694, 18, tint);
            return;
        }
        Icon(Glyph.Crystal, new(1466, 694), 21, tint);
        Figure((int)option["cost"]!, 1489, 694, 21, tint);
    }
}
