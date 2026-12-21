#nullable enable

using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

// Witness (strategy) types for the algebraic semantics the .NET generic-math interfaces cannot express
// (design 2.1a): exact division / field, Euclidean division with gcd, ordering of a field, characteristic.
// Witnesses are structs with static abstract members, so the JIT specialises generic algorithms per witness.
// Algorithms constrain on the fine-grained BCL operator interfaces, never on INumber<T> (design 2.1a).
// Naming: the witnesses are IRingOps/IFieldOps/..., the markers on our own types are IFieldElement; the older
// runtime-structure interfaces in AxiomSharp.AlgebraicStructures (IRing<T>, IField<T>, ...) are a different concept.

/// <summary>
/// Witness for the ring operations of <typeparamref name="T"/> (a commutative ring with 1 in all uses here).
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public interface IRingOps<T>
{
    /// <summary>The additive identity.</summary>
    static abstract T Zero { get; }
    /// <summary>The multiplicative identity.</summary>
    static abstract T One { get; }
    /// <summary>$a + b$.</summary>
    static abstract T Add(T a, T b);
    /// <summary>$a - b$.</summary>
    static abstract T Subtract(T a, T b);
    /// <summary>$a \cdot b$.</summary>
    static abstract T Multiply(T a, T b);
    /// <summary>True for the additive identity.</summary>
    static abstract bool IsZero(T a);
}

/// <summary>
/// Witness for the field operations of <typeparamref name="T"/>: semantics the .NET generic-math interfaces cannot
/// express because <c>int</c> has <c>/</c> without being a field, and built-in types cannot implement interfaces of ours.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public interface IFieldOps<T> : IRingOps<T>
{
    /// <summary>$a / b$ for $b \ne 0$ (exact in exact fields).</summary>
    static abstract T Divide(T a, T b);

    /// <summary>The characteristic ($0$ or a prime $p$ with $p \cdot 1 = 0$).</summary>
    static virtual long Characteristic => 0;

    /// <summary>The number of elements of a finite field, $0$ for an infinite one.</summary>
    static virtual long Cardinality => 0;

    /// <summary>False for approximate fields (<c>double</c>): elimination then pivots by magnitude and uses a tolerance.</summary>
    static virtual bool IsExact => true;

    /// <summary>Size of an element, only used to choose pivots (approximate fields); exact fields may leave the default.</summary>
    static virtual double Magnitude(T a) => 1;

    /// <summary>
    /// True when <paramref name="a"/> is zero within the rounding noise of data of size <paramref name="scale"/>
    /// (approximate fields); exact fields never report a non-zero element as negligible.
    /// </summary>
    static virtual bool IsNegligible(T a, double scale) => false;
}

/// <summary>Witness of an ordered field ($\mathbb{Q}$, $\mathbb{R}$ approximated by <c>double</c>, real algebraic numbers).</summary>
/// <typeparam name="T">The element type.</typeparam>
public interface IOrderedFieldOps<T> : IFieldOps<T>
{
    /// <summary>Negative, zero or positive as $a &lt; b$, $a = b$, $a &gt; b$.</summary>
    static abstract int Compare(T a, T b);
}

/// <summary>
/// Witness of a Euclidean domain: division with remainder and a normal form of the associates, which is all
/// <see cref="Euclid"/> needs for gcd, extended gcd and modular inverses (integers, polynomials over a field, ...).
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public interface IEuclideanOps<T> : IRingOps<T>
{
    /// <summary>Division with remainder $a = qb + r$ with $r = 0$ or a smaller Euclidean size than $b$ ($b \ne 0$).</summary>
    static abstract (T Quotient, T Remainder) DivRem(T a, T b);

    /// <summary>
    /// The unit $u$ such that $u \cdot a$ is the normal form of the associate class of $a$ ($\pm 1$ making integers
    /// non-negative, $1/\mathrm{lc}$ making polynomials monic); $1$ for $a = 0$.
    /// </summary>
    static abstract T NormalizingUnit(T a);
}

