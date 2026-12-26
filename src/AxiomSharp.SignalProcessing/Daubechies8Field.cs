using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

// The field of Daubechies-8 is the tower of the cubic field Q(y) of the real zero y of 20y^3 + 10y^2 + 4y + 1 and three square roots
// m = sqrt(q(1+p+q)), n = sqrt(u^2(u^2-4)) and v = sqrt(y^2-y) (see DaubechiesFilters), of degree 24 over Q. The types below describe
// the tower; they are used once, to derive the multiplication table and the filter of the flat representation Daubechies8Number.
internal interface IFieldNumber<TSelf> where TSelf : struct, IFieldNumber<TSelf>
{
    static abstract TSelf Of(Rational value);

    static abstract TSelf operator +(TSelf x, TSelf y);

    static abstract TSelf operator -(TSelf x, TSelf y);

    static abstract TSelf operator *(TSelf x, TSelf y);

    bool IsVisiblyZero { get; }

    // writes the coefficients in the basis y^i m^j n^k v^l, the index of y running fastest
    void CopyTo(Span<Rational> coefficients);

    TSelf Inverse();
}

// a + b y + c y^2
internal readonly record struct CubicNumber(Rational A, Rational B, Rational C) : IFieldNumber<CubicNumber>
{
    public static CubicNumber Y => new(0, 1, 0);

    public static CubicNumber Of(Rational value) => new(value, 0, 0);

    public bool IsVisiblyZero => A.IsZero && B.IsZero && C.IsZero;

    public void CopyTo(Span<Rational> coefficients)
    {
        coefficients[0] = A;
        coefficients[1] = B;
        coefficients[2] = C;
    }

    public static CubicNumber operator +(CubicNumber x, CubicNumber y) => new(x.A + y.A, x.B + y.B, x.C + y.C);

    public static CubicNumber operator -(CubicNumber x, CubicNumber y) => new(x.A - y.A, x.B - y.B, x.C - y.C);

    public static CubicNumber operator *(CubicNumber x, CubicNumber y)
    {
        // the powers y^3 and y^4 from y^3 = -(10y^2 + 4y + 1)/20
        var d4 = x.C * y.C;
        var d3 = x.B * y.C + x.C * y.B - d4 / 2;
        var c = x.A * y.C + x.B * y.B + x.C * y.A - d4 / 5 - d3 / 2;
        var b = x.A * y.B + x.B * y.A - d4 / 20 - d3 / 5;
        var a = x.A * y.A - d3 / 20;
        return new(a, b, c);
    }

    // solve this * z = 1 in the basis 1, y, y^2
    public CubicNumber Inverse()
    {
        var x = this;
        var second = x * Y;
        var third = second * Y;
        Rational[,] m =
        {
            { x.A, second.A, third.A },
            { x.B, second.B, third.B },
            { x.C, second.C, third.C },
        };
        Rational Det(Rational[,] a) =>
            a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1])
            - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0])
            + a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]);
        var det = Det(m);
        Rational Solve(int column)
        {
            var a = (Rational[,])m.Clone();
            for (int row = 0; row < 3; row++)
            {
                a[row, column] = row == 0 ? 1 : 0;
            }

            return Det(a) / det;
        }

        return new(Solve(0), Solve(1), Solve(2));
    }
}

// the number under one of the square roots of the tower
internal interface IRadicand<T>
{
    static abstract T Square { get; }
}

// q(1 + p + q) with p = 1/2 + y and q = -1/(20y) = y^2 + y/2 + 1/5
internal readonly struct RadicandM : IRadicand<CubicNumber>
{
    public static CubicNumber Q { get; } = new(new Rational(1, 5), Precise.Half, 1);

    public static CubicNumber P { get; } = new(Precise.Half, 1, 0);

    public static CubicNumber Square { get; } = Q * (CubicNumber.Of(1) + P + Q);
}

// u^2 (u^2 - 4) with u^2 = 4(2q + 1 + p + 2m)
internal readonly struct RadicandN : IRadicand<Surd<CubicNumber, RadicandM>>
{
    public static Surd<CubicNumber, RadicandM> U2 { get; } = new(
        CubicNumber.Of(4) * (CubicNumber.Of(2) * RadicandM.Q + CubicNumber.Of(1) + RadicandM.P),
        CubicNumber.Of(8));

    public static Surd<CubicNumber, RadicandM> Square { get; } = U2 * (U2 - Surd<CubicNumber, RadicandM>.Of(4));
}

