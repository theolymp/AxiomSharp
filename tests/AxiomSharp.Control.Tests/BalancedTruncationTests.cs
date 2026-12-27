using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class BalancedTruncationTests
{
    private static readonly Rational Tiny = new(1, System.Numerics.BigInteger.Pow(10, 20));

    private static StateSpace Model(string a, string b, string c) => new(Matrix.Parse(a), Matrix.Parse(b), Matrix.Parse(c));

    // two inputs and two outputs, coupled states
    private static StateSpace Coupled => Model("[[-1,1,0],[0,-2,1],[1,0,-5]]", "[[1,0],[0,1],[1,1]]", "[[1,0,1],[0,2,0]]");

    [Fact]
    public void FirstOrderModelIsBalancedByScaling()
    {
        // 2/(s+1) with b = 1, c = 2: Wc = 1/2, Wo = 2, sigma = 1; x = z/sqrt(2) gives b = c = sqrt(2) (up to the common sign)
        var result = Model("[[-1]]", "[[1]]", "[[2]]").BalancedTruncation(1);
        Assert.Equal([Rational.One], result.HankelSingularValues.AsEnumerable());
        Assert.Equal(Rational.Zero, result.ErrorBound);
        var b = Entry(result.Model.B, 0, 0);
        Assert.Equal(b, Entry(result.Model.C, 0, 0));
        Close(2, b * b);
        Close(-1, Entry(result.Model.A, 0, 0));
    }

    [Fact]
    public void DecoupledChannelsGiveATightBound()
    {
        // channels 1/(s+1), 1/(s+2) twice: sigma = cb/(2|a|) = 1/2, 1/4, 1/4; dropping the last two leaves 1/(s+2) with peak gain 1/2
        var g = Model("[[-1,0,0],[0,-2,0],[0,0,-2]]", "[[1,0,0],[0,1,0],[0,0,1]]", "[[1,0,0],[0,1,0],[0,0,1]]");
        var result = g.BalancedTruncation(1);
        Assert.Equal([new Rational(1, 2), new Rational(1, 4), new Rational(1, 4)], result.HankelSingularValues.AsEnumerable());
        Assert.Equal(1, result.Model.States);

        // the equal pair counts once: 2 * 1/4, plus the unit of rounding upwards
        Assert.True(result.ErrorBound >= new Rational(1, 2) && result.ErrorBound - new Rational(1, 2) < Tiny);
        Assert.True((g - result.Model).HInfinityNorm(12) <= result.ErrorBound);
        Assert.Throws<ArgumentException>(() => g.BalancedTruncation(2));
        Assert.Equal(3, g.BalancedTruncation(3).Model.States);
    }

    [Fact]
    public void GramiansOfTheBalancedModelAreEqualAndDiagonal()
    {
        var g = Coupled;
        var balanced = g.Balance();
        var sigma = g.HankelSingularValues(30);
        var wc = balanced.ControllabilityGramian();
        var wo = balanced.ObservabilityGramian();
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                Close(i == j ? sigma[i] : 0, Entry(wc, i, j));
                Close(i == j ? sigma[i] : 0, Entry(wo, i, j));
            }
        }

        // another state basis has the same transfer matrix
        Assert.True((g - balanced).HInfinityNorm(12) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void ErrorStaysBelowTheBound()
    {
        var g = Coupled;
        var sigma = g.HankelSingularValues(30);
        for (int order = 1; order <= 2; order++)
        {
            var result = g.BalancedTruncation(order);
            Assert.True(result.Model.IsStable);
            Assert.Equal((order, 2, 2), (result.Model.States, result.Model.Inputs, result.Model.Outputs));

            // the error is at least sigma_(r+1) and at most twice the sum of the discarded ones
            var error = (g - result.Model).HInfinityNorm(10);
            Assert.True(error <= result.ErrorBound);
            Assert.True(error >= sigma[order] - new Rational(1, 1_000_000));
        }
    }

    [Fact]
    public void UnreachableStatesAreRemoved()
    {
        // the second state gets no input: only 1/(s+1) is left, with sigma = 1/2 and a zero
        var g = Model("[[-1,0],[0,-3]]", "[[1],[0]]", "[[1,1]]");
        var result = g.BalancedTruncation(2);
        Assert.Equal([new Rational(1, 2), Rational.Zero], result.HankelSingularValues.AsEnumerable());
        Assert.Equal(1, result.Model.States);
        Assert.Equal(Rational.Zero, result.ErrorBound);
        Assert.Equal(1, g.Balance().States);
        Assert.Throws<NotSupportedException>(() => Model("[[-1]]", "[[0]]", "[[1]]").Balance());
    }

    [Fact]
    public void DiscreteTimeUsesTheDiscreteGramians()
    {
        // channels 1/(z-1/2), 1/(z-1/4): sigma = cb/(1-a^2) = 4/3, 16/15; the error 1/(z-1/4) has its peak 4/3 at z = 1
        var g = new DiscreteStateSpace(Matrix.Parse("[[1/2,0],[0,1/4]]"), Matrix.Identity(2), Matrix.Identity(2), Matrix.Zero(2, 2), new Rational(1, 10));
        var result = g.BalancedTruncation(1);
        Close(new Rational(4, 3), result.HankelSingularValues[0]);
        Close(new Rational(16, 15), result.HankelSingularValues[1]);
        Assert.Equal(new Rational(1, 10), result.Model.SampleTime);
        Assert.False(result.Model.IsExact);
        Assert.True(result.Model.IsStable);
        Close(new Rational(32, 15), result.ErrorBound);
        Assert.True((g - result.Model).HInfinityNorm(10) <= result.ErrorBound);

        var balanced = g.Balance();
        var wc = balanced.ControllabilityGramian();
        Close(new Rational(4, 3), Entry(wc, 0, 0));
        Close(0, Entry(wc, 0, 1));
        Close(Entry(wc, 1, 1), Entry(balanced.ObservabilityGramian(), 1, 1));
    }

    [Fact]
    public void UnstableModelsAndBadArgumentsAreRejected()
    {
        // the unstable mode 1 is unreachable, but the model itself is not stable
        var unstable = Model("[[-1,0],[0,1]]", "[[1],[0]]", "[[1,1]]");
        Assert.Throws<InvalidOperationException>(() => unstable.Balance());
        Assert.Throws<InvalidOperationException>(() => unstable.BalancedTruncation(1));
        var discrete = new DiscreteStateSpace(Matrix.Parse("[[2]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[0]]"), 1);
        Assert.Throws<InvalidOperationException>(() => discrete.BalancedTruncation(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Coupled.BalancedTruncation(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Coupled.Balance(0));
    }

    private static Rational Entry(Matrix m, int i, int j) => m[i, j].Evaluate(new Dictionary<string, Rational>());

    private static void Close(Rational expected, Rational actual) => Assert.True(Rational.Abs(expected - actual) < Tiny, $"{expected} != {actual.ToDouble()}");
}
