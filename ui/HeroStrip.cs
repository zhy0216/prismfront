using Godot;

namespace Prismfront;

public partial class Front
{
    private static readonly string[] FactionNames = ["红色", "绿色", "蓝色"];
    private const int VisibleHeroes = 5;
    private HeroProfile _profile = null!;
    private HeroProfile[] _factionHeroes = [];
    private float _heroScroll, _heroSnapAt;
    private (float Start, bool Thumb)? _heroGrab;

    private Rect2 HeroRow => _page == Page.DeckEditor ? new(320, 221, 900, 220) : new(54, 212, 1020, 208);
    private Rect2 HeroTrack => _page == Page.DeckEditor ? new(380, 472, 780, 36) : new(114, 429, 900, 34);
    private float HeroStep => HeroRow.Size.X / VisibleHeroes;
    private float HeroThumbStep => HeroTrack.Size.X / _factionHeroes.Length;
    private Rect2 HeroThumb => new(HeroTrack.Position.X + _heroScroll * HeroThumbStep, HeroTrack.Position.Y,
        VisibleHeroes * HeroThumbStep, HeroTrack.Size.Y);

    // Links from the menu, a partner or the deck can point outside the visible row.
    private void SelectHero(HeroProfile profile)
    {
        if (_profile?.Hero.Faction != profile.Hero.Faction)
        {
            _factionHeroes = _library.Heroes.Values.Where(p => p.Hero.Faction == profile.Hero.Faction).ToArray();
            _heroScroll = 0;
        }
        _profile = profile;
        int index = Array.IndexOf(_factionHeroes, profile);
        _heroScroll = Math.Clamp(Mathf.Round(_heroScroll), index - VisibleHeroes + 1, index);
        _hits.Clear();
    }

    private void SelectFaction(string faction)
    {
        if (_profile.Hero.Faction == faction) return;
        var member = _roster.Select(id => _library.Heroes[id]).FirstOrDefault(p => p.Hero.Faction == faction);
        SelectHero(member ?? _library.Heroes.Values.First(p => p.Hero.Faction == faction));
    }

    private void ScrollHeroes(float offset)
    {
        _heroScroll = Math.Clamp(offset, 0, _factionHeroes.Length - VisibleHeroes);
        _heroSnapAt = _clock + .12f;
        _hits.Clear();
    }

    private void SettleHeroes(float dt)
    {
        if (_heroGrab == null && _pressed == null && _clock >= _heroSnapAt)
            _heroScroll = Mathf.MoveToward(_heroScroll, Mathf.Round(_heroScroll), 5 * dt);
    }

