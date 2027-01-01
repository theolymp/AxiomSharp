using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The response shape of a band of a parametric equaliser.</summary>
public enum EqualizerShape
{
    /// <summary>A bell: gain $G$ dB at the frequency, 0 dB far away from it.</summary>
    Peaking,

    /// <summary>Gain $G$ dB below the frequency, 0 dB above, $G/2$ dB at the frequency.</summary>
    LowShelf,

    /// <summary>Gain $G$ dB above the frequency, 0 dB below, $G/2$ dB at the frequency.</summary>
    HighShelf,

    /// <summary>Second-order low-pass; the magnitude at the frequency is $Q$.</summary>
    LowPass,

    /// <summary>Second-order high-pass; the magnitude at the frequency is $Q$.</summary>
    HighPass,

    /// <summary>Band-pass with magnitude 1 at the frequency.</summary>
    BandPass,

    /// <summary>A zero at the frequency, 0 dB far away from it.</summary>
    Notch,

    /// <summary>Magnitude 1 everywhere, phase $\pm180^\circ$ at the frequency.</summary>
    AllPass,
}

/// <summary>
/// One second-order band of a parametric equaliser: the analog prototype with exact parameters and its digital biquad by the
/// bilinear transform with the frequency pre-warped, so that the digital response at $f_0$ equals the analog one.
/// </summary>
/// <remarks>
/// With $p = s/(2\pi f_0)$, $A = 10^{G/40}$ and $D(p) = p^2 + p/Q + 1$ the prototypes are: peaking $(p^2 + pA/Q + 1)/(p^2 + p/(AQ) + 1)$,
/// low shelf $A\,(p^2 + \sqrt A\,p/Q + A)/(A p^2 + \sqrt A\,p/Q + 1)$, high shelf $A\,(A p^2 + \sqrt A\,p/Q + 1)/(p^2 + \sqrt A\,p/Q + A)$,
/// low-pass $1/D$, high-pass $p^2/D$, band-pass $(p/Q)/D$, notch $(p^2+1)/D$, all-pass $(p^2 - p/Q + 1)/D$.
/// Parameters may contain letters for the analog function; the requirements on them are listed in <see cref="Requirements"/>.
/// </remarks>
public sealed class EqualizerBand
{
    private const int MaxGain = 200;

    private EqualizerBand(EqualizerShape shape, Expression frequency, Expression gainDb, Expression q)
    {
        var requirements = new List<string>();
        Shape = shape;
        Frequency = AnalogPrototype.Positive(frequency, nameof(frequency), requirements);
        Q = AnalogPrototype.Positive(q, nameof(q), requirements);
        ArgumentNullException.ThrowIfNull(gainDb);
        if (gainDb.GetVariables().IsEmpty && Rational.Abs(gainDb.Evaluate(40)) > MaxGain)
        {
            throw new ArgumentOutOfRangeException(nameof(gainDb), $"The gain is limited to ±{MaxGain} dB.");
        }

        GainDb = gainDb;
        Requirements = requirements;
    }

    /// <summary>The response shape.</summary>
    public EqualizerShape Shape { get; }

    /// <summary>The frequency $f_0$ in the unit of the sample rate (Hz).</summary>
    public Expression Frequency { get; }

    /// <summary>The gain $G$ in dB (0 for the shapes without gain).</summary>
    public Expression GainDb { get; }

    /// <summary>The quality factor $Q$.</summary>
    public Expression Q { get; }

    /// <summary>The conditions on the letters in the parameters.</summary>
    public IReadOnlyList<string> Requirements { get; }

    /// <summary>A peaking band. With $Q$ from <see cref="QFromOctaves"/> the bandwidth is measured between the points of $G/2$ dB.</summary>
    /// <example><code>EqualizerBand.Peaking(1000, 6, 2).Digital(48000, 30)</code></example>
    public static EqualizerBand Peaking(Expression frequency, Expression gainDb, Expression q) =>
        new(EqualizerShape.Peaking, frequency, gainDb, q);

    /// <summary>A low shelf; without <paramref name="q"/> it has $Q = 1/\sqrt2$ (maximally steep without overshoot).</summary>
    public static EqualizerBand LowShelf(Expression frequency, Expression gainDb, Expression? q = null) =>
        new(EqualizerShape.LowShelf, frequency, gainDb, q ?? ButterworthQ);

    /// <summary>A high shelf; without <paramref name="q"/> it has $Q = 1/\sqrt2$.</summary>
    public static EqualizerBand HighShelf(Expression frequency, Expression gainDb, Expression? q = null) =>
        new(EqualizerShape.HighShelf, frequency, gainDb, q ?? ButterworthQ);

