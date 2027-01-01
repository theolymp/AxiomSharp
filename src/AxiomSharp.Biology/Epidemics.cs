using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology;

/// <summary>
/// Rates per second from times and counts: <c>Rates.Once(4.Days())</c> is the recovery rate of a mean infectious period of four
/// days.
/// </summary>
public static class Rates
{
    /// <summary>Once in the given mean time: $1/T$.</summary>
    public static Si<Frequency> Once(Si<Duration> meanTime) => Per(1, meanTime);

    /// <summary>A number of times in the given time: $n/T$.</summary>
    public static Si<Frequency> Per(Rational count, Si<Duration> time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, Rational.Zero);
        return BiologyMath.Normal(BiologyMath.N(count) / BiologyMath.Positive(time.Value, nameof(time), "A time"));
    }

    /// <summary>A rate constant of second order given in $\mathrm{L/(mol\,s)}$.</summary>
    public static Si<AssociationRate> PerMolarSecond(Expression value)
        => BiologyMath.Normal(BiologyMath.NotNegative(value, nameof(value), "A rate constant") / 1000);
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a rate constant of second order, in $\mathrm{m^3/(mol\,s)}$.</summary>
public sealed class AssociationRate : ISiKind
{
    private AssociationRate() { }

    static AxiomSharp.Units.Core.Dimensions ISiKind.Dimensions
        => AxiomSharp.Units.Core.Dimensions.LengthDimension * AxiomSharp.Units.Core.Dimensions.LengthDimension * AxiomSharp.Units.Core.Dimensions.LengthDimension
           / (AxiomSharp.Units.Core.Dimensions.AmountOfSubstanceDimension * AxiomSharp.Units.Core.Dimensions.TimeDimension);

    static string ISiKind.Name => "association rate constant";

    static string ISiKind.Symbol => "m^3/(mol·s)";
}

/// <summary>
/// Ready-made epidemic models in shares of a population of constant size, with transmission proportional to the share of
/// infectious contacts. Rates are per second; plain numbers are taken in that unit, and only ratios of rates enter $R_0$.
/// </summary>
public static class Epidemic
{
    /// <summary>Susceptible, infectious, removed: $s' = -\beta s i$, $i' = \beta s i - \gamma i$.</summary>
    /// <param name="transmission">$\beta$ in 1/s: new infections per infectious individual in a susceptible population.</param>
    /// <param name="recovery">$\gamma$ in 1/s, one over the mean infectious period.</param>
    /// <param name="vital">$\mu$ in 1/s: births into $s$ and deaths from every compartment with the same rate.</param>
    public static SirModel Sir(Si<Frequency> transmission, Si<Frequency> recovery, Si<Frequency>? vital = null)
        => SirModel.Create(Beta(transmission), Exit(recovery), Vital(vital));

    /// <summary>As SIR with a latent period: exposed individuals become infectious with rate $\sigma$.</summary>
    /// <param name="transmission">$\beta$ in 1/s.</param>
    /// <param name="progression">$\sigma$ in 1/s, one over the mean latent period.</param>
    /// <param name="recovery">$\gamma$ in 1/s.</param>
    /// <param name="vital">$\mu$ in 1/s.</param>
    public static SeirModel Seir(Si<Frequency> transmission, Si<Frequency> progression, Si<Frequency> recovery, Si<Frequency>? vital = null)
        => SeirModel.Create(Beta(transmission), BiologyMath.Positive(progression.Value, nameof(progression), "The progression rate"), Exit(recovery), Vital(vital));

    /// <summary>Recovery without immunity: $s' = -\beta s i + \gamma i$.</summary>
    /// <param name="transmission">$\beta$ in 1/s.</param>
    /// <param name="recovery">$\gamma$ in 1/s.</param>
    /// <param name="vital">$\mu$ in 1/s.</param>
    public static SisModel Sis(Si<Frequency> transmission, Si<Frequency> recovery, Si<Frequency>? vital = null)
        => SisModel.Create(Beta(transmission), Exit(recovery), Vital(vital));

    private static Expression Beta(Si<Frequency> value) => BiologyMath.NotNegative(value.Value, "transmission", "The transmission rate");

