using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.NumericalAnalysis;

public static partial class Interpolation
{
    // what a result of a symbolic function was made for
    private sealed record ProofSource(Expression Function, string Variable, Rational A, Rational B);

    public sealed partial record MinimaxResult
    {
        private ProofSource? Source { get; init; }

        // degree + 2 at the creation; Polynomial can have a smaller degree, and after `with` a larger one
        private int References { get; init; }

        internal MinimaxResult For(Expression function, string variable, Rational a, Rational b, int degree) =>
            this with { Source = new(function, variable, a, b), References = degree + 2 };

        /// <summary>A proved upper bound of $\max_{a\le x\le b}|f(x)-p(x)|$, or <c>null</c> if none can be proved.</summary>
        /// <remarks>
        /// Branch and bound over $[a,b]$: on every piece $f-p$ is enclosed by its Taylor form with midpoint $m$,
        /// $e(x)\in\sum_{j&lt;k}c_j(m)(x-m)^j+C_k(X)(x-m)^k$, where the derivatives of $f$ come from the outward-rounded interval arithmetic of the certified
        /// root finder and those of $p$ at $m$ are exact. Pieces are halved until the bound is within $10^{-d}$ (relative) of an error that is proved to occur.
        /// The bound is always valid. If the error is below about $10^{-11}|f|$ and the <c>double</c> enclosures are not sharp, the subdivision is
        /// repeated with rational enclosures of the values at the midpoints (60 digits; for $+,-,\cdot,/$, powers, roots, exp, ln, sin, cos, tan, the
        /// hyperbolic functions and atan). The bound can be less sharp after 4000 pieces or for a smaller error with other functions. <c>null</c> for a result that was not made from an <see cref="Expression"/>, for a part of $f$ without an interval enclosure, and if
        /// $f$ is not proved to be continuous and bounded on $[a,b]$.
        /// </remarks>
        /// <param name="digits">The relative sharpness $d$ aimed at, from 1 to 12.</param>
        /// <param name="cancellationToken">Stops the subdivision.</param>
        public Rational? ProveError(int digits = 3, CancellationToken cancellationToken = default) =>
            ProvedError(Source, Polynomial, AxiomSharp.Core.Algebra.Polynomial.Of(Rational.One), digits, cancellationToken);

        /// <summary>A proved lower bound of the best error $E^*$ of this degree on $[a,b]$, or <c>null</c> if none can be proved.</summary>
        /// <remarks>
        /// De la Vallee Poussin: $f-p$ is enclosed at the $n+2$ points of <see cref="MinimaxResult.AlternationPoints"/> with rational
        /// intervals; if the signs alternate, every polynomial of degree $\le n$ has a maximal error of at least the smallest distance of
        /// these intervals from $0$. With <see cref="ProveError(int, CancellationToken)"/> this encloses $E^*$. <c>LowerBound</c> itself
        /// comes from sampled values and is not a proof. <c>null</c> for a result that was not made from an <see cref="Expression"/>, for
        /// functions without a rational enclosure (see <see cref="ProveError(int, CancellationToken)"/>) and where a sign is not decided.
        /// </remarks>
        public Rational? ProveLowerBound() => ProvedLowerBound(Source, Polynomial, AlternationPoints, Math.Max(References, Polynomial.Degree + 2));
    }

    private static Rational? ProvedLowerBound(ProofSource? source, Polynomial<Rational> p, IReadOnlyList<Rational> points, int references) =>
        ProvedLowerBound(source, p, Polynomial.Of(Rational.One), points, references);

