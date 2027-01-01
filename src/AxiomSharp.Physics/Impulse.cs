using AxiomSharp.Core.Expressions;
using AxiomSharp.Calculus;

namespace AxiomSharp.Physics;

/// <summary>Impulse, change of momentum, average force and angular impulse. Plain numbers are in coherent SI units.</summary>
public static class Impulse
{
    private static Expression Given<TKind>(Si<TKind> value, string name)
        where TKind : ISiKind
        => value.ValueOrNull ?? throw new ArgumentNullException(name, $"No {TKind.Name} was given for {name}.");

    /// <summary>The impulse $J = F\,\Delta t$ of a constant force (N) over a duration (s).</summary>
    public static SiResult<Momentum> Of(Si<Force> force, Si<Duration> time)
        => new((Given(force, nameof(force)) * CollisionValues.Positive(time.ValueOrNull, nameof(time), "duration")).Simplify());

    /// <summary>
    /// The impulse $J = \int_{t_0}^{t_1} F(t)\,dt$ of a force (N) that is a formula in the time variable (s). The bounds may be
    /// letters. A value $F(t_1) - F(t_0)$ of an antiderivative is returned only where the force is proven continuous: on the
    /// interval for numeric bounds and a force in $t$ alone, else on the whole line (polynomials, sine, cosine, exponential,
    /// divisors free of $t$). Otherwise, and without an elementary antiderivative, the result is the unevaluated integral.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The force has a pole in the interval, a numeric $t_0$ lies after $t_1$, or a bound contains the time variable.
    /// </exception>
    public static SiResult<Momentum> Of(Expression force, VariableExpression time, Si<Duration> from, Si<Duration> to)
    {
        ArgumentNullException.ThrowIfNull(force);
        ArgumentNullException.ThrowIfNull(time);
        var (start, end) = (Given(from, nameof(from)).Simplify(), Given(to, nameof(to)).Simplify());
        if (start.GetSymbols().Contains(time.Symbol) || end.GetSymbols().Contains(time.Symbol))
        {
            throw new ArgumentException($"A bound contains the time variable {time.Name}.", nameof(to));
        }

        var (a, b) = (CollisionValues.Number(start), CollisionValues.Number(end));
        if (a > b)
        {
            throw new ArgumentException($"The interval runs backwards: from {ExpressionText.Factor(start)} s to {ExpressionText.Factor(end)} s.", nameof(to));
        }

        var proven = Entire(force, time);
        if (!proven && a is { } low && b is { } high && force.GetSymbols().All(symbol => symbol.Equals(time.Symbol)))
        {
            // false (a pole) goes on to the integration, which names the point and throws
            proven = CertifiedRoots.IsContinuousOn(force, time, low, high, out _) != null;
        }

        return new(proven
            ? Integration.Integrate(force, time, start, end).Simplify()
            : new DefiniteIntegral(force, time, start, end));
    }

    // continuous for every real time, whatever the other letters are
    private static bool Entire(Expression e, VariableExpression time)
        => !e.GetSymbols().Contains(time.Symbol) || e switch
        {
            VariableExpression => true,
            NegateExpression n => Entire(n.Operand, time),
            FunctionExpression { FunctionName: "sin" or "cos" or "exp" } f => Entire(f.Argument, time),
            AddExpression x => Entire(x.Left, time) && Entire(x.Right, time),
            SubtractExpression x => Entire(x.Left, time) && Entire(x.Right, time),
            MultiplyExpression x => Entire(x.Left, time) && Entire(x.Right, time),
            DivideExpression x => !x.Right.GetSymbols().Contains(time.Symbol) && Entire(x.Left, time),
            PowerExpression x => x.Right is ConstantExpression { Value: var p } && p.Denominator == 1 && p >= Rational.Zero && Entire(x.Left, time),
            _ => false,
        };

    /// <summary>The change of momentum $\Delta p = m\,(v_1 - v_0)$.</summary>
    public static SiResult<Momentum> ChangeOfMomentum(Si<Mass> mass, Si<Speed> before, Si<Speed> after)
        => new((CollisionValues.Positive(mass.ValueOrNull, nameof(mass), "mass") * (Given(after, nameof(after)) - Given(before, nameof(before)))).Simplify());

    /// <summary>The average force $\bar F = J/\Delta t$.</summary>
    public static SiResult<Force> AverageForce(Si<Momentum> impulse, Si<Duration> time)
        => new((Given(impulse, nameof(impulse)) / CollisionValues.Positive(time.ValueOrNull, nameof(time), "duration")).Simplify());

    /// <summary>The angular impulse $\tau\,\Delta t$ of a constant torque (N·m), a change of angular momentum.</summary>
    public static SiResult<RotationalMomentum> Angular(Si<Torque> torque, Si<Duration> time)
        => new((Given(torque, nameof(torque)) * CollisionValues.Positive(time.ValueOrNull, nameof(time), "duration")).Simplify());

    /// <summary>The angular impulse $r\,J$ of an impulse at the perpendicular distance $r$ from the axis.</summary>
    public static SiResult<RotationalMomentum> Moment(Si<Length> arm, Si<Momentum> impulse)
        => new((Given(arm, nameof(arm)) * Given(impulse, nameof(impulse))).Simplify());
}
