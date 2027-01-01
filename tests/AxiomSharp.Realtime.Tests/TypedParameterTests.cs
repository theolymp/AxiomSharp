using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Realtime.Tests;

/// <summary>A sample rate with its unit gives the same clock as the number of frames per second.</summary>
public class TypedParameterTests
{
    [Fact]
    public void SampleRatesCarryUnits()
    {
        var plain = new RealtimeDriver<double>([new Gain(1)], 48000, 64);
        var typed = new RealtimeDriver<double>([new Gain(1)], 48.Kilohertz(), 64);
        Assert.Equal((Rational)48000, typed.SampleRate);
        Assert.Equal(plain.BlockDuration(64), typed.BlockDuration(64));
        Assert.Equal((Rational)8000, new SimulatedRealtimeDevice<double>([new double[4]], 8.Kilohertz(), 4).SampleRate);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RealtimeDriver<double>([new Gain(1)], 0.Hertz(), 64));
    }
}
