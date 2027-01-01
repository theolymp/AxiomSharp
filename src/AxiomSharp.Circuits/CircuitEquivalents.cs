namespace AxiomSharp.Circuits;

/// <summary>A voltage source in series with an impedance that behaves at two nodes like the circuit.</summary>
/// <param name="Voltage">The open-circuit voltage $v_a - v_b$.</param>
/// <param name="Impedance">$Z$ with all independent sources off; zero for an ideal voltage source.</param>
/// <param name="Conditions">The conditions of the solutions used.</param>
public sealed partial record TheveninEquivalent(Expression Voltage, Expression Impedance, ImmutableArray<Condition> Conditions);

/// <summary>A current source in parallel with an admittance that behaves at two nodes like the circuit.</summary>
/// <param name="Current">The short-circuit current from $a$ to $b$.</param>
/// <param name="Admittance">$Y$ with all independent sources off; zero for an ideal current source.</param>
/// <param name="Conditions">The conditions of the solutions used.</param>
public sealed partial record NortonEquivalent(Expression Current, Expression Admittance, ImmutableArray<Condition> Conditions);

public sealed partial record Circuit
{
    private const string TestSource = "$test";

    /// <summary>The Thevenin equivalent between two nodes in the s-domain; source values are Laplace transforms.</summary>
    /// <exception cref="InvalidOperationException">There is none: the open-circuit voltage or the impedance does not exist.</exception>
    public TheveninEquivalent Thevenin(CircuitNode a, CircuitNode b) => Thevenin(a, b, dc: false);

    /// <summary>The Thevenin equivalent between two nodes at the DC operating point.</summary>
    /// <exception cref="InvalidOperationException">There is none.</exception>
    public TheveninEquivalent TheveninDc(CircuitNode a, CircuitNode b) => Thevenin(a, b, dc: true);

    /// <summary>The Norton equivalent between two nodes in the s-domain.</summary>
    /// <exception cref="InvalidOperationException">There is none: the short-circuit current or the admittance does not exist.</exception>
    public NortonEquivalent Norton(CircuitNode a, CircuitNode b) => Norton(a, b, dc: false);

    /// <summary>The Norton equivalent between two nodes at the DC operating point.</summary>
    /// <exception cref="InvalidOperationException">There is none.</exception>
    public NortonEquivalent NortonDc(CircuitNode a, CircuitNode b) => Norton(a, b, dc: true);

    private TheveninEquivalent Thevenin(CircuitNode a, CircuitNode b, bool dc)
    {
        (a, b) = (NodeOf(a), NodeOf(b));
        CheckPort(a, b);
        const string none = "There is no Thevenin equivalent: ";
        var open = Try(() => CircuitSystem.Solve(this, dc, excited: null), none + "the circuit has no solution with the two nodes open.");
        var driven = Try(
            () => CircuitSystem.Solve(this + new CurrentSource(TestSource, b, a, 1), dc, TestSource),
            none + "a current fed into the two nodes has nowhere to go, the impedance does not exist (use Norton).");
        return new TheveninEquivalent(
            open.Value(open.VoltageForm(a, b)).ToExpression(), driven.Value(driven.VoltageForm(a, b)).ToExpression(),
            [.. open.Conditions.Concat(driven.Conditions).Distinct()]);
    }

    private NortonEquivalent Norton(CircuitNode a, CircuitNode b, bool dc)
    {
        (a, b) = (NodeOf(a), NodeOf(b));
        CheckPort(a, b);
        const string none = "There is no Norton equivalent: ";
        var test = new VoltageSource(TestSource, a, b, 0);
        var shorted = Try(() => CircuitSystem.Solve(this + test, dc, excited: null), none + "the short-circuit current does not exist (use Thevenin).");
        var driven = Try(() => CircuitSystem.Solve(this + test, dc, TestSource), none + "a voltage across the two nodes leads to no solution.");
        return new NortonEquivalent(
            shorted.Value(shorted.CurrentForm(test)).ToExpression(), (-driven.Value(driven.CurrentForm(test))).ToExpression(),
            [.. shorted.Conditions.Concat(driven.Conditions).Distinct()]);
    }

    private void CheckPort(CircuitNode a, CircuitNode b)
    {
        var nodes = Elements.SelectMany(CircuitGraph.Terminals).Append(CircuitNode.Ground).ToHashSet();
        if (a == b || !nodes.Contains(a) || !nodes.Contains(b))
        {
            throw new ArgumentException($"{a} and {b} must be two different nodes of the circuit.");
        }
    }

    private static CircuitSystem Try(Func<CircuitSystem> solve, string message)
    {
        try
        {
            return solve();
        }
        catch (InvalidOperationException e)
        {
            throw new InvalidOperationException($"{message} {e.Message}", e);
        }
    }
}
