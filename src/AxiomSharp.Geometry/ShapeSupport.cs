namespace AxiomSharp.Geometry.Shapes;

/// <summary>
/// Small factory helpers shared by the symbolic shape classes.
/// </summary>
internal static class ShapeHelpers
{
    /// <summary>Creates a constant expression from a rational (ints and doubles convert implicitly).</summary>
    internal static Expression Num(Rational value) => Expression.Constant(value);

    internal static Expression ZeroExpr => Expression.Constant(Rational.Zero);

    internal static Expression OneExpr => Expression.Constant(Rational.One);

    /// <summary>Simplifies a point's coordinates, keeping the <see cref="Point"/> type.</summary>
    internal static Point SimplifyPoint(Point point) => (Point)point.Simplify();

    internal static Expression Min(Expression a, Expression b) => new BinaryFunctionExpression("min", a, b);

    internal static Expression Max(Expression a, Expression b) => new BinaryFunctionExpression("max", a, b);

    internal static PredicateExpression Ge(Expression a, Expression b) => new Comparison(a, Relation.GreaterOrEqual, b);

    internal static PredicateExpression Le(Expression a, Expression b) => new Comparison(a, Relation.LessOrEqual, b);

    internal static PredicateExpression Eq(Expression a, Expression b) => new Comparison(a, Relation.Equal, b);

    /// <summary>A predicate that always holds.</summary>
    internal static PredicateExpression True => new Comparison(OneExpr, Relation.Equal, OneExpr);
}

/// <summary>
/// Function of two arguments (<c>min</c>, <c>max</c>, <c>atan2</c>), which Core's single-argument
/// <see cref="FunctionExpression"/> cannot represent.
/// </summary>
public sealed record BinaryFunctionExpression(string FunctionName, Expression First, Expression Second) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        var a = First.Evaluate(variables);
        var b = Second.Evaluate(variables);
        return FunctionName.ToLowerInvariant() switch
        {
            "min" => a <= b ? a : b,
            "max" => a >= b ? a : b,
            "atan2" => RationalMath.Atan2(a, b),
            _ => throw new NotSupportedException($"Function '{FunctionName}' is not supported.")
        };
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => First.GetVariables().Union(Second.GetVariables());

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new BinaryFunctionExpression(FunctionName, First.Simplify(), Second.Simplify());

    /// <summary>
    /// min/max are visited through the identities min = (a+b-|a-b|)/2 and max = (a+b+|a-b|)/2.
    /// atan2 has no counterpart among Core's expression nodes.
    /// </summary>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
    {
        var half = Expression.Constant(Rational.Half);
        var diff = Expression.Abs(First - Second);
        return FunctionName.ToLowerInvariant() switch
        {
            "min" => ((First + Second - diff) * half).Accept(visitor),
            "max" => ((First + Second + diff) * half).Accept(visitor),
            _ => throw new NotSupportedException($"Function '{FunctionName}' cannot be visited by a generic expression visitor.")
        };
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"{FunctionName}({First}, {Second})";
}

/// <summary>Relation used by <see cref="Comparison"/>.</summary>
public enum Relation
{
    /// <summary>
    /// $\le$
    /// </summary>
    LessOrEqual,
    /// <summary>
    /// $\ge$
    /// </summary>
    GreaterOrEqual,
    /// <summary>
    /// $\lt$
    /// </summary>
    Less,
    /// <summary>
    /// $\gt$
    /// </summary>
    Greater,
    /// <summary>
    /// $=$
    /// </summary>
    Equal
}

/// <summary>
/// Boolean-valued expression: evaluates to 1 if the condition holds and to 0 otherwise.
/// Used for geometric predicates (containment, convexity, ...), which stay symbolic until evaluated.
/// </summary>
public abstract record PredicateExpression : Expression
{
    /// <summary>Evaluates the condition for the given variable values.</summary>
    public abstract bool Holds(IReadOnlyDictionary<string, Rational> variables);

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => Holds(variables) ? Rational.One : Rational.Zero;

    /// <summary>Logical AND (short-circuit).</summary>
    public static PredicateExpression operator &(PredicateExpression left, PredicateExpression right)
        => new Conjunction(left, right);

    /// <summary>Logical OR (short-circuit).</summary>
    public static PredicateExpression operator |(PredicateExpression left, PredicateExpression right)
        => new Disjunction(left, right);

    /// <summary>Generic expression visitors have no node for boolean conditions.</summary>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => throw new NotSupportedException("Predicate expressions cannot be visited by a generic expression visitor.");

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();
}

/// <summary>Comparison of two expressions, e.g. <c>x ≤ y</c>.</summary>
public sealed record Comparison(Expression Left, Relation Op, Expression Right) : PredicateExpression
{
    /// <inheritdoc/>
    public override bool Holds(IReadOnlyDictionary<string, Rational> variables)
    {
        var l = Left.Evaluate(variables);
        var r = Right.Evaluate(variables);
        return Op switch
        {
            Relation.LessOrEqual => l <= r,
            Relation.GreaterOrEqual => l >= r,
            Relation.Less => l < r,
            Relation.Greater => l > r,
            _ => l == r
        };
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => new Comparison(Left.Simplify(), Op, Right.Simplify());

    /// <inheritdoc/>
    public override string ToString()
    {
        var symbol = Op switch
        {
            Relation.LessOrEqual => "≤",
            Relation.GreaterOrEqual => "≥",
            Relation.Less => "<",
            Relation.Greater => ">",
            _ => "="
        };
        return $"({Left} {symbol} {Right})";
    }
}

/// <summary>Logical AND of two predicates.</summary>
public sealed record Conjunction(PredicateExpression Left, PredicateExpression Right) : PredicateExpression
{
    /// <inheritdoc/>
    public override bool Holds(IReadOnlyDictionary<string, Rational> variables)
        => Left.Holds(variables) && Right.Holds(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new Conjunction((PredicateExpression)Left.Simplify(), (PredicateExpression)Right.Simplify());

    /// <inheritdoc/>
    public override string ToString() => $"({Left} ∧ {Right})";
}

/// <summary>Logical OR of two predicates.</summary>
public sealed record Disjunction(PredicateExpression Left, PredicateExpression Right) : PredicateExpression
{
    /// <inheritdoc/>
    public override bool Holds(IReadOnlyDictionary<string, Rational> variables)
        => Left.Holds(variables) || Right.Holds(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new Disjunction((PredicateExpression)Left.Simplify(), (PredicateExpression)Right.Simplify());

    /// <inheritdoc/>
    public override string ToString() => $"({Left} ∨ {Right})";
}

/// <summary>
/// Holds when an odd number of the given predicates hold (crossing-number rule of the ray casting test).
/// </summary>
public sealed record OddParity(IReadOnlyList<PredicateExpression> Conditions) : PredicateExpression
{
    /// <inheritdoc/>
    public override bool Holds(IReadOnlyDictionary<string, Rational> variables)
    {
        var count = 0;
        foreach (var condition in Conditions)
        {
            if (condition.Holds(variables))
            {
                count++;
            }
        }
        return (count & 1) == 1;
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Conditions.Aggregate(ImmutableHashSet<string>.Empty, (acc, c) => acc.Union(c.GetVariables()));

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new OddParity(Conditions.Select(c => (PredicateExpression)c.Simplify()).ToList());

    /// <inheritdoc/>
    public override string ToString() => $"odd({string.Join(", ", Conditions)})";
}
