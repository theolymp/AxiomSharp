using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/signal-processing.md.</summary>
public class SignalProcessingExamples
{
    [Fact]
    public void SequenceBasics()
    {
        #region Sequences
        var x = Sequence.Of(1, 2, 3);
        var y = Sequence.Of(0, 1, 0.5);
        var conv = x * y;                     // (0, 1, 5/2, 4, 3/2): the product of the polynomials in z^-1
        var auto = x.AutoCorrelate();         // (3, 8, 14, 8, 3), the middle value is the energy
        var avg = Sequence.Of(2, 4, 6, 8).MovingAverage(2);   // (1, 3, 5, 7)
        var back = Sequence.Of(2, 4, 6, 8).Difference().Cumulate();   // (2, 4, 6, 8)
        var xz = x.ZTransform();              // 1 + 2 z^-1 + 3 z^-2
        #endregion

        Assert.Equal(Sequence.Of(0, 1, 2.5, 4, 1.5), conv);
        Assert.Equal(Sequence.Of(3, 8, 14, 8, 3), auto);
        Assert.Equal(x.Energy, auto[2]);
        Assert.Equal(Sequence.Of(1, 3, 5, 7), avg);
        Assert.Equal(Sequence.Of(2, 4, 6, 8), back);
        Assert.Equal(new Rational(11, 4), xz.Evaluate(new Dictionary<string, Rational> { ["z"] = 2 }));
    }

    [Fact]
    public void FilterBasics()
    {
        #region Filter
        var f = DigitalFilter.MovingAverage(2);       // y[n] = (x[n] + x[n-1]) / 2
        var equation = f.DifferenceEquation();         // "y[n] = 1/2 x[n] + 1/2 x[n-1]"
        var pole = f.Poles;                            // 0
        var zero = f.Zeros;                            // -1
        var gain = f.MagnitudeSquared();               // (1 + c) / 2 with c = cos(omega)

        // a recursive filter: y[n] = x[n] + y[n-1] / 2
        var g = DigitalFilter.Of([1], [1, new Rational(-1, 2)]);
        var h = g.ImpulseResponse(4);                  // 1, 1/2, 1/4, 1/8
        var n = Expression.Variable("n");
        var closed = g.ImpulseResponse(n);             // (1/2)^n
        var output = g.Apply(Sequence.Of(1, 1, 1));    // exact, direct form II transposed
        #endregion

        Assert.Equal("y[n] = 1/2 x[n] + 1/2 x[n-1]", equation);
        Assert.Equal(Rational.Zero, Assert.Single(pole).Real);
        Assert.Equal(new Rational(-1), Assert.Single(zero).Real);
        Assert.Equal(new Rational(3, 4), gain.Evaluate(new Rational(1, 2)));
        Assert.Equal(Sequence.Of(1, new Rational(1, 2), new Rational(1, 4), new Rational(1, 8)), h);
        Assert.Equal(new Rational(1, 8), closed.Evaluate(new Dictionary<string, Rational> { ["n"] = 3 }));
        Assert.Equal(Sequence.Of(1, new Rational(3, 2), new Rational(7, 4)), output);
    }

    [Fact]
    public void JuryStability()
    {
        #region Jury
        var z = Expression.Variable("z");
        var stable = Jury.Analyze(z * z - z + new Rational(1, 4), z);               // (z - 1/2)^2
        var marginal = Jury.Analyze(z * z - new Rational(3, 2) * z + new Rational(1, 2), z);   // roots 1 and 1/2
        var unstable = Jury.Analyze(z * z + new Rational(1, 2) * z - 2, z);
        var viaFilter = DigitalFilter.Of([1], [1, new Rational(-1, 2)]).IsStable;    // pole at 1/2
        #endregion

        Assert.Equal(Stability.Stable, stable.Stability);
        Assert.Equal(Stability.Marginal, marginal.Stability);
        Assert.Equal(Stability.Unstable, unstable.Stability);
        Assert.True(viaFilter);
    }

