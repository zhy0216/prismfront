namespace Prismfront;

public sealed partial class GameMatch
{
    // Only a public preview between actions can be forked. Active prompts carry
    // continuations bound to their own match and must be reconstructed instead.
    internal GameMatch ForkPreview() => new(this);

    private GameMatch(GameMatch source)
    {
        if (source.ProjectedDeckCounts == null || source.PendingInput != null || source.Winner != null ||
            source.Phase != "actions" || source.EventLog.Count != 0)
            throw new InvalidOperationException("Expected a public board between actions.");
        Rules = source.Rules;
        Effects = new(this);
        _rng = new(0);
        Round = source.Round;
        Initiative = source.Initiative;
        Priority = source.Priority;
        Phase = source.Phase;
        Seq = source.Seq;
        FirstPasser = source.FirstPasser;
        ConsecutivePasses = source.ConsecutivePasses;
        if (source._stars != null) _stars = [.. source._stars];
        if (source.ProjectedGroup is { } group) ProjectedGroup = (group.Source, [.. group.Units]);
        _nextId = source._nextId;
        _nextOrder = source._nextOrder;
        ProjectedDeckCounts = [.. source.ProjectedDeckCounts];
        foreach (var (name, list) in source.Zones) Zones.Add(name, [.. list]);
        foreach (var (id, unit) in source.Entities) Entities.Add(id, unit.ForPreview());
        for (int side = 0; side < 2; side++)
        {
            Slots[side] = [.. source.Slots[side]];
            var player = source.Players[side];
            Players[side] = new(player.BaseId, player.TowerSkill)
            {
                Crystals = player.Crystals, CrystalCap = player.CrystalCap, Fatigue = player.Fatigue,
                TowerUses = player.TowerUses, QuickReady = player.QuickReady,
                RoundBuffs = player.RoundBuffs?.Select(b => b with { Recipients = [.. b.Recipients] }).ToList()
            };
        }
    }
}
