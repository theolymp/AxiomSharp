using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Sets;

/// <summary>
/// Base class for all set expressions in symbolic mathematics.
/// Supports lazy evaluation, symbolic manipulation, and solver integration.
/// </summary>
public abstract record SetExpression : Expression
{
    /// <summary>Initializes a set expression; only derived expression types call this.</summary>
    protected SetExpression() { }

    /// <summary>
    /// Creates a finite set from explicit elements.
    /// Example: {1, 2, 3}
    /// </summary>
    public static SetExpression FiniteSet(params Expression[] elements)
        => new FiniteSetExpression(elements.ToImmutableHashSet());

    /// <summary>
    /// Creates a finite set from a collection of elements.
    /// </summary>
    public static SetExpression FiniteSet(IEnumerable<Expression> elements)
        => new FiniteSetExpression(elements.ToImmutableHashSet());

    /// <summary>
    /// Creates an empty set (∅).
    /// </summary>
    public static SetExpression Empty => EmptySetExpression.Instance;

    /// <summary>
    /// Creates a universal set for a given domain.
    /// </summary>
    public static SetExpression Universal(Expression domain) => new UniversalSetExpression(domain);

    /// <summary>
    /// Creates a symbolic set defined by a predicate.
    /// Example: {x | x > 5} 
    /// </summary>
    public static SetExpression Where(Expression variable, Expression predicate)
        => new SymbolicSetExpression(variable, predicate);

    /// <summary>
    /// Set union (A ∪ B)
    /// All elements that belong to A or B (or both).
    /// </summary>
    public SetExpression Union(SetExpression other)
        => new SetUnionExpression(this, other);

    /// <summary>
    /// Set intersection (A ∩ B)
    /// All elements that belong to both A and B.
    /// </summary>
    public SetExpression Intersect(SetExpression other)
        => new SetIntersectionExpression(this, other);

    /// <summary>
    /// Set difference (A \ B)
    /// All elements that belong to A but not to B.
    /// </summary>
    public SetExpression Difference(SetExpression other)
        => new SetDifferenceExpression(this, other);

    /// <summary>
    /// Set complement (¬A or A^c)
    /// All elements in the universal set that are not in A.
    /// </summary>
    public SetExpression Complement(SetExpression universalSet)
        => new SetComplementExpression(this, universalSet);

    /// <summary>
    /// Symmetric difference (A ⊕ B = (A \ B) ∪ (B \ A))
    /// Elements in either A or B, but not in both.
    /// </summary>
    public SetExpression SymmetricDifference(SetExpression other)
        => this.Difference(other).Union(other.Difference(this));

    /// <summary>
    /// Subset relation (A ⊆ B) - returns boolean expression
    /// </summary>
    public Expression IsSubsetOf(SetExpression other)
        => new SetSubsetExpression(this, other);

    /// <summary>
    /// Proper subset relation (A ⊂ B) - returns boolean expression
    /// </summary>
    public Expression IsProperSubsetOf(SetExpression other)
    {
        // A ⊂ B means A ⊆ B and A ≠ B; evaluates for sets with explicit elements
        return new SetProperSubsetExpression(this, other);
    }

    /// <summary>
    /// Element membership (x ∈ A) - returns boolean expression
    /// </summary>
    public Expression Contains(Expression element)
        => new SetMembershipExpression(element, this);

    /// <summary>
    /// Cardinality |A| - returns the number of elements (may be infinite)
    /// </summary>
    public Expression Cardinality => new SetCardinalityExpression(this);

    /// <summary>
    /// Power set P(A) - set of all subsets of A
    /// </summary>
    public SetExpression PowerSet => new PowerSetExpression(this);

    /// <summary>
    /// Cartesian product A × B
    /// </summary>
    public SetExpression CartesianProduct(SetExpression other)
        => new CartesianProductExpression(this, other);

