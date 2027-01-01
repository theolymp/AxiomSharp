namespace AxiomSharp.Dynamics;

/// <summary>A bifurcation of codimension one.</summary>
public enum BifurcationKind
{
    /// <summary>Not proved to be one of the others.</summary>
    Undecided,

    /// <summary>Two fixed points collide and vanish (saddle-node).</summary>
    Fold,

    /// <summary>Two branches of fixed points cross and exchange stability.</summary>
    Transcritical,

    /// <summary>One fixed point splits into three.</summary>
    Pitchfork,

    /// <summary>A pair of eigenvalues crosses the imaginary axis and a periodic orbit is born.</summary>
    Hopf,
}

/// <summary>Which eigenvalues of a candidate lie on the imaginary axis.</summary>
public enum CriticalEigenvalues
{
    /// <summary>An eigenvalue 0.</summary>
    Zero,

    /// <summary>A pair $\pm i \omega$ with $\omega &gt; 0$.</summary>
    ImaginaryPair,
}

/// <summary>A parameter value at which the linearisation of a fixed point is critical.</summary>
/// <remarks>
/// For an eigenvalue 0 the system reduces near the point to $\dot y = g(y, \mu)$ with $\mu$ the distance of the parameter
/// from <see cref="Value"/>, $y$ along the null vector $v$ (one component 1) and $w \cdot v = 1$ for the left null vector
/// $w$. For a Hopf point $u$ is the deviation of the first state and the amplitude obeys
/// $\dot r = \alpha \mu r + a r^3$.
/// </remarks>
public sealed class Bifurcation
{
    internal Bifurcation(CriticalEigenvalues critical, Expression value, ImmutableDictionary<VariableExpression, Expression> point,
        ImmutableArray<Condition> conditions)
        => (Critical, Value, Point, Conditions) = (critical, value, point.Ordered(), conditions);

    /// <summary>The eigenvalues on the imaginary axis.</summary>
    public CriticalEigenvalues Critical { get; }

    /// <summary>The kind, if <see cref="Verdict"/> is <see cref="FlowVerdict.Holds"/>.</summary>
    public BifurcationKind Kind { get; internal set; }

    /// <summary>The parameter value.</summary>
    public Expression Value { get; }

    /// <summary>The fixed point at this value.</summary>
    public ImmutableSortedDictionary<VariableExpression, Expression> Point { get; }

    /// <summary>The value of the state at the fixed point.</summary>
    /// <exception cref="KeyNotFoundException">It is not a state of the system.</exception>
    public Expression this[VariableExpression state]
        => Point.FirstOrDefault(p => p.Key.Symbol == state.Symbol).Value ?? throw new KeyNotFoundException($"{state} is not a state of the system.");

    /// <summary>What the other letters must satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>
    /// <see cref="FlowVerdict.Holds"/>: the bifurcation <see cref="Kind"/> is proved. <see cref="FlowVerdict.Fails"/>: a
    /// non-degeneracy condition is violated. Otherwise it is not decided.
    /// </summary>
    public FlowVerdict Verdict { get; internal set; }

    /// <summary>
    /// Fold: $\partial g/\partial\mu$. Transcritical: $g_{y\mu}^2 - g_{yy} g_{\mu\mu}$. Pitchfork:
    /// $g_{y\mu}$. Hopf: $\alpha$, the derivative of the real part of the pair.
    /// </summary>
    public Expression? Transversality { get; internal set; }

    /// <summary>
    /// Fold and transcritical: $g_{yy}$. Pitchfork: $g_{yyy}$. Hopf: the first Lyapunov coefficient $a$.
    /// </summary>
    public Expression? Coefficient { get; internal set; }

    /// <summary>$\omega$ of a Hopf point: the angular frequency of the orbits born there.</summary>
    public Expression? Frequency { get; internal set; }

    /// <summary>
    /// Pitchfork and Hopf only: whether the new fixed points or the periodic orbit are stable within the centre manifold.
    /// Null for the other kinds and where nothing is proved.
    /// </summary>
    public Criticality? Criticality { get; internal set; }

    /// <summary>
    /// Fold, pitchfork and Hopf: on which side of <see cref="Value"/> the two fixed points, the two new ones or the periodic
    /// orbit exist. Null for a transcritical bifurcation and where nothing is proved.
    /// </summary>
    public BifurcationSide? Side { get; internal set; }

    /// <summary>Why.</summary>
    public string Reason { get; internal set; } = "";

    /// <inheritdoc/>
    public override string ToString() => $"{Value}: {Verdict}, {Kind}, {Reason}{FixedPointSet.Given(Conditions)}";
}

/// <summary>The bifurcations of the fixed points of a system in one parameter.</summary>
public sealed class BifurcationSet
{
    internal BifurcationSet(SolutionStatus status, ImmutableArray<Bifurcation> candidates, ImmutableArray<Condition> conditions,
        ImmutableArray<string> gaps)
        => (Status, Candidates, Conditions, Gaps) = (status, candidates, conditions, gaps);

    /// <summary>
    /// <see cref="SolutionStatus.Complete"/>: every parameter value at which a fixed point has an eigenvalue 0 or an imaginary
    /// pair is among <see cref="Candidates"/>, under <see cref="Conditions"/>.
    /// </summary>
    public SolutionStatus Status { get; }

    /// <summary>All critical points found, whatever their verdict.</summary>
    public ImmutableArray<Bifurcation> Candidates { get; }

    /// <summary>The proved bifurcations.</summary>
    public ImmutableArray<Bifurcation> Proved => [.. Candidates.Where(c => c.Verdict == FlowVerdict.Holds)];

    /// <summary>What the letters must satisfy for the list to be complete.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>Why the list is not complete.</summary>
    public ImmutableArray<string> Gaps { get; }

    /// <inheritdoc/>
    public override string ToString()
        => string.Join("; ", Candidates) + $" ({Status}{FixedPointSet.Given(Conditions)})" + string.Concat(Gaps.Select(g => $"; {g}"));
}