    private static Expression Exit(Si<Frequency> value) => BiologyMath.Positive(value.Value, "recovery", "The recovery rate");

    private static Expression Vital(Si<Frequency>? value)
        => value is { } rate ? BiologyMath.NotNegative(rate.Value, "vital", "The rate of births and deaths") : 0;
}

/// <summary>The SIR model; shares of the population.</summary>
public sealed class SirModel : CompartmentModel
{
    private SirModel(Compartment s, Compartment i, Compartment r, Flow[] flows, Expression beta, Expression gamma, Expression mu)
        : base(flows, [(s, 1), (r, 0)], s, i, r)
        => (Susceptible, Infectious, Removed, Transmission, Recovery, Vital) = (s, i, r, beta, gamma, mu);

    internal static SirModel Create(Expression beta, Expression gamma, Expression mu)
    {
        var (s, i, r) = (Compartment.New("s"), Compartment.Infected("i"), Compartment.New("r"));
        List<Flow> flows = [Flow.Infection(s, i, beta * s.Size * i.Size), Flow.Transfer(i, r, gamma * i.Size)];
        EpidemicFlows.AddVital(flows, mu, s, s, i, r);
        return new SirModel(s, i, r, [.. flows], beta, gamma, mu);
    }

    /// <summary>The susceptible share $s$.</summary>
    public Compartment Susceptible { get; }

    /// <summary>The infectious share $i$.</summary>
    public Compartment Infectious { get; }

    /// <summary>The removed share $r$.</summary>
    public Compartment Removed { get; }

    /// <summary>$\beta$ in 1/s.</summary>
    public Expression Transmission { get; }

    /// <summary>$\gamma$ in 1/s.</summary>
    public Expression Recovery { get; }

    /// <summary>$\mu$ in 1/s.</summary>
    public Expression Vital { get; }

    /// <summary>
    /// The end of an epidemic without births and deaths: the share still susceptible solves
    /// $s_\infty = s_0 e^{-R_0 (s_0 + i_0 - s_\infty)}$, so $s_\infty = -W_0(-R_0 s_0 e^{-R_0(s_0+i_0)})/R_0$.
    /// </summary>
    /// <param name="susceptible">$s_0$, by default $1 - i_0$.</param>
    /// <param name="infected">$i_0$; by default 0, the limit of a very small introduction.</param>
    public FinalSize FinalSize(Expression? susceptible = null, Expression? infected = null)
    {
        EpidemicFlows.Closed(Vital, nameof(FinalSize));
        var (s0, i0) = EpidemicFlows.Start(susceptible, infected);
        return Biology.FinalSize.Of(Reproduction().Value, s0, i0);
    }

    /// <summary>
    /// The largest share infectious at the same time, reached at $s = 1/R_0$:
    /// $i_{\max} = i_0 + s_0 - (1 + \ln(R_0 s_0))/R_0$; if $R_0 s_0 \le 1$ the share only falls and the peak is the start. The
    /// time of the peak has no closed form.
    /// </summary>
    /// <param name="susceptible">$s_0$, by default $1 - i_0$.</param>
    /// <param name="infected">$i_0$; by default 0, the limit of a very small introduction.</param>
    public EpidemicPeak Peak(Expression? susceptible = null, Expression? infected = null)
    {
        EpidemicFlows.Closed(Vital, nameof(Peak));
        var (s0, i0) = EpidemicFlows.Start(susceptible, infected);
        var r = Reproduction().Value;
        var excess = BiologyMath.Sign(r * s0 - 1);
        if (excess is -1 or 0)
        {
            return new(i0, s0, Condition.True);
        }

        var condition = excess == 1 ? Condition.True : r * s0 > 1;
        var peak = (i0 + s0 - (1 + Fn.Ln(BiologyMath.Normal(r * s0))) / r).Simplify();
        Steps.Add("di/ds = -1 + 1/(R0 s) integrated, maximum at s = 1/R0", peak, "SIR peak");
        return new(peak, BiologyMath.Normal(1 / r), condition);
    }
}