    // the smallest |f - p/q| at alternating points, if there are at least references of them and q has no zero on [a, b]
    private static Rational? ProvedLowerBound(
        ProofSource? source, Polynomial<Rational> p, Polynomial<Rational> q, IReadOnlyList<Rational> points, int references)
    {
        // the theorem needs that many increasing points of the interval
        if (source is not var (f, x, a, b) || points.Count < references || points[0] < a || points[^1] > b
            || Enumerable.Range(1, points.Count - 1).Any(i => points[i - 1] >= points[i]) || !HasNoZero(q, a, b))
        {
            return null;
        }

        Rational? smallest = null;
        var previous = 0;
        foreach (var t in points)
        {
            (Rational Lo, Rational Hi) value;
            try
            {
                if (PointJet.Of(f, x, t, 0) is not [var point, ..])
                {
                    return null;
                }

                value = (point.Lo, point.Hi);
            }
            catch (NotSupportedException)
            {
                return null;
            }

            var fitted = p.Evaluate(t) / q.Evaluate(t);
            var (low, high) = (value.Lo - fitted, value.Hi - fitted);
            var sign = low.IsPositive ? 1 : high.IsNegative ? -1 : 0;
            if (sign == 0 || sign == previous)
            {
                return null;
            }

            previous = sign;
            var distance = sign > 0 ? low : -high;
            smallest = smallest is { } s && s < distance ? s : distance;
        }

        return smallest;
    }

    public sealed partial record MinimaxRationalResult
    {
        private ProofSource? Source { get; init; }

        // the degrees m and n asked for; Numerator and Denominator can have smaller ones
        private int NumeratorBound { get; init; }

        private int DenominatorBound { get; init; }

        internal MinimaxRationalResult For(Expression function, string variable, Rational a, Rational b, int m, int n) =>
            this with { Source = new(function, variable, a, b), NumeratorBound = m, DenominatorBound = n };

        /// <summary>A proved lower bound of the best error $E^*$ of these degrees on $[a,b]$, or <c>null</c> if none can be proved.</summary>
        /// <remarks>
        /// <para>De la Vallee Poussin for rational functions: let $p/q$ be reduced, $q\ne0$ on $[a,b]$, and let $d=\min(m-\deg p,\,n-\deg q)$ be its
        /// defect ($d=n$ for $p=0$). If $f-p/q$ has alternating signs at $m+n+2-d$ points, every $r=u/v$ with $\deg u\le m$, $\deg v\le n$
        /// without a pole on $[a,b]$ has a maximal error of at least the smallest distance of the values from $0$: otherwise $p/q-r$ would have
        /// $m+n+1-d$ zeros, but its numerator $pv-uq$ has a degree of at most $m+n-d$.</para>
        /// <para>The values are enclosed at the points of <see cref="MinimaxRationalResult.AlternationPoints"/>, and the absence of zeros of $q$ is
        /// proved with a Sturm sequence. <c>null</c> for a result that was not made from an <see cref="Expression"/>, with fewer points than
        /// needed, with a pole, for functions without a rational enclosure and where a sign is not decided.</para>
        /// </remarks>
        public Rational? ProveLowerBound()
        {
            // both over the same coefficient domain, which the arithmetic needs
            var p = Polynomial.Of([.. Numerator.Coefficients]);
            var q = Polynomial.Of([.. Denominator.Coefficients]);
            if (q.IsZero)
            {
                return null;
            }

            if (p.IsZero)
            {
                q = Polynomial.Of(Rational.One);
            }
            else
            {
                var common = Polynomial.QuietGcd(p, q);
                (p, q) = (p / common, q / common);
            }

            // the largest degree of the numerator of p/q - u/v, plus 2
            var references = (p.IsZero ? NumeratorBound : Math.Max(p.Degree + DenominatorBound, NumeratorBound + q.Degree)) + 2;
            return ProvedLowerBound(Source, p, q, AlternationPoints, references);
        }

        /// <summary>A proved upper bound of $\max_{a\le x\le b}|f(x)-p(x)/q(x)|$, or <c>null</c> if none can be proved.</summary>
        /// <remarks>
        /// The method of <see cref="MinimaxResult.ProveError(int, CancellationToken)"/>. In addition $q$ is proved to have no zero on $[a,b]$ (Sturm
        /// sequence); with a pole the result is <c>null</c>.
        /// </remarks>
        /// <param name="digits">The relative sharpness $d$ aimed at, from 1 to 12.</param>
        /// <param name="cancellationToken">Stops the subdivision.</param>
        public Rational? ProveError(int digits = 3, CancellationToken cancellationToken = default) =>
            ProvedError(Source, Numerator, Denominator, digits, cancellationToken);
    }

