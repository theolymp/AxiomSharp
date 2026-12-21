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
}
