using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class RadicalLqrTests
{
    private static Matrix M(string s) => Matrix.Parse(s);

    private static StateSpace Model(string a, string b)
    {
        var am = M(a);
        var c = M("[[" + string.Join(",", Enumerable.Range(0, am.Rows).Select(i => i == 0 ? "1" : "0")) + "]]");
        var bm = M(b);
        return new StateSpace(am, bm, c, M("[[" + string.Join(",", Enumerable.Repeat("0", bm.Columns)) + "]]"));
    }

    private static void Near(Rational expected, object actual)
    {
        var value = ((Expression)actual).Evaluate(EvaluationContext.Empty.WithDigits(40));
        Assert.True(Rational.Abs(expected - value) < Rational.Pow(new Rational(1, 10), 25), $"{value} is not {expected}");
    }

    [Fact]
    public void TheTripleIntegratorIsTheButterworthDesign()
    {
        // Q = diag(1,0,0), r = 1 gives phi(s) phi(-s) = 1 - s^6: the Butterworth polynomial s^3 + 2 s^2 + 2 s + 1, so K = (1, 2, 2).
        // P = [[2,2,1],[2,3,2],[1,2,2]] solves the Riccati equation by substitution.
        var plant = Model("[[0,1,0],[0,0,1],[0,0,0]]", "[[0],[0],[1]]");
        var result = Lqr.Continuous(plant, M("[[1,0,0],[0,0,0],[0,0,0]]"), Rational.One);
        Near(1, result.K[0]);
        Near(2, result.K[1]);
        Near(2, result.K[2]);
        int[,] p = { { 2, 2, 1 }, { 2, 3, 2 }, { 1, 2, 2 } };
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                Near(p[i, j], result.RiccatiMatrix![i, j]);
            }
        }

        var rational = Lqr.ContinuousRational(plant, M("[[1,0,0],[0,0,0],[0,0,0]]"), M("[[1]]"));
        Assert.Equal(M("[[1,2,2]]").ToString(), rational!.K.ToString());
        Assert.Equal(M("[[2,2,1],[2,3,2],[1,2,2]]").ToString(), rational.P.ToString());
    }

    [Fact]
    public void WithoutAStateWeightTheUnstablePolesAreMirrored()
    {
        // A = diag(1, 2, -3), B = (1,1,1), Q = 0: the closed loop has -1, -2, -3. Comparing residues,
        // k_i = phi(a_i) / prod_{j != i} (a_i - a_j) with phi(s) = (s+1)(s+2)(s+3): 24/(-4) = -6, 60/5 = 12, 0.
        var result = Lqr.Continuous(Model("[[1,0,0],[0,2,0],[0,0,-3]]", "[[1],[1],[1]]"), Matrix.Parse("[[0,0,0],[0,0,0],[0,0,0]]"), Rational.One);
        Near(-6, result.K[0]);
        Near(12, result.K[1]);
        Near(0, result.K[2]);
    }

    [Fact]
    public void IrrationalMirroredRootsGiveRadicals()
    {
        // poles of [[0,1],[1,1]] are the roots of s^2 - s - 1; the stable set {-1.618.., -0.618..} has the polynomial s^2 + sqrt5 s + 1.
        // With B = (0,1) the closed loop is s^2 + (k2 - 1) s + (k1 - 1), so K = (2, 1 + sqrt5).
        var result = Lqr.Continuous(Model("[[0,1],[1,1]]", "[[0],[1]]"), M("[[0,0],[0,0]]"), Rational.One);
        Near(2, result.K[0]);
        Near(1 + RationalMath.Sqrt(5, 40), result.K[1]);
    }

    [Fact]
    public void TheDoubleIntegratorWithUnitWeightsHasRootThree()
    {
        // phi(s) phi(-s) = s^4 - s^2 + 1, phi = s^2 + sqrt3 s + 1
        var result = Lqr.Continuous(Model("[[0,1],[0,0]]", "[[0],[1]]"), M("[[1,0],[0,1]]"), Rational.One);
        Near(1, result.K[0]);
        Near(RationalMath.Sqrt(3, 40), result.K[1]);
    }

    [Fact]
    public void TwoInputsWithRationalSolution()
    {
        // B = I, R = I: choose P = [[2,1],[1,2]] and set Q = P^2 - A^T P - P A = [[5,2],[2,3]]; A - P is stable, so K = P.
        var result = Lqr.ContinuousRational(Model("[[0,1],[0,0]]", "[[1,0],[0,1]]"), M("[[5,2],[2,3]]"), M("[[1,0],[0,1]]"));
        Assert.Equal(M("[[2,1],[1,2]]").ToString(), result!.P.ToString());
        Assert.Equal(M("[[2,1],[1,2]]").ToString(), result.K.ToString());
    }

    [Fact]
    public void AnIrrationalSolutionHasNoRationalForm()
    {
        // two decoupled integrators with weights 2 and 1: P = diag(sqrt2, 1)
        Assert.Null(Lqr.ContinuousRational(Model("[[0,0],[0,0]]", "[[1,0],[0,1]]"), M("[[2,0],[0,1]]"), M("[[1,0],[0,1]]")));
    }

    [Fact]
    public void ExactLqrRejectsWhatItCannotSolve()
    {
        // four integrators: 1 + s^8 is irreducible over Q, beyond the radical forms
        var four = Model("[[0,1,0,0],[0,0,1,0],[0,0,0,1],[0,0,0,0]]", "[[0],[0],[0],[1]]");
        Assert.Throws<NotSupportedException>(() => Lqr.Continuous(four, M("[[1,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0]]"), Rational.One));

        var oscillator = Model("[[0,1],[-1,0]]", "[[0],[1]]");
        var zero = M("[[0,0],[0,0]]");
        Assert.Throws<InvalidOperationException>(() => Lqr.Continuous(oscillator, zero, Rational.One));
        Assert.Throws<InvalidOperationException>(() => Lqr.Continuous(Model("[[1,0],[0,2]]", "[[1],[0]]"), zero, Rational.One));
        Assert.Throws<ArgumentException>(() => Lqr.Continuous(oscillator, M("[[1,0],[0,-1]]"), Rational.One));
        Assert.Throws<ArgumentException>(() => Lqr.Continuous(oscillator, zero, Rational.Zero));
    }

    [Fact]
    public void SymbolicZeroOrderHoldTakesTenStates()
    {
        // chain of 10 integrators, T = 1: B_d entry i is 1/(10-i)! (integrating t^(9-i)/(9-i)! over [0, 1])
        int n = 10;
        string Row(int i) => "[" + string.Join(",", Enumerable.Range(0, n).Select(j => j == i + 1 ? "1" : "0")) + "]";
        var plant = Model("[" + string.Join(",", Enumerable.Range(0, n).Select(Row)) + "]",
            "[" + string.Join(",", Enumerable.Range(0, n).Select(i => i == n - 1 ? "[1]" : "[0]")) + "]");
        var zoh = plant.ZeroOrderHoldSymbolic(1);
        var factorial = Rational.One;
        for (int i = n - 1; i >= 0; i--)
        {
            factorial *= n - i;
            Near(Rational.One / factorial, zoh.Bd[i, 0]);
        }
    }
}