    // Operator overloads for natural mathematical syntax
    /// <summary>Union $A \cup B$, see <see cref="SetExpression.Union(SetExpression)"/>.</summary>
    public static SetExpression operator |(SetExpression left, SetExpression right) => left.Union(right);
    /// <summary>Intersection $A \cap B$, see <see cref="SetExpression.Intersect(SetExpression)"/>.</summary>
    public static SetExpression operator &(SetExpression left, SetExpression right) => left.Intersect(right);
    /// <summary>Difference $A \setminus B$, see <see cref="SetExpression.Difference(SetExpression)"/>.</summary>
    public static SetExpression operator -(SetExpression left, SetExpression right) => left.Difference(right);
    /// <summary>Complement $A^c$ relative to the symbolic universe <c>Universe</c>; use <see cref="SetExpression.Complement(SetExpression)"/> for an explicit universal set.</summary>
    public static SetExpression operator ~(SetExpression set) => set.Complement(Universal(Expression.Variable("Universe")));
    /// <summary>Symmetric difference $A \triangle B$, see <see cref="SetExpression.SymmetricDifference(SetExpression)"/>.</summary>
    public static SetExpression operator ^(SetExpression left, SetExpression right) => left.SymmetricDifference(right);

    /// <summary>Inclusion $A \subseteq B$ as the 0/1-valued expression, see <see cref="SetExpression.IsSubsetOf(SetExpression)"/>. Not a <c>bool</c>: the answer may depend on variables.</summary>
    public static Expression operator <=(SetExpression left, SetExpression right) => left.IsSubsetOf(right);
    /// <summary>Superset $A \supseteq B$, i.e. <c>right &lt;= left</c>.</summary>
    public static Expression operator >=(SetExpression left, SetExpression right) => right.IsSubsetOf(left);
    /// <summary>Proper inclusion $A \subsetneq B$, see <see cref="SetExpression.IsProperSubsetOf(SetExpression)"/>.</summary>
    public static Expression operator <(SetExpression left, SetExpression right) => left.IsProperSubsetOf(right);
    /// <summary>Proper superset $A \supsetneq B$, i.e. <c>right &lt; left</c>.</summary>
    public static Expression operator >(SetExpression left, SetExpression right) => right.IsProperSubsetOf(left);

    /// <inheritdoc/>
    public override abstract Rational Evaluate(IReadOnlyDictionary<string, Rational> variables);
    /// <inheritdoc/>
    public override abstract ImmutableHashSet<string> GetVariables();
    /// <inheritdoc/>
    public override abstract bool IsConstant { get; }
    /// <inheritdoc/>
    public abstract override Expression Simplify();
    /// <inheritdoc/>
    public abstract override string ToString(string? format, IFormatProvider? formatProvider);
    /// <inheritdoc/>
    public abstract override T Accept<T>(IExpressionVisitor<T> visitor);
}

/// <summary>
/// Represents a finite set with explicit elements: {a, b, c}
/// </summary>
/// <param name="Elements">The elements of the set.</param>
public partial record FiniteSetExpression(ImmutableHashSet<Expression> Elements) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // For finite sets, evaluation returns cardinality
        return new Rational(Elements.Count);
    }

    /// <summary>Explicit sets are equal iff they contain the same elements.</summary>
    public virtual bool Equals(FiniteSetExpression? other)
        => other is not null && (ReferenceEquals(this, other) || Elements.SetEquals(other.Elements));

    /// <summary>Order-independent hash code, consistent with <see cref="Equals(FiniteSetExpression)"/>.</summary>
    public override int GetHashCode()
    {
        int hash = Elements.Count;
        foreach (var e in Elements)
        {
            hash += e.GetHashCode();   // addition: independent of the enumeration order
        }

        return hash;
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Elements.SelectMany(e => e.GetVariables()).ToImmutableHashSet();

    /// <inheritdoc/>
    public override bool IsConstant => Elements.All(e => e.IsConstant);

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitFiniteSet(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.Simplify(this);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        // Simplify all elements in the set
        var simplifiedElements = Elements.Select(e => e.Simplify()).ToImmutableHashSet();

        // Remove duplicates that might arise after simplification
        var uniqueSimplifiedElements = simplifiedElements.ToImmutableHashSet();

        // Return empty set if no elements remain
        if (uniqueSimplifiedElements.IsEmpty)
        {
            return EmptySetExpression.Instance;
        }

        // Return single element without set notation if only one element
        // No - sets should remain sets for type consistency

        return uniqueSimplifiedElements.SetEquals(Elements)
            ? this
            : new FiniteSetExpression(uniqueSimplifiedElements);
    } // TODO: Move Simplify logic here

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => "{" + string.Join(", ", Elements.OrderBy(ExpressionText.PlainKey, StringComparer.Ordinal).Select(e => e.ToString("G", null))) + "}";
}

