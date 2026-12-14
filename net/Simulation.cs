using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Prismfront;

internal sealed record Simulation(string Preset, int Seed, int Games, int MaxSteps, string Initiative,
    string Bot0, string Bot1, bool All, bool Verbose, bool RoundRobin)
{
    private sealed class CardStats
    {
        public int Played { get; set; }
        public int Supported { get; set; }
        public int Drawn { get; set; }
        public int Added { get; set; }
        public int Games { get; set; }
        public int Wins { get; set; }
    }

    private sealed class HeroStats
    {
        public int Deployed { get; set; }
        public int Casts { get; set; }
        public int Triggers { get; set; }
        public int Refreshes { get; set; }
        public int RoundsSaved { get; set; }
    }

    private JsonObject RunPair(string first, string second, int count)
    {
        string[][] decks = [.. new[] { first, second }.Select(name =>
            GameMatch.Presets.GetProperty(name).Deserialize<string[]>()!)];
        var stats = decks.SelectMany(deck => deck).Distinct().ToDictionary(id => id, _ => new CardStats());
        var heroes = decks.SelectMany(GameMatch.DeckHeroes).Distinct().ToDictionary(id => id, _ => new HeroStats());
        var wins = new Dictionary<string, int> { ["0"] = 0, ["1"] = 0, ["draw"] = 0 };
        var rounds = new List<int>();
        for (int index = 0; index < count; ++index)
        {
            int seed = Seed + index;
            var game = new GameMatch(first, seed, second, Initiative);
            MatchBot[] bots = [new(Bot0, seed), new(Bot1, seed ^ 0x5a5a5a5a)];
            var seen = new HashSet<(string Card, int Seat)>();
            foreach (var entity in game.Entities.Values)
                if (entity.Zone.EndsWith(":hand", StringComparison.Ordinal))
                    seen.Add((entity.CardId, entity.Owner));

            for (int step = 0; step < MaxSteps && game.Winner == null; ++step)
            {
                int actor = MatchBot.Actor(game);
                var action = bots[actor].Choose(game.View(actor), game.Legal(actor));
                var result = game.Submit(actor, action);
                if (!result.Ok)
                    throw new InvalidDataException($"seed={seed} step={step} P{actor} {action.ToJsonString()} · {result.Reason}");
                if (Verbose) GD.Print($"[{step}] P{actor} {action.ToJsonString()}");
                foreach (var entry in result.Events.OfType<JsonObject>())
                {
                    if (Verbose) GD.Print($"  {entry.ToJsonString()}");
                    if ((string?)entry["cardId"] is not string key) continue;
                    if (heroes.TryGetValue(key, out var hero))
                    {
                        switch ((string?)entry["name"])
                        {
                            case "hero_deployed": hero.Deployed++; break;
                            case "skill_used": hero.Casts++; break;
                            case "skill_triggered": hero.Triggers++; break;
                            case "skill_cooled":
                            case "skill_refreshed":
                                if ((string?)entry["name"] == "skill_refreshed") hero.Refreshes++;
                                hero.RoundsSaved += (int)entry["amount"]!;
                                break;
                        }
                        continue;
                    }
                    if (!stats.TryGetValue(key, out var card)) continue;
                    switch (entry["name"]!.ToString())
                    {
                        case "card_played": card.Played++; break;
                        case "support_activated": card.Supported++; continue;
                        case "card_drawn": card.Drawn++; break;
                        case "unit_bounced" when (string?)entry["destination"] == "hand":
                        case "card_added_to_hand": card.Added++; break;
                        default: continue;
                    }
                    var entity = game.Entities[entry["target"]!.GetValue<int>()];
                    seen.Add((entity.CardId, entity.Owner));
                }
            }
            if (game.Winner == null) continue;
            if (Verbose) GD.Print($"winner={game.Winner} round={game.Round} seq={game.Seq}");
            wins[game.Winner.ToString()!]++;
            rounds.Add(game.Round);
            foreach (var (card, seat) in seen)
            {
                stats[card].Games++;
                if (game.Winner.Equals(seat)) stats[card].Wins++;
            }
        }
        rounds.Sort();
        int Percentile(double p) => rounds.Count == 0 ? 0 : rounds[(int)Math.Ceiling(rounds.Count * p) - 1];
        double avg = rounds.Count == 0 ? 0 : rounds.Average();
        var perCard = stats.ToDictionary(x => x.Key, x => new
        {
            played = x.Value.Played,
            supported = x.Value.Supported,
            drawn = x.Value.Drawn,
            added = x.Value.Added,
            games = x.Value.Games,
            wins = x.Value.Wins,
            copies = decks.Select(deck => deck.Count(id => id == x.Key)),
            pickrate = rounds.Count == 0 ? 0 : x.Value.Games / (rounds.Count * 2.0),
            winrate = x.Value.Games == 0 ? 0 : (double)x.Value.Wins / x.Value.Games
        });
        return JsonSerializer.SerializeToNode(new
        {
            p0 = first,
            p1 = second,
            games = count,
            completedGames = rounds.Count,
            incompleteGames = count - rounds.Count,
            wins,
            avgRound = avg,
            p50Round = Percentile(0.5),
            p90Round = Percentile(0.9),
            perCard,
            perHero = heroes.ToDictionary(x => x.Key, x => new
            {
                deployed = x.Value.Deployed,
                casts = x.Value.Casts,
                triggers = x.Value.Triggers,
                refreshes = x.Value.Refreshes,
                cooldownRoundsSaved = x.Value.RoundsSaved,
                signature = GameMatch.SignatureCards[x.Key],
                signaturePlays = stats.GetValueOrDefault(GameMatch.SignatureCards[x.Key])?.Played ?? 0
            })
        })!.AsObject();
    }

    // Each pairing uses the same seeds with the seats reversed. Count draws
    // as half a point and exclude unfinished games from the denominator.
    internal static JsonObject Standings(string[] decks, JsonObject[] reports)
    {
        var table = new JsonObject();
        foreach (string name in decks)
        {
            int wins = 0, draws = 0, games = 0;
            foreach (var pair in reports)
            {
                if ((string?)pair["p0"] != name && (string?)pair["p1"] != name) continue;
                string seat = (string?)pair["p0"] == name ? "0" : "1";
                wins += (int)pair["wins"]![seat]!;
                draws += (int)pair["wins"]!["draw"]!;
                games += (int)pair["completedGames"]!;
            }
            double? score = games == 0 ? null : (wins + .5 * draws) / games;
            table[name] = new JsonObject
            {
                ["games"] = games, ["wins"] = wins, ["draws"] = draws, ["losses"] = games - wins - draws, ["score"] = score
            };
        }
        return table;
    }

    public bool Run(bool writeReport)
    {
        string[] presets = All || RoundRobin ? [.. GameMatch.Presets.EnumerateObject().Select(p => p.Name)] : [Preset];
        var pairs = presets.SelectMany((p, i) => presets.Skip(i).Select(q => (p, q))).ToArray();
        if (RoundRobin)
            pairs = pairs.Where(pair => pair.p != pair.q)
                .SelectMany(pair => new[] { pair, (pair.q, pair.p) }).ToArray();
        if (Games < pairs.Length) throw new ArgumentException($"覆盖全部预构筑组合至少需要 {pairs.Length} 局");
        var reports = new JsonObject[pairs.Length];
        void Simulate(int i) => reports[i] = RunPair(pairs[i].p, pairs[i].q,
            Games / pairs.Length + (i < Games % pairs.Length ? 1 : 0));
        if (RoundRobin && !Verbose)
            Parallel.For(0, pairs.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, Simulate);
        else
            for (int i = 0; i < pairs.Length; ++i) Simulate(i);
        foreach (var r in reports)
        {
            var wins = r["wins"]!;
            GD.Print($"{r["p0"]} vs {r["p1"]} · {r["completedGames"]}/{r["games"]} 局 · 胜/负/平 {wins["0"]}/{wins["1"]}/{wins["draw"]}" +
                $" · 平均 {(double)r["avgRound"]!:F2} 回合 · p50={r["p50Round"]} · p90={r["p90Round"]}");
        }
        int incomplete = reports.Sum(r => r["incompleteGames"]!.GetValue<int>());
        if (!writeReport) return incomplete == 0;
        var report = All || RoundRobin ? new JsonObject { ["matchups"] = new JsonArray(reports) } : reports[0];
        if (RoundRobin)
        {
            // The bundle fingerprint covers the cards, but not preset order or copies.
            report["presets"] = JsonNode.Parse(GameMatch.Presets.GetRawText());
            var table = Standings(presets, reports);
            report["standings"] = table;
            foreach (var (name, row) in table)
                GD.Print($"{name} · {row!["games"]} 局 · 胜/负/平 {row["wins"]}/{row["losses"]}/{row["draws"]} · 得分率 {(double?)row["score"]:P1}");
        }
        report["games"] = Games;
        report["seed"] = Seed;
        report["maxSteps"] = MaxSteps;
        report["initiative"] = Initiative;
        report["bot0"] = Bot0;
        report["bot1"] = Bot1;
        report["bundleId"] = GameMatch.BundleId;
        report["completedGames"] = Games - incomplete;
        report["incompleteGames"] = incomplete;
        string directory = ProjectSettings.GlobalizePath("user://reports/sim");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "latest.json");
        File.WriteAllText(path, report.ToJsonString(new() { WriteIndented = true }));
        GD.Print($"SIM_REPORT {path}");
        if (incomplete != 0) GD.PrintErr($"有 {incomplete} 局在 {MaxSteps} 步内未结束");
        return incomplete == 0;
    }

    public static void Replay(JsonObject record, bool verbose)
    {
        var game = Recording.Replay(record, (state, intent, events) =>
        {
            if (verbose && intent != null) GD.Print($"[{state.Seq}] {intent.ToJsonString()} {events.ToJsonString()}");
        });
        GD.Print($"REPLAY_OK seed={record["seed"]} winner={game.Winner} round={game.Round} seq={game.Seq}");
    }
}
