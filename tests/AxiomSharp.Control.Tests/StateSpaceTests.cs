using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class StateSpaceTests
{
    private static readonly VariableExpression S = Expression.Variable("s");

    private static StateSpace Model(string a, string b, string c, string d = "[[0]]")
        => new(Matrix.Parse(a), Matrix.Parse(b), Matrix.Parse(c), Matrix.Parse(d));

    [Fact]
    public void ControllableAndObservableStandardExample()
    {
        // A = [[0,1],[-2,-3]], B = (0,1)^T, C = (1,0): [B AB] = [[0,1],[1,-3]] has determinant -1, [C; CA] = [[1,0],[0,1]]
        var m = Model("[[0,1],[-2,-3]]", "[[0],[1]]", "[[1,0]]");
        Assert.Equal(2, m.ControllabilityRank);
        Assert.Equal(2, m.ObservabilityRank);
        Assert.True(m.IsControllable);
        Assert.True(m.IsObservable);
        Assert.Equal(-1, m.ControllabilityMatrix.Det.Evaluate(new Dictionary<string, Rational>()));
    }

    [Fact]
    public void UncontrollableMode()
    {
        // A = diag(-1,-2), B = (1,0)^T: B and AB = (-1,0)^T are parallel, rank 1
        var m = Model("[[-1,0],[0,-2]]", "[[1],[0]]", "[[1,1]]");
        Assert.Equal(1, m.ControllabilityRank);
        Assert.False(m.IsControllable);
        Assert.True(m.IsObservable);
        // the transfer function only sees the controllable mode: 1/(s+1)
        Assert.Equal(TransferFunction.From(1 / (S + 1)), m.ToTransferFunction());
    }

    [Fact]
    public void UnobservableMode()
    {
        // A = diag(-1,-2), C = (1,0): [C; CA] = [[1,0],[-1,0]] has rank 1
        var m = Model("[[-1,0],[0,-2]]", "[[1],[1]]", "[[1,0]]");
        Assert.False(m.IsObservable);
        Assert.True(m.IsControllable);
    }

    [Fact]
    public void PolesAreTheEigenvaluesOfA()
    {
        var m = Model("[[0,1],[-2,-3]]", "[[0],[1]]", "[[1,0]]");
        Assert.Equal([new Rational(-2), new Rational(-1)], m.Poles.Select(p => p.Real).ToArray());
        Assert.True(m.IsStable);
        Assert.False(Model("[[0,1],[2,-1]]", "[[0],[1]]", "[[1,0]]").IsStable);   // eigenvalues 1 and -2
    }

    [Fact]
    public void TransferFunctionOfAStateSpaceModel()
    {
        // C (sI-A)^{-1} B with the companion matrix of s^2+3s+2 and C = (1,0) is 1/(s^2+3s+2)
        var m = Model("[[0,1],[-2,-3]]", "[[0],[1]]", "[[1,0]]");
        Assert.Equal(TransferFunction.From(1 / (S * S + 3 * S + 2)), m.ToTransferFunction());
        Assert.Equal(m.CharacteristicPolynomial, m.ToTransferFunction().Denominator);
    }

    [Fact]
    public void FeedThroughAddsAConstant()
    {
        // 1/(s+1) + 2 = (2s+3)/(s+1)
        var m = Model("[[-1]]", "[[1]]", "[[1]]", "[[2]]");
        Assert.Equal(TransferFunction.From((2 * S + 3) / (S + 1)), m.ToTransferFunction());
    }

    [Fact]
    public void ThreeStateModelAgainstHandComputation()
    {
        // A = [[1,2,0],[0,3,4],[0,0,5]] (eigenvalues 1,3,5), B = e3, C = e1: path 1->2->3 gives G = 2*4*1 / ((s-1)(s-3)(s-5)) = 8/(s^3-9s^2+23s-15)
        var m = Model("[[1,2,0],[0,3,4],[0,0,5]]", "[[0],[0],[1]]", "[[1,0,0]]");
        Assert.Equal(TransferFunction.Of([8], [1, -9, 23, -15]), m.ToTransferFunction());
    }

    [Fact]
    public void CanonicalFormRoundTrip()
    {
        foreach (var g in new[]
        {
            TransferFunction.From(1 / (S * S + 3 * S + 2)),
            TransferFunction.From((S + 3) / (S * S * S + 2 * S * S + 5 * S + 7)),
            TransferFunction.From((2 * S * S + 1) / (S * S + S + 1)),   // proper, feed-through 2
        })
        {
            var ss = StateSpace.FromTransferFunction(g);
            Assert.True(ss.IsControllable);
            Assert.Equal(g, ss.ToTransferFunction());
        }
    }

    [Fact]
    public void CanonicalFormHasTheCompanionStructure()
    {
        // s^2+3s+2 -> A = [[0,1],[-2,-3]], B = (0,1)^T, C = (b0,b1) = (1,0) for N = 1
        var ss = StateSpace.FromTransferFunction(TransferFunction.From(1 / (S * S + 3 * S + 2)));
        Assert.Equal(Matrix.Parse("[[0,1],[-2,-3]]"), ss.A);
        Assert.Equal(Matrix.Parse("[[0],[1]]"), ss.B);
        Assert.Equal(Matrix.Parse("[[1,0]]"), ss.C);
    }

    [Fact]
    public void ImproperTransferFunctionHasNoRealization()
    {
        Assert.Throws<ArgumentException>(() => StateSpace.FromTransferFunction(TransferFunction.From((S * S + 1) / (S + 1))));
        Assert.Throws<NotSupportedException>(() => StateSpace.FromTransferFunction(TransferFunction.Gain(3)));
    }

    [Fact]
    public void ShapeMismatchIsRejected()
    {
        Assert.Throws<ArgumentException>(() => Model("[[0,1],[-2,-3]]", "[[0],[1],[1]]", "[[1,0]]"));
    }

    [Fact]
    public void MimoModelsHaveNoScalarTransferFunction()
    {
        var m = Model("[[-1,0],[0,-2]]", "[[1,0],[0,1]]", "[[1,0],[0,1]]", "[[0,0],[0,0]]");
        Assert.True(m.IsControllable);
        Assert.Throws<NotSupportedException>(() => m.ToTransferFunction());
    }
}