/// <summary>
/// Represents the empty set (∅)
/// </summary>
public record EmptySetExpression : SetExpression
{
    /// <summary>The singleton empty set $\emptyset$.</summary>
    public static readonly EmptySetExpression Instance = new();

    private EmptySetExpression() { }

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables) => Rational.Zero;
    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => ImmutableHashSet<string>.Empty;
    /// <inheritdoc/>
    public override bool IsConstant => true;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitEmptySet(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => this;
    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => "∅";
}

/// <summary>
/// Represents a universal set for a given domain
/// </summary>
/// <param name="Domain">The domain the universal set ranges over.</param>
public record UniversalSetExpression(Expression Domain) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // Universal set has infinite cardinality in most cases
        throw new InvalidOperationException("Cannot evaluate cardinality of universal set");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Domain.GetVariables();
    /// <inheritdoc/>
    public override bool IsConstant => Domain.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitUniversalSet(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => this;
    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"U[{Domain}]";
}

/// <summary>
/// Represents a symbolic set defined by a predicate: {x | P(x)}
/// </summary>
/// <param name="VariableExpr">The bound variable $x$ of $\{x \mid P(x)\}$.</param>
/// <param name="Predicate">The quantified predicate $P(x)$.</param>
public record SymbolicSetExpression(Expression VariableExpr, Expression Predicate) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // Cannot directly evaluate symbolic sets
        throw new InvalidOperationException("Cannot evaluate cardinality of symbolic set without explicit domain");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => VariableExpr.GetVariables().Union(Predicate.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => VariableExpr.IsConstant && Predicate.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitSymbolicSet(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.Simplify(this);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        // Simplify the variable and predicate
        var simplifiedVariable = VariableExpr.Simplify();
        var simplifiedPredicate = Predicate.Simplify();

        // Check for always-true predicate (creates universal set)
        if (simplifiedPredicate is ConstantExpression { Value: var val } && val == Rational.One)
        {
            return new UniversalSetExpression(simplifiedVariable);
        }

        // Check for always-false predicate (creates empty set)
        if (simplifiedPredicate is ConstantExpression { Value: var val2 } && val2 == Rational.Zero)
        {
            return EmptySetExpression.Instance;
        }

        // Return simplified version if changes occurred
        if (!simplifiedVariable.Equals(VariableExpr) || !simplifiedPredicate.Equals(Predicate))
        {
            return new SymbolicSetExpression(simplifiedVariable, simplifiedPredicate);
        }

        return this;
    } // TODO: Move Simplify logic here

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"{{{VariableExpr} | {Predicate}}}";
}

