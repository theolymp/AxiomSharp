using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

public static partial class Interpolation
{
    /// <summary>The polynomial of a given degree with the smallest maximal error, see <see cref="MinimaxPolynomial(Rational[], Rational[], int)"/>.</summary>
    /// <param name="Polynomial">The polynomial $p$.</param>
    /// <param name="Error">The largest $|f(x)-p(x)|$ that was found.</param>
    /// <param name="LowerBound">No polynomial of this degree has a smaller maximal error than this number.</param>
    /// <param name="AlternationPoints">$n+2$ increasing points at which the error has alternating signs and at least the size of <paramref name="LowerBound"/>.</param>
    public sealed partial record MinimaxResult(Polynomial<Rational> Polynomial, Rational Error, Rational LowerBound, IReadOnlyList<Rational> AlternationPoints);

    /// <summary>
    /// The polynomial $p$ of degree $\le n$ that minimises $\max_i|y_i-p(x_i)|$ over the given points, exactly.
    /// </summary>
    /// <remarks>
    /// The minimum is characterised by $n+2$ points at which the error takes its largest size with alternating signs. The exchange algorithm solves
    /// $p(x_i)+(-1)^ih=y_i$ on $n+2$ points and replaces points by ones with a larger error until there are none; $|h|$ grows in every step, so it ends
    /// after finitely many steps with <c>Error</c> equal to <c>LowerBound</c>.
    /// </remarks>
    /// <param name="xValues">At least $n+2$ distinct points, in any order.</param>
    /// <param name="yValues">The values at the points.</param>
    /// <param name="degree">The largest degree $n$.</param>
    public static MinimaxResult MinimaxPolynomial(Rational[] xValues, Rational[] yValues, int degree)
    {
        ArgumentNullException.ThrowIfNull(xValues);
        ArgumentNullException.ThrowIfNull(yValues);
        ArgumentOutOfRangeException.ThrowIfNegative(degree);
        CheckNodes(xValues, yValues);
        if (xValues.Length < degree + 2)
        {
            throw new ArgumentException("At least degree + 2 points are required.", nameof(xValues));
        }

        var points = new SortedList<Rational, Rational>();
        for (int i = 0; i < xValues.Length; i++)
        {
            points.Add(xValues[i], yValues[i]);
        }

        return Exchange(points, degree, refine: null, bits: null, tolerance: Rational.Zero);
    }

    /// <summary>
    /// The polynomial $p$ of degree $\le n$ that minimises $\max_{a\le x\le b}|f(x)-p(x)|$ (Remez algorithm).
    /// </summary>
    /// <remarks>
    /// The exchange algorithm of <see cref="MinimaxPolynomial(Rational[], Rational[], int)"/> runs on sample points, to which the extrema of the error are added
    /// in every step, located from difference quotients. It ends when <c>Error</c> and <c>LowerBound</c> agree to half of the digits of
    /// <paramref name="context"/> (default 30). The lower bound holds for every continuous $f$ up to the accuracy of its values; <c>Error</c> is the largest
    /// error at the sample points and the extrema found, which is the maximum for a smooth $f$ without details finer than the samples.
    /// </remarks>
    /// <param name="function">The function $f$, continuous on $[a,b]$; its values should have twice the digits of <paramref name="context"/>.</param>
    /// <param name="a">The left end of the interval.</param>
    /// <param name="b">The right end of the interval.</param>
    /// <param name="degree">The largest degree $n$.</param>
    /// <param name="context">The number of digits.</param>
    public static MinimaxResult MinimaxPolynomial(Func<Rational, Rational> function, Rational a, Rational b, int degree, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentOutOfRangeException.ThrowIfNegative(degree);
        if (a >= b)
        {
            throw new ArgumentException("The interval needs a < b.", nameof(b));
        }

        int digits = (context ?? EvaluationContext.Empty).Digits;
        int bits = NumericHelpers.Bits(context);
        int count = 32;
        while (count < 8 * (degree + 2))
        {
            count *= 2;
        }

        var points = Samples(function, a, b, count, bits);
        var delta = (b - a) / Rational.Pow(10, Math.Max(2, digits / 3));
        return Exchange(points, degree, Refine, 2 * bits, Rational.One / Rational.Pow(10, Math.Max(2, digits / 2)));

        (Rational X, Rational Y)? Refine(Rational x, Rational y, Polynomial<Rational> p) =>
            Newton(function, p.Evaluate, a, b, delta, bits, x, y) is { } next ? (next, function(next)) : null;
    }

