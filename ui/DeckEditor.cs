using Godot;

namespace Prismfront;

public partial class Front
{
    private SavedDeck? _sourceDeck;
    private Page _editorReturn = Page.Home;
    private DeckDraft _composition = new();
    private List<string> _roster => _composition.Heroes;
    private bool DeckChanged => _composition.Changed || _sourceDeck == null && _roster.Count > 0;
    private bool HasSupport(CardSupport support) => _roster.Any(id => GameMatch.HeroColors[id] == support.Faction);

    private void BrowseHeroes(SavedDeck? source)
    {
        _deckError = "";
        _deckScroll = 0;
        _deckScrollGrab = null;
        _sourceDeck = source;
        _composition = new(source);
        _heroScroll = 0;
        SelectHero(_roster.Count > 0 ? _library.Heroes[_roster[0]] : _library.Heroes.Values.First());
    }

    private void EditDeck(SavedDeck? source)
    {
        BrowseHeroes(source);
        if (_page != Page.DeckEditor) Go(Page.DeckEditor);
        _notice = "";
    }

    private void ChangeHero(int index, string? heroId)
    {
        if (!_composition.ChangeHero(index, heroId)) return;
        RefreshDeckRows();
        if (heroId != null) SelectHero(_library.Heroes[heroId]);
    }

    private void RefreshDeckRows()
    {
        _deckError = "";
        _deckScroll = Math.Min(_deckScroll, LastDeckRow);
        _hits.Clear(); // A second click before redraw must not reuse a stale row.
    }

    private void LeaveEditor(Action action)
    {
        if (DeckChanged) ConfirmDeckAction("放弃未保存的修改？", "放弃修改", action);
        else action();
    }

    // The room socket stays alive while editing. If the host leaves, keep any
    // unsaved work in the editor and return to the room list when done.
    private void FinishDeckEdit() => Go(_editorReturn);

    private float CardSpacing(bool edit) => (edit ? 896f : 1008f) / _profile.Cards.Length;
    private Rect2 ExclusiveCardBox(int index, bool edit)
    {
        float spacing = CardSpacing(edit);
        float width = spacing - (edit ? 12 : 14);
        float x = (edit ? 322 : 60) + spacing * (index + .5f);
        return Center(new(x, edit ? 633 : 661), new(width, Mathf.Round(width * 1.53f)));
    }

    private Rect2 EditorCardBox(int index) => ExclusiveCardBox(index, true);
    private static readonly Rect2 EditorAction = new(77, 795, 206, 49);
    private static readonly Rect2 EditorTowerButton = new(1000, 48, 190, 51);
    private static Rect2 DeckTowerRow(int index) => new(394, 248 + index * 74, 812, 62);

    private void DeckTowerPicker()
    {
        Panel(new(360, 103, 880, 694), Ink, Gold, 24, 2);
        Text("选择塔技能", 800, 160, 34, Ivory);
        Text("每套牌组只能选择一项，每轮可使用 1 次。", 800, 212, 19, Mist, false);
        int index = 0;
        foreach (var (skill, cost) in GameMatch.TowerCosts)
        {
            var (icon, name, description) = TowerInfo(skill);
            var box = DeckTowerRow(index++);
            float y = box.GetCenter().Y;
            bool selected = _composition.TowerSkill == skill;
            Button(box, "", () =>
            {
                _composition.TowerSkill = skill;
                ShowDeckDialog(DeckDialog.None);
            }, selected);
            Icon(icon, new(436, y), 32, selected ? Ivory : Aqua);
            Text(name, 495, y, 22, Ivory);
            Icon(Glyph.Crystal, new(555, y), 22);
            Text(cost.ToString(), 580, y, 20, Aqua);
            Text(description, 848, y, 18, selected ? Ivory : Mist, false, 480);
            if (selected) Text("已选", 1153, y, 18, Gold);
        }
        Button(new(678, 707, 244, 53), "取消", CancelDeckDialog);
    }