/// <summary>
/// Set union operation (A ∪ B)
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public record SetUnionExpression(SetExpression Left, SetExpression Right) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (SetRewriter.TryEnumerate(this) is { } elements)
        {
            return new Rational(elements.Count);
        }

        // Otherwise use inclusion-exclusion: |A ∪ B| = |A| + |B| - |A ∩ B|
        var leftCard = Left.Evaluate(variables);
        var rightCard = Right.Evaluate(variables);
        var intersectionCard = Left.Intersect(Right).Evaluate(variables);
        return leftCard + rightCard - intersectionCard;
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Left.IsConstant && Right.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitSetUnion(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.Simplify(this);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedLeft = Left.Simplify() as SetExpression;
        var simplifiedRight = Right.Simplify() as SetExpression;

        if (simplifiedLeft == null || simplifiedRight == null)
        {
            return this;
        }

        // Union with empty set: A ∪ ∅ = A
        if (simplifiedLeft is EmptySetExpression)
        {
            return simplifiedRight;
        }

        if (simplifiedRight is EmptySetExpression)
        {
            return simplifiedLeft;
        }

        // Union with universal set: A ∪ U = U
        if (simplifiedLeft is UniversalSetExpression || simplifiedRight is UniversalSetExpression)
        {
            return simplifiedLeft is UniversalSetExpression ? simplifiedLeft : simplifiedRight;
        }

        // Idempotent: A ∪ A = A
        if (simplifiedLeft.Equals(simplifiedRight))
        {
            return simplifiedLeft;
        }

        // Union of finite sets: merge elements
        if (simplifiedLeft is FiniteSetExpression leftFinite && simplifiedRight is FiniteSetExpression rightFinite)
        {
            var mergedElements = leftFinite.Elements.Union(rightFinite.Elements);
            return new FiniteSetExpression(mergedElements.ToImmutableHashSet());
        }

        // Return simplified version if changes occurred
        if (!simplifiedLeft.Equals(Left) || !simplifiedRight.Equals(Right))
        {
            return new SetUnionExpression(simplifiedLeft, simplifiedRight);
        }

        return this;
    } // TODO: Move Simplify logic here

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"({Left} ∪ {Right})";
}

/// <summary>
/// Set intersection operation (A ∩ B)
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public record SetIntersectionExpression(SetExpression Left, SetExpression Right) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (SetRewriter.TryEnumerate(this) is { } elements)
        {
            return new Rational(elements.Count);
        }

        throw new InvalidOperationException("Cannot evaluate intersection of sets without explicit elements");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Left.IsConstant && Right.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitSetIntersection(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.Simplify(this);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedLeft = Left.Simplify() as SetExpression;
        var simplifiedRight = Right.Simplify() as SetExpression;

        if (simplifiedLeft == null || simplifiedRight == null)
        {
            return this;
        }

        // Intersection with empty set: A ∩ ∅ = ∅
        if (simplifiedLeft is EmptySetExpression || simplifiedRight is EmptySetExpression)
        {
            return EmptySetExpression.Instance;
        }

        // Intersection with universal set: A ∩ U = A
        if (simplifiedLeft is UniversalSetExpression)
        {
            return simplifiedRight;
        }

        if (simplifiedRight is UniversalSetExpression)
        {
            return simplifiedLeft;
        }

        // Idempotent: A ∩ A = A
        if (simplifiedLeft.Equals(simplifiedRight))
        {
            return simplifiedLeft;
        }

        // Intersection of finite sets: find common elements
        if (simplifiedLeft is FiniteSetExpression leftFinite && simplifiedRight is FiniteSetExpression rightFinite)
        {
            var commonElements = leftFinite.Elements.Intersect(rightFinite.Elements);
            return !commonElements.IsEmpty
                ? new FiniteSetExpression(commonElements.ToImmutableHashSet())
                : EmptySetExpression.Instance;
        }

        // Return simplified version if changes occurred
        if (!simplifiedLeft.Equals(Left) || !simplifiedRight.Equals(Right))
        {
            return new SetIntersectionExpression(simplifiedLeft, simplifiedRight);
        }

        return this;
    } // TODO: Move Simplify logic here

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"({Left} ∩ {Right})";
}

