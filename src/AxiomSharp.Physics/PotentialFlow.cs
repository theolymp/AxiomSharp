namespace AxiomSharp.Physics;

/// <summary>The velocity of a flow at a point, in m/s.</summary>
public sealed record FlowVelocity(SiResult<Speed> U, SiResult<Speed> V)
{
    /// <summary>$|V|^2 = u^2 + v^2$ in (m/s)$^2$.</summary>
    public Expression SquaredSpeed => ((U.Value * U.Value) + (V.Value * V.Value)).Simplify();

    /// <summary>The magnitude $|V|$.</summary>
    public SiResult<Speed> Speed => new(Expression.Sqrt(SquaredSpeed).Simplify());
}

/// <summary>A point of the plane, coordinates in metres.</summary>
public sealed record FlowPoint(SiResult<Length> X, SiResult<Length> Y)
{
    /// <summary>Whether the point lies inside the body of the flow, where the potential does not describe a fluid.</summary>
    public bool InsideBody { get; init; }
}

/// <summary>How far the search for stagnation points got.</summary>
public enum StagnationStatus
{
    /// <summary>All stagnation points are listed (possibly none).</summary>
    Solved = 1,

    /// <summary>The velocity vanishes everywhere: the terms cancel.</summary>
    EverywhereAtRest,

    /// <summary>The equation has a degree above two, or a value that is no rational multiple of a power of $\pi$.</summary>
    NotSolvedExactly,
}

/// <summary>The points where the velocity vanishes.</summary>
public sealed partial record StagnationPoints(StagnationStatus Status, ImmutableArray<FlowPoint> Points);

internal enum FlowElement
{
    Uniform = 1,
    Source,
    Vortex,
    Doublet,
    Corner,
}

// strength: speed, source strength, circulation, doublet strength or corner factor; angle: direction of stream or doublet axis
internal sealed record FlowTerm(FlowElement Kind, Expression Strength, Expression Angle, Rational X, Rational Y, Rational Power);

/// <summary>
/// An incompressible, frictionless, irrotational flow in the plane, given by its complex potential
/// $F(z) = \varphi + i\psi$ with $F'(z) = u - iv$. Potentials add with <c>+</c>, since Laplace's equation is linear.
/// </summary>
/// <remarks>
/// The model has no viscosity: no boundary layer, no friction drag and no separation, and a body has no drag at all (d'Alembert).
/// Compressibility and three-dimensional effects are left out. Lengths are metres, speeds m/s, circulations and source strengths m²/s.
/// </remarks>
public sealed partial class PotentialFlow
{
    private readonly ImmutableArray<FlowTerm> _terms;
    private readonly FlowBody? _body;

    private PotentialFlow(ImmutableArray<FlowTerm> terms, FlowBody? body) => (_terms, _body) = (terms, body);

    private sealed record FlowBody(Rational X, Rational Y, Rational Radius);

    private static Rational Number(Expression value, string what) =>
        value.Simplify() is ConstantExpression { IsApproximate: false } c ? c.Value
            : throw new ArgumentException($"The {what} must be an exact rational number, not {value}.");

    private static PotentialFlow One(FlowElement kind, Expression strength, Expression angle, Si<Length> x, Si<Length> y, Rational power) =>
        new([new(kind, strength.Simplify(), angle, Number(x.ValueOrNull ?? 0, "position"), Number(y.ValueOrNull ?? 0, "position"), power)], null);

    /// <summary>A uniform stream $F = U e^{-i\alpha} z$ at <paramref name="angle"/> $\alpha$ to the $x$ axis (radians).</summary>
    public static PotentialFlow Uniform(Si<Speed> speed, Si<Angle> angle = default) =>
        One(FlowElement.Uniform, speed.Value, angle.ValueOrNull ?? 0, default, default, 0);

