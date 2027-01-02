using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Checks the PF1 subset supported by EffectExecutor, including the scope of selector bindings.</summary>
internal sealed partial class CardValidator(JsonObject cards, JsonObject enchantments)
{
    [Flags]
    private enum Scope
    {
        None = 0, Target = 1, Chosen = 2, Hit = 4, Play = 8, Skill = 16, EventTarget = 32,
        Passive = 64, Counted = 128, Vacated = 256, Death = 512, SpellResolved = 1024, Sacrificed = 2048
    }
    private readonly SortedSet<string> _ops = new(StringComparer.Ordinal);

    private static bool KnownFlag(string name) => name is "stunned" or "divine_shield" or "silenced" or
        "taunt" or "feeble" or "quickstrike" or "hero_crit" or "fleeting";

    private static void Require(bool ok, JsonNode node, string message)
    {
        if (!ok) throw new InvalidDataException($"{node.GetPath()} · {message}");
    }

    private static JsonObject Object(JsonNode node, string field) => node[field] as JsonObject
        ?? throw new InvalidDataException($"{node.GetPath()}.{field} 应为对象");

    private static JsonArray Items(JsonNode node, string field) => node[field] is JsonArray { Count: > 0 } array
        && array.All(x => x != null) ? array : throw new InvalidDataException($"{node.GetPath()}.{field} 应为非空数组");

