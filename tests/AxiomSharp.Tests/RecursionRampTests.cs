using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Tests;

public class RecursionRampTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression G = Expression.Variable("g");
    private static readonly Expression H = Expression.Variable("h");
    private static readonly Expression S = Expression.Variable("s");

    // y = g x + h, with an unused state so that it is a recursion
    private static RunningRecursion<T> Gain<T>(bool interpreted = false)
        where T : System.Numerics.INumber<T>
    {
        var program = CompiledRecursion.Create<T>([X], [(S, S)], [(G * X) + H], [(G, 1), (H, 0)]);
        return (interpreted ? program.KeepInterpreted() : program).Start();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheValueMovesLinearlyAndEndsExactly(bool interpreted)
    {
        var f = Gain<double>(interpreted);
        Assert.Equal(1, f.Next(1));
        f.Ramp(G, 3, 4);
        // 1 + k (3 - 1) / 4 for k = 1..4, then constant
        double[] y = [f.Next(1), f.Next(1), f.Next(1), f.Next(1), f.Next(1)];
        Assert.Equal([1.5, 2, 2.5, 3, 3], y);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(16)]
    [InlineData(200)]
    public void TheBlockSizeDoesNotChangeARamp(int block)
    {
        var one = Gain<float>();
        var other = Gain<float>();
        one.Ramp(G, 0.1f, 77);
        other.Ramp("g", 0.1f, 77);
        var x = new float[200];
        Array.Fill(x, 1f);
        var expected = x.Select(v => one.Next(v)).ToArray();
        var actual = new float[x.Length];
        for (int i = 0; i < x.Length; i += block)
        {
            int n = Math.Min(block, x.Length - i);
            other.Process(x.AsSpan(i, n), actual.AsSpan(i, n));
        }

        Assert.Equal(expected, actual);
        Assert.Equal(0.1f, actual[^1]);
    }

    [Fact]
    public void ANewChangeStartsFromTheValueInUseAndOthersKeepRunning()
    {
        var f = Gain<double>();
        f.Ramp(G, 5, 4);
        Assert.Equal(2, f.Next(1));
        Assert.Equal(3, f.Next(1));
        f.Set(H, 100);                                     // the ramp of g goes on
        Assert.Equal(104, f.Next(1));
        f.Ramp(G, 0, 2);                                   // from 4 towards 0
        Assert.Equal(102, f.Next(1));
        Assert.Equal(100, f.Next(1));
        f.Ramp(10, (G, 10), (H, 0));
        Assert.Equal(1 + 90, f.Next(1));
        f.Set(G, 7);                                       // ends the ramp of g only
        Assert.Equal(7 + 80, f.Next(1));
        f.Ramp(G, 9, 0);
        Assert.Equal(9 + 70, f.Next(1));
    }

    [Fact]
    public void ResetJumpsToTheEndOfARunningRampAndKeepsAnUnseenOne()
    {
        var f = Gain<double>();
        f.Ramp(G, 5, 4);
        f.Next(1);
        f.Reset();
        Assert.Equal(5, f.Next(1));
        f.Ramp(G, 1, 2);
        f.Reset();
        Assert.Equal(3, f.Next(1));
    }

    [Fact]
    public void HostileArguments()
    {
        var f = Gain<double>();
        Assert.Throws<ArgumentException>(() => f.Ramp(G, double.NaN, 4));
        Assert.Throws<ArgumentException>(() => f.Ramp(4, (G, double.PositiveInfinity)));
        Assert.Throws<ArgumentOutOfRangeException>(() => f.Ramp(G, 1, -1));
        Assert.Throws<ArgumentException>(() => f.Ramp("q", 1, 1));
        f.Set(G, double.PositiveInfinity);
        f.Next(1);
        f.Ramp(G, 2, 100);                                 // no ramp from infinity
        Assert.Equal(2, f.Next(1));
        f.Set(G, double.MaxValue);
        f.Next(0);
        f.Ramp(G, -double.MaxValue, 2);
        Assert.Equal(0, f.Next(1));
    }

    [Fact]
    public void RampingAllocatesNothingOnTheProcessingSide()
    {
        var f = Gain<float>();
        var x = new float[64];
        f.Process(x, x);
        f.Ramp(G, 2, 100_000); // longer than all measurements together
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 100; i++)
            {
                f.Process(x, x);
            }
        }));
    }
}
