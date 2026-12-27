using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/numerical-analysis.md: complex roots with Müller's method, quasi-Monte Carlo.</summary>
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

        // other functions are evaluated in complex arithmetic: e^x = -1 has the root iπ
        var e = RootFinding.MullerComplex(Fn.Exp(x) + 1, x, new(0, 2), new(0, new Rational(5, 2)), new(0, 3));
        #endregion

        Assert.True(r.Converged);
        Assert.Equal(Rational.Zero, r.Root.Re);
        Assert.Equal(Rational.One, Rational.Abs(r.Root.Im));
        Assert.True(Rational.Abs(e.Root.Im - RationalMath.Pi(40)) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void QuasiMonteCarlo()
    {
        #region QuasiMonteCarlo
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        // ∫₀¹∫₀¹ e^(xy) dy dx: random points and randomised Halton points, both with a standard error
        var random = NumericalIntegration.MonteCarloIntegration(Fn.Exp(x * y), [x, y], [0, 0], [1, 1], samples: 2048, seed: 1);
        var halton = NumericalIntegration.QuasiMonteCarloIntegration(Fn.Exp(x * y), [x, y], [0, 0], [1, 1], points: 256);
        // same number of evaluations, halton.Error is several times smaller
        #endregion

        // term by term: ∫∫ Σ (xy)ⁿ/n! = Σ 1/(n! (n+1)²)
        Rational exact = 0, factorial = 1;
        for (int n = 0; n < 20; n++)
        {
            exact += 1 / (factorial * (n + 1) * (n + 1));
            factorial *= n + 1;
        }

        Assert.Equal(random.FunctionEvaluations, halton.FunctionEvaluations);
        Assert.True(3 * halton.Error < random.Error);
        Assert.True(Rational.Abs(halton.Value - exact) < new Rational(1, 200));
    }
}
