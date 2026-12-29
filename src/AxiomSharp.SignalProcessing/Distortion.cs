using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The distortion and noise figures of a single tone from the mean squares of its fundamental $S$, its harmonics $D$ and the noise $N$.
/// All ratios are exact expressions; a level that would be infinite is <c>null</c>.
/// </summary>
/// <remarks>Evaluate with <see cref="Expression.Evaluate(int, ReadOnlySpan{Binding})"/>, for example <c>ThdRelativeToFundamental.Evaluate(30)</c>.</remarks>
public sealed class ToneAnalysis
{
    private readonly bool _hasDistortion;
    private readonly bool _hasNoise;

    internal ToneAnalysis(Expression signal, Expression distortion, Expression noise, bool hasDistortion, bool hasNoise)
    {
        SignalPower = signal;
        DistortionPower = distortion;
        NoisePower = noise;
        _hasDistortion = hasDistortion;
        _hasNoise = hasNoise;
    }

    /// <summary>The mean square $S$ of the fundamental.</summary>
    public Expression SignalPower { get; }

    /// <summary>The mean square $D$ of the harmonics.</summary>
    public Expression DistortionPower { get; }

    /// <summary>The mean square $N$ of the noise.</summary>
    public Expression NoisePower { get; }

    private Expression ResidualPower => !_hasNoise ? DistortionPower : !_hasDistortion ? NoisePower : DistortionPower + NoisePower;

    /// <summary>THD relative to the fundamental, $\sqrt{D/S}$ (can exceed 1).</summary>
    public Expression ThdRelativeToFundamental => Root(DistortionPower, SignalPower, _hasDistortion);

    /// <summary>THD relative to the total of fundamental and harmonics, $\sqrt{D/(S+D)}$ (below 1; the noise is not counted).</summary>
    public Expression ThdRelativeToTotal => Root(DistortionPower, _hasDistortion ? SignalPower + DistortionPower : SignalPower, _hasDistortion);

    /// <summary>THD+N relative to the fundamental, $\sqrt{(D+N)/S}$.</summary>
    public Expression ThdPlusNoiseRelativeToFundamental => Root(ResidualPower, SignalPower, _hasDistortion || _hasNoise);

    /// <summary>THD+N relative to the total, $\sqrt{(D+N)/(S+D+N)}$.</summary>
    public Expression ThdPlusNoiseRelativeToTotal =>
        Root(ResidualPower, _hasDistortion || _hasNoise ? SignalPower + ResidualPower : SignalPower, _hasDistortion || _hasNoise);

    /// <summary>$10\log_{10}(D/S)$ in dB, <c>null</c> ($-\infty$) without harmonics.</summary>
    public Expression? ThdDecibels => _hasDistortion ? Decibels(DistortionPower / SignalPower) : null;

    /// <summary>The signal-to-noise ratio $10\log_{10}(S/N)$ in dB (harmonics not counted), <c>null</c> ($\infty$) without noise.</summary>
    public Expression? SnrDecibels => _hasNoise ? Decibels(SignalPower / NoisePower) : null;

    /// <summary>SINAD $10\log_{10}(S/(N+D))$ in dB, <c>null</c> ($\infty$) without noise and harmonics.</summary>
    public Expression? SinadDecibels => _hasDistortion || _hasNoise ? Decibels(SignalPower / ResidualPower) : null;

    /// <summary>
    /// The effective number of bits $\tfrac12\log_2(\tfrac23\,S/(N+D))$, i.e. $(\mathrm{SINAD} - 1.76\,\mathrm{dB})/6.02\,\mathrm{dB}$,
    /// for a sine that uses the full range of the converter; <c>null</c> ($\infty$) without noise and harmonics.
    /// </summary>
    public Expression? EffectiveNumberOfBits => _hasDistortion || _hasNoise
        ? Expression.Log(C(new Rational(2, 3)) * (SignalPower / ResidualPower)) / (C(2) * Expression.Log(C(2)))
        : null;

