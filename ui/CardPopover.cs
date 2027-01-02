using Godot;

namespace Prismfront;

public partial class Front
{
    private sealed record CardPopover(Vector2 Origin, Rect2 Box)
    {
        // Include the gap between the card and its popover, even at low mouse speeds.
        public bool Contains(Vector2 point) => Box.Grow(10).HasPoint(point);

        // A diagonal path to the far end of the text can cross another card or a skill.
        public bool OnPath(Vector2 point)
        {
            if (Origin.Y >= Box.Position.Y && Origin.Y <= Box.End.Y)
            {
                float x = Origin.X < Box.Position.X ? Box.Position.X : Box.End.X;
                return Geometry2D.PointIsInsideTriangle(point, Origin, new(x, Box.Position.Y), new(x, Box.End.Y));
            }
            float edge = Origin.Y > Box.End.Y ? Box.End.Y : Box.Position.Y;
            return Geometry2D.PointIsInsideTriangle(point, Origin, new(Box.Position.X, edge), new(Box.End.X, edge));
        }
    }

    private sealed record Keyword(Rect2 Box, string Word, string Rule);
    private static readonly Color KeywordColor = new("ffda91");
    private readonly List<Keyword> _keywords = [];
    private CardPopover? _popover;
    private float _approachUntil;
    private Keyword? _keyword;
    private Vector2 _cursor;

    // Keep the lifted hand and its forecast on the source while reading.
    private Vector2 _pointer => _popover is { } panel && (panel.Contains(_cursor) || _clock < _approachUntil)
        ? panel.Origin : _cursor;

    private bool CardHoverInput(InputEventMouse mouse)
    {
        var previous = At(_pointer);
        _cursor = mouse.Position;
        // The twelve offers are tightly stacked. Allow moving directly to the
        // next candidate even when its portrait is underneath a tooltip.
        if (_page == Page.PuzzleLineup && _popover != null && previous?.Box != At(_cursor)?.Box)
        {
            _popover = null;
            _hoverTime = 0;
        }
        if (_popover?.Contains(_cursor) == true) return true;
        // Track movement between badges on this unit. Pin the origin only
        // once the cursor leaves the card on its way to the popover.
        if (mouse is InputEventMouseMotion && _popover?.OnPath(_cursor) == true &&
            !(previous is { Unit: > 0 } && At(_cursor)?.Unit == previous.Unit))
        {
            _approachUntil = _clock + .18f;
            return true;
        }
        _approachUntil = 0;
        if (mouse is InputEventMouseButton { Pressed: true })
        {
            _popover = null;
            _hoverTime = 0;
        }
        else if (At(_cursor)?.Card != previous?.Card) _hoverTime = 0;
        return false;
    }

    // Measure and paint the same runs so a fitted line still has exact hover targets.
    private void RulesText(string text, float x, float y, int size, Color color, float width, bool centered = true)
    {
        if (text.Length == 0) return;
        float Measure(string s) => _sans.GetStringSize(s, fontSize: size).X;
        float length = Measure(text);
        if (length > width) size = Math.Max(1, (int)(size * width / length));
        if (centered) x -= Measure(text) / 2;
        float baseline = Mathf.Round(y + (_sans.GetAscent(size) - _sans.GetDescent(size)) / 2);
        void Run(string value, Color tint)
        {
            if (value.Length == 0) return;
            DrawString(_sans, new(Mathf.Round(x), baseline), value, fontSize: size, modulate: tint);
            x += Measure(value);
        }

        int start = 0;
        foreach (var (index, word, rule) in CardKeywords.Find(text))
        {
            Run(text[start..index], color);
            float span = Measure(word);
            var box = new Rect2(x, y - size * .5f - 2, span, size + 5);
            _keywords.Add(new(box, word, rule));
            bool hover = box.HasPoint(_cursor);
            if (hover) DrawRect(box, Alpha(Gold, .22f));
            DrawRect(new(x + 1, Mathf.Round(box.End.Y + 1), span - 2, 1), Alpha(Gold, hover ? 1 : .7f));
            Run(word, hover ? Colors.White : KeywordColor);
            start = index + word.Length;
        }
        Run(text[start..], color);
    }

