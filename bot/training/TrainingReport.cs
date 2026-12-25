using System.Globalization;
using System.Text;

namespace Prismfront.Bot.Training;

internal sealed class TrainingReport
{
    private readonly List<string> _checks = [], _groups = [], _comparisons = [];

    private static string Rate(double value) => (value * 100).ToString("F2", CultureInfo.InvariantCulture) + "%";

    public void Comparison(string opponent, Results initial, Results updated)
    {
        int games = initial.Wins + initial.Losses + initial.Draws;
        _comparisons.Add($"| {opponent} | {games} | {Rate(initial.Score)} | {Rate(updated.Score)} |");
    }

    public void Validation(string phase, Results result, Dictionary<string, Results> groups, bool accepted)
    {
        string name = phase switch
        {
            "policy" => "出牌与部署", "decks" => "构筑", "combined" => "构筑与策略",
            "replacement" => "单套对原牌组", "field" => "单套对起始牌池",
            "draft" => "轮抽选将", "draft-combined" => "轮抽选将与策略", _ => phase
        };
        _checks.Add($"| {name} | {result.Wins} | {result.Losses} | {result.Draws} | " +
            $"{Rate(result.Score)} | {Rate(result.LowerBound)} | {(accepted ? "通过" : "未通过")} |");
        if (groups.Count == 1) return;
        foreach (var (key, group) in groups)
        {
            string label = key switch
            {
                "preset" => "预构筑", "ranked" => "排位牌组", "draft" => "轮抽", "custom" => "随机合法牌组",
                _ => $"候选第 {key[4..]} 套"
            };
            _groups.Add($"| {name} | {label} | {group.Wins} | {group.Losses} | {group.Draws} | {Rate(group.Score)} |");
        }
    }

    public string Summary(BotProfile initial, BotProfile final, int games, Options config, int reusedGames)
    {
        var text = new StringBuilder();
        text.AppendLine("# 排位机器人离线训练结果").AppendLine();
        text.AppendLine($"规则 {final.Rules}，卡包 `{final.Bundle}`。模式 `{config.Phase}`，种子 {config.Seed}，共完成 {games:N0} 局离线对弈。");
        if (reusedGames > 0)
            text.AppendLine($"另从缓存读取 {reusedGames:N0} 局自我对弈样本。所有验收对局均重新进行。");
        if (config.TuneDeck > 0) text.AppendLine($"本次只优化第 {config.TuneDeck} 套，其他牌组保持不变。");
        if (config.ModelShare is double share)
            text.AppendLine($"候选局面评分由起始模型和指定模型按 {Rate(1 - share)} 和 {Rate(share)} 加权。");
        text.AppendLine($"起始配置 `{initial.Fingerprint()}`，输出配置 `{final.Fingerprint()}`。").AppendLine();
        text.AppendLine("## 独立验收").AppendLine();
        if (_checks.Count == 0) text.AppendLine("没有候选策略通过战术检查，沿用起始配置。");
        else
        {
            text.AppendLine("每个种子交换先手打两局，胜一分、平半分。下限按每组两局的平均得分和组间标准误估算。");
            text.AppendLine("结果只反映机器人之间的对照表现。").AppendLine();
            text.AppendLine("| 项目 | 胜 | 负 | 平 | 得分率 | 估算下限 | 验收 |");
            text.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var row in _checks) text.AppendLine(row);
        }
        if (_groups.Count > 0)
        {
            text.AppendLine().AppendLine("## 分项表现").AppendLine();
            text.AppendLine("出牌和部署对照使用相同牌组或双方独立轮抽。构筑和选将分别固定出牌策略，组合对照再与起始配置比较。");
            text.AppendLine("下表记录候选版本的成绩。未通过验收时，输出会保留相应的起始配置。").AppendLine();
            text.AppendLine("| 项目 | 分组 | 胜 | 负 | 平 | 得分率 |");
            text.AppendLine("| --- | --- | ---: | ---: | ---: | ---: |");
            foreach (var row in _groups) text.AppendLine(row);
        }
        if (_comparisons.Count > 0)
        {
            text.AppendLine().AppendLine("## 对战其他牌组").AppendLine();
            text.AppendLine("验收后，起始和输出配置分别挑战同一批对手。对手使用起始策略，双方交换先手，对战种子相同。");
            text.AppendLine("这些对局只用于观察对其他牌组的表现。").AppendLine();
            text.AppendLine("| 对手牌组 | 每版局数 | 起始得分率 | 输出得分率 |");
            text.AppendLine("| --- | ---: | ---: | ---: |");
            foreach (var row in _comparisons) text.AppendLine(row);
        }
        text.AppendLine().AppendLine("## 评分权重").AppendLine();
        text.AppendLine("| 因素 | 起始 | 输出 |");
        text.AppendLine("| --- | ---: | ---: |");
        string[] labels = ["手牌", "魔力", "攻击", "生命", "护甲", "英雄", "待命英雄", "战前行动能力", "基地低血风险", "对手反击"];
        double[] before = initial.Weights.Values, after = final.Weights.Values;
        for (int i = 0; i < labels.Length; ++i)
            text.AppendLine(FormattableString.Invariant($"| {labels[i]} | {before[i]} | {after[i]} |"));
        if (final.Planning is { } search)
        {
            text.AppendLine().AppendLine("## 多步推演").AppendLine();
            text.AppendLine(FormattableString.Invariant($"己方后续行动权重 {search.Follow}，远期回应权重 {search.Horizon}。"));
            if (search.Model is { } model)
                text.AppendLine(FormattableString.Invariant($"局面模型占比 {search.Blend:P0}，行动中和回合结束时分别使用 {model.Active.Weights.Length} 和 {model.End.Weights.Length} 个隐藏单元。"));
        }

