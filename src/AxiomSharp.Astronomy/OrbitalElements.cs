using AxiomSharp.Units.Quantities;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Astronomy;

/// <summary>Whether an equatorial orbit runs with or against the reference direction of rotation.</summary>
public enum OrbitSense
{
    /// <summary>Inclination 0: counterclockwise seen from the positive $z$ axis.</summary>
    Prograde,

    /// <summary>Inclination $180^\circ$: clockwise seen from the positive $z$ axis.</summary>
    Retrograde,
}

/// <summary>What the energy of a radial motion allows.</summary>
public enum RadialMotion
{
    /// <summary>Negative energy: the body cannot exceed a largest distance and falls back.</summary>
    Bound,

    /// <summary>Zero energy: the body just escapes; not a parabola, the path is a straight line.</summary>
    Marginal,

    /// <summary>Positive energy: the body moves away with a speed left over at infinity.</summary>
    Escaping,
}

/// <summary>
/// The elements of a motion about a central body. The type says which elements exist: a circle has no periapsis, an
/// equatorial orbit no ascending node, a radial motion neither conic nor plane. No angle is made up for them.
/// </summary>
public abstract record OrbitalElements
{
    private protected OrbitalElements() { }

    /// <summary>The position and velocity that belong to these elements.</summary>
    public abstract OrbitState ToState();
}

/// <summary>
/// Elements of a motion on a conic in a plane: the shape as an <see cref="Astronomy.Orbit"/>, the plane by the inclination
/// $i$, the node $\Omega$ and the angle $\omega$ from the node to the periapsis. The position is
/// $\vec r = x\vec P + y\vec Q$ with $x, y$ from <see cref="Orbit.PointAt"/> and $\vec P, \vec Q$ the columns of
/// $R_z(\Omega)R_x(i)R_z(\omega)$.
/// </summary>
public abstract record ConicElements : OrbitalElements
{
    private protected ConicElements(Orbit orbit, Expression inclination)
    {
        Orbit = orbit;
        Tilt = inclination;
    }

    private Expression Tilt { get; }

    /// <summary>The shape and size of the orbit.</summary>
    public Orbit Orbit { get; }

    /// <summary>The angle between the orbital plane and the reference plane, $0 \le i \le \pi$.</summary>
    public SiResult<Angle> Inclination => new(Tilt);

    private protected abstract (Expression Node, Expression Argument, Expression Anomaly) Angles { get; }

    /// <inheritdoc/>
    public sealed override OrbitState ToState()
    {
        var (node, argument, anomaly) = Angles;
        var point = Orbit.PointAt(anomaly);
        Expression cn = Expression.Cos(node).Simplify(), sn = Expression.Sin(node).Simplify();
        Expression cw = Expression.Cos(argument).Simplify(), sw = Expression.Sin(argument).Simplify();
        Expression ci = Expression.Cos(Tilt).Simplify(), si = Expression.Sin(Tilt).Simplify();
        Expression[] p = [cn * cw - sn * sw * ci, sn * cw + cn * sw * ci, sw * si];
        Expression[] q = [-cn * sw - sn * cw * ci, -sn * sw + cn * cw * ci, cw * si];
        Vector Turned(Expression x, Expression y) => new([.. p.Zip(q, (a, b) => (x * a + y * b).Simplify())]);
        var state = new OrbitState(Orbit.GravitationalParameter.Value, Turned(point.X.Value, point.Y.Value),
            Turned(point.VelocityX.Value, point.VelocityY.Value));
        Steps.Add("rotate the orbital plane by R_z(Ω) R_x(i) R_z(ω)", state.Position, "rotation of coordinates");
        return state;
    }

    private protected static Orbit Periapsis(Orbit orbit)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        if (orbit.Eccentricity.IsZero)
        {
            throw new ArgumentException("A circle has no periapsis; use the circular elements.", nameof(orbit));
        }