/// <summary>
/// Marker for our own field types (<see cref="Rational"/>, <c>Rational&lt;T&gt;</c>, <see cref="GF{TModulus}"/>):
/// bundles the operator interfaces of a field, so <c>m.Det</c>, <c>m.Inverse()</c>, ... on a
/// <c>Matrix&lt;T&gt;</c> find the witness without the caller naming it. Built-in types cannot implement it; they use
/// <see cref="FieldOf{T}"/> (<c>decimal</c>), <see cref="ApproxField{T}"/> (<c>double</c>, <c>float</c>) or
/// <see cref="ApproxComplexField"/> (<c>System.Numerics.Complex</c>). The marker cannot be replaced by the operator
/// interfaces alone: <c>double</c> and <c>int</c> have them too, and constraint-only overloads of the matrix operations
/// would then be ambiguous (C# does not rank extension blocks by constraints).
/// </summary>
/// <typeparam name="TSelf">The implementing type.</typeparam>
public interface IFieldElement<TSelf> :
    IAdditionOperators<TSelf, TSelf, TSelf>,
    ISubtractionOperators<TSelf, TSelf, TSelf>,
    IMultiplyOperators<TSelf, TSelf, TSelf>,
    IDivisionOperators<TSelf, TSelf, TSelf>,
    IUnaryNegationOperators<TSelf, TSelf>,
    IAdditiveIdentity<TSelf, TSelf>,
    IMultiplicativeIdentity<TSelf, TSelf>,
    IEqualityOperators<TSelf, TSelf, bool>
    where TSelf : IFieldElement<TSelf>
{
    /// <summary>The characteristic ($0$ unless overridden, e.g. by <see cref="GF{TModulus}"/>).</summary>
    static virtual long Characteristic => 0;

    /// <summary>The number of elements of a finite field, $0$ for an infinite one.</summary>
    static virtual long Cardinality => 0;

    /// <summary>False if the results are rounded, as for complex numbers with <c>double</c> components: elimination then looks for the largest pivot.</summary>
    static virtual bool IsExact => true;

    /// <summary>The size of an element for the choice of the pivot; only used if <see cref="IsExact"/> is false.</summary>
    static virtual double Magnitude(TSelf a) => a == TSelf.AdditiveIdentity ? 0 : 1;

    /// <summary>The relative rounding error; 0 for exact types.</summary>
    static virtual double Epsilon => 0;
}

/// <summary>Ring witness built from the BCL operator interfaces: any <c>int</c>, <see cref="Integer"/>, <c>double</c>,
/// matrix, ... is a ring for <c>+ - *</c>.</summary>
public readonly struct RingOf<T> : IRingOps<T>
    where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, T, T>,
              IAdditiveIdentity<T, T>, IMultiplicativeIdentity<T, T>, IEqualityOperators<T, T, bool>
{
    /// <inheritdoc/>
    public static T Zero => T.AdditiveIdentity;
    /// <inheritdoc/>
    public static T One => T.MultiplicativeIdentity;
    /// <inheritdoc/>
    public static T Add(T a, T b) => a + b;
    /// <inheritdoc/>
    public static T Subtract(T a, T b) => a - b;
    /// <inheritdoc/>
    public static T Multiply(T a, T b) => a * b;
    /// <inheritdoc/>
    public static bool IsZero(T a) => a == T.AdditiveIdentity;
}

/// <summary>Field witness for any type with the BCL operators whose <c>/</c> is field division: <see cref="Rational"/>,
/// <see cref="Rational{T}"/>, <c>decimal</c>, <see cref="System.Numerics.Complex"/>. Do not use it for <c>int</c> or
/// <see cref="Integer"/> (their <c>/</c> truncates) nor for <c>double</c> (use <see cref="ApproxField{T}"/>).</summary>
public readonly struct FieldOf<T> : IFieldOps<T>
    where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
{
    /// <inheritdoc/>
    public static T Zero => T.Zero;
    /// <inheritdoc/>
    public static T One => T.One;
    /// <inheritdoc/>
    public static T Add(T a, T b) => a + b;
    /// <inheritdoc/>
    public static T Subtract(T a, T b) => a - b;
    /// <inheritdoc/>
    public static T Multiply(T a, T b) => a * b;
    /// <inheritdoc/>
    public static T Divide(T a, T b) => a / b;
    /// <inheritdoc/>
    public static bool IsZero(T a) => T.IsZero(a);
    /// <summary>False for <c>decimal</c>, whose quotients are rounded to 28 digits.</summary>
    public static bool IsExact => typeof(T) != typeof(decimal);
    /// <inheritdoc/>
    public static double Magnitude(T a) => typeof(T) == typeof(decimal) ? double.CreateTruncating(T.Abs(a)) : 1;
    /// <inheritdoc/>
    public static bool IsNegligible(T a, double scale) => typeof(T) == typeof(decimal) && Magnitude(a) <= scale * 1e-28;
}

