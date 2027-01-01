using AxiomSharp.Logic;


namespace AxiomSharp.Circuits;

/// <summary>
/// An edge-triggered register from the net <see cref="Data"/> to the net <see cref="Output"/>, which is an input of the gate
/// network: <c>new Register("r1", "d", "q") { Setup = 1, Hold = 1, ClockToOutput = 2 }</c>.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Data">The data net.</param>
/// <param name="Output">The output net.</param>
public sealed record Register(string Name, string Data, string Output)
{
    /// <summary>A register between net objects: <c>new Register("r", d, q)</c>; the name is a label.</summary>
    public Register(string name, BooleanVariable data, BooleanVariable output)
        : this(name, (data ?? throw new ArgumentNullException(nameof(data))).Name,
            (output ?? throw new ArgumentNullException(nameof(output))).Name) => Nets = [data, output];

    internal ImmutableArray<BooleanVariable> Nets { get; init; } = [];

    internal TimeSource TimingSource { get; init; }

    // times set through WithTiming are recorded; the others are plain numbers
    internal TimeSource Source => ClockToOutput.Source | (TimingSource == TimeSource.None
        ? TimeValue.SourceOfPlain(Setup) | TimeValue.SourceOfPlain(Hold) | TimeValue.SourceOfPlain(ClockArrival)
        : TimingSource);

    /// <summary>The register with these times as durations: <c>register.WithTiming(setup: 1.Nanoseconds())</c>.</summary>
    public Register WithTiming(TimeValue? setup = null, TimeValue? hold = null, TimeValue? clockArrival = null) => this with
    {
        Setup = setup?.Seconds ?? Setup,
        Hold = hold?.Seconds ?? Hold,
        ClockArrival = clockArrival?.Seconds ?? ClockArrival,
        TimingSource = TimingSource | (setup?.Source ?? default) | (hold?.Source ?? default) | (clockArrival?.Source ?? default),
    };

    /// <summary>Equal nets, name and times.</summary>
    public bool Equals(Register? other) => other is not null && Name == other.Name && Data == other.Data && Output == other.Output
        && Setup.Equals(other.Setup) && Hold.Equals(other.Hold) && ClockToOutput.Equals(other.ClockToOutput)
        && ClockArrival.Equals(other.ClockArrival);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Name, Data, Output, Setup, Hold, ClockToOutput, ClockArrival);

    /// <summary>The time the data must be stable before the clock edge.</summary>
    public Expression Setup { get; init; } = Expression.Constant(Rational.Zero);

    /// <summary>The time the data must be stable after the clock edge.</summary>
    public Expression Hold { get; init; } = Expression.Constant(Rational.Zero);

    /// <summary>The time from the clock edge to a change of the output.</summary>
    public DelayRange ClockToOutput { get; init; } = Expression.Constant(Rational.Zero);

    /// <summary>The time at which the clock edge arrives at this register; the differences are the clock skew.</summary>
    public Expression ClockArrival { get; init; } = Expression.Constant(Rational.Zero);
}

/// <summary>The data paths from one register to another.</summary>
/// <param name="Launch">The register that sends.</param>
/// <param name="Capture">The register that receives.</param>
/// <param name="Longest">The path with the largest delay from <paramref name="Launch"/> to the data input.</param>
/// <param name="Shortest">The path with the smallest delay.</param>
/// <param name="RequiredPeriod">The smallest clock period for which the data is in time (setup).</param>
/// <param name="HoldSlack">Earliest data change after the clock edge of the receiver minus its hold time.</param>
/// <param name="MeetsHold">
/// <see langword="true"/> or <see langword="false"/> when the sign of the hold slack is certain, else <see langword="null"/>.
/// </param>
public sealed record RegisterPath(string Launch, string Capture, TimingPath Longest, TimingPath Shortest, DelayBound RequiredPeriod,
    DelayBound HoldSlack, bool? MeetsHold)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Launch} -> {Capture}: period >= {RequiredPeriod}, hold slack {HoldSlack}";
}

/// <summary>The timing of a synchronous circuit.</summary>
/// <param name="Paths">All pairs of registers with a data path.</param>
/// <param name="MinimumPeriod">The smallest clock period that meets every setup time; not negative.</param>
public sealed record ClockReport(ImmutableArray<RegisterPath> Paths, DelayBound MinimumPeriod)
{
    /// <summary>The highest clock frequency, when the smallest period is one positive value; else <see langword="null"/>.</summary>
    public Expression? MaximumFrequency => MinimumPeriod.IsSingle && !MinimumPeriod.Times[0].IsZero
        ? (Expression.Constant(Rational.One) / MinimumPeriod.Value).Simplify() : null;

