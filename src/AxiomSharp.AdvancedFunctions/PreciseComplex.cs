#nullable enable

using System.Numerics;
using ComplexNumber = System.Numerics.Complex;

namespace AxiomSharp.AdvancedFunctions;

/// <summary>
/// A complex number with exact <see cref="Rational"/> parts, used internally for the complex Bessel functions: products and
/// quotients are exact, and the transcendental helpers in <see cref="PreciseComplexMath"/> are accurate to a requested number
/// of significant digits, so cancellation can be compensated by guard digits as in <see cref="RationalSpecialFunctions"/>.
/// </summary>
internal readonly record struct PreciseComplex(Rational Re, Rational Im)
{
    public static PreciseComplex Zero => new(Rational.Zero, Rational.Zero);
    public static PreciseComplex One => new(Rational.One, Rational.Zero);
    public static PreciseComplex ImaginaryOne => new(Rational.Zero, Rational.One);

    public static implicit operator PreciseComplex(Rational r) => new(r, Rational.Zero);
    public static implicit operator PreciseComplex(int n) => new(n, Rational.Zero);

    /// <summary>The exact binary value of a finite <see cref="ComplexNumber"/>.</summary>
    public static PreciseComplex FromComplex(ComplexNumber z)
    {
        if (!double.IsFinite(z.Real) || !double.IsFinite(z.Imaginary))
        {
            throw new ArgumentException("Order and argument must be finite.");
        }

        return new(Rational.FromDouble(z.Real, 0), Rational.FromDouble(z.Imaginary, 0));
    }

    public bool IsZero => Re.IsZero && Im.IsZero;
    public bool IsInteger => Im.IsZero && Re.IsInteger;
    public PreciseComplex Conjugate => new(Re, -Im);
    public Rational NormSquared => Re * Re + Im * Im;
    public ComplexNumber ToComplex() => new(Re.ToDouble(), Im.ToDouble());

    /// <summary>$\log_{10}|z|$ (accurate to a few units in the last place of a double; $-\infty$ for $0$).</summary>
    public double Log10Magnitude
    {
        get
        {
            double a = Log10Abs(Re), b = Log10Abs(Im);
            double m = Math.Max(a, b);
            if (double.IsNegativeInfinity(m))
            {
                return m;
            }

            double n = Math.Min(a, b);
            return m + 0.5 * Math.Log10(1 + Math.Pow(10, 2 * (n - m)));
        }
    }

    /// <summary>$|z|$ as a double (overflow to infinity for huge values).</summary>
    public double Magnitude => Math.Pow(10, Log10Magnitude);

    public static double Log10Abs(Rational r) =>
        r.IsZero ? double.NegativeInfinity : BigInteger.Log10(BigInteger.Abs(r.Numerator)) - BigInteger.Log10(r.Denominator);

    public static PreciseComplex operator +(PreciseComplex a, PreciseComplex b) => new(a.Re + b.Re, a.Im + b.Im);
    public static PreciseComplex operator -(PreciseComplex a, PreciseComplex b) => new(a.Re - b.Re, a.Im - b.Im);
    public static PreciseComplex operator -(PreciseComplex a) => new(-a.Re, -a.Im);
    public static PreciseComplex operator *(PreciseComplex a, PreciseComplex b) =>
        new(a.Re * b.Re - a.Im * b.Im, a.Re * b.Im + a.Im * b.Re);
    public static PreciseComplex operator /(PreciseComplex a, PreciseComplex b)
    {
        if (b.Im.IsZero)
        {
            return new(a.Re / b.Re, a.Im / b.Re);
        }

        var n = b.NormSquared;
        var p = a * b.Conjugate;
        return new(p.Re / n, p.Im / n);
    }

    /// <summary>Both parts rounded to <paramref name="digits"/> decimal places.</summary>
    public PreciseComplex Round(int digits) => new(RationalMath.Round(Re, digits), RationalMath.Round(Im, digits));

    /// <summary>Rounded to about <paramref name="digits"/> significant digits relative to $|z|$.</summary>
    public PreciseComplex RoundRelative(int digits)
    {
        if (IsZero)
        {
            return this;
        }

        int places = Math.Max(1, digits - (int)Math.Floor(Log10Magnitude));
        return Round(places);
    }
}

/// <summary>Elementary functions of <see cref="PreciseComplex"/> numbers with a requested accuracy.</summary>
internal static class PreciseComplexMath
{
    private const double Log10E = 0.43429448190325182;

