using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class LatticeReductionTests
{
    private static Rational Dot(Rational[] a, Rational[] b) => a.Zip(b).Aggregate(Rational.Zero, (s, p) => s + p.First * p.Second);

    private static Rational Determinant(Rational[][] m)
    {
        var det = Rational.One;
        var n = m.Length;
        for (var c = 0; c < n; c++)
        {
            var pivot = Array.FindIndex(m, c, row => !row[c].IsZero);
            if (pivot < 0) { return Rational.Zero; }
            if (pivot != c) { (m[c], m[pivot]) = (m[pivot], m[c]); det = -det; }
            det *= m[c][c];
            for (var r = c + 1; r < n; r++)
            {
                var factor = m[r][c] / m[c][c];
                for (var k = c; k < n; k++) { m[r][k] -= factor * m[c][k]; }
            }
        }

        return det;
    }

    [Fact]
    public void LllSatisfiesItsDefinition()
    {
        var random = new Random(7);
        for (var trial = 0; trial < 60; trial++)
        {
            var n = 2 + trial % 4;
            var basis = Enumerable.Range(0, n).Select(_ => Enumerable.Range(0, n).Select(_ => new Rational(random.Next(-200, 200), trial % 3 + 1)).ToArray()).ToArray();
            ReducedLattice reduced;
            try { reduced = LatticeReduction.Lll(basis); }
            catch (ArgumentException) { continue; }

            // Same lattice: reduced = U * input with |det U| = 1.
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    var sum = Rational.Zero;
                    for (var k = 0; k < n; k++) { sum += new Rational(reduced.Transform[i][k]) * basis[k][j]; }
                    Assert.Equal(reduced.Basis[i][j], sum);
                }
            }

            var u = reduced.Transform.Select(r => r.Select(x => new Rational(x)).ToArray()).ToArray();
            Assert.Equal(Rational.One, Rational.Abs(Determinant(u)));

            // Gram-Schmidt in exact arithmetic.
            var star = new Rational[n][];
            var mu = new Rational[n, n];
            for (var i = 0; i < n; i++)
            {
                star[i] = reduced.Basis[i].ToArray();
                for (var j = 0; j < i; j++)
                {
                    mu[i, j] = Dot([.. reduced.Basis[i]], star[j]) / Dot(star[j], star[j]);
                    for (var k = 0; k < n; k++) { star[i][k] -= mu[i, j] * star[j][k]; }
                    Assert.True(Rational.Abs(mu[i, j]) <= new Rational(1, 2));
                }

                if (i > 0) { Assert.True(Dot(star[i], star[i]) >= (new Rational(3, 4) - mu[i, i - 1] * mu[i, i - 1]) * Dot(star[i - 1], star[i - 1])); }
            }
        }
    }

    [Fact]
    public void IntegerRelations()
    {
        // v = (1, 1/3, 4/3): 1 + v2 - v3 = 0 exactly.
        var exact = LatticeReduction.FindIntegerRelation([1, new Rational(1, 3), new Rational(4, 3)], 12)!;
        Assert.True(exact.IsExact);
        // sqrt2 to 30 digits: 1, x, x^2 satisfy x^2 - 2 = 0 only approximately.
        var root = Rational.Parse("14142135623730950488016887242096980785697/10000000000000000000000000000000000000000");
        var candidate = LatticeReduction.FindIntegerRelation([1, root, root * root], 30)!;
        Assert.False(candidate.IsExact);
        Assert.Equal(BigInteger.Zero, candidate.Coefficients[1]);
        Assert.Equal(-2 * candidate.Coefficients[2], candidate.Coefficients[0]);
        Assert.Null(LatticeReduction.FindIntegerRelation([1, root], 30, 1000));
    }
}