    /// <summary>A second-order low-pass; without <paramref name="q"/> the Butterworth one.</summary>
    public static EqualizerBand LowPass(Expression frequency, Expression? q = null) =>
        new(EqualizerShape.LowPass, frequency, AnalogPrototype.Zero, q ?? ButterworthQ);

    /// <summary>A second-order high-pass; without <paramref name="q"/> the Butterworth one.</summary>
    public static EqualizerBand HighPass(Expression frequency, Expression? q = null) =>
        new(EqualizerShape.HighPass, frequency, AnalogPrototype.Zero, q ?? ButterworthQ);

    /// <summary>A band-pass with peak magnitude 1.</summary>
    public static EqualizerBand BandPass(Expression frequency, Expression q) =>
        new(EqualizerShape.BandPass, frequency, AnalogPrototype.Zero, q);

    /// <summary>A notch.</summary>
    public static EqualizerBand Notch(Expression frequency, Expression q) =>
        new(EqualizerShape.Notch, frequency, AnalogPrototype.Zero, q);

    /// <summary>A second-order all-pass.</summary>
    public static EqualizerBand AllPass(Expression frequency, Expression q) =>
        new(EqualizerShape.AllPass, frequency, AnalogPrototype.Zero, q);

    /// <summary>
    /// $Q = 2^{N/2}/(2^N - 1)$ of a bandwidth of $N$ octaves: the edges $f_1 &lt; f_2$ with $|p - 1/p| = 1/Q$ satisfy
    /// $f_1 f_2 = f_0^2$ and $f_2/f_1 = 2^N$. This is the analog definition; near half the sample rate the digital bandwidth is narrower.
    /// </summary>
    public static Expression QFromOctaves(Expression octaves)
    {
        var requirements = new List<string>();
        AnalogPrototype.Positive(octaves, nameof(octaves), requirements);
        var two = Expression.Constant(new Rational(2));
        return Expression.Sqrt(Expression.Pow(two, octaves)) / (Expression.Pow(two, octaves) - 1);
    }

    private static Expression ButterworthQ => Expression.Sqrt(Expression.Constant(new Rational(1, 2)));

    /// <summary>
    /// The exact magnitude $|H|$ at $f_0$, analog and digital alike (proof: <see cref="Equalizer.ProveCentreGain"/>): $10^{G/20}$ (peaking), $10^{G/40}$ (shelves), $Q$ (low- and
    /// high-pass), 1 (band-pass, all-pass), 0 (notch).
    /// </summary>
    public Expression CentreGain => Shape switch
    {
        EqualizerShape.Peaking => Power(GainDb / 20),
        EqualizerShape.LowShelf or EqualizerShape.HighShelf => Power(GainDb / 40),
        EqualizerShape.LowPass or EqualizerShape.HighPass => Q,
        EqualizerShape.Notch => AnalogPrototype.Zero,
        _ => AnalogPrototype.One,
    };

    private static Expression Power(Expression exponent) => Expression.Pow(Expression.Constant(new Rational(10)), exponent);

    internal AnalogPrototype Prototype()
    {
        var a = Power(GainDb / 40);
        return Coefficients(Shape, a, Expression.Sqrt(a), Q);
    }

    // A = 10^(G/40), root = sqrt(A); kept apart so that the identities at p = j can be checked with rational root and Q
    internal static AnalogPrototype Coefficients(EqualizerShape shape, Expression a, Expression root, Expression q)
    {
        var (zero, one) = (AnalogPrototype.Zero, AnalogPrototype.One);
        Expression[] plain = [one, one / q, one];
        return shape switch
        {
            EqualizerShape.Peaking => new([one, a / q, one], [one, one / (a * q), one]),
            EqualizerShape.LowShelf => new([a * a, a * root / q, a], [one, root / q, a]),
            EqualizerShape.HighShelf => new([a, a * root / q, a * a], [a, root / q, one]),
            EqualizerShape.LowPass => new([one, zero, zero], plain),
            EqualizerShape.HighPass => new([zero, zero, one], plain),
            EqualizerShape.BandPass => new([zero, one / q, zero], plain),
            EqualizerShape.Notch => new([one, zero, one], plain),
            EqualizerShape.AllPass => new([one, -(one / q), one], plain),
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
    }

    /// <summary>The analog transfer function $H(s)$ with $\pi$ symbolic.</summary>
    public Expression AnalogTransfer(VariableExpression s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return Prototype().Transfer(s, Frequency);
    }

    /// <summary>
    /// The exact biquad at a sample rate: the bilinear transform with $p = \frac{1}{K}\frac{1 - z^{-1}}{1 + z^{-1}}$,
    /// $K = \tan(\pi f_0/f_s)$, as expressions.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The frequency is not below half the sample rate.</exception>
    public FilterSections Digital(Rational sampleRate) =>
        new(AnalogPrototype.One, [Prototype().Bilinear(AnalogPrototype.Prewarp(Frequency, sampleRate))])
        {
            Requirements = AnalogPrototype.Below(Frequency, sampleRate, Requirements),
        };

    /// <summary>The biquad with coefficients rounded to at least <paramref name="digits"/> decimals ($a_0 = 1$), more where small values need it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500, or the frequency not below half the sample rate.</exception>
    /// <exception cref="KeyNotFoundException">A parameter still contains a letter.</exception>
    public DigitalFilter Digital(Rational sampleRate, int digits)
    {
        Precise.CheckDigits(digits);
        return AnalogPrototype.ToFilter([(Prototype(), AnalogPrototype.Prewarp(Frequency, sampleRate))], 1, digits);
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Shape} f={Frequency} G={ExpressionText.Factor(GainDb)} dB Q={Q}";
}

/// <summary>Cascades of equaliser bands.</summary>
public static class Equalizer
{
    /// <summary>The largest number of bands in a cascade (two orders per band, up to <see cref="DigitalFilter.MaxOrder"/>).</summary>
    public const int MaxBands = DigitalFilter.MaxOrder / 2;

