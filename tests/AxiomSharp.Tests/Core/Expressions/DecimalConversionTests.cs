using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>A decimal converts to an expression exactly.</summary>
public class DecimalConversionTests
{
    [Fact]
    public void DecimalsBecomeExactConstants()
    {
        Assert.Equal(Expression.Constant(new Rational(7, 10)), Parameter(0.7m));
        Assert.Equal(Expression.Constant(new Rational(-1, 8)), Parameter(-0.125m));
        Assert.Equal(Expression.Constant(new Rational(System.Numerics.BigInteger.Parse("79228162514264337593543950335"))), Parameter(decimal.MaxValue));
        // 1e-28, the smallest positive decimal
        Assert.Equal(Expression.Constant(new Rational(1, System.Numerics.BigInteger.Pow(10, 28))), Parameter(0.0000000000000000000000000001m));
    }

    [Fact]
    public void MixedArithmeticStaysExact()
    {
        var x = Var.New();
        Assert.Equal("3/10", (0.1m + Parameter(0.2m)).Simplify().ToString());
        Assert.Equal((x * new Rational(1, 2)).Simplify(), (x * 0.5m).Simplify());
        // long has no conversion of its own and goes through decimal, which holds every long
        Assert.Equal(Expression.Constant(new Rational(long.MaxValue)), Parameter(long.MaxValue));
        // integers keep their own conversion
        Assert.Equal(Expression.Constant(3), Parameter(3));
    }

    private static Expression Parameter(Expression value) => value;
}
