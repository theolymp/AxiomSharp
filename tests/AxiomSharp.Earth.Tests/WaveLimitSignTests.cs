using Xunit;

namespace AxiomSharp.Earth.Tests;

public class WaveLimitSignTests
{
    // tanh x <= 1 and tanh x <= x, so the deep water length g T^2/(2 pi) and the shallow one T sqrt(g h) are never below
    // the true length: the relative error is not negative. With 1000 m of water tanh(k h) is 1 far beyond 20 digits, and the
    // rounding of the length to 20 digits must not turn the error negative.
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(8)]
    public void The_relative_error_of_a_limit_is_never_negative(int period)
    {
        var wave = WaterWave.FromPeriod(period, 1000, digits: 20);
        foreach (var digits in new[] { 20, 40 })
        {
            var error = wave.DeepWaterLimit(digits).RelativeError;
            Assert.True(error >= 0, $"{error.ToDouble()}");
            Assert.Equal(0, error.ToDouble(), 1e-18);
        }
    }
}
