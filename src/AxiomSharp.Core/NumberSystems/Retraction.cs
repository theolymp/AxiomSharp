#nullable enable

using System.Numerics;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Retraction: the explicit way down the number tower. Every type that embeds a smaller one offers
/// <c>TryRetract(out TTarget)</c> (false if the value is not in the smaller type) and <c>Retract()</c> (throws
/// <see cref="InvalidCastException"/>), e.g. $\tfrac{4}{2} \in \mathbb{Q} \to 2 \in \mathbb{Z}$ or
/// $3 + 0\sqrt{2} \to 3$. The way up is implicit and lossless (integers to <see cref="Rational"/> and so on).
/// </summary>
public static class Retraction
{
    /// <summary>The integer value of an integral rational.</summary>
    public static bool TryRetract(this Rational value, out BigInteger integer)
    {
        integer = value.IsInteger ? value.Numerator : default;
        return value.IsInteger;
    }

    /// <summary>The integer value of an integral rational.</summary>
    /// <exception cref="InvalidCastException">The value is not an integer.</exception>
    public static BigInteger Retract(this Rational value) =>
        value.TryRetract(out BigInteger integer) ? integer : throw NotIn(value, "Z");

    /// <summary>The rational value of an algebraic number without surd or imaginary part.</summary>
    public static bool TryRetract(this AlgebraicNumber value, out Rational rational)
    {
        rational = value.IsRational ? value.A : default;
        return value.IsRational;
    }

    /// <summary>The rational value of an algebraic number without surd or imaginary part.</summary>
    /// <exception cref="InvalidCastException">The value is not rational.</exception>
    public static Rational Retract(this AlgebraicNumber value) =>
        value.TryRetract(out Rational rational) ? rational : throw NotIn(value, "Q");

    /// <summary>The rational value of a cyclotomic number in $\mathbb{Q}$.</summary>
    public static bool TryRetract(this CyclotomicNumber value, out Rational rational)
    {
        rational = value.IsRational ? value.ToRational() : default;
        return value.IsRational;
    }

    /// <summary>The rational value of a cyclotomic number in $\mathbb{Q}$.</summary>
    /// <exception cref="InvalidCastException">The value is not rational.</exception>
    public static Rational Retract(this CyclotomicNumber value) =>
        value.TryRetract(out Rational rational) ? rational : throw NotIn(value, "Q");

    /// <summary>The rational value of a number-field element in $\mathbb{Q}$.</summary>
    public static bool TryRetract(this NumberFieldElement value, out Rational rational)
    {
        rational = value.IsRational ? value.ToRational() : default;
        return value.IsRational;
    }

    /// <summary>The rational value of a number-field element in $\mathbb{Q}$.</summary>
    /// <exception cref="InvalidCastException">The value is not rational.</exception>
    public static Rational Retract(this NumberFieldElement value) =>
        value.TryRetract(out Rational rational) ? rational : throw NotIn(value, "Q");

    /// <summary>The exact rational value of a real that is known to be rational.</summary>
    public static bool TryRetract(this Real value, out Rational rational) => value.TryGetRational(out rational);

    /// <summary>The exact rational value of a real that is known to be rational.</summary>
    /// <exception cref="InvalidCastException">The value is not an exact rational.</exception>
    public static Rational Retract(this Real value) =>
        value.TryRetract(out Rational rational) ? rational : throw NotIn(value, "Q");

    /// <summary>The real part of a complex number with zero imaginary part.</summary>
    public static bool TryRetract<T>(this ComplexOf<T> value, out T real)
        where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
    {
        real = value.IsReal ? value.Re : T.Zero;
        return value.IsReal;
    }

    /// <summary>The real part of a complex number with zero imaginary part.</summary>
    /// <exception cref="InvalidCastException">The imaginary part is not zero.</exception>
    public static T Retract<T>(this ComplexOf<T> value)
        where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T> =>
        value.TryRetract(out T real) ? real : throw NotIn(value, "the real numbers");

    internal static InvalidCastException NotIn(object? value, string target) => new($"{value} is not in {target}.");
}