    [Fact]
    public void WindowsAndDesign()
    {
        #region Design
        var hann = WindowFunctions.Hann(5);                         // 0, 0.5, 1, 0.5, 0
        var lowPass = FirDesign.LowPass(31, 0.2);           // cutoff 0.2 cycles per sample, symmetric, sums to 1
        var passGain = FirDesign.Gain(lowPass, 0.02);       // close to 1
        var stopGain = FirDesign.Gain(lowPass, 0.4);        // close to 0

        // Butterworth of order 2 with pre-warped cutoff t = tan(wc/2) = 1 (wc = pi/2)
        var butter = Butterworth.LowPass(2, 1);
        var half = Butterworth.MagnitudeSquared(2, 1).Evaluate(0);   // exactly 1/2 at c = cos(wc) = 0
        var highPass = Butterworth.HighPass(2, 1);           // numerator K (1 - w)^2, unit gain at Nyquist
        #endregion

        Assert.Equal([0, 0.5, 1, 0.5, 0], hann.Select(v => Math.Round(v, 12)));
        Assert.Equal(1, lowPass.Sum(), 12);
        Assert.True(passGain > 0.99 && stopGain < 0.01);
        Assert.Equal(3 - 2 * Math.Sqrt(2), butter.Denominator[2].ToDouble(), 12);
        Assert.Equal(new Rational(1, 2), half);
        Assert.Equal(-2 * highPass.Numerator.Coefficients[0], highPass.Numerator.Coefficients[1]);
        Assert.Equal(1, highPass.ResponseAt(Math.PI).Magnitude, 12);
    }

    [Fact]
    public void ButterworthPoles()
    {
        #region ButterworthPoles
        var exact = Butterworth.Factorization(2, 1);
        var pole = exact.Poles[0];    // j (sqrt2 - 1)
        var gain = exact.Gain;        // 1 - sqrt2/2
        var high = Butterworth.Factorization(2, 1, highPass: true);
        var zeros = high.Numerator;   // gain * (1, -2, 1): both zeros at z = 1
        #endregion
        Assert.Equal(-2 * high.Gain, zeros[1]);
        Assert.Equal(AxiomSharp.Core.NumberSystems.CyclotomicNumber.I * (AxiomSharp.Core.NumberSystems.CyclotomicNumber.Sqrt(2) - 1), pole);
        Assert.Equal(1 - new Rational(1, 2) * AxiomSharp.Core.NumberSystems.CyclotomicNumber.Sqrt(2), gain);
    }

    [Fact]
    public void ExactIirDesigns()
    {
        #region ExactIirDesigns
        Rational t1 = new(1, 2), t2 = 2;
        var band = Butterworth.BandFactorization(1, t1, t2);
        var denominator = band.Denominator;                      // 1, 0, 1/7
        var numerator = band.Numerator;                          // 3/7, 0, -3/7
        var sections = ChebyshevI.Sections(3, 1, 1);             // 1 dB ripple, cutoff pi/2
        var a1 = sections.Sections[0].Denominator[1];            // an expression in radicals
        var filter = sections.ToFilter(20);
        var pass = ChebyshevI.BandSections(2, 1, t1, t2);        // one section of order four
        #endregion

        Assert.Equal([1, 0, new(1, 7)], denominator.Select(c => c.ToRational()));
        Assert.Equal([new(3, 7), 0, new(-3, 7)], numerator.Select(c => c.ToRational()));
        Assert.True(Rational.Abs(filter.Numerator[0] - ChebyshevI.LowPass(3, (Rational)1, 1, 20).Numerator[0]) < new Rational(1, 1_000_000_000_000));
        Assert.NotNull(a1);
        Assert.Equal(5, Assert.Single(pass.Sections).Denominator.Count);
    }

