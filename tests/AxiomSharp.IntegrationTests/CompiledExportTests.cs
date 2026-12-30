using System.Numerics;
using System.Reflection;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.IntegrationTests;

// The oracle for exported C# is the library itself: the compiled text must give the same bits, special values included.
public class CompiledExportTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    private static FunctionExpression F(string name, Expression argument) => new FunctionExpression(name, argument);

    private static Expression Pow(Expression b, Rational e) => Expression.Pow(b, Expression.Constant(e));

    private static readonly double[] Special =
    [
        0.0, -0.0, 1, -1, 0.5, -0.5, 2, -2, 3.25, -7.75, 1e-3, 100, -100, 710, -746, 1e300, -1e300, double.MaxValue,
        -double.MaxValue, double.Epsilon, -double.Epsilon, 2.2250738585072014e-308, 1.1754944e-38, 1.401298464e-45, 3.4028235e38,
        6e-8, 6.1035e-5, 65504, double.PositiveInfinity, double.NegativeInfinity, double.NaN, Math.PI, -Math.PI / 2, 0.1, 1.0 / 3,
    ];

    // every operation of the tape; MulAdd, MulSub, NegMulAdd come from the sums, Fma, Fms, Fnma from them with Fast
    private static Expression[] Operations()
    {
        List<Expression> list = [];
        foreach (var name in (string[])["sqrt", "cbrt", "abs", "sign", "floor", "ceil", "kronecker", "exp", "ln", "log10", "log2",
            "sin", "cos", "tan", "cot", "sec", "csc", "arcsin", "arccos", "arctan", "arccot", "sinh", "cosh", "tanh", "coth", "sech",
            "csch", "arsinh", "arcosh", "artanh"])
        {
            list.Add(F(name, X));
        }

        list.AddRange([-X, Pow(X, 2), Pow(X, 3), Pow(X, 7), Pow(X, -4), Pow(X, new Rational(1, 3)), Pow(X, new Rational(5, 3)),
            Pow(X, new Rational(2, 3)), Pow(X, new Rational(3, 4)), Pow(X, new Rational(1, 2)), Expression.Pow(2, X),
            X + Y, X - Y, X * Y, X / Y, Expression.Pow(X, Y), (X * Y) + X, (X * Y) - Y, X - (Y * X), -X * Y,
            (X / 3) + (Y / 8) + ((Expression)1 / 10), (X * Expression.Constant(new Rational(-3, 2))) + Y,
            (X * Y) + (Expression)1 / 0, X / Expression.Constant(Rational.Parse("-1/1" + new string('0', 400))), X * ((Expression)(-1) / 7), Expression.Pi + X, Y, 7]);
        return [.. list];
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryOperationGivesTheSameBitsInDouble(bool fast) => CompareOperations<double>(fast, v => v);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryOperationGivesTheSameBitsInFloat(bool fast) => CompareOperations<float>(fast, v => (float)v);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryOperationGivesTheSameBitsInHalf(bool fast) => CompareOperations<Half>(fast, v => (Half)v);

    private static void CompareOperations<T>(bool fast, Func<double, T> convert)
        where T : struct, IBinaryFloatingPointIeee754<T>
    {
        var options = fast ? NumericCompileOptions.Fast : NumericCompileOptions.Default;
        var operations = Operations();

        // all operations as outputs of one function, and each on its own, where values are not shared
        var all = CompiledFunction.Create<T>(operations, [X, Y], options: options);
        var single = operations.Select(o => CompiledFunction.Create<T>([o], [X, Y], options: options)).ToArray();
        var sources = single.Select((f, i) => f.ToCSharp($"One{i}")).Prepend(all.ToCSharp("All", "Exported.Tests")).ToArray();
        var assembly = Build(sources);
        var evaluateAll = Method<PlanarCall<T>>(assembly, "Exported.Tests.All");
        var evaluate = single.Select((_, i) => Method<Func<T, T, T>>(assembly, $"One{i}")).ToArray();

        var expected = new T[operations.Length];
        var actual = new T[operations.Length];
        foreach (var x in Special)
        {
            foreach (var y in Special)
            {
                T[] arguments = [convert(x), convert(y)];
                all.InvokeInto(arguments, expected);
                evaluateAll(arguments, actual);
                for (int i = 0; i < operations.Length; i++)
                {
                    Same(expected[i], actual[i], $"{operations[i]} at {x}, {y}");
                    Same(single[i].Invoke(arguments[0], arguments[1]), evaluate[i](arguments[0], arguments[1]),
                        $"{operations[i]} alone at {x}, {y}");
                }
            }
        }
    }

    [Fact]
    public void TheCompiledFormOfTheLibraryGivesTheSameBits()
    {
        var f = (F("sin", X * 3) * F("exp", -X / 4) * ((X * X) + 1)).Compile<float>(X);
        var evaluate = Method<Func<float, float>>(Build(f.ToCSharp("Damped")), "Damped");
        f.Prepare();
        for (int i = -500; i <= 500; i++)
        {
            Same(f.Invoke(i / 97f), evaluate(i / 97f), $"at {i / 97f}");
        }
    }

    [Fact]
    public void RecursionsKeepStateParametersAndReset() => CompareRecursion<double>(v => v, 1030);

    [Fact]
    public void RecursionsKeepStateInFloat() => CompareRecursion<float>(v => (float)v, 130);

    [Fact]
    public void RecursionsKeepStateInHalf() => CompareRecursion<Half>(v => (Half)v, 20);

    private static void CompareRecursion<T>(Func<double, T> convert, int subnormalExponent)
        where T : struct, IBinaryFloatingPointIeee754<T>
    {
        var u = Expression.Variable("u");
        var s = Expression.Variable("s");
        var a = Expression.Variable("a");

        // a one-pole low-pass with a subnormal initial value, which both sides clear to zero
        var program = CompiledRecursion.Create<T>([u], [(s, s + (a * (u - s)))], [s + (a * (u - s))],
            [("a", new Rational(1, 4))], [("s", Rational.Parse("1/" + BigInteger.Pow(2, subnormalExponent)))]);
        var assembly = Build(program.ToCSharp("LowPass", "Exported"));
        var type = assembly.GetType("Exported.LowPass")!;
        var exported = Activator.CreateInstance(type)!;
        var next = type.GetMethod("Next")!.CreateDelegate<Func<T, T>>(exported);
        var process = type.GetMethod("Process")!.CreateDelegate<PlanarCall<T>>(exported);
        var reset = type.GetMethod("Reset")!.CreateDelegate<Action>(exported);
        var running = program.Start();

        // inputs run through the special values and then decay, so that the state falls below the smallest normal number
        var inputs = Special.Where(double.IsFinite).Concat(new double[3000]).Select(convert).ToArray();
        foreach (var x in inputs)
        {
            Same(running.Next(x), next(x), $"at {x}");
        }

        running.Set("a", convert(0.75));
        type.GetProperty("a")!.SetValue(exported, convert(0.75));
        var expected = new T[inputs.Length];
        var actual = (T[])inputs.Clone();
        running.Process(inputs, expected);
        process(actual, actual); // in place
        for (int i = 0; i < expected.Length; i++)
        {
            Same(expected[i], actual[i], $"block sample {i}");
        }

        running.Next(convert(double.NaN));
        next(convert(double.NaN));
        Same(running.Next(convert(1)), next(convert(1)), "after NaN");
        running.Reset();
        reset();
        Same(running.Next(convert(0)), next(convert(0)), "after Reset");
        Same(running.Next(convert(1)), next(convert(1)), "after Reset");
    }

    [Fact]
    public void RecursionsWithSeveralInputsAndOutputsUseSpans()
    {
        var u = Expression.Variable("u");
        var v = Expression.Variable("v");
        var p = Expression.Variable("p");
        var q = Expression.Variable("q");

        // each state is computed from the other one, so next states must be computed from the old ones
        var program = CompiledRecursion.Create<double>([u, v], [(p, q + u), (q, p * v)], [p - q, q, p], initial: [("p", 1)]);
        var type = Build(program.ToCSharp("Swap")).GetType("Swap")!;
        Assert.Null(type.GetMethod("Process"));
        var exported = Activator.CreateInstance(type)!;
        var next = type.GetMethod("Next")!.CreateDelegate<PlanarCall<double>>(exported);
        var running = program.Start();
        var expected = new double[3];
        var actual = new double[3];
        foreach (var x in Special)
        {
            foreach (var y in Special)
            {
                running.Next([x, y], expected);
                next([x, y], actual);
                for (int i = 0; i < 3; i++)
                {
                    Same(expected[i], actual[i], $"output {i} at {x}, {y}");
                }
            }

            running.Reset();
            type.GetMethod("Reset")!.Invoke(exported, null);
        }
    }

    [Fact]
    public void RecursionsWithoutInputAndDifferenceEquationsAreExported()
    {
        var y = new SampleSequence("y");
        var program = CompiledRecursion.Difference<double>(y, y[1] + y[2], [], initial: [(y[1], 1)]);
        var source = program.ToCSharp("Fibonacci");
        Assert.Contains("y_n_1", source);
        var type = Build(source).GetType("Fibonacci")!;
        var exported = Activator.CreateInstance(type)!;
        var next = type.GetMethod("Next")!.CreateDelegate<Func<double>>(exported);

        // Fibonacci numbers from y[-1] = 1, y[-2] = 0
        Assert.Equal([1d, 2, 3, 5, 8], Enumerable.Range(0, 5).Select(_ => next()));
        var process = type.GetMethod("Process")!.CreateDelegate<PlanarCall<double>>(exported);
        var block = new double[2];
        process([], block);
        Assert.Equal([13d, 21], block);
    }

    [Fact]
    public void NamesBecomeDistinctIdentifiers()
    {
        string[] raw = ["int", "y[n-1]", "y_n_1", "α", "x₁", "t0", "Evaluate", "Wide", "1st", "a b"];
        var names = raw.Select(n => Expression.Variable(n)).Cast<Expression>().ToArray();
        var f = CompiledFunction.Create<double>([names.Aggregate((a, b) => a + b)], names);
        var source = f.ToCSharp("Wide", "My.@event".Replace("@", ""));
        Assert.Contains("double @int, double y_n_1, double y_n_1_2, double α, double x1, double t0_2, double Evaluate_2, "
            + "double Wide_2, double _1st, double a_b", source);
        Assert.Contains("namespace My.@event;", source);
        Assert.Equal(source, f.ToCSharp("Wide", "My.event"));
        var method = Build(source).GetType("My.event.Wide")!.GetMethod("Evaluate")!;
        Assert.Equal(55d, method.Invoke(null, [1d, 2d, 3d, 4d, 5d, 6d, 7d, 8d, 9d, 10d]));
    }

    [Fact]
    public void WhatCannotBeExportedIsRejected()
    {
        var f = X.Compile<double>(X);
        foreach (var name in (string[])["", "1a", "class", "a.b", "record", "Evaluate", "a-b"])
        {
            Assert.Throws<ArgumentException>(() => f.ToCSharp(name));
        }

        Assert.Throws<ArgumentException>(() => f.ToCSharp("A", "a..b"));
        Assert.Throws<NotSupportedException>(() => X.Compile<decimal>(X).ToCSharp("A"));

        var user = F("twice", X).Compile<double>(EvaluationContext.Empty.WithFunction("twice", (v, _) => 2 * v)
            .WithNumericFunction<double>("twice", v => 2 * v), X);
        Assert.Contains("twice", Assert.Throws<NotSupportedException>(() => user.ToCSharp("A")).Message);

        // 1/(2^30 + 1) is 0 in Half, so only copysign(1, x) would remain; in double it is not
        var root = Pow(X, new Rational(1, (1 << 30) + 1));
        Assert.Throws<NotSupportedException>(() => root.Compile<Half>(X).ToCSharp("A"));
        Build(root.Compile<double>(X).ToCSharp("A"));

        var sum = Enumerable.Range(1, 6000).Aggregate(X, (e, k) => F("sin", e + k));
        Assert.Throws<NotSupportedException>(() => sum.Compile<double>(X).ToCSharp("A"));
    }

    private delegate void PlanarCall<T>(ReadOnlySpan<T> input, Span<T> output);

    private static TDelegate Method<TDelegate>(Assembly assembly, string type)
        where TDelegate : Delegate
        => assembly.GetType(type)!.GetMethod("Evaluate")!.CreateDelegate<TDelegate>();

    // the exported files have to compile on their own, without warnings, as C# 13
    private static Assembly Build(params string[] sources)
    {
        var parse = new CSharpParseOptions(LanguageVersion.CSharp13, DocumentationMode.Diagnose);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p => !Path.GetFileName(p).StartsWith("AxiomSharp", StringComparison.Ordinal))
            .Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create($"Exported{Guid.NewGuid():N}",
            sources.Select(s => CSharpSyntaxTree.ParseText(s, parse)), references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release,
                warningLevel: 9999));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.Empty(result.Diagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).Select(d => $"{d.GetMessage()} {d.Location.SourceTree?.GetText().Lines[d.Location.GetLineSpan().StartLinePosition.Line]}").Distinct().Take(8));
        return Assembly.Load(stream.ToArray());
    }

    // the same bits; a NaN only has to be a NaN
    private static void Same<T>(T expected, T actual, string message)
        where T : IBinaryFloatingPointIeee754<T>
    {
        if (T.IsNaN(expected))
        {
            Assert.True(T.IsNaN(actual), $"{message}: {expected} and {actual}");
            return;
        }

        Assert.True(expected == actual && T.IsNegative(expected) == T.IsNegative(actual), $"{message}: {expected:R} and {actual:R}");
    }
}
