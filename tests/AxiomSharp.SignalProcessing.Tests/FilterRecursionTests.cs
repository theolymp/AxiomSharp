using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class FilterRecursionTests
{
    private static readonly Rational[] Input = [.. Enumerable.Range(0, 24).Select(i => new Rational((i * 37 % 11) - 5, 4))];

    // direct form I in rational arithmetic, independent of the transposed form under test
    private static Rational[] Exact(Rational[] b, Rational[] a, Rational[] x)
    {
        var y = new Rational[x.Length];
        for (int n = 0; n < x.Length; n++)
        {
            var sum = Rational.Zero;
            for (int k = 0; k < b.Length && k <= n; k++)
            {
                sum += b[k] * x[n - k];
            }

            for (int k = 1; k < a.Length && k <= n; k++)
            {
                sum -= a[k] * y[n - k];
            }

            y[n] = sum / a[0];
        }

        return y;
    }

    [Fact]
    public void DigitalFilter_MatchesTheExactResponse()
    {
        Rational[] b = [new(1, 3), new(-1, 5), new(1, 7), new(2, 9)];
        Rational[] a = [2, new(-1, 2), new(1, 4)];
        var running = DigitalFilter.Of(b, a).ToRecursion<double>().Start();
        var expected = Exact(b, a, Input);
        for (int n = 0; n < Input.Length; n++)
        {
            Assert.Equal(expected[n].ToDouble(), running.Next(Input[n].ToDouble()), 1e-13);
        }
    }

    [Fact]
    public void Coefficients_AreRoundedOnce()
    {
        // the impulse response of y = x/3 + y[n-1]/10 starts with the float nearest to 1/3, then that times the float nearest to 1/10
        var running = DigitalFilter.Of([new(1, 3)], [1, new(-1, 10)]).ToRecursion<float>().Start();
        Assert.Equal(1f / 3, running.Next(1));
        Assert.Equal(1f / 3 * 0.1f, running.Next(0));
    }

    [Fact]
    public void Sections_MatchTheExactResponse_OfTheirProduct()
    {
        var sections = ChebyshevI.Sections(5, 1, new Rational(1, 2));
        var filter = sections.ToFilter(40);
        var expected = Exact([.. Enumerable.Range(0, 6).Select(i => filter.Numerator[i])],
            [.. Enumerable.Range(0, 6).Select(i => filter.Denominator[i])], Input);
        var running = sections.ToRecursion<double>().Start();
        for (int n = 0; n < Input.Length; n++)
        {
            Assert.Equal(expected[n].ToDouble(), running.Next(Input[n].ToDouble()), 1e-12);
        }
    }

    [Fact]
    public void LongCascade_HasUnitGainAtZeroFrequency()
    {
        var running = ChebyshevII.Sections(8, 60, new Rational(1, 4)).ToRecursion<double>().Start();
        double y = 0;
        for (int n = 0; n < 2000; n++)
        {
            y = running.Next(1);
        }

        Assert.Equal(1, y, 1e-9); // a low-pass has gain 1 at z = 1
    }

    [Fact]
    public void GainOnly_HasNoState()
    {
        var recursion = DigitalFilter.Fir(new Rational(3, 2)).ToRecursion<double>();
        Assert.Equal(0, recursion.StateCount);
        Assert.Equal(3, recursion.Start().Next(2));
    }
}