/// <summary>
/// Set difference operation (A \ B)
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public record SetDifferenceExpression(SetExpression Left, SetExpression Right) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (SetRewriter.TryEnumerate(this) is { } elements)
        {
            return new Rational(elements.Count);
        }

        throw new InvalidOperationException("Cannot evaluate difference of sets without explicit elements");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Left.IsConstant && Right.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitSetDifference(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.Simplify(this);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedLeft = Left.Simplify() as SetExpression;
        var simplifiedRight = Right.Simplify() as SetExpression;

        if (simplifiedLeft == null || simplifiedRight == null)
        {
            return this;
        }

        // Difference with empty set: A \ ∅ = A
        if (simplifiedRight is EmptySetExpression)
        {
            return simplifiedLeft;
        }

        // Empty set difference: ∅ \ A = ∅
        if (simplifiedLeft is EmptySetExpression)
        {
            return EmptySetExpression.Instance;
        }

        // Self difference: A \ A = ∅
        if (simplifiedLeft.Equals(simplifiedRight))
        {
            return EmptySetExpression.Instance;
        }

        // Difference with universal set: A \ U = ∅ (assuming A ⊆ U)
        if (simplifiedRight is UniversalSetExpression)
        {
            return EmptySetExpression.Instance;
        }

        // Difference of finite sets: remove elements
        if (simplifiedLeft is FiniteSetExpression leftFinite && simplifiedRight is FiniteSetExpression rightFinite)
        {
            var remainingElements = leftFinite.Elements.Except(rightFinite.Elements);
            return !remainingElements.IsEmpty
                ? new FiniteSetExpression(remainingElements.ToImmutableHashSet())
                : EmptySetExpression.Instance;
        }

        // Return simplified version if changes occurred
        if (!simplifiedLeft.Equals(Left) || !simplifiedRight.Equals(Right))
        {
            return new SetDifferenceExpression(simplifiedLeft, simplifiedRight);
        }

        return this;
    } // TODO: Move Simplify logic here

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"({Left} \\ {Right})";
}

/// <summary>
/// Set complement operation (¬A or A^c)
/// </summary>
/// <param name="Set">The operand set.</param>
/// <param name="UniversalSet">The universal set $U$ the complement is taken in.</param>
public record SetComplementExpression(SetExpression Set, SetExpression UniversalSet) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => UniversalSet.Difference(Set).Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Set.GetVariables().Union(UniversalSet.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Set.IsConstant && UniversalSet.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitSetComplement(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.Simplify(this);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedSet = Set.Simplify() as SetExpression;
        var simplifiedUniversalSet = UniversalSet.Simplify() as SetExpression;

        if (simplifiedSet == null || simplifiedUniversalSet == null)
        {
            return this;
        }

        // Complement of empty set: ∅ᶜ = U
        if (simplifiedSet is EmptySetExpression)
        {
            return simplifiedUniversalSet;
        }

        // Complement of universal set: Uᶜ = ∅
        if (simplifiedSet.Equals(simplifiedUniversalSet))
        {
            return EmptySetExpression.Instance;
        }

        // Double complement: (Aᶜ)ᶜ = A
        if (simplifiedSet is SetComplementExpression complement &&
            complement.UniversalSet.Equals(simplifiedUniversalSet))
        {
            return complement.Set;
        }

        // Return simplified version if changes occurred
        if (!simplifiedSet.Equals(Set) || !simplifiedUniversalSet.Equals(UniversalSet))
        {
            return new SetComplementExpression(simplifiedSet, simplifiedUniversalSet);
        }

        return this;
    } // TODO: Move Simplify logic here

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"¬{Set}";
}

/// <summary>
/// Set subset relation (A ⊆ B)
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public record SetSubsetExpression(SetExpression Left, SetExpression Right) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (SetRewriter.TrySubset(Left, Right) is { } subset)
        {
            return subset ? Rational.One : Rational.Zero;
        }

        throw new InvalidOperationException("Cannot decide the subset relation for these sets (no explicit elements)");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Left.IsConstant && Right.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitSetSubset(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.SimplifyRelation(this);
    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"({Left} ⊆ {Right})";
}

