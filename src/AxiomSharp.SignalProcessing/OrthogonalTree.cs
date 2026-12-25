using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

// a + b sqrt3
internal readonly record struct Root3Number(Rational A, Rational B)
{
    public bool IsZero => A.IsZero && B.IsZero;

    public int Sign
    {
        get
        {
            int a = A.CompareTo(Rational.Zero), b = B.CompareTo(Rational.Zero);
            if (a == 0 || b == 0 || a == b)
            {
                return a != 0 ? a : b;
            }

            // opposite signs: the larger square wins (a^2 = 3 b^2 is impossible for nonzero rationals)
            return A * A > 3 * B * B ? a : b;
        }
    }

    public static Root3Number operator +(Root3Number x, Root3Number y) => new(x.A + y.A, x.B + y.B);

    public static Root3Number operator -(Root3Number x, Root3Number y) => new(x.A - y.A, x.B - y.B);

    public static Root3Number operator *(Root3Number x, Root3Number y) => new(x.A * y.A + 3 * x.B * y.B, x.A * y.B + x.B * y.A);
}

// a + b sqrt2 with a and b in Q(sqrt3)
internal readonly record struct Root2Number(Root3Number A, Root3Number B)
{
    public static Root2Number Of(Rational value) => new(new Root3Number(value, 0), default);

    public int Sign
    {
        get
        {
            int a = A.Sign, b = B.Sign;
            if (a == 0 || b == 0 || a == b)
            {
                return a != 0 ? a : b;
            }

            // opposite signs: compare the squares a^2 and 2 b^2 (sqrt2 is not in Q(sqrt3), so they differ)
            return (A * A - new Root3Number(2, 0) * B * B).Sign > 0 ? a : b;
        }
    }

    public static Root2Number operator +(Root2Number x, Root2Number y) => new(x.A + y.A, x.B + y.B);

    public static Root2Number operator -(Root2Number x, Root2Number y) => new(x.A - y.A, x.B - y.B);
}

/// <summary>
/// The exact packet tree of an orthogonal family without its factors $1/\sqrt2$: one level applies $\sqrt2\,h$ and $\sqrt2\,g$, which are
/// rational for Haar, $(1, \pm1)$, and in $\mathbb{Q}(\sqrt3)$ for Daubechies-4. The orthonormal coefficient at depth $L$ is $r\,2^{-L/2}$.
/// </summary>
internal sealed class OrthogonalTree
{
    private readonly Root3Number[] _low;
    private readonly Root3Number[] _high;
    private readonly Rational _root2;
    private readonly Rational _root3;
    private readonly int _precision;

    public OrthogonalTree(WaveletFamily family, int precision)
    {
        _precision = precision;
        _root2 = RationalMath.Sqrt(2, precision);
        _root3 = RationalMath.Sqrt(3, precision);
        var quarter = new Rational(1, 4);
        var three = new Rational(3, 4);
        _low = family == WaveletFamily.Haar
            ? [new(1, 0), new(1, 0)]
            : [new(quarter, quarter), new(three, quarter), new(three, -quarter), new(quarter, -quarter)];
        int l = _low.Length;
        _high = [.. Enumerable.Range(0, l).Select(n => n % 2 == 0 ? _low[l - 1 - n] : default(Root3Number) - _low[l - 1 - n])];
    }

    public (Root3Number[], Root3Number[]) Split(Root3Number[] x)
    {
        int n = x.Length;
        var a = new Root3Number[n / 2];
        var d = new Root3Number[n / 2];
        for (int k = 0; k < a.Length; k++)
        {
            for (int i = 0; i < _low.Length; i++)
            {
                var v = x[(2 * k + i) % n];
                a[k] += _low[i] * v;
                d[k] += _high[i] * v;
            }
        }

        return (a, d);
    }

    // the cost of a band at depth level, in the orthonormal normalisation
    public Root2Number Total(WaveletCost cost, Root3Number[] band, int level)
    {
        var scale = new Rational(1, System.Numerics.BigInteger.One << level);   // 2^-level
        var bound = new Root3Number(cost.Threshold * cost.Threshold / scale, 0);
        var sum = default(Root3Number);
        foreach (var r in band)
        {
            if (r.IsZero)
            {
                continue;
            }

            sum += cost.Kind switch
            {
                WaveletCost.CostKind.Nonzero => new Root3Number(1, 0),
                WaveletCost.CostKind.Above => new Root3Number((r * r - bound).Sign > 0 ? 1 : 0, 0),
                WaveletCost.CostKind.Magnitude => r.Sign > 0 ? r : default(Root3Number) - r,
                _ => new Root3Number(cost.EntropyOfSquare(Square(r, scale, Math.Max(_precision, cost.Digits + 10))), 0),
            };
        }

        if (cost.Kind != WaveletCost.CostKind.Magnitude)
        {
            return new Root2Number(sum, default);
        }

        // 2^(-L/2) is 2^(-L/2) for even L and sqrt2 2^(-(L+1)/2) for odd L
        var factor = new Root3Number(new Rational(1, System.Numerics.BigInteger.One << ((level + 1) / 2)), 0);
        return level % 2 == 0 ? new Root2Number(sum * factor, default) : new Root2Number(default, sum * factor);
    }

    // r^2 2^-L, to the precision of the entropy where it is irrational
    private static Rational Square(Root3Number r, Rational scale, int precision)
    {
        var s = r * r;
        if (s.B.IsZero)
        {
            return s.A * scale;
        }

        // enough digits that the cancellation in a + b sqrt3 does not matter
        var root3 = RationalMath.Sqrt(3, precision + Precise.Magnitude(s.A) + Precise.Magnitude(s.B));
        return RationalMath.Round((s.A + s.B * root3) * scale, precision);
    }

    public Rational Value(Root3Number r, int level)
    {
        var v = (r.A + r.B * _root3) * new Rational(1, System.Numerics.BigInteger.One << (level / 2));
        return level % 2 == 0 ? v : v * _root2 * Precise.Half;
    }

    public Rational Value(Root2Number x) => x.A.A + x.A.B * _root3 + (x.B.A + x.B.B * _root3) * _root2;
}