    /// <summary>
    /// The effective number of bits referred to a converter whose full-scale sine has the peak amplitude
    /// <paramref name="fullScaleAmplitude"/>: $\tfrac12\log_2\big(\tfrac23\,\tfrac{A^2}{2}/(N+D)\big)$; <c>null</c> ($\infty$)
    /// without noise and harmonics.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The amplitude is not positive.</exception>
    public Expression? EffectiveNumberOfBitsAtFullScale(Rational fullScaleAmplitude)
    {
        if (!fullScaleAmplitude.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(fullScaleAmplitude), fullScaleAmplitude, "The amplitude must be positive.");
        }

        return _hasDistortion || _hasNoise
            ? Expression.Log(C(fullScaleAmplitude * fullScaleAmplitude / 3) / ResidualPower) / (C(2) * Expression.Log(C(2)))
            : null;
    }

    private static Expression C(Rational r) => Expression.Constant(r);

    private static Expression Root(Expression part, Expression whole, bool nonZero) =>
        nonZero ? Expression.Sqrt(part / whole) : C(0);

    private static Expression Decibels(Expression ratio) => C(10) * Expression.Log(ratio) / Expression.Log(C(10));
}

/// <summary>Distortion and noise measures of a tone.</summary>
public static class Distortion
{
    /// <summary>The largest degree of a polynomial shaper.</summary>
    public const int MaxDegree = 32;

    /// <summary>
    /// From the peak amplitudes of the fundamental and the harmonics $2, 3, \dots$ and the RMS value of the noise.
    /// </summary>
    /// <example><code>Distortion.FromAmplitudes([1, new Rational(1, 100)]).ThdRelativeToFundamental.Evaluate(20)   // 0.01</code></example>
    public static ToneAnalysis FromAmplitudes(ReadOnlySpan<Rational> amplitudes, Rational noiseRms = default)
    {
        if (amplitudes.IsEmpty)
        {
            throw new ArgumentException("The fundamental amplitude is missing.", nameof(amplitudes));
        }

        var distortion = Rational.Zero;
        for (int i = 0; i < amplitudes.Length; i++)
        {
            if (amplitudes[i].IsNegative)
            {
                throw new ArgumentOutOfRangeException(nameof(amplitudes), amplitudes[i], "Amplitudes must not be negative.");
            }

            if (i > 0)
            {
                distortion += amplitudes[i] * amplitudes[i] / 2;
            }
        }

        return noiseRms.IsNegative
            ? throw new ArgumentOutOfRangeException(nameof(noiseRms), noiseRms, "The noise must not be negative.")
            : FromMeanSquares(amplitudes[0] * amplitudes[0] / 2, distortion, noiseRms * noiseRms);
    }

    /// <summary>From the mean squares of the fundamental, the harmonics and the noise.</summary>
    public static ToneAnalysis FromMeanSquares(Rational signal, Rational distortion, Rational noise = default)
    {
        if (!signal.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(signal), signal, "The fundamental must not vanish.");
        }

        if (distortion.IsNegative || noise.IsNegative)
        {
            throw new ArgumentOutOfRangeException(distortion.IsNegative ? nameof(distortion) : nameof(noise), "A mean square is not negative.");
        }

