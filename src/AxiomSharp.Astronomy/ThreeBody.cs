using System.Collections.Immutable;
using AxiomSharp.Core.Solving;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>The five points of equilibrium of the circular restricted three-body problem.</summary>
public enum LagrangePointName
{
    /// <summary>On the line of the two bodies, between them.</summary>
    L1,

    /// <summary>On the line of the two bodies, beyond the smaller one.</summary>
    L2,

    /// <summary>On the line of the two bodies, beyond the larger one.</summary>
    L3,

    /// <summary>Apex of the equilateral triangle that leads the smaller body ($y \gt 0$).</summary>
    L4,

    /// <summary>Apex of the equilateral triangle that trails the smaller body ($y \lt 0$).</summary>
    L5,
}

/// <summary>Behaviour of the linearised motion near a point of equilibrium.</summary>
public enum LinearStability
{
    /// <summary>The mass ratio contains letters or the sign of $1-27\mu(1-\mu)$ is not decided.</summary>
    Undecided = 0,

    /// <summary>All eigenvalues are distinct and purely imaginary: small disturbances stay small to first order.</summary>
    LinearlyStable,

    /// <summary>A disturbance grows: an eigenvalue has a positive real part, or a double eigenvalue gives a term $t\cos\omega t$.</summary>
    LinearlyUnstable,
}

/// <summary>A point of equilibrium in the normalised rotating frame: the distance of the two bodies is $1$, their barycentre is the origin.</summary>
/// <param name="Name">Which of the five points.</param>
/// <param name="X">Coordinate along the line from the larger to the smaller body; a <see cref="RootOfExpression"/> of a quintic for L1 to L3 in general.</param>
/// <param name="Y">Coordinate across it, in the plane of the orbit.</param>
/// <param name="JacobiConstant">Value of the zero-velocity function at the point.</param>
public sealed record LagrangePoint(LagrangePointName Name, Expression X, Expression Y, Expression JacobiConstant);

/// <summary>A point of equilibrium as lengths in the rotating frame, measured from the barycentre.</summary>
public sealed record ScaledLagrangePoint(LagrangePointName Name, SiResult<Length> X, SiResult<Length> Y);

/// <summary>
/// The circular restricted three-body problem in normalised units: two bodies of masses $1-\mu$ and $\mu$ circle their barycentre,
/// a third body of negligible mass moves in their field. In the frame that turns with them the larger body rests at $(-\mu,0)$
/// and the smaller one at $(1-\mu,0)$; distance, total mass and angular speed are $1$.
/// </summary>
/// <remarks>
/// The equations of motion $\ddot x-2\dot y=U_x$, $\ddot y+2\dot x=U_y$ with $U=\tfrac12(x^2+y^2)+\frac{1-\mu}{r_1}+\frac{\mu}{r_2}$
/// keep the Jacobi constant $C=2U-\dot x^2-\dot y^2$. Some books add $\mu(1-\mu)$ to $C$; it is not added here.
/// </remarks>
public sealed partial record RestrictedThreeBody
{
    private RestrictedThreeBody(Expression mu, ImmutableArray<Condition> conditions)
    {
        MassRatio = mu;
        Conditions = conditions;
    }

    /// <summary>$\mu=m_2/(m_1+m_2)$ with $0\lt\mu\le\tfrac12$.</summary>
    public Expression MassRatio { get; }

