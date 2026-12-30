#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.PatternMatching;
using ConstantExpression = AxiomSharp.Core.Expressions.ConstantExpression;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Simplification;

/// <summary>
/// Contains standard algebraic simplification rules.
/// </summary>
public static class AlgebraicRules
{
    /// <summary>
    /// Gets all standard algebraic rules.
    /// </summary>
    public static IReadOnlyList<ISimplificationRule> All => _allRules;

    private static readonly ISimplificationRule[] _allRules =
    {
        // Additive Identity: x + 0 = x, 0 + x = x
        new ReplacementRule("AddZero_Left",
            AdvancedPattern.CommutativeAdd(Pattern.Var("x"), Pattern.Zero),
            bindings => bindings.GetBinding("x")!,
            priority: 100),
        
        // Multiplicative Identity: x * 1 = x, 1 * x = x
        new ReplacementRule("MultiplyOne",
            AdvancedPattern.CommutativeMultiply(Pattern.Var("x"), Pattern.One),
            bindings => bindings.GetBinding("x")!,
            priority: 100),
        
        // Multiplicative Zero: x * 0 = 0, 0 * x = 0
        new ReplacementRule("MultiplyZero",
            AdvancedPattern.CommutativeMultiply(Pattern.Var("x"), Pattern.Zero),
            bindings => Expression.Constant(Rational.Zero),
            priority: 100),
        
        // Additive Inverse: x + (-x) = 0, (-x) + x = 0
        new ReplacementRule("AdditiveInverse",
            AdvancedPattern.CommutativeAdd(Pattern.Var("x"), Pattern.Negate(Pattern.Var("x"))),
            bindings => Expression.Constant(Rational.Zero),
            priority: 90),
        
        // Subtraction Identity: x - 0 = x
        new ReplacementRule("SubtractZero",
            Pattern.Subtract(Pattern.Var("x"), Pattern.Zero),
            bindings => bindings.GetBinding("x")!,
            priority: 100),
        
        // Self Subtraction: x - x = 0
        new ReplacementRule("SubtractSelf",
            Pattern.Subtract(Pattern.Var("x"), Pattern.Var("x")),
            bindings => Expression.Constant(Rational.Zero),
            priority: 90),
        
        // Division Identity: x / 1 = x
        new ReplacementRule("DivideOne",
            Pattern.Divide(Pattern.Var("x"), Pattern.One),
            bindings => bindings.GetBinding("x")!,
            priority: 100),
        
        // Self Division: x / x = 1 (when x ≠ 0)
        new ReplacementRule("DivideSelf",
            AdvancedPattern.If(
                Pattern.Divide(Pattern.Var("x"), Pattern.Var("x")),
                context =>
                {
                    var x = context.GetBinding("x");
                    return x is not ConstantExpression { Value: var v } || !v.IsZero;
                }),
            bindings => Expression.Constant(Rational.One),
            priority: 90),
        
        // Power Rules: x^0 = 1, x^1 = x
        new ReplacementRule("PowerZero",
            Pattern.Power(Pattern.Var("x"), Pattern.Zero),
            bindings => Expression.Constant(Rational.One),
            priority: 100),

        new ReplacementRule("PowerOne",
            Pattern.Power(Pattern.Var("x"), Pattern.One),
            bindings => bindings.GetBinding("x")!,
            priority: 100),
        
        // Double Negation: -(-x) = x
        new ReplacementRule("DoubleNegation",
            Pattern.Negate(Pattern.Negate(Pattern.Var("x"))),
            bindings => bindings.GetBinding("x")!,
            priority: 95),
        
        // Distribute Negation over Addition: -(x + y) = (-x) + (-y)
        new ReplacementRule("NegateAddition",
            Pattern.Negate(Pattern.Add(Pattern.Var("x"), Pattern.Var("y"))),
            bindings => (-bindings.GetBinding("x")!) + (-bindings.GetBinding("y")!),
            priority: 80),
        
        // Distribute Negation over Subtraction: -(x - y) = y - x
        new ReplacementRule("NegateSubtraction",
            Pattern.Negate(Pattern.Subtract(Pattern.Var("x"), Pattern.Var("y"))),
            bindings => bindings.GetBinding("y")! - bindings.GetBinding("x")!,
            priority: 80),
        
        // Constant Folding for Addition
        new ReplacementRule("AddConstants",
            Pattern.Add(
                AdvancedPattern.If(Pattern.Var("const1"), ctx => ctx.GetBinding("const1") is ConstantExpression),
                AdvancedPattern.If(Pattern.Var("const2"), ctx => ctx.GetBinding("const2") is ConstantExpression)),
            bindings =>
            {
                var const1 = (ConstantExpression)bindings.GetBinding("const1")!;
                var const2 = (ConstantExpression)bindings.GetBinding("const2")!;
                var sum = const1.Value + const2.Value;
                return Expression.Constant(sum);
            },
            priority: 110),
        
        // Constant Folding for Multiplication
        new ReplacementRule("MultiplyConstants",
            Pattern.Multiply(
                AdvancedPattern.If(Pattern.Var("const1"), ctx => ctx.GetBinding("const1") is ConstantExpression),
                AdvancedPattern.If(Pattern.Var("const2"), ctx => ctx.GetBinding("const2") is ConstantExpression)),
            bindings =>
            {
                var const1 = (ConstantExpression)bindings.GetBinding("const1")!;
                var const2 = (ConstantExpression)bindings.GetBinding("const2")!;
                var product = const1.Value * const2.Value;
                return Expression.Constant(product);
            },
            priority: 110),
        
        // Combine Like Terms: x + x = 2*x
        new ReplacementRule("CombineLikeTerms",
            Pattern.Add(Pattern.Var("x"), Pattern.Var("x")),
            bindings => Expression.Constant(new Rational(2, 1)) * bindings.GetBinding("x")!,
            priority: 85),
        
        // Factor out common terms: a*x + b*x = (a + b)*x
        new ReplacementRule("FactorCommonTerms",
            Pattern.Add(
                Pattern.Multiply(Pattern.Var("a"), Pattern.Var("x")),
                Pattern.Multiply(Pattern.Var("b"), Pattern.Var("x"))),
            bindings => (bindings.GetBinding("a")! + bindings.GetBinding("b")!) * bindings.GetBinding("x")!,
            priority: 75),
        
        // Associative Property: (x + a) + b = x + (a + b) when a, b are constants
        new ReplacementRule("AssociativeAddition",
            Pattern.Add(
                Pattern.Add(Pattern.Var("x"), AdvancedPattern.If(Pattern.Var("const_a"), ctx => ctx.GetBinding("const_a") is ConstantExpression)),
                AdvancedPattern.If(Pattern.Var("const_b"), ctx => ctx.GetBinding("const_b") is ConstantExpression)),
            bindings =>
            {
                var x = bindings.GetBinding("x")!;
                var a = (ConstantExpression)bindings.GetBinding("const_a")!;
                var b = (ConstantExpression)bindings.GetBinding("const_b")!;
                var sum = a.Value + b.Value;
                return x + Expression.Constant(sum);
            },
            priority: 70),
        
        // Simplify Zero Division: 0 / x = 0 (when x ≠ 0)
        new ReplacementRule("ZeroDivision",
            AdvancedPattern.If(
                Pattern.Divide(Pattern.Zero, Pattern.Var("x")),
                context =>
                {
                    var x = context.GetBinding("x");
                    return x is not ConstantExpression { Value: var v } || !v.IsZero;
                }),
            bindings => Expression.Constant(Rational.Zero),
            priority: 100),
        
        // Reciprocal: 1 / x = x^(-1)
        new ReplacementRule("Reciprocal",
            Pattern.Divide(Pattern.One, Pattern.Var("x")),
            bindings => Expression.Pow(bindings.GetBinding("x")!, Expression.Constant(Rational.NegativeOne)),
            priority: 60),
        
        // Power of Power: (x^a)^n = x^(a*n) for an integer n and a root of odd degree; (x^2)^(1/2) is |x|, not x
        new ReplacementRule("PowerOfPower",
            AdvancedPattern.If(
                Pattern.Power(Pattern.Power(Pattern.Var("x"), Pattern.Var("a")), Pattern.Var("b")),
                context => context.GetBinding("a") is ConstantExpression { Value: var a } && !a.Denominator.IsEven
                    && context.GetBinding("b") is ConstantExpression { Value.IsInteger: true }),
            bindings => Expression.Pow(
                bindings.GetBinding("x")!,
                bindings.GetBinding("a")! * bindings.GetBinding("b")!),
            priority: 65),
        
        // Product of Powers: x^a * x^b = x^(a+b)
        new ReplacementRule("ProductOfPowers",
            Pattern.Multiply(
                Pattern.Power(Pattern.Var("x"), Pattern.Var("a")),
                Pattern.Power(Pattern.Var("x"), Pattern.Var("b"))),
            bindings => Expression.Pow(
                bindings.GetBinding("x")!,
                bindings.GetBinding("a")! + bindings.GetBinding("b")!),
            priority: 70),
    };

    /// <summary>
    /// Gets arithmetic rules (basic operations with constants).
    /// </summary>
    public static IEnumerable<ISimplificationRule> ArithmeticRules => _allRules.Where(r => r.Priority >= 100);

    /// <summary>
    /// Gets algebraic identity rules.
    /// </summary>
    public static IEnumerable<ISimplificationRule> IdentityRules => _allRules.Where(r => r.Priority is >= 90 and < 100);

    /// <summary>
    /// Gets structural transformation rules.
    /// </summary>
    public static IEnumerable<ISimplificationRule> StructuralRules => _allRules.Where(r => r.Priority < 90);
}
