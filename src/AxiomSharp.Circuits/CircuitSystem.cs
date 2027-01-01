namespace AxiomSharp.Circuits;

// a quotient of polynomials in lowest terms
internal readonly record struct Ratio(MultivariatePolynomial<Rational> Numerator, MultivariatePolynomial<Rational> Denominator)
{
    public bool IsZero => Numerator.IsZero;

    public static Ratio Of(MultivariatePolynomial<Rational> n, MultivariatePolynomial<Rational> d)
    {
        var (cn, cd) = MultivariatePolynomials.Cancel(n, d);
        return new(cn, cd);
    }

    public static Ratio operator +(Ratio a, Ratio b) =>
        a.IsZero ? b : b.IsZero ? a
        : a.Denominator.Equals(b.Denominator) ? Of(a.Numerator + b.Numerator, a.Denominator)
        : Of((a.Numerator * b.Denominator) + (b.Numerator * a.Denominator), a.Denominator * b.Denominator);

    public static Ratio operator -(Ratio a) => new(-a.Numerator, a.Denominator);

    public static Ratio operator -(Ratio a, Ratio b) => a + (-b);

    public static Ratio operator *(Ratio a, Ratio b) => Of(a.Numerator * b.Numerator, a.Denominator * b.Denominator);

    public static Ratio operator /(Ratio a, Ratio b) => Of(a.Numerator * b.Denominator, a.Denominator * b.Numerator);

    // a number stays a plain constant
    public Expression ToExpression() =>
        Numerator.IsZero ? Expression.Constant(Rational.Zero)
        : Numerator.IsConstant && Denominator.IsConstant ? Expression.Constant(Numerator.LeadingCoefficient / Denominator.LeadingCoefficient)
        : MultivariatePolynomials.Quotient(Numerator, Denominator);
}

// sum of coefficient * unknown plus a constant
internal sealed class LinearForm
{
    public SortedDictionary<int, Ratio> Terms { get; } = [];

    public Ratio? Constant { get; private set; }

    public LinearForm Add(int unknown, Ratio coefficient)
    {
        Terms[unknown] = Terms.TryGetValue(unknown, out var old) ? old + coefficient : coefficient;
        return this;
    }

    public LinearForm Add(LinearForm other, Ratio factor)
    {
        foreach (var (unknown, coefficient) in other.Terms)
        {
            Add(unknown, factor * coefficient);
        }

        if (other.Constant is { } c)
        {
            Plus(factor * c);
        }

        return this;
    }

    public LinearForm Plus(Ratio constant)
    {
        Constant = Constant is { } old ? old + constant : constant;
        return this;
    }
}

internal sealed class CircuitSystem
{
    private const int MaxTerms = 5000;

    private readonly Dictionary<CircuitNode, int> _nodes = [];
    private readonly Dictionary<string, LinearForm> _currents = new(StringComparer.Ordinal);
    private readonly Ratio _one;
    private MultivariatePolynomial<Rational>[,] _solution = new MultivariatePolynomial<Rational>[0, 0];

    private CircuitSystem(Circuit circuit, MultivariatePolynomialRing ring)
    {
        Ring = ring;
        Circuit = circuit;
        _one = new(ring.One, ring.One);
        Determinant = ring.One;
    }

    public Circuit Circuit { get; }

    public MultivariatePolynomialRing Ring { get; }

    // every equation is a linear form that vanishes
    public List<(string Name, LinearForm Form)> Equations { get; } = [];

    public int Unknowns { get; private set; }

    // the matrix entries of the equations have no denominators in s
    public Ratio Zero => new(Ring.One - Ring.One, Ring.One);

    public MultivariatePolynomial<Rational> Determinant { get; private set; }

    public ImmutableArray<Condition> Conditions { get; private set; }

    public IEnumerable<CircuitNode> Nodes => _nodes.OrderBy(p => p.Value).Select(p => p.Key);