    /// <summary>What a mass ratio with letters or of undecided sign has to satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The problem with the mass ratio $\mu$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$\mu$ is not in $(0,\tfrac12]$; $\mu=0$ has no second body.</exception>
    public static RestrictedThreeBody Normalised(Expression mu)
    {
        ArgumentNullException.ThrowIfNull(mu);
        mu = mu.Simplify();
        var positive = Orbit.SignOf(mu);
        var small = Orbit.SignOf((1 - (2 * mu)).Simplify());
        if (positive <= 0 || small < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mu), $"The mass ratio {mu} must be in (0, 1/2]; it is the share of the smaller body.");
        }

        var conditions = ImmutableArray.CreateBuilder<Condition>();
        if (positive is null)
        {
            conditions.Add(new Condition.Relation(mu, RelationKind.Greater, 0));
        }

        if (small is null)
        {
            conditions.Add(new Condition.Relation(mu, RelationKind.LessOrEqual, Expression.Constant(new Rational(1, 2))));
        }

        return new RestrictedThreeBody(mu, conditions.ToImmutable());
    }

    /// <summary>The problem of two masses, the second the smaller one: $\mu=m_2/(m_1+m_2)$. $G$ cancels and is not needed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A mass is not positive or the second body is the larger one.</exception>
    public static RestrictedThreeBody FromMasses(Si<Mass> larger, Si<Mass> smaller)
        => FromShares(Positive(larger.Value, nameof(larger)), Positive(smaller.Value, nameof(smaller)));

    /// <summary>The problem of two bodies given by their gravitational parameters $GM$, the second the smaller one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is not positive or the second body is the larger one.</exception>
    public static RestrictedThreeBody FromGravitationalParameters(Si<GravitationalParameter> larger, Si<GravitationalParameter> smaller)
        => FromShares(Positive(larger.Value, nameof(larger)), Positive(smaller.Value, nameof(smaller)));

    internal static RestrictedThreeBody FromShares(Expression larger, Expression smaller)
        => Normalised((smaller / (larger + smaller).Simplify()).Simplify());

    internal static Expression Positive(Expression value, string name) => Orbit.SignOf(value) is <= 0
        ? throw new ArgumentOutOfRangeException(name, $"{value} must be positive.")
        : value;

    /// <summary>The mass ratio and what it has to satisfy; the points are not computed for this.</summary>
    public override string ToString()
        => $"restricted three-body problem, mu = {MassRatio}" + (Conditions.IsEmpty ? string.Empty : " if " + string.Join(", ", Conditions));

    /// <summary>All five points, L1 to L5.</summary>
    /// <exception cref="NotSupportedException">$\mu$ is not a rational number, see <see cref="Point"/>.</exception>
    public ImmutableArray<LagrangePoint> Points => [.. Enum.GetValues<LagrangePointName>().Select(Point)];

    /// <summary>
    /// One point. L4 and L5 are $(\tfrac12-\mu,\pm\tfrac{\sqrt3}{2})$ for every $\mu$, with $C=3-\mu+\mu^2$. L1 to L3 are roots of a
    /// quintic, exact as a <see cref="RootOfExpression"/> (or a fraction, such as $0$ for L1 at $\mu=\tfrac12$).
    /// </summary>
    /// <exception cref="NotSupportedException">L1 to L3 for a $\mu$ with letters or irrational: there is no closed form; use <see cref="CollinearPolynomial"/>.</exception>
    public LagrangePoint Point(LagrangePointName name)
    {
        var mu = MassRatio;
        if (name is LagrangePointName.L4 or LagrangePointName.L5)
        {
            var x = ((Expression.Constant(new Rational(1, 2))) - mu).Simplify();
            var half = Fn.Sqrt(3) / 2;
            var y = (name == LagrangePointName.L4 ? half : -half).Simplify();
            Steps.Add("the triangular points complete an equilateral triangle with the two bodies", x, "Lagrange");
            return new LagrangePoint(name, x, y, (3 - mu + (mu * mu)).Simplify());
        }

        if (mu.Simplify() is not ConstantExpression { Value: var m })
        {
            throw new NotSupportedException($"{name} has no closed form for the mass ratio {mu}: use a rational number or solve CollinearPolynomial.");
        }

        var root = CollinearRoot(name, m);
        Steps.Add($"{name} is the root of the quintic of its interval on the line of the two bodies", root, "equilibrium in the rotating frame");
        return new LagrangePoint(name, root, Expression.Constant(Rational.Zero), ZeroVelocity(root, Expression.Constant(Rational.Zero)));
    }

    /// <summary>
    /// The quintic in $x$ whose root in the interval of the point is L1, L2 or L3:
    /// $x(x+\mu)^2(x-1+\mu)^2-s_1(1-\mu)(x-1+\mu)^2-s_2\,\mu\,(x+\mu)^2$, with the signs $s_1$ of $x+\mu$ and $s_2$ of $x-1+\mu$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">L4 and L5 are not on the line.</exception>
    public Expression CollinearPolynomial(LagrangePointName name, Expression x)
    {
        ArgumentNullException.ThrowIfNull(x);
        var (s1, s2) = Signs(name);
        var a = x + MassRatio;
        var b = x - 1 + MassRatio;
        return (x * a * a * b * b) - (s1 * (1 - MassRatio) * b * b) - (s2 * MassRatio * a * a);
    }

    /// <summary>
    /// The zero-velocity function and its gradient as fast floating point code, for level curves. See
    /// <see cref="CompiledThreeBody{T}"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">The mass ratio contains letters.</exception>
    public CompiledThreeBody<T> Compile<T>()
        where T : IFloatingPointIeee754<T>
        => new(KeplerSolver.Number(MassRatio, 40));

    /// <summary>The zero-velocity function $2U=x^2+y^2+2(1-\mu)/r_1+2\mu/r_2$; motion with Jacobi constant $C$ needs $2U\ge C$.</summary>
    public Expression ZeroVelocity(Expression x, Expression y)
    {
        var (r1, r2) = Radii(x, y);
        return ((x * x) + (y * y) + (2 * (1 - MassRatio) / r1) + (2 * MassRatio / r2)).Simplify();
    }

    /// <summary>The gradient of <see cref="ZeroVelocity"/>; it vanishes exactly at the five points.</summary>
    public (Expression X, Expression Y) ZeroVelocityGradient(Expression x, Expression y)
    {
        var (r1, r2) = Radii(x, y);
        var w1 = (1 - MassRatio) / (r1 * r1 * r1);
        var w2 = MassRatio / (r2 * r2 * r2);
        return ((2 * (x - (w1 * (x + MassRatio)) - (w2 * (x - 1 + MassRatio)))).Simplify(),
            (2 * y * (1 - w1 - w2)).Simplify());
    }

    /// <summary>$C=2U(x,y)-v_x^2-v_y^2$ of a state in the rotating frame.</summary>
    public Expression JacobiConstant(Expression x, Expression y, Expression vx, Expression vy)
        => (ZeroVelocity(x, y) - (vx * vx) - (vy * vy)).Simplify();

    /// <summary>
    /// The characteristic polynomial $\lambda^4+\lambda^2+\tfrac{27}{4}\mu(1-\mu)$ of the linearised motion near L4 and L5.
    /// </summary>
    public Expression TriangularCharacteristicPolynomial(Expression lambda)
    {
        ArgumentNullException.ThrowIfNull(lambda);
        var square = lambda * lambda;
        return (square * square) + square + (Expression.Constant(new Rational(27, 4)) * MassRatio * (1 - MassRatio));
    }

    /// <summary>
    /// Linear stability. L1 to L3 are saddles and linearly unstable for every $\mu$. For L4 and L5 the two values of $\lambda^2$ are
    /// negative and different exactly if $27\mu(1-\mu)\lt1$, that is $\mu\lt(1-\sqrt{69}/9)/2=0.03852\ldots$; at equality the
    /// eigenvalues are double, which is linearly unstable. This says nothing about the nonlinear motion.
    /// </summary>
    public LinearStability Stability(LagrangePointName name)
    {
        if (name is LagrangePointName.L1 or LagrangePointName.L2 or LagrangePointName.L3)
        {
            return LinearStability.LinearlyUnstable;
        }

        var discriminant = (1 - (27 * MassRatio * (1 - MassRatio))).Expand().Simplify();
        return Orbit.SignOf(discriminant) switch
        {
            > 0 => LinearStability.LinearlyStable,
            null => LinearStability.Undecided,
            _ => LinearStability.LinearlyUnstable,
        };
    }

    private (Expression R1, Expression R2) Radii(Expression x, Expression y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        var a = (x + MassRatio).Simplify();
        var b = (x - 1 + MassRatio).Simplify();
        return (Fn.Sqrt((a * a) + (y * y)), Fn.Sqrt((b * b) + (y * y)));
    }

    private static (int First, int Second) Signs(LagrangePointName name) => name switch
    {
        LagrangePointName.L1 => (1, -1),
        LagrangePointName.L2 => (1, 1),
        LagrangePointName.L3 => (-1, -1),
        _ => throw new ArgumentOutOfRangeException(nameof(name), $"{name} is not on the line of the two bodies."),
    };

    private static Expression CollinearRoot(LagrangePointName name, Rational mu)
    {
        var (s1, s2) = Signs(name);
        var c = Rational.One - mu; // position of the smaller body; a = x + mu, b = x - c
        // x (x + mu)^2 (x - c)^2 with (x + mu)(x - c) = x^2 + p x + q
        var p = mu - c;
        var q = -mu * c;
        Rational[] coefficients =
        [
            (-s1 * c * c * c) - (s2 * mu * mu * mu),
            (q * q) + (2 * s1 * c * c) - (2 * s2 * mu * mu),
            (2 * p * q) - (s1 * c) - (s2 * mu),
            (p * p) + (2 * q),
            2 * p,
            Rational.One,
        ];

        // the interval of the point: between the bodies, beyond the smaller one or beyond the larger one (null is infinity)
        var (start, end) = name switch
        {
            LagrangePointName.L1 => ((Rational?)-mu, (Rational?)c),
            LagrangePointName.L2 => (c, null),
            _ => (null, -mu),
        };

        foreach (var factor in PolynomialRoots.Factor(coefficients).Factors)
        {
            var f = factor.Factor.Coefficients;
            if (factor.Factor.Degree == 1)
            {
                var root = -f[0] / f[1];
                if ((start is not { } low || root > low) && (end is not { } high || root < high))
                {
                    return Expression.Constant(root);
                }

                continue;
            }

            // counted exactly, so that only the root that is wanted is isolated, and isolated once
            var chain = SturmChain(f);
            var below = start is { } lower ? SignChanges(chain, null, -1) - SignChanges(chain, lower, 0) : 0;
            var upTo = end is { } upper ? SignChanges(chain, null, -1) - SignChanges(chain, upper, 0) : SignChanges(chain, null, -1) - SignChanges(chain, null, 1);
            if (upTo > below)
            {
                return new RootOfExpression(f, below); // the real roots come first, in ascending order
            }
        }

        throw new InvalidOperationException($"No root of the quintic of {name} lies in its interval.");
    }

    // Sturm's chain p, p', -rem(p, p'), ...; coefficients from the constant term on
    private static List<Rational[]> SturmChain(IReadOnlyList<Rational> p)
    {
        var chain = new List<Rational[]> { p.ToArray(), Enumerable.Range(1, p.Count - 1).Select(i => i * p[i]).ToArray() };
        while (chain[^1].Length > 1)
        {
            var remainder = chain[^2].ToArray();
            var divisor = chain[^1];
            for (var i = remainder.Length - 1; i >= divisor.Length - 1; i--)
            {
                var factor = remainder[i] / divisor[^1];
                for (var k = 0; k < divisor.Length; k++)
                {
                    remainder[i - divisor.Length + 1 + k] -= factor * divisor[k];
                }
            }

            var length = divisor.Length - 1;
            while (length > 0 && remainder[length - 1].IsZero)
            {
                length--;
            }

            if (length == 0)
            {
                break;
            }

            chain.Add([.. remainder.Take(length).Select(r => -r)]);
        }

        return chain;
    }

    // sign changes of the chain at x, or at minus or plus infinity (infinity = -1 or 1)
    private static int SignChanges(List<Rational[]> chain, Rational? x, int infinity)
    {
        var changes = 0;
        var last = 0;
        foreach (var q in chain)
        {
            int sign;
            if (x is { } point)
            {
                var value = Rational.Zero;
                for (var i = q.Length - 1; i >= 0; i--)
                {
                    value = (value * point) + q[i];
                }

                sign = value.CompareTo(Rational.Zero);
            }
            else
            {
                sign = q[^1].CompareTo(Rational.Zero) * (infinity < 0 && q.Length % 2 == 0 ? -1 : 1);
            }

            if (sign != 0)
            {
                changes += last != 0 && sign != last ? 1 : 0;
                last = sign;
            }
        }

        return changes;
    }
}