/// <summary>Field witness of an <see cref="IFieldElement{TSelf}"/> (the default for our own field types).</summary>
public readonly struct ElementField<T> : IFieldOps<T> where T : IFieldElement<T>
{
    /// <inheritdoc/>
    public static T Zero => T.AdditiveIdentity;
    /// <inheritdoc/>
    public static T One => T.MultiplicativeIdentity;
    /// <inheritdoc/>
    public static T Add(T a, T b) => a + b;
    /// <inheritdoc/>
    public static T Subtract(T a, T b) => a - b;
    /// <inheritdoc/>
    public static T Multiply(T a, T b) => a * b;
    /// <inheritdoc/>
    public static T Divide(T a, T b) => a / b;
    /// <inheritdoc/>
    public static bool IsZero(T a) => a == T.AdditiveIdentity;
    /// <inheritdoc/>
    public static long Characteristic => T.Characteristic;
    public static long Cardinality => T.Cardinality;
    /// <inheritdoc/>
    public static bool IsExact => T.IsExact;
    /// <inheritdoc/>
    public static double Magnitude(T a) => T.Magnitude(a);
    /// <inheritdoc/>
    public static bool IsNegligible(T a, double scale) => !T.IsExact && T.Magnitude(a) <= scale * T.Epsilon;
}

/// <summary>
/// The approximate field of floating-point numbers (<c>double</c>, <c>float</c>, <c>Half</c>). Documented as approximate:
/// field laws hold only up to rounding. Elimination with this witness pivots on the largest magnitude and treats
/// entries below $n \varepsilon \max|a_{ij}|$ as zero (rank, singularity).
/// </summary>
public readonly struct ApproxField<T> : IOrderedFieldOps<T> where T : IFloatingPointIeee754<T>
{
    private static readonly double Eps = double.CreateChecked(T.BitIncrement(T.One) - T.One);

    /// <inheritdoc/>
    public static T Zero => T.Zero;
    /// <inheritdoc/>
    public static T One => T.One;
    /// <inheritdoc/>
    public static T Add(T a, T b) => a + b;
    /// <inheritdoc/>
    public static T Subtract(T a, T b) => a - b;
    /// <inheritdoc/>
    public static T Multiply(T a, T b) => a * b;
    /// <inheritdoc/>
    public static T Divide(T a, T b) => a / b;
    /// <inheritdoc/>
    public static bool IsZero(T a) => T.IsZero(a);
    /// <inheritdoc/>
    public static bool IsExact => false;
    /// <inheritdoc/>
    public static double Magnitude(T a) => double.CreateTruncating(T.Abs(a));
    /// <inheritdoc/>
    public static bool IsNegligible(T a, double scale) => Magnitude(a) <= scale * Eps;
    /// <inheritdoc/>
    public static int Compare(T a, T b) => a < b ? -1 : a > b ? 1 : 0;
}

