using AxiomSharp.Core.Expressions;
namespace AxiomSharp.Physics;

/// <summary>What friction did at the contact of a collision of two discs or spheres.</summary>
public enum ContactRegime
{
    /// <summary>The bodies are smooth: no tangential impulse.</summary>
    Frictionless = 1,

    /// <summary>Friction stops the relative motion at the contact point within its limit $J_t \le \mu J_n$.</summary>
    Stick = 2,

    /// <summary>The limit is reached: $J_t = \mu J_n$, against the relative motion, which does not stop.</summary>
    Slip = 3,
}

/// <summary>
/// A disc, sphere, ring or shell with radius, velocity and spin for collisions in two or three dimensions. The moment of inertia
/// is $I = k\,m\,r^2$ with $k$ from the kind of body.
/// </summary>
public sealed class ContactBody
{
    private ContactBody(Si<Mass> mass, Si<Length> radius, Rational inertiaFactor, VectorQuantity velocity, Expression[] spin)
    {
        Mass = CollisionValues.Positive(mass.ValueOrNull, nameof(mass), "mass");
        Radius = CollisionValues.Positive(radius.ValueOrNull, nameof(radius), "length");
        InertiaFactor = inertiaFactor;
        Velocity = velocity;
        Spin = [.. spin];
    }

    /// <summary>A uniform disc ($I = mr^2/2$) in the plane; <paramref name="spin"/> counts counterclockwise, not given means none.</summary>
    public static ContactBody Disc(Si<Mass> mass, Si<Length> radius, VectorQuantity velocity, Si<AngularFrequency> spin = default)
        => Planar(mass, radius, new Rational(1, 2), velocity, spin);

    /// <summary>A thin ring ($I = mr^2$) in the plane.</summary>
    public static ContactBody Ring(Si<Mass> mass, Si<Length> radius, VectorQuantity velocity, Si<AngularFrequency> spin = default)
        => Planar(mass, radius, Rational.One, velocity, spin);

    /// <summary>A uniform sphere ($I = 2mr^2/5$) with a velocity of two or three components and spin about the axis normal to the plane.</summary>
    public static ContactBody Sphere(Si<Mass> mass, Si<Length> radius, VectorQuantity velocity, Si<AngularFrequency> spin = default)
        => Planar(mass, radius, new Rational(2, 5), velocity, spin);

    /// <summary>A uniform sphere in space: velocity and angular velocity (1/s) with three components.</summary>
    public static ContactBody Sphere(Si<Mass> mass, Si<Length> radius, VectorQuantity velocity, VectorQuantity spin)
        => Spatial(mass, radius, new Rational(2, 5), velocity, spin);

    /// <summary>A thin spherical shell ($I = 2mr^2/3$) in space.</summary>
    public static ContactBody Shell(Si<Mass> mass, Si<Length> radius, VectorQuantity velocity, VectorQuantity spin)
        => Spatial(mass, radius, new Rational(2, 3), velocity, spin);

    private static void RequireVelocity(VectorQuantity velocity)
    {
        ArgumentNullException.ThrowIfNull(velocity);
        if (velocity.Dimensions != Dimensions.SpeedDimension || velocity.Count is not (2 or 3))
        {
            throw new ArgumentException($"A velocity needs two or three components in m/s, got {velocity}.", nameof(velocity));
        }
    }

    private static ContactBody Planar(Si<Mass> mass, Si<Length> radius, Rational k, VectorQuantity velocity, Si<AngularFrequency> spin)
    {
        RequireVelocity(velocity);
        var w = spin.ValueOrNull?.Simplify();
        if (w is not null && velocity.Count == 3 && CollisionValues.Number(w) != Rational.Zero)
        {
            throw new ArgumentException("With three-component velocities give the spin as a vector.", nameof(spin));
        }

        return new(mass, radius, k, velocity, [0, 0, w ?? 0]);
    }

    private static ContactBody Spatial(Si<Mass> mass, Si<Length> radius, Rational k, VectorQuantity velocity, VectorQuantity spin)
    {
        RequireVelocity(velocity);
        ArgumentNullException.ThrowIfNull(spin);
        if (velocity.Count != 3 || spin.Count != 3 || spin.Dimensions != Dimensions.Dimensionless / Dimensions.TimeDimension)
        {
            throw new ArgumentException($"A body in space needs three velocity and three spin (1/s) components, got {velocity} and {spin}.", nameof(spin));
        }

        return new(mass, radius, k, velocity, [spin[0], spin[1], spin[2]]);
    }