    // excited: null solves with the source values (and the initial values); otherwise that source is 1 and every other one 0
    public static CircuitSystem Solve(Circuit circuit, bool dc, string? excited, SystemOptions? options = null)
    {
        circuit.EnsureConnected();
        options ??= new();
        CircuitGraph.Check(circuit, dc);
        if (excited is null && !options.Phasor)
        {
            var phasor = circuit.Elements.FirstOrDefault(e => Circuit.PhaseOf(e) is not null || Circuit.FrequencyOf(e) is not null);
            if (phasor is not null)
            {
                throw new NotSupportedException($"{phasor.Name} has a phase or a frequency, which only SolveAc reads: give a time function to SolveTransient instead.");
            }
        }

        var expressions = circuit.Elements.SelectMany(e => new[] { Circuit.ValueOf(e), dc || excited is not null ? null : Circuit.InitialOf(e) })
            .Concat(options.Sources?.Values.Cast<Expression?>() ?? []);
        SymbolIsolation.RequireDistinctNames(expressions);
        var letters = expressions.SelectMany(e => e?.GetVariables() ?? []).Concat(options.Letters)
            .Where(v => v != Circuit.S.Name && (options.Time is null || v != options.Time))
            .Distinct().Order(StringComparer.Ordinal);
        var ring = options.Ring;
        if (ring is null)
        {
            ring = new MultivariatePolynomialRing(MonomialOrder.Lex, [Circuit.S.Name, .. letters]);
            // the results carry the variables that went into the circuit
            ring.Resolve(expressions.SelectMany(e => e?.GetSymbols() ?? []));
        }

        var system = new CircuitSystem(circuit, ring);
        system.Build(ring, dc, excited, options);
        return system;
    }

    public LinearForm VoltageForm(CircuitNode a, CircuitNode b)
    {
        (a, b) = (Circuit.NodeOf(a), Circuit.NodeOf(b));
        var form = new LinearForm();
        if (Index(a) is { } i)
        {
            form.Add(i, _one);
        }

        if (Index(b) is { } j)
        {
            form.Add(j, -_one);
        }

        return form;
    }

    public LinearForm CurrentForm(CircuitElement element) => _currents[element.Name];

    public Ratio Value(LinearForm form)
    {
        var sum = new Ratio(_one.Numerator - _one.Numerator, _one.Numerator);
        foreach (var (unknown, coefficient) in form.Terms)
        {
            sum += coefficient * new Ratio(_solution[unknown, 0], _one.Numerator);
        }

        if (form.Constant is { } c)
        {
            sum += c * new Ratio(Determinant, _one.Numerator);
        }

        return Ratio.Of(sum.Numerator, sum.Denominator * Determinant);
    }

    public Ratio Parse(Expression value)
    {
        var (n, d) = MultivariatePolynomials.ToQuotient(Ring, value, Divisors);
        return Ratio.Of(n, d);
    }

    public Ratio One => _one;

    public static Condition NotZero(Expression e) => new Condition.Relation(e, RelationKind.NotEqual, Expression.Constant(Rational.Zero));

    private int? Index(CircuitNode node) =>
        node.IsGround ? null
        : _nodes.TryGetValue(node, out int i) ? i
        : throw new ArgumentException($"The circuit has no node {node}.", nameof(node));

