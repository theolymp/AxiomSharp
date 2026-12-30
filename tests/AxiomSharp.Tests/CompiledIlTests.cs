using System.Numerics;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Tests;

// The oracle for the IL form is the interpreter: both must give the same bits, special values included.
public class CompiledIlTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");
    private static readonly Expression Z = Expression.Variable("z");

    private static Expression F(string name, Expression argument) => new FunctionExpression(name, argument);

    private static Expression Pow(Expression b, Rational e) => Expression.Pow(b, Expression.Constant(e));

    private static readonly double[] Special =
    [
        0.0, -0.0, 1, -1, 0.5, -0.5, 2, -2, 3.25, -7.75, 1e-3, 100, -100, 710, -746, 1e300, -1e300, double.MaxValue,
        double.Epsilon, -double.Epsilon, 2.2250738585072014e-308, 1.1754944e-38, 1.401298464e-45, 6e-8, 65504,
        double.PositiveInfinity, double.NegativeInfinity, double.NaN, Math.PI, -Math.PI / 2, 0.1, 1.0 / 3,
    ];

    private static IEnumerable<Expression> Unary()
    {
        foreach (var name in (string[])["sqrt", "cbrt", "abs", "sign", "floor", "ceil", "kronecker", "exp", "ln", "log10", "log2",
            "sin", "cos", "tan", "cot", "sec", "csc", "arcsin", "arccos", "arctan", "arccot", "sinh", "cosh", "tanh", "coth", "sech",
            "csch", "arsinh", "arcosh", "artanh"])
        {
            yield return F(name, X);
        }

        yield return -X;
        yield return Pow(X, 2);
        yield return Pow(X, 3);
        yield return Pow(X, 7);
        yield return Pow(X, -4);
        yield return Pow(X, new Rational(1, 3));
        yield return Pow(X, new Rational(5, 3));
        yield return Pow(X, new Rational(2, 3));
        yield return Pow(X, new Rational(3, 4));
        yield return Pow(X, new Rational(1, 2));
        yield return Expression.Pow(2, X);
        yield return F("sin", X / 3) * X + (X / 10) - ((X * X) - (X / 8));
        yield return (Expression.Pi * X) + F("exp", X);
    }

    private static readonly Expression[] Binary =
    [
        X + Y, X - Y, X * Y, X / Y, Expression.Pow(X, Y), (X * Y) + X, (X * Y) - Y, X - (Y * X), -X * Y, (X / 3) + (Y / 7) + ((Expression)1 / 10),
    ];

    private static long Bits<T>(T value)
        => value switch
        {
            double d => BitConverter.DoubleToInt64Bits(d),
            float f => BitConverter.SingleToInt32Bits(f),
            _ => BitConverter.HalfToInt16Bits((Half)(object)value!),
        };

    private static void Compare<T>(Expression f, Expression[] parameters, NumericCompileOptions? options = null)
        where T : INumber<T>
    {
        var interpreted = CompiledFunction.Create<T>([f], parameters, null, options).KeepInterpreted();
        var compiled = CompiledFunction.Create<T>([f], parameters, null, options).Prepare();
        Assert.True(compiled.IsCompiled);
        var values = Special.Select(v => T.CreateSaturating(v)).ToArray();
        var arguments = new T[parameters.Length];
        for (int i = 0; i < values.Length; i++)
        {
            for (int j = 0; j < (parameters.Length > 1 ? values.Length : 1); j++)
            {
                arguments[0] = values[i];
                for (int k = 1; k < arguments.Length; k++)
                {
                    arguments[k] = values[(j + k - 1) % values.Length];
                }

                T a = interpreted.Invoke(arguments), b = compiled.Invoke(arguments);
                // sign and payload of a NaN are left open by IEEE 754 and depend on the instruction the JIT picks
                Assert.True((T.IsNaN(a) && T.IsNaN(b)) || Bits(a) == Bits(b), $"{typeof(T).Name}: {f} at ({string.Join(", ", arguments)}): {a} and {b}");
            }
        }

        Assert.False(interpreted.IsCompiled);
    }

    private static void CompareAllTypes(Expression f, Expression[] parameters, NumericCompileOptions? options = null)
    {
        Compare<double>(f, parameters, options);
        Compare<float>(f, parameters, options);
        Compare<Half>(f, parameters, options);
    }

    [Fact]
    public void OneArgument_SameBitsAsInterpreter()
    {
        foreach (var f in Unary())
        {
            CompareAllTypes(f, [X]);
            CompareAllTypes(f, [X], NumericCompileOptions.Fast);
        }
    }

    [Fact]
    public void TwoAndMoreArguments_SameBitsAsInterpreter()
    {
        foreach (var f in Binary)
        {
            CompareAllTypes(f, [X, Y]);
            CompareAllTypes(f, [X, Y], NumericCompileOptions.Fast);
        }

        CompareAllTypes((X * Y) - Z + (Z / X), [X, Y, Z], NumericCompileOptions.Fast);
        CompareAllTypes((X * Y) - Z + Expression.Variable("w"), [X, Y, Z, Expression.Variable("w")]);
    }

    [Fact]
    public void SeveralOutputs_SameBits_AlsoWhenResultsAliasArguments()
    {
        Expression[] outputs = [Y, X, X + Y, 3];
        var interpreted = CompiledFunction.Create<double>(outputs, [X, Y]).KeepInterpreted();
        var compiled = CompiledFunction.Create<double>(outputs, [X, Y]).Prepare();
        foreach (var f in (CompiledFunction<double>[])[interpreted, compiled])
        {
            var results = new double[4];
            f.InvokeInto([2, 5], results);
            Assert.Equal([5.0, 2, 7, 3], results);
        }
    }

    [Fact]
    public void UserFunctionAndZeroArguments()
    {
        var context = EvaluationContext.Empty.With("c", 3).WithNumericFunction<double>("twice", v => 2 * v);
        var f = CompiledFunction.Create<double>([F("twice", X) + Expression.Variable("c")], [X], context).Prepare();
        Assert.Equal(11.0, f.Invoke(4));
        var constant = F("sqrt", 2).Compile<double>().Prepare();
        Assert.Equal(Math.Sqrt(2), constant.Invoke(), 1e-15);
    }

    [Fact]
    public void Switches_After64Calls_AndToFuncPrepares()
    {
        var f = ((X * X) + 1).Compile<double>(X);
        for (int i = 0; i < 64; i++)
        {
            Assert.Equal((i * i) + 1.0, f.Invoke(i));
        }

        Assert.False(f.IsCompiled);
        Assert.Equal(2.0, f.Invoke(1));
        Assert.True(f.IsCompiled);
        var g = (X - 1).Compile<float>(X);
        Assert.Equal(1f, g.ToFunc1()(2));
        Assert.True(g.IsCompiled);
    }

    [Fact]
    public void ConcurrentFirstCalls_AreRight()
    {
        var f = ((X * X) + Y).Compile<double>(X, Y);
        Parallel.For(0, 10_000, i => Assert.Equal(((double)i * i) + 1, f.Invoke(i, 1)));
        Assert.True(f.IsCompiled);
    }

    [Fact]
    public void LongTape_StaysInterpreted()
    {
        var f = Enumerable.Range(1, 3000).Aggregate((Expression)X, (s, i) => s + (X * i)).Compile<double>(X).Prepare();
        Assert.False(f.IsCompiled);
        Assert.Equal(1 + (3000 * 3001 / 2.0), f.Invoke(1));
    }

    [Fact]
    public void Invoke_AfterPrepare_DoesNotAllocate()
    {
        var one = (F("sin", X) * F("exp", -X / 4)).Compile<double>(X).Prepare();
        var three = (X + Y + Z).Compile<double>(X, Y, Z).Prepare();
        var two = CompiledFunction.Create<double>([X + Y, X - Y], [X, Y]).Prepare();
        var results = new double[2];
        double[] arguments = [1, 2];
        var func = one.ToFunc1();
        double sum = 0;
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                sum += one.Invoke(i) + func(i) + three.Invoke(i, 2, 3);
                two.InvokeInto(arguments, results);
            }
        }));
        Assert.True(double.IsFinite(sum + results[0]));
    }
}
