using System.Numerics;
using System.Reflection;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ExactnessAuditTests
{
    [Fact]
    public void PSeriesTermsAreExactForIntegerExponents()
    {
        // 1/1000^20 = 10^-60
        var expected = new Rational(1, BigInteger.Pow(10, 60));
        Assert.Equal(expected, InfiniteSeries.StandardSeries.PSeries(20).GetTerm(1000));
        Assert.Equal(expected, Sequences.StandardSequences.Power(20).GetTerm(1000));
    }

    [Fact]
    public void RootTestSurvivesTermsBeyondTheDoubleRange()
    {
        // a_n = 10^(-40 n): the n-th root is 10^-40 although a_10 underflows a double
        var tiny = new Sequences.NumericSequence(n => new Rational(1, BigInteger.Pow(10, 40 * n)), Expression.Variable("n"), "tiny");
        Assert.True(Sequences.LimitCalculation.TestConvergenceRoot(tiny, 20).Converges);
    }
}

public class ExactnessAuditSpecialFunctionTests
{
    private static readonly Expression X = Expression.Variable("x");

    [Fact]
    public void GammaOfAHugeIntegerStaysSymbolic()
    {
        // (10^20 - 1)! cannot be written out; before, the argument saturated to int.MaxValue
        var huge = Expression.Constant(new Rational(BigInteger.Pow(10, 20)));
        Assert.IsType<FunctionExpression>(SpecialFunctions.Gamma.Function(huge));
    }

    [Fact]
    public void RodriguesRejectsAFractionalDegree()
        => Assert.Throws<ArgumentException>(() => SpecialFunctions.Legendre.RodriguesFormula(
            Expression.Constant(new Rational(5, 2)), X));

    [Theory]
    [InlineData("sin")]
    [InlineData("cos")]
    public void ReductionFormulaDoesNotTruncateAHugeExponent(string name)
    {
        var power = Expression.Power(Expression.Function(name, X), Expression.Constant(new Rational(BigInteger.Pow(10, 20))));
        Assert.Null(IntegralTables.ApplyReductionFormula(power, "x"));
    }

    [Fact]
    public void ReductionFormulaForExpDoesNotTruncateAHugeExponent()
    {
        var product = Expression.Power(X, Expression.Constant(new Rational(BigInteger.Pow(10, 20)))) * Expression.Function("exp", X);
        Assert.Null(IntegralTables.ApplyReductionFormula(product, "x"));
    }

    [Theory]
    [InlineData("AxiomSharp.Calculus.HyperellipticTorsion", "ISqrt")]
    [InlineData("AxiomSharp.Calculus.Risch.Param", "ISqrt")]
    [InlineData("AxiomSharp.Calculus.AlgebraicGenusZero", "Isqrt")]
    [InlineData("AxiomSharp.Calculus.Antiderivatives", "Isqrt")]
    public void SquareRootsOfIntegersBeyondDoubleRange(string type, string method)
    {
        var root = BigInteger.Pow(10, 400) + 7;
        Assert.Equal((BigInteger?)root, (BigInteger?)Call(type, method, root * root));
    }

    [Fact]
    public void CubeRootOfAnIntegerBeyondDoubleRange()
    {
        var root = BigInteger.Pow(10, 400) + 7;
        Assert.Equal((BigInteger?)root,
            (BigInteger?)Call("AxiomSharp.Calculus.TrigRationalNormalizer", "IntegerRoot", root * root * root, 3));
    }

    // private helpers and local functions (compiler names contain "g__<name>|")
    private static object? Call(string type, string method, params object[] args)
    {
        var owner = typeof(IntegralTables).Assembly.GetType(type, throwOnError: true)!;
        var target = owner.GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .First(m => (m.Name == method || m.Name.Contains($"g__{method}|")) && m.GetParameters().Length == args.Length);
        return target.Invoke(null, args);
    }
}
