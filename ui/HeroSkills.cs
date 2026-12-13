using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private JsonNode? SkillOption(int hero) =>
        Legal["useSkill"]?.AsArray().FirstOrDefault(row => (int)row!["hero"]! == hero);

    private static string SkillReason(JsonNode? option) => (string?)option?["reason"] switch
    {
        "skill_used" => "本轮已用",
        "not_enough_crystals" => "光晶不足",
        "no_target" => "暂无可用目标",
        "silenced" => "已沉默",
        "stunned" => "已眩晕",
        "wrong_player" or "awaiting_input" => "等待对手",
        _ => ""
    };

    private void SkillButton(int id, Rect2 card)
    {
        if (SkillOption(id) is not { } option) return;
        var hero = Face(id);
        var skill = _library.Heroes[hero.Id].Active;
        bool ready = (bool)option["legal"]!;
        bool used = (bool?)Entity(id)["skillUsed"] == true;
        var center = new Vector2(card.GetCenter().X, card.Position.Y + card.Size.X - 19);
        var box = Center(center, new(119, 31));
        bool hover = box.HasPoint(_pointer) && _detail == null;
        Color edge = ready ? hover ? Ivory : Gold : Alpha(Mist, .55f);
        if (ready) Glow(center, 171, 58, Alpha(Aqua, hover ? .6f : .3f));
        Panel(box, ready ? new(hover ? "16757a" : "0b505d") : Alpha(Ink, .94f), edge, 7, ready ? 1.7f : 1);
        var gem = center + Vector2.Left * 41;
        Diamond(gem, 12, ready ? new("18558c") : Ink, ready ? Steel : Mist, 1.1f);
        Text(skill.Cost.ToString(), gem.X, gem.Y - 1, 16, ready ? Ivory : Mist);
        Text(used ? "本轮已用" : skill.Name, center.X + 14, center.Y - 1, 18, ready ? Ivory : Mist, width: 81);
        _hits.Add(new(box, () =>
        {
            if (!ready)
            {
                _audio.Play(Sound.Invalid);
                Notify($"{hero.Name}  ·  {skill.Name}  ·  {SkillReason(option)}");
                return;
            }
            if (option["options"] is not JsonArray choices)
            {
                CastSkill(id);
                return;
            }
            _skillPrompt = new JsonObject
            {
                ["source"] = id, ["player"] = Seat, ["options"] = choices.DeepClone(),
                ["kind"] = GameMatch.ActiveSkills[hero.Id].TryGetProperty("chooseOne", out _)
                    ? "choose_one" : "select_target"
            };
            _hits.Clear();
            _audio.Play(Sound.Pick);
        }, hero, Source: CanShift(id) ? id : 0, Unit: id, Skill: true));
    }

    private void CastSkill(int hero, JsonNode? chosen = null)
    {
        if (!Active || (bool?)SkillOption(hero)?["legal"] != true) return;
        var intent = new JsonObject { ["t"] = "use_skill", ["hero"] = hero };
        if (chosen != null) intent["chosen"] = chosen.DeepClone();
        Send(intent);
    }

    private void SkillTooltip(Hit hit, float y)
    {
        var hero = hit.Card!;
        var profile = _library.Heroes[hero.Id];
        var unit = hit.Unit == 0 ? null : Entity(hit.Unit);
        bool silent = (bool?)unit?["flags"]?["silenced"] == true;
        string status = silent ? "已沉默" :
            (bool?)unit?["flags"]?["stunned"] == true ? "已眩晕" :
            (bool?)unit?["skillUsed"] == true ? "本轮已用" : SkillReason(SkillOption(hit.Unit));
        string info = unit == null ? $"攻击 {hero.Attack}   护甲 {hero.Armor}   生命 {hero.Health}" :
            status.Length > 0 ? status : !hit.Skill ? "每轮可用一次" :
            SkillOption(hit.Unit)?["options"] is not JsonArray ? "点击施放" :
            GameMatch.ActiveSkills[hero.Id].TryGetProperty("chooseOne", out _) ? "点击选方向" : "点击选目标";
        if ((int?)unit?["tags"]?["armor"] is > 0) info += $"    ·    护甲 {unit["armorLeft"]} / {unit["tags"]!["armor"]}";
        Panel(Center(new(910, y - 2), new(710, 88)), Alpha(Shadow, .95f), hero.Tint, 12);
        Text($"{hero.Name}    ·    {profile.Theme}    ·    {info}", 910, y - 29, 19, hero.Tint, width: 680);
        Text($"被动   {profile.Passive.Name}   ·   {profile.Passive.Text}", 910, y - 2, 18, silent ? Mist : Gold, false, 680);
        Text($"主动   {profile.Active.Name}   {profile.Active.Cost} 光晶   ·   {profile.Active.Text}",
            910, y + 24, 18, status.Length > 0 ? Mist : Aqua, false, 680);
    }
}