    /// <summary>$e^{z}$ to <paramref name="digits"/> significant digits.</summary>
    public static PreciseComplex Exp(PreciseComplex z, int digits)
    {
        double re = z.Re.ToDouble();
        int extra = re < 0 ? (int)Math.Ceiling(-re * Log10E) : 0;
        var m = RationalMath.Exp(z.Re, digits + 5 + extra);
        if (z.Im.IsZero)
        {
            return new PreciseComplex(m, Rational.Zero).RoundRelative(digits + 3);
        }

        var c = RationalMath.Cos(z.Im, digits + 5);
        var s = RationalMath.Sin(z.Im, digits + 5);
        return new PreciseComplex(m * c, m * s).RoundRelative(digits + 3);
    }

    /// <summary>Principal logarithm $\operatorname{Ln} z = \ln|z| + i\arg z$, $\arg z \in (-\pi, \pi]$, to <paramref name="digits"/> decimal places.</summary>
    public static PreciseComplex Ln(PreciseComplex z, int digits)
    {
        if (z.IsZero)
        {
            throw new ArgumentException("Ln(0) is undefined.");
        }

        var re = RationalMath.Ln(z.NormSquared, digits + 3) / 2;
        var im = z.Im.IsZero && z.Re.IsPositive ? Rational.Zero : RationalMath.Atan2(z.Im, z.Re, digits + 3);
        return new PreciseComplex(re, im).Round(digits + 2);
    }

    /// <summary>Principal power $z^{w} = e^{w\operatorname{Ln} z}$ to <paramref name="digits"/> significant digits (exact powers for small integer $w$).</summary>
    public static PreciseComplex Pow(PreciseComplex z, PreciseComplex w, int digits)
    {
        if (w.IsZero)
        {
            return PreciseComplex.One;
        }

        if (w.IsInteger && BigInteger.Abs(w.Re.Numerator) <= 4096)
        {
            int n = (int)w.Re.Numerator;
            var p = IntegerPower(z, Math.Abs(n), digits + 10);
            return (n < 0 ? PreciseComplex.One / p : p).RoundRelative(digits + 3);
        }
        if (z.IsZero)
        {
            return PreciseComplex.Zero;
        }

        int scale = (int)Math.Ceiling(Math.Max(0, Math.Log10(w.Magnitude + 1)));
        var lnz = Ln(z, digits + 5 + scale);
        return Exp(w * lnz, digits);
    }

    private static PreciseComplex IntegerPower(PreciseComplex z, int n, int digits)
    {
        var result = PreciseComplex.One;
        var b = z;
        while (n > 0)
        {
            if ((n & 1) != 0)
            {
                result = (result * b).RoundRelative(digits);
            }

            n >>= 1;
            if (n > 0)
            {
                b = (b * b).RoundRelative(digits);
            }
        }
        return result;
    }

    /// <summary>$\pi$ to <paramref name="digits"/> decimal places.</summary>
    public static Rational Pi(int digits) => RationalMath.Pi(digits);

