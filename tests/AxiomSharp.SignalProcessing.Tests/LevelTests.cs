using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class LevelTests
{
    private static double Db(Level l) => l.ToDouble();

    [Fact]
    public void PowerAndFieldRatios()
    {
        // power ratio 100 = 20 dB, field ratio 100 = 40 dB; exact for powers of ten
        Assert.Equal((Rational)20, Levels.Power((Rational)100).Evaluate());
        Assert.Equal((Rational)40, Levels.Field((Rational)100).Evaluate());
        Assert.Equal((Rational)(-30), Levels.Power(new Rational(1, 1000)).Evaluate());
        Assert.IsType<ConstantExpression>(Levels.Power((Rational)1).Value);
        Assert.Equal(10 * Math.Log10(2), Db(Levels.Power((Rational)2)), 1e-12);
        Assert.Equal(20 * Math.Log10(3.0 / 7), Db(Levels.Field(new Rational(3, 7))), 1e-12);
        Assert.Equal(10 * Math.Log10(2), Levels.Power(2, 40)!.Value.ToDouble(), 1e-14);
    }

    [Fact]
    public void ZeroRatioIsMinusInfinity()
    {
        Assert.True(Levels.Power(0).IsNegativeInfinity);
        Assert.Null(Levels.Field(0).Value);
        Assert.Null(Levels.Power(0, 10));
        Assert.Equal(double.NegativeInfinity, Levels.Dbu(0).ToDouble());
        Assert.Equal("-∞", Levels.Power(0).ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => Levels.Power(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Levels.Field(-1));
    }

    [Fact]
    public void RatiosAndNepers()
    {
        Assert.Equal(100.0, Levels.PowerRatio(20).Evaluate(EvaluationContext.Empty).ToDouble(), 1e-9);
        Assert.Equal((Rational)10, Levels.FieldRatio(20, 10));
        Assert.Equal(Math.Pow(10, 0.3), Levels.PowerRatio(3, 30).ToDouble(), 1e-12);
        // 1 Np = field ratio e = 20 log10(e) dB
        Assert.Equal(20 * Math.Log10(Math.E), Levels.DecibelsFromNepers(1, 30).ToDouble(), 1e-13);
        Assert.Equal(Math.Log(10), Levels.NepersFromDecibels(20, 30).ToDouble(), 1e-13);
    }

    [Fact]
    public void ReferenceLevels()
    {
        // sqrt(0.6) V = 0 dBu; 1 V = 0 dBV = 2.2185 dBu; 1 mW = 0 dBm; 1 Pa = 93.98 dB SPL; 20 uPa = 0 dB SPL
        Assert.Equal(0, Db(Levels.Power(new Rational(3, 5) / new Rational(3, 5))), 1e-12);
        Assert.Equal(20 * Math.Log10(1 / Math.Sqrt(0.6)), Db(Levels.Dbu(1)), 1e-12);
        Assert.Equal(Levels.VoltsFromDbu(0, 30).ToDouble(), Math.Sqrt(0.6), 1e-13);
        Assert.Equal((Rational)0, Levels.Dbv(1).Evaluate());
        Assert.Equal((Rational)0, Levels.Dbm(new Rational(1, 1000)).Evaluate());
        Assert.Equal(20 * Math.Log10(1 / 20e-6), Db(Levels.SoundPressureLevel(1)), 1e-10);
        Assert.Equal((Rational)0, Levels.SoundPressureLevel(new Rational(2, 100_000)).Evaluate());
        // across 600 ohm: dBm = dBu; across 50 ohm: V^2/R/1mW
        Assert.Equal((Rational)4, Levels.DbuToDbm(4, 600).Evaluate());
        Assert.Equal(10 * Math.Log10(0.6 / 50 / 1e-3), Db(Levels.DbuToDbm(0, 50)), 1e-12);
        Assert.Equal(Db(Levels.Dbm(2, 50)), 10 * Math.Log10(4.0 / 50 / 1e-3), 1e-12);
        Assert.Equal(Db(Levels.Dbv(2)), Db(Levels.DbuToDbv(20 * 0) + 0) + Db(Levels.Dbu(2)), 1e-12);
        Assert.Equal(5, Db(Levels.DbvToDbu(Levels.DbuToDbv(5).Evaluate(40)!.Value)), 1e-12);
    }

    [Fact]
    public void DbfsConventions()
    {
        // full-scale sine: mean square 1/2
        Assert.Equal((Rational)0, Levels.Dbfs(new Rational(1, 2), DbfsConvention.SineIsZero).Evaluate());
        Assert.Equal(-10 * Math.Log10(2), Db(Levels.Dbfs(new Rational(1, 2), DbfsConvention.SquareIsZero)), 1e-12);
        var alignment = new LevelAlignment(4, -20);
        Assert.Equal((Rational)24, Levels.DbfsToDbu(0, alignment));
        Assert.Equal((Rational)(-20), Levels.DbuToDbfs(4, alignment));
        Assert.Equal((Rational)0, Levels.PeakDbfs(-1).Evaluate());
    }

    [Fact]
    public void SumsAndMeans()
    {
        // two equal sources: +3.01 dB uncorrelated, +6.02 dB coherent
        Assert.Equal(60 + 10 * Math.Log10(2), Db(Levels.SumUncorrelated(60, 60)), 1e-12);
        Assert.Equal(60 + 20 * Math.Log10(2), Db(Levels.SumCoherent(60, 60)), 1e-12);
        Assert.Equal((Rational)80, Levels.SumCoherent(60, 60, 60, 60, 60, 60, 60, 60, 60, 60).Evaluate());
        double direct = 10 * Math.Log10(Math.Pow(10, 9.3) + Math.Pow(10, 8.7) + Math.Pow(10, 1.25));
        Assert.Equal(direct, Levels.SumUncorrelated([93, 87, new Rational(25, 2)], 30)!.Value.ToDouble(), 1e-11);
        Assert.True(Levels.SumUncorrelated().IsNegativeInfinity);
        Assert.Contains("10", Levels.SumUncorrelated(93, 87).Value!.ToString());
        // Leq: 90 dB for 1 h and 80 dB for 3 h
        double leq = 10 * Math.Log10((Math.Pow(10, 9) + 3 * Math.Pow(10, 8)) / 4);
        Assert.Equal(leq, Db(Levels.Equivalent([(90, 1), (80, 3)])), 1e-12);
        // half of the time silent: -3.01 dB
        Assert.Equal(70 - 10 * Math.Log10(2), Db(Levels.Equivalent([(70, 1)], silence: 1)), 1e-12);
        Assert.True(Levels.Equivalent([], silence: 1).IsNegativeInfinity);
        Assert.Throws<ArgumentException>(() => Levels.Equivalent([]));
        Assert.Throws<ArgumentException>(() => Levels.Equivalent([(70, -1)]));
    }

    [Fact]
    public void DistanceLaw()
    {
        Assert.Equal(94 - 20 * Math.Log10(2), Db(Levels.AtDistance(94, 1, 2)), 1e-12);
        Assert.Equal((Rational)74, Levels.AtDistance(94, 1, 10).Evaluate());
        Assert.Equal((Rational)84, Levels.AtDistance(94, 1, 10, SourceShape.Line).Evaluate());
        Assert.Throws<ArgumentOutOfRangeException>(() => Levels.AtDistance(94, 0, 1));
    }
}
