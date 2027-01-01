using System.Collections.Immutable;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>
/// A bound orbit, $0 \le e &lt; 1$, with the eccentric anomaly $E$ and Kepler's equation $M = E - e\sin E$, where the mean
/// anomaly $M = nt$ grows uniformly with the mean motion $n = \sqrt{\mu/a^3}$.
/// </summary>
public sealed record EllipticOrbit : Orbit
{
    internal EllipticOrbit(Expression mu, Expression q, Expression e, Expression? a, ImmutableArray<Condition> conditions)
        : base(mu, q, e, conditions)
    {
        A = (a ?? q / (1 - e)).Simplify();
    }

    private Expression A { get; }

    // for values whose signs were decided exactly by the caller
    internal EllipticOrbit Decided() => this with { Conditions = [] };

    /// <inheritdoc/>
    public override OrbitKind Kind => OrbitKind.Ellipse;

    /// <summary>The semi-major axis $a = q/(1-e)$.</summary>
    public SiResult<Length> SemiMajorAxis => new(A);

    /// <summary>The largest distance $a(1+e)$.</summary>
    public SiResult<Length> ApoapsisDistance => new((A * (1 + E)).Simplify());

    /// <summary>The speed at the apoapsis, $\sqrt{\mu(1-e)/(a(1+e))}$.</summary>
    public SiResult<Speed> ApoapsisSpeed => new(Expression.Sqrt(Mu * (1 - E) / (A * (1 + E))).Simplify());

    /// <summary>The period $T = 2\pi\sqrt{a^3/\mu}$ (Kepler's third law).</summary>
    public SiResult<Duration> Period
    {
        get
        {
            var t = (2 * Expression.Pi * Expression.Sqrt(Expression.Pow(A, 3) / Mu)).Simplify();
            Steps.Add("Kepler's third law T = 2π √(a³/μ)", t, "two-body problem");
            return new(t);
        }
    }

    /// <summary>The mean motion $n = \sqrt{\mu/a^3}$, the mean angle per second.</summary>
    public SiResult<AngularFrequency> MeanMotion => new(Expression.Sqrt(Mu / Expression.Pow(A, 3)).Simplify());

    /// <summary>The eccentric anomaly $E = \operatorname{atan2}(\sqrt{1-e^2}\sin\nu,\; e+\cos\nu)$ at the true anomaly, in $(-\pi, \pi]$.</summary>
    public SiResult<Angle> EccentricAnomaly(Si<Angle> trueAnomaly)
    {
        var nu = trueAnomaly.Value;
        return new(Fn.Atan2(Expression.Sqrt(1 - E * E) * Expression.Sin(nu), E + Expression.Cos(nu)).Simplify());
    }

    /// <summary>The true anomaly $\nu = \operatorname{atan2}(\sqrt{1-e^2}\sin E,\; \cos E - e)$, in $(-\pi, \pi]$.</summary>
    public SiResult<Angle> TrueAnomalyFromEccentric(Si<Angle> eccentricAnomaly)
    {
        var x = eccentricAnomaly.Value;
        return new(Fn.Atan2(Expression.Sqrt(1 - E * E) * Expression.Sin(x), Expression.Cos(x) - E).Simplify());
    }

    /// <summary>The mean anomaly $M = E - e\sin E$ (Kepler's equation read forwards).</summary>
    public SiResult<Angle> MeanAnomaly(Si<Angle> eccentricAnomaly)
    {
        var x = eccentricAnomaly.Value;
        return new((x - E * Expression.Sin(x)).Simplify());
    }

    /// <summary>
    /// Solves Kepler's equation $E - e\sin E = M$ for $E$ by Newton's method inside the bracket $[M-e, M+e]$, rounded to
    /// <paramref name="digits"/> decimal places. A circle and $M = 0$ give $E = M$ exactly.
    /// </summary>
    /// <param name="meanAnomaly">The mean anomaly, a number without letters unless the orbit is a circle.</param>
    /// <param name="digits">Decimal places, 1 to 1000.</param>
    /// <exception cref="NotSupportedException">There are letters in $e$ or $M$.</exception>
    public SiResult<Angle> SolveKepler(Si<Angle> meanAnomaly, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, DigitLimit);
        var m = meanAnomaly.Value.Simplify();
        if (SignOf(E) == 0 || SignOf(m) == 0)
        {
            return new(m);
        }

        var working = digits + KeplerSolver.Guard(E, m);
        var x = KeplerSolver.Elliptic(KeplerSolver.Number(E, working), KeplerSolver.Number(m, working), working);
        var rounded = RationalMath.Round(x, digits);
        Steps.Add("Kepler's equation E − e sin E = M solved by bracketed Newton steps", Expression.Constant(rounded), "numerical, rounded");
        return new(Expression.Constant(rounded));
    }

    /// <inheritdoc/>
    public override SiResult<Duration> TimeSincePeriapsis(Si<Angle> trueAnomaly)
    {
        var nu = trueAnomaly.Value.Simplify();
        var x = EccentricAnomaly(nu).Value;
        var t = (MeanAnomaly(x).Value * Expression.Sqrt(Expression.Pow(A, 3) / Mu)).Simplify();
        Steps.Add("t = (E − e sin E) / n", t, "Kepler's equation");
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
        if (SignOf(E) == 0)
        {
            return PointAt((motion * t).Simplify());
        }

        var mean = (motion * t).Simplify();
        var working = digits + KeplerSolver.Guard(E, mean, A, motion);
        var e = KeplerSolver.Number(E, working);
        var a = KeplerSolver.Number(A, working);
        var n = KeplerSolver.Number(motion, working);
        var x = KeplerSolver.Elliptic(e, KeplerSolver.Number(mean, working), working);

        var cos = RationalMath.Cos(x, working);
        var sin = RationalMath.Sin(x, working);
        var root = RationalMath.Sqrt(Rational.One - e * e, working);
        var distance = Rational.One - e * cos;
        var vx = -a * n * sin / distance;
        var vy = a * n * root * cos / distance;
        var nu = RationalMath.Atan2(root * sin, cos - e, working);
        Steps.Add("eccentric anomaly from Kepler's equation, then x = a (cos E − e), y = a √(1 − e²) sin E", null, "numerical, rounded");
        return KeplerSolver.Point(digits, nu, a * distance, a * (cos - e), a * root * sin, vx, vy,
            RationalMath.Sqrt(vx * vx + vy * vy, working));
    }
}
