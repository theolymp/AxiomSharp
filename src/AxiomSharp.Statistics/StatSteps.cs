using System.Numerics;
using System.Globalization;

namespace AxiomSharp.Statistics;

/// <summary>Formatting helpers for the LaTeX of calculation steps.</summary>
internal static class StatSteps
{
    /// <summary>
    /// $\sqrt{x}$ with <paramref name="digits"/> digits relative to its size: <see cref="RationalMath.Sqrt"/> rounds to decimal
    /// places, which turns the root of a tiny variance into 0.
    /// </summary>
    public static Rational Sqrt(Rational x, int digits = RationalMath.DefaultDigits) => Root(x, 2, digits);

    /// <summary>$\sqrt[n]{x}$ with <paramref name="digits"/> digits relative to its size.</summary>
    public static Rational Root(Rational x, int degree, int digits = RationalMath.DefaultDigits)
    {
        if (x <= Rational.Zero || x >= Rational.One)
        {
            return RationalMath.Root(x, degree, digits);
        }

        // x * 10^(degree * shift) >= 1, and the root of that is 10^shift times the wanted one
        var step = BigInteger.Pow(10, degree);
        var gap = (int)(Math.Max(0L, x.Denominator.GetBitLength() - x.Numerator.GetBitLength() - 1) * 0.30102 / degree);
        var factor = BigInteger.Pow(step, gap);
        var shift = BigInteger.Pow(10, gap);
        while (x * factor < Rational.One)
        {
            factor *= step;
            shift *= 10;
        }

        return RationalMath.Root(x * factor, degree, digits) / shift;
    }

    public static Rational Min(Rational a, Rational b) => a <= b ? a : b;

    /// <summary>
    /// LaTeX for a number: short exact fractions as <c>\frac{p}{q}</c>, long fractions (approximations of irrational
    /// numbers) as a decimal with up to 6 decimals.
    /// </summary>
    public static string Num(Rational value)
    {
        if (value.IsInteger || value.Denominator < 10_000 && System.Numerics.BigInteger.Abs(value.Numerator) < 10_000_000)
        {
            return LatexFormatter.Format(value);
        }

        return Decimal(value);
    }

    /// <summary>Decimal rendering with 6 decimals (rounded), e.g. <c>2.828427</c>.</summary>
    public static string Decimal(Rational value, int decimals = 6)
    {
        var scale = System.Numerics.BigInteger.Pow(10, decimals);
        var scaled = value.Numerator * scale;
        var q = System.Numerics.BigInteger.DivRem(scaled, value.Denominator, out var r);
        if (System.Numerics.BigInteger.Abs(r) * 2 >= value.Denominator)
        {
            q += scaled.Sign;
        }

        var negative = q.Sign < 0;
        var text = System.Numerics.BigInteger.Abs(q).ToString(CultureInfo.InvariantCulture).PadLeft(decimals + 1, '0');
        var result = text[..^decimals] + "." + text[^decimals..];
        return negative ? "-" + result : result;
    }
}