    /// <summary>A line source $F = \frac{m}{2\pi}\ln(z - z_0)$ of strength $m$ (m²/s); negative $m$ is a sink.</summary>
    public static PotentialFlow Source(Si<Circulation> strength, Si<Length> x = default, Si<Length> y = default) =>
        One(FlowElement.Source, strength.Value, 0, x, y, 0);

    /// <summary>A line vortex $F = \frac{\Gamma}{2\pi i}\ln(z - z_0)$ with the circulation $\Gamma$ counted counterclockwise.</summary>
    public static PotentialFlow Vortex(Si<Circulation> circulation, Si<Length> x = default, Si<Length> y = default) =>
        One(FlowElement.Vortex, circulation.Value, 0, x, y, 0);

    /// <summary>
    /// A doublet $F = \frac{\kappa e^{i\beta}}{2\pi (z - z_0)}$ of strength $\kappa$ (m³/s) and axis angle $\beta$. The cylinder
    /// of radius $a$ in a stream $U$ along $x$ has $\kappa = 2\pi U a^2$.
    /// </summary>
    public static PotentialFlow Doublet(Expression strength, Si<Angle> axis = default, Si<Length> x = default, Si<Length> y = default)
    {
        ArgumentNullException.ThrowIfNull(strength);
        return One(FlowElement.Doublet, strength, axis.ValueOrNull ?? 0, x, y, 0);
    }

    /// <summary>
    /// The flow $F = A z^n$ in a corner (or round an edge) of opening $\pi/n$, with $n \ge 1/2$; $A$ has the unit m$^{2-n}$/s.
    /// The walls are the half lines at the angles 0 and $\pi/n$;
    /// for a non-integer $n$ the polar angle runs from 0 to $2\pi$, so the branch cut lies on the positive $x$ axis, along the first wall.
    /// </summary>
    public static PotentialFlow Corner(Expression factor, Rational exponent)
    {
        ArgumentNullException.ThrowIfNull(factor);
        ArgumentOutOfRangeException.ThrowIfLessThan(exponent, new Rational(1, 2));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(exponent, new Rational(64));
        return new([new(FlowElement.Corner, factor.Simplify(), 0, 0, 0, exponent)], null);
    }

