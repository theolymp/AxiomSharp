using AxiomSharp.Units.Core;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// A time given with its unit, read once as exact seconds. Parameters of this type take a <see cref="Duration{TNumber}"/>
/// (<c>5.Milliseconds()</c>) or a <see cref="Quantity"/> of time and no plain number; a <see cref="double"/> is read with 15
/// significant digits.
/// </summary>
public readonly struct DurationValue : IEquatable<DurationValue>
{
    private readonly Rational? _seconds;

    private DurationValue(Rational seconds) => _seconds = seconds;

    /// <summary>The time in seconds.</summary>
    /// <exception cref="InvalidOperationException">The value is not given (<c>default</c>).</exception>
    public Rational Seconds => _seconds ?? throw new InvalidOperationException("No time is given.");

    /// <summary>From a duration.</summary>
    public static implicit operator DurationValue(Duration<double> value) => new(SiReading.Binary(value.AsBaseUnit()));

    /// <summary>From an exact duration.</summary>
    public static implicit operator DurationValue(Duration<Rational> value) => new(value.AsBaseUnit());

    /// <summary>From a decimal duration.</summary>
    public static implicit operator DurationValue(Duration<decimal> value) => new(Rational.FromDecimal(value.AsBaseUnit()));

    /// <summary>From a quantity of time.</summary>
    /// <exception cref="ArgumentException">The quantity is not a time.</exception>
    public static implicit operator DurationValue(Quantity value) => new(Duration<Rational>.FromQuantity(value).AsBaseUnit());

    /// <inheritdoc/>
    public bool Equals(DurationValue other) => _seconds.Equals(other._seconds);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DurationValue other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _seconds.GetHashCode();

    /// <summary>Whether both are the same value.</summary>
    public static bool operator ==(DurationValue left, DurationValue right) => left.Equals(right);

    /// <summary>Whether the values differ.</summary>
    public static bool operator !=(DurationValue left, DurationValue right) => !left.Equals(right);
}

/// <summary>
/// A frequency given with its unit, read once as exact hertz. Parameters of this type take a <see cref="Frequency{TNumber}"/>
/// (<c>440.Hertz()</c>) or a <see cref="Quantity"/> in Hz and no plain number. An angular frequency does not fit: its value
/// divided by $2\pi$ is not rational.
/// </summary>
public readonly struct HertzValue : IEquatable<HertzValue>
{
    private readonly Rational? _hertz;

    private HertzValue(Rational hertz) => _hertz = hertz;

    /// <summary>The frequency in Hz.</summary>
    /// <exception cref="InvalidOperationException">The value is not given (<c>default</c>).</exception>
    public Rational Hertz => _hertz ?? throw new InvalidOperationException("No frequency is given.");

    /// <summary>From a frequency.</summary>
    public static implicit operator HertzValue(Frequency<double> value) => new(SiReading.Binary(value.AsBaseUnit()));

    /// <summary>From an exact frequency.</summary>
    public static implicit operator HertzValue(Frequency<Rational> value) => new(value.AsBaseUnit());

    /// <summary>From a decimal frequency.</summary>
    public static implicit operator HertzValue(Frequency<decimal> value) => new(Rational.FromDecimal(value.AsBaseUnit()));

    /// <summary>From a quantity in Hz.</summary>
    /// <exception cref="ArgumentException">The quantity is not a frequency, or it is an angular frequency.</exception>
    public static implicit operator HertzValue(Quantity value) => new(Frequency<Rational>.FromQuantity(value).AsBaseUnit());

    /// <inheritdoc/>
    public bool Equals(HertzValue other) => _hertz.Equals(other._hertz);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is HertzValue other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _hertz.GetHashCode();

    /// <summary>Whether both are the same value.</summary>
    public static bool operator ==(HertzValue left, HertzValue right) => left.Equals(right);

    /// <summary>Whether the values differ.</summary>
    public static bool operator !=(HertzValue left, HertzValue right) => !left.Equals(right);
}

