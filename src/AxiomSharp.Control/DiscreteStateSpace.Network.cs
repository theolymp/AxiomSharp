using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>A block of a multi-rate network: a discrete model that samples at $\tau + jT_i$ and holds its output in between.</summary>
/// <param name="System">The model with its sample time $T_i$.</param>
/// <param name="Offset">The first sampling instant $\tau$, $0 \le \tau &lt; T_i$.</param>
public sealed record MultiRateBlock(DiscreteStateSpace System, Rational Offset = default);

public sealed partial class DiscreteStateSpace
{
    /// <summary>
    /// The exact lifted model of any series, parallel and feedback network of blocks with rational sample times and offsets. With the stacked
    /// block inputs $u$ and outputs $y$ (in the order of <paramref name="blocks"/>), external input $r$ and external output $w$ the wiring is
    /// $u = Ky + Er$ and $w = Fy + Gr$; every signal is held between its samples.
    /// </summary>
    /// <remarks>
    /// The input $r$ is sampled at $jT_r$ and the output $w$ read at $jT_w$, after all blocks that sample at that instant. Blocks that sample
    /// at the same instant are solved together (their algebraic loop); the others hold. The common period $L$ is the least common multiple of
    /// all sample times; the result has sample time $L$, the $L/T_r$ input samples of one period stacked as its input and the $L/T_w$
    /// output samples as its output. Its state is the states of the blocks, followed by the held output of every block with a positive offset.
    /// Feedback is negative where $K$ has negative entries.
    /// </remarks>
    /// <param name="blocks">The blocks, at least one.</param>
    /// <param name="k">$K$, block inputs by block outputs.</param>
    /// <param name="e">$E$, block inputs by external inputs.</param>
    /// <param name="f">$F$, external outputs by block outputs.</param>
    /// <param name="inputSampleTime">$T_r &gt; 0$.</param>
    /// <param name="outputSampleTime">$T_w &gt; 0$.</param>
    /// <param name="direct">$G$, external outputs by external inputs; zero without it.</param>
    /// <exception cref="ArgumentException">The sizes do not fit, or an entry is not a rational number.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A time or offset is out of range, more than 16 stacked inputs or outputs, or more than
    /// <see cref="MaxResampleFactor"/> base steps in the common period.</exception>
    /// <exception cref="InvalidOperationException">An algebraic loop has no solution.</exception>
    public static DiscreteStateSpace LiftedNetwork(
        IReadOnlyList<MultiRateBlock> blocks, Matrix k, Matrix e, Matrix f, Rational inputSampleTime, Rational outputSampleTime, Matrix? direct = null)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(k);
        ArgumentNullException.ThrowIfNull(e);
        ArgumentNullException.ThrowIfNull(f);
        if (blocks.Count == 0 || blocks.Any(x => x?.System is null))
        {
            throw new ArgumentException("A network needs at least one block and no null entries.", nameof(blocks));
        }

        int count = blocks.Count;
        int inputs = blocks.Sum(x => x.System.Inputs), outputs = blocks.Sum(x => x.System.Outputs);
        int m = e.Columns, p = f.Rows;
        if (k.Rows != inputs || k.Columns != outputs || e.Rows != inputs || f.Columns != outputs
            || (direct is not null && (direct.Rows != p || direct.Columns != m)))
        {
            throw new ArgumentException($"The wiring needs K {inputs} by {outputs}, E {inputs} by m, F p by {outputs} and G p by m.");
        }

        if (!(inputSampleTime > Rational.Zero) || !(outputSampleTime > Rational.Zero))
        {
            throw new ArgumentOutOfRangeException(nameof(inputSampleTime), "The sample times must be positive.");
        }

        Rational step = Gcd(inputSampleTime, outputSampleTime), period = Lcm(inputSampleTime, outputSampleTime);
        foreach (var block in blocks)
        {
            if (block.Offset < Rational.Zero || block.Offset >= block.System.SampleTime)
            {
                throw new ArgumentOutOfRangeException(nameof(blocks), block.Offset, "An offset must be at least 0 and below the sample time of its block.");
            }

            step = Gcd(step, Gcd(block.System.SampleTime, block.Offset));
            period = Lcm(period, block.System.SampleTime);
        }

        var ticksExact = period / step;
        var references = period / inputSampleTime;
        var readings = period / outputSampleTime;
        if (ticksExact > MaxResampleFactor || references * m > 16 || readings * p > 16)
        {
            throw new ArgumentOutOfRangeException(nameof(blocks),
                $"The common period may hold at most 16 stacked inputs and outputs and {MaxResampleFactor} base steps.");
        }

        int ticks = (int)ticksExact.Numerator;
        int inEvery = (int)(inputSampleTime / step).Numerator, outEvery = (int)(outputSampleTime / step).Numerator;
        var every = blocks.Select(x => (int)(x.System.SampleTime / step).Numerator).ToArray();
        var first = blocks.Select(x => (int)(x.Offset / step).Numerator).ToArray();
        var a = blocks.Select(x => RMat.From(x.System.A)).ToArray();
        var b = blocks.Select(x => RMat.From(x.System.B)).ToArray();
        var c = blocks.Select(x => RMat.From(x.System.C)).ToArray();
        var d = blocks.Select(x => RMat.From(x.System.D)).ToArray();
        Rational[,] kk = RMat.From(k), ee = RMat.From(e), ff = RMat.From(f);
        var gg = direct is null ? new Rational[p, m] : RMat.From(direct);

