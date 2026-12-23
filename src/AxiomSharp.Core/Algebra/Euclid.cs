#nullable enable

using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// Euclidean algorithms over any <see cref="IEuclideanOps{T}"/> witness (<see cref="IntegerEuclid{T}"/>,
/// <see cref="PolynomialEuclid{T, TField}"/>). Overloads without witness exist for every signed integer type
/// (<c>int</c>, <c>long</c>, <c>Int128</c>, <see cref="BigInteger"/>, <see cref="Integer"/>) and for <see cref="Polynomial{T}"/> over a field.
/// </summary>
public static class Euclid
{
    /// <summary>Greatest common divisor in normal form (non-negative for integers).</summary>
    public static T Gcd<T, TOps>(T a, T b) where TOps : IEuclideanOps<T>
    {
        while (!TOps.IsZero(b))
        {
            (a, b) = (b, TOps.DivRem(a, b).Remainder);
        }

        return TOps.Multiply(TOps.NormalizingUnit(a), a);
    }

    /// <summary>$\gcd(a, b)$ of two integers.</summary>
    public static T Gcd<T>(T a, T b) where T : IBinaryInteger<T>, ISignedNumber<T> => Gcd<T, IntegerEuclid<T>>(a, b);

    /// <summary>The monic $\gcd(a, b)$ of two polynomials over a field ($0$ for $a = b = 0$).</summary>
    /// <exception cref="ArgumentException">A leading coefficient is not a unit (the coefficients are not a field).</exception>
    public static Polynomial<T> Gcd<T>(Polynomial<T> a, Polynomial<T> b)
    {
        while (!b.IsZero)
        {
            (a, b) = (b, a.DivRem(b).Remainder is { IsZero: false } r ? r.MakeMonic() : b.Zero);
        }

        return a.IsZero ? a : a.MakeMonic();
    }

    /// <summary>Least common multiple in normal form ($0$ if one argument is $0$).</summary>
    public static T Lcm<T, TOps>(T a, T b) where TOps : IEuclideanOps<T>
    {
        if (TOps.IsZero(a) || TOps.IsZero(b))
        {
            return TOps.Zero;
        }

        T g = Gcd<T, TOps>(a, b);
        T l = TOps.Multiply(TOps.DivRem(a, g).Quotient, b);
        return TOps.Multiply(TOps.NormalizingUnit(l), l);
    }

    /// <summary>$\operatorname{lcm}(a, b)$ of two integers.</summary>
    public static T Lcm<T>(T a, T b) where T : IBinaryInteger<T>, ISignedNumber<T> => Lcm<T, IntegerEuclid<T>>(a, b);

    /// <summary>The monic $\operatorname{lcm}(a, b)$ of two polynomials over a field ($0$ if one argument is $0$).</summary>
    public static Polynomial<T> Lcm<T>(Polynomial<T> a, Polynomial<T> b)
        => a.IsZero || b.IsZero ? a.Zero : (a.DivRem(Gcd(a, b)).Quotient * b).MakeMonic();

    /// <summary>Extended Euclid: $g = \gcd(a, b)$ in normal form and Bézout coefficients with $x a + y b = g$.</summary>
    public static (T Gcd, T X, T Y) ExtendedGcd<T, TOps>(T a, T b) where TOps : IEuclideanOps<T>
    {
        T oldR = a, r = b, oldS = TOps.One, s = TOps.Zero, oldT = TOps.Zero, t = TOps.One;
        while (!TOps.IsZero(r))
        {
            T q = TOps.DivRem(oldR, r).Quotient;
            (oldR, r) = (r, TOps.Subtract(oldR, TOps.Multiply(q, r)));
            (oldS, s) = (s, TOps.Subtract(oldS, TOps.Multiply(q, s)));
            (oldT, t) = (t, TOps.Subtract(oldT, TOps.Multiply(q, t)));
        }
        T u = TOps.NormalizingUnit(oldR);
        return (TOps.Multiply(u, oldR), TOps.Multiply(u, oldS), TOps.Multiply(u, oldT));
    }

    /// <summary>Extended Euclid for integers.</summary>
    public static (T Gcd, T X, T Y) ExtendedGcd<T>(T a, T b) where T : IBinaryInteger<T>, ISignedNumber<T>
        => ExtendedGcd<T, IntegerEuclid<T>>(a, b);

    /// <summary>Extended Euclid for polynomials over a field: the monic $g = \gcd(a, b)$ with $x a + y b = g$.</summary>
    public static (Polynomial<T> Gcd, Polynomial<T> X, Polynomial<T> Y) ExtendedGcd<T>(Polynomial<T> a, Polynomial<T> b) => PolyMath.ExtendedGcd(a, b);

    /// <summary>
    /// The inverse of $a$ modulo $m$ in $[0, m)$ ($m &gt; 0$).
    /// </summary>
    /// <exception cref="ArithmeticException">$\gcd(a, m) \ne 1$: no inverse exists.</exception>
    public static T ModInverse<T>(T a, T m) where T : IBinaryInteger<T>, ISignedNumber<T>
    {
        var (g, x, _) = ExtendedGcd<T, IntegerEuclid<T>>(a, m);
        if (g != T.One)
        {
            throw new ArithmeticException($"{a} has no inverse modulo {m} (gcd is {g}).");
        }

        T r = x % m;
        return T.IsNegative(r) ? r + m : r;
    }

    /// <summary>$a^e \bmod m$ by square-and-multiply for $e \ge 0$ and $m &gt; 0$. The modulus may use the full range of
    /// the type: if $m^2$ does not fit a built-in fixed-width type, the products are formed in <see cref="BigInteger"/>.</summary>
    public static T ModPow<T>(T a, T e, T m) where T : IBinaryInteger<T>, ISignedNumber<T>
    {
        if (T.IsNegative(e))
        {
            throw new ArgumentOutOfRangeException(nameof(e), "Exponent must be non-negative.");
        }

        T result = T.One % m;
        a %= m;
        if (T.IsNegative(a))
        {
            a += m;
        }

        if (T.IsPositive(m) && m is sbyte or short or int or long or nint or Int128
            && 2 * m.GetShortestBitLength() >= 8 * m.GetByteCount())
        {
            return T.CreateChecked(BigInteger.ModPow(
                BigInteger.CreateChecked(a), BigInteger.CreateChecked(e), BigInteger.CreateChecked(m)));
        }

        while (!T.IsZero(e))
        {
            if (!T.IsEvenInteger(e))
            {
                result = checked(result * a) % m;
            }

            e >>= 1;
            if (!T.IsZero(e))
            {
                a = checked(a * a) % m;
            }
        }
        return result;
    }
}