    /// <summary>
    /// The flow past a circular cylinder of radius $a$ centred at the origin, in a stream $U$ along $x$, with an optional
    /// circulation $\Gamma$ (counterclockwise; negative $\Gamma$ lifts the cylinder upwards).
    /// </summary>
    public static PotentialFlow Cylinder(Si<Speed> speed, Si<Length> radius, Si<Circulation> circulation = default)
    {
        var a = Number(radius.Value, "radius");
        if (!a.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), $"The radius of the cylinder must be positive, not {a}.");
        }

        var u = speed.Value;
        var flow = Uniform(speed) + Doublet(Expression.Constant(2 * a * a) * Expression.Pi * u);
        if (circulation.ValueOrNull is { } gamma)
        {
            flow += Vortex(gamma);
        }

        return new(flow._terms, new(0, 0, a));
    }

    /// <summary>The superposition of two flows.</summary>
    /// <exception cref="InvalidOperationException">Both flows have a body: the sum would not respect either surface.</exception>
    public static PotentialFlow operator +(PotentialFlow left, PotentialFlow right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return left._body is not null && right._body is not null
            ? throw new InvalidOperationException("Two flows with a body cannot be added: neither surface would stay a streamline.")
            : new([.. left._terms, .. right._terms], left._body ?? right._body);
    }

    private static Expression Zero => Expression.Constant(Rational.Zero);

    // x - x0 and y - y0; a point on a singularity has no velocity
    private static (Expression Dx, Expression Dy, Expression R2) Offset(FlowTerm t, Expression x, Expression y)
    {
        var dx = (x - Expression.Constant(t.X)).Simplify();
        var dy = (y - Expression.Constant(t.Y)).Simplify();
        var r2 = ((dx * dx) + (dy * dy)).Simplify();
        return r2 is ConstantExpression { Value.IsZero: true }
            ? throw new ArgumentException($"The flow is singular at ({t.X}, {t.Y}): it has a {t.Kind.ToString().ToLowerInvariant()} there.")
            : (dx, dy, r2);
    }

    // Re and Im of (x + iy)^n
    private static (Expression Re, Expression Im) Power(Expression x, Expression y, Rational n)
    {
        if (n.Denominator.IsOne)
        {
            var (re, im) = ((Expression)Expression.Constant(Rational.One), Zero);
            for (var i = 0; i < (int)n.Numerator; i++)
            {
                (re, im) = (((re * x) - (im * y)).Simplify(), ((re * y) + (im * x)).Simplify());
            }

            return (re, im);
        }

        var radius = Expression.Pow((x * x) + (y * y), Expression.Constant(n / 2));
        // the angle runs from 0 to 2 pi, so that the whole opening of the corner lies on one branch
        var polar = Fn.Atan2(y, x);
        if (y.IsConstant && y.Evaluate(30).IsNegative)
        {
            polar += 2 * Expression.Pi;
        }

        var angle = Expression.Constant(n) * polar;
        return (radius * Expression.Cos(angle), radius * Expression.Sin(angle));
    }

    /// <summary>The velocity at the point (<paramref name="x"/>, <paramref name="y"/>), exact; letters are allowed.</summary>
    /// <exception cref="ArgumentException">The point is a singularity of the flow.</exception>
    public FlowVelocity Velocity(Si<Length> x, Si<Length> y)
    {
        var (px, py) = (x.Value, y.Value);
        Expression u = Zero, v = Zero;
        var two = Expression.Constant(new Rational(2));
        foreach (var t in _terms)
        {
            var s = t.Strength;
            switch (t.Kind)
            {
                case FlowElement.Uniform:
                    u += s * Expression.Cos(t.Angle);
                    v += s * Expression.Sin(t.Angle);
                    break;
                case FlowElement.Source:
                    {
                        var (dx, dy, r2) = Offset(t, px, py);
                        u += s * dx / (two * Expression.Pi * r2);
                        v += s * dy / (two * Expression.Pi * r2);
                        break;
                    }

                case FlowElement.Vortex:
                    {
                        var (dx, dy, r2) = Offset(t, px, py);
                        u -= s * dy / (two * Expression.Pi * r2);
                        v += s * dx / (two * Expression.Pi * r2);
                        break;
                    }

                case FlowElement.Doublet:
                    {
                        var (dx, dy, r2) = Offset(t, px, py);
                        var (p, q) = ((dx * dx) - (dy * dy), two * dx * dy);
                        var (cos, sin) = (Expression.Cos(t.Angle), Expression.Sin(t.Angle));
                        var factor = s / (two * Expression.Pi * r2 * r2);
                        u -= factor * ((cos * p) + (sin * q));
                        v += factor * ((sin * p) - (cos * q));
                        break;
                    }

                case FlowElement.Corner:
                    {
                        var (re, im) = Power(px, py, t.Power - 1);
                        var k = Expression.Constant(t.Power) * s;
                        u += k * re;
                        v -= k * im;
                        break;
                    }
            }
        }

        return new(new(u.Simplify()), new(v.Simplify()));
    }

    private (Expression Potential, Expression Stream) Complex(Si<Length> x, Si<Length> y)
    {
        var (px, py) = (x.Value, y.Value);
        Expression phi = Zero, psi = Zero;
        var two = Expression.Constant(new Rational(2));
        var four = Expression.Constant(new Rational(4));
        foreach (var t in _terms)
        {
            var s = t.Strength;
            switch (t.Kind)
            {
                case FlowElement.Uniform:
                    {
                        var (cos, sin) = (Expression.Cos(t.Angle), Expression.Sin(t.Angle));
                        phi += s * ((px * cos) + (py * sin));
                        psi += s * ((py * cos) - (px * sin));
                        break;
                    }

                case FlowElement.Source or FlowElement.Vortex:
                    {
                        var (dx, dy, r2) = Offset(t, px, py);
                        var log = s * Expression.Log(r2) / (four * Expression.Pi);
                        var turn = s * Fn.Atan2(dy, dx) / (two * Expression.Pi);
                        phi += t.Kind == FlowElement.Source ? log : turn;
                        psi += t.Kind == FlowElement.Source ? turn : -log;
                        break;
                    }

                case FlowElement.Doublet:
                    {
                        var (dx, dy, r2) = Offset(t, px, py);
                        var (cos, sin) = (Expression.Cos(t.Angle), Expression.Sin(t.Angle));
                        var factor = s / (two * Expression.Pi * r2);
                        phi += factor * ((cos * dx) + (sin * dy));
                        psi += factor * ((sin * dx) - (cos * dy));
                        break;
                    }

                case FlowElement.Corner:
                    {
                        var (re, im) = Power(px, py, t.Power);
                        phi += s * re;
                        psi += s * im;
                        break;
                    }
            }
        }

        return (phi.Simplify(), psi.Simplify());
    }

    /// <summary>The velocity potential $\varphi$ (m²/s); the angle of a source or vortex term jumps across its branch cut.</summary>
    public SiResult<Circulation> Potential(Si<Length> x, Si<Length> y) => new(Complex(x, y).Potential);

    /// <summary>The stream function $\psi$ (m²/s): constant along a line of flow.</summary>
    public SiResult<Circulation> StreamFunction(Si<Length> x, Si<Length> y) => new(Complex(x, y).Stream);

    // the velocity far away, from the uniform terms
    private (Expression U, Expression V) FarVelocity()
    {
        Expression u = Zero, v = Zero;
        foreach (var t in _terms.Where(t => t.Kind == FlowElement.Uniform))
        {
            u += t.Strength * Expression.Cos(t.Angle);
            v += t.Strength * Expression.Sin(t.Angle);
        }

        return (u.Simplify(), v.Simplify());
    }

    /// <summary>The pressure coefficient $c_p = 1 - |V|^2 / U_\infty^2$ of Bernoulli's equation, without gravity.</summary>
    /// <exception cref="InvalidOperationException">The flow has no uniform stream, or a corner term, so there is no $U_\infty$.</exception>
    public Expression PressureCoefficient(Si<Length> x, Si<Length> y)
    {
        var (u, v) = FarVelocity();
        var far = ((u * u) + (v * v)).Simplify();
        return far is ConstantExpression { Value.IsZero: true } || _terms.Any(t => t.Kind == FlowElement.Corner)
            ? throw new InvalidOperationException("A pressure coefficient needs a uniform stream far away and no corner term.")
            : (Expression.Constant(Rational.One) - (Velocity(x, y).SquaredSpeed / far)).Simplify();
    }

    /// <summary>The circulation round all singularities, counterclockwise.</summary>
    public SiResult<Circulation> NetCirculation => new(_terms.Where(t => t.Kind == FlowElement.Vortex)
        .Aggregate(Zero, (sum, t) => sum + t.Strength).Simplify());

    /// <summary>
    /// The lift per length of a cylinder in the fluid of density $\rho$ (kg/m³), positive to the left of the stream (upwards
    /// for a stream along $x$): $L' = -\rho U \Gamma$ (Kutta and Joukowsky). The drag of the model is zero.
    /// </summary>
    /// <exception cref="InvalidOperationException">The flow was not made by <see cref="Cylinder"/>.</exception>
    public SiResult<ForcePerLength> LiftPerLength(Si<FluidDensity> density)
    {
        if (_body is null)
        {
            throw new InvalidOperationException("Lift is the force on a body: use Cylinder or JoukowskiAerofoil.");
        }

        var (u, v) = FarVelocity();
        var speed = Expression.Sqrt((u * u) + (v * v)).Simplify();
        return new((-(density.Value * speed * NetCirculation.Value)).Simplify());
    }
}