        static string Tower(string skill) => skill switch
        {
            "shift" => "调遣", "purify" => "净化", "bounce" => "弹开",
            "recall" => "召回", "initiative" => "抢先", "draw" => "抽卡", _ => skill
        };
        if (final.Selection is { } plan)
        {
            text.AppendLine().AppendLine("## 轮抽选将").AppendLine();
            string choice = plan.Tower is { } option
                ? $"根据双方阵容选择{Tower(plan.TowerSkill)}或{Tower(option.Alternative)}"
                : $"塔技能为{Tower(plan.TowerSkill)}";
            text.AppendLine($"{choice}。选将会模拟后续轮次，考虑搭配、克制和首发组合。").AppendLine();
            text.AppendLine("| 英雄 | 己方评分 | 对手评分 | 后备加分 |").AppendLine("| --- | ---: | ---: | ---: |");
            foreach (var row in plan.Ratings.OrderByDescending(row => row.Strength))
                text.AppendLine(FormattableString.Invariant($"| {Name(row.Hero)} | {row.Strength:F3} | {row.Rival:F3} | {row.Reserve:F3} |"));
        }
        else if (final.Draft != null)
        {
            text.AppendLine().AppendLine("## 轮抽选将").AppendLine();
            text.AppendLine("选将时还会考虑已选英雄的配合和颜色。").AppendLine();
            text.AppendLine("| 英雄 | 起始 | 输出 |");
            text.AppendLine("| --- | ---: | ---: |");
            foreach (var (hero, value) in final.Draft.OrderByDescending(pair => pair.Value))
            {
                double start = initial.Draft?[hero] ?? Lineups.Strength(hero);
                text.AppendLine(FormattableString.Invariant($"| {Name(hero)} | {start} | {value} |"));
            }
        }

        text.AppendLine().AppendLine("## 输出牌组").AppendLine();
        text.AppendLine("每套牌的前两位英雄首发，第三位在第二轮登场。");
        foreach (var (index, deck) in final.Decks.Index())
        {
            string tower = Tower(deck.TowerSkill);
            text.AppendLine().AppendLine($"### 第 {index + 1} 套 · {tower}").AppendLine();
            foreach (string hero in GameMatch.DeckHeroes(deck.Cards))
            {
                var cards = deck.Cards.Where(id => GameMatch.ExclusiveCards(hero).Contains(id))
                    .GroupBy(id => id).Select(g => $"{Name(g.Key)} × {g.Count()}");
                text.AppendLine($"- **{Name(hero)}**　{string.Join("、", cards)}");
            }
        }
        return text.ToString();
    }

    private static string Name(string id) => GameMatch.Cards.GetProperty(id).GetProperty("data")
        .GetProperty("name").GetProperty("zh").GetString() ?? id;
}