/// <summary>
/// The circular restricted three-body problem of two real bodies: their gravitational parameters and their distance. The points of
/// equilibrium are lengths in the rotating frame with the origin at the barycentre; <see cref="Normalised"/> holds the form with $\mu$ alone.
/// </summary>
public sealed record ThreeBodySystem
{
    private ThreeBodySystem(RestrictedThreeBody normalised, Expression distance, Expression totalParameter)
    {
        Normalised = normalised;
        Distance = new SiResult<Length>(distance);
        _totalParameter = totalParameter;
    }

    private readonly Expression _totalParameter;

    /// <summary>The normalised problem with $\mu$ alone.</summary>
    public RestrictedThreeBody Normalised { get; }

    /// <summary>Distance of the two bodies.</summary>
    public SiResult<Length> Distance { get; }

    /// <summary>Time of one revolution, $2\pi\sqrt{d^3/(\mu_1+\mu_2)}$.</summary>
    public SiResult<Duration> Period
    {
        get
        {
            var d = Distance.Value;
            return new SiResult<Duration>((2 * Fn.Pi * Fn.Sqrt(d * d * d / _totalParameter)).Simplify());
        }
    }

    /// <summary>The system of two bodies given by their gravitational parameters $GM$; the second is the smaller one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is not positive or the second body is the larger one.</exception>
    public static ThreeBodySystem FromGravitationalParameters(Si<GravitationalParameter> larger, Si<GravitationalParameter> smaller, Si<Length> distance)
    {
        var first = RestrictedThreeBody.Positive(larger.Value, nameof(larger));
        var second = RestrictedThreeBody.Positive(smaller.Value, nameof(smaller));
        var d = RestrictedThreeBody.Positive(distance.Value, nameof(distance));
        return new ThreeBodySystem(RestrictedThreeBody.FromShares(first, second), d, (first + second).Simplify());
    }