// y^2 - y
internal readonly struct RadicandV : IRadicand<Surd<Surd<CubicNumber, RadicandM>, RadicandN>>
{
    public static Surd<Surd<CubicNumber, RadicandM>, RadicandN> Square { get; } =
        Surd<Surd<CubicNumber, RadicandM>, RadicandN>.FromBase(Surd<CubicNumber, RadicandM>.FromBase(CubicNumber.Y * CubicNumber.Y - CubicNumber.Y));
}

// a + b sqrt(TRoot.Square)
internal readonly record struct Surd<T, TRoot>(T A, T B) : IFieldNumber<Surd<T, TRoot>>
    where T : struct, IFieldNumber<T>
    where TRoot : IRadicand<T>
{
    public static Surd<T, TRoot> Of(Rational value) => new(T.Of(value), T.Of(0));

    public static Surd<T, TRoot> FromBase(T value) => new(value, T.Of(0));

    public bool IsVisiblyZero => A.IsVisiblyZero && B.IsVisiblyZero;

    public void CopyTo(Span<Rational> coefficients)
    {
        A.CopyTo(coefficients[..(coefficients.Length / 2)]);
        B.CopyTo(coefficients[(coefficients.Length / 2)..]);
    }

    public static Surd<T, TRoot> operator +(Surd<T, TRoot> x, Surd<T, TRoot> y) => new(x.A + y.A, x.B + y.B);

    public static Surd<T, TRoot> operator -(Surd<T, TRoot> x, Surd<T, TRoot> y) => new(x.A - y.A, x.B - y.B);

    public static Surd<T, TRoot> operator *(Surd<T, TRoot> x, Surd<T, TRoot> y)
    {
        // most values have no root part
        if (x.B.IsVisiblyZero)
        {
            return new(x.A * y.A, x.A * y.B);
        }

        if (y.B.IsVisiblyZero)
        {
            return new(x.A * y.A, x.B * y.A);
        }

        return new(x.A * y.A + TRoot.Square * (x.B * y.B), x.A * y.B + x.B * y.A);
    }

    // (a - b r) / (a^2 - s b^2)
    public Surd<T, TRoot> Inverse()
    {
        var norm = (A * A - TRoot.Square * B * B).Inverse();
        return new(A * norm, (T.Of(0) - B) * norm);
    }
}

