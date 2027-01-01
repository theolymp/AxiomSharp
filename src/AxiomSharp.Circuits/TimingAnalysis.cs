using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>A net on a path with the direction of its change and the time of the change.</summary>
/// <param name="Net">The net.</param>
/// <param name="Rising">Whether it rises.</param>
/// <param name="Time">When it changes.</param>
public sealed record PathPoint(string Net, bool Rising, Expression Time);

/// <summary>A path from a source to a net with the changes along it.</summary>
/// <param name="Points">The nets from the source to the end.</param>
public sealed record TimingPath(ImmutableArray<PathPoint> Points)
{
    /// <summary>The names of the nets.</summary>
    public ImmutableArray<string> Nets => [.. Points.Select(p => p.Net)];

    /// <summary>The time of the change at the end.</summary>
    public Expression Delay => Points[^1].Time;

    /// <summary>For example <c>a -> n -> y: 5</c>.</summary>
    public override string ToString() => $"{string.Join(" -> ", Nets)}: {Delay}";
}

internal sealed record Arrival(LinearTime Time, string Net, bool Rising, Arrival? Previous)
{
    public TimingPath ToPath()
    {
        var points = new List<PathPoint>();
        for (var a = this; a is not null; a = a.Previous)
        {
            points.Add(new(a.Net, a.Rising, a.Time.ToExpression()));
        }

        points.Reverse();
        return new([.. points]);
    }

    // keeps the arrivals that can be the latest (or earliest) for some values of the letters
    public static void Keep(List<Arrival> list, Arrival next, bool latest)
    {
        bool Covers(LinearTime a, LinearTime b) => latest ? LinearTime.AtMost(b, a) : LinearTime.AtMost(a, b);
        if (!list.Any(a => Covers(a.Time, next.Time)))
        {
            list.RemoveAll(a => Covers(next.Time, a.Time));
            list.Add(next);
        }
    }
}

/// <summary>
/// Static timing analysis of a gate network without feedback: longest and shortest paths, required times and slack. It looks at
/// the structure only; <see cref="GateNetwork.TrueDelay(IReadOnlyDictionary{string, Expression}?)"/> tells whether the longest path can be exercised.
/// </summary>
public sealed class TimingReport
{
    private readonly Dictionary<(string, bool), List<Arrival>> _latest, _earliest;
    private readonly Dictionary<(string, bool), List<LinearTime>> _required;
    private readonly GateNetwork _network;

    internal TimingReport(GateNetwork network, Dictionary<(string, bool), List<Arrival>> latest,
        Dictionary<(string, bool), List<Arrival>> earliest, Dictionary<(string, bool), List<LinearTime>> required)
    {
        (_network, _latest, _earliest, _required) = (network, latest, earliest, required);
        var outputs = network.Outputs.ToList();
        var last = outputs.SelectMany(o => Both(_latest, o)).ToList();
        var first = outputs.SelectMany(o => Both(_earliest, o)).ToList();
        Delay = new(BoundKind.Maximum, last.Select(a => a.Time));
        ShortestDelay = new(BoundKind.Minimum, first.Select(a => a.Time));
        CriticalPaths = [.. Delay.Times.Select(t => last.First(a => a.Time.Equals(t)).ToPath())];
        ShortestPaths = [.. ShortestDelay.Times.Select(t => first.First(a => a.Time.Equals(t)).ToPath())];
    }

    private static IEnumerable<Arrival> Both(Dictionary<(string, bool), List<Arrival>> map, string net) =>
        new[] { true, false }.SelectMany(edge => map.GetValueOrDefault((net, edge)) ?? []);

    /// <summary>The longest path delay to any output, with the largest gate delays.</summary>
    public DelayBound Delay { get; }

    /// <summary>The shortest path delay to any output, with the smallest gate delays.</summary>
    public DelayBound ShortestDelay { get; }

    /// <summary>One path for every candidate of <see cref="Delay"/>.</summary>
    public ImmutableArray<TimingPath> CriticalPaths { get; }

    /// <summary>One path for every candidate of <see cref="ShortestDelay"/>.</summary>
    public ImmutableArray<TimingPath> ShortestPaths { get; }

    /// <summary>The latest time at which the net can change.</summary>
    /// <exception cref="InvalidOperationException">No input reaches the net.</exception>
    public DelayBound Arrival(BooleanVariable net) => Arrival(_network.NameOf(net));

    /// <summary>The earliest arrival time at the net.</summary>
    public DelayBound EarliestArrival(BooleanVariable net) => EarliestArrival(_network.NameOf(net));

    /// <summary>The time by which the net must be stable.</summary>
    public DelayBound Required(BooleanVariable net) => Required(_network.NameOf(net));

    /// <summary>Required time minus arrival time at the net.</summary>
    public DelayBound Slack(BooleanVariable net) => Slack(_network.NameOf(net));

    /// <summary>The latest arrival time at the net.</summary>
    public DelayBound Arrival(string net) => new(BoundKind.Maximum, Reached(_latest, net).Select(a => a.Time));

