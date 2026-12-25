using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

// Shared helpers of the arbitrary-precision paths (not public API). No value passes through double.
internal static class Precise
{
    // the largest accuracy of the filter designs, to bound the run time
    public const int MaxDigits = 500;

    public static readonly Rational Half = new(1, 2);

    public static void CheckDigits(int digits)
    {
        if (digits < 1 || digits > MaxDigits)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), digits, $"Digits must be between 1 and {MaxDigits}.");
        }
    }

    // an upper estimate of |log10 |x|| (0 for x = 0)
    public static int Magnitude(Rational x) =>
        x.IsZero ? 0 : (int)(Math.Abs(BigInteger.Abs(x.Numerator).GetBitLength() - x.Denominator.GetBitLength()) * 30103 / 100000) + 1;

    public static Rational Positive(Rational x) => x.IsNegative ? 0 : x;

    public static Rational Frac(Rational x) => x - Rational.Floor(x);

    // cos(2 pi turns): exact where rational (Niven: 0, +-1/2, +-1), else to the requested digits
    public static Rational CosTurn(Rational turns, int digits)
    {
        var r = Frac(turns);
        if (r > Half)
        {
            r = 1 - r;
        }

        if (r.IsZero)
        {
            return 1;
        }

        if (r == Half)
        {
            return -1;
        }

        if (r == new Rational(1, 4))
        {
            return 0;
        }

        if (r == new Rational(1, 6))
        {
            return Half;
        }

        if (r == new Rational(1, 3))
        {
            return -Half;
        }

        return RationalMath.Cos(2 * RationalMath.Pi(digits + 5) * r, digits + 2);
    }

    // cos(2 pi m / n) for m = 0 .. n-1
    public static Rational[] CosTable(int n, int digits)
    {
        var table = new Rational[n];
        for (int m = 0; m < n; m++)
        {
            table[m] = m <= n / 2 ? CosTurn(new Rational(m, n), digits) : table[n - m];
        }

        return table;
    }

    // the largest |x[n]|
    public static Rational Peak(Sequence x)
    {
        var peak = Rational.Zero;
        foreach (var v in x.Values)
        {
            var a = Rational.Abs(v);
            if (a > peak)
            {
                peak = a;
            }
        }

        return peak;
    }

    // sin(2 pi turns)
    public static Rational SinTurn(Rational turns, int digits) => CosTurn(turns - new Rational(1, 4), digits);

    // tan(pi f) for 0 < f < 1/2
    public static Rational Prewarp(Rational f, int digits)
    {
        if (f == new Rational(1, 4))
        {
            return 1;
        }

        int work = digits + 2 * (Magnitude(f) + Magnitude(Half - f)) + 4;
        return RationalMath.Round(SinTurn(f / 2, work) / CosTurn(f / 2, work), digits + Magnitude(f));
    }

    public static Rational Exp10(Rational x, int digits) => RationalMath.Exp(x * RationalMath.Ln(10, digits + 10), digits);
}

// complex numbers with rational parts, rounded to a fixed number of decimals after each operation
internal readonly record struct Cx(Rational Re, Rational Im)
{
    public static Cx Of(Rational re) => new(re, 0);

    public Cx Round(int digits) => new(RationalMath.Round(Re, digits), RationalMath.Round(Im, digits));

    public static Cx operator +(Cx a, Cx b) => new(a.Re + b.Re, a.Im + b.Im);
    public static Cx operator -(Cx a, Cx b) => new(a.Re - b.Re, a.Im - b.Im);
    public static Cx operator -(Cx a) => new(-a.Re, -a.Im);
    public static Cx operator *(Cx a, Cx b) => new(a.Re * b.Re - a.Im * b.Im, a.Re * b.Im + a.Im * b.Re);
    public static Cx operator *(Rational k, Cx a) => new(k * a.Re, k * a.Im);

    public static Cx operator /(Cx a, Cx b)
    {
        var n = b.Re * b.Re + b.Im * b.Im;
        return new((a.Re * b.Re + a.Im * b.Im) / n, (a.Im * b.Re - a.Re * b.Im) / n);
    }

    public Rational Abs(int digits) => RationalMath.Sqrt(Re * Re + Im * Im, digits);

    // principal square root
    public static Cx Sqrt(Cx a, int digits)
    {
        var m = a.Abs(digits);
        var re = RationalMath.Sqrt(Precise.Positive((m + a.Re) * Precise.Half), digits);
        var im = RationalMath.Sqrt(Precise.Positive((m - a.Re) * Precise.Half), digits);
        return new(re, a.Im.IsNegative ? -im : im);
    }
}

