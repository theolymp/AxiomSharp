using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class DesignTests
{
    [Fact]
    public void WindowValues()
    {
        // 0.5 - 0.5 cos(2 pi k / 4) for k = 0..4
        Assert.Equal([0, 0.5, 1, 0.5, 0], WindowFunctions.Hann(5).Select(v => Math.Round(v, 12)));
        // triangle: 1 - |2k/4 - 1|
        Assert.Equal([0, 0.5, 1, 0.5, 0], WindowFunctions.Bartlett(5));
        Assert.Equal([1, 1, 1], WindowFunctions.Rectangular(3));
        // Hamming end points are 0.54 - 0.46 = 0.08, Blackman end points 0.42 - 0.5 + 0.08 = 0
        Assert.Equal(0.08, WindowFunctions.Hamming(7)[0], 12);
        Assert.Equal(0, WindowFunctions.Blackman(7)[0], 12);
        Assert.Equal(1, WindowFunctions.Blackman(7)[3], 12);
        Assert.Equal([1.0], WindowFunctions.Hann(1));
    }

    [Fact]
    public void LowPassIsSymmetricWithUnitDcGain()
    {
        var h = FirDesign.LowPass(31, 0.2);
        Assert.Equal(1, h.Sum(), 12);
        for (int i = 0; i < h.Length; i++)
        {
            Assert.Equal(h[i], h[^(i + 1)], 14);
        }

        Assert.True(FirDesign.Gain(h, 0.02) > 0.99);
        Assert.True(FirDesign.Gain(h, 0.4) < 0.01);
        // the exact filter built from the coefficients has the same DC gain
        var f = DigitalFilter.FromApproximation(h, [1]);
        Assert.Equal(1, f.DcGain!.Value.ToDouble(), 12);
    }

    [Fact]
    public void HighPassAndBandPass()
    {
        var hp = FirDesign.HighPass(31, 0.2);
        Assert.Equal(0, hp.Sum(), 12);
        Assert.True(FirDesign.Gain(hp, 0.5) > 0.99);
        var bp = FirDesign.BandPass(41, 0.1, 0.3);
        Assert.Equal(1, FirDesign.Gain(bp, 0.2), 12);
        Assert.True(FirDesign.Gain(bp, 0.01) < 0.05);
        Assert.Throws<ArgumentException>(() => FirDesign.HighPass(30, 0.2));
        Assert.Throws<ArgumentOutOfRangeException>(() => FirDesign.LowPass(10, 0.6));
    }

    [Fact]
    public void ButterworthSecondOrderHasKnownCoefficients()
    {
        // t = 1 (wc = pi/2): H = (1 + w)^2 / ((2 + sqrt 2) + (2 - sqrt 2) w^2)
        var f = Butterworth.LowPass(2, Rational.One);
        double b0 = 1 / (2 + Math.Sqrt(2));
        Assert.Equal(b0, f.Numerator[0].ToDouble(), 12);
        Assert.Equal(2 * b0, f.Numerator[1].ToDouble(), 12);
        Assert.Equal(0, f.Denominator[1].ToDouble(), 12);
        Assert.Equal(3 - 2 * Math.Sqrt(2), f.Denominator[2].ToDouble(), 12);
        Assert.Equal(1, f.DcGain!.Value.ToDouble(), 12);
        Assert.True(f.IsStable);
    }

    [Fact]
    public void ButterworthExactMagnitudeHasHalfPowerAtTheCutoff()
    {
        // t = 1: c0 = (1 - t^2)/(1 + t^2) = 0, |H|^2 = (1 + c)^2 / (2 + 2c^2)
        var m = Butterworth.MagnitudeSquared(2, Rational.One);
        Assert.Equal(new Rational(1, 2), m.Evaluate(0));
        Assert.Equal(Rational.One, m.Evaluate(1));
        Assert.Equal(Rational.Zero, m.Evaluate(-1));
        // t = 1/2, N = 3: c0 = (1 - 1/4)/(1 + 1/4) = 3/5
        Assert.Equal(new Rational(1, 2), Butterworth.MagnitudeSquared(3, new Rational(1, 2)).Evaluate(new Rational(3, 5)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    public void ButterworthFilterMatchesItsExactMagnitude(int order)
    {
        var t = new Rational(1, 2);
        var f = Butterworth.LowPass(order, t);
        var m = Butterworth.MagnitudeSquared(order, t);
        Assert.True(f.IsStable);
        foreach (double omega in new[] { 0.3, 1.0, 2.0, 3.0 })
        {
            var h = f.ResponseAt(omega).Magnitude;
            Assert.Equal(m.Evaluate(Rational.FromDouble(Math.Cos(omega), 1e-15)).ToDouble(), h * h, 7);
        }
    }

    // |H(e^jw)|^2 = K^2 (2 + 2c)^N / (A(e^-jw) A(e^jw)) with c = cos w, because |1 + e^-jw|^2 = 2 + 2c;
    // A(w) A(1/w) = r0 + 2 sum r_k T_k(c) with r_k = sum a_i a_(i+k). Both sides have degree <= N in c, so 2N+1 points decide.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void ButterworthExactPolesReproduceTheSquaredMagnitude(int order)
    {
        foreach (var t in new[] { Rational.One, new Rational(2, 3) })
        {
            var exact = Butterworth.Factorization(order, t);
            var a = exact.Denominator;
            var target = Butterworth.MagnitudeSquared(order, t);
            var r = new CyclotomicNumber[order + 1];
            for (int k = 0; k <= order; k++)
            {
                r[k] = CyclotomicNumber.Zero;
                for (int i = 0; i + k <= order; i++)
                {
                    r[k] += a[i] * a[i + k];
                }
            }

            for (int point = 0; point <= 2 * order; point++)
            {
                var c = new Rational(point - order, order + 1);
                Rational previous = 1, current = c;
                var product = r[0];
                for (int k = 1; k <= order; k++)
                {
                    product += 2 * current * r[k];
                    (previous, current) = (current, 2 * c * current - previous);
                }

                var numerator = Rational.Pow(2 + 2 * c, order) * (exact.Gain * exact.Gain);
                Assert.Equal(target.Numerator.Evaluate(c) * product, target.Denominator.Evaluate(c) * numerator);
            }

            Assert.All(a, v => Assert.True(v.IsReal));
            Assert.All(exact.Poles, p => Assert.True(p.AbsSquared.Approximate().Re < 1));
        }
    }

    // High-pass: the analog prototype under s -> t/s has |H|^2 = 1 - (the low-pass |H|^2), so with the numerator b of the result
    // (den - num) * |A|^2 = den * |B|^2, where |P(e^jw)|^2 = r0 + 2 sum r_k T_k(c), r_k = sum p_i p_(i+k). Degree <= N, 2N+1 points decide.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void ButterworthExactHighPassReproducesTheSquaredMagnitude(int order)
    {
        static CyclotomicNumber Power(IReadOnlyList<CyclotomicNumber> p, Rational c)
        {
            var sum = CyclotomicNumber.Zero;
            Rational previous = c, current = 1;          // T_(-1) = T_1 = c, T_0 = 1
            for (int k = 0; k < p.Count; k++)
            {
                var r = CyclotomicNumber.Zero;
                for (int i = 0; i + k < p.Count; i++)
                {
                    r += p[i] * p[i + k];
                }

                sum += (k == 0 ? 1 : 2) * current * r;
                (previous, current) = (current, 2 * c * current - previous);
            }

            return sum;
        }

        foreach (var t in new[] { Rational.One, new Rational(2, 3) })
        {
            var low = Butterworth.Factorization(order, t);
            var high = Butterworth.Factorization(order, t, highPass: true);
            var target = Butterworth.MagnitudeSquared(order, t);
            Assert.False(low.IsHighPass);
            Assert.True(high.IsHighPass);
            Assert.Equal(low.Poles, high.Poles);
            for (int point = 0; point <= 2 * order; point++)
            {
                var c = new Rational(point - order, order + 1);
                var down = target.Denominator.Evaluate(c);
                Assert.Equal((down - target.Numerator.Evaluate(c)) * Power(high.Denominator, c), down * Power(high.Numerator, c));
                Assert.Equal(target.Numerator.Evaluate(c) * Power(low.Denominator, c), down * Power(low.Numerator, c));
            }

            // all zeros at z = 1 and gain exactly 1 at Nyquist (w = -1)
            Assert.Equal(CyclotomicNumber.Zero, high.Numerator.Aggregate(CyclotomicNumber.Zero, (s, v) => s + v));
            var atNyquist = high.Numerator.Select((v, i) => i % 2 == 0 ? v : -v).Aggregate(CyclotomicNumber.Zero, (s, v) => s + v);
            Assert.Equal(high.Denominator.Select((v, i) => i % 2 == 0 ? v : -v).Aggregate(CyclotomicNumber.Zero, (s, v) => s + v), atNyquist);
        }
    }

    [Fact]
    public void ButterworthSecondOrderPolesAreExact()
    {
        // t = 1: theta = 3 pi/4 and 5 pi/4, p = +-2j sin(theta) / (2 - 2 cos(theta)) = +- j (sqrt2 - 1)
        var exact = Butterworth.Factorization(2, 1);
        var p = CyclotomicNumber.I * (CyclotomicNumber.Sqrt(2) - 1);
        Assert.Equal([p, -p], exact.Poles);
        // K = (1 + (sqrt2 - 1)^2) / 4 = 1 - sqrt2/2
        Assert.Equal(1 - new Rational(1, 2) * CyclotomicNumber.Sqrt(2), exact.Gain);
    }

    [Fact]
    public void ButterworthByCutoffFrequency()
    {
        // f = 0.25 cycles per sample is wc = pi/2, so t = tan(pi/4) = 1: the same filter as LowPass(2, 1)
        var f = Butterworth.LowPassAt(2, 0.25);
        Assert.Equal(3 - 2 * Math.Sqrt(2), f.Denominator[2].ToDouble(), 9);
        // half power at the cutoff
        Assert.Equal(0.5, Math.Pow(f.ResponseAt(Math.PI / 2).Magnitude, 2), 9);
    }

    [Fact]
    public void ButterworthLimits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.LowPass(9, Rational.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.LowPass(2, Rational.Zero));
    }
}

public class FourierTests
{
    [Fact]
    public void ExactDftValues()
    {
        var delta = Dft.Exact([1, 0, 0, 0]);
        Assert.All(delta, v => Assert.Equal(CyclotomicNumber.One, v));
        var ones = Dft.Exact([1, 1, 1, 1]);
        Assert.Equal<CyclotomicNumber>([4, 0, 0, 0], ones);
        // X[k] = sum x[n] (-j)^(kn): X1 = 1 - 2j - 3 + 4j = -2 + 2j, X2 = 1 - 2 + 3 - 4 = -2, X3 = -2 - 2j
        var x = Dft.Exact([1, 2, 3, 4]);
        Assert.Equal(CyclotomicNumber.Gaussian(-2, 2), x[1]);
        Assert.Equal(new CyclotomicNumber[] { 10, CyclotomicNumber.Gaussian(-2, 2), -2, CyclotomicNumber.Gaussian(-2, -2) }, x);
        Assert.Equal<CyclotomicNumber>([1, 2, 3, 4], Dft.Inverse(x));
    }

    [Fact]
    public void InverseDftOverloadFollowsTheElementType()
    {
        // integers in a collection expression keep the floating-point inverse, cyclotomic numbers select the exact one
        System.Numerics.Complex[] numeric = Dft.Inverse([4, 0, 0, 0]);
        CyclotomicNumber[] exact = Dft.Inverse([CyclotomicNumber.Of(4), 0, 0, 0]);
        Assert.All(numeric, v => Assert.Equal(1, v.Real, 12));
        Assert.All(exact, v => Assert.Equal(CyclotomicNumber.One, v));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(12)]
    [InlineData(24)]
    public void ExactDftAgreesWithTheNumericOne(int n)
    {
        var x = Enumerable.Range(1, n).Select(i => new Rational(i * i % 7 - 2)).ToArray();
        var exact = Dft.Exact(x);
        var numeric = Dft.Transform(x.Select(v => v.ToDouble()).ToArray());
        for (int k = 0; k < n; k++)
        {
            Assert.True((exact[k].ToComplex() - numeric[k]).Magnitude < 1e-12);
        }

        Assert.Equal(x, Dft.Inverse(exact).Select(v => v.ToRational()));
    }

    [Fact]
    public void ExactDftOfTwelvePoints()
    {
        // the impulse has the flat spectrum 1 and the constant 1 has X_0 = 12 with X_k = 0 otherwise (sum of all 12th roots of unity is 0)
        var impulse = new Rational[12];
        impulse[0] = 1;
        Assert.All(Dft.Exact(impulse), c => Assert.Equal(CyclotomicNumber.One, c));
        var ones = Dft.Exact(Enumerable.Repeat(Rational.One, 12).ToArray());
        Assert.Equal(CyclotomicNumber.Of(new Rational(12)), ones[0]);
        for (int k = 1; k < 12; k++)
        {
            Assert.Equal(CyclotomicNumber.Zero, ones[k]);
        }
    }

    [Fact]
    public void FftEqualsTheExactDftOnEightPoints()
    {
        var x = new Rational[] { 1, -2, 3, 0, 5, -1, 2, 4 };
        var exact = Dft.Exact(x);
        var fft = Fft.Transform(x.Select(v => v.ToDouble()).ToArray());
        for (int k = 0; k < 8; k++)
        {
            Assert.True((exact[k].ToComplex() - fft[k]).Magnitude < 1e-12);
        }

        var back = Fft.Inverse(fft);
        for (int k = 0; k < 8; k++)
        {
            Assert.True((back[k] - (Complex)x[k].ToDouble()).Magnitude < 1e-12);
        }
    }

    [Fact]
    public void FftChecksTheLength()
    {
        Assert.Throws<ArgumentException>(() => Fft.Transform(new double[0]));
        Assert.Throws<ArgumentException>(() => Fft.Transform(new double[Fft.MaxArbitraryLength + 1]));
        Assert.Throws<ArgumentException>(() => Hilbert.AnalyticSignal(new double[1]));
        Assert.Throws<ArgumentException>(() => Dft.Exact(new Rational[Dft.MaxExactLength + 1]));

        // a prime length beyond the former limit: there and back is exact, and X[0] is the sum 0 + ... + 60
        var signal = Enumerable.Range(0, 61).Select(n => new Rational(n)).ToArray();
        var spectrum = Dft.Exact(signal);
        Assert.Equal(new Rational(1830), spectrum[0]);
        Assert.Equal(signal.Select(v => (AxiomSharp.Core.NumberSystems.CyclotomicNumber)v), Dft.Inverse(spectrum));
    }

    [Fact]
    public void FftOfAnyLengthMatchesTheDirectSum()
    {
        // Bluestein's method for N = 6, 9, 12 agrees with the direct sum (both computed independently in double precision)
        var rng = new Random(7);
        foreach (int n in new[] { 3, 6, 9, 12, 100 })
        {
            var x = Enumerable.Range(0, n).Select(_ => rng.NextDouble() - 0.5).ToArray();
            var fast = Fft.Transform(x);
            var direct = Dft.Transform(x);
            for (int k = 0; k < n; k++)
            {
                Assert.True(Complex.Abs(fast[k] - direct[k]) < 1e-12, $"N={n}, k={k}");
            }

            var back = Fft.Inverse(fast);
            for (int i = 0; i < n; i++)
            {
                Assert.Equal(x[i], back[i].Real, 12);
            }
        }
    }

    [Fact]
    public void FftOfAnyLengthOfAnImpulseAndAConstant()
    {
        // delta[0] has the flat spectrum 1; a constant 1 of length 6 has X[0] = 6 and X[k] = 0 otherwise
        var impulse = new double[6];
        impulse[0] = 1;
        Assert.All(Fft.Transform(impulse), c => Assert.True(Complex.Abs(c - 1) < 1e-12));
        var ones = Fft.Transform(Enumerable.Repeat(1.0, 6).ToArray());
        Assert.True(Complex.Abs(ones[0] - 6) < 1e-12);
        for (int k = 1; k < 6; k++)
        {
            Assert.True(Complex.Abs(ones[k]) < 1e-12);
        }
    }

    [Fact]
    public void HilbertTransformOfACosineOfAnyLength()
    {
        // n = 60 is not a power of two: the analytic signal of cos(2 pi 5 n / 60) is e^{j 2 pi 5 n / 60}
        int n = 60;
        var x = Enumerable.Range(0, n).Select(i => Math.Cos(2 * Math.PI * 5 * i / n)).ToArray();
        var h = Hilbert.Transform(x);
        var env = Hilbert.Envelope(x);
        for (int i = 0; i < n; i++)
        {
            Assert.Equal(Math.Sin(2 * Math.PI * 5 * i / n), h[i], 10);
            Assert.Equal(1, env[i], 10);
        }
    }

    [Fact]
    public void HilbertTransformOfACosineIsASine()
    {
        // H{cos(2 pi 3 n / 64)} = sin(2 pi 3 n / 64); the envelope of a pure tone is 1
        int n = 64;
        var x = Enumerable.Range(0, n).Select(i => Math.Cos(2 * Math.PI * 3 * i / n)).ToArray();
        var h = Hilbert.Transform(x);
        var env = Hilbert.Envelope(x);
        for (int i = 0; i < n; i++)
        {
            Assert.Equal(Math.Sin(2 * Math.PI * 3 * i / n), h[i], 10);
            Assert.Equal(1, env[i], 10);
        }
    }
}
