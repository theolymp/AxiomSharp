using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>Proven bounds, in bits per use, on the capacity of a discrete memoryless channel.</summary>
/// <param name="Lower">A lower bound: the mutual information of <paramref name="Input"/>, rounded down.</param>
/// <param name="Upper">An upper bound: the largest divergence $D(W(\cdot|x) \| q)$ of a row from the output distribution of <paramref name="Input"/>, rounded up.</param>
/// <param name="Input">The input distribution that yields both bounds (nearly capacity achieving).</param>
public sealed partial record CapacityBounds(Rational Lower, Rational Upper, IReadOnlyList<Rational> Input);

/// <summary>
/// Capacities $C = \max_r I(X;Y)$ of discrete memoryless channels. A channel is a matrix $W(y|x)$ with one row per input.
/// The closed forms are exact expressions (bits by default); general channels get rigorous bounds, since for every input
/// distribution $r$ with output distribution $q$
/// $$\sum_x r_x D(W(\cdot|x)\|q) \le C \le \max_x D(W(\cdot|x)\|q).$$
/// </summary>
public static partial class ChannelCapacity
{
    /// <summary>The largest <c>digits</c> of <see cref="Bounds"/>.</summary>
    public const int MaxDigits = 100;

    /// <summary>Binary symmetric channel with crossover probability $p$: $C = 1 - H(p)$.</summary>
    public static Expression BinarySymmetric(Rational crossover, Expression? logBase = null)
    {
        CheckProbability(crossover, nameof(crossover));
        return (OneBit(logBase) - InformationMeasures.Entropy([crossover, 1 - crossover], logBase)).Simplify();
    }

    /// <summary>Binary erasure channel with erasure probability $\varepsilon$: $C = 1 - \varepsilon$ bits.</summary>
    public static Expression BinaryErasure(Rational erasure, Expression? logBase = null)
    {
        CheckProbability(erasure, nameof(erasure));
        return (Expression.Constant(1 - erasure) * OneBit(logBase)).Simplify();
    }

    /// <summary>
    /// Z-channel (the input 0 is always received, the input 1 turns into 0 with probability $p$):
    /// $C = \log_2\!\left(1 + (1-p)\, p^{p/(1-p)}\right)$, with $C = 1$ for $p = 0$ and $C = 0$ for $p = 1$.
    /// </summary>
    public static Expression ZChannel(Rational crossover, Expression? logBase = null)
    {
        CheckProbability(crossover, nameof(crossover));
        var bit = OneBit(logBase);
        if (crossover.IsZero)
        {
            return bit;
        }

        if (crossover.IsOne)
        {
            return Expression.Constant(Rational.Zero);
        }

        var p = Expression.Constant(crossover);
        var argument = 1 + Expression.Constant(1 - crossover) * Expression.Pow(p, Expression.Constant(crossover / (1 - crossover)));
        var b = logBase ?? Expression.Constant(2);
        return (Expression.Log(argument) / Expression.Log(b)).Simplify();
    }

    /// <summary>
    /// The capacity $\log |Y| - H(\text{row})$ of a weakly symmetric channel (all rows are permutations of each other and all
    /// column sums are equal), reached by the uniform input; null if the channel is not weakly symmetric.
    /// </summary>
    public static Expression? Symmetric(Rational[,] channel, Expression? logBase = null)
    {
        var rows = Rows(channel);
        var first = rows[0].Order().ToArray();
        int outputs = first.Length;
        var expected = new Rational(rows.Length, outputs);
        for (int y = 0; y < outputs; y++)
        {
            var sum = Rational.Zero;
            foreach (var row in rows)
            {
                sum += row[y];
            }

            if (sum != expected)
            {
                return null;
            }
        }

        if (rows.Any(r => !r.Order().SequenceEqual(first)))
        {
            return null;
        }

        var uniform = Enumerable.Repeat(new Rational(1, outputs), outputs).ToArray();
        return (InformationMeasures.Entropy(uniform, logBase) - InformationMeasures.Entropy(rows[0], logBase)).Simplify();
    }

    /// <summary>
    /// Proven bounds on the capacity in bits with <c>Upper - Lower</c> at most $10^{-\mathit{digits}}$. The input distribution is
    /// found by the Blahut-Arimoto iteration followed by Newton's method on the optimality conditions.
    /// </summary>
    /// <exception cref="InvalidOperationException">The requested width was not reached (nearly degenerate channels).</exception>
    public static CapacityBounds Bounds(Rational[,] channel, int digits = 20)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
        var w = Rows(channel);
        int inputs = w.Length, outputs = w[0].Length;
        int work = digits + 15;
        var epsilon = new Rational(1, BigInteger.Pow(10, work - 2));
        var tolerance = new Rational(1, BigInteger.Pow(10, digits));
        var ln2 = RationalMath.Ln(2, work);
        var r = Start(w);
        var scale = BigInteger.Pow(10, digits + 3);

