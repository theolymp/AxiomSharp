using AxiomSharp.Calculus;

namespace AxiomSharp.Circuits;

public sealed partial record Circuit
{
    /// <summary>
    /// The response for $t \gt 0$ from the initial values of the capacitors and inductors at $0^-$. The value of an independent source is
    /// its time function for $t \ge 0$: a value without $t$ is switched on at $t = 0$ (a step), a value with $t$ (for example
    /// $\sin 2t$) is transformed by <see cref="Transforms.Laplace"/>.
    /// </summary>
    /// <remarks>
    /// Where a loop of capacitors and voltage sources or a cut set of inductors and current sources does not fit the initial values, the
    /// voltages and currents jump at $t = 0$, charge and flux are conserved, and <see cref="TransientSolution.VoltageImpulses"/> reports
    /// the impulses.
    /// </remarks>
    /// <exception cref="NotSupportedException">The transform of a source is not a rational function of $s$ (a delayed step).</exception>
    /// <exception cref="InvalidOperationException">No unique solution, see <see cref="SolveLaplace"/>.</exception>
    public TransientSolution SolveTransient(VariableExpression t)
    {
        ArgumentNullException.ThrowIfNull(t);
        if (t.Name == S.Name || Elements.Where(e => e is not (VoltageSource or CurrentSource))
            .Any(e => ValueOf(e)?.GetVariables().Contains(t.Name) == true || InitialOf(e)?.GetVariables().Contains(t.Name) == true))
        {
            throw new ArgumentException($"{t.Name} must be a letter that only source values use (not s).", nameof(t));
        }

        var sources = Elements.Where(e => e is VoltageSource or CurrentSource).ToDictionary(
            e => e.Name,
            e => ValueOf(e)!.GetVariables().Contains(t.Name) ? Transforms.Laplace.Transform(ValueOf(e)!, t, S) : ValueOf(e)! / S,
            StringComparer.Ordinal);
        return new TransientSolution(CircuitSystem.Solve(this, dc: false, excited: null, new SystemOptions { Sources = sources, Time = t.Name }), t);
    }
}

/// <summary>
/// Time responses of a circuit for $t \gt 0$. Each voltage or current is $X(s) = \sum_k w_k s^k + R(s)$ with a proper $R$: the $w_k$ are
/// the weights of the impulses $\delta^{(k)}(t)$ at $t = 0$, and $\mathcal L^{-1}R$ is the time function after switching.
/// </summary>
public sealed partial class TransientSolution
{
    private readonly CircuitSystem _system;

    internal TransientSolution(CircuitSystem system, VariableExpression t)
    {
        (_system, Variable) = (system, t);

        // a leading coefficient in s with letters must not vanish either: it fixes the number of natural modes
        var lead = Coefficients(system.Determinant)[^1];
        Conditions = lead.IsConstant ? system.Conditions
            : [.. system.Conditions.Append(CircuitSystem.NotZero(lead.MakeMonic().ToExpression())).Distinct()];
    }

    /// <summary>The time variable.</summary>
    public VariableExpression Variable { get; }

    /// <summary>The conditions of the s-domain solution, and a nonzero leading coefficient of the determinant.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The Laplace transform of the node voltage.</summary>
    public Expression VoltageTransform(CircuitNode node) => Node(node).ToExpression();

    /// <summary>The Laplace transform of the element current.</summary>
    public Expression CurrentTransform(string element) => Element(element).ToExpression();

    /// <summary>The node voltage for $t \gt 0$.</summary>
    /// <exception cref="InvalidOperationException">The closed form depends on the signs of the letters: use <see cref="VoltageCases"/>.</exception>
    public Expression Voltage(CircuitNode node) => Single(VoltageCases(node), $"the voltage of {node}");

    /// <summary>The element current for $t \gt 0$.</summary>
    /// <exception cref="InvalidOperationException">The closed form depends on the signs of the letters: use <see cref="CurrentCases"/>.</exception>
    public Expression Current(string element) => Single(CurrentCases(element), $"the current of {element}");