/// <summary>
/// Approximate field witness of <see cref="System.Numerics.Complex"/>: elimination pivots on the largest modulus and
/// treats an entry as zero below the tolerance $n \varepsilon \max|a_{ij}|$, as for <c>double</c>.
/// </summary>
public readonly struct ApproxComplexField : IFieldOps<System.Numerics.Complex>
{
    private static readonly double Eps = double.BitIncrement(1.0) - 1.0;
    /// <inheritdoc/>
    public static System.Numerics.Complex Zero => System.Numerics.Complex.Zero;
    /// <inheritdoc/>
    public static System.Numerics.Complex One => System.Numerics.Complex.One;
    /// <inheritdoc/>
    public static System.Numerics.Complex Add(System.Numerics.Complex a, System.Numerics.Complex b) => a + b;
    /// <inheritdoc/>
    public static System.Numerics.Complex Subtract(System.Numerics.Complex a, System.Numerics.Complex b) => a - b;
    /// <inheritdoc/>
    public static System.Numerics.Complex Multiply(System.Numerics.Complex a, System.Numerics.Complex b) => a * b;
    /// <inheritdoc/>
    public static System.Numerics.Complex Divide(System.Numerics.Complex a, System.Numerics.Complex b) => a / b;
    /// <inheritdoc/>
    public static bool IsZero(System.Numerics.Complex a) => a == System.Numerics.Complex.Zero;
    /// <inheritdoc/>
    public static bool IsExact => false;
    /// <inheritdoc/>
    public static double Magnitude(System.Numerics.Complex a) => System.Numerics.Complex.Abs(a);
    /// <inheritdoc/>
    public static bool IsNegligible(System.Numerics.Complex a, double scale) => System.Numerics.Complex.Abs(a) <= scale * Eps;
}
#if NET11_0_OR_GREATER

/// <summary>Approximate field witness of .NET 11's generic <c>System.Numerics.Complex&lt;T&gt;</c> (as <see cref="ApproxComplexField"/>).</summary>
public readonly struct ApproxComplexField<T> : IFieldOps<Complex<T>> where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
{
    private static readonly double Eps = double.CreateChecked(T.BitIncrement(T.One) - T.One);
    /// <inheritdoc/>
    public static Complex<T> Zero => Complex<T>.Zero;
    /// <inheritdoc/>
    public static Complex<T> One => Complex<T>.One;
    /// <inheritdoc/>
    public static Complex<T> Add(Complex<T> a, Complex<T> b) => a + b;
    /// <inheritdoc/>
    public static Complex<T> Subtract(Complex<T> a, Complex<T> b) => a - b;
    /// <inheritdoc/>
    public static Complex<T> Multiply(Complex<T> a, Complex<T> b) => a * b;
    /// <inheritdoc/>
    public static Complex<T> Divide(Complex<T> a, Complex<T> b) => a / b;
    /// <inheritdoc/>
    public static bool IsZero(Complex<T> a) => a == Complex<T>.Zero;
    /// <inheritdoc/>
    public static bool IsExact => false;
    /// <inheritdoc/>
    public static double Magnitude(Complex<T> a) => double.CreateTruncating(T.Hypot(a.Real, a.Imaginary));
    /// <inheritdoc/>
    public static bool IsNegligible(Complex<T> a, double scale) => Magnitude(a) <= scale * Eps;
}
#endif

/// <summary>Ordered-field witness of our own ordered field types (<see cref="Rational"/>, <c>Rational&lt;T&gt;</c>).</summary>
public readonly struct OrderedElementField<T> : IOrderedFieldOps<T> where T : IFieldElement<T>, IComparisonOperators<T, T, bool>
{
    /// <inheritdoc/>
    public static T Zero => T.AdditiveIdentity;
    /// <inheritdoc/>
    public static T One => T.MultiplicativeIdentity;
    /// <inheritdoc/>
    public static T Add(T a, T b) => a + b;
    /// <inheritdoc/>
    public static T Subtract(T a, T b) => a - b;
    /// <inheritdoc/>
    public static T Multiply(T a, T b) => a * b;
    /// <inheritdoc/>
    public static T Divide(T a, T b) => a / b;
    /// <inheritdoc/>
    public static bool IsZero(T a) => a == T.AdditiveIdentity;
    /// <inheritdoc/>
    public static int Compare(T a, T b) => a < b ? -1 : a > b ? 1 : 0;
}

