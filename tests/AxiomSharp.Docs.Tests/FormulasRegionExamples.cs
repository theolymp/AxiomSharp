using AxiomSharp.Formulas.Calculus;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/formulas.md: integrals over regions and the domain check.</summary>
public class FormulasRegionExamples
{
    [Fact]
    public void RegionIntegrals()
    {
        #region RegionIntegrals
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var integral = new SymbolicIntegral();
        // triangle 0 ≤ y ≤ x ≤ 1: ∫_0^1 ∫_0^x y dy dx = ∫_0^1 x²/2 dx = 1/6
        var triangle = integral.MultipleIntegral(y, [IntegrationBounds.Region("y", 0, x), new("x", 0, 1)]);
        // tetrahedron under z = 1 - x - y: volume 1/6
        var volume = integral.MultipleIntegral(1,
            [IntegrationBounds.Region("z", 0, 1 - x - y), IntegrationBounds.Region("y", 0, 1 - x), new("x", 0, 1)]);
        // ln x is not defined at 0: the integral over [0, 1] is improper and is rejected
        var improper = Record.Exception(() => integral.DefiniteIntegral(Expression.Function("ln", x), "x", 0, 1));
        #endregion

        Assert.Equal(new Rational(1, 6), triangle);
        Assert.Equal(new Rational(1, 6), volume);
        Assert.IsType<ArgumentException>(improper);
    }
}
