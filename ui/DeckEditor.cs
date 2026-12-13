using Godot;

namespace Prismfront;

public partial class Front
{
    // Browse freely without mutating the saved deck. A draft contains whole hero packages.
    private SavedDeck? _sourceDeck;
    private List<string> _roster = [];
    private HeroProfile _profile = null!;
    private bool DeckChanged => !_roster.SequenceEqual(_sourceDeck == null ? [] : GameMatch.DeckHeroes(_sourceDeck.Cards));

    private void BrowseHeroes(SavedDeck? source)
    {
        _sourceDeck = source;
        _roster = source == null ? [] : [.. GameMatch.DeckHeroes(source.Cards)];
        _profile = _roster.Count > 0 ? _library.Heroes[_roster[0]] : _library.Heroes.Values.First();
    }

    private void EditDeck(SavedDeck? source)
    {
        BrowseHeroes(source);
        if (_page != Page.DeckEditor) Go(Page.DeckEditor);
        _notice = "";
    }

    private void ChangeHero(int index, string? heroId)
    {
        _hits.Clear(); // A second click before redraw must not reuse a stale row.
        if (heroId == null) _roster.RemoveAt(index);
        else if (index == _roster.Count) _roster.Add(heroId);
        else _roster[index] = heroId;

        // Restoring the original trio also restores the original pre-shuffle order.
        if (_sourceDeck == null || _roster.Count != GameMatch.HeroesPerDeck) return;
        var source = GameMatch.DeckHeroes(_sourceDeck.Cards);
        if (source.All(_roster.Contains)) _roster = [.. source];
    }

    private void LeaveEditor(Action action)
    {
        if (DeckChanged) ConfirmDeckAction("放弃未保存的修改？", "放弃修改", action);
        else action();
    }

    private void SelectFaction(string faction)
    {
        if (_profile.Hero.Faction == faction) return;
        _profile = _roster.Select(id => _library.Heroes[id]).FirstOrDefault(p => p.Hero.Faction == faction)
            ?? _library.Heroes.Values.First(p => p.Hero.Faction == faction);
    }

    private void HeroBrowser()
    {
        bool edit = _page == Page.DeckEditor;
        Header(edit ? "编辑牌组" : "卡牌图鉴");
        if (edit)
        {
            Button(new(1210, 48, 155, 51), "新建牌组", () => LeaveEditor(() => EditDeck(null)));
            Button(new(1385, 48, 155, 51), "载入牌组", OpenDeckList);
        }
        else
        {
            Text("15 位英雄   ·   75 种专属卡", 369, 73, 20, Mist, false);
            Button(new(1385, 48, 155, 51), "编辑牌组", () => Go(Page.DeckEditor));
        }

        var hero = _profile.Hero;
        for (int i = 0; i < Factions.Length; i++)
        {
            string faction = Factions[i];
            Button(new(60 + i * 344, 135, 320, 52), FactionNames[i], () => SelectFaction(faction), faction == hero.Faction);
        }
        int column = 0;
        foreach (var profile in _library.Heroes.Values.Where(p => p.Hero.Faction == hero.Faction))
        {
            float x = 156 + column++ * 204;
            var box = Center(new(x, 316), new(146, 208));
            var hit = box.GrowSide(Side.Bottom, 42);
            bool selected = _profile == profile;
            bool hover = hit.HasPoint(_pointer) && _detail == null && _deckDialog == DeckDialog.None;
            if (selected) Panel(box.Grow(7), Alpha(hero.Tint, .16f), hero.Tint, 14, 2);
            PaintCard(profile.Hero, box, lit: selected || hover);
            if (edit && _roster.Contains(profile.Hero.Id))
            {
                Panel(new(box.End.X - 62, box.Position.Y + 7, 68, 28), Ink, Aqua, 6);
                Text("已入队", box.End.X - 28, box.Position.Y + 21, 16, Aqua);
            }
            Text(profile.Theme, x, 446, 20, selected ? hero.Tint : Mist);
            _hits.Add(new(hit, () => _profile = profile, profile.Hero));
        }

        Panel(new(60, 479, 1008, 57), Alpha(Ink, .84f), Alpha(hero.Tint, .54f), 9);
        Text(hero.Name, 168, 507, 25, hero.Tint);
        Text(hero.Text, 504, 508, 20, Ivory, false, 420);
        Text($"{GameMatch.KindsPerHero} 种 × {GameMatch.MaxCopies} 张", 792, 508, 19, Gold, false);
        bool joined = _roster.Contains(hero.Id);
        bool full = _roster.Count == GameMatch.HeroesPerDeck;
        Rect2 action = new(893, 484, 165, 46);
        if (!edit) Button(action, "英雄详情", () => _detail = hero, size: 20);
        else if (joined) Button(action, "移出队伍", () => ChangeHero(_roster.IndexOf(hero.Id), null), size: 20);
        else if (!full) Button(action, "加入队伍", () => ChangeHero(_roster.Count, hero.Id), true, size: 20);
        else Text("在右侧替换 ›", 975, 508, 19, Aqua);

        column = 0;
        foreach (var card in _profile.Cards)
        {
            float x = 156 + column++ * 204;
            var box = Center(new(x, 665), new(147, 216));
            bool hover = box.HasPoint(_pointer) && _detail == null && _deckDialog == DeckDialog.None;
            PaintCard(card, box, lit: hover);
            for (int line = 0; line < card.Caption.Length; line++)
                Text(card.Caption[line], x, card.Caption.Length == 1 ? 813 : 798 + 30 * line, 19, Ivory, false, 190);
            _hits.Add(new(box, () => _detail = card, card));
        }
        var focus = At(_pointer)?.Card;
        string hint = edit ? "点击英雄查看专属卡   ·   可选同色英雄   ·   右键查看详情" :
            "点击英雄切换专属卡   ·   点击卡牌或右键查看详情";
        Text(focus == null ? hint : $"{focus.Name}   ·   {focus.Text}", 564, 871, 19, focus?.Tint ?? Mist, false, 990);

        Panel(new(1102, 135, 438, 730), Alpha(Ink, .92f), Alpha(Gold, .8f), 18);
        if (edit) DeckSummary(full, full && !joined);
        else GalleryPortrait();
        PartnerGuide(edit);
    }

