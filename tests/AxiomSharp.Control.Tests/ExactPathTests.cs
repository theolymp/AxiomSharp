using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class ExactPathTests
{
    private static Rational Q(long n, long d = 1) => new(n, d);
    private static readonly Rational Tiny = Rational.Pow(new Rational(1, 10), 25);

    // the golden ratio is the positive root of P^2 = P + 1
    private static Rational Golden => (1 + RationalMath.Sqrt(5, 40)) / 2;

    [Fact]
    public void FrequencyResponseOfAFirstOrderLagIsExact()
    {
        // 1/(1+i) = (1-i)/2 with modulus 1/sqrt 2
        var g = TransferFunction.Of([1], [1, 1]);
        var value = g.FrequencyResponseAt(Q(1));
        Assert.Equal(Q(1, 2), value.Re);
        Assert.Equal(Q(-1, 2), value.Im);
        Assert.True(Rational.Abs(g.MagnitudeAt(Q(1), 30) - 1 / RationalMath.Sqrt(2, 40)) < Tiny);
    }

    [Fact]
    public void KalmanStepsAreExact()
    {
        // predict: P = 1+1 = 2; update: K = 2/(2+1), x = 2/3 * 3 = 2, P = (1-K) 2 = 2/3
        var filter = new RationalKalmanFilter(new[,] { { Q(1) } }, new[,] { { Q(1) } }, new[,] { { Q(1) } }, new[,] { { Q(1) } }, [Q(0)], new[,] { { Q(1) } });
        filter.Predict();
        var gain = filter.Update(Q(3));
        Assert.Equal(Q(2, 3), gain[0, 0]);
        Assert.Equal(Q(2), filter.State[0]);
        Assert.Equal(Q(2, 3), filter.Covariance[0, 0]);

        // steady state: P = P - P^2/(P+1) + 1 gives the golden ratio, gain P/(P+1) = P - 1
        var (k, p) = RationalKalmanFilter.SteadyState(new[,] { { Q(1) } }, new[,] { { Q(1) } }, new[,] { { Q(1) } }, new[,] { { Q(1) } }, 30);
        Assert.True(Rational.Abs(p[0, 0] - Golden) < Tiny);
        Assert.True(Rational.Abs(k[0, 0] - (Golden - 1)) < Tiny);
    }

    [Fact]
    public void DiscreteLqrOfTheScalarIntegratorIsTheGoldenRatio()
    {
        var one = Matrix.Parse("[[1]]");
        var result = Lqr.Discrete(new StateSpace(one, one, one, Matrix.Parse("[[0]]")), one, one, 30);
        var p = result.P[0, 0].Evaluate(new Dictionary<string, Rational>());
        var k = result.K[0, 0].Evaluate(new Dictionary<string, Rational>());
        Assert.True(Rational.Abs(p - Golden) < Tiny);
        Assert.True(Rational.Abs(k - (Golden - 1)) < Tiny);
    }
}
