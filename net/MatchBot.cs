using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Both strategies see only a player's projection and legal moves.</summary>
internal sealed class MatchBot(string strategy = "greedy", int seed = 1)
{
    private readonly Random _random = new(seed);

    public static int Actor(GameMatch game) => game.Winner != null ? -1 :
        game.PendingInput?["player"]?.GetValue<int>() ??
        (game.Phase == "deploy" ? Array.IndexOf(game.Deployed, false) : game.Priority);

    public static JsonObject Fallback(JsonObject view, JsonObject legal)
    {
        if (view["pendingInput"] is JsonObject prompt)
        {
            var options = prompt["options"]!.AsArray();
            bool skip = prompt["optional"]!.GetValue<bool>() || options.Count == 0;
            return new() { ["t"] = "respond", ["chosen"] = skip ? null : options[0]?.DeepClone() };
        }
        if (view["phase"]!.ToString() != "deploy") return new() { ["t"] = "pass" };
        var picks = new JsonArray();
        int seat = legal["player"]!.GetValue<int>();
        var row = view["slots"]![seat]!.AsArray();
        var deploy = legal["deploy"]!;
        int required = deploy["required"]!.GetValue<int>();
        for (int slot = 0; slot < row.Count && picks.Count < required; ++slot)
            if (row[slot] == null)
                picks.Add(new JsonObject { ["hero"] = deploy["heroes"]![picks.Count]!.DeepClone(), ["slot"] = slot });
        return new() { ["t"] = "deploy", ["picks"] = picks };
    }

    public JsonObject Choose(JsonObject view, JsonObject legal)
    {
        if (view["pendingInput"] is JsonObject prompt)
        {
            // Damage spells can target either base or units. Prefer enemy targets.
            int enemy = 1 - legal["player"]!.GetValue<int>();
            var options = prompt["options"]!.AsArray();
            var target = options.FirstOrDefault(x => x?.ToString() == view["players"]![enemy]!["baseId"]!.ToString())
                ?? options.FirstOrDefault(x => x != null && view["entities"]![x.ToString()]?["owner"]?.GetValue<int>() == enemy)
                ?? options.FirstOrDefault();
            return new() { ["t"] = "respond", ["chosen"] = target?.DeepClone() };
        }
        if (view["phase"]!.ToString() == "deploy") return Fallback(view, legal);
        var moves = legal["playCard"]!.AsArray().OfType<JsonObject>()
            .Where(m => m["legal"]!.GetValue<bool>()).ToList();
        JsonObject pass = new() { ["t"] = "pass" };
        if (moves.Count == 0) return pass;
        if (strategy == "random")
        {
            int index = _random.Next(moves.Count + 1);
            return index == moves.Count ? pass : moves[index]["intent"]!.AsObject();
        }
        var best = moves.MaxBy(m => view["entities"]![m["card"]!.ToString()]!["tags"]!["cost"]!.GetValue<int>());
        return best!["intent"]!.AsObject();
    }
}
