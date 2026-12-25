using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class ExactContinuousLqrTests
{
    private static void Near(Rational expected, object actual)
    {
        var value = ((AxiomSharp.Core.Expressions.Expression)actual).Evaluate();
        Assert.True(Rational.Abs(expected - value) < Rational.Pow(new Rational(1, 10), 29), $"{value} is not {expected}");
    }

    private static StateSpace Model(string a, string b)
    {
        var am = Matrix.Parse(a);
        return new StateSpace(am, Matrix.Parse(b), Matrix.Parse(am.Rows == 1 ? "[[1]]" : "[[1, 0]]"), Matrix.Parse("[[0]]"));
    }

    [Fact]
    public void TheDoubleIntegratorHasTheClosedFormSolution()
    {
        // Q = I, r = 1: P = [[sqrt 3, 1], [1, sqrt 3]], K = [1, sqrt 3]
        var result = Lqr.Continuous(Model("[[0, 1], [0, 0]]", "[[0], [1]]"), Matrix.Parse("[[1, 0], [0, 1]]"), Matrix.Parse("[[1]]"), 30);
        var root3 = RationalMath.Sqrt(3, 40);
        Near(root3, result.P[0, 0]);
        Near(1, result.P[0, 1]);
        Near(1, result.K[0, 0]);
        Near(root3, result.K[0, 1]);
    }

    [Fact]
    public void AnUnstableScalarPlantGivesOnePlusRootTwo()
    {
        // 2p - p^2 + 1 = 0
        var result = Lqr.Continuous(Model("[[1]]", "[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), 30);
        Near(1 + RationalMath.Sqrt(2, 40), result.P[0, 0]);
    }

    [Theory]
    [InlineData("[[1]]", "[[0]]", "[[1]]")]   // an unstable mode that the input cannot reach
    [InlineData("[[0]]", "[[1]]", "[[0]]")]   // a Hamiltonian root on the imaginary axis
    public void WithoutAStabilisingSolutionItThrows(string a, string b, string q) =>
        Assert.Throws<InvalidOperationException>(() => Lqr.Continuous(Model(a, b), Matrix.Parse(q), Matrix.Parse("[[1]]"), 20));
}
