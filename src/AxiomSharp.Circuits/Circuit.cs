using System.Collections;
using System.Runtime.CompilerServices;
using AxiomSharp.Control;

namespace AxiomSharp.Circuits;

/// <summary>
/// An immutable linear circuit: a list of elements between nodes, written as a collection,
/// <c>Circuit c = [new VoltageSource("V", "in", "0", u), new Resistor("R", "in", "0", r)];</c>, and extended with <c>+</c>.
/// </summary>
/// <remarks>
/// <para>
/// The analyses are modified nodal analysis: the unknowns are the node voltages and the currents of the elements that fix a voltage.
/// Element values are rational functions of letters with rational coefficients; the letter <c>s</c> is reserved for the Laplace variable.
/// </para>
/// <para>Capacitors and inductors start without charge and current unless they are given initial values.</para>
/// </remarks>
[CollectionBuilder(typeof(Circuit), nameof(Create))]
public sealed partial record Circuit : IEnumerable<CircuitElement>
{
    private readonly ImmutableArray<CircuitElement> _items;    // as written, chains included
    private readonly Wiring? _wiring;

    private Circuit(ImmutableArray<CircuitElement> items)
    {
        _items = items;
        var elements = items;
        if (items.Any(e => e is ChainEntry or PartEntry))
        {
            _wiring = new Wiring();
            elements = _wiring.Resolve(items);
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in elements)
        {
            ArgumentNullException.ThrowIfNull(element);
            ArgumentException.ThrowIfNullOrWhiteSpace(element.Name);
            if (!names.Add(element.Name))
            {
                throw new ArgumentException($"Two elements are named {element.Name}.", nameof(items));
            }

            if (element is CurrentControlledVoltageSource { Control: null } or CurrentControlledCurrentSource { Control: null }
                || (ValueOf(element) is null && element is not (IdealOpAmp or Mosfet or BipolarTransistor)))
            {
                throw new ArgumentException($"{element.Name} has no value or no controlling element.", nameof(items));
            }

            if (element is MutualInductance { FirstInductor: null } or MutualInductance { SecondInductor: null })
            {
                throw new ArgumentException($"{element.Name} has no coupled inductor.", nameof(items));
            }

            if (new[] { ValueOf(element), InitialOf(element), PhaseOf(element), FrequencyOf(element) }.Any(v => v?.GetVariables().Contains(S.Name) == true))
            {
                throw new ArgumentException($"The value of {element.Name} uses the letter s, which is reserved for the Laplace variable.", nameof(items));
            }
        }

        Elements = elements;
    }

    /// <summary>The Laplace variable $s$ of the s-domain results.</summary>
    public static VariableExpression S { get; } = Expression.Variable("s");

    /// <summary>The elements in the order they were added.</summary>
    public ImmutableArray<CircuitElement> Elements { get; }

    /// <summary>The circuit with the given elements (used by collection expressions).</summary>
    /// <exception cref="ArgumentException">Two elements share a name, or a value uses the letter <c>s</c>.</exception>
    public static Circuit Create(ReadOnlySpan<CircuitElement> elements) => new(elements.ToImmutableArray());

    /// <summary>The circuit with one more element.</summary>
    /// <exception cref="ArgumentException">The name is taken, or the value uses the letter <c>s</c>.</exception>
    public static Circuit operator +(Circuit circuit, CircuitElement element)
    {
        ArgumentNullException.ThrowIfNull(circuit);
        return new(circuit._items.Add(element));
    }

    /// <summary>The element with the given name.</summary>
    /// <exception cref="ArgumentException">There is none.</exception>
    public CircuitElement this[string name] =>
        Elements.FirstOrDefault(e => e.Name == name) ?? throw new ArgumentException($"There is no element named {name}.", nameof(name));

    /// <summary>
    /// The DC operating point, solved as a system of its own: capacitors are open and inductors are shorts. It is the state the
    /// circuit settles in only if all natural modes are stable.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A floating node, a loop of voltage sources and inductors, a cut set of current sources and capacitors, or no unique solution.
    /// </exception>
    /// <exception cref="NotSupportedException">A value is not a rational function, or the elimination exceeds the term limit.</exception>
    public DcOperatingPoint SolveDc() => new(CircuitSystem.Solve(this, dc: true, excited: null));