    private bool CanReadCard => !_drag && _pressed == null && _deckDialog == DeckDialog.None &&
        _heroGrab == null && _deckScrollGrab == null && _page switch
        {
            Page.Match when _battlePanel is BattlePanel.Decks or BattlePanel.History => true,
            Page.Match => !_handover && !_confirm && _battlePanel == BattlePanel.None && !Choosing && !MyPrompt && !Busy && !SuppressDeploymentHover &&
                (Watching || View["winner"] == null),
            Page.Gallery => true,
            Page.PuzzleLineup => _lineupHint == 0 && _detail == null,
            Page.DeckEditor => _detail != null || !DeckPanel.HasPoint(_pointer),
            _ => false
        };

    private void DrawCardHelp()
    {
        if (CanReadCard && At(_pointer) is { Card: not null } hit && (hit.Skill != null || _hoverTime > .22f))
        {
            _keywords.Clear();
            _popover = DrawCardPopover(hit);
        }
        else _popover = null;

        _keyword = _keywords.FindLast(k => k.Box.HasPoint(_cursor));
        if (_keyword == null) return;
        if (_popover == null) _hits.Add(new(_keyword.Box, null));
        DrawKeyword(_keyword);
    }

    private const float PopoverWidth = 414;

    private Rect2 PopoverBox(Hit hit, float height)
    {
        const float width = PopoverWidth, gap = 10;
        var anchor = hit.Extension ?? hit.Box;
        // Keep the panel stable across the portrait and both skills.
        if (hit.Skill != null) anchor = Lane(hit.Slot >= 0, (int)Entity(hit.Unit)["slot"]!);
        if (hit.Card == _detail)
        {
            // Leave the detail text visible. The gallery has room for both panels
            // inside the artwork, opposite the end where the cursor entered.
            if (_page == Page.Match)
                return new(anchor.Position.X - width - gap, anchor.GetCenter().Y - height / 2, width, height);
            float top = _popover?.Box.Position.Y ?? (_pointer.Y < anchor.GetCenter().Y
                ? anchor.End.Y - height - 14 : anchor.Position.Y + 14);
            return new(anchor.Position.X + 14, top, width, height);
        }
        if (_battlePanel is BattlePanel.Decks or BattlePanel.History)
        {
            // Keep the entire source list and the live action clock in sight.
            float left = _battlePanel == BattlePanel.History ? anchor.End.X + gap :
                anchor.GetCenter().X < 800 ? 800 : 800 - width;
            return new(left, Math.Clamp(anchor.GetCenter().Y - height / 2, 85, 886 - height), width, height);
        }
        float x = Math.Clamp(anchor.GetCenter().X - width / 2, 14, ScreenRect.End.X - 14 - width);
        float y = anchor.Position.Y >= height + gap + 14 ? anchor.Position.Y - height - gap : anchor.End.Y + gap;
        // Opponent help must not cover the player's skill buttons. Large draft
        // offers and tall status lists also need a panel beside the card.
        if (hit.Unit != 0 && (y + height > ScreenRect.End.Y - 14 || anchor.End.Y < AxisY && !DeploymentStage) ||
            _page == Page.Match && View["draft"]?["offers"] != null && hit.Card!.Hero)
        {
            x = anchor.GetCenter().X < 800 ? anchor.End.X + gap : anchor.Position.X - width - gap;
            y = anchor.GetCenter().Y - height / 2;
        }
        // Leave the player's skills and the recipients of a group spell in view.
        if (hit.Hand)
        {
            var bounds = new Rect2(x, y, width, height).Grow(gap);
            if (_hits.Any(h => h.Slot >= 0 && h.Skill != null && h.Box.Intersects(bounds)) ||
                ShowPrediction && _forecast!.GroupTargets.Any(id => ForecastSlot(id) is Rect2 slot && slot.Intersects(bounds)))
                y = Lane(false, 0).End.Y - height;
        }
        if (_page == Page.Match && DeploymentStage)
        {
            // Leave a clear path from the hand to the floating heroes.
            if (hit.Hand) y = Lane(true, 0).End.Y - height - gap;
            var offers = FloatingHeroHits.ToArray();
            if (offers.Length > 0)
            {
                var row = offers[0].Box.Merge(offers[^1].Box);
                bool overHero = row.HasPoint(anchor.GetCenter());
                bool coversHeroes = row.Grow(gap).Intersects(new(x, y, width, height));
                float beside = anchor.GetCenter().X < 800 ? row.Position.X - width - gap : row.End.X + gap;
                if (row.Position.X >= 14 + width + gap && (coversHeroes || overHero && row.End.Y < AxisY) &&
                    !anchor.Intersects(new(beside, y, width, height)))
                {
                    x = beside;
                    if (overHero) y = row.GetCenter().Y - height / 2;
                }
                else if (coversHeroes)
                {
                    // Three returning heroes can span nearly the whole screen.
                    y = row.End.Y < AxisY ? row.End.Y + gap : row.Position.Y - height - gap;
                    x = anchor.GetCenter().X < 800 ? anchor.End.X + gap : anchor.Position.X - width - gap;
                }
            }
        }
        return new(x, Math.Clamp(y, 14, ScreenRect.End.Y - 14 - height), width, height);
    }

