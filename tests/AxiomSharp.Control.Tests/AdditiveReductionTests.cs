using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class AdditiveReductionTests
{
    private static readonly Rational[] Points = [new(2, 3), 5, new(-7, 2), 11];

    private static TransferFunction G(int[] n, int[] d) => TransferFunction.Of([.. n.Select(x => (Rational)x)], [.. d.Select(x => (Rational)x)]);

    // an integrator, an unstable pole and three stable ones, with feedthrough 1
    private static TransferFunction Mixed() => TransferFunction.Gain(1) + (G([1], [1, 0]) + G([2], [1, -1]) + G([1], [1, 1]) * G([3], [1, 2]) * G([5], [1, 3]));

    private static Rational At(TransferFunction g, Rational s) => g.Numerator.Evaluate(s) / g.Denominator.Evaluate(s);

    [Fact]
    public void ThePartsAddUpToTheModel()
    {
        var g = Mixed();
        var (stable, rest) = g.AdditiveDecomposition();
        Assert.True(stable.IsStable);
        Assert.Equal(2, rest.Order);   // s(s - 1)
        Assert.Equal(3, stable.Order);
        Assert.All(Points, s => Assert.Equal(At(g, s), At(stable, s) + At(rest, s)));
    }

    [Fact]
    public void ReductionKeepsIntegratorAndUnstablePole()
    {
        var g = Mixed();
        var (stable, rest) = g.AdditiveDecomposition();
        var r = g.ReduceOrder(4);
        Assert.Equal(4, r.Order);
        Assert.All(Points, s => Assert.Equal(At(stable.ReduceOrder(2), s) + At(rest, s), At(r, s)));

        var m = g.MatchMoments(4);
        Assert.Equal(4, m.Order);
        Assert.All(Points, s => Assert.Equal(At(stable.MatchMoments(2), s) + At(rest, s), At(m, s)));
        Assert.Throws<InvalidOperationException>(() => g.ReduceOrder(2));
    }

    [Fact]
    public void DiscreteSplit()
    {
        var h = DiscreteTransferFunction.Of([1], [1, -1], 1);
        var stable = new DiscreteTransferFunction(Polynomial.Of(Rational.One), Polynomial.Of(new Rational(-1, 8), new Rational(3, 4), 1), 1);
        var sum = new DiscreteTransferFunction(
            h.Numerator * stable.Denominator + stable.Numerator * h.Denominator, h.Denominator * stable.Denominator, 1);
        var (s, rest) = sum.AdditiveDecomposition();
        Assert.Equal(stable, s);
        Assert.Equal(h, rest);
        Assert.Equal(2, sum.ReduceOrder(2).Order);
    }

    private static TransferMatrix Plant() => TransferMatrix.Of(new[,]
    {
        { G([1], [1, 1]) * G([1], [1, 2]), G([1], [1, 0]) + G([1], [1, 3]) },
        { G([2], [1, 4, 5]), G([1], [1, 1]) * G([1], [1, 3]) },
    });

    [Fact]
    public void TransferMatrixReduction()
    {
        var g = Plant();
        var (stable, rest) = g.AdditiveDecomposition();
        Assert.All(Points, s => Assert.Equal(g.Evaluate(s), Sum(stable.Evaluate(s), rest.Evaluate(s))));

        var r = g.ReduceOrder(3);   // the integrator and a common denominator of degree 2
        var (reducedStable, kept) = r.AdditiveDecomposition();
        Assert.Equal(rest, kept);
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Assert.True(reducedStable[i, j].IsStable);
                Assert.True(reducedStable[i, j].Order <= 2);
                // two moments at 0 are kept
                Assert.Equal(stable[i, j].Moments(2).AsEnumerable(), reducedStable[i, j].Moments(2).AsEnumerable());
            }
        }
    }

    private static Rational[,] Sum(Rational[,] a, Rational[,] b) =>
        new[,] { { a[0, 0] + b[0, 0], a[0, 1] + b[0, 1] }, { a[1, 0] + b[1, 0], a[1, 1] + b[1, 1] } };

    // C (s0 I - A)^-k B for k = 1 ... count, through the transfer functions of the entries
    private static void SameMoments(StateSpace a, StateSpace b, Rational at, int count)
    {
        TransferMatrix g = a.ToTransferMatrix(), h = b.ToTransferMatrix();
        for (int i = 0; i < g.Rows; i++)
        {
            for (int j = 0; j < g.Columns; j++)
            {
                Assert.Equal(g[i, j].Moments(count, at).AsEnumerable(), h[i, j].Moments(count, at).AsEnumerable());
            }
        }
    }

    [Fact]
    public void StateSpaceDecompositionAndMomentMatching()
    {
        var full = Plant().ToStateSpace();
        var (stable, rest) = full.AdditiveDecomposition();
        Assert.Equal(1, rest!.States);
        Assert.Equal(full.ToTransferMatrix(), stable!.ToTransferMatrix() + rest.ToTransferMatrix());

        var reduced = stable.MatchMoments(4);   // 2 inputs and outputs: 2 + 2 block moments
        Assert.Equal(4, reduced.States);
        SameMoments(stable, reduced, 0, 4);
        SameMoments(stable, stable.MatchMoments(2, 1), 1, 2);

        var mimo = full.MatchMoments(5);   // the integrator is kept
        Assert.Equal(5, mimo.States);
        Assert.Equal(reduced.ToTransferMatrix() + rest.ToTransferMatrix(), mimo.ToTransferMatrix());
        Assert.Throws<InvalidOperationException>(() => full.MatchMoments(1));
    }

    [Fact]
    public void BalancedTruncationKeepsTheUnstablePart()
    {
        var g = StateSpace.FromTransferFunction(G([1], [1, 1]) + G([1], [1, 10]) * G([1], [1, 20]) + G([1], [1, -1]));
        var result = g.BalancedTruncation(2);
        Assert.Equal(2, result.Model.States);
        Assert.Contains(result.Model.ToTransferFunction().Denominator.Evaluate(1), new[] { Rational.Zero });
        Assert.Equal(3, result.HankelSingularValues.Length);
        Assert.Throws<InvalidOperationException>(() => g.BalancedTruncation(1));
    }

    [Fact]
    public void DiscreteModelsSplitAndDecompose()
    {
        var m = new DiscreteStateSpace(
            new Matrix(new Core.Expressions.Expression[,] { { 1, 0 }, { 0, 0 } }),
            new Matrix(new Core.Expressions.Expression[,] { { 1 }, { 1 } }),
            new Matrix(new Core.Expressions.Expression[,] { { 1, 1 } }),
            new Matrix(new Core.Expressions.Expression[,] { { 0 } }), 1);
        var (stable, rest) = m.AdditiveDecomposition();
        Assert.Equal(1, stable!.States);
        Assert.Equal(1, rest!.States);
        var k = m.KalmanDecomposition();
        Assert.Equal(2, k.ControllableObservable);
        Assert.Equal(m.ToTransferMatrix(), k.System.ToTransferMatrix());
    }
}
