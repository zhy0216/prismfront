namespace Prismfront;

internal sealed record PuzzleOffer(string Hero, string[] Hand, string[]? Deck = null);

// The lane owns any starting injury or stun. Draw numbers and the suggested
// option in the level data start at one, just like the numbers in the UI.
internal sealed record PuzzlePosition(int Lane, PuzzleOffer[] Offers, int Suggested,
    int[]? Draws = null, int? Health = null, bool Stunned = false)
{
    internal StoryUnit Place(int pick)
    {
        string hero = Offers[pick].Hero;
        int damage = Health is int hp ? GameMatch.Definitions[hero].Stats.Health - hp : 0;
        return new(hero, Lane, damage, Stunned: Stunned);
    }
}

internal sealed record HeroPuzzle(string Title, string Scene, StoryPuzzle Puzzle, string[] Hints,
    string Cover, string Brief, string Clue, PuzzlePosition[] Positions) : PuzzleLevel(Title, Scene, Puzzle, Hints)
{
    internal int[] SuggestedPicks => Positions.Select(p => p.Suggested - 1).ToArray();

    internal StoryUnit[] Formation(int[] picks) => Puzzle.Allies
        .Concat(Positions.Select((p, i) => picks[i] < 0 ? null : p.Place(picks[i])).OfType<StoryUnit>())
        .OrderBy(unit => unit.Lane).ToArray();

    // Build a new starting position for each attempt. In particular, a retry
    // or undo must use the cards that were actually chosen, in the same order.
    internal PuzzleLevel Assemble(int[] picks)
    {
        if (picks.Length != Positions.Length || Positions.Where((p, i) => (uint)picks[i] >= p.Offers.Length).Any())
            throw new ArgumentException("每个位置都要选择一名英雄", nameof(picks));
        var hand = new List<string>();
        var deck = new string[Positions.Sum(p => p.Draws?.Length ?? 0)];
        for (int i = 0; i < Positions.Length; ++i)
        {
            var position = Positions[i];
            var offer = position.Offers[picks[i]];
            hand.AddRange(offer.Hand);
            if (position.Draws is { } draws)
                for (int j = 0; j < draws.Length; ++j) deck[draws[j] - 1] = offer.Deck![j];
        }
        var board = Puzzle with { Allies = Formation(picks), Hand = hand.ToArray(), Deck = deck };
        return new(Title, Scene, board, Hints);
    }
}
