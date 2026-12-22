using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private const float StrikeContact = .19f, StrikeSpan = .39f, ManaFlight = .32f, ManaStagger = .05f;
    private static float ManaTravel(int crystals) => ManaFlight + ManaStagger * (crystals - 1);

    private sealed record Cue(string Kind, int Id, int Source, float Begin, float Span, int Amount, int Lane, string Label,
        Reinforcement? Summon = null, int Via = 0, Enchantment? Grant = null)
    {
        public float End => Begin + Span;
        public float ManaArrival => Begin + ManaTravel(Amount);
        public float Progress(float time) => Clamp((time - Begin) / Span);
        public bool Impact => Kind is "damaged" or "healed" or "buffed" or "skill_refreshed" or "skill_cooled" or "silenced"
            or "purified" or "stunned" or "destroyed" or "shield_broken" or "armor_absorbed";
    }
    private readonly List<Cue> _cues = [];
    private readonly PriorityQueue<Sound, float> _sounds = new();
    private float _elapsed, _duration, _preRoundAt;
    private bool _combat, _quick;
    private bool Busy => _elapsed < _duration;
    private bool RevealingDeployment => Busy && !ResolvingPreRound && (string?)_previous?.View["phase"] == "deploy";
    private bool ResolvingPreRound => Busy && _elapsed >= _preRoundAt;
    private bool ResolvingCombat => _combat && Busy && !_cues.Any(c => c.Kind == "round_began" && _elapsed >= c.Begin);
    private JsonNode? Before(int id) => _previous?.View["entities"]?[id.ToString()];

    private Sound? CueSound(Cue cue) => cue.Kind switch
    {
        "hero_deployed" => Sound.Deploy,
        "unit_summoned" => Sound.Summon,
        "unit_moved" or "unit_bounced" or "direction_changed" => Sound.Move,
        "card_played" or "skill_used" => Sound.Cast,
        "bolt" => Sound.Bolt,
        "struck" => Sound.Strike,
        "damaged" => (string?)Entity(cue.Id)?["cardId"] == "__base" ? Sound.Base : Sound.Hit,
        "shield_broken" or "armor_absorbed" => Sound.Shield,
        "healed" or "purified" => Sound.Heal,
        "initiative" => Sound.Cast,
        "buffed" or "skill_refreshed" or "skill_cooled" => cue.Label == CardKeywords.Feeble ? Sound.Curse : Sound.Buff,
        "silenced" or "stunned" or "destroyed" => Sound.Curse,
        "unit_died" => Sound.Death,
        "hero_died" => Sound.Return,
        "card_drawn" => Sound.Deal,
        "round_began" => Sound.Round,
        _ => null
    };

    // Drain even on the last frame of a batch. A handover freezes the same clock as the animation.
    private void PlayDueSounds()
    {
        while (_sounds.TryPeek(out var sound, out float begin) && begin <= _elapsed)
        {
            _sounds.Dequeue();
            _audio.Play(sound);
        }
    }

    // A snapshot already contains all damage. Reveal each hit when the beam lands.
    private int DisplayHealth(int id)
    {
        var entity = Entity(id);
        int hp = (int)entity["tags"]!["health"]! - (int)entity["damage"]!;
        if (Busy)
            foreach (var cue in _cues)
                if (cue.Id == id && cue.Kind == "damaged" && _elapsed < cue.Begin) hp += cue.Amount;
        return hp;
    }

    private static void AdjustDisplayedStats(JsonNode unit, UnitStats stats, int sign)
    {
        var tags = unit["tags"]!;
        tags["atk"] = (int)tags["atk"]! + sign * stats.Attack;
        tags["health"] = (int)tags["health"]! + sign * stats.Health;
        tags["armor"] = (int)tags["armor"]! + sign * stats.Armor;
        unit["armorLeft"] = (int)unit["armorLeft"]! + sign * stats.Armor;
    }

    private JsonNode DisplayUnit(int id)
    {
        // The previous snapshot may be from last round or show a hero in the fountain.
        // Undo pending pre-round hits and grants on the refreshed board. A unit
        // can gain armor and spend it again before the first player acts.
        if (Busy && _preRoundAt < _duration && !ResolvingCombat)
        {
            JsonNode? fresh = null;
            foreach (var cue in _cues)
            {
                if (cue.Id != id || !cue.Impact || cue.Begin < _preRoundAt || cue.Begin <= _elapsed) continue;
                fresh ??= Entity(id).DeepClone();
                if (cue.Kind == "armor_absorbed") fresh["armorLeft"] = (int)fresh["armorLeft"]! + cue.Amount;
                if (cue.Kind == "damaged") fresh["damage"] = (int)fresh["damage"]! - cue.Amount;
                if (cue.Kind == "shield_broken") fresh["flags"]!["divine_shield"] = true;
                if (cue.Kind == "buffed" && cue.Grant is { } grant)
                {
                    AdjustDisplayedStats(fresh, grant.Bonus.Stats, -1);
                    foreach (var flag in grant.Bonus.Flags) fresh["flags"]!.AsObject().Remove(flag.Name());
                }
            }
            if (fresh != null) return fresh;
        }
        if (Busy && Before(id) is { } old && old["slot"] != null)
        {
            if (ResolvingCombat || (Entity(id)?["slot"] == null && Animating(id)) ||
                _cues.Any(c => c.Id == id && c.Kind == "damaged" && c.Begin > _elapsed))
            {
                // The server may already have refreshed armor and removed this
                // round's buffs. Show each actual deduction before the round sweep.
                var live = old.DeepClone();
                foreach (var cue in _cues)
                {
                    if (cue.Id != id || cue.Begin > _elapsed) continue;
                    if (cue.Kind == "armor_absorbed") live["armorLeft"] = Math.Max(0, (int)live["armorLeft"]! - cue.Amount);
                    if (cue.Kind == "damaged") live["damage"] = (int)live["damage"]! + cue.Amount;
                    if (cue.Kind == "healed") live["damage"] = (int)live["damage"]! - cue.Amount;
                    if (cue.Kind == "shield_broken") live["flags"]!.AsObject().Remove("divine_shield");
                    // A later hit (for example, Embers) must not hold back a
                    // condition already applied by the spell's first hit.
                    if (cue.Kind == "stunned") live["flags"]!["stunned"] = true;
                    if (cue.Kind == "silenced")
                    {
                        live["flags"] = new JsonObject { ["silenced"] = true };
                        live["tags"]!["direction"] = 0;
                    }
                    if (cue.Kind == "buffed" && cue.Grant is { } grant)
                    {
                        AdjustDisplayedStats(live, grant.Bonus.Stats, 1);
                        foreach (var flag in grant.Bonus.Flags) live["flags"]![flag.Name()] = true;
                    }
                }
                return live;
            }
            foreach (var cue in _cues)
            {
                if (_elapsed < cue.Begin && (cue.Id == id && cue.Impact ||
                    cue.Source == id && cue.Kind == "skill_triggered" && PassiveMark(Entity(id)) != null)) return old;
                // Keep the old charge visible in flight without hiding buffs from the spell.
                if (cue.Source == id && cue.Kind == "bolt" && _elapsed < cue.End && Entity(id)["passiveUses"] != null)
                {
                    var live = Entity(id).DeepClone();
                    live["passiveUses"] = (int?)old["passiveUses"] ?? 0;
                    return live;
                }
            }
        }
        return Entity(id);
    }

    private bool Returning(int id) => Busy && _cues.Any(c => c.Id == id && c.End > _elapsed &&
        c.Kind is "hero_died" or "unit_bounced");

    // A server batch may span an attack wave, reactions, deaths and the next
    // draw. Only the presentation is delayed, never the simulation or network.
    private void Schedule(JsonArray events, JsonObject? replacement)
    {
        _cues.Clear();
        _elapsed = _duration = 0;
        _preRoundAt = float.PositiveInfinity;
        _combat = false;
        if (_previous == null && !Watching) _sounds.Enqueue(Sound.Deal, 0);
        float strike = 0, impact = 0, reveal = 0, draw = 0, afterCombat = 0;
        int caster = (int?)_previous?.View["pendingInput"]?["source"] ?? 0;
        // Keep the public card visible across multi-step target selections.
        static string Played(Card card) => $"打出  ·  {card.Name}    {card.Text}";
        _action = caster > 0 && Entity(caster)?["cardId"] != null ? Played(Face(caster)) : "";
        _quick = caster > 0 && (int?)Entity(caster)?["owner"] == (int?)View["priority"];
        bool beforeStrikes = false, quickWave = false;
        int attacker = 0, defender = 0, chainCaster = 0;
        Cue? previousLink = null;
        foreach (var e in events.OfType<JsonObject>())
        {
            string kind = (string)e["name"]!;
            int id = (int?)(kind == "crystal_gained" ? e["player"] : e["target"]) ?? 0;
            int source = (int?)e["source"] ?? 0;
            Cue Add(float begin, float span, string? effect = null, int? from = null, int via = 0)
            {
                var grant = kind == "buffed" && e["ench"] is { } ench ? Enchantment.FromSnapshot(ench) : null;
                string label = kind == "unit_removed" ? "graveyard" : kind == "unit_bounced" ? (string)e["destination"]! :
                    kind == "destroyed" ? DestroyLabel(e) :
                    kind == "struck" && (bool?)e["quickstrike"] == true ? "快攻" :
                    kind is "skill_refreshed" or "skill_cooled" ? CooldownLabel(e) :
                    e["overflowFrom"] != null ? "溢伤" : (bool?)e["piercing"] == true ? CardKeywords.Piercing :
                    grant != null ? BuffLabel(grant) : "";
                var summon = kind == "unit_summoned" && e["attack"] != null
                    ? Reinforcement.FromSpawn((int)Entity(id)["owner"]!, e) : null;
                var cue = new Cue(effect ?? kind, id, from ?? source, begin, span,
                    (int?)e["amount"] ?? (int?)e["to"] ?? (int?)e["toSlot"] ?? (int?)e["slot"] ?? 0,
                    (int?)e["fromSlot"] ?? (int?)e["slot"] ?? -1, label, summon, via, grant);
                _cues.Add(cue);
                if (CueSound(cue) is { } sound) _sounds.Enqueue(sound, begin);
                _duration = Math.Max(_duration, cue.End);
                return cue;
            }

            switch (kind)
            {
                case "combat_began":
                    _combat = beforeStrikes = true;
                    break;
                case "combat_ended":
                    // A post-combat summon can occupy a slot just vacated by a casualty.
                    afterCombat = _duration;
                    break;
                case "skill_used":
                    var owner = _library.Heroes[(string)e["cardId"]!];
                    _quick = (bool?)e["quick"] == true;
                    _action = $"{owner.Hero.Name}   ·   {owner.Active?.Name ?? "主动技能"}    {owner.Active?.Text}";
                    caster = source;
                    if (GameMatch.Definitions[owner.Hero.Id].Active?.Play.Actions.Any(a => a is EffectAction.ChainHit) == true)
                        chainCaster = caster;
                    Add(0, .78f);
                    reveal = impact = .16f;
                    break;
                case "skill_triggered":
                    // A spell can move a unit before a passive such as Embers fires.
                    if (strike == 0 && _cues.FindLast(c => c.Kind == "unit_moved") is { } movement)
                        impact = Math.Max(impact, movement.End);
                    // Simultaneous hits can invoke the same passive several times.
                    float begin = Math.Max(afterCombat, Math.Max(impact, reveal));
                    if (!_cues.Any(c => c.Kind == kind && c.Source == source && c.End > begin))
                        Add(begin, .58f);
                    break;
                case "struck":
                    bool fast = (bool?)e["quickstrike"] == true;
                    if (beforeStrikes || quickWave && !fast)
                    {
                        strike = Math.Max(.12f, _duration);
                        beforeStrikes = false;
                    }
                    else if (strike == 0) strike = reveal;
                    quickWave = fast;
                    foreach (var move in _cues)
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
                    if (source == id && kind == "buffed" && _cues.FindLast(c => c.Kind == "unit_moved" && c.Id == id) is { } dash)
                        hit = Math.Max(hit, dash.End);
                    if (e["overflowFrom"] is { } via)
                        hit = Add(impact, .24f, "overflow", (int)via).End;
                    else if (source > 0 && source != id && (source != attacker || id != defender))
                    {
                        // All reactions fly together after the last strike. A heal
                        // and a buff from the same source share one projectile.
                        float start = Math.Max(afterCombat, strike > 0 ? impact + .04f : reveal);
                        if (_cues.FindLast(c => c.Kind == "skill_triggered" && c.Source == source) is { } trigger)
                            start = Math.Max(start, trigger.Begin + .06f);
                        // Post-spell damage uses the new position of both the
                        // caster and its target, after a swap or displacement.
                        if (strike == 0 && kind is "damaged" or "armor_absorbed" or "shield_broken")
                            foreach (var move in _cues)
                                if (move.Kind == "unit_moved" && (move.Id == source || move.Id == id))
                                    start = Math.Max(start, move.End);
                        // A later reaction from the same hero can target the same
                        // unit again. Only reuse a bolt from the current wave.
                        var bolt = _cues.FindLast(c => c.Kind == "bolt" && c.Id == id && c.Source == source && c.Begin >= start);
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
                    Add(Math.Max(impact, _cues.FindLast(c => c.Id == id && c.Impact)?.Begin ?? 0) + .15f,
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
                    // Give the outgoing hero time to clear this slot before revealing the replacement.
                    bool replacing = kind == "hero_deployed" && _cues.Any(c => c.Kind == "unit_bounced" && c.Source == id);
                    Add(reveal + (replacing ? .28f : 0), .43f);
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
                    Add(Math.Max(impact + .26f, reveal) + draw, .42f);
                    draw += .07f;
                    break;
                case "round_began":
                    Add(Math.Max(impact + .31f, _duration - .32f), .56f);
                    break;
                case "pre_round":
                    // Wait for the reveal, or for the previous battle and draw if no one deployed.
                    // An empty window adds no animation or delay.
                    _preRoundAt = reveal = impact = _duration;
                    strike = draw = 0;
                    attacker = defender = 0;
                    break;
                case "rejected":
                    _action = "缺少同色英雄，出牌被拒绝";
                    _sounds.Enqueue(Sound.Invalid, 0);
                    break;
                case "player_passed":
                    _action = "已让过";
                    _sounds.Enqueue(Sound.Pass, 0);
                    break;
                case "action_taken" when (string?)e["skill"] is string skill:
                    _quick = (bool?)e["quick"] == true;
                    _action = $"塔技能 · {TowerInfo(skill).Name} · {e["cost"]} 魔力";
                    if (skill == "initiative") Add(0, .38f, "initiative", (int)e["player"]!);
                    break;
                case "action_taken" when (string?)e["kind"] == "shift": _action = "调遣"; break;
                case "card_played":
                    Card card = _library.Get((string)e["cardId"]!);
                    _quick = (bool?)e["quick"] == true;
                    _action = (string?)e["cardId"] == card.Id ? Played(card) : $"打出  ·  {card.Name}";
                    if (card.Spell)
                    {
                        caster = id;
                        Add(0, .51f);
                        reveal = .28f;
                    }
                    break;
            }
        }
        if (View["winner"] is { } winner && _previous?.View["winner"] == null)
        {
            var result = winner.ToString() == "draw" ? Sound.Draw :
                _mode == "hotseat" || (int)winner == Seat ? Sound.Victory : Sound.Defeat;
            _sounds.Enqueue(result, _duration);
        }
        if (!_handover) PlayDueSounds();
    }

    private Rect2 Motion(int id, Rect2 box)
    {
        if (!Busy) return box;
        Vector2 offset = Vector2.Zero;
        foreach (var cue in _cues)
        {
            if (_elapsed < cue.Begin || _elapsed >= cue.End) continue;
            float t = cue.Progress(_elapsed);
            if (cue.Kind == "struck" && cue.Source == id)
            {
                // Peak of the lunge and the tip of the blade meet on the hit frame.
                float contact = StrikeContact / StrikeSpan;
                float reach = cue.Label == "快攻" ? 39 : 23 + Math.Min(10, cue.Amount);
                float thrust = t < .19f ? -9 * Mathf.Sin(t / .19f * Mathf.Pi) :
                    t < contact ? reach * Mathf.Pow((t - .19f) / (contact - .19f), 2) :
                    reach * (1 - Ease((t - contact) / (1 - contact)));
                offset += (Site(cue.Id) - box.GetCenter()).Normalized() * thrust;
            }
            if (cue.Kind == "damaged" && cue.Id == id)
                offset.X += 8 * Mathf.Sin(t * 32) * (1 - Ease(t));
        }
        return Offset(box, Math.Clamp(offset.X, -42, 42), offset.Y);
    }

    private float DrawProgress(int id, int index)
    {
        if (_previous == null) return Clamp((Age + .01f - Math.Min(index, 4) * .055f) / .40f);
        foreach (var cue in _cues)
            if (cue.Kind == "card_drawn" && cue.Id == id) return cue.Progress(_elapsed);
        return 1;
    }

    private Rect2 RackMotion(int id, Rect2 dest)
    {
        if (!Busy || _previous?.Seat != Seat) return dest;
        float elapsed = DeploymentStage ? _elapsed - (_cues.Find(c => c.Kind == "round_began")?.Begin ?? 0) : _elapsed;
        if (elapsed >= .27f) return dest;
        var row = _previous.View["zones"]![$"p{Seat}:hand"]!.AsArray();
        for (int i = 0; i < row.Count; i++)
            if ((int)row[i]! == id)
            {
                var origin = HandBox(i, row.Count);
                float t = Ease(elapsed / .27f);
                return Center(origin.GetCenter().Lerp(dest.GetCenter(), t), origin.Size.Lerp(dest.Size, t));
            }
        return dest;
    }

    private static Vector2 ManaIcon(bool mine) => mine ? new(58, 765) : new(350, Nexus(false).GetCenter().Y);

    private void CrystalRow(int side, int mana, int cap)
    {
        var old = _previous?.View["players"]?[side];
        int before = (int?)old?["crystals"] ?? mana;
        float since = _elapsed - (_cues.Find(c => c.Kind == "round_began")?.Begin ?? 0);
        if (ResolvingCombat)
        {
            mana = before;
            cap = (int?)old?["crystalCap"] ?? cap;
        }
        else if (Busy)
        {
            int gained = 0;
            foreach (var cue in _cues)
            {
                if (cue.Kind != "crystal_gained" || (int)Entity(cue.Id)["owner"]! != side) continue;
                if (_elapsed < cue.ManaArrival) mana -= cue.Amount;
                else
                {
                    gained += cue.Amount;
                    since = Math.Min(since, _elapsed - cue.ManaArrival);
                }
            }
            if (gained > 0) before = mana - gained;
        }
        var icon = ManaIcon(side == Seat);
        float x = icon.X - 8, y = icon.Y;
        Glow(icon, 32, 34, Alpha(Steel, .2f));
        Icon(Glyph.Crystal, icon, 22);
        Figure(mana, x + (mana >= 10 ? 36 : 30), y - 1, 25, new("73f0ed"));
        Hud($"/ {cap}", x + (cap >= 10 ? 68 : 53), y, 17, Muted);
        float step = Math.Min(20, 169f / Math.Max(1, cap));
        for (int i = 0; i < cap; i++)
        {
            bool on = i < mana;
            bool changed = on != (i < before);
            float t = Clamp((since - Math.Abs(i - before) * .025f) / .24f);
            float pulse = changed ? Mathf.Sin(t * Mathf.Pi) : 0;
            var bar = new Rect2(x + (cap >= 10 ? 89 : 78) + step * i, y - 8 - 2 * pulse, step - 4, 17 + 4 * pulse);
            Color empty = new("2c414e");
            GradientBar(bar, on ? new("75ebe4") : empty, on ? new("20b3c4") : empty, true, 2.5f);
            if (pulse > 0)
            {
                Glow(bar.GetCenter(), 45, 54, Alpha(Ally, .55f * pulse));
                Spark(bar.GetCenter() + Vector2.Up * t * 19, 7 * pulse, Bright);
            }
        }
    }

    private bool Animating(int id) => Busy && _cues.Any(c => c.Id == id && c.End > _elapsed &&
        c.Kind is "unit_summoned" or "hero_deployed" or "unit_moved");

    private bool RevealingOwnHero(Cue cue) => cue.Kind == "hero_deployed" && !Watching &&
        (string?)_previous?.View["phase"] == "deploy" && (int?)Entity(cue.Id)?["owner"] == Seat;

    private Vector2 Site(int id)
    {
        if (_cues.Find(c => c.Id == id && c.Kind == "unit_moved") is { } move)
            return Movement(move).At;
        var entity = Before(id);
        if (entity?["slot"] == null) entity = Entity(id);
        bool mine = (int?)entity?["owner"] == Seat;
        if (entity?["slot"] is { } slot) return Lane(mine, (int)slot).GetCenter();
        if (_cues.Find(c => c.Id == id && c.Kind == "unit_summoned") is { } entry)
            return Lane(mine, entry.Lane).GetCenter();
        return (string?)entity?["cardId"] == "__base" ? Nexus(mine).GetCenter() : new(800, AxisY);
    }

    private void EffectsLayer()
    {
        if (!Busy) return;
        if (_cues.Find(c => c.Kind is "skill_used" or "card_played") is { } cast)
            DrawRect(ScreenRect, Alpha(Shadow, .26f * Envelope(cast.Progress(_elapsed))));

        // A unit can enter and move again in the same batch. Keep one copy
        // visible, even when a spell has a wind-up before moving it.
        foreach (var cue in _cues)
        {
            if (_elapsed >= cue.End) continue;
            float t = cue.Progress(_elapsed);
            switch (cue.Kind)
            {
                case "unit_died":
                case "hero_died":
                    Departure(cue, t);
                    break;
                case "unit_bounced":
                    Bounce(cue, t);
                    break;
                case "unit_transformed":
                    if (Before(cue.Id) is { } old)
                    {
                        var sprout = Lane((int)old["owner"]! == Seat, cue.Lane);
                        if (t < .65f) UnitCard(Face(cue.Id), ScaleAt(sprout, 1 - t), old);
                        Bloom(sprout.GetCenter(), MagicColor(Motif.Bloom), t);
                    }
                    break;
                case "hero_deployed":
                case "unit_summoned":
                    if (t > 0 && !_cues.Any(c => c.Id == cue.Id && c.Kind == "unit_moved" && c.Begin <= _elapsed))
                        Arrival(cue, t);
                    // Stagger the effects without blanking later picks. A replacement
                    // still waits for the old occupant to bounce out of its slot.
                    else if (t == 0 && RevealingOwnHero(cue) && _previous!.View["slots"]![Seat]![cue.Lane] == null)
                        UnitCard(Face(cue.Id), Lane(true, cue.Lane));
                    break;
                case "unit_moved":
                    if (_elapsed >= cue.Begin || !_cues.Any(c => c.Id == cue.Id && c.Kind == "unit_summoned"))
                        Arrival(cue, t);
                    break;
            }
        }

        foreach (var cue in _cues)
        {
            if (_elapsed < cue.Begin || _elapsed >= cue.End + (cue.Kind == "bolt" ? BoltFade : 0)) continue;
            float t = cue.Progress(_elapsed);
            switch (cue.Kind)
            {
                case "skill_used":
                case "skill_triggered":
                    SkillFlash(cue, t);
                    break;
                case "struck":
                    StrikeEffect(cue, t);
                    break;
                case "crystal_gained":
                    ManaStream(cue);
                    break;
                case "direction_changed":
                    var step = new Vector2(cue.Amount * LaneStep, Site(cue.Id).Y > AxisY ? -246 : 246);
                    Trail(Site(cue.Id), Site(cue.Id) + step, 0, Gold, t);
                    break;
                case "initiative":
                    var badge = Site(cue.Source);
                    Glow(badge, 360, 115, Alpha(Gold, .37f * Mathf.Sin(t * Mathf.Pi)));
                    Plate(Center(badge, Nexus(true).Size).Grow(Ease(t) * 12), default, Alpha(Gold, 1 - t), 2);
                    break;
                case "purified":
                case "damaged": case "healed": case "buffed": case "skill_refreshed": case "skill_cooled": case "silenced":
                case "stunned": case "destroyed": case "shield_broken": case "armor_absorbed":
                    Impact(cue, t);
                    break;
                case "overflow":
                    Trail(Site(cue.Source), Site(cue.Id), -30, Gold, t);
                    break;
                case "bolt":
                    SpellBolt(cue, t);
                    break;
                case "card_played":
                    if (Entity(cue.Id)?["cardId"] != null) SpellReveal(Face(cue.Id), t);
                    break;
                case "card_drawn" when cue.Id <= 0:
                    // Enemy draws are anonymous, including in a hotseat handover.
                    Trail(new(1228, 59), new(1129, 59), 22, Cyan, t);
                    break;
                case "round_began":
                    RoundSweep(t);
                    break;
            }
        }
        // Keep names and numbers above every beam, including later hits on the same defender.
        foreach (var cue in _cues)
        {
            if (_elapsed < cue.Begin || _elapsed >= cue.End) continue;
            if (cue.Kind == "skill_triggered") PassiveLabel(cue, cue.Progress(_elapsed));
            if (cue.Impact) ImpactLabel(cue, cue.Progress(_elapsed));
        }
    }

    private readonly record struct Flight(Vector2 Start, Vector2 End, float Arch, float Progress)
    {
        public Vector2 At => ArcPoint(Start, End, Arch, Progress);
    }

    // Spells can hit during a push. Both the projectile and the floating
    // label follow the unit on the same curve that places the moving card.
    private Flight Movement(Cue cue)
    {
        var unit = Entity(cue.Id);
        bool mine = (int)unit["owner"]! == Seat;
        var start = Lane((int?)Before(cue.Id)?["owner"] is int old ? old == Seat : mine, cue.Lane).GetCenter();
        // A post-spell trigger can kill the displaced unit in this same batch.
        var dest = Lane(mine, cue.Amount).GetCenter();
        float t = cue.Progress(_elapsed);
        // Bend into the centre gap. A swap needs two distinct paths.
        bool swap = _cues.Exists(c => c.Kind == "unit_moved" && c.Id != cue.Id &&
            c.Lane == cue.Amount && c.Amount == cue.Lane && c.Begin == cue.Begin);
        float arch = swap ? Math.Sign(start.X - dest.X) * 42 : mine ? -42 : 42;
        return new(start, dest, arch, t * t * (3 - 2 * t));
    }

    private void Arrival(Cue cue, float t)
    {
        int id = cue.Id;
        var unit = Entity(id);
        if (unit == null) return;
        var face = Face(id);
        bool mine = (int)unit["owner"]! == Seat;
        bool move = cue.Kind == "unit_moved";
        Color hue = face.Hero ? Gold : face.Tint;
        var slot = Lane(mine, move ? cue.Amount : cue.Lane);
        var dest = slot.GetCenter();
        Vector2 at;
        float scale = 1;
        if (move)
        {
            var path = Movement(cue);
            at = path.At;
            MovementWake(cue, path);
        }
        else if (RevealingOwnHero(cue))
        {
            // Reveal the staged hero in place.
            at = dest;
        }
        else
        {
            // Never infer an opponent's old hand position from hidden identifiers.
            var start = dest + new Vector2(0, mine ? 171 : -171);
            scale = .48f;
            if (cue.Kind == "hero_deployed" && face.IsCopy && cue.Source != 0 &&
                Entity(cue.Source)?["slot"] is { } origin)
            {
                start = Lane(mine, (int)origin).GetCenter();
                scale = .4f;
            }
            else if (cue.Kind == "unit_summoned" && cue.Source != 0)
            {
                // Tokens materialize inside their own circle, even on the far side.
                start = dest + Vector2.Down * 66;
                scale = .14f;
            }
            else if (mine && _previous?.Seat == Seat)
            {
                string zone = face.Hero ? "fountain" : "hand";
                var row = _previous.View["zones"]![$"p{Seat}:{zone}"]!.AsArray();
                for (int i = 0; i < row.Count; i++)
                    if ((int)row[i]! == id)
                        start = (face.Hero ? PortraitBox(true, i, row.Count) : HandBox(i, row.Count)).GetCenter();
            }
            at = ArcPoint(start, dest, -26, Ease(t));
        }
        float zoom = Mathf.Lerp(scale, 1, Ease(t)) + .09f * Mathf.Sin(t * Mathf.Pi);
        if (!move) Landing(dest, face.Tint, t, face.Hero);
        UnitCard(face, Center(at, slot.Size * zoom), unit["slot"] == null && !move ? null : DisplayUnit(id), true,
            summon: cue.Summon);
        if (t > .46f)
        {
            float land = (t - .46f) / .54f;
            if (!move) Shards(dest, hue, land);
            Plate(slot.Grow(18 * Ease(land)), default, Alpha(hue, 1 - land), 2);
        }
    }

    private void Bounce(Cue cue, float t)
    {
        // The last public snapshot supplies the face even if its ID is now hidden.
        if (Before(cue.Id) is not { } unit) return;
        int owner = (int)unit["owner"]!;
        bool mine = owner == Seat;
        var slot = Lane(mine, cue.Lane);
        var origin = slot.GetCenter();
        var dest = origin + Vector2.Up * 48;
        if (cue.Label == "hand" && !mine) dest = new(1129, 59); // Public hand counter.
        else if (cue.Label is "hand" or "fountain")
        {
            var row = Zone(owner, cue.Label);
            int i = Array.IndexOf(row, cue.Id);
            if (i >= 0) dest = (mine && cue.Label == "hand" ? HandBox(i, row.Length) : PortraitBox(mine, i, row.Length)).GetCenter();
        }
        float progress = Ease(t);
        float arch = mine ? -78 : 52;
        var at = ArcPoint(origin, dest, arch, progress);
        if (t > 0 && SourceTheme(cue.Source) == Motif.Tide) Undertow(origin, t);
        if (t > 0) Trail(origin, dest, arch, Cyan, progress);
        float scale = 1 - progress * (cue.Label == "hand" && mine ? .08f : .80f);
        if (cue.Label != "graveyard" || t < .65f)
            UnitCard(_library.ForUnit(unit), Center(at, slot.Size * scale), unit);
        if (t <= 0) return;
        float alpha = Clamp((1 - t) * 4);
        Plate(Center(origin, new(103, 36)), Alpha(Ink, .93f * alpha), Alpha(Cyan, alpha));
        Hud(BounceLabel(cue.Label), origin.X, origin.Y, 20, Alpha(Cyan, alpha));
    }

    private void Departure(Cue cue, float t)
    {
        if (_cues.Any(c => c.Id == cue.Id && c.Kind == "unit_moved" && _elapsed < c.End)) return;
        // A summoned wolf can arrive, attack and die in a single snapshot.
        var dead = Before(cue.Id);
        bool spawned = dead?["slot"] == null;
        Reinforcement? summon = null;
        if (spawned)
        {
            var arrival = _cues.Find(c => c.Kind == "unit_summoned" && c.Id == cue.Id);
            if (arrival == null || _elapsed < arrival.End) return;
            summon = arrival.Summon;
            dead = Entity(cue.Id);
        }
        if (dead?["cardId"] == null) return;
        var card = _library.ForUnit(dead);
        bool mine = (int)dead["owner"]! == Seat;
        var rect = Motion(cue.Id, Lane(mine, cue.Lane));
        float fade = card.Hero ? Clamp(t * 1.5f) : t;
        if (t <= 0) UnitCard(card, rect, spawned ? null : DisplayUnit(cue.Id), summon: summon);
        else if (fade < 1) Shatter(card, rect, fade);
        if (card.Hero && t > .36f)
        {
            var heroes = Zone(mine ? Seat : 1 - Seat, "fountain");
            int index = Array.IndexOf(heroes, cue.Id);
            var dest = index < 0 ? new Vector2(800, 0) : PortraitBox(mine, index, heroes.Length).GetCenter();
            float u = (t - .36f) / .64f;
            float arch = mine ? -110 : 80;
            Trail(rect.GetCenter(), dest, arch, card.Tint, u);
            var spirit = ArcPoint(rect.GetCenter(), dest, arch, u);
            var portrait = Center(spirit, Vector2.One * (22 + 26 * Ease(u)));
            DrawCardArt(card.Thumbnail, portrait, Alpha(Ivory, .86f * Envelope(u, .17f, .1f)));
            Plate(portrait, default, Alpha(card.Tint, Envelope(u)), 2);
        }
    }

    private void RoundSweep(float t)
    {
        float light = Envelope(t, .22f, .35f);
        bool first = (int?)View["initiative"] == Seat;
        Color hue = first ? Cyan : Coral;
        const float y = AxisY;
        var center = new Vector2(800, y);
        for (int side = -1; side <= 1; side += 2)
        {
            var socket = AstrolabeBox(side);
            var end = socket.GetCenter();
            Ribbon(center, end, Vector2.Zero, t * t, Ease(t), hue, 19, light);
            Flare(center.Lerp(end, Ease(t)), hue, 29, light);
            Glow(end, socket.Size.X, socket.Size.Y, Alpha(hue, .62f * light * Ease(t)));
            var gem = center + Vector2.Right * side * (89 + 32 * Ease(t));
            Facet(gem, Vector2.Up * 13, 7, hue, light);
        }
        Glow(center, 440, 120, Alpha(Shadow, light));
        Plate(Center(center, new(192, 38)), Alpha(Ink, light), Alpha(hue, light));
        Hud(first ? "我方先手" : "对手先手", 800, y - 1, 25, Alpha(Bright, Clamp(light * 2)));
    }

    private static Vector2 ArcPoint(Vector2 a, Vector2 b, float arch, float t) =>
        Curve(a, b, Vector2.Down * arch, t);

    private void Trail(Vector2 a, Vector2 b, float arch, Color hue, float t)
    {
        float power = Envelope(t, .13f, .21f);
        Ribbon(a, b, Vector2.Down * arch, Math.Max(0, t - .58f), t, hue, 28, power);
        Flare(ArcPoint(a, b, arch, t), hue, 33, power);
    }

    private static Color ImpactColor(Cue cue) => cue switch
    {
        { Label: "溢伤" } or { Kind: "shield_broken" } => Gold,
        { Kind: "armor_absorbed" } => Steel,
        { Label: CardKeywords.Feeble } or { Kind: "damaged" } => Coral,
        { Kind: "buffed" or "skill_refreshed" or "skill_cooled" or "healed" } => new("83ffb8"),
        _ => new("97deff")
    };

    private void Impact(Cue cue, float t)
    {
        Vector2 p = Site(cue.Id);
        bool damage = cue.Kind == "damaged";
        bool shield = cue.Kind == "shield_broken";
        bool armor = cue.Kind == "armor_absorbed";
        Color hue = ImpactColor(cue);
        float radius = 60 * Ease(t);
        if (armor)
            Guard(p, Steel, t);
        else if (damage || shield)
        {
            // A spell already has its own impact. Still show a shield
            // breaking, but never layer a generic red blast over the ice.
            if (damage && _cues.Exists(c => c.Kind == "bolt" && c.Id == cue.Id && c.Source == cue.Source && c.End == cue.Begin))
                return;
            Shards(p, hue, t);
            DrawCircle(p, radius + 9, Alpha(Ivory, .72f * (1 - t)), false, 5 - 4 * t, true);
            if (shield)
                for (int i = 0; i < 8; i++)
                {
                    var ray = Vector2.FromAngle(i * Mathf.Tau / 8);
                    var shard = p + ray * (radius + 27);
                    DrawColoredPolygon([shard + ray.Orthogonal() * 13, shard - ray.Orthogonal() * 13, shard + ray * 26],
                        Alpha(Gold, 1 - t));
                }
        }
        else if (cue.Kind == "healed") Bloom(p, hue, t, healing: true);
        else if (cue.Kind == "buffed" && cue.Label != CardKeywords.Feeble) Empower(cue, p, t);
        else if (cue.Kind is "skill_refreshed" or "skill_cooled")
        {
            if (SourceTheme(cue.Source) != Motif.Clock) ClockHands(p, 76, t, 1 - t);
        }
        else if (cue.Kind == "purified") Bloom(p, Cyan, t);
        else
        {
            Glow(p, 238, 238, Alpha(cue.Kind == "stunned" ? hue : Shadow, 1 - t));
            for (int i = 0; i < 3; i++)
            {
                float angle = i * Mathf.Tau / 3 - 4 * t;
                float ring = cue.Kind == "destroyed" ? 78 - radius : 26 + radius;
                DrawArc(p, ring, angle, angle + 1.72f, 15, Alpha(hue, 1 - t), 3, true);
                Spark(p + Vector2.FromAngle(angle) * ring, 10 * (1 - t), Ivory);
            }
        }
    }

    private void ImpactLabel(Cue cue, float t)
    {
        Vector2 p = Site(cue.Id);
        string value = cue.Kind switch
        {
            "buffed" => cue.Label.Length > 0 ? cue.Label : "强化",
            "skill_refreshed" or "skill_cooled" => cue.Label,
            "armor_absorbed" => $"甲−{cue.Amount}",
            "silenced" => "沉默",
            "purified" => (int)Entity(cue.Source)["owner"]! == (int)Entity(cue.Id)["owner"]! ? "净化" : "驱散",
            "stunned" => CardKeywords.Stun,
            "shield_broken" => "抵挡",
            "destroyed" => cue.Label,
            "healed" => $"+{cue.Amount}",
            _ => $"{cue.Label}−{cue.Amount}"
        };
        // Keep the entire label in its own lane. Staggered hits rise in
        // chronological order, leaving the newest number below earlier ones.
        bool nexus = (string?)Entity(cue.Id)?["cardId"] == "__base";
        int stack = 0, count = 0;
        foreach (var other in _cues)
        {
            if (other.Id != cue.Id || !other.Impact || other.End <= cue.Begin || other.Begin >= cue.End) continue;
            if (ReferenceEquals(other, cue)) stack = count;
            count++;
        }
        if (nexus)
        {
            // Leave the totals and the replay caption clear, even on the first hit frame.
            p.X += (stack - (count - 1) * .5f) * Math.Min(114, 960f / count);
            if (p.Y > AxisY) p.Y -= 54 + 26 * Ease(t);
            else p.Y += (Watching || DeploymentStage ? 90 : 48) + 10 * Ease(t);
        }
        else
        {
            float gap = Math.Min(42, 133f / Math.Max(1, count - 1));
            p.Y += (stack - (count - 1) * .5f) * gap + 15 - 38 * Ease(t);
        }
        float alpha = Clamp((1 - t) * 3);
        float pop = 1 + .22f * Mathf.Sin(Clamp(t * 3) * Mathf.Pi);
        int size = (int)(((cue.Kind == "damaged" ? 41 : 30) - 7 * t) * pop);
        if (!nexus && count > 1) size = Math.Min(size, Math.Min(36, 143 / (count - 1)));
        Glow(p, 176, 85, Alpha(Shadow, alpha));
        EffectCaption(value, p, size, nexus ? 108 : 124, ImpactColor(cue), EffectMark(cue.Kind, cue.Grant),
            impact: true, alpha: alpha);
    }

    private void Shards(Vector2 p, Color color, float t)
    {
        Flare(p, color, 74, (1 - t) * (1 - t));
        Sparks(p, color, t, 118, 16);
    }
}
