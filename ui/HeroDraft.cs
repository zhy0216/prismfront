using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private void DrawHeroDraft()
    {
        var draft = View["draft"]!;
        var picks = draft["picks"]!;
        var offers = draft["offers"]!.AsArray();
        int round = (int)draft["round"]!, first = (int)View["initiative"]!, actor = (int)View["priority"]!;
        // Keep the same two sides throughout a shared-screen draft.
        bool shared = _mode == "hotseat" || Watching;
        int left = shared ? 0 : Seat;
        string NameOf(int side) => shared ? $"玩家 {side + 1}" : side == Seat ? "我方" : _mode == "pve" ? "AI" : "对手";
        Color SideColor(int side) => side == left ? Ally : Foe;

        Icon(Glyph.Duel, new(70, 59), 33, Cyan);
        Hud("英雄轮抽", 163, 58, 27, Bright, bold: true);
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
        ActionClock(1426, 59);
        Utility(MenuButton, Glyph.Menu, Back);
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
            var button = Center(new(x, 705), new(238, 62));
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
        Hud("点击英雄或专属卡查看详情", 800, 835, 17, Muted);
        if (Watching) Controls();
    }

    private void DraftOffer(float x, HeroProfile profile, bool taken, bool focused)
    {
        var hero = profile.Hero;
        var hue = Tone(hero);
        var box = Center(new(x, 390), new(238, 300));
        bool hover = !BattleModal && box.HasPoint(_pointer);
        Glow(box.GetCenter(), 433, 500, Alpha(hue, taken ? .08f : focused || hover ? .38f : .19f));
        Hud($"{FactionNames[Array.IndexOf(Factions, hero.Faction)]}   ·   {profile.Theme}", x, 206, 20, taken ? Slate : hue);
        DrawStyleBox(_cardShadow, box);
        UnitCard(hero, box, lit: focused || hover, faded: taken);
        _hits.Add(new(box, () => _detail = hero, hero));

        // Show the pool before committing. Only the button below submits a pick.
        var cards = profile.Cards;
        for (int i = 0; i < cards.Length; i++)
        {
            var card = cards[i];
            float cx = x + (i - (cards.Length - 1) * .5f) * 36;
            var tile = Center(new(cx, 599), new(34, 58));
            bool lit = !BattleModal && tile.HasPoint(_pointer);
            Plate(tile, lit ? Alpha(hue, .23f) : Ink, lit ? Bright : SlateEdge);
            DrawCardArt(card.Thumbnail, Center(new(cx, 587), new(32, 32)), taken && !lit ? Slate : Colors.White);
            Figure(card.Cost, cx, 615, 16, lit ? Bright : taken ? Slate : hue);
            _hits.Add(new(tile, () => _detail = card, card));
        }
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
            Hud(i < 2 ? "首发" : "次轮登场", x + 45, y + 18, 16, Muted);
        }
    }
}