    [Fact]
    public void ExactStopbandDesigns()
    {
        #region ExactStopbandDesigns
        var cheby = ChebyshevII.Sections(3, 30, 1);               // 30 dB stopband from pi/2, coefficients in radicals
        var ell = EllipticFilter.Sections(2, 1, 20, 1);           // order 2, 1 dB ripple, 20 dB stopband, passband to pi/2
        var coefficients = ell.ToFilter(20);
        var band = EllipticFilter.BandSections(2, 1, 40, new(1, 2), 2);
        #endregion

        Assert.Equal(2, cheby.Sections.Count);
        Assert.Equal(2, coefficients.Order);
        Assert.Equal(5, Assert.Single(band.Sections).Denominator.Count);
    }

    [Fact]
    public void FourierTransforms()
    {
        #region Dft
        var exact = Dft.Exact([1, 2, 3, 4]);                // 10, -2+2j, -2, -2-2j as cyclotomic numbers
        var fast = Fft.Transform(new double[] { 1, 2, 3, 4, 0, 0, 0, 0 });   // radix-2 FFT
        var tone = Enumerable.Range(0, 64).Select(i => Math.Cos(2 * Math.PI * 3 * i / 64)).ToArray();
        var sine = Hilbert.Transform(tone);                  // the Hilbert transform of a cosine is the sine
        #endregion

        Assert.Equal(CyclotomicNumber.Gaussian(-2, 2), exact[1]);
        Assert.Equal(10, fast[0].Real, 12);
        Assert.Equal(Math.Sin(2 * Math.PI * 3 * 5 / 64), sine[5], 10);
    }

    [Fact]
    public void EllipticFilterExample()
    {
        #region Elliptic
        var ell = EllipticFilter.LowPassAt(0.5, 40, 0.1, 0.15); // 0.5 dB ripple, 40 dB stopband, edges 0.1 and 0.15 cycles per sample
        #endregion

        Assert.True(ell.IsStable);
        Assert.Equal(Math.Pow(10, -0.5 / 20), ell.ResponseAt(2 * Math.PI * 0.1).Magnitude, 8);
        Assert.True(ell.ResponseAt(2 * Math.PI * 0.15).Magnitude <= 0.01 + 1e-9);
    }

    [Fact]
    public void EllipticByOrderExample()
    {
        #region EllipticByOrder
        var edge = new Rational(1, 8);                                     // passband to 1/8 cycles per sample
        var filter = EllipticFilter.LowPassOfOrder(5, 1, 40, edge);        // order 5, 1 dB ripple, 40 dB stopband
        var stop = EllipticFilter.LowPassStopEdge(5, 1, 40, edge);         // where the stopband starts: it follows from the order
        var parts = EllipticFilter.LowPassSections(5, 1, 40, edge);        // the same filter as sections, to run it with double samples
        #endregion

        Assert.True(filter.IsStable);
        Assert.True(stop > edge);
        Assert.Equal(3, parts.Sections.Count);
        Assert.Equal(Math.Pow(10, -1.0 / 20), filter.ResponseAt(2 * Math.PI * edge.ToDouble()).Magnitude, 1e-9);
        Assert.Equal(0.01, filter.ResponseAt(2 * Math.PI * stop.ToDouble()).Magnitude, 1e-9);
    }

    [Fact]
    public void EllipticBandExample()
    {
        #region EllipticBands
        // passband 0.1 to 0.2 cycles per sample, stopbands up to 0.07 and from 0.26
        var pass = EllipticFilter.BandPassAt(0.5, 40, 0.1, 0.2, 0.07, 0.26);
        var stop = EllipticFilter.BandStopAt(0.5, 40, 0.08, 0.30, 0.12, 0.20);
        var smooth = Multirate.Resample(Sequence.Of(1, 2, 3, 4), 2, 1, Sequence.Of(0.25, 0.5, 0.25), compensateDelay: true); // (1, 3/2, 2, 5/2, 3, 7/2, 4)
        #endregion

        Assert.True(pass.IsStable && stop.IsStable);
        Assert.Equal(Math.Pow(10, -0.5 / 20), pass.ResponseAt(2 * Math.PI * 0.1).Magnitude, 7);
        Assert.True(stop.ResponseAt(2 * Math.PI * 0.16).Magnitude <= 0.01 + 1e-7);
        Assert.Equal(Sequence.Of(1, 1.5, 2, 2.5, 3, 3.5, 4), smooth);
    }