    /// <summary>
    /// The system of two masses. The points need only $\mu$; the period needs $G$, which the caller gives: it is a measured value,
    /// and the library ships only constants fixed by definition. The products $GM$ of Sun and planets are known far more precisely
    /// than $G$ and the masses on their own, so prefer <see cref="FromGravitationalParameters"/> where they are known.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is not positive or the second body is the larger one.</exception>
    public static ThreeBodySystem FromMasses(Si<Mass> larger, Si<Mass> smaller, Si<Length> distance, Si<GravitationalConstant> gravitationalConstant)
    {
        var first = RestrictedThreeBody.Positive(larger.Value, nameof(larger));
        var second = RestrictedThreeBody.Positive(smaller.Value, nameof(smaller));
        var d = RestrictedThreeBody.Positive(distance.Value, nameof(distance));
        var g = RestrictedThreeBody.Positive(gravitationalConstant.Value, nameof(gravitationalConstant));
        return new ThreeBodySystem(RestrictedThreeBody.FromShares(first, second), d, (g * (first + second)).Simplify());
    }

    /// <summary>A point as lengths in the rotating frame.</summary>
    /// <exception cref="NotSupportedException">L1 to L3 for a $\mu$ with letters or irrational.</exception>
    public ScaledLagrangePoint Point(LagrangePointName name)
    {
        var point = Normalised.Point(name);
        var d = Distance.Value;
        return new ScaledLagrangePoint(name, new SiResult<Length>((d * point.X).Simplify()), new SiResult<Length>((d * point.Y).Simplify()));
    }
}