/// <summary>Euclidean witness of the integers (<c>int</c>, <c>long</c>, <c>Int128</c>, <see cref="BigInteger"/>,
/// <see cref="Integer"/>): division with remainder, normal form non-negative.</summary>
public readonly struct IntegerEuclid<T> : IEuclideanOps<T> where T : IBinaryInteger<T>, ISignedNumber<T>
{
    /// <inheritdoc/>
    public static T Zero => T.Zero;
    /// <inheritdoc/>
    public static T One => T.One;
    /// <inheritdoc/>
    public static T Add(T a, T b) => checked(a + b);
    /// <inheritdoc/>
    public static T Subtract(T a, T b) => checked(a - b);
    /// <inheritdoc/>
    public static T Multiply(T a, T b) => checked(a * b);
    /// <inheritdoc/>
    public static bool IsZero(T a) => T.IsZero(a);
    /// <inheritdoc/>
    public static (T Quotient, T Remainder) DivRem(T a, T b) => T.DivRem(a, b);
    /// <inheritdoc/>
    public static T NormalizingUnit(T a) => T.IsNegative(a) ? -T.One : T.One;
}

/// <summary>
/// Euclidean witness of the polynomials $K[x]$ over the field $K$ described by <typeparamref name="TField"/>: long division, normal
/// form monic. Its <see cref="Zero"/> and <see cref="One"/> are built over <see cref="WitnessField{T, TField}.Instance"/>, so the operands
/// must use that domain; <see cref="Euclid"/> also has overloads without witness that take the domain from the operands.
/// </summary>
/// <typeparam name="T">The coefficient type.</typeparam>
/// <typeparam name="TField">The field witness of the coefficients.</typeparam>
public readonly struct PolynomialEuclid<T, TField> : IEuclideanOps<Polynomial<T>> where TField : IFieldOps<T>
{
    /// <inheritdoc/>
    public static Polynomial<T> Zero => Polynomial<T>.ZeroOver(WitnessField<T, TField>.Instance);
    /// <inheritdoc/>
    public static Polynomial<T> One => Zero.One;
    /// <inheritdoc/>
    public static Polynomial<T> Add(Polynomial<T> a, Polynomial<T> b) => a + b;
    /// <inheritdoc/>
    public static Polynomial<T> Subtract(Polynomial<T> a, Polynomial<T> b) => a - b;
    /// <inheritdoc/>
    public static Polynomial<T> Multiply(Polynomial<T> a, Polynomial<T> b) => a * b;
    /// <inheritdoc/>
    public static bool IsZero(Polynomial<T> a) => a.IsZero;
    /// <inheritdoc/>
    public static (Polynomial<T> Quotient, Polynomial<T> Remainder) DivRem(Polynomial<T> a, Polynomial<T> b) => a.DivRem(b);
    /// <inheritdoc/>
    public static Polynomial<T> NormalizingUnit(Polynomial<T> a)
        => a.IsZero ? a.One : a.Constant(TField.Divide(TField.One, a.LeadingCoefficient));
}

/// <summary>
/// Field witness for symbolic expressions: every operation simplifies its result, and an element is zero when it
/// simplifies to the constant $0$ (so $x - x$ is recognised as a zero pivot). Exact, like the rational field it extends.
/// Simplification decides zero only as far as the rewrite rules reach; an expression that is zero only by an identity
/// the rules do not know (for example $\sin^2 x + \cos^2 x - 1$ in unusual forms) counts as non-zero.
/// </summary>
public readonly struct ExpressionField : IFieldOps<Expression>
{
    /// <inheritdoc/>
    public static Expression Zero => Expression.AdditiveIdentity;
    /// <inheritdoc/>
    public static Expression One => Expression.MultiplicativeIdentity;
    /// <inheritdoc/>
    public static Expression Add(Expression a, Expression b) => (a + b).Simplify();
    /// <inheritdoc/>
    public static Expression Subtract(Expression a, Expression b) => (a - b).Simplify();
    /// <inheritdoc/>
    public static Expression Multiply(Expression a, Expression b) => (a * b).Simplify();
    /// <inheritdoc/>
    public static Expression Divide(Expression a, Expression b) => (a / b).Simplify();
    /// <inheritdoc/>
    public static bool IsZero(Expression a) => a.Simplify() is ConstantExpression { Value.IsZero: true };
}
