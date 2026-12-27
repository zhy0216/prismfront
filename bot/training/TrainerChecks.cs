using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront.Bot.Training;

internal static class TrainerChecks
{
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
    }

    private static void CheckHandFeatures()
    {
        var game = new GameMatch();
        for (int seat = 0; seat < 2; ++seat)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "Deploy both sides");
        foreach (int card in game.Zones["p0:hand"].ToArray()) game.Move(card, "graveyard");
        foreach (string key in new[] { "PF1_R45", "PF1_R47", "PF1_B02" }) game.Create(0, key, "hand");
        game.Players[0].Crystals = game.Players[0].CrystalCap = 6;
        const int n = HandFeatures.Size;
        float[] Capture(int seat) =>
            ValueTraining.Capture(game.View(seat), new() { ["t"] = "pass" }, seat, n).Input;
        var mine = Capture(0);
        var theirs = Capture(1);
        Check(mine[HandFeatures.Hand] == 1 && mine[HandFeatures.Hand + 1] == 2 && mine[HandFeatures.Hand + 7] == 6 && mine[HandFeatures.Hand + 12] == 0 &&
            mine[(n + HandFeatures.Hand)..].All(value => value == 0) && theirs[HandFeatures.Hand..n].All(value => value == 0) &&
            theirs[n + HandFeatures.Hand] == 1, "Only one observer's hand contributes, and the locked blue card cannot be used");
        int draw = game.Zones["p1:deck"][0];
        game.Move(game.Zones["p1:hand"][0], "deck");
        game.Move(draw, "hand");
        Check(mine.SequenceEqual(Capture(0)), "Changing the hidden hand leaves the observation unchanged");
        PositionFeatures.Close(mine);
        Check(mine[HandFeatures.Before..HandFeatures.After].All(value => value == 0) && mine[HandFeatures.Hand..HandFeatures.NextHand].All(value => value == 0) &&
            mine[HandFeatures.NextHand] == 1 && mine[(n + HandFeatures.Hand)..].All(value => value == 0),
            "End features retain only our next-round hand information");

        const int size = PositionFeatures.Size;
        var weights = new float[2 * size];
        weights[0] = 1; weights[size] = 2;
        var source = new ValueNetwork([weights], [1], [1]);
        var larger = ValueTraining.Extend(source);
        var board = new float[2 * n];
        board[0] = 1; board[n] = 5; board[HandFeatures.Hand] = 17; board[n + HandFeatures.NextHand] = 8;
        Check(larger.Size == n && source.Size == size && ReferenceEquals(larger, ValueTraining.Extend(larger)) &&
            source.Score([.. board[..size], .. board[n..(n + size)]]) == larger.Score(board) &&
            larger.Score(board) == -larger.Score([.. board[n..], .. board[..n]]),
            "Extending a checkpoint preserves both perspectives and starts new weights at zero");
        var withHand = new ValueNetwork([new float[2 * n]], [2], [.5f]);
        withHand.Weights[0][HandFeatures.Hand] = 1;
        var mixed = ValueTraining.Combine(new(source, source), new(withHand, larger), .25);
        Check(mixed.Active.Score(board) == .75 * larger.Score(board) + .25 * withHand.Score(board) &&
            mixed.End.Score(board) == larger.Score(board) && mixed.Active.Size == n &&
            !ReferenceEquals(mixed.Active.Weights[1], withHand.Weights[0]),
            "Combine both networks with independent copies and preserve the extended hand features");
        var wide = new ValueNetwork(Enumerable.Repeat(weights, ValueNetwork.MaxUnits).ToArray(),
            new float[ValueNetwork.MaxUnits], new float[ValueNetwork.MaxUnits]);
        try
        {
            ValueTraining.Combine(new(source, wide), new(source, source), .5);
            throw new InvalidOperationException("Accepted an oversized end network.");
        }
        catch (InvalidDataException) { }
    }

    private static void CheckTargets()
    {
        const int size = HandFeatures.Size;
        ValueNetwork Predictor(float sign)
        {
            float[] weights = new float[2 * size];
            weights[PositionFeatures.Deck] = sign * MathF.Log(3);
            weights[HandFeatures.Hand] = 8;
            weights[HandFeatures.NextHand] = 8;
            return new([weights], [2], [1]);
        }
        var teacher = new PositionModel(Predictor(1), Predictor(-1));
        var frames = Enumerable.Range(0, 3).Select(i => new ValueTraining.Frame(new float[2 * size], i == 2))
            .ToArray();
        frames[1].Input[PositionFeatures.Deck] = frames[2].Input[PositionFeatures.Deck] = 1;
        frames[1].Input[size + HandFeatures.Hand] = 1;
        frames[2].Input[HandFeatures.NextHand] = 1;
        frames[2].Input[0] = 12;
        var labels = ValueTraining.Targets(frames, 1, teacher, .5, false);
        Check(Math.Abs(labels[0] - .6875) < .00001 && Math.Abs(labels[1] - .625) < .00001 && labels[2] == 1,
            "A return blends downstream active and closing predictions with the final result");
        Check(frames[1].Input[size + HandFeatures.Hand] == 1 && frames[2].Input[HandFeatures.NextHand] == 1 && frames[2].Input[0] == 12,
            "Masking future private cards and closing combat never mutate the training inputs");
        Check(ValueTraining.Targets(frames, 0, teacher, 0, true).All(x => x == 0) &&
            ValueTraining.Targets(frames, .5f, null, 1, false).All(x => x == .5f),
            "Held-out games and outcome-only training use exact results");
        var single = ValueTraining.Targets([frames[1]], 0, teacher, 0, false);
        Check(single is [0] && ValueTraining.Targets([], 1, teacher, 0, false).Length == 0,
            "Bootstrapping cannot cross a game boundary");
    }

    private static void CheckTowers()
    {
        string[] a = DraftPlan.Heroes[..3], b = DraftPlan.Heroes[3..6], c = DraftPlan.Heroes[6..9];
        string Pick(DraftPlan plan, string[] allies, string[] rivals)
        {
            var draft = new JsonObject { ["picks"] = JsonSerializer.SerializeToNode(new[] { allies, rivals }) };
            var view = new JsonObject { ["draft"] = draft };
            var legal = new JsonObject { ["player"] = 0, ["draftSetup"] = new JsonArray("shift", "purify") };
            return (string)plan.Choose(view, legal, null, default)["towerSkill"]!;
        }

        // Keep the opponent and both rosters fixed within each comparison.
        var plan = TeamTraining.Fit([
            new(a, c, 1, "shift", "shift"), new(a, c, 0, "purify", "shift"),
            new(b, c, 0, "shift", "shift"), new(b, c, 1, "purify", "shift")
        ], default);
        Check(Pick(plan, a, c) == "shift" && Pick(plan, b, c) == "purify",
            "Choose different towers for different allied teams");
        var versus = TeamTraining.Fit([
            new(c, a, 1, "shift", "shift"), new(c, a, 0, "purify", "shift"),
            new(c, b, 0, "shift", "shift"), new(c, b, 1, "purify", "shift")
        ], default);
        Check(Pick(versus, c, a) == "shift" && Pick(versus, c, b) == "purify" &&
            Pick(versus with { Tower = null }, c, b) == versus.TowerSkill,
            "Use only the public opposing picks and preserve fixed tower profiles");
    }

    private static void CheckSampleCache()
    {
        var folder = Directory.CreateTempSubdirectory("prismfront-value-");
        try
        {
            const int seed = 257731, size = HandFeatures.Size;
            var policy = BotProfile.Original;
            var first = new Arena(2, default, folder.FullName);
            var saved = new List<Trajectory>();
            first.Observe(policy, seed, 2, size, (_, frames, score) => saved.Add(new(frames, score)));
            var second = new Arena(1, default, folder.FullName);
            second.Observe(policy, seed, 2, size, (i, frames, score) =>
            {
                var original = saved[i];
                Check(score == original.Outcome && frames.Count == original.Frames.Count &&
                    frames.Zip(original.Frames).All(pair => pair.First.Closes == pair.Second.Closes &&
                        pair.First.Input.SequenceEqual(pair.Second.Input)), "Restore every frame in seed order");
            });
            Check(saved.Count == 2 && first.Games == 2 && first.ReusedGames == 0 &&
                second.Games == 0 && second.ReusedGames == 2, "Only count each newly played game once");
            void Reject(BotProfile profile, int start, int width)
            {
                try { new SampleCache(folder.FullName, profile, start, width).Read(0, 2); }
                catch (InvalidDataException) { return; }
                throw new InvalidOperationException("Reused incompatible self-play data.");
            }
            Reject(policy with { Planning = new() }, seed, size);
            Reject(policy, seed + 1, size);
            Reject(policy, seed, PositionFeatures.Size);
        }
        finally { folder.Delete(recursive: true); }
    }

    public static void Run()
    {
        CheckHandFeatures();
        CheckTargets();
        CheckTowers();
        CheckSampleCache();
        static BotProfile RoundTrip(BotProfile model)
        {
            using var stream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(model, BotProfile.Json));
            return BotProfile.Read(stream);
        }
        static void Reject(BotProfile bad)
        {
            try { RoundTrip(bad); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Accepted an invalid profile.");
        }

        var original = BotProfile.Original;
        var baseline = original.Fingerprint();
        var current = BotProfile.Current;
        Check(RoundTrip(current).Fingerprint() == RankedBot.ProfileId, "Packaged profile round trip");
        var planner = RoundTrip(original with { Planning = new() });
        Check(planner.Planning != null && planner.Fingerprint() != baseline, "Keep the planning profile separate");
        Reject(original with { Planning = new(Blend: 1.2) });
        var sampling = RoundTrip(original with { Planning = new(Continuation: new()) });
        Check(sampling.Planning?.Continuation == new Continuations() && sampling.Fingerprint() != planner.Fingerprint(),
            "Continuation settings survive serialization and identify a distinct policy");
        Reject(original with { Planning = new(Continuation: new(Samples: 9)) });
        Reject(original with { Planning = new(Continuation: new(FinishWidth: -1)) });
        Reject(original with { Planning = new(Continuation: new(Weight: 1.01)) });
        var resources = new ResourceWeights(Pass: .8, Board: .2, Defeat: 7.5, Shift: .6, Counter: 1.1,
            Last: 1.25, Saving: .35);
        var saving = RoundTrip(sampling with { Planning = sampling.Planning! with { Resources = resources } });
        Check(saving.Planning?.Resources == resources && saving.Fingerprint() != sampling.Fingerprint() &&
            sampling.Planning?.Resources == null, "Optional resource weights preserve the original policy");
        Reject(original with { Planning = new(Resources: resources with { Last = -1 }) });
        Reject(original with { Planning = new(Resources: resources with { Counter = 21 }) });
        Check(resources.Commitment(0, true, true, true, false) == 0 &&
            resources.Commitment(3, true, true, true, true) == 0,
            "Spend freely against an exhausted opponent or to force a lethal response");
        Check(resources.Commitment(2, true, true, true, false) == resources.Shift + resources.Counter + resources.Last &&
            resources.Commitment(1, false, true, false, false) == resources.Shift / 2 &&
            resources.Commitment(1, true, false, true, false) == resources.Last,
            "Reserve a tower response and a final crystal independently");
        var unseen = new Dictionary<string, int> { ["A"] = 2, ["B"] = 1, ["C"] = 2 };
        var draws = Continuations.Draws(unseen, 5).ToArray();
        Check(draws.Length == 5 && draws.All(hand => string.Concat(hand.Order()) == "AABCC") &&
            draws.Select(hand => string.Concat(hand)).Distinct().Count() > 1 &&
            draws.Zip(Continuations.Draws(unseen, 5)).All(pair => pair.First.SequenceEqual(pair.Second)),
            "Contenders use reproducible, independent permutations with the public copy counts");
        draws[0][0] = "modified";
        Check(draws.Skip(1).All(hand => !hand.Contains("modified")) && unseen.Values.Sum() == 5,
            "A simulated play never consumes a card in another sample");
        var invalid = new ValueNetwork([[1, 2]], [1], [1]);
        Reject(original with { Planning = new(Model: new(invalid, invalid)) });
        const int size = PositionFeatures.Size;
        var sample = new float[2 * size];
        sample[0] = 1; sample[PositionFeatures.Priority] = 1;
        var network = new ValueNetwork([sample], [0], [1]);
        var extended = ValueTraining.Extend(network);
        Reject(original with { Planning = new(Model: new(network, extended)) });
        var mixedWidth = new ValueNetwork([sample, extended.Weights[0]], [0, 0], [1, 1]);
        Reject(original with { Planning = new(Model: new(mixedWidth, mixedWidth)) });
        RankedBotScenarios.Run(RoundTrip(original with { Planning = new(Blend: 0, Model: new(extended, extended)) }));
        var trained = RoundTrip(original with { Planning = new(Model: new(network, network)) });
        var loadedNetwork = trained.Planning!.Model!.Active;
        Check(loadedNetwork.Score(sample) > 0 &&
            loadedNetwork.Score(sample) == -loadedNetwork.Score([.. sample[size..], .. sample[..size]]),
            "Seat reversal negates the learned position value after profile round trip");
        // The old network has one unit, a non-zero training mean, and an
        // initiative weight which is absent from all training positions.
        var resume = new ValueTraining.Buffer(4, new Random(13));
        var frame = new float[2 * size];
        frame[0] = 5;
        frame[size] = 1;
        resume.Add([.. frame], 0, false);
        frame[PositionFeatures.Priority] = 1;
        resume.Add([.. frame], 1, true);
        var before = loadedNetwork.Score(frame);
        ValueTraining.FitReport? fit = null;
        var retained = resume.Fit("resume", loadedNetwork, 1, default, row => fit = row);
        Check(fit is { BestEpoch: 0, StartingLoss: double loss } &&
            Math.Abs(loss - Math.Log(1 + Math.Exp(-before))) < 1e-6 &&
            fit.ValidationLoss.Single() > loss && ReferenceEquals(retained, loadedNetwork) &&
            loadedNetwork.Score(frame) == before, "Resuming preserves a stronger checkpoint and its original weights");
        var improve = new ValueTraining.Buffer(4, new Random(13));
        improve.Add([.. frame], 1, false);
        improve.Add([.. frame], 1, true);
        var updated = improve.Fit("resume", loadedNetwork, 1, default, row => fit = row);
        Check(fit is { BestEpoch: 1 } && updated.Weights.Length == 1 && updated.Score(frame) > before &&
            loadedNetwork.Score(frame) == before, "An improved checkpoint keeps the learned network width");
        sample[PositionFeatures.Deck] = 12; sample[size + 30] = 6; sample[size + PositionFeatures.After + 30] = 6;
        PositionFeatures.Close(sample);
        Check(sample[PositionFeatures.Priority] == 0 && sample[size + PositionFeatures.Priority] == 1 && sample[PositionFeatures.Deck] == 12 &&
            sample[size + 30] == 0 && sample[size + PositionFeatures.After + 30] == 0,
            "After passing twice only the next priority and remaining resources carry over");
        Check(Planning.Missing(10, 0, 3) == 1 && Planning.Missing(10, 8, 3) == 0 &&
            Math.Abs(Planning.Missing(10, 2, 3) - 21.0 / 45) < 1e-12 &&
            Math.Abs(Planning.Missing(10, 2, 1) * Planning.Missing(9, 2, 2) - 21.0 / 45) < 1e-12,
            "Reply probabilities condition on absent card types without replacement");
        RankedBotScenarios.Run(planner);
        RankedBotScenarios.Run(sampling);
        Reject(current with { Bundle = "other" });
        Reject(current with { Rules = current.Rules + 1 });
        Reject(current with { Schema = -1 });
        Reject(current with { Weights = current.Weights with { Response = 1.01 } });
        Reject(current with { Decks = [] });
        Reject(current with { Draft = [] });
        var heroes = GameMatch.HeroColors.Keys.ToArray();
        Reject(current with { Decks = heroes.Skip(2).Take(Lineups.Count).Select(id =>
            new BotDeck(GameMatch.BuildDeck(heroes[0], heroes[1], id), GameMatch.DefaultTowerSkill)).ToArray() });
        var first = current.Decks[0];
        foreach (var bad in new[] { first with { TowerSkill = "unknown" }, first with { Cards = [.. first.Cards.Skip(1)] },
            first with { Cards = Enumerable.Repeat(first.Cards[0], GameMatch.DeckSize).ToArray() }, current.Decks[1] })
            Reject(current with { Decks = [bad, .. current.Decks.Skip(1)] });
        var selected = Lineups.Pick(new Random(42));
        selected.Cards[0] = "mutated";
        Check(current.Fingerprint() == RankedBot.ProfileId, "A caller cannot change the running deck pool");

        var decks = DeckSearch.Breed(new Random(7), original.Decks, 128);
        var repeated = DeckSearch.Breed(new Random(7), original.Decks, 128);
        Check(decks.Select(DeckSearch.Key).SequenceEqual(repeated.Select(DeckSearch.Key)), "Deterministic deck generation");
        Check(decks.Select(DeckSearch.Key).Distinct().Count() == decks.Length, "No duplicate candidates");
        // Give three heroes missing from every starting deck an unambiguous
        // advantage. Guided proposals should try them together and still explore.
        var leaders = heroes.Except(original.Decks.SelectMany(d => GameMatch.DeckHeroes(d.Cards)))
            .Take(GameMatch.HeroesPerDeck).ToHashSet();
        var guidedProfile = original with { Draft = heroes.ToDictionary(id => id, id => leaders.Contains(id) ? 8d : 0d) };
        var guideId = guidedProfile.Fingerprint();
        BotDeck[] Guided() => DeckSearch.Breed(new Random(7), original.Decks, 128, prior: guidedProfile);
        var guided = Guided();
        Check(guided.Select(DeckSearch.Key).SequenceEqual(Guided().Select(DeckSearch.Key)), "Deterministic guided search");
        Check(guided.Select(DeckSearch.Key).Distinct().Count() == decks.Length, "Distinct guided proposals");
        int matches = guided.Skip(original.Decks.Length).Count(d => leaders.SetEquals(GameMatch.DeckHeroes(d.Cards)));
        Check(matches > 0 && matches < 128, "Use learned draft priorities without replacing other mutations");
        Check(guideId == guidedProfile.Fingerprint(), "Guided search keeps the starting profile intact");
        foreach (var deck in decks.Concat(guided))
        {
            GameMatch.ValidateDeck(deck.Cards);
            GameMatch.DeckTowerSkill(deck.TowerSkill);
        }
        Check(original.Fingerprint() == baseline, "Mutation must not change parents");
        var favoured = GameMatch.DeckHeroes(decks[0].Cards)[0];
        var scores = decks.Select(d => new Results(0, 0, 0,
            GameMatch.DeckHeroes(d.Cards).Contains(favoured) ? .9 : .4, 0)).ToArray();
        var pool = DeckSearch.SelectPool(decks, scores).Select(i => decks[i]).ToArray();
        (original with { Decks = pool }).Validate();
        Check(pool.SelectMany(d => GameMatch.DeckHeroes(d.Cards)).GroupBy(x => x).Max(g => g.Count()) <= 3,
            "the strongest hero cannot appear in every lineup");
        Check(pool.SelectMany(d => GameMatch.DeckHeroes(d.Cards)).Distinct().Count() >= 10,
            "the pool retains the original lineups' hero variety");
        var eligible = DeckSearch.Replacement(original.Decks, 4);
        Check(eligible(original.Decks[4]) && !eligible(original.Decks[0]), "Keep the other four lineups distinct");
        var replacements = DeckSearch.Breed(new Random(321), [original.Decks[4]], 24, eligible);
        Check(replacements.Length == 25 && replacements.All(eligible), "Breed only legal replacements");
        foreach (var replacement in replacements)
        {
            BotDeck[] changed = [.. original.Decks.Take(4), replacement];
            (original with { Decks = changed }).Validate();
            Check(changed.SelectMany(d => GameMatch.DeckHeroes(d.Cards)).Distinct().Count() >= 10,
                "Single-deck tuning preserves hero coverage");
        }
        Check(original.Fingerprint() == baseline, "Single-deck tuning leaves the input profile intact");
        var candidates = StrategySearch.Breed(new Random(42), [original.Weights], 10, 0);
        foreach (var w in candidates) w.Validate();
        Check(candidates.Distinct().Count() == 10, "Distinct policies");
        var filtered = StrategySearch.Breed(new Random(42), [original.Weights], 2, 0, w => w != candidates[0]);
        Check(filtered.SequenceEqual(candidates.Skip(1).Take(2)), "Rejected candidates are replaced before scoring");
        var none = StrategySearch.Breed(new Random(42), [original.Weights], 2, 0, _ => false);
        Check(none.SequenceEqual([original.Weights]), "Parents survive if no eligible mutation can be found");
        var draft = new GameMatch(seedValue: 3208, draft: true);
        var legal = draft.Legal(0);
        var ratings = heroes.ToDictionary(id => id, _ => 0d);
        foreach (var offer in legal["draft"]!.AsArray())
        {
            string hero = (string)offer!;
            ratings[hero] = 8;
            var loaded = RoundTrip(original with { Draft = ratings });
            var move = new RankedBot(7, loaded).Choose(draft.View(0), legal);
            Check((string?)move["hero"] == hero, "Ranked drafts honour the learned priorities");
            ratings[hero] = 0;
        }
        ratings[heroes[0]] = 10;
        Reject(current with { Draft = ratings });
        var picks = new Arena(2, default).Explore(original, 6007, 3);
        Check(picks.All(p => p.First.Length == 3 && p.Second.Length == 3 &&
            p.First.Concat(p.Second).Distinct().Count() == 6), "Explore complete legal drafts");
        var winner = picks[0].First;
        var loser = picks[0].Second;
        DraftGame[] examples = [new(winner, loser, 1), new(loser, winner, 0)];
        var prior = heroes.ToDictionary(id => id, _ => 4d);
        var learned = DraftSearch.Fit(examples, prior);
        Check(winner.All(id => learned[id] > 4) && loser.All(id => learned[id] < 4) &&
            prior.Values.All(value => value == 4), "Results train hero ratings independently of starting seat");
        var tied = DraftSearch.Fit([new(winner, loser, .5)], prior);
        Check(tied.Values.All(value => value == 4), "A drawn game between equal teams is neutral");
        var teams = TeamTraining.Fit([new(winner, loser, 1, "purify", "shift"),
            new(loser, winner, 0, "shift", "purify")], default);
        var learnedTeam = RoundTrip(original with { Selection = teams });
        Check(teams.TowerSkill == "purify" && teams.Ratings.Where(r => winner.Contains(r.Hero)).All(r => r.Strength > 0)
            && learnedTeam.Fingerprint() != baseline, "Train lineup and tower preferences across both seats");
        var practice = new Arena(2, default).Explore(original, 7102, 4, true, learnedTeam);
        Check(practice.Select(g => g.Learner).SequenceEqual(new int?[] { 0, 1, null, null }) &&
            practice[0].SecondTower == "purify" && practice[1].FirstTower == "purify" &&
            practice.All(g => g.First.Concat(g.Second).Distinct().Count() == 6),
            "Keep the opponent's setup during swapped practice and collect complete teams");
        var specialist = TeamTraining.Fit([
            new(winner, loser, 1, Learner: 0), new(loser, winner, 0, Learner: 1),
            new(winner, loser, 0, Learner: 1), new(loser, winner, 1, Learner: 0)
        ], default);
        Check(specialist.Ratings.Where(r => winner.Concat(loser).Contains(r.Hero)).All(r => r.Strength > r.Rival),
            "A hero's impact can differ between policies independently of seat");
        Reject(original with { Selection = teams with { Ratings = [.. teams.Ratings.Skip(1)] } });
        Reject(original with { Selection = teams with { Ratings = [
            teams.Ratings[0] with { Counters = [1] }, .. teams.Ratings.Skip(1)] } });
        var tower = teams.Tower!;
        foreach (var bad in new[] { tower with { Alternative = teams.TowerSkill }, tower with { Alternative = "unknown" },
            tower with { Bias = 9 }, tower with { Allies = [1] }, tower with { Rivals = [] } })
            Reject(original with { Selection = teams with { Tower = bad } });
        Reject(original with { Selection = teams with { Lookahead = -1 } });
        Reject(original with { Selection = teams with { Lookahead = 97 } });
        Reject(original with { Selection = teams with { Advantage = 1 } });
        Reject(original with { Selection = teams with { Lookahead = 48, Advantage = 9 } });
        var proposals = DeckSearch.Breed(new Random(54), original.Decks, 64, prior: learnedTeam);
        Check(proposals.Any(d => d.TowerSkill == teams.TowerSkill) && proposals.Select(DeckSearch.Key)
            .SequenceEqual(DeckSearch.Breed(new Random(54), original.Decks, 64, prior: learnedTeam).Select(DeckSearch.Key)),
            "Reuse the lineup model for reproducible constructed proposals without single-hero ratings");
        foreach (var proposal in proposals) GameMatch.ValidateDeck(proposal.Cards);
        var lookahead = RoundTrip(learnedTeam with { Selection = teams with { Lookahead = 12, Advantage = .9 } });
        Check(lookahead.Selection is { Lookahead: 12, Advantage: .9 } &&
            RoundTrip(learnedTeam).Fingerprint() == learnedTeam.Fingerprint(), "Preserve the draft search settings");
        foreach (var draftProfile in new[] { learnedTeam, lookahead })
        foreach (int firstPlayer in new[] { 0, 1 })
        {
            var match = new GameMatch(seedValue: 4836, firstPlayer: firstPlayer, draft: true);
            while (match.Phase is "draft" or "draft_setup")
            {
                int actor = MatchBot.Actor(match);
                var view = match.View(actor);
                var offers = match.Legal(actor);
                var move = new RankedBot(2, draftProfile).Choose(view, offers);
                Check(JsonNode.DeepEquals(move, new RankedBot(798, draftProfile).Choose(view, offers)),
                    "Future draft samples cannot depend on the referee's random seed");
                if (match.Phase == "draft_setup")
                    Check((string?)move["towerSkill"] == "purify", "Use the learned tower");
                Check(match.Submit(actor, move).Ok, "Complete both sides of a legal simulated draft");
            }
            Check(match.Phase == "deploy", "Learned drafts reach deployment");
        }
        var challenges = new Duel[] {
            new(1403, original, original, decks[1], decks[2]),
            new(1404, original, original, null, null),
            new(1405, original with { Weights = candidates[0] }, original, decks[0], decks[0])
        };
        var a = new Arena(1, default).Play([challenges])[0];
        var b = new Arena(2, default).Play([challenges])[0];
        Check(a.SequenceEqual(b) && a[1].Score == .5, "Scheduling and first-player fairness");
        Check(Results.Count([new(2, 2)]).Passed == false, "A tiny trial cannot be promoted");
        Check(!Results.Count(Enumerable.Repeat(new Pair(2, 0), 100).ToArray()).Passed, "Ties keep the incumbent");
        Check(Results.Count(Enumerable.Repeat(new Pair(2, 1), 100).ToArray()).Passed, "Clear improvement is eligible");
        var mixed = Challenge.Count(Enumerable.Repeat(new Pair(2, 1), 100).ToArray(), Lineups.Count);
        Check(mixed.Overall == new Challenge.Record(100, 0, 100) && mixed.Overall.WinRate == .5 &&
            mixed.First.WinRate == 1 && mixed.Second.WinRate == 0 && !mixed.Overall.Reaches(90),
            "Draws stay in the denominator and never count toward the win target");
        Check(mixed.Opponents.Length == Lineups.Count && mixed.Opponents.All(r => r.Games == 40) &&
            mixed.Lineups.Length == Lineups.Count && mixed.Lineups.All(r => r.Games == 40),
            "Balance the complete grid against each frozen opponent");
        var rowTest = Challenge.Count([new(2, 2), new(0, 0), new(2, 2), new(0, 0)], 2);
        Check(rowTest.Lineups[0].Wins == 4 && rowTest.Lineups[1].Losses == 4 &&
            rowTest.Opponents.All(r => r.Wins == 2 && r.Losses == 2),
            "Distinguish each challenger's result from the opponent grouping");
        Check(new Challenge.Record(180, 9, 11).Reaches(90) && !new Challenge.Record(179, 0, 21).Reaches(90) &&
            !new Challenge.Record(18, 1, 1).Reaches(90), "Apply the minimum sample and unrounded percentage");
    }
}
