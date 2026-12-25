using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

/// <summary>
/// Butterworth and Chebyshev I filters have all zeros at z = -1 (low-pass), z = 1 (high-pass) or both (band-pass), so the numerator
/// is b0 times the integer polynomial (1 + w)^N, (1 - w)^N or (1 - w^2)^N, w = z^-1. The coefficients are compared exactly.
/// </summary>
public class ExactZerosTests
{
    private const int Digits = 30;

    private static readonly Rational Ripple = 1;                                          // dB

    private static readonly Rational[] Cutoffs = [new(1, 100), new(1, 10), new(2, 3), 1, new(5, 2), 10];

    private static readonly (Rational Lower, Rational Upper)[] Edges =
        [(new(1, 10), new(1, 5)), (new(1, 100), new(1, 50)), (new(1, 5), new(9, 20))];

    private static Rational Tolerance(int digits) => Rational.Pow(new Rational(1, 10), digits);

    // the coefficients of (1 + s w^step)^order
    private static Rational[] Power(int order, int sign, int step)
    {
        var p = new Rational[order * step + 1];
        Array.Fill(p, Rational.Zero);
        Rational term = 1;
        for (int k = 0; k <= order; k++)
        {
            p[k * step] = term;
            term = term * sign * (order - k) / (k + 1);
        }

        return p;
    }

    private static bool HasExactZeros(DigitalFilter f, Rational[] zeros)
    {
        var b = f.Numerator.Coefficients.ToArray();
        return b.Length == zeros.Length && zeros.Select((c, k) => b[k] == c * b[0]).All(equal => equal);
    }

    private static Rational Value(IReadOnlyList<Rational> p, int at) =>
        p.Select((c, k) => at < 0 && k % 2 != 0 ? -c : c).Aggregate(Rational.Zero, (sum, c) => sum + c);

    // 10^(-Rp/20), the gain of an even-order Chebyshev I at its reference point
    private static Rational RippleGain() => RationalMath.Exp(-Ripple / 20 * RationalMath.Ln(10, Digits + 20), Digits + 10);

    private static void CheckLowHigh(Func<int, Rational, DigitalFilter> design, bool highPass, bool rippled)
    {
        var wrong = new List<string>();
        for (int order = 1; order <= 8; order++)
        {
            foreach (var t in Cutoffs)
            {
                var f = design(order, t);
                if (!HasExactZeros(f, Power(order, highPass ? -1 : 1, 1)))
                {
                    wrong.Add($"N={order} t={t}");
                }

                // the gain at DC (w = 1) or Nyquist (w = -1): exactly 1 where that is the documented value
                int at = highPass ? -1 : 1;
                Rational nb = Value(f.Numerator.Coefficients.ToArray(), at), na = Value(f.Denominator.Coefficients.ToArray(), at);
                if (rippled && order % 2 == 0)
                {
                    Assert.True(Rational.Abs(nb / na - RippleGain()) <= Tolerance(Digits - 2), $"gain, N={order} t={t}");
                }
                else
                {
                    Assert.Equal(na, nb);
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} of {8 * Cutoffs.Length} designs miss the exact zeros: {string.Join("; ", wrong)}");
    }

    private static void CheckBandPass(Func<int, Rational, Rational, DigitalFilter> design, bool rippled)
    {
        var wrong = new List<string>();
        for (int order = 1; order <= 8; order++)
        {
            foreach (var (lower, upper) in Edges)
            {
                var f = design(order, lower, upper);
                if (!HasExactZeros(f, Power(order, -1, 2)))
                {
                    wrong.Add($"N={order} f={lower},{upper}");
                }

                // the centre frequency: w0^2 = tan(pi f1) tan(pi f2) and cos(omega0) = (1 - w0^2)/(1 + w0^2)
                var w0Sq = Tan(lower) * Tan(upper);
                var c = (1 - w0Sq) / (1 + w0Sq);
                var gain = ButterworthHighPassTests.Power(f.Numerator.Coefficients.ToArray(), c)
                    / ButterworthHighPassTests.Power(f.Denominator.Coefficients.ToArray(), c);
                var expected = rippled && order % 2 == 0 ? RippleGain() * RippleGain() : 1;
                Assert.True(Rational.Abs(gain - expected) <= Tolerance(20), $"gain, N={order} f={lower},{upper}");
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} of {8 * Edges.Length} designs miss the exact zeros: {string.Join("; ", wrong)}");
    }

    private static Rational Tan(Rational f)
    {
        var x = RationalMath.Pi(Digits + 20) * f;
        return RationalMath.Sin(x, Digits + 15) / RationalMath.Cos(x, Digits + 15);
    }

    [Fact]
    public void ButterworthLowPass() => CheckLowHigh((n, t) => Butterworth.LowPass(n, t, Digits), highPass: false, rippled: false);

    [Fact]
    public void ButterworthHighPass() => CheckLowHigh((n, t) => Butterworth.HighPass(n, t, Digits), highPass: true, rippled: false);

    [Fact]
    public void ChebyshevILowPass() => CheckLowHigh((n, t) => ChebyshevI.LowPass(n, Ripple, t, Digits), highPass: false, rippled: true);

    [Fact]
    public void ChebyshevIHighPass() => CheckLowHigh((n, t) => ChebyshevI.HighPass(n, Ripple, t, Digits), highPass: true, rippled: true);

    [Fact]
    public void ButterworthBandPass() => CheckBandPass((n, a, b) => Butterworth.BandPassAt(n, a, b, Digits), rippled: false);

    [Fact]
    public void ChebyshevIBandPass() => CheckBandPass((n, a, b) => ChebyshevI.BandPassAt(n, Ripple, a, b, Digits), rippled: true);
}
