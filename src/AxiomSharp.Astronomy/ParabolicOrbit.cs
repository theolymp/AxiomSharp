using System.Collections.Immutable;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>
/// A parabolic orbit, $e = 1$. With $D = \tan(\nu/2)$ Barker's equation $t = \sqrt{2q^3/\mu}\,(D + D^3/3)$ gives the time, and
/// it is solved for $D$ in closed form, so the position after a time is exact.
/// </summary>
public sealed record ParabolicOrbit : Orbit
{
    internal ParabolicOrbit(Expression mu, Expression q, ImmutableArray<Condition> conditions) : base(mu, q, 1, conditions) { }

    // for values whose signs were decided exactly by the caller
    internal ParabolicOrbit Decided() => this with { Conditions = [] };

    /// <inheritdoc/>
    public override OrbitKind Kind => OrbitKind.Parabola;

    /// <inheritdoc/>
    public override SiResult<Duration> TimeSincePeriapsis(Si<Angle> trueAnomaly)
    {
        var nu = trueAnomaly.Value.Simplify();
        Reachable(nu);
        var d = Expression.Tan(nu / 2).Simplify();
        var t = (Expression.Sqrt(2 * Expression.Pow(Q, 3) / Mu) * (d + Expression.Pow(d, 3) / 3)).Simplify();
        Steps.Add("Barker's equation t = √(2q³/μ) (D + D³/3) with D = tan(ν/2)", t, "parabolic motion");
        return new(t);
    }

    /// <summary>
    /// $D = \tan(\nu/2)$ at the time $t$: the real root of $D^3 + 3D = 3W$ with $W = t\sqrt{\mu/(2q^3)}$, namely
    /// $D = y - 1/y$ with $y = \sqrt[3]{A + \sqrt{A^2+1}}$ and $A = 3W/2$. A rational root is returned as a number.
    /// </summary>
    public Expression SolveBarker(Si<Duration> time)
    {
        var w = (time.Value * Expression.Sqrt(Mu / (2 * Expression.Pow(Q, 3)))).Simplify();
        var d = RationalRoot(w) ?? CardanoRoot(w);
        Steps.Add("Barker's equation solved in closed form for D = tan(ν/2)", d, "cubic with one real root");
        return d;
    }

    /// <inheritdoc/>
    public override OrbitPoint After(Si<Duration> time, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, DigitLimit);
        var d = SolveBarker(time);
        var square = (d * d).Simplify();
        var r = (Q * (1 + square)).Simplify();
        var factor = Expression.Sqrt(2 * Mu / Q) / (1 + square);
        return new OrbitPoint(
            Fn.Atan2((2 * d).Simplify(), (1 - square).Simplify()).Simplify(),
            r,
            (Q * (1 - square)).Simplify(),
            (2 * Q * d).Simplify(),
            (-factor * d).Simplify(),
            factor.Simplify(),
            Expression.Sqrt(2 * Mu / r).Simplify(),
            true);
    }

    private static Expression CardanoRoot(Expression w)
    {
        var a = 3 * w / 2;
        var y = Fn.Cbrt(a + Expression.Sqrt(a * a + 1));
        return (y - 1 / y).Simplify();
    }

    // W = D + D^3/3 with a rational D that has a short decimal form, checked exactly
    private static Expression? RationalRoot(Expression w)
    {
        if (w is not ConstantExpression { Value: var value })
        {
            return null;
        }

        var approximation = CardanoRoot(w).Evaluate(40);
        var candidate = RationalMath.Round(approximation, 20);
        return candidate + candidate * candidate * candidate / 3 == value ? Expression.Constant(candidate) : null;
    }
}
