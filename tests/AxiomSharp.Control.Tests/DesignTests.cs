using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class DesignTests
{
    private static StateSpace Model(string a, string b, string c, string d = "[[0]]")
        => new(Matrix.Parse(a), Matrix.Parse(b), Matrix.Parse(c), Matrix.Parse(d));

    private static double Num(Expression e) => e.ToReal().ToDouble();

    private static Rational R(Matrix m, int i, int j) => m[i, j].Evaluate(new Dictionary<string, Rational>());

    private static StateSpace DoubleIntegrator => Model("[[0,1],[0,0]]", "[[0],[1]]", "[[1,0]]");

    [Fact]
    public void AckermannDoubleIntegrator()
    {
        // phi(s) = (s+1)(s+2) = s^2 + 3s + 2; Wc = [B AB] = [[0,1],[1,0]] = Wc^-1, so the last row of Wc^-1 is (1, 0)
        // phi(A) = A^2 + 3A + 2I = [[2,3],[0,2]], and K = (1,0) phi(A) = (2,3)
        var k = DoubleIntegrator.Ackermann([-1, -2]);
        Assert.Equal(new Rational(2), R(k, 0, 0));
        Assert.Equal(new Rational(3), R(k, 0, 1));
        // A - BK = [[0,1],[-2,-3]] has characteristic polynomial s^2 + 3s + 2: poles exactly -1, -2
        var cl = DoubleIntegrator.ClosedLoop(k);
        Assert.Equal(Polynomial.Of(2, 3, 1), cl.CharacteristicPolynomial);
    }

    [Fact]
    public void AckermannComplexPair()
    {
        // poles -1 +- i: phi = s^2 + 2s + 2, K = (1,0)(A^2 + 2A + 2I) = (2, 2)
        var k = DoubleIntegrator.Ackermann([DesiredPole.Pair(-1, 1)]);
        Assert.Equal(new Rational(2), R(k, 0, 0));
        Assert.Equal(new Rational(2), R(k, 0, 1));
    }

    [Fact]
    public void AckermannRejectsUncontrollableAndWrongCount()
    {
        var m = Model("[[1,0],[0,2]]", "[[1],[0]]", "[[1,1]]");
        Assert.Throws<InvalidOperationException>(() => m.Ackermann([-1, -2]));
        Assert.Throws<ArgumentException>(() => DoubleIntegrator.Ackermann([-1]));
    }

    [Fact]
    public void ObserverByDuality()
    {
        // L = (l1, l2)^T with A - LC = [[-l1,1],[-l2,0]]: s^2 + l1 s + l2 = (s+3)(s+4) -> L = (7, 12)
        var l = DoubleIntegrator.PlaceObserver([-3, -4]);
        Assert.Equal(new Rational(7), R(l, 0, 0));
        Assert.Equal(new Rational(12), R(l, 1, 0));
        var blind = Model("[[0,1],[0,0]]", "[[0],[1]]", "[[0,0]]");
        Assert.Throws<InvalidOperationException>(() => blind.PlaceObserver([-1, -2]));
    }

    [Fact]
    public void ZeroOrderHoldOfAnIntegrator()
    {
        // x' = u: Ad = e^{0} = 1, Bd = integral_0^T 1 dtau = T
        var m = Model("[[0]]", "[[1]]", "[[1]]").ZeroOrderHold(new Rational(1, 2));
        Assert.True(m.IsExact);
        Assert.Equal(Rational.One, R(m.A, 0, 0));
        Assert.Equal(new Rational(1, 2), R(m.B, 0, 0));
        // 1/s sampled by ZOH: T/(z-1)
        var h = TransferFunction.Of([1], [1, 0]).ZeroOrderHold(new Rational(1, 2));
        Assert.Equal(new Rational(1, 2), h.Numerator[0]);
        Assert.Equal(Polynomial.Of(-1, 1), h.Denominator);
    }

    [Fact]
    public void ZeroOrderHoldOfTheDoubleIntegrator()
    {
        // A^2 = 0: Ad = I + AT = [[1,T],[0,1]], Bd = (T + ... ) = (T^2/2, T)
        var d = DoubleIntegrator.ZeroOrderHold(new Rational(2));
        Assert.True(d.IsExact);
        Assert.Equal(new Rational(2), R(d.A, 0, 1));
        Assert.Equal(new Rational(2), R(d.B, 0, 0));   // T^2/2 = 2
        Assert.Equal(new Rational(2), R(d.B, 1, 0));   // T = 2
        Assert.False(d.IsStable);                       // both eigenvalues 1: on the unit circle
    }

    [Fact]
    public void ZeroOrderHoldOfALag()
    {
        // 1/(s+1), T = 1: H(z) = (1 - e^-1)/(z - e^-1); rational approximation
        var h = TransferFunction.Of([1], [1, 1]).ZeroOrderHold(1);
        double a = Math.Exp(-1);
        Assert.InRange(-h.Denominator[0].ToDouble() - a, -1e-12, 1e-12);
        Assert.InRange(h.Numerator[0].ToDouble() - (1 - a), -1e-12, 1e-12);
        Assert.True(h.IsStable);
        Assert.InRange(h.DcGain!.Value.ToDouble() - 1, -1e-9, 1e-9);   // H(1) = 1 = G(0)
    }

    [Fact]
    public void TustinOfALag()
    {
        // s = (2/Ts)(z-1)/(z+1) with Ts = 2: 1/(s+1) = (z+1)/((z-1) + (z+1)) = (z+1)/(2z)
        var h = TransferFunction.Of([1], [1, 1]).Tustin(2);
        Assert.Equal(DiscreteTransferFunction.Of([1, 1], [2, 0], 2), h);
        Assert.Equal(Rational.One, h.DcGain);
        Assert.True(h.IsStable);
    }

    [Fact]
    public void TustinOfStateSpaceMatchesTheTransferFunctionRoute()
    {
        var g = TransferFunction.Of([1], [1, 3, 2]);
        var viaTf = g.Tustin(new Rational(1, 2));
        var viaSs = ((StateSpace)g).Tustin(new Rational(1, 2)).ToTransferFunction();
        Assert.Equal(viaTf, viaSs);
        Assert.True(viaSs.IsStable);
    }

    [Fact]
    public void DiscreteStepByRecursionAndJury()
    {
        // T/(z-1) with T = 1/2: y_k = y_{k-1} + T u_{k-1}: 0, 1/2, 1, 3/2
        var h = DiscreteTransferFunction.Of([1], [2, -2], new Rational(1, 2));
        Assert.Equal([0, new Rational(1, 2), 1, new Rational(3, 2)], h.StepResponse(4));
        Assert.False(h.IsStable);
        Assert.Null(h.DcGain);
        // 1/(z - 1/2): y_k = y_{k-1}/2 + u_{k-1}: 0, 1, 3/2, 7/4; DC gain 2
        var s = DiscreteTransferFunction.Of([1], [1, new Rational(-1, 2)], 1);
        Assert.Equal([0, 1, new Rational(3, 2), new Rational(7, 4)], s.StepResponse(4));
        Assert.Equal(new Rational(2), s.DcGain);
        Assert.True(s.IsStable);
        Assert.False(DiscreteTransferFunction.Of([1], [1, -2], 1).IsStable);
        Assert.Throws<ArgumentOutOfRangeException>(() => s.StepResponse(-1));
    }

    [Fact]
    public void DiscreteStateSpaceSimulationMatchesTheTransferFunction()
    {
        var d = DoubleIntegrator.ZeroOrderHold(1);
        // x1+ = x1 + x2 + u/2, x2+ = x2 + u, y = x1: step: x = (0,0) -> (1/2,1) -> (2,2): y = 0, 1/2, 2
        Assert.Equal([0, new Rational(1, 2), 2], d.StepResponse(3));
        Assert.Equal(d.ToTransferFunction().StepResponse(3), d.StepResponse(3));
    }

    [Fact]
    public void LqrScalarClosedForms()
    {
        // a=0,b=q=r=1: p = (0 + sqrt(1))/1 = 1, K = 1, pole -1
        var r0 = Lqr.Scalar(0, 1, 1, 1);
        Assert.Equal(1, Num(r0.P!), 12);
        Assert.Equal(1, Num(r0.K[0]), 12);
        Assert.Equal(1, Num(r0.ClosedLoopPolynomial[1]), 12);   // s + 1
        // a=b=q=r=1: p = 1 + sqrt2, K = 1 + sqrt2, pole 1 - (1 + sqrt2) = -sqrt2 (polynomial s + sqrt2)
        var r1 = Lqr.Scalar(1, 1, 1, 1);
        Assert.Equal(1 + Math.Sqrt(2), Num(r1.P!), 12);
        Assert.Equal(1 + Math.Sqrt(2), Num(r1.K[0]), 12);
        Assert.Equal(Math.Sqrt(2), Num(r1.ClosedLoopPolynomial[1]), 12);
    }

    [Fact]
    public void LqrTwoByTwoClosedForm()
    {
        // double integrator, Q = I, R = 1: Hamiltonian polynomial s^4 - s^2 + 1 = phi(s)phi(-s), phi = s^2 + sqrt3 s + 1, K = (1, sqrt3)
        var q = Matrix.Parse("[[1,0],[0,1]]");
        var e = Lqr.TwoByTwo(DoubleIntegrator, q, 1);
        Assert.Equal(1, Num(e.K[0]), 12);
        Assert.Equal(Math.Sqrt(3), Num(e.K[1]), 12);
        Assert.Equal(Math.Sqrt(3), Num(e.ClosedLoopPolynomial[1]), 12);
        Assert.Equal(1, Num(e.ClosedLoopPolynomial[2]), 12);
        // Riccati by hand: 1 = p12^2, p11 = p12 p22, 2 p12 + 1 = p22^2, hence P = [[sqrt3, 1], [1, sqrt3]]
        var p = e.RiccatiMatrix!;
        Assert.Equal(Math.Sqrt(3), Num(p[0, 0]), 12);
        Assert.Equal(1, Num(p[0, 1]), 12);
        Assert.Equal(1, Num(p[1, 0]), 12);
        Assert.Equal(Math.Sqrt(3), Num(p[1, 1]), 12);
    }

    [Theory]
    [InlineData("[[0,1],[-2,-3]]", "[[0],[1]]", "[[2,0],[0,1]]", 1)]
    [InlineData("[[1,2],[0,-1]]", "[[1],[1]]", "[[1,0],[0,1]]", 2)]
    [InlineData("[[2,0],[0,3]]", "[[1],[1]]", "[[1,1],[1,2]]", 3)]
    public void LqrTwoByTwoRiccatiMatrixSolvesTheEquation(string a, string b, string q, int r)
    {
        // independent check: the residual A^T P + P A - P B B^T P / r + Q vanishes, P is positive definite, and the numeric solver agrees
        var system = new StateSpace(Matrix.Parse(a), Matrix.Parse(b), Matrix.Parse("[[1,0]]"));
        var qm = Matrix.Parse(q);
        var p = Lqr.TwoByTwo(system, qm, r).RiccatiMatrix!;
        var numeric = Lqr.Continuous(system, qm, Matrix.Parse($"[[{r}]]"));
        double[,] am = new double[2, 2], pm = new double[2, 2];
        var bv = new double[2];
        for (int i = 0; i < 2; i++)
        {
            bv[i] = Num(system.B[i, 0]);
            for (int j = 0; j < 2; j++) { am[i, j] = Num(system.A[i, j]); pm[i, j] = Num(p[i, j]); }
        }
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                double pbi = pm[i, 0] * bv[0] + pm[i, 1] * bv[1], pbj = pm[j, 0] * bv[0] + pm[j, 1] * bv[1];
                double residual = am[0, i] * pm[0, j] + am[1, i] * pm[1, j] + pm[i, 0] * am[0, j] + pm[i, 1] * am[1, j] - pbi * pbj / r + Num(qm[i, j]);
                Assert.Equal(0, residual, 9);
                Assert.Equal(numeric.P[i, j], pm[i, j], 7);
            }
        }

        Assert.True(pm[0, 0] > 0 && pm[0, 0] * pm[1, 1] > pm[0, 1] * pm[1, 0]);
    }

    [Fact]
    public void LqrContinuousNumericMatchesTheClosedForms()
    {
        var q = Matrix.Parse("[[1,0],[0,1]]");
        var res = Lqr.Continuous(DoubleIntegrator, q, Matrix.Parse("[[1]]"));
        // P = [[sqrt3, 1],[1, sqrt3]], K = B^T P = (1, sqrt3)
        Assert.Equal(Math.Sqrt(3), res.P[0, 0], 9);
        Assert.Equal(1, res.P[0, 1], 9);
        Assert.Equal(Math.Sqrt(3), res.P[1, 1], 9);
        Assert.Equal(1, res.K[0, 0], 9);
        Assert.Equal(Math.Sqrt(3), res.K[0, 1], 9);
        Assert.True(res.IsStable);
        var scalar = Lqr.Continuous(Model("[[1]]", "[[1]]", "[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"));
        Assert.Equal(1 + Math.Sqrt(2), scalar.P[0, 0], 9);
        Assert.Equal(-Math.Sqrt(2), scalar.ClosedLoopPoles[0].Real, 9);
    }

    [Fact]
    public void LqrDiscreteScalar()
    {
        // p = p/(1+p) + 1 -> p^2 - p - 1 = 0, p = (1 + sqrt5)/2; K = p/(1+p) = 1/p; closed-loop pole 1 - K = (3 - sqrt5)/2
        var res = Lqr.Discrete(Model("[[1]]", "[[1]]", "[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"));
        double phi = (1 + Math.Sqrt(5)) / 2;
        Assert.Equal(phi, res.P[0, 0], 10);
        Assert.Equal(1 / phi, res.K[0, 0], 10);
        Assert.Equal((3 - Math.Sqrt(5)) / 2, res.ClosedLoopPoles[0].Real, 8);
        Assert.True(res.IsStable);
    }

    [Fact]
    public void LqrDiscreteScalarExact()
    {
        // a = 2, b = q = r = 1: p^2 - 4p - 1 = 0, so p = 2 + sqrt5 (check: p = 4p + 1 - 4p^2/(1+p) holds). K = 2p/(1+p), pole 2/(1+p) = (3 - sqrt5)/2
        var exact = Lqr.DiscreteScalar(2, 1, 1, 1);
        double p = 2 + Math.Sqrt(5);
        Assert.Equal(p, Num(exact.P!), 12);
        Assert.Equal(2 * p / (1 + p), Num(exact.K[0]), 12);
        Assert.Equal((3 - Math.Sqrt(5)) / 2, -Num(exact.ClosedLoopPolynomial[1]), 12);
        // the doubling algorithm on the same model gives the same numbers
        var numeric = Lqr.Discrete(Model("[[2]]", "[[1]]", "[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"));
        Assert.Equal(p, numeric.P[0, 0], 9);
        Assert.Equal(2 * p / (1 + p), numeric.K[0, 0], 9);
    }

    [Fact]
    public void DiscreteDelayShiftsTheResponse()
    {
        // H = 1/(z - 1/2): y[k] = u[k-1] + y[k-1]/2, step 0, 1, 3/2, 7/4. Two more samples of delay: z^-2 H = 1/(z^3 - z^2/2)
        var h = DiscreteTransferFunction.Of([1], [1, new Rational(-1, 2)], Rational.One);
        var delayed = h.Delay(2);
        Assert.Equal(DiscreteTransferFunction.Of([1], [1, new Rational(-1, 2), 0, 0], Rational.One), delayed);
        Assert.Equal(new Rational[] { 0, 0, 0, 1, new Rational(3, 2), new Rational(7, 4) }, delayed.StepResponse(6));
        Assert.Equal(h, h.Delay(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Delay(-1));
    }

    [Fact]
    public void LqrDiscreteReportsNonConvergence()
    {
        // x+ = 2x + 0 u: the unstable mode cannot be stabilised
        var m = Model("[[2]]", "[[0]]", "[[1]]");
        Assert.Throws<InvalidOperationException>(() => Lqr.Discrete(m, Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]")));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lqr.Discrete(m, Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), 1e-12, 0));
    }

    [Fact]
    public void KalmanScalarSteadyState()
    {
        // x' = x, y = x, Q = R = 1: prior variance p = p/(p+1) + 1 -> p^2 - p - 1 = 0, p = (1+sqrt5)/2; gain K = p/(p+1) = (sqrt5-1)/2
        double[,] one = { { 1 } };
        var (gain, prior) = KalmanFilter.SteadyState(one, one, one, one);
        double phi = (1 + Math.Sqrt(5)) / 2;
        Assert.Equal(phi, prior[0, 0], 10);
        Assert.Equal((Math.Sqrt(5) - 1) / 2, gain[0, 0], 10);
        var (p, k) = KalmanFilter.ScalarSteadyState(1, 1, 1, 1);
        Assert.Equal(phi, Num(p), 12);
        Assert.Equal((Math.Sqrt(5) - 1) / 2, Num(k), 12);
    }

    [Fact]
    public void KalmanStepsConvergeToTheSteadyGain()
    {
        double[,] one = { { 1 } };
        var f = new KalmanFilter(one, one, one, one, [0], one);
        f.Predict();                                  // P = 1 + 1 = 2
        var g = f.Update([1]);                        // K = 2/(2+1) = 2/3, x = 2/3, P = (1 - 2/3) 2 = 2/3
        Assert.Equal(2.0 / 3, g[0, 0], 12);
        Assert.Equal(2.0 / 3, f.State[0], 12);
        Assert.Equal(2.0 / 3, f.Covariance[0, 0], 12);
        for (int i = 0; i < 40; i++) { f.Predict(); g = f.Update([1]); }
        Assert.Equal((Math.Sqrt(5) - 1) / 2, g[0, 0], 10);
        Assert.Equal(1, f.State[0], 8);
    }

    [Fact]
    public void TransferMatrixOfADiagonalModel()
    {
        var m = new StateSpace(Matrix.Parse("[[-1,0],[0,-2]]"), Matrix.Parse("[[1,0],[0,1]]"), Matrix.Parse("[[1,0],[0,1]]"), Matrix.Parse("[[0,0],[0,0]]"));
        var g = m.ToTransferMatrix();
        Assert.Equal((2, 2), (g.Rows, g.Columns));
        Assert.Equal(TransferFunction.Of([1], [1, 1]), g[0, 0]);
        Assert.Equal(TransferFunction.Of([1], [1, 2]), g[1, 1]);
        Assert.True(g[0, 1].Numerator.IsZero);
        Assert.Equal(2, m.ControllabilityRank);
    }
}