    /// <summary>
    /// $\sin \pi\nu$ and $\cos \pi\nu$ for complex $\nu$, relative accuracy <paramref name="digits"/> also next to their zeros:
    /// $\nu$ is first reduced modulo $2$ exactly, and guard digits are added for the distance to the nearest zero.
    /// Exact values at integers and half-integers.
    /// </summary>
    public static (PreciseComplex Sin, PreciseComplex Cos) SinCosPi(PreciseComplex nu, int digits)
    {
        var shift = new Rational(2 * new BigInteger(Math.Round(nu.Re.ToDouble() / 2)));
        var r = nu with { Re = nu.Re - shift };       // sin, cos have period 2
        if (r.Im.IsZero)
        {
            var twice = 2 * r.Re;
            if (twice.IsInteger)
            {
                int q = (int)(((twice.Numerator % 4) + 4) % 4);     // r = q/2 mod 2
                return q switch
                {
                    0 => (PreciseComplex.Zero, PreciseComplex.One),
                    1 => (PreciseComplex.One, PreciseComplex.Zero),
                    2 => (PreciseComplex.Zero, -PreciseComplex.One),
                    _ => (-PreciseComplex.One, PreciseComplex.Zero),
                };
            }
        }
        double re = r.Re.ToDouble(), im = r.Im.ToDouble();
        double toZero = Math.Min(Math.Abs(re - Math.Round(re)), Math.Abs(re - 0.5 - Math.Round(re - 0.5)));
        double dist = Math.Sqrt(toZero * toZero + im * im);
        int guard = dist > 0 ? Math.Max(0, (int)Math.Ceiling(-Math.Log10(dist))) : 0;
        if (dist == 0)
        {
            guard = (int)Math.Ceiling(-Math.Min(PreciseComplex.Log10Abs(r.Re - Rational.Round(2 * r.Re) / 2), 0)) + 2;
        }

        int work = digits + guard + 5;
        var pi = RationalMath.Pi(work + 3);
        var a = pi * r.Re;
        var b = pi * r.Im;
        var (sa, ca) = (RationalMath.Sin(a, work), RationalMath.Cos(a, work));
        if (b.IsZero)
        {
            return (new PreciseComplex(sa, Rational.Zero).RoundRelative(digits + 3), new PreciseComplex(ca, Rational.Zero).RoundRelative(digits + 3));
        }

        var (sh, ch) = (RationalMath.Sinh(b, work), RationalMath.Cosh(b, work));
        // sin(a + ib) = sin a cosh b + i cos a sinh b, cos(a + ib) = cos a cosh b - i sin a sinh b
        var sin = new PreciseComplex(sa * ch, ca * sh).RoundRelative(digits + 3);
        var cos = new PreciseComplex(ca * ch, -(sa * sh)).RoundRelative(digits + 3);
        return (sin, cos);
    }

    /// <summary>$e^{i\pi\nu} = \cos\pi\nu + i\sin\pi\nu$ (exact at integers and half-integers).</summary>
    public static PreciseComplex ExpIPi(PreciseComplex nu, int digits)
    {
        var (s, c) = SinCosPi(nu, digits);
        return c + PreciseComplex.ImaginaryOne * s;
    }

    /// <summary>
    /// Reciprocal gamma function $1/\Gamma(z)$ (entire, $0$ at $z = 0, -1, -2, \dots$) to <paramref name="digits"/> significant
    /// digits: $\frac{1}{\Gamma(z)} = z(z+1)\cdots(z+N-1)\,e^{-\ln\Gamma(z+N)}$ with Stirling's series for $\ln\Gamma(z+N)$,
    /// $\operatorname{Re}(z+N) \ge 0.6\,\text{digits} + 5$.
    /// </summary>
    public static PreciseComplex ReciprocalGamma(PreciseComplex z, int digits)
    {
        if (z.IsInteger)
        {
            if (!z.Re.IsPositive)
            {
                return PreciseComplex.Zero;
            }

            if (z.Re.Numerator <= 2000)
            {
                return new Rational(BigInteger.One, RationalSpecialFunctions.Factorial((int)z.Re.Numerator - 1));
            }
        }
        double target = Math.Max(10, 0.6 * digits + 5);
        double re = z.Re.ToDouble();
        int n = re >= target ? 0 : (int)Math.Ceiling(target - re);
        var p = PreciseComplex.One;
        for (int k = 0; k < n; k++)
        {
            p = (p * (z + k)).RoundRelative(digits + 10);
        }

        var w = z + n;
        var lg = LnGammaStirling(w, digits + 5);
        return (p * Exp(-lg, digits + 5)).RoundRelative(digits + 3);
    }

    // ln Γ(w) = (w - 1/2) Ln w - w + ln(2π)/2 + Σ B_2k / (2k (2k-1) w^(2k-1)), Re w large
    private static PreciseComplex LnGammaStirling(PreciseComplex w, int digits)
    {
        int scale = (int)Math.Ceiling(Math.Max(0, w.Log10Magnitude));
        int work = digits + scale + 5;
        var lnw = Ln(w, work);
        var half = new Rational(1, 2);
        var sum = (w - half) * lnw - w + RationalMath.Ln(2 * RationalMath.Pi(work + 3), work) / 2;
        var inv = (PreciseComplex.One / w).RoundRelative(work + 5);
        var inv2 = (inv * inv).RoundRelative(work + 5);
        var power = inv;
        for (int k = 1; k < 4 * work + 20; k++)
        {
            var term = power * (RationalSpecialFunctions.Bernoulli(2 * k) / ((2 * k) * (2 * k - 1)));
            sum += term;
            if (term.Log10Magnitude < -(digits + 3))
            {
                break;
            }

            power = (power * inv2).RoundRelative(work + 5);
        }
        return sum.Round(digits + 2);
    }
}
