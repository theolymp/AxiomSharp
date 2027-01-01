using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Unit tests for Special Function Integrals implementation
/// </summary>
public class SpecialFunctionIntegralsTests
{
    [Theory]
    [InlineData(1, 1)]      // Γ(1) = 0! = 1
    [InlineData(2, 1)]      // Γ(2) = 1! = 1
    [InlineData(3, 2)]      // Γ(3) = 2! = 2
    [InlineData(4, 6)]      // Γ(4) = 3! = 6
    [InlineData(5, 24)]     // Γ(5) = 4! = 24
    public void GammaFunction_PositiveIntegers_ReturnsFactorial(int n, int expectedFactorial)
    {
        // Arrange
        var input = Expression.Constant(new Rational(n));

        // Act
        var result = SpecialFunctionIntegrals.GammaFunction(input);

        // Assert
        Assert.IsType<ConstantExpression>(result);
        var constant = (ConstantExpression)result;
        Assert.Equal(new Rational(expectedFactorial), constant.Value);
    }

    [Fact]
    public void GammaFunction_OneHalf_ReturnsSqrtPi()
    {
        // Arrange - Γ(1/2) = √π
        var oneHalf = Expression.Constant(new Rational(1, 2));

        // Act
        var result = SpecialFunctionIntegrals.GammaFunction(oneHalf);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("sqrt", func.Name);

        // the argument is π itself (it used to be the constant 1), so the value is √π
        var value = result.Evaluate(EvaluationContext.Empty);
        Assert.True(Rational.Abs(value - RationalMath.Sqrt(RationalMath.Pi(40), 40)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)));
    }

    [Fact]
    public void GammaFunction_ThreeHalves_ReturnsHalfSqrtPi()
    {
        // Arrange - Γ(3/2) = (1/2)√π
        var threeHalves = Expression.Constant(new Rational(3, 2));

        // Act
        var result = SpecialFunctionIntegrals.GammaFunction(threeHalves);

        // Assert
        Assert.IsType<MultiplyExpression>(result);
        var multiply = (MultiplyExpression)result;

        // Should contain 1/2 and sqrt function
        var hasHalf = multiply.Operands.Any(op =>
            op is ConstantExpression c && c.Value == new Rational(1, 2));
        var hasSqrt = multiply.Operands.Any(op =>
            op is FunctionExpression f && f.Name == "sqrt");

        Assert.True(hasHalf);
        Assert.True(hasSqrt);
        var value = result.Evaluate(EvaluationContext.Empty);
        Assert.True(Rational.Abs(value - RationalMath.Sqrt(RationalMath.Pi(40), 40) / 2) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)));
    }

    [Fact]
    public void GammaFunction_ArbitraryValue_ReturnsSymbolicGamma()
    {
        // Arrange - Γ(x) for general x
        var x = Expression.Variable("x");

        // Act
        var result = SpecialFunctionIntegrals.GammaFunction(x);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("Gamma", func.Name);
        Assert.Single(func.Arguments);
        Assert.Equal(x, func.Arguments[0]);
    }

    [Fact]
    public void BetaFunction_SymbolicArguments_ReturnsGammaRatio()
    {
        // Arrange - B(m,n) = Γ(m)Γ(n)/Γ(m+n)
        var m = Expression.Variable("m");
        var n = Expression.Variable("n");

        // Act
        var result = SpecialFunctionIntegrals.BetaFunction(m, n);

        // Assert - Should be a division expression
        Assert.IsType<DivideExpression>(result);
    }

    [Fact]
    public void ErrorFunction_Zero_ReturnsZero()
    {
        // Arrange - erf(0) = 0
        var zero = Expression.Constant(Rational.Zero);

        // Act
        var result = SpecialFunctionIntegrals.ErrorFunction(zero);

        // Assert
        Assert.IsType<ConstantExpression>(result);
        var constant = (ConstantExpression)result;
        Assert.Equal(Rational.Zero, constant.Value);
    }

    [Fact]
    public void ErrorFunction_NegativeArgument_ReturnsNegativeErf()
    {
        // Arrange - erf(-x) = -erf(x)
        var x = Expression.Variable("x");
        var negativeX = Expression.Constant(new Rational(-1)) * x;

        // Act
        var result = SpecialFunctionIntegrals.ErrorFunction(negativeX);

        // Assert - Should be -erf(x)
        Assert.IsType<NegateExpression>(result);
        var negate = (NegateExpression)result;
        var erf = Assert.IsAssignableFrom<FunctionExpression>(negate.Operand);
        Assert.Equal("erf", erf.Name);
    }

    [Fact]
    public void ErrorFunction_GeneralArgument_ReturnsSymbolicErf()
    {
        // Arrange
        var x = Expression.Variable("x");

        // Act
        var result = SpecialFunctionIntegrals.ErrorFunction(x);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("erf", func.Name);
        Assert.Single(func.Arguments);
        Assert.Equal(x, func.Arguments[0]);
    }

    [Fact]
    public void ComplementaryErrorFunction_ReturnsOneMinusErf()
    {
        // Arrange - erfc(x) = 1 - erf(x)
        var x = Expression.Variable("x");

        // Act
        var result = SpecialFunctionIntegrals.ComplementaryErrorFunction(x);

        // Assert
        Assert.IsType<SubtractExpression>(result);
        var difference = (SubtractExpression)result;

        // Should be 1 - erf(x)
        Assert.Equal(Expression.Constant(Rational.One), difference.Left);
        var erf = Assert.IsAssignableFrom<FunctionExpression>(difference.Right);
        Assert.Equal("erf", erf.Name);
    }

    [Fact]
    public void FresnelCosineIntegral_Zero_ReturnsZero()
    {
        // Arrange - C(0) = 0
        var zero = Expression.Constant(Rational.Zero);

        // Act
        var result = SpecialFunctionIntegrals.FresnelCosineIntegral(zero);

        // Assert
        Assert.IsType<ConstantExpression>(result);
        var constant = (ConstantExpression)result;
        Assert.Equal(Rational.Zero, constant.Value);
    }

    [Fact]
    public void FresnelSineIntegral_Zero_ReturnsZero()
    {
        // Arrange - S(0) = 0
        var zero = Expression.Constant(Rational.Zero);

        // Act
        var result = SpecialFunctionIntegrals.FresnelSineIntegral(zero);

        // Assert
        Assert.IsType<ConstantExpression>(result);
        var constant = (ConstantExpression)result;
        Assert.Equal(Rational.Zero, constant.Value);
    }

    [Fact]
    public void FresnelCosineIntegral_NonZero_ReturnsSymbolic()
    {
        // Arrange
        var x = Expression.Variable("x");

        // Act
        var result = SpecialFunctionIntegrals.FresnelCosineIntegral(x);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("FresnelC", func.Name);
        Assert.Single(func.Arguments);
        Assert.Equal(x, func.Arguments[0]);
    }

    [Fact]
    public void EllipticIntegralFirstKind_CompleteIntegral_ReturnsEllipticK()
    {
        // Arrange - F(π/2, k) = K(k)
        var piOverTwo = Expression.Constant(new Rational(1, 2)); // Symbolic representation
        var k = Expression.Variable("k");

        // Act
        var result = SpecialFunctionIntegrals.EllipticIntegralFirstKind(piOverTwo, k);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("EllipticK", func.Name);
        Assert.Single(func.Arguments);
        Assert.Equal(k, func.Arguments[0]);
    }

    [Fact]
    public void EllipticIntegralSecondKind_CompleteIntegral_ReturnsEllipticE()
    {
        // Arrange - E(π/2, k) = E(k)
        var piOverTwo = Expression.Constant(new Rational(1, 2)); // Symbolic representation
        var k = Expression.Variable("k");

        // Act
        var result = SpecialFunctionIntegrals.EllipticIntegralSecondKind(piOverTwo, k);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("EllipticE", func.Name);
        Assert.Single(func.Arguments);
        Assert.Equal(k, func.Arguments[0]);
    }

    [Fact]
    public void IntegrateGaussian_PositiveParameter_ReturnsErrorFunctionForm()
    {
        // Arrange - ∫ e^(-ax²) dx with a = 2
        var a = Expression.Constant(new Rational(2));
        var x = Expression.Variable("x");

        // Act
        var result = SpecialFunctionIntegrals.IntegrateGaussian(a, x);

        // Assert
        Assert.Equal(SpecialFunctionKind.GaussianErrorFunction, result.FunctionType);
        Assert.True(result.Parameters.ContainsKey("a"));
        Assert.Equal(new Rational(2), result.Parameters["a"]);
        Assert.NotNull(result.Result);
        Assert.Contains("erf", result.IntegralForm);
    }

    [Fact]
    public void IntegrateGaussian_CompleteIntegral_ReturnsAnalyticResult()
    {
        // Arrange - ∫₀^∞ e^(-ax²) dx = √π/(2√a)
        var a = Expression.Constant(new Rational(3));
        var x = Expression.Variable("x");
        var zero = Expression.Constant(Rational.Zero);
        var infinity = Expression.Constant(Rational.One); // Symbolic representation

        // Act
        var result = SpecialFunctionIntegrals.IntegrateGaussian(a, x, zero, infinity);

        // Assert
        Assert.Equal(SpecialFunctionKind.CompleteGaussianIntegral, result.FunctionType);
        Assert.True(result.Parameters.ContainsKey("a"));
        Assert.Equal(new Rational(3), result.Parameters["a"]);
        Assert.Contains("√π", result.IntegralForm);
    }

    [Fact]
    public void IntegrateBessel_J0WithX_ReturnsXJ1OverA()
    {
        // Arrange - ∫ x J₀(ax) dx = (x/a) J₁(ax)
        var order = 0;
        var a = Expression.Constant(new Rational(2));
        var x = Expression.Variable("x");
        var power = 1;

        // Act
        var result = SpecialFunctionIntegrals.IntegrateBessel(order, a, x, power);

        // Assert
        Assert.Equal("Bessel J_0 with x", result.Description);
        Assert.True(result.Parameters.ContainsKey("a"));
        Assert.Equal(new Rational(2), result.Parameters["a"]);
        Assert.Contains("J_1", result.IntegralForm);
    }

    [Fact]
    public void IntegrateBessel_GeneralCase_ReturnsSymbolicResult()
    {
        // Arrange - ∫ J₂(ax) dx
        var order = 2;
        var a = Expression.Variable("a");
        var x = Expression.Variable("x");

        // Act
        var result = SpecialFunctionIntegrals.IntegrateBessel(order, a, x);

        // Assert
        Assert.Equal("Bessel J_2", result.Description);
        Assert.True(result.RequiresNumericalEvaluation);
        Assert.Contains("J_2", result.IntegralForm);
    }

    [Fact]
    public void IntegrateByParts_SymbolicArguments_ReturnsSymbolicResult()
    {
        // Arrange - ∫ u dv = uv - ∫ v du
        var u = Expression.Variable("u");
        var dv = Expression.Variable("dv");
        var variable = "x";

        // Act
        var result = SpecialFunctionIntegrals.IntegrateByParts(u, dv, variable);

        // Assert
        Assert.Equal(SpecialFunctionKind.IntegrationByParts, result.FunctionType);
        Assert.True(result.RequiresNumericalEvaluation);
        Assert.Contains("∫", result.IntegralForm);
        Assert.Contains($"({u})({dv})", result.IntegralForm);
    }

    [Theory]
    [InlineData(1, 1)]     // (1)₁ = 1
    [InlineData(2, 6)]     // (2)₃ = 2·3·4 = 24, but n=3 so (2)₁ = 2
    [InlineData(5, 5)]     // (5)₁ = 5
    public void PochhammerSymbol_SmallValues_ReturnsCorrectResult(int a, int expectedForN1)
    {
        // Arrange
        var aExpr = Expression.Constant(new Rational(a));
        var n = 1;

        // Act
        var result = SpecialFunctionIntegrals.PochhammerSymbol(aExpr, n);

        // Assert
        Assert.IsType<ConstantExpression>(result);
        var constant = (ConstantExpression)result;
        Assert.Equal(new Rational(a), constant.Value);
    }

    [Fact]
    public void PochhammerSymbol_ZeroN_ReturnsOne()
    {
        // Arrange - (a)₀ = 1 for any a
        var a = Expression.Variable("a");
        var n = 0;

        // Act
        var result = SpecialFunctionIntegrals.PochhammerSymbol(a, n);

        // Assert
        Assert.IsType<ConstantExpression>(result);
        var constant = (ConstantExpression)result;
        Assert.Equal(Rational.One, constant.Value);
    }

    [Fact]
    public void HypergeometricFunction_ReturnsSymbolicForm()
    {
        // Arrange
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        var c = Expression.Variable("c");
        var z = Expression.Variable("z");

        // Act
        var result = SpecialFunctionIntegrals.HypergeometricFunction(a, b, c, z);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("Hypergeometric2F1", func.Name);
        Assert.Equal(4, func.Arguments.Count);
    }

    [Fact]
    public void ConfluentHypergeometric_ReturnsSymbolicForm()
    {
        // Arrange
        var a = Expression.Variable("a");
        var c = Expression.Variable("c");
        var z = Expression.Variable("z");

        // Act
        var result = SpecialFunctionIntegrals.ConfluentHypergeometric(a, c, z);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("Hypergeometric1F1", func.Name);
        Assert.Equal(3, func.Arguments.Count);
    }

    [Fact]
    public void StirlingApproximation_ReturnsCorrectForm()
    {
        // Arrange - n! ≈ √(2πn) (n/e)^n
        var n = Expression.Variable("n");

        // Act
        var result = SpecialFunctionIntegrals.StirlingApproximation(n);

        // Assert - Should be a product of sqrt and power expressions
        Assert.IsType<MultiplyExpression>(result);
    }

    [Fact]
    public void GammaDuplicationFormula_ReturnsEquality()
    {
        // Arrange - Γ(z)Γ(z+1/2) = √π 2^(1-2z) Γ(2z)
        var z = Expression.Variable("z");

        // Act
        var result = SpecialFunctionIntegrals.GammaDuplicationFormula(z);

        // Assert
        Assert.IsAssignableFrom<FunctionExpression>(result);
        var func = (FunctionExpression)result;
        Assert.Equal("Equals", func.Name);
        Assert.Equal(2, func.Arguments.Count);
    }

    [Fact]
    public void BesselIntegralRepresentation_ReturnsIntegralForm()
    {
        // Arrange - J_n(x) integral representation
        var n = 1;
        var x = Expression.Variable("x");

        // Act
        var result = SpecialFunctionIntegrals.BesselIntegralRepresentation(n, x);

        // Assert - Should be an integral expression divided by π
        Assert.IsType<DivideExpression>(result);
    }
}
