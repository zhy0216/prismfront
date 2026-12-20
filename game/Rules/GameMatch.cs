using System.Text.Json.Nodes;

namespace Prismfront;

public sealed record SubmitResult(bool Ok, string Reason, JsonArray Events);

/// <summary>Authoritative PF1 rules shared by local matches, network hosts and simulations.</summary>
public sealed partial class GameMatch
{
    /// <summary>Validate before any changes. Each successful submission produces exactly one event batch.</summary>
    public SubmitResult Submit(int seat, JsonObject intent)
    {
        static SubmitResult Fail(string reason) => new(false, reason, []);
        if (Winner != null) return Fail("game_over");
        if (seat is not (0 or 1)) return Fail("wrong_player");
        if (intent["t"] is not JsonValue value || !value.TryGetValue<string>(out var type))
            return Fail("unknown_intent");
        if (PendingInput != null && type is not ("respond" or "concede")) return Fail("awaiting_input");

        switch (type)
        {
            case "draft":
                if (DraftHero(seat, intent["hero"]) is string draftError) return Fail(draftError);
                break;
            case "draft_setup":
                if (ConfirmDraftSetup(seat, intent) is string setupError) return Fail(setupError);
                break;
            case "deploy":
                var picks = (intent["picks"] ?? intent["placements"]) as JsonArray;
                if (Deploy(seat, picks) is string deployError) return Fail(deployError);
                break;
            case "play_card":
                if (ActionError(seat) is string playError) return Fail(playError);
                if (ReadEntity(intent["card"]) is not Entity card) return Fail("unknown_entity");
                if (card.Zone != $"p{seat}:hand") return Fail("wrong_zone");
                int slot = Number(intent["slot"] ?? intent["at"]) ?? -1;
                if (CardError(card, slot, out _) is string cardError) return Fail(cardError);
                Play(card, slot);
                break;
            case "shift":
            case "tower_skill":
                if (ActionError(seat) is string towerError) return Fail(towerError);
                if (UseTowerSkill(seat, intent) is string invalid) return Fail(invalid);
                break;
            case "use_skill":
                if (ActionError(seat) is string skillError) return Fail(skillError);
                if (ReadEntity(intent["hero"]) is not Entity hero) return Fail("unknown_entity");
                if (UseSkill(seat, hero, intent["chosen"]) is string failure) return Fail(failure);
                break;
            case "pass":
                if (ActionError(seat) is string passError) return Fail(passError);
                Pass(seat);
                break;
            case "respond":
                if (Respond(seat, intent["chosen"]) is string choiceError) return Fail(choiceError);
                break;
            case "concede":
                Finish(1 - seat);
                break;
            default:
                return Fail("unknown_intent");
        }

        Seq++;
        var events = EventLog;
        EventLog = [];
        return new(true, "", events);
    }

    // Reject malformed protocol values instead of truncating or throwing on remote input.
    private static int? Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    private Entity? ReadEntity(JsonNode? node) =>
        Number(node) is int id ? Entities.GetValueOrDefault(id) : null;

    private string? Respond(int seat, JsonNode? chosen)
    {
        if (PendingInput == null) return "not_suspended";
        if (Number(PendingInput["player"]) != seat) return "wrong_player";

        // Compare by JSON value, but resume with the authority's own typed option.
        var options = PendingInput["options"]!.AsArray();
        var selected = options.FirstOrDefault(option => JsonNode.DeepEquals(option, chosen));
        if (chosen == null)
        {
            if (options.Count > 0 && !(bool)PendingInput["optional"]!) return "invalid_choice";
        }
        else if (selected == null) return "invalid_choice";

        var prompt = PendingInput;
        Effects.Respond(selected);
        // Publish only completed board choices. A spell may affect neighbors first,
        // or produce no new effect at all on its actual target.
        if (PendingInput == null && Number(selected) is int pick &&
            (string?)prompt["kind"] is "select_target" or "select_slot" &&
            ReadEntity(prompt["source"]) is { Definition.Kind: "spell" } spell)
        {
            var choice = new JsonObject { ["name"] = "spell_targeted", ["source"] = spell.Id };
            if ((string?)prompt["kind"] == "select_slot") choice["slot"] = pick;
            else if (Number(prompt["firstTarget"]) is int first)
            {
                choice["target"] = first;
                choice["second"] = pick;
            }
            else choice["target"] = pick;
            EventLog.Add(choice);
        }
        return null;
    }
}