    private CardPopover DrawCardPopover(Hit hit)
    {
        var card = hit.Card!;
        var unit = hit.DetailUnit == 0 ? null : Entity(hit.DetailUnit);
        const float iconSide = 46, skillWidth = PopoverWidth - 40 - iconSide - 12;
        var lines = new List<(string Text, Color Tint, int Size, StatusMark? Mark, HeroSkill? Skill, int Rows)>();
        void Line(string text, Color tint, int size = 18, StatusMark? mark = null, HeroSkill? skill = null)
        {
            int rows = skill == null ? 1 : WrapSkillText(skill, skillWidth) ? 3 : 2;
            if (text.Length > 0) lines.Add((text, tint, size, mark, skill, rows));
        }

        if (hit.Preview is { } preview)
        {
            Line(StartingStats(preview), Steel, 16);
            if (preview.IsStunned) Line("无法施放主动技能或解锁同色手牌。", Coral, 16);
        }
        else if (!card.Spell)
        {
            int attack = (int?)unit?["tags"]?["atk"] ?? card.Attack;
            int health = UnitHealth(card, unit);
            int armor = (int?)unit?["tags"]?["armor"] ?? card.Armor;
            string shield = unit == null ? $"{armor}" : $"{unit["armorLeft"]} / {armor}";
            Line($"攻击 {attack}      生命 {health}" + (armor > 0 ? $"      护甲 {shield}" : ""), Steel, 16);
        }
        if (card.Hero && !card.IsCopy && (_page != Page.Match || Legal["useSkill"] != null))
        {
            var profile = _library.Heroes[card.Id];
            foreach (var skill in profile.Skills)
                Line(SkillHeading(skill, unit), skill.IsActive ? Cyan : Gold, 16, skill: skill);
            if (profile.SkillCount == 0) Line(card.Text, Bright);
            if ((int?)unit?["skillCooldown"] is > 0 and int remaining)
                Line(CooldownStatus(remaining), Gold, 16);
            else if (!Watching && hit.Skill is { IsActive: true }) Line(SkillReason(SkillOption(hit.Unit)), Coral, 16);
        }
        else
        {
            Line(card.Text, Bright, 19);
            string note = CardNote(card);
            if (note.Length > 23 && note.IndexOfAny(['。', '，']) is > 0 and int split)
            {
                Line(note[..(split + 1)], Muted, 16);
                Line(note[(split + 1)..], Muted, 16);
            }
            else Line(note, Muted, 16);
            if (card.Support is { } support) Line(support.Rule, support.Tint, 16);
            if (hit is { Hand: true, ColorLocked: true } && DebutHint(card) is { } debut)
                Line(debut, Gold, 16);
            if (hit is { Hand: true, Source: 0, ColorLocked: false } && Active && CanPass)
                Line(CardBlockReason(hit.HandId), Coral, 16);
        }
        if (unit?["slot"] != null || hit.Hand && unit != null && !card.Spell)
            foreach (var mark in UnitMarks(card, unit))
            {
                Line(mark.Hint, mark.Tint, 16, mark);
                if (mark.Symbol == Glyph.Stun && card.Hero)
                    Line("无法施放主动技能或解锁同色手牌。", mark.Tint, 16);
            }

        var box = PopoverBox(hit, 68 + 29 * lines.Sum(line => line.Rows));
        if (_page == Page.Match && ShowBattleClock && box.Intersects(BattleClockBox))
        {
            var above = new Rect2(box.Position.X, BattleClockBox.Position.Y - box.Size.Y - 10, box.Size.X, box.Size.Y);
            box = above.Position.Y >= 14 && !above.Intersects(hit.Box) ? above :
                new Rect2(Math.Max(BattleClockBox.End.X, hit.Box.End.X) + 10, box.Position.Y, box.Size.X, box.Size.Y);
        }
        float x = box.Position.X, y = box.Position.Y + 25, width = box.Size.X;
        DrawStyleBox(_cardShadow, box);
        Plate(box, new("102234"), new("568485"));
        var hue = Tone(card);
        DrawRect(new(x, box.Position.Y, 4, 49), hue);
        Hud(card.Name, x + 20, y, 21, Bright, 191, true, HorizontalAlignment.Left);
        string type = card.Type;
        if (card.Collectible) type += $"   {card.Cost} 魔力";
        RulesText(type, x + width - 20 - _sans.GetStringSize(type, fontSize: 16).X, y, 16, hue, 185, false);
        DrawLine(new(x + 20, y + 24), new(x + width - 20, y + 24), SlateEdge);
        y += 17;
        foreach (var line in lines)
        {
            y += 29;
            if (line.Mark is { } status && status.Symbol == _hoveredStatus ||
                line.Skill != null && line.Skill == hit.Skill)
            {
                float height = 29 * line.Rows - 1;
                DrawRect(new(x + 8, y - 14, width - 16, height), Alpha(line.Tint, .15f));
                DrawRect(new(x + 8, y - 14, 3, height), line.Tint);
            }
            if (line.Skill is { } skill)
            {
                float extra = 29 * (line.Rows - 1);
                var icon = Center(new(x + 20 + iconSide / 2, y + extra / 2), Vector2.One * iconSide);
                SkillEntry(skill, line.Text, icon, skillWidth, line.Size, line.Rows == 3);
                y += extra;
                continue;
            }
            if (line.Mark is { } mark) StatusIcon(mark, new(x + 30, y), 21);
            float inset = line.Mark != null ? 27 : 0;
            RulesText(line.Text, x + 20 + inset, y, line.Size, line.Tint, width - 40 - inset, false);
        }
        return new(_pointer, box);
    }

