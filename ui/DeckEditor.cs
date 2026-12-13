using Godot;

namespace Prismfront;

public partial class Front
{
    // A draft owns its list. Neither browsing nor cancelling an edit changes a playable deck.
    private SavedDeck? _sourceDeck;
    private List<string> _editCards = [];
    private int _editFaction;
    private bool DeckChanged => !_editCards.SequenceEqual(_sourceDeck?.Cards ?? []);

    private void EditDeck(SavedDeck? source)
    {
        _sourceDeck = source;
        _editCards = [.. source?.Cards ?? []];
        _editFaction = 0;
        _showExpansion = _editCards.Any(id => _library.Get(id).Breakthrough);
        if (_page != Page.DeckEditor) Go(Page.DeckEditor);
        _notice = "";
    }

    private void LeaveEditor(Action action)
    {
        if (DeckChanged) ConfirmDeckAction("放弃未保存的修改？", "放弃修改", action);
        else action();
    }

    private int FactionCount(string faction) => _editCards.Count(id => _library.Get(id).Faction == faction);

    private void AddCopy(Card card)
    {
        if (_editCards.Count(id => id == card.Id) >= GameMatch.MaxCopies)
            Notify($"同名卡最多选 {GameMatch.MaxCopies} 张");
        else if (FactionCount(card.Faction) >= GameMatch.CardsPerHero)
            Notify($"本阵营已满 {GameMatch.CardsPerHero} 张，请先移除一张");
        else
        {
            _editCards.Add(card.Id);
            // Reversing an edit should also restore the order used by seeded matches.
            if (_sourceDeck != null && _editCards.Count == GameMatch.DeckSize &&
                _editCards.Order(StringComparer.Ordinal).SequenceEqual(_sourceDeck.Cards.Order(StringComparer.Ordinal)))
                _editCards = [.. _sourceDeck.Cards];
            _notice = "";
        }
    }

    private void RemoveCopy(Card card)
    {
        _editCards.Remove(card.Id);
        _notice = "";
    }

    private void DeckEditor()
    {
        Header("编辑牌组");
        CollectionTabs();
        Button(new(1210, 48, 155, 51), "新建牌组", () => LeaveEditor(() => EditDeck(null)));
        Button(new(1385, 48, 155, 51), "载入牌组", OpenDeckList);
        for (int i = 0; i < Factions.Length; i++) FactionTab(i);

        string faction = Factions[_editFaction];
        var cards = _library.All.Values.Where(c => c.Collectible && c.Faction == faction).OrderBy(c => c.Cost).ToArray();
        bool full = FactionCount(faction) == GameMatch.CardsPerHero;
        int index = 0;
        foreach (var card in cards.Where(c => c.Breakthrough == _showExpansion))
        {
            int copies = _editCards.Count(id => id == card.Id);
            var box = _showExpansion ? new Rect2(72 + index * 202, 300, 174, 258)
                : new Rect2(60 + index % 6 * 172, 239 + index / 6 * 290, 148, 216);
            bool hover = box.HasPoint(_pointer) && _detail == null && _deckDialog == DeckDialog.None;
            PaintCard(card, box, lit: hover, faded: full && copies == 0 && !hover);
            _hits.Add(new(box, () => AddCopy(card), card));
            CopyBar(card, box, copies, full);
            if (_showExpansion) CardCaption(card, box.GetCenter().X, 664);
            index++;
        }
        if (_showExpansion)
        {
            Rule(563, 741, 389);
            Text("切换到基础卡牌可混合构筑", 563, 778, 19, Mist, false);
        }
        DeckSummary(cards);
        var focus = At(_pointer)?.Card;
        string action = full ? "点击 − 移除一张，再点击卡牌加入" : "点击卡牌加入牌组";
        string hint = focus != null ? $"{focus.Name}   ·   {focus.Text}" :
            $"{action}   ·   右键查看详情   ·   每个阵营 {GameMatch.CardsPerHero} 张，同名卡最多 {GameMatch.MaxCopies} 张";
        bool warning = _notice != "" && _clock < _noticeUntil;
        Text(warning ? _notice : hint, 563, 847, 20, warning ? Coral : focus?.Tint ?? Mist, false, 1000);
    }

