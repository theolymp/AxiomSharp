using System.Collections.Immutable;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>
/// The orbit of a small body around a central body with gravitational parameter $\mu = GM$, in the plane of the motion. It is
/// described by the periapsis distance $q$ and the eccentricity $e$, so that the parabola $e = 1$ is included: the conic is
/// $r(\nu) = \dfrac{p}{1 + e\cos\nu}$ with $p = q(1+e)$. Lengths are in m, times in s, angles in rad.
/// </summary>
/// <remarks>
/// Factories return <see cref="EllipticOrbit"/>, <see cref="ParabolicOrbit"/> or <see cref="HyperbolicOrbit"/>, and
/// <see cref="UndecidedOrbit"/> when the sign of $e - 1$ cannot be decided. Properties that exist only for some conics
/// (period, apoapsis, excess speed) are members of those types.
/// </remarks>
public abstract record Orbit
{
    /// <summary>The most digits that the numerical methods accept.</summary>
    internal const int DigitLimit = 1000;

    private protected Orbit(Expression mu, Expression q, Expression e, ImmutableArray<Condition> conditions)
    {
        var all = conditions.ToBuilder();
        Mu = mu.Simplify();
        Q = q.Simplify();
        E = e.Simplify();
        RequirePositive(Mu, "gravitational parameter", all);
        RequirePositive(Q, "periapsis distance", all);
        var sign = SignOf(E);
        if (sign < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(e), $"The eccentricity {E} of an orbit must not be negative.");
        }

        if (sign is null)
        {
            all.Add(new Condition.Relation(E, RelationKind.GreaterOrEqual, 0));
        }

