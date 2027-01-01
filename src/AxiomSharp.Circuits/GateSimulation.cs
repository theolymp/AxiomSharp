using System.Text;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>The course of a net: the value before the first change and the times at which it changes.</summary>
public sealed class Waveform : IEquatable<Waveform>
{
    private readonly ImmutableArray<(LinearTime Time, bool Value)> _changes;

    internal Waveform(bool initial, IEnumerable<(LinearTime, bool)> changes) => (Initial, _changes) = (initial, [.. changes]);

    internal TimeSource Source { get; private init; }

    internal Waveform Scale(Rational factor) => Toggle(Initial, [.. _changes.Select(c =>
        (c.Time.ToExpression() * Expression.Constant(factor)).Simplify())]);

    /// <summary>A net that keeps its value.</summary>
    public static Waveform Constant(bool value) => new(value, []);

    /// <summary>A net that starts with <paramref name="initial"/> and toggles at each of the increasing, not negative times.</summary>
    public static Waveform Toggle(bool initial, params Expression[] times)
    {
        ArgumentNullException.ThrowIfNull(times);
        var changes = new List<(LinearTime, bool)>();
        bool value = initial;
        LinearTime? last = null;
        foreach (var e in times)
        {
            var time = LinearTime.Parse(e, "A time");
            if (!time.IsNonNegative || (last is not null && LinearTime.Compare(last, time) >= 0))
            {
                throw new ArgumentException($"The times must be increasing and not negative: {e}.", nameof(times));
            }

            changes.Add((time, value = !value));
            last = time;
        }

        return new(initial, changes) { Source = times.Aggregate(TimeSource.None, (s, t) => s | TimeValue.SourceOfPlain(t)) };
    }

    /// <summary>
    /// <see cref="Toggle(bool, Expression[])"/> with durations: <c>Waveform.Toggle(false, 1.Nanoseconds(), 3.Nanoseconds())</c>.
    /// </summary>
    public static Waveform Toggle(bool initial, TimeValue first, params TimeValue[] more)
    {
        ArgumentNullException.ThrowIfNull(more);
        TimeValue[] times = [first, .. more];
        var wave = Toggle(initial, [.. times.Select(t => t.Seconds)]);
        return new(wave.Initial, wave._changes) { Source = times.Aggregate(TimeSource.None, (s, t) => s | t.Source) };
    }

    /// <summary>Low, high from <paramref name="start"/> for <paramref name="width"/>, low again.</summary>
    public static Waveform Pulse(TimeValue start, TimeValue width)
    {
        var wave = Pulse(start.Seconds, width.Seconds);
        return new(wave.Initial, wave._changes) { Source = start.Source | width.Source };
    }

    /// <summary>The value at the time: <c>run[y].At(10.Nanoseconds())</c>.</summary>
    public bool At(TimeValue time) => At(time.Seconds);

    /// <summary>Low, high from <paramref name="start"/> for <paramref name="width"/>, low again.</summary>
    public static Waveform Pulse(Expression start, Expression width) => Toggle(false, start, (start + width).Simplify());

    /// <summary>The value before the first change.</summary>
    public bool Initial { get; }

    /// <summary>The changes in order of time.</summary>
    public ImmutableArray<(Expression Time, bool Value)> Changes => [.. _changes.Select(c => (c.Time.ToExpression(), c.Value))];

    /// <summary>The number of changes.</summary>
    public int Count => _changes.Length;

    internal ImmutableArray<(LinearTime Time, bool Value)> Events => _changes;

    /// <summary>The value at a time; at a change the new value.</summary>
    /// <exception cref="InvalidOperationException">The order of the time and a change depends on the letters.</exception>
    public bool At(Expression time)
    {
        var at = LinearTime.Parse(time, "A time");
        bool value = Initial;
        foreach (var (t, v) in _changes)
        {
            if (LinearTime.Compare(t, at) > 0)
            {
                break;
            }

            value = v;
        }

        return value;
    }

