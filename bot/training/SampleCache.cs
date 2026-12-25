using System.IO.Compression;
using System.Text.Json;

namespace Prismfront.Bot.Training;

// Persist complete games before assigning TD targets or separating training
// and validation. Reusing a batch must not depend on worker count or epochs.
internal sealed record Trajectory(List<ValueTraining.Frame> Frames, float Outcome);

internal sealed class SampleCache(string directory, BotProfile policy, int seed, int size)
{
    private sealed record Source(Guid Game, Guid Bot, Guid Trainer, string Profile, int Seed, int Size);
    private sealed record Batch(Source Source, int Start, Trajectory[] Games);
    private readonly Source _source = new(typeof(GameMatch).Module.ModuleVersionId,
        typeof(RankedBot).Module.ModuleVersionId, typeof(Arena).Module.ModuleVersionId,
        policy.Fingerprint(), seed, size);
    private static readonly JsonSerializerOptions Json = new(BotProfile.Json) { WriteIndented = false };
    private string PathFor(int start, int count) => Path.Combine(directory, $"value-{start:D6}-{count}.json.gz");

    public Trajectory[]? Read(int start, int count)
    {
        string path = PathFor(start, count);
        if (!File.Exists(path)) return null;
        using var input = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        var batch = JsonSerializer.Deserialize<Batch>(input, Json);
        if (batch == null || batch.Source != _source || batch.Start != start || batch.Games.Length != count)
            throw new InvalidDataException($"Mismatched self-play cache at {path}. Use the original build, profile, seed and features.");
        foreach (var game in batch.Games)
            if (game == null || game.Outcome is not (0 or .5f or 1) || game.Frames.Count is < 1 or > 512 ||
                game.Frames.Any(frame => frame == null || frame.Input.Length != 2 * size || !frame.Input.All(float.IsFinite)))
                throw new InvalidDataException($"Invalid self-play data at {path}.");
        return batch.Games;
    }

    public void Write(int start, Trajectory[] games)
    {
        Directory.CreateDirectory(directory);
        string path = PathFor(start, games.Length);
        string temp = path + "." + Path.GetRandomFileName() + ".tmp";
        try
        {
            using (var output = new GZipStream(File.Create(temp), CompressionLevel.Fastest))
                JsonSerializer.Serialize(output, new Batch(_source, start, games), Json);
            File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }
}
