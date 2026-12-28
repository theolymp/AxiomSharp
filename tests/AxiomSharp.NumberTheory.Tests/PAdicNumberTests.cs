using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class PAdicNumberTests
{
    [Fact]
    public void PAdicArithmeticAndRoots()
    {
        foreach (var p in new[] { 2, 3, 5, 7 })
        {
            var x = new Rational(75, 14);
            var y = new Rational(-8, 27);
            var a = PAdicNumber.Of(x, p, 15);
            var b = PAdicNumber.Of(y, p, 15);
            Assert.True((a + b).Agrees(PAdicNumber.Of(x + y, p, 30)));
            Assert.True((a * b).Agrees(PAdicNumber.Of(x * y, p, 30)));
            Assert.True((a / b).Agrees(PAdicNumber.Of(x / y, p, 30)));
            Assert.True((a - a).IsZeroToPrecision);
            for (var n = 1; n <= 40; n++)
            {
                var square = PAdicNumber.Of(n, p, 15);
                var root = square.Sqrt();
                Assert.Equal(PAdicNumber.IsSquare(n, p), root is not null);
                if (root is not null) { Assert.True((root * root).Agrees(square)); }
            }
        }

        // x^2 + 1 has two roots in Q_5 and none in Q_3; (x - 1)^2 (x - 1/5)(x^2 - 17) over Q_2 has 1, 1/5 and +-sqrt 17.
        Assert.Equal(2, PAdicNumber.Roots([1, 0, 1], 5).Count);
        Assert.Empty(PAdicNumber.Roots([1, 0, 1], 3));
        Rational[] f = [1, 1];
        foreach (var factor in new[] { new Rational[] { -1, 1 }, [-1, 1], [new Rational(-1, 5), 1], [-17, 0, 1] })
        {
            var next = new Rational[f.Length + factor.Length - 1];
            Array.Fill(next, Rational.Zero);
            for (var i = 0; i < f.Length; i++)
            {
                for (var j = 0; j < factor.Length; j++) { next[i + j] += f[i] * factor[j]; }
            }

            f = next;
        }

        // The extra factor x + 1 adds the root -1.
        var two = PAdicNumber.Roots(f, 2, 20);
        Assert.Equal(5, two.Count);
        var seventeen = PAdicNumber.Of(17, 2, 40).Sqrt()!;
        foreach (var expected in new[] { PAdicNumber.Of(1, 2, 20), PAdicNumber.Of(-1, 2, 20), PAdicNumber.Of(new Rational(1, 5), 2, 20), seventeen, -seventeen })
        {
            Assert.Single(two, r => r.Agrees(expected));
        }
        var five = PAdicNumber.Roots([-1, 5], 5, 10);
        Assert.True(Assert.Single(five).Agrees(PAdicNumber.Of(new Rational(1, 5), 5, 10)));
        Assert.Equal(-1, five[0].Valuation);
        Assert.True(Assert.Single(PAdicNumber.Roots([0, 1], 7)).IsZeroToPrecision);
    }

    [Fact]
    public void HilbertSymbolsSatisfyTheProductFormula()
    {
        for (var a = -15; a <= 15; a++)
        {
            for (var b = -15; b <= 15; b++)
            {
                if (a == 0 || b == 0) { continue; }
                var product = TernaryForms.HilbertSymbolAtInfinity(a, b);
                foreach (var p in new[] { 2, 3, 5, 7, 11, 13 }) { product *= TernaryForms.HilbertSymbol(a, b, p); }
                Assert.Equal(1, product);
            }
        }
    }

    [Fact]
    public void TernaryEquationsMatchSearch()
    {
        for (var a = -7; a <= 12; a++)
        {
            for (var b = -7; b <= 12; b++)
            {
                for (var c = 1; c <= 14; c++)
                {
                    var s = TernaryForms.Solve(a, b, c);
                    if (s is { } v)
                    {
                        Assert.False(v.X.IsZero && v.Y.IsZero && v.Z.IsZero);
                        Assert.Equal(a * v.X * v.X + b * v.Y * v.Y, c * v.Z * v.Z);
                        continue;
                    }

                    for (var x = 0; x <= 12; x++)
                    {
                        for (var y = 0; y <= 12; y++)
                        {
                            for (var z = 0; z <= 12; z++)
                            {
                                Assert.False((x, y, z) != (0, 0, 0) && a * x * x + b * y * y == c * z * z, $"{a},{b},{c}: ({x},{y},{z})");
                            }
                        }
                    }
                }
            }
        }

        var large = TernaryForms.Solve(1009, 1013, new Rational(2022))!.Value;
        Assert.Equal(1009 * large.X * large.X + 1013 * large.Y * large.Y, 2022 * large.Z * large.Z);
    }

    [Fact]
    public void RootsCongruentModuloALargePrimeAreSeparatedQuickly()
    {
        const int p = 99991;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var roots = PAdicNumber.Roots([-(Rational)p * p, 0, 1], p, 10);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"{clock.Elapsed}");
        Assert.Equal(2, roots.Count);
        Assert.Contains(roots, r => r.Agrees(PAdicNumber.Of(p, p, 10)));
        Assert.Contains(roots, r => r.Agrees(PAdicNumber.Of(-p, p, 10)));

        // Deeper clusters: 1, 1 + p^3 and 1 + 2 p^3.
        Rational q = new Rational(BigInteger.Pow(101, 3)), a = 1, b = 1 + q, c = 1 + 2 * q;
        var cluster = PAdicNumber.Roots([-a * b * c, a * b + a * c + b * c, -(a + b + c), 1], 101, 12);
        Assert.Equal(3, cluster.Count);
        foreach (var x in new[] { a, b, c }) { Assert.Contains(cluster, r => r.Agrees(PAdicNumber.Of(x, 101, 12))); }
    }

    [Fact]
    public void SquaresAgreeWithResiduesModuloPrimePowers()
    {
        foreach (var p in new[] { 2, 3, 5, 7 })
        {
            for (var n = 1; n <= 200; n++)
            {
                var v = 0;
                for (var m = n; m % p == 0; m /= p) { v++; }
                var modulus = (long)Math.Pow(p, v + 3);
                var square = false;
                for (long x = 0; x < modulus && !square; x++) { square = x * x % modulus == n % modulus; }
                Assert.True(square == PAdicNumber.IsSquare(n, p), $"{n} in Q_{p}");
                var root = PAdicNumber.Of(n, p, 12).Sqrt();
                Assert.Equal(square, root is not null);
                if (root is not null) { Assert.True((root * root).Agrees(PAdicNumber.Of(n, p, 12))); }
            }
        }
    }
}