    /// <summary>
    /// The solution in the s-domain with the initial values of the capacitors and inductors (zero unless given). The value of an independent
    /// source is read as its Laplace transform.
    /// </summary>
    /// <exception cref="InvalidOperationException">A floating node, a loop of voltage sources, a cut set of current sources, or no unique solution.</exception>
    /// <exception cref="NotSupportedException">A value is not a rational function, or the elimination exceeds the term limit.</exception>
    public CircuitSolution SolveLaplace() => new(CircuitSystem.Solve(this, dc: false, excited: null));

    /// <summary>
    /// $H(s) = V_{\text{node}}(s) / U(s)$ for the independent source <paramref name="source"/> with all other independent sources off
    /// (voltage sources shorted, current sources opened). Common factors are cancelled, so judge internal stability by
    /// <see cref="ModePolynomial"/>, never by $H$; $H(0)$ is the steady state only if all modes are stable.
    /// </summary>
    /// <remarks>The conditions under which $H$ holds are those of <see cref="SolveLaplace"/>.</remarks>
    /// <exception cref="ArgumentException">The source is not an independent source, or a value has letters.</exception>
    /// <exception cref="InvalidOperationException">No unique solution, see <see cref="SolveLaplace"/>.</exception>
    public TransferFunction TransferFunction(string source, CircuitNode node) => Numeric(Excite(source), s => s.VoltageForm(node, CircuitNode.Ground));

    /// <summary>$H(s) = I_{\text{element}}(s) / U(s)$, the current through an element, see <see cref="TransferFunction(string, CircuitNode)"/>.</summary>
    /// <exception cref="ArgumentException">The source is not an independent source, the element is unknown, or a value has letters.</exception>
    public TransferFunction TransferFunction(string source, CircuitElement element) => Numeric(Excite(source), s => s.CurrentForm(Own(element)));

    /// <summary><see cref="TransferFunction(string, CircuitNode)"/> with letters as element values.</summary>
    /// <exception cref="ArgumentException">The source is not an independent source.</exception>
    public ParametricTransferFunction ParametricTransferFunction(string source, CircuitNode node) =>
        Parametric(Excite(source), s => s.VoltageForm(node, CircuitNode.Ground));

    /// <summary><see cref="TransferFunction(string, CircuitElement)"/> with letters as element values.</summary>
    /// <exception cref="ArgumentException">The source is not an independent source, or the element is unknown.</exception>
    public ParametricTransferFunction ParametricTransferFunction(string source, CircuitElement element) =>
        Parametric(Excite(source), s => s.CurrentForm(Own(element)));

    /// <summary>
    /// The impedance $Z(s)$ that the independent source <paramref name="source"/> sees at its terminals, with all other independent
    /// sources off: $Z = -V/I$ with the voltage and current of the source in the passive sign convention.
    /// </summary>
    /// <exception cref="ArgumentException">The element is not an independent source.</exception>
    /// <exception cref="InvalidOperationException">The impedance is infinite (no current flows), or no unique solution.</exception>
    public Expression InputImpedance(string source)
    {
        var system = Excite(source);
        var element = this[source];
        var current = system.Value(system.CurrentForm(element));
        if (current.IsZero)
        {
            throw new InvalidOperationException($"No current flows through {source}: the impedance is infinite.");
        }

        var voltage = system.Value(system.VoltageForm(element.First, element.Second));
        return (-voltage / current).ToExpression();
    }

    /// <summary>
    /// The determinant of the s-domain system (with denominators cleared): its roots are the natural frequencies of the circuit. It is
    /// kept uncancelled, so a mode that no transfer function shows is still a root. It is determined up to a factor without $s$.
    /// </summary>
    /// <exception cref="InvalidOperationException">No unique solution, see <see cref="SolveLaplace"/>.</exception>
    public Expression ModePolynomial() => CircuitSystem.Solve(this, dc: false, excited: string.Empty).Determinant.ToExpression();

    /// <summary>The Hurwitz conditions on the letters for all natural modes to decay, see <see cref="Routh.StabilityConditions"/>.</summary>
    /// <remarks>For a circuit with an ideal op-amp they speak about the equations only, not about a real amplifier.</remarks>
    /// <exception cref="NotSupportedException">The degree in $s$ exceeds 12.</exception>
    public HurwitzConditions StabilityConditions() => Routh.StabilityConditions(ModePolynomial(), S);

