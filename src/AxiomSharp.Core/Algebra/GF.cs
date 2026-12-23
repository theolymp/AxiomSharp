#nullable enable

using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>Type-level prime modulus for <see cref="GF{TModulus}"/>: <c>struct P7 : IPrimeModulus { public static int Value =&gt; 7; }</c>.
/// The value must be a prime below $2^{31}$ (checked once per instantiation).</summary>
public interface IPrimeModulus
{
    /// <summary>The prime $p$.</summary>
    static abstract int Value { get; }
}

/// <summary>$p = 2$.</summary>
public readonly struct P2 : IPrimeModulus
{ /// <inheritdoc/>
    public static int Value => 2;
}
/// <summary>$p = 3$.</summary>
public readonly struct P3 : IPrimeModulus
{ /// <inheritdoc/>
    public static int Value => 3;
}
/// <summary>$p = 5$.</summary>
public readonly struct P5 : IPrimeModulus
{ /// <inheritdoc/>
    public static int Value => 5;
}
/// <summary>$p = 7$.</summary>
public readonly struct P7 : IPrimeModulus
{ /// <inheritdoc/>
    public static int Value => 7;
}
/// <summary>$p = 11$.</summary>
public readonly struct P11 : IPrimeModulus
{ /// <inheritdoc/>
    public static int Value => 11;
}
/// <summary>$p = 13$.</summary>
public readonly struct P13 : IPrimeModulus
{ /// <inheritdoc/>
    public static int Value => 13;
}
/// <summary>$p = 998244353 = 119 \cdot 2^{23} + 1$.</summary>
public readonly struct P998244353 : IPrimeModulus
{ /// <inheritdoc/>
    public static int Value => 998244353;
}
/// <summary>$p = 10^9 + 7$.</summary>
public readonly struct P1000000007 : IPrimeModulus
{ /// <inheritdoc/>
    public static int Value => 1000000007;
}

/// <summary>
/// The prime field $\mathbb{F}_p = \mathbb{Z}/p\mathbb{Z}$ with the prime fixed in the type
/// (<c>GF&lt;P7&gt;</c>), so arithmetic is static, allocation-free and checked by the compiler (no mixing of moduli).
/// A field of characteristic $p$: <c>Matrix&lt;GF&lt;P7&gt;&gt;</c> has an exact determinant, inverse, rank and solver.
/// Integers convert implicitly (the ring homomorphism $\mathbb{Z} \to \mathbb{F}_p$ reduces).
/// </summary>
/// <typeparam name="TModulus">The type-level prime.</typeparam>
public readonly struct GF<TModulus> :
    IFieldElement<GF<TModulus>>,
    IEquatable<GF<TModulus>>,
    IComparable<GF<TModulus>>,
    IFormattable
    where TModulus : IPrimeModulus
{
    private static readonly int P = Validate(TModulus.Value);
    private readonly int _v; // canonical representative in [0, p); default(GF<P>) is 0

    private static int Validate(int p)
    {
        if (p < 2)
        {
            throw new ArgumentException($"{p} is not prime.");
        }

        for (long d = 2; d * d <= p; d++)
        {
            if (p % d == 0)
            {
                throw new ArgumentException($"{p} is not prime.");
            }
        }

        return p;
    }

    private GF(int canonical) => _v = canonical;

    /// <summary>Reduces <paramref name="value"/> modulo $p$.</summary>
    public GF(long value)
    {
        _ = P;
        long r = value % P;
        _v = (int)(r < 0 ? r + P : r);
    }

    /// <summary>The modulus $p$.</summary>
    public static int Modulus => P;

    /// <summary>The canonical representative in $[0, p)$.</summary>
    public int Value => _v;

    /// <summary>The additive identity $0$.</summary>
    public static GF<TModulus> Zero => default;
    /// <summary>The multiplicative identity $1$.</summary>
    public static GF<TModulus> One => new(1 % P);

    static GF<TModulus> IAdditiveIdentity<GF<TModulus>, GF<TModulus>>.AdditiveIdentity => Zero;
    static GF<TModulus> IMultiplicativeIdentity<GF<TModulus>, GF<TModulus>>.MultiplicativeIdentity => One;
    static long IFieldElement<GF<TModulus>>.Characteristic => P;
    static long IFieldElement<GF<TModulus>>.Cardinality => P;

    /// <summary>True for $0$.</summary>
    public bool IsZero => _v == 0;

    /// <summary>The multiplicative inverse (Euclid).</summary>
    /// <exception cref="DivideByZeroException">For $0$.</exception>
    public GF<TModulus> Inverse()
    {
        if (_v == 0)
        {
            throw new DivideByZeroException("0 has no inverse in a field.");
        }

        return new((int)Euclid.ModInverse<long>(_v, P));
    }

    /// <summary>$x^e$ (negative exponents invert).</summary>
    public GF<TModulus> Pow(int exponent)
    {
        GF<TModulus> b = exponent < 0 ? Inverse() : this;
        long e = Math.Abs((long)exponent);
        GF<TModulus> result = One;
        while (e > 0)
        {
            if ((e & 1) != 0)
            {
                result *= b;
            }

            b *= b;
            e >>= 1;
        }
        return result;
    }

    /// <summary>Implicit reduction of an integer modulo $p$.</summary>
    public static implicit operator GF<TModulus>(int value) => new((long)value);
    /// <summary>Implicit reduction of an integer modulo $p$.</summary>
    public static implicit operator GF<TModulus>(long value) => new(value);
    /// <summary>The canonical representative.</summary>
    public static explicit operator int(GF<TModulus> x) => x._v;

    /// <summary>$a + b$.</summary>
    public static GF<TModulus> operator +(GF<TModulus> a, GF<TModulus> b)
    {
        long t = (long)a._v + b._v;
        return new((int)(t >= P ? t - P : t));
    }
    /// <summary>$a - b$.</summary>
    public static GF<TModulus> operator -(GF<TModulus> a, GF<TModulus> b)
    {
        int d = a._v - b._v;
        return new(d < 0 ? d + P : d);
    }
    /// <summary>$-a$.</summary>
    public static GF<TModulus> operator -(GF<TModulus> a) => new(a._v == 0 ? 0 : P - a._v);
    /// <summary>$a b$.</summary>
    public static GF<TModulus> operator *(GF<TModulus> a, GF<TModulus> b) => new((int)((long)a._v * b._v % P));
    /// <summary>$a / b = a b^{-1}$.</summary>
    /// <exception cref="DivideByZeroException">$b = 0$.</exception>
    public static GF<TModulus> operator /(GF<TModulus> a, GF<TModulus> b) => a * b.Inverse();
    /// <summary>Equality of residues.</summary>
    public static bool operator ==(GF<TModulus> a, GF<TModulus> b) => a._v == b._v;
    /// <summary>Inequality of residues.</summary>
    public static bool operator !=(GF<TModulus> a, GF<TModulus> b) => a._v != b._v;

    /// <inheritdoc/>
    public bool Equals(GF<TModulus> other) => _v == other._v;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is GF<TModulus> o && Equals(o);
    /// <inheritdoc/>
    public override int GetHashCode() => _v;
    /// <inheritdoc/>
    public int CompareTo(GF<TModulus> other) => _v.CompareTo(other._v);
    /// <summary>The representative, e.g. <c>3</c> (the field is not ordered; <see cref="CompareTo"/> orders representatives only for sorting).</summary>
    public override string ToString() => _v.ToString(CultureInfo.InvariantCulture);
    /// <inheritdoc/>
    public string ToString(string? format, IFormatProvider? formatProvider) => _v.ToString(format, formatProvider);
}
