using Prismfront;
using Prismfront.Bot;
using System.Diagnostics;
using System.Text.Json.Nodes;

int pairs = GameMatch.PresetNames.Length, start = 7301;
string[] formats = ["mirror", "draft", "ladder"];
string suite = args.ElementAtOrDefault(2) ?? "all";
if (args.Length > 4 || args.Length == 4 && args[3] != "--verbose" ||
    args.Length > 0 && (!int.TryParse(args[0], out pairs) || pairs <= 0) ||
    args.Length > 1 && !int.TryParse(args[1], out start) ||
    suite != "all" && !formats.Contains(suite))
{
    Console.Error.WriteLine("Usage: BotTests [pairs [firstSeed [all|mirror|draft|ladder [--verbose]]]]");
    return 2;
}

BotTests.Run((view, legal, seed) => new RankedBot(seed).Choose(view, legal));
RankedBotScenarios.Run();
Console.WriteLine("BOT_TACTICS_OK");

foreach (var format in formats)
{
    if (suite != "all" && format != suite) continue;
    int wins = 0, losses = 0, draws = 0;
    var times = new List<double>();
    var elapsed = Stopwatch.StartNew();
    Parallel.For(0, pairs, new ParallelOptions { MaxDegreeOfParallelism = 5 }, pair =>
    {
        var decisions = new List<double>();
        string preset = GameMatch.PresetNames[pair % GameMatch.PresetNames.Length];
        int seed = start + pair;
        int points = 0;
        for (int seat = 0; seat < 2; seat++)
        {
            // The same seed, starting seat, cards and draws. Swap controllers.
            var deck = format == "ladder" ? Lineups.Pick(new Random(seed)) : null;
            var game = new GameMatch(preset, seed, opponentPreset: preset, draft: format == "draft",
                deck: seat == 0 ? deck?.Cards : null, opponentDeck: seat == 1 ? deck?.Cards : null,
                towerSkill: seat == 0 && deck != null ? deck.TowerSkill : GameMatch.DefaultTowerSkill,
                opponentTowerSkill: seat == 1 ? deck?.TowerSkill : null);
            var bot = new RankedBot(seed);
            var rival = new MatchBot(seed: seed);
            while (game.Winner == null)
            {
                int actor = MatchBot.Actor(game);
                var view = game.View(actor);
                var legal = game.Legal(actor);
                long before = Stopwatch.GetTimestamp();
                JsonObject move;
                try { move = seat == actor ? bot.Choose(view, legal) : rival.Choose(view, legal); }
                catch (Exception ex) { throw new Exception($"{format} {preset} seed={seed} seat={seat} seq={game.Seq}", ex); }
                if (seat == actor) decisions.Add(Stopwatch.GetElapsedTime(before).TotalMilliseconds);
                var result = game.Submit(actor, move);
                if (!result.Ok || game.Seq >= 500)
                    throw new InvalidDataException($"{format} {preset} seed={seed} seat={seat} seq={game.Seq} {result.Reason} {move}");
            }
            if (game.Winner is not int winner) { Interlocked.Increment(ref draws); points++; }
            else if (winner == seat) { Interlocked.Increment(ref wins); points += 2; }
            else Interlocked.Increment(ref losses);
        }
        lock (times)
        {
            times.AddRange(decisions);
            if (args.Contains("--verbose")) Console.WriteLine($"{format} {preset} seed={seed} points={points}/4");
        }
    });
    times.Sort();
    Console.WriteLine($"{GameMatch.BundleId} {format} {wins}W {losses}L {draws}D " +
        $"score={(wins + .5 * draws) / (2 * pairs):P2} {times.Count} decisions " +
        $"p50={times[times.Count / 2]:F1}ms p95={times[(int)(times.Count * .95)]:F1}ms " +
        $"max={times[^1]:F1}ms elapsed={elapsed.Elapsed.TotalSeconds:F1}s");
}
return 0;