    private void HeroBrowser()
    {
        bool edit = _page == Page.DeckEditor;
        Header(edit ? "编辑牌组" : "卡牌图鉴");
        if (edit)
        {
            if (_editorReturn == Page.Custom && _session.Ranked is { } client) RoomEditorStatus(client);
            Button(EditorTowerButton, $"塔技能 · {TowerInfo(_composition.TowerSkill).Name}  ›",
                () => ShowDeckDialog(DeckDialog.Tower), size: 20);
            Button(new(1210, 48, 155, 51), "新建牌组", () => LeaveEditor(() => EditDeck(null)));
            Button(new(1385, 48, 155, 51), "载入牌组", OpenDeckList);
        }
        else
        {
            int count = _library.Heroes.Count;
            int skills = _library.Heroes.Values.Sum(profile => profile.SkillCount);
            int kinds = _library.Heroes.Values.Sum(profile => profile.Cards.Length);
            Text($"{count} 位英雄   ·   {skills} 项技能   ·   {kinds} 种专属卡", 438, 73, 20, Mist, false);
            if (_profile.Active != null)
            {
                var hue = MagicColor(ThemeOf(_profile.Hero));
                Button(new(1165, 48, 200, 51), "", () => PreviewSkill(_profile), true, accent: hue);
                DrawColoredPolygon([new(1200, 64), new(1215, 74), new(1200, 84)], Ivory);
                Text("技能预览", 1282, 73, 22, Ivory);
            }
            Button(new(1385, 48, 155, 51), "编辑牌组", () => Go(Page.DeckEditor));
        }

        HeroStrip(edit);
        var hero = _profile.Hero;
        bool joined = _roster.Contains(hero.Id);
        bool full = _roster.Count == GameMatch.HeroesPerDeck;
        if (edit) EditorProfile(joined, full);
        else GallerySkills();

        int column = 0;
        foreach (var card in _profile.Cards)
        {
            var box = ExclusiveCardBox(column, edit);
            column++;
            float x = box.GetCenter().X;
            bool hover = box.HasPoint(_pointer) && !_drag && _detail == null && _deckDialog == DeckDialog.None;
            bool highlight = hover || edit && ExchangeTarget(card);
            PaintCard(card, box, lit: highlight, faded: edit && joined && _composition.Copies(card.Id) == 0 && !highlight);
            float spacing = edit && card.Caption.Length == 3 ? 18 : 24;
            for (int line = 0; line < card.Caption.Length; line++)
            {
                float y = (edit ? 757 : 799) + (line - (card.Caption.Length - 1) * .5f) * spacing;
                var tint = card.Support is { } s && card.Caption[line].StartsWith(s.Label)
                    ? edit && !HasSupport(s) ? Mist : s.Tint : Ivory;
                Text(card.Caption[line], x, y, 16, tint, false, CardSpacing(edit) - (edit ? 6 : 8));
            }
            _hits.Add(new(box, () => _detail = card, card, DeckDrag: edit && joined));
            if (!edit) continue;
            if (joined) CopyControls(card, Center(new(x, 816), new(CardSpacing(true) - 2, 42)));
            else
            {
                int count = _composition.SuggestedCopies(hero.Id, card.Id);
                Text($"入队  × {count}", x, 816, 19, count > 0 ? Gold : Mist, false);
            }
        }

        if (edit) DeckSummary(full && !joined);
        else GalleryIllustration();
        var focus = At(_pointer)?.Card;
        string hint = !edit ? $"{hero.Name}有 {_profile.Cards.Length} 种专属卡   ·   红援、绿援、蓝援在己方对应颜色的英雄在场时生效" :
            !joined ? "将英雄拖入右侧牌组   ·   每位英雄带 10 张专属卡，数量可调整" :
            $"可先加后减，也可拖动换牌   ·   出战时每位英雄须带 {GameMatch.CardsPerHero} 张，同名最多 {GameMatch.MaxCopies} 张";
        if (focus != null) hint = $"{focus.Name}   ·   {focus.Text}";
        if (focus?.Support is { } support)
            hint += edit && !HasSupport(support) ? $"    ·    队内缺少{support.ColorName}色英雄，仍可使用基础效果"
                : $"    ·    己方{support.ColorName}色英雄在场时触发{support.Label}";
        if (_drag && edit) hint = DeckDragHint();
        Text(hint, edit ? 770 : 564, 868, 19, _drag ? Aqua : focus?.Tint ?? Mist, false, edit ? 898 : 990);
        if (_drag && edit) DrawDeckDrag();
        else if (edit && DeckHoverCard() is { } preview) DrawDeckPreview(preview);
    }

    private void EditorProfile(bool joined, bool full)
    {
        var hero = _profile.Hero;
        const int x = 180;
        Panel(new(60, 135, 240, 730), Alpha(Ink, .92f), Alpha(hero.Tint, .75f), 18);
        var portrait = Center(new(x, 252), new(188, 188));
        var link = portrait.GrowSide(Side.Bottom, 50);
        Panel(portrait.Grow(4), Ink, link.HasPoint(_pointer) ? Ivory : hero.Tint, 4);
        DrawCardArt(hero.Illustration, portrait);
        Text(hero.Name, x, 375, 26, hero.Tint);
        _hits.Add(new(link, () => _detail = hero, hero));
        Rule(x, 408, 182);

        void Skill(HeroSkill skill, string kind, int y, Color tint)
        {
            Text($"{kind}  ·  {skill.Name}", x, y, 20, tint);
            for (int i = 0; i < skill.Caption.Length; i++)
                Text(skill.Caption[i], x, y + 34 + i * 25, 18, Ivory, false, 212);
        }
        if (_profile.SkillCount == 0)
            Text(_profile.Theme, x, 508, 20, Gold, width: 210);
        if (_profile.Passive is { } passive) Skill(passive, "被动", _profile.Active == null ? 505 : 440, Gold);
        if (_profile.Active is { } active)
        {
            int y = _profile.Passive == null ? 490 : 541;
            Skill(active, "主动", y, Aqua);
            Diamond(new(x - 52, y + 95), 13, new("146571"), Aqua, 1.13f);
            Text(active.Cost.ToString(), x - 52, y + 94, 17, Ivory);
            Text(active.Timing, x + 20, y + 94, 17, Aqua, false);
        }
        Rule(x, 670, 182);
        Text($"攻击 {hero.Attack}   护甲 {hero.Armor}   生命 {hero.Health}", x, 706, 17, Ivory, false, 210);

        if (joined)
        {
            Text($"已选 {_composition.Total(hero.Id)} / {GameMatch.CardsPerHero} 张", x, 762, 18, Mist, false);
            Button(EditorAction, "恢复默认", () =>
            {
                _composition.Reset(hero.Id);
                RefreshDeckRows();
            }, size: 20);
        }
        else
        {
            Text($"同名最多 {GameMatch.MaxCopies} 张", x, 762, 18, Mist, false);
            if (!full) Button(EditorAction, "加入队伍", () => ChangeHero(_roster.Count, hero.Id), true, size: 20);
            else Text("拖至右侧替换 ›", x, EditorAction.GetCenter().Y, 19, Aqua);
        }
    }

