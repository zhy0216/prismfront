using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private sealed record HistoryItem(int Round, int? Seat, Card? Card, string Title, string Detail, Glyph? Icon = null);
    private readonly List<HistoryItem> _history = [];
    private int _historyTop;
    private const int HistoryRows = 8;
    private int LastHistoryPage => Math.Max(0, _history.Count - HistoryRows);

    private string BaseName(int side) => _mode == "hotseat" || Watching ? $"玩家 {side + 1} 基地" :
        side == Seat ? "我方基地" : "敌方基地";

    // Count each empty lane separately, without folding in a follow-up spell trigger.
    private string ShattertideSummary(int source, int seat, IEnumerable<JsonObject> events)
    {
        int nexus = (int)View["players"]![1 - seat]!["baseId"]!;
        int hits = 0, damage = 0;
        HashSet<int> guards = [];
        foreach (var e in events)
        {
            if ((int?)e["source"] != source || (int?)e["target"] is not int target ||
                (string?)e["name"] is not ("damaged" or "armor_absorbed" or "shield_broken")) continue;
            if (target != nexus) guards.Add(target);
            else
            {
                hits++;
                damage += (int)e["amount"]!;
            }
        }
        string units = $"命中 {guards.Count} 名敌军";
        if (hits == 0) return units;
        return (guards.Count == 0 ? "" : units + " · ") + $"基地受击 {hits} 次，共 {damage} 伤";
    }

    private string HistoryTarget(int id)
    {
        var entity = Before(id) ?? Entity(id);
        if ((string?)entity["cardId"] == "__base") return BaseName((int)entity["owner"]!);
        // A bounced opponent is public in the old lane but hidden in the new hand.
        string name = _library.ForUnit(entity).Name;
        return entity["slot"] is { } slot ? $"{name} · 第 {(int)slot + 1} 格" : name;
    }

    // The play and the confirmed choice arrive in separate snapshots. Use
    // the pre-effect positions even if the target moved or returned to hand.
    private void RecordSpellTarget(JsonObject choice, JsonArray batch)
    {
        int source = (int)choice["source"]!;
        if (_history.LastOrDefault() is not { Card.Spell: true } play || play.Card != Face(source)) return;
        string detail;
        if (choice["slot"] is { } slot) detail = $"第 {(int)slot + 1} 格";
        else
        {
            int target = (int)choice["target"]!;
            detail = HistoryTarget(target);
            if (play.Seat is int caster && batch.Any(e => (int?)e?["source"] == source && (string?)e?["reason"] == "sacrifice"))
            {
                int nexus = (int)View["players"]![1 - caster]!["baseId"]!;
                int damage = batch.OfType<JsonObject>().Where(e => (int?)e["source"] == source &&
                    (string?)e["name"] == "damaged" && (int?)e["target"] == nexus)
                    .Sum(e => (int)e["amount"]!);
                detail = $"牺牲{detail} · {BaseName(1 - caster)}受{damage}伤";
            }
            if (choice["second"] is { } second) detail += $"  →  {HistoryTarget((int)second)}";
            var removal = batch.OfType<JsonObject>().FirstOrDefault(e =>
                (int?)e["source"] == source && (int?)e["target"] == target &&
                (string?)e["name"] is "unit_bounced" or "unit_removed");
            if ((string?)removal?["name"] == "unit_removed") detail = "移除" + detail;
            else if (removal != null) detail += $" · {BounceLabel((string)removal["destination"]!)}";
        }
        _history[^1] = play with { Detail = detail };
    }

    // Only record public events, never draft picks, draws or an opponent's hand.
    // Store the actor's seat, since the point of view changes in hotseat matches.
    private void RecordActions(JsonArray batch, JsonObject? replacement)
    {
        if (_previous == null) _history.Clear();
        if (batch.OfType<JsonObject>().FirstOrDefault(e => (string?)e["name"] == "spell_targeted") is { } choice)
            RecordSpellTarget(choice, batch);
        bool follow = _historyTop >= LastHistoryPage;
        int round = (int?)_previous?.View["round"] ?? (int)View["round"]!;
        string? tower = null;
        string towerTitle = "";
        foreach (var e in batch.OfType<JsonObject>())
        {
            string? kind = (string?)e["name"];
            int owner = (int?)e["player"] == (int)View["players"]![0]!["baseId"]! ? 0 : 1;
            void Add(Card? card, string title, string detail) => _history.Add(new(round, owner, card, title, detail));
            switch (kind)
            {
                case "round_began": round = (int)e["round"]!; break;
                case "action_taken" when e["skill"] != null:
                    tower = (string)e["skill"]!;
                    var info = TowerInfo(tower);
                    towerTitle = $"{info.Name} · {e["cost"]} 魔力";
                    if (tower is "initiative" or "draw")
                        _history.Add(new(round, owner, null, towerTitle, info.Description, info.Icon));
                    else if (tower is "purify" or "bounce")
                    {
                        var towerEffect = batch.OfType<JsonObject>().First(v => (string?)v["name"] is "purified" or "unit_bounced");
                        string detail = HistoryTarget((int)towerEffect["target"]!);
                        if (tower == "bounce") detail += $" · {BounceLabel((string)towerEffect["destination"]!)}";
                        _history.Add(new(round, owner, null, towerTitle, detail, info.Icon));
                    }
                    break;
                case "action_taken" when (string?)e["kind"] == "shift":
                    tower = "shift";
                    towerTitle = "调遣";
                    break;
                case "hero_deployed":
                case "unit_summoned":
                    int id = (int)e["target"]!;
                    var entry = Face(id);
                    string position = $"第 {(int)e["slot"]! + 1} 格";
                    if ((int?)replacement?["source"] == id)
                        position += $" · {DestroyLabel(replacement)}{Face((int)replacement["target"]!).Name}";
                    // Replacement precedes deployment, while an entry effect follows the summon.
                    foreach (var bounce in batch.OfType<JsonObject>().Where(v =>
                        (string?)v["name"] == "unit_bounced" && (int?)v["source"] == id))
                    {
                        string zone = (string)bounce["destination"]!;
                        var outgoing = zone == "fountain" ? Face((int)bounce["target"]!) : _library.Get((string)bounce["cardId"]!);
                        position += $" · {outgoing.Name}{BounceLabel(zone)}";
                    }
                    if (tower == "recall" && kind == "hero_deployed")
                        _history.Add(new(round, owner, entry, towerTitle, $"{entry.Name} · {position}", Glyph.Recall));
                    else Add(entry, (kind == "hero_deployed" ? "部署" : "召唤") + entry.Name, position);
                    break;
                case "unit_moved" when tower == "shift":
                    int mover = (int)e["target"]!;
                    owner = (int)Entity(mover)["owner"]!;
                    int dest = (int)e["toSlot"]!;
                    string to = _previous?.View["slots"]![owner]![dest] is { } other
                        ? $"与{HistoryTarget((int)other)}换位" : $"移到第 {dest + 1} 格";
                    _history.Add(new(round, owner, Face(mover), towerTitle, $"{HistoryTarget(mover)} · {to}", Glyph.TowerShift));
                    tower = null;
                    break;
                case "card_played":
                    var card = _library.Get((string)e["cardId"]!);
                    if (card.Spell) Add(card, "施放" + card.Name, card.Id == "PF1_B33"
                        ? ShattertideSummary((int)e["target"]!, owner, batch.OfType<JsonObject>()) : card.Text);
                    break;
                case "crystal_gained" when e["source"] != null:
                    var source = Face((int)e["source"]!);
                    if (source.Hero && _library.Heroes[source.Id].Passive is { } passive &&
                        batch.Any(v => (string?)v?["name"] == "skill_triggered" && (int?)v["source"] == (int?)e["source"]))
                    {
                        Add(source, $"{source.Name} · {passive.Name}", $"回复{e["amount"]}魔力");
                        break;
                    }
                    int refill = _history.FindLastIndex(item => item.Card == source);
                    if (refill >= 0)
                        _history[refill] = _history[refill] with { Title = $"{_history[refill].Title} · 回{e["amount"]}魔力" };
                    break;
                case "support_activated":
                    // A token summoned by the card may already follow it in the log.
                    var aided = Face((int)e["source"]!);
                    int row = _history.FindLastIndex(item => item.Card == aided);
                    if (row >= 0 && aided.Support is { } support)
                        _history[row] = _history[row] with { Title = $"{_history[row].Title} · {support.Label}" };
                    break;
                case "skill_triggered" when (string?)e["cardId"] is "PF1_HERO_DRUMMER" or "PF1_HERO_FERRY":
                    var triggered = _library.Heroes[(string)e["cardId"]!];
                    owner = (int)(Before((int)e["source"]!) ?? Entity((int)e["source"]!))["owner"]!;
                    string triggerDetail = triggered.Hero.Id == "PF1_HERO_FERRY" &&
                        batch.OfType<JsonObject>().FirstOrDefault(v => (string?)v["name"] == "unit_bounced" &&
                            (int?)v["source"] == (int?)e["source"]) is { } back
                        ? $"{_library.Get((string)back["cardId"]!).Name}回手 · 第 {(int)back["slot"]! + 1} 格"
                        : "自身和近邻友方英雄本次出击各 +1 攻";
                    Add(triggered.Hero, $"{triggered.Hero.Name} · {triggered.Passive!.Name}", triggerDetail);
                    break;
                case "star_fell":
                    owner = (int)e["owner"]!;
                    Add(_library.Get("PF1_HERO_ORACLE"), $"悬星落下 · 第 {(int)e["slot"]! + 1} 格",
                        e["target"] is { } unit ? HistoryTarget((int)unit) : "空格 · 抽1张");
                    break;
                case "skill_used":
                    var profile = _library.Heroes[(string)e["cardId"]!];
                    string effect = e["chosen"] is JsonValue chosen && chosen.TryGetValue<int>(out int target)
                        ? HistoryTarget(target) : profile.Active?.Text ?? "";
                    if (batch.OfType<JsonObject>().FirstOrDefault(v => (string?)v["name"] == "star_marked") is { } mark)
                        effect = $"标记第 {(int)mark["slot"]! + 1} 格 · 战前落星";
                    if (e["chosen"] is JsonObject pick)
                    {
                        if (pick["slot"] is { } lane) effect = profile.Hero.CopiesSelf
                            ? $"在第 {(int)lane + 1} 格生成分身" : $"移至第 {(int)lane + 1} 格";
                        else if (pick["target"] is { } first)
                        {
                            string next = pick["second"] is { } otherTarget ? HistoryTarget((int)otherTarget) :
                                (int)pick["direction"]! < 0 ? "向左传导" : "向右传导";
                            effect = $"{HistoryTarget((int)first)}  →  {next}";
                        }
                    }
                    Add(profile.Hero, $"{profile.Hero.Name} · {profile.Active?.Name ?? "主动技能"}", effect);
                    break;
                case "destroyed" when e != replacement && (string?)e["reason"] == "devour":
                    var eater = Face((int)e["source"]!);
                    int devourer = _history.FindLastIndex(item => item.Card == eater);
                    if (devourer >= 0)
                        _history[devourer] = _history[devourer] with
                            { Detail = $"{_history[devourer].Detail} · 吞噬{HistoryTarget((int)e["target"]!)}" };
                    break;
                case "unit_recruited":
                    var recruit = Face((int)e["target"]!);
                    Add(recruit, $"收编{recruit.Name}", $"牺牲{HistoryTarget((int)e["sacrifice"]!)}");
                    break;
                case "player_passed":
                    bool combat = batch.Any(v => (string?)v?["name"] == "combat_began");
                    Add(null, "让过", combat ? "进入战斗" : "等待对手行动");
                    break;
                case "combat_began":
                    int Loss(int side) => batch.OfType<JsonObject>().TakeWhile(v => (string?)v["name"] != "round_began")
                        .Where(v => (string?)v["name"] == "damaged" && (int?)v["target"] == (int)View["players"]![side]!["baseId"]!)
                        .Sum(v => (int)v["amount"]!);
                    _history.Add(new(round, null, null, "战斗结算", $"{BaseName(0)} −{Loss(0)}    {BaseName(1)} −{Loss(1)}"));
                    break;
            }
        }
        if (follow) _historyTop = LastHistoryPage;
    }

    private void OpenHistory()
    {
        OpenBattlePanel(BattlePanel.History);
        _historyTop = LastHistoryPage;
    }

    private void ScrollHistory(int amount) => _historyTop = Math.Clamp(_historyTop + amount, 0, LastHistoryPage);

    private void HistoryDialog()
    {
        const float rowHeight = 64;
        int rows = Math.Clamp(_history.Count, 1, HistoryRows);
        bool pages = _history.Count > rows;
        var box = Center(new(800, 450), new(496, 108 + rowHeight * rows + (pages ? 51 : 0)));
        int round = _history.Count == 0 ? (int)View["round"]! : _history[_historyTop].Round;
        int end = _history.Count == 0 ? round : _history[_historyTop + rows - 1].Round;
        string rounds = round == end ? round.ToString() : $"{round} – {end}";
        BattleDialog(box, $"行动记录  ·  第 {rounds} 回合", Back);
        if (_history.Count == 0) Hud("暂无行动记录", 800, box.Position.Y + 105, 17, Muted);
        for (int i = 0; i < rows && i < _history.Count; i++)
        {
            var item = _history[_historyTop + i];
            float y = box.Position.Y + 109 + i * rowHeight;
            bool mine = item.Seat == Seat;
            var accent = item.Seat == null ? Bright : mine ? Ally : Foe;
            if (item.Card != null)
            {
                var row = Center(new(800, y), new(box.Size.X, rowHeight));
                _hits.Add(new(row, null, item.Card));
                if (_detail == null && row.HasPoint(_pointer))
                    Plate(row.GrowIndividual(-25, -3, -25, -3), Alpha(accent, .14f), Alpha(accent, .65f));
            }
            var image = Center(new(613, y), new(46, 46));
            if (item.Icon is { } icon) Icon(icon, image.GetCenter(), 30, Cyan);
            else if (item.Card is { } card) DrawCardArt(card.Thumbnail, image);
            else Icon(Glyph.Duel, image.GetCenter(), 28, Slate);
            Plate(image, default, new("b3d5fa47"));
            string label = item.Seat == null ? "双方" : mine ? "我方" : "敌方";
            Hud(label, 665, y - 12, 16, accent);
            Hud(item.Title, 693, y - 12, 17, Bright, 260, alignment: HorizontalAlignment.Left);
            Hud(item.Detail, 649, y + 13, 15, Muted, 365, alignment: HorizontalAlignment.Left);
            if (round != end) Hud($"第 {item.Round} 回合", 977, y - 12, 14, Slate);
        }
        if (pages)
        {
            float y = box.End.Y - 60;
            CommandButton(new(589, y, 121, 37), "上一页", () => ScrollHistory(-rows), enabled: _historyTop > 0, size: 16);
            Hud($"{_historyTop + 1} – {_historyTop + rows} / {_history.Count}", 800, y + 18, 16, Muted);
            CommandButton(new(890, y, 121, 37), "下一页", () => ScrollHistory(rows), enabled: _historyTop < LastHistoryPage, size: 16);
        }
    }
}
