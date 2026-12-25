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
    public static Rational CosTurn(Rational turns, int digits) =>
        TryCosTurn(turns, out var exact) ? exact : RationalMath.Cos(2 * RationalMath.Pi(digits + 5) * Folded(turns), digits + 2);

    // the rational values of cos(2 pi turns) at rational turns
    public static bool TryCosTurn(Rational turns, out Rational value)
    {
        var r = Folded(turns);
        Rational? exact = r.IsZero ? 1
            : r == Half ? -1
            : r == new Rational(1, 4) ? 0
            : r == new Rational(1, 6) ? Half
            : r == new Rational(1, 3) ? -Half
            : null;
        value = exact ?? 0;
        return exact is not null;
    }

    // turns reduced to [0, 1/2] by the period and the symmetry of the cosine
    private static Rational Folded(Rational turns)
    {
        var r = Frac(turns);
        return r > Half ? 1 - r : r;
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

// a conjugate pair of zeros +-j Omega of an analog prototype, given by Omega^2; Exact: Square is not an approximation
internal readonly record struct ZeroPair(Rational Square, bool Exact);

// a digital transfer function in w = z^-1 with coefficients computed in rational arithmetic
// The numerator is Rest * Known: Known holds the factors of the zeros known exactly (at z = +-1, rational cosines), Rest the
// gain and the factors of the zeros that are approximations.
internal readonly record struct Transfer(Rational[] Rest, Rational[] Known, Rational[] A)
{
    public Rational[] B => Realization.Multiply(Rest, Known);

    // coefficients rounded once to double at the very end (the convenience designs with double arguments); the known factors
    // are multiplied in exactly afterwards, so their zeros and multiplicities survive the rounding
    public DigitalFilter ToRounded()
    {
        var a = A.Select(c => c.ToDouble()).ToArray();
        if (Known.Length == 1)
        {
            return DigitalFilter.FromApproximation(B.Select(c => c.ToDouble()).ToArray(), a);
        }

        var rest = Rest.Select(c => Rational.FromDouble(c.ToDouble())).ToArray();
        var den = DigitalFilter.FromApproximation([1], a).Denominator;
        return DigitalFilter.Unreduced(Polynomial.Of(Realization.Multiply(rest, Known)), den);
    }

    public DigitalFilter ToFilter() => DigitalFilter.Unreduced(Polynomial.Of(B), Polynomial.Of(A));
}

// Bilinear realisation of analog low-pass prototypes, s = (1 - w)/(1 + w)
internal static class Realization
{
    // Scales the unit-edge prototype to the edge t (low-pass s/t, high-pass t/s) and sets the gain so that H equals target at
    // DC (low-pass, w = 1) or Nyquist (high-pass, w = -1). The finite prototype zeros come in pairs +-j Omega; the analog zeros
    // missing from the prototype sit at infinity or at zero. All digital zeros are on the unit circle and the numerator is built
    // from their factors, not from rounded coefficients. Without finite prototype zeros see KnownZeros.
    public static Transfer LowHigh(Cx[] poles, ZeroPair[] zeros, int order, Rational t, bool highPass, Rational target, int digits, int work)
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

        var num = new Numerator();
        foreach (var zero in zeros)
        {
            // the pair maps to s = +-j v with v = t Omega (low-pass) or t / Omega (high-pass), and z = (1 + s) / (1 - s)
            var v = highPass ? t * t / zero.Square : t * t * zero.Square;
            num.Add(UnitPair(v, zero.Exact, digits), zero.Exact);
        }

        for (int i = 2 * zeros.Length; i < order; i++)
        {
            num.Add([1, highPass ? -1 : 1], exact: true);
        }

        return Normalize(num, den, Cx.Of(highPass ? -1 : 1), target, digits, work);
    }

    // 1 - 2 cos(omega) w + w^2, the factor of the zero pair e^(+-j omega) with tan^2(omega/2) = vSquare
    private static Rational[] UnitPair(Rational vSquare, bool exact, int digits) =>
        CircleFactor((1 - vSquare) / (1 + vSquare), exact, digits);

    // 1 - 2c w + w^2 has its zeros on the unit circle for every |c| <= 1. Only an inexact cosine is rounded, to `digits`
    // significant digits of its distance from +-1, so that zeros close to z = +-1 stay apart from it.
    private static Rational[] CircleFactor(Rational c, bool exact, int digits)
    {
        if (!exact)
        {
            c = c.IsNegative ? RoundSignificant(1 + c, digits + 2) - 1 : 1 - RoundSignificant(1 - c, digits + 2);
        }

        return [1, -2 * c, 1];
    }

    // the exact product of two real polynomials
    public static Rational[] Multiply(Rational[] p, Rational[] q)
    {
        var r = new Rational[p.Length + q.Length - 1];
        Array.Fill(r, Rational.Zero);
        for (int i = 0; i < p.Length; i++)
        {
            for (int j = 0; j < q.Length; j++)
            {
                r[i + j] += p[i] * q[j];
            }
        }

        return r;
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

        var binomial = new Rational[order + 1];
        Rational term = 1;
        for (int k = 0; k <= order; k++)
        {
            binomial[k] = term;
            term = term * at * (order - k) / (k + 1);
        }

        return new Transfer([b0], binomial, a);
    }

    // Band-pass (s^2 - B p s + w0^2) or band-stop (s^2 - (B/p) s + w0^2) transform of the prototype, then the bilinear map.
    // centre is cos(omega0) = (1 - w0^2) / (1 + w0^2) where it is known to be rational.
    public static Transfer Band(Cx[] poles, ZeroPair[] zeros, Rational w1, Rational w2, Rational? centre, bool stop, Rational target,
        int digits, int work)
    {
        if (2 * zeros.Length > poles.Length)
        {
            throw new ArgumentException("The prototype has more zeros than poles.", nameof(zeros));
        }

        Rational b = w2 - w1, w0Sq = w1 * w2, w0 = RationalMath.Sqrt(w0Sq, work);
        var one = Cx.Of(1);

        // bilinear map of an analog pole: z = (1 + s) / (1 - s)
        Cx Digital(Cx s) => ((one + s) / (one - s)).Round(work);

        Cx[] Factors(Cx[] acc, Cx root)
        {
            var q = (stop ? Cx.Of(b) / root : b * root).Round(work);
            var r = Cx.Sqrt((q * q - Cx.Of(4 * w0Sq)).Round(work), work);
            acc = Multiply(acc, one, -Digital(Precise.Half * (q + r)), work);
            return Multiply(acc, one, -Digital(Precise.Half * (q - r)), work);
        }

        var den = poles.Aggregate(new[] { one }, Factors);

        var num = new Numerator();
        foreach (var zero in zeros)
        {
            // the prototype pair +-j Omega maps to the pairs +-j v with v = (sqrt(beta^2 + 4 w0^2) +- beta) / 2,
            // beta = B / Omega (band-stop) or B Omega (band-pass)
            var omega = RationalMath.Sqrt(zero.Square, work);
            var beta = RationalMath.Round(stop ? b / omega : b * omega, work);
            var root = RationalMath.Sqrt(beta * beta + 4 * w0Sq, work);
            foreach (var v in new[] { (root - beta) * Precise.Half, (root + beta) * Precise.Half })
            {
                num.Add(UnitPair(v * v, exact: false, digits), exact: false);
            }
        }

        for (int i = 2 * zeros.Length; i < poles.Length; i++)
        {
            // band-stop: zeros at s = +- j w0; band-pass: one zero at s = 0 and one at infinity, z = +-1
            if (!stop)
            {
                num.Add([1, 0, -1], exact: true);
            }
            else if (centre is { } c)
            {
                num.Add(CircleFactor(c, exact: true, digits), exact: true);
            }
            else
            {
                num.Add(UnitPair(w0Sq, exact: false, digits), exact: false);
            }
        }

        // the gain point: w = 1 (DC) for the band-stop, w = e^(-j 2 atan w0) for the band-pass
        var at = stop ? one : new Cx((1 - w0Sq) / (1 + w0Sq), -2 * w0 / (1 + w0Sq)).Round(work);
        return Normalize(num, den, at, target, digits, work);
    }

    // the factors of a numerator, the exactly known ones apart from the approximated ones
    private sealed class Numerator
    {
        public Rational[] Known { get; private set; } = [1];

        public Rational[] Approximated { get; private set; } = [1];

        public void Add(Rational[] factor, bool exact)
        {
            if (exact)
            {
                Known = Multiply(Known, factor);
            }
            else
            {
                Approximated = Multiply(Approximated, factor);
            }
        }
    }

    // num is the exact product of its factors; the gain is one common factor, so its zeros are those of the factors
    private static Transfer Normalize(Numerator num, Cx[] den, Cx at, Rational target, int digits, int work)
    {
        var a0 = den[0].Re;
        var a = den.Select(c => RoundSignificant(c.Re / a0, digits)).ToArray();
        // real points give an exact ratio, so the gain there is exactly the target
        var na = Evaluate(a, at, work);
        var nb = Evaluate(Multiply(num.Known, num.Approximated), at, work);
        var gain = at.Im.IsZero
            ? target * Rational.Abs(na.Re) / Rational.Abs(nb.Re)
            : RoundSignificant(target * na.Abs(work) / nb.Abs(work), digits);
        return new Transfer([.. num.Approximated.Select(c => gain * c)], num.Known, a);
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
