using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>A net that is stuck at a value, whatever its driver does.</summary>
public sealed record StuckAtFault
{
    private StuckAtFault(string net, BooleanVariable? variable, bool value) => (Net, Variable, Value) = (net, variable, value);

    /// <summary>The name of the faulty net.</summary>
    public string Net { get; }

    /// <summary>The value the net is stuck at.</summary>
    public bool Value { get; }

    internal BooleanVariable? Variable { get; }

    /// <summary>The net is stuck at 0.</summary>
    public static StuckAtFault Zero(BooleanVariable net) => new((net ?? throw new ArgumentNullException(nameof(net))).Name, net, false);

    /// <summary>The net is stuck at 1.</summary>
    public static StuckAtFault One(BooleanVariable net) => new((net ?? throw new ArgumentNullException(nameof(net))).Name, net, true);

    internal static StuckAtFault Of(string net, bool value) => new(net, null, value);

    /// <summary>Equal net and value.</summary>
    public bool Equals(StuckAtFault? other) => other is not null && Net == other.Net && Value == other.Value;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Net, Value);

    /// <inheritdoc/>
    public override string ToString() => $"{Net} stuck at {(Value ? 1 : 0)}";
}

/// <summary>Values of the input nets: <c>pattern[a]</c>.</summary>
public sealed class TestPattern
{
    internal TestPattern(ImmutableSortedDictionary<string, bool> values) => Values = values;

    /// <summary>The values by net name.</summary>
    public ImmutableSortedDictionary<string, bool> Values { get; }

    /// <summary>The value of an input net.</summary>
    /// <exception cref="ArgumentException">The net is not an input of the network.</exception>
    public bool this[BooleanVariable net] => Values.TryGetValue((net ?? throw new ArgumentNullException(nameof(net))).Name, out bool v)
        ? v : throw new ArgumentException($"{net.Name} is not an input of the network.", nameof(net));

    /// <inheritdoc/>
    public override string ToString() => string.Join(" ", Values.Select(p => $"{p.Key}={(p.Value ? 1 : 0)}"));
}

/// <summary>Whether a fault can be found at the outputs.</summary>
public enum FaultStatus
{
    /// <summary>A pattern shows the fault at an output.</summary>
    Testable = 1,

    /// <summary>No input pattern changes any output: the fault is redundant.</summary>
    Redundant = 2,
}

/// <summary>The test of one fault.</summary>
/// <param name="Fault">The fault.</param>
/// <param name="Status">Testable, or proved redundant by an exhaustive search (SAT).</param>
/// <param name="Pattern">An input pattern that shows the fault; <c>null</c> for a redundant fault.</param>
public sealed record FaultTest(StuckAtFault Fault, FaultStatus Status, TestPattern? Pattern);

/// <summary>A set of test patterns for all single stuck-at faults of a network.</summary>
/// <param name="Patterns">The patterns; small, not necessarily the smallest.</param>
/// <param name="Detected">The faults the patterns show.</param>
/// <param name="Redundant">The faults no pattern can show.</param>
public sealed record FaultTestSet(
    ImmutableArray<TestPattern> Patterns, ImmutableArray<StuckAtFault> Detected, ImmutableArray<StuckAtFault> Redundant)
{
    /// <summary>The detected share of all faults.</summary>
    public Rational Coverage => new(Detected.Length, Detected.Length + Redundant.Length);

    /// <inheritdoc/>
    public override string ToString() => $"{Patterns.Length} patterns detect {Detected.Length} of {Detected.Length + Redundant.Length} faults"
        + $" ({Redundant.Length} redundant)";
}

public sealed partial class GateNetwork
{
    /// <summary>Both stuck-at faults of every net, the inputs first.</summary>
    public ImmutableArray<StuckAtFault> StuckAtFaults() =>
        [.. Inputs.Concat(Gates.Select(g => g.Output)).SelectMany(n => new[] { StuckAtFault.Of(n, false), StuckAtFault.Of(n, true) })];

    /// <summary>
    /// A pattern that makes an output differ from the fault-free circuit, found by SAT on the circuit and a faulty copy, or the
    /// proof that there is none.
    /// </summary>
    /// <exception cref="ArgumentException">The network has no such net.</exception>
    /// <exception cref="NotSupportedException">The network has a feedback loop.</exception>
    public FaultTest TestPatternFor(StuckAtFault fault)
    {
        var order = FaultOrder(fault);
        var solver = new SatSolver();
        var good = new Dictionary<string, int>(StringComparer.Ordinal);
        var bad = new Dictionary<string, int>(StringComparer.Ordinal);
        int Literal(Dictionary<string, int> map, string net)
        {
            if (!map.TryGetValue(net, out int v))
            {
                map[net] = v = solver.AddVariable();
            }

            return v;
        }

        void Equal(int a, int b)
        {
            solver.AddClause(-a, b);
            solver.AddClause(a, -b);
        }

        // both copies share the inputs, except a faulty input
        foreach (var input in Inputs)
        {
            bad[input] = input == fault.Net ? solver.AddVariable() : Literal(good, input);
            Literal(good, input);
        }

        foreach (var gate in order)
        {
            Equal(Literal(good, gate.Output), solver.AddDefinition(gate.Function, good));
            if (gate.Output != fault.Net)
            {
                Equal(Literal(bad, gate.Output), solver.AddDefinition(gate.Function, bad));
            }
        }

        int stuck = Literal(bad, fault.Net);
        solver.AddClause(fault.Value ? stuck : -stuck);
        var differences = new List<int>();
        foreach (var output in Outputs)
        {
            int d = solver.AddVariable(), a = Literal(good, output), b = Literal(bad, output);
            solver.AddClause(-d, a, b);
            solver.AddClause(-d, -a, -b);
            differences.Add(d);
        }

        solver.AddClause([.. differences]);
        if (!solver.Solve())
        {
            return new(fault, FaultStatus.Redundant, null);
        }

        var pattern = new TestPattern(Inputs.ToImmutableSortedDictionary(n => n, n => solver[good[n]], StringComparer.Ordinal));
        return Shows(pattern, fault) ? new(fault, FaultStatus.Testable, pattern)
            : throw new InvalidOperationException($"The pattern {pattern} does not show the fault {fault}.");
    }

