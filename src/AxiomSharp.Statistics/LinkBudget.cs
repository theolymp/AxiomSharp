using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Statistics;

/// <summary>A ratio of two powers, as a gain (above $1$) or a loss (below $1$).</summary>
public readonly struct PowerRatio
{
    private readonly Expression? _value;

    private PowerRatio(Expression value) => _value = value;

    /// <summary>The linear ratio; the default value is the ratio $1$.</summary>
    public Expression Value => _value ?? Expression.Constant(1);

    /// <summary>A ratio given in decibels: $10^{x/10}$. A loss has a negative value.</summary>
    public static PowerRatio Decibels(Rational decibels) => new(Expression.Pow(Expression.Constant(10), Expression.Constant(decibels / 10)).Simplify());

    /// <summary>A linear ratio.</summary>
    public static PowerRatio Linear(Rational ratio) => ratio.IsPositive
        ? new PowerRatio(Expression.Constant(ratio))
        : throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "A power ratio is positive.");

    /// <summary>Two stages one after the other.</summary>
    public static PowerRatio operator *(PowerRatio first, PowerRatio second) => new((first.Value * second.Value).Simplify());

    /// <inheritdoc/>
    public override string ToString() => Value.ToString()!;
}

/// <summary>
/// A radio or cable link: received power $P_r=P_t\,G$, thermal noise power $N=k_BTB$ and from them the signal-to-noise
/// ratio, $E_b/N_0=\frac{P_r}{N}\cdot\frac{B}{R}$ and the capacity $B\log_2(1+P_r/N)$. All results are exact
/// expressions in SI units.
/// </summary>
public sealed class LinkBudget
{
    private LinkBudget(Rational transmit, Rational bandwidth, Rational temperature, PowerRatio gain)
    {
        TransmitPower = transmit;
        Bandwidth = bandwidth;
        NoiseTemperature = temperature;
        Gain = gain;
    }

    /// <summary>The transmitted power in watts.</summary>
    public Rational TransmitPower { get; }

    /// <summary>The noise bandwidth in hertz.</summary>
    public Rational Bandwidth { get; }

    /// <summary>The noise temperature in kelvin.</summary>
    public Rational NoiseTemperature { get; }

    /// <summary>The product of all gains and losses.</summary>
    public PowerRatio Gain { get; }

    /// <summary>
    /// A link: <c>LinkBudget.Of(2.Watts(), 1.Megahertz(), 290.Kelvin(), PowerRatio.Decibels(-110))</c>.
    /// Plain numbers are watts, hertz and kelvin.
    /// </summary>
    public static LinkBudget Of(Si<Power> transmit, Si<Frequency> bandwidth, Si<Temperature> noiseTemperature, params ReadOnlySpan<PowerRatio> gains)
    {
        var gain = default(PowerRatio);
        foreach (var g in gains)
        {
            gain *= g;
        }

        return new LinkBudget(
            Quantities.Positive(transmit, nameof(transmit)),
            Quantities.Positive(bandwidth, nameof(bandwidth)),
            Quantities.Positive(noiseTemperature, nameof(noiseTemperature)),
            gain);
    }

    /// <summary>The received power in watts.</summary>
    public Expression ReceivedPower => (Expression.Constant(TransmitPower) * Gain.Value).Simplify();

    /// <summary>The noise power $k_BTB$ in watts (exact: the Boltzmann constant is a defined number).</summary>
    public Rational NoisePower => PhysicalConstants.Boltzmann * NoiseTemperature * Bandwidth;

    /// <summary>The ratio of received power to noise power.</summary>
    public Expression SignalToNoiseRatio => (Expression.Constant(TransmitPower / NoisePower) * Gain.Value).Simplify();

    /// <summary>$E_b/N_0$ at a bit rate in bit/s (given as a frequency).</summary>
    public SignalToNoise PerBit(Si<Frequency> bitRate) => SignalToNoise.FromExpression(
        (SignalToNoiseRatio * Expression.Constant(Bandwidth / Quantities.Positive(bitRate, nameof(bitRate)))).Simplify(), true);

    /// <summary>The capacity $B\log_2(1+P_r/N)$ of the Gaussian channel in bit/s.</summary>
    public Expression Capacity => (Expression.Constant(Bandwidth) * Fn.Ln(1 + SignalToNoiseRatio) / Fn.Ln(Expression.Constant(2))).Simplify();

    /// <inheritdoc/>
    public override string ToString() => $"{TransmitPower} W, gain {Gain}, {Bandwidth} Hz, {NoiseTemperature} K";
}

internal static class Quantities
{
    internal static Rational Number<TKind>(Si<TKind> value, string name) where TKind : ISiKind
    {
        var expression = value.ValueOrNull ?? throw new ArgumentException($"No {TKind.Name} was given.", name);
        return expression.Evaluate(EvaluationContext.Empty.WithDigits(40));
    }

    internal static Rational Positive<TKind>(Si<TKind> value, string name) where TKind : ISiKind
    {
        var number = Number(value, name);
        return number.IsPositive ? number : throw new ArgumentOutOfRangeException(name, number, $"A {TKind.Name} here is positive.");
    }
}

public static partial class ChannelCapacity
{
    /// <summary>
    /// The capacity $\tfrac12\log_2(1+S/N)$ in bits per real use of the channel that adds Gaussian noise of variance $N$
    /// to a signal of mean square at most $S$.
    /// </summary>
    public static Expression Gaussian(Rational signalToNoise)
    {
        if (signalToNoise.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(signalToNoise), signalToNoise, "A signal-to-noise ratio is not negative.");
        }

        return signalToNoise.IsZero
            ? Expression.Constant(0)
            : (Fn.Ln(Expression.Constant(1 + signalToNoise)) / (2 * Fn.Ln(Expression.Constant(2)))).Simplify();
    }

    /// <summary>The capacity $B\log_2(1+S/N)$ in bit/s of a band of width $B$ with Gaussian noise of power $N$.</summary>
    public static Expression Gaussian(Si<Frequency> bandwidth, Si<Power> signal, Si<Power> noise)
    {
        var b = Quantities.Positive(bandwidth, nameof(bandwidth));
        var ratio = Quantities.Positive(signal, nameof(signal)) / Quantities.Positive(noise, nameof(noise));
        return (Expression.Constant(b) * Fn.Ln(Expression.Constant(1 + ratio)) / Fn.Ln(Expression.Constant(2))).Simplify();
    }
}
