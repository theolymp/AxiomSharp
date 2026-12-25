using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class ButterworthHighPassTests
{
    private const int Digits = 30;

    // |P(e^jw)|^2 = r0 + 2 sum r_k T_k(c) with r_k = sum p_i p_(i+k) and c = cos w: exact for rational c
    internal static Rational Power(IReadOnlyList<Rational> p, Rational c)
    {
        Rational sum = 0, previous = c, current = 1;          // T_(-1) = T_1 = c, T_0 = 1
        for (int k = 0; k < p.Count; k++)
        {
            Rational r = 0;
            for (int i = 0; i + k < p.Count; i++)
            {
                r += p[i] * p[i + k];
            }

            sum += (k == 0 ? 1 : 2) * current * r;
            (previous, current) = (current, 2 * c * current - previous);
        }

        return sum;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void HighPassAgreesWithTheExactFactorization(int order)
    {
        var tolerance = Rational.Pow(new Rational(1, 10), Digits);
        foreach (var t in new[] { Rational.One, new Rational(2, 3), new Rational(5, 2) })
        {
            var f = Butterworth.HighPass(order, t, Digits);
            var exact = Butterworth.Factorization(order, t, highPass: true);
            var b = f.Numerator.Coefficients.ToArray();
            var a = f.Denominator.Coefficients.ToArray();
            Assert.Equal(order + 1, b.Length);
            // at t = 1 the middle pole of an odd order is 0, which shortens the denominator
            Assert.True(a.Length <= order + 1);
            Array.Resize(ref a, order + 1);
            for (int k = 0; k <= order; k++)
            {
                // the cyclotomic values to 10 more digits serve as the reference
                Assert.True(Rational.Abs(b[k] - exact.Numerator[k].Approximate(Digits + 10).Re) <= tolerance, $"b[{k}], t = {t}");
                Assert.True(Rational.Abs(a[k] - exact.Denominator[k].Approximate(Digits + 10).Re) <= tolerance, $"a[{k}], t = {t}");
            }

            // a zero of order N at z = 1: the numerator is exactly b0 (1 - w)^N, the coefficients (-1)^k C(N,k) b0
            var binomial = Rational.One;
            for (int k = 0; k <= order; k++)
            {
                Assert.Equal((k % 2 == 0 ? binomial : -binomial) * b[0], b[k]);
                binomial = binomial * (order - k) / (k + 1);
            }

            // gain 1 at z = -1 (w = -1), exactly
            Rational nb = 0, na = 0;
            for (int k = 0; k <= order; k++)
            {
                nb += k % 2 == 0 ? b[k] : -b[k];
                na += k % 2 == 0 ? a[k] : -a[k];
            }

            Assert.Equal(na, nb);

            // tan(wc/2) = t gives cos wc = (1 - t^2)/(1 + t^2); there a Butterworth filter has |H|^2 = 1/2
            var c = (1 - t * t) / (1 + t * t);
            Assert.True(Rational.Abs(Power(b, c) / Power(a, c) - new Rational(1, 2)) <= 1000 * tolerance);
            Assert.True(f.IsStable);
        }
    }

    [Fact]
    public void HighPassAtPrewarpsTheCutoff()
    {
        // 0.25 cycles per sample: t = tan(pi/4) = 1. For N = 2 the poles are +- j (sqrt2 - 1), so A = 1 + (3 - 2 sqrt2) w^2
        // and b0 = A(-1)/4 = 1 - sqrt2/2 = 0.29289321881345247...
        var f = Butterworth.HighPassAt(2, new Rational(1, 4), Digits);
        var expected = 1 - RationalMath.Sqrt(2, Digits + 10) / 2;
        Assert.True(Rational.Abs(f.Numerator.Coefficients[0] - expected) <= Rational.Pow(new Rational(1, 10), Digits - 1));

        var g = Butterworth.HighPassAt(2, 0.25);
        Assert.Equal(1 - Math.Sqrt(2) / 2, g.Numerator.Coefficients[0].ToDouble(), 10);
        Assert.Equal(1, g.ResponseAt(Math.PI).Magnitude, 12);
        Assert.True(g.ResponseAt(0).Magnitude < 1e-15);
    }

    [Fact]
    public void HighPassRejectsBadArguments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.HighPass(9, Rational.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.HighPass(2, Rational.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.HighPass(2, Rational.One, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.HighPassAt(2, new Rational(1, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.HighPassAt(2, 0.0));
    }
}
