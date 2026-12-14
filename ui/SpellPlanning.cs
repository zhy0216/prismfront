using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    // Reuse the rules' public-board trial for aiming. No card leaves the hand
    // and the other player sees nothing until the final choice is committed.
    private JsonObject? SpellPrompt(int id)
    {
        var card = Face(id);
        if (!card.Spell) return null;
        var script = GameMatch.Cards.GetProperty(card.Id).GetProperty("script");
        bool targeted = script.TryGetProperty("target", out var domain);
        if (!targeted && !script.TryGetProperty("chooseOne", out _)) return null;
        var trial = GameMatch.Trial(View, id, 0)!;
        if (trial.PendingInput != null) return trial.PendingInput;
        // An effect on an entire row needs confirmation, not a rules-level response.
        int owner = domain.GetProperty("side").ValueEquals("friendly") ? Seat : 1 - Seat;
        return new()
        {
            ["player"] = Seat, ["source"] = id, ["kind"] = "group",
            ["options"] = View["zones"]![$"p{owner}:board"]!.DeepClone()
        };
    }

    private sealed record PlannedSpell(int Seat, int Source, int Sequence, JsonNode Choice, JsonNode? Second);
    private PlannedSpell? _plannedSpell;

    private void ConfirmSpell(JsonNode choice)
    {
        if (!Active || _cardPrompt == null || !_cardPrompt["options"]!.AsArray().Any(v => JsonNode.DeepEquals(v, choice)))
            return;
        if (GroupSpell)
        {
            Play(_selected, 0);
            return;
        }

        var first = _cardPrompt["firstTarget"];
        if (first == null)
        {
            var trial = GameMatch.Trial(View, _selected, 0)!;
            trial.Effects.Respond(trial, choice);
            if (trial.PendingInput != null)
            {
                _cardPrompt = trial.PendingInput;
                _hits.Clear();
                return;
            }
        }
        Play(_selected, 0, new(Seat, _selected, (int)View["seq"]! + 1, first ?? choice, first == null ? null : choice));
    }

    // Match the existing play_card → respond protocol, including remote matches.
    // Never answer a different, timed-out or reconnected prompt with a stale choice.
    private void SubmitPlannedChoice(JsonObject view, int seat)
    {
        var plan = _plannedSpell!;
        _plannedSpell = null;
        if (!_session.CanSubmit || seat != plan.Seat || (int)view["seq"]! != plan.Sequence ||
            view["pendingInput"] is not JsonObject prompt || (int?)prompt["source"] != plan.Source ||
            (int?)prompt["player"] != seat || !prompt["options"]!.AsArray().Any(v => JsonNode.DeepEquals(v, plan.Choice)))
            return;
        if (plan.Second != null) _plannedSpell = new(seat, plan.Source, plan.Sequence + 1, plan.Second, null);
        _session.Submit(new() { ["seq"] = plan.Sequence, ["t"] = "respond", ["chosen"] = plan.Choice.DeepClone() });
    }
}
