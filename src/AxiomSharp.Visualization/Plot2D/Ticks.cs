using System.Globalization;
using System.Numerics;

namespace AxiomSharp.Visualization;

/// <summary>
/// Tick marks of an axis: the exact step $s = m \cdot 10^{e}$ with $m \in \{1, 2, 5\}$ and the exact tick values
/// $k\,s$ that lie in the axis range.
/// </summary>
/// <param name="Step">The exact tick distance.</param>
/// <param name="Values">The tick positions $k\,s$, ascending.</param>
/// <param name="Decimals">Decimal places needed to print every tick exactly ($\max(0, -e)$).</param>
public sealed partial record TickSet(Rational Step, ImmutableArray<Rational> Values, int Decimals)
{
    /// <summary>The tick values printed with <see cref="Decimals"/> decimal places (invariant culture).</summary>
    public ImmutableArray<string> Labels => [.. Values.Select(Format)];

    /// <summary>Prints a value with <see cref="Decimals"/> decimal places.</summary>
    public string Format(Rational value)
    {
        // exact decimal rounding: value * 10^d rounded to an integer, then the decimal point inserted
        var scaled = Rational.Round(value * new Rational(BigInteger.Pow(10, Decimals)));
        var n = scaled.Numerator;
        var sign = n.Sign < 0 ? "-" : "";
        var digits = BigInteger.Abs(n).ToString(CultureInfo.InvariantCulture).PadLeft(Decimals + 1, '0');
        return Decimals == 0 ? sign + digits : sign + digits[..^Decimals] + "." + digits[^Decimals..];
    }
}

/// <summary>"Nice" tick steps for plot axes.</summary>
public static class Ticks
{
    /// <summary>
    /// Chooses at most <paramref name="maxTicks"/> ticks for the range $[a, b]$: the raw step
    /// $r = (b - a)/(n - 1)$ is written as $r = f \cdot 10^{e}$ with $1 \le f &lt; 10$, and the step is the smallest of
    /// $1 \cdot 10^{e}$, $2 \cdot 10^{e}$, $5 \cdot 10^{e}$, $10 \cdot 10^{e}$ that is $\ge r$. The ticks are the multiples
    /// $k\,s$ with $\lceil a/s\rceil \le k \le \lfloor b/s \rfloor$; there are at most $(b-a)/s + 1 \le n$ of them.
    /// </summary>
    public static TickSet Nice(double min, double max, int maxTicks = 8)
    {
        if (!double.IsFinite(min) || !double.IsFinite(max))
        {
            throw new ArgumentException("The range must be finite.");
        }

        if (maxTicks < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTicks), "At least two ticks are needed.");
        }

        if (max < min)
        {
            (min, max) = (max, min);
        }

        if (max == min) { min -= 1; max += 1; }

        var raw = (max - min) / (maxTicks - 1);
        var e = (int)Math.Floor(Math.Log10(raw));
        var f = raw / Math.Pow(10, e);
        if (f < 1 - 1e-9) { e--; f *= 10; }     // guard against rounding of Log10
        int m = f <= 1 + 1e-9 ? 1 : f <= 2 + 1e-9 ? 2 : f <= 5 + 1e-9 ? 5 : 10;
        if (m == 10) { m = 1; e++; }
        var step = e >= 0 ? new Rational(m * BigInteger.Pow(10, e)) : new Rational(m, BigInteger.Pow(10, -e));

        // tick indices with a relative tolerance, so that 0.7 (stored as 0.69999999999999996) still gets the tick 7/10
        var stepD = step.ToDouble();
        var kMin = new BigInteger(Math.Ceiling(min / stepD - 1e-9));
        var kMax = new BigInteger(Math.Floor(max / stepD + 1e-9));
        var values = ImmutableArray.CreateBuilder<Rational>();
        for (var k = kMin; k <= kMax; k++)
        {
            values.Add(new Rational(k) * step);
        }

        Steps.AddFormula("Nice tick step", $@"s = {m} \cdot 10^{{{e}}}", rule: "1-2-5 rule");
        return new TickSet(step, values.ToImmutable(), Math.Max(0, -e));
    }

    /// <summary>Widens $[a, b]$ to the enclosing multiples of the nice step: $[\lfloor a/s\rfloor s, \lceil b/s\rceil s]$.</summary>
    public static (double Min, double Max) NiceRange(double min, double max, int maxTicks = 8)
    {
        var step = Nice(min, max, maxTicks).Step;
        var lo = Rational.Floor(PlotGeometry.ExactRational(Math.Min(min, max)) / step) * step;
        var hi = Rational.Ceiling(PlotGeometry.ExactRational(Math.Max(min, max)) / step) * step;
        if (lo == hi)
        {
            hi += step;
        }

        return (lo.ToDouble(), hi.ToDouble());
    }
}
