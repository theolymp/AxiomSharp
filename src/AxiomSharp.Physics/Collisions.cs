using AxiomSharp.Core.Expressions;
namespace AxiomSharp.Physics;

/// <summary>
/// A body that moves along a line, for one-dimensional collisions: a mass and a signed velocity,
/// <c>new MovingBody(2.Kilograms(), 3.MetersPerSecond())</c>. Plain numbers and expressions are in kg and m/s.
/// Bodies are told apart by the object, so two bodies with equal data stay two bodies.
/// </summary>
public sealed class MovingBody
{
    /// <summary>A body of mass <paramref name="mass"/> (kg) moving with <paramref name="velocity"/> (m/s).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The mass is a number and not positive.</exception>
    public MovingBody(Si<Mass> mass, Si<Speed> velocity)
    {
        Mass = CollisionValues.Positive(mass.ValueOrNull, nameof(mass), "mass");
        Velocity = velocity.ValueOrNull?.Simplify() ?? throw new ArgumentNullException(nameof(velocity), "No speed was given.");
    }

    /// <summary>The mass in kg.</summary>
    public Expression Mass { get; }

    /// <summary>The velocity before the collision in m/s.</summary>
    public Expression Velocity { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{ExpressionText.Factor(Mass)} kg at {ExpressionText.Factor(Velocity)} m/s";
}

// checks of numeric inputs; expressions with letters pass and are reported as conditions
internal static class CollisionValues
{
    public static Rational? Number(Expression e)
    {
        var s = e.Simplify();
        return s is ConstantExpression { Value: var v } ? v
            : s.GetVariables().Count == 0 ? s.Evaluate(EvaluationContext.Empty)
            : null;
    }

    public static Expression Positive(Expression? value, string parameter, string what)
    {
        var e = value?.Simplify() ?? throw new ArgumentNullException(parameter, $"No {what} was given.");
        return Number(e) is { } v && v <= Rational.Zero
            ? throw new ArgumentOutOfRangeException(parameter, $"The {what} must be positive, not {e}.")
            : e;
    }

    public static Expression Restitution(Expression restitution)
    {
        ArgumentNullException.ThrowIfNull(restitution);
        var e = restitution.Simplify();
        return Number(e) is { } v && (v < Rational.Zero || v > Rational.One)
            ? throw new ArgumentOutOfRangeException(nameof(restitution), $"The coefficient of restitution must lie in [0, 1], not {e}.")
            : e;
    }
}

/// <summary>
/// The result of a collision of two bodies on a line. Momentum is conserved, $m_1v_1' + m_2v_2' = m_1v_1 + m_2v_2$, and the
/// relative velocity obeys Newton's law of restitution $v_2' - v_1' = e\,(v_1 - v_2)$. Read the velocities after the impact by
/// body: <c>hit[a]</c>.
/// </summary>
public sealed class CollisionResult
{
    private readonly Expression _firstAfter;
    private readonly Expression _secondAfter;

    internal CollisionResult(MovingBody first, MovingBody second, Expression restitution)
    {
        First = first;
        Second = second;
        Restitution = restitution;
        var (m1, v1, m2, v2) = (first.Mass, first.Velocity, second.Mass, second.Velocity);
        var total = m1 + m2;
        var p = m1 * v1 + m2 * v2;
        _firstAfter = ((p - m2 * restitution * (v1 - v2)) / total).Simplify();
        _secondAfter = ((p + m1 * restitution * (v1 - v2)) / total).Simplify();
        var reduced = m1 * m2 / total;
        CentreOfMassVelocity = new((p / total).Simplify());
        Impulse = new((reduced * (1 + restitution) * (v1 - v2)).Simplify());
        EnergyLost = new((reduced * (1 - restitution * restitution) * (v1 - v2) * (v1 - v2) / 2).Simplify());

        var conditions = new List<Condition>();
        foreach (var m in new[] { m1, m2 }.Where(m => CollisionValues.Number(m) is null))
        {
            conditions.Add(m > 0);
        }

        if (CollisionValues.Number(restitution) is null)
        {
            conditions.Add(restitution >= 0 & restitution <= 1);
        }

        Conditions = [.. conditions];
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Conservation of momentum", @"m_1 v_1' + m_2 v_2' = m_1 v_1 + m_2 v_2", rule: "momentum");
            Steps.AddFormula("Law of restitution", @"v_2' - v_1' = e\,(v_1 - v_2)", rule: "restitution");
            Steps.AddFormula("Velocity of the first body after the impact", $@"v_1' = {_firstAfter.ToLatex()}");
            Steps.AddFormula("Velocity of the second body after the impact", $@"v_2' = {_secondAfter.ToLatex()}");
            Steps.AddFormula("Impulse on the second body", $@"J = \frac{{m_1 m_2}}{{m_1+m_2}}(1+e)(v_1-v_2) = {Impulse.Value.ToLatex()}");
            Steps.AddFormula("Kinetic energy lost", $@"\Delta E = \frac{{m_1 m_2}}{{2(m_1+m_2)}}(1-e^2)(v_1-v_2)^2 = {EnergyLost.Value.ToLatex()}");
        }
    }