        Conditions = all.ToImmutable();
    }

    private protected Expression Mu { get; }

    private protected Expression Q { get; }

    private protected Expression E { get; }

    /// <summary>The conic section.</summary>
    public abstract OrbitKind Kind { get; }

    /// <summary>The conic, $\mu$, $q$ and $e$, followed by the conditions if there are any.</summary>
    public sealed override string ToString()
        => $"{Kind}: mu = {Mu}, q = {Q}, e = {E}"
            + (Conditions.IsEmpty ? "" : $", conditions: {string.Join(", ", Conditions)}");

    /// <summary>What has to hold for the letters of this orbit; empty when everything was decided.</summary>
    public ImmutableArray<Condition> Conditions { get; private protected init; }

    /// <summary>The gravitational parameter $\mu$ of the central body.</summary>
    public SiResult<GravitationalParameter> GravitationalParameter => new(Mu);

    /// <summary>The smallest distance $q$ from the central body.</summary>
    public SiResult<Length> PeriapsisDistance => new(Q);

    /// <summary>The eccentricity $e$.</summary>
    public Expression Eccentricity => E;

    /// <summary>The semi-latus rectum $p = q(1+e)$, the distance at $\nu = \pm\pi/2$.</summary>
    public SiResult<Length> SemiLatusRectum => new((Q * (1 + E)).Simplify());

    /// <summary>The energy per mass $\varepsilon = v^2/2 - \mu/r = -\mu(1-e)/(2q)$: negative for an ellipse, 0 for a parabola.</summary>
    public SiResult<SpecificEnergy> SpecificEnergy => new((-Mu * (1 - E) / (2 * Q)).Simplify());

    /// <summary>The angular momentum per mass $h = r v_\perp = \sqrt{\mu q (1+e)}$.</summary>
    public SiResult<SpecificAngularMomentum> SpecificAngularMomentum => new(Expression.Sqrt(Mu * Q * (1 + E)).Simplify());

    /// <summary>The speed at the periapsis, $\sqrt{\mu(1+e)/q}$.</summary>
    public SiResult<Speed> PeriapsisSpeed => new(Expression.Sqrt(Mu * (1 + E) / Q).Simplify());

    /// <summary>An orbit from the periapsis distance and the eccentricity; this form includes the parabola.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$\mu$ or $q$ is not positive, or $e$ is negative.</exception>
    public static Orbit FromPeriapsis(Si<GravitationalParameter> mu, Si<Length> periapsisDistance, Expression eccentricity)
    {
        ArgumentNullException.ThrowIfNull(eccentricity);
        var e = eccentricity.Simplify();
        Orbit orbit = SignOf(e - 1) switch
        {
            < 0 => new EllipticOrbit(mu.Value, periapsisDistance.Value, e, null, []),
            0 => new ParabolicOrbit(mu.Value, periapsisDistance.Value, []),
            > 0 => new HyperbolicOrbit(mu.Value, periapsisDistance.Value, e, null, []),
            null => new UndecidedOrbit(mu.Value, periapsisDistance.Value, e),
        };
        Steps.Add("periapsis distance and eccentricity give the semi-latus rectum p = q (1 + e)", orbit.SemiLatusRectum.Value, "conic section");
        return orbit;
    }

    /// <summary>
    /// An orbit from the semi-major axis $a$ and the eccentricity: $q = a(1-e)$, with $a &gt; 0$ for an ellipse and $a &lt; 0$ for
    /// a hyperbola. A parabola has no semi-major axis, use <see cref="Parabola"/>.
    /// </summary>
    /// <remarks>If the eccentricity contains letters, a positive $a$ gives an <see cref="EllipticOrbit"/> with the condition
    /// $e &lt; 1$ and a negative $a$ a <see cref="HyperbolicOrbit"/> with $e &gt; 1$.</remarks>
    /// <exception cref="ArgumentException">$e = 1$.</exception>
    /// <exception cref="ArgumentOutOfRangeException">$a(1-e)$ is not positive, or $e$ or $\mu$ is out of range.</exception>
    public static Orbit FromSemiMajorAxis(Si<GravitationalParameter> mu, Si<Length> semiMajorAxis, Expression eccentricity)
    {
        ArgumentNullException.ThrowIfNull(eccentricity);
        var e = eccentricity.Simplify();
        var a = semiMajorAxis.Value;
        var q = (a * (1 - e)).Simplify();
        return SignOf(e - 1) switch
        {
            < 0 => new EllipticOrbit(mu.Value, q, e, a, []),
            0 => throw new ArgumentException("A parabola (e = 1) has no semi-major axis; use Orbit.Parabola with the periapsis distance.", nameof(eccentricity)),
            > 0 => new HyperbolicOrbit(mu.Value, q, e, a, []),
            // with an undecided eccentricity the sign of a decides the kind, under the matching condition on e
            null => SignOf(a) switch
            {
                > 0 => new EllipticOrbit(mu.Value, q, e, a, [new Condition.Relation(1, RelationKind.Greater, e)]),
                < 0 => new HyperbolicOrbit(mu.Value, q, e, a, [new Condition.Relation(e, RelationKind.Greater, 1)]),
                _ => new UndecidedOrbit(mu.Value, q, e),
            },
        };
    }

    /// <summary>A bound orbit from periapsis and apoapsis distance: $e = (r_a - r_p)/(r_a + r_p)$.</summary>
    /// <exception cref="ArgumentException">The apoapsis is smaller than the periapsis.</exception>
    public static EllipticOrbit FromApsides(Si<GravitationalParameter> mu, Si<Length> periapsisDistance, Si<Length> apoapsisDistance)
    {
        var rp = periapsisDistance.Value;
        var ra = apoapsisDistance.Value;
        ImmutableArray<Condition> conditions = [];
        var order = SignOf(ra - rp);
        if (order < 0)
        {
            throw new ArgumentException($"The apoapsis distance {ra} is smaller than the periapsis distance {rp}.", nameof(apoapsisDistance));
        }

        if (order is null)
        {
            conditions = [new Condition.Relation(ra, RelationKind.GreaterOrEqual, rp)];
        }

        return new EllipticOrbit(mu.Value, rp, (ra - rp) / (ra + rp), ((ra + rp) / 2).Simplify(), conditions);
    }

    /// <summary>A circle or ellipse from the semi-major axis and an eccentricity with $0 \le e &lt; 1$, also for letters.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is provably out of range.</exception>
    public static EllipticOrbit Ellipse(Si<GravitationalParameter> mu, Si<Length> semiMajorAxis, Expression eccentricity)
    {
        ArgumentNullException.ThrowIfNull(eccentricity);
        var e = eccentricity.Simplify();
        var sign = SignOf(e - 1);
        if (sign >= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity), $"An ellipse has an eccentricity below 1, not {e}.");
        }

        var a = semiMajorAxis.Value;
        ImmutableArray<Condition> conditions = sign is null ? [new Condition.Relation(1, RelationKind.Greater, e)] : [];
        return new EllipticOrbit(mu.Value, a * (1 - e), e, a, conditions);
    }

    /// <summary>A circular orbit of radius $r$.</summary>
    public static EllipticOrbit Circle(Si<GravitationalParameter> mu, Si<Length> radius)
        => new(mu.Value, radius.Value, 0, radius.Value, []);

    /// <summary>A parabolic orbit, $e = 1$, with periapsis distance $q$.</summary>
    public static ParabolicOrbit Parabola(Si<GravitationalParameter> mu, Si<Length> periapsisDistance)
        => new(mu.Value, periapsisDistance.Value, []);

    /// <summary>A hyperbolic orbit from the periapsis distance and an eccentricity above 1, also for letters.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is provably out of range.</exception>
    public static HyperbolicOrbit Hyperbola(Si<GravitationalParameter> mu, Si<Length> periapsisDistance, Expression eccentricity)
    {
        ArgumentNullException.ThrowIfNull(eccentricity);
        var e = eccentricity.Simplify();
        var sign = SignOf(e - 1);
        if (sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity), $"A hyperbola has an eccentricity above 1, not {e}.");
        }

        ImmutableArray<Condition> conditions = sign is null ? [new Condition.Relation(e, RelationKind.Greater, 1)] : [];
        return new HyperbolicOrbit(mu.Value, periapsisDistance.Value, e, null, conditions);
    }

    /// <summary>A result with a unit is not an eccentricity.</summary>
    [Obsolete("An eccentricity is a plain number, not a quantity with a unit.", error: true)]
    public static Orbit FromPeriapsis<TKind>(Si<GravitationalParameter> mu, Si<Length> periapsisDistance, SiResult<TKind> eccentricity)
        where TKind : ISiKind => throw new NotSupportedException();

    /// <summary>A result with a unit is not an eccentricity.</summary>
    [Obsolete("An eccentricity is a plain number, not a quantity with a unit.", error: true)]
    public static Orbit FromSemiMajorAxis<TKind>(Si<GravitationalParameter> mu, Si<Length> semiMajorAxis, SiResult<TKind> eccentricity)
        where TKind : ISiKind => throw new NotSupportedException();

    /// <summary>The distance at the true anomaly $\nu$, $r = p/(1 + e\cos\nu)$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The orbit does not reach this direction.</exception>
    public SiResult<Length> Radius(Si<Angle> trueAnomaly)
    {
        var denominator = Reachable(trueAnomaly.Value);
        var r = (Q * (1 + E) / denominator).Simplify();
        Steps.Add("conic section r = p / (1 + e cos ν)", r, "orbit equation");
        return new(r);
    }

    /// <summary>The speed at distance $r$ by the vis-viva law $v^2 = \mu\,(2/r - (1-e)/q)$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The orbit provably never has this distance.</exception>
    public SiResult<Speed> Speed(Si<Length> radius)
    {
        var r = radius.Value.Simplify();
        var square = (Mu * (2 / r - (1 - E) / Q)).Simplify();
        if (SignOf(r) <= 0 || SignOf(r - Q) < 0 || SignOf(square) < 0 || (this is EllipticOrbit ellipse && SignOf(r - ellipse.ApoapsisDistance.Value) > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(radius), $"The orbit never has the distance {r} from the central body.");
        }

        var v = Expression.Sqrt(square).Simplify();
        Steps.Add("vis-viva law v² = μ (2/r − 1/a) with 1/a = (1 − e)/q", v, "conservation of energy");
        return new(v);
    }

    /// <summary>
    /// Position and velocity at the true anomaly $\nu$: $x = r\cos\nu$, $y = r\sin\nu$,
    /// $\dot x = -\frac{\mu}{h}\sin\nu$, $\dot y = \frac{\mu}{h}(e + \cos\nu)$.
    /// </summary>
    public OrbitPoint PointAt(Si<Angle> trueAnomaly)
    {
        var nu = trueAnomaly.Value.Simplify();
        var r = Radius(nu).Value;
        var cos = Expression.Cos(nu).Simplify();
        var sin = Expression.Sin(nu).Simplify();
        var factor = Expression.Sqrt(Mu / (Q * (1 + E)));
        return new OrbitPoint(nu, r, (r * cos).Simplify(), (r * sin).Simplify(), (-factor * sin).Simplify(),
            (factor * (E + cos)).Simplify(), (factor * Expression.Sqrt(1 + 2 * E * cos + E * E)).Simplify(), true);
    }

    /// <summary>
    /// The time from the periapsis to the true anomaly $\nu$ in closed form; negative before the periapsis. On an ellipse
    /// $\nu$ is taken in $(-\pi, \pi]$, so the time lies in $(-T/2, T/2]$ and belongs to the nearest periapsis passage: whole
    /// turns are dropped, $\nu = 270^\circ$ gives a negative time and $450^\circ$ the same time as $90^\circ$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The orbit does not reach this direction.</exception>
    /// <exception cref="NotSupportedException">The conic is not decided.</exception>
    public abstract SiResult<Duration> TimeSincePeriapsis(Si<Angle> trueAnomaly);

    /// <summary>
    /// Position and velocity a time $t$ after the periapsis passage (negative: before). Circles and parabolas give closed forms,
    /// also with letters; other ellipses and hyperbolas solve Kepler's equation and are rounded to <paramref name="digits"/>
    /// decimal places (<see cref="OrbitPoint.IsExact"/> is false), except at $t = 0$.
    /// </summary>
    /// <param name="time">The time since the periapsis.</param>
    /// <param name="digits">Decimal places of a rounded result, 1 to 1000.</param>
    /// <exception cref="NotSupportedException">The conic is not decided, or a numerical solution is needed and there are letters.</exception>
    public abstract OrbitPoint After(Si<Duration> time, int digits = RationalMath.DefaultDigits);

    /// <summary>
    /// The position after a time as fast floating point code, for pictures: all kinds of conic, no allocation per
    /// call. Error bounds are given at <see cref="CompiledOrbit{T}"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">The orbit contains letters or its kind is undecided.</exception>
    public CompiledOrbit<T> Compile<T>()
        where T : IFloatingPointIeee754<T>
        => Kind == OrbitKind.Undecided
            ? throw new NotSupportedException("The kind of the orbit is undecided.")
            : new(Kind, KeplerSolver.Number(Mu, 40), KeplerSolver.Number(Q, 40), KeplerSolver.Number(E, 40));

    private protected Expression Reachable(Expression nu)
    {
        var denominator = (1 + E * Expression.Cos(nu)).Simplify();
        if (SignOf(denominator) <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nu), $"The orbit does not reach the true anomaly {nu}.");
        }

        return denominator;
    }

    // -1, 0 or 1 when the sign of the value is proved, null otherwise
    internal static int? SignOf(Expression value)
    {
        var s = value.Simplify();
        if (s is ConstantExpression { Value: var c })
        {
            return c.Numerator.Sign;
        }

        if (!s.GetVariables().IsEmpty)
        {
            return null;
        }

        try
        {
            return s.ToReal().TrySign(100, out var sign) ? sign : null;
        }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    private static void RequirePositive(Expression value, string name, ImmutableArray<Condition>.Builder conditions)
    {
        var sign = SignOf(value);
        if (sign <= 0)
        {
            throw new ArgumentOutOfRangeException(name, $"The {name} of an orbit must be positive, not {value}.");
        }

        if (sign is null)
        {
            conditions.Add(new Condition.Relation(value, RelationKind.Greater, 0));
        }
    }
}

/// <summary>An orbit whose eccentricity cannot be compared with 1: only what holds for every conic is available.</summary>
public sealed record UndecidedOrbit : Orbit
{
    internal UndecidedOrbit(Expression mu, Expression q, Expression e) : base(mu, q, e, []) { }

    /// <inheritdoc/>
    public override OrbitKind Kind => OrbitKind.Undecided;

    /// <inheritdoc/>
    public override SiResult<Duration> TimeSincePeriapsis(Si<Angle> trueAnomaly) => throw Undecided();

    /// <inheritdoc/>
    public override OrbitPoint After(Si<Duration> time, int digits = RationalMath.DefaultDigits) => throw Undecided();

    private NotSupportedException Undecided()
        => new($"The eccentricity {E} is not decided against 1; use Orbit.Ellipse, Orbit.Parabola or Orbit.Hyperbola.");
}