    private void GallerySkills()
    {
        var hero = _profile.Hero;
        Panel(new(60, 471, 1008, 69), Alpha(Ink, .88f), Alpha(hero.Tint, .54f), 9);
        var heroLink = new Rect2(66, 475, 136, 61);
        Text(hero.Name, 134, 490, 22, heroLink.HasPoint(_pointer) ? Ivory : hero.Tint, width: 128);
        _hits.Add(new(heroLink, () => _detail = hero, hero));
        Text($"同名最多 {GameMatch.MaxCopies} 张", 134, 520, 16, Mist, false);
        Text(_profile.Theme, 790, 490, 17, hero.Tint, width: 185);
        void SkillText(HeroSkill skill, int y)
        {
            if (_profile.SkillCount == 1 && skill.Caption.Length == 2)
            {
                Text(skill.Caption[0], 509, 490, 17, Ivory, false, 359);
                Text(skill.Caption[1], 509, 519, 17, Ivory, false, 359);
            }
            else Text(skill.Text, 509, y, 17, Ivory, false, 359);
        }
        if (_profile.SkillCount == 0)
            Text(hero.Text, 509, 504, 17, Ivory, false, 359);
        if (_profile.Passive is { } passive)
        {
            Text($"被动  ·  {passive.Name}", 267, 490, 17, Gold);
            SkillText(passive, 490);
            if (_profile.Active == null && GameMatch.Definitions[hero.Id].Triggers is [{ Cooldown: > 0 } trigger])
                Text($"冷却 {trigger.Cooldown} 轮", 790, 519, 17, Gold, false);
        }
        if (_profile.Active is { } active)
        {
            Diamond(new(220, 520), 12, new("146571"), Aqua, 1.13f);
            Text(active.Cost.ToString(), 220, 519, 16, Ivory);
            Text($"主动  {active.Name}", 281, 519, 17, Aqua);
            SkillText(active, 519);
            Text(active.Timing, 790, 519, 17, Aqua, false);
        }
        Button(new(893, 484, 165, 46), "英雄详情", () => _detail = hero, size: 20);
    }

    private void GalleryIllustration()
    {
        var hero = _profile.Hero;
        Panel(new(1102, 135, 438, 730), Alpha(Ink, .92f), Alpha(Gold, .8f), 18);
        Text(hero.Name, 1321, 184, 31, Ivory);
        Text(hero.English, 1321, 226, 19, Gold, false);
        var portrait = Center(new(1321, 450), new(374, 374));
        Panel(portrait.Grow(4), Ink, hero.Tint, 3);
        DrawCardArt(hero.Illustration, portrait);
        _hits.Add(new(portrait, () => _detail = hero, hero));
        Text($"攻击 {hero.Attack}      护甲 {hero.Armor}      生命 {hero.Health}", 1321, 684, 21, hero.Tint);
        Rule(1321, 719, 360);
        Text(hero.Text, 1321, _profile.Tokens.Length == 0 ? 785 : 751, 19, Mist, false, 380);
        for (int i = 0; i < _profile.Tokens.Length; i++)
        {
            var token = _profile.Tokens[i];
            bool single = _profile.Tokens.Length == 1;
            var row = new Rect2(1141 + i * 185, 784, single ? 360 : 175, 56);
            Panel(row, Alpha(token.Tint, .09f), row.HasPoint(_pointer) ? Ivory : token.Tint);
            DrawCardArt(token.Thumbnail, new(row.Position.X + 10, 789, 46, 46));
            Text(single ? $"衍生小兵    ·    {token.Name}    ›" : $"{token.Name}    ›", row.GetCenter().X + 25, 812, 20, Ivory,
                width: row.Size.X - 65);
            _hits.Add(new(row, () => _detail = token, token));
        }
    }
}