    /// <summary>Whether every natural mode decays (all roots of <see cref="ModePolynomial"/> in the open left half plane).</summary>
    /// <exception cref="ArgumentException">A value has letters; use <see cref="StabilityConditions"/>.</exception>
    /// <exception cref="NotSupportedException">The circuit has an ideal op-amp, whose model cannot tell the sign of the feedback.</exception>
    public bool IsInternallyStable()
    {
        if (Elements.OfType<IdealOpAmp>().Any())
        {
            throw new NotSupportedException("Stability is not checked for circuits with an ideal op-amp: the model does not see the polarity of its inputs.");
        }

        var modes = ModePolynomial();
        var letters = modes.GetVariables().Any(v => v != S.Name);
        return letters
            ? throw new ArgumentException("The values have letters: use StabilityConditions.")
            : modes.GetVariables().IsEmpty || Routh.Analyze(modes, S).IsStable;
    }

    /// <summary>Equal circuits have equal elements in the same order.</summary>
    public bool Equals(Circuit? other) => other is not null && Elements.SequenceEqual(other.Elements);

    /// <inheritdoc />
    public override int GetHashCode() => Elements.Aggregate(0, HashCode.Combine);

    /// <inheritdoc />
    public override string ToString() => string.Join("; ", Elements.Select(e => $"{e.Name} {e.First}-{e.Second}"));

    /// <inheritdoc />
    public IEnumerator<CircuitElement> GetEnumerator() => ((IEnumerable<CircuitElement>)Elements).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal static Expression? ValueOf(CircuitElement element) => element switch
    {
        Resistor r => r.Resistance,
        Capacitor c => c.Capacitance,
        Inductor l => l.Inductance,
        VoltageSource v => v.Voltage,
        CurrentSource i => i.Current,
        VoltageControlledVoltageSource e => e.Gain,
        VoltageControlledCurrentSource g => g.Transconductance,
        CurrentControlledVoltageSource h => h.Transresistance,
        CurrentControlledCurrentSource f => f.Gain,
        MutualInductance m => m.Mutual,
        IdealTransformer t => t.Ratio,
        _ => null,
    };

    internal static Expression? InitialOf(CircuitElement element) => element switch
    {
        Capacitor c => c.InitialVoltage.ValueOrNull,
        Inductor l => l.InitialCurrent.ValueOrNull,
        _ => null,
    };

    internal static Expression? PhaseOf(CircuitElement element) => element switch
    {
        VoltageSource v => v.Phase.ValueOrNull,
        CurrentSource i => i.Phase.ValueOrNull,
        _ => null,
    };

    internal static Expression? FrequencyOf(CircuitElement element) => element switch
    {
        VoltageSource v => v.AngularFrequency.ValueOrNull,
        CurrentSource i => i.AngularFrequency.ValueOrNull,
        _ => null,
    };

    private CircuitSystem Excite(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return this[source] is VoltageSource or CurrentSource
            ? CircuitSystem.Solve(this, dc: false, excited: source)
            : throw new ArgumentException($"{source} is not an independent source.", nameof(source));
    }

    private CircuitElement Own(CircuitElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return this[element.Name];
    }

    private TransferFunction Numeric(CircuitSystem system, Func<CircuitSystem, LinearForm> output)
    {
        var letters = Elements.Where(e => e is not (VoltageSource or CurrentSource))
            .Any(e => ValueOf(e)?.GetVariables().IsEmpty == false);
        if (letters)
        {
            throw new ArgumentException("The element values have letters: use ParametricTransferFunction.");
        }

        var h = system.Value(output(system));
        return new TransferFunction(Coefficients(h.Numerator), Coefficients(h.Denominator));
    }

    private static Polynomial<Rational> Coefficients(MultivariatePolynomial<Rational> p)
    {
        var coefficients = new Rational[p.Terms.Count == 0 ? 1 : p.Terms.Max(t => t.Monomial[0]) + 1];
        foreach (var (monomial, coefficient) in p.Terms)
        {
            coefficients[monomial[0]] += coefficient;
        }

        return Polynomial.Of(coefficients);
    }

    private static ParametricTransferFunction Parametric(CircuitSystem system, Func<CircuitSystem, LinearForm> output)
    {
        var h = system.Value(output(system));
        return new ParametricTransferFunction(h.Numerator.ToExpression(), h.Denominator.ToExpression(), S);
    }
}
