using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;
using Xunit;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Tests;

public class CompiledRecursionTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression S = Expression.Variable("s");
    private static readonly Expression T2 = Expression.Variable("t");
    private static readonly Expression A = Expression.Variable("a");
    private static readonly Expression B = Expression.Variable("b");

    private static CompiledRecursion<double> LowPass()
        => CompiledRecursion.Create<double>([X], [(S, S + (A * (X - S)))], [S + (A * (X - S))], [(A, new Rational(1, 4))]);

    [Fact]
    public void OnePole_MatchesExactRecursion()
    {
        // oracle: the same recursion in exact arithmetic; all values here are dyadic and fit a double exactly
        var run = LowPass().Start();
        Rational s = 0;
        for (int n = 0; n < 20; n++)
        {
            s += new Rational(1, 4) * (1 - s);
            Assert.Equal(s.ToDouble(), run.Next(1));
        }

        run.Reset();
        Assert.Equal(0.25, run.Next(1));
    }

    [Fact]
    public void States_AreUpdatedTogether_AndInitialValuesApply()
    {
        // swapping two states needs both next values from the old states
        var swap = CompiledRecursion.Create<double>([], [(S, T2), (T2, S)], [S, T2], initial: [(S, 1), (T2, 2)]).Start();
        Span<double> y = stackalloc double[2];
        swap.Next([], y);
        Assert.Equal([1.0, 2], y.ToArray());
        swap.Next([], y);
        Assert.Equal([2.0, 1], y.ToArray());
    }

    [Fact]
    public void Difference_Fibonacci_AndDelayedInput()
    {
        var y = new SampleSequence("y");
        var fibonacci = CompiledRecursion.Difference<double>(y, y[1] + y[2], [], initial: [(y[1], 1)]).Start();
        Assert.Equal([1.0, 2, 3, 5, 8], Enumerable.Range(0, 5).Select(_ => fibonacci.Next()));

        // y_n = x_n + 2 x_{n-2} - y_{n-1} on the input 1, 2, 3, 4: 1, 2-1 = 1, 3+2-1 = 4, 4+4-4 = 4
        var x = new SampleSequence("u");
        var run = CompiledRecursion.Difference<double>(y, x[0] + (2 * x[2]) - y[1], [x]).Start();
        Assert.Equal([1.0, 1, 4, 4], new double[] { 1, 2, 3, 4 }.Select(v => run.Next(v)));
    }

    [Fact]
    public void Difference_ImplicitOrUnknownInitial_Throws()
    {
        var y = new SampleSequence("y");
        Assert.Throws<ArgumentException>(() => CompiledRecursion.Difference<double>(y, y[0] + y[1], []));
        Assert.Throws<ArgumentException>(() => CompiledRecursion.Difference<double>(y, y[1], [], initial: [(y[5], 1)]));
        Assert.Throws<ArgumentException>(() => CompiledRecursion.Create<double>([X], [], [X + A]));
    }

    [Fact]
    public void InterpreterAndCompiled_BlockAndSingle_SameBits()
    {
        Expression tanh = new FunctionExpression("tanh", S + (A * (X - S)));
        CompiledRecursion<T> Make<T>()
            where T : System.Numerics.INumber<T>
            => CompiledRecursion.Create<T>([X], [(S, tanh - (B * T2)), (T2, S)], [tanh], [(A, 0.3), (B, 0.1)]);

        Check(Make<double>(), Make<double>().KeepInterpreted());
        Check(Make<float>(), Make<float>().KeepInterpreted());
        Check(Make<Half>(), Make<Half>().KeepInterpreted());

        static void Check<T>(CompiledRecursion<T> compiled, CompiledRecursion<T> interpreted)
            where T : System.Numerics.INumber<T>
        {
            var input = Enumerable.Range(0, 300).Select(i => T.CreateSaturating(Math.Sin(i * 0.7) * 3)).ToArray();
            var single = compiled.Start();
            var expected = input.Select(single.Next).ToArray();
            var other = interpreted.Start();
            Assert.Equal(expected, input.Select(other.Next).ToArray());
            var block = (T[])input.Clone();
            var third = compiled.Start();
            third.Process(block.AsSpan(0, 17), block.AsSpan(0, 17)); // in place, in two parts
            third.Process(block.AsSpan(17), block.AsSpan(17));
            Assert.Equal(expected, block);
        }
    }

    [Fact]
    public void Planar_SeveralInputsAndOutputs()
    {
        var u = Expression.Variable("u");
        var sum = CompiledRecursion.Create<double>([X, u], [(S, S + X + u)], [S + X + u, X - u]).Start();
        double[] inputs = [1, 2, 3, 10, 20, 30];
        var outputs = new double[6];
        sum.ProcessPlanar(inputs, outputs, 3, 3);
        Assert.Equal([11.0, 33, 66, -9, -18, -27], outputs);
        Assert.Throws<InvalidOperationException>(() => sum.Next(1));
        Assert.Throws<InvalidOperationException>(() => sum.Process([1], new double[1]));
    }

    [Theory]
    [InlineData(1022)]
    [InlineData(1023)]
    public void SubnormalStates_AreZero(int exponent)
    {
        // s_{n+1} = s_n / 2 from 2^-1020: 2^-1022 is the smallest normal number, everything below is cleared
        var run = CompiledRecursion.Create<double>([], [(S, S / 2)], [S], initial: [(S, Rational.One / Rational.Pow(2, 1020))]).Start();
        double last = 0;
        for (int n = 0; n <= exponent - 1020; n++)
        {
            last = run.Next();
        }

        Assert.Equal(exponent == 1022 ? Math.ScaleB(1, -1022) : 0.0, last);
    }

    [Fact]
    public void NonFiniteState_StaysUntilReset()
    {
        var run = LowPass().Start();
        run.Next(double.NaN);
        Assert.True(double.IsNaN(run.Next(1)));
        run.Reset();
        Assert.Equal(0.25, run.Next(1));
    }

    [Fact]
    public void Set_ChangesFollowingSamples()
    {
        var run = CompiledRecursion.Create<double>([X], [], [(A * X) + B], [(A, 1), (B, 0)]).Start();
        Assert.Equal(3.0, run.Next(3));
        run.Set((A, 2), (B, 1));
        Assert.Equal(7.0, run.Next(3));
        run.Set(A, 10);
        run.Set("b", -1);
        Assert.Equal(29.0, run.Next(3));
        Assert.Throws<ArgumentException>(() => run.Set(X, 1));
    }

    [Fact]
    public async Task ConcurrentSet_PairsAreNeverMixed()
    {
        // a and b are always set to (k, -k), so every sample must give exactly zero
        var run = CompiledRecursion.Create<double>([X], [], [(A * X) + (B * X)], [(A, 0), (B, 0)]).Start();
        using var stop = new CancellationTokenSource();
        var setters = Enumerable.Range(0, 2).Select(t => Task.Run(() =>
        {
            for (int k = t; !stop.IsCancellationRequested; k++)
            {
                run.Set((A, k & 1023), (B, -(k & 1023)));
            }
        })).ToArray();
        var block = new double[64];
        var input = new double[64];
        Array.Fill(input, 1);
        for (int i = 0; i < 20_000; i++)
        {
            Assert.Equal(0.0, run.Next(1));
            run.Process(input, block);
            Assert.All(block, v => Assert.Equal(0.0, v));
        }

        await stop.CancelAsync();
        await Task.WhenAll(setters);
    }

    [Fact]
    public void NextAndProcess_DoNotAllocate()
    {
        var run = LowPass().Start();
        var block = new double[64];
        run.Set(A, 0.5);
        double sum = 0;
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                sum += run.Next(i);
                run.Process(block, block);
            }
        }));
        Assert.True(double.IsFinite(sum));
    }
}
