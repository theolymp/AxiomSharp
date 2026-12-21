#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.PatternMatching;

/// <summary>
/// Fluent API for building patterns.
/// </summary>
public static class Pattern
{
    /// <summary>
    /// Creates a pattern variable that matches any expression.
    /// </summary>
    /// <param name="name">The variable name</param>
    public static VariablePattern Var(string name) => new(name);

    /// <summary>
    /// Creates a pattern that matches a specific constant.
    /// </summary>
    /// <param name="value">The constant value</param>
    public static ConstantPattern Const(Rational value) => new(value);

    /// <summary>
    /// Creates a pattern that matches a specific constant.
    /// </summary>
    /// <param name="value">The constant value</param>
    public static ConstantPattern Const(int value) => new(new Rational(value, 1));

    /// <summary>
    /// Creates a pattern that matches a specific symbol/variable.
    /// </summary>
    /// <param name="name">The symbol name</param>
    public static SymbolPattern Symbol(string name) => new(name);

    /// <summary>
    /// Creates a pattern that matches addition expressions.
    /// </summary>
    public static AddPattern Add(IPattern left, IPattern right) => new(left, right);

    /// <summary>
    /// Creates a pattern that matches subtraction expressions.
    /// </summary>
    public static SubtractPattern Subtract(IPattern left, IPattern right) => new(left, right);

    /// <summary>
    /// Creates a pattern that matches multiplication expressions.
    /// </summary>
    public static MultiplyPattern Multiply(IPattern left, IPattern right) => new(left, right);

    /// <summary>
    /// Creates a pattern that matches division expressions.
    /// </summary>
    public static DividePattern Divide(IPattern left, IPattern right) => new(left, right);

    /// <summary>
    /// Creates a pattern that matches power expressions.
    /// </summary>
    public static PowerPattern Power(IPattern @base, IPattern exponent) => new(@base, exponent);

    /// <summary>
    /// Creates a pattern that matches negation expressions.
    /// </summary>
    public static NegatePattern Negate(IPattern operand) => new(operand);

    /// <summary>
    /// Creates a pattern that matches function expressions.
    /// </summary>
    public static FunctionPattern Function(string name, IPattern argument) => new(name, argument);

    /// <summary>
    /// Creates a wildcard pattern that matches any expression (shorthand for anonymous variable).
    /// </summary>
    public static VariablePattern Any() => new("_");

    /// <summary>
    /// Creates a pattern that matches zero.
    /// </summary>
    public static ConstantPattern Zero => new(Rational.Zero);

    /// <summary>
    /// Creates a pattern that matches one.
    /// </summary>
    public static ConstantPattern One => new(Rational.One);

    /// <summary>
    /// Creates a pattern that matches negative one.
    /// </summary>
    public static ConstantPattern NegativeOne => new(Rational.NegativeOne);
}

/// <summary>
/// Extension methods for pattern operations.
/// </summary>
public static class PatternExtensions
{
    /// <summary>
    /// Creates an addition pattern.
    /// </summary>
    public static AddPattern Add(this IPattern left, IPattern right) => new(left, right);

    /// <summary>
    /// Creates a subtraction pattern.
    /// </summary>
    public static SubtractPattern Subtract(this IPattern left, IPattern right) => new(left, right);

    /// <summary>
    /// Creates a multiplication pattern.
    /// </summary>
    public static MultiplyPattern Multiply(this IPattern left, IPattern right) => new(left, right);

    /// <summary>
    /// Creates a division pattern.
    /// </summary>
    public static DividePattern Divide(this IPattern left, IPattern right) => new(left, right);

    /// <summary>
    /// Creates a power pattern.
    /// </summary>
    public static PowerPattern Power(this IPattern @base, IPattern exponent) => new(@base, exponent);

    /// <summary>
    /// Attempts to match this pattern against an expression.
    /// </summary>
    /// <param name="pattern">The pattern</param>
    /// <param name="expression">The expression to match</param>
    /// <returns>The match result</returns>
    public static MatchResult Match(this IPattern pattern, Expression expression)
    {
        var context = new MatchContext();
        var success = pattern.TryMatch(expression, context);
        return new MatchResult(success, context);
    }

    /// <summary>
    /// Attempts to match this pattern against an expression and returns the bindings if successful.
    /// </summary>
    /// <param name="pattern">The pattern</param>
    /// <param name="expression">The expression to match</param>
    /// <param name="bindings">The variable bindings if successful</param>
    /// <returns>True if the pattern matches</returns>
    public static bool TryMatch(this IPattern pattern, Expression expression, out IReadOnlyDictionary<string, Expression> bindings)
    {
        var result = pattern.Match(expression);
        bindings = result.Context.Bindings;
        return result.IsSuccess;
    }
}
