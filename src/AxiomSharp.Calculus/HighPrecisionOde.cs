using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Calculus;

/// <summary>
/// Values of differential equations with a requested number of decimals: Gragg-Bulirsch-Stoer extrapolation of the modified
/// midpoint rule in rational arithmetic. A result is only returned if two independent runs (other step sizes, more guard
/// digits, smaller tolerance) agree to the requested accuracy; otherwise the methods throw.
/// </summary>
internal static class HighPrecisionOde
{
    private const int Attempts = 4, MaxSteps = 4000, MaxEvaluations = 2_000_000;

    private static Rational Tenth(int digits) => new(BigInteger.One, BigInteger.Pow(10, digits));

    private static double Log10(Rational r) =>
        r.IsZero ? double.NegativeInfinity : BigInteger.Log10(BigInteger.Abs(r.Numerator)) - BigInteger.Log10(r.Denominator);

    internal static void CheckDigits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, RationalMath.MaxDigits / 4);
    }

    /// <summary>Evaluates at two precisions until both agree to <paramref name="digits"/> decimals.</summary>
    internal static Rational[] Certified(Func<int, int, Rational[]> run, int digits)
    {
        var target = Tenth(digits + 1);
        int extra = 0;
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            var first = run(digits + 10 + extra, 0);
            var second = run(digits + 22 + extra, 1);
            var difference = Rational.Zero;
            for (int i = 0; i < first.Length; i++)
            {
                difference = Rational.Max(difference, Rational.Abs(first[i] - second[i]));
            }

            if (difference <= target)
            {
                return [.. second.Select(v => RationalMath.Round(v, digits + 3))];
            }

            extra += Math.Max(12, (int)Math.Ceiling(Log10(difference) + digits) + 5);
            if (digits + 22 + extra > RationalMath.MaxDigits / 2)
            {
                break;
            }
        }

        throw new InvalidOperationException($"The accuracy of {digits} decimals cannot be confirmed (unstable or singular problem).");
    }

    /// <summary>
    /// The solution of $v' = f(t, v)$, $v(t_0) = v_0$, at <paramref name="to"/>. The factories get the working precision in decimals.
    /// </summary>
    internal static Rational[] Integrate(Func<int, Func<Rational, Rational[], Rational[]>> slope,
        Func<int, (Rational T0, Rational[] Values)> start, Rational to, int digits)
    {
        CheckDigits(digits);
        return Certified((work, run) =>
        {
            var (t0, values) = start(work);
            return Run(slope(work), t0, values, to, work, run);
        }, digits);
    }

    private static Rational[] Run(Func<Rational, Rational[], Rational[]> f, Rational at, Rational[] value, Rational to, int work, int run)
    {
        if (at == to)
        {
            return value;
        }

        var tolerance = Tenth(work - 5);
        var span = to - at;
        var h = RationalMath.Round(span / (run == 0 ? 8 : 11), work);
        var minimum = Rational.Abs(span) / 10_000_000;
        int columns = Math.Clamp(work / 3 + 4, 8, 48);
        int evaluations = 0;
        Rational[] Slope(Rational t, Rational[] v)
        {
            if (++evaluations > MaxEvaluations)
            {
                throw new InvalidOperationException("The numerical solution needs too many evaluations (stiff equation or interval too long).");
            }

            return f(t, v);
        }

        for (int steps = 0; at != to; steps++)
        {
            if (steps > MaxSteps || Rational.Abs(h) < minimum && Rational.Abs(to - at) >= minimum)
            {
                throw Stopped(at);
            }

            if (Rational.Abs(to - at) <= Rational.Abs(h))
            {
                h = to - at;
            }

            (Rational[] Value, int Columns)? step = null;
            try
            {
                step = Extrapolate(Slope, at, value, h, columns, tolerance, work);
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException) { }        // outside the domain: a smaller step

            if (step is not { } accepted)
            {
                h = RationalMath.Round(h / 2, work);
                continue;
            }

            at = h == to - at ? to : at + h;
            value = accepted.Value;
            if (value.Any(v => Log10(v) > 500))
            {
                throw Stopped(at);
            }

            if (accepted.Columns < columns / 2)
            {
                h = RationalMath.Round(h * 3 / 2, work);
            }
            else if (accepted.Columns > 3 * columns / 4)
            {
                h = RationalMath.Round(h * 7 / 10, work);
            }
        }

        return value;
    }

    private static InvalidOperationException Stopped(Rational at) =>
        new($"The numerical solution cannot be continued beyond {at.ToDouble():G6} (singularity or stiff equation).");

    // one step of length h: Aitken-Neville extrapolation in h² of the midpoint results with 2, 4, 6, ... substeps
    private static (Rational[] Value, int Columns)? Extrapolate(Func<Rational, Rational[], Rational[]> f, Rational at, Rational[] value,
        Rational h, int columns, Rational tolerance, int work)
    {
        var slope = f(at, value);
        Rational[][] previous = [];
        for (int j = 0; j < columns; j++)
        {
            var row = new Rational[j + 1][];
            row[0] = Midpoint(f, at, value, slope, h, 2 * (j + 1), work);
            for (int k = 1; k <= j; k++)
            {
                var factor = new Rational((j + 1) * (j + 1), (j + 1 - k) * (j + 1 - k)) - 1;
                row[k] = [.. row[k - 1].Select((v, i) => RationalMath.Round(v + (v - previous[k - 1][i]) / factor, work))];
            }

            if (j >= 2 && row[j].Select((v, i) => Rational.Abs(v - row[j - 1][i]) <= tolerance * Rational.Max(Rational.One, Rational.Abs(v))).All(ok => ok))
            {
                return (row[j], j);
            }

            previous = row;
        }

        return null;
    }

    // Gragg's modified midpoint rule with smoothing step
    private static Rational[] Midpoint(Func<Rational, Rational[], Rational[]> f, Rational at, Rational[] value, Rational[] slope,
        Rational h, int n, int work)
    {
        var d = h / n;
        var before = value;
        Rational[] current = [.. value.Select((v, i) => RationalMath.Round(v + d * slope[i], work))];
        for (int m = 1; m < n; m++)
        {
            var k = f(RationalMath.Round(at + d * m, work), current);
            (before, current) = (current, [.. before.Select((v, i) => RationalMath.Round(v + 2 * d * k[i], work))]);
        }

        var last = f(at + h, current);
        return [.. current.Select((v, i) => RationalMath.Round((v + before[i] + d * last[i]) / 2, work))];
    }
}