    /// <summary>The earliest time at which the net can change.</summary>
    public DelayBound EarliestArrival(string net) => new(BoundKind.Minimum, Reached(_earliest, net).Select(a => a.Time));

    /// <summary>The latest time at which the net may change so that every output is in time.</summary>
    /// <exception cref="InvalidOperationException">No required time is known for the net.</exception>
    public DelayBound Required(string net)
    {
        var times = new[] { true, false }.SelectMany(edge => _required.GetValueOrDefault((net, edge)) ?? []).ToList();
        return times.Count > 0 ? new(BoundKind.Minimum, times) : throw Unknown(net);
    }

    /// <summary>Required minus arrival time, the smallest over rise and fall; negative means too late.</summary>
    public DelayBound Slack(string net)
    {
        Reached(_latest, net);
        var slacks = new[] { true, false }.SelectMany(edge =>
            from r in _required.GetValueOrDefault((net, edge)) ?? []
            from a in _latest.GetValueOrDefault((net, edge)) ?? []
            select r - a.Time).ToList();
        return slacks.Count > 0 ? new(BoundKind.Minimum, slacks) : throw Unknown(net);
    }

    private InvalidOperationException Unknown(string net) => new(
        $"There is no required time for {net}: give one, the longest delay depends on the letters ({Delay}).");

    private List<Arrival> Reached(Dictionary<(string, bool), List<Arrival>> map, string net)
    {
        var list = Both(map, net).ToList();
        return list.Count > 0 ? list : throw new InvalidOperationException($"No input of the network reaches the net {net}.");
    }

    /// <summary>One line per net: arrival, required time and slack.</summary>
    public override string ToString() => string.Join(Environment.NewLine,
        _network.Inputs.Concat(_network.Gates.Select(g => g.Output)).Where(n => Both(_latest, n).Any()).Select(n =>
            $"{n}: arrival {Arrival(n)}" + (_required.ContainsKey((n, true)) || _required.ContainsKey((n, false))
                ? $", required {Required(n)}, slack {Slack(n)}" : string.Empty)));
}

public sealed partial class GateNetwork
{
    private const int MaxGateInputs = 10;

    /// <summary><see cref="AnalyzeTiming(Expression?, IReadOnlyDictionary{string, Expression}?)"/> with durations and net objects.</summary>
    /// <param name="arrivals">The arrival times of inputs, <c>[(a, 3.Nanoseconds())]</c>; 0 where not given.</param>
    /// <param name="required">The time by which every output must be stable.</param>
    public TimingReport AnalyzeTiming(IEnumerable<(BooleanVariable Net, TimeValue Time)> arrivals, TimeValue? required = null) =>
        AnalyzeTiming(required?.Seconds, ArrivalTimes(arrivals));

    /// <summary>The analysis with a required time as a duration.</summary>
    public TimingReport AnalyzeTiming(TimeValue required) => AnalyzeTiming(required.Seconds);

    private Dictionary<string, Expression> ArrivalTimes(IEnumerable<(BooleanVariable Net, TimeValue Time)> arrivals)
    {
        ArgumentNullException.ThrowIfNull(arrivals);
        var times = new Dictionary<string, Expression>(StringComparer.Ordinal);
        foreach (var (net, time) in arrivals)
        {
            if (!times.TryAdd(NameOf(net), time.Seconds))
            {
                throw new ArgumentException($"Two arrival times for the net {net.Name}.", nameof(arrivals));
            }
        }

        return times;
    }

    /// <summary>
    /// Longest and shortest paths with exact delays. A rising input can only cause the output edges that the function of the gate
    /// allows (AND keeps the direction, NOT reverses it, XOR gives both).
    /// </summary>
    /// <param name="required">
    /// The time by which every output must be stable; without it the longest delay, if it does not depend on the letters.
    /// </param>
    /// <param name="arrivals">The arrival times of inputs; 0 where not given.</param>
    /// <exception cref="InvalidOperationException">The network has feedback.</exception>
    public TimingReport AnalyzeTiming(Expression? required = null, IReadOnlyDictionary<string, Expression>? arrivals = null)
    {
        var order = Acyclic();
        var sources = InputTimes(arrivals);
        var latest = Propagate(order, sources, latest: true);
        var earliest = Propagate(order, sources, latest: false);

        var due = new Dictionary<(string, bool), List<LinearTime>>();
        var deadline = required is null ? null : LinearTime.Parse(required, "A required time");
        if (deadline is null)
        {
            var last = new DelayBound(BoundKind.Maximum, Outputs.SelectMany(o => new[] { true, false }
                .SelectMany(e => latest.GetValueOrDefault((o, e)) ?? [])).Select(a => a.Time));
            deadline = last.IsSingle ? last.Times[0] : null;
        }

        void Require(string net, bool edge, LinearTime time)
        {
            if (!due.TryGetValue((net, edge), out var list))
            {
                due[(net, edge)] = list = [];
            }

            if (!list.Any(t => LinearTime.AtMost(t, time)))
            {
                list.RemoveAll(t => LinearTime.AtMost(time, t));
                list.Add(time);
            }
        }

        if (deadline is not null)
        {
            foreach (var output in Outputs)
            {
                Require(output, true, deadline);
                Require(output, false, deadline);
            }

            foreach (var gate in Enumerable.Reverse(order))
            {
                foreach (var (input, from, to) in Arcs(gate))
                {
                    var delay = gate.DelayFrom(input).Value(to, DelayCorner.Max);
                    foreach (var time in due.GetValueOrDefault((gate.Output, to))?.ToList() ?? [])
                    {
                        Require(input, from, time - delay);
                    }
                }
            }
        }

        var report = new TimingReport(this, latest, earliest, due);
        if (Steps.IsRecording)
        {
            foreach (var gate in order.Where(g => latest.ContainsKey((g.Output, true)) || latest.ContainsKey((g.Output, false))))
            {
                var terms = gate.Inputs.Select(i => $"t_{{{i}}} + {gate.DelayFrom(i).Rise.Max.ToLatex()}");
                Steps.AddFormula($"Arrival at {gate.Output}",
                    $"t_{{{gate.Output}}} = \\max\\left({string.Join(", ", terms)}\\right) = {report.Arrival(gate.Output).ToLatex()}");
            }

            foreach (var path in report.CriticalPaths)
            {
                Steps.AddFormula("Critical path", $"{string.Join(" \\to ", path.Nets)}:\\ {path.Delay.ToLatex()}");
            }
        }

        return report;
    }