    private void FactionTab(int index)
    {
        var hero = _library.Get(GameMatch.Heroes[index]);
        var box = new Rect2(60 + index * 344, 140, 320, 73);
        var center = box.GetCenter();
        bool active = _editFaction == index, hover = box.HasPoint(_pointer);
        Color hue = hero.Tint;
        Panel(box, active ? hue.Darkened(.76f) : Alpha(Ink, .86f), active || hover ? hue : Alpha(hue, .42f),
            10, active ? 2 : 1);
        var art = new Rect2(box.Position + new Vector2(10, 7), new(59, 59));
        DrawTextureRectRegion(hero.Art, art, hero.Region);
        Text(FactionNames[index], center.X - 5, center.Y - 1, 23, active || hover ? Ivory : Mist);
        int count = FactionCount(hero.Faction);
        Text($"{count} / {GameMatch.CardsPerHero}", center.X + 107, center.Y, 20, hue, false);
        if (active) Diamond(new(center.X, box.End.Y), 7, hue, Ivory);
        _hits.Add(new(box, () => { _editFaction = index; _notice = ""; }, hero));
    }

    private void CopyBar(Card card, Rect2 box, int count, bool full)
    {
        var bar = new Rect2(box.Position.X, box.End.Y + 6, box.Size.X, 40);
        var mid = bar.GetCenter();
        Panel(bar, Alpha(Ink, .92f), Alpha(count > 0 ? card.Tint : Mist, .45f), 7);
        Text(count.ToString(), mid.X, mid.Y, 21, count > 0 ? Ivory : Mist);
        Step(-1, count > 0, () => RemoveCopy(card));
        Step(1, !full && count < GameMatch.MaxCopies, () => AddCopy(card));

        void Step(int sign, bool enabled, Action change)
        {
            var button = Center(mid + new Vector2(sign * 50, 0), new(48, 40));
            var divider = mid + new Vector2(sign * 26, 0);
            DrawLine(divider - Vector2.Down * 11, divider + Vector2.Down * 11, Alpha(Mist, .27f));
            bool hover = enabled && button.HasPoint(_pointer);
            if (hover) Panel(button, Alpha(card.Tint, .21f), card.Tint, 7);
            Text(sign < 0 ? "−" : "+", button.GetCenter().X, mid.Y - 1, 25, enabled ? Gold : Alpha(Mist, .35f), false);
            if (enabled) _hits.Add(new(button, change, card));
        }
    }

    private void DeckSummary(Card[] cards)
    {
        const int x = 1321;
        Panel(new(1102, 140, 438, 728), Alpha(Ink, .9f), Alpha(Gold, .8f), 18);
        Text(_sourceDeck?.Name ?? "新牌组", x, 187, 30, Ivory, width: 374);
        int total = _editCards.Count, spells = _editCards.Count(id => _library.Get(id).Spell);
        bool ready = total == GameMatch.DeckSize;
        Text($"{total} / {GameMatch.DeckSize} 张     ·     随从 {total - spells}     法术 {spells}", x, 234, 20, ready ? Aqua : Mist, false);
        Rule(x, 270, 366);
        Text(FactionNames[_editFaction] + "   ·   已选卡牌", x, 304, 21, Gold);
        int row = 0;
        foreach (var card in cards)
        {
            int copies = _editCards.Count(id => id == card.Id);
            if (copies == 0) continue;
            var box = new Rect2(1127, 330 + row++ * 39, 388, 36);
            float y = box.GetCenter().Y;
            bool hover = box.HasPoint(_pointer);
            Panel(box, Alpha(card.Tint, hover ? .22f : .08f), hover ? card.Tint : default, 5);
            DrawTextureRectRegion(card.Art, new(1131, y - 16, 32, 32), card.Region);
            Diamond(new(1192, y), 14, card.Tint.Darkened(.68f), card.Tint, 1.1f);
            Text(card.Cost.ToString(), 1192, y, 16, Ivory);
            Text(card.Name, 1300, y, 18, Ivory);
            Text($"× {copies}", 1424, y, 18, card.Tint, false);
            Text("−", 1485, y - 1, 22, hover ? Ivory : Gold, false);
            _hits.Add(new(box, () => RemoveCopy(card), card));
        }
        if (row == 0) Text("点击左侧卡牌添加", x, 491, 21, Mist, false);
        Text(ready ? "牌组已满，可保存使用" : $"还需选择 {GameMatch.DeckSize - total} 张卡牌", x, 748, 19,
            ready ? Aqua : Mist, false);
        Button(new(1141, 784, 360, 59), "保存并使用", OpenDeckName, true, ready, 24);
    }
}