    /// <summary>The node voltage for $t \gt 0$, one closed form per case of the letters, see <see cref="Transforms.Laplace.InverseCases"/>.</summary>
    public ParameterCases<Expression> VoltageCases(CircuitNode node) => Inverse(Split(Node(node)).Proper);

    /// <summary>The element current for $t \gt 0$, one closed form per case of the letters.</summary>
    public ParameterCases<Expression> CurrentCases(string element) => Inverse(Split(Element(element)).Proper);

    /// <summary>The node voltage at $0^+$, directly after switching.</summary>
    public Expression InitialVoltage(CircuitNode node) => Split(Node(node)).Start;

    /// <summary>The element current at $0^+$.</summary>
    public Expression InitialCurrent(string element) => Split(Element(element)).Start;

    /// <summary>The weights of $\delta(t), \delta'(t), \dots$ in the node voltage; empty without an impulse.</summary>
    public ImmutableArray<Expression> VoltageImpulses(CircuitNode node) => Split(Node(node)).Impulses;

    /// <summary>The weights of $\delta(t), \delta'(t), \dots$ in the element current; empty without an impulse.</summary>
    public ImmutableArray<Expression> CurrentImpulses(string element) => Split(Element(element)).Impulses;

    private Ratio Node(CircuitNode node) => _system.Value(_system.VoltageForm(node, CircuitNode.Ground));

    private Ratio Element(string element) => _system.Value(_system.CurrentForm(_system.Circuit[element]));

    private ParameterCases<Expression> Inverse(Ratio proper) =>
        Transforms.Laplace.InverseCases(proper.ToExpression(), Circuit.S, Variable);

    private static Expression Single(ParameterCases<Expression> cases, string what) => cases.Count == 1
        ? cases[0].Value
        : throw new InvalidOperationException($"The closed form of {what} depends on the signs of the letters ({cases.Count} cases): use the Cases method.");

    // polynomial division in s with coefficients that are rational functions of the other letters
    private (ImmutableArray<Expression> Impulses, Ratio Proper, Expression Start) Split(Ratio x)
    {
        var ring = _system.Ring;
        var s = new Ratio(ring.TryFromExpression(Circuit.S)!, ring.One);
        var numerator = Coefficients(x.Numerator);
        var denominator = Coefficients(x.Denominator);
        int m = denominator.Count - 1;
        var lead = new Ratio(denominator[m], ring.One);
        var quotient = new List<Ratio>();
        var rest = numerator.Select(c => new Ratio(c, ring.One)).ToList();
        for (int k = rest.Count - 1 - m; k >= 0 && !x.IsZero; k--)
        {
            var q = rest[k + m] / lead;
            quotient.Insert(0, q);
            for (int i = 0; i <= m; i++)
            {
                rest[k + i] -= q * new Ratio(denominator[i], ring.One);
            }
        }

        var remainder = _system.Zero;
        for (int i = Math.Min(rest.Count, m) - 1; i >= 0; i--)
        {
            remainder = (remainder * s) + rest[i];
        }

        var proper = remainder / new Ratio(x.Denominator, ring.One);
        var start = m > 0 && rest.Count >= m ? rest[m - 1] / lead : _system.Zero;
        while (quotient.Count > 0 && quotient[^1].IsZero)
        {
            quotient.RemoveAt(quotient.Count - 1);
        }

        return ([.. quotient.Select(q => q.ToExpression())], proper, start.ToExpression());
    }

    // by the power of s, the first variable of the ring
    private static List<MultivariatePolynomial<Rational>> Coefficients(MultivariatePolynomial<Rational> p)
    {
        var ring = p.Ring;
        var coefficients = new List<MultivariatePolynomial<Rational>> { ring.One - ring.One };
        foreach (var (monomial, coefficient) in p.Terms)
        {
            var term = ring.One * coefficient;
            for (int i = 1; i < ring.Variables.Count; i++)
            {
                if (monomial[i] > 0)
                {
                    term *= ring.TryFromExpression(Expression.Variable(ring.Variables[i]))!.Power(monomial[i]);
                }
            }

            while (coefficients.Count <= monomial[0])
            {
                coefficients.Add(ring.One - ring.One);
            }

            coefficients[monomial[0]] += term;
        }

        return coefficients;
    }
}