    /// <summary>The mass in kg.</summary>
    public Expression Mass { get; }

    /// <summary>The radius in m.</summary>
    public Expression Radius { get; }

    /// <summary>$k$ in $I = k\,m\,r^2$.</summary>
    public Rational InertiaFactor { get; }

    /// <summary>The velocity of the centre before the collision.</summary>
    public VectorQuantity Velocity { get; }

    /// <summary>The angular velocity (x, y, z) in 1/s before the collision.</summary>
    public ImmutableArray<Expression> Spin { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{ExpressionText.Factor(Mass)} kg, radius {ExpressionText.Factor(Radius)} m, velocity {Velocity}";
}

/// <summary>Velocity and spin of one body after a collision.</summary>
public sealed class ContactMotion
{
    internal ContactMotion(ImmutableArray<Expression> velocity, ImmutableArray<Expression> spin)
    {
        Velocity = [.. velocity.Select(e => new SiResult<Speed>(e))];
        Spin = [.. spin.Select(e => new SiResult<AngularFrequency>(e))];
    }

    /// <summary>The velocity components in m/s, as many as the bodies had.</summary>
    public ImmutableArray<SiResult<Speed>> Velocity { get; }

    /// <summary>The angular velocity in 1/s: one component (about the axis normal to the plane) in two dimensions, else three.</summary>
    public ImmutableArray<SiResult<AngularFrequency>> Spin { get; }

    /// <summary>The velocity as a vector quantity, when all components are rational.</summary>
    /// <exception cref="InvalidOperationException">A component contains a root or a letter.</exception>
    public VectorQuantity ToVectorQuantity()
        => new(Dimensions.SpeedDimension, [.. Velocity.Select(c => c.ToQuantity().Value)]);
}

/// <summary>
/// The result of a collision of two discs or spheres along the line of their centres: the normal impulse follows the law of
/// restitution, the tangential impulse Coulomb's law. Read each body's motion by object: <c>hit[a].Velocity</c>.
/// </summary>
public sealed class ContactCollisionResult
{
    private readonly ContactMotion _first;
    private readonly ContactMotion _second;

    internal ContactCollisionResult(ContactBody first, ContactBody second, ContactMotion a, ContactMotion b,
        ContactRegime regime, ImmutableArray<Expression> impulse, Expression normal, Expression tangential, Expression lost)
    {
        (First, Second, _first, _second, Regime) = (first, second, a, b, regime);
        Impulse = [.. impulse.Select(e => new SiResult<Momentum>(e))];
        NormalImpulse = new(normal);
        TangentialImpulse = new(tangential);
        EnergyLost = new(lost);
    }

    /// <summary>The first body.</summary>
    public ContactBody First { get; }

    /// <summary>The second body.</summary>
    public ContactBody Second { get; }

    /// <summary>Whether friction acted and, if so, whether the contact point stopped sliding.</summary>
    public ContactRegime Regime { get; }

    /// <summary>The impulse on the second body in kg·m/s; the first receives the opposite one.</summary>
    public ImmutableArray<SiResult<Momentum>> Impulse { get; }

    /// <summary>The magnitude $J_n$ of the impulse along the line of centres.</summary>
    public SiResult<Momentum> NormalImpulse { get; }

    /// <summary>The magnitude $J_t \le \mu J_n$ of the friction impulse.</summary>
    public SiResult<Momentum> TangentialImpulse { get; }

    /// <summary>The kinetic energy (translation and rotation) that is lost in J; never negative.</summary>
    public SiResult<Energy> EnergyLost { get; }

    /// <summary>The motion of a body after the impact.</summary>
    /// <exception cref="ArgumentException">The body does not take part in this collision.</exception>
    public ContactMotion this[ContactBody body]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(body);
            return ReferenceEquals(body, First) ? _first
                : ReferenceEquals(body, Second) ? _second
                : throw new ArgumentException($"The body ({body}) does not take part in this collision.", nameof(body));
        }
    }
}

