#nullable enable

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// A coefficient domain as a value: what a polynomial (or another constructor over a ring) needs from its
/// coefficients when the domain is chosen at run time ($\mathbb{Z}/n$ with a runtime $n$, a number field with a
/// runtime minimal polynomial, a level of a differential tower). Static witnesses reach it through
/// <see cref="WitnessRing{T, TRing}"/> and <see cref="WitnessField{T, TField}"/>.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public interface ICoefficientRing<T> : IRingValues<T>
{
    /// <summary>The multiplicative identity.</summary>
    T One { get; }
    /// <summary>$-a$.</summary>
    T Negate(T a);
    /// <summary>
    /// True if $a = b$ in the domain. This is the mathematical equality, which may differ from
    /// <see cref="object.Equals(object)"/> (elements without a canonical form are equal when their difference is zero).
    /// </summary>
    bool AreEqual(T a, T b);
    /// <summary>The inverse of a unit; false for a non-unit (in a field: only for zero).</summary>
    bool TryInverse(T a, out T inverse);
    /// <summary>True if every non-zero element is a unit.</summary>
    bool IsField { get; }
    /// <summary>The characteristic ($0$ or the order of $1$ in the additive group).</summary>
    long Characteristic { get; }
    /// <summary>The number of elements for a finite domain, $0$ for an infinite (or unknown) one.</summary>
    long Cardinality => 0;
    /// <summary>
    /// All elements of a finite domain (finite-field algorithms enumerate them); the default lists $0, 1, \dots, p - 1$ for a
    /// prime field ($\text{Cardinality} = \text{Characteristic} = p$).
    /// </summary>
    /// <exception cref="NotSupportedException">The domain is infinite or not enumerable.</exception>
    IEnumerable<T> Elements => Cardinality > 0 && Cardinality == Characteristic
        ? PrimeFieldElements(this)
        : throw new NotSupportedException($"{this} does not enumerate its elements.");

    private static IEnumerable<T> PrimeFieldElements(ICoefficientRing<T> d)
    {
        var k = d.Zero;
        for (long i = 0; i < d.Cardinality; i++) { yield return k; k = d.Add(k, d.One); }
    }
    /// <summary>
    /// True if equal elements are also <see cref="object.Equals(object)"/> with equal hash codes (a canonical form);
    /// polynomials hash their coefficients only over such domains.
    /// </summary>
    bool IsCanonical => true;
}

/// <summary>
/// Optional formatting hook of a coefficient domain: how a polynomial prints its coefficients. Without it, the
/// signs of the built-in number types are recognised and other elements print with <see cref="object.ToString"/>.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public interface ICoefficientFormatter<T>
{
    /// <summary>True if <paramref name="c"/> should print as $-|c|$.</summary>
    bool IsNegative(T c);
    /// <summary>The text of <paramref name="c"/>; <paramref name="compound"/> is true if it needs parentheses before a variable.</summary>
    string Format(T c, bool latex, out bool compound);
}

/// <summary>
/// The coefficient domain of a static ring witness <typeparamref name="TRing"/> (one shared instance, no state).
/// Only $\pm 1$ are recognised as units; use <see cref="WitnessField{T, TField}"/> for a field.
/// </summary>
public sealed class WitnessRing<T, TRing> : ICoefficientRing<T>, IPolynomialKernels<T> where TRing : IRingOps<T>
{
    T[] IPolynomialKernels<T>.Multiply(ReadOnlySpan<T> a, ReadOnlySpan<T> b) => PolyMath.Multiply(a, b, default(RingValuesOf<T, TRing>));
    (T[] Quotient, T[] Remainder) IPolynomialKernels<T>.DivRemByUnit(ReadOnlySpan<T> a, ReadOnlySpan<T> b, T leadInverse)
        => PolyMath.DivRemByUnit(a, b, leadInverse, default(RingValuesOf<T, TRing>));

    /// <summary>The shared instance.</summary>
    public static WitnessRing<T, TRing> Instance { get; } = new();

    private WitnessRing() { }

    /// <inheritdoc/>
    public T Zero => TRing.Zero;
    /// <inheritdoc/>
    public T One => TRing.One;
    /// <inheritdoc/>
    public T Add(T a, T b) => TRing.Add(a, b);
    /// <inheritdoc/>
    public T Subtract(T a, T b) => TRing.Subtract(a, b);
    /// <inheritdoc/>
    public T Negate(T a) => TRing.Subtract(TRing.Zero, a);
    /// <inheritdoc/>
    public T Multiply(T a, T b) => TRing.Multiply(a, b);
    /// <inheritdoc/>
    public bool IsZero(T a) => TRing.IsZero(a);
    /// <inheritdoc/>
    public bool AreEqual(T a, T b) => TRing.IsZero(TRing.Subtract(a, b));
    /// <inheritdoc/>
    public bool TryInverse(T a, out T inverse)
    {
        if (TRing.IsZero(TRing.Subtract(a, TRing.One))) { inverse = TRing.One; return true; }
        if (TRing.IsZero(TRing.Add(a, TRing.One))) { inverse = a; return true; }
        inverse = TRing.Zero;
        return false;
    }
    /// <inheritdoc/>
    public bool IsField => false;
    /// <inheritdoc/>
    public long Characteristic => 0;
    /// <inheritdoc/>
    public override string ToString() => $"ring of {typeof(T).Name}";
}

/// <summary>The coefficient domain of a static field witness <typeparamref name="TField"/> (one shared instance, no state).</summary>
public sealed class WitnessField<T, TField> : ICoefficientRing<T>, IPolynomialKernels<T> where TField : IFieldOps<T>
{
    T[] IPolynomialKernels<T>.Multiply(ReadOnlySpan<T> a, ReadOnlySpan<T> b) => PolyMath.Multiply(a, b, default(RingValuesOf<T, TField>));
    (T[] Quotient, T[] Remainder) IPolynomialKernels<T>.DivRemByUnit(ReadOnlySpan<T> a, ReadOnlySpan<T> b, T leadInverse)
        => PolyMath.DivRemByUnit(a, b, leadInverse, default(RingValuesOf<T, TField>));

    /// <summary>The shared instance.</summary>
    public static WitnessField<T, TField> Instance { get; } = new();

    private WitnessField() { }

    /// <inheritdoc/>
    public T Zero => TField.Zero;
    /// <inheritdoc/>
    public T One => TField.One;
    /// <inheritdoc/>
    public T Add(T a, T b) => TField.Add(a, b);
    /// <inheritdoc/>
    public T Subtract(T a, T b) => TField.Subtract(a, b);
    /// <inheritdoc/>
    public T Negate(T a) => TField.Subtract(TField.Zero, a);
    /// <inheritdoc/>
    public T Multiply(T a, T b) => TField.Multiply(a, b);
    /// <inheritdoc/>
    public bool IsZero(T a) => TField.IsZero(a);
    /// <inheritdoc/>
    public bool AreEqual(T a, T b) => TField.IsZero(TField.Subtract(a, b));
    /// <inheritdoc/>
    public bool TryInverse(T a, out T inverse)
    {
        if (TField.IsZero(a)) { inverse = TField.Zero; return false; }
        inverse = TField.Divide(TField.One, a);
        return true;
    }
    /// <inheritdoc/>
    public bool IsField => true;
    /// <inheritdoc/>
    public long Characteristic => TField.Characteristic;
    /// <inheritdoc/>
    public long Cardinality => TField.Cardinality;
    /// <inheritdoc/>
    public override string ToString() => $"field of {typeof(T).Name}";
}
