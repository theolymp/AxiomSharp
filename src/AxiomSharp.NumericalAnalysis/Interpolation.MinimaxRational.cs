using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

public static partial class Interpolation
{
    /// <summary>A rational function $p/q$ with a small maximal error, see <see cref="MinimaxRational(Rational[], Rational[], int, int, EvaluationContext)"/>.</summary>
    /// <param name="Numerator">The polynomial $p$.</param>
    /// <param name="Denominator">The polynomial $q$, positive at the data; its largest coefficient has absolute value 1.</param>
    /// <param name="Error">The largest $|f(x)-p(x)/q(x)|$ of the returned function at the points (for a function: at the sample points and extrema found).</param>
    /// <param name="LowerBound">No $p/q$ of these degrees with $q&gt;0$ at the points has a smaller maximal error than this number.</param>
    /// <param name="AlternationPoints">Increasing points at which the error has alternating signs and nearly the size of <paramref name="Error"/>.</param>
    /// <param name="PoleFree">Whether $q$ has no zero between the first and the last point (proved with a Sturm sequence).</param>
    public sealed partial record MinimaxRationalResult(
        Polynomial<Rational> Numerator, Polynomial<Rational> Denominator, Rational Error, Rational LowerBound,
        IReadOnlyList<Rational> AlternationPoints, bool PoleFree)
    {
        /// <summary>The value $p(x)/q(x)$.</summary>
        public Rational Evaluate(Rational x) => Numerator.Evaluate(x) / Denominator.Evaluate(x);
    }

    /// <summary>
    /// A rational function $p/q$ with $\deg p\le m$ and $\deg q\le n$ that minimises $\max_i|y_i-p(x_i)/q(x_i)|$ over the given points, where $q(x_i)&gt;0$.
    /// </summary>
    /// <remarks>
    /// Differential correction: a level $E$ can be undercut exactly if the linear program
    /// $\max t$ with $|y_iq(x_i)-p(x_i)|+t\,w_i\le E\,q(x_i)$, $|q_j|\le1$, $w_i&gt;0$, has a positive maximum, which then gives a better $p/q$.
    /// The linear programs are solved exactly. The optimum is in general irrational, so the result is the bracket
    /// <c>LowerBound</c> $\le E^*\le$ <c>Error</c>, equal to half of the digits of <paramref name="context"/> (default 30) relative to <c>Error</c>.
    /// A best approximation need not exist ($q(x_i)\to0$); the result is then a function whose error is close to the infimum.
    /// The condition $q&gt;0$ holds at the points only: <c>PoleFree</c> tells whether $q$ also has no zero between them.
    /// </remarks>
    /// <param name="xValues">At least $m+n+2$ distinct points, in any order.</param>
    /// <param name="yValues">The values at the points.</param>
    /// <param name="numeratorDegree">The largest degree $m$ of $p$.</param>
    /// <param name="denominatorDegree">The largest degree $n$ of $q$.</param>
    /// <param name="context">The number of digits.</param>
    public static MinimaxRationalResult MinimaxRational(
        Rational[] xValues, Rational[] yValues, int numeratorDegree, int denominatorDegree, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(xValues);
        ArgumentNullException.ThrowIfNull(yValues);
        ArgumentOutOfRangeException.ThrowIfNegative(numeratorDegree);
        ArgumentOutOfRangeException.ThrowIfNegative(denominatorDegree);
        CheckNodes(xValues, yValues);
        if (xValues.Length < numeratorDegree + denominatorDegree + 2)
        {
            throw new ArgumentException("At least numeratorDegree + denominatorDegree + 2 points are required.", nameof(xValues));
        }

        var points = new SortedList<Rational, Rational>();
        for (int i = 0; i < xValues.Length; i++)
        {
            points.Add(xValues[i], yValues[i]);
        }

        var start = MinimaxPolynomial(xValues, yValues, numeratorDegree).Polynomial;
        return RationalExchange(points, start, numeratorDegree, denominatorDegree, function: null, context);
    }

