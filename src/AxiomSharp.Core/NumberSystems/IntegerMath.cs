#nullable enable

using System.Numerics;
using System.Numerics.Tensors;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Generic exact integer algorithms over the .NET generic-math interfaces: they work for <see cref="int"/>,
/// <see cref="long"/>, <see cref="Int128"/>, <see cref="BigInteger"/>, <see cref="Integer"/> and any other
/// <see cref="IBinaryInteger{TSelf}"/>. Each algorithm asks for the weakest interface it needs.
/// </summary>
/// <remarks>
/// Fixed-width types are <b>checked</b>: results that do not fit throw <see cref="OverflowException"/>, they never wrap.
/// For primitive type arguments the JIT specialises the generic code, so there is no boxing and no virtual call.
/// </remarks>
public static class IntegerMath
{
    /// <summary>
    /// Greatest common divisor $\gcd(a, b) \ge 0$ (Euclid's algorithm; $\gcd(0, 0) = 0$).
    /// <see cref="BigInteger"/> and <see cref="Integer"/> use their dedicated (binary-GCD) kernels.
    /// </summary>
    /// <exception cref="OverflowException">The gcd of <c>MinValue</c> and 0 does not fit a fixed-width signed type.</exception>
    public static T Gcd<T>(T a, T b) where T : IBinaryInteger<T>
    {
        if (typeof(T) == typeof(Integer))
        {
            return (T)(object)Integer.Gcd((Integer)(object)a, (Integer)(object)b);
        }

        if (typeof(T) == typeof(BigInteger))
        {
            return (T)(object)BigInteger.GreatestCommonDivisor((BigInteger)(object)a, (BigInteger)(object)b);
        }

        while (!T.IsZero(b))
        {
            (a, b) = (b, a % b);
        }

        return T.IsNegative(a) ? checked(-a) : a;
    }

    /// <summary>Least common multiple $\operatorname{lcm}(a, b) \ge 0$ (0 if either argument is 0).</summary>
    public static T Lcm<T>(T a, T b) where T : IBinaryInteger<T>
    {
        if (T.IsZero(a) || T.IsZero(b))
        {
            return T.Zero;
        }

        T g = Gcd(a, b);
        T r = checked(a / g * b);
        return T.IsNegative(r) ? checked(-r) : r;
    }

    /// <summary>
    /// Power $x^n$ for $n \ge 0$ by repeated squaring, needing only multiplication and the multiplicative identity
    /// (so it also works for matrices, polynomials, <see cref="Rational"/>, <c>double</c>, ...).
    /// </summary>
    public static T Pow<T>(T value, int exponent) where T : IMultiplyOperators<T, T, T>, IMultiplicativeIdentity<T, T>
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exponent);
        T result = T.MultiplicativeIdentity;
        while (exponent > 0)
        {
            if ((exponent & 1) != 0)
            {
                result = result * value;
            }

            exponent >>= 1;
            if (exponent > 0)
            {
                value = value * value;
            }
        }
        return result;
    }

    /// <summary>
    /// Sum of a span, needing only addition and the additive identity. Delegates to
    /// <see cref="TensorPrimitives"/>, which is vectorised for <c>double</c>, <c>float</c>, <c>int</c>, <c>long</c> and
    /// falls back to a scalar loop for every other type (<see cref="Rational"/>, <see cref="Integer"/>, ...).
    /// </summary>
    /// <remarks>Fixed-width integer sums wrap like the BCL's; use <see cref="Integer"/> or <see cref="long"/> accumulation (<c>SumChecked</c>) for exact results.</remarks>
    public static T Sum<T>(ReadOnlySpan<T> values) where T : IAdditionOperators<T, T, T>, IAdditiveIdentity<T, T>
        => TensorPrimitives.Sum(values);

    /// <summary>Exact sum of fixed-width integers: accumulates in <see cref="Integer"/> so it cannot overflow.</summary>
    public static Integer SumExact<T>(ReadOnlySpan<T> values) where T : IBinaryInteger<T>
    {
        Integer total = Integer.Zero;
        foreach (T v in values)
        {
            total += Integer.CreateChecked(v);
        }

        return total;
    }

    /// <summary>Dot product of two spans of equal length (<see cref="TensorPrimitives.Dot{T}"/>).</summary>
    public static T Dot<T>(ReadOnlySpan<T> x, ReadOnlySpan<T> y)
        where T : IAdditionOperators<T, T, T>, IAdditiveIdentity<T, T>, IMultiplyOperators<T, T, T>, IMultiplicativeIdentity<T, T>
        => TensorPrimitives.Dot(x, y);

    /// <summary>
    /// Extended Euclid: returns $g = \gcd(a, b)$ and Bézout coefficients with $x a + y b = g$.
    /// </summary>
    public static (T Gcd, T X, T Y) ExtendedGcd<T>(T a, T b) where T : IBinaryInteger<T>, ISignedNumber<T>
    {
        T oldR = a, r = b, oldS = T.One, s = T.Zero, oldT = T.Zero, t = T.One;
        while (!T.IsZero(r))
        {
            T q = oldR / r;
            (oldR, r) = (r, checked(oldR - q * r));
            (oldS, s) = (s, checked(oldS - q * s));
            (oldT, t) = (t, checked(oldT - q * t));
        }
        if (T.IsNegative(oldR)) { oldR = checked(-oldR); oldS = checked(-oldS); oldT = checked(-oldT); }
        return (oldR, oldS, oldT);
    }
}