    private bool HeroScrollInput(InputEvent ev)
    {
        if (_deckDialog != DeckDialog.None || _detail != null || _drag || _deckScrollGrab != null) return false;
        if (ev is InputEventMouseMotion && _heroGrab == null && _pressed != null && HeroRow.HasPoint(_pressPoint))
        {
            var delta = _pointer - _pressPoint;
            // At the start of the row a rightward drag can go straight to the deck.
            if (delta.X > 0 && _heroScroll == 0 && _pressed.DeckDrag) return false;
            if (delta.Length() > 9 && Math.Abs(delta.X) > Math.Abs(delta.Y))
                _heroGrab = (_heroScroll, false);
        }
        if (_heroGrab is { } grab)
        {
            if (ev is InputEventMouseMotion)
            {
                // Crossing into the deck hands the original card to the normal drag handler.
                if (!grab.Thumb && _pressed is { DeckDrag: true } && _pointer.X >= HeroRow.End.X)
                {
                    ScrollHeroes(grab.Start);
                    _heroGrab = null;
                    return false;
                }
                float dx = _pointer.X - _pressPoint.X;
                ScrollHeroes(grab.Start + (grab.Thumb ? dx / HeroThumbStep : -dx / HeroStep));
            }
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }
                or InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
            {
                _heroGrab = null;
                _pressed = null;
                _heroSnapAt = _clock;
            }
            return true;
        }
        if (_pressed != null) return false;
        var area = HeroRow.Merge(HeroTrack);
        if (ev is InputEventPanGesture pan && area.HasPoint(pan.Position))
        {
            float delta = Math.Abs(pan.Delta.X) >= Math.Abs(pan.Delta.Y) ? pan.Delta.X : pan.Delta.Y;
            ScrollHeroes(_heroScroll + delta * 32 / HeroStep);
            return true;
        }
        if (ev is not InputEventMouseButton { Pressed: true } b || !area.HasPoint(_pointer)) return false;
        if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight)
        {
            int direction = b.ButtonIndex is MouseButton.WheelLeft or MouseButton.WheelUp ? -1 : 1;
            ScrollHeroes(_heroScroll + direction * (b.Factor > 0 ? b.Factor : 1));
            return true;
        }
        if (b.ButtonIndex != MouseButton.Left || !HeroTrack.HasPoint(_pointer)) return false;
        if (!HeroThumb.HasPoint(_pointer))
            ScrollHeroes((_pointer.X - HeroTrack.Position.X - HeroThumb.Size.X / 2) / HeroThumbStep);
        _pressPoint = _pointer;
        _heroGrab = (_heroScroll, true);
        return true;
    }

    private void HeroStrip(bool edit)
    {
        for (int i = 0; i < Factions.Length; i++)
        {
            string faction = Factions[i];
            Rect2 tab = edit ? new(326 + i * 300, 135, 288, 52) : new(60 + i * 344, 135, 320, 52);
            var mid = tab.GetCenter();
            var tint = Card.FactionTint(faction);
            Button(tab, "", () => SelectFaction(faction), faction == _profile.Hero.Faction, accent: tint);
            Diamond(mid - Vector2.Right * 30, 10, tint, Ivory, 1.25f);
            Text(FactionNames[i], mid.X + 14, mid.Y - 1, 22, Ivory);
        }

        var row = HeroRow;
        _hits.Add(new(row, null)); // A swipe can also start in a gap.
        for (int i = 0; i < _factionHeroes.Length; i++)
        {
            var slot = new Rect2(row.Position.X + (i - _heroScroll) * HeroStep, row.Position.Y, HeroStep, row.Size.Y);
            var visible = slot.Intersection(row);
            if (!visible.HasArea()) continue;
            var profile = _factionHeroes[i];
            var box = Center(visible.GetCenter(), new(edit ? 154 : 146, row.Size.Y));
            // Keep cards inside the strip as they slide past either edge.
            float scale = visible.Size.X / HeroStep;
            var hit = ScaleAt(box, scale);
            if (scale < 1) DrawSetTransform(box.GetCenter() * (1 - scale), 0, Vector2.One * scale);
            bool selected = _profile == profile;
            bool hover = !_drag && _heroGrab == null && MenuHover(hit);
            var hero = profile.Hero;
            if (selected) Panel(box.Grow(7), Alpha(hero.Tint, .16f), hero.Tint, 14, 2);
            PaintCard(hero, box, lit: selected || hover);
            if (edit && _roster.Contains(hero.Id))
            {
                Panel(new(box.End.X - 62, box.Position.Y + 7, 68, 28), Ink, Aqua, 6);
                Text("已入队", box.End.X - 28, box.Position.Y + 21, 16, Aqua);
            }
            if (scale < 1) DrawSetTransform(Vector2.Zero);
            _hits.Add(new(hit, () => SelectHero(profile), hero, DeckDrag: edit));
        }

        var track = HeroTrack;
        var thumb = HeroThumb;
        int y = (int)track.GetCenter().Y;
        if (_heroScroll > 0) DeckArrow((int)track.Position.X - 30, y, -1, () => ScrollHeroes(Mathf.Ceil(_heroScroll) - 1));
        if (_heroScroll < _factionHeroes.Length - VisibleHeroes)
            DeckArrow((int)track.End.X + 30, y, 1, () => ScrollHeroes(Mathf.Floor(_heroScroll) + 1));
        bool active = _heroGrab != null || MenuHover(track);
        DrawRect(Center(track.GetCenter(), new(track.Size.X, 4)), Alpha(Mist, .25f));
        Panel(Center(thumb.GetCenter(), new(thumb.Size.X, 10)), active ? Ivory : Gold, default, 4);
        for (int i = -1; i <= 1; i++)
            DrawRect(Center(thumb.GetCenter() + Vector2.Right * (5 * i), new(2, 6)), Ink);
    }
}
