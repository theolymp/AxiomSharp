using AxiomSharp.Units.Quantities;
using AxiomSharp.Calculus;
using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/control.md.</summary>
public class ControlExamples
{
    [Fact]
    public void TransferFunctionBasics()
    {
        #region TransferFunction
        var s = Expression.Variable("s");
        // the common factor (s + 1) cancels exactly
        var g = TransferFunction.From((s + 1) / (s * s + 3 * s + 2));   // 1 / (s + 2)
        var poles = g.Poles;          // -2
        var dc = g.DcGain;            // 1/2

        var h = TransferFunction.From(1 / (s + 1));
        var series = g * h;           // 1 / (s^2 + 3s + 2)
        var parallel = g + h;         // (2s + 3) / (s^2 + 3s + 2)
        #endregion

        Assert.Equal(TransferFunction.Of([1], [1, 2]), g);
        Assert.Equal(new Rational(-2), Assert.Single(poles).Real);
        Assert.Equal(new Rational(1, 2), dc);
        Assert.Equal(TransferFunction.Of([1], [1, 3, 2]), series);
        Assert.Equal(TransferFunction.Of([2, 3], [1, 3, 2]), parallel);
    }

    [Fact]
    public void FeedbackLoop()
    {
        #region Feedback
        var s = Expression.Variable("s");
        var plant = TransferFunction.From(1 / (s * (s + 1)));
        var closed = plant.Feedback();   // G / (1 + G) = 1 / (s^2 + s + 1)
        var latex = closed.ToLatex();    // \frac{1}{s^{2} + s + 1}
        #endregion

        Assert.Equal(TransferFunction.Of([1], [1, 1, 1]), closed);
        Assert.Contains("\\frac", latex);
    }

    [Fact]
    public void RouthArrayOfAQuartic()
    {
        #region Routh
        // s^4 + 2 s^3 + 3 s^2 + 4 s + 5: first column 1, 2, 1, -6, 5
        var result = Routh.Analyze(Polynomial.Of(5, 4, 3, 2, 1));
        int rightHalfPlane = result.RightHalfPlaneRoots;   // 2
        bool stable = result.IsStable;                     // false
        #endregion

        Assert.Equal(2, rightHalfPlane);
        Assert.False(stable);
    }

    [Fact]
    public void GainRange()
    {
        #region GainRange
        var s = Expression.Variable("s");
        var k = Expression.Variable("K");
        // s^3 + 3 s^2 + 2 s + K is stable exactly for 0 < K < 6
        var range = Routh.StabilityRange(s * s * s + 3 * s * s + 2 * s + k, s, k);

        // the same question for a plant in a unity feedback loop with gain K
        var plant = TransferFunction.From(1 / (s * (s + 1) * (s + 2)));
        var sameRange = plant.StableGainRange();
        #endregion

        Assert.Equal(IntervalSet.Of(RealInterval.Open(0, 6)), range);
        Assert.Equal(range, sameRange);
    }

    [Fact]
    public void StateSpaceModel()
    {
        #region StateSpace
        // x' = [[0, 1], [-2, -3]] x + (0, 1)^T u,  y = (1, 0) x
        var model = new StateSpace(Matrix.Parse("[[0, 1], [-2, -3]]"), Matrix.Parse("[[0], [1]]"), Matrix.Parse("[[1, 0]]"));
        bool controllable = model.IsControllable;                  // rank [B AB] = 2
        bool observable = model.IsObservable;                      // rank [C; CA] = 2
        var transfer = model.ToTransferFunction();                 // 1 / (s^2 + 3s + 2)
        var canonical = StateSpace.FromTransferFunction(transfer); // back to the companion form
        #endregion

        Assert.True(controllable);
        Assert.True(observable);
        Assert.Equal(TransferFunction.Of([1], [1, 3, 2]), transfer);
        Assert.Equal(model.A, canonical.A);
    }

    [Fact]
    public void StepResponse()
    {
        #region StepResponse
        var s = Expression.Variable("s");
        var t = Expression.Variable("t");
        var g = TransferFunction.From(1 / (s + 1));
        var y = g.StepResponse(t);        // 1 - e^(-t)
        var impulse = g.ImpulseResponse(t); // e^(-t)
        #endregion

        double at1 = y.Evaluate(t.Is(1)).ToDouble();
        Assert.InRange(at1 - (1 - Math.Exp(-1)), -1e-12, 1e-12);
        Assert.InRange(impulse.Evaluate(t.Is(1)).ToDouble() - Math.Exp(-1), -1e-12, 1e-12);
    }

    [Fact]
    public void FrequencyResponseExample()
    {
        #region Frequency
        var s = Expression.Variable("s");
        var w = Expression.Variable("omega");
        var g = TransferFunction.From(1 / (s + 1));
        var magnitude = g.Magnitude(w);              // 1 / sqrt(1 + omega^2)
        var phase = g.PhaseRadians(w);               // -atan(omega)
        var db = g.MagnitudeDbAt(1);                 // -3.01 dB at the corner frequency
        var corner = g.CornerFrequencies()[0].Value; // 1 rad/s
        var bode = g.Bode(0.01, 100, 5);             // omega = 0.01, 0.1, 1, 10, 100
        #endregion

        Assert.Equal(1.0, corner);
        Assert.InRange(db, -3.0104, -3.0102);
        Assert.InRange(bode.PhaseDegrees[2], -45.000001, -44.999999);
        Assert.InRange(magnitude.Evaluate(w.Is(Rational.One)).ToDouble(), 0.70710, 0.70711);
        Assert.InRange(phase.Evaluate(w.Is(Rational.One)).ToDouble(), -0.78540, -0.78539);
    }

