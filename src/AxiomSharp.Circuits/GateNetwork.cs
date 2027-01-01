using System.Collections;
using System.Runtime.CompilerServices;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>
/// A gate that drives the net <see cref="Output"/> with a Boolean function of other nets:
/// <c>new Gate("y", "a AND NOT s", 2)</c>. The variables of the function are the names of the input nets.
/// </summary>
/// <param name="Output">The driven net.</param>
/// <param name="Function">The function of the input nets.</param>
/// <param name="Delay">The delay from every input to the output.</param>
public sealed record Gate(string Output, BooleanExpression Function, GateDelay Delay)
{
    /// <summary>Delays of single inputs that differ from <see cref="Delay"/>.</summary>
    public ImmutableDictionary<string, GateDelay> InputDelays { get; init; } = ImmutableDictionary<string, GateDelay>.Empty;

    /// <summary>A gate that drives a net: <c>new Gate(y, a &amp; !s, 2.Nanoseconds())</c>.</summary>
    /// <param name="output">The driven net.</param>
    /// <param name="function">The function of the input nets.</param>
    /// <param name="delay">The delay from every input to the output; a plain number means seconds.</param>
    public Gate(BooleanVariable output, BooleanExpression function, GateDelay delay)
        : this((output ?? throw new ArgumentNullException(nameof(output))).Name, function, delay) => OutputNet = output;

    // the nets given as objects, to tell different nets of one name apart
    internal BooleanVariable? OutputNet { get; init; }

    internal ImmutableList<BooleanVariable> DelayNets { get; init; } = [];

    /// <summary>The gate with another delay from one input.</summary>
    public Gate WithInput(BooleanVariable net, GateDelay delay)
    {
        ArgumentNullException.ThrowIfNull(net);
        return WithInput(net.Name, delay) with { DelayNets = DelayNets.Add(net) };
    }