    /// <summary>The first body.</summary>
    public MovingBody First { get; }

    /// <summary>The second body.</summary>
    public MovingBody Second { get; }

    /// <summary>The coefficient of restitution $e$.</summary>
    public Expression Restitution { get; }

    /// <summary>The velocity of the centre of mass in m/s; the impact does not change it.</summary>
    public SiResult<Speed> CentreOfMassVelocity { get; }

    /// <summary>The impulse on the second body in kg·m/s; the first receives the opposite one.</summary>
    public SiResult<Momentum> Impulse { get; }

    /// <summary>The kinetic energy that is lost in J; zero for $e = 1$, never negative.</summary>
    public SiResult<Energy> EnergyLost { get; }

    /// <summary>What letters must satisfy: positive masses, $0 \le e \le 1$. Empty for numbers.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The velocity of a body after the impact in m/s.</summary>
    /// <exception cref="ArgumentException">The body does not take part in this collision.</exception>
    public SiResult<Speed> this[MovingBody body] => new(After(body));

    private Expression After(MovingBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return ReferenceEquals(body, First) ? _firstAfter
            : ReferenceEquals(body, Second) ? _secondAfter
            : throw new ArgumentException($"The body ({body}) does not take part in this collision.", nameof(body));
    }

    /// <summary>
    /// Finds the letter <paramref name="unknown"/> (a mass, a velocity before or $e$) from an observed velocity after the impact:
    /// <c>hit.Solve(m, a, 1.MetersPerSecond())</c>. Solutions with a mass that is not positive or with $e$ outside $[0, 1]$ are
    /// discarded.
    /// </summary>
    /// <param name="unknown">A variable that occurs in the data of the two bodies or in $e$.</param>
    /// <param name="body">The body whose velocity after the impact was observed.</param>
    /// <param name="velocityAfter">That velocity in m/s.</param>
    public ProblemSolution Solve(VariableExpression unknown, MovingBody body, Si<Speed> velocityAfter)
    {
        ArgumentNullException.ThrowIfNull(unknown);
        var target = velocityAfter.ValueOrNull ?? throw new ArgumentNullException(nameof(velocityAfter), "No speed was given.");
        var observed = After(body);
        List<Condition> conditions = [];
        foreach (var m in new[] { First.Mass, Second.Mass }.Where(m => m.GetSymbols().Contains(unknown.Symbol)))
        {
            conditions.Add(m > 0);
        }

        if (Restitution.GetSymbols().Contains(unknown.Symbol))
        {
            conditions.Add(Restitution >= 0 & Restitution <= 1);
        }

        if (!First.Mass.GetSymbols().Concat(First.Velocity.GetSymbols()).Concat(Second.Mass.GetSymbols())
                .Concat(Second.Velocity.GetSymbols()).Concat(Restitution.GetSymbols()).Contains(unknown.Symbol))
        {
            throw new ArgumentException($"'{unknown.Name}' does not occur in the masses, velocities or restitution of this collision.", nameof(unknown));
        }

        return Solver.Solve([(observed, target)], [unknown], [.. conditions]);
    }
}

/// <summary>
/// Collisions of two bodies with Newton's coefficient of restitution $e \in [0, 1]$: exact, letters allowed.
/// $e = 1$ is elastic, $e = 0$ perfectly inelastic.
/// </summary>
public static partial class Collision
{
    /// <summary>A collision on a line with restitution <paramref name="restitution"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="restitution"/> is a number outside $[0, 1]$.</exception>
    /// <exception cref="ArgumentException">The same body is given twice.</exception>
    public static CollisionResult Between(MovingBody first, MovingBody second, Expression restitution)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return ReferenceEquals(first, second)
            ? throw new ArgumentException("A body cannot collide with itself.", nameof(second))
            : new CollisionResult(first, second, CollisionValues.Restitution(restitution));
    }

    /// <summary>An elastic collision, $e = 1$.</summary>
    public static CollisionResult Elastic(MovingBody first, MovingBody second) => Between(first, second, 1);

    /// <summary>A perfectly inelastic collision, $e = 0$: both bodies leave with the velocity of the centre of mass.</summary>
    public static CollisionResult Inelastic(MovingBody first, MovingBody second) => Between(first, second, 0);
}
