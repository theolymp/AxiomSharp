namespace AxiomSharp.Dynamics;

/// <summary>The outcome of an exact check.</summary>
public enum FlowVerdict
{
    /// <summary>Neither proved nor refuted.</summary>
    Undecided,

    /// <summary>Proved.</summary>
    Holds,

    /// <summary>Refuted (with parameters: not true for all of their values).</summary>
    Fails,
}

/// <summary>Whether an expression is a first integral.</summary>
public sealed class FirstIntegralCheck
{
    internal FirstIntegralCheck(FlowVerdict verdict, Expression rate, FirstIntegral? integral, string reason)
        => (Verdict, Rate, Integral, Reason) = (verdict, rate, integral, reason);

    /// <summary>The outcome.</summary>
    public FlowVerdict Verdict { get; }

    /// <summary>The derivative along the flow.</summary>
    public Expression Rate { get; }

    /// <summary>The first integral if <see cref="Verdict"/> is <see cref="FlowVerdict.Holds"/>, otherwise null.</summary>
    public FirstIntegral? Integral { get; }

    /// <summary>Why.</summary>
    public string Reason { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{Verdict}: {Reason}";
}

/// <summary>Whether a plane system is Hamiltonian.</summary>
public sealed class HamiltonianCheck
{
    internal HamiltonianCheck(FlowVerdict verdict, Expression? hamiltonian, string reason)
        => (Verdict, Hamiltonian, Reason) = (verdict, hamiltonian, reason);

    /// <summary>The outcome.</summary>
    public FlowVerdict Verdict { get; }

    /// <summary>$H$ with $x' = \partial H/\partial y$ and $y' = -\partial H/\partial x$, if it holds and a closed form was found.</summary>
    public Expression? Hamiltonian { get; }

    /// <summary>Why.</summary>
    public string Reason { get; }

    /// <inheritdoc/>
    public override string ToString() => Hamiltonian is null ? $"{Verdict}: {Reason}" : $"{Verdict}: H = {Hamiltonian}";
}

/// <summary>The fixed points of a system.</summary>
public sealed class FixedPointSet
{
    internal FixedPointSet(SolutionStatus status, ImmutableArray<FixedPoint> points, ImmutableArray<FixedPointFamily> families,
        ImmutableArray<FixedSet> sets, ImmutableArray<Condition> conditions)
        => (Status, Points, Families, Sets, Conditions) = (status, points, families, sets, conditions);

    /// <summary>
    /// <see cref="SolutionStatus.Complete"/>: points, families and sets are all fixed points, under <see cref="Conditions"/>
    /// and the conditions of the entries.
    /// </summary>
    public SolutionStatus Status { get; }

    /// <summary>The single fixed points.</summary>
    public ImmutableArray<FixedPoint> Points { get; }

    /// <summary>Fixed points with integer parameters, such as $x = k\pi$.</summary>
    public ImmutableArray<FixedPointFamily> Families { get; }

    /// <summary>Lines, curves and surfaces of fixed points.</summary>
    public ImmutableArray<FixedSet> Sets { get; }

    /// <summary>What the parameters must satisfy for the list to be complete; further fixed points may exist otherwise.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The work limit that stopped the search; <c>null</c> if the search ran to its end.</summary>
    public SearchLimit? Limit { get; init; }

    /// <inheritdoc/>
    public override string ToString()
        => string.Join("; ", Points.Select(p => p.ToString()).Concat(Families.Select(f => f.ToString())).Concat(Sets.Select(s => s.ToString())))
            + $" ({Status}{(Limit is { } limit ? $", {limit}" : "")}{Given(Conditions)})";

    internal static string Given(ImmutableArray<Condition> conditions)
        => conditions.IsEmpty ? "" : $" if {string.Join(" and ", conditions.Select(c => c.ToString()))}";
}

/// <summary>A line, curve or surface of fixed points.</summary>
public sealed class FixedSet
{
    internal FixedSet(IImmutableDictionary<VariableExpression, Expression> values, ImmutableList<VariableExpression> free,
        ImmutableList<Expression> equations, ImmutableArray<Condition> conditions)
        => (Values, Free, Equations, Conditions) = (values.Ordered(), [.. free], [.. equations], conditions);

    /// <summary>The states that have one value on the whole set, possibly in terms of the free states.</summary>
    public ImmutableSortedDictionary<VariableExpression, Expression> Values { get; }

