using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class TransferMatrixConnectionTests
{
    private static TransferFunction Tf(Rational[] n, Rational[] d) => TransferFunction.Of(n, d);

    private static readonly TransferFunction Zero = TransferFunction.Gain(0);
    private static readonly TransferFunction One = TransferFunction.Gain(1);
    private static readonly TransferFunction Lag = TransferFunction.Of([1], [1, 1]);
    private static readonly TransferFunction Integrator = TransferFunction.Of([1], [1, 0]);

    [Fact]
    public void SeriesIsTheMatrixProductAndNotCommutative()
    {
        // G = [[0,1],[1,0]] swaps the channels, H = diag(1/(s+1), 1/s). G H = [[0, 1/s],[1/(s+1), 0]], H G = [[0, 1/(s+1)],[1/s, 0]].
        var swap = TransferMatrix.Of(new[,] { { Zero, One }, { One, Zero } });
        var h = TransferMatrix.Of(new[,] { { Lag, Zero }, { Zero, Integrator } });
        Assert.Equal(TransferMatrix.Of(new[,] { { Zero, Integrator }, { Lag, Zero } }), swap * h);
        Assert.Equal(TransferMatrix.Of(new[,] { { Zero, Lag }, { Integrator, Zero } }), h * swap);
    }

    [Fact]
    public void ParallelAndGain()
    {
        var g = TransferMatrix.Of(new[,] { { Lag, Zero } });
        // 1/(s+1) + 1/(s+1) = 2/(s+1); a difference of equal blocks is zero
        Assert.Equal(TransferMatrix.Of(new[,] { { Tf([2], [1, 1]), Zero } }), g + g);
        Assert.Equal(TransferMatrix.Of(new[,] { { Zero, Zero } }), g - g);
        Assert.Equal(g + g, 2 * g);
        Assert.Equal((g + g).GetHashCode(), (g * 2).GetHashCode());
    }

    [Fact]
    public void FeedbackMatchesTheHandInversion()
    {
        // G = [[1/(s+1), 1/(s+1)],[0, 1/(s+1)]], unity feedback. I + G = [[a, b],[0, a]] with a = (s+2)/(s+1), b = 1/(s+1).
        // (I+G)^-1 = [[1/a, -b/a^2],[0, 1/a]]; times G: diagonal (1/(s+1))/a = 1/(s+2), corner b/a - b^2/a^2 ... = 1/(s+2) - 1/(s+2)^2
        // = (s+1)/(s+2)^2.
        var g = TransferMatrix.Of(new[,] { { Lag, Lag }, { Zero, Lag } });
        var t = g.Feedback();
        Assert.Equal(Tf([1], [1, 2]), t[0, 0]);
        Assert.Equal(Tf([1, 1], [1, 4, 4]), t[0, 1]);
        Assert.Equal(Zero, t[1, 0]);
        Assert.Equal(Tf([1], [1, 2]), t[1, 1]);
    }

    [Fact]
    public void PositiveFeedbackWithANonSquarePath()
    {
        // G is 1x2 = [1/s, 1/s], H is 2x1 = [1; 1]: GH = 2/s, T = (1 - 2/s)^-1 G = [1/(s-2), 1/(s-2)].
        var g = TransferMatrix.Of(new[,] { { Integrator, Integrator } });
        var h = TransferMatrix.Of(new[,] { { One }, { One } });
        var t = g.Feedback(h, positive: true);
        Assert.Equal(TransferMatrix.Of(new[,] { { Tf([1], [1, -2]), Tf([1], [1, -2]) } }), t);
    }

    [Fact]
    public void ClosedLoopAgreesWithStateFeedbackOfTheModel()
    {
        // Unity feedback u = r - y of the state-space model gives x' = (A - BC) x + B r, computed by a different algorithm.
        var a = Matrix.Parse("[[0,1],[-2,-3]]");
        var b = Matrix.Parse("[[1,0],[1,1]]");
        var c = Matrix.Parse("[[1,0],[1,2]]");
        var plant = new StateSpace(a, b, c);
        var closed = new StateSpace(a - b * c, b, c);
        Assert.Equal(closed.ToTransferMatrix(), plant.ToTransferMatrix().Feedback());
    }

    [Fact]
    public void TransmissionZerosNeedNotBeZerosOfEntries()
    {
        // G = [[1/(s+1), 2/(s+3)],[1/(s+1), 1/(s+1)]]: det = 1/(s+1)^2 - 2/((s+1)(s+3)) = (1 - s)/((s+1)^2 (s+3)), zero at s = 1,
        // although no entry vanishes there.
        var g = TransferMatrix.Of(new[,] { { Lag, Tf([2], [1, 3]) }, { Lag, Lag } });
        var zero = Assert.Single(g.TransmissionZeros);
        Assert.Equal(Rational.One, zero.Real);
        // poles: -1 (order 2: the determinant keeps (s+1)^2) and -3
        Assert.Equal([(new Rational(-3), 1), (new Rational(-1), 2)], g.Poles.Select(p => (p.Real, p.Multiplicity)).OrderBy(p => p.Real));
    }

    [Fact]
    public void RejectsWrongSizesAndIllPosedLoops()
    {
        var row = TransferMatrix.Of(new[,] { { Lag, Lag } });
        Assert.Throws<ArgumentException>(() => row * row);
        Assert.Throws<ArgumentException>(() => row + TransferMatrix.Identity(2));
        Assert.Throws<ArgumentException>(() => row.Feedback());
        Assert.Throws<ArgumentException>(() => row.Feedback(row));
        Assert.Throws<ArgumentException>(() => TransferMatrix.Of(new TransferFunction[0, 0]));
        Assert.Throws<ArgumentException>(() => TransferMatrix.Of(new TransferFunction[1, 1]));
        // G = -I with unity feedback: I + G = 0
        Assert.Throws<InvalidOperationException>(() => (-TransferMatrix.Identity(2)).Feedback());
    }

    [Fact]
    public void ScalarTransferFunctionErrorNamesTheTransferMatrix()
    {
        var plant = new StateSpace(Matrix.Parse("[[-1]]"), Matrix.Parse("[[1,1]]"), Matrix.Parse("[[1]]"));
        var error = Assert.Throws<NotSupportedException>(() => plant.ToTransferFunction());
        Assert.Contains("ToTransferMatrix", error.Message);
    }
}
