using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

// a real number of a field that holds sqrt2 h of an orthogonal family: exact arithmetic and an exact sign
internal interface ITreeNumber<TSelf> where TSelf : struct, ITreeNumber<TSelf>
{
    static abstract TSelf Of(Rational value);

    // sqrt2 h, the low-pass filter of the tree
    static abstract TSelf[] LowPass(WaveletFamily family);

    static abstract TSelf operator +(TSelf x, TSelf y);

    static abstract TSelf operator -(TSelf x, TSelf y);

    static abstract TSelf operator *(TSelf x, TSelf y);

    bool IsZero { get; }

    int Sign { get; }

    // true if the value is visibly rational
    bool TryRational(out Rational value);

    // an upper estimate of the decimal magnitude of the coefficients, for the guard digits
    int Magnitude { get; }

    Rational Approximate(int digits);
}

// a + b sqrt3
internal readonly record struct Root3Number(Rational A, Rational B) : ITreeNumber<Root3Number>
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

    public int Magnitude => Precise.Magnitude(A) + Precise.Magnitude(B);

    public static Root3Number Of(Rational value) => new(value, 0);

    public static Root3Number[] LowPass(WaveletFamily family)
    {
        var quarter = new Rational(1, 4);
        var three = new Rational(3, 4);
        return family == WaveletFamily.Haar
            ? [new(1, 0), new(1, 0)]
            : [new(quarter, quarter), new(three, quarter), new(three, -quarter), new(quarter, -quarter)];
    }

    public static Root3Number operator +(Root3Number x, Root3Number y) => new(x.A + y.A, x.B + y.B);

    public static Root3Number operator -(Root3Number x, Root3Number y) => new(x.A - y.A, x.B - y.B);

    public static Root3Number operator *(Root3Number x, Root3Number y) => new(x.A * y.A + 3 * x.B * y.B, x.A * y.B + x.B * y.A);

    public bool TryRational(out Rational value)
    {
        value = A;
        return B.IsZero;
    }

    public Rational Approximate(int digits) => B.IsZero ? A : A + B * RationalMath.Sqrt(3, digits);
}

// a + b sqrt10
internal readonly record struct Root10Number(Rational A, Rational B)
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

            return A * A > 10 * B * B ? a : b;
        }
    }

    public static Root10Number operator +(Root10Number x, Root10Number y) => new(x.A + y.A, x.B + y.B);

    public static Root10Number operator -(Root10Number x, Root10Number y) => new(x.A - y.A, x.B - y.B);

    public static Root10Number operator *(Root10Number x, Root10Number y) => new(x.A * y.A + 10 * x.B * y.B, x.A * y.B + x.B * y.A);
}

// a + b s with a and b in Q(sqrt10) and s = sqrt(5 + 2 sqrt10), the field of Daubechies-6
internal readonly record struct Daubechies6Number(Root10Number A, Root10Number B) : ITreeNumber<Daubechies6Number>
{
    private static Root10Number Square => new(5, 2);

    public bool IsZero => A.IsZero && B.IsZero;

    public int Sign
    {
        get
        {
            int a = A.Sign, b = B.Sign;
            if (a == 0 || b == 0 || a == b)
            {
                return a != 0 ? a : b;
            }

            // opposite signs: compare a^2 and s^2 b^2 (s is not in Q(sqrt10), so they differ)
            return (A * A - Square * B * B).Sign > 0 ? a : b;
        }
    }

    public int Magnitude => Precise.Magnitude(A.A) + Precise.Magnitude(A.B) + Precise.Magnitude(B.A) + Precise.Magnitude(B.B);

    public static Daubechies6Number Of(Rational value) => new(new Root10Number(value, 0), default);

    public static Daubechies6Number[] LowPass(WaveletFamily family)
    {
        // sqrt2 h = (b + c s)/16
        static Daubechies6Number N(int a, int b, int c) => new(new Root10Number(new(a, 16), new(b, 16)), new Root10Number(new(c, 16), 0));
        return [N(1, 1, 1), N(5, 1, 3), N(10, -2, 2), N(10, -2, -2), N(5, 1, -3), N(1, 1, -1)];
    }

    public static Daubechies6Number operator +(Daubechies6Number x, Daubechies6Number y) => new(x.A + y.A, x.B + y.B);

    public static Daubechies6Number operator -(Daubechies6Number x, Daubechies6Number y) => new(x.A - y.A, x.B - y.B);

    public static Daubechies6Number operator *(Daubechies6Number x, Daubechies6Number y) =>
        new(x.A * y.A + Square * x.B * y.B, x.A * y.B + x.B * y.A);

    public bool TryRational(out Rational value)
    {
        value = A.A;
        return A.B.IsZero && B.IsZero;
    }

    public Rational Approximate(int digits)
    {
        var root10 = RationalMath.Sqrt(10, digits);
        var value = A.A + A.B * root10;
        return B.IsZero ? value : value + (B.A + B.B * root10) * RationalMath.Sqrt(5 + 2 * root10, digits);
    }
}