// a digital transfer function in w = z^-1 with coefficients computed in rational arithmetic
internal readonly record struct Transfer(Rational[] B, Rational[] A)
{
    // coefficients rounded once to double at the very end (the convenience designs with double arguments)
    public DigitalFilter ToRounded() =>
        DigitalFilter.FromApproximation(B.Select(c => c.ToDouble()).ToArray(), A.Select(c => c.ToDouble()).ToArray());

    public DigitalFilter ToFilter() => DigitalFilter.Unreduced(Polynomial.Of(B), Polynomial.Of(A));
}

// Bilinear realisation of analog low-pass prototypes, s = (1 - w)/(1 + w)
internal static class Realization
{
    // Scales the unit-edge prototype to the edge t (low-pass s/t, high-pass t/s) and sets the gain so that H equals target at
    // DC (low-pass, w = 1) or Nyquist (high-pass, w = -1). The analog zeros missing from the prototype sit at infinity or at zero.
    // Without finite prototype zeros all digital zeros are known, and the numerator is built from the integers (KnownZeros).
    public static Transfer LowHigh(Cx[] poles, Cx[] zeros, int order, Rational t, bool highPass, Rational target, int digits, int work)
    {
        var tc = Cx.Of(t);
        Cx Scale(Cx s) => (highPass ? tc / s : tc * s).Round(work);

        var den = new[] { Cx.Of(1) };
        foreach (var pole in poles)
        {
            var p = Scale(pole);
            den = Multiply(den, Cx.Of(1) - p, -(Cx.Of(1) + p), work);
        }

        if (zeros.Length == 0)
        {
            return KnownZeros(den, order, highPass ? -1 : 1, target, digits);
        }

        var num = new[] { Cx.Of(1) };
        foreach (var z in zeros)
        {
            var zs = Scale(z);
            num = Multiply(num, Cx.Of(1) - zs, -(Cx.Of(1) + zs), work);
        }

        for (int i = zeros.Length; i < order; i++)
        {
            num = Multiply(num, Cx.Of(1), Cx.Of(highPass ? -1 : 1), work);
        }

        return Normalize(num, den, Cx.Of(highPass ? -1 : 1), target, digits, work);
    }

    // All zeros at w = -at (at = 1: low-pass, at = -1: high-pass): the numerator is b0 (1 + at w)^N, and H(at) = target gives
    // b0 = target |A(at)| / 2^N on the rounded denominator A. Rounding the coefficients one by one would only approximate the N-fold
    // zero. b0 is exact for the target 1; other targets are irrational approximations (10^(-Rp/20)), and b0 is taken to `digits`.
    private static Transfer KnownZeros(Cx[] den, int order, int at, Rational target, int digits)
    {
        var a0 = den[0].Re;
        var a = den.Select(c => RoundSignificant(c.Re / a0, digits)).ToArray();
        var value = a.Select((c, k) => at < 0 && k % 2 != 0 ? -c : c).Aggregate(Rational.Zero, (sum, c) => sum + c);
        var b0 = target * Rational.Abs(value) / (1 << order);
        if (target != 1)
        {
            b0 = RoundSignificant(b0, digits);
        }

        var b = new Rational[order + 1];
        var term = b0;
        for (int k = 0; k <= order; k++)
        {
            b[k] = term;
            term = term * at * (order - k) / (k + 1);
        }

        return new Transfer(b, a);
    }