    /// <summary>The analog transfer function of the bands in series.</summary>
    public static Expression AnalogTransfer(ReadOnlySpan<EqualizerBand> bands, VariableExpression s)
    {
        Check(bands);
        var h = bands[0].AnalogTransfer(s);
        for (int i = 1; i < bands.Length; i++)
        {
            h *= bands[i].AnalogTransfer(s);
        }

        return h;
    }

    /// <summary>The exact biquads of the bands in series.</summary>
    public static FilterSections Digital(ReadOnlySpan<EqualizerBand> bands, Rational sampleRate)
    {
        Check(bands);
        var sections = new List<FilterSection>(bands.Length);
        var requirements = new List<string>();
        foreach (var band in bands)
        {
            var digital = band.Digital(sampleRate);
            sections.AddRange(digital.Sections);
            requirements.AddRange(digital.Requirements);
        }

        return new FilterSections(AnalogPrototype.One, sections) { Requirements = [.. requirements.Distinct()] };
    }

    /// <summary>The bands in series as one filter with coefficients rounded to at least <paramref name="digits"/> decimals (more for small values).</summary>
    public static DigitalFilter Digital(ReadOnlySpan<EqualizerBand> bands, Rational sampleRate, int digits)
    {
        Check(bands);
        Precise.CheckDigits(digits);
        var sections = new List<(AnalogPrototype, Expression)>(bands.Length);
        foreach (var band in bands)
        {
            sections.Add((band.Prototype(), AnalogPrototype.Prewarp(band.Frequency, sampleRate)));
        }

        return AnalogPrototype.ToFilter(sections, 1, digits);
    }

    /// <summary>
    /// Proves <see cref="EqualizerBand.CentreGain"/> for every gain and $Q$: the identity
    /// $|N(j)|^2 = |H_0|^2\,|D(j)|^2$ is a polynomial in $\sqrt A$ (degree at most 12) and $1/Q$ (degree at most 2), and it is checked
    /// in exact arithmetic on a grid with more points than that in each variable.
    /// </summary>
    public static bool ProveCentreGain(EqualizerShape shape)
    {
        static Expression C(Rational r) => Expression.Constant(r);
        for (int root = 1; root <= 13; root++)
        {
            for (int q = 1; q <= 3; q++)
            {
                Rational a = root * root;
                var prototype = EqualizerBand.Coefficients(shape, C(a), C(root), C(q));
                var n = prototype.Numerator.Select(e => e.Evaluate()).ToArray();
                var d = prototype.Denominator.Select(e => e.Evaluate()).ToArray();
                Rational gainSquared = shape switch
                {
                    EqualizerShape.Peaking => a * a * a * a,
                    EqualizerShape.LowShelf or EqualizerShape.HighShelf => a * a,
                    EqualizerShape.LowPass or EqualizerShape.HighPass => q * q,
                    EqualizerShape.Notch => 0,
                    _ => 1,
                };
                Rational Square(Rational[] c) => (c[0] - c[2]) * (c[0] - c[2]) + c[1] * c[1];
                if (Square(n) != gainSquared * Square(d))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void Check(ReadOnlySpan<EqualizerBand> bands)
    {
        if (bands.Length is < 1 or > MaxBands)
        {
            throw new ArgumentException($"A cascade has 1 to {MaxBands} bands.", nameof(bands));
        }

        foreach (var band in bands)
        {
            ArgumentNullException.ThrowIfNull(band, nameof(bands));
        }
    }
}
