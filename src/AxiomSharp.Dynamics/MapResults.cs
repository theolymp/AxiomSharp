namespace AxiomSharp.Dynamics;

/// <summary>One periodic orbit with its multiplier and stability; a fixed point is an orbit of period 1.</summary>
public sealed class PeriodicOrbit
{
    internal PeriodicOrbit(ImmutableArray<ImmutableDictionary<VariableExpression, Expression>> points, ImmutableArray<Condition> conditions)
        => (Points, Conditions) = (points, conditions);

    /// <summary>The points in the order in which the map visits them.</summary>
    public ImmutableArray<ImmutableDictionary<VariableExpression, Expression>> Points { get; }

    /// <summary>The minimal period.</summary>
    public int Period => Points.Length;

    /// <summary>The values of the state along the orbit.</summary>
    /// <exception cref="KeyNotFoundException">It is not a state of the map.</exception>
    public ImmutableArray<Expression> this[VariableExpression state]
        => [.. Points.Select(p => p.FirstOrDefault(v => v.Key.Symbol == state.Symbol).Value
            ?? throw new KeyNotFoundException($"{state} is not a state of the map."))];

    /// <summary>What the parameters must satisfy for this to be a real orbit of this period.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The Jacobian of $f^n$ at the first point; null if the map is not known to be differentiable along the orbit.</summary>
    public Matrix<Expression>? Jacobian { get; internal set; }

    /// <summary>The multiplier $(f^n)'$ for one state, otherwise null.</summary>
    public Expression? Multiplier { get; internal set; }

    /// <summary>The eigenvalues of <see cref="Jacobian"/> for one and two states, if the sign of the discriminant is known.</summary>
    public ImmutableArray<Eigenvalue> Multipliers { get; internal set; } = [];

    /// <summary>The stability.</summary>
    public FixedPointStability Stability { get; internal set; }

    /// <summary>True if the multiplier is proved to be 0: nearby points approach the orbit at least quadratically.</summary>
    public bool IsSuperstable => Multiplier is ConstantExpression { Value.IsZero: true };

    /// <summary>What the stability rests on, or what is missing to decide it.</summary>
    public string Reason { get; internal set; } = "";

    /// <inheritdoc/>
    public override string ToString()
        => string.Join(" -> ", Points.Select(p => string.Join(", ", p.Select(v => $"{v.Key} = {v.Value}"))))
            + $": {Stability}{FixedPointSet.Given(Conditions)}";
}

/// <summary>The periodic orbits of one minimal period.</summary>
public sealed class PeriodicOrbitSet
{
    internal PeriodicOrbitSet(int period, SolutionStatus status, ImmutableArray<PeriodicOrbit> orbits, ImmutableArray<FixedSet> sets,
        ImmutableArray<Condition> conditions, Expression? equation, bool everyPoint)
        => (Period, Status, Orbits, Sets, Conditions, Equation, EveryPoint) = (period, status, orbits, sets, conditions, equation, everyPoint);

    /// <summary>The minimal period.</summary>
    public int Period { get; }

    /// <summary>
    /// <see cref="SolutionStatus.Complete"/>: these are all orbits of the period, under <see cref="Conditions"/> and the
    /// conditions of the orbits.
    /// </summary>
    public SolutionStatus Status { get; }

    /// <summary>The single orbits.</summary>
    public ImmutableArray<PeriodicOrbit> Orbits { get; }

    /// <summary>Lines and curves of fixed points (period 1 with several states).</summary>
    public ImmutableArray<FixedSet> Sets { get; }

    /// <summary>What the parameters must satisfy for the list to be complete.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>
    /// For one state and a rational map, the reduced equation in the state (equal to 0): the numerator of $f^n(x) - x$
    /// without the factors it shares with smaller periods.
    /// </summary>
    public Expression? Equation { get; }

    /// <summary>
    /// True if $f^n$ is the identity: every point that has no smaller period has period <see cref="Period"/>, and
    /// <see cref="Orbits"/> is empty.
    /// </summary>
    public bool EveryPoint { get; }

    /// <inheritdoc/>
    public override string ToString()
        => (EveryPoint ? "every point without a smaller period" : string.Join("; ", Orbits.Select(o => o.ToString()).Concat(Sets.Select(s => s.ToString()))))
            + $" ({Status}{FixedPointSet.Given(Conditions)})";
}