    /// <summary>Gates are equal when output, function and delays are.</summary>
    public bool Equals(Gate? other) => other is not null && Output == other.Output && Equals(Function, other.Function)
        && Equals(Delay, other.Delay) && ReferenceEquals(InputDelays, other.InputDelays);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Output, Function, Delay, InputDelays);

    /// <summary>The gate with another delay from one input.</summary>
    public Gate WithInput(string net, GateDelay delay) => this with { InputDelays = InputDelays.SetItem(net, delay) };

    internal GateDelay DelayFrom(string net) => InputDelays.GetValueOrDefault(net) ?? Delay;

    internal ImmutableArray<string> Inputs => [.. Function.GetVariables().Order(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public override string ToString() => $"{Output} = {Function} [{Delay}]";
}

/// <summary>
/// Gates connected by named nets, written as a collection: <c>GateNetwork net = [new Gate("n", "NOT s", 1), ...];</c>. Nets that
/// no gate drives are the inputs. Feedback loops are allowed for simulation but not for timing analysis.
/// </summary>
[CollectionBuilder(typeof(GateNetwork), nameof(Create))]
public sealed partial class GateNetwork : IEnumerable<Gate>
{
    private GateNetwork(ImmutableArray<Gate> gates)
    {
        var drivers = new Dictionary<string, Gate>(StringComparer.Ordinal);
        foreach (var gate in gates)
        {
            ArgumentNullException.ThrowIfNull(gate);
            ArgumentException.ThrowIfNullOrWhiteSpace(gate.Output);
            if (!drivers.TryAdd(gate.Output, gate))
            {
                throw new ArgumentException($"Two gates drive the net {gate.Output}.", nameof(gates));
            }

            var unknown = gate.InputDelays.Keys.FirstOrDefault(k => !gate.Inputs.Contains(k));
            if (unknown is not null)
            {
                throw new ArgumentException($"The gate {gate.Output} has no input {unknown}.", nameof(gates));
            }
        }

        foreach (var gate in gates)
        {
            if (gate.OutputNet is { } output && output.Name == gate.Output)
            {
                Net.Register(Identities, output);
            }

            Net.Collect(Identities, gate.Function);
            foreach (var net in gate.DelayNets)
            {
                Net.Register(Identities, net);
            }
        }

        Gates = gates;
        Drivers = drivers;
        Inputs = [.. gates.SelectMany(g => g.Inputs).Where(n => !drivers.ContainsKey(n)).Distinct().Order(StringComparer.Ordinal)];
        var used = gates.SelectMany(g => g.Inputs).ToHashSet(StringComparer.Ordinal);
        Outputs = [.. gates.Select(g => g.Output).Where(n => !used.Contains(n))];
    }

    private Dictionary<string, Gate> Drivers { get; }

    // the created net behind each name
    private Dictionary<string, object> Identities { get; } = new(StringComparer.Ordinal);

    // the name of a net given as an object; another net of the same name is refused
    internal string NameOf(BooleanVariable net)
    {
        ArgumentNullException.ThrowIfNull(net);
        return net.Identity is { } identity && Identities.TryGetValue(net.Name, out var own) && !ReferenceEquals(own, identity)
            ? throw new ArgumentException($"The network has another net named {net.Name}: use the net it was built from.", nameof(net))
            : net.Name;
    }

    /// <summary>The gates in the order they were added.</summary>
    public ImmutableArray<Gate> Gates { get; }

    /// <summary>The nets that no gate drives.</summary>
    public ImmutableArray<string> Inputs { get; }

    /// <summary>The driven nets that no gate reads.</summary>
    public ImmutableArray<string> Outputs { get; }

    /// <summary>The network with the given gates (used by collection expressions).</summary>
    public static GateNetwork Create(ReadOnlySpan<Gate> gates) => new(gates.ToImmutableArray());

    /// <summary>The network with one more gate.</summary>
    public static GateNetwork operator +(GateNetwork network, Gate gate)
    {
        ArgumentNullException.ThrowIfNull(network);
        return new(network.Gates.Add(gate));
    }

    /// <summary>The network with the gates of both.</summary>
    public static GateNetwork operator +(GateNetwork first, GateNetwork second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return new([.. first.Gates, .. second.Gates]);
    }

    /// <summary>
    /// One gate per operator of the expression, chains of AND or of OR as one gate with several inputs, every gate with the given
    /// delay. The last gate drives <paramref name="output"/>, the inner nets are called <c>output_1</c>, <c>output_2</c>, ...
    /// </summary>
    public static GateNetwork From(BooleanExpression expression, string output, GateDelay delay)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentException.ThrowIfNullOrWhiteSpace(output);
        ArgumentNullException.ThrowIfNull(delay);
        var gates = new List<Gate>();
        var taken = expression.GetVariables();
        int counter = 0;
        BooleanExpression Net(BooleanExpression e)
        {
            if (e is BooleanVariable or BooleanConstant)
            {
                return e;
            }

            var body = Body(e);
            string name;
            do
            {
                name = $"{output}_{++counter}";
            }
            while (taken.Contains(name));
            gates.Add(new Gate(name, body, delay));
            return BooleanExpression.Variable(name);
        }

        BooleanExpression Body(BooleanExpression e) => e switch
        {
            AndExpression a => Chain<AndExpression>(a, x => (x.Left, x.Right)).Select(Net).Aggregate((x, y) => x & y),
            OrExpression o => Chain<OrExpression>(o, x => (x.Left, x.Right)).Select(Net).Aggregate((x, y) => x | y),
            NotExpression n => !Net(n.Operand),
            XorExpression x => Net(x.Left) ^ Net(x.Right),
            ImpliesExpression i => Net(i.Antecedent).Implies(Net(i.Consequent)),
            IffExpression i => Net(i.Left).Iff(Net(i.Right)),
            _ => e,
        };

        var last = Body(expression);
        gates.Add(new Gate(output, last, delay));
        return new([.. gates]);
    }

    /// <summary>
    /// <see cref="From(BooleanExpression, string, GateDelay)"/> with the driven net as an object.
    /// </summary>
    public static GateNetwork From(BooleanExpression expression, BooleanVariable output, GateDelay delay)
    {
        ArgumentNullException.ThrowIfNull(output);
        var network = From(expression, output.Name, delay);
        return new([.. network.Gates.Select(g => g.Output == output.Name ? g with { OutputNet = output } : g)]);
    }

    private static IEnumerable<BooleanExpression> Chain<T>(BooleanExpression e, Func<T, (BooleanExpression, BooleanExpression)> split)
        where T : BooleanExpression
    {
        if (e is not T node)
        {
            return [e];
        }

        var (left, right) = split(node);
        return Chain(left, split).Concat(Chain(right, split));
    }

    // gates in an order where every gate follows its drivers, as far as there is no feedback
    internal List<Gate> Ordered(out bool hasFeedback)
    {
        var order = new List<Gate>();
        var state = new Dictionary<string, bool>(StringComparer.Ordinal);    // false: on the path, true: done
        bool loop = false;
        foreach (var start in Gates)
        {
            var stack = new Stack<(Gate Gate, int Next)>();
            void Push(Gate g)
            {
                state[g.Output] = false;
                stack.Push((g, 0));
            }

            if (!state.ContainsKey(start.Output))
            {
                Push(start);
            }

            while (stack.TryPop(out var frame))
            {
                var inputs = frame.Gate.Inputs;
                if (frame.Next == inputs.Length)
                {
                    state[frame.Gate.Output] = true;
                    order.Add(frame.Gate);
                    continue;
                }

                stack.Push((frame.Gate, frame.Next + 1));
                if (Drivers.TryGetValue(inputs[frame.Next], out var driver))
                {
                    if (!state.TryGetValue(driver.Output, out bool done))
                    {
                        Push(driver);
                    }
                    else if (!done)
                    {
                        loop = true;
                    }
                }
            }
        }

        hasFeedback = loop;
        return order;
    }

    /// <inheritdoc/>
    public IEnumerator<Gate> GetEnumerator() => ((IEnumerable<Gate>)Gates).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public override string ToString() => string.Join("; ", Gates);
}