    /// <inheritdoc/>
    public bool Equals(Waveform? other) => other is not null && Initial == other.Initial && _changes.SequenceEqual(other._changes);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as Waveform);

    /// <inheritdoc/>
    public override int GetHashCode() => _changes.Aggregate(Initial ? 1 : 0, (h, c) => HashCode.Combine(h, c.Time, c.Value));

    /// <summary>For example <c>0, 1 at 2, 0 at 5</c>.</summary>
    public override string ToString()
    {
        var text = new StringBuilder(Initial ? "1" : "0");
        foreach (var (time, value) in _changes)
        {
            text.Append(", ").Append(value ? '1' : '0').Append(" at ").Append(time);
        }

        return text.ToString();
    }
}

/// <summary>What happens to a pulse that is shorter than the delay of a gate.</summary>
public enum DelayModel
{
    /// <summary>Inertial delay: the pulse vanishes.</summary>
    Inertial,

    /// <summary>Transport delay: every pulse passes.</summary>
    Transport,
}

/// <summary>Settings of <see cref="GateNetwork.Simulate(SimulationOptions, ReadOnlySpan{ValueTuple{string, Waveform}})"/>.</summary>
public sealed partial record SimulationOptions
{
    /// <summary>Inertial (default) or transport delay.</summary>
    public DelayModel Model { get; init; }

    /// <summary>Largest (default) or smallest delays.</summary>
    public DelayCorner Corner { get; init; }

    /// <summary>The last time that is simulated; <see langword="null"/> runs until nothing changes or the run repeats itself.</summary>
    public Expression? Until { get; init; }

    internal TimeSource Source { get; init; }

    internal ImmutableList<BooleanVariable> InitialNets { get; init; } = [];

    /// <summary>The options with a last simulated time: <c>new SimulationOptions().StopAt(50.Nanoseconds())</c>.</summary>
    public SimulationOptions StopAt(TimeValue time) => this with { Until = time.Seconds, Source = time.Source };

    /// <summary>The options with values of driven nets before time 0.</summary>
    public SimulationOptions WithInitial(params (BooleanVariable Net, bool Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.Aggregate(this, (o, v) =>
        {
            ArgumentNullException.ThrowIfNull(v.Net);
            return o with { Initial = o.Initial.SetItem(v.Net.Name, v.Value), InitialNets = o.InitialNets.Add(v.Net) };
        });
    }

    /// <summary>The largest number of net changes of the run.</summary>
    public int MaxEvents { get; init; } = 10_000;

    /// <summary>The largest number of rounds at one instant (gates without delay).</summary>
    public int MaxRounds { get; init; } = 1_000;

    /// <summary>Values of driven nets before time 0, instead of the settled ones.</summary>
    public ImmutableDictionary<string, bool> Initial { get; init; } = ImmutableDictionary<string, bool>.Empty;
}

/// <summary>The waveforms of all nets of an event simulation.</summary>
public sealed class GateSimulation
{
    private readonly GateNetwork _network;

    private readonly ImmutableDictionary<string, Waveform> _waves;
    private readonly ImmutableArray<string> _nets;
    private readonly LinearTime _end;

    internal GateSimulation(GateNetwork network, ImmutableArray<string> nets, ImmutableDictionary<string, Waveform> waves, LinearTime end,
        bool isSettled, LinearTime? periodStart, LinearTime? period)
    {
        (_network, _nets, _waves, _end, IsSettled) = (network, nets, waves, end, isSettled);
        (PeriodStart, Period) = (periodStart?.ToExpression(), period?.ToExpression());
    }

    /// <summary>The waveform of a net.</summary>
    /// <exception cref="ArgumentException">There is no such net.</exception>
    public Waveform this[string net] => _waves.GetValueOrDefault(net) ?? throw new ArgumentException($"There is no net {net}.", nameof(net));

