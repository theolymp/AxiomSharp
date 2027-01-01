namespace AxiomSharp.Circuits;

/// <summary>Node voltages and element currents of a solved circuit, all in the passive sign convention of <see cref="CircuitElement"/>.</summary>
public abstract partial class CircuitResult
{
    private readonly CircuitSystem _system;

    private protected CircuitResult(CircuitSystem system) => _system = system;

    /// <summary>
    /// The conditions under which the results hold: no denominator or resistance of the input vanishes, and the determinant of the system
    /// is not zero.
    /// </summary>
    public ImmutableArray<Condition> Conditions => _system.Conditions;

    /// <summary>The determinant of the system with cleared denominators.</summary>
    public Expression Determinant => _system.Determinant.ToExpression();

    /// <summary>The voltage of a node against ground.</summary>
    /// <exception cref="ArgumentException">The circuit has no such node.</exception>
    public Expression Voltage(CircuitNode node) => Voltage(node, CircuitNode.Ground);

    /// <summary>The voltage $v_a - v_b$.</summary>
    /// <exception cref="ArgumentException">The circuit has no such node.</exception>
    public Expression Voltage(CircuitNode a, CircuitNode b) => _system.Value(_system.VoltageForm(a, b)).ToExpression();

    /// <summary>The current through the named element, from its first to its second terminal.</summary>
    /// <exception cref="ArgumentException">There is no such element.</exception>
    public Expression Current(string element) => Current(_system.Circuit[element]);

    /// <inheritdoc cref="Current(string)"/>
    public Expression Current(CircuitElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return _system.Value(_system.CurrentForm(_system.Circuit[element.Name])).ToExpression();
    }

    /// <summary>LaTeX: all node voltages and element currents.</summary>
    public string ToLatex()
    {
        var lines = _system.Nodes.Select(n => $"V_{{\\mathrm{{{Subscript(n.Name)}}}}} &= {Voltage(n).ToLatex()}")
            .Concat(_system.Circuit.Elements.Select(e => $"I_{{\\mathrm{{{Subscript(e.Name)}}}}} &= {Current(e).ToLatex()}"));
        return $"\\begin{{aligned}}{string.Join(" \\\\ ", lines)}\\end{{aligned}}";
    }

    // a second underscore, as in the names inside blocks, would be a double subscript
    private static string Subscript(string name) => name.Count(c => c == '_') > 1 ? name.Replace("_", @"\_") : name;

    /// <summary>The current through the secondary of an ideal transformer, into its <c>SecondaryFirst</c> terminal: $-n i_1$.</summary>
    /// <exception cref="ArgumentException">There is no ideal transformer of that name.</exception>
    public Expression SecondaryCurrent(string transformer) => _system.Circuit[transformer] is IdealTransformer t
        ? (-(t.Ratio * Current(t))).Simplify()
        : throw new ArgumentException($"{transformer} is not an ideal transformer.", nameof(transformer));

    private protected CircuitSystem System => _system;
}

/// <summary>The DC operating point of a circuit: capacitors open, inductors shorted.</summary>
public sealed partial class DcOperatingPoint : CircuitResult
{
    internal DcOperatingPoint(CircuitSystem system)
        : base(system)
    {
    }

    /// <summary>
    /// The power $p = v i$ the element absorbs; negative when it delivers power. Over all elements, controlled sources and op-amp outputs
    /// included, the sum is exactly zero.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such element.</exception>
    public Expression Power(string element)
    {
        var found = System.Circuit[element];
        if (found is IdealTransformer)
        {
            return Expression.Constant(Rational.Zero);    // v1 i1 + v2 i2 = n v2 i1 - v2 n i1
        }

        var v = System.Value(System.VoltageForm(found.First, found.Second));
        var i = System.Value(System.CurrentForm(found));
        return (v * i).ToExpression();
    }

    /// <inheritdoc cref="Power(string)"/>
    public Expression Power(CircuitElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return Power(element.Name);
    }
}

/// <summary>
/// The s-domain solution: all voltages and currents are rational functions of $s$ and the letters. There is no
/// power here: the transform of $v(t) i(t)$ is not the product of the transforms.
/// </summary>
public sealed class CircuitSolution : CircuitResult
{
    internal CircuitSolution(CircuitSystem system)
        : base(system)
    {
    }

    /// <summary>
    /// The natural-mode polynomial: <see cref="CircuitResult.Determinant"/>, uncancelled. All its roots must lie in the open left half
    /// plane for internal stability.
    /// </summary>
    public Expression ModePolynomial => Determinant;
}
