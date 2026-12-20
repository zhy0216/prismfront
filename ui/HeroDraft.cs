using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private void DrawHeroDraft()
    {
        var draft = View["draft"]!;
        Icon(Glyph.Duel, new(70, 59), 33, Cyan);
        Hud("英雄轮抽", 163, 58, 27, Bright, bold: true);
        ActionClock(1426, 59);
        Utility(MenuButton, Glyph.Menu, Back);
        if (draft["setup"] != null)
        {
            DrawDraftSetup();
            return;
        }
        var picks = draft["picks"]!;
        var offers = draft["offers"]!.AsArray();
        int round = (int)draft["round"]!, first = (int)View["initiative"]!, actor = (int)View["priority"]!;
        // Keep the same two sides throughout a shared-screen draft.
        bool shared = _mode == "hotseat" || Watching;
        int left = shared ? 0 : Seat;
        string NameOf(int side) => shared ? $"玩家 {side + 1}" : side == Seat ? "我方" : _mode == "pve" ? "AI" : "对手";
        Color SideColor(int side) => side == left ? Ally : Foe;

        for (int i = 1; i <= GameMatch.HeroesPerDeck; i++)
        {
            float x = 800 + (i - 2) * 220;
            int opener = i == 1 ? first : 1 - first;
            bool current = round == i;
            Hud($"第 {i} 轮", x - 50, 57, 19, current ? Bright : Slate);
            Hud(i == 1 ? "A" : "B", x + 9, 57, 22, current ? SideColor(opener) : Slate, bold: true);
            Hud("→", x + 40, 57, 21, Muted);
            Hud(i == 1 ? "B" : "A", x + 71, 57, 22, current ? SideColor(1 - opener) : Slate, bold: true);
            DrawRect(new(x - 96, 84, 192, current ? 3 : 1), current ? Cyan : SlateEdge);
        }
        string prompt = View["winner"] != null ? (Watching ? Hint() : "轮抽结束") : shared ? $"轮到{NameOf(actor)}选择英雄" :
            !_session.CanSubmit ? "等待重连" : actor == Seat ? "轮到你选择英雄" : $"等待{NameOf(actor)}选择英雄";
        Glow(new(800, 136), 580, 112, Alpha(SideColor(actor), .13f));
        Hud(prompt, 800, 134, 34, Bright, bold: true);

        for (int side = 0; side < 2; side++)
        {
            var team = picks[side]!.AsArray();
            int x = side == left ? 174 : 1426;
            if (_rankedInfo != null)
            {
                var info = side == Seat ? _rankedInfo.Me : _rankedInfo.Opponent;
                Hud($"{info.Name}  ·  {info.Rating}", x, 158, 18, Muted, 248);
            }
            DraftTeam(x, NameOf(side), side == first, SideColor(side), team, actor == side && View["winner"] == null);
        }

        // The first pick stays visible in place until both players finish the round.
        int takenBy = 1 - actor;
        var previous = picks[takenBy]!.AsArray();
        string? taken = previous.Count == round ? (string?)previous[round - 1] : null;
        for (int i = 0; i < offers.Count; i++)
        {
            string id = (string)offers[i]!;
            float x = 800 + (i - 1) * 290;
            bool chosen = id == taken;
            bool available = Active && Legal["draft"]?.AsArray().Any(hero => (string?)hero == id) == true;
            var button = Center(new(x, 705), new(266, 62));
            var profile = _library.Heroes[id];
            DraftOffer(x, profile, chosen, available && button.HasPoint(_pointer));
            if (chosen)
            {
                var tint = SideColor(takenBy);
                Plate(button, Alpha(tint, .08f), Alpha(tint, .48f));
                Hud($"{NameOf(takenBy)}已选", x, 705, 21, tint);
            }
            else if (!Watching)
                CommandButton(button, $"选择 {profile.Hero.Name}", () => Send(new() { ["t"] = "draft", ["hero"] = id }),
                    true, available, 22);
        }
        Hud($"每名英雄随机带入 {GameMatch.CardsPerHero} 张专属卡，共 {GameMatch.DeckSize} 张",
            800, 797, 20, Bright);
        Hud("点击英雄查看技能详情   ·   选将后可调整部署顺序和塔技能", 800, 835, 17, Muted);
        if (Watching) Controls();
    }

    private void DraftOffer(float x, HeroProfile profile, bool taken, bool focused)
    {
        var hero = profile.Hero;
        var hue = Tone(hero);
        var box = Center(new(x, 440), new(266, 352));
        bool hover = !BattleModal && box.HasPoint(_pointer);
        Glow(box.GetCenter(), 433, 500, Alpha(hue, taken ? .08f : focused || hover ? .38f : .19f));
        Hud($"{FactionNames[Array.IndexOf(Factions, hero.Faction)]}   ·   {profile.Theme}", x, 219, 20, taken ? Slate : hue);
        DrawStyleBox(_cardShadow, box);
        UnitCard(hero, box, lit: focused || hover, faded: taken);
        _hits.Add(new(box, () => _detail = hero, hero));
    }

    private void DraftTeam(float x, string name, bool first, Color tint, JsonArray team, bool picking)
    {
        var title = Center(new(x, 212), new(248, 50));
        GradientBar(title, Alpha(tint, .22f), Alpha(tint, .02f));
        DrawRect(new(title.Position, new(4, 50)), tint);
        Hud(first ? "A" : "B", x - 94, 211, 24, tint, bold: true);
        Hud(name, x - 30, 211, 21, Bright, 88);
        Hud(first ? "先手" : "后手", x + 79, 211, 18, first ? Gold : Muted);
        for (int i = 0; i < GameMatch.HeroesPerDeck; i++)
        {
            float y = 315 + i * 120;
            var row = Center(new(x, y), new(248, 100));
            bool current = picking && team.Count == i;
            bool filled = i < team.Count;
            bool hover = filled && !BattleModal && row.HasPoint(_pointer);
            Plate(row, Alpha(Ink, .69f), current || hover ? tint : SlateEdge);
            var portrait = Center(new(x - 74, y), new(82, 82));
            if (filled)
            {
                var hero = _library.Get((string)team[i]!);
                Painting(hero.Thumbnail, portrait, 11, hover ? 1.25f : 1);
                DrawPolyline([.. Clipped(portrait, 11), portrait.Position], Tone(hero), 1.5f, true);
                Hud(hero.Name, x + 45, y - 15, 20, Bright, 137);
                _hits.Add(new(row, () => _detail = hero, hero));
            }
            else
            {
                var hue = current ? tint : Slate;
                Diamond(portrait.GetCenter(), 25, Ink, hue, 1.15f, .08f);
                Figure(i + 1, x - 74, y, 22, hue);
                Hud(current ? "选择中" : "待选", x + 45, y - 15, 19, hue);
            }
            Hud($"第 {i + 1} 轮", x + 45, y + 18, 16, Muted);
        }
    }

    private string[] _draftOrder = [];
    private string _draftTower = GameMatch.DefaultTowerSkill;
    private bool CanSetUpDraft => Active && Legal["draftSetup"] != null;
    private static Rect2 DraftHeroBox(int index) => Center(new(150 + 270 * index, 410), new(200, 266));
    private static Rect2 DraftTowerRow(int index) => new(850, 222 + 75 * index, 700, 64);

    private void LoadDraftSetup()
    {
        var setup = View["draft"]!["setup"]!;
        // Reconnecting to the same open choice must not undo unsent edits.
        if (!Watching && _previous?.Seat == Seat && _previous.View["draft"]?["setup"] != null
            && !(bool)setup["confirmed"]!) return;
        _draftOrder = setup["heroes"]!.AsArray().Select(id => (string)id!).ToArray();
        _draftTower = (string)setup["towerSkill"]!;
    }

    private void ConfirmDraftSetup() => Send(new()
    {
        ["t"] = "draft_setup", ["heroes"] = JsonSerializer.SerializeToNode(_draftOrder), ["towerSkill"] = _draftTower
    });

    private void SwapDraftHeroes(int from, int to)
    {
        (_draftOrder[from], _draftOrder[to]) = (_draftOrder[to], _draftOrder[from]);
        _hits.Clear();
    }

    private void DropDraftHero(Card hero)
    {
        int from = Array.IndexOf(_draftOrder, hero.Id);
        if (!CanSetUpDraft || from < 0) return;
        for (int i = 0; i < _draftOrder.Length; i++)
        {
            if (from == i || !DraftHeroBox(i).HasPoint(_pointer)) continue;
            SwapDraftHeroes(from, i);
            _audio.Play(Sound.Place);
            return;
        }
        _audio.Play(Sound.Back);
    }

    private void DrawDraftSetup()
    {
        bool confirmed = (bool)View["draft"]!["setup"]!["confirmed"]!;
        bool editable = CanSetUpDraft;
        string name = _mode == "hotseat" || Watching ? $"玩家 {Seat + 1}" : _rankedInfo?.Me.Name ?? "我方";
        string side = Seat == (int)View["initiative"]! ? "先手" : "后手";
        Glow(new(800, 60), 650, 114, Alpha(Ally, .13f));
        Hud($"{name} 备战   ·   {side}", 800, 58, 31, Bright, 860, bold: true);
        DrawDraftOrder(editable);
        DrawDraftTowers(editable);
        if (Watching)
        {
            Hud(View["winner"] != null ? Hint() : confirmed ? "已确认备战" : "选择部署顺序和塔技能", 800, 780, 22, Bright);
            Controls();
            return;
        }
        string label = !_session.CanSubmit ? "等待重连" : confirmed ? "已确认，等待对手" : "确认备战";
        CommandButton(new(625, 743, 350, 68), label, PrimaryAction, true, editable, 24);
        string hint = "双方确认后公开部署顺序和塔技能";
        if (!confirmed) hint += View["actionSecondsLeft"] == null ? "   ·   空格确认" : "   ·   超时按选将顺序出战，带「调遣」";
        Hud(hint, 800, 848, 18, Muted);
        if (_drag && _pressed?.Card is { } lifted)
            UnitCard(lifted, Center(_pointer - new Vector2(0, 44), new(120, 160)), lit: true);
    }

    private void DrawDraftOrder(bool editable)
    {
        Hud("部署顺序", 420, 140, 27, Cyan, bold: true);
        Hud(editable ? "拖动英雄或点击箭头换位   ·   点击英雄查看技能" : "前两位首发，第三位次轮登场",
            420, 182, 18, Muted);
        for (int i = 0; i < _draftOrder.Length; i++)
        {
            var box = DraftHeroBox(i);
            var hero = _library.Get(_draftOrder[i]);
            float x = box.GetCenter().X;
            bool hover = !BattleModal && box.HasPoint(_pointer);
            Color tint = i < 2 ? Bright : Gold;
            Hud($"{i + 1}   ·   {(i < 2 ? "首发" : "次轮登场")}", x, 242, 21, tint);
            Glow(box.GetCenter(), 320, 390, Alpha(Tone(hero), hover ? .36f : .16f));
            DrawStyleBox(_cardShadow, box);
            UnitCard(hero, box, lit: hover, faded: _drag && _pressed?.Card == hero);
            if (_drag && hover && _pressed?.Card != hero) Highlight(box, true);
            _hits.Add(new(box, () => _detail = hero, hero, DeckDrag: editable));
            if (!editable || i == 0) continue;
            int index = i;
            var swap = Center((DraftHeroBox(i - 1).GetCenter() + box.GetCenter()) / 2, new(48, 52));
            CommandButton(swap, "", () => SwapDraftHeroes(index - 1, index));
            Icon(Glyph.Shift, swap.GetCenter(), 27, Cyan);
        }
        var rivals = View["draft"]!["picks"]![1 - Seat]!.AsArray();
        Hud("对方已选", 420, 591, 18, Foe);
        for (int i = 0; i < rivals.Count; i++)
        {
            var hero = _library.Get((string)rivals[i]!);
            var box = Center(new(DraftHeroBox(i).GetCenter().X, 646), new(200, 58));
            var art = new Rect2(box.Position, new(58, 58));
            bool hover = !BattleModal && !_drag && box.HasPoint(_pointer);
            Painting(hero.Thumbnail, art, 8, hover ? 1.25f : 1);
            DrawPolyline([.. Clipped(art, 8), art.Position], Tone(hero), 1.5f, true);
            Hud(hero.Name, box.GetCenter().X + 34, 646, 18, hover ? Cyan : Bright, 132);
            _hits.Add(new(box, () => _detail = hero, hero));
        }
    }

    private void DrawDraftTowers(bool editable)
    {
        Hud("塔技能", 1200, 140, 27, Cyan, bold: true);
        Hud("选择一项   ·   每次使用加 1 费，下轮重置", 1200, 182, 18, Muted);
        int row = 0;
        foreach (var (skill, cost) in GameMatch.TowerCosts)
        {
            var box = DraftTowerRow(row++);
            float y = box.GetCenter().Y;
            var (icon, label, text) = TowerInfo(skill);
            bool selected = _draftTower == skill;
            bool hover = editable && !_drag && box.HasPoint(_pointer);
            Plate(box, selected ? new("134746") : hover ? new("15344b") : Alpha(Ink, .78f),
                selected ? Ally : hover ? Cyan : SlateEdge, selected ? 2 : 1);
            Icon(icon, new(884, y), 31, selected ? Cyan : Muted);
            Hud(label, 938, y, 22, Bright);
            Icon(Glyph.Crystal, new(986, y), 21);
            Figure(cost, 1009, y, 21, Cyan);
            Hud(text, 1040, y, 18, selected || hover ? Bright : Muted, 439, alignment: HorizontalAlignment.Left);
            if (selected) Hud("已选", 1510, y, 17, Cyan);
            if (editable) _hits.Add(new(box, () => _draftTower = skill));
        }
    }
}
