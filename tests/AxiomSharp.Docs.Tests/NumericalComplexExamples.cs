using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/numerical-analysis.md: complex roots with Müller's method.</summary>
public class NumericalComplexExamples
{
    [Fact]
    public void MullerComplex()
    {
        #region MullerComplex
        var x = Expression.Variable("x");
        // x² + 1 from the real start values 0, 1, 2: the parabola is x² + 1 itself, its zeros are ±i
        var r = RootFinding.MullerComplex(x * x + 1, x, 0, 1, 2);
        // r.Root = i or -i (here exact after one step), r.Converged = true
        #endregion

        Assert.True(r.Converged);
        Assert.Equal(Rational.Zero, r.Root.Re);
        Assert.Equal(Rational.One, Rational.Abs(r.Root.Im));
    }
}