        for (int iteration = 0; iteration < 100; iteration++)
        {
            var q = Output(w, r);
            var divergences = new Rational?[inputs];
            var information = Rational.Zero;
            Rational? largest = Rational.Zero;
            for (int x = 0; x < inputs; x++)
            {
                divergences[x] = Divergence(w[x], q, work);
                if (divergences[x] is not { } d)
                {
                    largest = null;
                    continue;
                }

                information += r[x] * d;
                if (largest is { } m && d > m)
                {
                    largest = d;
                }
            }

            if (largest is { } max)
            {
                var lower = (information - epsilon) / (ln2 + epsilon);
                var upper = (max + epsilon) / (ln2 - epsilon);
                var low = lower.IsPositive ? new Rational(Floor(lower * scale), scale) : Rational.Zero;
                var high = new Rational(Floor(upper * scale) + 1, scale);
                if (high - low <= tolerance)
                {
                    return new CapacityBounds(low, high, r);
                }
            }

            r = Newton(w, r, q, divergences, information, work);
        }

        throw new InvalidOperationException($"The capacity bounds did not reach {digits} digits.");
    }

    private static BigInteger Floor(Rational x)
    {
        var quotient = BigInteger.DivRem(x.Numerator, x.Denominator, out var remainder);
        return remainder.Sign < 0 ? quotient - 1 : quotient;
    }

    private static Expression OneBit(Expression? logBase) => InformationMeasures.Entropy([new Rational(1, 2), new Rational(1, 2)], logBase);

    private static void CheckProbability(Rational p, string name)
    {
        if (p.IsNegative || p > 1)
        {
            throw new ArgumentOutOfRangeException(name, p, "A probability lies in [0, 1].");
        }
    }

    private static Rational[][] Rows(Rational[,] channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        if (channel.GetLength(0) == 0 || channel.GetLength(1) == 0)
        {
            throw new ArgumentException("The channel needs at least one input and one output.", nameof(channel));
        }

        ArgumentNullException.ThrowIfNull(channel);
        return [.. Enumerable.Range(0, channel.GetLength(0)).Select(x =>
            ProbabilityVector.Validate(Enumerable.Range(0, channel.GetLength(1)).Select(y => channel[x, y]), nameof(channel)))];
    }

    private static Rational[] Output(Rational[][] w, Rational[] r)
    {
        var q = new Rational[w[0].Length];
        for (int x = 0; x < w.Length; x++)
        {
            if (r[x].IsZero)
            {
                continue;
            }

            for (int y = 0; y < q.Length; y++)
            {
                q[y] += r[x] * w[x][y];
            }
        }

        return q;
    }

    // in nats; null stands for infinity (an output of the row that the input distribution never produces)
    private static Rational? Divergence(Rational[] row, Rational[] q, int digits)
    {
        var sum = Rational.Zero;
        for (int y = 0; y < q.Length; y++)
        {
            if (row[y].IsZero)
            {
                continue;
            }

            if (q[y].IsZero)
            {
                return null;
            }

            sum += row[y] * RationalMath.Ln(row[y] / q[y], digits);
        }

        return RationalMath.Round(sum, digits);
    }

    // Blahut-Arimoto in double precision: only a starting point, the bounds are computed exactly afterwards
    private static Rational[] Start(Rational[][] w)
    {
        int inputs = w.Length, outputs = w[0].Length;
        var p = w.Select(row => row.Select(v => v.ToDouble()).ToArray()).ToArray();
        var copy = Enumerable.Range(0, inputs).Select(x => Enumerable.Range(0, x).Any(z => w[z].SequenceEqual(w[x]))).ToArray();
        var r = copy.Select(c => c ? 0.0 : 1.0).ToArray();
        var total = r.Sum();
        for (int x = 0; x < inputs; x++)
        {
            r[x] /= total;
        }

        var q = new double[outputs];
        var d = new double[inputs];
        for (int iteration = 0; iteration < 3000; iteration++)
        {
            Array.Clear(q);
            for (int x = 0; x < inputs; x++)
            {
                for (int y = 0; y < outputs; y++)
                {
                    q[y] += r[x] * p[x][y];
                }
            }

            double sum = 0;
            for (int x = 0; x < inputs; x++)
            {
                d[x] = 0;
                for (int y = 0; y < outputs; y++)
                {
                    if (p[x][y] > 0 && q[y] > 0)
                    {
                        d[x] += p[x][y] * Math.Log(p[x][y] / q[y]);
                    }
                }

                r[x] *= Math.Exp(d[x]);
                sum += r[x];
            }

            for (int x = 0; x < inputs; x++)
            {
                r[x] /= sum;
            }
        }

        return Normalize([.. r.Select(v => v > 1e-6 ? new Rational((long)Math.Round(v * 1e9), 1_000_000_000) : Rational.Zero)]);
    }

    private static Rational[] Normalize(Rational[] r)
    {
        var total = Rational.Zero;
        foreach (var v in r)
        {
            total += v;
        }

        if (total.IsOne)
        {
            return r;
        }

        return [.. r.Select(v => v / total)];
    }

    // Newton step for D(x) = C on the support and sum r = 1
    private static Rational[] Newton(Rational[][] w, Rational[] r, Rational[] q, Rational?[] d, Rational information, int digits)
    {
        var next = r.ToArray();
        bool added = false;
        var slack = new Rational(1, BigInteger.Pow(10, digits / 2));
        for (int x = 0; x < w.Length; x++)
        {
            if (r[x].IsZero && (d[x] is null || d[x]!.Value > information + slack)
                && !Enumerable.Range(0, w.Length).Any(z => !next[z].IsZero && w[z].SequenceEqual(w[x])))
            {
                next[x] = new Rational(1, 100);
                added = true;
            }
        }

        if (added)
        {
            return Normalize(next);
        }

        var support = Enumerable.Range(0, w.Length).Where(x => !r[x].IsZero).ToArray();
        int n = support.Length + 1;
        var a = new Rational[n][];
        for (int i = 0; i < n - 1; i++)
        {
            a[i] = new Rational[n + 1];
            for (int j = 0; j < n - 1; j++)
            {
                var sum = Rational.Zero;
                for (int y = 0; y < q.Length; y++)
                {
                    if (!q[y].IsZero)
                    {
                        sum += w[support[i]][y] * w[support[j]][y] / q[y];
                    }
                }

                a[i][j] = -RationalMath.Round(sum, digits);
            }

            a[i][n - 1] = -1;
            a[i][n] = information - d[support[i]]!.Value;
        }

        a[n - 1] = new Rational[n + 1];
        for (int j = 0; j < n - 1; j++)
        {
            a[n - 1][j] = 1;
        }

        var step = Solve(a, digits);

        // keep every probability positive; very small ones leave the support
        var damping = Rational.One;
        for (int i = 0; i < support.Length; i++)
        {
            var value = r[support[i]];
            if (step[i].IsNegative && value + step[i] * damping < value / 10)
            {
                damping = -(value * new Rational(9, 10)) / step[i];
            }
        }

        var floor = new Rational(1, BigInteger.Pow(10, digits - 3));
        for (int i = 0; i < support.Length; i++)
        {
            var value = RationalMath.Round(r[support[i]] + damping * step[i], digits);
            next[support[i]] = value < floor ? Rational.Zero : value;
        }

        return Normalize(next);
    }

    // Gaussian elimination of the augmented matrix; unknowns without a usable pivot get 0
    private static Rational[] Solve(Rational[][] a, int digits)
    {
        int n = a.Length;
        var negligible = new Rational(1, BigInteger.Pow(10, digits - 5));
        var pivots = new List<(int Row, int Column)>();
        int row = 0;
        for (int column = 0; column < n && row < n; column++)
        {
            int best = row;
            for (int i = row + 1; i < n; i++)
            {
                if (Rational.Abs(a[i][column]) > Rational.Abs(a[best][column]))
                {
                    best = i;
                }
            }

            if (Rational.Abs(a[best][column]) <= negligible)
            {
                continue;
            }

            (a[row], a[best]) = (a[best], a[row]);
            for (int i = 0; i < n; i++)
            {
                if (i == row || a[i][column].IsZero)
                {
                    continue;
                }

                var factor = a[i][column] / a[row][column];
                for (int j = column; j <= n; j++)
                {
                    a[i][j] = RationalMath.Round(a[i][j] - factor * a[row][j], digits + 5);
                }
            }

            pivots.Add((row, column));
            row++;
        }

        var solution = new Rational[n];
        foreach (var (i, j) in pivots)
        {
            solution[j] = a[i][n] / a[i][j];
        }

        return solution;
    }
}
