using System.Numerics;
using System.Text.Json.Nodes;

namespace Prismfront.Bot.Training;

internal static class ValueTraining
{
    internal sealed record Frame(float[] Input, bool Closes);
    internal sealed record FitReport(string Network, int Seen, int Training, int Validation,
        double? StartingLoss, int BestEpoch, List<double> ValidationLoss);
    private sealed record Example(float[] Input, float Score, bool Test);

    internal static Frame Capture(JsonObject view, JsonObject move, int observer, int size)
    {
        var trial = new GameMatch(view);
        if (size == HandFeatures.Size)
        {
            foreach (var node in view["zones"]![$"p{observer}:hand"]!.AsArray())
                trial.CopyVisible(view, (int)node!);
            for (int side = 0; side < 2; ++side)
                foreach (var node in view["zones"]![$"p{side}:fountain"]!.AsArray())
                {
                    var hero = trial.CopyVisible(view, (int)node!);
                    hero.RespawnAt = (int?)view["entities"]![hero.Id.ToString()]!["respawnAt"];
                }
        }
        bool passed = (int)view["consecutivePasses"]! > 0;
        float[] row = new float[size * 2];
        void Snapshot(bool after)
        {
            for (int side = 0; side < 2; ++side)
            {
                int hand = (int)view["zoneCounts"]![$"p{side}:hand"]!;
                var fields = row.AsSpan(side * size, size);
                PositionFeatures.Write(trial, side, hand, passed, fields, after);
                if (size == HandFeatures.Size)
                    HandFeatures.Write(trial, side, hand, fields, after, observer == side,
                        (string)view["deckLists"]![side]!["heroes"]![2]!);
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
            int size = train[0].Input.Length / 2;
            if ((initial != null && initial.Size != size) || _samples.Any(row => row.Input.Length != size * 2))
                throw new InvalidDataException("Mismatched training feature sets.");
            var mean = new double[size];
            var square = new double[size];
            foreach (var sample in train)
                for (int j = 0; j < sample.Input.Length; j++)
                {
                    double x = sample.Input[j];
                    mean[j % size] += x;
                    square[j % size] += x * x;
                }
            var scale = new double[size];
            for (int j = 0; j < size; ++j)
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
                    sample.Input[j] = (float)((sample.Input[j] - mean[j % size]) * scale[j % size]);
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
        private readonly int _size, _width, _stride;
        private readonly int _units;
        private readonly float[] _parameters, _gradient, _first, _second;
        private int _steps;

        public Learner(Random random, double[] mean, double[] scale, ValueNetwork? initial)
        {
            _size = mean.Length;
            _width = 2 * _size;
            _stride = _width + 2;
            _units = initial?.Weights.Length ?? 32;
            _parameters = new float[_units * _stride];
            _gradient = new float[_parameters.Length];
            _first = new float[_parameters.Length];
            _second = new float[_parameters.Length];
            if (initial != null)
            {
                // Invert Export for this batch's normalisation. The old profile
                // remains immutable so it can also play in the validation arena.
                for (int k = 0; k < _units; ++k)
                {
                    var w = _parameters.AsSpan(k * _stride, _stride);
                    double bias = initial.Bias[k];
                    for (int i = 0; i < _width; ++i)
                    {
                        float weight = initial.Weights[k][i];
                        w[i] = (float)(weight / scale[i % _size]);
                        bias += weight * mean[i % _size];
                    }
                    w[_width] = (float)bias;
                    w[_width + 1] = initial.Output[k];
                }
                return;
            }
            int features = scale.Count(s => s > 0);
            float Normal() => (float)(Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) *
                Math.Cos(2 * Math.PI * random.NextDouble()));
            for (int offset = 0; offset < _parameters.Length; offset += _stride)
            {
                for (int j = 0; j < _width; ++j) _parameters[offset + j] = Normal() / MathF.Sqrt(Math.Max(1, features));
                _parameters[offset + _width + 1] = .15f * Normal();
            }
        }

        private float Predict(Example sample, bool backward)
        {
            ReadOnlySpan<float> input = sample.Input;
            Span<float> a = stackalloc float[_units], b = stackalloc float[_units];
            float logit = 0;
            for (int k = 0; k < _units; k++)
            {
                var w = _parameters.AsSpan(k * _stride, _stride);
                (a[k], b[k]) = ValueNetwork.Project(input, w, w[_width]);
                logit += w[_width + 1] * (ValueNetwork.Activate(a[k]) - ValueNetwork.Activate(b[k]));
            }
            if (!backward) return logit;
            float error = 1 / (1 + MathF.Exp(-logit)) - sample.Score;
            for (int k = 0; k < _units; k++)
            {
                var grad = _gradient.AsSpan(k * _stride, _stride);
                float delta = error * _parameters[k * _stride + _width + 1];
                float da = delta * (a[k] >= 0 ? 1 : .07f), db = delta * (b[k] >= 0 ? 1 : .07f);
                grad[_width + 1] += error * (ValueNetwork.Activate(a[k]) - ValueNetwork.Activate(b[k]));
                grad[_width] += da - db;
                for (int i = 0; i < _size; i += Vector<float>.Count)
                {
                    var left = new Vector<float>(input[i..]);
                    var right = new Vector<float>(input[(i + _size)..]);
                    var x = grad[i..];
                    var y = grad[(i + _size)..];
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
                var w = _parameters.AsSpan(k * _stride, _stride);
                var row = result.Weights[k] = new float[_width];
                double bias = w[_width];
                for (int i = 0; i < _width; ++i)
                {
                    row[i] = (float)(w[i] * scale[i % _size]);
                    bias -= row[i] * mean[i % _size];
                }
                result.Bias[k] = (float)bias;
                result.Output[k] = w[_width + 1];
            }
            result.Validate();
            return result;
        }
    }

    // Preserve the old score at epoch zero. Pad each seat independently so the
    // rival's first features do not get mistaken for our new hand features.
    internal static ValueNetwork Extend(ValueNetwork source)
    {
        if (source.Size == HandFeatures.Size) return source;
        float[] Pad(float[] row)
        {
            var padded = new float[2 * HandFeatures.Size];
            for (int side = 0; side < 2; ++side)
                Array.Copy(row, side * source.Size, padded, side * HandFeatures.Size, source.Size);
            return padded;
        }
        return source with { Weights = source.Weights.Select(Pad).ToArray() };
    }

    // A single hidden layer with a linear readout can evaluate the weighted
    // average of two independently trained models in one pass. Pairing hidden
    // units by index would incorrectly assume that they learned the same thing.
    internal static PositionModel Combine(PositionModel first, PositionModel second, double share)
    {
        if (!double.IsFinite(share) || share is <= 0 or >= 1)
            throw new ArgumentOutOfRangeException(nameof(share));
        ValueNetwork Join(ValueNetwork a, ValueNetwork b)
        {
            if (a.Weights.Length + b.Weights.Length > ValueNetwork.MaxUnits)
                throw new InvalidDataException($"Combined networks must fit the {ValueNetwork.MaxUnits}-unit limit per phase.");
            if (a.Size != b.Size) { a = Extend(a); b = Extend(b); }
            return new(a.Weights.Concat(b.Weights).Select(row => row.ToArray()).ToArray(), [.. a.Bias, .. b.Bias],
                [.. a.Output.Select(v => (float)((1 - share) * v)), .. b.Output.Select(v => (float)(share * v))]);
        }
        var combined = new PositionModel(Join(first.Active, second.Active), Join(first.End, second.End));
        combined.Validate();
        return combined;
    }

    // The network predicts seat 0 throughout a trajectory. Priority changes
    // and quick actions do not change the perspective of the target.
    internal static float[] Targets(IReadOnlyList<Frame> frames, float outcome, PositionModel? teacher,
        double lambda, bool test)
    {
        var labels = new float[frames.Count];
        if (test || lambda == 1)
        {
            Array.Fill(labels, outcome);
            return labels;
        }
        ArgumentNullException.ThrowIfNull(teacher);
        int size = teacher.Active.Size;
        Span<float> board = stackalloc float[2 * size];
        double target = outcome;
        for (int i = frames.Count - 1; i >= 0; --i)
        {
            labels[i] = (float)target;
            if (i == 0) break;
            var next = frames[i];
            next.Input.CopyTo(board);
            // Observers can change between snapshots. Bootstrap from public
            // information only, retaining the observer's cards in the input.
            if (size == HandFeatures.Size)
            {
                HandFeatures.HideCards(board[..size]);
                HandFeatures.HideCards(board[size..]);
            }
            if (next.Closes) PositionFeatures.Close(board);
            var network = next.Closes ? teacher.End : teacher.Active;
            double prediction = 1 / (1 + Math.Exp(-network.Score(board)));
            target = lambda * target + (1 - lambda) * prediction;
        }
        return labels;
    }

    internal static PositionModel Fit(Arena arena, BotProfile policy, int seed, int games, int epochs,
        bool useHand, double lambda, CancellationToken stop, Action<FitReport> report)
    {
        var initial = policy.Planning?.Model;
        if (useHand && initial != null) initial = new(Extend(initial.Active), Extend(initial.End));
        int size = useHand ? HandFeatures.Size : initial?.Active.Size ?? PositionFeatures.Size;
        var active = new Buffer(350_000, new Random(seed));
        var end = new Buffer(50_000, new Random(seed ^ 0x22ca));
        arena.Observe(policy, seed, games, size, (i, frames, score) =>
        {
            bool test = i % 11 == 0;
            var labels = Targets(frames, score, initial, lambda, test);
            for (int j = 0; j < frames.Count; ++j)
            {
                var frame = frames[j];
                active.Add(frame.Input, labels[j], test);
                if (!frame.Closes) continue;
                var row = (float[])frame.Input.Clone();
                PositionFeatures.Close(row);
                end.Add(row, labels[j], test);
            }
            if ((i + 1) % 256 == 0 || i + 1 == games) Console.WriteLine($"value/self-play {i + 1}/{games}");
        });
        return new(active.Fit("active", initial?.Active, epochs, stop, report),
            end.Fit("end", initial?.End, epochs, stop, report));
    }
}
