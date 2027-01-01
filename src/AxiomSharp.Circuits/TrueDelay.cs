using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>
/// The longest delay that an input vector can really cause, next to the longest path of the structure. A longest path with a
/// larger delay is a false path: no input values let a change travel along it to the end.
/// </summary>
/// <param name="Delay">
/// The time by which every output has its final value for every input vector (floating mode: nothing is assumed about the state
/// before; this is never smaller than the delay between any two input vectors).
/// </param>
/// <param name="TopologicalDelay">The longest path of the structure.</param>
/// <param name="Inputs">An input vector that needs all of <paramref name="Delay"/>.</param>
/// <param name="Path">The path that decides for that vector.</param>
public sealed record TrueDelayResult(Expression Delay, Expression TopologicalDelay,
    ImmutableSortedDictionary<string, bool> Inputs, TimingPath Path)
{
    /// <summary>Whether the longest structural path is false.</summary>
    public bool HasFalsePath => !Delay.Equals(TopologicalDelay);

    /// <inheritdoc/>
    public override string ToString() =>
        $"{Delay} (structure {TopologicalDelay}) with {string.Join(", ", Inputs.Select(p => $"{p.Key} = {(p.Value ? 1 : 0)}"))}: {Path}";
}

public sealed partial class GateNetwork
{
    private const int MaxSettleTimes = 10_000;

    /// <summary><see cref="TrueDelay(IReadOnlyDictionary{string, Expression}?)"/> with durations and net objects.</summary>
    public TrueDelayResult TrueDelay(IEnumerable<(BooleanVariable Net, TimeValue Time)> arrivals) => TrueDelay(ArrivalTimes(arrivals));

    /// <summary>
    /// The true (sensitisable) delay, decided by a satisfiability search over the prime implicants of the gates with the largest
    /// delays. Delays and arrival times must be numbers.
    /// </summary>
    /// <param name="arrivals">The arrival times of inputs; 0 where not given.</param>
    /// <exception cref="InvalidOperationException">The network has feedback, or a time is not a number.</exception>
    public TrueDelayResult TrueDelay(IReadOnlyDictionary<string, Expression>? arrivals = null)
    {
        var order = Acyclic();
        var start = InputTimes(arrivals);
        static Rational Number(LinearTime t) => t.IsNumber ? t.Constant
            : throw new InvalidOperationException("The true delay needs numbers as delays: insert values for the letters.");

        Rational DelayOf(Gate g, string input, bool rising) => Number(g.DelayFrom(input).Value(rising, DelayCorner.Max));

        // every time at which some net can get its value
        var times = start.ToDictionary(p => p.Key, p => new SortedSet<Rational> { Number(p.Value) }, StringComparer.Ordinal);
        var implicants = new Dictionary<(string, bool), List<(string Net, bool Value)[]>>();
        foreach (var gate in order)
        {
            var table = Table(gate);
            implicants[(gate.Output, true)] = Primes(gate.Inputs, table, true);
            implicants[(gate.Output, false)] = Primes(gate.Inputs, table, false);
            var set = new SortedSet<Rational>();
            foreach (var input in gate.Inputs)
            {
                foreach (var t in times[input])
                {
                    set.Add(t + DelayOf(gate, input, true));
                    set.Add(t + DelayOf(gate, input, false));
                }
            }

            if (table.All(v => v == table[0]))    // a constant gate has its value from the start
            {
                set.Add(Rational.Zero);
            }

            times[gate.Output] = set.Count <= MaxSettleTimes ? set
                : throw new NotSupportedException($"More than {MaxSettleTimes} different path delays.");
        }

        var solver = new SatSolver();
        var variables = Inputs.ToDictionary(n => n, _ => solver.AddVariable(), StringComparer.Ordinal);
        int never = solver.AddVariable();
        solver.AddClause(-never);
        var drivers = order.ToDictionary(g => g.Output, StringComparer.Ordinal);
        var memo = new Dictionary<(string, bool, Rational), int>();

        // a literal that is true whenever the net has settled to the value by the time
        int Settled(string net, bool value, Rational time)
        {
            if (memo.TryGetValue((net, value, time), out int known))
            {
                return known;
            }

            int result;
            if (!drivers.TryGetValue(net, out var gate))
            {
                result = time >= Number(start[net]) ? value ? variables[net] : -variables[net] : never;
            }
            else
            {
                result = solver.AddVariable();
                foreach (var cube in implicants[(net, value)].Where(c => c.Length > 0 || time >= Rational.Zero))
                {
                    var clause = cube.Select(l => -Settled(l.Net, l.Value, time - DelayOf(gate, l.Net, value))).Append(result).ToArray();
                    solver.AddClause(clause);
                }
            }

            return memo[(net, value, time)] = result;
        }

        var candidates = Outputs.SelectMany(o => times[o]).Distinct().Order().ToList();
        Dictionary<string, bool>? witness = null;
        string? late = null;
        bool Unsettled(Rational time)
        {
            foreach (var output in Outputs)
            {
                int high = Settled(output, true, time), low = Settled(output, false, time);
                if (solver.Solve(-high, -low))
                {
                    witness = variables.ToDictionary(p => p.Key, p => solver[p.Value], StringComparer.Ordinal);
                    late = output;
                    return true;
                }
            }

            return false;
        }

        int first = 0, last = candidates.Count - 1;
        while (first < last)
        {
            int middle = (first + last) / 2;
            if (Unsettled(candidates[middle]))
            {
                first = middle + 1;
            }
            else
            {
                last = middle;
            }
        }

        var delay = candidates[first];
        if (first == 0 || !Unsettled(candidates[first - 1]))
        {
            witness = Inputs.ToDictionary(n => n, _ => false, StringComparer.Ordinal);
            late = null;
        }

        var path = DecidingPath(order, witness!, start, late, delay, implicants, DelayOf);
        var longest = AnalyzeTiming(arrivals: arrivals).Delay;
        var result = new TrueDelayResult(Expression.Constant(delay), longest.Value,
            witness!.ToImmutableSortedDictionary(StringComparer.Ordinal), path);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Longest path of the structure", $"t = {longest.ToLatex()}");
            Steps.AddFormula("Longest delay that an input vector causes", $"t = {result.Delay.ToLatex()}");
        }