    /// <summary>The states that are not solved for.</summary>
    public ImmutableArray<VariableExpression> Free { get; }

    /// <summary>Equations (each equal to 0) that the free states satisfy; empty if they are arbitrary. Over the reals they may have no solution.</summary>
    public ImmutableArray<Expression> Equations { get; }

    /// <summary>What the parameters must satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <inheritdoc/>
    public override string ToString()
        => string.Join(", ", Values.Select(v => $"{v.Key} = {v.Value}").Concat(Equations.Select(e => $"{e} = 0"))
            .Concat(Equations.IsEmpty ? Free.Select(x => $"{x} free") : [])) + FixedPointSet.Given(Conditions);
}

/// <summary>Fixed points with integer parameters.</summary>
public sealed class FixedPointFamily
{
    private const int MaxClasses = 64;
    private readonly DynamicalSystem _system;

    private FixedPointFamily(DynamicalSystem system, IImmutableDictionary<VariableExpression, Expression> values,
        ImmutableArray<VariableExpression> parameters, ImmutableArray<Condition> conditions, ImmutableArray<int> periods,
        ImmutableArray<FixedPoint> classes)
        => (_system, Values, Parameters, Conditions, Periods, Classes) = (system, values.Ordered(), parameters, conditions, periods, classes);

    /// <summary>The values of the states in terms of the parameters.</summary>
    public ImmutableSortedDictionary<VariableExpression, Expression> Values { get; }

    /// <summary>The integer parameters.</summary>
    public ImmutableArray<VariableExpression> Parameters { get; }

    /// <summary>What the letters of the system must satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>
    /// The type repeats with these periods in the parameters. Empty if no period is proved; then <see cref="Classes"/> is
    /// empty, too.
    /// </summary>
    public ImmutableArray<int> Periods { get; }

    /// <summary>
    /// One representative for every class of parameter values modulo <see cref="Periods"/>, the first parameter running
    /// slowest: for one parameter <c>Classes[r]</c> has the type of every member with $k \equiv r$.
    /// </summary>
    public ImmutableArray<FixedPoint> Classes { get; }

    private readonly List<(ImmutableArray<int> Parameters, FixedPoint Point)> _special = [];

    /// <summary>
    /// Members that an equation gives on their own and whose type is not that of their class, or for which no classes are
    /// known: in $x' = x \sin x$ the member $k = 0$ is degenerate.
    /// </summary>
    public ImmutableArray<(ImmutableArray<int> Parameters, FixedPoint Point)> SpecialMembers => [.. _special];

    // true if the point is a member: then it needs no entry of its own
    internal bool Absorb(FixedPoint point)
    {
        var k = new int[Parameters.Length];
        var known = new bool[Parameters.Length];
        foreach (var (x, value) in Values)
        {
            var used = Enumerable.Range(0, Parameters.Length).Where(i => value.GetVariables().Contains(Parameters[i].Name)).ToList();
            if (used is not [var i] || known[i])
            {
                continue;
            }

            var origin = value.Substitute(Parameters[i].Name, Expression.Constant(Rational.Zero));
            var step = Proof.Normal(value.Substitute(Parameters[i].Name, Expression.Constant(Rational.One)) - origin);
            if (Proof.IsZero(step) || Proof.Normal((point[x] - origin) / step) is not ConstantExpression { Value: { IsInteger: true } n }
                || Rational.Abs(n) > 1_000_000)
            {
                return false;
            }

            (k[i], known[i]) = ((int)n.Numerator, true);
        }

        if (!known.All(x => x))
        {
            return false;
        }

        var member = At(k);
        if (!Values.Keys.All(x => Proof.IsZero(member[x] - point[x])))
        {
            return false;
        }

        int index = 0;
        for (int i = 0; i < Periods.Length; i++)
        {
            index = (index * Periods[i]) + (((k[i] % Periods[i]) + Periods[i]) % Periods[i]);
        }

        if (Classes.IsEmpty || (Classes[index].Shape, Classes[index].Stability) != (member.Shape, member.Stability))
        {
            _special.Add(([.. k], member));
        }

        return true;
    }

    /// <summary>The member with these parameter values, classified.</summary>
    /// <exception cref="ArgumentException">There is not one value per parameter.</exception>
    public FixedPoint At(params int[] parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Length != Parameters.Length)
        {
            throw new ArgumentException($"The family has {Parameters.Length} parameter(s), not {parameters.Length}.", nameof(parameters));
        }

