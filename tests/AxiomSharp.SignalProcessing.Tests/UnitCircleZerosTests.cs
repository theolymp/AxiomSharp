using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

/// <summary>
/// Band-stop, Chebyshev II and elliptic filters have their zeros on the unit circle. The numerator is b0 times a product of
/// factors 1 - 2 cos(omega) w + w^2 and (1 +- w), w = z^-1, so it is exactly palindromic (antipalindromic for an odd number of
/// zeros at z = 1) and multiple zeros have their exact multiplicity.
/// </summary>
public class UnitCircleZerosTests
{
    private const int Digits = 30;

    private static readonly Rational Ripple = 1;        // dB
    private static readonly Rational Stop = 40;         // dB

    private static readonly (Rational Lower, Rational Upper)[] Edges =
        [(new(1, 10), new(1, 5)), (new(1, 100), new(1, 50)), (new(1, 8), new(3, 8))];

    private static Rational[] B(DigitalFilter f) => f.Numerator.Coefficients.ToArray();

    // b[k] = sign * b[n - k]
    private static void AssertSymmetric(Rational[] b, int sign, string label) =>
        Assert.True(b.Select((c, k) => c == sign * b[b.Length - 1 - k]).All(x => x), $"not (anti)palindromic: {label}");

    private static Rational[] Times(Rational[] p, params Rational[] q)
    {
        var r = new Rational[p.Length + q.Length - 1];
        Array.Fill(r, Rational.Zero);
        for (int i = 0; i < p.Length; i++)
        {
            for (int j = 0; j < q.Length; j++)
            {
                r[i + j] += p[i] * q[j];
            }
        }

        return r;
    }

    // how often (1 - root w) divides p, root = +-1 (the zero at z = root)
    private static int Multiplicity(Rational[] p, int root)
    {
        int count = 0;
        while (p.Length > 1)
        {
            var q = new Rational[p.Length - 1];
            Rational carry = 0;
            for (int k = 0; k < q.Length; k++)
            {
                carry = q[k] = p[k] + root * carry;
            }

            if (p[^1] + root * carry != 0)
            {
                break;
            }

            p = q;
            count++;
        }

        return count;
    }

