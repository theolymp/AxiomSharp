using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class SumsOfSquaresTests
{
    private static int CountSquares(int n, int k)
    {
        // Independent route: convolution of the counts for one square.
        var one = new int[n + 1];
        for (var x = -n; x <= n; x++)
        {
            if (x * x <= n) { one[x * x]++; }
        }

        var acc = new int[n + 1];
        acc[0] = 1;
        for (var i = 0; i < k; i++)
        {
            var next = new int[n + 1];
            for (var a = 0; a <= n; a++)
            {
                for (var b = 0; a + b <= n; b++) { next[a + b] += acc[a] * one[b]; }
            }

            acc = next;
        }

        return acc[n];
    }

    [Fact]
    public void SquareCountsMatchEnumeration()
    {
        for (var n = 0; n <= 60; n++)
        {
            Assert.Equal(CountSquares(n, 2), (int)SumsOfSquares.R2(n));
            Assert.Equal(CountSquares(n, 4), (int)SumsOfSquares.R4(n));
            Assert.Equal(CountSquares(n, 8), (int)SumsOfSquares.R8(n));
        }

        Assert.Equal(BigInteger.Zero, SumsOfSquares.R2(-1));
    }

    [Fact]
    public void SquareRepresentationsExistExactlyWhenCountedOrAllowed()
    {
        for (var n = 0; n <= 600; n++)
        {
            var two = SumsOfSquares.TwoSquares(n);
            Assert.Equal(!SumsOfSquares.R2(n).IsZero, two is not null);
            if (two is { } t) { Assert.Equal(n, t.A * t.A + t.B * t.B); }

            var m = n;
            while (m > 0 && m % 4 == 0) { m /= 4; }
            var three = SumsOfSquares.ThreeSquares(n);
            Assert.Equal(m % 8 != 7, three is not null);
            if (three is { } h) { Assert.Equal(n, h.A * h.A + h.B * h.B + h.C * h.C); }

            var f = SumsOfSquares.FourSquares(n)!.Value;
            Assert.Equal(n, f.A * f.A + f.B * f.B + f.C * f.C + f.D * f.D);
        }

        Assert.Null(SumsOfSquares.FourSquares(-3));
    }

    [Fact]
    public void LargeNumbersAreRepresented()
    {
        var n = BigInteger.Pow(10, 60) + 12345;
        for (var i = 0; i < 4; i++)
        {
            var v = n + i;
            var f = SumsOfSquares.FourSquares(v)!.Value;
            Assert.Equal(v, f.A * f.A + f.B * f.B + f.C * f.C + f.D * f.D);
            if (SumsOfSquares.ThreeSquares(v) is { } t) { Assert.Equal(v, t.A * t.A + t.B * t.B + t.C * t.C); }
        }
    }
}