        return Member(_system, Values, Parameters, Conditions, parameters);
    }

    private static FixedPoint Member(DynamicalSystem system, IImmutableDictionary<VariableExpression, Expression> values,
        ImmutableArray<VariableExpression> parameters, ImmutableArray<Condition> conditions, int[] k)
    {
        var at = values.ToImmutableDictionary(p => p.Key, p =>
        {
            var v = p.Value;
            for (int i = 0; i < parameters.Length; i++)
            {
                v = v.Substitute(parameters[i].Name, Expression.Constant(new Rational(k[i])));
            }

            return v.Simplify();
        });
        return system.Classify(at, conditions, true);
    }

    internal static FixedPointFamily Of(DynamicalSystem system, IImmutableDictionary<VariableExpression, Expression> values,
        ImmutableList<VariableExpression> parameters, ImmutableArray<Condition> conditions)
    {
        ImmutableArray<VariableExpression> k = [.. parameters];
        var periods = FindPeriods(system, values, k);
        var classes = new List<FixedPoint>();
        if (!periods.IsEmpty)
        {
            var index = new int[k.Length];
            while (true)
            {
                classes.Add(Member(system, values, k, conditions, index));
                int i = k.Length - 1;
                while (i >= 0 && ++index[i] == periods[i])
                {
                    index[i--] = 0;
                }

                if (i < 0)
                {
                    break;
                }
            }
        }

        return new FixedPointFamily(system, values, k, conditions, periods, [.. classes]);
    }

    // a state that moves by q pi per step may occur in the Jacobian only as sin, cos or tan of n times itself
    private static ImmutableArray<int> FindPeriods(DynamicalSystem system, IImmutableDictionary<VariableExpression, Expression> values,
        ImmutableArray<VariableExpression> parameters)
    {
        var jacobian = system.Jacobian;
        var entries = new List<Expression>();
        for (int r = 0; r < system.Dimension; r++)
        {
            for (int c = 0; c < system.Dimension; c++)
            {
                entries.Add(jacobian[r, c]);
            }
        }

        entries.AddRange(system.Rates.SelectMany(f => Proof.Domain(f) ?? []).Select(p => p.Part));
        var periods = Enumerable.Repeat(1, parameters.Length).ToArray();
        foreach (var (x, value) in values)
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                if (!value.GetVariables().Contains(parameters[i].Name))
                {
                    continue;
                }

                var step = value.Substitute(parameters[i].Name, parameters[i] + Expression.Constant(Rational.One)) - value;
                if (Proof.Normal(step / Expression.Pi) is not ConstantExpression { Value: var q })
                {
                    return [];
                }

                var multiples = new List<int>();
                if (!entries.All(e => Periodic(e, x, multiples)))
                {
                    return [];
                }

                foreach (var n in multiples)
                {
                    int p = 1;
                    while (p <= MaxClasses && !(q * n * p is var turn && turn.IsInteger && turn.Numerator.IsEven))
                    {
                        p++;
                    }

                    periods[i] = periods[i] * p / Gcd(periods[i], p);
                    if (p > MaxClasses || periods[i] > MaxClasses)
                    {
                        return [];
                    }
                }
            }
        }

        return periods.Aggregate(1L, (a, b) => a * b) <= MaxClasses ? [.. periods] : [];

        static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
    }

    private static bool Periodic(Expression e, VariableExpression x, List<int> multiples)
    {
        if (!e.GetVariables().Contains(x.Name))
        {
            return true;
        }

        if (e is FunctionExpression { FunctionName: "sin" or "cos" or "tan" } f
            && Proof.Normal(f.Argument.Differentiate(x)) is ConstantExpression { Value: { IsInteger: true } n }
            && Rational.Abs(n) <= 1000)
        {
            multiples.Add(Math.Abs((int)n.Numerator));
            return true;
        }

        var children = e.GetChildren().ToList();
        return children.Count > 0 && children.All(c => Periodic(c, x, multiples));
    }

    /// <inheritdoc/>
    public override string ToString()
        => string.Join(", ", Values.Select(v => $"{v.Key} = {v.Value}")) + $" ({string.Join(", ", Parameters.Select(p => p.ToString()))} integer){FixedPointSet.Given(Conditions)}"
            + string.Concat(_special.Select(s => $", at {string.Join(", ", s.Parameters)}: {s.Point.Shape}, {s.Point.Stability}"));
}
