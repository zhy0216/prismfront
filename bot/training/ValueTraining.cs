using System.Numerics;
using System.Text.Json.Nodes;

namespace Prismfront.Bot.Training;

internal static class ValueTraining
{
    private const int Size = PositionFeatures.Size;
    internal sealed record Frame(float[] Input, bool Closes);
    internal sealed record FitReport(string Network, int Seen, int Training, int Validation,
        double? StartingLoss, int BestEpoch, List<double> ValidationLoss);
    private sealed record Example(float[] Input, float Score, bool Test);

    internal static Frame Capture(JsonObject view, JsonObject move)
    {
        var trial = new GameMatch(view);
        bool passed = (int)view["consecutivePasses"]! > 0;
        float[] row = new float[Size * 2];
        void Snapshot(bool after)
        {
            for (int side = 0; side < 2; ++side)
            {
                int hand = (int)view["zoneCounts"]![$"p{side}:hand"]!;
                PositionFeatures.Write(trial, side, hand, passed, row.AsSpan(side * Size), after);
            }
        }
        Snapshot(false);
        trial.ResolveRound();
        Snapshot(true);
        return new(row, passed && (string?)move["t"] == "pass");
    }

    // Sample uniformly with bounded memory. Split by match before sampling so
    // that states from one trajectory cannot appear in both sets.
    internal sealed class Buffer(int capacity, Random random)
    {
        private readonly List<Example> _samples = [];
        private int _seen;

        public void Add(float[] input, float score, bool test)
        {
            ++_seen;
            if (_samples.Count < capacity) _samples.Add(new(input, score, test));
            else
            {
                int i = random.Next(_seen);
                if (i < capacity) _samples[i] = new(input, score, test);
            }
        }

        public ValueNetwork Fit(string name, ValueNetwork? initial, int epochs, CancellationToken stop,
            Action<FitReport> report)
        {
            var train = _samples.Where(s => !s.Test).ToArray();
            var test = _samples.Where(s => s.Test).ToArray();
            if (train.Length == 0 || test.Length == 0) throw new InvalidDataException("No train/test positions.");
            Console.WriteLine($"value/{name} observations={_seen} training={train.Length} test={test.Length}");

            // Estimate one scale per feature across both seats. Fold it into
            // the exported layer so that inference works on unscaled inputs.
            var mean = new double[Size];
            var square = new double[Size];
            foreach (var sample in train)
                for (int j = 0; j < sample.Input.Length; j++)
                {
                    double x = sample.Input[j];
                    mean[j % Size] += x;
                    square[j % Size] += x * x;
                }
            var scale = new double[Size];
            for (int j = 0; j < Size; ++j)
            {
                mean[j] /= 2 * train.Length;
                double variance = square[j] / (2 * train.Length) - mean[j] * mean[j];
                // A feature absent from this batch can still have a useful
                // learned weight. Leave its scale invertible when resuming.
                scale[j] = variance < .00005 ? (initial == null ? 0 : 1) : 1 / Math.Max(.55, Math.Sqrt(variance));
            }
            foreach (var sample in _samples)
            {
                stop.ThrowIfCancellationRequested();
                for (int j = 0; j < sample.Input.Length; j++)
                    sample.Input[j] = (float)((sample.Input[j] - mean[j % Size]) * scale[j % Size]);
            }

            var network = new Learner(random, mean, scale, initial);
            var losses = new List<double>();
            ValueNetwork? best = initial;
            double? startingLoss = initial == null ? null : network.Loss(test);
            double minimum = startingLoss ?? double.PositiveInfinity;
            if (startingLoss.HasValue)
                Console.WriteLine(FormattableString.Invariant($"value/{name} epoch=0 testLoss={minimum:F6}"));
            int last = 0;
            for (int epoch = 1; epoch <= epochs && epoch - last <= 4; ++epoch)
            {
                random.Shuffle(train);
                network.Train(train, stop);
                double loss = network.Loss(test);
                if (!double.IsFinite(loss)) throw new InvalidDataException($"Invalid loss in {name}.");
                losses.Add(loss);
                Console.WriteLine(FormattableString.Invariant($"value/{name} epoch={epoch} testLoss={loss:F6}"));
                if (loss >= minimum) continue;
                minimum = loss;
                last = epoch;
                best = network.Export(mean, scale);
            }
            report(new(name, _seen, train.Length, test.Length, startingLoss, last, losses));
            return best ?? throw new InvalidDataException("No usable value model.");
        }
    }

    // One hidden layer and a shared output for both seats. Minimise binary
    // cross-entropy on the difference of the two outputs using Adam.
    private sealed class Learner
    {
        private const int Width = 2 * Size, Stride = Width + 2;
        private readonly int _units;
        private readonly float[] _parameters, _gradient, _first, _second;
        private int _steps;

