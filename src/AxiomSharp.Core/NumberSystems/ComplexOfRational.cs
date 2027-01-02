#nullable enable

using AxiomSharp.Core.Expressions;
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

    // refuses results whose size alone would take more digits than the methods give
    private static void CheckSize(long magnitude)
    {
        if (magnitude > RationalMath.MaxDigits - MaxDigits - 10)
        {
            throw new OverflowException("The value is too large to be computed to the requested digits.");
        }
    }

    // Each part is a formula of constants: its evaluation raises the working precision until the error is below 10^-digits,
    // whatever is lost by large factors, cancellation or a nearly vanishing denominator.
    private static Rational Value(Expression e, int digits) => BallEvaluator.Evaluate(e, EvaluationContext.Empty.WithDigits(digits));

    private static Expression C(Rational x) => Expression.Constant(x);

    private static CQ Parts(Expression re, Expression im, int digits) => new(Value(re, digits), Value(im, digits));

    internal static CQ Exponential(CQ z, int digits)
        => ExponentialOf(C(z.Re), C(z.Im), digits);

    private static CQ ExponentialOf(Expression re, Expression im, int digits)
    {
        var e = Fn.Exp(re);
        return Parts(e * Fn.Cos(im), e * Fn.Sin(im), digits);
    }

    private static Expression LogModulus(CQ z) => Fn.Ln(C(z.Re * z.Re + z.Im * z.Im)) * C(new Rational(1, 2));

    private static Expression PhaseOf(CQ z) => z.Im.IsZero && z.Re.IsPositive ? C(Rational.Zero) : Fn.Atan2(C(z.Im), C(z.Re));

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
        return Parts(LogModulus(z), PhaseOf(z), digits);
    }

    // sin(a + ib) = sin a cosh b + i cos a sinh b
    private static CQ Sine(CQ z, int digits)
    {
        CheckSize(ExpMagnitude(z.Im));
        var (a, b) = (C(z.Re), C(z.Im));
        return Parts(Fn.Sin(a) * Fn.Cosh(b), Fn.Cos(a) * Fn.Sinh(b), digits);
    }

    // cos(a + ib) = cos a cosh b - i sin a sinh b
    private static CQ Cosine(CQ z, int digits)
    {
        CheckSize(ExpMagnitude(z.Im));
        var (a, b) = (C(z.Re), C(z.Im));
        return Parts(Fn.Cos(a) * Fn.Cosh(b), -(Fn.Sin(a) * Fn.Sinh(b)), digits);
    }

    // tan z = (sin 2a + i sinh 2b)/(cos 2a + cosh 2b); the denominator 2|cos z|^2 is small near the poles
    private static CQ Tangent(CQ z, int digits)
    {
        // |tan z -+ i| is about 2 e^(-2|b|), below 10^-(digits + 2) from here on, and ln 10 < 2.31
        if (Rational.Abs(z.Im) > new Rational((digits + 3) * 231L, 200) + 1)
        {
            return new(Rational.Zero, z.Im.IsNegative ? -Rational.One : Rational.One);
        }

        var (a, b) = (C(2 * z.Re), C(2 * z.Im));
        var d = Fn.Cos(a) + Fn.Cosh(b);
        return Parts(Fn.Sin(a) / d, Fn.Sinh(b) / d, digits);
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
            CheckSize(z.Re.IsPositive ? ExpMagnitude(z.Re) : 0);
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

            // a first value of the exponent gives the size of the result
            var rough = w * Logarithm(z, 10 + (int)(Magnitude10(w.Re) + Magnitude10(w.Im)));
            CheckSize(rough.Re.IsPositive ? ExpMagnitude(rough.Re) : 0);
            var (length, angle) = (LogModulus(z), PhaseOf(z));
            return ExponentialOf(C(w.Re) * length - C(w.Im) * angle, C(w.Re) * angle + C(w.Im) * length, digits);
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
            var half = C(new Rational(1, 2));
            var modulus = Fn.Sqrt(C(z.Re * z.Re + z.Im * z.Im));
            var u = Fn.Sqrt((modulus + C(Rational.Abs(z.Re))) * half);
            var v = C(Rational.Abs(z.Im)) * half / u;
            return z.Re >= 0
                ? Parts(u, z.Im.IsNegative ? -v : v, digits)
                : Parts(v, z.Im < 0 ? -u : u, digits);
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
