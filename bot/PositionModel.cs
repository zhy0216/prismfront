using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Prismfront.Bot;

// One network estimates a position with actions left. The other estimates a
// board after both players have passed, when unspent crystals have no value.
internal sealed record PositionModel(ValueNetwork Active, ValueNetwork End)
{
    internal void Validate()
    {
        if (GameMatch.HeroColors.Count != PositionFeatures.HeroCount || Active == null || End == null)
            throw new InvalidDataException("Incompatible position model.");
        Active.Validate();
        End.Validate();
    }
}

internal sealed record ValueNetwork(
    [property: JsonConverter(typeof(WeightRows))] float[][] Weights, float[] Bias, float[] Output)
{
    internal void Validate()
    {
        static bool Valid(float[]? row, int size) =>
            row?.Length == size && row.All(value => float.IsFinite(value) && Math.Abs(value) <= 100);
        if (Weights == null || Weights.Length is < 1 or > 64 ||
            !Valid(Bias, Weights.Length) || !Valid(Output, Weights.Length) ||
            Weights.Any(row => !Valid(row, 2 * PositionFeatures.Size)))
            throw new InvalidDataException("Invalid position network.");
    }

    internal static float Activate(float x) => x >= 0 ? x : x * .07f;

    // Score both perspectives with the same weights. Swapping every seat
    // feature must negate the log odds, including the initiative features.
    internal static (float First, float Second) Project(ReadOnlySpan<float> board, ReadOnlySpan<float> row, float bias)
    {
        const int n = PositionFeatures.Size;
        Vector<float> first = default, second = default;
        for (int i = 0; i < n; i += Vector<float>.Count)
        {
            var left = new Vector<float>(board[i..]);
            var right = new Vector<float>(board[(i + n)..]);
            var own = new Vector<float>(row[i..]);
            var rival = new Vector<float>(row[(i + n)..]);
            first += left * own + right * rival;
            second += right * own + left * rival;
        }
        return (bias + Vector.Sum(first), bias + Vector.Sum(second));
    }

    internal float Score(ReadOnlySpan<float> board)
    {
        float value = 0;
        for (int k = 0; k < Weights.Length; ++k)
        {
            var (a, b) = Project(board, Weights[k], Bias[k]);
            value += Output[k] * (Activate(a) - Activate(b));
        }
        return value;
    }
}

// Keep one row per unit in an otherwise indented, self-contained profile.
internal sealed class WeightRows : JsonConverter<float[][]>
{
    public override float[][]? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<float[][]>(ref reader, options);

    public override void Write(Utf8JsonWriter writer, float[][] rows, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var row in rows) writer.WriteRawValue(JsonSerializer.SerializeToUtf8Bytes(row));
        writer.WriteEndArray();
    }
}