        // a letter may stand for 0, which has no periapsis either
        var e = orbit.Eccentricity;
        return Orbit.SignOf(e) is not null
            ? orbit
            : orbit with
            {
                Conditions = [.. orbit.Conditions.Remove(new Condition.Relation(e, RelationKind.GreaterOrEqual, 0)),
                    new Condition.Relation(e, RelationKind.Greater, 0)],
            };
    }

    private protected static Expression Tilted(Si<Angle> inclination)
    {
        var i = inclination.Value.Simplify();
        if (Orbit.SignOf(i) < 0 || Orbit.SignOf(Expression.Pi - i) < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(inclination), $"The inclination lies between 0 and 180 degrees, not {i}.");
        }

        return Expression.Sin(i).Simplify().IsZero
            ? throw new ArgumentException("An equatorial orbit has no node; use the equatorial elements.", nameof(inclination))
            : i;
    }

    private protected static Expression Flat(OrbitSense sense) => sense == OrbitSense.Prograde ? Expression.Constant(0) : Expression.Pi;
}

/// <summary>An inclined orbit with a periapsis: $i$, $\Omega$, $\omega$ and the true anomaly $\nu$.</summary>
public sealed record InclinedElements : ConicElements
{
    internal InclinedElements(Orbit orbit, Expression i, Expression node, Expression argument, Expression anomaly) : base(orbit, i)
    {
        Node = new(node);
        ArgumentOfPeriapsis = new(argument);
        TrueAnomaly = new(anomaly);
    }

    /// <summary>The angle $\Omega$ from the $x$ axis to the ascending node.</summary>
    public SiResult<Angle> Node { get; }

    /// <summary>The angle $\omega$ from the node to the periapsis, in the direction of motion.</summary>
    public SiResult<Angle> ArgumentOfPeriapsis { get; }

    /// <summary>The angle $\nu$ from the periapsis to the body.</summary>
    public SiResult<Angle> TrueAnomaly { get; }

    private protected override (Expression, Expression, Expression) Angles => (Node.Value, ArgumentOfPeriapsis.Value, TrueAnomaly.Value);

    /// <summary>Elements of an inclined, non-circular orbit.</summary>
    /// <exception cref="ArgumentException">The orbit is a circle or the inclination is 0 or $180^\circ$.</exception>
    public static InclinedElements Of(Orbit orbit, Si<Angle> inclination, Si<Angle> node, Si<Angle> argumentOfPeriapsis, Si<Angle> trueAnomaly)
        => new(Periapsis(orbit), Tilted(inclination), node.Value, argumentOfPeriapsis.Value, trueAnomaly.Value);
}

/// <summary>A circular inclined orbit: the position is the argument of latitude $u$, measured from the node.</summary>
public sealed record CircularInclinedElements : ConicElements
{
    internal CircularInclinedElements(Orbit orbit, Expression i, Expression node, Expression latitude) : base(orbit, i)
    {
        Node = new(node);
        ArgumentOfLatitude = new(latitude);
    }

    /// <summary>The angle $\Omega$ from the $x$ axis to the ascending node.</summary>
    public SiResult<Angle> Node { get; }

    /// <summary>The angle $u$ from the node to the body, in the direction of motion.</summary>
    public SiResult<Angle> ArgumentOfLatitude { get; }

    private protected override (Expression, Expression, Expression) Angles => (Node.Value, Expression.Constant(0), ArgumentOfLatitude.Value);

    /// <summary>Elements of an inclined circular orbit of radius <paramref name="radius"/>.</summary>
    public static CircularInclinedElements Of(Si<GravitationalParameter> mu, Si<Length> radius, Si<Angle> inclination, Si<Angle> node,
        Si<Angle> argumentOfLatitude)
        => new(Orbit.Circle(mu, radius), Tilted(inclination), node.Value, argumentOfLatitude.Value);
}

/// <summary>An equatorial orbit with a periapsis: its direction is measured from the $x$ axis in the direction of motion.</summary>
public sealed record EquatorialElements : ConicElements
{
    internal EquatorialElements(Orbit orbit, OrbitSense sense, Expression longitude, Expression anomaly) : base(orbit, Flat(sense))
    {
        Sense = sense;
        PeriapsisLongitude = new(longitude);
        TrueAnomaly = new(anomaly);
    }

