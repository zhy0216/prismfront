using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private sealed record Cue(string Kind, int Id, int Source, float Begin, float Span, int Amount, int Lane, string Label,
        Reinforcement? Summon = null)
    {
        public float End => Begin + Span;
        public float Progress(float time) => Clamp((time - Begin) / Span);
        public bool Impact => Kind is "damaged" or "healed" or "buffed" or "skill_refreshed" or "skill_cooled" or "silenced"
            or "purified" or "stunned" or "destroyed" or "shield_broken" or "armor_absorbed";
    }
    private readonly List<Cue> _cues = [];
    private readonly PriorityQueue<Sound, float> _sounds = new();
    private float _elapsed, _duration;
    private bool _combat, _quick;
    private bool Busy => _elapsed < _duration;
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

    private JsonNode DisplayUnit(int id)
    {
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
                    if (cue.Kind == "armor_absorbed") live["armorLeft"] = (int)live["armorLeft"]! - cue.Amount;
                    if (cue.Kind == "damaged") live["damage"] = (int)live["damage"]! + cue.Amount;
                    if (cue.Kind == "healed") live["damage"] = (int)live["damage"]! - cue.Amount;
                    if (cue.Kind == "shield_broken") live["flags"]!.AsObject().Remove("divine_shield");
                }
                return live;
            }
            foreach (var cue in _cues)
                if (cue.Id == id && _elapsed < cue.Begin && cue.Impact) return old;
        }
        return Entity(id);
    }

    private bool Returning(int id) => Busy && _cues.Any(c => c.Id == id && c.End > _elapsed &&
        c.Kind is "hero_died" or "unit_bounced");

    // A server batch may span an attack wave, reactions, deaths and the next
    // draw. Only the presentation is delayed, never the simulation or network.
    private void Schedule(JsonArray events)
    {
        _cues.Clear();
        _elapsed = _duration = 0;
        _combat = false;
        if (_previous == null && !Watching) _sounds.Enqueue(Sound.Deal, 0);
        float strike = 0, impact = 0, reveal = 0, draw = 0, afterCombat = 0;
        int caster = (int?)_previous?.View["pendingInput"]?["source"] ?? 0;
        // Keep the public card visible across multi-step target selections.
        static string Played(Card card) => $"打出  ·  {card.Name}    {card.Text}";
        _action = caster > 0 && Entity(caster)?["cardId"] != null ? Played(Face(caster)) : "";
        _quick = caster > 0 && (int?)Entity(caster)?["owner"] == (int?)View["priority"];
        bool beforeStrikes = false, quickWave = false;
        int attacker = 0, defender = 0;
        foreach (var e in events.OfType<JsonObject>())
        {
            string kind = (string)e["name"]!;
            int id = (int?)e["target"] ?? 0;
            int source = (int?)e["source"] ?? 0;
            Cue Add(float begin, float span, string? effect = null, int? from = null)
            {
                string label = kind == "unit_bounced" ? (string)e["destination"]! :
                    kind == "struck" && (bool?)e["quickstrike"] == true ? "快攻" :
                    e["overflowFrom"] != null ? "溢伤" : (bool?)e["piercing"] == true ? CardKeywords.Piercing :
                    kind == "buffed" && (string?)e["ench"] is string ench && GameMatch.EnchantmentDefinitions.ContainsKey(ench)
                        ? BuffLabel(ench) : "";
                var summon = kind == "unit_summoned" && e["attack"] != null
                    ? Reinforcement.FromSpawn((int)Entity(id)["owner"]!, e) : null;
                var cue = new Cue(effect ?? kind, id, from ?? source, begin, span,
                    (int?)e["amount"] ?? (int?)e["to"] ?? (int?)e["toSlot"] ?? (int?)e["slot"] ?? 0,
                    (int?)e["slot"] ?? (int?)e["fromSlot"] ?? -1, label, summon);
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
                    Add(0, .68f);
                    reveal = impact = .14f;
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
                    Add(strike, .39f);
                    impact = strike + .19f;
                    strike += .085f;
                    (attacker, defender) = (source, id);
                    break;
                case "purified":
                    Add(0, .58f);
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
                    float hit = impact;
                    if (e["overflowFrom"] is { } via)
                        hit = Add(impact, .24f, "overflow", (int)via).End;
                    else if (source > 0 && source != id && (source != attacker || id != defender))
                    {
                        // All reactions fly together after the last strike. A heal
                        // and a buff from the same source share one projectile.
                        float start = strike > 0 ? impact + .04f : reveal;
                        // Post-spell damage uses the new position of both the
                        // caster and its target, after a swap or displacement.
                        if (kind == "damaged" && strike == 0)
                            foreach (var move in _cues)
                                if (move.Kind == "unit_moved" && (move.Id == source || move.Id == id))
                                    start = Math.Max(start, move.End);
                        var bolt = _cues.Find(c => c.Kind == "bolt" && c.Id == id && c.Source == source)
                            ?? Add(start, .21f, "bolt");
                        hit = bolt.End;
                        if (strike == 0) impact = hit;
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
                case "hero_deployed":
                case "unit_summoned":
                    reveal = Math.Max(reveal, afterCombat);
                    // Give the outgoing hero time to clear this slot before revealing the replacement.
                    bool replacing = kind == "hero_deployed" && _cues.Any(c => c.Kind == "unit_bounced" && c.Source == id);
                    Add(reveal + (replacing ? .28f : 0), .43f);
                    reveal += kind == "hero_deployed" ? .07f : .29f;
                    break;
                case "unit_moved":
                    Add(Math.Max(impact, reveal), .36f, from: caster);
                    break;
                case "unit_recruited":
                    Add(Math.Max(impact, reveal) + .15f, .46f, "unit_moved");
                    break;
                case "direction_changed":
                    Add(0, .36f);
                    break;
                case "card_drawn":
                    Add(Math.Max(impact + .26f, reveal) + draw, .42f);
                    draw += .07f;
                    break;
                case "round_began":
                    Add(Math.Max(impact + .31f, _duration - .32f), .56f);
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
                // Pull back briefly, then commit into the direction of the locked target.
                float thrust = t < .2f ? -6 * Mathf.Sin(t * 5 * Mathf.Pi) : 19 * Mathf.Sin((t - .2f) * Mathf.Pi / .8f);
                offset += (Site(cue.Id) - box.GetCenter()).Normalized() * thrust;
            }
            if (cue.Kind == "damaged" && cue.Id == id)
                offset.X += 8 * Mathf.Sin(t * 32) * (1 - Ease(t));
        }
        return Offset(box, offset.X, offset.Y);
    }

    private float DrawProgress(int id)
    {
        if (_previous == null) return Clamp((Age + .01f) / .62f);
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

    private void CrystalRow(int side, int mana, int cap, float y)
    {
        var old = _previous?.View["players"]?[side];
        int before = (int?)old?["crystals"] ?? mana;
        float since = _elapsed - (_cues.Find(c => c.Kind == "round_began")?.Begin ?? 0);
        if (ResolvingCombat)
        {
            mana = before;
            cap = (int?)old?["crystalCap"] ?? cap;
        }
        float x = side == Seat ? 50 : 342;
        Glow(new(x + 8, y), 32, 34, Alpha(Steel, .2f));
        Icon(Glyph.Crystal, new(x + 8, y), 22);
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
                case "hero_deployed":
                case "unit_summoned":
                    if (t > 0 && !_cues.Any(c => c.Id == cue.Id && c.Kind == "unit_moved" && c.Begin <= _elapsed))
                        Arrival(cue, t);
                    break;
                case "unit_moved":
                    if (_elapsed >= cue.Begin || !_cues.Any(c => c.Id == cue.Id && c.Kind == "unit_summoned"))
                        Arrival(cue, t);
                    break;
            }
        }

        foreach (var cue in _cues)
        {
            if (_elapsed < cue.Begin || _elapsed >= cue.End) continue;
            float t = cue.Progress(_elapsed);
            switch (cue.Kind)
            {
                case "skill_used":
                case "skill_triggered":
                    SkillFlash(cue, t);
                    break;
                case "struck":
                    var from = Site(cue.Source);
                    var to = Site(cue.Id);
                    Color hue = cue.Label == "快攻" ? Gold : from.Y > AxisY ? Aqua : Coral;
                    var a = from.Lerp(to, Ease((t - .35f) / .64f));
                    var b = from.Lerp(to, Clamp(t / .49f));
                    DrawLine(a, b, Alpha(hue, .25f), 22, true);
                    DrawLine(a, b, hue, 7, true);
                    DrawLine(a, b, Ivory, 2, true);
                    Spark(b, 15 * (1 - t), Ivory);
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
                    if (Entity(cue.Id)?["cardId"] == null) break;
                    var card = Face(cue.Id);
                    float scale = .28f + .72f * Math.Min(Ease(3 * t), Ease(3 * (1 - t)));
                    var point = new Vector2(800, AxisY);
                    Glow(point, 700, 450, Alpha(card.Tint, .66f));
                    DrawArc(point, 170 * scale, t * 4, t * 4 + 5, 60, Alpha(Gold, 1 - t), 2, true);
                    Palm(card, point, 0, scale, lit: true);
                    Shards(point, card.Tint, t);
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
        // Keep numbers above every beam, including later hits on the same defender.
        foreach (var cue in _cues)
            if (cue.Impact && _elapsed >= cue.Begin && _elapsed < cue.End)
                ImpactLabel(cue, cue.Progress(_elapsed));
    }

    private void SkillFlash(Cue cue, float t)
    {
        var profile = _library.Heroes[Face(cue.Source).Id];
        bool active = cue.Kind == "skill_used";
        var name = active ? profile.Active?.Name ?? "主动技能" : profile.Passive?.Name ?? "被动技能";
        var p = Site(cue.Source);
        var hue = active ? Aqua : Gold;
        float a = Math.Min(Clamp(t * 9), Clamp((1 - t) * 4));
        Glow(p, 211, 238, Alpha(profile.Hero.Tint, .4f * a));
        Plate(Center(p, new(LaneWidth, LaneHeight)).Grow(12 * Ease(t)), default, Alpha(hue, a), 2);
        bool sameCaster = !active && _cues.Any(c => c.Kind == "skill_used" && c.Source == cue.Source && c.End > cue.Begin);
        var label = p + Vector2.Down * ((sameCaster ? 15 : 51) - 12 * Ease(t));
        Plate(Center(label, new(105, 33)), Alpha(Ink, .96f * a), Alpha(hue, a));
        Hud(name, label.X, label.Y - 1, 20, Alpha(hue, a));
        Spark(label + Vector2.Left * 51, 7 * a, Ivory);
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
        return new(start, dest, Math.Sign(start.X - dest.X) * 42, t * t * (3 - 2 * t));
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
        if (move)
        {
            var path = Movement(cue);
            at = path.At;
            if (t > 0) Trail(path.Start, path.End, path.Arch, cue.Source > 0 ? Aqua : hue, path.Progress);
        }
        else
        {
            // Never infer an opponent's old hand position from hidden identifiers.
            var start = dest + new Vector2(0, mine ? 171 : -171);
            if (mine && face.Hero && !Watching)
                start = dest + Vector2.Down * 34;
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
        float zoom = (move || face.Hero && mine && !Watching ? 1 : .48f + .52f * Ease(t)) + .09f * Mathf.Sin(t * Mathf.Pi);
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
        if (t > 0) Trail(origin, dest, arch, Cyan, progress);
        float scale = 1 - progress * (cue.Label == "hand" && mine ? .08f : .80f);
        if (cue.Label != "graveyard" || t < .65f)
            UnitCard(_library.Get((string)unit["cardId"]!), Center(at, slot.Size * scale), unit);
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
        bool spawned = dead?["cardId"] == null;
        Reinforcement? summon = null;
        if (spawned)
        {
            var arrival = _cues.Find(c => c.Kind == "unit_summoned" && c.Id == cue.Id);
            if (arrival == null || _elapsed < arrival.End) return;
            summon = arrival.Summon;
            dead = Entity(cue.Id);
        }
        if (dead?["cardId"] == null) return;
        var card = _library.Get((string)dead["cardId"]!);
        bool mine = (int)dead["owner"]! == Seat;
        var rect = Motion(cue.Id, Lane(mine, cue.Lane));
        float fade = card.Hero ? Clamp(t * 1.5f) : t;
        if (fade < .84f)
        {
            var collapse = Offset(ScaleAt(rect, 1 - fade * fade), 0, -47 * fade);
            UnitCard(card, collapse, spawned ? null : DisplayUnit(cue.Id), summon: summon);
            DrawColoredPolygon(Clipped(collapse, collapse.Size.X * .11f), Alpha(card.Tint, fade));
        }
        if (t <= 0) return;
        Shards(rect.GetCenter(), card.Tint, fade);
        if (card.Hero && t > .36f)
        {
            var heroes = Zone(mine ? Seat : 1 - Seat, "fountain");
            int index = Array.IndexOf(heroes, cue.Id);
            var dest = index < 0 ? new Vector2(800, 0) : PortraitBox(mine, index, heroes.Length).GetCenter();
            Trail(rect.GetCenter(), dest, mine ? -110 : 80, card.Tint, (t - .36f) / .64f);
        }
    }

    private void RoundSweep(float t)
    {
        float light = Mathf.Sin(Mathf.Pi * t);
        var center = new Vector2(800, AxisY);
        for (int side = -1; side <= 1; side += 2)
        {
            var edge = new Vector2(side * 690, 0);
            var point = center + edge * Ease(t);
            DrawLine(center + edge * t * t, point, Alpha(Ivory, light), 3, true);
            Spark(point, 18 * light, Cyan);
        }
        string text = (int?)View["initiative"] == Seat ? "我方先手" : "对手先手";
        Glow(center, 440, 120, Alpha(Shadow, light));
        Plate(Center(center, new(192, 40)), Alpha(Ink, light), Alpha(Ally, light));
        Hud(text, 800, AxisY - 1, 27, Alpha(Bright, Clamp(light * 2)));
    }

    private static Vector2 ArcPoint(Vector2 a, Vector2 b, float arch, float t) =>
        a.Lerp(b, t) + Vector2.Down * (4 * t * (1 - t) * arch);

    private void Trail(Vector2 a, Vector2 b, float arch, Color hue, float t)
    {
        var head = ArcPoint(a, b, arch, t);
        var tail = head;
        for (int i = 1; i <= 10; i++)
        {
            float u = Math.Max(0, t - .045f * i);
            var p = ArcPoint(a, b, arch, u);
            float power = (1 - i * .08f) * Clamp((1 - t) * 5);
            DrawLine(tail, p, Alpha(hue, .25f * power), 22 * power, true);
            DrawLine(tail, p, Alpha(hue, power), 7 * power, true);
            DrawLine(tail, p, Alpha(Ivory, power), 2, true);
            tail = p;
            if (u == 0) break;
        }
        Spark(head, 15 * Clamp((1 - t) * 5), Ivory);
    }

    private void SpellBolt(Cue cue, float t)
    {
        Vector2 from = Site(cue.Source), to = Site(cue.Id);
        var face = Face(cue.Source);
        float bend = to.Y > AxisY ? -48 : 48;
        var core = ArcPoint(from, to, bend, t);
        Trail(from, to, bend, face.Tint, t);
        Glow(core, 137, 137, face.Tint);
        if (face.Faction == "red")
        {
            for (int i = 1; i <= 7; i++)
            {
                var p = ArcPoint(from, to, bend, Clamp(t - i * .044f));
                DrawCircle(p + Vector2.Up * i * Mathf.Sin(17 * t + i), 14 - i, Alpha(Coral, .6f - .07f * i));
            }
            DrawCircle(core, 13, Gold);
            DrawCircle(core, 9, Ivory);
        }
        else if (face.Faction == "green")
        {
            for (int sign = -1; sign <= 1; sign += 2)
                Spark(core + Vector2.FromAngle(t * 9) * (sign * 19), 11, Ivory);
        }
        else Diamond(core, 14, face.Tint, Ivory, 1.6f);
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
        bool aid = cue.Kind is "buffed" or "skill_refreshed" or "skill_cooled" or "healed" && cue.Label != CardKeywords.Feeble;
        bool withHeal = cue.Kind == "buffed" && _cues.Exists(c => c.Id == cue.Id && c.Kind == "healed");
        Color hue = ImpactColor(cue);
        float radius = 60 * Ease(t);
        if (armor)
        {
            Glow(p, 184, 184, Alpha(Steel, 1 - t));
            float r = 29 + radius;
            Vector2[] rim = [new(0, -1), new(.9f, -.65f), new(.8f, .41f), new(0, 1), new(-.8f, .41f), new(-.9f, -.65f), new(0, -1)];
            DrawPolyline(rim.Select(v => p + v * r).ToArray(), Alpha(Steel, 1 - t), 4, true);
        }
        else if (damage || shield)
        {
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
        else if (aid && !withHeal)
        {
            Glow(p, 222, 264, Alpha(hue, .7f * (1 - t)));
            for (int i = 0; i < 10; i++)
            {
                var leaf = p + new Vector2(i * 47 % 108 - 54, i * 47 % 67 + 22 - 161 * t);
                Spark(leaf, (7 + i % 6) * Mathf.Sin(Mathf.Pi * t), i % 2 == 0 ? hue : Ivory);
            }
        }
        else if (!aid)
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
            "skill_refreshed" => "刷新技能",
            "skill_cooled" => $"加速{cue.Amount}轮",
            "armor_absorbed" => $"甲−{cue.Amount}",
            "silenced" => "沉默",
            "purified" => (int)Entity(cue.Source)["owner"]! == (int)Entity(cue.Id)["owner"]! ? "净化" : "驱散",
            "stunned" => CardKeywords.Stun,
            "shield_broken" => "抵挡",
            "destroyed" => CardKeywords.Slay,
            "healed" => $"+{cue.Amount}",
            _ => $"{cue.Label}−{cue.Amount}"
        };
        // Give armor loss and status changes their own row above health damage.
        static bool Upper(Cue c) => c.Kind is "armor_absorbed" or "stunned" or "buffed";
        bool nexus = (string?)Entity(cue.Id)?["cardId"] == "__base";
        int stack = 0;
        foreach (var other in _cues)
        {
            if (ReferenceEquals(other, cue)) break;
            if (other.Id == cue.Id && other.End > cue.Begin && other.Impact && Upper(cue) == Upper(other)) stack++;
        }
        if (nexus)
        {
            p.X += stack == 0 ? 0 : stack == 1 ? -114 : (stack - 1) * 114;
            p.Y += (p.Y > 90 ? -51 : 51) * Ease(t);
        }
        else
        {
            p.X += ((stack + 1) / 2) * (stack % 2 == 1 ? 58 : -58);
            p.Y += (Upper(cue) ? -33 : 16) - 48 * Ease(t);
        }
        float alpha = Clamp((1 - t) * 3);
        int size = (int)((cue.Kind == "damaged" ? 43 : 34) - 9 * t);
        Glow(p, 153, 90, Alpha(Shadow, alpha));
        Hud(value, p.X, p.Y, size, Alpha(ImpactColor(cue), alpha), nexus ? 108 : 124, true);
    }

    private void Shards(Vector2 p, Color color, float t)
    {
        Glow(p, 236, 208, Alpha(color, .8f * (1 - t)));
        for (int i = 0; i < 16; i++)
        {
            Vector2 v = Vector2.FromAngle(i * 2.4f);
            Vector2 point = p + v * (46 + i * 4) * Ease(t) + Vector2.Down * 40 * t * t;
            DrawLine(point, point - v * 19 * (1 - t), Alpha(i % 3 == 0 ? Ivory : color, 1 - t), 2.2f, true);
        }
    }
}