    private const int TaylorOrder = 4;
    private const int PreciseOrder = 12;
    private const int PieceLimit = 4000;
    private const int DepthLimit = 60;

    // the largest |f - p/q| on [a, b] from above, by halving the piece with the largest bound
    private static Rational? ProvedError(
        ProofSource? source, Polynomial<Rational> p, Polynomial<Rational> q, int digits, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 12);
        cancellationToken.ThrowIfCancellationRequested();
        if (source is not var (f, x, a, b) || !HasNoZero(q, a, b))
        {
            return null;
        }

        var (bound, sharp, small) = Subdivide(f, x, a, b, p, q, digits, false, cancellationToken);
        if (sharp || !small || PointJet.Of(f, x, (a + b) / 2, 0) is null)
        {
            return bound;
        }

        // the rounding of double intervals hides the error: once more with rational enclosures at the midpoints
        var precise = Subdivide(f, x, a, b, p, q, digits, true, cancellationToken).Bound;
        return precise is { } finer && (bound is not { } rough || finer < rough) ? finer : bound;
    }

    // Sharp: the bound is within the asked factor of an error that occurs. Small: that error is below about 1e-11 |f|.
    private static (Rational? Bound, bool Sharp, bool Small) Subdivide(
        Expression f, string x, Rational a, Rational b, Polynomial<Rational> p, Polynomial<Rational> q, int digits, bool precise,
        CancellationToken cancellationToken)
    {
        int order = precise ? PreciseOrder : TaylorOrder;
        var noise = Rational.Pow(2, precise ? 180 : 48);
        var ratio = Horner(p, x) / Horner(q, x);
        var sharpness = Rational.One / Rational.Pow(10, digits);
        var (reached, scale) = (Rational.Zero, Rational.Zero);
        var pieces = new PriorityQueue<(Rational Lo, Rational Hi, int Depth, Rational? Bound), (bool, Rational)>(
            // unbounded pieces first, then the largest bound
            Comparer<(bool Finite, Rational Negated)>.Create((u, v) => u.Finite != v.Finite ? u.Finite.CompareTo(v.Finite) : u.Negated.CompareTo(v.Negated)));
        try
        {
            At(a);
            At(b);
            Add(a, b, 0);
            for (int count = 1; ; count++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (lo, hi, depth, bound) = pieces.Peek();
                if (bound is { } top && (count >= PieceLimit || depth >= DepthLimit
                    || top - reached <= reached * sharpness + scale / noise))
                {
                    return (RoundUp(top), top - reached <= reached * sharpness, reached * Rational.Pow(2, 36) <= scale);
                }

                if (bound is null && (count >= PieceLimit || depth >= DepthLimit))
                {
                    return (null, false, reached * Rational.Pow(2, 36) <= scale);
                }

                pieces.Dequeue();
                var m = (lo + hi) / 2;
                Add(lo, m, depth + 1);
                Add(m, hi, depth + 1);
            }
        }
        catch (NotSupportedException)
        {
            return (null, false, false);    // no interval enclosure for a part of f
        }

        void Add(Rational lo, Rational hi, int depth)
        {
            var bound = Enclose(lo, hi);
            pieces.Enqueue((lo, hi, depth, bound), (bound is not null, -(bound ?? Rational.Zero)));
        }

        // an error that occurs: the distance of the enclosure of f(t) - p(t)/q(t) from 0
        void At(Rational t)
        {
            if (Middle(t, 0) is [var j] && j is var (lo, hi))
            {
                var value = p.Evaluate(t) / q.Evaluate(t);
                var (low, high) = (lo - value, hi - value);
                reached = Larger(reached, low.IsPositive ? low : high.IsNegative ? -high : Rational.Zero);
                scale = Larger(scale, Larger(Rational.Abs(lo), Rational.Abs(hi)));
            }
        }

        // enclosures of the Taylor coefficients of f at t
        (Rational Lo, Rational Hi)[]? Middle(Rational t, int top)
        {
            if (precise)
            {
                return PointJet.Of(f, x, t, top) is { } point ? Array.ConvertAll(point, v => (v.Lo, v.Hi)) : null;
            }

            if (IntervalJet.Of(f, x, Bounds.Around(t), top) is not { Smooth: true } jet)
            {
                return null;
            }

            var result = new (Rational, Rational)[top + 1];
            for (int k = 0; k <= top; k++)
            {
                if (Bounds.Exact(jet.C[k].Lo) is not { } lo || Bounds.Exact(jet.C[k].Hi) is not { } hi)
                {
                    return k == 0 ? null : result[..k];
                }

                result[k] = (lo, hi);
            }

            return result;
        }

        Rational? Enclose(Rational lo, Rational hi)
        {
            var whole = new Bounds(Bounds.Around(lo).Lo, Bounds.Around(hi).Hi);
            if (IntervalJet.Of(f, x, whole, order) is not { Smooth: true } over
                || IntervalJet.Of(ratio, x, whole, order) is not { } approximation)
            {
                return null;
            }

            var m = (lo + hi) / 2;
            var h = (hi - lo) / 2;
            At(m);

            // on the whole piece without any expansion
            var best = Size(over.C[0], approximation.C[0]);
            if (Middle(m, order - 1) is not { } middle)
            {
                return best;
            }

            var exact = Coefficients(p, q, m, order);
            var (sum, power) = (Rational.Zero, Rational.One);
            for (int k = 1; k <= middle.Length; k++)
            {
                var (low, high) = (middle[k - 1].Lo - exact[k - 1], middle[k - 1].Hi - exact[k - 1]);
                sum += Larger(Rational.Abs(low), Rational.Abs(high)) * power;
                power *= h;
                if (Size(over.C[k], approximation.C[k]) is { } rest && (best is not { } old || sum + rest * power < old))
                {
                    best = sum + rest * power;
                }
            }

            return best;
        }
    }

    private static Rational Larger(Rational a, Rational b) => a >= b ? a : b;

    // the largest |u - v| for u and v in the two intervals
    private static Rational? Size(Bounds u, Bounds v) =>
        Bounds.Exact(u.Lo) is { } a && Bounds.Exact(u.Hi) is { } b && Bounds.Exact(v.Lo) is { } c && Bounds.Exact(v.Hi) is { } d
            ? Larger(Rational.Abs(b - c), Rational.Abs(d - a))
            : null;

    private static Expression Horner(Polynomial<Rational> p, string x)
    {
        var variable = Expression.Variable(x);
        Expression result = Expression.Constant(p[Math.Max(0, p.Degree)]);
        for (int k = p.Degree - 1; k >= 0; k--)
        {
            result = result * variable + Expression.Constant(p[k]);
        }

        return result;
    }

    // the Taylor coefficients of p/q at m, exactly
    private static Rational[] Coefficients(Polynomial<Rational> p, Polynomial<Rational> q, Rational m, int count)
    {
        var (top, bottom) = (Shifted(p, m), Shifted(q, m));
        var r = new Rational[count];
        for (int k = 0; k < count; k++)
        {
            var value = k < top.Length ? top[k] : Rational.Zero;
            for (int i = 1; i <= k && i < bottom.Length; i++)
            {
                value -= bottom[i] * r[k - i];
            }

            r[k] = value / bottom[0];
        }

        return r;
    }

    // the coefficients of p(m + t)
    private static Rational[] Shifted(Polynomial<Rational> p, Rational m)
    {
        var c = Enumerable.Range(0, Math.Max(0, p.Degree) + 1).Select(k => p[k]).ToArray();
        for (int i = 0; i < c.Length - 1; i++)
        {
            for (int j = c.Length - 2; j >= i; j--)
            {
                c[j] += m * c[j + 1];
            }
        }

        return c;
    }

    // a short fraction that is not below the value
    private static Rational RoundUp(Rational value)
    {
        if (value.IsZero)
        {
            return value;
        }

        int bits = 64 - (int)(value.Numerator.GetBitLength() - value.Denominator.GetBitLength());
        var unit = Rational.Pow(2, bits);
        return Rational.Ceiling(value * unit) / unit;
    }
}