    [Fact]
    public void MarginsExample()
    {
        #region Margins
        var s = Expression.Variable("s");
        var loop = TransferFunction.From(1 / (s * (s + 1) * (s + 2)));
        var gainMargin = loop.GainMargin()!;          // 6 at omega = sqrt 2
        var phaseCrossover = loop.PhaseCrossovers()[0].Value;

        var tenth = TransferFunction.From(10 / (s * (s + 1)));
        double? pm = tenth.PhaseMarginDegrees();      // about 18 degrees at omega = 3.08

        int unstablePoles = (7 * loop).ClosedLoopRhpPoles();   // K = 7 > 6: two poles in the right half plane
        int encirclements = (7 * loop).NyquistEncirclements(); // N = Z - P = 2
        #endregion

        Assert.Equal(new Rational(6), gainMargin.Exact.Evaluate());
        Assert.InRange(phaseCrossover, 1.41421, 1.41422);
        Assert.InRange(pm!.Value, 17.9, 18.1);
        Assert.Equal(2, unstablePoles);
        Assert.Equal(2, encirclements);
    }

    [Fact]
    public void RootLocusExample()
    {
        #region RootLocus
        var s = Expression.Variable("s");
        var info = TransferFunction.From(1 / (s * (s + 1) * (s + 2))).RootLocus();
        var centroid = info.Centroid;                  // -1
        var angles = info.AsymptoteAnglesDegrees;      // -60, 60, 180
        var breakaway = info.Breakaways[0].Value;      // -1 + 1/sqrt 3 = -0.4226
        var gain = info.CriticalGainValue;             // 6, crossing at s = +-j sqrt 2
        #endregion

        Assert.Equal(new Rational(-1), centroid);
        Assert.Equal(3, angles.Length);
        Assert.InRange(breakaway, -0.42265, -0.42264);
        Assert.Equal(6.0, gain!.Value, 9);
    }

    [Fact]
    public void PolePlacementExample()
    {
        #region PolePlacement
        var plant = new StateSpace(Matrix.Parse("[[0,1],[0,0]]"), Matrix.Parse("[[0],[1]]"), Matrix.Parse("[[1,0]]"));
        var k = plant.Ackermann([-1, -2]);                        // K = [2, 3]
        var closed = plant.ClosedLoop(k);                         // characteristic polynomial s^2 + 3s + 2
        var pair = plant.Ackermann([DesiredPole.Pair(-1, 1)]);    // poles -1 +- i: K = [2, 2]
        var l = plant.PlaceObserver([-3, -4]);                    // observer gain L = [7, 12]^T
        #endregion

        var none = new Dictionary<string, Rational>();
        Assert.Equal(new Rational(3), k[0, 1].Evaluate(none));
        Assert.Equal(Polynomial.Of(2, 3, 1), closed.CharacteristicPolynomial);
        Assert.Equal(new Rational(2), pair[0, 1].Evaluate(none));
        Assert.Equal(new Rational(12), l[1, 0].Evaluate(none));
    }

    [Fact]
    public void DiscreteTimeExample()
    {
        #region DiscreteTime
        var g = TransferFunction.Of([1], [1, 1]);                 // 1/(s+1)
        var tustin = g.Tustin(2);                                 // (z + 1) / (2z)
        var stable = tustin.IsStable;                             // Jury: pole 0 is inside the unit circle
        var integrator = TransferFunction.Of([1], [1, 0]).ZeroOrderHold(new Rational(1, 2));   // (1/2) / (z - 1)
        var step = integrator.StepResponse(4);                    // 0, 1/2, 1, 3/2 by recursion
        var late = integrator.Delay(2);                           // two samples of delay: 0, 0, 0, 1/2, ...
        #endregion

        Assert.Equal(DiscreteTransferFunction.Of([1, 1], [2, 0], 2), tustin);
        Assert.True(stable);
        Assert.Equal(new Rational(1, 2), integrator.Numerator[0]);
        Assert.Equal(new Rational(3, 2), step[3]);
        Assert.Equal(new Rational(1, 2), late.StepResponse(4)[3]);
    }