    /// <summary>
    /// A rational function $p/q$ with $\deg p\le m$, $\deg q\le n$ and no pole on $[a,b]$ that minimises $\max_{a\le x\le b}|f(x)-p(x)/q(x)|$.
    /// </summary>
    /// <remarks>
    /// The differential correction of <see cref="MinimaxRational(Rational[], Rational[], int, int, EvaluationContext)"/> runs on a few sample points, to which
    /// points with a larger error (samples and extrema located from difference quotients) and zeros of $q$ are added. <c>LowerBound</c> holds for every
    /// continuous $f$ up to the accuracy of its values; <c>Error</c> is the largest error at the sample points and the extrema found, which is the maximum
    /// for a smooth $f$ without details finer than the samples. The two usually agree to half of the digits.
    /// </remarks>
    /// <param name="function">The function $f$, continuous on $[a,b]$; its values should have twice the digits of <paramref name="context"/>.</param>
    /// <param name="a">The left end of the interval.</param>
    /// <param name="b">The right end of the interval.</param>
    /// <param name="numeratorDegree">The largest degree $m$ of $p$.</param>
    /// <param name="denominatorDegree">The largest degree $n$ of $q$.</param>
    /// <param name="context">The number of digits.</param>
    public static MinimaxRationalResult MinimaxRational(
        Func<Rational, Rational> function, Rational a, Rational b, int numeratorDegree, int denominatorDegree, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentOutOfRangeException.ThrowIfNegative(numeratorDegree);
        ArgumentOutOfRangeException.ThrowIfNegative(denominatorDegree);
        if (a >= b)
        {
            throw new ArgumentException("The interval needs a < b.", nameof(b));
        }

        int bits = NumericHelpers.Bits(context);
        int count = 64;
        while (count < 8 * (numeratorDegree + denominatorDegree + 2))
        {
            count *= 2;
        }

        // short fractions keep the linear programs small; the values carry the precision
        Func<Rational, Rational> rounded = x => NumericHelpers.Limit(function(x), bits);
        var points = Samples(rounded, a, b, count, 24);
        var start = MinimaxPolynomial(function, a, b, numeratorDegree, context).Polynomial;
        return RationalExchange(points, start, numeratorDegree, denominatorDegree, rounded, context);
    }

    /// <summary>A rational function with a small maximal error on $[a,b]$ for a symbolic function.</summary>
    /// <remarks><see cref="MinimaxRationalResult.ProveError(int, CancellationToken)"/> of the result proves an upper bound of the error on the whole interval
    /// and <see cref="MinimaxRationalResult.ProveLowerBound"/> a lower bound of the best error.</remarks>
    public static MinimaxRationalResult MinimaxRational(
        Expression function, Expression variable, Rational a, Rational b, int numeratorDegree, int denominatorDegree,
        EvaluationContext? context = null)
    {
        var own = context ?? EvaluationContext.Empty;
        return MinimaxRational(
                NumericHelpers.Func1(function, variable, own.WithDigits(2 * own.Digits)), a, b, numeratorDegree, denominatorDegree, own)
            .For(function, NumericHelpers.AsVariable(variable).Name, a, b, numeratorDegree, denominatorDegree);
    }