public static partial class Collision
{
    /// <summary>
    /// A collision of two smooth discs or spheres: only the velocity components along the line of centres change. Masses and
    /// restitution may contain letters.
    /// </summary>
    /// <param name="first">The first body.</param>
    /// <param name="second">The second body.</param>
    /// <param name="centreLine">The vector from the centre of the first to the centre of the second body (m); only its direction matters.</param>
    /// <param name="restitution">$e \in [0, 1]$.</param>
    /// <exception cref="ArgumentException">The bodies do not approach each other along <paramref name="centreLine"/>.</exception>
    public static ContactCollisionResult Between(ContactBody first, ContactBody second, VectorQuantity centreLine, Expression restitution)
        => Impact(first, second, centreLine, restitution, null);

    /// <summary>
    /// A collision of rough discs or spheres with the friction coefficient <paramref name="friction"/>. The contact point sticks
    /// if stopping it needs no more than $\mu J_n$, else the friction impulse is $\mu J_n$ against the sliding direction; the
    /// decision is exact and reported as <see cref="ContactCollisionResult.Regime"/>. All data must be numbers.
    /// </summary>
    /// <exception cref="ArgumentException">Data with letters, or the bodies do not approach each other.</exception>
    public static ContactCollisionResult Between(ContactBody first, ContactBody second, VectorQuantity centreLine, Expression restitution,
        Expression friction)
    {
        ArgumentNullException.ThrowIfNull(friction);
        return Impact(first, second, centreLine, restitution, friction);
    }

    private static Expression[] Cross(Expression[] a, Expression[] b)
        => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

