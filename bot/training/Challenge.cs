using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Prismfront.Bot.Training;

// A full match between frozen profiles. No mutation, screening, swapping
// individual components or choosing a different rival after observing results.
internal static class Challenge
{
    internal sealed record Record(int Wins, int Losses, int Draws)
    {
        public int Games => Wins + Losses + Draws;
        public double WinRate => (double)Wins / Games;
        public bool Reaches(int percent) => Games >= 200 && 100L * Wins >= (long)percent * Games;

        internal static Record Count(IEnumerable<int> points)
        {
            int wins = 0, losses = 0, draws = 0;
            foreach (int value in points)
                switch (value)
                {
                    case 2: wins++; break;
                    case 1: draws++; break;
                    case 0: losses++; break;
                    default: throw new InvalidDataException("Unexpected match result.");
                }
            if (wins + losses + draws == 0) throw new InvalidDataException("No completed matches.");
            return new(wins, losses, draws);
        }
    }

    internal sealed record Breakdown(Record Overall, Record First, Record Second, Record[] Opponents);

    internal static Breakdown Count(Pair[] matches, int decks)
    {
        Record Both(IEnumerable<Pair> games) => Record.Count(games.SelectMany(pair => new[] { pair.First, pair.Second }));
        Record[] groups = decks == 0 ? [] : matches.Index().GroupBy(p => p.Index / decks % decks)
            .Select(group => Both(group.Select(p => p.Item))).ToArray();
        return new(Both(matches), Record.Count(matches.Select(p => p.First)), Record.Count(matches.Select(p => p.Second)), groups);
    }

    public static void Run(Options config, CancellationToken stop)
    {
        var baseline = Options.Load(config.From);
        var challenger = Options.Load(config.Challenger!);
        baseline.Validate();
        challenger.Validate();
        int decks = baseline.Decks.Length;
        int constructedSeed = config.Seed + 300_000_000, draftSeed = config.Seed + 310_000_000;
        var arena = new Arena(config.Workers, stop);
        Directory.CreateDirectory(config.Output);
        void Save(string name, object data) => File.WriteAllText(Path.Combine(config.Output, name + ".json"),
            JsonSerializer.Serialize(data, BotProfile.Json) + "\n");
        Save("baseline", baseline);
        Save("challenger", challenger);
        var report = new StringBuilder();
        report.AppendLine("# 排位机器人纯胜率对照").AppendLine()
            .AppendLine($"卡包 `{baseline.Bundle}`，规则 {baseline.Rules}，种子 {config.Seed}。")
            .AppendLine($"对手 `{baseline.Fingerprint()}`，挑战者 `{challenger.Fingerprint()}`。")
            .AppendLine("每个种子交换先后手各打一局。纯胜率按胜局数除以总局数计算，平局计入总局数。")
            .AppendLine($"构筑与轮抽分别至少完成 100 组且纯胜率均达到 {config.Target}% 才达标。").AppendLine()
            .AppendLine("| 模式 | 胜 | 负 | 平 | 纯胜率 | 先手胜率 | 后手胜率 |")
            .AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: |");
        static string Rate(Record row) => (row.WinRate * 100).ToString("F2", CultureInfo.InvariantCulture) + "%";
        Breakdown Play(string name, int seed, bool draft)
        {
            var batch = Enumerable.Range(0, config.Validation).Select(i =>
                new Duel(seed + i, challenger.Weights, baseline.Weights,
                    draft ? null : challenger.Decks[i % decks], draft ? null : baseline.Decks[i / decks % decks],
                    challenger.Draft, baseline.Draft)).ToArray();
            var result = Count(arena.Play([batch])[0], draft ? 0 : decks);
            var row = result.Overall;
            report.AppendLine($"| {name} | {row.Wins} | {row.Losses} | {row.Draws} | {Rate(row)} | {Rate(result.First)} | {Rate(result.Second)} |");
            Console.WriteLine($"{name}  W/L/D {row.Wins}/{row.Losses}/{row.Draws}  wins={Rate(row)}");
            return result;
        }

        var constructed = Play("构筑", constructedSeed, false);
        var draft = Play("轮抽", draftSeed, true);
        stop.ThrowIfCancellationRequested();
        bool reached = constructed.Overall.Reaches(config.Target) && draft.Overall.Reaches(config.Target);
        report.AppendLine().AppendLine($"**{(reached ? "已达标" : "未达标")}**").AppendLine()
            .AppendLine("## 按对手构筑分组").AppendLine()
            .AppendLine("| 对手 | 胜 | 负 | 平 | 纯胜率 |").AppendLine("| --- | ---: | ---: | ---: | ---: |");
        foreach (var (i, row) in constructed.Opponents.Index())
            report.AppendLine($"| 第 {i + 1} 套 | {row.Wins} | {row.Losses} | {row.Draws} | {Rate(row)} |");
        File.WriteAllText(Path.Combine(config.Output, "summary.md"), report.ToString());
        Save("report", new { config.Seed, config.Target, config.Validation, arena.Games, baseline.Bundle, baseline.Rules,
            baseline = baseline.Fingerprint(), challenger = challenger.Fingerprint(),
            constructedSeed, draftSeed, constructed, draft, reached });
        Console.WriteLine($"CHALLENGE_OK games={arena.Games} reached={reached} output={config.Output}");
    }
}