    // Differential correction on a working set of the points; points that violate the level of the set are added.
    private static MinimaxRationalResult RationalExchange(
        SortedList<Rational, Rational> points, Polynomial<Rational> start, int m, int n,
        Func<Rational, Rational>? function, EvaluationContext? context)
    {
        int digits = (context ?? EvaluationContext.Empty).Digits;
        int bits = NumericHelpers.Bits(context);
        var tolerance = Rational.One / Rational.Pow(10, Math.Max(2, digits / 2));
        var negligible = (Rational.One + Rational.Abs(points.Values.MaxBy(Rational.Abs))) / Rational.Pow(10, digits);
        var (first, last) = (points.Keys[0], points.Keys[points.Count - 1]);
        var delta = (last - first) / Rational.Pow(10, Math.Max(2, digits / 3));

        int size = Math.Min(points.Count, 2 * (m + n + 2) + 1);
        var working = new SortedList<Rational, Rational>();
        for (int i = 0; i < size; i++)
        {
            int k = (int)((long)i * (points.Count - 1) / (size - 1));
            working.Add(points.Keys[k], points.Values[k]);
        }

        var (p, q) = (start, Polynomial.Of(Rational.One));
        var lower = Rational.Zero;
        (Polynomial<Rational> P, Polynomial<Rational> Q, Rational Error, bool PoleFree)? best = null;
        for (int round = 0; ; round++)
        {
            (p, q, lower, var level) = Correct(working, p, q, m, n, lower, tolerance / 4, negligible, bits);
            bool poleFree = HasNoZero(q, first, last);
            var errors = points.Select(v => (X: v.Key, E: ErrorAt(v.Key, v.Value))).ToList();
            if (function is not null)
            {
                int known = errors.Count;
                for (int i = 1; i < known - 1; i++)
                {
                    if (errors[i].E is not { } e || errors[i - 1].E is not { } left || errors[i + 1].E is not { } right)
                    {
                        continue;
                    }

                    var height = Rational.Abs(e);
                    if (2 * height >= level && !height.IsZero && height >= Rational.Abs(left) && height >= Rational.Abs(right)
                        && Newton(function, x => p.Evaluate(x) / q.Evaluate(x), first, last, delta, 48, errors[i].X, points[errors[i].X]) is { } x
                        && !points.ContainsKey(x))
                    {
                        var y = function(x);
                        points.Add(x, y);
                        errors.Add((x, ErrorAt(x, y)));
                    }
                }

                // a zero of q between the samples becomes a point, where q has to be positive
                if (!poleFree && errors.All(e => e.E is not null) && NearZero(q, first, last) is var zero && !points.ContainsKey(zero))
                {
                    var y = function(zero);
                    points.Add(zero, y);
                    errors.Add((zero, ErrorAt(zero, y)));
                }

                errors.Sort((u, v) => u.X.CompareTo(v.X));
            }

            bool positive = errors.All(e => e.E is not null);
            var error = positive ? errors.Max(e => Rational.Abs(e.E!.Value)) : Rational.Zero;

            // for given points q has to be positive at the points only, for a function on the whole interval
            if (positive && (function is null || poleFree) && (best is not { } b0 || error < b0.Error))
            {
                best = (p, q, error, poleFree);
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula("Level on the working set and lower bound",
                    $@"E \approx {level.ToDouble():G6},\quad E^* \ge {lower.ToDouble():G6}", rule: "differential correction");
            }

            if (best is { } done && (done.Error <= lower * (1 + tolerance) || done.Error <= negligible))
            {
                break;
            }

            // the largest violation of every run of equal signs joins the working set
            var added = false;
            (Rational X, Rational Size)? peak = null;
            var negative = false;
            foreach (var (x, e) in errors)
            {
                if (e is null)
                {
                    added |= working.TryAdd(x, points[x]);
                }
                else if (Rational.Abs(e.Value) > level)
                {
                    if (peak is { } old && negative != e.Value.IsNegative)
                    {
                        added |= working.TryAdd(old.X, points[old.X]);
                        peak = null;
                    }

                    if (peak is not { } current || Rational.Abs(e.Value) > current.Size)
                    {
                        (peak, negative) = ((x, Rational.Abs(e.Value)), e.Value.IsNegative);
                    }
                }
            }

            if (peak is { } final)
            {
                added |= working.TryAdd(final.X, points[final.X]);
            }

            // the cap only matters if a pole keeps moving between the points
            if (!added || round == 40)
            {
                break;
            }
        }

        if (best is not { } result)
        {
            // every candidate had a pole: the polynomial is the fallback
            var error = points.Max(v => Rational.Abs(v.Value - start.Evaluate(v.Key)));
            result = (start, Polynomial.Of(Rational.One), error, true);
        }

        var alternation = new List<(Rational X, Rational E)>();
        var threshold = result.Error * (1 - new Rational(1, 1_000_000));
        foreach (var (x, y) in points)
        {
            var e = y - result.P.Evaluate(x) / result.Q.Evaluate(x);
            if (!e.IsZero && Rational.Abs(e) >= threshold && (alternation.Count == 0 || alternation[^1].E.IsNegative != e.IsNegative))
            {
                alternation.Add((x, e));
            }
        }

        return new MinimaxRationalResult(
            result.P, result.Q, result.Error, lower < result.Error ? lower : result.Error, [.. alternation.Select(v => v.X)], result.PoleFree);

        Rational? ErrorAt(Rational x, Rational y)
        {
            var below = q.Evaluate(x);
            return below.IsZero || below.IsNegative ? null : y - p.Evaluate(x) / below;
        }
    }

