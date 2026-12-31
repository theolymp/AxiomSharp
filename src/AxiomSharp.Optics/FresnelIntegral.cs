namespace AxiomSharp.Optics;

/// <summary>
/// The Fresnel integrals $C(x) = \int_0^x\cos(\pi t^2/2)\,dt$ and $S(x) = \int_0^x\sin(\pi t^2/2)\,dt$ by their power
/// series, for $|x| \le 15$.
/// </summary>
public static class FresnelIntegral
{
    private const int MaxArgument = 15;

    // internal callers ask for a few guard digits more than the public limit
    private const int MaxInternalDigits = OpticsMath.MaxDigits + 10;

    /// <summary>$C(x)$, rounded to <paramref name="digits"/> decimals.</summary>
    public static Rational C(Rational x, int digits) => Series(x, digits, 0);

    /// <summary>$S(x)$, rounded to <paramref name="digits"/> decimals.</summary>
    public static Rational S(Rational x, int digits) => Series(x, digits, 1);

    // sum of (-1)^n (pi/2)^m x^(2m+1) / (m! (2m+1)) over m = first, first + 2, ...
    private static Rational Series(Rational x, int digits, int first)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxInternalDigits);
        if (x > MaxArgument || x < -MaxArgument)
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"The Fresnel integrals are computed for |x| <= {MaxArgument}.");
        }

        // the largest term is about exp(pi x^2/2), so that many digits cancel (pi/(2 ln 10) < 0.69)
        long square = (long)Rational.Ceiling(x * x).Numerator + 1;
        int working = digits + (int)(square * 69 / 100) + 15;
        var y = RationalMath.Round(RationalMath.Pi(working) * x * x / 2, working);
        var power = first == 0 ? x : RationalMath.Round(x * y, working);
        var small = new Rational(1, System.Numerics.BigInteger.Pow(10, digits + 5));
        var sum = Rational.Zero;
        var ySquared = RationalMath.Round(y * y, working);
        bool negative = false;
        for (int m = first; ; m += 2)
        {
            var term = RationalMath.Round(power / ((2 * m) + 1), working);
            sum += negative ? -term : term;
            negative = !negative;
            if (m > 2 * square && term < small && -term < small)
            {
                return RationalMath.Round(sum, digits);
            }

            power = RationalMath.Round(power * ySquared / ((long)(m + 1) * (m + 2)), working);
        }
    }
}
