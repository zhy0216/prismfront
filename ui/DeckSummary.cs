using Godot;

namespace Prismfront;

public partial class Front
{
    private Card? _pendingCopy;
    private const int GroupHeader = 44, GroupGap = 6, RowHeight = 31, VisibleRows = 14;
    private static readonly Rect2 DeckPanel = new(1240, 135, 300, 730);
    private static readonly Rect2 DeckRows = new(1252, 200, 264,
        (GroupHeader + GroupGap) * GameMatch.HeroesPerDeck - GroupGap + RowHeight * VisibleRows);
    private float _deckScroll;
    private float? _deckScrollGrab;
    private int FirstDeckRow => Mathf.RoundToInt(_deckScroll);
    private int LastDeckRow => Math.Max(0, _roster.Count * GameMatch.KindsPerHero - VisibleRows);

    // Scroll only card rows. All three headers stay available as drag targets.
    private int RowsBefore(int group) => Math.Clamp(group * GameMatch.KindsPerHero - FirstDeckRow, 0, VisibleRows);

    private Rect2 HeroGroupBox(int index)
    {
        float Top(int i) => DeckRows.Position.Y + i * (GroupHeader + GroupGap) + RowsBefore(i) * RowHeight;
        float y = Top(index), next = Top(index + 1);
        if (index >= _roster.Count)
        {
            float start = Top(_roster.Count);
            float step = (DeckRows.End.Y + GroupGap - start) / (GameMatch.HeroesPerDeck - _roster.Count);
            y = start + (index - _roster.Count) * step;
            next = y + step;
        }
        return new(DeckRows.Position.X, y, DeckRows.Size.X, next - y - GroupGap);
    }

    private Rect2 CopyRowBox(int index, int row)
    {
        int visible = index * GameMatch.KindsPerHero + row - FirstDeckRow;
        if (visible is < 0 or >= VisibleRows) return default;
        float y = DeckRows.Position.Y + index * (GroupHeader + GroupGap) + GroupHeader + visible * RowHeight;
        return new(DeckRows.Position.X + 2, y, DeckRows.Size.X - 4, RowHeight);
    }

    private static readonly Rect2 DeckTrack = new(1518, DeckRows.Position.Y, 20, DeckRows.Size.Y);
    private float ScrollStep => DeckTrack.Size.Y / (VisibleRows + LastDeckRow);
    private Rect2 DeckThumb => new(DeckTrack.Position.X, DeckTrack.Position.Y + _deckScroll * ScrollStep,
        DeckTrack.Size.X, VisibleRows * ScrollStep);

    private void ScrollDeck(float offset)
    {
        int first = FirstDeckRow;
        _deckScroll = Math.Clamp(offset, 0, LastDeckRow);
        if (first == FirstDeckRow) return;
        // A press or a second click before the next draw must not act on a displaced row.
        if (!_drag) _pressed = null;
        _hits.Clear();
    }

