using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class IntegralRulesSpecialFunctionTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static Expression C(int v) => Expression.Constant(new Rational(v));

    [Fact]
    public void Markers_keep_all_arguments()
    {
        // every parameter of the special function must survive in the marker (previously Li(0) and Beta(p + q))
        var s = Expression.Variable("s");
        var li = Assert.IsType<MultiArgFunctionExpression>(IntegralRules.SpecialFunctions.Polylogarithm(s, x));
        Assert.Equal("polylog", li.FunctionName);
        Assert.Equal(new[] { s, x }, li.Args.ToArray());
        Assert.Equal(Expression.PolyLog(3, x), IntegralRules.SpecialFunctions.Polylogarithm(C(3), x));   // integer order: the function of Core
        Assert.NotEqual(IntegralRules.SpecialFunctions.BetaFunction(C(2), C(3)), IntegralRules.SpecialFunctions.BetaFunction(C(1), C(4)));
        Assert.NotEqual(IntegralRules.SpecialFunctions.IncompleteGamma(C(1), x), IntegralRules.SpecialFunctions.IncompleteGamma(C(2), x));
        Assert.NotEqual(IntegralRules.SpecialFunctions.UpperIncompleteGamma(C(1), x), IntegralRules.SpecialFunctions.UpperIncompleteGamma(C(2), x));
        Assert.NotEqual(IntegralRules.SpecialFunctions.EllipticIntegralFirstKind(x, C(0)), IntegralRules.SpecialFunctions.EllipticIntegralFirstKind(x, C(1)));
        Assert.NotEqual(IntegralRules.SpecialFunctions.EllipticIntegralSecondKind(x, C(0)), IntegralRules.SpecialFunctions.EllipticIntegralSecondKind(x, C(1)));
        Assert.Equal(4, Assert.IsType<MultiArgFunctionExpression>(IntegralRules.SpecialFunctions.Hypergeometric2F1(C(1), C(1), C(2), x)).Args.Length);
        Assert.Equal(3, Assert.IsType<MultiArgFunctionExpression>(IntegralRules.SpecialFunctions.Hypergeometric1F1(C(1), C(2), x)).Args.Length);
    }

    [Fact]
    public void Beta_and_Bessel_markers_evaluate()
    {
        // B(2, 3) = Γ(2)Γ(3)/Γ(5) = 1·2/24 = 1/12
        Assert.Equal(new Rational(1, 12), IntegralRules.SpecialFunctions.BetaFunction(C(2), C(3)).Evaluate(EvaluationContext.Empty));
        // J₀(0) = 1, I₁(0) = 0 (the power series start with 1 and x/2)
        var at0 = EvaluationContext.Empty.With("x", 0);
        Assert.Equal(Rational.One, IntegralRules.SpecialFunctions.BesselIntegral(C(0), x).Evaluate(at0));
        Assert.Equal(Rational.Zero, IntegralRules.SpecialFunctions.ModifiedBesselIntegral(C(1), x).Evaluate(at0));
    }
}