    private static void AssertScaled(Rational[] expected, DigitalFilter f)
    {
        var b = B(f);
        Assert.Equal(expected.Select(c => c * b[0]).ToArray(), b);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllZerosOfTheBandStopAreOneNFoldPairAtTheCentre(bool chebyshev)
    {
        // without finite prototype zeros every zero is at e^(+-j omega0), so b = b0 (1 - 2c w + w^2)^N and b1 = -2 N c b0
        for (int order = 1; order <= 8; order++)
        {
            foreach (var (lower, upper) in Edges)
            {
                var f = chebyshev
                    ? ChebyshevI.BandStopAt(order, Ripple, lower, upper, Digits)
                    : Butterworth.BandStopAt(order, lower, upper, Digits);
                var b = B(f);
                var c = -b[1] / (2 * order * b[0]);
                Rational[] expected = [1];
                for (int k = 0; k < order; k++)
                {
                    expected = Times(expected, 1, -2 * c, 1);
                }

                AssertScaled(expected, f);
            }
        }
    }

    [Fact]
    public void BandStopCentreAtAQuarterIsExact()
    {
        // f1 + f2 = 1/2 gives cos(omega0) = cos(pi (f1+f2)) / cos(pi (f2-f1)) = 0: the zeros are at +-j and |H| is exactly 0 there
        var f = Butterworth.BandStopAt(3, new Rational(1, 10), new Rational(2, 5), Digits);
        AssertScaled([1, 0, 3, 0, 3, 0, 1], f);
        Assert.Equal(Rational.Zero, ButterworthHighPassTests.Power(B(f), 0));
    }

    [Fact]
    public void ChebyshevIIZerosWithRationalCosinesAreExact()
    {
        // the prototype zeros are +-j / cos(theta_k); v = t / cos(theta) for the low-pass and t cos(theta) for the high-pass,
        // and cos(omega) = (1 - v^2) / (1 + v^2). N = 2: cos^2(pi/4) = 1/2. N = 3: cos^2(pi/6) = 3/4, one zero at infinity.
        // t = 1: low-pass N = 2: v^2 = 2, cos = -1/3; high-pass N = 2: v^2 = 1/2, cos = 1/3; low-pass N = 3: v^2 = 4/3, cos = -1/7
        AssertScaled([1, new(2, 3), 1], ChebyshevII.LowPass(2, Stop, 1, Digits));
        AssertScaled([1, new(-2, 3), 1], ChebyshevII.HighPass(2, Stop, 1, Digits));
        AssertScaled(Times([1, new(2, 7), 1], 1, 1), ChebyshevII.LowPass(3, Stop, 1, Digits));
    }

    [Fact]
    public void ChebyshevIILowAndHighPassNumeratorsAreSymmetric()
    {
        for (int order = 1; order <= 8; order++)
        {
            foreach (var t in new Rational[] { new(1, 100), new(2, 3), 10 })
            {
                var low = B(ChebyshevII.LowPass(order, Stop, t, Digits));
                var high = B(ChebyshevII.HighPass(order, Stop, t, Digits));
                AssertSymmetric(low, 1, $"low N={order} t={t}");
                AssertSymmetric(high, order % 2 == 0 ? 1 : -1, $"high N={order} t={t}");
                Assert.Equal(order % 2, Multiplicity(low, -1));
                Assert.Equal(order % 2, Multiplicity(high, 1));
            }
        }
    }

    [Fact]
    public void EllipticLowAndHighPassNumeratorsAreSymmetric()
    {
        Rational pass = new(1, 10), stop = new(3, 20);
        foreach (var attenuation in new Rational[] { 20, 40, 55 })
        {
            var low = EllipticFilter.LowPassAt(Ripple, attenuation, pass, stop, Digits);
            var high = EllipticFilter.HighPassAt(Ripple, attenuation, stop, pass, Digits);
            int n = low.Denominator.Degree;
            AssertSymmetric(B(low), 1, $"low As={attenuation}");
            Assert.Equal(n % 2, Multiplicity(B(low), -1));
            n = high.Denominator.Degree;
            AssertSymmetric(B(high), n % 2 == 0 ? 1 : -1, $"high As={attenuation}");
            Assert.Equal(n % 2, Multiplicity(B(high), 1));
        }
    }

    [Fact]
    public void BandNumeratorsWithFiniteZerosAreSymmetric()
    {
        for (int order = 1; order <= 8; order++)
        {
            foreach (var (lower, upper) in Edges)
            {
                var stop = B(ChebyshevII.BandStopAt(order, Stop, lower, upper, Digits));
                var pass = B(ChebyshevII.BandPassAt(order, Stop, lower, upper, Digits));
                AssertSymmetric(stop, 1, $"stop N={order}");
                AssertSymmetric(pass, order % 2 == 0 ? 1 : -1, $"pass N={order}");
                // an odd prototype order has one zero at infinity: z = +-1 once each for the band-pass
                Assert.Equal(order % 2, Multiplicity(pass, 1));
                Assert.Equal(order % 2, Multiplicity(pass, -1));
            }
        }

        AssertSymmetric(B(EllipticFilter.BandStopAt(Ripple, Stop, new Rational(2, 25), new Rational(3, 10), new Rational(3, 25), new Rational(1, 5), Digits)), 1, "elliptic stop");
        var ell = B(EllipticFilter.BandPassAt(Ripple, Stop, new Rational(1, 10), new Rational(1, 5), new Rational(7, 100), new Rational(13, 50), Digits));
        AssertSymmetric(ell, ell.Length % 4 == 1 ? 1 : -1, "elliptic pass");
    }

    [Fact]
    public void OddOrderChebyshevIIBandStopVanishesExactlyAtAQuarterCentre()
    {
        // the zero at infinity of an odd prototype becomes the pair at the centre, cos(omega0) = 0 for f1 + f2 = 1/2
        var f = ChebyshevII.BandStopAt(3, Stop, new Rational(1, 10), new Rational(2, 5), Digits);
        Assert.Equal(Rational.Zero, ButterworthHighPassTests.Power(B(f), 0));
    }

    // The double overloads round the other factors and the gain, then multiply by the exactly known factors.

    [Fact]
    public void DoubleBandPassKeepsTheZerosAtPlusMinusOne()
    {
        AssertScaled([1, 0, -3, 0, 3, 0, -1], Butterworth.BandPassAt(3, 0.1, 0.2));
        AssertScaled([1, 0, -2, 0, 1], ChebyshevI.BandPassAt(2, 1.0, 0.1, 0.2));
        AssertScaled([1, 0, -8, 0, 28, 0, -56, 0, 70, 0, -56, 0, 28, 0, -8, 0, 1], ChebyshevI.BandPassAt(8, 1.0, 0.1, 0.2));
        AssertScaled([1, 0, -7, 0, 21, 0, -35, 0, 35, 0, -21, 0, 7, 0, -1], Butterworth.BandPassAt(7, 0.1, 0.2));

        // an odd prototype order leaves one zero at infinity: z = +-1 once each
        foreach (var f in new[] { ChebyshevII.BandPassAt(3, 40, 0.1, 0.2), EllipticFilter.BandPassAt(1, 40, 0.1, 0.2, 0.07, 0.26) })
        {
            int odd = f.Denominator.Degree / 2 % 2;
            Assert.Equal(odd, Multiplicity(B(f), 1));
            Assert.Equal(odd, Multiplicity(B(f), -1));
        }

        Assert.Equal(1, Multiplicity(B(ChebyshevII.BandPassAt(3, 40, 0.1, 0.2)), 1));
    }

    [Fact]
    public void DoubleBandStopKeepsARationalCentre()
    {
        // 0.1 and 0.4 are read as 1/10 and 2/5, so f1 + f2 = 1/2 and cos(omega0) = 0: the zeros are +-j, three times each
        foreach (var f in new[] { Butterworth.BandStopAt(3, 0.1, 0.4), ChebyshevI.BandStopAt(3, 1.0, 0.125, 0.375) })
        {
            AssertScaled([1, 0, 3, 0, 3, 0, 1], f);
            Assert.Equal(Rational.Zero, ButterworthHighPassTests.Power(B(f), 0));
        }

        Assert.Equal(Rational.Zero, ButterworthHighPassTests.Power(B(ChebyshevII.BandStopAt(3, 40, 0.1, 0.4)), 0));
    }

    [Fact]
    public void DoubleEllipticKeepsTheZeroAtPlusMinusOne()
    {
        int odd = 0;
        foreach (var attenuation in new double[] { 20, 30, 40, 55 })
        {
            var low = EllipticFilter.LowPassAt(1, attenuation, 0.1, 0.15);
            var high = EllipticFilter.HighPassAt(1, attenuation, 0.15, 0.1);
            Assert.Equal(low.Denominator.Degree % 2, Multiplicity(B(low), -1));
            Assert.Equal(high.Denominator.Degree % 2, Multiplicity(B(high), 1));
            odd += low.Denominator.Degree % 2;
        }

        Assert.True(odd > 0, "no odd order among the specifications");
    }
}