    private void Build(MultivariatePolynomialRing ring, bool dc, string? excited, SystemOptions options)
    {
        var divisors = new List<MultivariatePolynomial<Rational>>();
        var zero = new Ratio(ring.One - ring.One, ring.One);
        var s = new Ratio(ring.TryFromExpression(Circuit.S)!, ring.One);
        var unknowns = new List<string>();
        foreach (var node in Circuit.Elements.SelectMany(CircuitGraph.Terminals).Where(n => !n.IsGround))
        {
            if (_nodes.TryAdd(node, unknowns.Count))
            {
                unknowns.Add($"V_{node.Name}");
            }
        }

        Ratio Parse(Expression value)
        {
            var (n, d) = MultivariatePolynomials.ToQuotient(ring, value, divisors);
            return Ratio.Of(n, d);
        }

        var values = new Dictionary<string, Ratio>(StringComparer.Ordinal);
        var branches = new List<(CircuitElement Element, int Unknown)>();
        foreach (var element in Circuit.Elements)
        {
            if (element is VoltageSource or CurrentSource && excited is not null)
            {
                values[element.Name] = element.Name == excited ? _one : zero;
            }
            else if (options.Sources is { } sources && sources.TryGetValue(element.Name, out var transform))
            {
                values[element.Name] = Parse(transform);
            }
            else if (Circuit.ValueOf(element) is { } value)
            {
                values[element.Name] = Parse(value);
            }

            if (element is VoltageSource or Inductor or VoltageControlledVoltageSource or CurrentControlledVoltageSource
                or CurrentControlledCurrentSource or IdealOpAmp or IdealTransformer)
            {
                branches.Add((element, unknowns.Count));
                _currents[element.Name] = new LinearForm().Add(unknowns.Count, _one);
                unknowns.Add($"I_{element.Name}");
            }
        }

        bool initial = !dc && excited is null;
        Ratio Initial(CircuitElement element) => initial && Circuit.InitialOf(element) is { } start ? Parse(start) : zero;
        foreach (var element in Circuit.Elements)
        {
            switch (element)
            {
                case Resistor r:
                    var resistance = values[r.Name];
                    if (resistance.IsZero)
                    {
                        throw new ArgumentException($"The resistance of {r.Name} is zero: use a voltage source of 0 for a wire.");
                    }

                    if (!resistance.Numerator.IsConstant && !divisors.Contains(resistance.Numerator.MakeMonic()))
                    {
                        divisors.Add(resistance.Numerator.MakeMonic());
                    }

                    _currents[r.Name] = new LinearForm().Add(VoltageForm(r.First, r.Second), _one / resistance);
                    break;
                case Capacitor c:
                    var charged = new LinearForm();
                    if (!dc)
                    {
                        charged.Add(VoltageForm(c.First, c.Second), s * values[c.Name]);
                        if (Initial(c) is { IsZero: false } v0)
                        {
                            charged.Plus(-(values[c.Name] * v0));
                        }
                    }

                    _currents[c.Name] = charged;
                    break;
                case CurrentSource i:
                    _currents[i.Name] = new LinearForm().Plus(values[i.Name]);
                    break;
                case MutualInductance m:
                    CheckCoupling(m, values);
                    _currents[m.Name] = new LinearForm();
                    break;
                case VoltageControlledCurrentSource g:
                    _currents[g.Name] = new LinearForm().Add(VoltageForm(g.ControlPositive, g.ControlNegative), values[g.Name]);
                    break;
            }
        }

        var equations = Equations;
        foreach (var (node, _) in _nodes.OrderBy(p => p.Value))
        {
            var balance = new LinearForm();
            foreach (var element in Circuit.Elements)
            {
                if (element.First == node)
                {
                    balance.Add(_currents[element.Name], _one);
                }

                if (element.Second == node)
                {
                    balance.Add(_currents[element.Name], -_one);
                }

                if (element is IdealTransformer t)
                {
                    // the secondary current is -n times the primary one
                    if (t.SecondaryFirst == node)
                    {
                        balance.Add(_currents[t.Name], -values[t.Name]);
                    }

                    if (t.SecondarySecond == node)
                    {
                        balance.Add(_currents[t.Name], values[t.Name]);
                    }
                }
            }

            equations.Add(($"Current balance at node {node.Name}", balance));
        }

        // V = sL i - L i(0) + the same terms with M for every coupled inductor
        LinearForm Flux(LinearForm form, Inductor l)
        {
            if (Initial(l) is { IsZero: false } own)
            {
                form.Plus(values[l.Name] * own);
            }

            foreach (var m in Circuit.Elements.OfType<MutualInductance>())
            {
                var other = m.FirstInductor == l.Name ? m.SecondInductor : m.SecondInductor == l.Name ? m.FirstInductor : null;
                if (other is null)
                {
                    continue;
                }

                form.Add(_currents[other], -(s * values[m.Name]));
                if (Initial(Circuit[other]) is { IsZero: false } start)
                {
                    form.Plus(values[m.Name] * start);
                }
            }

            return form;
        }

        foreach (var (element, unknown) in branches)
        {
            var across = VoltageForm(element.First, element.Second);
            var form = element switch
            {
                VoltageSource v => across.Plus(-values[v.Name]),
                Inductor l => dc ? across : Flux(across.Add(unknown, -(s * values[l.Name])), l),
                IdealTransformer t => values[t.Name].IsZero
                    ? throw new ArgumentException($"The turns ratio of {t.Name} is zero.")
                    : across.Add(VoltageForm(t.SecondaryFirst, t.SecondarySecond), -values[t.Name]),
                VoltageControlledVoltageSource e => across.Add(VoltageForm(e.ControlPositive, e.ControlNegative), -values[e.Name]),
                CurrentControlledVoltageSource h => across.Add(Controlling(h, h.Control), -values[h.Name]),
                CurrentControlledCurrentSource f => new LinearForm().Add(unknown, _one).Add(Controlling(f, f.Control), -values[f.Name]),
                IdealOpAmp o => VoltageForm(o.NonInverting, o.Inverting),
                _ => throw new InvalidOperationException($"Unknown element {element.Name}."),
            };
            equations.Add(($"Equation of {element.Name}", form));
        }

        int n = unknowns.Count;
        Unknowns = n;
        Divisors = divisors;
        if (options.AssembleOnly)
        {
            return;
        }

        var matrix = new MultivariatePolynomial<Rational>[n, n];
        var right = new MultivariatePolynomial<Rational>[n, 1];
        for (int row = 0; row < n; row++)
        {
            var (name, form) = equations[row];
            if (Steps.IsRecording)
            {
                Steps.AddFormula(name, $"{Latex(form, unknowns)} = 0");
            }

            var common = form.Terms.Values.Append(form.Constant ?? zero)
                .Aggregate(ring.One, (l, q) => q.Denominator.IsConstant ? l : MultivariatePolynomials.Lcm(l, q.Denominator));
            MultivariatePolynomial<Rational> Cleared(Ratio q) => q.Numerator * MultivariatePolynomials.DivideExact(common, q.Denominator);
            for (int column = 0; column < n; column++)
            {
                matrix[row, column] = form.Terms.TryGetValue(column, out var q) ? Cleared(q) : zero.Numerator;
            }

            right[row, 0] = -Cleared(form.Constant ?? zero);
        }

        if (n > 0)
        {
            var (determinant, solution) = MultivariatePolynomials.SolveFractionFree(matrix, right, MaxTerms)
                ?? throw new InvalidOperationException(
                    $"The circuit has no unique solution{(dc ? " at DC" : string.Empty)}: the determinant of its equations is identically zero.");
            Determinant = determinant;
            _solution = solution;
        }

        Conditions =
        [
            .. divisors.Append(Determinant.IsConstant ? ring.One : Determinant.MakeMonic()).Where(p => !p.IsConstant).Distinct()
                .Select(p => NotZero(p.ToExpression())),
            .. _coupling,
        ];
        for (int unknown = 0; Steps.IsRecording && unknown < n; unknown++)
        {
            Steps.AddFormula("Solution", $"{Name(unknowns[unknown])} = {Value(new LinearForm().Add(unknown, _one)).ToExpression().ToLatex()}");
        }
    }

