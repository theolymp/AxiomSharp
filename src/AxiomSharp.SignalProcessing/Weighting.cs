using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The frequency weightings of sound level measurement.</summary>
public enum FrequencyWeighting
{
    /// <summary>Flat (no weighting).</summary>
    Z,

    /// <summary>A-weighting (IEC 61672-1).</summary>
    A,

    /// <summary>B-weighting (historical, IEC 60651).</summary>
    B,

    /// <summary>C-weighting (IEC 61672-1).</summary>
    C,

    /// <summary>D-weighting for aircraft noise (historical, IEC 537).</summary>
    D,
}

/// <summary>
/// The frequency weightings A, B, C, D and Z: exact gain at a frequency, the analog transfer function, digital filters by the
/// bilinear transform and weighted spectra. Every weighting is normalised to exactly 0 dB at 1 kHz.
/// </summary>
/// <remarks>
/// The squared magnitude is a rational function of $f^2$, so the power gain relative to 1 kHz is an exact rational for a
/// rational frequency:
/// $$R_A(f)^2 = \frac{f_4^4 f^8}{(f^2+f_1^2)^2 (f^2+f_2^2)(f^2+f_3^2)(f^2+f_4^2)^2},\qquad R_C(f)^2 = \frac{f_4^4 f^4}{(f^2+f_1^2)^2 (f^2+f_4^2)^2},$$
/// $$R_B(f)^2 = \frac{f_4^4 f^6}{(f^2+f_1^2)^2 (f^2+f_5^2)(f^2+f_4^2)^2},\qquad R_D(f)^2 \propto \frac{f^2\,h(f)}{(f^2+282.7^2)(f^2+1160^2)}$$
/// with $f_1 = 20.598997$, $f_2 = 107.65265$, $f_3 = 737.86223$, $f_4 = 12194.217$, $f_5 = 158.48932$ Hz (about $10^{2.2}$) and
/// $h(f) = \frac{(1037918.48-f^2)^2 + 1039.6^2 f^2}{(9837328-f^2)^2 + 3424^2 f^2}$. The decimals are read as exact rationals.
/// The normalisation to 1 kHz replaces the rounded offsets (such as $+2.00$ dB for A) of the usual formulas.
/// </remarks>
public static class Weighting
{
    private const int MaxSampleRate = 10_000_000;

    private static readonly Rational F1 = Rational.Parse("20598997/1000000");
    private static readonly Rational F2 = new(10765265, 100000);
    private static readonly Rational F3 = new(73786223, 100000);
    private static readonly Rational F4 = new(12194217, 1000);
    private static readonly Rational F5 = new(15848932, 100000);

    // D-weighting: f0^2 and the linear coefficient of the two quadratics in Hz, and the two real poles
    private static readonly Rational DZeroSquare = new(103791848, 100);
    private static readonly Rational DZeroLinear = new(10396, 10);
    private static readonly Rational DPoleSquare = 9837328;
    private static readonly Rational DPoleLinear = 3424;
    private static readonly Rational DPole1 = new(2827, 10);
    private static readonly Rational DPole2 = 1160;

    private static readonly Rational Reference = 1000;

    /// <summary>The power gain $\lvert H(f)\rvert^2/\lvert H(1000)\rvert^2$ at the frequency $f \ge 0$ (Hz), exact.</summary>
    public static Rational PowerGain(FrequencyWeighting weighting, Rational frequency)
    {
        Check(weighting);
        if (frequency.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency must not be negative.");
        }

        return weighting == FrequencyWeighting.Z ? 1 : Square(weighting, frequency * frequency) / Square(weighting, Reference * Reference);
    }

    /// <summary>The gain in dB relative to 1 kHz; $-\infty$ at $f = 0$ (except for Z).</summary>
    public static Level Gain(FrequencyWeighting weighting, Rational frequency) => Levels.Power(PowerGain(weighting, frequency));

