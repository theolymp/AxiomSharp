#nullable enable

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Visitor interface for traversing and transforming expression trees.
/// Implements the Visitor pattern for type-safe expression manipulation.
/// </summary>
/// <typeparam name="T">The return type of visitor methods</typeparam>
public interface IExpressionVisitor<out T>
{
    /// <summary>
    /// Visits a constant expression.
    /// </summary>
    /// <param name="expression">The constant expression to visit</param>
    /// <returns>Result of visiting the constant</returns>
    T VisitConstant(ConstantExpression expression);

    /// <summary>
    /// Visits a variable expression.
    /// </summary>
    /// <param name="expression">The variable expression to visit</param>
    /// <returns>Result of visiting the variable</returns>
    T VisitVariable(VariableExpression expression);

    /// <summary>
    /// Visits an addition expression.
    /// </summary>
    /// <param name="expression">The addition expression to visit</param>
    /// <returns>Result of visiting the addition</returns>
    T VisitAdd(AddExpression expression);

    /// <summary>
    /// Visits a subtraction expression.
    /// </summary>
    /// <param name="expression">The subtraction expression to visit</param>
    /// <returns>Result of visiting the subtraction</returns>
    T VisitSubtract(SubtractExpression expression);

    /// <summary>
    /// Visits a multiplication expression.
    /// </summary>
    /// <param name="expression">The multiplication expression to visit</param>
    /// <returns>Result of visiting the multiplication</returns>
    T VisitMultiply(MultiplyExpression expression);

    /// <summary>
    /// Visits a division expression.
    /// </summary>
    /// <param name="expression">The division expression to visit</param>
    /// <returns>Result of visiting the division</returns>
    T VisitDivide(DivideExpression expression);

    /// <summary>
    /// Visits a power expression.
    /// </summary>
    /// <param name="expression">The power expression to visit</param>
    /// <returns>Result of visiting the power</returns>
    T VisitPower(PowerExpression expression);

    /// <summary>
    /// Visits a negation expression.
    /// </summary>
    /// <param name="expression">The negation expression to visit</param>
    /// <returns>Result of visiting the negation</returns>
    T VisitNegate(NegateExpression expression);

    /// <summary>
    /// Visits a function expression.
    /// </summary>
    /// <param name="expression">The function expression to visit</param>
    /// <returns>Result of visiting the function</returns>
    T VisitFunction(FunctionExpression expression);

    /// <summary>Visits a constant of a coefficient domain other than ℚ (default: not supported).</summary>
    /// <param name="expression">The constant to visit</param>
    /// <returns>Result of visiting the constant</returns>
    T VisitScalar(IScalarExpression expression)
        => throw new NotSupportedException($"{GetType().Name} does not support the constant {expression} of a coefficient domain.");

    /// <summary>
    /// Visits a family member with symbolic indices (<c>a[i]</c>). Visitors that do not implement it throw
    /// <see cref="NotSupportedException"/>; <see cref="ExpressionVisitor{T}"/> calls its <c>DefaultVisit</c>.
    /// </summary>
    /// <param name="expression">The indexed member to visit</param>
    /// <returns>Result of visiting the member</returns>
    T VisitIndexed(IndexedExpression expression)
        => throw new NotSupportedException($"{GetType().Name} does not support the indexed member {expression}; substitute integer indices first.");
}

/// <summary>
/// Base class for expression visitors that provides default implementations.
/// Override only the methods you need to customize.
/// </summary>
/// <typeparam name="T">The return type of visitor methods</typeparam>
public abstract class ExpressionVisitor<T> : IExpressionVisitor<T>
{
    /// <summary>
    /// Default implementation that can be overridden by derived classes.
    /// </summary>
    protected virtual T DefaultVisit(Expression expression)
    {
        throw new NotImplementedException($"Visit method not implemented for {expression.GetType().Name}");
    }

