using AxiomSharp.Core.Expressions;
namespace AxiomSharp.Physics;

/// <summary>The force of the bearing on a lever at rest, in N (to the right and upwards positive).</summary>
/// <param name="Horizontal">$R_x = -\sum F_x$.</param>
/// <param name="Vertical">$R_y = -\sum F_y$.</param>
public sealed record LeverReaction(SiResult<Force> Horizontal, SiResult<Force> Vertical);

/// <summary>The motion of a free lever right after a blow.</summary>
/// <param name="AngularVelocity">$\omega = J\,(x-p)/I$ in 1/s, counterclockwise positive.</param>
/// <param name="PivotImpulse">The impulse of the bearing on the lever in kg·m/s, upwards positive; zero at the centre of percussion.</param>
/// <param name="Energy">The kinetic energy given to the lever in J.</param>
public sealed record LeverImpact(SiResult<AngularFrequency> AngularVelocity, SiResult<Momentum> PivotImpulse, SiResult<Energy> Energy);

/// <summary>
/// A rigid straight lever from position 0 to its length, turning about a pivot, with forces at positions and optionally its own
/// weight. Positions are measured from the left end (m), torques count counterclockwise, and the lever lies horizontally.
/// Immutable: <c>new Lever(3, pivot: 1).Load(0, 60).Load(3, f)</c>. Plain numbers are in coherent SI units.
/// </summary>
public sealed class Lever
{
    private readonly ImmutableArray<(Expression At, Expression Fx, Expression Fy)> _forces;

    /// <summary>A massless lever of length <paramref name="length"/> (m) on a pivot at <paramref name="pivot"/> (m).</summary>
    public Lever(Si<Length> length, Si<Length> pivot)
    {
        Length = CollisionValues.Positive(length.ValueOrNull, nameof(length), "length");
        Pivot = OnLever(pivot, nameof(pivot));
        _forces = [];
    }

    private Lever(Lever source, ImmutableArray<(Expression, Expression, Expression)> forces, Expression? mass, Expression? gravity)
        => (Length, Pivot, _forces, Mass, Gravity) = (source.Length, source.Pivot, forces, mass, gravity);

    /// <summary>The length in m.</summary>
    public Expression Length { get; }

    /// <summary>The position of the pivot in m.</summary>
    public Expression Pivot { get; }

    /// <summary>The own mass in kg, or null for a massless lever.</summary>
    public Expression? Mass { get; }

    /// <summary>The acceleration of gravity used for the own weight, in m/s².</summary>
    public Expression? Gravity { get; }

    private Expression OnLever(Si<Length> position, string name)
    {
        var x = position.ValueOrNull?.Simplify() ?? throw new ArgumentNullException(name, "No length was given.");
        var (value, length) = (CollisionValues.Number(x), CollisionValues.Number(Length));
        return value is { } v && (v < Rational.Zero || (length is { } l && v > l))
            ? throw new ArgumentOutOfRangeException(name, $"The position {ExpressionText.Factor(x)} m is not on the lever from 0 to {Length} m.")
            : x;
    }

    private static Expression Given<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind
        => value.ValueOrNull?.Simplify() ?? throw new ArgumentNullException(name, $"No {TKind.Name} was given for {name}.");

    private Lever With(Expression at, Expression fx, Expression fy) => new(this, _forces.Add((at, fx, fy)), Mass, Gravity);

    /// <summary>Adds a force (N) that pushes downwards at <paramref name="at"/>.</summary>
    public Lever Load(Si<Length> at, Si<Force> force) => With(OnLever(at, nameof(at)), 0, (-Given(force, nameof(force))).Simplify());

    /// <summary>Adds the weight $m g_n$ of a mass at <paramref name="at"/>, with the standard gravity.</summary>
    public Lever Hang(Si<Length> at, Si<Mass> mass)
        => With(OnLever(at, nameof(at)), 0,
            (-CollisionValues.Positive(mass.ValueOrNull, nameof(mass), "mass") * PhysicalConstants.StandardGravity).Simplify());