    /// <summary>The gain in dB to <paramref name="digits"/> decimals, <c>null</c> for $-\infty$.</summary>
    public static Rational? Gain(FrequencyWeighting weighting, Rational frequency, int digits) => Gain(weighting, frequency).Evaluate(digits);

    /// <summary>The exact gain in dB at a whole number of hertz (so that integer arguments stay exact).</summary>
    public static Level Gain(FrequencyWeighting weighting, int frequency) => Gain(weighting, (Rational)frequency);

    /// <summary>The gain in dB at a measured frequency in floating point.</summary>
    public static double Gain(FrequencyWeighting weighting, double frequency) => 10 * Math.Log10(PowerGain(weighting, frequency));

    /// <summary>
    /// The analog transfer function $H(s)$ of the weighting, normalised to $\lvert H(j\,2\pi\cdot1000)\rvert = 1$, with $\pi$ symbolic.
    /// For A this is $H(s) = K\,\frac{s^4}{(s+2\pi f_1)^2 (s+2\pi f_2)(s+2\pi f_3)(s+2\pi f_4)^2}$.
    /// </summary>
    public static Expression AnalogTransfer(FrequencyWeighting weighting, VariableExpression s)
    {
        Check(weighting);
        ArgumentNullException.ThrowIfNull(s);
        if (weighting == FrequencyWeighting.Z)
        {
            return Expression.Constant(Rational.One);
        }

        static Expression C(Rational r) => Expression.Constant(r);
        var w = 2 * Expression.Pi;
        Expression Factor(Rational f) => s + w * C(f);
        // 1 / R(1000): the factor that makes the gain 1 at 1 kHz
        var norm = Expression.Sqrt(C(1 / Square(weighting, Reference * Reference)));
        // the numerators carry (2 pi)^2 so that the powers of 2 pi cancel
        var high = Expression.Pow(w, C(2));
        var low = Expression.Pow(Factor(F1), C(2));
        var top = Expression.Pow(Factor(F4), C(2));
        return weighting switch
        {
            FrequencyWeighting.A => norm * high * Expression.Pow(s, C(4)) / (low * Factor(F2) * Factor(F3) * top),
            FrequencyWeighting.B => norm * high * Expression.Pow(s, C(3)) / (low * Factor(F5) * top),
            FrequencyWeighting.C => norm * high * Expression.Pow(s, C(2)) / (low * top),
            _ => norm * w * s * (Expression.Pow(s, C(2)) + w * C(DZeroLinear) * s + Expression.Pow(w, C(2)) * C(DZeroSquare))
                / (Factor(DPole1) * Factor(DPole2) * (Expression.Pow(s, C(2)) + w * C(DPoleLinear) * s + Expression.Pow(w, C(2)) * C(DPoleSquare))),
        };
    }

