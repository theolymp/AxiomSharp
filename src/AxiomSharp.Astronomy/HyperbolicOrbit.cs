using System.Collections.Immutable;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>
/// An unbound orbit, $e &gt; 1$, with a negative semi-major axis $a$, the hyperbolic anomaly $F$ and Kepler's equation
/// $M = e\sinh F - F$, where $M = nt$ with $n = \sqrt{\mu/(-a)^3}$.
/// </summary>
public sealed record HyperbolicOrbit : Orbit
{
    internal HyperbolicOrbit(Expression mu, Expression q, Expression e, Expression? a, ImmutableArray<Condition> conditions)
        : base(mu, q, e, conditions)
    {
        A = (a ?? q / (1 - e)).Simplify();
    }

    private Expression A { get; }

    // for values whose signs were decided exactly by the caller
    internal HyperbolicOrbit Decided() => this with { Conditions = [] };

    /// <inheritdoc/>
    public override OrbitKind Kind => OrbitKind.Hyperbola;

    /// <summary>The semi-major axis $a = q/(1-e)$, negative.</summary>
    public SiResult<Length> SemiMajorAxis => new(A);

    /// <summary>The speed far away, $v_\infty = \sqrt{-\mu/a}$.</summary>
    public SiResult<Speed> ExcessSpeed => new(Expression.Sqrt(-Mu / A).Simplify());

    /// <summary>The true anomaly of the asymptote, $\arccos(-1/e)$: the orbit has $|\nu|$ below it.</summary>
    public SiResult<Angle> AsymptoteAnomaly => new(Fn.Atan2(Expression.Sqrt(E * E - 1), -1).Simplify());

    /// <summary>The mean motion $n = \sqrt{\mu/(-a)^3}$.</summary>
    public SiResult<AngularFrequency> MeanMotion => new(Expression.Sqrt(Mu / Expression.Pow(-A, 3)).Simplify());

    /// <summary>The hyperbolic anomaly $F = \operatorname{arsinh}\dfrac{\sqrt{e^2-1}\sin\nu}{1+e\cos\nu}$, a plain number.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The orbit does not reach this direction.</exception>
    public Expression HyperbolicAnomaly(Si<Angle> trueAnomaly)
    {
        var nu = trueAnomaly.Value;
        return Fn.Asinh(Expression.Sqrt(E * E - 1) * Expression.Sin(nu) / Reachable(nu)).Simplify();
    }

    /// <summary>The true anomaly $\nu = \operatorname{atan2}(\sqrt{e^2-1}\sinh F,\; e-\cosh F)$.</summary>
    public SiResult<Angle> TrueAnomalyFromHyperbolic(Expression hyperbolicAnomaly)
    {
        ArgumentNullException.ThrowIfNull(hyperbolicAnomaly);
        var f = hyperbolicAnomaly;
        return new(Fn.Atan2(Expression.Sqrt(E * E - 1) * Fn.Sinh(f), E - Fn.Cosh(f)).Simplify());
    }

    /// <summary>The mean anomaly $M = e\sinh F - F$.</summary>
    public Expression MeanAnomaly(Expression hyperbolicAnomaly)
    {
        ArgumentNullException.ThrowIfNull(hyperbolicAnomaly);
        return (E * Fn.Sinh(hyperbolicAnomaly) - hyperbolicAnomaly).Simplify();
    }

    /// <summary>
    /// Solves Kepler's equation $e\sinh F - F = M$ for $F$ by Newton's method inside the bracket
    /// $[\operatorname{arsinh}(M/e), \operatorname{arsinh}(M/(e-1))]$ (for $M &gt; 0$, odd in $M$), rounded to
    /// <paramref name="digits"/> decimal places.
    /// </summary>
    /// <exception cref="NotSupportedException">There are letters in $e$ or $M$.</exception>
    public Expression SolveKepler(Expression meanAnomaly, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(meanAnomaly);
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, DigitLimit);
        var m = meanAnomaly.Simplify();
        if (SignOf(m) == 0)
        {
            return m;
        }

        var working = digits + KeplerSolver.Guard(E, m);
        var x = KeplerSolver.Hyperbolic(KeplerSolver.Number(E, working), KeplerSolver.Number(m, working), working);
        Expression rounded = m.Simplify() is ConstantExpression { IsZero: true } ? Expression.Constant(Rational.Zero) : ConstantExpression.Approximately(RationalMath.Round(x, digits));
        Steps.Add("Kepler's equation e sinh F − F = M solved by bracketed Newton steps", rounded, "numerical, rounded");
        return rounded;
    }

    /// <inheritdoc/>
    public override SiResult<Duration> TimeSincePeriapsis(Si<Angle> trueAnomaly)
    {
        var f = HyperbolicAnomaly(trueAnomaly);
        var t = (MeanAnomaly(f) * Expression.Sqrt(Expression.Pow(-A, 3) / Mu)).Simplify();
        Steps.Add("t = (e sinh F − F) / n", t, "Kepler's equation");
        return new(t);
    }

    /// <inheritdoc/>
    public override OrbitPoint After(Si<Duration> time, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, DigitLimit);
        var t = time.Value.Simplify();
        if (SignOf(t) == 0)
        {
            return PointAt(Expression.Constant(Rational.Zero));
        }

        var motion = MeanMotion.Value;
        var mean = (motion * t).Simplify();
        var working = digits + KeplerSolver.Guard(E, mean, A, motion);
        var e = KeplerSolver.Number(E, working);
        var a = -KeplerSolver.Number(A, working);
        var n = KeplerSolver.Number(motion, working);
        var f = KeplerSolver.Hyperbolic(e, KeplerSolver.Number(mean, working), working);

        var cosh = RationalMath.Cosh(f, working);
        var sinh = RationalMath.Sinh(f, working);
        var root = RationalMath.Sqrt(e * e - Rational.One, working);
        var distance = e * cosh - Rational.One;
        var vx = -a * n * sinh / distance;
        var vy = a * n * root * cosh / distance;
        var nu = RationalMath.Atan2(root * sinh, e - cosh, working);
        Steps.Add("hyperbolic anomaly from Kepler's equation, then x = |a| (e − cosh F), y = |a| √(e² − 1) sinh F", null, "numerical, rounded");
        return KeplerSolver.Point(digits, nu, a * distance, a * (e - cosh), a * root * sinh, vx, vy,
            RationalMath.Sqrt(vx * vx + vy * vy, working));
    }
}