    [Fact]
    public void LqrAndKalmanExample()
    {
        #region Lqr
        var exact = Lqr.Scalar(1, 1, 1, 1);                       // p = 1 + sqrt 2, K = 1 + sqrt 2, pole -sqrt 2
        var plant = new StateSpace(Matrix.Parse("[[0,1],[0,0]]"), Matrix.Parse("[[0],[1]]"), Matrix.Parse("[[1,0]]"));
        var q = Matrix.Parse("[[1,0],[0,1]]");
        var numeric = Lqr.Continuous(plant, q, Matrix.Parse("[[1]]"));   // K = [1, sqrt 3]
        var closedForm = Lqr.TwoByTwo(plant, q, 1);               // the same K, exactly: [1, sqrt 3]
        var discrete = Lqr.Discrete(new StateSpace(Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]")),
            Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"));            // p = (1 + sqrt 5) / 2
        var discreteExact = Lqr.DiscreteScalar(2, 1, 1, 1);       // p = 2 + sqrt 5 from p^2 - 4p - 1 = 0
        #endregion

        Assert.Equal(1 + Math.Sqrt(2), exact.P!.ToReal().ToDouble(), 10);
        Assert.Equal(Math.Sqrt(3), numeric.K[0, 1], 9);
        Assert.Equal(Math.Sqrt(3), closedForm.K[1].ToReal().ToDouble(), 10);
        Assert.Equal((1 + Math.Sqrt(5)) / 2, discrete.P[0, 0], 10);
        Assert.Equal(2 + Math.Sqrt(5), discreteExact.P!.ToReal().ToDouble(), 10);

        #region ExactLqr
        var chain = new StateSpace(Matrix.Parse("[[0,1,0],[0,0,1],[0,0,0]]"), Matrix.Parse("[[0],[0],[1]]"), Matrix.Parse("[[1,0,0]]"));
        var cubic = Lqr.Continuous(chain, Matrix.Parse("[[1,0,0],[0,0,0],[0,0,0]]"), 1);   // K = [1, 2, 2] with the exact P
        var two = new StateSpace(Matrix.Parse("[[0,1],[0,0]]"), Matrix.Parse("[[1,0],[0,1]]"), Matrix.Parse("[[1,0]]"), Matrix.Parse("[[0,0]]"));
        var mimo = Lqr.ContinuousRational(two, Matrix.Parse("[[5,2],[2,3]]"), Matrix.Parse("[[1,0],[0,1]]"));   // P = K = [[2,1],[1,2]]
        #endregion

        Assert.Equal(2, cubic.K[2].ToReal().ToDouble(), 10);
        Assert.Equal(Matrix.Parse("[[2,1],[1,2]]").ToString(), mimo!.P.ToString());

        #region SymbolicNorm
        var (k, a) = (Expression.Variable("k"), Expression.Variable("a"));
        var oscillator = new StateSpace(new Matrix(new Expression[,] { { 0, 1 }, { -k, -a } }),
            Matrix.Parse("[[0],[1]]"), Matrix.Parse("[[1,0]]"));
        var norm = oscillator.H2NormSquaredSymbolic();             // 1/(2 a k), stable for a > 0, k > 0
        #endregion

        Assert.Equal(new Rational(1, 12), norm.Value.Evaluate(("a", 2), ("k", 3)));
        Assert.True(norm.Stability.Holds(new Dictionary<string, Rational> { ["a"] = 2, ["k"] = 3 }));

        #region ParametricNorm
        var (t, z) = (Expression.Variable("s"), Expression.Variable("z"));
        var error = new ParametricTransferFunction(t + 2 * z, t * t + 2 * z * t + 1, t);   // E(s) of the unit step
        var ise = error.H2NormSquared();                           // z + 1/(4z), stable for z > 0
        var best = error.MinimizeH2Norm()!;                        // z = 1/2, ISE = 1
        #endregion

        Assert.Equal(new Rational(5, 4), ise.Value.Evaluate(("z", 1)));
        Assert.Equal(0.5, best.Parameter.ToReal().ToDouble(), 12);
        Assert.Equal(1.0, best.NormSquared.ToReal().ToDouble(), 12);

        #region StabilityRegion
        var (v, k1, k2) = (Expression.Variable("s"), Expression.Variable("k1"), Expression.Variable("k2"));
        var region = Routh.StabilityRegion(v * v * v + 2 * v * v + k1 * v + k2, v, k1, k2);
        var curve = region.ComplexRootBoundary!;                   // k1 = omega^2, k2 = 2 omega^2
        var inside = region.Contains(2, 1);                        // true
        #endregion

        Assert.True(inside);
        Assert.False(region.Contains(1, 2));
        Assert.Equal(new Rational(9), curve.First.Evaluate(("omega", 3)));
        Assert.Equal(new Rational(18), curve.Second.Evaluate(("omega", 3)));

        #region ExactSteadyState
        var position = new StateSpace(Matrix.Parse("[[0,1],[0,0]]"), Matrix.Parse("[[0],[1]]"), Matrix.Parse("[[1,0]]"));
        var observer = KalmanFilter.Continuous(position, Matrix.Parse("[[0,0],[0,1]]"), 1);   // L = [sqrt 2, 1]
        var walk = new StateSpace(Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"));
        var steady = KalmanFilter.Discrete(walk, Matrix.Parse("[[1]]"), 1);       // P = (1 + sqrt 5)/2, M = (sqrt 5 - 1)/2
        var regulator = Lqr.Discrete(walk, Matrix.Parse("[[1]]"), 1);             // P = (1 + sqrt 5)/2
        #endregion

        Assert.Equal(Math.Sqrt(2), observer.Gain[0].ToReal().ToDouble(), 10);
        Assert.Equal((Math.Sqrt(5) - 1) / 2, steady.Gain[0].ToReal().ToDouble(), 10);
        Assert.Equal((1 + Math.Sqrt(5)) / 2, regulator.RiccatiMatrix![0, 0].ToReal().ToDouble(), 10);

        #region Kalman
        double[,] one = { { 1 } };
        var (gain, prior) = KalmanFilter.SteadyState(one, one, one, one);   // x' = x, y = x, Q = R = 1
        var filter = new KalmanFilter(one, one, one, one, [0], one);
        filter.Predict();
        filter.Update([1]);                                       // K = 2/3, estimate 2/3
        #endregion

        Assert.Equal((Math.Sqrt(5) - 1) / 2, gain[0, 0], 10);
        Assert.Equal((1 + Math.Sqrt(5)) / 2, prior[0, 0], 10);
        Assert.Equal(2.0 / 3, filter.State[0], 12);
    }

    [Fact]
    public void TransferMatrixExample()
    {
        #region TransferMatrix
        var plant = new StateSpace(Matrix.Parse("[[-1,0],[0,-2]]"), Matrix.Parse("[[1,0],[0,1]]"),
            Matrix.Parse("[[1,0],[0,1]]"), Matrix.Parse("[[0,0],[0,0]]"));
        var g = plant.ToTransferMatrix();                         // diag(1/(s+1), 1/(s+2))
        var rank = plant.ControllabilityRank;                     // 2
        #endregion

        Assert.Equal(TransferFunction.Of([1], [1, 2]), g[1, 1]);
        Assert.Equal(2, rank);
    }

    [Fact]
    public void Norms()
    {
        #region Norms
        var g = TransferFunction.Of([1], [1, 1, 1]);              // 1/(s^2+s+1)
        StateSpace model = g;
        var wc = model.ControllabilityGramian();                  // exact solution of A W + W A^T + B B^T = 0
        var energy = g.H2NormSquared();                           // 1/2, the energy of the impulse response
        var peak = g.PeakGain(20);                                // 2/sqrt(3) at omega = 1/sqrt(2)
        var hankel = model.HankelSingularValues(20);              // two values, largest first

        StateSpace lag = TransferFunction.Of([1], [1, 2]);
        var loop = (model * lag).Feedback();                      // series, then unity feedback, three states
        #endregion

        Assert.Equal((2, 2), (wc.Rows, wc.Columns));
        Assert.Equal(new Rational(1, 2), energy);
        Assert.Equal(2 / Math.Sqrt(3), peak.Gain.ToDouble(), 14);
        Assert.Equal(1 / Math.Sqrt(2), peak.Frequency!.Value.ToDouble(), 14);
        Assert.Equal(0.5, (hankel[0] - hankel[1]).ToDouble(), 14); // half the DC gain
        Assert.Equal(3, loop.States);
        // 1/((s^2+s+1)(s+2) + 1)
        Assert.Equal(TransferFunction.Of([1], [1, 3, 3, 3]), loop.ToTransferFunction());
    }

    [Fact]
    public void MatrixNorm()
    {
        #region MatrixNorm
        var a = TransferFunction.Of([1], [1, 1]);                 // 1/(s+1)
        var b = TransferFunction.Of([1], [1, 1, 1]);              // 1/(s^2+s+1)
        var g = TransferMatrix.Of(new[,] { { a, b }, { b, a } }); // singular values |a + b| and |a - b|
        var norm = g.HInfinityNorm(20);                           // the largest gain over all frequencies and input directions
        var peak = g.PeakGain(20);                                // with a frequency
        #endregion

        Assert.Equal((a + b).PeakGain(20).Gain, norm);            // here |a + b| is the larger one
        Assert.Equal(norm, peak.Gain);
    }

    [Fact]
    public void ReductionExample()
    {
        #region Reduction
        var g = TransferFunction.Of([3, 200], [1, 18, 97, 180, 100]); // poles -1, -2, -5, -10
        var stable = g.ReduceOrder(2);                                // (3s + 200)/(87s^2 + 180s + 100), always stable
        var close = g.MatchMoments(2);                                // four moments instead of two, stability not guaranteed
        var error = (g - close).HInfinityNorm(6);                     // the largest error over all frequencies, proven
        #endregion

        Assert.Equal(TransferFunction.Of([3, 200], [87, 180, 100]), stable);
        Assert.Equal(g.DcGain, stable.DcGain);
        Assert.Equal(g.Moments(4).AsEnumerable(), close.Moments(4).AsEnumerable());
        Assert.True(close.IsStable);
        Assert.True(error < (g - stable).HInfinityNorm(6));
    }

    [Fact]
    public void ReductionWithIntegratorAndSeveralChannels()
    {
        #region SplitReduction
        var g = TransferFunction.Of([1], [1, 0]) + TransferFunction.Of([6], [1, 6, 11, 6]);   // integrator + poles -1, -2, -3
        var (stable, kept) = g.AdditiveDecomposition();             // 6/((s+1)(s+2)(s+3)) and 1/s
        var reduced = g.ReduceOrder(3);                             // order 2 for the stable part, the integrator stays

        var plant = TransferMatrix.Of(new[,] { { g }, { TransferFunction.Of([1], [1, 4]) } });
        var smaller = plant.ReduceOrder(3);                         // one input, two outputs
        var model = plant.ToStateSpace().MatchMoments(3);           // 3 states, the integrator among them
        #endregion
        Assert.Equal(TransferFunction.Of([6], [1, 6, 11, 6]), stable);
        Assert.Equal(TransferFunction.Of([1], [1, 0]), kept);
        Assert.Equal(3, reduced.Order);
        Assert.Equal(stable.ReduceOrder(2) + kept, reduced);
        Assert.Equal(reduced.Order, smaller[0, 0].Order);
        Assert.Equal(3, model.States);
    }

    [Fact]
    public void SymbolicHoldWithInputDelay()
    {
        #region SymbolicDelayedHold
        var lag = TransferFunction.Of([1], [1, 1]).WithDelay(new Rational(13, 10));
        var model = lag.ZeroOrderHoldSymbolic(1);        // d = 1, f = 3/10
        var older = model.Gamma1[0, 0];                  // e^(-7/10) - e^(-1)
        var newer = model.Gamma0[0, 0];                  // 1 - e^(-7/10)
        #endregion
        Assert.Equal(1, model.WholePeriods);
        Assert.Equal(new Rational(3, 10), model.Fraction);
        Assert.Equal(Math.Exp(-0.7) - Math.Exp(-1), older.EvaluateDouble(), 12);
        Assert.Equal(1 - Math.Exp(-0.7), newer.EvaluateDouble(), 12);
        Assert.Equal(3, model.A.Rows);                   // x, u(k-2), u(k-1)
    }

    [Fact]
    public void TransferFunctionWithParameters()
    {
        #region Parametric
        var s = Expression.Variable("s");
        var k = Expression.Variable("k");
        var T = Expression.Variable("T");
        var plant = new ParametricTransferFunction(1, s * (T * s + 1), s);
        var loop = (k * plant).Feedback();                  // k / (T s^2 + s + k)
        var dc = loop.DcGain();                             // 1
        var stable = loop.StabilityConditions().Condition;  // on k and T
        var numeric = loop.At(("k", 4), ("T", 2));
        #endregion
        Assert.Equal("1", dc.ToString());
        Assert.True(stable.Substitute("k", 4).Substitute("T", 2).Decide());
        Assert.False(stable.Substitute("k", -4).Substitute("T", 2).Decide());
        Assert.Equal(TransferFunction.Of([4], [2, 1, 4]), numeric);
    }

    [Fact]
    public void BalancedTruncationExample()
    {
        #region BalancedTruncation
        var g = new StateSpace(Matrix.Parse("[[-1,0,0],[0,-2,0],[0,0,-20]]"),   // three channels 1/(s+1), 1/(s+2), 1/(s+20)
            Matrix.Identity(3), Matrix.Identity(3));
        var result = g.BalancedTruncation(2);                     // the state with the smallest Hankel singular value goes
        var error = (g - result.Model).HInfinityNorm(6);          // 1/20, the bound is 2 * 1/40
        #endregion

        Assert.Equal(0.025, result.HankelSingularValues[2].ToDouble(), 12);
        Assert.Equal(2, result.Model.States);
        Assert.Equal(0.05, error.ToDouble(), 5);
        Assert.True(error <= result.ErrorBound);
    }

    [Fact]
    public void RealizationExample()
    {
        #region Realization
        var full = new StateSpace(Matrix.Parse("[[-1,0,0],[0,-2,0],[0,0,3]]"), Matrix.Parse("[[1],[1],[0]]"), Matrix.Parse("[[1,0,1]]"));
        var parts = full.KalmanDecomposition();                   // 1 + 1 + 1 + 0 states; the unstable mode 3 is not controllable
        var small = full.MinimalRealization();                    // one state, G(s) = 1/(s+1)

        var lag = TransferFunction.Of([1], [1, 1]);
        var g = TransferMatrix.Of(new[,] { { lag, lag }, { lag, lag } });
        var model = g.ToStateSpace();                             // one state is enough for all four entries
        #endregion

        Assert.Equal((1, 1, 1, 0), (parts.ControllableObservable, parts.ControllableUnobservable, parts.UncontrollableObservable, parts.UncontrollableUnobservable));
        Assert.Equal(1, small.States);
        Assert.Equal(lag, small.ToTransferFunction());
        Assert.Equal(1, model.States);
        Assert.Equal(g, model.ToTransferMatrix());
    }

    [Fact]
    public void SmithMcMillanExample()
    {
        #region SmithMcMillan
        var plant = new StateSpace(Matrix.Parse("[[-1,0],[0,-2]]"), Matrix.Parse("[[1,0],[0,1]]"),
            Matrix.Parse("[[1,0],[0,1]]"), Matrix.Parse("[[0,0],[0,0]]"));
        var form = plant.ToTransferMatrix().SmithMcMillan();      // diag(1/((s+1)(s+2)), 1)
        var poles = form.Poles;                                   // -2 and -1
        var degree = form.McMillanDegree;                         // 2
        var check = form.Left * plant.ToTransferMatrix() * form.Right; // the diagonal form again
        var atInfinity = form.ZerosAtInfinity;                    // 2: both channels fall like 1/s
        #endregion

        Assert.Equal(TransferFunction.Of([1], [1, 3, 2]), form.Diagonal[0]);
        Assert.Equal(TransferFunction.Gain(1), form.Diagonal[1]);
        Assert.Equal(2, poles.Length);
        Assert.Equal(2, degree);
        Assert.Equal(form.Diagonal[0], check[0, 0]);
        Assert.Equal(2, atInfinity);
    }

    [Fact]
    public void StabilityConditionsExample()
    {
        #region StabilityConditions
        var s = Expression.Variable("s");
        var p = Expression.Variable("p");
        var i = Expression.Variable("i");
        // 1/((s+1)(s+2)) under a PI controller (p s + i)/s: two symbolic gains
        var result = Routh.StabilityConditions(s * (s + 1) * (s + 2) + p * s + i, s);
        var minors = result.Minors;                          // 3, -i + 3p + 6, ...
        var list = result.Inequalities;                      // 6 + 3p - i > 0, i > 0
        bool ok = result.Condition.Holds(("p", 1), ("i", 4));     // true
        bool tooMuch = result.Condition.Holds(("p", 1), ("i", 10));   // false
        #endregion

        Assert.Equal(3, minors.Length);
        Assert.Equal(2, list.Length);
        Assert.True(ok);
        Assert.False(tooMuch);
    }

    [Fact]
    public void DeadTimeExample()
    {
        #region DeadTime
        var g = TransferFunction.Of([1], [1, 0]);            // integrator 1/s
        var pade = TransferFunction.PadeDelay(1, 2);         // (s^2 - 6s + 12)/(s^2 + 6s + 12), an approximation
        var margin = g.DelayMargin(20);                      // pi/2: the loop tolerates this much dead time
        var l = g.WithDelay(1);                              // e^(-s)/s with the true delay
        var value = l.FrequencyResponseAt(1, 20);            // -sin 1 - j cos 1
        var crossovers = l.PhaseCrossovers(15, 12);          // pi/2, 5 pi/2, 9 pi/2
        bool stable = l.IsStable;                            // true, 1 < pi/2
        var poles = g.WithDelay(8).ClosedLoopRhpPoles();     // 4
        #endregion

        Assert.Equal(TransferFunction.Of([1, -6, 12], [1, 6, 12]), pade);
        Assert.Equal(Math.PI / 2, margin!.Value.ToDouble(), 14);
        Assert.Equal(-Math.Sin(1), value.Re.ToDouble(), 14);
        Assert.Equal(-Math.Cos(1), value.Im.ToDouble(), 14);
        Assert.Equal(3, crossovers.Length);
        Assert.True(stable);
        Assert.Equal(4, poles);
    }

    [Fact]
    public void DeadTimeResponsesExample()
    {
        #region DeadTimeResponses
        var t = Var.New();
        var l = TransferFunction.Of([1], [1, 0]).WithDelay(1);     // e^(-s)/s
        Expression open = l.StepResponse(t);                       // (t - 1) heaviside(t - 1)
        Expression closed = l.ClosedLoopStepResponse(t, 4);        // unity feedback, exact for 0 <= t < 4
        Rational atPeak = closed.Evaluate(t.Is(new Rational(5, 2)));           // 3/2 - 1/8 = 11/8
        Rational? margin = l.GainMargin(20);                       // pi/2

        // a delay of 1/4 with the sample time 1: (3z + 1)/(4z(z - 1))
        DiscreteTransferFunction h = TransferFunction.Of([1], [1, 0]).WithDelay(new Rational(1, 4)).ZeroOrderHold(1, 20);
        #endregion

        Assert.Equal(Rational.Zero, open.Evaluate(t.Is(new Rational(1, 2))));
        Assert.Equal(new Rational(3, 2), open.Evaluate(t.Is(new Rational(5, 2))));
        Assert.Equal(new Rational(11, 8), atPeak);
        Assert.Equal(Math.PI / 2, margin!.Value.ToDouble(), 14);
        Assert.Equal([0, new Rational(3, 4), new Rational(7, 4)], h.StepResponse(3));
    }

    [Fact]
    public void MimoConnectionsExample()
    {
        #region MimoConnections
        var s = Expression.Variable("s");
        TransferFunction one = TransferFunction.Gain(1), zero = TransferFunction.Gain(0);
        var lag = TransferFunction.From(1 / (s + 1));
        var g = TransferMatrix.Of(new[,] { { lag, lag }, { zero, lag } });
        var h = TransferMatrix.Of(new[,] { { one, zero }, { zero, TransferFunction.Gain(2) } });
        var series = g * h;                        // h acts first
        var parallel = g + h;
        var closed = g.Feedback();                 // (I + G)^-1 G
        var poles = closed.Poles;                  // -2 with Multiplicity 2
        var zeros = parallel.TransmissionZeros;    // where det(G + H) = 0
        #endregion

        Assert.Equal(TransferFunction.Of([2], [1, 1]), series[0, 1]);
        Assert.Equal(TransferFunction.Of([1], [1, 2]), closed[0, 0]);
        Assert.Equal(new Rational(-2), Assert.Single(poles).Real);
        Assert.Equal(2, poles[0].Multiplicity);
        Assert.Equal(2, zeros.Length);
    }

    [Fact]
    public void MimoDesignAndFrequencyExample()
    {
        #region MimoDesign
        var plant = new StateSpace(Matrix.Parse("[[0,1],[0,0]]"), Matrix.Parse("[[1,0],[0,1]]"), Matrix.Parse("[[1,0],[0,1]]"));
        var f = plant.PlacePoles([-1, -2]);                       // two inputs: F is 2 x 2
        var closed = plant.ClosedLoop(f).CharacteristicPolynomial;   // s^2 + 3s + 2
        var g = plant.ToTransferMatrix();                         // identity outputs and inputs: the transfer matrix is C (sI - A)^-1 B
        var sv = g.SingularValuesAt(1);                           // strongest and weakest gain at w = 1
        var band = g.SingularValueResponse(0.1, 10, 50);          // grid of 50 log-spaced frequencies
        var l = plant.PlaceObserver([-3, -4]);                    // observer gain of the two-output model
        #endregion

        Assert.Equal(Polynomial.Of(2, 3, 1), closed);
        Assert.Equal(2, f.Rows);
        Assert.Equal(2, sv.Length);
        Assert.True(sv[0] >= sv[1]);
        Assert.Equal(50, band.Omega.Length);
        Assert.Equal(2, l.Columns);
    }

    [Fact]
    public void MultiRateExample()
    {
        #region MultiRate
        var plant = TransferFunction.Of([1], [1, 0]);                            // integrator 1/s
        var fast = StateSpace.FromTransferFunction(plant).ZeroOrderHold(new Rational(1, 10));
        var slow = fast.Resample(5).ToTransferFunction();                        // (1/2) / (z - 1), Ts = 1/2
        var lifted = fast.Lift(5);                                               // five inputs and outputs per slow period
        var twoRate = fast.LiftedFeedback(Matrix.Parse("[[3]]"), 5);             // gain 3 computed every 5th sample, held
        var fine = StateSpace.FromTransferFunction(TransferFunction.Of([1], [1, 1]))
            .ZeroOrderHold(1, 30);                                               // Ad = e^-1 to 30 places
        var response = slow.FrequencyResponseAt(1, 30);                          // H(e^(j/2)) to 30 places
        var lag = TransferFunction.Of([1], [1, 1]).ZeroOrderHold(1, 30);         // (1 - e^-1)/(z - e^-1) to 30 places
        #endregion
        Assert.Equal(DiscreteTransferFunction.Of([1], [2, -2], new Rational(1, 2)), slow);
        Assert.Equal((5, 5), (lifted.Inputs, lifted.Outputs));
        Assert.False(fine.IsExact);
        Assert.True(twoRate.IsStable);
        Assert.True(Rational.Abs(lag.Denominator[0] + RationalMath.Exp(-1, 60)) < Rational.Pow(new Rational(1, 10), 30));
        // 1/(z-1) = -1/2 - (j/2) cot(t/2) at z = e^(jt); times 1/2 the real part is -1/4
        Assert.True(Rational.Abs(response.Re + new Rational(1, 4)) < Rational.Pow(new Rational(1, 10), 29));
    }

    [Fact]
    public void SmallNormPlacementExample()
    {
        #region SmallNormPlacement
        var plant = new StateSpace(Matrix.Parse("[[0,0],[0,0]]"), Matrix.Parse("[[1,0],[0,1]]"), Matrix.Parse("[[1,0]]"));
        var f = plant.PlacePoles([-1, -2], PlacementGain.SmallNorm);   // exact rational gain, squared norm close to 5
        #endregion
        Assert.Equal(Polynomial.Of(2, 3, 1), plant.ClosedLoop(f).CharacteristicPolynomial);
    }

    [Fact]
    public void GeneralRatesExample()
    {
        #region GeneralRates
        var plant = new DiscreteStateSpace(Matrix.Parse("[[1/2]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[0]]"), 2);
        var controller = new DiscreteStateSpace(Matrix.Parse("[[1/4]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1/3]]"), Matrix.Parse("[[0]]"), 3);
        var loop = plant.LiftedFeedback(controller);                 // common period 6: three plant samples
        var shifted = plant.LiftedFeedback(controller, 0, 1);        // the controller samples at 1, 4, 7, ...
        #endregion
        Assert.Equal((6, 3, 3, 2), (loop.SampleTime, loop.Inputs, loop.Outputs, loop.States));
        Assert.Equal(3, shifted.States);                             // the held controller output
        Assert.True(loop.IsStable && shifted.IsStable);
    }

    [Fact]
    public void MultiRateNetworkExample()
    {
        #region MultiRateNetwork
        DiscreteStateSpace Block(string a, string c, string d, Rational time) =>
            new(Matrix.Parse(a), Matrix.Parse("[[1]]"), Matrix.Parse(c), Matrix.Parse(d), time);
        var controller = Block("[[1/3]]", "[[1/4]]", "[[1/2]]", new(3, 4));
        var plant = Block("[[1/2]]", "[[1/4]]", "[[0]]", new(1, 2));
        var sensor = Block("[[1/5]]", "[[1]]", "[[0]]", 1);
        // u = K y + E r: controller input r - sensor, plant input controller, sensor input plant; output w = plant
        var loop = DiscreteStateSpace.LiftedNetwork(
            [new(controller), new(plant), new(sensor)],
            Matrix.Parse("[[0,0,-1],[1,0,0],[0,1,0]]"), Matrix.Parse("[[1],[0],[0]]"), Matrix.Parse("[[0,1,0]]"),
            inputSampleTime: new(1, 2), outputSampleTime: new(1, 2));
        #endregion
        Assert.Equal(((Rational)3, 6, 6), (loop.SampleTime, loop.Inputs, loop.Outputs));
        Assert.True(loop.IsStable);
    }

    [Fact]
    public void DiscreteMimoExample()
    {
        #region DiscreteMimo
        var plant = new DiscreteStateSpace(Matrix.Parse("[[1/2,0],[0,1/3]]"), Matrix.Parse("[[1,0],[0,1]]"),
            Matrix.Parse("[[1,1],[0,1]]"), Matrix.Parse("[[0,0],[0,0]]"), 1);
        var y = plant.Simulate([0, 0], [[1, 0], [0, 1], [0, 0]]);   // one input vector per instant
        var step = plant.StepResponse(4, input: 1);                // outputs for a step on the second input
        var h = plant.ToTransferMatrix();                          // [[1/(z - 1/2), 1/(z - 1/3)], [0, 1/(z - 1/3)]]
        var closed = plant.Feedback(Matrix.Parse("[[1,0],[0,1]]"));   // u = r - y, exact
        #endregion
        Assert.Equal([new Rational(3, 2), 1], y[2]);   // x = (1/2, 1)
        Assert.Equal(new Rational(13, 9), step[3][0]);
        Assert.Equal(DiscreteTransferFunction.Of([2], [2, -1], 1), h[0, 0]);
        Assert.Equal(h.Feedback(), closed.ToTransferMatrix());
    }

    [Fact]
    public void SymbolicZeroOrderHoldExample()
    {
        #region SymbolicZeroOrderHold
        var plant = new StateSpace(Matrix.Parse("[[-1,0],[0,-2]]"), Matrix.Parse("[[1],[1]]"), Matrix.Parse("[[1,0]]"));
        var zoh = plant.ZeroOrderHoldSymbolic(new Rational(1, 2));   // Ad = diag(e^(-1/2), e^(-1)) as expressions
        var oscillator = new StateSpace(Matrix.Parse("[[0,1],[-1,0]]"), Matrix.Parse("[[0],[1]]"), Matrix.Parse("[[1,0]]"));
        var rotation = oscillator.ZeroOrderHoldSymbolic(1);           // Ad = [[cos 1, sin 1], [-sin 1, cos 1]]
        var discreteTransfer = DiscreteTransferFunction.Of([1], [1, new Rational(-1, 2)], Rational.One);   // 1/(z - 1/2)
        var gainAtNyquist = discreteTransfer.FrequencyResponseAt(Math.PI);   // -2/3
        // det(sI - A) = s^3 - s - 1 has no rational factor: the entries are sums over its three roots
        var cubic = new StateSpace(Matrix.Parse("[[0,1,0],[0,0,1],[1,1,0]]"), Matrix.Parse("[[0],[0],[1]]"), Matrix.Parse("[[1,0,0]]"));
        var entry = cubic.ZeroOrderHoldSymbolic(1).Ad[0, 0].Evaluate(EvaluationContext.Empty.WithDigits(30));
        #endregion

        // the series of e^A with its remainder bound is an independent route
        var series = cubic.ZeroOrderHold(1, 30).A[0, 0].Evaluate(EvaluationContext.Empty);
        Assert.True(Rational.Abs(entry - series) < Rational.Pow(10, -27));

        var exact = zoh.Ad[0, 0].EvaluateDouble();
        Assert.Equal(Math.Exp(-0.5), exact, 12);
        Assert.Equal(Math.Exp(-1), zoh.Ad[1, 1].EvaluateDouble(), 12);
        Assert.Equal(Math.Sin(1), rotation.Ad[0, 1].EvaluateDouble(), 12);
        Assert.Equal(-2.0 / 3, gainAtNyquist.Real, 12);
    }

    [Fact]
    public void ModelRecursion()
    {
        #region ModelRecursion
        var g = DiscreteTransferFunction.Of([new(1, 2)], [1, new(-1, 2)], new Rational(1, 100)); // (1/2)/(z - 1/2)
        var plant = g.ToRecursion<double>().Start();
        double y0 = plant.Next(1);   // 0: one sample of delay
        double y1 = plant.Next(1);   // 0.5
        double y2 = plant.Next(1);   // 0.75
        #endregion

        Assert.Equal((0d, 0.5, 0.75), (y0, y1, y2));
    }

    [Fact]
    public void TimesAndFrequenciesWithUnits()
    {
        #region Units
        var plant = TransferFunction.Of([1], [1, 1]);
        var discrete = plant.ZeroOrderHold(100.Milliseconds(), 20);
        var delayed = plant.WithDelay(50.Milliseconds());
        double atFiveHertz = plant.MagnitudeAt(5.Hertz());           // omega = 2 pi 5
        double atTenRadians = plant.MagnitudeAt(10.RadiansPerSecond());

        Assert.Equal(new Rational(1, 10), discrete.SampleTime);
        Assert.Equal(new Rational(1, 20), delayed.Delay);
        Assert.Equal(1 / Math.Sqrt(1 + Math.Pow(10 * Math.PI, 2)), atFiveHertz, 1e-12);
        Assert.Equal(1 / Math.Sqrt(101), atTenRadians, 1e-12);
        #endregion
    }
}
