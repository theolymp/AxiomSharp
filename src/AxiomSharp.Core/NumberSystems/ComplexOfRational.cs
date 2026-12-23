#nullable enable

using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Transcendental functions, polar form and <see cref="System.Numerics.Complex"/> conversion for the Gaussian rationals
/// <c>ComplexOf&lt;Rational&gt;</c>. Field operations are exact; everything that needs irrational numbers
/// (exponential, logarithm, roots, trigonometry, magnitude, argument) is approximated by <see cref="RationalMath"/>.
/// </summary>
public static class ComplexOfRational
{
    extension(ComplexOf<Rational> z)
    {
        /// <summary>The magnitude (absolute value) $|z| = \sqrt{a^2 + b^2}$, approximated by <see cref="RationalMath.Sqrt(Rational, int)"/>.</summary>
        public Rational Magnitude => RationalMath.Sqrt(z.Re * z.Re + z.Im * z.Im);

        /// <summary>The argument (phase angle) $\arg z = \operatorname{atan2}(b, a)$; undefined for $0$ (throws).</summary>
        public Rational Argument
        {
            get
            {
                if (z.Re == Rational.Zero && z.Im == Rational.Zero)
                {
                    throw new InvalidOperationException("Argument is undefined for zero");
                }

                return RationalMath.Atan2(z.Im, z.Re);
            }
        }

        /// <summary>True if $z$ is purely imaginary (real part zero, imaginary part non-zero).</summary>
        public bool IsImaginary => z.Re == Rational.Zero && z.Im != Rational.Zero;

        /// <summary>True if $z = 1$.</summary>
        public bool IsOne => z.Re == Rational.One && z.Im == Rational.Zero;

        /// <summary>The polar form $(|z|, \arg z)$.</summary>
        public (Rational magnitude, Rational argument) ToPolar() => (z.Magnitude, z.Argument);

        /// <summary>Converts to <see cref="System.Numerics.Complex"/> (with possible precision loss).</summary>
        public System.Numerics.Complex ToSystemComplex() => new(z.Re.ToDouble(), z.Im.ToDouble());
    }

    extension(ComplexOf<Rational>)
    {
        /// <summary>Creates $r e^{i\theta} = r(\cos\theta + i\sin\theta)$ from polar coordinates.</summary>
        public static CQ FromPolar(Rational magnitude, Rational argument)
            => new(magnitude * RationalMath.Cos(argument), magnitude * RationalMath.Sin(argument));

        /// <summary>Creates from a <see cref="System.Numerics.Complex"/> (parts via <see cref="Rational.FromDouble(double, double)"/>).</summary>
        public static CQ FromSystemComplex(System.Numerics.Complex value)
            => new(Rational.FromDouble(value.Real), Rational.FromDouble(value.Imaginary));

        /// <summary>Complex exponential (Euler): $e^{a+bi} = e^a(\cos b + i\sin b)$.</summary>
        public static CQ Exp(CQ z)
        {
            var e = RationalMath.Exp(z.Re);
            return new(e * RationalMath.Cos(z.Im), e * RationalMath.Sin(z.Im));
        }

        /// <summary>Principal complex logarithm $\ln z = \ln|z| + i\arg z$ ($z \ne 0$).</summary>
        public static CQ Log(CQ z)
        {
            if (z.IsZero)
            {
                throw new ArgumentException("Logarithm undefined for zero");
            }

            return new(RationalMath.Ln(z.Magnitude), z.Argument);
        }

        /// <summary>Complex power $z^w = e^{w\ln z}$.</summary>
        public static CQ Pow(CQ z, CQ w)
        {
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
            return CQ.Exp(w * CQ.Log(z));
        }

        /// <summary>Principal complex square root, exact if it is a Gaussian rational ($\sqrt{3 + 4i} = 2 + i$).</summary>
        public static CQ Sqrt(CQ z)
        {
            if (z.IsZero)
            {
                return CQ.Zero;
            }
            // u^2 - v^2 = a and 2uv = b; exact whenever the root is a Gaussian rational
            var s = RationalMath.Sqrt((z.Magnitude + Rational.Abs(z.Re)) / 2);
            if (z.Re >= 0)
            {
                return new(s, z.Im / (2 * s));
            }

            return new(Rational.Abs(z.Im) / (2 * s), z.Im < 0 ? -s : s);
        }

        /// <summary>$\sin z = (e^{iz} - e^{-iz})/(2i)$.</summary>
        public static CQ Sin(CQ z)
        {
            var iz = CQ.I * z;
            return (CQ.Exp(iz) - CQ.Exp(-iz)) / (2 * CQ.I);
        }

        /// <summary>$\cos z = (e^{iz} + e^{-iz})/2$.</summary>
        public static CQ Cos(CQ z)
        {
            var iz = CQ.I * z;
            return (CQ.Exp(iz) + CQ.Exp(-iz)) / 2;
        }

        /// <summary>$\tan z = \sin z/\cos z$.</summary>
        public static CQ Tan(CQ z)
        {
            var c = CQ.Cos(z);
            if (c.IsZero)
            {
                throw new DivideByZeroException("Tangent undefined where cosine is zero");
            }

            return CQ.Sin(z) / c;
        }

        /// <summary>$\sinh z = (e^z - e^{-z})/2$.</summary>
        public static CQ Sinh(CQ z) => (CQ.Exp(z) - CQ.Exp(-z)) / 2;

        /// <summary>$\cosh z = (e^z + e^{-z})/2$.</summary>
        public static CQ Cosh(CQ z) => (CQ.Exp(z) + CQ.Exp(-z)) / 2;

        /// <summary>$\tanh z = \sinh z/\cosh z$.</summary>
        public static CQ Tanh(CQ z)
        {
            var c = CQ.Cosh(z);
            if (c.IsZero)
            {
                throw new DivideByZeroException("Hyperbolic tangent undefined where hyperbolic cosine is zero");
            }

            return CQ.Sinh(z) / c;
        }
    }
}