    public List<MultivariatePolynomial<Rational>> Divisors { get; private set; } = [];

    // |M| must not exceed sqrt(L1 L2), else the stored energy could be negative
    // passivity of coupled inductors with letters
    private readonly List<Condition> _coupling = [];

    private void CheckCoupling(MutualInductance m, Dictionary<string, Ratio> values)
    {
        if (m.FirstInductor == m.SecondInductor
            || Circuit.Elements.FirstOrDefault(e => e.Name == m.FirstInductor) is not Inductor first
            || Circuit.Elements.FirstOrDefault(e => e.Name == m.SecondInductor) is not Inductor second)
        {
            throw new ArgumentException($"{m.Name} must couple two different inductors of the circuit, not {m.FirstInductor} and {m.SecondInductor}.");
        }

        if (Circuit.Elements.OfType<MutualInductance>().Any(o => o.Name != m.Name
            && ((o.FirstInductor == first.Name && o.SecondInductor == second.Name) || (o.FirstInductor == second.Name && o.SecondInductor == first.Name))))
        {
            throw new ArgumentException($"{first.Name} and {second.Name} are coupled twice.");
        }

        var margin = (values[first.Name] * values[second.Name]) - (values[m.Name] * values[m.Name]);
        if (margin.Numerator.IsConstant && margin.Denominator.IsConstant && !margin.IsZero
            && (margin.Numerator.LeadingCoefficient / margin.Denominator.LeadingCoefficient).IsNegative)
        {
            throw new ArgumentException($"{m.Name}: the square of the mutual inductance exceeds {first.Name} times {second.Name} (coupling factor above 1).");
        }

        if (!margin.Numerator.IsConstant || !margin.Denominator.IsConstant)
        {
            _coupling.Add(new Condition.Relation(margin.ToExpression(), RelationKind.GreaterOrEqual, Expression.Constant(Rational.Zero)));
        }
    }

    private LinearForm Controlling(CircuitElement source, string control) =>
        _currents.TryGetValue(control, out var form) ? form
        : throw new ArgumentException($"{source.Name} is controlled by the current of {control}, which is not an element of the circuit.");

    private static string Name(string unknown) => $"{unknown[0]}_{{\\mathrm{{{unknown[2..]}}}}}";

    private static string Latex(LinearForm form, List<string> unknowns)
    {
        var parts = form.Terms.Where(t => !t.Value.IsZero)
            .Select(t => $"\\left({t.Value.ToExpression().ToLatex()}\\right) {Name(unknowns[t.Key])}")
            .Concat(form.Constant is { IsZero: false } c ? [c.ToExpression().ToLatex()] : []);
        var sum = string.Join(" + ", parts);
        return sum.Length == 0 ? "0" : sum;
    }
}

internal sealed record SystemOptions
{
    // transforms that replace the source values (transient analysis)
    public Dictionary<string, Expression>? Sources { get; init; }

    // letters that the ring needs beyond those of the elements
    public IReadOnlyList<string> Letters { get; init; } = [];

    // the time variable of source functions, which is no letter of the circuit
    public string? Time { get; init; }

    public bool Phasor { get; init; }

    // shared by several solves whose results are added
    public MultivariatePolynomialRing? Ring { get; init; }

    public bool AssembleOnly { get; init; }
}