    private bool DeckScrollInput(InputEvent ev)
    {
        if (_deckDialog != DeckDialog.None || _detail != null || LastDeckRow == 0) return false;
        if (_deckScrollGrab is float grab)
        {
            if (ev is InputEventMouseMotion)
                ScrollDeck((_pointer.Y - grab - DeckTrack.Position.Y) / ScrollStep);
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
                _deckScrollGrab = null;
            return true;
        }
        if (ev is InputEventPanGesture pan && DeckPanel.HasPoint(pan.Position))
        {
            ScrollDeck(_deckScroll + pan.Delta.Y);
            return true;
        }
        if (ev is not InputEventMouseButton { Pressed: true } b || !DeckPanel.HasPoint(_pointer)) return false;
        if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            ScrollDeck(_deckScroll + (b.ButtonIndex == MouseButton.WheelUp ? -1 : 1) * b.Factor);
            return true;
        }
        if (b.ButtonIndex != MouseButton.Left || !DeckTrack.HasPoint(_pointer)) return false;
        _deckScrollGrab = DeckThumb.HasPoint(_pointer) ? _pointer.Y - DeckThumb.Position.Y : DeckThumb.Size.Y / 2;
        ScrollDeck((_pointer.Y - _deckScrollGrab.Value - DeckTrack.Position.Y) / ScrollStep);
        return true;
    }

    private void DeckSummary(bool replacing)
    {
        Panel(DeckPanel, Alpha(Ink, .94f), Alpha(Gold, .8f), 18);
        float x = DeckPanel.GetCenter().X;
        Text(_sourceDeck?.Name ?? "新牌组", x, 155, 23, Ivory, width: 266);
        int total = _roster.Sum(_composition.Total);
        int spells = _roster.SelectMany(id => _library.Heroes[id].Cards)
            .Where(c => c.Spell).Sum(c => _composition.Copies(c.Id));
        bool ready = _composition.Ready;
        Text($"{total} / {GameMatch.DeckSize} 张   ·   随从 {total - spells}   法术 {spells}", x, 182, 17, ready ? Aqua : Mist, false);
        for (int i = 0; i < GameMatch.HeroesPerDeck; i++) DeckGroup(i, replacing);
        if (LastDeckRow > 0)
        {
            DrawRect(DeckTrack.GrowIndividual(-8, 0, -8, 0), Alpha(Mist, .2f));
            DrawRect(DeckThumb.GrowIndividual(-7, 0, -7, 0), _deckScrollGrab != null || DeckTrack.HasPoint(_pointer) ? Ivory : Gold);
        }

        var shortHero = _roster.FirstOrDefault(h => _composition.Total(h) < GameMatch.CardsPerHero);
        string hint = shortHero != null
            ? $"{_library.Get(shortHero).Name}还缺 {GameMatch.CardsPerHero - _composition.Total(shortHero)} 张专属卡"
            : replacing ? $"选择一位英雄换成{_profile.Hero.Name}" : ready ? "拖动头像换位   ·   滚动查看卡牌" :
                $"还需选择 {GameMatch.HeroesPerDeck - _roster.Count} 位英雄";
        if (_pendingCopy != null) hint = $"换入{_pendingCopy.Name}   ·   请选择换出的牌";
        Text(hint, x, 795, 17, _pendingCopy != null ? Aqua : shortHero != null ? Coral : Mist, false, 270);
        Button(new(1258, 812, 264, 42), "保存并使用", OpenDeckName, true, ready && _pendingCopy == null, 21);
    }

    private void DeckGroup(int index, bool replacing)
    {
        var box = HeroGroupBox(index);
        float x = box.Position.X;
        bool dropping = _drag && _pressed?.Card is { Hero: true } held && box.HasPoint(_pointer) && HeroDropIndex(held) >= 0;
        if (index >= _roster.Count)
        {
            bool canAdd = !_roster.Contains(_profile.Hero.Id);
            bool light = dropping || canAdd && !_drag && box.HasPoint(_pointer);
            Panel(box, Alpha(Aqua, light ? .15f : .025f), light ? Aqua : Alpha(Mist, .36f));
            var p = box.GetCenter();
            bool compact = box.Size.Y <= GroupHeader;
            var plus = compact ? p - Vector2.Right * 66 : p + Vector2.Up * 22;
            Diamond(plus, compact ? 15 : 21, Ink, light ? Aqua : Gold);
            Text("+", plus.X, plus.Y - 1, compact ? 20 : 26, Ivory);
            string title = dropping ? $"加入{_pressed!.Card!.Name}" : light ? $"加入{_profile.Hero.Name}" : "拖入英雄";
            Text(title, p.X + (compact ? 25 : 0), p.Y + (compact ? 0 : 25), 20, light ? Aqua : Mist);
            if (canAdd) _hits.Add(new(box, () => ChangeHero(_roster.Count, _profile.Hero.Id)));
            return;
        }

        var member = _library.Heroes[_roster[index]];
        var hero = member.Hero;
        bool active = member == _profile;
        float y = box.Position.Y + GroupHeader / 2;
        int total = _composition.Total(hero.Id);
        Color edge = dropping ? Aqua : Alpha(hero.Tint, active ? .95f : .45f);
        Panel(box, Alpha(dropping ? Aqua : hero.Tint, dropping ? .18f : active ? .1f : .035f), edge, 9, dropping ? 3 : 1);
        var header = new Rect2(box.Position, new(box.Size.X, GroupHeader));
        Panel(header, Alpha(hero.Tint, active ? .14f : .08f), default, 7);
        DrawTextureRectRegion(hero.Art, new(x + 7, y - 19, 38, 38), hero.Region);
        Text(index < 2 ? "首轮" : "次轮", x + 77, y - 1, 17, index < 2 ? Gold : Mist, false);
        Text($"{total} / {GameMatch.CardsPerHero}", x + 138, y - 1, 18, total == GameMatch.CardsPerHero ? hero.Tint : Coral, false);
        _hits.Add(new(header, () => SelectHero(member), hero, DeckDrag: true));
        string? candidate = replacing ? _profile.Hero.Id : null;
        Button(new(x + 180, y - 16, 78, 32), replacing ? "替换" : "移除",
            () => ChangeHero(index, candidate), replacing, size: 17);

        for (int row = 0; row < member.Cards.Length; row++)
        {
            var card = member.Cards[row];
            var line = CopyRowBox(index, row);
            if (!line.HasArea()) continue;
            float cy = line.GetCenter().Y;
            bool target = ExchangeTarget(card);
            bool hover = line.HasPoint(_pointer) && !_drag && _detail == null && _deckDialog == DeckDialog.None;
            if (hover || target) Panel(line, Alpha(target ? Aqua : Ivory, .14f), target ? Aqua : default, 3);
            bool unused = _composition.Copies(card.Id) == 0;
            DrawTextureRectRegion(card.Art, new(x + 12, cy - 14, 28, 28), card.Region, unused ? Alpha(Mist, .4f) : Colors.White);
            Diamond(new(x + 65, cy), 12, hero.Tint.Darkened(.7f), Alpha(hero.Tint, unused ? .35f : .9f), 1.12f);
            Text(card.Cost.ToString(), x + 65, cy - 1, 16, unused ? Mist : Ivory);
            if (card.Signature) Text("招牌", x + 105, cy - 1, 15, Gold);
            if (card.Support is { } support)
                Text(support.Label, x + 105, cy - 1, 15, HasSupport(support) && !unused ? support.Tint : Mist, false);
            _hits.Add(new(line, () => SelectHero(member), card));
            CopyControls(card, new(x + 132, line.Position.Y, 128, line.Size.Y), line);
        }
    }

    private Card? DeckHoverCard() =>
        !_drag && _deckScrollGrab == null && _detail == null && _deckDialog == DeckDialog.None && DeckRows.HasPoint(_pointer)
            ? At(_pointer)?.Card : null;

    private void DrawDeckPreview(Card card)
    {
        var p = new Vector2(DeckPanel.Position.X - 154, Math.Clamp(_pointer.Y, 337, 640));
        var panel = Center(p, new(274, 404));
        Panel(panel.Grow(5), Alpha(Shadow, .8f), default, 15);
        Panel(panel, Ink, card.Tint, 12, 2);
        PaintCard(card, Center(p + Vector2.Up * 31, new(210, 306)), preview: true);
        for (int i = 0; i < card.HandCaption.Length; i++)
            Text(card.HandCaption[i], p.X, p.Y + 162 + (i - (card.HandCaption.Length - 1) * .5f) * 26,
                19, Ivory, false, 248);
    }

    private void CopyControls(Card card, Rect2 box, Rect2 area)
    {
        string hero = card.HeroId!;
        int count = _composition.Copies(card.Id);
        bool small = box.Size.Y == RowHeight;
        var mid = box.GetCenter();
        int size = small ? 16 : 22;
        if (_pendingCopy is { } incoming && incoming.HeroId == hero)
        {
            bool cancel = incoming == card;
            bool canSwap = _composition.CanExchange(hero, incoming.Id, card.Id);
            var hue = cancel ? Gold : canSwap ? Aqua : Mist;
            bool hover = (cancel || canSwap) && area.HasPoint(_pointer);
            string label = cancel ? $"×{count}   取消" : canSwap ? $"×{count}   换出" : "×0";
            if (canSwap || cancel)
            {
                Panel(box.Grow(-1), Alpha(hue, hover ? .3f : .1f), hue, 5);
                _hits.Add(new(area, () =>
                {
                    if (canSwap) _composition.Exchange(hero, incoming.Id, card.Id);
                }, card));
            }
            Text(label, mid.X, mid.Y - 1, size, hue);
            return;
        }
        Text(count.ToString(), mid.X, mid.Y - 1, size, count == 0 ? Mist : count == GameMatch.MaxCopies ? Gold : Ivory);
        foreach (int delta in new[] { -1, 1 })
        {
            var center = mid + Vector2.Right * delta * (small ? 44 : 42);
            var hit = Center(center, new(small ? 40 : 42, box.Size.Y));
            bool exchange = delta > 0 && count < GameMatch.MaxCopies && _composition.Total(hero) == GameMatch.CardsPerHero;
            bool enabled = exchange || _composition.CanAdjust(hero, card.Id, delta);
            bool hover = enabled && hit.HasPoint(_pointer) && !_drag && _detail == null && _deckDialog == DeckDialog.None;
            var hue = hover ? Ivory : exchange ? Gold : enabled ? Aqua : Alpha(Mist, .39f);
            var tile = hit.Grow(-2);
            Panel(tile, Alpha(hue, hover ? .27f : .08f), Alpha(hue, hue.A * .65f), small ? 4 : 7);
            int radius = small ? 6 : 8;
            DrawLine(center - Vector2.Right * radius, center + Vector2.Right * radius, hue, 2, true);
            if (delta > 0) DrawLine(center - Vector2.Down * radius, center + Vector2.Down * radius, hue, 2, true);
            if (enabled) _hits.Add(new(hit, () =>
            {
                SelectHero(_library.Heroes[hero]);
                if (exchange)
                {
                    _pendingCopy = card;
                    _hits.Clear();
                }
                else _composition.Adjust(hero, card.Id, delta);
            }));
        }
    }

    // Compute both previews and drops from geometry. A fast drag can finish
    // before the next draw, and the pointer can be over a row's +/- controls.
    private int HeroDropIndex(Card hero)
    {
        int from = _roster.IndexOf(hero.Id);
        for (int i = 0; i < GameMatch.HeroesPerDeck; i++)
        {
            if (!HeroGroupBox(i).HasPoint(_pointer)) continue;
            if (from >= 0 && (from == i || i >= _roster.Count)) return -1;
            return Math.Min(i, _roster.Count);
        }
        return -1;
    }

    private Card? ExchangeCard(Card incoming)
    {
        string hero = incoming.HeroId!;
        int index = _roster.IndexOf(hero);
        if (index < 0) return null;
        var pool = _library.Heroes[hero].Cards;
        for (int i = 0; i < pool.Length; i++)
        {
            if (!CopyRowBox(index, i).HasPoint(_pointer) &&
                !(_profile.Hero.Id == hero && EditorCardBox(i).HasPoint(_pointer))) continue;
            return _composition.CanExchange(hero, incoming.Id, pool[i].Id) ? pool[i] : null;
        }
        return null;
    }

    private bool ExchangeTarget(Card card) =>
        _drag && _pressed?.Card is { Collectible: true } incoming && ExchangeCard(incoming) == card;

    private void DropDeckCard(Card card)
    {
        if (card.Hero && HeroDropIndex(card) is int index and >= 0)
            ChangeHero(index, card.Id);
        else if (!card.Hero && ExchangeCard(card) is { } outgoing)
            _composition.Exchange(card.HeroId!, card.Id, outgoing.Id);
        else
        {
            _audio.Play(Sound.Back);
            return;
        }
        _audio.Play(Sound.Place);
    }

    private string DeckDragHint()
    {
        var card = _pressed!.Card!;
        if (card.Hero)
        {
            int index = HeroDropIndex(card);
            if (_roster.Contains(card.Id))
                return index >= 0
                    ? $"与{_library.Get(_roster[index]).Name}交换部署顺序" : "拖到另一位队内英雄上换位";
            return index < 0 ? "拖至右侧空位加入，拖至已有英雄直接替换" :
                index < _roster.Count ? $"用{card.Name}替换{_library.Get(_roster[index]).Name}" : $"加入{card.Name}";
        }
        return ExchangeCard(card) is { } outgoing ? $"用 1 张{card.Name}替换 1 张{outgoing.Name}" :
            $"拖到{_profile.Hero.Name}的另一种专属卡上，换入 1 张{card.Name}";
    }

    private void DrawDeckDrag()
    {
        var card = _pressed!.Card!;
        // Offset the drag proxy so the receiving row stays legible.
        var p = new Vector2(Math.Clamp(_pointer.X - 101, 101, DeckPanel.Position.X - 101), Math.Clamp(_pointer.Y - 43, 31, 869));
        Panel(Center(p, new(190, 55)), Ink, card.Tint, 9, 2);
        DrawTextureRectRegion(card.Art, Center(p - Vector2.Right * 65, new(42, 42)), card.Region);
        Text(card.Name, p.X + 24, p.Y - 1, 19, Ivory, width: 124);
    }
}