    /// <summary>The waveform of a net: <c>run[y]</c>.</summary>
    /// <exception cref="ArgumentException">The network has no such net, or another net of this name.</exception>
    public Waveform this[BooleanVariable net] => this[_network.NameOf(net)];

    /// <summary>The timing diagram of these nets from top to bottom, see <see cref="ToSvg(string[])"/>.</summary>
    public string ToSvg(BooleanVariable first, params BooleanVariable[] more)
    {
        ArgumentNullException.ThrowIfNull(more);
        return ToSvg([_network.NameOf(first), .. more.Select(_network.NameOf)]);
    }

    /// <summary>The nets: inputs first, then the gate outputs.</summary>
    public ImmutableArray<string> Nets => _nets;

    /// <summary>Whether nothing is pending any more: the values stay.</summary>
    public bool IsSettled { get; }

    /// <summary>The period when the run repeats itself for ever after the last input change, proved from a repeated state.</summary>
    public Expression? Period { get; }

    /// <summary>A time from which the run is periodic.</summary>
    public Expression? PeriodStart { get; }

    /// <summary>The waveforms as a timing diagram in SVG, one lane per net; only for numeric times.</summary>
    /// <param name="nets">The lanes from top to bottom; all nets when empty.</param>
    public string ToSvg(params string[] nets)
    {
        ArgumentNullException.ThrowIfNull(nets);
        var names = nets.Length == 0 ? [.. _nets] : nets;
        var lanes = names.Select(n => (Name: n, Initial: this[n].Initial,
            Changes: (IReadOnlyList<(Rational, bool)>)[.. this[n].Events.Select(e => (Number(e.Time), e.Value))])).ToList();
        return TimingDiagram.Svg([.. lanes.Select(l => (l.Name, l.Initial ? Rational.One : Rational.Zero,
            (IReadOnlyList<(Rational, Rational)>)[.. l.Changes.Select(c => (c.Item1, c.Item2 ? Rational.One : Rational.Zero))]))], Number(_end), digital: true);

        static Rational Number(LinearTime t) => t.IsNumber ? t.Constant
            : throw new InvalidOperationException("A diagram needs numbers as times: insert values for the letters.");
    }

    /// <summary>One line per net.</summary>
    public override string ToString() => string.Join(Environment.NewLine, _nets.Select(n => $"{n}: {_waves[n]}"));
}

public sealed partial class GateNetwork
{
    /// <summary>Simulates with inertial, largest delays, see <see cref="Simulate(SimulationOptions, ReadOnlySpan{ValueTuple{string, Waveform}})"/>.</summary>
    public GateSimulation Simulate(params ReadOnlySpan<(string Net, Waveform Wave)> stimuli) => Simulate(new SimulationOptions(), stimuli);

    /// <summary>Simulates with one waveform per input net: <c>mux.Simulate((s, pulse), (a, high))</c>.</summary>
    public GateSimulation Simulate((BooleanVariable Net, Waveform Wave) first,
        params ReadOnlySpan<(BooleanVariable Net, Waveform Wave)> more) => Simulate(new SimulationOptions(), first, more);

    /// <summary><see cref="Simulate(SimulationOptions, ReadOnlySpan{ValueTuple{string, Waveform}})"/> with the inputs as objects.</summary>
    public GateSimulation Simulate(SimulationOptions options, (BooleanVariable Net, Waveform Wave) first,
        params ReadOnlySpan<(BooleanVariable Net, Waveform Wave)> more) => Simulate(options, ByName(first, more));

    private (string Net, Waveform Wave)[] ByName((BooleanVariable Net, Waveform Wave) first,
        ReadOnlySpan<(BooleanVariable Net, Waveform Wave)> more)
    {
        var named = new (string, Waveform)[more.Length + 1];
        named[0] = (NameOf(first.Net), first.Wave);
        for (int i = 0; i < more.Length; i++)
        {
            named[i + 1] = (NameOf(more[i].Net), more[i].Wave);
        }

        return named;
    }

