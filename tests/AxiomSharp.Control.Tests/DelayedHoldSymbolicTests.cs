using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class DelayedHoldSymbolicTests
{
    private static double Value(Expression e) => e.EvaluateDouble();

    // C (zI - A)^-1 B + D by Gauss elimination in double, only to compare
    private static double Response(DelayedZeroOrderHold h, double z)
    {
        int n = h.A.Rows;
        var m = new double[n, n + 1];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = (i == j ? z : 0) - Value(h.A[i, j]);
            }

            m[i, n] = Value(h.B[i, 0]);
        }

        for (int k = 0; k < n; k++)
        {
            int pivot = Enumerable.Range(k, n - k).MaxBy(i => Math.Abs(m[i, k]));
            for (int j = 0; j <= n; j++)
            {
                (m[k, j], m[pivot, j]) = (m[pivot, j], m[k, j]);
            }

            for (int i = 0; i < n; i++)
            {
                if (i != k)
                {
                    var factor = m[i, k] / m[k, k];
                    for (int j = k; j <= n; j++)
                    {
                        m[i, j] -= factor * m[k, j];
                    }
                }
            }
        }

        var sum = Value(h.D[0, 0]);
        for (int i = 0; i < n; i++)
        {
            sum += Value(h.C[0, i]) * m[i, n] / m[i, i];
        }

        return sum;
    }

    [Fact]
    public void IntegratorSplitsThePeriodByTime()
    {
        // x' = u: the old input acts for f = 1/5, the new one for Ts - f = 3/10
        var integrator = StateSpace.FromTransferFunction(TransferFunction.Of([1], [1, 0]));
        var h = integrator.ZeroOrderHoldSymbolic(new Rational(1, 2), new Rational(6, 5));
        Assert.Equal(2, h.WholePeriods);
        Assert.Equal(new Rational(1, 5), h.Fraction);
        Assert.Equal(0.3, Value(h.Gamma0[0, 0]), 12);
        Assert.Equal(0.2, Value(h.Gamma1[0, 0]), 12);
        Assert.Equal(4, h.A.Rows);
    }

    [Theory]
    [InlineData(3, 10)]    // shorter than a period
    [InlineData(13, 10)]   // longer, not a multiple
    [InlineData(2, 1)]     // a multiple
    [InlineData(0, 1)]     // none
    public void AgreesWithTheNumericHold(int numerator, int denominator)
    {
        // (s + 3)/(s + 1) has a feedthrough, which is delayed as well
        var g = TransferFunction.Of([1, 3], [1, 3, 2]) + TransferFunction.Of([1, 3], [1, 1]);
        var delayed = g.WithDelay(new Rational(numerator, denominator));
        var symbolic = delayed.ZeroOrderHoldSymbolic(1);
        var numeric = delayed.ZeroOrderHold(1, 25);
        foreach (var z in new Rational[] { 2, -3, new(7, 5) })
        {
            var expected = numeric.Numerator.Evaluate(z) / numeric.Denominator.Evaluate(z);
            Assert.Equal(expected.ToDouble(), Response(symbolic, z.ToDouble()), 10);
        }
    }

    [Fact]
    public void BadArgumentsAreRejected()
    {
        var lag = StateSpace.FromTransferFunction(TransferFunction.Of([1], [1, 1]));
        Assert.Throws<ArgumentException>(() => lag.ZeroOrderHoldSymbolic(1, -1));
        Assert.Throws<ArgumentException>(() => lag.ZeroOrderHoldSymbolic(1, 65));
        Assert.Throws<ArgumentException>(() => lag.ZeroOrderHoldSymbolic(0, 1));
    }
}