        return new ToneAnalysis(Expression.Constant(signal), Expression.Constant(distortion), Expression.Constant(noise),
            !distortion.IsZero, !noise.IsZero);
    }

    /// <summary>
    /// A sine of amplitude 1 clipped symmetrically at $\pm c$, $0 &lt; c \le 1$, in closed form: with $\theta_0 = \arcsin c$ the
    /// fundamental has the amplitude $b_1 = \frac2\pi(\theta_0 + c\sqrt{1-c^2})$ and the mean square of the clipped wave is
    /// $\frac2\pi\big(\frac{\theta_0}{2} - \frac{c\sqrt{1-c^2}}{2} + c^2(\frac\pi2 - \theta_0)\big)$; the rest are odd harmonics.
    /// </summary>
    public static ToneAnalysis OfClippedSine(Rational clipLevel)
    {
        CheckClip(clipLevel);
        var zero = Expression.Constant(Rational.Zero);
        if (clipLevel.IsOne)
        {
            return new ToneAnalysis(Expression.Constant(Precise.Half), zero, zero, false, false);
        }

        var (c, theta, root) = Clip(clipLevel);
        var half = Expression.Constant(Precise.Half);
        var two = Expression.Constant(new Rational(2));
        var b1 = ClippedSineHarmonic(clipLevel, 1);
        var signal = b1 * b1 / two;
        // meanSquare - signal cancels for c next to 1, so the difference gets its own working digits
        FunctionRegistry.Register(ClipPower, ClippedDistortion);
        return new ToneAnalysis(signal, new FunctionExpression(ClipPower, c), zero, true, false);
    }

    private const string ClipPower = "clippedsinedistortion";

    // The distortion power of the sine clipped at c, to the context's digits relative to its size.
    private static Rational ClippedDistortion(Rational c, EvaluationContext context)
    {
        CheckClip(c);
        if (c.IsOne)
        {
            return Rational.Zero;
        }

        var (level, theta, root) = Clip(c);
        var half = Expression.Constant(Precise.Half);
        var two = Expression.Constant(new Rational(2));
        var b1 = ClippedSineHarmonic(c, 1);
        var meanSquare = two / Expression.Pi * (theta * half - level * root * half + level * level * (Expression.Pi * half - theta));
        var difference = meanSquare - (b1 * b1 / two);
        int digits = context.Digits + 15;
        while (true)
        {
            var value = difference.Evaluate(digits);
            int lost = value.IsZero ? digits : Precise.Magnitude(value);
            if (!value.IsZero && digits - lost >= context.Digits + 10)
            {
                return RationalMath.Round(value, context.Digits + lost + 5);
            }

            digits = Math.Max(2 * digits, context.Digits + lost + 20);
            if (digits > RationalMath.MaxDigits)
            {
                throw new NotSupportedException("The clipping level is too close to 1 for the requested digits.");
            }
        }
    }

    /// <summary>
    /// The coefficient $b_k$ of $\sin k\theta$ in the Fourier series of the sine clipped at $\pm c$ (0 for even $k$):
    /// $b_k = \frac4\pi\Big(\frac{\sin(k-1)\theta_0}{2(k-1)} - \frac{\sin(k+1)\theta_0}{2(k+1)} + \frac{c\cos k\theta_0}{k}\Big)$
    /// for odd $k \ge 3$.
    /// </summary>
    public static Expression ClippedSineHarmonic(Rational clipLevel, int k)
    {
        CheckClip(clipLevel);
        if (k is < 1 or > 1001)
        {
            throw new ArgumentOutOfRangeException(nameof(k), k, "The harmonic number must be between 1 and 1001.");
        }

        if (k % 2 == 0 || (clipLevel.IsOne && k > 1))
        {
            return Expression.Constant(Rational.Zero);
        }

        if (clipLevel.IsOne)
        {
            return Expression.Constant(Rational.One);
        }

        var (c, theta, root) = Clip(clipLevel);
        Expression N(Rational r) => Expression.Constant(r);
        if (k == 1)
        {
            return N(2) / Expression.Pi * (theta + c * root);
        }

        var inner = Expression.Sin(N(k - 1) * theta) / N(2 * (k - 1)) - Expression.Sin(N(k + 1) * theta) / N(2 * (k + 1))
            + c * Expression.Cos(N(k) * theta) / N(k);
        return N(4) / Expression.Pi * inner;
    }

    private static void CheckClip(Rational clipLevel)
    {
        if (!clipLevel.IsPositive || clipLevel > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(clipLevel), clipLevel, "The clipping level must lie in (0, 1].");
        }
    }

    private static (Expression C, Expression Theta, Expression Root) Clip(Rational clipLevel)
    {
        var c = Expression.Constant(clipLevel);
        return (c, Expression.Asin(c), Expression.Sqrt(Expression.Constant(1 - clipLevel * clipLevel)));
    }

    /// <summary>
    /// A sine of amplitude $a$ through the polynomial shaper $y = \sum_n c_n x^n$ (coefficients in ascending powers): the harmonics
    /// follow from the powers of the sine and are exact rationals. The mean value of $y$ is not counted.
    /// </summary>
    /// <exception cref="ArgumentException">No fundamental remains.</exception>
    public static ToneAnalysis OfPolynomialShaper(ReadOnlySpan<Rational> coefficients, Rational amplitude)
    {
        if (coefficients.Length > MaxDegree + 1)
        {
            throw new ArgumentException($"The degree is limited to {MaxDegree}.", nameof(coefficients));
        }

        // e^(i m theta) coefficients for m >= 0: sin^n = (2i)^-n sum_j C(n, j) (-1)^j e^(i (n - 2j) theta)
        var re = new Rational[MaxDegree + 1];
        var im = new Rational[MaxDegree + 1];
        Array.Fill(re, Rational.Zero);
        Array.Fill(im, Rational.Zero);
        for (int n = 1; n < coefficients.Length; n++)
        {
            var scale = coefficients[n] * Rational.Pow(amplitude / 2, n);
            var binomial = Rational.One;
            for (int j = 0; 2 * j < n; j++)
            {
                var value = (j % 2 == 0 ? binomial : -binomial) * scale;
                int m = n - 2 * j;
                switch (n % 4) // i^-n
                {
                    case 0: re[m] += value; break;
                    case 1: im[m] -= value; break;
                    case 2: re[m] -= value; break;
                    default: im[m] += value; break;
                }

                binomial = binomial * (n - j) / (j + 1);
            }
        }

        // the wave is c_0 + sum 2 |c_m| cos(m theta + phase), mean square 2 |c_m|^2
        Rational Power(int m) => 2 * (re[m] * re[m] + im[m] * im[m]);
        var harmonics = Rational.Zero;
        for (int m = 2; m <= MaxDegree; m++)
        {
            harmonics += Power(m);
        }

        return Power(1).IsZero
            ? throw new ArgumentException("The output has no fundamental.", nameof(coefficients))
            : FromMeanSquares(Power(1), harmonics);
    }

    /// <summary>
    /// From a measured power spectrum: the fundamental is the power within <paramref name="halfWidth"/> of
    /// <paramref name="fundamental"/>, the harmonics $2 \dots$ <paramref name="highestHarmonic"/> likewise; the bins up to
    /// <paramref name="halfWidth"/> above 0 are left out and every other bin is noise.
    /// </summary>
    /// <remarks>Noise that falls into a signal band is counted with the signal, not estimated.</remarks>
    public static ToneAnalysis FromSpectrum(ExactPowerSpectrum spectrum, Rational fundamental, int highestHarmonic, Rational halfWidth)
    {
        var step = Check(spectrum, halfWidth);
        if (!fundamental.IsPositive || halfWidth * 2 >= fundamental)
        {
            throw new ArgumentOutOfRangeException(nameof(fundamental), fundamental, "The fundamental must exceed twice the half width.");
        }

        if (highestHarmonic < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(highestHarmonic), highestHarmonic, "The highest harmonic must be at least 2.");
        }

        var (signal, distortion, noise) = (Rational.Zero, Rational.Zero, Rational.Zero);
        for (int i = 0; i < spectrum.Power.Length; i++)
        {
            var f = spectrum.Frequency[i];
            var k = Rational.Floor(f / fundamental + Precise.Half);
            if (f <= halfWidth)
            {
                continue;
            }

            var p = spectrum.Power[i] * step;
            if (k >= 1 && k <= highestHarmonic && Rational.Abs(f - k * fundamental) <= halfWidth)
            {
                if (k.IsOne)
                {
                    signal += p;
                }
                else
                {
                    distortion += p;
                }
            }
            else
            {
                noise += p;
            }
        }

        return FromMeanSquares(signal, distortion, noise);
    }

    /// <summary>The same from a spectrum of measured samples; its values are taken as the exact binary numbers they are.</summary>
    public static ToneAnalysis FromSpectrum(PowerSpectrum spectrum, double fundamental, int highestHarmonic, double halfWidth) =>
        FromSpectrum(Exact(spectrum), Finite(fundamental, nameof(fundamental)), highestHarmonic, Finite(halfWidth, nameof(halfWidth)));

    internal static Rational Finite(double value, string name) => double.IsFinite(value) && value >= 0
        ? Rational.FromDouble(value, 0)
        : throw new ArgumentOutOfRangeException(name, value, "A finite value that is not negative is needed.");

    internal static ExactPowerSpectrum Exact(PowerSpectrum spectrum)
    {
        ArgumentNullException.ThrowIfNull(spectrum);
        return new ExactPowerSpectrum(
            Sequence.From(spectrum.Frequency.Select(f => Finite(f, nameof(spectrum)))),
            Sequence.From(spectrum.Power.Select(p => Finite(p, nameof(spectrum)))));
    }

    internal static Rational Check(ExactPowerSpectrum spectrum, Rational halfWidth)
    {
        ArgumentNullException.ThrowIfNull(spectrum);
        if (halfWidth.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(halfWidth), halfWidth, "The half width must not be negative.");
        }

        return spectrum.Frequency.Length >= 2 && spectrum.Frequency.Length == spectrum.Power.Length
            ? spectrum.Frequency[1] - spectrum.Frequency[0]
            : throw new ArgumentException("The spectrum needs at least two bins.", nameof(spectrum));
    }
}

