using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private record Cue(string Kind, int Id, int Source, float Begin, float Span, int Amount, int Lane)
    {
        public float End => Begin + Span;
    }
    private readonly List<Cue> _cues = [];
    private float _elapsed, _duration;
    private bool _combat;
    private bool Busy => _elapsed < _duration;

    // Resolve a whole server batch into a timeline. The rules never wait for
    // particles or hit stops. Subsequent snapshots queue while this one plays.
    private void Schedule(JsonArray events)
    {
        _cues.Clear();
        _elapsed = _duration = 0;
        _combat = false;
        float strike = 0, lastImpact = 0, reveal = 0;
        _action = "";
        foreach (var e in events.OfType<JsonObject>())
        {
            string kind = (string)e["name"]!;
            int id = (int?)e["target"] ?? 0;
            int source = (int?)e["source"] ?? 0;
            void Add(float begin, float span)
            {
                _cues.Add(new(kind, id, source, begin, span, (int?)e["amount"] ?? 0, (int?)e["slot"] ?? -1));
                _duration = Math.Max(_duration, begin + span);
            }
            switch (kind)
            {
                case "combat_began": _combat = true; strike = .16f; break;
                case "struck":
                    Add(strike, .42f);
                    lastImpact = strike + .2f;
                    strike += .085f;
                    break;
                case "damaged":
                case "healed":
                case "buffed":
                case "silenced":
                    Add(lastImpact, .59f);
                    break;
                case "hero_died":
                case "unit_died":
                    Add(lastImpact + .24f, .44f);
                    break;
                case "hero_deployed":
                case "unit_summoned":
                    Add(reveal, .48f);
                    reveal += .075f;
                    break;
                case "unit_moved": Add(reveal > 0 ? .35f : 0, .41f); break;
                case "rejected": _action = "缺少同色英雄，出牌被拒绝"; break;
                case "card_drawn": if (id > 0) Add(lastImpact + .27f, .4f); break;
                case "player_passed": _action = "已让过"; break;
                case "card_played":
                    Card card = _library.Get((string)e["cardId"]!);
                    _action = $"打出  ·  {card.Name}";
                    if (card.Spell) Add(0, .58f);
                    break;
            }
        }
    }

    private Rect2 Motion(int id, Rect2 box)
    {
        if (!Busy) return box;
        Vector2 offset = Vector2.Zero;
        foreach (var cue in _cues)
        {
            if (_elapsed < cue.Begin || _elapsed >= cue.End) continue;
            float t = (_elapsed - cue.Begin) / cue.Span;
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
        if (_previous == null) return Clamp((Age - .08f) / .55f);
        foreach (var cue in _cues)
            if (cue.Kind == "card_drawn" && cue.Id == id) return Clamp((_elapsed - cue.Begin) / cue.Span);
        return 1;
    }

    private bool Animating(int id) => Busy && _cues.Any(c => c.Id == id && c.End > _elapsed &&
        c.Kind is "unit_summoned" or "hero_deployed" or "unit_moved");

    private Vector2 Site(int id)
    {
        var entity = _previous?.View["entities"]?[id.ToString()];
        if (entity?["slot"] == null) entity = Entity(id);
        if (entity == null) return new(800, 317);
        bool mine = (int?)entity["owner"] == Seat;
        return entity["slot"] is { } slot ? Lane(mine, (int)slot).GetCenter() : Nexus(mine).GetCenter();
    }

    private void EffectsLayer()
    {
        if (!Busy) return;
        // Keep defeated units visible through simultaneous strikes, even
        // though those entities are already absent in the authoritative row.
        foreach (var cue in _cues)
        {
            if (_elapsed >= cue.End) continue;
            float t = Clamp((_elapsed - cue.Begin) / cue.Span);
            int id = cue.Id;
            switch (cue.Kind)
            {
                case "unit_died":
                case "hero_died":
                    var dead = _previous?.View["entities"]?[id.ToString()];
                    if (dead?["cardId"] == null) break;
                    var card = _library.Get((string)dead["cardId"]!);
                    var rect = Motion(id, Lane((int)dead["owner"]! == Seat, cue.Lane));
                    if (t < .85f)
                    {
                        var collapse = ScaleAt(rect, 1 - t * t);
                        collapse = Offset(collapse, 0, -47 * t);
                        PaintCard(card, collapse, dead);
                        Panel(collapse, Alpha(card.Tint, t), default, 7);
                    }
                    if (t > 0) Shards(rect.GetCenter(), card.Tint, t);
                    break;
                case "hero_deployed":
                case "unit_summoned":
                case "unit_moved":
                    if (t == 0 || Entity(id)?["slot"] == null) break;
                    bool mine = (int)Entity(id)["owner"]! == Seat;
                    var dest = Lane(mine, (int)Entity(id)["slot"]!);
                    bool moving = cue.Kind == "unit_moved";
                    if (!moving && _cues.Any(c => c.Id == id && c.Kind == "unit_moved"))
                    {
                        if (_elapsed >= .35f) break;
                        dest = Lane(mine, cue.Lane);
                    }
                    var start = dest.GetCenter() + new Vector2(0, mine ? 171 : -171);
                    if (moving)
                    {
                        var spawn = _cues.FirstOrDefault(c => c.Id == id && c.Kind == "unit_summoned");
                        start = spawn == null ? Site(id) : Lane(mine, spawn.Lane).GetCenter();
                    }
                    var at = start.Lerp(dest.GetCenter(), Ease(t));
                    float zoom = (moving ? 1 : .22f + .78f * Ease(t)) + .12f * Mathf.Sin(t * Mathf.Pi);
                    var b = Center(at, dest.Size * zoom);
                    var face = Face(id);
                    PaintCard(face, b, Entity(id), true);
                    if (t > .4f) Shards(at, face.Tint, (t - .4f) / .6f);
                    break;
            }
        }
        foreach (var cue in _cues)
        {
            if (_elapsed < cue.Begin || _elapsed >= cue.End) continue;
            float t = (_elapsed - cue.Begin) / cue.Span;
            var to = Site(cue.Id);
            switch (cue.Kind)
            {
                case "struck":
                    var from = Site(cue.Source);
                    Color hue = from.Y > 317 ? Aqua : Coral;
                    var a = from.Lerp(to, Ease((t - .35f) / .64f));
                    var b = from.Lerp(to, Clamp(t / .48f));
                    DrawLine(a, b, Alpha(hue, .25f), 22, true);
                    DrawLine(a, b, hue, 7, true);
                    DrawLine(a, b, Ivory, 2, true);
                    Spark(b, 15 * (1 - t), Ivory);
                    break;
                case "damaged":
                case "healed":
                case "buffed":
                case "silenced":
                    var color = cue.Kind == "damaged" ? Coral : Aqua;
                    string value = cue.Kind switch
                    {
                        "buffed" => "强化",
                        "silenced" => "沉默",
                        "healed" => $"+{cue.Amount}",
                        _ => $"−{cue.Amount}"
                    };
                    Shards(to, color, t);
                    float dy = to.Y > 90 ? -55 : 45;
                    var p = to + new Vector2(0, dy * Ease(t));
                    Glow(p, 150, 100, Alpha(Ink, 1 - t));
                    Text(value, p.X, p.Y, (int)(48 - 13 * t), Alpha(color, Clamp((1 - t) * 3)));
                    break;
                case "card_played":
                    if (Entity(cue.Id)?["cardId"] == null) break;
                    var card = Face(cue.Id);
                    float scale = .35f + .65f * Mathf.Sin(t * Mathf.Pi);
                    var point = new Vector2(800, 317);
                    Glow(point, 700, 450, Alpha(card.Tint, .66f));
                    PaintCard(card, Center(point, new Vector2(162, 242) * scale), lit: true);
                    Shards(point, card.Tint, t);
                    break;
            }
        }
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