    private static string Text(JsonNode node, string key) =>
        node[key] is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s)
            ? s : throw new InvalidDataException($"{node.GetPath()}.{key} 应为非空文本");

    private static int Int(JsonNode node, string key) =>
        node[key] is JsonValue v && v.TryGetValue<int>(out int n) && n != int.MinValue
            ? n : throw new InvalidDataException($"{node.GetPath()}.{key} 应为整数");

    private static void Only(JsonObject node, params string[] keys)
    {
        foreach (var pair in node)
        {
            Require(keys.Contains(pair.Key), node, $"不支持字段 {pair.Key}");
            Require(pair.Value != null, node, $"{pair.Key} 不能为 null");
        }
    }

    private string Op(JsonNode node)
    {
        var op = Text(node, "op");
        _ops.Add(op);
        return op;
    }

    internal static void Validate(JsonObject bundle, JsonObject presets, JsonObject descriptions)
    {
        var cards = Object(bundle, "cards");
        var enchantments = Object(bundle, "enchantments");
        var validator = new CardValidator(cards, enchantments);
        Require(Text(bundle, "irVersion") is "2.3.0" or "2.4.0", bundle, "仅支持 PF1 的 IR 2.3.0 或 2.4.0");
        foreach (var (id, _) in enchantments)
        {
            var enchantment = Object(enchantments, id);
            Only(enchantment, "id", "duration", "attachesTo", "mods", "flags", "inheritOnTransform", "retaliation");
            Require(Text(enchantment, "id") == id && !cards.ContainsKey(id), enchantment, "魔咒 ID 不匹配或与卡牌重名");
            Require(Text(enchantment, "attachesTo") is "minion" or "hero", enchantment, "魔咒对象无效");
            Require(Text(enchantment, "duration") is "permanent" or "end_of_round" or "end_of_combat",
                enchantment, "不支持该持续时间");
            if (enchantment.ContainsKey("inheritOnTransform"))
                Require(enchantment["inheritOnTransform"] is JsonValue inherit && inherit.TryGetValue<bool>(out _) &&
                    Text(enchantment, "duration") == "permanent" && Text(enchantment, "attachesTo") == "minion",
                    enchantment, "转化继承仅适用于永久小兵魔咒");
            if (enchantment.ContainsKey("retaliation"))
                Require(Int(enchantment, "retaliation") > 0 && enchantment["mods"]?["direction"] == null,
                    enchantment, "反伤值须为正，且不能附在斜攻指令上");
            Grants(enchantment);
        }
        foreach (var (id, _) in cards)
        {
            var card = Object(cards, id);
            Only(card, "id", "set", "data", "script");
            Require(Text(card, "id") == id && Text(card, "set") is "pf1" or "breakthrough" or "alliance" or "rising" or "greyroad",
                card, "卡牌 ID 或卡集错误");
            var data = Object(card, "data");
            Only(data, "name", "text", "kind", "colors", "rarity", "art", "collectible", "tags", "cost", "hero",
                "quick", "flags", "theme");
            Text(Object(data, "name"), "zh");
            Text(Object(data, "name"), "en");
            if (data.ContainsKey("text")) Text(Object(data, "text"), "zh");
            Require(Text(data, "rarity") is "common" or "rare" or "epic" or "legendary", data, "未知稀有度");
            Text(data, "art");
            Text(descriptions, id);
            var kind = Text(data, "kind");
            Require(kind is "hero" or "minion" or "spell", data, "不支持该卡牌类型");
            var colors = Items(data, "colors");
            Require(colors.Count == 1 && (string?)colors[0] is "red" or "green" or "blue", data, "PF1 要求单色");
            Require(data["collectible"] is JsonValue value && value.TryGetValue<bool>(out _), data, "collectible 应为布尔值");
            bool collectible = (bool)data["collectible"]!;
            if (kind == "hero")
            {
                Require(!collectible && data["cost"] == null && data["hero"] == null, data, "英雄属性错误");
                Text(data, "theme");
            }
            else if (!collectible)
                Require(kind == "minion" && data["cost"] == null && data["hero"] == null &&
                    Object(card, "script").Count == 0, data, "衍生小兵不能有费用、所属英雄或脚本");
            else
            {
                var owner = cards[Text(data, "hero")]?["data"];
                Require((string?)owner?["kind"] == "hero" && JsonNode.DeepEquals(owner["colors"], colors)
                    && Int(data, "cost") >= 0, data, "所属英雄与颜色不匹配或费用为负");
            }
            if (kind != "hero")
                Require(data["theme"] == null, data, "只有英雄可声明主题");
            if (data.ContainsKey("quick"))
                Require(collectible && Int(data, "cost") > 0 && data["quick"] is JsonValue quick &&
                    quick.TryGetValue<bool>(out _), data, "快速施法须为有费用卡牌的布尔字段");
            if (data.ContainsKey("flags"))
                Require(kind == "minion" && Items(data, "flags").All(f => (string?)f is "taunt" or "feeble" ||
                    !collectible && (string?)f == "fleeting"),
                    data, "小兵初始状态错误");
            if (kind == "spell") Require(!data.ContainsKey("tags"), data, "法术不使用单位属性");
            else
            {
                var tags = Object(data, "tags");
                Only(tags, "atk", "health", "direction", "armor");
                Require(Int(tags, "atk") >= 0 && Int(tags, "health") > 0, tags, "单位攻血无效");
                if (tags.ContainsKey("direction"))
                    Require(Int(tags, "direction") is -1 or 0 or 1, tags, "出手方向无效");
                if (tags.ContainsKey("armor")) Require(Int(tags, "armor") >= 0, tags, "护甲不能为负");
            }
            validator.Script(Object(card, "script"), kind, (string)colors[0]!);
        }
        Require(descriptions.Count == cards.Count, descriptions, "存在未知卡牌文案");
        Decks(cards, presets);
        validator.CheckTradeoffs();
        var expected = new JsonArray(validator._ops.Select(op => (JsonNode?)op).ToArray());
        Require(JsonNode.DeepEquals(expected, bundle["opsUsed"]), bundle, $"opsUsed 应为 {expected.ToJsonString()}");
        var fingerprint = CardTools.BundleId(bundle);
        Require((string?)bundle["bundleId"] == fingerprint, bundle, $"bundleId 应为 {fingerprint}");
    }

    private static void Decks(JsonObject cards, JsonObject presets)
    {
        var heroes = cards.Where(p => (string?)p.Value!["data"]!["kind"] == "hero").ToArray();
        Require(heroes.Length == GameMatch.HeroCount, cards, $"PF1 需要 {GameMatch.HeroCount} 位英雄");
        const int draftMinimum = 2 * GameMatch.HeroesPerDeck;
        foreach (var color in GameMatch.ColorPresets)
            Require(heroes.Count(h => (string?)h.Value!["data"]!["colors"]![0] == color) >= draftMinimum,
                cards, $"轮抽需要至少 {draftMinimum} 位 {color} 英雄");
        foreach (var (hero, card) in heroes)
        {
            int pool = cards.Count(p => (string?)p.Value?["data"]?["hero"] == hero);
            Require(pool is >= GameMatch.MinKindsPerHero and <= GameMatch.MaxKindsPerHero, card!,
                $"{hero} 需要 {GameMatch.MinKindsPerHero} 至 {GameMatch.MaxKindsPerHero} 种专属卡");
        }
        foreach (var name in GameMatch.PresetNames) Items(presets, name);
        foreach (var (name, _) in presets)
        {
            var deck = Items(presets, name);
            var lineup = ValidateDeck(ReadDeck(deck), id => (string?)cards[id]?["data"]?["hero"], $"{deck.GetPath()} · 预构筑");
            if (GameMatch.ColorPresets.Contains(name))
                Require(lineup.All(id => (string?)cards[id]!["data"]!["colors"]![0] == name), deck, $"纯色牌组需要三位 {name} 英雄");
        }
    }

    private static void Grants(JsonObject node)
    {
        Require(node["mods"] != null || node["flags"] != null, node, "缺少 mods 或 flags");
        if (node["mods"] != null)
        {
            var mods = Object(node, "mods");
            Only(mods, "atk", "health", "direction", "armor");
            foreach (var pair in mods) Int(mods, pair.Key);
            if (mods.ContainsKey("armor")) Require(Int(mods, "armor") > 0, mods, "护甲加成须为正");
            if (mods.ContainsKey("direction"))
                Require(Int(mods, "direction") is -1 or 1 && node.ContainsKey("duration") &&
                    mods.Count == 1 && node["flags"] == null, node, "斜攻须用独立魔咒，方向为 -1 或 1");
        }
        if (node["flags"] != null)
            foreach (var flag in Items(node, "flags"))
            {
                Require((string?)flag is "stunned" or "divine_shield" or "taunt" or "feeble" or "quickstrike" or "hero_crit",
                    node, "未知状态");
                if ((string?)flag == "taunt")
                    Require((string?)node["duration"] == "end_of_combat", node, "嘲讽只能持续到战斗结束");
            }
    }

    private void Script(JsonObject script, string kind, string color)
    {
        if (kind == "hero")
        {
            Only(script, "active", "passive");
            string? activeName = null;
            if (script.ContainsKey("active"))
            {
                var active = Object(script, "active");
                Only(active, "name", "text", "cost", "cooldown", "quick", "target", "play", "chooseOne");
                activeName = Text(active, "name");
                Text(active, "text");
                Require(Int(active, "cost") is >= 1 and <= 10, active, "技能费用须为 1 到 10");
                Require(Int(active, "cooldown") >= 1, active, "冷却须至少为 1 轮");
                if (active.ContainsKey("quick"))
                    Require(active["quick"] is JsonValue quick && quick.TryGetValue<bool>(out _), active, "快速施法须为布尔字段");
                Require(active.ContainsKey("play") || active.ContainsKey("chooseOne"), active, "主动技能缺少动作");
                Play(active, Scope.Skill);
            }
            if (script.ContainsKey("passive"))
            {
                var passive = Object(script, "passive");
                Only(passive, "name", "text", "triggers", "auras");
                Require(Text(passive, "name") != activeName, script, "两个技能不能同名");
                Text(passive, "text");
                Require(passive.ContainsKey("triggers") != passive.ContainsKey("auras") &&
                    Items(passive, passive.ContainsKey("triggers") ? "triggers" : "auras").Count == 1,
                    passive, "被动技能需要一个触发或灵气");
                InPlay(passive, hero: true);
            }
            return;
        }
        Only(script, "target", "play", "chooseOne", "triggers", "auras", "intercepts");
        Play(script, Scope.Play, color);
        if (kind == "minion") InPlay(script);
        else Only(script, "target", "play", "chooseOne");
    }

    // Group actions have a range, but no individually bound first target.
    private static bool IsGroupPlay(JsonNode script) => script["target"] != null &&
        JsonNode.DeepEquals(script["target"], Items(script, "play")[0]!["target"]);

    private void Play(JsonObject script, Scope scope, string? cardColor = null)
    {
        if (script["target"] != null)
        {
            Selector(Object(script, "target"), scope);
            Require(script.ContainsKey("play"), script, "指定 target 时需要 play");
            if (!IsGroupPlay(script)) scope |= Scope.Target;
        }
        if (script.ContainsKey("play")) Actions(Items(script, "play"), scope, cardColor);
        if (script.ContainsKey("chooseOne"))
        {
            Require(!script.ContainsKey("play"), script, "chooseOne 不可与 play 并用");
            var ids = new HashSet<string>();
            foreach (var branch in Items(script, "chooseOne"))
            {
                Require(ids.Add(Text(branch!, "id")), branch!, "选项 ID 重复");
                Text(Object(branch!, "text"), "zh");
                Actions(Items(branch!, "play"), scope);
            }
        }
    }

    private void InPlay(JsonObject script, bool hero = false)
    {
        foreach (var key in new[] { "triggers", "auras", "intercepts" })
        {
            if (!script.ContainsKey(key)) continue;
            foreach (var entry in Items(script, key))
            {
                var rule = entry!.AsObject();
                var reaction = Scope.None;
                if (key != "intercepts") Require(Text(rule, "zone") == "board", rule, "只支持在场效果");
                if (key == "auras")
                {
                    Only(rule, "zone", "affects", "mods", "flags");
                    Selector(Object(rule, "affects"), reaction);
                    Grants(rule);
                    continue;
                }
                if (key == "intercepts")
                {
                    Only(rule, "intercept", "filter", "cond", "effect", "then", "priority");
                    Require(Text(rule, "intercept") == "act.hit" && Text(Object(rule, "effect"), "kind") == "cancel",
                        rule, "只支持取消命中");
                    Require(Items(rule, "then").All(a => Text(a!, "op") == "act.set_flag"),
                        rule, "拦截命中后只可改变状态，避免递归命中");
                    reaction = Scope.Hit;
                }
                else
                {
                    Only(rule, "on", "zone", "filter", "cond", "do", "cooldown", "limit", "counter", "counterStart");
                    var when = Text(rule, "on");
                    Require(when is "combat_ended" or "struck" or "struck_or_damaged" or "combat_began" or "hero_deployed" or
                        "round_began" or "pre_round" or "round_ended" or "unit_moved" or "stunned" or
                        "spell_resolved" or "self_died" or "minion_replacing",
                        rule, "未知触发时点");
                    if (rule.ContainsKey("cooldown"))
                        Require(hero && when is "spell_resolved" or "unit_moved" or "self_died" &&
                            Int(rule, "cooldown") > 0, rule, "被动冷却须用于英雄施法、移动或阵亡触发且为正数");
                    if (rule.ContainsKey("limit"))
                        Require(hero && when is "spell_resolved" or "minion_replacing" && Int(rule, "limit") > 0 &&
                            !rule.ContainsKey("cooldown"), rule, "每轮上限须用于英雄施法或顶替触发，且不能与冷却并用");
                    if (rule.ContainsKey("counter"))
                        Require(hero && when == "spell_resolved" && Text(rule, "counter") == "match" &&
                            !rule.ContainsKey("limit"), rule, "整场计数须用于英雄施法触发，且不能与每轮上限并用");
                    if (rule.ContainsKey("counterStart"))
                        Require(rule.ContainsKey("counter") && Int(rule, "counterStart") >= 0,
                            rule, "计数初始值仅适用于整场计数，且必须是非负整数");
                    if (when == "self_died")
                    {
                        var actions = Items(rule, "do");
                        Require(hero && rule["filter"] == null && rule["cond"] == null && actions.Count == 1 &&
                            (string?)actions[0]!["op"] == "act.rapid_deploy", rule, "自身阵亡只能触发快速部署");
                        reaction = Scope.Death;
                    }
                    if (when is "struck" or "struck_or_damaged") reaction = Scope.Hit;
                    if (when == "struck_or_damaged")
                        Require(Items(rule, "do").All(a => a is JsonObject action && Text(action, "op") == "act.hit" &&
                            action["target"] is JsonObject target && Text(target, "op") == "sel.zone" &&
                            JsonNode.DeepEquals(target["zone"], "base")),
                            rule, "攻击或受伤触发只能伤害基地，避免递归触发");
                    if (when == "spell_resolved") reaction = Scope.EventTarget | Scope.SpellResolved;
                    if (when == "combat_began") reaction = Scope.EventTarget;
                    if (when == "minion_replacing")
                    {
                        var actions = Items(rule, "do");
                        Require(hero && actions.Count == 1 && (string?)actions[0]!["op"] == "act.bounce" &&
                            (string?)actions[0]!["target"]?["op"] == "sel.event" &&
                            (string?)actions[0]!["target"]?["field"] == "target" &&
                            (string?)rule["filter"]?["target"]?["op"] == "sel.zone" &&
                            (string?)rule["filter"]?["target"]?["side"] == "friendly" &&
                            (string?)rule["filter"]?["target"]?["zone"] == "board",
                            rule, "换防只能弹开即将被顶替的己方小兵");
                        reaction = Scope.EventTarget;
                    }
                    if (when is "unit_moved" or "stunned")
                    {
                        reaction = Scope.EventTarget;
                        var actions = Items(rule, "do");
                        if (hero && when == "unit_moved" && actions.Count == 1 &&
                            (string?)actions[0]!["op"] == "act.summon" && (string?)actions[0]!["placement"] == "vacated")
                        {
                            Require((string?)rule["filter"]?["target"]?["op"] == "sel.self", rule, "只能在自身移出的空位召唤");
                            reaction |= Scope.Vacated;
                        }
                        else Require(actions.All(a => Text(a!, "op") == "act.buff"), rule,
                            "位移和晕眩触发只能附魔或在原位召唤，避免递归触发");
                    }
                }
                if (rule["filter"] != null)
                {
                    Require((reaction & (Scope.Hit | Scope.EventTarget)) != 0, rule, "该时点没有事件目标");
                    var filter = Object(rule, "filter");
                    if (reaction.HasFlag(Scope.EventTarget)) Only(filter, "target");
                    else Only(filter, "source", "target");
                    foreach (var field in filter) Selector(Object(filter, field.Key), reaction);
                }
                if (rule["cond"] != null) Condition(Object(rule, "cond"), reaction);
                if (hero) reaction |= Scope.Passive;
                if (rule.ContainsKey("limit") || rule.ContainsKey("counter")) reaction |= Scope.Counted;
                Actions(Items(rule, key == "intercepts" ? "then" : "do"), reaction);
            }
        }
    }

    private void Selector(JsonObject node, Scope scope)
    {
        var op = Op(node);
        switch (op)
        {
            case "sel.self" or "sel.controller": return;
            case "sel.combat_target": Require(scope.HasFlag(Scope.Passive), node, "战斗目标仅用于被动技能"); return;
            case "sel.target": Require(scope.HasFlag(Scope.Target), node, "未声明首个目标"); return;
            case "sel.chosen": Require(scope.HasFlag(Scope.Chosen), node, "尚未选择第二个目标"); return;
            case "sel.event":
                var field = Text(node, "field");
                Require(scope.HasFlag(Scope.Hit) && field is "source" or "target" ||
                    scope.HasFlag(Scope.EventTarget) && field == "target", node, "事件引用无效");
                return;
            case "sel.filter":
                Only(node, "op", "of", "kind", "card", "maxCost", "damaged", "diagonal", "blocked", "copy", "hasFlag", "withoutFlag");
                Selector(Object(node, "of"), scope);
                Require(node.Count > 2, node, "缺少筛选条件");
                if (node.ContainsKey("kind")) Require(Text(node, "kind") is "minion" or "hero", node, "未知单位类型");
                if (node.ContainsKey("card"))
                    Require((string?)cards[Text(node, "card")]?["data"]?["kind"] is "minion" or "hero", node, "未知单位");
                if (node.ContainsKey("maxCost")) Require(Int(node, "maxCost") >= 0, node, "费用不能为负");
                foreach (var key in new[] { "damaged", "diagonal", "blocked", "copy" })
                    if (node.ContainsKey(key))
                        Require(node[key] is JsonValue v && v.TryGetValue<bool>(out _), node, $"{key} 须为布尔字段");
                foreach (var key in new[] { "hasFlag", "withoutFlag" })
                    if (node.ContainsKey(key))
                        Require(KnownFlag(Text(node, key)), node, "未知状态");
                return;
            case "sel.zone":
                Require(Text(node, "side") is "friendly" or "enemy" or "both", node, "非法阵营");
                var zones = node["zone"] is JsonArray ? Items(node, "zone").Select(z => z!.GetValue<string>())
                    : [Text(node, "zone")];
                Require(zones.All(z => z is "board" or "base"), node, "仅可选择战线与基地");
                return;
            case "sel.opposite":
                Only(node, "op", "of", "fallbackBase");
                if (node.ContainsKey("fallbackBase"))
                    Require(node["fallbackBase"] is JsonValue fallback && fallback.TryGetValue<bool>(out _),
                        node, "正面空位打基地须为布尔字段");
                Selector(Object(node, "of"), scope);
                return;
            case "sel.minus" or "sel.adjacent":
                Selector(Object(node, "of"), scope);
                if (op == "sel.minus") Selector(Object(node, "exclude"), scope);
                return;
            default: throw new InvalidDataException($"{node.GetPath()} 未知选择器 {op}");
        }
    }

    private void Condition(JsonObject node, Scope scope)
    {
        switch (Op(node))
        {
            case "cond.and" or "cond.or":
                foreach (var part in Items(node, "of")) Condition(part!.AsObject(), scope);
                return;
            case "cond.gt":
                foreach (var key in new[] { "l", "r" })
                    if (node[key] is JsonObject number)
                        Require(scope.HasFlag(Scope.Hit) && Op(number) == "num.field" && Text(number, "field") == "amount",
                            node, "只支持引用命中伤害值");
                    else Int(node, key);
                return;
            case "cond.has_flag":
                Require(KnownFlag(Text(node, "flag")), node, "未知状态");
                break;
            case "cond.exists": break;
            case "cond.is_kind":
                Require(Text(node, "kind") is "minion" or "hero", node, "未知单位类型");
                break;
            default: throw new InvalidDataException($"{node.GetPath()} 未知条件");
        }
        Selector(Object(node, "of"), scope);
    }

    private void Actions(JsonArray actions, Scope scope, string? cardColor = null)
    {
        bool CardPlay(string kind) => scope.HasFlag(Scope.Play) && actions.Parent?.Parent is JsonObject card &&
            (string?)card["data"]?["kind"] == kind;
        static bool FriendlyRow(JsonObject zone) =>
            (string?)zone["op"] == "sel.zone" && (string?)zone["side"] == "friendly" &&
            JsonNode.DeepEquals(zone["zone"], "board");
        static bool FriendlyBoard(JsonObject filter) => filter["of"] is JsonObject zone && FriendlyRow(zone);
        bool RemovableHero(JsonObject filter) => FriendlyBoard(filter) && (string?)filter["op"] == "sel.filter" &&
            (JsonNode.DeepEquals(filter["copy"], true) ||
                !filter.ContainsKey("copy") && (string?)filter["card"] is string hero &&
                hero == (string?)actions.Parent?.Parent?["data"]?["hero"]);
        bool hasSupport = false;
        foreach (var entry in actions)
        {
            var node = entry!.AsObject();
            var op = Op(node);
            switch (op)
            {
                case "act.summon":
                    Only(node, "op", "player", "card", "count", "placement");
                    var player = Object(node, "player");
                    Selector(player, scope);
                    Require(Text(player, "op") == "sel.controller", node, "只能在己方战线召唤");
                    Token(node);
                    Require(Int(node, "count") > 0, node, "召唤数量须为正");
                    if (node.ContainsKey("placement"))
                        Require(Text(node, "placement") switch
                        {
                            "nearest" => scope.HasFlag(Scope.Passive),
                            "vacated" => scope.HasFlag(Scope.Vacated) && Int(node, "count") == 1,
                            "chosen" => CardPlay("spell") && scope == Scope.Play && node == actions[0] && Int(node, "count") == 1,
                            "target_slot" => CardPlay("spell") && scope == (Scope.Play | Scope.Target) &&
                                actions.Count == 2 && node == actions[1] && Int(node, "count") == 1 &&
                                (string?)actions[0]!["op"] == "act.bounce" && (string?)actions[0]!["target"]?["op"] == "sel.target" &&
                                actions.Parent?["target"] is JsonObject original && FriendlyBoard(original) &&
                                (string?)original["op"] == "sel.filter" && (string?)original["kind"] == "minion",
                            _ => false
                        }, node, "不支持的召唤位置");
                    continue;
                case "act.drive":
                    Only(node, "op", "to", "max", "amount");
                    var end = Object(node, "to");
                    Only(end, "op");
                    Require(scope == Scope.Skill && actions.Count == 1 && actions.Parent?["name"] != null &&
                        Op(end) == "slot.chosen" && Int(node, "max") > 0 && Int(node, "amount") > 0,
                        node, "长驱须单独选择连续空格，距离和伤害须为正");
                    continue;
                case "act.mark_slot":
                    Only(node, "op", "target", "amount");
                    Require(scope == (Scope.Skill | Scope.Target) && actions.Count == 1 && Int(node, "amount") > 0 &&
                        Text(Object(node, "target"), "op") == "sel.target" &&
                        actions.Parent?["target"] is JsonObject row && (string?)row["op"] == "sel.zone" &&
                        (string?)row["side"] == "enemy" && (string?)row["zone"] == "board",
                        node, "悬星须指定一名在场敌军，伤害须为正");
                    break;
                case "act.copy_hero":
                    Only(node, "op", "to");
                    var destination = Object(node, "to");
                    Only(destination, "op");
                    Require(scope == Scope.Skill && actions.Count == 1 && actions.Parent?["name"] != null &&
                        Op(destination) == "slot.chosen", node, "复制英雄须为单独的无目标主动技能，选择己方空格");
                    continue;
                case "act.rapid_deploy":
                    Only(node, "op", "ench");
                    Require(scope.HasFlag(Scope.Death) && (string?)enchantments[Text(node, "ench")]?["attachesTo"] == "hero",
                        node, "快速部署须由阵亡触发并指定英雄魔咒");
                    continue;
                case "act.charge":
                    Only(node, "op", "max");
                    Require(scope.HasFlag(Scope.Passive | Scope.SpellResolved) && Int(node, "max") > 0,
                        node, "蓄能须由英雄施法被动触发且上限为正");
                    continue;
                case "act.chain_hit":
                    Only(node, "op", "target", "amount");
                    Require(scope.HasFlag(Scope.Skill | Scope.Target) && node == actions[0] &&
                        Text(Object(node, "target"), "op") == "sel.target" && Int(node, "amount") > 0, node,
                        "传导须是指定目标的主动技能的第一步，且伤害为正");
                    break;
                case "act.transform" or "act.recruit":
                    Require(scope.HasFlag(Scope.Skill | Scope.Target) && Text(Object(node, "target"), "op") == "sel.target",
                        node, "转化和收编须指定技能目标");
                    if (op == "act.transform")
                    {
                        Only(node, "op", "target", "card");
                        Token(node);
                    }
                    else
                    {
                        Only(node, "op", "target", "from");
                        Require(scope.HasFlag(Scope.Chosen) && Text(Object(node, "from"), "op") == "sel.chosen",
                            node, "收编须先选择牺牲的小兵和敌方小兵");
                        Selector(Object(node, "from"), scope);
                    }
                    break;
                case "act.remove_copy":
                    Only(node, "op", "target");
                    Require(CardPlay("spell") && scope.HasFlag(Scope.Target) && node == actions[0] &&
                        Text(Object(node, "target"), "op") == "sel.target" &&
                        actions.Parent?["target"] is JsonObject mirror && RemovableHero(mirror),
                        node, "移除分身或本体须限定为己方分身或本牌所属英雄及其分身");
                    break;
                case "act.sacrifice" or "act.devour":
                    Only(node, "op", "target");
                    bool devour = op == "act.devour";
                    Require(CardPlay(devour ? "minion" : "spell") && scope.HasFlag(Scope.Target) &&
                        node == actions[0] && Text(Object(node, "target"), "op") == "sel.target" &&
                        actions.Parent?["target"] is JsonObject victim && (devour
                            ? (string?)victim["op"] == "sel.minus" && FriendlyBoard(victim) &&
                                (string?)victim["exclude"]?["op"] == "sel.self"
                            : FriendlyRow(victim)), node, devour
                            ? "吞噬须为小兵出牌第一步，指定自身以外的一名友军"
                            : "牺牲须为法术第一步，指定一名友军");
                    if (!devour) scope |= Scope.Sacrificed;
                    break;
                case "act.transfer_damage":
                    Only(node, "op", "target", "amount");
                    var hero = Object(actions.Parent!, "target");
                    Require(CardPlay("minion") && actions.Count == 1 && Int(node, "amount") is >= 1 and <= 3 &&
                        Text(Object(node, "target"), "op") == "sel.target" && Text(hero, "op") == "sel.filter" &&
                        (string?)hero["kind"] == "hero" && JsonNode.DeepEquals(hero["damaged"], true) && FriendlyBoard(hero),
                        node, "转移伤势须选择受伤的友方英雄，至多 3 点");
                    break;
                case "act.draw":
                    Selector(Object(node, "player"), scope);
                    if (node.ContainsKey("count")) Require(Int(node, "count") > 0, node, "抽牌数量须为正");
                    continue;
                case "act.restore_crystals":
                    Only(node, "op", "player", "amount");
                    Require(Op(Object(node, "player")) == "sel.controller", node, "只能回复己方魔力");
                    Require(Int(node, "amount") > 0, node, "回复魔力数量须为正");
                    continue;
                case "act.swap":
                    Selector(Object(node, "a"), scope);
                    Selector(Object(node, "b"), scope);
                    continue;
                case "act.select_target":
                    Require((scope & (Scope.Play | Scope.Skill)) != 0 && scope.HasFlag(Scope.Target) &&
                        node == actions[0] && actions.Count > 1, node, "二次选目标须为指定目标后的第一步");
                    Selector(Object(node, "from"), scope);
                    scope |= Scope.Chosen;
                    continue;
                case "act.support":
                    Only(node, "op", "color", "do");
                    Require(cardColor != null, node, "援色只能在卡牌的 play 中结算");
                    Require(!hasSupport, node, "每张牌至多有一种援色");
                    Require(Text(node, "color") is "red" or "green" or "blue", node, "未知援色");
                    Require(Text(node, "color") != cardColor, node, "援色不能与卡牌同色");
                    hasSupport = true;
                    Actions(Items(node, "do"), scope & ~Scope.Play);
                    continue;
                case "act.when":
                    Only(node, "op", "cond", "then", "else");
                    Condition(Object(node, "cond"), scope);
                    Actions(Items(node, "then"), scope & ~(Scope.Play | Scope.Skill));
                    if (node.ContainsKey("else")) Actions(Items(node, "else"), scope & ~(Scope.Play | Scope.Skill));
                    continue;
                case "act.strike_units":
                    Only(node, "op", "target");
                    var attackers = Object(node, "target");
                    Require(CardPlay("spell") && actions.Count == 1 &&
                        JsonNode.DeepEquals(actions.Parent?["target"], attackers) &&
                        (FriendlyRow(attackers) || Text(attackers, "op") == "sel.filter" && FriendlyBoard(attackers)),
                        node, "按方向攻击须是单步法术，整组选取己方战线上的出手者");
                    break;
                case "act.strike" or "act.duel":
                    Require((scope & (Scope.Play | Scope.Skill)) != 0, node, "触发出手可能形成循环");
                    Selector(Object(node, "attacker"), scope);
                    break;
                case "act.hit" or "act.heal":
                    if (node["amount"] is JsonObject value)
                    {
                        Only(value, "op");
                        if (Op(value) == "num.target_armor")
                            Require(op == "act.hit" && scope.HasFlag(Scope.Target),
                                node, "按剩余护甲造成伤害须先选择单个目标");
                        else if (Text(value, "op") == "num.sacrificed_attack")
                            Require(op == "act.hit" && scope.HasFlag(Scope.Sacrificed),
                                node, "按牺牲前攻击力造成伤害须先牺牲友军");
                        else
                            Require(op == "act.hit" && scope.HasFlag(Scope.Counted) && Text(value, "op") == "num.trigger_count",
                                node, "触发次数只能用于有每轮上限或整场计数的伤害");
                    }
                    else Require(Int(node, "amount") > 0, node, "伤害或治疗量须为正");
                    if (node.ContainsKey("piercing"))
                        Require(op == "act.hit" && node["piercing"] is JsonValue p && p.TryGetValue<bool>(out _),
                            node, "透甲须为伤害动作的布尔字段");
                    break;
                case "act.refresh_skill":
                    Only(node, "op", "target", "amount");
                    if (node.ContainsKey("amount")) Require(Int(node, "amount") > 0, node, "加速轮数须为正");
                    break;
                case "act.destroy" or "act.silence": break;
                case "act.bounce":
                    Only(node, "op", "target");
                    break;
                case "act.shift":
                    Require(Int(node, "delta") != 0, node, "位移量不能为零");
                    break;
                case "act.move_to":
                    var slot = Object(node, "to");
                    switch (Op(slot))
                    {
                        case "slot.first_empty":
                            Require(Text(slot, "side") == "friendly", node, "不支持的移动目标");
                            break;
                        case "slot.chosen":
                            Require(scope.HasFlag(Scope.Skill) && !scope.HasFlag(Scope.Target) && node == actions[0] &&
                                Text(Object(node, "target"), "op") == "sel.self" && actions.Parent?["name"] != null,
                                node, "选择空格须为无目标主动技能第一步");
                            break;
                        case "slot.opposite":
                            Require(scope.HasFlag(Scope.Skill | Scope.Target), node, "须先选择对位目标");
                            Selector(Object(slot, "of"), scope);
                            break;
                        default: throw new InvalidDataException($"{node.GetPath()} 不支持的移动目标");
                    }
                    break;
                case "act.set_flag":
                    Require(Text(node, "flag") is "stunned" or "divine_shield" && node["value"] is JsonValue v
                        && v.TryGetValue<bool>(out _), node, "状态或布尔值无效");
                    break;
                case "act.set_tag":
                    Require(Text(node, "tag") == "direction" && Int(node, "value") is -1 or 0 or 1, node, "出手方向无效");
                    break;
                case "act.buff":
                    Only(node, "op", "target", "ench", "includeEntering");
                    Require(enchantments.ContainsKey(Text(node, "ench")), node, "引用了不存在的魔咒");
                    if (node.ContainsKey("includeEntering"))
                    {
                        var targets = Object(node, "target");
                        Require(CardPlay("spell") && scope == Scope.Play && JsonNode.DeepEquals(node["includeEntering"], true) &&
                            (string?)enchantments[Text(node, "ench")]?["duration"] == "end_of_round" &&
                            Text(targets, "op") == "sel.filter" && targets.Count == 3 && Text(targets, "kind") == "minion" &&
                            FriendlyBoard(targets), node, "后续入场加成须为全体己方小兵的本轮魔咒");
                    }
                    break;
                default: throw new InvalidDataException($"{node.GetPath()} 未知动作 {op}");
            }
            Selector(Object(node, "target"), scope);
        }
    }

    private void Token(JsonObject node)
    {
        var token = cards[Text(node, "card")]?["data"];
        Require((string?)token?["kind"] == "minion" && (bool?)token["collectible"] == false,
            node, "只能召唤衍生小兵");
    }
}
