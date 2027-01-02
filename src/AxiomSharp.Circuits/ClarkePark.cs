using System.Runtime.CompilerServices;

namespace AxiomSharp.Circuits;

/// <summary>The factor of the Clarke transform.</summary>
public enum ClarkeScaling
{
    /// <summary>Factor $2/3$: $\alpha$ has the amplitude of a balanced phase quantity; power is $\tfrac32 (u_\alpha i_\alpha + u_\beta i_\beta) + 3 u_\gamma i_\gamma$.</summary>
    AmplitudeInvariant,

    /// <summary>Factor $\sqrt{2/3}$: the matrix is orthogonal, power is $u_\alpha i_\alpha + u_\beta i_\beta + u_\gamma i_\gamma$.</summary>
    PowerInvariant,
}

/// <summary>Three phase quantities at one instant.</summary>
public sealed record PhaseValues(Expression First, Expression Second, Expression Third);

/// <summary>Quantities in the fixed $\alpha\beta\gamma$ frame.</summary>
public sealed record ClarkeComponents(Expression Alpha, Expression Beta, Expression Gamma, ClarkeScaling Scaling)
{
    /// <summary>The phase quantities again.</summary>
    public PhaseValues Inverse()
    {
        var f = new ExactField([Alpha, Beta, Gamma], 2, 3);
        Ratio a = f.Of(Alpha), b = f.Of(Beta), c = f.Of(Gamma);
        var half = f.Of(new Rational(1, 2));
        var k = f.One;
        if (Scaling == ClarkeScaling.PowerInvariant)
        {
            k = f.Div(f.Root(2), f.Root(3));
            c = f.Div(c, f.Root(3));
        }

        var cross = f.Mul(f.Mul(f.Root(3), half), b);
        var back = f.Sub(f.Zero, f.Mul(a, half));
        Expression Phase(Ratio v) => f.Expr(f.Add(f.Mul(k, v), c));
        return new(Phase(a), Phase(f.Add(back, cross)), Phase(f.Sub(back, cross)));
    }

    /// <summary>
    /// The Park transform into a frame turned by <paramref name="angle"/>: $d = \alpha\cos\theta + \beta\sin\theta$,
    /// $q = -\alpha\sin\theta + \beta\cos\theta$.
    /// </summary>
    public ParkComponents Park(Si<Angle> angle)
    {
        var (d, q) = ParkComponents.Turn(Alpha, Beta, angle.Value, 1);
        return new(d, q, Gamma, angle.Value, Scaling);
    }
}

/// <summary>Quantities in the rotating $dq0$ frame.</summary>
public sealed record ParkComponents(Expression D, Expression Q, Expression Zero, Expression Angle, ClarkeScaling Scaling)
{
    /// <summary>Back into the fixed frame.</summary>
    public ClarkeComponents Inverse()
    {
        var (alpha, beta) = Turn(D, Q, Angle, -1);
        return new(alpha, beta, Zero, Scaling);
    }

    // turned by -angle (sense 1) or by angle (sense -1); cos and sin stay one letter each
    internal static (Expression, Expression) Turn(Expression x, Expression y, Expression angle, int sense)
    {
        var cos = Expression.Cos(angle).Simplify();
        var sin = Expression.Sin(angle).Simplify();
        var f = new ExactField([x, y, cos, sin], 2, 3);
        Ratio a = f.Of(x), b = f.Of(y), c = f.Of(cos), s = f.Mul(f.Of(new Rational(sense)), f.Of(sin));
        return (f.Expr(f.Add(f.Mul(a, c), f.Mul(b, s))), f.Expr(f.Sub(f.Mul(b, c), f.Mul(a, s))));
    }
}

/// <summary>The Clarke transform of three phase quantities.</summary>
public static class Clarke
{
    /// <summary>
    /// $\alpha = k\,(x_1 - \tfrac{x_2 + x_3}{2})$, $\beta = k\,\tfrac{\sqrt3}{2}(x_2 - x_3)$ and $\gamma = (x_1+x_2+x_3)/3$
    /// (amplitude invariant, $k = 2/3$) or $(x_1+x_2+x_3)/\sqrt3$ (power invariant, $k = \sqrt{2/3}$).
    /// </summary>
    [OverloadResolutionPriority(1)]
    public static ClarkeComponents Transform(Expression x1, Expression x2, Expression x3, ClarkeScaling scaling)
    {
        if (scaling is not (ClarkeScaling.AmplitudeInvariant or ClarkeScaling.PowerInvariant))
        {
            throw new ArgumentOutOfRangeException(nameof(scaling), scaling, "Unknown scaling.");
        }

        var f = new ExactField([x1, x2, x3], 2, 3);
        Ratio a = f.Of(x1), b = f.Of(x2), c = f.Of(x3);
        var half = f.Of(new Rational(1, 2));
        var power = scaling == ClarkeScaling.PowerInvariant;
        var k = power ? f.Div(f.Root(2), f.Root(3)) : f.Of(new Rational(2, 3));
        var sum = f.Add(f.Add(a, b), c);
        var alpha = f.Mul(k, f.Sub(a, f.Mul(half, f.Add(b, c))));
        var beta = f.Mul(k, f.Mul(f.Mul(f.Root(3), half), f.Sub(b, c)));
        var gamma = power ? f.Div(sum, f.Root(3)) : f.Div(sum, f.Of(new Rational(3)));
        return new(f.Expr(alpha), f.Expr(beta), f.Expr(gamma), scaling);
    }

    /// <summary>The transform of three voltages in volts.</summary>
    public static ClarkeComponents Transform(Si<ElectricPotential> x1, Si<ElectricPotential> x2, Si<ElectricPotential> x3, ClarkeScaling scaling) =>
        Transform(x1.Value, x2.Value, x3.Value, scaling);

    /// <summary>The transform of three currents in amperes.</summary>
    public static ClarkeComponents Transform(Si<ElectricCurrent> x1, Si<ElectricCurrent> x2, Si<ElectricCurrent> x3, ClarkeScaling scaling) =>
        Transform(x1.Value, x2.Value, x3.Value, scaling);
}