    // t^2 (3 - 2t) maps equidistant points to points that are dense at both ends, as the extrema of the error are
    private static SortedList<Rational, Rational> Samples(Func<Rational, Rational> function, Rational a, Rational b, int count, int bits)
    {
        var points = new SortedList<Rational, Rational>();
        for (int i = 0; i <= count; i++)
        {
            var t = new Rational(i, count);
            var x = i == 0 ? a : i == count ? b : NumericHelpers.Limit(a + (b - a) * t * t * (3 - 2 * t), bits);
            points[x] = function(x);
        }

        return points;
    }

    // one Newton step for the zero of the derivative of the error, from difference quotients of width delta
    private static Rational? Newton(
        Func<Rational, Rational> function, Func<Rational, Rational> approximant, Rational a, Rational b, Rational delta, int bits,
        Rational x, Rational y)
    {
        if (x - delta < a || x + delta > b)
        {
            return null;
        }

        var middle = y - approximant(x);
        var left = function(x - delta) - approximant(x - delta);
        var right = function(x + delta) - approximant(x + delta);
        var curvature = left - 2 * middle + right;
        if (curvature.IsZero)
        {
            return null;
        }

        var next = NumericHelpers.Limit(x - delta * (right - left) / (2 * curvature), bits);
        return next <= a || next >= b || next == x ? null : next;
    }

    /// <summary>The polynomial of degree $\le n$ with the smallest maximal error on $[a,b]$ for a symbolic function (Remez algorithm).</summary>
    /// <remarks><see cref="MinimaxResult.ProveError(int, CancellationToken)"/> of the result proves an upper bound of the error on the whole interval.</remarks>
    public static MinimaxResult MinimaxPolynomial(
        Expression function, Expression variable, Rational a, Rational b, int degree, EvaluationContext? context = null)
    {
        var own = context ?? EvaluationContext.Empty;
        return MinimaxPolynomial(NumericHelpers.Func1(function, variable, own.WithDigits(2 * own.Digits)), a, b, degree, own)
            .For(function, NumericHelpers.AsVariable(variable).Name, a, b, degree);
    }

