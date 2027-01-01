namespace AxiomSharp.Dynamics;

/// <summary>One nullcline: the points where the rate of <see cref="State"/> vanishes.</summary>
/// <param name="State">The state whose rate is zero on the nullcline.</param>
/// <param name="Equation">The rate; the nullcline is the set where it equals 0.</param>
public sealed record Nullcline(VariableExpression State, Expression Equation)
{
    /// <inheritdoc/>
    public override string ToString() => $"{State}' = 0: {Equation} = 0";
}

/// <summary>
/// An autonomous system $x_i' = f_i(x_1, \dots, x_n)$. The states are variables, every other letter of the right-hand sides
/// is a parameter: <c>new DynamicalSystem((x, a * x - b * x * y), (y, -c * y + d * x * y))</c>.
/// </summary>
/// <remarks>
/// <para>
/// Everything is exact. What is not proved is reported as undecided or incomplete, never guessed. Signs of expressions
/// with parameters follow from their domains (<c>Var.New(Domain.PositiveReals)</c>) and from
/// <see cref="Assumptions.That"/>; domains of states do not remove fixed points.
/// </para>
/// </remarks>
public sealed partial class DynamicalSystem
{
    private readonly ImmutableArray<Expression> _rates;

    /// <summary>The system with the given states and their rates of change.</summary>
    /// <exception cref="ArgumentException">
    /// No state, a state twice, two different variables of one name, a derivative in a right-hand side, or a parameter named
    /// <c>t</c> or <c>time</c>: an explicit time is not supported.
    /// </exception>
    public DynamicalSystem(params ReadOnlySpan<(VariableExpression State, Expression Rate)> equations)
    {
        if (equations.IsEmpty)
        {
            throw new ArgumentException("A dynamical system needs at least one state.", nameof(equations));
        }

        var states = ImmutableArray.CreateBuilder<VariableExpression>(equations.Length);
        var rates = ImmutableArray.CreateBuilder<Expression>(equations.Length);
        foreach (var (state, rate) in equations)
        {
            ArgumentNullException.ThrowIfNull(state, nameof(equations));
            ArgumentNullException.ThrowIfNull(rate, nameof(equations));
            if (states.Any(s => s.Symbol == state.Symbol))
            {
                throw new ArgumentException($"The state {state} has two equations.", nameof(equations));
            }

            states.Add(state);
            rates.Add(rate);
        }

        States = states.MoveToImmutable();
        _rates = rates.MoveToImmutable();
        var symbols = _rates.SelectMany(r => r.GetSymbols()).Concat(States.Select(s => s.Symbol)).Distinct().ToList();
        if (symbols.GroupBy(s => new VariableExpression(s).Name).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new ArgumentException($"Two different variables are named {twice.Key}: give them different names.", nameof(equations));
        }

        Parameters = [.. symbols.Where(s => States.All(x => x.Symbol != s)).Select(s => new VariableExpression(s))];
        if (Parameters.FirstOrDefault(p => p.Name is "t" or "time") is { } time)
        {
            throw new ArgumentException(
                $"The right-hand sides depend on {time}, taken as the time: only autonomous systems are supported. "
                + "Make the time a state with rate 1, or rename the parameter.", nameof(equations));
        }

        if (_rates.Any(HasDerivative))
        {
            throw new ArgumentException("A right-hand side contains a derivative: write higher order equations as a system.", nameof(equations));
        }

        static bool HasDerivative(Expression e) => e.GetType().Name.Contains("Derivative", StringComparison.Ordinal) || e.GetChildren().Any(HasDerivative);
    }

    /// <summary>The states in the order of the equations.</summary>
    public ImmutableArray<VariableExpression> States { get; }

    /// <summary>The letters of the right-hand sides that are no states.</summary>
    public ImmutableArray<VariableExpression> Parameters { get; }

    /// <summary>The number of states.</summary>
    public int Dimension => States.Length;

    /// <summary>The rate of change of the state.</summary>
    /// <exception cref="KeyNotFoundException">It is not a state of the system.</exception>
    public Expression this[VariableExpression state] => _rates[IndexOf(state)];

    private int IndexOf(VariableExpression state)
    {
        ArgumentNullException.ThrowIfNull(state);
        for (int i = 0; i < States.Length; i++)
        {
            if (States[i].Symbol == state.Symbol)
            {
                return i;
            }
        }

        throw new KeyNotFoundException($"{state} is not a state of the system.");
    }

    /// <summary>The Jacobian matrix $J_{ij} = \partial f_i / \partial x_j$.</summary>
    public Matrix<Expression> Jacobian
    {
        get
        {
            var j = new Expression[Dimension, Dimension];
            for (int r = 0; r < Dimension; r++)
            {
                for (int c = 0; c < Dimension; c++)
                {
                    j[r, c] = Derivative(_rates[r], States[c]);
                }
            }

            return new Matrix<Expression>(j);
        }
    }

