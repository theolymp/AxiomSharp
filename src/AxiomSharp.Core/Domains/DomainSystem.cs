using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using ConstantExpression = AxiomSharp.Core.Expressions.ConstantExpression;
using Expression = AxiomSharp.Core.Expressions.Expression;
using FunctionExpression = AxiomSharp.Core.Expressions.FunctionExpression;
using VariableExpression = AxiomSharp.Core.Expressions.VariableExpression;

namespace AxiomSharp.Core.Domains;

/// <summary>
/// Mathematical domain system for enforcing domain constraints
/// Proof-of-concept for advanced domain verification
/// </summary>
public abstract class Domain
{
    /// <summary>
    /// Checks if a value belongs to this domain
    /// </summary>
    public abstract bool Contains(Rational value);

    /// <summary>
    /// Union of two domains
    /// </summary>
    public static Domain Union(Domain left, Domain right) => new UnionDomain(left, right);

    /// <summary>
    /// Intersection of two domains
    /// </summary>
    public static Domain Intersection(Domain left, Domain right) => new IntersectionDomain(left, right);

    /// <summary>
    /// Complement of a domain
    /// </summary>
    public static Domain Complement(Domain domain) => new ComplementDomain(domain);
}

/// <summary>
/// Real number domain ℝ
/// </summary>
public class RealDomain : Domain
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static readonly RealDomain Instance = new();

    /// <inheritdoc/>
    public override bool Contains(Rational value) => true;

    /// <inheritdoc/>
    public override string ToString() => "ℝ";
}

/// <summary>
/// Natural number domain ℕ = {1, 2, 3, ...}
/// </summary>
public class NaturalDomain : Domain
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static readonly NaturalDomain Instance = new();

    /// <inheritdoc/>
    public override bool Contains(Rational value)
        => value.IsInteger && value > Rational.Zero;

    /// <inheritdoc/>
    public override string ToString() => "ℕ";
}

/// <summary>
/// Integer domain ℤ = {..., -2, -1, 0, 1, 2, ...}
/// </summary>
public class IntegerDomain : Domain
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static readonly IntegerDomain Instance = new();

    /// <inheritdoc/>
    public override bool Contains(Rational value) => value.IsInteger;

    /// <inheritdoc/>
    public override string ToString() => "ℤ";
}

/// <summary>
/// Positive real domain ℝ⁺ = (0, ∞)
/// Used for logarithms, square roots, etc.
/// </summary>
public class PositiveRealDomain : Domain
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static readonly PositiveRealDomain Instance = new();

    /// <inheritdoc/>
    public override bool Contains(Rational value) => value > Rational.Zero;

    /// <inheritdoc/>
    public override string ToString() => "ℝ⁺";
}

/// <summary>
/// Non-negative real domain ℝ₀⁺ = [0, ∞)
/// Used for square roots, etc.
/// </summary>
public class NonNegativeRealDomain : Domain
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static readonly NonNegativeRealDomain Instance = new();

    /// <inheritdoc/>
    public override bool Contains(Rational value) => value >= Rational.Zero;

    /// <inheritdoc/>
    public override string ToString() => "ℝ₀⁺";
}

/// <summary>
/// Unit interval domain [0, 1]
/// Used for probabilities, etc.
/// </summary>
public class UnitIntervalDomain : Domain
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static readonly UnitIntervalDomain Instance = new();

    /// <inheritdoc/>
    public override bool Contains(Rational value)
        => value >= Rational.Zero && value <= Rational.One;

    /// <inheritdoc/>
    public override string ToString() => "[0, 1]";
}

/// <summary>
/// Open interval domain (a, b)
/// </summary>
public class OpenIntervalDomain : Domain
{
    /// <summary>
    /// The lower bound.
    /// </summary>
    public Rational Lower { get; }
    /// <summary>
    /// The upper bound.
    /// </summary>
    public Rational Upper { get; }

    /// <summary>
    /// Creates the open interval $(\text{lower}, \text{upper})$.
    /// </summary>
    public OpenIntervalDomain(Rational lower, Rational upper)
    {
        if (lower >= upper)
        {
            throw new ArgumentException("Lower bound must be less than upper bound");
        }

        Lower = lower;
        Upper = upper;
    }

    /// <inheritdoc/>
    public override bool Contains(Rational value)
        => value > Lower && value < Upper;

    /// <inheritdoc/>
    public override string ToString() => $"({Lower}, {Upper})";
}

/// <summary>
/// Closed interval domain [a, b]
/// </summary>
public class ClosedIntervalDomain : Domain
{
    /// <summary>
    /// The lower bound.
    /// </summary>
    public Rational Lower { get; }
    /// <summary>
    /// The upper bound.
    /// </summary>
    public Rational Upper { get; }

    /// <summary>
    /// Creates the closed interval $[\text{lower}, \text{upper}]$.
    /// </summary>
    public ClosedIntervalDomain(Rational lower, Rational upper)
    {
        if (lower > upper)
        {
            throw new ArgumentException("Lower bound must be less than or equal to upper bound");
        }

        Lower = lower;
        Upper = upper;
    }