    // Exchange algorithm on the points; refine proposes a further point near a local maximum of the error.
    private static MinimaxResult Exchange(
        SortedList<Rational, Rational> points, int degree,
        Func<Rational, Rational, Polynomial<Rational>, (Rational X, Rational Y)?>? refine, int? bits, Rational tolerance)
    {
        int size = degree + 2;
        var reference = Enumerable.Range(0, size).Select(i => points.Keys[(int)((long)i * (points.Count - 1) / (size - 1))]).ToArray();
        for (int round = 0; ; round++)
        {
            var (p, level) = Level(reference, [.. reference.Select(x => points[x])], bits);
            level = Rational.Abs(level);
            var errors = points.Select(q => (X: q.Key, E: q.Value - p.Evaluate(q.Key))).ToList();
            if (refine is not null)
            {
                int known = errors.Count;
                for (int i = 1; i < known - 1; i++)
                {
                    var size0 = Rational.Abs(errors[i].E);
                    bool peak = 2 * size0 >= level && !size0.IsZero && size0 >= Rational.Abs(errors[i - 1].E) && size0 >= Rational.Abs(errors[i + 1].E);
                    if (peak && refine(errors[i].X, points[errors[i].X], p) is { } found && points.TryAdd(found.X, found.Y))
                    {
                        errors.Add((found.X, found.Y - p.Evaluate(found.X)));
                    }
                }

                errors.Sort((u, v) => u.X.CompareTo(v.X));
            }

            var worst = errors.MaxBy(e => Rational.Abs(e.E));
            var error = Rational.Abs(worst.E);
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Levelled error and largest error", $@"|h| \approx {level.ToDouble():G6},\quad \max|f-p| \approx {error.ToDouble():G6}", rule: "exchange algorithm");
            }

            // the cap only guards the version with refinement, the other one always ends by itself
            if (error <= level * (1 + tolerance) || (refine is not null && (round == 60 || error <= tolerance * tolerance * Rational.Abs(points.Values.MaxBy(Rational.Abs)))))
            {
                return new MinimaxResult(p, error, level < error ? level : error, reference);
            }

            reference = Next(errors, reference, level, worst.X);
        }
    }

    // p(x_i) + (-1)^i h = y_i on n + 2 points; the polynomial is rounded if bits are given
    private static (Polynomial<Rational> P, Rational H) Level(Rational[] x, Rational[] y, int? bits)
    {
        int n = x.Length - 2;
        var (top, bottom) = (Rational.Zero, Rational.Zero);
        for (int i = 0; i < x.Length; i++)
        {
            var w = Rational.One;
            for (int k = 0; k < x.Length; k++)
            {
                if (k != i)
                {
                    w *= x[i] - x[k];
                }
            }

            top += y[i] / w;
            bottom += (i % 2 == 0 ? Rational.One : -Rational.One) / w;
        }

        var h = top / bottom;
        var d = new Rational[n + 1];
        for (int i = 0; i <= n; i++)
        {
            d[i] = i % 2 == 0 ? y[i] - h : y[i] + h;
        }

        for (int k = 1; k <= n; k++)
        {
            for (int i = n; i >= k; i--)
            {
                d[i] = (d[i] - d[i - 1]) / (x[i] - x[i - k]);
            }
        }

        var p = Polynomial.Of(d[n]);
        for (int i = n - 1; i >= 0; i--)
        {
            p = p * Polynomial.Of(-x[i], Rational.One) + Polynomial.Of(d[i]);
        }

        return (bits is { } b ? Polynomial.Of([.. Enumerable.Range(0, n + 1).Select(k => NumericHelpers.Limit(p[k], b))]) : p, h);
    }

    // The next reference: alternating errors of at least the size of the level, the largest one among them.
    private static Rational[] Next(List<(Rational X, Rational E)> errors, Rational[] reference, Rational level, Rational worst)
    {
        var runs = new List<(Rational X, Rational E)>();
        foreach (var e in errors)
        {
            // the rounded polynomial misses the level by its rounding error, so the reference itself always counts
            if (e.E.IsZero || (Rational.Abs(e.E) < level && !reference.Contains(e.X)))
            {
                continue;
            }

            if (runs.Count > 0 && runs[^1].E.IsNegative == e.E.IsNegative)
            {
                if (Rational.Abs(e.E) > Rational.Abs(runs[^1].E))
                {
                    runs[^1] = e;
                }
            }
            else
            {
                runs.Add(e);
            }
        }

        if (runs.Count < reference.Length)
        {
            // only for level 0: the polynomial interpolates the reference, and any exchange with the worst point gives a positive level
            var next = reference.ToArray();
            int i = Array.FindIndex(next, x => x > worst);
            next[i < 0 ? next.Length - 1 : i] = worst;
            return next;
        }

        while (runs.Count > reference.Length)
        {
            runs.RemoveAt(Rational.Abs(runs[0].E) < Rational.Abs(runs[^1].E) ? 0 : runs.Count - 1);
        }

        return [.. runs.Select(r => r.X)];
    }
}