    /// <summary>The register pairs whose hold time is certainly violated; a slower clock does not help them.</summary>
    public ImmutableArray<RegisterPath> HoldViolations => [.. Paths.Where(p => p.MeetsHold == false)];

    /// <inheritdoc/>
    public override string ToString() => string.Join(Environment.NewLine,
        Paths.Select(p => p.ToString()).Prepend($"smallest period {MinimumPeriod}"));
}

public sealed partial class GateNetwork
{
    /// <summary>
    /// Setup and hold check between registers that share one clock. Setup: $T \ge s_i + t_{cq} + t_{max} + t_{su} - s_j$;
    /// hold: $s_i + t_{cq,min} + t_{min} \ge s_j + t_h$, with the clock arrival times $s$. Paths from and to other inputs and
    /// outputs of the network are not constrained.
    /// </summary>
    /// <exception cref="ArgumentException">A register does not fit the network.</exception>
    public ClockReport AnalyzeClock(params Register[] registers)
    {
        ArgumentNullException.ThrowIfNull(registers);
        var order = Acyclic();
        if (registers.Select(r => r.Name).Distinct().Count() != registers.Length
            || registers.Select(r => r.Output).Distinct().Count() != registers.Length)
        {
            throw new ArgumentException("Registers need different names and output nets.", nameof(registers));
        }

        var nets = Inputs.Concat(Gates.Select(g => g.Output)).Concat(registers.Select(r => r.Output)).ToHashSet(StringComparer.Ordinal);
        foreach (var r in registers)
        {
            if (Drivers.ContainsKey(r.Output) || !nets.Contains(r.Data))
            {
                throw new ArgumentException($"The register {r.Name} needs an existing data net and an output that no gate drives.",
                    nameof(registers));
            }
        }

        foreach (var net in registers.SelectMany(r => r.Nets))
        {
            _ = NameOf(net);
        }

        var paths = ImmutableArray.CreateBuilder<RegisterPath>();
        var periods = new List<LinearTime> { LinearTime.Zero };
        foreach (var launch in registers)
        {
            var skew = LinearTime.Parse(launch.ClockArrival, "A clock arrival time");
            (LinearTime, LinearTime) Edges(DelayCorner corner)
            {
                var time = skew + launch.ClockToOutput.Value(corner);
                return (time, time);
            }

            var latest = Propagate(order, [], latest: true, new(StringComparer.Ordinal) { [launch.Output] = Edges(DelayCorner.Max) });
            var earliest = Propagate(order, [], latest: false, new(StringComparer.Ordinal) { [launch.Output] = Edges(DelayCorner.Min) });
            foreach (var capture in registers)
            {
                var late = new[] { true, false }.SelectMany(e => latest.GetValueOrDefault((capture.Data, e)) ?? []).ToList();
                var early = new[] { true, false }.SelectMany(e => earliest.GetValueOrDefault((capture.Data, e)) ?? []).ToList();
                if (late.Count == 0)
                {
                    continue;
                }

                var arrival = LinearTime.Parse(capture.ClockArrival, "A clock arrival time");
                var setup = LinearTime.Parse(capture.Setup, "A setup time");
                var hold = LinearTime.Parse(capture.Hold, "A hold time");
                var required = new DelayBound(BoundKind.Maximum, late.Select(a => a.Time + setup - arrival));
                var slack = new DelayBound(BoundKind.Minimum, early.Select(a => a.Time - arrival - hold));
                bool? meets = slack.Times.All(t => t.IsNonNegative) ? true
                    : slack.Times.Any(t => !t.IsZero && LinearTime.AtMost(t, LinearTime.Zero)) ? false : null;
                var worst = late.First(a => (a.Time + setup - arrival).Equals(required.Times[0]));
                var best = early.First(a => (a.Time - arrival - hold).Equals(slack.Times[0]));
                periods.AddRange(required.Times);
                paths.Add(new(launch.Name, capture.Name, worst.ToPath(), best.ToPath(), required, slack, meets));
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Setup from {launch.Name} to {capture.Name}", $"T \\ge {required.ToLatex()}");
                    Steps.AddFormula($"Hold at {capture.Name} for data from {launch.Name}", $"{slack.ToLatex()} \\ge 0");
                }
            }
        }

        return new(paths.ToImmutable(), new DelayBound(BoundKind.Maximum, periods));
    }
}
