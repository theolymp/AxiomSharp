using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class NormTests
{
    private static readonly TransferFunction Lag = TransferFunction.Of([1], [1, 1]);
    private static readonly TransferFunction Oscillator = TransferFunction.Of([1], [1, 1, 1]);

    [Fact]
    public void LyapunovSolutionsSatisfyTheirEquation()
    {
        var a = Matrix.Parse("[[-1,2,0],[0,-3,1],[1,0,-4]]");
        var q = Matrix.Parse("[[2,1,0],[1,3,1],[0,1,5]]");
        var x = Lyapunov.Continuous(a, q);
        AssertZero(a * x + x * a.Transpose() + q);
        var y = Lyapunov.Discrete(a, q);
        AssertZero(a * y * a.Transpose() - y + q);

        // eigenvalues 1 and -1: sum 0 and product of 1 with itself 1
        var bad = Matrix.Parse("[[1,0],[0,-1]]");
        Assert.Throws<InvalidOperationException>(() => Lyapunov.Continuous(bad, Matrix.Identity(2)));
        Assert.Throws<InvalidOperationException>(() => Lyapunov.Discrete(bad, Matrix.Identity(2)));
        Assert.Throws<ArgumentException>(() => Lyapunov.Continuous(bad, Matrix.Parse("[[1,2],[0,1]]")));
    }

    [Fact]
    public void H2NormIsTheEnergyOfTheImpulseResponse()
    {
        // integral of e^(-2t) = 1/2; for 1/(s^2+2ds+1) the energy is 1/(4d), here d = 1/2
        Assert.Equal(new Rational(1, 2), Lag.H2NormSquared());
        Assert.Equal(new Rational(1, 2), Oscillator.H2NormSquared());
        Assert.Equal(0.70710678118654752, Lag.H2Norm(15).ToDouble(), 14);

        // discrete: h = 0, 1, 1/2, 1/4, ... has the energy 1/(1 - 1/4) = 4/3, plus D^2 = 9
        var h = new DiscreteStateSpace(Matrix.Parse("[[1/2]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[3]]"), 1);
        Assert.Equal(new Rational(31, 3), h.H2NormSquared());

        Assert.Throws<InvalidOperationException>(() => TransferFunction.Of([1], [1, 0]).H2NormSquared());
        Assert.Throws<InvalidOperationException>(() => TransferFunction.Of([1, 0], [1, 1]).H2NormSquared());
    }

    [Fact]
    public void PeakGainOfTransferMatrices()
    {
        // one entry: the same value as the transfer function on its own, 2/sqrt(3)
        var single = TransferMatrix.Of(new[,] { { Oscillator } }).PeakGain(20);
        Assert.Equal(Oscillator.PeakGain(20).Gain, single.Gain);
        Assert.Equal(Math.Sqrt(0.5), single.Frequency!.Value.ToDouble(), 9);

        // a constant orthogonal factor and a permutation do not change the gain; [G, 2G] is a row of norm sqrt(5)|G|
        var zero = TransferFunction.Of([0], [1]);
        Assert.Equal(single.Gain, TransferMatrix.Of(new[,] { { zero, Oscillator }, { Lag, zero } }).HInfinityNorm(20));
        var row = TransferMatrix.Of(new[,] { { Oscillator, 2 * Oscillator } });
        Assert.Equal(Math.Sqrt(5) * 2 / Math.Sqrt(3), row.HInfinityNorm(20).ToDouble(), 13);
        Assert.Equal(row.HInfinityNorm(20), TransferMatrix.Of(new[,] { { Oscillator }, { 2 * Oscillator } }).HInfinityNorm(20));

        // 1/(s+1) times the matrix of ones has the gain 2 at DC, s/(s+1) times it only for large frequencies
        Assert.Equal(new PeakGain(2, 0), TransferMatrix.Of(new[,] { { Lag, Lag }, { Lag, Lag } }).PeakGain(12));
        var high = TransferFunction.Of([1, 0], [1, 1]);
        Assert.Equal(new PeakGain(2, null), TransferMatrix.Of(new[,] { { high, high }, { high, high } }).PeakGain(12));
        Assert.Equal(Rational.Zero, TransferMatrix.Of(new[,] { { zero, zero } }).HInfinityNorm(5));
        Assert.Equal(new Rational(5), TransferMatrix.Of(new[,] { { TransferFunction.Of([3], [1]), TransferFunction.Of([4], [1]) } }).HInfinityNorm(5));
        Assert.Throws<InvalidOperationException>(() => TransferMatrix.Of(new[,] { { Lag, TransferFunction.Of([1], [1, 0]) } }).PeakGain(5));
    }

    [Fact]
    public void PeakGainOfACoupledModelBoundsEverySample()
    {
        var model = new StateSpace(Matrix.Parse("[[0,1,0],[-4,-1/5,1],[0,0,-3]]"), Matrix.Parse("[[0,1],[1,0],[0,2]]"), Matrix.Parse("[[1,0,1],[0,1,0]]"));
        var peak = model.PeakGain(12);
        var g = model.ToTransferMatrix();
        double largest = Enumerable.Range(1, 4000).Max(i => g.SingularValuesAt(i / 1000.0)[0]);
        Assert.InRange(peak.Gain.ToDouble(), largest - 1e-12, largest * 1.0001);
        Assert.Equal(peak.Gain.ToDouble(), g.SingularValuesAt(peak.Frequency!.Value.ToDouble())[0], 10);
        Assert.Throws<InvalidOperationException>(() => new StateSpace(Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]")).HInfinityNorm(5));
    }

    [Fact]
    public void PeakGainOfDiscreteModels()
    {
        // 1/(z - 1/2) is largest at z = 1, 1/(z + 1/2) at z = -1, which is the frequency pi/T
        var low = DiscreteTransferFunction.Of([1], [1, new Rational(-1, 2)], new Rational(1, 10));
        Assert.Equal(new PeakGain(2, 0), low.PeakGain(12));
        var nyquist = DiscreteTransferFunction.Of([1], [1, new Rational(1, 2)], new Rational(1, 10)).PeakGain(12);
        Assert.Equal(new Rational(2), nyquist.Gain);
        Assert.Equal(10 * Math.PI, nyquist.Frequency!.Value.ToDouble(), 10);

        // z^2/(z^2 + 1/4): |.| is largest where z^2 = -1, a quarter of the sampling frequency: 1/(3/4)
        var resonance = DiscreteTransferFunction.Of([1, 0, 0], [1, 0, new Rational(1, 4)], 1).PeakGain(16);
        Assert.Equal(4.0 / 3, resonance.Gain.ToDouble(), 14);
        Assert.Equal(Math.PI / 2, resonance.Frequency!.Value.ToDouble(), 7);
        var model = new DiscreteStateSpace(Matrix.Parse("[[1/2,0],[0,-1/2]]"), Matrix.Identity(2), Matrix.Identity(2), Matrix.Parse("[[0,0],[0,0]]"), 1);
        Assert.Equal(new Rational(2), model.HInfinityNorm(12));
        Assert.Throws<InvalidOperationException>(() => DiscreteTransferFunction.Of([1], [1, -1], 1).HInfinityNorm(5));
    }

    [Fact]
    public void HankelSingularValuesOfKnownSystems()
    {
        // 1/(s+1): both Gramians are 1/2
        Assert.Equal([new Rational(1, 2)], ((StateSpace)Lag).HankelSingularValues(10).AsEnumerable());

        // They do not depend on the realization, and an unreachable state adds a zero
        var model = new StateSpace(Matrix.Parse("[[-1,0],[0,-2]]"), Matrix.Parse("[[1],[0]]"), Matrix.Parse("[[1,1]]"));
        Assert.Equal([new Rational(1, 2), Rational.Zero], model.HankelSingularValues(10).AsEnumerable());

        // 1/(s^2+s+1): the trace norm bounds the DC gain: sigma1 - sigma2 = G(0)/2 for two values of opposite sign
        var s = ((StateSpace)Oscillator).HankelSingularValues(12);
        Assert.Equal(0.5, (s[0] - s[1]).ToDouble(), 11);
    }

    [Fact]
    public void PeakGainOfAnOscillator()
    {
        // damping d = 1/2: peak 1/(2d sqrt(1-d^2)) = 2/sqrt(3) at sqrt(1-2d^2) = 1/sqrt(2)
        var peak = Oscillator.PeakGain(20);
        Assert.Equal(RationalMath.Sqrt(new Rational(4, 3), 20), peak.Gain);
        Assert.Equal(RationalMath.Sqrt(new Rational(1, 2), 20), peak.Frequency);

        var far = Oscillator.HInfinityNorm(80);
        Assert.True(Rational.Abs(far * far - new Rational(4, 3)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 79)));

        Assert.Equal(new PeakGain(1, 0), Lag.PeakGain(10));                                           // largest at DC
        Assert.Equal(new PeakGain(2, null), TransferFunction.Of([2, 1], [1, 1]).PeakGain(10));        // approached at infinity
        Assert.Equal(Rational.One, TransferFunction.Of([-1, 1], [1, 1]).HInfinityNorm(10));           // all-pass
        Assert.Throws<InvalidOperationException>(() => TransferFunction.Of([1], [1, 0, 1]).PeakGain(5));
        // light damping: d = 1/1000 gives 500/sqrt(1 - 10^-6)
        Assert.Equal(500 / Math.Sqrt(1 - 1e-6), TransferFunction.Of([1], [1, new Rational(1, 500), 1]).HInfinityNorm(12).ToDouble(), 9);
    }

    [Fact]
    public void ConnectionsMatchTheTransferFunctions()
    {
        StateSpace g = TransferFunction.Of([2, 1], [1, 2]), h = Oscillator;
        TransferFunction gt = g.ToTransferFunction(), ht = Oscillator;
        Assert.Equal(gt + ht, (g + h).ToTransferFunction());
        Assert.Equal(gt - ht, (g - h).ToTransferFunction());
        Assert.Equal(gt * ht, (g * h).ToTransferFunction());
        Assert.Equal(new Rational(3) * gt, (3 * g).ToTransferFunction());
        Assert.Equal(gt.Feedback(ht), g.Feedback(h).ToTransferFunction());
        Assert.Equal(gt.Feedback(ht, positive: true), g.Feedback(h, positive: true).ToTransferFunction());
        Assert.Equal(gt.Feedback(), g.Feedback().ToTransferFunction());
        Assert.Equal(gt.Feedback(TransferFunction.Gain(5)), g.Feedback(Matrix.Parse("[[5]]")).ToTransferFunction());

        // (s-1)/(s+1) * 1/(s-1): the unstable mode cancels in the transfer function, the model keeps it
        StateSpace zero = TransferFunction.Of([1, -1], [1, 1]), pole = TransferFunction.Of([1], [1, -1]);
        var loop = (zero * pole).Feedback();
        Assert.True(loop.ToTransferFunction().IsStable);
        Assert.False(loop.IsStable);

        // the order matters and the sizes are checked
        var wide = new StateSpace(Matrix.Parse("[[-1]]"), Matrix.Parse("[[1,2]]"), Matrix.Parse("[[1]]"));
        Assert.Equal(2, (g * wide).Inputs);
        Assert.Throws<ArgumentException>(() => wide * g);
        Assert.Throws<ArgumentException>(() => wide + g);
        Assert.Throws<ArgumentException>(() => wide.Feedback());
    }

    [Fact]
    public void DiscreteConnections()
    {
        DiscreteStateSpace Model(string a, Rational time) => new(Matrix.Parse(a), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), time);
        var g = Model("[[1/2]]", 1);
        var h = Model("[[1/3]]", 1);
        Assert.Equal(g.ToTransferMatrix()[0, 0] * h.ToTransferMatrix()[0, 0], (g * h).ToTransferMatrix()[0, 0]);
        Assert.Equal(g.ToTransferMatrix()[0, 0] + h.ToTransferMatrix()[0, 0], (g + h).ToTransferMatrix()[0, 0]);
        Assert.Throws<ArgumentException>(() => g * Model("[[1/3]]", 2));
    }

    [Fact]
    public void SixteenStatesAreAccepted()
    {
        // (1/(s+1))^16: the energy of t^15 e^(-t)/15! is 30!/(15!^2 2^31)
        var chain = Enumerable.Range(0, 16).Aggregate(TransferFunction.Gain(1), (g, _) => g * Lag);
        Assert.Equal(new Rational(155117520, System.Numerics.BigInteger.Pow(2, 31)), chain.H2NormSquared());
    }

    private static void AssertZero(Matrix m)
    {
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                Assert.Equal(Rational.Zero, m[i, j].Evaluate());
            }
        }
    }
}