    [Fact]
    public void ChebyshevMultirateSpectrumWaveletsAdaptive()
    {
        #region Chebyshev
        var lp = ChebyshevI.LowPassAt(4, 1, 0.1);          // 1 dB ripple, cutoff 0.1 cycles per sample
        var hp = ChebyshevII.HighPassAt(3, 40, 0.2);       // 40 dB stopband attenuation, stopband edge 0.2 cycles per sample
        #endregion

        Assert.True(lp.IsStable && hp.IsStable);
        Assert.Equal(Math.Pow(10, -1 / 20.0), lp.ResponseAt(2 * Math.PI * 0.1).Magnitude, 9);
        Assert.Equal(0.01, hp.ResponseAt(2 * Math.PI * 0.2).Magnitude, 9);

        #region ChebyshevIIBand
        var band = ChebyshevII.BandPassAt(2, 40, 0.1, 0.2); // 40 dB stopband attenuation, stopband edges 0.1 and 0.2 cycles per sample
        #endregion

        Assert.True(band.IsStable && band.Denominator.Degree == 4);
        Assert.Equal(0.01, band.ResponseAt(2 * Math.PI * 0.1).Magnitude, 8);
        Assert.Equal(0.01, band.ResponseAt(2 * Math.PI * 0.2).Magnitude, 8);

        #region Multirate
        var down = Multirate.Downsample(Sequence.Of(1, 2, 3, 4, 5, 6), 2);      // (1, 3, 5)
        var up = Multirate.Upsample(Sequence.Of(1, 2), 2);                     // (1, 0, 2, 0)
        var smooth = Multirate.Interpolate(Sequence.Of(1, 2), 2);              // (1, 1, 2, 2)
        var rate = Multirate.Resample(Sequence.Of(1, 2, 3, 4), 2, 1, Sequence.Of(0.5, 0.5));   // (1, 1, 2, 2, 3, 3, 4)
        var taps = Multirate.AntiAliasFilter(4);                               // windowed sinc, 33 taps, DC gain 1
        var fine = Multirate.Resample(Sequence.Of(1, 2, 3, 4), 4, 1, taps, compensateDelay: true); // keeps 1, 2, 3, 4
        #endregion

        Assert.Equal(Sequence.Of(1, 3, 5), down);
        Assert.Equal(Sequence.Of(1, 0, 2, 0), up);
        Assert.Equal(Sequence.Of(1, 1, 2, 2), smooth);
        Assert.Equal(Sequence.Of(1, 1, 2, 2, 3, 3, 4), rate);

        Assert.Equal(1, taps.Values.ToArray().Aggregate(Rational.Zero, (a, b) => a + b));
        Assert.Equal(3, fine[8]);
        #region Spectrum
        var tone = Enumerable.Range(0, 8).Select(i => Math.Cos(2 * Math.PI * i / 8)).ToArray();
        var periodogram = SpectralEstimation.Periodogram(tone);                 // power 4 at frequency 1/8
        var welch = SpectralEstimation.Welch(tone.Concat(tone).ToArray(), 8, 0, 1, WindowType.Rectangular);
        #endregion

        Assert.Equal(4, periodogram.Power[1], 9);
        for (int k = 0; k < welch.Power.Length; k++)
        {
            Assert.Equal(periodogram.Power[k], welch.Power[k], 9);
        }

        #region Wavelets
        var signal = new double[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var levels = Wavelets.Decompose(signal, WaveletFamily.Daubechies4, 2);  // approximation of length 2, details of length 4 and 2
        var back = Wavelets.Reconstruct(levels, WaveletFamily.Daubechies4);
        var h = Wavelets.ScalingFilter(WaveletFamily.Daubechies6);              // exact radicals of sqrt(10)
        var (_, details) = Wavelets.Forward(Sequence.Of(0, 1, 4, 9, 16, 25, 36, 49), WaveletFamily.Daubechies6);
        // details[0] = details[1] = 0: three vanishing moments annihilate the squares away from the wrap-around
        #endregion

        Assert.Equal(6, h.Count);
        Assert.Equal(0, details[0]);
        Assert.Equal(0, details[1]);

        Assert.Equal(2, levels.Approximation.Length);
        for (int i = 0; i < signal.Length; i++)
        {
            Assert.Equal(signal[i], back[i], 9);
        }

        #region Lattice
        var ladder = AdaptiveFilter.LeastSquaresLattice(Sequence.Of(1, 2, 3, 4), Sequence.Of(2, 5, 8, 11), 2);
        // d[n] = 2 x[n] + x[n-1]: once two samples determine the two weights, the error is exactly 0
        var last = ladder.Error[3];                                              // 0
        var gradient = AdaptiveFilter.GradientLattice(Sequence.Of(1, 1, 2), Sequence.Of(1, 1, 0), 2, new Rational(1, 2));
        var error = gradient.Error;                                              // (1, 1/2, -5/4)
        #endregion

        Assert.Equal(0, ladder.Error[2]);
        Assert.Equal(0, last);
        Assert.Equal(1, ladder.Regression[1]);
        Assert.Equal(Sequence.Of(1, new Rational(1, 2), new Rational(-5, 4)), error);

        #region Packets
        var samples = Sequence.Of(1, 2, 4, 8, 16, 32, 64, 128);
        var (approx, detail) = BiorthogonalWavelets.Forward(samples, BiorthogonalFamily.DeslauriersDubuc42);
        var packet = WaveletPackets.Decompose(samples, BiorthogonalFamily.Cdf93, 2);   // four bands of length 2
        var restored = WaveletPackets.Reconstruct(packet, BiorthogonalFamily.Cdf93);   // exactly the samples
        var (_, mirrored) = BiorthogonalWavelets.Forward(Sequence.Of(0, 1, 2, 3), BiorthogonalFamily.Cdf53, BoundaryExtension.Symmetric);
        // details (0, 1); periodic boundaries give (0, 2), because they join 3 back to 0
        #endregion

        Assert.Equal(4, approx.Length);
        Assert.Equal(4, detail.Length);
        Assert.Equal(4, packet.Bands.Count);
        Assert.Equal(samples, restored);
        Assert.Equal(Sequence.Of(0, 1), mirrored);

        #region Cdf97
        var alpha = BiorthogonalWavelets.Cdf97Lifting().Alpha;                  // exact, in cube roots
        var (low, high) = BiorthogonalWavelets.Cdf97Forward(samples);           // constants to 30 digits
        var exactly = BiorthogonalWavelets.Cdf97Inverse(low, high);             // the samples again, exactly
        var bands = WaveletPackets.Decompose(samples, BiorthogonalFamily.Cdf97, 3);       // short rationals at any depth
        var again = WaveletPackets.Reconstruct(bands, BiorthogonalFamily.Cdf97);          // exactly
        #endregion

        Assert.True(Rational.Abs(alpha.Evaluate() - new Rational(-1586134342, 1_000_000_000)) < new Rational(1, 100_000_000));
        Assert.Equal(samples, exactly);
        Assert.Equal(samples, again);

        #region Adaptive
        var input = new double[] { 1, -1, 1, -1 };
        var desired = new double[] { 0.5, -0.5, 0.5, -0.5 };
        var fit = AdaptiveFilter.Nlms(input, desired, 1, 1, 0);                 // one tap: the weight jumps to 0.5
        #endregion

        Assert.Equal(0.5, fit.Weights[0], 12);
    }

    [Fact]
    public void BlockAdaptiveExample()
    {
        #region BlockAdaptive
        var input = Sequence.Of(1, -1, 1, -1);
        var desired = input * new Rational(1, 2);
        var block = AdaptiveFilter.BlockLms(input, desired, 1, 2, new Rational(1, 4));               // one update per two samples
        var rounded = AdaptiveFilter.BlockLms(input, desired, 1, 2, new Rational(1, 4), digits: 30);  // longer signals
        var fast = AdaptiveFilter.BlockLms([1, -1, 1, -1], [0.5, -0.5, 0.5, -0.5], 1, 2, 0.25);       // FFT overlap-save
        #endregion

        // each block moves the weight from w to w + (1/4) * 2 * (1/2 - w): 0, 1/4, 3/8
        Assert.Equal(new Rational(3, 8), block.Weights[0]);
        Assert.Equal(new Rational(3, 8), rounded.Weights[0]);
        Assert.Equal(0.375, fast.Weights[0], 12);
    }

    [Fact]
    public void BestBasis()
    {
        #region BestBasis
        var x = Sequence.Of(1, 1, 1, 1, 1, 1, 1, 1);
        var best = WaveletPackets.BestBasis(x, BiorthogonalFamily.Cdf53, 3, WaveletCost.Nonzero);
        var paths = string.Join(" ", best.Nodes.Select(n => n.Path));    // aaa aad ad d
        var back = WaveletPackets.Reconstruct(best, BiorthogonalFamily.Cdf53);    // x again, exactly
        var haar = WaveletPackets.BestBasis(x, WaveletFamily.Haar, 3, WaveletCost.Magnitude);   // aaa = 2 sqrt2 to 30 digits
        var again = WaveletPackets.Reconstruct(haar, WaveletFamily.Haar);                       // x to 30 digits
        #endregion
        Assert.Equal("aaa aad ad d", paths);
        Assert.Equal(1, best.Cost);
        Assert.Equal(x, back);
        Assert.Equal(8, again.Length);
        Assert.Equal(1, again[7].ToDouble(), 12);
        Assert.Equal(2 * Math.Sqrt(2), haar.Cost.ToDouble(), 12);
    }

    [Fact]
    public void RationalDesignPaths()
    {
        #region RationalPaths
        var square = Sequence.Of(1, 0, -1, 0);
        var spectrum = SpectralEstimation.Periodogram(square);        // power (0, 2, 0) at (0, 1/4, 1/2), exact
        var dft = Dft.Transform(square);                               // (0, 2, 0, 2), exact for length 4
        var shifted = Hilbert.Transform(square);                       // cosine to sine: (0, 1, 0, -1)
        Assert.Equal(Sequence.Of(0, 2, 0), spectrum.Power);
        Assert.Equal((Rational)2, dft[1].Re);
        Assert.Equal(Sequence.Of(0, 1, 0, -1), shifted);
        var hann = WindowFunctions.Exact(WindowType.Hann, 5);                          // 0, 1/2, 1, 1/2, 0
        var taps = FirDesign.LowPass(21, new Rational(1, 8));                          // DC gain exactly 1
        var butter = Butterworth.LowPassAt(2, new Rational(1, 4), digits: 40);         // b0 = 1 - sqrt(2)/2
        var weights = AdaptiveFilter.Rls(Sequence.Of(1, 1, 1), Sequence.Of(1, 1, 1), 1).Weights;   // 3/4
        #endregion

        Assert.Equal(new Rational(1, 2), hann[1]);
        Assert.Equal(Rational.One, taps.ToArray().Aggregate(Rational.Zero, (a, b) => a + b));
        Assert.Equal(1 - Math.Sqrt(2) / 2, butter.Numerator[0].ToDouble(), 12);
        Assert.Equal(new Rational(3, 4), weights[0]);
    }

    [Fact]
    public void DecibelLevels()
    {
        #region Decibels
        // exact: a power ratio of 100 is 20 dB, a field ratio of 100 is 40 dB
        Assert.Equal((Rational)20, Levels.Power((Rational)100).Evaluate());
        Assert.Equal((Rational)40, Levels.Field((Rational)100).Evaluate());

        var line = Levels.Dbu(1);                                   // 1 V RMS in dBu, 10 log10(5/3)
        Assert.Equal(2.2185, line.ToDouble(), 4);

        var full = Levels.Dbfs(new Rational(1, 2), DbfsConvention.SineIsZero);    // full-scale sine
        Assert.Equal((Rational)0, full.Evaluate());

        var two = Levels.SumUncorrelated(60, 60);                   // two equal sources: 63.01 dB
        Assert.Equal(63.0103, two.ToDouble(), 4);
        Assert.True(Levels.Power(0).IsNegativeInfinity);
        #endregion
    }

    [Fact]
    public void RmsAndCrestFactor()
    {
        #region RmsMeasures
        var sine = Sequence.Of(0, 1, 0, -1);
        var rms = sine.Rms();                                      // sqrt(1/2), kept symbolic
        Assert.Equal(Math.Sqrt(0.5), rms.Evaluate(EvaluationContext.Empty).ToDouble(), 12);
        Assert.Equal((Rational)1, sine.Peak);

        var spectrum = SpectralEstimation.Periodogram(sine, 48000);  // sum of P df is the mean square
        Assert.Equal(sine.MeanSquare, spectrum.BandMeanSquare());

        var t = Expression.Variable("t");
        var saw = Rms.OfPeriodic(t, t, Expression.Constant(1))!;   // 1/sqrt(3)
        Assert.Equal(0.57735, saw.Evaluate(EvaluationContext.Empty).ToDouble(), 5);
        #endregion
    }

    [Fact]
    public void FrequencyWeightingCurves()
    {
        #region Weighting
        Assert.Equal((Rational)0, Weighting.Gain(FrequencyWeighting.A, 1000).Evaluate());     // exactly 0 dB at 1 kHz
        Assert.Equal(-19.1, Weighting.Gain(FrequencyWeighting.A, 100).ToDouble(), 1);
        Assert.Equal(-3.0, Weighting.Gain(FrequencyWeighting.C, new Rational(63, 2)).ToDouble(), 1);

        var tone = SpectralEstimation.Periodogram(Sequence.Of(0, 1, 0, -1), 4000);             // a 1 kHz tone
        var level = tone.TotalLevel(FrequencyWeighting.A, referenceMeanSquare: 1);
        Assert.Equal(-3.0103, level.ToDouble(), 4);
        #endregion
    }

    [Fact]
    public void OctaveAndThirdOctaveBands()
    {
        #region OctaveBands
        var band = OctaveBand.Containing(BandWidth.ThirdOctave, 1100);
        Assert.Equal((Rational)1000, band.Nominal);

        var spectrum = SpectralEstimation.Periodogram(Sequence.Of(0, 1, 0, -1), 4000);   // 1 kHz tone
        var levels = spectrum.Bands(OctaveBand.Range(BandWidth.Octave, -2, 2), 1);
        Assert.Equal(new Rational(1, 2), levels[2].MeanSquare);
        Assert.Equal(-3.0103, levels.Total(1).ToDouble(), 4);
        #endregion
    }

    [Fact]
    public void LoudnessOfASine()
    {
        #region Loudness
        // a full-scale 997 Hz sine in one front channel: -3.01 LUFS
        var exact = Loudness.Of(KWeighting.PowerGain(997, 48000) / 2);
        Assert.Equal(-3.01, exact.ToDouble(), 2);

        double[] x = [.. Enumerable.Range(0, 96000).Select(n => 0.1 * Math.Sin(2 * Math.PI * 997 * n / 48000))];
        var report = LoudnessMeter.Measure(x, 48000);
        Assert.Equal(-23.01, report.Integrated, 2);
        Assert.Equal(0.01, report.GainTo(-23)!.Value, 2);            // LU to the EBU R 128 target
        #endregion
    }

    [Fact]
    public void IntervalsAndNotes()
    {
        #region PitchScales
        Assert.Equal((Rational)1200, PitchScales.Cents(440, 880, 20));
        Assert.Equal((Rational)220, PitchScales.MidiFrequency(57, 440, 20));
        Assert.Equal(261.626, PitchScales.MidiFrequency(60, 440, 20).ToDouble(), 3);
        Assert.Equal((Rational)1000, PitchScales.FrequencyFromBark(PitchScales.Bark(1000)));
        #endregion
    }

    [Fact]
    public void FilterRecursion()
    {
        #region FilterRecursion
        // y[n] = x[n]/4 + 3 y[n-1]/4, and a fifth-order Chebyshev low-pass as a cascade of sections
        var smoother = DigitalFilter.Of([new(1, 4)], [1, new(-3, 4)]).ToRecursion<float>().Start();
        float first = smoother.Next(1);    // 0.25
        float second = smoother.Next(1);   // 0.4375
        var lowPass = ChebyshevI.Sections(5, 1, new Rational(1, 2)).ToRecursion<double>().Start();
        var output = new double[64];
        lowPass.Process(new double[64], output);
        #endregion

        Assert.Equal(0.25f, first);
        Assert.Equal(0.4375f, second);
        Assert.All(output, v => Assert.Equal(0, v));
    }

    [Fact]
    public void FixedPoint()
    {
        #region FixedPoint
        // samples with 16 bits and 14 behind the point, coefficients with 13 behind the point
        FixedPointFormat signal = new(16, 14), coefficients = new(16, 13);
        var filter = DigitalFilter.Of([new(1, 4), new(1, 4)], [1, new(-1, 2)])
            .ToFixedPoint(signal, coefficients, FixedPointRounding.NearestEven, FixedPointOverflow.Saturate);

        var error = filter.CoefficientError;                 // 0: all coefficients are on the grid
        var bound = filter.PeakBound;                        // about 2, the range ends below 2
        var output = filter.Filter(1, 1, 0);                 // 1/4, 5/8, 9/16
        var verilog = filter.ToVerilog("smooth").Code;       // module smooth (clk, rst, x, y)
        var bench = filter.ToTestBench(HdlLanguage.Verilog, [1, 1, 0], "smooth").Code;
        #endregion

        Assert.Equal(0, error);
        Assert.InRange(bound!.Value.ToDouble(), 1.999, 2.001);
        Assert.Equal(new Rational[] { new(1, 4), new(5, 8), new(9, 16) }, output);
        Assert.False(filter.CannotOverflow);
        Assert.Contains("module smooth (", verilog);
        Assert.Contains("smooth_tb", bench);
    }

    [Fact]
    public void ShortTimeFourierTransform()
    {
        #region Stft
        var stft = new ShortTimeFourier(4, 2, WindowType.Rectangular);
        var x = Sequence.Of(1, 0, -1, 0, 1, 0, -1, 0);
        var spectrum = stft.Transform(x);                    // exact cyclotomic values
        var peak = spectrum[1, 1];                           // 2: the tone sits in bin 1 of frame 1
        var back = spectrum.Inverse();                       // x again, exactly
        var picture = spectrum.Spectrogram(8000);            // Power[frame][bin] per hertz
        var doubled = spectrum.Map((_, _, v) => 2 * v).Inverse();

        var analysis = new ShortTimeFourier(1024, 256, fftLength: 2048);   // Hann, zero padded
        var fits = analysis.IsInvertible;                    // true
        var gaps = new ShortTimeFourier(8, 7).IsInvertible;  // false: a Hann window is zero at both ends
        #endregion

        Assert.Equal(2, peak.ToRational());
        Assert.Equal(x, back);
        Assert.Equal(2 * x, doubled);
        Assert.Equal(new Rational(1, 4000), picture.Power[1][1]);   // 2 |2|^2 / (8000 * 4)
        Assert.Equal(2000, picture.Frequency[1]);
        Assert.True(picture.IsExact);
        Assert.True(fits);
        Assert.False(gaps);
    }
}