    private void DrawKeyword(Keyword keyword)
    {
        const float gap = 12;
        var lines = keyword.Rule.Split('\n');
        float height = 56 + 26 * lines.Length;
        float x, y, width = 350;
        if (_battlePanel == BattlePanel.History && _detail == null && _popover is { Box: var card })
        {
            // Stack the rule with the card so both leave the action list visible.
            x = card.Position.X;
            width = card.Size.X;
            y = card.End.Y + gap;
            if (y + height > 886) y = card.Position.Y - height - gap;
        }
        else
        {
            x = _popover is { Box: var panel }
                ? panel.GetCenter().X < 800 ? panel.End.X + gap : panel.Position.X - width - gap
                : _page == Page.Match ? 1084 : 869 - width;
            y = Math.Clamp(keyword.Box.GetCenter().Y - 25, 14, 886 - height);
        }
        var box = new Rect2(x, y, width, height);
        DrawStyleBox(_cardShadow, box);
        Plate(box, new("112232"), Gold);
        Hud(keyword.Word, x + 18, y + 25, 20, Gold, width - 36, true, HorizontalAlignment.Left);
        foreach (var line in lines)
        {
            y += 26;
            Hud(line, x + 18, y + 28, 17, Bright, width - 36, alignment: HorizontalAlignment.Left);
        }
    }
}