    private void DeckSummary(bool ready, bool replacing)
    {
        const int x = 1321;
        Text(_sourceDeck?.Name ?? "新牌组", x, 177, 29, Ivory, width: 374);
        int total = _roster.Count * GameMatch.CardsPerHero;
        int spells = _roster.Sum(id => _library.Heroes[id].Cards.Count(c => c.Spell)) * GameMatch.MaxCopies;
        Text($"{total} / {GameMatch.DeckSize} 张     ·     随从 {total - spells}     法术 {spells}", x, 221, 19, ready ? Aqua : Mist, false);
        Rule(x, 255, 365);
        for (int i = 0; i < GameMatch.HeroesPerDeck; i++)
        {
            var box = new Rect2(1125, 274 + i * 94, 392, 82);
            float y = box.GetCenter().Y;
            if (i >= _roster.Count)
            {
                Panel(box, Alpha(Mist, .03f), Alpha(Mist, .32f));
                Text($"空位   ·   第 {i + 1} 位英雄", x, y, 19, Mist, false);
                continue;
            }
            int index = i;
            var member = _library.Heroes[_roster[i]];
            var hero = member.Hero;
            bool active = member == _profile;
            Panel(box, Alpha(hero.Tint, active ? .17f : .06f), Alpha(hero.Tint, active ? 1 : .4f));
            DrawTextureRectRegion(hero.Art, new(1134, y - 32, 64, 64), hero.Region);
            Text(hero.Name, 1298, y - 16, 22, Ivory);
            Text($"{member.Theme}   ·   {GameMatch.CardsPerHero} 张", 1298, y + 17, 17, hero.Tint, false);
            _hits.Add(new(box, () => _profile = member, hero));
            string? candidate = replacing ? _profile.Hero.Id : null;
            Button(new(1408, y - 22, 96, 44), replacing ? "替换" : "移除",
                () => ChangeHero(index, candidate), replacing, size: 19);
        }
        string hint = replacing ? $"选择一位英雄换成{_profile.Hero.Name}" : ready ? "已选满三位英雄" :
            $"还需选择 {GameMatch.HeroesPerDeck - _roster.Count} 位英雄";
        Text(hint, x, 576, 19, ready ? Aqua : Mist, false);
        Button(new(1141, 784, 360, 59), "保存并使用", OpenDeckName, true, ready, 24);
    }

    private void GalleryPortrait()
    {
        var hero = _profile.Hero;
        Text(hero.Name, 1321, 177, 31, Ivory);
        Text(hero.English, 1321, 219, 19, Gold, false);
        var portrait = Center(new(1321, 421), new(336, 336));
        Panel(portrait.Grow(4), Ink, hero.Tint, 3);
        DrawTextureRectRegion(hero.Art, portrait, hero.Region);
        _hits.Add(new(portrait, () => _detail = hero, hero));
        if (_profile.Tokens.Length == 0)
            Text("在场时解锁同色牌，阵亡后休整一轮。", 1321, 636, 18, Mist, false);
        foreach (var token in _profile.Tokens)
        {
            var row = new Rect2(1141, 609, 360, 56);
            Panel(row, Alpha(token.Tint, .09f), row.HasPoint(_pointer) ? Ivory : token.Tint);
            DrawTextureRectRegion(token.Art, new(1151, 614, 46, 46), token.Region);
            Text($"衍生随从    ·    {token.Name}    ›", 1346, 636, 20, Ivory);
            _hits.Add(new(row, () => _detail = token, token));
        }
    }

    private void PartnerGuide(bool edit)
    {
        int y = edit ? 612 : 686;
        var partner = _profile.Partner;
        Rule(1321, y, 360);
        var row = new Rect2(1135, y + 8, 372, 60);
        DrawTextureRectRegion(partner.Art, new(1152, y + 15, 46, 46), partner.Region);
        string label = edit && _roster.Contains(partner.Id) ? "队内联动" : "推荐搭档";
        Text($"{label}   ·   {partner.Name}   ›", 1351, y + 37, 21, row.HasPoint(_pointer) ? Ivory : partner.Tint);
        _hits.Add(new(row, () => _profile = _library.Heroes[partner.Id], partner));
        string combo = _profile.Combo;
        int split = combo.IndexOf('，') + 1;
        Text(combo[..split], 1321, y + 86, 18, Ivory, false, 383);
        Text(combo[split..], 1321, y + 115, 18, Ivory, false, 383);
    }
}