    /// <summary>Adds a force (N) that pulls upwards at <paramref name="at"/>.</summary>
    public Lever Lift(Si<Length> at, Si<Force> force) => With(OnLever(at, nameof(at)), 0, Given(force, nameof(force)));

    /// <summary>Adds a force (N) at an angle, counterclockwise from the direction of growing positions; 90° is straight up.</summary>
    public Lever Pull(Si<Length> at, Si<Force> force, Si<Angle> angle)
    {
        var (f, a) = (Given(force, nameof(force)), Given(angle, nameof(angle)));
        return With(OnLever(at, nameof(at)), (f * Fn.Cos(a)).Simplify(), (f * Fn.Sin(a)).Simplify());
    }

    /// <summary>The lever with its own mass, spread evenly; <paramref name="gravity"/> (m/s²) not given means standard gravity.</summary>
    public Lever WithOwnWeight(Si<Mass> mass, Si<Acceleration> gravity = default)
        => new(this, _forces, CollisionValues.Positive(mass.ValueOrNull, nameof(mass), "mass"),
            gravity.ValueOrNull?.Simplify() ?? PhysicalConstants.StandardGravity);

    private IEnumerable<(Expression At, Expression Fx, Expression Fy)> All()
        => Mass is null ? _forces : _forces.Append((Length / 2, 0, -(Mass * Gravity!)));

    private Expression Torque()
    {
        Expression sum = 0;
        foreach (var (at, _, fy) in All())
        {
            sum += (at - Pivot) * fy;
        }

        return sum.Simplify();
    }

