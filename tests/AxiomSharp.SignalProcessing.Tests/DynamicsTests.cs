using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.SignalProcessing.Tests;

public class DynamicsTests
{
    public static TheoryData<string> Curves => new() { "compressor", "soft", "limiter", "expander", "softexpander", "gate" };

    private static DynamicsCurve Create(string name) => name switch
    {
        "compressor" => DynamicsCurve.Compressor(-20, 4),
        "soft" => DynamicsCurve.Compressor(-20, 4, 6, 5),
        "limiter" => DynamicsCurve.Limiter(-6, 4),
        "expander" => DynamicsCurve.Expander(-40, 2).WithRange(30),
        "softexpander" => DynamicsCurve.Expander(-40, 10, 6, 1).WithRange(60),
        _ => DynamicsCurve.Gate(-50, 40),
    };

    [Theory]
    [MemberData(nameof(Curves))]
    public void SegmentsAgreeWithOutputAndJoin(string name)
    {
        var curve = Create(name);
        var x = Expression.Variable("x");
        var segments = curve.Segments(x);
        for (Rational level = -100; level <= 10; level += new Rational(1, 2))
        {
            var segment = segments.First(s => (s.From is null || level >= s.From.Value) && (s.To is null || level < s.To.Value));
            Assert.Equal(curve.Output(level), segment.Output.Evaluate(30, ("x", level)));
        }

        if (curve.Kind != DynamicsKind.Gate)
        {
            foreach (var (a, b) in segments.Zip(segments.Skip(1)))
            {
                var at = a.To!.Value;
                Assert.Equal(a.Output.Evaluate(30, ("x", at)), b.Output.Evaluate(30, ("x", at)));
            }
        }
    }

    [Fact]
    public void KnownValues()
    {
        // 12 dB above the threshold at 4:1 leaves 3 dB above it
        Assert.Equal(-17, DynamicsCurve.Compressor(-20, 4).Output(-8));
        // middle of the knee: (1/4 - 1) (W/2)^2 / (2 W) = -3 W / 32
        Assert.Equal(new Rational(-9, 16), DynamicsCurve.Compressor(-20, 4, 6).Gain(-20));
        Assert.Equal(-6, DynamicsCurve.Limiter(-6).Output(12));
        Assert.Equal(-60, DynamicsCurve.Expander(-40, 2).Output(-50));
        Assert.Equal(-50, DynamicsCurve.Gate(-50, 40).Output(-50));
        Assert.Equal(-100, DynamicsCurve.Gate(-50, 40).Output(-60));
    }

    [Fact]
    public void SmoothingCoefficientReaches63PercentAfterTheTimeConstant()
    {
        var alpha = Dynamics.SmoothingCoefficient(new Rational(1, 100), 48000, 60);
        var reached = 1 - Rational.Pow(RationalMath.Round(alpha, 50), 480);
        var expected = 1 - RationalMath.Exp(-1, 40);
        Assert.True(Rational.Abs(reached - expected) < Rational.Pow(10, -35));
        Assert.Equal(alpha, Dynamics.SmoothingCoefficient(new Rational(1, 100), 48000).Evaluate(60));
        Assert.Equal(Rational.Zero, Dynamics.SmoothingCoefficient(0, 48000, 10));
    }

    [Fact]
    public void ApplyingToASteadySignalGivesTheStaticGain()
    {
        var curve = DynamicsCurve.Compressor(-20, 4);
        var y = curve.Apply(Enumerable.Repeat(0.5, 2000).ToArray(), 1000, 0.01, 0.1);
        var level = Rational.FromDouble(20 * Math.Log10(0.5), 1e-12);
        Assert.Equal(curve.Output(level).ToDouble(), 20 * Math.Log10(y[^1]), 1e-6);
        Assert.Equal([0.0, 0.0], DynamicsCurve.Expander(-40, 2).Apply([0, 0], 1000, 0, 0));
    }

    [Fact]
    public void InvalidSettingsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DynamicsCurve.Compressor(0, new Rational(1, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => DynamicsCurve.Limiter(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => DynamicsCurve.Gate(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => DynamicsCurve.Expander(0, 10, 6).WithRange(1));
        Assert.Throws<InvalidOperationException>(() => DynamicsCurve.Limiter(0).WithRange(1));
        Assert.Throws<ArgumentException>(() => DynamicsCurve.Limiter(0).Apply([double.NaN], 1000, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => DynamicsCurve.Limiter(0).Apply([1], 1000, -1, 0));
    }

    [Fact]
    public void TheLargestNumberOfDigitsWorks()
    {
        var a = Dynamics.SmoothingCoefficient(1, 1, 500);
        Assert.Equal(Math.Exp(-1), a.ToDouble(), 1e-12);
    }

    [Fact]
    public void RationalSamplesAgreeWithTheFloatingPointPath()
    {
        var curve = DynamicsCurve.Compressor(-20, 4, 6, 3);
        Rational[] x = [new(1, 10), new(9, 10), new(9, 10), new(-1, 10), 0];
        var exact = curve.Apply(Sequence.Of(x), 48000, new Rational(1, 100000), new Rational(1, 10), 30);
        var fast = curve.Apply(x.Select(v => v.ToDouble()).ToArray(), 48000, 0.00001, 0.1);
        for (int i = 0; i < x.Length; i++)
        {
            Assert.Equal(fast[i], exact[i].ToDouble(), 1e-9);
        }
    }

    [Fact]
    public void TypedSampleRateAndTimesGiveTheSameSamples()
    {
        var curve = DynamicsCurve.Compressor(-20, 4);
        double[] samples = [0.5, -0.25, 0.8, 0.1];
        var x = Sequence.Of(1, 0, -1);

        Assert.Equal(curve.Apply(samples, 48000, 0.005, 0.1), curve.Apply(samples, 48.Kilohertz(), 5.Milliseconds(), 100.Milliseconds()));
        Assert.Equal(curve.Apply(x, 48000, new Rational(1, 200), new Rational(1, 10), 20).ToArray(),
            curve.Apply(x, 48000, 5.Milliseconds(), 100.Milliseconds(), 20).ToArray());
        Assert.Throws<InvalidOperationException>(() => curve.Apply(x, 48.Kilohertz(), default(DurationValue), 1.Seconds()));
    }
}