/// <summary>
/// Intermodulation of two tones $f_1 &lt; f_2$. The two definitions differ in what they relate to what; both are exact expressions.
/// </summary>
public static class Intermodulation
{
    /// <summary>
    /// The method with a strong low tone and a weak high tone (SMPTE): the sidebands $f_2 \mp n f_1$ of each order are added as
    /// amplitudes, then the orders as squares, relative to the amplitude of the high tone:
    /// $\sqrt{\sum_n (a_{-n} + a_{+n})^2}/a_2$.
    /// </summary>
    public static Expression Smpte(Rational highToneAmplitude, ReadOnlySpan<(Rational Lower, Rational Upper)> sidebands)
    {
        if (!highToneAmplitude.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(highToneAmplitude), highToneAmplitude, "The amplitude must be positive.");
        }

        var sum = Rational.Zero;
        foreach (var (lower, upper) in sidebands)
        {
            if (lower.IsNegative || upper.IsNegative)
            {
                throw new ArgumentOutOfRangeException(nameof(sidebands), "Amplitudes must not be negative.");
            }

            sum += (lower + upper) * (lower + upper);
        }

        return Expression.Sqrt(Expression.Constant(sum / (highToneAmplitude * highToneAmplitude)));
    }

    /// <summary>
    /// The difference-frequency distortion: the amplitude at $f_2 - f_1$ relative to the sum of the two tone amplitudes.
    /// </summary>
    public static Rational DifferenceFrequency(Rational firstAmplitude, Rational secondAmplitude, Rational differenceAmplitude)
    {
        if (firstAmplitude.IsNegative || secondAmplitude.IsNegative || differenceAmplitude.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(differenceAmplitude), "Amplitudes must not be negative.");
        }

        return (firstAmplitude + secondAmplitude).IsZero
            ? throw new ArgumentOutOfRangeException(nameof(firstAmplitude), "The tones must not both vanish.")
            : differenceAmplitude / (firstAmplitude + secondAmplitude);
    }

    /// <summary>
    /// <see cref="Smpte(Rational, ReadOnlySpan{ValueTuple{Rational, Rational}})"/> from a power spectrum: each component is the
    /// square root of the power within <paramref name="halfWidth"/> of its frequency, for the sidebands of the orders 1 to
    /// <paramref name="orders"/>.
    /// </summary>
    public static Expression Smpte(ExactPowerSpectrum spectrum, Rational lowFrequency, Rational highFrequency, int orders, Rational halfWidth)
    {
        Distortion.Check(spectrum, halfWidth);
        if (!lowFrequency.IsPositive || halfWidth * 2 >= lowFrequency)
        {
            throw new ArgumentOutOfRangeException(nameof(lowFrequency), lowFrequency, "The low tone must exceed twice the half width.");
        }

        if (orders < 1 || highFrequency - orders * lowFrequency <= halfWidth)
        {
            throw new ArgumentOutOfRangeException(nameof(orders), orders, "At least one order, all sidebands above 0.");
        }

        for (int n = 1; n <= orders; n++)
        {
            foreach (var side in new[] { highFrequency - (n * lowFrequency), highFrequency + (n * lowFrequency) })
            {
                Separate(side, lowFrequency, halfWidth);
                Separate(side, highFrequency, halfWidth);
            }
        }

        var high = Power(spectrum, highFrequency, halfWidth);
        if (high.IsZero)
        {
            throw new ArgumentException("The high tone has no power.", nameof(spectrum));
        }

        Expression? sum = null;
        for (int n = 1; n <= orders; n++)
        {
            var side = Amplitude(Power(spectrum, highFrequency - n * lowFrequency, halfWidth))
                + Amplitude(Power(spectrum, highFrequency + n * lowFrequency, halfWidth));
            var square = Expression.Pow(side, Expression.Constant(new Rational(2)));
            sum = sum is null ? square : sum + square;
        }

        return Expression.Sqrt(sum! / Expression.Constant(high));
    }

    /// <summary>The difference-frequency distortion from a power spectrum.</summary>
    public static Expression DifferenceFrequency(ExactPowerSpectrum spectrum, Rational firstFrequency, Rational secondFrequency, Rational halfWidth)
    {
        Distortion.Check(spectrum, halfWidth);
        var difference = Rational.Abs(secondFrequency - firstFrequency);
        if (!firstFrequency.IsPositive || !secondFrequency.IsPositive || difference <= halfWidth * 2)
        {
            throw new ArgumentOutOfRangeException(nameof(secondFrequency), secondFrequency, "Two distinct positive tones are needed.");
        }

        Separate(difference, firstFrequency, halfWidth);
        Separate(difference, secondFrequency, halfWidth);
        var first = Power(spectrum, firstFrequency, halfWidth);
        var second = Power(spectrum, secondFrequency, halfWidth);
        if (first.IsZero && second.IsZero)
        {
            throw new ArgumentException("The tones have no power.", nameof(spectrum));
        }

        return Amplitude(Power(spectrum, difference, halfWidth)) / (Amplitude(first) + Amplitude(second));
    }

    // a product band that reaches into the band of a tone would count the tone as distortion
    private static void Separate(Rational product, Rational tone, Rational halfWidth)
    {
        if (Rational.Abs(product - tone) <= halfWidth * 2)
        {
            throw new ArgumentException(
                $"The band of the product at {product} overlaps that of the tone at {tone}; choose other tones or a smaller half width.",
                nameof(halfWidth));
        }
    }

    private static Expression Amplitude(Rational meanSquare) => Expression.Sqrt(Expression.Constant(meanSquare));

    private static Rational Power(ExactPowerSpectrum spectrum, Rational frequency, Rational halfWidth) =>
        spectrum.BandMeanSquare(frequency - halfWidth, frequency + halfWidth);
}