/// <summary>The SEIR model; shares of the population.</summary>
public sealed class SeirModel : CompartmentModel
{
    private SeirModel(Compartment s, Compartment e, Compartment i, Compartment r, Flow[] flows, Expression vital)
        : base(flows, [(s, 1), (r, 0)], s, e, i, r)
        => (Susceptible, Exposed, Infectious, Removed, Vital) = (s, e, i, r, vital);

    internal static SeirModel Create(Expression beta, Expression sigma, Expression gamma, Expression mu)
    {
        var (s, e, i, r) = (Compartment.New("s"), Compartment.Infected("e"), Compartment.Infected("i"), Compartment.New("r"));
        List<Flow> flows = [Flow.Infection(s, e, beta * s.Size * i.Size), Flow.Transfer(e, i, sigma * e.Size), Flow.Transfer(i, r, gamma * i.Size)];
        EpidemicFlows.AddVital(flows, mu, s, s, e, i, r);
        return new SeirModel(s, e, i, r, [.. flows], mu);
    }

    /// <summary>The susceptible share $s$.</summary>
    public Compartment Susceptible { get; }

    /// <summary>The share $e$ infected but not yet infectious.</summary>
    public Compartment Exposed { get; }

    /// <summary>The infectious share $i$.</summary>
    public Compartment Infectious { get; }

    /// <summary>The removed share $r$.</summary>
    public Compartment Removed { get; }

    /// <summary>$\mu$ in 1/s.</summary>
    public Expression Vital { get; }

    /// <summary>The final size as for SIR, with everyone infected at the start, exposed or infectious, in $i_0$.</summary>
    /// <param name="susceptible">$s_0$, by default $1 - i_0$.</param>
    /// <param name="infected">$e_0 + i_0$; by default 0, the limit of a very small introduction.</param>
    public FinalSize FinalSize(Expression? susceptible = null, Expression? infected = null)
    {
        EpidemicFlows.Closed(Vital, nameof(FinalSize));
        var (s0, i0) = EpidemicFlows.Start(susceptible, infected);
        return Biology.FinalSize.Of(Reproduction().Value, s0, i0);
    }
}

/// <summary>The SIS model; shares of the population.</summary>
public sealed class SisModel : CompartmentModel
{
    private SisModel(Compartment s, Compartment i, Flow[] flows, Expression beta, Expression gamma, Expression mu)
        : base(flows, [(s, 1)], s, i)
        => (Susceptible, Infectious, Transmission, Recovery, Vital) = (s, i, beta, gamma, mu);

    internal static SisModel Create(Expression beta, Expression gamma, Expression mu)
    {
        var (s, i) = (Compartment.New("s"), Compartment.Infected("i"));
        List<Flow> flows = [Flow.Infection(s, i, beta * s.Size * i.Size), Flow.Transfer(i, s, gamma * i.Size)];
        EpidemicFlows.AddVital(flows, mu, s, s, i);
        return new SisModel(s, i, [.. flows], beta, gamma, mu);
    }

    /// <summary>The susceptible share $s$.</summary>
    public Compartment Susceptible { get; }

    /// <summary>The infectious share $i$.</summary>
    public Compartment Infectious { get; }

    /// <summary>$\beta$ in 1/s.</summary>
    public Expression Transmission { get; }

    /// <summary>$\gamma$ in 1/s.</summary>
    public Expression Recovery { get; }

    /// <summary>$\mu$ in 1/s.</summary>
    public Expression Vital { get; }

    /// <summary>
    /// The infectious share as a function of time. Since $s = 1 - i$, $i$ grows logistically with rate
    /// $\beta - \gamma - \mu$ towards $1 - 1/R_0$; for $\beta = \gamma + \mu$ it is $i_0/(1 + \beta i_0 t)$.
    /// </summary>
    /// <param name="time">$t \ge 0$ in seconds.</param>
    /// <param name="infected">$i_0$ with $0 &lt; i_0 \le 1$.</param>
    public Expression InfectedAt(Si<Duration> time, Expression infected)
    {
        var t = BiologyMath.NotNegative(time.Value, nameof(time), "The time");
        var i0 = BiologyMath.Positive(infected, nameof(infected), "The infected share");
        if (BiologyMath.Sign(1 - i0) == -1)
        {
            throw new ArgumentOutOfRangeException(nameof(infected), $"A share of at most 1 is needed, not {i0}.");
        }

        var growth = BiologyMath.Normal(Transmission - Recovery - Vital);
        if (BiologyMath.IsZero(growth))
        {
            return BiologyMath.Normal(i0 / (1 + Transmission * i0 * t));
        }

        // i' = growth i - beta i^2
        return (growth * i0 / (Transmission * i0 + (growth - Transmission * i0) * Expression.Exp(-growth * t))).Simplify();
    }
}

