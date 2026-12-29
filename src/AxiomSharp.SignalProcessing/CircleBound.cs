using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>A lower bound of a polynomial on the unit circle (not public API).</summary>
internal static class CircleBound
{
    private const int MaxDepth = 80;

    /// <summary>
    /// A positive lower bound of $|A(z)|^2/a_0^2$ on $|z| = 1$, at least a quarter of the minimum, or 0 when none is found,
    /// as with a zero on the circle.
    /// </summary>
    /// <remarks>
    /// $|A|^2$ is a polynomial in $c = \cos\omega$. Its Bernstein coefficients on an interval enclose its values, and halving the
    /// interval makes the enclosure as tight as needed.
    /// </remarks>
    public static Rational Of(Rational[] a)
    {
        int n = a.Length - 1;
        var bernstein = Bernstein(Power(a), n);
        var a0 = a[0] * a[0];

        // the values at interval ends are attained, the smallest one bounds the minimum from above
        var attained = Smaller(bernstein[0], bernstein[n]);
        var bound = attained;
        var open = new Stack<(Rational[] Coefficients, int Depth)>();
        open.Push((bernstein, 0));
        while (open.TryPop(out var part))
        {
            var lowest = part.Coefficients.Min();
            attained = Smaller(attained, Smaller(part.Coefficients[0], part.Coefficients[n]));
            if (!attained.IsPositive || part.Depth > MaxDepth)
            {
                return Rational.Zero;
            }

            if (4 * lowest >= attained)
            {
                bound = Smaller(bound, lowest);
                continue;
            }

            var (left, right) = Halve(part.Coefficients);
            open.Push((left, part.Depth + 1));
            open.Push((right, part.Depth + 1));
        }

        return bound / a0;
    }

    private static Rational Smaller(Rational x, Rational y) => x < y ? x : y;

    // |A|^2 = r_0 + 2 sum r_k T_k(c) with the autocorrelation r, in powers of c
    private static Rational[] Power(Rational[] a)
    {
        int n = a.Length - 1;
        var sum = Zeros(n + 1);
        var previous = Zeros(n + 1);
        var current = Zeros(n + 1);
        current[0] = 1;
        for (int k = 0; k <= n; k++)
        {
            var r = Rational.Zero;
            for (int i = 0; i + k <= n; i++)
            {
                r += a[i] * a[i + k];
            }

            for (int i = 0; i <= n; i++)
            {
                sum[i] += (k == 0 ? 1 : 2) * r * current[i];
            }

            // T_1 = c, T_(k+1) = 2 c T_k - T_(k-1)
            var next = Zeros(n + 1);
            for (int i = 0; i <= n; i++)
            {
                next[i] = (i > 0 ? (k == 0 ? 1 : 2) * current[i - 1] : Rational.Zero) - previous[i];
            }

            (previous, current) = (current, next);
        }

        return sum;
    }

    // the Bernstein coefficients on -1 <= c <= 1 of a polynomial in powers of c, with c = 2u - 1
    private static Rational[] Bernstein(Rational[] power, int n)
    {
        var shifted = Zeros(n + 1);
        for (int i = n; i >= 0; i--)
        {
            for (int j = n; j >= 0; j--)
            {
                shifted[j] = (j > 0 ? 2 * shifted[j - 1] : Rational.Zero) - shifted[j];
            }

            shifted[0] += power[i];
        }

        var result = Zeros(n + 1);
        for (int j = 0; j <= n; j++)
        {
            // C(j, i) / C(n, i)
            var weight = Rational.One;
            for (int i = 0; i <= j; i++)
            {
                result[j] += weight * shifted[i];
                weight *= new Rational(j - i, Math.Max(n - i, 1));
            }
        }

        return result;
    }

    private static (Rational[] Left, Rational[] Right) Halve(Rational[] coefficients)
    {
        int n = coefficients.Length - 1;
        var work = (Rational[])coefficients.Clone();
        var left = new Rational[n + 1];
        var right = new Rational[n + 1];
        for (int k = 0; k <= n; k++)
        {
            left[k] = work[0];
            right[n - k] = work[n - k];
            for (int i = 0; i < n - k; i++)
            {
                work[i] = (work[i] + work[i + 1]) / 2;
            }
        }

        return (left, right);
    }

    private static Rational[] Zeros(int count)
    {
        var zeros = new Rational[count];
        Array.Fill(zeros, Rational.Zero);
        return zeros;
    }
}