    private static Expression Derivative(Expression f, VariableExpression x)
    {
        using (Steps.Suppress())
        {
            return Proof.Normal(f.Differentiate(x));
        }
    }

    /// <summary>The divergence $\sum_i \partial f_i / \partial x_i$: the relative rate at which the flow changes volumes.</summary>
    public Expression Divergence
        => Proof.Normal(_rates.Select((f, i) => Derivative(f, States[i])).Aggregate((a, b) => a + b));

    /// <summary>The nullclines, one per state.</summary>
    public ImmutableArray<Nullcline> Nullclines => [.. _rates.Select((f, i) => new Nullcline(States[i], f))];

    /// <summary>
    /// The derivative of $h$ along the solutions, $\dot h = \sum_i \frac{\partial h}{\partial x_i} f_i$.
    /// </summary>
    public Expression AlongFlow(Expression h)
    {
        ArgumentNullException.ThrowIfNull(h);
        return Proof.Normal(_rates.Select((f, i) => Derivative(h, States[i]) * f).Aggregate((a, b) => a + b));
    }

    /// <summary>
    /// Checks exactly whether $h$ is a first integral: not constant, and constant along every solution. It holds only if
    /// $\dot h$ simplifies to 0.
    /// </summary>
    public FirstIntegralCheck Check(Expression h)
    {
        ArgumentNullException.ThrowIfNull(h);
        var gradient = States.Select(x => Derivative(h, x)).ToList();
        var rate = AlongFlow(h);
        if (gradient.All(Proof.IsZero))
        {
            return new(FlowVerdict.Fails, rate, null, "it does not depend on the states: a constant is no first integral");
        }

        if (rate is ConstantExpression { Value.IsZero: true })
        {
            if (!gradient.Any(g => Proof.IsNotIdenticallyZero(g, States)))
            {
                return new(FlowVerdict.Undecided, rate, null, "it is not proved that the expression depends on the states");
            }

            return new(FlowVerdict.Holds, rate, new FirstIntegral(h, "its derivative along the flow is 0"), "its derivative along the flow is 0");
        }

        return Proof.IsNotIdenticallyZero(rate, States)
            ? new(FlowVerdict.Fails, rate, null, $"its derivative along the flow is {rate}")
            : new(FlowVerdict.Undecided, rate, null, $"it is not decided whether {rate} vanishes identically");
    }

    /// <inheritdoc cref="Check(Expression)"/>
    public FirstIntegralCheck Check(FirstIntegral integral)
    {
        ArgumentNullException.ThrowIfNull(integral);
        return Check(integral.Value);
    }

    /// <summary>
    /// Whether the plane system has the form $x' = \partial H/\partial y$, $y' = -\partial H/\partial x$ on the whole plane.
    /// A vanishing divergence gives such a function only on a simply connected domain, so right-hand sides with singularities
    /// stay undecided.
    /// </summary>
    /// <exception cref="InvalidOperationException">The system does not have two states.</exception>
    public HamiltonianCheck Hamiltonian()
    {
        if (Dimension != 2)
        {
            throw new InvalidOperationException($"The Hamiltonian test is for two states, this system has {Dimension}.");
        }

        var divergence = Divergence;
        if (divergence is not ConstantExpression { Value.IsZero: true })
        {
            return Proof.IsNotIdenticallyZero(divergence, States)
                ? new(FlowVerdict.Fails, null, $"the divergence {divergence} does not vanish")
                : new(FlowVerdict.Undecided, null, $"it is not decided whether the divergence {divergence} vanishes");
        }

        if (_rates.Any(f => Proof.Domain(f) is not { } parts || parts.Any(p => States.Any(x => p.Part.GetVariables().Contains(x.Name)))))
        {
            return new(FlowVerdict.Undecided, null, "the divergence vanishes, but the right-hand sides are not known to be smooth on the whole plane");
        }

        var (x, y) = (States[0], States[1]);
        if (Integrate(_rates[0], y) is { } first && Integrate(Proof.Normal(-_rates[1] - Derivative(first, x)), x) is { } second)
        {
            var h = Proof.Normal(first + second);
            if (Proof.IsZero(Derivative(h, y) - _rates[0]) && Proof.IsZero(Derivative(h, x) + _rates[1]))
            {
                return new(FlowVerdict.Holds, h, "the divergence vanishes on the whole plane");
            }
        }

        return new(FlowVerdict.Holds, null, "the divergence vanishes on the whole plane; no closed form of H was found");
    }