// a + b sqrt2 with a and b in a field without sqrt2
internal readonly record struct Root2Number<T>(T A, T B) where T : struct, ITreeNumber<T>
{
    public static Root2Number<T> Of(Rational value) => new(T.Of(value), T.Of(0));

    public int Sign
    {
        get
        {
            int a = A.Sign, b = B.Sign;
            if (a == 0 || b == 0 || a == b)
            {
                return a != 0 ? a : b;
            }

            // opposite signs: compare the squares a^2 and 2 b^2 (equal squares mean the value 0)
            int difference = (A * A - T.Of(2) * B * B).Sign;
            return difference > 0 ? a : difference < 0 ? b : 0;
        }
    }

    public static Root2Number<T> operator +(Root2Number<T> x, Root2Number<T> y) => new(x.A + y.A, x.B + y.B);

    public static Root2Number<T> operator -(Root2Number<T> x, Root2Number<T> y) => new(x.A - y.A, x.B - y.B);
}

/// <summary>
/// The exact packet tree of an orthogonal family without its factors $1/\sqrt2$: one level applies $\sqrt2\,h$ and $\sqrt2\,g$, which are
/// rational for Haar, $(1, \pm1)$, in $\mathbb{Q}(\sqrt3)$ for Daubechies-4, in $\mathbb{Q}(\sqrt{5+2\sqrt{10}})$ for Daubechies-6
/// and in a field of degree 24 (a cubic field with three square roots) for Daubechies-8.
/// The orthonormal coefficient at depth $L$ is $r\,2^{-L/2}$.
/// </summary>
internal sealed class OrthogonalTree<T> where T : struct, ITreeNumber<T>
{
    private readonly T[] _low;
    private readonly T[] _high;
    private readonly Rational _root2;
    private readonly int _precision;

    public OrthogonalTree(WaveletFamily family, int precision)
    {
        _precision = precision;
        _root2 = RationalMath.Sqrt(2, precision);
        _low = T.LowPass(family);
        int l = _low.Length;
        _high = [.. Enumerable.Range(0, l).Select(n => n % 2 == 0 ? _low[l - 1 - n] : T.Of(0) - _low[l - 1 - n])];
    }

    public (T[], T[]) Split(T[] x)
    {
        int n = x.Length;
        var a = new T[n / 2];
        var d = new T[n / 2];
        for (int k = 0; k < a.Length; k++)
        {
            a[k] = d[k] = T.Of(0);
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
    public Root2Number<T> Total(WaveletCost cost, T[] band, int level)
    {
        var scale = new Rational(1, System.Numerics.BigInteger.One << level);   // 2^-level
        var bound = T.Of(cost.Threshold * cost.Threshold / scale);
        var sum = T.Of(0);
        foreach (var r in band)
        {
            if (r.IsZero)
            {
                continue;
            }

            sum += cost.Kind switch
            {
                WaveletCost.CostKind.Nonzero => T.Of(1),
                WaveletCost.CostKind.Above => T.Of((r * r - bound).Sign > 0 ? 1 : 0),
                WaveletCost.CostKind.Magnitude => r.Sign > 0 ? r : T.Of(0) - r,
                _ => T.Of(cost.EntropyOfSquare(Square(r, scale, Math.Max(_precision, cost.Digits + 10)))),
            };
        }

        if (cost.Kind != WaveletCost.CostKind.Magnitude)
        {
            return new Root2Number<T>(sum, T.Of(0));
        }

        // 2^(-L/2) is 2^(-L/2) for even L and sqrt2 2^(-(L+1)/2) for odd L
        var factor = T.Of(new Rational(1, System.Numerics.BigInteger.One << ((level + 1) / 2)));
        return level % 2 == 0 ? new Root2Number<T>(sum * factor, T.Of(0)) : new Root2Number<T>(T.Of(0), sum * factor);
    }

    // r^2 2^-L, to the precision of the entropy where it is irrational
    private static Rational Square(T r, Rational scale, int precision)
    {
        var s = r * r;
        if (s.TryRational(out var rational))
        {
            return rational * scale;
        }

        // enough digits that the cancellation between the terms does not matter
        return RationalMath.Round(s.Approximate(precision + s.Magnitude) * scale, precision);
    }

    public Rational Value(T r, int level)
    {
        var v = r.Approximate(_precision + r.Magnitude) * new Rational(1, System.Numerics.BigInteger.One << (level / 2));
        return level % 2 == 0 ? v : v * _root2 * Precise.Half;
    }

    public Rational Value(Root2Number<T> x) => x.A.Approximate(_precision + x.A.Magnitude) + x.B.Approximate(_precision + x.B.Magnitude) * _root2;
}