    // Differential correction on fixed points until the bracket [lower, error] is narrow. A lower bound stays valid when points are added.
    private static (Polynomial<Rational> P, Polynomial<Rational> Q, Rational Lower, Rational Error) Correct(
        SortedList<Rational, Rational> points, Polynomial<Rational> p, Polynomial<Rational> q, int m, int n,
        Rational lower, Rational tolerance, Rational negligible, int bits)
    {
        var x = points.Keys.ToArray();
        var y = points.Values.ToArray();
        var below = x.Select(q.Evaluate).ToArray();
        if (below.Any(v => v.IsZero || v.IsNegative))
        {
            (q, below) = (Polynomial.Of(Rational.One), [.. x.Select(_ => Rational.One)]);
        }

        var error = Largest(p, q);

        // exact reproduction: y q = p with q > 0
        if (lower.IsZero && !error.IsZero)
        {
            var (t, u) = Program(x, y, m, n, null, below);
            if (!t.IsZero)
            {
                var (exactP, exactQ) = Split(u, m, n, null);
                return (exactP, exactQ, Rational.Zero, Rational.Zero);
            }
        }

        // the second half bisects, which ends also when the infimum is not attained and the correction is slow
        for (int step = 0; step < 100 && error > negligible && error - lower > tolerance * error; step++)
        {
            var level = Coarse(step < 30 ? error * (1 - tolerance) : (lower + error) / 2, 64);
            if (level <= lower)
            {
                break;
            }

            var weights = x.Select(v => Coarse(q.Evaluate(v), 20)).ToArray();
            var (t, u) = Program(x, y, m, n, level, weights);
            if (t.IsZero)
            {
                lower = level;
                continue;
            }

            var (nextP, nextQ) = Split(u, m, n, bits);
            var next = x.All(v => nextQ.SignAt(v) > 0) ? Largest(nextP, nextQ) : level;
            if (next >= level)
            {
                (nextP, nextQ) = Split(u, m, n, null);
                next = Largest(nextP, nextQ);
            }

            (p, q, error) = (nextP, nextQ, next);
        }

        return (p, q, lower, error);

        Rational Largest(Polynomial<Rational> top, Polynomial<Rational> bottom) =>
            Enumerable.Range(0, x.Length).Max(i => Rational.Abs(y[i] - top.Evaluate(x[i]) / bottom.Evaluate(x[i])));
    }

    // p and q from the solution of the linear program, scaled to a largest coefficient of q of size 1
    private static (Polynomial<Rational> P, Polynomial<Rational> Q) Split(Rational[] u, int m, int n, int? bits)
    {
        var scale = Enumerable.Range(m + 1, n + 1).Max(i => Rational.Abs(u[i]));
        var all = u.Select(v => bits is { } b ? NumericHelpers.Limit(v / scale, b) : v / scale).ToArray();
        return (Polynomial.Of(all[..(m + 1)]), Polynomial.Of(all[(m + 1)..(m + n + 2)]));
    }

    // a positive number rounded down to about the given number of significant bits; keeps the linear programs small
    private static Rational Coarse(Rational value, int bits)
    {
        int shift = bits - (int)(value.Numerator.GetBitLength() - value.Denominator.GetBitLength());
        return shift >= 0
            ? new Rational((value.Numerator << shift) / value.Denominator, BigInteger.One << shift)
            : new Rational((value.Numerator / (value.Denominator << -shift)) << -shift, BigInteger.One);
    }

