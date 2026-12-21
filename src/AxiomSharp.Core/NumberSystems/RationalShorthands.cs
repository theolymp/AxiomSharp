#nullable enable

using System.Numerics;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// The fraction shorthand <c>1.Over(2)</c> $= \tfrac{1}{2}$: an exact <see cref="Rational"/> written the way it is read.
/// </summary>
/// <remarks>
/// <para>
/// It is the same value as <c>new Rational(1, 2)</c> and <c>(Rational)1 / 2</c> (normal form, sign in the numerator,
/// zero denominator throws). A negative numerator needs parentheses, <c>(-1).Over(2)</c>; <c>-1.Over(2)</c> is
/// $-(\tfrac{1}{2})$, which is the same number.
/// </para>
/// </remarks>
public static class RationalShorthands
{
    extension(int numerator)
    {
        /// <summary>The exact fraction $\tfrac{\text{numerator}}{\text{denominator}}$.</summary>
        public Rational Over(int denominator) => new(numerator, denominator);

        /// <summary>The exact fraction $\tfrac{\text{numerator}}{\text{denominator}}$.</summary>
        public Rational Over(long denominator) => new(numerator, denominator);

        /// <summary>The exact fraction $\tfrac{\text{numerator}}{\text{denominator}}$.</summary>
        public Rational Over(BigInteger denominator) => new(numerator, denominator);
    }

    extension(long numerator)
    {
        /// <summary>The exact fraction $\tfrac{\text{numerator}}{\text{denominator}}$.</summary>
        public Rational Over(long denominator) => new(numerator, denominator);

        /// <summary>The exact fraction $\tfrac{\text{numerator}}{\text{denominator}}$.</summary>
        public Rational Over(BigInteger denominator) => new(numerator, denominator);
    }

    extension(BigInteger numerator)
    {
        /// <summary>The exact fraction $\tfrac{\text{numerator}}{\text{denominator}}$.</summary>
        public Rational Over(BigInteger denominator) => new(numerator, denominator);
    }
}