/// <summary>
/// A sample rate, as a number of frames per second or as a frequency (<c>48.Kilohertz()</c>). It is the type of the sample
/// rate in overloads whose other parameters carry units.
/// </summary>
public readonly struct SamplingRate : IEquatable<SamplingRate>
{
    private readonly Rational? _hertz;

    private SamplingRate(Rational hertz) => _hertz = hertz;

    /// <summary>Frames per second.</summary>
    /// <exception cref="InvalidOperationException">The value is not given (<c>default</c>).</exception>
    public Rational Hertz => _hertz ?? throw new InvalidOperationException("No sample rate is given.");

    /// <summary>Frames per second.</summary>
    public static implicit operator SamplingRate(int value) => new(value);

    /// <summary>Frames per second.</summary>
    public static implicit operator SamplingRate(long value) => new(value);

    /// <summary>Frames per second.</summary>
    public static implicit operator SamplingRate(Rational value) => new(value);

    /// <summary>From a frequency.</summary>
    public static implicit operator SamplingRate(Frequency<double> value) => new(((HertzValue)value).Hertz);

    /// <summary>From an exact frequency.</summary>
    public static implicit operator SamplingRate(Frequency<Rational> value) => new(value.AsBaseUnit());

    /// <summary>From a decimal frequency.</summary>
    public static implicit operator SamplingRate(Frequency<decimal> value) => new(((HertzValue)value).Hertz);

    /// <summary>From a quantity in Hz.</summary>
    public static implicit operator SamplingRate(Quantity value) => new(((HertzValue)value).Hertz);

    /// <inheritdoc/>
    public bool Equals(SamplingRate other) => _hertz.Equals(other._hertz);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SamplingRate other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _hertz.GetHashCode();

    /// <summary>Whether both are the same value.</summary>
    public static bool operator ==(SamplingRate left, SamplingRate right) => left.Equals(right);

    /// <summary>Whether the values differ.</summary>
    public static bool operator !=(SamplingRate left, SamplingRate right) => !left.Equals(right);
}

/// <summary>
/// An angular frequency given with its unit, read once as exact radians per second, for exact methods that take $\omega$. A
/// frequency in Hz does not fit: $2\pi f$ is not rational.
/// </summary>
public readonly struct AngularValue : IEquatable<AngularValue>
{
    private readonly Rational? _omega;

    private AngularValue(Rational omega) => _omega = omega;

    /// <summary>The angular frequency in rad/s.</summary>
    /// <exception cref="InvalidOperationException">The value is not given (<c>default</c>).</exception>
    public Rational RadiansPerSecond => _omega ?? throw new InvalidOperationException("No angular frequency is given.");

    /// <summary>From an angular frequency.</summary>
    public static implicit operator AngularValue(AngularFrequency<double> value) => new(SiReading.Binary(value.AsBaseUnit()));

    /// <summary>From an exact angular frequency.</summary>
    public static implicit operator AngularValue(AngularFrequency<Rational> value) => new(value.AsBaseUnit());

    /// <summary>From a decimal angular frequency.</summary>
    public static implicit operator AngularValue(AngularFrequency<decimal> value) => new(Rational.FromDecimal(value.AsBaseUnit()));

    /// <summary>From a quantity in rad/s.</summary>
    /// <exception cref="ArgumentException">The quantity is not an angular frequency.</exception>
    public static implicit operator AngularValue(Quantity value) => new(AngularFrequency<Rational>.FromQuantity(value).AsBaseUnit());

    /// <inheritdoc/>
    public bool Equals(AngularValue other) => _omega.Equals(other._omega);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is AngularValue other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _omega.GetHashCode();

    /// <summary>Whether both are the same value.</summary>
    public static bool operator ==(AngularValue left, AngularValue right) => left.Equals(right);

    /// <summary>Whether the values differ.</summary>
    public static bool operator !=(AngularValue left, AngularValue right) => !left.Equals(right);
}
