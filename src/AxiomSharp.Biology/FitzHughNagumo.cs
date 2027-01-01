using AxiomSharp.Dynamics;

namespace AxiomSharp.Biology;

/// <summary>Whether the equilibrium of the FitzHugh-Nagumo model changes its stability by a pair of imaginary eigenvalues.</summary>
public enum HopfStatus
{
    /// <summary>The trace never vanishes: $\varepsilon b > 1$.</summary>
    NoTraceZero,

    /// <summary>The trace only touches zero: $\varepsilon b = 1$.</summary>
    Touching,

    /// <summary>The trace vanishes where the determinant is not positive: $\varepsilon b^2 \ge 1$, no Hopf point.</summary>
    NoImaginaryPair,

    /// <summary>Two Hopf points: firing starts and stops.</summary>
    TwoPoints,
}

/// <summary>A current at which the equilibrium has a pair of imaginary eigenvalues.</summary>
/// <param name="Current">The applied current.</param>
/// <param name="V">The voltage variable at the equilibrium.</param>
/// <param name="W">The recovery variable at the equilibrium.</param>
/// <param name="AngularFrequency">$\omega = \sqrt{\det J}$, the frequency of the small oscillation born there.</param>
public sealed record HopfPoint(Expression Current, Expression V, Expression W, Expression AngularFrequency);

/// <summary>The window of currents in which the equilibrium is unstable.</summary>
/// <param name="Status">Whether there are Hopf points.</param>
/// <param name="Onset">The Hopf point with the smaller current; null without Hopf points.</param>
/// <param name="Offset">The Hopf point with the larger current; null without Hopf points.</param>
/// <param name="Conditions">What the letters must satisfy.</param>
public sealed record HopfWindow(HopfStatus Status, HopfPoint? Onset, HopfPoint? Offset, ImmutableArray<Condition> Conditions)
{
    /// <summary>A short text of the result.</summary>
    public override string ToString() => Onset is null ? $"{Status}" : $"{Status}: {Onset.Current} to {Offset!.Current}";
}

/// <summary>
/// The FitzHugh-Nagumo model $v' = v - v^3/3 - w + I$, $w' = \varepsilon (v + a - b w)$ with dimensionless variables: $v$
/// stands for the voltage, $w$ for the slow recovery, $I$ for the applied current.
/// </summary>
public sealed class FitzHughNagumo
{
    /// <summary>The model.</summary>
    /// <param name="a">The shift $a$ of the recovery.</param>
    /// <param name="b">The damping $b > 0$ of the recovery.</param>
    /// <param name="epsilon">The ratio of the time scales $\varepsilon > 0$.</param>
    public FitzHughNagumo(Expression a, Expression b, Expression epsilon)
    {
        ArgumentNullException.ThrowIfNull(a);
        A = a.Simplify();
        B = BiologyMath.Positive(b, nameof(b), "b");
        Epsilon = BiologyMath.Positive(epsilon, nameof(epsilon), "The ratio of the time scales");
        var names = A.GetVariables().Concat(B.GetVariables()).Concat(Epsilon.GetVariables()).ToHashSet();
        if (names.Overlaps(["v", "w"]))
        {
            throw new ArgumentException("The letters v and w are the states of the model: name the parameters differently.");
        }
    }

    /// <summary>$a$.</summary>
    public Expression A { get; }

    /// <summary>$b$.</summary>
    public Expression B { get; }

    /// <summary>$\varepsilon$.</summary>
    public Expression Epsilon { get; }

    /// <summary>The state $v$.</summary>
    public VariableExpression V { get; } = Expression.Variable("v");

    /// <summary>The state $w$.</summary>
    public VariableExpression W { get; } = Expression.Variable("w");

    /// <summary>
    /// The model under a current as a <see cref="DynamicalSystem"/>, with its fixed points, their stability and the integrators:
    /// <c>model.System(0.5m).Compile&lt;double&gt;().Trajectory(200, (model.V, -1), (model.W, -0.5))</c>.
    /// </summary>
    public DynamicalSystem System(Expression current)
    {
        ArgumentNullException.ThrowIfNull(current);
        return new DynamicalSystem(
            (V, V - V * V * V / 3 - W + current),
            (W, Epsilon * (V + A - B * W)));
    }

    /// <summary>
    /// The Hopf points in the current. The trace $1 - v^2 - \varepsilon b$ vanishes at $v = \pm\sqrt{1 - \varepsilon b}$, the
    /// determinant there is $\varepsilon(1 - \varepsilon b^2)$, and the current follows from the equilibrium,
    /// $I = (v + a)/b - v + v^3/3$. For $b \le 1$ the equilibrium is unique for every current.
    /// </summary>
    public HopfWindow Hopf()
    {
        var trace = (1 - Epsilon * B).Simplify();
        var determinant = (Epsilon * (1 - Epsilon * B * B)).Simplify();
        var conditions = ImmutableArray.CreateBuilder<Condition>();
        switch (BiologyMath.Sign(trace))
        {
            case -1:
                return new(HopfStatus.NoTraceZero, null, null, []);
            case 0:
                return new(HopfStatus.Touching, null, null, []);
            case null:
                conditions.Add(new Condition.Relation(trace, RelationKind.Greater, BiologyMath.N(Rational.Zero)));
                break;
        }

        switch (BiologyMath.Sign(determinant))
        {
            case -1 or 0:
                return new(HopfStatus.NoImaginaryPair, null, null, []);
            case null:
                conditions.Add(new Condition.Relation(determinant, RelationKind.Greater, BiologyMath.N(Rational.Zero)));
                break;
        }

        var root = Fn.Sqrt(trace).Simplify();
        var omega = Fn.Sqrt(determinant).Simplify();
        var low = Point((-root).Simplify(), omega);
        var high = Point(root, omega);

        // I(root) - I(-root) = 2 root (1/b - 1 + root^2/3): negative only for some b > 1
        var difference = (1 / B - 1 + trace / 3).Simplify();
        if (BiologyMath.Sign(difference) is -1)
        {
            (low, high) = (high, low);
        }
        else if (BiologyMath.Sign(difference) is null)
        {
            conditions.Add(new Condition.Relation(difference, RelationKind.Greater, BiologyMath.N(Rational.Zero)));
        }

        Steps.Add("the trace of the Jacobian vanishes at v^2 = 1 - epsilon b", root, "Hopf condition");
        return new(HopfStatus.TwoPoints, low, high, conditions.ToImmutable());
    }

    private HopfPoint Point(Expression v, Expression omega)
    {
        var w = ((v + A) / B).Simplify();
        return new((w - v + v * v * v / 3).Simplify(), v, w, omega);
    }
}
