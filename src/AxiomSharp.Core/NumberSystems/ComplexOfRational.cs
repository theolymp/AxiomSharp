#nullable enable

using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Transcendental functions, polar form and <see cref="System.Numerics.Complex"/> conversion for the Gaussian rationals
/// <c>ComplexOf&lt;Rational&gt;</c>. Field operations are exact; everything that needs irrational numbers
/// (exponential, logarithm, roots, trigonometry, magnitude, argument) is approximated by <see cref="RationalMath"/>
/// with an error below $10^{-\text{digits}}$ per part (default 30), exact where the value is found exactly.
/// </summary>
public static class ComplexOfRational
{
    /// <summary>The largest <c>digits</c> of these functions; the rest up to <see cref="RationalMath.MaxDigits"/> is left for guard digits.</summary>
    public const int MaxDigits = 9_000;

    private static void Check(int digits)
    {
        if (digits < 1 || digits > MaxDigits)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), digits, $"Digits must be between 1 and {MaxDigits}.");
        }
    }

    // d digits plus guard digits for factors of size 10^magnitude
    private static int Working(int digits, long magnitude)
        => magnitude <= RationalMath.MaxDigits - MaxDigits - 10
            ? digits + (int)Math.Max(0, magnitude) + 6
            : throw new OverflowException("The value is too large to be computed to the requested digits.");

    // an upper bound of log10|x| + 1, at least 0
    private static long Magnitude10(Rational x)
        => x.IsZero ? 0 : Math.Max(0, (long)Math.Ceiling((x.Numerator.GetBitLength() - x.Denominator.GetBitLength() + 1) * 0.30103) + 1);

    // an upper bound of log10 e^|x| + 1
    private static long ExpMagnitude(Rational x)
        => x.IsZero ? 0 : Magnitude10(x) <= 4 ? (long)Rational.Ceiling(Rational.Abs(x) * new Rational(4343, 10000)).Numerator + 1 : RationalMath.MaxDigits;

    private static CQ Exponential(CQ z, int digits)
    {
        long m = z.Re.IsPositive ? ExpMagnitude(z.Re) : 0;
        var e = RationalMath.Exp(z.Re, Working(digits, 0));
        var w = Working(digits, m);
        return new(e * RationalMath.Cos(z.Im, w), e * RationalMath.Sin(z.Im, w));
    }

    private static Rational Modulus(CQ z, int digits)
        => RationalMath.Sqrt(z.Re * z.Re + z.Im * z.Im, digits);

    private static Rational Phase(CQ z, int digits)
        => z.IsZero ? throw new InvalidOperationException("Argument is undefined for zero")
            : z.Im.IsZero && z.Re.IsPositive ? Rational.Zero
            : RationalMath.Atan2(z.Im, z.Re, digits);

    private static CQ Logarithm(CQ z, int digits)
    {
        if (z.IsZero)
        {
            throw new ArgumentException("Logarithm undefined for zero");
        }

        // ln|z| = ln(a^2 + b^2)/2 from the exact square of the modulus
        return new(RationalMath.Ln(z.Re * z.Re + z.Im * z.Im, digits + 1) / 2, Phase(z, digits));
    }

    // sin(a + ib) = sin a cosh b + i cos a sinh b
    private static CQ Sine(CQ z, int digits)
    {
        var (w, cosh, sinh) = Hyperbolic(z.Im, digits);
        return new(RationalMath.Sin(z.Re, w) * cosh, RationalMath.Cos(z.Re, w) * sinh);
    }

    // cos(a + ib) = cos a cosh b - i sin a sinh b
    private static CQ Cosine(CQ z, int digits)
    {
        var (w, cosh, sinh) = Hyperbolic(z.Im, digits);
        return new(RationalMath.Cos(z.Re, w) * cosh, -(RationalMath.Sin(z.Re, w) * sinh));
    }

    private static (int Working, Rational Cosh, Rational Sinh) Hyperbolic(Rational b, int digits)
    {
        var w = Working(digits, ExpMagnitude(b));
        var (up, down) = (RationalMath.Exp(b, w), RationalMath.Exp(-b, w));
        return (w, (up + down) / 2, (up - down) / 2);
    }

    // tan z = (sin 2a + i sinh 2b)/(cos 2a + cosh 2b); the denominator 2|cos z|^2 is small near the poles
    private static CQ Tangent(CQ z, int digits)
    {
        var (a, b) = (2 * z.Re, 2 * z.Im);
        for (long extra = 0; ;)
        {
            var (w, cosh, sinh) = Hyperbolic(b, Working(digits, extra));
            var d = RationalMath.Cos(a, w) + cosh;
            // log10(1/d), if d is told apart from 0 at this precision
            var small = d.IsPositive && d > Rational.Pow(10, -(w - 3)) ? Magnitude10(1 / d) : w;
            if (2 * small <= extra)
            {
                return new(RationalMath.Sin(a, w) / d, sinh / d);
            }

            extra = 2 * small + 2;
        }
    }

    extension(ComplexOf<Rational> z)
    {
        /// <summary>The magnitude (absolute value) $|z| = \sqrt{a^2 + b^2}$ to 30 digits, exact when rational; <c>Abs(digits)</c> sets the accuracy.</summary>
        public Rational Magnitude => Modulus(z, RationalMath.DefaultDigits);

        /// <summary>The argument (phase angle) $\arg z = \operatorname{atan2}(b, a)$ to 30 digits; <c>Arg(digits)</c> sets the accuracy. Undefined for $0$ (throws).</summary>
        public Rational Argument => Phase(z, RationalMath.DefaultDigits);

        /// <summary>$|z|$ with an error below $10^{-\text{digits}}$, exact when rational.</summary>
        public Rational Abs(int digits)
        {
            Check(digits);
            return Modulus(z, digits);
        }

        /// <summary>$\arg z \in (-\pi, \pi]$ with an error below $10^{-\text{digits}}$, exactly $0$ on the positive axis.</summary>
        public Rational Arg(int digits)
        {
            Check(digits);
            return Phase(z, digits);
        }

        /// <summary>True if $z$ is purely imaginary (real part zero, imaginary part non-zero).</summary>
        public bool IsImaginary => z.Re == Rational.Zero && z.Im != Rational.Zero;

        /// <summary>True if $z = 1$.</summary>
        public bool IsOne => z.Re == Rational.One && z.Im == Rational.Zero;

        /// <summary>The polar form $(|z|, \arg z)$ with errors below $10^{-\text{digits}}$.</summary>
        public (Rational magnitude, Rational argument) ToPolar(int digits = RationalMath.DefaultDigits) => (z.Abs(digits), z.Arg(digits));

        /// <summary>Converts to <see cref="System.Numerics.Complex"/> (with possible precision loss).</summary>
        public System.Numerics.Complex ToSystemComplex() => new(z.Re.ToDouble(), z.Im.ToDouble());
    }

    extension(ComplexOf<Rational>)
    {
        /// <summary>Creates $r e^{i\theta} = r(\cos\theta + i\sin\theta)$ from polar coordinates; each part has an error below $10^{-\text{digits}}$.</summary>
        public static CQ FromPolar(Rational magnitude, Rational argument, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            var w = Working(digits, Magnitude10(magnitude));
            return new(magnitude * RationalMath.Cos(argument, w), magnitude * RationalMath.Sin(argument, w));
        }

        /// <summary>Creates from a <see cref="System.Numerics.Complex"/> (parts via <see cref="Rational.FromDouble(double, double)"/>).</summary>
        public static CQ FromSystemComplex(System.Numerics.Complex value)
            => new(Rational.FromDouble(value.Real), Rational.FromDouble(value.Imaginary));

        /// <summary>Complex exponential (Euler): $e^{a+bi} = e^a(\cos b + i\sin b)$; exactly $1$ at $0$.</summary>
        /// <remarks>Here and below each part of the result has an absolute error below $10^{-\text{digits}}$.</remarks>
        public static CQ Exp(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            return Exponential(z, digits);
        }

        /// <summary>Principal complex logarithm $\ln z = \ln|z| + i\arg z$ ($z \ne 0$); exactly $0$ at $1$.</summary>
        public static CQ Log(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            return Logarithm(z, digits);
        }

        /// <summary>
        /// Principal complex power $z^w = e^{w\ln z}$. Exact for an integer $w$ with $|w| \le 1000$, and $0^w = 0$ for $\operatorname{Re} w > 0$.
        /// </summary>
        public static CQ Pow(CQ z, CQ w, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            if (z.IsZero)
            {
                if (w.IsZero)
                {
                    throw new ArgumentException("0^0 is indeterminate");
                }

                if (w.Re <= Rational.Zero)
                {
                    throw new ArgumentException("0^w undefined for Re(w) <= 0");
                }

                return CQ.Zero;
            }

            if (w.Im.IsZero && w.Re.IsInteger && Rational.Abs(w.Re) <= 1000)
            {
                var (result, factor) = (CQ.One, z);
                for (var k = Math.Abs((int)w.Re.Numerator); k > 0; k >>= 1)
                {
                    if ((k & 1) != 0)
                    {
                        result *= factor;
                    }

                    if (k > 1)
                    {
                        factor *= factor;
                    }
                }

                return w.Re.IsNegative ? CQ.One / result : result;
            }

            // a first value of the exponent gives the size of the result, which scales the error of the logarithm
            var rough = w * Logarithm(z, 10 + (int)(Magnitude10(w.Re) + Magnitude10(w.Im)));
            var size = rough.Re.IsPositive ? ExpMagnitude(rough.Re) : 0;
            var working = Working(digits, size + Magnitude10(w.Re) + Magnitude10(w.Im));
            return Exponential(w * Logarithm(z, working), digits + 1);
        }

        /// <summary>Principal complex square root, exact if it is a Gaussian rational ($\sqrt{3 + 4i} = 2 + i$).</summary>
        public static CQ Sqrt(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            if (z.IsZero)
            {
                return CQ.Zero;
            }

            // u^2 - v^2 = a and 2uv = b; exact whenever the root is a Gaussian rational
            var w = Working(digits, (Magnitude10(z.Re) + Magnitude10(z.Im) + 1) / 2);
            var s = RationalMath.Sqrt((Modulus(z, w) + Rational.Abs(z.Re)) / 2, w);
            if (z.Re >= 0)
            {
                return new(s, z.Im / (2 * s));
            }

            return new(Rational.Abs(z.Im) / (2 * s), z.Im < 0 ? -s : s);
        }

        /// <summary>$\sin z = (e^{iz} - e^{-iz})/(2i)$.</summary>
        public static CQ Sin(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            return Sine(z, digits);
        }

        /// <summary>$\cos z = (e^{iz} + e^{-iz})/2$.</summary>
        public static CQ Cos(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            return Cosine(z, digits);
        }

        /// <summary>$\tan z = \sin z/\cos z$; exactly $0$ at $0$.</summary>
        public static CQ Tan(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            return Tangent(z, digits);
        }

        /// <summary>$\sinh z = (e^z - e^{-z})/2 = -i\sin(iz)$.</summary>
        public static CQ Sinh(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            var s = Sine(new(-z.Im, z.Re), digits);
            return new(s.Im, -s.Re);
        }

        /// <summary>$\cosh z = (e^z + e^{-z})/2 = \cos(iz)$.</summary>
        public static CQ Cosh(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            return Cosine(new(-z.Im, z.Re), digits);
        }

        /// <summary>$\tanh z = \sinh z/\cosh z = -i\tan(iz)$.</summary>
        public static CQ Tanh(CQ z, int digits = RationalMath.DefaultDigits)
        {
            Check(digits);
            var t = Tangent(new(-z.Im, z.Re), digits);
            return new(t.Im, -t.Re);
        }
    }
}