/// <summary>
/// Element membership relation (x ∈ A)
/// </summary>
/// <param name="Element">The element $x$.</param>
/// <param name="Set">The operand set.</param>
public record SetMembershipExpression(Expression Element, SetExpression Set) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (SetRewriter.TryContains(Set, Element) is { } member)
        {
            return member ? Rational.One : Rational.Zero;
        }

        throw new InvalidOperationException("Cannot decide membership for this set (no explicit elements)");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Element.GetVariables().Union(Set.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Element.IsConstant && Set.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitSetMembership(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.SimplifyRelation(this);
    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"({Element} ∈ {Set})";
}

/// <summary>
/// Set cardinality expression |A|
/// </summary>
/// <param name="Set">The operand set.</param>
public record SetCardinalityExpression(SetExpression Set) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => Set.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Set.GetVariables();
    /// <inheritdoc/>
    public override bool IsConstant => Set.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitSetCardinality(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.SimplifyRelation(this);
    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"|{Set}|";
}

/// <summary>
/// Power set expression P(A)
/// </summary>
/// <param name="Set">The operand set.</param>
public record PowerSetExpression(SetExpression Set) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        var cardinality = Set.Evaluate(variables);
        // |P(A)| = 2^|A|
        // For now, we only handle finite sets with integer cardinality
        if (cardinality.Denominator == 1 && cardinality.Numerator <= int.MaxValue)
        {
            return Rational.Pow(new Rational(2), (int)cardinality.Numerator);
        }
        throw new InvalidOperationException($"Cannot compute power set of cardinality {cardinality}");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Set.GetVariables();
    /// <inheritdoc/>
    public override bool IsConstant => Set.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitPowerSet(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.Simplify(this);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedSet = Set.Simplify() as SetExpression;

        if (simplifiedSet == null)
        {
            return this;
        }

        // Power set of empty set: P(∅) = {∅}
        if (simplifiedSet is EmptySetExpression)
        {
            return new FiniteSetExpression(ImmutableHashSet.Create<Expression>(EmptySetExpression.Instance));
        }

        // Power set of finite set with small cardinality - compute explicitly
        if (simplifiedSet is FiniteSetExpression finite && finite.Elements.Count <= 4)
        {
            var powerSetElements = new List<Expression>();
            var elementsList = finite.Elements.ToList();
            var n = elementsList.Count;

            // Generate all 2^n subsets
            for (int i = 0; i < (1 << n); i++)
            {
                var subsetElements = new List<Expression>();
                for (int j = 0; j < n; j++)
                {
                    if ((i & (1 << j)) != 0)
                    {
                        subsetElements.Add(elementsList[j]);
                    }
                }

                powerSetElements.Add(subsetElements.Count > 0
                    ? new FiniteSetExpression(subsetElements.ToImmutableHashSet())
                    : EmptySetExpression.Instance);
            }

            return new FiniteSetExpression(powerSetElements.ToImmutableHashSet());
        }

        // Return simplified version if changes occurred
        if (!simplifiedSet.Equals(Set))
        {
            return new PowerSetExpression(simplifiedSet);
        }

        return this;
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"P({Set})";
}

/// <summary>
/// Cartesian product A × B
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public record CartesianProductExpression(SetExpression Left, SetExpression Right) : SetExpression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // |A × B| = |A| × |B|
        return Left.Evaluate(variables) * Right.Evaluate(variables);
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Left.IsConstant && Right.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is ISetExpressionVisitor<T> setVisitor
            ? setVisitor.VisitCartesianProduct(this)
            : (T)(object)this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.Simplify(this);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedLeft = Left.Simplify() as SetExpression ?? Left;
        var simplifiedRight = Right.Simplify() as SetExpression ?? Right;

        if (ReferenceEquals(simplifiedLeft, Left) && ReferenceEquals(simplifiedRight, Right))
        {
            return this;
        }

        return new CartesianProductExpression(simplifiedLeft, simplifiedRight);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"({Left} × {Right})";
}