    /// <summary>Whether the pattern changes an output of the faulty circuit, by simulating both.</summary>
    public bool Detects(TestPattern pattern, StuckAtFault fault)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        FaultOrder(fault);
        return pattern.Values.Count == Inputs.Length && Inputs.All(pattern.Values.ContainsKey)
            ? Shows(pattern, fault)
            : throw new ArgumentException("The pattern is not one of the inputs of this network.", nameof(pattern));
    }

    /// <summary>The share of the faults of <see cref="StuckAtFaults"/> that the patterns detect.</summary>
    public Rational FaultCoverage(params IReadOnlyList<TestPattern> patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);
        var faults = StuckAtFaults();
        if (faults.Length == 0)
        {
            throw new InvalidOperationException("The network has no nets.");
        }

        return new(faults.Count(f => patterns.Any(p => Detects(p, f))), faults.Length);
    }

    /// <summary>
    /// Patterns that detect every testable single stuck-at fault: a pattern by SAT for each fault not yet detected, then the
    /// patterns that are not needed are dropped again. The set is small but need not be the smallest.
    /// </summary>
    public FaultTestSet TestSet()
    {
        var faults = StuckAtFaults();
        var patterns = new List<TestPattern>();
        var detected = new List<StuckAtFault>();
        var redundant = new List<StuckAtFault>();
        foreach (var fault in faults)
        {
            if (patterns.Any(p => Shows(p, fault)))
            {
                detected.Add(fault);
                continue;
            }

            var test = TestPatternFor(fault);
            if (test.Pattern is { } pattern)
            {
                patterns.Add(pattern);
                detected.Add(fault);
            }
            else
            {
                redundant.Add(fault);
            }
        }

        // in reverse order: a pattern whose faults the others detect is not needed
        for (int i = patterns.Count - 1; i >= 0; i--)
        {
            var others = patterns.Where((_, j) => j != i).ToList();
            if (detected.All(f => others.Any(p => Shows(p, f))))
            {
                patterns.RemoveAt(i);
            }
        }

        return new([.. patterns], [.. detected], [.. redundant]);
    }

    // the gates in an order in which every gate follows its drivers; checks the fault
    private List<Gate> FaultOrder(StuckAtFault fault)
    {
        ArgumentNullException.ThrowIfNull(fault);
        if (fault.Variable is { } net)
        {
            _ = NameOf(net);
        }

        if (!Inputs.Contains(fault.Net) && !Drivers.ContainsKey(fault.Net))
        {
            throw new ArgumentException($"The network has no net {fault.Net}.", nameof(fault));
        }

        var order = new List<Gate>();
        var state = new Dictionary<string, bool>(StringComparer.Ordinal);
        void Visit(string name)
        {
            if (!Drivers.TryGetValue(name, out var gate))
            {
                return;
            }

            if (state.TryGetValue(name, out bool done))
            {
                if (!done)
                {
                    throw new NotSupportedException($"The network has a feedback loop through {name}; fault tests need a combinational circuit.");
                }

                return;
            }

            state[name] = false;
            foreach (var input in gate.Inputs)
            {
                Visit(input);
            }

            state[name] = true;
            order.Add(gate);
        }

        foreach (var gate in Gates)
        {
            Visit(gate.Output);
        }

        return order;
    }

    private bool Shows(TestPattern pattern, StuckAtFault fault)
    {
        var order = FaultOrder(fault);
        var good = new Dictionary<string, bool>(pattern.Values, StringComparer.Ordinal);
        var bad = new Dictionary<string, bool>(pattern.Values, StringComparer.Ordinal);
        if (bad.ContainsKey(fault.Net))
        {
            bad[fault.Net] = fault.Value;
        }

        foreach (var gate in order)
        {
            good[gate.Output] = gate.Function.Evaluate(good);
            bad[gate.Output] = gate.Output == fault.Net ? fault.Value : gate.Function.Evaluate(bad);
        }

        return Outputs.Any(o => good[o] != bad[o]);
    }
}
