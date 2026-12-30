using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Tests;

public class CompiledFunctionTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    private static Expression F(string name, Expression argument) => new FunctionExpression(name, argument);

    // The oracle is the exact evaluation at the same binary argument, rounded once at the end.
    private static double Exact(Expression f, double x)
        => f.Evaluate(EvaluationContext.Empty.With("x", Rational.FromDouble(x, 0)).WithDigits(40)).ToDouble();

    private static long Ulps(double a, double b)
    {
        static long Ordinal(double d)
        {
            long bits = BitConverter.DoubleToInt64Bits(d);
            return bits < 0 ? long.MinValue - bits : bits;
        }

        return Math.Abs(Ordinal(a) - Ordinal(b));
    }

    [Theory]
    [InlineData("exp", -3.0, 3.0)]
    [InlineData("ln", 0.01, 20.0)]
    [InlineData("log10", 0.01, 20.0)]
    [InlineData("log2", 0.01, 20.0)]
    [InlineData("sqrt", 0.0, 50.0)]
    [InlineData("cbrt", -8.0, 8.0)]
    [InlineData("sin", -7.0, 7.0)]
    [InlineData("cos", -7.0, 7.0)]
    [InlineData("tan", -1.4, 1.4)]
    [InlineData("cot", 0.1, 3.0)]
    [InlineData("sec", -1.4, 1.4)]
    [InlineData("csc", 0.1, 3.0)]
    [InlineData("arcsin", -0.99, 0.99)]
    [InlineData("arccos", -0.99, 0.99)]
    [InlineData("arctan", -9.0, 9.0)]
    [InlineData("arccot", -9.0, 9.0)]
    [InlineData("sinh", -3.0, 3.0)]
    [InlineData("cosh", -3.0, 3.0)]
    [InlineData("tanh", -3.0, 3.0)]
    [InlineData("coth", 0.1, 3.0)]
    [InlineData("sech", -3.0, 3.0)]
    [InlineData("csch", 0.1, 3.0)]
    [InlineData("arsinh", -5.0, 5.0)]
    [InlineData("arcosh", 1.01, 9.0)]
    [InlineData("artanh", -0.95, 0.95)]
    [InlineData("abs", -5.0, 5.0)]
    [InlineData("sign", -5.0, 5.0)]
    [InlineData("floor", -5.0, 5.0)]
    [InlineData("ceil", -5.0, 5.0)]
    public void FunctionsStayWithinAFewUlps(string name, double from, double to)
    {
        var f = F(name, X);
        var compiled = f.Compile<double>(X);
        var single = f.Compile<float>(X);
        for (int i = 0; i <= 16; i++)
        {
            double x = from + ((to - from) * i / 16);
            Assert.True(Ulps(Exact(f, x), compiled.Invoke(x)) <= 3, $"{name}({x:R}): {Exact(f, x):R} vs {compiled.Invoke(x):R}");
            double expected = Exact(f, (float)x);
            Assert.Equal(expected, single.Invoke((float)x), Math.Max(1e-6, Math.Abs(expected) * 1e-6));
        }
    }

    [Fact]
    public void RandomExpressionsAgreeWithExactArithmetic()
    {
        var random = new Random(42);
        for (int round = 0; round < 150; round++)
        {
            var f = Tree(random, 5);
            var compiled = f.Compile<double>(X);
            double x = (random.NextDouble() * 4) - 2;
            var (value, error) = Bound(f, x);
            if (!double.IsFinite(error))
            {
                continue;
            }

            Assert.True(Math.Abs(compiled.Invoke(x) - value) <= error, $"{f} at {x:R}: {value:R} vs {compiled.Invoke(x):R}");
        }
    }

    private static Expression Tree(Random random, int depth)
    {
        if (depth == 0 || random.Next(4) == 0)
        {
            return random.Next(2) == 0 ? X : Expression.Constant(new Rational(random.Next(-9, 10), random.Next(1, 8)));
        }

        var a = Tree(random, depth - 1);
        var b = Tree(random, depth - 1);
        return random.Next(6) switch
        {
            0 => a + b,
            1 => a - b,
            2 => a * b,
            3 => -a,
            4 => F("sin", a),
            _ => (a * b) + a,
        };
    }

    // Running error analysis: each operation adds at most one rounding of its result to the propagated errors.
    private static (double Value, double Error) Bound(Expression f, double x)
    {
        const double u = 4.5e-16;
        double value = Exact(f, x);
        double Own() => (Math.Abs(value) * u) + 1e-300;
        switch (f)
        {
            case VariableExpression:
                return (value, 0);
            case ConstantExpression:
                return (value, Own());
            case NegateExpression n:
                return (value, Bound(n.Operand, x).Error);
            case FunctionExpression g:
                return (value, Bound(g.Argument, x).Error + u + 1e-300);
            case BinaryExpression b:
                var (l, el) = Bound(b.Left, x);
                var (r, er) = Bound(b.Right, x);
                double propagated = f is MultiplyExpression ? (Math.Abs(l) * er) + (Math.Abs(r) * el) + (el * er) : el + er;
                return (value, propagated + (2 * Own()));
            default:
                throw new InvalidOperationException();
        }
    }

    [Fact]
    public void ConstantPartsAreRoundedOnce()
    {
        var tenth = Expression.Constant(new Rational(1, 10));
        var third = Expression.Constant(new Rational(1, 3));
        // 1/10 + 1/5 = 3/10 exactly, while 0.1 + 0.2 in double is one ulp above 0.3
        Assert.Equal(0.3, (tenth + Expression.Constant(new Rational(1, 5)) + X).Compile<double>(X).Invoke(0));
        Assert.Equal(1.0, (third + third + third).Compile<double>().Invoke());
        Assert.Equal(Math.Sqrt(2), F("sqrt", Expression.Constant(new Rational(2))).Compile<double>().Invoke());
        Assert.Equal(Math.PI, Expression.Pi.Compile<double>().Invoke());
        Assert.Equal((float)Math.E, Expression.E.Compile<float>().Invoke());
        Assert.Equal((Half)0.3, (tenth + Expression.Constant(new Rational(1, 5))).Compile<Half>().Invoke());
        // sin(pi) is exactly 0
        Assert.Equal(0.0, F("sin", Expression.Pi).Compile<double>().Invoke());
    }

    [Fact]
    public void PowersAndDivisions()
    {
        Assert.Equal(1.0 / 8, Expression.Pow(X, Expression.Constant(new Rational(-3))).Compile<double>(X).Invoke(2));
        Assert.Equal(Math.Pow(1.5, 13), Expression.Pow(X, Expression.Constant(new Rational(13))).Compile<double>(X).Invoke(1.5), 1e-12);
        Assert.Equal(1.0, Expression.Pow(X, Expression.Constant(new Rational(0))).Compile<double>(X).Invoke(double.NaN));
        Assert.Equal(-2.0, Expression.Pow(X, Expression.Constant(new Rational(1, 3))).Compile<double>(X).Invoke(-8));
        Assert.Equal(4.0, Expression.Pow(X, Expression.Constant(new Rational(2, 3))).Compile<double>(X).Invoke(-8), 1e-14);
        Assert.Equal(-32.0, Expression.Pow(X, Expression.Constant(new Rational(5, 3))).Compile<double>(X).Invoke(-8), 1e-13);
        Assert.Equal(-2.0, Expression.Pow(X, Expression.Constant(new Rational(1, 5))).Compile<double>(X).Invoke(-32), 1e-15);
        Assert.Equal(double.NaN, Expression.Pow(X, Expression.Constant(new Rational(1, 4))).Compile<double>(X).Invoke(-16));
        // the exponent rounds to an integer, the domain stays the one of an even root
        var almostTwo = Expression.Constant(new Rational(2) + (Rational.One / Rational.Pow(2, 70)));
        Assert.Equal(double.NaN, Expression.Pow(X, almostTwo).Compile<double>(X).Invoke(-3));
        Assert.Equal(9.0, Expression.Pow(X, Y).Compile<double>(X, Y).Invoke(-3, 2));
        Assert.Equal(1.0, Expression.Pow(X, Y).Compile<double>(X, Y).Invoke(0, 0));
        Assert.Equal(1.25, (X / 4).Compile<double>(X).Invoke(5));
        Assert.Equal(7.0 / 3.0, (X / 3).Compile<double>(X).Invoke(7));
    }

    [Fact]
    public void SpecialValuesFollowIeee()
    {
        Assert.Equal(double.PositiveInfinity, (1 / X).Compile<double>(X).Invoke(0));
        Assert.Equal(double.NegativeInfinity, F("ln", X).Compile<double>(X).Invoke(0));
        Assert.Equal(double.NaN, F("ln", X).Compile<double>(X).Invoke(-1));
        Assert.Equal(double.NaN, F("sqrt", X).Compile<double>(X).Invoke(-1));
        Assert.Equal(double.NaN, F("sign", X).Compile<double>(X).Invoke(double.NaN));
        Assert.Equal(Math.PI / 2, F("arccot", X).Compile<double>(X).Invoke(0));
        Assert.Equal(Math.PI, F("arccot", X).Compile<double>(X).Invoke(double.NegativeInfinity));
        // constant parts without value are left to IEEE arithmetic
        var zero = Expression.Constant(Rational.Zero);
        Assert.Equal(double.PositiveInfinity, (1 / zero).Compile<double>().Invoke());
        Assert.Equal(double.NaN, F("sqrt", Expression.Constant(new Rational(-1))).Compile<double>().Invoke());
        Assert.Equal(double.PositiveInfinity, Expression.Pow(Expression.Constant(new Rational(10)), Expression.Constant(new Rational(1_000_000))).Compile<double>().Invoke());
    }

    [Fact]
    public void SinesCosinesAndSumsOfProducts()
    {
        var f = (F("sin", X) * F("cos", X)) + F("sin", X) - (F("cos", X) * 3) + (2 - (X * X));
        var g = f.Compile<double>(X);
        for (double x = -4; x < 4; x += 0.37)
        {
            double s = Math.Sin(x), c = Math.Cos(x);
            Assert.Equal((s * c) + s - (c * 3) + (2 - (x * x)), g.Invoke(x), 1e-14);
        }
    }

    [Fact]
    public void SeveralParametersAndOutputs()
    {
        var z = Expression.Variable("z");
        var shared = F("exp", X * Y);
        var f = CompiledFunction.Create<double>([shared + z, shared - z], [X, Y, z]);
        var results = new double[2];
        f.InvokeInto([1, 2, 3], results);
        Assert.Equal([Math.Exp(2) + 3, Math.Exp(2) - 3], results);
        Assert.Equal(["x", "y", "z"], f.Parameters);
        Assert.Throws<InvalidOperationException>(() => f.Invoke(1, 2, 3));
        var g = (X + (2 * Y) + (3 * z)).Compile<double>(X, Y, z);
        Assert.Equal(14, g.Invoke(1, 2, 3));
        Assert.Equal(14, g.ToFunc3()(1, 2, 3));
        Assert.Equal(14, g.Invoke([1, 2, 3]));
        Assert.Throws<ArgumentException>(() => g.Invoke(1, 2));
        Assert.Equal(5, (X * X + 1).Compile<double>(X).ToFunc1()(2));
    }

    [Fact]
    public void ContextValuesAndHomonyms()
    {
        var a = Expression.Variable("a");
        Assert.Equal(7, (a * X).Compile<double>(EvaluationContext.Empty.With("a", 7), X).Invoke(1));
        Assert.Throws<ArgumentException>(() => (a * X).Compile<double>(X));
        var first = new SymbolScope().Variable("t");
        var second = new SymbolScope().Variable("t");
        Assert.Equal(1, (first - (2 * second)).Compile<double>(first, second).Invoke(5, 2));
    }

    [Fact]
    public void LongChainsAreCompiledWithoutRecursion()
    {
        Expression f = X;
        Expression constant = Expression.Constant(Rational.One);
        for (int i = 0; i < 100_000; i++)
        {
            f += X;
        }

        for (int i = 0; i < 5_000; i++)
        {
            constant = F("sqrt", constant + 1);
        }

        Assert.Equal(200_002, f.Compile<double>(X).Invoke(2));
        Assert.Equal((1 + Math.Sqrt(5)) / 2, constant.Compile<double>().Invoke(), 1e-12);
    }

    [Fact]
    public void CallsDoNotAllocateAndRunInParallel()
    {
        var g = (F("sin", X) * F("exp", -X / 4)).Compile<double>(X);
        // prepared: the 65th call would otherwise build the compiled form, once
        var large = Enumerable.Range(1, 400).Aggregate((Expression)X, (s, i) => s + F("sin", X * i)).Compile<double>(X).Prepare();
        var call = g.ToFunc1();
        double sum = g.Invoke(1) + call(1) + large.Invoke(1);
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                sum += g.Invoke(i * 0.01) + call(i * 0.02) + large.Invoke(i * 0.001);
            }
        }));
        Assert.True(double.IsFinite(sum));
        var expected = Enumerable.Range(0, 2000).Select(i => large.Invoke(i * 0.001)).ToArray();
        var actual = new double[expected.Length];
        Parallel.For(0, actual.Length, i => actual[i] = large.Invoke(i * 0.001));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void UnsupportedTypesAndNodesAreRejected()
    {
        Assert.Throws<NotSupportedException>(() => X.Compile<long>(X));
        Assert.Throws<NotSupportedException>(() => X.Compile<Rational>(X));
        var error = Assert.Throws<NotSupportedException>(() => F("frobnicate", X).Compile<double>(X));
        Assert.Contains("frobnicate", error.Message);
        Assert.Throws<ArgumentException>(() => X.Compile<double>(X, X));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(255)]
    [InlineData(256)]
    [InlineData(257)]
    [InlineData(1000)]
    public void BlocksAgreeWithSingleCalls(int length)
    {
        var a = Expression.Variable("a");
        var f = (F("sin", X) * F("cos", X) * F("exp", -X / 4)) + (a * X * X) - (F("sin", a) * F("cos", a))
            + F("ln", (X * X) + 1) - (F("arccot", X) / (a + 3)) + Expression.Pow(X, Expression.Constant(new Rational(1, 3)))
            + F("sign", X) + (2 - (X * a)) + F("coth", a) + Expression.Pow(a, X);
        var g = f.Compile<double>(X, a);
        var x = Enumerable.Range(0, length).Select(i => (i * 0.011) - 3).ToArray();
        var y = new double[length];
        g.InvokeBlock(x, [1.25], y);
        for (int i = 0; i < length; i++)
        {
            Assert.Equal(g.Invoke(x[i], 1.25), y[i], 1e-12);
        }

        var inPlace = x.ToArray();
        g.InvokeBlock(inPlace, [1.25], inPlace);
        Assert.Equal(y, inPlace);

        var planes = new double[2 * (length + 3)];
        x.CopyTo(planes, 0);
        Array.Fill(planes, 1.25, length + 3, length);
        g.InvokePlanar(planes, planes.AsSpan(length + 3), length, length + 3);
        for (int i = 0; i < length; i++)
        {
            Assert.Equal(y[i], planes[length + 3 + i], 1e-12);
        }
    }

    [Fact]
    public void BlocksOfEveryFunctionMatchSingleCalls()
    {
        string[] names =
        [
            "exp", "ln", "log10", "log2", "sqrt", "cbrt", "sin", "cos", "tan", "cot", "sec", "csc", "arcsin", "arccos", "arctan",
            "arccot", "sinh", "cosh", "tanh", "coth", "sech", "csch", "arsinh", "arcosh", "artanh", "abs", "sign", "floor", "ceil", "kronecker",
        ];
        double[] x = [double.NaN, double.NegativeInfinity, double.PositiveInfinity, 0.0, -0.0, 0.5, -0.5, 2, -2, 1, -1, 30];
        var y = new double[x.Length];
        foreach (var name in names)
        {
            var g = F(name, X).Compile<double>(X);
            g.InvokeBlock(x, y);
            for (int i = 0; i < x.Length; i++)
            {
                double single = g.Invoke(x[i]);
                Assert.True(single.Equals(y[i]) || Math.Abs(single - y[i]) <= 1e-14 * Math.Abs(single), $"{name}({x[i]}): {single:R} block {y[i]:R}");
            }

            F(name, X).Compile<float>(X).InvokeBlock([0.5f], new float[1]);
            F(name, X).Compile<Half>(X).InvokeBlock([(Half)0.5], new Half[1]);
        }
    }

    [Fact]
    public void SeveralOutputsWithPassedThroughInputs()
    {
        var f = CompiledFunction.Create<double>([Y, X, X + Y, Expression.Constant(Rational.Half)], [X, Y]);
        double[] data = [1, 2, 10, 20, 0, 0, 0, 0];
        // the first two outputs overwrite the two input planes with each other's content
        f.InvokePlanar(data.AsSpan(0, 4), data, 2, 2);
        Assert.Equal([10, 20, 1, 2, 11, 22, 0.5, 0.5], data);
    }

    [Fact]
    public void BlockArgumentsAreChecked()
    {
        var g = (X + 1).Compile<double>(X);
        var data = new double[10];
        Assert.Throws<ArgumentException>(() => g.InvokeBlock(data.AsSpan(0, 5), data.AsSpan(1, 5)));
        Assert.Throws<ArgumentException>(() => g.InvokeBlock(data.AsSpan(0, 5), new double[4]));
        Assert.Throws<ArgumentException>(() => g.InvokePlanar(data, data, 11, 11));
        Assert.Throws<ArgumentOutOfRangeException>(() => g.InvokePlanar(data, data, 5, 4));
    }

    [Fact]
    public void BlocksDoNotAllocateAfterWarmUpAndRunInParallel()
    {
        var g = (F("sin", X) * F("exp", -X / 4) * ((X * X) + 1)).Compile<double>(X);
        var x = Enumerable.Range(0, 1000).Select(i => i * 0.01).ToArray();
        var expected = new double[x.Length];
        g.InvokeBlock(x, expected);
        var y = new double[x.Length];
        g.InvokeBlock(x, y);
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 100; i++)
            {
                g.InvokeBlock(x, y);
            }
        }));
        Parallel.For(0, 64, _ =>
        {
            var own = new double[x.Length];
            g.InvokeBlock(x, own);
            // the vectorised elementary functions may change in the last bit when the runtime recompiles them
            for (int i = 0; i < own.Length; i++)
            {
                Assert.Equal(expected[i], own[i], 1e-14 * (1 + Math.Abs(expected[i])));
            }
        });
    }

    [Fact]
    public void UserFunctionsNeedAFloatingPointVersion()
    {
        var f = F("twice_test", X) + 1;
        var context = EvaluationContext.Empty.WithFunction("twice_test", v => v * 2);
        Assert.Throws<NotSupportedException>(() => f.Compile<double>(context, X));
        var numeric = context.WithNumericFunction<double>("twice_test", v => v * 2);
        Assert.Equal(7, f.Compile<double>(numeric, X).Invoke(3));
        // another type, and a replaced exact version, do not use the old one
        Assert.Throws<NotSupportedException>(() => f.Compile<float>(numeric, X));
        Assert.Throws<NotSupportedException>(() => f.Compile<double>(numeric.WithFunction("twice_test", v => v * 3), X));
        // constant parts need no floating-point version
        Assert.Equal(6, F("twice_test", Expression.Constant(new Rational(3))).Compile<double>(context).Invoke());

        int blocks = 0;
        var block = context.WithNumericFunction<double>("twice_test", v => v * 2, (a, r) =>
        {
            blocks++;
            for (int i = 0; i < a.Length; i++)
            {
                r[i] = a[i] * 2;
            }
        });
        var results = new double[3];
        f.Compile<double>(block, X).InvokeBlock([1, 2, 3], results);
        Assert.Equal([3, 5, 7], results);
        Assert.Equal(1, blocks);
    }

    [Fact]
    public void RegisteredFunctions()
    {
        FunctionRegistry.Register("square_test", (v, _) => v * v);
        FunctionRegistry.RegisterNumeric<double>("square_test", v => v * v);
        Assert.Equal(9, F("square_test", X).Compile<double>(X).Invoke(3));
        FunctionRegistry.Register("square_test", (v, _) => v * v * v);
        Assert.Throws<NotSupportedException>(() => F("square_test", X).Compile<double>(X));
    }

    [Fact]
    public void FastOptionStaysCloseToExactValues()
    {
        var a = Expression.Variable("a");
        var quartic = (X * X * X * X) - (4 * X * X * X) + (6 * X * X) - (X / 3) + 1;
        var mixed = ((X * a) - 1) + (2 - (X * X)) + (a * X) - (X * F("sin", a)) + (X / 3) + ((a * a) - X);
        var fastQuartic = quartic.Compile<double>(NumericCompileOptions.Fast, X);
        var fastMixed = CompiledFunction.Create<double>([mixed], [X, a], options: NumericCompileOptions.Fast);
        var x = Enumerable.Range(0, 600).Select(i => (i * 0.01) - 3).ToArray();
        var first = new double[x.Length];
        var second = new double[x.Length];
        fastQuartic.InvokeBlock(x, first);
        fastMixed.InvokeBlock(x, [1.75], second);
        for (int i = 0; i < x.Length; i += 7)
        {
            double exact = Exact(quartic, x[i]);
            Assert.Equal(exact, fastQuartic.Invoke(x[i]), 1e-13 * (1 + Math.Abs(exact)) * 20);
            Assert.Equal(exact, first[i], 1e-13 * (1 + Math.Abs(exact)) * 20);
            double expected = mixed.Evaluate(EvaluationContext.Empty.With("x", Rational.FromDouble(x[i], 0)).With("a", new Rational(7, 4))).ToDouble();
            Assert.Equal(expected, fastMixed.Invoke(x[i], 1.75), 1e-12);
            Assert.Equal(expected, second[i], 1e-12);
        }
    }
}
