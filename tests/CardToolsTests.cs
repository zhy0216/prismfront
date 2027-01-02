using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public static class CardToolsTests
{
    public static void Run()
    {
        var bundle = Read("cards");
        var descriptions = Read("descriptions");
        var presets = Read("presets");
        CardValidator.Validate(bundle, presets, descriptions);
        Check(bundle["cards"]!.AsObject().Count == 215 && bundle["enchantments"]!.AsObject().Count == 24,
            "complete collection");
        foreach (var (id, card) in bundle["cards"]!.AsObject())
        {
            string effect = (string)descriptions[id]!;
            Check(effect.Length <= 18 && !effect.Contains('\n'), $"single-line effect for {id}");
            if (card!["data"]!["text"]?["zh"] is { } inline)
                Check(inline.GetValue<string>() == effect, $"matching effect text for {id}");
            var script = card["script"]!;
            if ((string?)card["data"]!["kind"] == "hero")
            {
                Check(!effect.Contains("永久"), $"omit default duration in {id} summary");
                foreach (var (_, skill) in script.AsObject())
                    CheckStatDurations(skill!, (string)skill!["text"]!);
            }
            else CheckStatDurations(script, effect);
        }

        // Bad mutations must fail the named check even if the fingerprint was updated.
        void Reject(string message, Action<JsonObject, JsonObject, JsonObject> mutate)
        {
            var copy = bundle.DeepClone().AsObject();
            var decks = presets.DeepClone().AsObject();
            var text = descriptions.DeepClone().AsObject();
            mutate(copy, decks, text);
            copy["bundleId"] = CardTools.BundleId(copy);
            try { CardValidator.Validate(copy, decks, text); }
            catch (InvalidDataException ex) when (ex.Message.Contains(message, StringComparison.Ordinal)) { return; }
            throw new InvalidOperationException($"Card validator missed {message}");
        }

        // Revert each tradeoff independently. The error must name the stronger
        // card, even when it belongs to another hero of the same color.
        Reject("PF1_R27", (b, _, _) => b["cards"]!["PF1_R07"]!["script"]!["play"]!.AsArray().RemoveAt(1));
        Reject("PF1_R43", (b, _, _) => b["cards"]!["PF1_R01"]!["script"]!["play"]![0]!["ench"] = "PF1_SCOUT_ENCH");
        Reject("PF1_G12", (b, _, _) => b["cards"]!["PF1_G10"]!["data"]!.AsObject().Remove("quick"));
        Reject("PF1_B35", (b, _, _) => b["cards"]!["PF1_B25"]!["data"]!["quick"] = false);
        Reject("PF1_G26", (b, _, _) => b["cards"]!["PF1_G15"]!["data"]!["tags"]!["health"] = 4);
        Reject("PF1_G40", (b, _, _) => b["cards"]!["PF1_G29"]!["script"]!["play"]!.AsArray().RemoveAt(1));
        // The one-mana oath only outclasses the two-mana drum if it loses its self-damage.
        Reject("PF1_R40", (b, _, _) => b["cards"]!["PF1_R40"]!["script"]!["play"]!.AsArray().RemoveAt(1));
        Reject("PF1_G38", (b, _, _) =>
        {
            var cards = b["cards"]!;
            var play = cards["PF1_G38"]!["script"]!["play"]!;
            play[0] = cards["PF1_G26"]!["script"]!["play"]![0]!.DeepClone();
            play[1]!["do"]![0]!["count"] = 2;
        });

        Reject("PF1_G02", (b, _, _) => b["cards"]!["PF1_G02"]!["data"]!["hero"] = "PF1_HERO_BLUE");
        Reject("所属英雄", (b, _, _) => b["cards"]!["PF1_G02"]!["data"]!["hero"] = "PF1_G01");
        Reject("所属英雄", (b, _, _) => b["cards"]!["PF1_G02"]!["data"]!["hero"] = "UNKNOWN");
        Reject("7 至 8 种专属卡", (b, _, _) => b["cards"]!["PF1_G16"]!["data"]!["hero"] = "PF1_HERO_DUEL");
        Reject("7 至 8 种专属卡", (b, _, _) => b["cards"]!["PF1_G71"]!["data"]!["hero"] = "PF1_HERO_BRIAR");
        var shared = bundle.DeepClone().AsObject();
        shared["cards"]!["PF1_HERO_BLUE"]!["data"]!["theme"] =
            shared["cards"]!["PF1_HERO_FROST"]!["data"]!["theme"]!.DeepClone();
        shared["bundleId"] = CardTools.BundleId(shared);
        CardValidator.Validate(shared, presets, descriptions);
        static JsonObject Aid(JsonObject b) => b["cards"]!["PF1_R26"]!["script"]!["play"]![0]!.AsObject();
        Reject("未知援色", (b, _, _) => Aid(b)["color"] = "orange");
        Reject("不能与卡牌同色", (b, _, _) => Aid(b)["color"] = "red");
        Reject("至多有一种援色", (b, _, _) => Aid(b).Parent!.AsArray().Add(Aid(b).DeepClone()));
        Reject("援色只能", (b, _, _) => Aid(b)["do"]![0] = Aid(b).DeepClone());
        Reject("吞噬须", (b, _, _) => b["cards"]!["PF1_R44"]!["script"]!["target"]!["exclude"]!["op"] = "sel.controller");
        Reject("牺牲须", (b, _, _) => b["cards"]!["PF1_R47"]!["script"]!["target"]!["side"] = "enemy");
        Reject("须先牺牲", (b, _, _) => b["cards"]!["PF1_R47"]!["script"]!["play"]!.AsArray().RemoveAt(0));
        static JsonObject Assault(JsonObject b) => b["cards"]!["PF1_R32"]!["script"]!.AsObject();
        Reject("单步法术", (b, _, _) => Assault(b)["play"]!.AsArray().Add(Assault(b)["play"]![0]!.DeepClone()));
        Reject("整组选取", (b, _, _) => Assault(b)["play"]![0]!["target"]!["kind"] = "minion");
        Reject("己方战线", (b, _, _) =>
        {
            Assault(b)["target"]!["of"]!["side"] = "enemy";
            Assault(b)["play"]![0]!["target"] = Assault(b)["target"]!.DeepClone();
        });
        Reject("加速轮数", (b, _, _) => b["cards"]!["PF1_B28"]!["script"]!["play"]![0]!["amount"] = 0);
        Reject("回复魔力", (b, _, _) => b["cards"]!["PF1_B10"]!["script"]!["play"]![0]!["amount"] = 0);
        Reject("己方魔力", (b, _, _) => b["cards"]!["PF1_B10"]!["script"]!["play"]![0]!["player"]!["op"] = "sel.self");
        Reject("不支持字段", (b, _, _) => b["cards"]!["PF1_B16"]!["script"]!["play"]![0]!["amount"] = 1);
        Reject("target", (b, _, _) => b["cards"]!["PF1_B16"]!["script"]!["play"]![0]!.AsObject().Remove("target"));
        Reject("未知状态", (b, _, _) => b["cards"]!["PF1_B20"]!["script"]!["target"]!["hasFlag"] = "unknown");
        Reject("纯色牌组", (_, p, _) => p["red"] = p["mixed"]!.DeepClone());
        foreach (var field in new[] { "signature", "partner", "combo" })
            Reject($"不支持字段 {field}", (b, _, _) => b["cards"]!["PF1_HERO_RED"]!["data"]![field] = "unused");
        Reject("只有英雄可声明主题", (b, _, _) => b["cards"]!["PF1_R17"]!["data"]!["theme"] = "英雄突击");
        static JsonObject Skills(JsonObject b, string hero) => b["cards"]!["PF1_HERO_" + hero]!["script"]!.AsObject();
        static JsonObject Drive(JsonObject b) => Skills(b, "CHARIOT")["active"]!["play"]![0]!.AsObject();
        Reject("长驱", (b, _, _) => Drive(b)["max"] = 0);
        Reject("长驱", (b, _, _) => Drive(b)["to"]!["op"] = "sel.self");
        Reject("悬星", (b, _, _) => Skills(b, "ORACLE")["active"]!["target"]!["side"] = "friendly");
        Reject("悬星", (b, _, _) => Skills(b, "ORACLE")["active"]!["play"]![0]!["amount"] = 0);
        static JsonObject Ferry(JsonObject b) => Skills(b, "FERRY")["passive"]!["triggers"]![0]!.AsObject();
        Reject("换防", (b, _, _) => Ferry(b)["filter"]!["target"]!["side"] = "enemy");
        Reject("换防", (b, _, _) => Ferry(b)["do"]![0]!["target"]!["op"] = "sel.self");
        Reject("每轮上限", (b, _, _) => Ferry(b)["limit"] = 0);
        Reject("召唤位置", (b, _, _) => b["cards"]!["PF1_G78"]!["script"]!["play"]![1]!["count"] = 2);
        var withoutSkills = bundle.DeepClone().AsObject();
        Skills(withoutSkills, "FROST").Clear();
        withoutSkills["bundleId"] = CardTools.BundleId(withoutSkills);
        CardValidator.Validate(withoutSkills, presets, descriptions);
        var emptyHero = JsonSerializer.SerializeToElement(withoutSkills["cards"]!["PF1_HERO_FROST"]);
        Check(CardCompiler.ReadCard(emptyHero) is { Active: null, Triggers.Length: 0, Auras.Length: 0 } &&
            HeroSkill.Read(emptyHero, active: true) == null && HeroSkill.Read(emptyHero, active: false) == null,
            "a hero with both skills removed has no actions, triggers, auras or skill labels");
        Reject("active", (b, _, _) => Skills(b, "ECLIPSE")["active"] = new JsonArray());
        Reject("passive", (b, _, _) => Skills(b, "ECLIPSE")["passive"] = new JsonArray());
        Reject("不支持字段", (b, _, _) => Skills(b, "ECLIPSE")["third"] = new JsonObject());
        Reject("不能同名", (b, _, _) => Skills(b, "ECLIPSE")["active"]!["name"] = "月蚀");
        Reject("技能费用", (b, _, _) => Skills(b, "FROST")["active"]!["cost"] = 0);
        Reject("冷却", (b, _, _) => Skills(b, "FROST")["active"]!["cooldown"] = 0);
        Reject("cooldown", (b, _, _) => Skills(b, "ECLIPSE")["active"]!.AsObject().Remove("cooldown"));
        Reject("布尔字段", (b, _, _) => Skills(b, "RED")["active"]!["target"]!["blocked"] = "yes");
        Reject("未知动作", (b, _, _) => Skills(b, "FROST")["active"]!["play"]![0]!["else"]![0]!["op"] = "bad");
        Reject("未知条件", (b, _, _) =>
            b["cards"]!["PF1_B16"]!["script"]!["play"]![2]!["cond"]!["op"] = "bad");
        Reject("正面空位打基地", (b, _, _) => b["cards"]!["PF1_B33"]!["script"]!["target"]!["fallbackBase"] = 2);
        Reject("主动技能缺少动作", (b, _, _) => Skills(b, "MOON")["active"]!.AsObject().Remove("play"));
        Reject("被动技能", (b, _, _) => Skills(b, "RED")["passive"]!["triggers"]!.AsArray().Add(
            Skills(b, "RED")["passive"]!["triggers"]![0]!.DeepClone()));
        Reject("未知单位", (b, _, _) => Skills(b, "MOON")["passive"]!["auras"]![0]!["affects"]!["card"] = "UNKNOWN");
        Reject("递归触发", (b, _, _) =>
            Skills(b, "BLUE")["passive"]!["triggers"]![0]!["do"]![0]!["op"] = "act.shift");
        Reject("递归触发", (b, _, _) =>
            Skills(b, "BULL")["passive"]!["triggers"]![0]!["do"]![0]!["target"]!["zone"] = "board");
        Reject("递归触发", (b, _, _) =>
            Skills(b, "BULL")["passive"]!["triggers"]![0]!["do"]![0]!["target"]!["zone"] = new JsonArray("base", "board"));
        Reject("事件引用", (b, _, _) =>
            Skills(b, "FROST")["passive"]!["triggers"]![0]!["filter"]!["target"] =
                new JsonObject { ["op"] = "sel.event", ["field"] = "source" });
        Reject("二次选目标", (b, _, _) =>
            Skills(b, "BLUE")["active"]!["play"]![0] = b["cards"]!["PF1_B01"]!["script"]!["play"]![0]!.DeepClone());
        Reject("选择空格", (b, _, _) =>
            Skills(b, "BLUE")["active"]!["target"] = Skills(b, "ECLIPSE")["active"]!["target"]!.DeepClone());
        Reject("复制英雄须", (b, _, _) =>
            Skills(b, "MIRROR")["active"]!["play"]![0]!["to"]!["op"] = "slot.first_empty");
        Reject("复制英雄须", (b, _, _) =>
            Skills(b, "MIRROR")["active"]!["target"] = Skills(b, "ECLIPSE")["active"]!["target"]!.DeepClone());
        Reject("英雄魔咒", (b, _, _) =>
            Skills(b, "RIDER")["passive"]!["triggers"]![0]!["do"]![0]!["ench"] = "PF1_R16_ENCH");
        static JsonObject CountedTrigger(JsonObject b) => Skills(b, "TEMPEST")["passive"]!["triggers"]![0]!.AsObject();
        Reject("触发次数", (b, _, _) =>
        {
            CountedTrigger(b).Remove("counterStart");
            CountedTrigger(b).Remove("counter");
        });
        Reject("计数初始值", (b, _, _) => CountedTrigger(b).Remove("counter"));
        Reject("计数初始值", (b, _, _) => CountedTrigger(b)["counterStart"] = -1);
        Reject("整场计数", (b, _, _) => CountedTrigger(b)["counter"] = "invalid");
        Reject("被动冷却", (b, _, _) => CountedTrigger(b)["cooldown"] = 0);
        Reject("整场计数", (b, _, _) =>
        {
            CountedTrigger(b).Remove("cooldown");
            CountedTrigger(b)["limit"] = 3;
        });
        Reject("每轮上限", (b, _, _) =>
            Skills(b, "FROST")["passive"]!["triggers"]![0]!["limit"] = 2);
        Reject("蓄能", (b, _, _) =>
            Skills(b, "STAG")["passive"]!["triggers"]![0]!["do"]![0] =
                new JsonObject { ["op"] = "act.charge", ["max"] = 3 });
        Reject("传导", (b, _, _) =>
            Skills(b, "ECLIPSE")["active"]!["play"]!.AsArray().Add(new JsonObject
            {
                ["op"] = "act.chain_hit", ["target"] = new JsonObject { ["op"] = "sel.target" }, ["amount"] = 2
            }));
        Reject("衍生小兵", (b, _, _) => Skills(b, "STAG")["active"]!["play"]![0]!["card"] = "PF1_R01");
        Reject($"{GameMatch.HeroCount} 位英雄", (b, _, d) =>
        {
            var cards = b["cards"]!.AsObject();
            cards["EXTRA"] = cards["PF1_HERO_BLUE"]!.DeepClone();
            cards["EXTRA"]!["id"] = "EXTRA";
            d["EXTRA"] = "额外英雄";
        });
        Reject("轮抽需要至少 6 位 red 英雄", (b, _, _) =>
        {
            foreach (string hero in GameMatch.HeroColors.Where(pair => pair.Value == "red").Skip(5).Select(pair => pair.Key))
                foreach (var id in GameMatch.ExclusiveCards(hero).Append(hero))
                {
                    var card = b["cards"]![id]!;
                    card["data"]!["colors"]![0] = "green";
                    foreach (var action in card["script"]?["play"]?.AsArray() ?? [])
                        if ((string?)action?["op"] == "act.support" && (string?)action["color"] == "green")
                            action["color"] = "red";
                }
        });
        Reject("PF1_R07", (b, _, _) => b["cards"]!["PF1_R07"]!["script"]!.AsObject().Remove("target"));
        Reject("PF1_G07", (b, _, _) => b["enchantments"]!.AsObject().Remove("PF1_G07_ENCH"));
        Reject("递归命中", (b, _, _) =>
            b["cards"]!["PF1_G07"]!["script"]!["intercepts"]![0]!["then"]![0]!["op"] = "act.hit");
        Reject("PF1_B53", (b, _, _) => b["cards"]!["PF1_B53"]!["script"]!["chooseOne"]![1]!["id"] = "pages");
        Reject("移除分身", (b, _, _) => b["cards"]!["PF1_B15"]!["script"]!["target"]!["copy"] = false);
        Reject("移除分身", (b, _, _) => b["cards"]!["PF1_B15"]!["script"]!["target"]!["card"] = "PF1_HERO_STAR");
        Reject("移除分身", (b, _, _) =>
        {
            var target = b["cards"]!["PF1_B15"]!["script"]!["target"]!.AsObject();
            target.Remove("card");
            target["kind"] = "hero";
        });
        Reject("移除分身", (b, _, _) => b["cards"]!["PF1_B15"]!["script"]!["target"]!["of"]!["side"] = "enemy");
        Reject("后续入场", (b, _, _) => b["cards"]!["PF1_G33"]!["script"]!["play"]![0]!["includeEntering"] = 1);
        Reject("收编", (b, _, _) => Skills(b, "GREEN")["active"]!["play"]![1]!["from"]!["op"] = "sel.target");
        Reject("召唤位置", (b, _, _) => b["cards"]!["PF1_G18"]!["script"]!["play"]![0]!["count"] = 2);
        Reject("转移伤势", (b, _, _) => b["cards"]!["PF1_R37"]!["script"]!["target"]!["damaged"] = false);
        Reject("后续入场", (b, _, _) => b["cards"]!["PF1_G33"]!["script"]!["play"]![0]!["target"]!["kind"] = "hero");
        Reject("转化继承", (b, _, _) => b["enchantments"]!["PF1_JADE_ENCH"]!["duration"] = "end_of_round");
        Reject("反伤", (b, _, _) => b["enchantments"]!["PF1_R52_ENCH"]!["retaliation"] = 0);
        Reject("剩余护甲", (b, _, _) => b["cards"]!["PF1_B09"]!["script"]!["play"]![0]!["amount"] =
            new JsonObject { ["op"] = "num.target_armor" });
        Reject("未知动作", (b, _, _) => b["cards"]!["PF1_B02"]!["script"]!["play"]![0]!["op"] = "act.missing");
        Reject("opsUsed", (b, _, _) => b["opsUsed"]!.AsArray().RemoveAt(0));
        Reject("PF1_G01", (_, _, d) => d.Remove("PF1_G01"));
        var tuned = presets.DeepClone().AsObject();
        tuned["concentrated"]![3] = "PF1_R01";
        CardValidator.Validate(bundle, tuned, descriptions);
        Reject("最多 3 张", (_, p, _) =>
        {
            p["concentrated"]![2] = "PF1_R01";
            p["concentrated"]![3] = "PF1_R01";
        });
        Reject("3 名不同英雄", (_, p, _) =>
        {
            p["concentrated"]![2] = "PF1_R12";
            p["concentrated"]![3] = "PF1_R12";
        });
        Reject("可构筑", (_, p, _) => p["spread"]![0] = "UNKNOWN");
        Reject("预构筑", (_, p, _) => p["mixed"]!.AsArray().RemoveAt(0));
        Reject("可构筑", (_, p, _) => p["breakthrough"]![10] = "PF1_WOLF");
        Reject("护甲", (b, _, _) => b["cards"]!["PF1_G05"]!["data"]!["tags"]!["armor"] = -1);
        Reject("护甲", (b, _, _) => b["enchantments"]!["PF1_G15_ENCH"]!["mods"]!["armor"] = -1);
        Reject("出手方向", (b, _, _) => b["cards"]!["PF1_R44"]!["data"]!["tags"]!["direction"] = -2);
        Reject("斜攻", (b, _, _) => b["enchantments"]!["PF1_DRUM_ENCH"]!["mods"]!["direction"] = 2);
        Reject("嘲讽", (b, _, _) => b["enchantments"]!["PF1_TAUNT_ENCH"]!["duration"] = "permanent");
        Reject("嘲讽", (b, _, _) => Skills(b, "BREACH")["passive"]!["auras"]![0]!["flags"]![0] = "taunt");
        Reject("初始状态", (b, _, _) => b["cards"]!["PF1_R12"]!["data"]!["flags"]![0] = "fake");
        Reject("快速施法", (b, _, _) => b["cards"]!["PF1_B13"]!["data"]!["quick"] = "true");
        Reject("透甲", (b, _, _) => b["cards"]!["PF1_B12"]!["script"]!["triggers"]![0]!["do"]![0]!["piercing"] = 1);
        Reject("召唤数量", (b, _, _) => b["cards"]!["PF1_G17"]!["script"]!["play"]![0]!["count"] = 0);
        foreach (string key in new[] { "PF1_G14", "PF1_HERO_GREEN", "missing" })
            Reject("衍生小兵", (b, _, _) => b["cards"]!["PF1_G17"]!["script"]!["play"]![0]!["card"] = key);
        Reject("衍生小兵", (b, _, _) => b["cards"]!["PF1_WOLF"]!["data"]!["hero"] = "PF1_HERO_GREEN");

        var extract = CardTools.Select(bundle, descriptions, ["PF1_G07", "PF1_G07", "PF1_G10_ENCH"]);
        Check(extract["cards"]!.AsObject().Count == 1 && extract["enchantments"]!.AsObject().Count == 2
            && extract["enchantments"]!["PF1_G07_ENCH"] != null && extract["descriptions"]!["PF1_G07"] != null,
            "printed dependencies");
        var pack = CardTools.Select(bundle, descriptions, ["PF1_G14", "PF1_G17"]);
        Check(pack["cards"]!.AsObject().Count == 3 && pack["descriptions"]!["PF1_WOLF"] != null,
            "print shared summon dependency once");

        var garden = CardTools.Select(bundle, descriptions, ["PF1_HERO_SPRING", "PF1_G24"]);
        Check(garden["cards"]!.AsObject().Count == 10 && garden["cards"]!["PF1_G73"] != null &&
            garden["descriptions"]!["PF1_BUD"] != null && garden["enchantments"]!["PF1_G08_ENCH"] != null,
            "a hero expands into all eight exclusive cards and their dependencies");

        var renewed = CardTools.Select(bundle, descriptions, ["PF1_HERO_BLUE", "PF1_HERO_STAG", "PF1_HERO_RIDER"]);
        Check(renewed["descriptions"]!["PF1_ECHO"] != null && renewed["cards"]!["PF1_TREE"] != null &&
            renewed["enchantments"]!["PF1_KINDLE_ENCH"] != null, "include afterimages, transformations and redeployment grants");
        var next = bundle.DeepClone().AsObject();
        next["createdAt"] = "changed metadata";
        Check(CardTools.Diff(bundle, next) == "卡牌与魔咒无变更", "ignore metadata");
        next["cards"]!["PF1_B10"]!["script"]!["play"]![0]!["amount"] = 4;
        next["cards"]!.AsObject().Remove("PF1_R01");
        next["enchantments"]!["NEW"] = new JsonObject { ["id"] = "NEW" };
        var diff = CardTools.Diff(bundle, next);
        Check(diff.Contains("PF1_B10.script.play[0].amount") && diff.Contains("2 → 4")
            && diff.Contains("- cards.PF1_R01") && diff.Contains("+ enchantments.NEW"), "field-level diff");
    }

    private static void CheckStatDurations(JsonNode script, string text)
    {
        // Check support separately so a 本轮 in the base effect cannot cover the bonus.
        var actions = CardTools.Objects(script).ToArray();
        var support = actions.SingleOrDefault(a => (string?)a["op"] == "act.support");
        var bonus = CardTools.Objects(support).ToHashSet();
        int split = text.Length;
        if (support != null)
        {
            string label = new CardSupport((string)support["color"]!).Label;
            split = text.IndexOf(label, StringComparison.Ordinal);
            Check(split >= 0, $"missing {label} at {support.GetPath()}");
        }
        foreach (var action in actions)
        {
            if (action["ench"] is not JsonValue key) continue;
            var grant = GameMatch.EnchantmentDefinitions[key.GetValue<string>()];
            if (grant.Bonus.Stats is { Attack: 0, Armor: 0, Health: 0 }) continue;
            Check(!text.Contains("永久"), $"omit default stat duration at {action.GetPath()}");
            if (grant.Duration != "end_of_round") continue;
            string clause = bonus.Contains(action) ? text[split..] : text[..split];
            Check(clause.Contains("本轮"), $"missing 本轮 for {grant.Id} at {action.GetPath()}");
        }
    }

    private static JsonObject Read(string file) =>
        JsonNode.Parse(Godot.FileAccess.GetFileAsString($"res://data/{file}.json"))!.AsObject();

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException($"Card tools failure: {reason}");
    }
}
