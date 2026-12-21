#nullable enable

using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

public abstract partial record Expression
{
    /// <summary>
    /// The exact rational value of a constant expression (after simplification, so <c>2 + 3</c> retracts to 5);
    /// false for expressions with variables or irrational constants such as $\sqrt 2$.
    /// </summary>
    public bool TryRetract(out Rational value)
    {
        if ((this as ConstantExpression ?? (GetVariables().IsEmpty ? Simplify() as ConstantExpression : null)) is { } c)
        {
            value = c.Value;
            return true;
        }
        value = default;
        return false;
    }

    /// <summary>The integer value of a constant integral expression.</summary>
    public bool TryRetract(out BigInteger value)
    {
        value = default;
        return TryRetract(out Rational r) && r.TryRetract(out value);
    }

    /// <summary>The exact rational value of a constant expression; <c>Retract().Retract()</c> goes on to the integers.</summary>
    /// <exception cref="InvalidCastException">The expression is not a rational constant.</exception>
    public Rational Retract() => TryRetract(out Rational r) ? r : throw Retraction.NotIn(this, "Q");
}