    private List<Gate> Acyclic()
    {
        var order = Ordered(out bool feedback);
        return feedback ? throw new InvalidOperationException("Timing analysis needs a network without feedback loops.") : order;
    }

    private Dictionary<string, LinearTime> InputTimes(IReadOnlyDictionary<string, Expression>? arrivals)
    {
        var wrong = arrivals?.Keys.FirstOrDefault(k => !Inputs.Contains(k));
        if (wrong is not null)
        {
            throw new ArgumentException($"{wrong} is not an input net.", nameof(arrivals));
        }

        return Inputs.ToDictionary(n => n,
            n => arrivals is not null && arrivals.TryGetValue(n, out var t) ? LinearTime.Parse(t, "An arrival time") : LinearTime.Zero,
            StringComparer.Ordinal);
    }

    internal static Dictionary<(string, bool), List<Arrival>> Propagate(List<Gate> order, Dictionary<string, LinearTime> sources,
        bool latest, Dictionary<string, (LinearTime Rise, LinearTime Fall)>? edgeSources = null)
    {
        var map = new Dictionary<(string, bool), List<Arrival>>();
        foreach (var (net, time) in sources)
        {
            map[(net, true)] = [new(time, net, true, null)];
            map[(net, false)] = [new(time, net, false, null)];
        }

        foreach (var (net, times) in edgeSources ?? [])
        {
            map[(net, true)] = [new(times.Rise, net, true, null)];
            map[(net, false)] = [new(times.Fall, net, false, null)];
        }

        var corner = latest ? DelayCorner.Max : DelayCorner.Min;
        foreach (var gate in order)
        {
            foreach (var (input, from, to) in Arcs(gate))
            {
                var delay = gate.DelayFrom(input).Value(to, corner);
                foreach (var a in map.GetValueOrDefault((input, from)) ?? [])
                {
                    if (!map.TryGetValue((gate.Output, to), out var list))
                    {
                        map[(gate.Output, to)] = list = [];
                    }

                    Arrival.Keep(list, new(a.Time + delay, gate.Output, to, a), latest);
                }
            }
        }

        return map;
    }

    // the function of a gate as a table: bit i of the row is the value of input i
    internal static bool[] Table(Gate gate)
    {
        var inputs = gate.Inputs;
        if (inputs.Length > MaxGateInputs)
        {
            throw new NotSupportedException($"The gate {gate.Output} has more than {MaxGateInputs} inputs.");
        }

        var values = new Dictionary<string, bool>(StringComparer.Ordinal);
        var table = new bool[1 << inputs.Length];
        for (int row = 0; row < table.Length; row++)
        {
            for (int i = 0; i < inputs.Length; i++)
            {
                values[inputs[i]] = (row >> i & 1) != 0;
            }

            table[row] = gate.Function.Evaluate(values);
        }

        return table;
    }

    // which change of which input can cause which change of the output
    private static IEnumerable<(string Input, bool From, bool To)> Arcs(Gate gate)
    {
        var table = Table(gate);
        var inputs = gate.Inputs;
        for (int i = 0; i < inputs.Length; i++)
        {
            bool positive = false, negative = false;
            for (int row = 0; row < table.Length; row++)
            {
                if ((row >> i & 1) == 0)
                {
                    bool low = table[row], high = table[row | (1 << i)];
                    positive |= !low && high;
                    negative |= low && !high;
                }
            }

            if (positive)
            {
                yield return (inputs[i], true, true);
                yield return (inputs[i], false, false);
            }

            if (negative)
            {
                yield return (inputs[i], true, false);
                yield return (inputs[i], false, true);
            }
        }
    }
}
