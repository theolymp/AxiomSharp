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

        internal MinimaxResult For(Expression function, string variable, Rational a, Rational b) =>
            this with { Source = new(function, variable, a, b) };

        /// <summary>A proved upper bound of $\max_{a\le x\le b}|f(x)-p(x)|$, or <c>null</c> if none can be proved.</summary>
        /// <remarks>
        /// Branch and bound over $[a,b]$: on every piece $f-p$ is enclosed by its Taylor form with midpoint $m$,
        /// $e(x)\in\sum_{j&lt;k}c_j(m)(x-m)^j+C_k(X)(x-m)^k$, where the derivatives of $f$ come from the outward-rounded interval arithmetic of the certified
        /// root finder and those of $p$ at $m$ are exact. Pieces are halved until the bound is within $10^{-d}$ (relative) of an error that is proved to occur.
        /// The bound is always valid; it can be less sharp if the error is close to the rounding of <c>double</c> intervals (about $10^{-15}|f|$) or after
        /// 4000 pieces. <c>null</c> for a result that was not made from an <see cref="Expression"/>, for a part of $f$ without an interval enclosure, and if
        /// $f$ is not proved to be continuous and bounded on $[a,b]$.
        /// </remarks>
        /// <param name="digits">The relative sharpness $d$ aimed at, from 1 to 12.</param>
        /// <param name="cancellationToken">Stops the subdivision.</param>
        public Rational? ProveError(int digits = 3, CancellationToken cancellationToken = default) =>
            ProvedError(Source, Polynomial, AxiomSharp.Core.Algebra.Polynomial.Of(Rational.One), digits, cancellationToken);
    }

    public sealed partial record MinimaxRationalResult
    {
        private ProofSource? Source { get; init; }

        internal MinimaxRationalResult For(Expression function, string variable, Rational a, Rational b) =>
            this with { Source = new(function, variable, a, b) };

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
                    || top - reached <= reached * sharpness + scale / Rational.Pow(2, 48)))
                {
                    return RoundUp(top);
                }

                if (bound is null && (count >= PieceLimit || depth >= DepthLimit))
                {
                    return null;
                }

                pieces.Dequeue();
                var m = (lo + hi) / 2;
                Add(lo, m, depth + 1);
                Add(m, hi, depth + 1);
            }
        }
        catch (NotSupportedException)
        {
            return null;    // no interval enclosure for a part of f
        }

        void Add(Rational lo, Rational hi, int depth)
        {
            var bound = Enclose(lo, hi);
            pieces.Enqueue((lo, hi, depth, bound), (bound is not null, -(bound ?? Rational.Zero)));
        }

        // an error that occurs: the distance of the enclosure of f(t) - p(t)/q(t) from 0
        void At(Rational t)
        {
            if (IntervalJet.Of(f, x, Bounds.Around(t), 0) is { Smooth: true } j && Difference(j.C[0], p.Evaluate(t) / q.Evaluate(t)) is var (low, high))
            {
                reached = Larger(reached, low.IsPositive ? low : high.IsNegative ? -high : Rational.Zero);
                scale = Larger(scale, Larger(Rational.Abs(Bounds.Exact(j.C[0].Lo)!.Value), Rational.Abs(Bounds.Exact(j.C[0].Hi)!.Value)));
            }
        }

        Rational? Enclose(Rational lo, Rational hi)
        {
            var whole = new Bounds(Bounds.Around(lo).Lo, Bounds.Around(hi).Hi);
            if (IntervalJet.Of(f, x, whole, TaylorOrder) is not { Smooth: true } over
                || IntervalJet.Of(ratio, x, whole, TaylorOrder) is not { } approximation)
            {
                return null;
            }

            var m = (lo + hi) / 2;
            var h = (hi - lo) / 2;
            At(m);

            // on the whole piece without any expansion
            var best = Size(over.C[0], approximation.C[0]);
            if (IntervalJet.Of(f, x, Bounds.Around(m), TaylorOrder - 1) is not { Smooth: true } middle)
            {
                return best;
            }

            var exact = Coefficients(p, q, m, TaylorOrder);
            var (sum, power) = (Rational.Zero, Rational.One);
            for (int k = 1; k <= TaylorOrder; k++)
            {
                if (Difference(middle.C[k - 1], exact[k - 1]) is not var (low, high))
                {
                    break;
                }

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

    // [bounds] - value, exactly; null if the bounds are not finite
    private static (Rational Low, Rational High)? Difference(Bounds bounds, Rational value) =>
        Bounds.Exact(bounds.Lo) is { } lo && Bounds.Exact(bounds.Hi) is { } hi ? (lo - value, hi - value) : null;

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