    /// <summary>
    /// The digital weighting filter for a sample rate by the bilinear transform $s = 2f_s\frac{1-z^{-1}}{1+z^{-1}}$ of the analog
    /// function, scaled to exactly 0 dB at 1 kHz up to the rounding of the coefficients (<paramref name="digits"/> decimals).
    /// </summary>
    /// <remarks>
    /// The bilinear transform compresses the frequency axis towards the Nyquist frequency, so the gain falls below the analog
    /// curve at high frequencies (for A at 48 kHz by about 0.04 dB at 4 kHz, 1.2 dB at 10 kHz and 6.4 dB at 16 kHz). No warping
    /// correction is applied; use a higher sample rate where this matters.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The sample rate is not above 2 kHz (1 kHz must be below Nyquist).</exception>
    public static DigitalFilter Digital(FrequencyWeighting weighting, Rational sampleRate, int digits = RationalMath.DefaultDigits)
    {
        Check(weighting);
        Precise.CheckDigits(digits);
        CheckRate(sampleRate);
        if (weighting == FrequencyWeighting.Z)
        {
            return DigitalFilter.Fir(1);
        }

        int work = digits + 4 * Precise.Magnitude(sampleRate) + 20;
        var pi = RationalMath.Pi(work);
        var k = 2 * sampleRate;
        Rational Omega(Rational f) => RationalMath.Round(2 * pi * f, work);
        Rational[] First(Rational f) => [k + Omega(f), Omega(f) - k];
        Rational[] Quadratic(Rational linear, Rational square)
        {
            var b = Omega(linear);
            var c = RationalMath.Round(4 * pi * pi * square, work);
            return [k * k + b * k + c, 2 * c - 2 * k * k, k * k - b * k + c];
        }

        Rational[] minus = [1, -1], plus = [1, 1];
        List<Rational[]> numerator, denominator;
        switch (weighting)
        {
            case FrequencyWeighting.A:
                numerator = [minus, minus, minus, minus, plus, plus];
                denominator = [First(F1), First(F1), First(F2), First(F3), First(F4), First(F4)];
                break;
            case FrequencyWeighting.B:
                numerator = [minus, minus, minus, plus, plus];
                denominator = [First(F1), First(F1), First(F5), First(F4), First(F4)];
                break;
            case FrequencyWeighting.C:
                numerator = [minus, minus, plus, plus];
                denominator = [First(F1), First(F1), First(F4), First(F4)];
                break;
            default:
                numerator = [minus, Quadratic(DZeroLinear, DZeroSquare), plus];
                denominator = [First(DPole1), First(DPole2), Quadratic(DPoleLinear, DPoleSquare)];
                break;
        }

        var num = numerator.Aggregate(new Rational[] { 1 }, (a, f) => Multiply(a, f, work));
        var den = denominator.Aggregate(new Rational[] { 1 }, (a, f) => Multiply(a, f, work));
        var turns = Reference / sampleRate;
        var z = new Cx(Precise.CosTurn(turns, work), -Precise.SinTurn(turns, work));
        var gain = At(num, z, work).Abs(work) / At(den, z, work).Abs(work);
        var a0 = den[0];
        return DigitalFilter.Unreduced(
            Polynomial.Of([.. num.Select(b => RationalMath.Round(b / a0 / gain, work))]),
            Polynomial.Of([.. den.Select(a => RationalMath.Round(a / a0, work))]));
    }

    /// <summary>
    /// Weights measured samples with a cascade of first- and second-order sections in floating point (the measured-data form of
    /// <see cref="Digital"/>, better conditioned than one high-order recursion).
    /// </summary>
    public static double[] Apply(FrequencyWeighting weighting, ReadOnlySpan<double> x, double sampleRate)
    {
        Check(weighting);
        if (!(sampleRate > 2000 && sampleRate <= MaxSampleRate))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be above 2 kHz.");
        }

        var y = x.ToArray();
        if (weighting == FrequencyWeighting.Z)
        {
            return y;
        }

        foreach (var section in Sections(weighting, sampleRate))
        {
            section.Run(y);
        }