    // Maximises t over u = (p, q, t) with |y q - p| + t w <= level q (without a level: y q = p and t <= q) and |q_j| <= 1.
    // Solved as the dual min b.l, A^T l = (0,...,0,1), l >= 0, which has only m + n + 3 rows; its multipliers are u.
    private static (Rational T, Rational[] U) Program(Rational[] x, Rational[] y, int m, int n, Rational? level, Rational[] weights)
    {
        int size = m + n + 3;
        var columns = new List<(Rational[] A, Rational Cost)>();
        for (int i = 0; i < x.Length; i++)
        {
            var powers = new Rational[Math.Max(m, n) + 1];
            powers[0] = Rational.One;
            for (int k = 1; k < powers.Length; k++)
            {
                powers[k] = powers[k - 1] * x[i];
            }

            foreach (var sign in (ReadOnlySpan<int>)[1, -1])
            {
                var row = new Rational[size];
                for (int k = 0; k <= m; k++)
                {
                    row[k] = -sign * powers[k];
                }

                var factor = sign * y[i] - (level ?? Rational.Zero);
                for (int k = 0; k <= n; k++)
                {
                    row[m + 1 + k] = factor * powers[k];
                }

                row[size - 1] = level is null ? Rational.Zero : weights[i];
                columns.Add((row, Rational.Zero));
            }

            if (level is null)
            {
                var row = new Rational[size];
                for (int k = 0; k <= n; k++)
                {
                    row[m + 1 + k] = -powers[k];
                }

                row[size - 1] = Rational.One;
                columns.Add((row, Rational.Zero));
            }
        }

        for (int k = 0; k <= n; k++)
        {
            foreach (var sign in (ReadOnlySpan<int>)[1, -1])
            {
                var row = new Rational[size];
                row[m + 1 + k] = sign;
                columns.Add((row, Rational.One));
            }
        }

        // revised simplex; the columns from columns.Count on are the artificial unit vectors
        var inverse = new Rational[size][];
        var basis = new int[size];
        var value = new Rational[size];
        for (int r = 0; r < size; r++)
        {
            inverse[r] = new Rational[size];
            inverse[r][r] = Rational.One;
            basis[r] = columns.Count + r;
        }

        value[size - 1] = Rational.One;
        Run(phase: 1);

        // artificial variables left at 0 are replaced
        for (int r = 0; r < size; r++)
        {
            if (basis[r] < columns.Count)
            {
                continue;
            }

            for (int j = 0; j < columns.Count; j++)
            {
                var direction = Direction(j);
                if (!direction[r].IsZero)
                {
                    Pivot(r, j, direction);
                    break;
                }
            }
        }

        var u = Run(phase: 2);
        return (u[size - 1], u);

        Rational[] Run(int phase)
        {
            int degenerate = 0;
            while (true)
            {
                var multipliers = new Rational[size];
                for (int r = 0; r < size; r++)
                {
                    var cost = basis[r] >= columns.Count ? (phase == 1 ? Rational.One : Rational.Zero)
                        : phase == 1 ? Rational.Zero : columns[basis[r]].Cost;
                    if (!cost.IsZero)
                    {
                        for (int k = 0; k < size; k++)
                        {
                            multipliers[k] += cost * inverse[r][k];
                        }
                    }
                }

                // the most negative reduced cost; after many steps without progress the first one, which cannot cycle
                int entering = -1;
                var most = Rational.Zero;
                for (int j = 0; j < columns.Count; j++)
                {
                    var reduced = phase == 1 ? Rational.Zero : columns[j].Cost;
                    var a = columns[j].A;
                    for (int k = 0; k < size; k++)
                    {
                        if (!a[k].IsZero && !multipliers[k].IsZero)
                        {
                            reduced -= multipliers[k] * a[k];
                        }
                    }

                    if (reduced < most)
                    {
                        (entering, most) = (j, reduced);
                        if (degenerate > 2 * size)
                        {
                            break;
                        }
                    }
                }

                if (entering < 0)
                {
                    return multipliers;
                }

                var direction = Direction(entering);
                int leaving = -1;
                var ratio = Rational.Zero;
                for (int r = 0; r < size; r++)
                {
                    if (direction[r].IsZero || direction[r].IsNegative)
                    {
                        continue;
                    }

                    var next = value[r] / direction[r];
                    if (leaving < 0 || next < ratio || (next == ratio && basis[r] < basis[leaving]))
                    {
                        (leaving, ratio) = (r, next);
                    }
                }

                if (leaving < 0)
                {
                    throw new InvalidOperationException("The linear program of the differential correction is unbounded.");
                }

                degenerate = ratio.IsZero ? degenerate + 1 : 0;
                Pivot(leaving, entering, direction);
            }
        }

        Rational[] Direction(int j)
        {
            var a = columns[j].A;
            var direction = new Rational[size];
            for (int k = 0; k < size; k++)
            {
                if (!a[k].IsZero)
                {
                    for (int r = 0; r < size; r++)
                    {
                        direction[r] += inverse[r][k] * a[k];
                    }
                }
            }

            return direction;
        }

        void Pivot(int row, int column, Rational[] direction)
        {
            var scale = Rational.One / direction[row];
            for (int k = 0; k < size; k++)
            {
                inverse[row][k] *= scale;
            }

            value[row] *= scale;
            for (int r = 0; r < size; r++)
            {
                if (r != row && !direction[r].IsZero)
                {
                    for (int k = 0; k < size; k++)
                    {
                        inverse[r][k] -= direction[r] * inverse[row][k];
                    }

                    value[r] -= direction[r] * value[row];
                }
            }

            basis[row] = column;
        }
    }

    private static bool HasNoZero(Polynomial<Rational> q, Rational a, Rational b) =>
        q.SignAt(a) != 0 && Polynomial.CountRoots(q.SturmSequence(), a, b) == 0;

    // a point at or close to the first zero of q in [a, b]
    private static Rational NearZero(Polynomial<Rational> q, Rational a, Rational b)
    {
        if (q.SignAt(a) == 0)
        {
            return a;
        }

        var sturm = q.SturmSequence();
        for (int i = 0; i < 30; i++)
        {
            var middle = (a + b) / 2;
            if (q.SignAt(middle) <= 0)
            {
                return middle;
            }

            if (Polynomial.CountRoots(sturm, a, middle) > 0)
            {
                b = middle;
            }
            else
            {
                a = middle;
            }
        }

        return (a + b) / 2;
    }
}