    private static Expression Dot(Expression[] a, Expression[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

    private static Expression[] Three(VectorQuantity v) => [v[0], v[1], v.Count == 3 ? v[2] : 0];

    private static ContactCollisionResult Impact(ContactBody first, ContactBody second, VectorQuantity centreLine, Expression restitution,
        Expression? friction)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(centreLine);
        if (ReferenceEquals(first, second))
        {
            throw new ArgumentException("A body cannot collide with itself.", nameof(second));
        }

        int count = first.Velocity.Count;
        if (second.Velocity.Count != count || centreLine.Count != count)
        {
            throw new ArgumentException("The velocities and the centre line need the same number of components.", nameof(centreLine));
        }

        if (centreLine.Dimensions != Dimensions.LengthDimension || centreLine.Components.All(c => c.IsZero))
        {
            throw new ArgumentException($"The centre line must be a length vector other than zero, got {centreLine}.", nameof(centreLine));
        }

        var e = CollisionValues.Restitution(restitution);
        var d = Three(centreLine);
        var v1 = Three(first.Velocity);
        var v2 = Three(second.Velocity);
        Expression[] relative = [.. Enumerable.Range(0, 3).Select(i => (v1[i] - v2[i]).Simplify())];
        var closing = CollisionValues.Number(Dot(relative, d))!.Value;
        if (closing <= Rational.Zero)
        {
            throw new ArgumentException("The bodies do not approach each other along the centre line: there is no impact.", nameof(centreLine));
        }

        var square = CollisionValues.Number(Dot(d, d))!.Value;
        var (m1, m2) = (first.Mass, second.Mass);
        var reduced = m1 * m2 / (m1 + m2);
        // the normal impulse as a vector is rational: no root of |d| occurs in it
        var normalScale = reduced * (1 + e) * closing / square;
        var root = square.IsZero ? 0 : Expression.Sqrt(square).Simplify();
        var normal = (normalScale * root).Simplify();
        var onFirst = d.Select(c => -(normalScale * c)).ToArray();
        var regime = ContactRegime.Frictionless;
        Expression tangential = 0;

        if (friction is not null)
        {
            var mu = CollisionValues.Number(friction) is { } value && value >= Rational.Zero ? value
                : throw new ArgumentException($"The friction coefficient must be a number that is not negative, got {friction}.", nameof(friction));
            var numbers = new[] { m1, m2, first.Radius, second.Radius, e }.Concat(first.Spin).Concat(second.Spin).Select(CollisionValues.Number).ToArray();
            if (numbers.Any(x => x is null))
            {
                throw new ArgumentException("Friction needs numbers for masses, radii, spins and restitution: the choice between stick and slip depends on them.", nameof(friction));
            }

            // contact point of the first relative to the second: u = v_rel + (r1 w1 + r2 w2) x d/|d|
            Expression[] spin = [.. Enumerable.Range(0, 3).Select(i => (first.Radius * first.Spin[i] + second.Radius * second.Spin[i]).Simplify())];
            var turned = Cross(spin, d).Select(c => c.Simplify()).ToArray();
            var along = Dot(relative, d) / square;
            var slide = Enumerable.Range(0, 3).Select(i => (relative[i] - along * d[i] + turned[i] / root).Simplify()).ToArray();
            var a = CollisionValues.Number(Dot(relative, relative) - closing * closing / square + Dot(turned, turned) / square)!.Value;
            var b = CollisionValues.Number(2 * Dot(relative, turned))!.Value;
            var k = (1 + 1 / first.InertiaFactor) / CollisionValues.Number(m1)!.Value + (1 + 1 / second.InertiaFactor) / CollisionValues.Number(m2)!.Value;
            var limit = k * mu * CollisionValues.Number(reduced * (1 + e))!.Value * closing;
            // stick iff |u_t|^2 = a + b/sqrt(square) <= limit^2/square, compared without rounding
            var rest = limit * limit / square - a;
            bool sticks = b <= Rational.Zero
                ? rest >= Rational.Zero || b * b / square >= rest * rest
                : rest >= Rational.Zero && b * b / square <= rest * rest;
            var speed = Expression.Sqrt((a + b / root).Simplify()).Simplify();
            Expression[] p;
            if (sticks)
            {
                regime = ContactRegime.Stick;
                p = [.. slide.Select(c => (-(c / k)).Simplify())];
                tangential = (speed / k).Simplify();
            }
            else
            {
                regime = ContactRegime.Slip;
                tangential = (mu * normal).Simplify();
                p = [.. slide.Select(c => (-(tangential * c / speed)).Simplify())];
            }

            onFirst = [.. Enumerable.Range(0, 3).Select(i => onFirst[i] + p[i])];
        }

        onFirst = [.. onFirst.Select(c => c.Simplify())];
        // only the tangential part of the impulse turns the bodies
        var turning = Cross(d, onFirst).Select(c => (c / root).Simplify()).ToArray();
        var after1 = Enumerable.Range(0, count).Select(i => (v1[i] + onFirst[i] / m1).Simplify()).ToImmutableArray();
        var after2 = Enumerable.Range(0, count).Select(i => (v2[i] - onFirst[i] / m2).Simplify()).ToImmutableArray();
        Expression[] SpinAfter(ContactBody body) => [.. Enumerable.Range(0, 3)
            .Select(i => (body.Spin[i] + turning[i] / (body.InertiaFactor * body.Mass * body.Radius)).Simplify())];
        var w1 = SpinAfter(first);
        var w2 = SpinAfter(second);

        Expression Kinetic(ContactBody body, IReadOnlyList<Expression> v, Expression[] w)
        {
            Expression[] full = [v[0], v[1], v.Count == 3 ? v[2] : 0];
            return body.Mass * (Dot(full, full) + body.InertiaFactor * body.Radius * body.Radius * Dot(w, w)) / 2;
        }

        var lost = (Kinetic(first, v1, [.. first.Spin]) + Kinetic(second, v2, [.. second.Spin])
            - Kinetic(first, after1, w1) - Kinetic(second, after2, w2)).Simplify();
        ImmutableArray<Expression> Out(Expression[] w) => count == 2 ? [w[2]] : [.. w];
        var result = new ContactCollisionResult(first, second, new(after1, Out(w1)), new(after2, Out(w2)), regime,
            [.. onFirst.Take(count).Select(c => (-c).Simplify())], normal, tangential, lost);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Impulse along the line of centres", $@"J_n = \frac{{m_1 m_2}}{{m_1+m_2}}(1+e)\,(\vec v_1-\vec v_2)\cdot\vec n = {normal.ToLatex()}", rule: "restitution");
            if (friction is not null)
            {
                Steps.AddFormula(regime == ContactRegime.Stick ? "The contact point sticks" : "The contact point slips",
                    $@"J_t = {tangential.ToLatex()} \le \mu J_n", rule: "Coulomb friction");
            }
        }

        return result;
    }
}