        // where the signals of each block sit in u, y and the state
        var uAt = new int[count];
        var yAt = new int[count];
        var xAt = new int[count];
        var vAt = new int[count];
        int states = 0;
        for (int i = 0, ui = 0, yi = 0; i < count; i++)
        {
            (uAt[i], yAt[i], xAt[i]) = (ui, yi, states);
            ui += blocks[i].System.Inputs;
            yi += blocks[i].System.Outputs;
            states += blocks[i].System.States;
        }

        for (int i = 0; i < count; i++)
        {
            vAt[i] = states;
            states += first[i] > 0 ? blocks[i].System.Outputs : 0;
        }

        // every signal is a matrix over (state at the start of the period, stacked inputs)
        int nr = (int)references.Numerator, nw = (int)readings.Numerator;
        int width = states + (nr * m);
        Rational[,] Unit(int rows, int from)
        {
            var r = new Rational[rows, width];
            for (int i = 0; i < rows; i++)
            {
                r[i, from + i] = Rational.One;
            }

            return r;
        }

        var x = Enumerable.Range(0, count).Select(i => Unit(blocks[i].System.States, xAt[i])).ToArray();
        var y = new Rational[outputs, width];
        for (int i = 0; i < count; i++)
        {
            if (first[i] > 0)
            {
                Put(y, Unit(blocks[i].System.Outputs, vAt[i]), yAt[i], 0);
            }
        }

        var w = new Rational[nw * p, width];
        var reference = new Rational[m, width];
        var solved = new Dictionary<string, Rational[,]>();
        for (int t = 0, sample = 0, reading = 0; t < ticks; t++)
        {
            if (t % inEvery == 0)
            {
                reference = Unit(m, states + (sample++ * m));
            }

            var now = Enumerable.Range(0, count).Where(i => t >= first[i] && (t - first[i]) % every[i] == 0).ToArray();
            if (now.Length > 0)
            {
                // y_S = C x_S + D (K y + E r), with y = (new y_S, held rest)
                var rows = now.SelectMany(i => Enumerable.Range(yAt[i], blocks[i].System.Outputs)).ToArray();
                var held = (Rational[,])y.Clone();
                foreach (var r in rows)
                {
                    for (int j = 0; j < width; j++)
                    {
                        held[r, j] = Rational.Zero;
                    }
                }

                var outside = RMat.Add(RMat.Mul(kk, held), RMat.Mul(ee, reference));
                var free = new Rational[rows.Length, width];
                var gain = new Rational[rows.Length, outputs];
                for (int n = 0, row = 0; n < now.Length; n++)
                {
                    int i = now[n], ni = blocks[i].System.Inputs, pi = blocks[i].System.Outputs;
                    Put(free, RMat.Add(RMat.Mul(c[i], x[i]), RMat.Mul(d[i], Rows(outside, uAt[i], ni))), row, 0);
                    Put(gain, RMat.Mul(d[i], Rows(kk, uAt[i], ni)), row, 0);
                    row += pi;
                }

                var key = string.Join(",", now);
                if (!solved.TryGetValue(key, out var inverse))
                {
                    var loop = RMat.Identity(rows.Length);
                    for (int i = 0; i < rows.Length; i++)
                    {
                        for (int j = 0; j < rows.Length; j++)
                        {
                            loop[i, j] -= gain[i, rows[j]];
                        }
                    }

                    solved[key] = inverse = RMat.Inverse(loop)
                        ?? throw new InvalidOperationException("The algebraic loop has no solution: I - D K is singular for the blocks that sample together.");
                }

                var next = RMat.Mul(inverse, free);
                for (int r = 0; r < rows.Length; r++)
                {
                    for (int j = 0; j < width; j++)
                    {
                        y[rows[r], j] = next[r, j];
                    }
                }

                var u = RMat.Add(RMat.Mul(kk, y), RMat.Mul(ee, reference));
                foreach (var i in now)
                {
                    x[i] = RMat.Add(RMat.Mul(a[i], x[i]), RMat.Mul(b[i], Rows(u, uAt[i], blocks[i].System.Inputs)));
                }
            }

            if (t % outEvery == 0)
            {
                Put(w, RMat.Add(RMat.Mul(ff, y), RMat.Mul(gg, reference)), reading++ * p, 0);
            }
        }

        var end = new Rational[states, width];
        for (int i = 0; i < count; i++)
        {
            Put(end, x[i], xAt[i], 0);
            if (first[i] > 0)
            {
                Put(end, Rows(y, yAt[i], blocks[i].System.Outputs), vAt[i], 0);
            }
        }

        Steps.Add($"Lifting the network of {count} blocks over the common period {period}: {nr} input and {nw} output samples");
        return new DiscreteStateSpace(
            RMat.ToMatrix(Slice(end, 0, states)),
            RMat.ToMatrix(Slice(end, states, nr * m)),
            RMat.ToMatrix(Slice(w, 0, states)),
            RMat.ToMatrix(Slice(w, states, nr * m)),
            period,
            blocks.All(x => x.System.IsExact));
    }

    private static Rational Lcm(Rational x, Rational y) => x * y / Gcd(x, y);

    private static Rational[,] Rows(Rational[,] source, int row, int rows)
    {
        var r = new Rational[rows, source.GetLength(1)];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < r.GetLength(1); j++)
            {
                r[i, j] = source[row + i, j];
            }
        }

        return r;
    }
}
