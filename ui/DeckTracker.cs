using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    // Legacy recordings and older hosts only supply zone totals.
    private bool HasDeckLists => View["deckLists"] is JsonArray { Count: 2 };
    private bool HasPuzzleDeck => StoryBattle && PuzzleMode && Level.Puzzle.Deck is { Length: > 0 };
    private void OpenDeckTracker() => OpenBattlePanel(BattlePanel.Decks);

    private void DeckButton(bool mine, int side)
    {
        var box = mine ? new Rect2(145, 812, 170, 40) : new Rect2(1143, 36, 105, 46);
        bool hover = !BattleModal && !_drag && box.HasPoint(_pointer);
        Plate(box, hover ? new("103f42") : new("142838b8"), hover ? Ally : new("61819691"));
        float x = box.Position.X, y = box.GetCenter().Y;
        Icon(Glyph.Deck, new(x + 19, y), 21, hover ? Cyan : Muted);
        Hud("牌库", x + 52, y, 16, hover ? Cyan : Bright);
        Figure(DisplayedCount(side, "deck"), x + 85, y - 1, 19, Bright);
        if (mine)
        {
            DrawLine(new(x + 104, y - 10), new(x + 104, y + 10), SlateEdge);
            Hud(HasPuzzleDeck ? "牌序" : "记牌器", x + 137, y, 16, Cyan);
        }
        if (hover) Hud(HasPuzzleDeck ? "抽牌顺序  D" : "双方牌组  D", mine ? 230 : 1310, mine ? 872 : 99, 15, Cyan);
        _hits.Add(new(box, OpenDeckTracker));
    }

    private void DeckTracker()
    {
        if (HasPuzzleDeck) { DrawPuzzleDeck(); return; }
        BattleDialog(new(248, 14, 1104, 872), "记牌器", Back);
        Hud($"第 {DisplayedRound["round"]} 回合   ·   {PhaseLabel()}", 280, 58, 17, Muted, 231, alignment: HorizontalAlignment.Left);
        ActionClock(550, 58);
        Hud("D / Esc   关闭", 1220, 58, 16, Muted);
        DrawLine(new(800, 89), new(800, 833), SlateEdge);
        TrackerSide(Seat, 278);
        TrackerSide(1 - Seat, 818);
        Hud("悬停英雄高亮专属卡   ·   点击卡牌查看详情", 530, 858, 16, Muted);
        Hud("对手余牌包含手牌和牌库，回手后重新计入", 1070, 858, 16, Muted);
    }

    private void DrawPuzzleDeck()
    {
        var deck = Level.Puzzle.Deck!;
        int drawn = deck.Length - DisplayedCount(Seat, "deck");
        var panel = Center(new(800, 450), new(850, 190 + deck.Length * 110));
        BattleDialog(panel, "抽牌顺序", Back);
        Hud("从上到下依次抽取，重试后顺序不变。点击卡牌查看详情。", 800, panel.Position.Y + 106, 20, Muted);
        for (int i = 0; i < deck.Length; ++i)
        {
            var card = _library.Get(deck[i]);
            float y = panel.Position.Y + 193 + i * 110;
            var row = Center(new(800, y), new(782, 98));
            Color tint = i == drawn ? Cyan : i < drawn ? Slate : Bright;
            Plate(row, Alpha(tint, row.HasPoint(_pointer) ? .16f : .05f), i == drawn ? Ally : SlateEdge);
            Hud(i < drawn ? "已抽" : i == drawn ? "下一张" : $"第 {i + 1} 张", 460, y, 20, tint);
            DrawCardArt(card.Thumbnail, Center(new(557, y), new(82, 82)));
            Hud($"{card.Name}    ·    {card.Cost} 魔力", 623, y - 19, 22, tint, 540, true, HorizontalAlignment.Left);
            Hud(card.Text, 623, y + 19, 20, Bright, 540, alignment: HorizontalAlignment.Left);
            _hits.Add(new(row, () => _detail = card, card));
        }
        Hud("D / Esc   关闭", 800, panel.End.Y - 26, 17, Muted);
    }

    private void TrackerSide(int side, float x)
    {
        const float width = 504;
        bool mine = side == Seat;
        var accent = mine ? Ally : Foe;
        var deck = View["deckLists"]![side]!;
        var tower = TowerInfo((string)View["players"]![side]!["towerSkill"]!);
        var title = _mode == "hotseat" || Watching ? $"玩家 {side + 1}" : mine ? "我方牌组" : "对手牌组";
        GradientBar(new(x, 85, width, 40), Alpha(accent, .17f), Alpha(accent, .02f));
        DrawRect(new(x, 85, 4, 40), accent);
        Hud(title, x + 17, 104, 21, accent, 131, true, HorizontalAlignment.Left);
        Icon(tower.Icon, new(x + 154, 105), 20, Muted);
        Hud(tower.Name, x + 192, 104, 17, Bright);
        Icon(Glyph.Hand, new(x + 298, 105), 19, Muted);
        Hud($"手牌  {DisplayedCount(side, "hand")}", x + 349, 104, 17, Bright);
        Icon(Glyph.Deck, new(x + 412, 105), 19, Muted);
        Hud($"牌库  {DisplayedCount(side, "deck")}", x + 462, 104, 17, Bright);

        string? focus = TrackerHeroes(x, deck["heroes"]!.AsArray());
        float totalX = x + (mine ? 290 : 302), playedX = x + (mine ? 350 : 388);
        Hud("费用", x + 26, 184, 15, Slate);
        Hud("卡牌", x + 126, 184, 15, Slate);
        Hud("类型", x + 230, 184, 15, Slate);
        Hud("初始", totalX, 184, 15, Slate);
        Hud("已出", playedX, 184, 15, Slate);
        if (mine) Hud("手牌", x + 410, 184, 15, Gold);
        Hud(mine ? "牌库" : "余牌", x + 472, 184, 15, accent);

        var cards = deck["cards"]!.AsObject();
        float rowHeight = Math.Min(30, 630f / cards.Count);
        int row = 0;
        foreach (var (id, entry) in cards)
        {
            var card = _library.Get(id);
            int total = (int)entry!["total"]!, remaining = (int)entry["remaining"]!;
            int held = mine ? Math.Max(0, (int)entry["inHand"]! - PendingDraws(side, id)) : 0;
            int left = remaining - held;
            var box = new Rect2(x, 201 + row * rowHeight, width, rowHeight);
            float y = box.GetCenter().Y;
            bool hover = _detail == null && box.HasPoint(_pointer);
            bool related = focus == card.HeroId;
            bool dim = left == 0 && !hover && !related;
            Color ink = dim ? Slate : Bright;
            Color hue = dim ? Tone(card).Darkened(.4f) : Tone(card);
            if (hover) Plate(box, Alpha(accent, .14f), Alpha(accent, .65f));
            else if (related)
            {
                GradientBar(box, Alpha(hue, .22f), Alpha(hue, .06f));
                DrawRect(new(x, box.Position.Y + 1, 4, rowHeight - 2), hue);
            }
            else if (row % 2 == 0) DrawRect(box, Alpha(Ink, .43f));
            Diamond(new(x + 26, y), 12, hue.Darkened(.72f), hue, 1.07f);
            Figure(card.Cost, x + 26, y - 1, 16, ink);
            var art = card.Thumbnail;
            var crop = Center(art.Region.GetCenter(), art.Region.Size * new Vector2(1, .5f));
            DrawTextureRectRegion(art.Texture, new(x + 52, y - 13, 52, 26), crop, dim ? Alpha(Muted, .55f) : Colors.White);
            Hud(card.Name, x + 114, y - 1, 17, ink, 95, alignment: HorizontalAlignment.Left);
            Hud(card.Type, x + 230, y - 1, 15, hue);
            Figure(total, totalX, y - 1, 16, Muted);
            if (remaining < total) Figure(total - remaining, playedX, y - 1, 16, Bright);
            if (held > 0)
            {
                Plate(Center(new(x + 410, y), new(31, 23)), Alpha(Gold, .13f), Alpha(Gold, .38f));
                Figure(held, x + 410, y - 1, 16, Gold);
            }
            Figure(left, x + 472, y - 1, 18, left > 0 ? accent : Slate);
            _hits.Add(new(box, () => _detail = card, card));
            row++;
        }
    }

    private string? TrackerHeroes(float x, JsonArray heroes)
    {
        string? focus = null;
        for (int i = 0; i < heroes.Count; i++)
        {
            var hero = _library.Get((string)heroes[i]!);
            var box = new Rect2(x + 168 * i, 129, 164, 38);
            if (box.HasPoint(_pointer) && _detail == null)
            {
                Plate(box, Alpha(Tone(hero), .12f), Tone(hero));
                focus = hero.Id;
            }
            DrawCardArt(hero.Thumbnail, new(box.Position.X + 5, 132, 32, 32));
            Hud(hero.Name, box.Position.X + 46, 147, 17, Tone(hero), 114, alignment: HorizontalAlignment.Left);
            _hits.Add(new(box, () => _detail = hero, hero));
        }
        return focus;
    }
}
