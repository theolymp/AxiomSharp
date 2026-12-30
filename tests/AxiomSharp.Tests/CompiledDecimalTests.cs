using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Tests;

public class CompiledDecimalTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    private static Expression F(string name, Expression x) => new FunctionExpression(name, x);

    [Fact]
    public void ArithmeticIsDecimalArithmetic()
    {
        var f = ((X / 10) + (Y / 5)).Compile<decimal>(X, Y);
        Assert.Equal(0.3m, f.Invoke(1m, 1m));           // not 0.30000000000000004
        var g = (((X * Y) - X) / (-Y)).Compile<decimal>(X, Y);
        Assert.Equal(-0.75m, g.Invoke(1m, 4m));
        Assert.Equal(0.3333333333333333333333333333m, (1 / X).Compile<decimal>(X).Invoke(3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(-4)]
    [InlineData(40)]
    [InlineData(-33)]
    public void IntegerPowers(int n)
    {
        // powers of 2 are exact in decimal
        var expected = Enumerable.Repeat(2m, Math.Abs(n)).Aggregate(1m, (a, b) => a * b);
        var f = Expression.Pow(X, n).Compile<decimal>(X);
        Assert.Equal(n < 0 ? 1 / expected : expected, f.Invoke(2));
    }

    [Fact]
    public void ALargeExponentOfOneDoesNotOverflow()
    {
        Assert.Equal(1m, Expression.Pow(X, 1_000_000).Compile<decimal>(X).Invoke(1));
        Assert.Equal(-1m, Expression.Pow(X, 1_000_001).Compile<decimal>(X).Invoke(-1));
    }

    [Fact]
    public void AbsSignAndConstantsRoundedOnce()
    {
        var f = (F("abs", X) + (10 * F("sign", X))).Compile<decimal>(X);
        Assert.Equal(-7.5m, f.Invoke(-2.5m) + 0m);
        Assert.Equal(0m, f.Invoke(0));
        // 28 decimal places of pi and sqrt(2), rounded to nearest (digits from an exact evaluation)
        var c = (F("sqrt", 2) * X).Compile<decimal>(X).Invoke(1);
        Assert.Equal(1.4142135623730950488016887242m, c);
        Assert.Equal(0.3333333333333333333333333333m + 1, (X + (Expression.Constant(1) / 3)).Compile<decimal>(X).Invoke(1));
    }

    [Fact]
    public void OverflowAndDivisionByZeroThrow()
    {
        var reciprocal = (1 / X).Compile<decimal>(X).Prepare();
        Assert.Throws<DivideByZeroException>(() => reciprocal.Invoke(0));
        Assert.Throws<OverflowException>(() => (X * X).Compile<decimal>(X).Invoke(decimal.MaxValue));
        Assert.Throws<OverflowException>(() => (X + Expression.Pow(10, 40)).Compile<decimal>(X));
    }

    [Theory]
    [InlineData("sqrt")]
    [InlineData("exp")]
    [InlineData("ln")]
    [InlineData("sin")]
    [InlineData("floor")]
    [InlineData("arctan")]
    [InlineData("frobnicate")]
    public void OtherFunctionsAreNamedAtCompileTime(string name)
    {
        var error = Assert.Throws<NotSupportedException>(() => F(name, X).Compile<decimal>(X));
        Assert.Contains(name, error.Message);
    }

    [Fact]
    public void OtherPowersAndRecursionsAreRejected()
    {
        Assert.Throws<NotSupportedException>(() => Expression.Pow(X, Y).Compile<decimal>(X, Y));
        Assert.Throws<NotSupportedException>(() => Expression.Pow(X, new Rational(1, 3)).Compile<decimal>(X));
        Assert.Throws<NotSupportedException>(() => CompiledRecursion.Create<decimal>([X], [], [X]));
    }

    [Fact]
    public void BlocksAndSeveralOutputs()
    {
        var f = CompiledFunction.Create<decimal>([X + Y, X * Y], [X, Y]);
        var results = new decimal[2];
        f.InvokeInto([3, 4], results);
        Assert.Equal([7m, 12m], results);
        decimal[] planes = [1, 2, 3, 4];
        f.InvokePlanar(planes, planes, 2, 2);              // in place
        Assert.Equal([4m, 6m, 3m, 8m], planes);
        var g = (X - Y).Compile<decimal>(X, Y);
        decimal[] block = [5, 6, 7];
        g.InvokeBlock(block, [1m], block);
        Assert.Equal([4m, 5m, 6m], block);
        Assert.Equal(4m, g.ToFunc2()(5, 1));
    }

    [Fact]
    public void CallsDoNotAllocate()
    {
        var f = ((X * X) + Expression.Pow(X, 40)).Compile<decimal>(X);
        var block = new decimal[32];
        f.InvokeBlock(block, block);
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 100; i++)
            {
                f.Invoke(1.01m);
                f.InvokeBlock(block, block);
            }
        }));
    }
}