        return y;
    }

    /// <summary>The spectrum with every bin multiplied by the power gain of the weighting.</summary>
    public static PowerSpectrum Weighted(this PowerSpectrum spectrum, FrequencyWeighting weighting)
    {
        ArgumentNullException.ThrowIfNull(spectrum);
        return new PowerSpectrum(spectrum.Frequency, [.. spectrum.Power.Select((p, i) => p * PowerGain(weighting, spectrum.Frequency[i]))]);
    }

    /// <summary>The spectrum with every bin multiplied by the exact power gain of the weighting.</summary>
    public static ExactPowerSpectrum Weighted(this ExactPowerSpectrum spectrum, FrequencyWeighting weighting)
    {
        ArgumentNullException.ThrowIfNull(spectrum);
        return new ExactPowerSpectrum(spectrum.Frequency,
            Sequence.Of([.. Enumerable.Range(0, spectrum.Power.Length).Select(i => spectrum.Power[i] * PowerGain(weighting, spectrum.Frequency[i]))]));
    }

    /// <summary>
    /// The weighted total level $10\log_{10}\big(\sum_k G(f_k) P_k\,\Delta f / u_0^2\big)$ of a spectrum, for example dB(A) re
    /// $20\,\mu$Pa with <paramref name="referenceMeanSquare"/> $= (2\cdot10^{-5})^2$.
    /// </summary>
    public static Level TotalLevel(this ExactPowerSpectrum spectrum, FrequencyWeighting weighting, Rational referenceMeanSquare)
    {
        CheckReference(referenceMeanSquare.IsPositive, nameof(referenceMeanSquare));
        return Levels.Power(spectrum.Weighted(weighting).BandMeanSquare() / referenceMeanSquare);
    }

    /// <summary>The weighted total level of a measured spectrum in dB (<see cref="double.NegativeInfinity"/> for silence).</summary>
    public static double TotalLevel(this PowerSpectrum spectrum, FrequencyWeighting weighting, double referenceMeanSquare)
    {
        CheckReference(referenceMeanSquare > 0, nameof(referenceMeanSquare));
        return 10 * Math.Log10(spectrum.Weighted(weighting).BandMeanSquare() / referenceMeanSquare);
    }

    private static void CheckReference(bool positive, string name)
    {
        if (!positive)
        {
            throw new ArgumentOutOfRangeException(name, "The reference must be positive.");
        }
    }

    private static double PowerGain(FrequencyWeighting weighting, double frequency)
    {
        Check(weighting);
        if (!(frequency >= 0 && double.IsFinite(frequency)))
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency must be finite and not negative.");
        }

        return weighting == FrequencyWeighting.Z ? 1 : Square(weighting, frequency * frequency) / Square(weighting, 1e6);
    }

    // |H(f)|^2 up to a constant, as a function of x = f^2
    private static Rational Square(FrequencyWeighting weighting, Rational x)
    {
        var a = x + F1 * F1;
        var d = x + F4 * F4;
        return weighting switch
        {
            FrequencyWeighting.A => x * x * x * x / (a * a * (x + F2 * F2) * (x + F3 * F3) * d * d),
            FrequencyWeighting.B => x * x * x / (a * a * (x + F5 * F5) * d * d),
            FrequencyWeighting.C => x * x / (a * a * d * d),
            _ => x * ((DZeroSquare - x) * (DZeroSquare - x) + DZeroLinear * DZeroLinear * x)
                / ((x + DPole1 * DPole1) * (x + DPole2 * DPole2) * ((DPoleSquare - x) * (DPoleSquare - x) + DPoleLinear * DPoleLinear * x)),
        };
    }

    private static double Square(FrequencyWeighting weighting, double x)
    {
        double f1 = F1.ToDouble(), f4 = F4.ToDouble();
        double a = x + f1 * f1, d = x + f4 * f4;
        switch (weighting)
        {
            case FrequencyWeighting.A:
                double f2 = F2.ToDouble(), f3 = F3.ToDouble();
                return x / a * (x / a) * (x / (x + f2 * f2)) * (x / (x + f3 * f3)) / (d * d);
            case FrequencyWeighting.B:
                double f5 = F5.ToDouble();
                return x / a * (x / a) * (x / (x + f5 * f5)) / (d * d);
            case FrequencyWeighting.C:
                return x / a * (x / a) / (d * d);
            default:
                double z = DZeroSquare.ToDouble(), zl = DZeroLinear.ToDouble(), p = DPoleSquare.ToDouble(), pl = DPoleLinear.ToDouble();
                double p1 = DPole1.ToDouble(), p2 = DPole2.ToDouble();
                return x * ((z - x) * (z - x) + zl * zl * x) / ((x + p1 * p1) * (x + p2 * p2) * ((p - x) * (p - x) + pl * pl * x));
        }
    }

    private static List<Section> Sections(FrequencyWeighting weighting, double fs)
    {
        double k = 2 * fs;
        double W(Rational f) => 2 * Math.PI * f.ToDouble();
        // s/(s+w) or 1/(s+w) pairs; each section is (b0 + b1 z^-1 + b2 z^-2)/(1 + a1 z^-1 + a2 z^-2)
        Section HighPass(double w) => new(k / (k + w), -k / (k + w), 0, (w - k) / (k + w), 0);
        Section LowPass(double w) => new(w / (k + w), w / (k + w), 0, (w - k) / (k + w), 0);
        var sections = new List<Section>();
        switch (weighting)
        {
            case FrequencyWeighting.A:
                sections.AddRange([HighPass(W(F1)), HighPass(W(F1)), HighPass(W(F2)), HighPass(W(F3)), LowPass(W(F4)), LowPass(W(F4))]);
                break;
            case FrequencyWeighting.B:
                sections.AddRange([HighPass(W(F1)), HighPass(W(F1)), HighPass(W(F5)), LowPass(W(F4)), LowPass(W(F4))]);
                break;
            case FrequencyWeighting.C:
                sections.AddRange([HighPass(W(F1)), HighPass(W(F1)), LowPass(W(F4)), LowPass(W(F4))]);
                break;
            default:
                double p = 2 * Math.PI * DPole1.ToDouble(), q = 2 * Math.PI * DPole2.ToDouble();
                double zb = W(DZeroLinear), zc = 4 * Math.PI * Math.PI * DZeroSquare.ToDouble();
                double pb = W(DPoleLinear), pc = 4 * Math.PI * Math.PI * DPoleSquare.ToDouble();
                double a0 = k * k + pb * k + pc;
                sections.Add(HighPass(p));
                sections.Add(LowPass(q));
                sections.Add(new((k * k + zb * k + zc) / a0, 2 * (zc - k * k) / a0, (k * k - zb * k + zc) / a0,
                    2 * (pc - k * k) / a0, (k * k - pb * k + pc) / a0));
                break;
        }

        // scale to gain 1 at 1 kHz
        var z = Complex.FromPolarCoordinates(1, -2 * Math.PI * 1000 / fs);
        double gain = sections.Aggregate(1.0, (g, s) => g * ((s.B0 + s.B1 * z + s.B2 * z * z) / (1 + s.A1 * z + s.A2 * z * z)).Magnitude);
        sections[0] = sections[0] with { B0 = sections[0].B0 / gain, B1 = sections[0].B1 / gain, B2 = sections[0].B2 / gain };
        return sections;
    }

    private static Rational[] Multiply(Rational[] a, Rational[] b, int digits)
    {
        var r = new Rational[a.Length + b.Length - 1];
        Array.Fill(r, Rational.Zero);
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                r[i + j] += a[i] * b[j];
            }
        }

        return [.. r.Select(c => RationalMath.Round(c, digits))];
    }

    private static Cx At(Rational[] p, Cx z, int digits)
    {
        var sum = Cx.Of(0);
        for (int i = p.Length - 1; i >= 0; i--)
        {
            sum = (sum * z + Cx.Of(p[i])).Round(digits);
        }

        return sum;
    }

    private static void Check(FrequencyWeighting weighting)
    {
        if (weighting is < FrequencyWeighting.Z or > FrequencyWeighting.D)
        {
            throw new ArgumentOutOfRangeException(nameof(weighting), weighting, "Unknown weighting.");
        }
    }

    private static void CheckRate(Rational sampleRate)
    {
        if (!(sampleRate > 2000 && sampleRate <= MaxSampleRate))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be above 2 kHz.");
        }
    }
}

// one second-order section of a floating-point cascade
internal readonly record struct Section(double B0, double B1, double B2, double A1, double A2)
{
    // direct form II transposed, zero initial state, in place
    public void Run(Span<double> x)
    {
        double s1 = 0, s2 = 0;
        for (int n = 0; n < x.Length; n++)
        {
            x[n] = Step(x[n], ref s1, ref s2);
        }
    }

    // one sample with the state of the caller, for streams
    public double Step(double input, ref double s1, ref double s2)
    {
        double y = B0 * input + s1;
        s1 = B1 * input - A1 * y + s2;
        s2 = B2 * input - A2 * y;
        return y;
    }
}
