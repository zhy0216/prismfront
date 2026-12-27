using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Deterministic duration of the blocking effects in a single event batch.
/// Both the host clock and the renderer use this schedule, even for queued spells.</summary>
internal sealed class BattleTimeline
{
    internal const float StrikeContact = .19f, StrikeSpan = .39f, ManaFlight = .32f, ManaStagger = .05f;
    internal static float ManaTravel(int crystals) => ManaFlight + ManaStagger * (crystals - 1);

    internal sealed record Beat(JsonObject Event, string Kind, int Id, int Source, float Begin, float Span, int Via)
    {
        public float End => Begin + Span;
    }

    public List<Beat> Beats { get; } = [];
    public float Duration { get; private set; }
    public int DurationMs => (int)MathF.Ceiling(Duration * 1000);
    public float PreRoundAt { get; private set; } = float.PositiveInfinity;
    public float AfterCombatAt { get; private set; } = float.PositiveInfinity;
    public bool Combat { get; private set; }
    public JsonObject? Replacement { get; private set; }

    public static bool IsImpact(string kind) => kind is "damaged" or "healed" or "buffed" or "skill_refreshed" or "skill_cooled"
        or "silenced" or "purified" or "stunned" or "destroyed" or "shield_broken" or "armor_absorbed";

    // The UI can also play legacy recordings with synthetic card IDs.
    public static BattleTimeline Plan(JsonArray events, int caster = 0, Func<string, bool>? isSpell = null)
    {
        var timeline = new BattleTimeline();
        var beats = timeline.Beats;
        // A manual devour arrives in a separate response, after the minion is already in play.
        var replacement = events.OfType<JsonObject>().FirstOrDefault(e =>
            (string?)e["name"] == "destroyed" && (string?)e["reason"] is "replace" or "devour" &&
            events.Any(s => (string?)s!["name"] == "unit_summoned" && (int?)s["target"] == (int?)e["source"]));
        timeline.Replacement = replacement;
        float strike = 0, impact = 0, reveal = 0, draw = 0, afterCombat = 0;
        bool beforeStrikes = false, quickWave = false;
        int attacker = 0, defender = 0, chainCaster = 0;
        Beat? previousLink = null;
        foreach (var e in events.OfType<JsonObject>())
        {
            string kind = (string)e["name"]!;
            int id = (int?)(kind == "crystal_gained" ? e["player"] : e["target"]) ?? 0;
            int source = (int?)e["source"] ?? 0;
            Beat Add(float begin, float span, string? effect = null, int? from = null, int via = 0)
            {
                var beat = new Beat(e, effect ?? kind, id, from ?? source, begin, span, via);
                beats.Add(beat);
                timeline.Duration = Math.Max(timeline.Duration, beat.End);
                return beat;
            }

            switch (kind)
            {
                case "combat_began":
                    timeline.Combat = beforeStrikes = true;
                    break;
                case "star_fell":
                    // Falling stars originate in the sky even if the caster
                    // has left play. The streak is the projectile for this hit.
                    reveal = impact = Add(timeline.Duration, .38f, via: (int)e["owner"]!).End;
                    attacker = source;
                    defender = id;
                    break;
                case "combat_ended":
                case "duel_ended":
                    // A post-combat summon can occupy a slot just vacated by a casualty.
                    afterCombat = timeline.AfterCombatAt = timeline.Duration;
                    draw = 0;
                    break;
                case "skill_used":
                    var hero = GameMatch.Definitions[(string)e["cardId"]!];
                    caster = source;
                    if (hero.Active?.Play.Actions.Any(a => a is EffectAction.ChainHit) == true)
                        chainCaster = caster;
                    Add(0, .78f);
                    reveal = impact = .16f;
                    break;
                case "skill_triggered":
                    // A spell can move a unit before a passive such as Embers fires.
                    if (strike == 0 && beats.FindLast(c => c.Kind == "unit_moved") is { } movement)
                        impact = Math.Max(impact, movement.End);
                    // Simultaneous hits can invoke the same passive several times.
                    float begin = Math.Max(afterCombat, Math.Max(impact, reveal));
                    if (!beats.Any(c => c.Kind == kind && c.Source == source && c.End > begin))
                        Add(begin, .58f);
                    break;
                case "struck":
                    bool fast = (bool?)e["quickstrike"] == true;
                    if (beforeStrikes || quickWave && !fast)
                    {
                        strike = Math.Max(.12f, timeline.Duration);
                        beforeStrikes = false;
                    }
                    else if (strike == 0) strike = reveal;
                    quickWave = fast;
                    foreach (var move in beats)
                        if (move.Kind == "unit_moved" && (move.Id == source || move.Id == id))
                            strike = Math.Max(strike, move.End);
                    Add(strike, StrikeSpan);
                    impact = strike + StrikeContact;
                    strike += .085f;
                    (attacker, defender) = (source, id);
                    break;
                case "purified":
                    Add(0, .58f);
                    break;
                case "destroyed" when e == replacement:
                    // Shatter the old minion in place before the new one lands in the same lane.
                    Add(0, .50f);
                    reveal = .34f;
                    break;
                case "shield_broken":
                case "armor_absorbed":
                case "damaged":
                case "healed":
                case "buffed":
                case "skill_refreshed":
                case "skill_cooled":
                case "silenced":
                case "stunned":
                case "destroyed":
                    float hit = Math.Max(impact, afterCombat);
                    if (source == id && kind == "buffed" && beats.FindLast(c => c.Kind == "unit_moved" && c.Id == id) is { } dash)
                        hit = Math.Max(hit, dash.End);
                    if (e["overflowFrom"] is { } via)
                        hit = Add(impact, .24f, "overflow", (int)via).End;
                    else if (source > 0 && source != id && (source != attacker || id != defender))
                    {
                        // All reactions fly together after the last strike. A heal
                        // and a buff from the same source share one projectile.
                        float start = Math.Max(afterCombat, strike > 0 ? impact + .04f : reveal);
                        if (beats.FindLast(c => c.Kind == "skill_triggered" && c.Source == source) is { } trigger)
                            start = Math.Max(start, trigger.Begin + .06f);
                        // Post-spell damage uses the new position of both the
                        // caster and its target, after a swap or displacement.
                        if (strike == 0 && kind is "damaged" or "armor_absorbed" or "shield_broken")
                            foreach (var move in beats)
                                if (move.Kind == "unit_moved" && (move.Id == source || move.Id == id))
                                    start = Math.Max(start, move.End);
                        // A later reaction from the same hero can target the same
                        // unit again. Only reuse a bolt from the current wave.
                        var bolt = beats.FindLast(c => c.Kind == "bolt" && c.Id == id && c.Source == source && c.Begin >= start);
                        if (bolt == null)
                        {
                            // Follow the actual chain, including blocked hits. Keep the hero
                            // as Source so armor and damage share one link and one sound.
                            bolt = source == chainCaster && previousLink != null
                                ? Add(previousLink.End, .105f, "bolt", via: previousLink.Id)
                                : Add(start, .25f, "bolt");
                            if (source == chainCaster) previousLink = bolt;
                        }
                        hit = bolt.End;
                        if (strike == 0) impact = Math.Max(impact, hit);
                    }
                    Add(hit, .58f);
                    // The rest of a partially blocked strike lands at the same instant.
                    if (kind != "armor_absorbed") attacker = defender = 0;
                    break;
                case "hero_died":
                case "unit_died":
                    Add(Math.Max(impact, beats.FindLast(c => c.Id == id && IsImpact(c.Kind))?.Begin ?? 0) + .15f,
                        kind == "hero_died" ? .56f : .41f);
                    break;
                case "unit_bounced":
                    Add(Math.Max(impact, reveal), .56f);
                    break;
                case "unit_removed":
                    reveal = Add(Math.Max(impact, reveal), .4f, "unit_bounced").End;
                    break;
                case "unit_transformed":
                    reveal = Add(Math.Max(impact, reveal), .31f).Begin + .16f;
                    break;
                case "hero_deployed":
                case "unit_summoned":
                    reveal = Math.Max(reveal, afterCombat);
                    // A recalled hero, a ferried minion or a sprout can arrive in a vacated slot.
                    if (beats.FindLast(c => c.Kind == "unit_bounced" && (int?)c.Event["player"] == (int?)e["player"] &&
                        (int?)c.Event["slot"] == (int?)e["slot"]) is { } departure)
                        reveal = Math.Max(reveal, departure.Begin + .28f);
                    Add(reveal, .43f);
                    reveal += kind == "hero_deployed" ? .07f : .29f;
                    if ((int?)replacement?["source"] == id) impact = reveal;
                    break;
                case "unit_moved":
                    Add(Math.Max(impact, reveal), .36f, from: caster);
                    break;
                case "unit_recruited":
                    Add(Math.Max(impact, reveal) + .15f, .46f, "unit_moved");
                    break;
                case "direction_changed":
                    Add(reveal, .36f);
                    break;
                case "crystal_gained" when source > 0 && (int?)e["amount"] is > 0 and int gained:
                    Add(Math.Max(impact, reveal), ManaTravel(gained) + .20f);
                    break;
                case "card_drawn":
                    Add(Math.Max(afterCombat, Math.Max(impact + .26f, reveal)) + draw, .42f, from: (int?)e["player"]);
                    draw += .07f;
                    break;
                case "round_began":
                    // The same packet already includes the next hand and mana.
                    // Finish every survivor's effect before revealing that round.
                    impact = reveal = timeline.Duration;
                    strike = draw = afterCombat = 0;
                    attacker = defender = 0;
                    Add(impact, .56f);
                    break;
                case "pre_round":
                    // Wait for the reveal, or for the previous battle and draw if no one deployed.
                    // An empty window adds no animation or delay.
                    timeline.PreRoundAt = reveal = impact = timeline.Duration;
                    strike = draw = 0;
                    attacker = defender = 0;
                    break;
                case "action_taken" when (string?)e["skill"] == "initiative":
                    Add(0, .38f, "initiative", (int)e["player"]!);
                    break;
                case "card_played":
                    string card = (string)e["cardId"]!;
                    if (isSpell?.Invoke(card) ?? GameMatch.Definitions[card].Kind == "spell")
                    {
                        caster = id;
                        Add(0, .51f);
                        reveal = .28f;
                    }
                    break;
            }
        }
        return timeline;
    }
}