internal static class EpidemicFlows
{
    // births into the susceptible, the same per capita rate of death everywhere
    public static void AddVital(List<Flow> flows, Expression mu, Compartment newborn, params Compartment[] all)
    {
        if (BiologyMath.IsZero(mu))
        {
            return;
        }

        flows.Add(Flow.Birth(newborn, mu));
        flows.AddRange(all.Select(c => Flow.Death(c, mu * c.Size)));
    }

    public static void Closed(Expression vital, string what)
    {
        if (!BiologyMath.IsZero(vital))
        {
            throw new InvalidOperationException($"{what} holds for a population without births and deaths.");
        }
    }

    public static (Expression S, Expression I) Start(Expression? susceptible, Expression? infected)
    {
        var i = BiologyMath.NotNegative(infected ?? 0, nameof(infected), "The infected share");
        var s = BiologyMath.NotNegative(susceptible ?? BiologyMath.Normal(1 - i), nameof(susceptible), "The susceptible share");
        return BiologyMath.Sign(1 - s - i) == -1
            ? throw new ArgumentException($"The shares {s} and {i} add up to more than 1.", nameof(infected))
            : (s, i);
    }
}

/// <summary>Where an epidemic ends.</summary>
public sealed class FinalSize
{
    private FinalSize(Expression reproduction, Expression susceptible, Expression attacked)
        => (ReproductionNumber, Susceptible, Attacked) = (reproduction, susceptible, attacked);

    /// <summary>$R_0$.</summary>
    public Expression ReproductionNumber { get; }

    /// <summary>The share never infected, $s_\infty$, exact, with Lambert's $W$.</summary>
    public Expression Susceptible { get; }

    /// <summary>The share infected at some time, $s_0 + i_0 - s_\infty$.</summary>
    public Expression Attacked { get; }

    /// <summary>$s_\infty$ with an error below $10^{-\mathrm{digits}}$.</summary>
    /// <exception cref="InvalidOperationException">There are letters.</exception>
    public Rational SusceptibleValue(int digits = RationalMath.DefaultDigits) => BiologyMath.Approximate(Susceptible, digits);

    /// <summary>The attacked share with an error below $10^{-\mathrm{digits}}$.</summary>
    /// <exception cref="InvalidOperationException">There are letters.</exception>
    public Rational AttackedValue(int digits = RationalMath.DefaultDigits) => BiologyMath.Approximate(Attacked, digits);

    internal static FinalSize Of(Expression r, Expression s0, Expression i0)
    {
        var noEpidemic = BiologyMath.IsZero(r) || BiologyMath.IsZero(s0)
            || (BiologyMath.IsZero(i0) && BiologyMath.Sign(r * s0 - 1) is -1 or 0);
        var susceptible = noEpidemic
            ? s0
            : (-Fn.LambertW(-r * s0 * Expression.Exp(BiologyMath.Normal(-r * (s0 + i0)))) / r).Simplify();
        var result = new FinalSize(r, susceptible, BiologyMath.Normal(s0 + i0 - susceptible));
        Steps.Add("s = s0 exp(-R0 (s0 + i0 - s)) solved on the principal branch of Lambert's W", susceptible, "final size");
        return result;
    }

    /// <inheritdoc/>
    public override string ToString() => $"susceptible at the end: {Susceptible}";
}

/// <summary>The largest share infectious at the same time.</summary>
/// <param name="Infected">$i_{\max}$.</param>
/// <param name="Susceptible">The susceptible share at that moment.</param>
/// <param name="Condition">What the letters must satisfy.</param>
public sealed record EpidemicPeak(Expression Infected, Expression Susceptible, Condition Condition);
