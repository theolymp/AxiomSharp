using AxiomSharp.Calculus;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class FrequencyTests
{
    private static readonly VariableExpression S = Expression.Variable("s");
    private static readonly VariableExpression W = Expression.Variable("w");

    private static double At(Expression e, double w) => e.Evaluate(W.Is(Rational.FromDouble(w))).ToDouble();

    private static readonly TransferFunction Lag = TransferFunction.From(1 / (S + 1));
    private static readonly TransferFunction Triple = TransferFunction.From(1 / (S * (S + 1) * (S + 2)));
    private static readonly TransferFunction Tenth = TransferFunction.From(10 / (S * (S + 1)));

    [Fact]
    public void FirstOrderLagResponse()
    {
        // 1/(jw+1) = (1 - jw)/(1+w^2): Re = 1/(1+w^2), Im = -w/(1+w^2), |H| = 1/sqrt(1+w^2), phase = -atan w
        foreach (var w in new[] { 0.5, 1.0, 3.0 })
        {
            Assert.InRange(At(Lag.RealPart(W), w) - 1 / (1 + w * w), -1e-12, 1e-12);
            Assert.InRange(At(Lag.ImaginaryPart(W), w) + w / (1 + w * w), -1e-12, 1e-12);
            Assert.InRange(At(Lag.Magnitude(W), w) - 1 / Math.Sqrt(1 + w * w), -1e-12, 1e-12);
            Assert.InRange(At(Lag.PhaseRadians(W), w) + Math.Atan(w), -1e-12, 1e-12);
            Assert.InRange(Lag.PhaseRadiansAt(w) + Math.Atan(w), -1e-12, 1e-12);
            Assert.InRange(Lag.MagnitudeAt(w) - 1 / Math.Sqrt(1 + w * w), -1e-12, 1e-12);
        }
        // at the corner 1 rad/s: 20 log10(1/sqrt 2) = -3.0103 dB
        Assert.InRange(At(Lag.MagnitudeDb(W), 1) + 3.0103, -1e-4, 1e-4);
        Assert.InRange(Lag.MagnitudeDbAt(1) + 3.0103, -1e-4, 1e-4);
        var corner = Assert.Single(Lag.CornerFrequencies());
        Assert.Equal(1.0, corner.Value);
        Assert.True(corner.IsPole);
    }

    [Fact]
    public void MagnitudeSquaredIsExactRational()
    {
        // |1/(s^2+2s+4)|^2 at s = jw: 1/((4-w^2)^2 + 4w^2); at w = 2: 1/16
        var g = TransferFunction.From(1 / (S * S + 2 * S + 4));
        Assert.InRange(At(g.MagnitudeSquared(W), 2) - 1.0 / 16, -1e-12, 1e-12);
        // complex pair: natural frequency sqrt(c/a) = 2 exactly
        var c = Assert.Single(g.CornerFrequencies());
        Assert.Equal(2.0, c.Value);
        Assert.Equal(new Rational(2), c.Omega.Evaluate());
    }

    [Fact]
    public void RightHalfPlanePoleKeepsContinuousPhase()
    {
        // 1/(s-1): jw-1 has argument pi - atan w (second quadrant), so the phase is -(pi - atan w) = atan w - pi
        var g = TransferFunction.From(1 / (S - 1));
        foreach (var w in new[] { 0.5, 1.0, 4.0 })
        {
            Assert.InRange(g.PhaseRadiansAt(w) - (Math.Atan(w) - Math.PI), -1e-12, 1e-12);
            Assert.InRange(At(g.PhaseRadians(W), w) - (Math.Atan(w) - Math.PI), -1e-12, 1e-12);
        }
    }

    [Fact]
    public void BodeSamplesAreLogSpaced()
    {
        var b = Lag.Bode(0.01, 100, 5);   // 0.01, 0.1, 1, 10, 100
        Assert.Equal(5, b.Omega.Length);
        Assert.InRange(b.Omega[2] - 1, -1e-9, 1e-9);
        Assert.InRange(b.MagnitudeDb[2] + 3.0103, -1e-4, 1e-4);
        Assert.InRange(b.PhaseDegrees[2] + 45, -1e-9, 1e-9);
        // two decades above the corner: -20 dB per decade, phase -89.4 degrees
        Assert.InRange(b.MagnitudeDb[4] + 40.0, -0.01, 0.01);
        var n = Lag.Nyquist(0.01, 100, 5);
        Assert.InRange(n.Real[2] - 0.5, -1e-12, 1e-12);   // Re 1/(1+j) = 1/2
        Assert.InRange(n.Imaginary[2] + 0.5, -1e-12, 1e-12);
    }

    [Fact]
    public void InvalidSampleRequestsThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Lag.Bode(0, 10, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lag.Bode(10, 1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lag.Bode(1, 10, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lag.Nyquist(1, 10, 100001));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lag.MagnitudeAt(double.NaN));
    }

    [Fact]
    public void GainMarginOfTripleIntegratorChain()
    {
        // 1/(s(s+1)(s+2)): Im(jw(jw+1)(jw+2)) ... phase -pi at w^2 = 2; |G| = 1/(w sqrt((1+w^2)(4+w^2))) = 1/(sqrt2 * sqrt3 * sqrt6) = 1/6
        var pc = Assert.Single(Triple.PhaseCrossovers());
        Assert.InRange(pc.Value - Math.Sqrt(2), -1e-12, 1e-12);
        var gm = Triple.GainMargin()!;
        Assert.Equal(6.0, gm.Value, 9);
        Assert.Equal(new Rational(6), gm.Exact.Evaluate());
        Assert.InRange(Triple.GainMarginDb()!.Value - 20 * Math.Log10(6), -1e-9, 1e-9);
        // consistent with Routh: stable for 0 < K < 6
        var range = Triple.StableGainRange();
        Assert.True(range.Intervals[0].Contains(new Rational(5)) && !range.Intervals[0].Contains(new Rational(7)));
    }

    [Fact]
    public void PhaseJumpsAtRootsOnTheImaginaryAxis()
    {
        // Notch (s^2+4)/(s^2+2s+4): G(j1) = 3/(3+2i), phase -atan(2/3); G(j3) = -5/(-5+6i), phase atan(6/5) after the jump of pi at w = 2.
        var notch = TransferFunction.Of([1, 0, 4], [1, 2, 4]);
        Assert.Equal(-Math.Atan(2.0 / 3), notch.PhaseRadians(W).Substitute("w", Expression.Constant(1)).EvaluateDouble(), 12);
        Assert.Equal(Math.Atan(1.2), notch.PhaseRadians(W).Substitute("w", Expression.Constant(3)).EvaluateDouble(), 12);
        Assert.Equal(-Math.Atan(2.0 / 3), notch.PhaseRadiansAt(1), 12);
        Assert.Equal(Math.Atan(1.2), notch.PhaseRadiansAt(3), 12);

        // Undamped resonator 1/(s^2+1): real and positive below w = 1, real and negative above.
        var resonator = TransferFunction.Of([1], [1, 0, 1]);
        Assert.Equal(0.0, resonator.PhaseRadians(W).Substitute("w", Expression.Constant(new Rational(1, 2))).EvaluateDouble(), 12);
        Assert.Equal(-Math.PI, resonator.PhaseRadians(W).Substitute("w", Expression.Constant(2)).EvaluateDouble(), 12);
    }

    [Fact]
    public void PhaseMarginUsesTheCriticalGainCrossover()
    {
        // G = s(s+1)/(2(s^2+s/10+1)) has two gain crossovers. Bisection of |G(jw)| = 1 in an independent script gives
        // w = 0.73918 with margin -62.784 deg and w = 1.56214 with margin 153.565 deg.
        var g = TransferFunction.Of([new Rational(1, 2), new Rational(1, 2), 0], [1, new Rational(1, 10), 1]);
        Assert.Equal(2, g.GainCrossovers().Length);
        var pm = g.PhaseMargin()!;
        Assert.Equal(0.73918, pm.At.Value, 4);
        Assert.Equal(-62.784, g.PhaseMarginDegrees()!.Value, 2);
        Assert.Equal(pm.Value, pm.Exact.EvaluateDouble(), 9);
    }

    [Fact]
    public void PhaseMarginOfTenOverSSPlusOne()
    {
        // |G|^2 = 100/(w^2 (1 + w^2)) = 1 -> w^4 + w^2 - 100 = 0 -> w^2 = (-1 + sqrt 401)/2 = 9.5125, w = 3.0843
        var gc = Assert.Single(Tenth.GainCrossovers());
        Assert.InRange(gc.Value - 3.0843, -1e-3, 1e-3);
        Assert.InRange(gc.Value * gc.Value - (Math.Sqrt(401) - 1) / 2, -1e-9, 1e-9);
        // PM = 180 - 90 - atan(3.0843) = 90 - 72.0 = 18.0 degrees
        var pm = Tenth.PhaseMargin()!;
        Assert.InRange(Tenth.PhaseMarginDegrees()!.Value - (90 - Math.Atan(gc.Value) * 180 / Math.PI), -1e-9, 1e-9);
        Assert.InRange(pm.Value * 180 / Math.PI, 17.9, 18.1);
        Assert.InRange(pm.Exact.Evaluate().ToDouble() - pm.Value, -1e-9, 1e-9);
        Assert.Empty(Tenth.PhaseCrossovers());   // the phase stays above -pi
        Assert.Null(Tenth.GainMargin());
    }

    [Fact]
    public void NoGainCrossoverMeansNoPhaseMargin()
    {
        // |1/(s+10)| <= 1/10 < 1
        var g = TransferFunction.From(1 / (S + 10));
        Assert.Null(g.PhaseMargin());
        Assert.Empty(g.GainCrossovers());
    }

    [Fact]
    public void NyquistCriterionCountsClosedLoopPoles()
    {
        // 1/(s(s+1)(s+2)): P = 0; closed loop s^3+3s^2+2s+1 has none in the RHP, K = 7 has two (K > 6)
        Assert.Equal(0, Triple.OpenLoopRhpPoles());
        Assert.Equal(0, Triple.ClosedLoopRhpPoles());
        Assert.Equal(0, Triple.NyquistEncirclements());
        Assert.Equal(2, (7 * Triple).ClosedLoopRhpPoles());
        Assert.Equal(2, (7 * Triple).NyquistEncirclements());
        // 1/(s-1): P = 1, closed loop s - 1 + 2 = s + 1 has none (K = 2): N = Z - P = -1 (one counter-clockwise encirclement)
        var g = 2 * TransferFunction.From(1 / (S - 1));
        Assert.Equal(1, g.OpenLoopRhpPoles());
        Assert.Equal(0, g.ClosedLoopRhpPoles());
        Assert.Equal(-1, g.NyquistEncirclements());
    }

    [Fact]
    public void RootLocusOfTripleIntegratorChain()
    {
        // n = 3, m = 0: centroid (0 - 1 - 2)/3 = -1, angles 60, 180, 300 = -60; dK/ds = 0: 3s^2 + 6s + 2 = 0 -> s = -1 +- 1/sqrt 3,
        // only s = -0.4226 has K = -D(s) > 0; crossing at K = 6, s = +-j sqrt 2
        var info = Triple.RootLocus();
        Assert.Equal(3, info.Branches);
        Assert.Equal(new Rational(-1), info.Centroid);
        Assert.Equal([new Rational(-60), new Rational(60), new Rational(180)], info.AsymptoteAnglesDegrees.ToArray());
        var bp = Assert.Single(info.Breakaways);
        Assert.InRange(bp.Value - (-1 + 1 / Math.Sqrt(3)), -1e-9, 1e-9);
        Assert.InRange(bp.Gain - 0.3849, -1e-4, 1e-4);   // 2 sqrt 3 / 9
        Assert.Equal(6.0, info.CriticalGainValue!.Value, 9);
        Assert.InRange(info.CrossingFrequency!.Value - Math.Sqrt(2), -1e-12, 1e-12);
    }

    [Fact]
    public void RootLocusWithZero()
    {
        // (s+3)/(s(s+1)): n - m = 1, one asymptote at 180, centroid (0 - 1 + 3)/1 = 2
        var info = TransferFunction.From((S + 3) / (S * (S + 1))).RootLocus();
        Assert.Equal(new Rational(2), info.Centroid);
        Assert.Equal([new Rational(180)], info.AsymptoteAnglesDegrees.ToArray());
    }
}