    // Band-pass (s^2 - B p s + w0^2) or band-stop (s^2 - (B/p) s + w0^2) transform of the prototype, then the bilinear map.
    public static Transfer Band(Cx[] poles, Cx[] zeros, Rational w1, Rational w2, bool stop, Rational target, int digits, int work)
    {
        if (zeros.Length > poles.Length)
        {
            throw new ArgumentException("The prototype has more zeros than poles.", nameof(zeros));
        }

        Rational b = w2 - w1, w0Sq = w1 * w2, w0 = RationalMath.Sqrt(w0Sq, work);
        var one = Cx.Of(1);

        // bilinear map of an analog pole or zero: z = (1 + s) / (1 - s)
        Cx Digital(Cx s) => ((one + s) / (one - s)).Round(work);

        Cx[] Factors(Cx[] acc, Cx root)
        {
            var q = (stop ? Cx.Of(b) / root : b * root).Round(work);
            var r = Cx.Sqrt((q * q - Cx.Of(4 * w0Sq)).Round(work), work);
            acc = Multiply(acc, one, -Digital(Precise.Half * (q + r)), work);
            return Multiply(acc, one, -Digital(Precise.Half * (q - r)), work);
        }

        var den = poles.Aggregate(new[] { one }, Factors);
        var num = zeros.Aggregate(new[] { one }, Factors);
        for (int i = zeros.Length; i < poles.Length; i++)
        {
            // band-stop: zeros at s = +- j w0; band-pass: one zero at s = 0 and one at infinity
            var z1 = stop ? Digital(new Cx(0, w0)) : one;
            var z2 = stop ? Digital(new Cx(0, -w0)) : -one;
            num = Multiply(num, one, -z1, work);
            num = Multiply(num, one, -z2, work);
        }

        // the gain point: w = 1 (DC) for the band-stop, w = e^(-j 2 atan w0) for the band-pass
        var at = stop ? one : new Cx((1 - w0Sq) / (1 + w0Sq), -2 * w0 / (1 + w0Sq)).Round(work);
        return Normalize(num, den, at, target, digits, work);
    }

    private static Transfer Normalize(Cx[] num, Cx[] den, Cx at, Rational target, int digits, int work)
    {
        var a0 = den[0].Re;
        var a = den.Select(c => RoundSignificant(c.Re / a0, digits)).ToArray();
        var b = num.Select(c => RoundSignificant(c.Re / a0, digits)).ToArray();
        // real points give an exact ratio, so the gain there is exactly the target
        var na = Evaluate(a, at, work);
        var nb = Evaluate(b, at, work);
        var gain = at.Im.IsZero
            ? target * Rational.Abs(na.Re) / Rational.Abs(nb.Re)
            : RoundSignificant(target * na.Abs(work) / nb.Abs(work), digits);
        return new Transfer([.. b.Select(c => gain * c)], a);
    }

    // a dyadic value with at least `digits` correct decimals, and as many significant digits for small values
    private static Rational RoundSignificant(Rational x, int digits) =>
        RationalMath.Round(x, digits + (Rational.Abs(x) < 1 ? Precise.Magnitude(x) : 0));

    private static Cx Evaluate(Rational[] poly, Cx w, int work)
    {
        var acc = Cx.Of(0);
        for (int i = poly.Length - 1; i >= 0; i--)
        {
            acc = acc * w + Cx.Of(poly[i]);
            if (!w.Im.IsZero)
            {
                acc = acc.Round(work);
            }
        }

        return acc;
    }

    private static Cx[] Multiply(Cx[] poly, Cx c0, Cx c1, int work)
    {
        var r = new Cx[poly.Length + 1];
        Array.Fill(r, Cx.Of(0));
        for (int i = 0; i < poly.Length; i++)
        {
            r[i] += poly[i] * c0;
            r[i + 1] += poly[i] * c1;
        }

        for (int i = 0; i < r.Length; i++)
        {
            r[i] = r[i].Round(work);
        }

        return r;
    }
}