    /// <summary>
    /// Visits a constant node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitConstant(ConstantExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a variable node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitVariable(VariableExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a addition node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitAdd(AddExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a subtraction node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitSubtract(SubtractExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a multiplication node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitMultiply(MultiplyExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a division node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitDivide(DivideExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a power node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitPower(PowerExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a negation node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitNegate(NegateExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a function call node; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitFunction(FunctionExpression expression) => DefaultVisit(expression);

    /// <summary>
    /// Visits a family member with symbolic indices; the default implementation calls <c>DefaultVisit</c>.
    /// </summary>
    public virtual T VisitIndexed(IndexedExpression expression) => DefaultVisit(expression);

    /// <summary>Visits a constant of a coefficient domain; the default implementation calls <c>DefaultVisit</c>.</summary>
    public virtual T VisitScalar(IScalarExpression expression) => DefaultVisit((Expression)expression);
}

/// <summary>
/// Expression rewriter that transforms expressions while preserving structure.
/// Useful for implementing algebraic transformations and optimizations.
/// </summary>
public class ExpressionRewriter : ExpressionVisitor<Expression>
{
    /// <inheritdoc/>
    protected override Expression DefaultVisit(Expression expression) => expression;

    /// <summary>Rewrites the indices; integer results give the member variable.</summary>
    public override Expression VisitIndexed(IndexedExpression expression)
        => expression.Family.Of([.. expression.Indices.Select(e => e.Accept(this))]);

    /// <inheritdoc/>
    public override Expression VisitAdd(AddExpression expression)
    {
        var left = expression.Left.Accept(this);
        var right = expression.Right.Accept(this);

        if (ReferenceEquals(left, expression.Left) && ReferenceEquals(right, expression.Right))
        {
            return expression;
        }

        return new AddExpression(left, right);
    }

    /// <inheritdoc/>
    public override Expression VisitSubtract(SubtractExpression expression)
    {
        var left = expression.Left.Accept(this);
        var right = expression.Right.Accept(this);

        if (ReferenceEquals(left, expression.Left) && ReferenceEquals(right, expression.Right))
        {
            return expression;
        }

        return new SubtractExpression(left, right);
    }

    /// <inheritdoc/>
    public override Expression VisitMultiply(MultiplyExpression expression)
    {
        var left = expression.Left.Accept(this);
        var right = expression.Right.Accept(this);

        if (ReferenceEquals(left, expression.Left) && ReferenceEquals(right, expression.Right))
        {
            return expression;
        }

        return new MultiplyExpression(left, right);
    }

    /// <inheritdoc/>
    public override Expression VisitDivide(DivideExpression expression)
    {
        var left = expression.Left.Accept(this);
        var right = expression.Right.Accept(this);

        if (ReferenceEquals(left, expression.Left) && ReferenceEquals(right, expression.Right))
        {
            return expression;
        }

        return new DivideExpression(left, right);
    }

    /// <inheritdoc/>
    public override Expression VisitPower(PowerExpression expression)
    {
        var @base = expression.Base.Accept(this);
        var exponent = expression.Exponent.Accept(this);

        if (ReferenceEquals(@base, expression.Base) && ReferenceEquals(exponent, expression.Exponent))
        {
            return expression;
        }

        return new PowerExpression(@base, exponent);
    }

    /// <inheritdoc/>
    public override Expression VisitNegate(NegateExpression expression)
    {
        var operand = expression.Operand.Accept(this);

        if (ReferenceEquals(operand, expression.Operand))
        {
            return expression;
        }

        return new NegateExpression(operand);
    }

    /// <inheritdoc/>
    public override Expression VisitFunction(FunctionExpression expression)
    {
        // functions with their own node type (several arguments, sums over roots) rebuild themselves
        if (expression.GetType() != typeof(FunctionExpression))
        {
            var children = expression.GetChildren();
            var rewritten = children.Select(c => c.Accept(this)).ToArray();
            return rewritten.Zip(children).All(p => ReferenceEquals(p.First, p.Second)) ? expression : expression.WithChildren(rewritten);
        }

        var argument = expression.Argument.Accept(this);

        if (ReferenceEquals(argument, expression.Argument))
        {
            return expression;
        }

        return new FunctionExpression(expression.FunctionName, argument);
    }
}
