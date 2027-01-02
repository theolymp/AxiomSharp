using AxiomSharp.Core;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Statistics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/statistics.md: measured values, propagation of uncertainty and curve fitting.</summary>
public class StatisticsMeasurementExamples
{
    [Fact]
    public void MeasuredValuesAndBudget()
    {
        #region MeasuredValues
        var voltage = Measured.FromReadings(12.01m.Volts(), 11.98m.Volts(), 12.03m.Volts(), 12.02m.Volts());
        var current = Measured.Within(2.000m.Amperes(), 0.010m.Amperes(), ToleranceShape.Rectangular);

        var u = Var.New();
        var i = Var.New();
        var resistance = (u / i).Propagate(u.Is(voltage), i.Is(current));

        var text = resistance.Result.ToString();                      // 6.005(18) with the unit of U/I
        var share = resistance[i].Share;                              // the current dominates
        var degrees = resistance.Result.DegreesOfFreedom;             // Welch-Satterthwaite
        var k = resistance.Result.CoverageFactor(0.95m);
        var check = resistance.MonteCarlo(100_000, seed: 1);
        #endregion

        Assert.StartsWith("6.005(18)", text);
        Assert.True(share.Evaluate(20) > new Rational(9, 10));
        Assert.True(degrees > 100);
        Assert.InRange(k.ToDouble(), 1.96, 1.99);
        Assert.InRange(check.StandardDeviation.ToDouble() / resistance.StandardUncertainty.Evaluate(20).ToDouble(), 0.99, 1.01);
    }

    [Fact]
    public void ExactStraightLine()
    {
        #region LinearCurveFit
        var x = Var.New();
        var a = Var.New();
        var b = Var.New();

        var fit = CurveFit.Of(a + b * x, x, [a, b], FitData.Of([1, 2, 3, 4, 5], [2, 4, 5, 4, 5]));

        var slope = fit.Value(b);                       // 3/5, exact
        var intercept = fit[a].ToString();              // 2.20(94)
        var covariance = fit.Covariance(a, b);          // -6/25
        var at = fit.Predict(3).Variance;               // 4/25: the band of the mean curve
        #endregion

        Assert.Equal(new Rational(3, 5), slope.Value);
        Assert.Equal("2.20(94)", intercept);
        Assert.Equal(new Rational(-6, 25), covariance.Evaluate(20));
        Assert.Equal(new Rational(4, 25), at.Evaluate(20));
    }

    [Fact]
    public void DecayWithUnits()
    {
        #region NonlinearCurveFit
        var t = Var.New();
        var u0 = Var.New();
        var k = Var.New();
        var data = FitData.Of(
            [0.Seconds(), 2.Seconds(), 4.Seconds(), 6.Seconds(), 8.Seconds()],
            [9.98m.Volts(), 6.08m.Volts(), 3.66m.Volts(), 2.24m.Volts(), 1.34m.Volts()],
            0.02m.Volts());

        // no start values needed for a * e^(k x); k gets the unit 1/s
        var fit = CurveFit.Of(u0 * Fn.Exp(-k * t), t, [u0, k], data);

        var decay = fit[k];                                                  // 0.24985(92) Hz
        var halfLife = (Fn.Ln(2) / k).Propagate(k.Is(fit[k])).Result;        // 2.774(10) s
        var probability = fit.ChiSquaredProbability;                         // 0.47: the 0.02 V are plausible
        var later = fit.Predict(10.Seconds());
        #endregion

        Assert.Equal(FitStatus.Converged, fit.Status);
        Assert.Equal("0.24985(92) Hz", decay.ToString());
        Assert.Equal("2.774(10) s", halfLife.ToString());
        Assert.InRange(probability!.Value.ToDouble(), 0.47, 0.48);
        Assert.InRange(later.Value.Evaluate(20).ToDouble(), 0.8, 0.85);
    }
}