    /// <summary>The resulting torque $\sum (x_i - p)\,F_{y,i}$ about the pivot in N·m, counterclockwise positive.</summary>
    public SiResult<Torque> NetTorque
    {
        get
        {
            var torque = Torque();
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Torque about the pivot", $@"\sum_i (x_i - p)\,F_{{y,i}} = {torque.ToLatex()}", rule: "torque");
            }

            return new(torque);
        }
    }

    /// <summary>Whether the resulting torque is zero.</summary>
    /// <exception cref="InvalidOperationException">The torque contains letters.</exception>
    public bool IsBalanced
        => CollisionValues.Number(Torque()) is { } value
            ? value.IsZero
            : throw new InvalidOperationException($"The torque {Torque()} has letters: solve for one of them.");

    /// <summary>The force of the bearing on the lever at rest.</summary>
    /// <exception cref="InvalidOperationException">The torques do not balance (for numbers): the lever turns.</exception>
    public LeverReaction Reaction
    {
        get
        {
            var torque = Torque();
            if (CollisionValues.Number(torque) is { IsZero: false })
            {
                throw new InvalidOperationException($"The lever is not in balance (torque {ExpressionText.Factor(torque)} N·m): it has no reaction of a lever at rest.");
            }

            Expression x = 0, y = 0;
            foreach (var (_, fx, fy) in All())
            {
                x -= fx;
                y -= fy;
            }

            return new(new(x.Simplify()), new(y.Simplify()));
        }
    }

    /// <summary>The downward force (N) at <paramref name="at"/> that brings the lever into balance; negative means upwards.</summary>
    /// <exception cref="ArgumentException">The position is the pivot.</exception>
    public SiResult<Force> BalancingForce(Si<Length> at)
    {
        var arm = (OnLever(at, nameof(at)) - Pivot).Simplify();
        return CollisionValues.Number(arm) is { IsZero: true }
            ? throw new ArgumentException("A force at the pivot has no torque.", nameof(at))
            : new((Torque() / arm).Simplify());
    }

    /// <summary>The position (m) where the downward force <paramref name="force"/> brings the lever into balance.</summary>
    /// <exception cref="ArgumentException">The force is zero, or there is no such position on the lever.</exception>
    public SiResult<Length> BalancingPosition(Si<Force> force)
    {
        var f = Given(force, nameof(force));
        if (CollisionValues.Number(f) is { IsZero: true })
        {
            throw new ArgumentException("A force of zero cannot balance the lever.", nameof(force));
        }

        var x = (Pivot + Torque() / f).Simplify();
        var (value, length) = (CollisionValues.Number(x), CollisionValues.Number(Length));
        return value is { } v && (v < Rational.Zero || (length is { } l && v > l))
            ? throw new ArgumentException($"Balance would need the position {ExpressionText.Factor(x)} m, which is not on the lever.", nameof(force))
            : new(x);
    }

    /// <summary>Solves the balance of torques for a letter in a force, a position, the pivot or the mass.</summary>
    public ProblemSolution Solve(VariableExpression unknown)
    {
        ArgumentNullException.ThrowIfNull(unknown);
        var torque = Torque();
        return torque.GetSymbols().Contains(unknown.Symbol)
            ? Solver.Solve(torque, unknown)
            : throw new ArgumentException($"'{unknown.Name}' does not occur in the torque {torque}.", nameof(unknown));
    }

    /// <summary>The ratio of the arms, $|x_e - p| / |x_l - p|$: the force at the load per force of effort, both perpendicular.</summary>
    /// <exception cref="ArgumentException">The load is at the pivot.</exception>
    public Expression MechanicalAdvantage(Si<Length> effortAt, Si<Length> loadAt)
    {
        var effort = (OnLever(effortAt, nameof(effortAt)) - Pivot).Simplify();
        var load = (OnLever(loadAt, nameof(loadAt)) - Pivot).Simplify();
        return CollisionValues.Number(load) is { IsZero: true }
            ? throw new ArgumentException("A load at the pivot needs no effort: the advantage is not defined.", nameof(loadAt))
            : CollisionValues.Number(effort / load) is { } ratio ? (Expression)(ratio < Rational.Zero ? Rational.Zero - ratio : ratio)
            : Fn.Abs(effort / load).Simplify();
    }

    // moment of inertia of the uniform lever about the pivot, and the offset of its centre from the pivot
    private (Expression Inertia, Expression Offset, Expression Mass) Rod()
    {
        var m = Mass ?? throw new InvalidOperationException("A massless lever cannot be struck: give it a mass with WithOwnWeight.");
        var d = (Length / 2 - Pivot).Simplify();
        return ((m * (Length * Length / 12 + d * d)).Simplify(), d, m);
    }

    /// <summary>
    /// A blow with the impulse <paramref name="impulse"/> (upwards positive) at <paramref name="at"/> on the lever at rest, a
    /// uniform rod of its own mass that turns freely about the pivot. Attached forces are not impulsive and do not enter.
    /// </summary>
    /// <exception cref="InvalidOperationException">The lever is massless.</exception>
    public LeverImpact Strike(Si<Length> at, Si<Momentum> impulse)
    {
        var (inertia, offset, mass) = Rod();
        var arm = (OnLever(at, nameof(at)) - Pivot).Simplify();
        var j = Given(impulse, nameof(impulse));
        var omega = (j * arm / inertia).Simplify();
        // m v_centre = J + R with v_centre = omega d
        var pivotImpulse = (mass * omega * offset - j).Simplify();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Angular velocity after the blow", $@"\omega = \frac{{J\,(x-p)}}{{I}} = {omega.ToLatex()}", rule: "angular impulse");
            Steps.AddFormula("Impulse of the bearing", $@"R = m\,\omega\,d - J = {pivotImpulse.ToLatex()}", rule: "momentum");
        }

        return new(new(omega), new(pivotImpulse), new((j * arm * omega / 2).Simplify()));
    }

    /// <summary>
    /// The centre of percussion $x = p + I/(m d)$ in m from the left end: a blow there gives the bearing no impulse. It can lie
    /// beyond the end of the lever when the pivot is near the middle.
    /// </summary>
    /// <exception cref="InvalidOperationException">The lever is massless or pivoted at its centre.</exception>
    public SiResult<Length> CentreOfPercussion
    {
        get
        {
            var (inertia, offset, mass) = Rod();
            return CollisionValues.Number(offset) is { IsZero: true }
                ? throw new InvalidOperationException("A lever pivoted at its centre has no centre of percussion: every blow loads the bearing.")
                : new((Pivot + inertia / (mass * offset)).Simplify());
        }
    }
}