    /// <summary>
    /// Event simulation with exact times. Before time 0 every gate output has the value of its function, computed once in an order
    /// where drivers come first (undriven values start at 0); where feedback leaves a gate inconsistent it switches after its delay.
    /// All changes due at one instant happen together; then each gate with a changed input is evaluated once, in the order of the
    /// gates, and schedules its output after the smallest delay of the inputs that changed. Gates without delay switch in a further
    /// round at the same instant.
    /// </summary>
    /// <param name="options">Delay model, corner, horizon and limits.</param>
    /// <param name="stimuli">One waveform for every input net.</param>
    /// <exception cref="ArgumentException">An input has no waveform, or a waveform is not for an input.</exception>
    /// <exception cref="InvalidOperationException">
    /// The switching does not end at one instant, the run neither settles nor repeats within the limit, or the order of two times
    /// depends on the letters.
    /// </exception>
    public GateSimulation Simulate(SimulationOptions options, params ReadOnlySpan<(string Net, Waveform Wave)> stimuli)
    {
        ArgumentNullException.ThrowIfNull(options);
        foreach (var net in options.InitialNets)
        {
            _ = NameOf(net);
        }

        var waves = new Dictionary<string, Waveform>(StringComparer.Ordinal);
        foreach (var (net, wave) in stimuli)
        {
            ArgumentNullException.ThrowIfNull(wave);
            if (!Inputs.Contains(net) || !waves.TryAdd(net, wave))
            {
                throw new ArgumentException($"{net} is not an input net or has two waveforms.", nameof(stimuli));
            }
        }

        var missing = Inputs.FirstOrDefault(n => !waves.ContainsKey(n));
        if (missing is not null)
        {
            throw new ArgumentException($"The input {missing} has no waveform.", nameof(stimuli));
        }

        var wrong = options.Initial.Keys.FirstOrDefault(n => !Drivers.ContainsKey(n));
        if (wrong is not null)
        {
            throw new ArgumentException($"An initial value is given for {wrong}, which no gate drives.", nameof(options));
        }

        var until = options.Until is null ? null : LinearTime.Parse(options.Until, "A time");
        var value = Inputs.ToDictionary(n => n, n => waves[n].Initial, StringComparer.Ordinal);
        foreach (var gate in Gates)
        {
            value[gate.Output] = options.Initial.GetValueOrDefault(gate.Output);
        }

        bool Function(Gate g) => g.Function.Evaluate(value);
        foreach (var gate in Ordered(out _))
        {
            if (!options.Initial.ContainsKey(gate.Output))
            {
                value[gate.Output] = Function(gate);
            }
        }

        var initial = new Dictionary<string, bool>(value, StringComparer.Ordinal);
        var history = value.Keys.ToDictionary(n => n, _ => new List<(LinearTime, bool)>(), StringComparer.Ordinal);
        var pending = Gates.ToDictionary(g => g.Output, _ => new List<(LinearTime Time, bool Value)>(), StringComparer.Ordinal);
        var next = Inputs.ToDictionary(n => n, _ => 0, StringComparer.Ordinal);
        var seen = new Dictionary<string, LinearTime>(StringComparer.Ordinal);
        LinearTime? periodStart = null, period = null;

        void Schedule(string net, LinearTime at, bool v)
        {
            var queue = pending[net];
            if (options.Model == DelayModel.Inertial)
            {
                if (v == value[net])
                {
                    queue.Clear();    // the pulse that was on its way is shorter than the delay
                }
                else if (queue.Count == 0 || queue[0].Value != v || LinearTime.Compare(queue[0].Time, at) > 0)
                {
                    queue.Clear();
                    queue.Add((at, v));
                }
            }
            else
            {
                queue.RemoveAll(p => LinearTime.Compare(p.Time, at) >= 0);
                if (v != (queue.Count > 0 ? queue[^1].Value : value[net]))
                {
                    queue.Add((at, v));
                }
            }
        }

        foreach (var gate in Gates)
        {
            bool v = Function(gate);
            if (v != value[gate.Output])
            {
                Schedule(gate.Output, gate.Delay.Value(v, options.Corner), v);
            }
        }

        var now = LinearTime.Zero;
        int events = 0, rounds = 0;
        bool settled = false;
        while (true)
        {
            LinearTime? time = null;
            foreach (var t in pending.Values.Where(q => q.Count > 0).Select(q => q[0].Time)
                .Concat(Inputs.Where(n => next[n] < waves[n].Events.Length).Select(n => waves[n].Events[next[n]].Time)))
            {
                if (time is null || LinearTime.Compare(t, time) < 0)
                {
                    time = t;
                }
            }

            if (time is null)
            {
                settled = true;
                break;
            }

            if (until is not null && LinearTime.Compare(time, until) > 0)
            {
                break;
            }

            rounds = time.Equals(now) ? rounds + 1 : 1;
            now = time;
            if (rounds > options.MaxRounds)
            {
                throw new InvalidOperationException(
                    $"The network keeps switching at the time {now} (gates without delay in a loop): more than {options.MaxRounds} rounds.");
            }

            var changed = new HashSet<string>(StringComparer.Ordinal);
            void Apply(string net, bool v)
            {
                if (value[net] != v)
                {
                    value[net] = v;
                    changed.Add(net);
                    history[net].Add((now, v));
                    events++;
                }
            }

            foreach (var net in Inputs)
            {
                if (next[net] < waves[net].Events.Length && waves[net].Events[next[net]].Time.Equals(now))
                {
                    Apply(net, waves[net].Events[next[net]++].Value);
                }
            }

            foreach (var (net, queue) in pending)
            {
                if (queue.Count > 0 && queue[0].Time.Equals(now))
                {
                    var v = queue[0].Value;
                    queue.RemoveAt(0);
                    Apply(net, v);
                }
            }

            foreach (var gate in Gates)
            {
                var causes = gate.Inputs.Where(changed.Contains).ToList();
                if (causes.Count == 0)
                {
                    continue;
                }

                bool v = Function(gate);
                var delay = causes.Select(c => gate.DelayFrom(c).Value(v, options.Corner))
                    .Aggregate((a, b) => LinearTime.Compare(a, b) <= 0 ? a : b);
                Schedule(gate.Output, now + delay, v);
            }

            if (events > options.MaxEvents)
            {
                throw new InvalidOperationException(
                    $"More than {options.MaxEvents} changes up to the time {now}: the run neither settles nor repeats. Set Until or raise MaxEvents.");
            }

            bool quiet = Inputs.All(n => next[n] == waves[n].Events.Length);
            bool instantDone = pending.Values.All(q => q.Count == 0 || !q[0].Time.Equals(now));
            if (period is null && quiet && instantDone && changed.Count > 0 && pending.Values.Any(q => q.Count > 0))
            {
                var state = string.Join('|', Gates.Select(g =>
                    $"{(value[g.Output] ? 1 : 0)}{string.Join(',', pending[g.Output].Select(p => $"{(p.Value ? 1 : 0)}@{p.Time - now}"))}"));
                if (seen.TryGetValue(state, out var before))
                {
                    (periodStart, period) = (before, now - before);
                    if (until is null)
                    {
                        break;
                    }
                }
                else
                {
                    seen.Add(state, now);
                }
            }
        }

        var nets = Inputs.AddRange(Gates.Select(g => g.Output));
        return new GateSimulation(this, nets, nets.ToImmutableDictionary(n => n, n => new Waveform(initial[n], history[n]), StringComparer.Ordinal),
            until ?? now, settled, periodStart, period);
    }
}
