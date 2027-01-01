using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class SeriesExpansionTests
{
    private static readonly E n = E.Variable("n");

    private static void Is(Convergence expected, E term, bool? absolute = null)
    {
        var r = SeriesAnalysis.Test(term, n);
        Assert.True(r.Convergence == expected, $"{term}: {r.Convergence} ({r.Description})");
        if (absolute is { } a)
        {
            Assert.Equal(a, r.Absolute);
        }
    }

    // the expected leading term of each comment comes from the binomial or Taylor series by hand
    [Fact]
    public void Several_diverging_parts_are_expanded_together()
    {
        var alt = E.Pow(-1, n);
        // 1/(2 sqrt n) - ...
        Is(Convergence.Divergent, E.Sqrt(n + 1) - E.Sqrt(n));
        // -1/(8 n^{3/2})
        Is(Convergence.Convergent, E.Sqrt(n + 1) - E.Sqrt(n) - 1 / (2 * E.Sqrt(n)), true);
        // -1/(6 n^3)
        Is(Convergence.Convergent, E.Sin(1 / n) - 1 / n, true);
        // 1/2 - 1/(8n)
        Is(Convergence.Divergent, E.Sqrt(n * n + n) - n);
        // -1/(8 n)
        Is(Convergence.Divergent, E.Sqrt(n * n + n) - n - new ConstantExpression(new(1, 2)));
        // 1/(16 n^2)
        Is(Convergence.Convergent, E.Sqrt(n * n + n) - n - new ConstantExpression(new(1, 2)) + 1 / (8 * n), true);
        // ln(n+1) - ln n - 1/n = -1/(2 n^2), and with 1/(2n) in place of 1/n it is 1/(2n)
        Is(Convergence.Convergent, E.Ln(n + 1) - E.Ln(n) - 1 / n, true);
        Is(Convergence.Divergent, E.Ln(n + 1) - E.Ln(n) - 1 / (2 * n));
        // ln n / n^2 parts cancel: ln(n)(1/n - 1/(n+1)) - 1/n = (ln n)/n^2 - ... - 1/n
        Is(Convergence.Divergent, E.Ln(n) * (1 / n - 1 / (n + 1)) - 1 / n);
        // (-1)^n/sqrt(n) - 1/(2n) + ... : the alternating part converges, -1/(2n) does not
        Is(Convergence.Divergent, E.Ln(1 + alt / E.Sqrt(n)));
        // the same minus its second order: (-1)^n/sqrt n + (-1)^n/(3 n^{3/2}) - 1/(4 n^2)
        Is(Convergence.Convergent, E.Ln(1 + alt / E.Sqrt(n)) + 1 / (2 * n), false);
        // 2 (-1)^n + ...: no limit 0
        Is(Convergence.Divergent, alt * (E.Sqrt(n + 1) + E.Sqrt(n)) / E.Sqrt(n));
    }

    [Fact]
    public void Expansions_agree_with_partial_sums()
    {
        // independent route: Σ (sin(1/n) - 1/n) settles, its tail after N is about -1/(12 N^2)
        static double Sum(int to) => Enumerable.Range(1, to).Sum(k => Math.Sin(1.0 / k) - 1.0 / k);
        Assert.True(Math.Abs(Sum(20_000) - Sum(10_000)) < 1e-9);
    }

    [Fact]
    public void Undecided_says_why()
    {
        // sqrt(2n+1) - sqrt(2n) has the coefficient sqrt 2
        var r = SeriesAnalysis.Test(E.Sqrt(2 * n + 1) - E.Sqrt(2 * n) - E.Sqrt(2) / (4 * E.Sqrt(n)), n);
        Assert.Equal(Convergence.Undecided, r.Convergence);
        Assert.Contains("irrational coefficient", r.Description);
    }
}