    private static Expression? Integrate(Expression f, VariableExpression x)
    {
        try
        {
            using (Steps.Suppress())
            {
                return f is ConstantExpression { Value.IsZero: true } ? f : SymbolicIntegration.Integrate(f, (Expression)x);
            }
        }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// The fixed points, where every rate vanishes: single points, families with integer parameters and sets.
    /// <see cref="FixedPointSet.Status"/> says whether they are all.
    /// </summary>
    public FixedPointSet FixedPoints() => FixedPoints(SolverOptions.Default);

    /// <summary>
    /// The fixed points with a <see cref="SolverOptions.WorkLimit"/> and cancellation. A reached limit ends the search: the
    /// points found until then are returned, <see cref="FixedPointSet.Limit"/> says where it stopped, and the status is not
    /// <see cref="SolutionStatus.Complete"/>. The limit covers the search, not the classification of what it found.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The work limit is not positive.</exception>
    public FixedPointSet FixedPoints(SolverOptions options, CancellationToken cancellationToken = default)
    {
        var budget = WorkBudget.For(options, cancellationToken);
        var search = new FixedPointSearch();
        using (Steps.Suppress())
        {
            WorkBudget.Run(budget, () => search.Run(_rates, States));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var points = new List<FixedPoint>();
        var families = new List<FixedPointFamily>();
        var sets = new List<FixedSet>();
        // an exhausted search is never complete, also if a handler swallowed the exception
        var status = budget?.Reached is null ? search.Status : SolutionStatus.Partial;
        foreach (var found in search.Results)
        {
            // the search clears denominators: first drop what lies outside the domain, nothing may be inserted there
            if (Defined(found) is not { } conditions)
            {
                continue;
            }

            if (found is { IsExact: true, Equations.Count: 0, Free.Count: 0, Parameters.Count: 0 } && !Solves(found.Values))
            {
                status = SolutionStatus.Partial;
                continue;
            }

            if (found.Equations.Count > 0 || found.Free.Count > 0)
            {
                if (!sets.Any(s => Same(s.Values, found.Values) && s.Equations.SequenceEqual(found.Equations)))
                {
                    sets.Add(new FixedSet(found.Values, found.Free, found.Equations, conditions));
                }
            }
            else if (found.Parameters.Count > 0)
            {
                if (!families.Any(f => Same(f.Values, found.Values)))
                {
                    families.Add(FixedPointFamily.Of(this, found.Values, found.Parameters, conditions));
                }
            }
            else if (!points.Any(p => Same(p.Values, found.Values)))
            {
                points.Add(Classify(found.Values, conditions, found.IsExact));
            }
        }

        if (status == SolutionStatus.Partial && points.Count + families.Count + sets.Count == 0)
        {
            status = SolutionStatus.Unknown;
        }

        // nothing is listed twice: sets inside other sets, points inside sets or families
        for (int i = sets.Count - 1; i >= 0; i--)
        {
            if (sets.Where((_, k) => k != i).Any(outer => Within(outer, sets[i].Values, sets[i].Equations, sets[i].Conditions)))
            {
                sets.RemoveAt(i);
            }
        }

        points.RemoveAll(p => p.IsExact && sets.Any(s => Within(s, p.Values, [], p.Conditions)));
        points.RemoveAll(p =>
        {
            if (!p.IsExact)
            {
                return false;
            }

            for (int i = 0; i < families.Count; i++)
            {
                if (p.Conditions.All(families[i].Conditions.Contains) && families[i].Absorb(p))
                {
                    return true;
                }
            }

            return false;
        });
        return new FixedPointSet(status, [.. points], [.. families], [.. sets], [.. search.Excluded.Distinct()]) { Limit = budget?.Reached };
    }

    // every point with these values and equations lies on the outer set
    private static bool Within(FixedSet outer, IImmutableDictionary<VariableExpression, Expression> values,
        IReadOnlyList<Expression> equations, ImmutableArray<Condition> conditions)
        => outer.Conditions.All(conditions.Contains)
            && outer.Values.All(v => Proof.IsZero(At(v.Value, values) - At(v.Key, values)))
            && outer.Equations.All(e => Proof.IsZero(At(e, values)) || equations.Any(f => Proof.IsZero(At(e, values) - f)));

    // inserting the candidate: false if a rate divides by zero or provably does not vanish
    private bool Solves(IImmutableDictionary<VariableExpression, Expression> values)
    {
        foreach (var rate in _rates)
        {
            var there = At(rate, values).Simplify();
            var frame = new Frame(there);
            if (frame.Quotient(there) is not { } q)
            {
                if (values.Values.Any(v => new Frame(v).Quotient(v) is null))
                {
                    return false;
                }

                continue;
            }

            if (!q.Num.IsZero && (frame.Atoms.Count == 0 || Proof.Sign(there) is 1 or -1))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Same(IImmutableDictionary<VariableExpression, Expression> a, IImmutableDictionary<VariableExpression, Expression> b)
        => a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var v) && Proof.IsZero(p.Value - v));

    // simultaneous for values that contain no state
    internal static Expression At(Expression e, IReadOnlyDictionary<VariableExpression, Expression> values)
    {
        foreach (var (x, v) in values)
        {
            if (!v.Equals(x))
            {
                e = e.Substitute(x.Name, v);
            }
        }

        return e;
    }

    // the conditions under which the right-hand sides are defined there; null if they are provably not
    internal ImmutableArray<Condition>? Defined(FixedPointSearch.Found found)
    {
        var conditions = found.Conditions.ToList();
        int first = conditions.Count;

        // inner parts first: an outer part cannot be evaluated where an inner denominator vanishes
        foreach (var (part, kind) in _rates.SelectMany(f => Proof.Domain(f) ?? []).Reverse().Distinct())
        {
            if (kind == DomainKind.Kink)
            {
                continue;
            }

            var there = At(part, found.Values);
            var sign = Proof.Sign(there);
            if (sign is { } s)
            {
                if ((s == 0 && kind != DomainKind.Root) || (s < 0 && kind != DomainKind.NonZero))
                {
                    return null;
                }
            }
            else
            {
                var relation = kind switch
                {
                    DomainKind.Positive => RelationKind.Greater,
                    DomainKind.Root => RelationKind.GreaterOrEqual,
                    _ => RelationKind.NotEqual,
                };
                conditions.Insert(first, new Condition.Relation(Proof.Normal(there), relation, Proof.Zero));
            }
        }

        return [.. conditions.Distinct()];
    }

    /// <summary>The classified fixed point with the given values: <c>system.At((x, c / d), (y, a / b))</c>.</summary>
    /// <exception cref="ArgumentException">
    /// Not one value per state, or it is not proved that every rate vanishes there and that the rates are defined there.
    /// </exception>
    public FixedPoint At(params ReadOnlySpan<(VariableExpression State, Expression Value)> point)
    {
        var values = new Dictionary<VariableExpression, Expression>();
        foreach (var (state, value) in point)
        {
            var x = States[IndexOf(state)];
            if (!values.TryAdd(x, value))
            {
                throw new ArgumentException($"{x} is given twice.", nameof(point));
            }

            if (value.GetVariables().Intersect(States.Select(s => s.Name)).Any())
            {
                throw new ArgumentException($"The value of {x} contains a state.", nameof(point));
            }
        }

        if (values.Count != Dimension)
        {
            throw new ArgumentException($"A point needs a value for each of the {Dimension} states.", nameof(point));
        }

        var map = values.ToImmutableDictionary();
        var found = new FixedPointSearch.Found(map, [], [], [], [], true);
        var conditions = Defined(found)
            ?? throw new ArgumentException("The right-hand sides are not defined at this point.", nameof(point));
        for (int i = 0; i < Dimension; i++)
        {
            if (!Proof.IsZero(At(_rates[i], map)))
            {
                throw new ArgumentException($"It is not a proved fixed point: the rate of {States[i]} is {Proof.Normal(At(_rates[i], map))} there.", nameof(point));
            }
        }

        return Classify(map, conditions, true);
    }

    internal FixedPoint Classify(IImmutableDictionary<VariableExpression, Expression> values, ImmutableArray<Condition> conditions, bool isExact)
        => FixedPoint.Create(this, values, conditions, isExact);

    internal bool IsAffine(Matrix<Expression> jacobian)
    {
        for (int r = 0; r < Dimension; r++)
        {
            for (int c = 0; c < Dimension; c++)
            {
                if (States.Any(x => jacobian[r, c].GetVariables().Contains(x.Name)))
                {
                    return false;
                }
            }

            if (Proof.Domain(_rates[r]) is not { Count: 0 })
            {
                return false;
            }
        }

        return true;
    }

    internal ImmutableArray<Expression> Rates => _rates;

    // whether the parts of an expression allow to differentiate it at the point
    internal bool SmoothAt(Expression e, IImmutableDictionary<VariableExpression, Expression> values)
        => Proof.Domain(e) is { } parts && parts.All(p => Proof.Sign(At(p.Part, values)) switch
        {
            1 => true,
            -1 => p.Kind is DomainKind.NonZero or DomainKind.Kink,
            0 => false,
            // a condition of the point covers denominators and logarithms
            _ => p.Kind is DomainKind.NonZero or DomainKind.Positive || !States.Any(x => p.Part.GetVariables().Contains(x.Name)),
        });

    /// <inheritdoc/>
    public override string ToString() => string.Join(", ", _rates.Select((f, i) => $"{States[i]}' = {f}"));
}
