using System.Text.Json.Nodes;
using Godot;

namespace Prismfront;

public partial class SessionCli : Node
{
    private readonly string[] _args = OS.GetCmdlineUserArgs();

    private string Option(string name, string fallback)
    {
        string key = "--" + name;
        for (int i = 1; i < _args.Length; ++i)
        {
            if (_args[i].StartsWith(key + "=", StringComparison.Ordinal))
                return _args[i][(key.Length + 1)..];
            if (_args[i] == key)
            {
                if (i + 1 < _args.Length && !_args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    return _args[i + 1];
                throw new ArgumentException($"{key} 需要参数值");
            }
        }
        return fallback;
    }

    private int Number(string name, int fallback, int min = 1)
    {
        if (int.TryParse(Option(name, fallback.ToString()), out var value) && value >= min) return value;
        throw new ArgumentException($"--{name} 需要大于等于 {min} 的整数");
    }

    public override void _Ready()
    {
        try
        {
            string preset = Option("preset", "concentrated");
            bool draftServer = _args.Contains("--draft") && (_args[0] == "server" || _args.Contains("--server"));
            int seed = Number("seed", draftServer ? Random.Shared.Next(1, int.MaxValue) : 1, 0);
            if (!GameMatch.Presets.TryGetProperty(preset, out _))
                throw new ArgumentException($"未知预构筑 {preset}");
            switch (_args[0])
            {
                case "play" or "sim":
                    bool roundRobin = _args.Contains("--round-robin");
                    string initiative = Option("initiative", MatchRules.ActionOrder);
                    string p0 = Option("p0", "greedy"), p1 = Option("p1", roundRobin ? "greedy" : "random");
                    if (initiative is not (MatchRules.ActionOrder or "alternate" or "first_passer"))
                        throw new ArgumentException("--initiative 可选 action_order、alternate 或 first_passer");
                    if (p0 is not ("greedy" or "random") || p1 is not ("greedy" or "random"))
                        throw new ArgumentException("--p0 与 --p1 可选 greedy 或 random");
                    bool play = _args[0] == "play";
                    int deckCount = GameMatch.Presets.EnumerateObject().Count();
                    int defaultGames = roundRobin ? deckCount * (deckCount - 1) * 20 : play ? 1 : 1000;
                    var sim = new Simulation(preset, seed, Number("games", defaultGames), Number("max-steps", 512),
                        initiative, p0, p1, _args.Contains("--preset-all") || Option("presets", "") == "all",
                        play || _args.Contains("--step"), roundRobin);
                    GetTree().Quit(sim.Run(writeReport: !play) ? 0 : 1);
                    return;
                case "replay":
                    if (_args.Length < 2) throw new ArgumentException("请提供战报文件路径");
                    string json = File.ReadAllText(ProjectSettings.GlobalizePath(_args[1]));
                    Simulation.Replay(JsonNode.Parse(json)!.AsObject(), _args.Contains("--step"));
                    break;
                case "server":
                case "online" when _args.Contains("--server"):
                    Serve(preset, seed, Number("port", RoomTransport.DefaultPort));
                    return;
                case "online":
                    SessionTests.Online(preset, seed, Number("port", RoomTransport.DefaultPort));
                    break;
                case "test-ranked" when Option("mailbox", "") is { Length: > 0 } mailbox:
                    SessionTests.AccountSync(Number("port", RankedProtocol.Port), Option("profiles", ""), mailbox);
                    break;
                case "test-ranked":
                    SessionTests.Ranked(Number("port", RankedProtocol.Port), Option("profiles", ""), _args.Contains("--restart"));
                    break;
                case "test-session":
                    SessionTests.Run();
                    break;
                default:
                    throw new ArgumentException("命令可选 play、sim、online、server、replay、test-session");
            }
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PrintErr(error.ToString());
            GetTree().Quit(1);
        }
    }

    private void Serve(string preset, int seed, int port)
    {
        if (port > 65535) throw new ArgumentException("无效端口");
        var server = new MatchSession();
        AddChild(server);
        server.Status += text => { if (text != "") GD.Print(text); };
        server.Finished += result =>
        {
            GD.Print($"MATCH_OVER winner={result["winner"]} reason={result["reason"]} seq={result["seq"]}");
            // Let ENet send the terminal projection before the process exits.
            GetTree().CreateTimer(1).Timeout += () => GetTree().Quit();
        };
        server.Start("server", preset, seed, $"127.0.0.1:{port}", draft: _args.Contains("--draft"));
        if (!server.IsListening) GetTree().Quit(1);
    }
}
