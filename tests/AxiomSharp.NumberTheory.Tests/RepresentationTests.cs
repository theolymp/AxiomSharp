using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class RepresentationTests
{
    [Fact]
    public void SequencesAndFrobenius()
    {
        for (var n = 1; n <= 12; n++)
        {
            var brute = Enumerable.Range(1, n).SelectMany(q => Enumerable.Range(0, q + 1).Select(p => new Rational(p, q))).Distinct().Order().ToList();
            Assert.Equal(brute, Representations.FareySequence(n));
        }

        Assert.Equal("LRRL", Representations.SternBrocotPath(new Rational(5, 7)));
        for (var p = 1; p <= 30; p++)
        {
            for (var q = 1; q <= 30; q++)
            {
                var x = new Rational(p, q);
                Assert.Equal(x, Representations.FromSternBrocotPath(Representations.SternBrocotPath(x)));
                var d = Representations.EgyptianFraction(new Rational(p % (q + 1), q));
                Assert.Equal(new Rational(p % (q + 1), q), d.Aggregate(Rational.Zero, (s, k) => s + new Rational(1, k)));
                Assert.Equal(d.Count, d.Distinct().Count());
            }
        }

        Assert.Equal([89, 8, 3], Representations.Zeckendorf(100).Select(v => (int)v));
        Assert.Empty(Representations.Zeckendorf(0));
        Assert.Equal((BigInteger)43, Representations.FrobeniusNumber(6, 9, 20));
        Assert.Equal((BigInteger)(-1), Representations.FrobeniusNumber(1, 5));
        Assert.Null(Representations.FrobeniusNumber(4, 6));
        var random = new Random(3);
        for (var trial = 0; trial < 200; trial++)
        {
            var coins = Enumerable.Range(0, 3).Select(_ => (BigInteger)random.Next(2, 25)).ToArray();
            if (Representations.FrobeniusNumber(coins) is not { } largest) { continue; }
            var can = new bool[1200];
            can[0] = true;
            for (var v = 1; v < can.Length; v++) { can[v] = coins.Any(c => v >= c && can[v - (int)c]); }
            Assert.Equal((int)largest, Array.LastIndexOf(can, false));
        }
    }

    [Fact]
    public void EgyptianFractionsOfTheWholeDocumentedRange()
    {
        for (var x = 1; x <= 4; x++)
        {
            var d = Representations.EgyptianFraction(x);
            Assert.Equal((Rational)x, d.Aggregate(Rational.Zero, (s, k) => s + new Rational(1, k)));
        }

        // The greedy denominators of 5 already exceed any practical size, so the range ends at 4.
        Assert.Throws<ArgumentOutOfRangeException>(() => Representations.EgyptianFraction(5));
    }
}