    /// <inheritdoc/>
    public override bool Contains(Rational value)
        => value >= Lower && value <= Upper;

    /// <inheritdoc/>
    public override string ToString() => $"[{Lower}, {Upper}]";
}

/// <summary>
/// Union of two domains
/// </summary>
public class UnionDomain : Domain
{
    /// <summary>
    /// The left operand.
    /// </summary>
    public Domain Left { get; }
    /// <summary>
    /// The right operand.
    /// </summary>
    public Domain Right { get; }

    /// <summary>
    /// Creates the union $A \cup B$.
    /// </summary>
    public UnionDomain(Domain left, Domain right)
    {
        Left = left;
        Right = right;
    }

    /// <inheritdoc/>
    public override bool Contains(Rational value)
        => Left.Contains(value) || Right.Contains(value);

    /// <inheritdoc/>
    public override string ToString() => $"({Left} ∪ {Right})";
}

/// <summary>
/// Intersection of two domains
/// </summary>
public class IntersectionDomain : Domain
{
    /// <summary>
    /// The left operand.
    /// </summary>
    public Domain Left { get; }
    /// <summary>
    /// The right operand.
    /// </summary>
    public Domain Right { get; }

    /// <summary>
    /// Creates the intersection $A \cap B$.
    /// </summary>
    public IntersectionDomain(Domain left, Domain right)
    {
        Left = left;
        Right = right;
    }

    /// <inheritdoc/>
    public override bool Contains(Rational value)
        => Left.Contains(value) && Right.Contains(value);

    /// <inheritdoc/>
    public override string ToString() => $"({Left} ∩ {Right})";
}

/// <summary>
/// Complement of a domain
/// </summary>
public class ComplementDomain : Domain
{
    /// <summary>
    /// The domain that is complemented.
    /// </summary>
    public Domain BaseDomain { get; }

    /// <summary>
    /// Creates the complement $A^c$ (in the rationals).
    /// </summary>
    public ComplementDomain(Domain baseDomain)
    {
        BaseDomain = baseDomain;
    }

    /// <inheritdoc/>
    public override bool Contains(Rational value)
        => !BaseDomain.Contains(value);

    /// <inheritdoc/>
    public override string ToString() => $"{BaseDomain}ᶜ";
}

/// <summary>
/// Operations on domains like union, intersection, complement
/// </summary>
public static class DomainOperations
{
    /// <summary>
    /// Creates a union of two domains
    /// </summary>
    public static Domain Union(Domain first, Domain second) => new UnionDomain(first, second);

    /// <summary>
    /// Creates an intersection of two domains
    /// </summary>
    public static Domain Intersection(Domain first, Domain second) => new IntersectionDomain(first, second);

    /// <summary>
    /// Creates a complement of a domain
    /// </summary>
    public static Domain Complement(Domain domain) => new ComplementDomain(domain);
}

/// <summary>
/// Standard mathematical domains for easy reference
/// </summary>
public static class Domains
{
    /// <summary>
    /// The real numbers.
    /// </summary>
    public static readonly IDomain<Rational> RealNumbers = RealDomain.Instance.AsGeneric();
    /// <summary>
    /// The positive reals $(0, \infty)$.
    /// </summary>
    public static readonly IDomain<Rational> PositiveRealNumbers = PositiveRealDomain.Instance.AsGeneric();
    /// <summary>
    /// Creates the complement $A^c$ (in the rationals).
    /// </summary>
    public static readonly IDomain<Rational> NegativeRealNumbers = new ComplementDomain(DomainOperations.Union(PositiveRealDomain.Instance, new ConstantDomain(Rational.Zero))).AsGeneric();
    /// <summary>
    /// The non-negative reals $[0, \infty)$.
    /// </summary>
    public static readonly IDomain<Rational> NonNegativeRealNumbers = NonNegativeRealDomain.Instance.AsGeneric();
    /// <summary>
    /// The natural numbers $\{1, 2, 3, \ldots\}$.
    /// </summary>
    public static readonly IDomain<Rational> NaturalNumbers = NaturalDomain.Instance.AsGeneric();
    /// <summary>
    /// The integers $\mathbb{Z}$.
    /// </summary>
    public static readonly IDomain<Rational> Integers = IntegerDomain.Instance.AsGeneric();
    /// <summary>
    /// The closed unit interval $[0, 1]$.
    /// </summary>
    public static readonly IDomain<Rational> UnitInterval = UnitIntervalDomain.Instance.AsGeneric();
}


/// <summary>
/// Domain containing only a specific constant value
/// </summary>
public class ConstantDomain : Domain
{
    private readonly Rational _value;

    /// <summary>
    /// Creates the one-element domain $\{v\}$.
    /// </summary>
    public ConstantDomain(Rational value)
    {
        _value = value;
    }

    /// <summary>
    /// The single member of the domain.
    /// </summary>
    public Rational Value => _value;