// A number of the Daubechies-8 field as 24 integers over one positive denominator, in the basis y^i m^j n^k v^l. The 24 basis elements
// are linearly independent over Q (the tower has degree 24), so a number is 0 exactly when its coefficients are, and the sign of any
// other number shows in a fine enough approximation. Multiplying by a filter coefficient uses its precomputed integer matrix.
internal readonly struct Daubechies8Number : ITreeNumber<Daubechies8Number>
{
    private const int Degree = 24;

    private static readonly Lazy<Table> Products = new(Table.Build);
    private static readonly Lazy<Daubechies8Number[]> Filter = new(Build);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, BigInteger[]> Bases = new();

    // null stands for 0
    private readonly BigInteger[]? _numerators;
    private readonly BigInteger _denominator;

    // for filter coefficients: the columns of the multiplication by this number, over _matrixDenominator
    private readonly BigInteger[][]? _matrix;
    private readonly BigInteger _matrixDenominator;

    private Daubechies8Number(BigInteger[]? numerators, BigInteger denominator, BigInteger[][]? matrix = null, BigInteger matrixDenominator = default)
    {
        _numerators = numerators;
        _denominator = denominator;
        _matrix = matrix;
        _matrixDenominator = matrixDenominator;
    }

    public bool IsZero => _numerators is null || !_numerators.AsSpan().ContainsAnyExcept(BigInteger.Zero);

    public int Sign
    {
        get
        {
            if (_numerators is null)
            {
                return 0;
            }

            if (IsRational)
            {
                return _numerators[0].Sign;
            }

            for (long bits = Bits() + 64; ; bits *= 2)
            {
                var (value, error, _) = Evaluate(checked((int)bits));
                if (BigInteger.Abs(value) > error)
                {
                    return value.Sign;
                }
            }
        }
    }

    // Approximate is accurate to the digits asked for, whatever the size of the coefficients
    public int Magnitude => 0;

    private bool IsRational => _numerators is null || !_numerators.AsSpan(1).ContainsAnyExcept(BigInteger.Zero);

    public static Daubechies8Number Of(Rational value)
    {
        if (value.IsZero)
        {
            return default;
        }

        var numerators = new BigInteger[Degree];
        numerators[0] = value.Numerator;
        return new(numerators, value.Denominator);
    }

    public static Daubechies8Number[] LowPass(WaveletFamily family) => Filter.Value;

    public static Daubechies8Number operator +(Daubechies8Number x, Daubechies8Number y) => Combine(x, y, subtract: false);

    public static Daubechies8Number operator -(Daubechies8Number x, Daubechies8Number y) => Combine(x, y, subtract: true);

    public static Daubechies8Number operator *(Daubechies8Number x, Daubechies8Number y)
    {
        if (x._numerators is null || y._numerators is null)
        {
            return default;
        }

        if (y._matrix is not null)
        {
            (x, y) = (y, x);
        }

        var result = new BigInteger[Degree];
        if (x._matrix is { } matrix)
        {
            for (int b = 0; b < Degree; b++)
            {
                var factor = y._numerators[b];
                if (factor.IsZero)
                {
                    continue;
                }

                var column = matrix[b];
                for (int c = 0; c < Degree; c++)
                {
                    if (!column[c].IsZero)
                    {
                        result[c] += column[c] * factor;
                    }
                }
            }

            return Reduced(result, x._matrixDenominator * y._denominator);
        }

        if (y.IsRational)
        {
            (x, y) = (y, x);
        }

        if (x.IsRational)
        {
            for (int c = 0; c < Degree; c++)
            {
                result[c] = x._numerators[0] * y._numerators![c];
            }

            return Reduced(result, x._denominator * y._denominator);
        }

        var table = Products.Value;
        for (int a = 0; a < Degree; a++)
        {
            if (x._numerators[a].IsZero)
            {
                continue;
            }

            for (int b = 0; b < Degree; b++)
            {
                if (y._numerators![b].IsZero)
                {
                    continue;
                }

                var product = x._numerators[a] * y._numerators[b];
                foreach (var (c, factor) in table.Entries[a * Degree + b])
                {
                    result[c] += product * factor;
                }
            }
        }

        return Reduced(result, x._denominator * y._denominator * table.Denominator);
    }

    public bool TryRational(out Rational value)
    {
        value = _numerators is null ? Rational.Zero : new Rational(_numerators[0], _denominator);
        return IsRational;
    }

    // accurate to the digits asked for
    public Rational Approximate(int digits)
    {
        if (IsRational)
        {
            TryRational(out var exact);
            return exact;
        }

        // log2(10) < 3322/1000
        int bits = checked((int)(digits * 3322L / 1000 + Bits() + 8));
        var (value, _, scale) = Evaluate(bits);
        return new Rational(value, _denominator << scale);
    }

    // the largest bit length of a numerator
    private long Bits()
    {
        long bits = 0;
        foreach (var n in _numerators!)
        {
            bits = Math.Max(bits, (long)BigInteger.Abs(n).GetBitLength());
        }

        return bits;
    }

    // the numerator times 2^scale with a bound of its error
    private (BigInteger Value, BigInteger Error, int Scale) Evaluate(int bits)
    {
        int scale = (bits + 255) / 256 * 256;
        var basis = Bases.GetOrAdd(scale, Basis);
        BigInteger value = 0, error = 0;
        for (int i = 0; i < Degree; i++)
        {
            if (!_numerators![i].IsZero)
            {
                value += _numerators[i] * basis[i];
                error += BigInteger.Abs(_numerators[i]);
            }
        }

        return (value, error, scale);
    }

    // the basis times 2^scale, each element with an error below 1: computed with 64 guard bits
    private static BigInteger[] Basis(int scale)
    {
        const int Guard = 64;
        int p = scale + Guard;
        var one = BigInteger.One << p;

        // Newton for 20y^3 + 10y^2 + 4y + 1 = 0
        var y = (BigInteger)(-0.3 * (1L << 52)) << (p - 52);
        for (BigInteger step = one; BigInteger.Abs(step) > 1;)
        {
            var value = 20 * y * y * y + ((10 * y * y) << p) + ((4 * y) << (2 * p)) + (one << (2 * p));
            var slope = 60 * y * y + ((20 * y) << p) + (4 * one << p);
            var next = value / slope;
            // the last bits may oscillate
            if (BigInteger.Abs(next) >= BigInteger.Abs(step))
            {
                break;
            }

            y -= next;
            step = next;
        }

        BigInteger Times(BigInteger a, BigInteger b) => (a * b) >> p;
        var square = Times(y, y);
        var q = square + (y >> 1) + one / 5;
        var half = one >> 1;
        var m = SquareRoot(Times(q, one + half + y + q) << p);
        var u2 = 4 * (2 * q + one + half + y) + 8 * m;
        var n = SquareRoot(Times(u2, u2 - 4 * one) << p);
        var v = SquareRoot((square - y) << p);

        var basis = new BigInteger[Degree];
        BigInteger[] powers = [one, y, square];
        for (int i = 0; i < Degree; i++)
        {
            var b = powers[i % 3];
            b = i / 3 % 2 == 1 ? Times(b, m) : b;
            b = i / 6 % 2 == 1 ? Times(b, n) : b;
            b = i / 12 == 1 ? Times(b, v) : b;
            basis[i] = b >> Guard;
        }

        return basis;
    }

    private static BigInteger SquareRoot(BigInteger x)
    {
        // Newton from above decreases to floor(sqrt x)
        var root = BigInteger.One << ((int)(x.GetBitLength() / 2) + 1);
        while (true)
        {
            var next = (root + x / root) >> 1;
            if (next >= root)
            {
                return root;
            }

            root = next;
        }
    }

    private static Daubechies8Number Combine(Daubechies8Number x, Daubechies8Number y, bool subtract)
    {
        if (y._numerators is null)
        {
            return x;
        }

        if (x._numerators is null)
        {
            return subtract ? y.Negated() : y;
        }

        var result = new BigInteger[Degree];
        var left = BigInteger.One;
        var right = BigInteger.One;
        var denominator = x._denominator;
        if (x._denominator != y._denominator)
        {
            var common = BigInteger.GreatestCommonDivisor(x._denominator, y._denominator);
            left = y._denominator / common;
            right = x._denominator / common;
            denominator *= left;
        }

        for (int i = 0; i < Degree; i++)
        {
            var a = left.IsOne ? x._numerators[i] : x._numerators[i] * left;
            var b = right.IsOne ? y._numerators[i] : y._numerators[i] * right;
            result[i] = subtract ? a - b : a + b;
        }

        return new(result, denominator);
    }

    private Daubechies8Number Negated() => new(
        [.. _numerators!.Select(BigInteger.Negate)], _denominator,
        _matrix is null ? null : [.. _matrix.Select(column => column.Select(BigInteger.Negate).ToArray())], _matrixDenominator);

    // removes the common factor of the coefficients and the denominator, which would otherwise grow with every level
    private static Daubechies8Number Reduced(BigInteger[] numerators, BigInteger denominator)
    {
        var common = denominator;
        for (int i = 0; i < numerators.Length && !common.IsOne; i++)
        {
            common = BigInteger.GreatestCommonDivisor(common, numerators[i]);
        }

        if (!common.IsOne)
        {
            for (int i = 0; i < numerators.Length; i++)
            {
                numerators[i] /= common;
            }

            denominator /= common;
        }

        return new(numerators, denominator);
    }

    private static Daubechies8Number FromCoefficients(ReadOnlySpan<Rational> coefficients)
    {
        var denominator = BigInteger.One;
        foreach (var c in coefficients)
        {
            denominator *= c.Denominator / BigInteger.GreatestCommonDivisor(denominator, c.Denominator);
        }

        var numerators = new BigInteger[Degree];
        for (int i = 0; i < coefficients.Length; i++)
        {
            numerators[i] = coefficients[i].Numerator * (denominator / coefficients[i].Denominator);
        }

        return new(numerators, denominator);
    }

    // sqrt2 h = 2 h'/h'(1) with h' = (1 + x)^4 (1 - r S/u x + r^2 x^2)(x - z) as in DaubechiesFilters.Radicals
    private static Daubechies8Number[] Build()
    {
        static Surd<CubicNumber, RadicandM> M(CubicNumber c) => Surd<CubicNumber, RadicandM>.FromBase(c);
        static Surd<Surd<CubicNumber, RadicandM>, RadicandN> N(Surd<CubicNumber, RadicandM> c) =>
            Surd<Surd<CubicNumber, RadicandM>, RadicandN>.FromBase(c);
        static Surd<Surd<Surd<CubicNumber, RadicandM>, RadicandN>, RadicandV> V(Surd<Surd<CubicNumber, RadicandM>, RadicandN> c) =>
            Surd<Surd<Surd<CubicNumber, RadicandM>, RadicandN>, RadicandV>.FromBase(c);

        var y = CubicNumber.Y;
        var half = Surd<Surd<CubicNumber, RadicandM>, RadicandN>.Of(Precise.Half);
        var root = new Surd<Surd<CubicNumber, RadicandM>, RadicandN>(
            Surd<CubicNumber, RadicandM>.Of(0), Surd<CubicNumber, RadicandM>.Of(1));
        // r^2 = (u^2 - 2 - sqrt(u^2 (u^2 - 4)))/2 and r/u = r^2/(r^2 + 1)
        var square = (N(RadicandN.U2) - N(Surd<CubicNumber, RadicandM>.Of(2)) - root) * half;
        var s = N(M(CubicNumber.Of(4) + CubicNumber.Of(4) * RadicandM.P));
        var middle = square * s * (square + N(Surd<CubicNumber, RadicandM>.Of(1))).Inverse();
        var z = new Surd<Surd<Surd<CubicNumber, RadicandM>, RadicandN>, RadicandV>(
            N(M(CubicNumber.Of(1) - CubicNumber.Of(2) * y)), N(M(CubicNumber.Of(-2))));
        var zero = Surd<Surd<Surd<CubicNumber, RadicandM>, RadicandN>, RadicandV>.Of(0);
        var one = Surd<Surd<Surd<CubicNumber, RadicandM>, RadicandN>, RadicandV>.Of(1);
        var factor1 = zero - V(middle);
        var factor2 = V(square);
        var h = new[] { one, factor1 - z, factor2 - z * factor1, zero - z * factor2 };
        for (int k = 0; k < 4; k++)
        {
            h = [.. Enumerable.Range(0, h.Length + 1).Select(n => n == 0 ? h[0] : n == h.Length ? h[n - 1] : h[n] + h[n - 1])];
        }

        var scale = h.Aggregate(zero, (sum, v) => sum + v).Inverse() * Surd<Surd<Surd<CubicNumber, RadicandM>, RadicandN>, RadicandV>.Of(2);
        return [.. h.Select(v => Flatten(v * scale).WithMatrix())];
    }

    private static Daubechies8Number Flatten<T>(T value) where T : struct, IFieldNumber<T>
    {
        var coefficients = new Rational[Degree];
        Array.Fill(coefficients, Rational.Zero);
        value.CopyTo(coefficients);
        return FromCoefficients(coefficients);
    }

    private Daubechies8Number WithMatrix()
    {
        var columns = new Daubechies8Number[Degree];
        var denominator = BigInteger.One;
        for (int b = 0; b < Degree; b++)
        {
            var unit = new BigInteger[Degree];
            unit[b] = 1;
            columns[b] = this * new Daubechies8Number(unit, 1);
            denominator *= columns[b]._denominator / BigInteger.GreatestCommonDivisor(denominator, columns[b]._denominator);
        }

        var matrix = columns.Select(c => c._numerators!.Select(n => n * (denominator / c._denominator)).ToArray()).ToArray();
        return new(_numerators, _denominator, matrix, denominator);
    }

    // the products of the basis elements, taken from the tower
    private sealed record Table((int Index, BigInteger Factor)[][] Entries, BigInteger Denominator)
    {
        public static Table Build()
        {
            var basis = new Surd<Surd<Surd<CubicNumber, RadicandM>, RadicandN>, RadicandV>[Degree];
            for (int i = 0; i < Degree; i++)
            {
                var power = i % 3 == 0 ? CubicNumber.Of(1) : i % 3 == 1 ? CubicNumber.Y : CubicNumber.Y * CubicNumber.Y;
                var zero = CubicNumber.Of(0);
                var m = i / 3 % 2 == 1 ? new Surd<CubicNumber, RadicandM>(zero, power) : new Surd<CubicNumber, RadicandM>(power, zero);
                var none = Surd<CubicNumber, RadicandM>.Of(0);
                var n = i / 6 % 2 == 1 ? new Surd<Surd<CubicNumber, RadicandM>, RadicandN>(none, m) : new(m, none);
                var nothing = Surd<Surd<CubicNumber, RadicandM>, RadicandN>.Of(0);
                basis[i] = i / 12 == 1 ? new(nothing, n) : new(n, nothing);
            }

            var products = new Daubechies8Number[Degree * Degree];
            var denominator = BigInteger.One;
            for (int k = 0; k < products.Length; k++)
            {
                products[k] = Flatten(basis[k / Degree] * basis[k % Degree]);
                denominator *= products[k]._denominator / BigInteger.GreatestCommonDivisor(denominator, products[k]._denominator);
            }

            var entries = products.Select(v => v._numerators!
                .Select((n, i) => (Index: i, Factor: n * (denominator / v._denominator)))
                .Where(e => !e.Factor.IsZero).ToArray()).ToArray();
            return new Table(entries, denominator);
        }
    }
}