        public Learner(Random random, double[] mean, double[] scale, ValueNetwork? initial)
        {
            _units = initial?.Weights.Length ?? 32;
            _parameters = new float[_units * Stride];
            _gradient = new float[_parameters.Length];
            _first = new float[_parameters.Length];
            _second = new float[_parameters.Length];
            if (initial != null)
            {
                // Invert Export for this batch's normalisation. The old profile
                // remains immutable so it can also play in the validation arena.
                for (int k = 0; k < _units; ++k)
                {
                    var w = _parameters.AsSpan(k * Stride, Stride);
                    double bias = initial.Bias[k];
                    for (int i = 0; i < Width; ++i)
                    {
                        float weight = initial.Weights[k][i];
                        w[i] = (float)(weight / scale[i % Size]);
                        bias += weight * mean[i % Size];
                    }
                    w[Width] = (float)bias;
                    w[Width + 1] = initial.Output[k];
                }
                return;
            }
            int features = scale.Count(s => s > 0);
            float Normal() => (float)(Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) *
                Math.Cos(2 * Math.PI * random.NextDouble()));
            for (int offset = 0; offset < _parameters.Length; offset += Stride)
            {
                for (int j = 0; j < Width; ++j) _parameters[offset + j] = Normal() / MathF.Sqrt(Math.Max(1, features));
                _parameters[offset + Width + 1] = .15f * Normal();
            }
        }

        private float Predict(Example sample, bool backward)
        {
            ReadOnlySpan<float> input = sample.Input;
            Span<float> a = stackalloc float[_units], b = stackalloc float[_units];
            float logit = 0;
            for (int k = 0; k < _units; k++)
            {
                var w = _parameters.AsSpan(k * Stride, Stride);
                (a[k], b[k]) = ValueNetwork.Project(input, w, w[Width]);
                logit += w[Width + 1] * (ValueNetwork.Activate(a[k]) - ValueNetwork.Activate(b[k]));
            }
            if (!backward) return logit;
            float error = 1 / (1 + MathF.Exp(-logit)) - sample.Score;
            for (int k = 0; k < _units; k++)
            {
                var grad = _gradient.AsSpan(k * Stride, Stride);
                float delta = error * _parameters[k * Stride + Width + 1];
                float da = delta * (a[k] >= 0 ? 1 : .07f), db = delta * (b[k] >= 0 ? 1 : .07f);
                grad[Width + 1] += error * (ValueNetwork.Activate(a[k]) - ValueNetwork.Activate(b[k]));
                grad[Width] += da - db;
                for (int i = 0; i < Size; i += Vector<float>.Count)
                {
                    var left = new Vector<float>(input[i..]);
                    var right = new Vector<float>(input[(i + Size)..]);
                    var x = grad[i..];
                    var y = grad[(i + Size)..];
                    (new Vector<float>(x) + da * left - db * right).CopyTo(x);
                    (new Vector<float>(y) + da * right - db * left).CopyTo(y);
                }
            }
            return logit;
        }

        internal double Loss(Example[] examples) => examples.Average(sample =>
        {
            double z = Predict(sample, false);
            return Math.Max(0, z) - sample.Score * z + Math.Log(1 + Math.Exp(-Math.Abs(z)));
        });

        internal void Train(Example[] samples, CancellationToken stop)
        {
            const int batch = 512;
            for (int start = 0; start < samples.Length; start += batch)
            {
                stop.ThrowIfCancellationRequested();
                int count = Math.Min(batch, samples.Length - start);
                Array.Clear(_gradient);
                for (int i = 0; i < count; ++i) Predict(samples[start + i], true);
                ++_steps;
                float rate = .0022f * MathF.Sqrt(1 - MathF.Pow(.995f, _steps)) / (1 - MathF.Pow(.9f, _steps));
                for (int i = 0; i < _parameters.Length; i++)
                {
                    float g = _gradient[i] / count;
                    _first[i] = .9f * _first[i] + .1f * g;
                    _second[i] = .995f * _second[i] + .005f * g * g;
                    _parameters[i] -= rate * _first[i] / (MathF.Sqrt(_second[i]) + 1e-6f) + .00005f * _parameters[i];
                }
            }
        }

        internal ValueNetwork Export(double[] mean, double[] scale)
        {
            var result = new ValueNetwork(new float[_units][], new float[_units], new float[_units]);
            for (int k = 0; k < _units; ++k)
            {
                var w = _parameters.AsSpan(k * Stride, Stride);
                var row = result.Weights[k] = new float[Width];
                double bias = w[Width];
                for (int i = 0; i < Width; ++i)
                {
                    row[i] = (float)(w[i] * scale[i % Size]);
                    bias -= row[i] * mean[i % Size];
                }
                result.Bias[k] = (float)bias;
                result.Output[k] = w[Width + 1];
            }
            result.Validate();
            return result;
        }
    }

    internal static PositionModel Fit(Arena arena, BotProfile policy, int seed, int games, int epochs,
        CancellationToken stop, Action<FitReport> report)
    {
        var active = new Buffer(350_000, new Random(seed));
        var end = new Buffer(50_000, new Random(seed ^ 0x22ca));
        arena.Observe(policy, seed, games, (i, frames, score) =>
        {
            foreach (var frame in frames)
            {
                bool test = i % 11 == 0;
                active.Add(frame.Input, score, test);
                if (!frame.Closes) continue;
                var row = (float[])frame.Input.Clone();
                PositionFeatures.Close(row);
                end.Add(row, score, test);
            }
            if ((i + 1) % 256 == 0 || i + 1 == games) Console.WriteLine($"value/self-play {i + 1}/{games}");
        });
        var initial = policy.Planning?.Model;
        return new(active.Fit("active", initial?.Active, epochs, stop, report),
            end.Fit("end", initial?.End, epochs, stop, report));
    }
}