        return result;
    }

    // numeric settle times for one input vector, then back along the input that decides
    private TimingPath DecidingPath(List<Gate> order, Dictionary<string, bool> vector, Dictionary<string, LinearTime> start,
        string? end, Rational delay, Dictionary<(string, bool), List<(string Net, bool Value)[]>> implicants,
        Func<Gate, string, bool, Rational> delayOf)
    {
        var value = new Dictionary<string, bool>(vector, StringComparer.Ordinal);
        var settle = start.ToDictionary(p => p.Key, p => p.Value.Constant, StringComparer.Ordinal);
        var cause = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var gate in order)
        {
            bool v = gate.Function.Evaluate(value);
            value[gate.Output] = v;
            var options = implicants[(gate.Output, v)].Where(cube => cube.All(l => value[l.Net] == l.Value))
                .Select(cube => cube.Select(l => (l.Net, Time: settle[l.Net] + delayOf(gate, l.Net, v)))
                    .DefaultIfEmpty((Net: string.Empty, Time: Rational.Zero)).MaxBy(p => p.Time));
            var best = options.MinBy(p => p.Time);
            settle[gate.Output] = best.Time;
            cause[gate.Output] = best.Net;
        }

        var net = end ?? Outputs.First(o => settle[o] == delay);
        var points = new List<PathPoint>();
        while (net.Length > 0)
        {
            points.Add(new(net, value[net], Expression.Constant(settle[net])));
            net = cause.GetValueOrDefault(net, string.Empty);
        }

        points.Reverse();
        return new([.. points]);
    }

    // the prime implicants of the gate function (value true) or of its complement, as literals on the input nets
    private static List<(string Net, bool Value)[]> Primes(ImmutableArray<string> inputs, bool[] table, bool value)
    {
        int k = inputs.Length, all = table.Length - 1;
        var implicant = new HashSet<(int Care, int Bits)>();
        for (int care = 0; care <= all; care++)
        {
            for (int bits = care; ; bits = (bits - 1) & care)
            {
                bool holds = true;
                int free = all & ~care;
                for (int rest = free; holds; rest = (rest - 1) & free)
                {
                    holds = table[bits | rest] == value;
                    if (rest == 0)
                    {
                        break;
                    }
                }

                if (holds)
                {
                    implicant.Add((care, bits));
                }

                if (bits == 0)
                {
                    break;
                }
            }
        }

        return [.. implicant
            .Where(c => Enumerable.Range(0, k).All(i => (c.Care >> i & 1) == 0 || !implicant.Contains((c.Care & ~(1 << i), c.Bits & ~(1 << i)))))
            .OrderBy(c => c.Care).ThenBy(c => c.Bits)
            .Select(c => Enumerable.Range(0, k).Where(i => (c.Care >> i & 1) != 0)
                .Select(i => (inputs[i], (c.Bits >> i & 1) != 0)).ToArray())];
    }
}