    /// <inheritdoc/>
    public override bool Contains(Rational value) => value == _value;

    /// <inheritdoc/>
    public override string ToString() => $"{{{_value}}}";
}

/// <summary>
/// Type alias for ConstantDomain to match expected naming convention
/// </summary>
public class SingletonDomain : ConstantDomain
{
    /// <summary>
    /// Creates the one-element domain $\{v\}$.
    /// </summary>
    public SingletonDomain(Rational value) : base(value) { }
}

/// <summary>
/// Exclusion domain - contains all values except specified ones
/// </summary>
public class ExclusionDomain<T> : IDomain<T> where T : IEquatable<T>
{
    private readonly IDomain<T> _baseDomain;
    private readonly HashSet<T> _excludedValues;

    /// <summary>
    /// Creates the domain $D \setminus E$: the base domain without the excluded values.
    /// </summary>
    public ExclusionDomain(IDomain<T> baseDomain, IEnumerable<T> excludedValues)
    {
        _baseDomain = baseDomain;
        _excludedValues = new HashSet<T>(excludedValues);
    }

    /// <summary>
    /// Returns <c>true</c> if the value belongs to the base domain and is not excluded.
    /// </summary>
    public bool Contains(T value)
    {
        return _baseDomain.Contains(value) && !_excludedValues.Contains(value);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var excludedStr = string.Join(", ", _excludedValues);
        return $"{_baseDomain} \\ {{{excludedStr}}}";
    }
}

/// <summary>
/// Generic domain interface to support different value types
/// </summary>
public interface IDomain<T> where T : IEquatable<T>
{
    /// <summary>
    /// Returns <c>true</c> if <paramref name="value"/> belongs to the domain.
    /// </summary>
    bool Contains(T value);
}

/// <summary>
/// Adapter to make legacy Domain class implement IDomain&lt;Rational&gt;
/// </summary>
public class DomainAdapter : IDomain<Rational>
{
    private readonly Domain _domain;

    /// <summary>
    /// Wraps a <see cref="Domain"/>.
    /// </summary>
    public DomainAdapter(Domain domain)
    {
        _domain = domain;
    }

    /// <summary>
    /// Returns <c>true</c> if the wrapped domain contains the value.
    /// </summary>
    public bool Contains(Rational value) => _domain.Contains(value);

    /// <inheritdoc/>
    public override string ToString() => _domain.ToString() ?? "Domain";
}

/// <summary>
/// Extension to adapt Domain instances to IDomain&lt;Rational&gt;
/// </summary>
public static class DomainExtensions
{
    /// <summary>
    /// Wraps a <see cref="Domain"/>.
    /// </summary>
    public static IDomain<Rational> AsGeneric(this Domain domain) => new DomainAdapter(domain);

    /// <summary>
    /// For domains that are already IDomain&lt;Rational&gt;, return as-is
    /// </summary>
    public static IDomain<Rational> AsGeneric(this IDomain<Rational> domain) => domain;
}

/// <summary>
/// Interval domain with flexible bounds
/// </summary>
public class IntervalDomain : Domain
{
    /// <summary>
    /// Lower bound, or <c>null</c> for $-\infty$.
    /// </summary>
    public Rational? Lower { get; }
    /// <summary>
    /// Upper bound, or <c>null</c> for $+\infty$.
    /// </summary>
    public Rational? Upper { get; }
    /// <summary>
    /// Whether the lower bound belongs to the interval.
    /// </summary>
    public bool IncludeLower { get; }
    /// <summary>
    /// Whether the upper bound belongs to the interval.
    /// </summary>
    public bool IncludeUpper { get; }

    /// <summary>
    /// Creates an interval with optional ($\pm\infty$) and optionally open bounds; throws <see cref="ArgumentException"/> if lower exceeds upper.
    /// </summary>
    public IntervalDomain(Rational? lower, Rational? upper, bool includeLower = true, bool includeUpper = true)
    {
        if (lower.HasValue && upper.HasValue && lower > upper)
        {
            throw new ArgumentException("Lower bound must be less than or equal to upper bound");
        }

        Lower = lower;
        Upper = upper;
        IncludeLower = includeLower;
        IncludeUpper = includeUpper;
    }

    /// <inheritdoc/>
    public override bool Contains(Rational value)
    {
        if (Lower.HasValue)
        {
            if (IncludeLower && value < Lower)
            {
                return false;
            }

            if (!IncludeLower && value <= Lower)
            {
                return false;
            }
        }

        if (Upper.HasValue)
        {
            if (IncludeUpper && value > Upper)
            {
                return false;
            }

            if (!IncludeUpper && value >= Upper)
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var leftBrace = IncludeLower ? "[" : "(";
        var rightBrace = IncludeUpper ? "]" : ")";
        var lowerStr = Lower?.ToString() ?? "-∞";
        var upperStr = Upper?.ToString() ?? "∞";
        return $"{leftBrace}{lowerStr}, {upperStr}{rightBrace}";
    }
}
