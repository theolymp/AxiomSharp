using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class ZeroOrderHoldDigitsTests
{
    private static Matrix M(string s) => Matrix.Parse(s);

    private static Rational R(Matrix m, int i, int j) => m[i, j].Evaluate(new Dictionary<string, Rational>());

    private static void Close(Rational expected, Matrix m, int i, int j, int digits)
        => Assert.True(Rational.Abs(expected - R(m, i, j)) < Rational.Pow(new Rational(1, 10), digits), $"entry ({i}, {j})");

    [Theory]
    [InlineData(-1)]
    [InlineData(-30)]
    public void ScalarLagToFortyDigits(int a)
    {
        // x' = a x + u, T = 1: Ad = e^a, Bd = (e^a - 1)/a
        var d = new StateSpace(M($"[[{a}]]"), M("[[1]]"), M("[[1]]")).ZeroOrderHold(1, 40);
        var e = RationalMath.Exp(a, 70);
        Close(e, d.A, 0, 0, 40);
        Close((e - 1) / a, d.B, 0, 0, 40);
        Assert.False(d.IsExact);
    }

    [Fact]
    public void SingularMatrixNeedsNoInverse()
    {
        // A = [[0,1],[0,-1]], B = e2: Ad = [[1, 1 - e^-T], [0, e^-T]], Bd = [T - 1 + e^-T, 1 - e^-T]
        var t = new Rational(1, 3);
        var d = new StateSpace(M("[[0,1],[0,-1]]"), M("[[0],[1]]"), M("[[1,0]]")).ZeroOrderHold(t, 30);
        var e = RationalMath.Exp(-t, 60);
        Close(1, d.A, 0, 0, 30);
        Close(1 - e, d.A, 0, 1, 30);
        Close(0, d.A, 1, 0, 30);
        Close(e, d.A, 1, 1, 30);
        Close(t - 1 + e, d.B, 0, 0, 30);
        Close(1 - e, d.B, 1, 0, 30);
    }

    [Fact]
    public void NilpotentStaysExactAndDigitsMustBePositive()
    {
        // double integrator, T = 1/3: Bd = [T^2/2, T]
        var model = new StateSpace(M("[[0,1],[0,0]]"), M("[[0],[1]]"), M("[[1,0]]"));
        var d = model.ZeroOrderHold(new Rational(1, 3), 5);
        Assert.True(d.IsExact);
        Assert.Equal(new Rational(1, 18), R(d.B, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.ZeroOrderHold(1, 0));
    }
}

public class TransferZeroOrderHoldDigitsTests
{
    private static void Close(Rational expected, Rational actual, int digits)
        => Assert.True(Rational.Abs(expected - actual) < Rational.Pow(new Rational(1, 10), digits), $"{actual.ToDouble()} != {expected.ToDouble()}");

    [Theory]
    [InlineData(1)]
    [InlineData(1_000_000)]
    public void LagToDigitsAlsoWithALargeGain(int gain)
    {
        // k/(s+1) sampled with T = 1: H = k(1 - e^-1)/(z - e^-1); the large gain must not eat decimal places
        var h = TransferFunction.Of([gain], [1, 1]).ZeroOrderHold(1, 30);
        var e = RationalMath.Exp(-1, 70);
        Close(gain * (1 - e), h.Numerator[0], 30);
        Close(-e, h.Denominator[0], 30);
        Assert.Equal(1, h.Denominator[1]);
        Assert.Equal(new Rational(1), h.SampleTime);
    }

    [Fact]
    public void IntegratorWithLagKeepsThePoleAtOne()
    {
        // 1/(s(s+1)), e = e^-T: H = ((T - 1 + e) z + (1 - e - T e)) / ((z - 1)(z - e)) by partial fractions of G(s)/s
        var t = new Rational(1, 3);
        var h = TransferFunction.Of([1], [1, 1, 0]).ZeroOrderHold(t, 25);
        var e = RationalMath.Exp(-t, 60);
        Close(t - 1 + e, h.Numerator[1], 25);
        Close(1 - e - t * e, h.Numerator[0], 25);
        Close(e, h.Denominator[0], 25);
        Close(-1 - e, h.Denominator[1], 25);
        Assert.Null(h.DcGain);
    }

    [Fact]
    public void ExactForNilpotentStaticGainAndChecks()
    {
        var t = new Rational(1, 3);
        // double integrator: T^2 (z + 1) / (2 (z - 1)^2), exact
        Assert.Equal(DiscreteTransferFunction.Of([1, 1], [18, -36, 18], t), TransferFunction.Of([1], [1, 0, 0]).ZeroOrderHold(t, 5));
        Assert.Equal(DiscreteTransferFunction.Of([3], [1], t), TransferFunction.Gain(3).ZeroOrderHold(t, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferFunction.Of([1], [1, 1]).ZeroOrderHold(t, 0));
        Assert.Throws<ArgumentException>(() => TransferFunction.Of([1], [1, 1]).ZeroOrderHold(0, 5));
        Assert.Throws<ArgumentException>(() => TransferFunction.Of([1, 0, 0], [1, 1]).ZeroOrderHold(t, 5));
    }
}
