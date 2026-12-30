using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    /// <summary>
    /// The sine integral $\operatorname{Si}(x) = \int_0^x \sin t / t\,dt$, from
    /// $E_1(ix) = -\operatorname{Ci}(x) + i(\operatorname{Si}(x) - \pi/2)$ for $x \gt 0$; Si is odd. Absolute error below
    /// $10^{-d}$, $d$ = <paramref name="digits"/> $\le 900$, $|x| \le 1000$.
    /// </summary>
    public static Rational SineIntegral(Rational x, int digits = RationalMath.DefaultDigits)
    {
        CheckIntegralDigits(digits);
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        var e = E1(new CQ(Rational.Zero, Rational.Abs(x)), digits + 3);
        var value = RationalMath.Round((RationalMath.Pi(digits + 3) / 2) + e.Im, digits + 1);
        return x.IsNegative ? -value : value;
    }

    /// <summary>
    /// The cosine integral $\operatorname{Ci}(x) = -\int_x^\infty \cos t / t\,dt$ for $x \gt 0$; accuracy and limits as for
    /// <see cref="SineIntegral(Rational, int)"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">$x \le 0$ (the value is not real for negative $x$).</exception>
    public static Rational CosineIntegral(Rational x, int digits = RationalMath.DefaultDigits)
    {
        CheckIntegralDigits(digits);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(x, Rational.Zero);
        return RationalMath.Round(-E1(new CQ(Rational.Zero, x), digits + 3).Re, digits + 1);
    }

    /// <summary>
    /// The entire cosine integral $\operatorname{Cin}(x) = \int_0^x (1 - \cos t)/t\,dt = \gamma + \ln|x| - \operatorname{Ci}|x|$,
    /// even and without singularity; accuracy and limits as for <see cref="SineIntegral(Rational, int)"/>.
    /// </summary>
    public static Rational EntireCosineIntegral(Rational x, int digits = RationalMath.DefaultDigits)
    {
        CheckIntegralDigits(digits);
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        var a = Rational.Abs(x);
        var sum = EulerGamma(digits + 4) + RationalMath.Ln(a, digits + 4) - CosineIntegral(a, digits + 4);
        return RationalMath.Round(sum, digits + 1);
    }

    private static void CheckIntegralDigits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 900);
    }
}