    /// <summary>Prograde ($i = 0$) or retrograde ($i = 180^\circ$).</summary>
    public OrbitSense Sense { get; }

    /// <summary>The angle from the $x$ axis to the periapsis, in the direction of motion.</summary>
    public SiResult<Angle> PeriapsisLongitude { get; }

    /// <summary>The angle $\nu$ from the periapsis to the body.</summary>
    public SiResult<Angle> TrueAnomaly { get; }

    private protected override (Expression, Expression, Expression) Angles => (Expression.Constant(0), PeriapsisLongitude.Value, TrueAnomaly.Value);

    /// <summary>Elements of an equatorial, non-circular orbit.</summary>
    /// <exception cref="ArgumentException">The orbit is a circle.</exception>
    public static EquatorialElements Of(Orbit orbit, OrbitSense sense, Si<Angle> periapsisLongitude, Si<Angle> trueAnomaly)
        => new(Periapsis(orbit), sense, periapsisLongitude.Value, trueAnomaly.Value);
}

/// <summary>A circular equatorial orbit: the only angle is the true longitude of the body.</summary>
public sealed record CircularEquatorialElements : ConicElements
{
    internal CircularEquatorialElements(Orbit orbit, OrbitSense sense, Expression longitude) : base(orbit, Flat(sense))
    {
        Sense = sense;
        TrueLongitude = new(longitude);
    }

    /// <summary>Prograde ($i = 0$) or retrograde ($i = 180^\circ$).</summary>
    public OrbitSense Sense { get; }

    /// <summary>The angle from the $x$ axis to the body, in the direction of motion.</summary>
    public SiResult<Angle> TrueLongitude { get; }

    private protected override (Expression, Expression, Expression) Angles => (Expression.Constant(0), Expression.Constant(0), TrueLongitude.Value);

    /// <summary>Elements of an equatorial circular orbit.</summary>
    public static CircularEquatorialElements Of(Si<GravitationalParameter> mu, Si<Length> radius, OrbitSense sense, Si<Angle> trueLongitude)
        => new(Orbit.Circle(mu, radius), sense, trueLongitude.Value);
}

/// <summary>
/// A motion on a straight line through the central body, $\vec r\times\vec v = 0$. The eccentricity is 1 at every energy;
/// there is no conic in a plane, so <see cref="RadialMotion"/> and the energy describe it.
/// </summary>
public sealed record RadialElements : OrbitalElements
{
    internal RadialElements(Expression mu, Expression energy, RadialMotion motion, Vector direction, Expression distance, Expression speed)
    {
        Mu = mu;
        SpecificEnergy = new(energy);
        Motion = motion;
        Direction = direction;
        Distance = new(distance);
        RadialVelocity = new(speed);
    }

    private Expression Mu { get; }

    /// <summary>Bound, marginal or escaping, decided by the exact sign of the energy.</summary>
    public RadialMotion Motion { get; }

    /// <summary>The energy per mass $v^2/2 - \mu/r$.</summary>
    public SiResult<SpecificEnergy> SpecificEnergy { get; }

    /// <summary>The unit vector from the central body to the body.</summary>
    public Vector Direction { get; }

    /// <summary>The distance $r$ from the central body.</summary>
    public SiResult<Length> Distance { get; }

    /// <summary>The velocity along <see cref="Direction"/>, negative while falling.</summary>
    public SiResult<Speed> RadialVelocity { get; }

    /// <summary>The largest distance $-\mu/\varepsilon$ of a bound motion, <c>null</c> otherwise.</summary>
    public SiResult<Length>? LargestDistance
        => Motion == RadialMotion.Bound ? new((-Mu / SpecificEnergy.Value).Simplify()) : null;

    /// <inheritdoc/>
    public override OrbitState ToState()
    {
        Vector Along(Expression s) => new([.. Direction.Elements.Select(d => (s * d).Simplify())]);
        return new(Mu, Along(Distance.Value), Along(RadialVelocity.Value));
    }
}
