using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Comb = AxiomSharp.Combinatorics.Combinatorics;

namespace AxiomSharp.Combinatorics.Tests;

/// <summary>Regression tests for formerly wrong behaviour; reference values are derived by hand.</summary>
public class DiscreteRegressionTests
{
    [Fact]
    public void InclusionExclusion_UsesFirstSetOfEverySubset()
    {
        // |{1,2,3} ∪ {3,4} ∪ {3,5}| = 3 + 2 + 2 - 1 - 1 - 1 + 1 = 5
        var sets = new ISet<int>[] { new HashSet<int> { 1, 2, 3 }, new HashSet<int> { 3, 4 }, new HashSet<int> { 3, 5 } };
        Assert.Equal(5, DiscreteStructures.InclusionExclusionUnion(sets));
    }

    [Fact]
    public void InclusionExclusion_AgreesWithUnionOnRandomSets()
    {
        var rng = new Random(7);
        for (int trial = 0; trial < 50; trial++)
        {
            var sets = Enumerable.Range(0, rng.Next(1, 6))
                .Select(_ => (ISet<int>)new HashSet<int>(Enumerable.Range(0, rng.Next(0, 8)).Select(_ => rng.Next(10))))
                .ToArray();
            var union = new HashSet<int>();
            foreach (var s in sets)
            {
                union.UnionWith(s);
            }

            Assert.Equal(union.Count, DiscreteStructures.InclusionExclusionUnion(sets));
        }
    }

    [Fact]
    public void PascalsTriangle_ExpandsBeyondConstructorRows()
    {
        var t = new PascalsTriangle(3);
        Assert.Equal(new BigInteger[] { 1, 5, 10, 10, 5, 1 }, t.GetRow(5));
        Assert.Equal(Comb.BinomialCoefficient(30, 12), t.GetBinomialCoefficient(30, 12));
        Assert.Equal(new BigInteger[] { 1, 2, 1 }, t.GetRow(2));
    }

    [Fact]
    public void PascalsTriangle_RecordsOneStepPerRow()
    {
        var s = Steps.Capture(() => new PascalsTriangle(4).GetRow(3));
        Assert.Equal(4, s.Steps.Count);
    }

    [Fact]
    public void EmptySelectionsCountOnce()
    {
        Assert.Equal(1, Combinations.WithRepetition(0, 0));
        Assert.Equal(1, Variations.WithRepetition(0, 0));
        Assert.Equal(0, Combinations.WithRepetition(0, 2));
        Assert.Equal(1, Comb.StirlingSecondKind(0, 0));
        Assert.Equal(0, Comb.StirlingSecondKind(3, 0));
    }

    [Fact]
    public void Multinomial_RejectsNegativeParts()
    {
        Assert.Throws<ArgumentException>(() => Comb.MultinomialCoefficient(3, 5, -2));
        Assert.Throws<ArgumentException>(() => DiscreteStructures.MultinomialCoefficient(3, 5, -2));
    }

    [Fact]
    public void Derangements_MatchCountAndHaveNoFixedPoint()
    {
        for (int n = 0; n <= 7; n++)
        {
            var d = DiscreteStructures.GenerateDerangements(n);
            Assert.Equal((int)DiscreteStructures.DerangementCount(n), d.Count);
            Assert.All(d, p => Assert.DoesNotContain(true, p.Select((v, i) => v == i + 1)));
        }
    }

    [Fact]
    public void DistinctPermutations_OfMultiset()
    {
        var perms = Permutations.GenerateDistinct("aabc").Select(p => string.Concat(p)).ToList();
        Assert.Equal((int)Permutations.WithRepetition(2, 1, 1), perms.Count); // 4!/(2!1!1!) = 12
        Assert.Equal(perms.Count, perms.Distinct().Count());
        Assert.Equal("aabc", perms[0]);
    }

    [Fact]
    public void SeriesCoefficients_OfRationalFunctions()
    {
        // x / (1 - x - x^2) generates the Fibonacci numbers 0, 1, 1, 2, 3, 5, 8
        var fib = DiscreteStructures.ExtractCoefficients(
            [Rational.Zero, Rational.One], [Rational.One, new Rational(-1), new Rational(-1)], 7);
        Assert.Equal(new BigInteger[] { 0, 1, 1, 2, 3, 5, 8 }, fib);

        // 1/(1-x)^3 has coefficients C(n+2, 2)
        var tri = DiscreteStructures.ExtractCoefficients(
            [Rational.One], [Rational.One, new Rational(-3), new Rational(3), new Rational(-1)], 6);
        Assert.Equal(new BigInteger[] { 1, 3, 6, 10, 15, 21 }, tri);

        // 1/(2 - x) = 1/2 + x/4 + x^2/8 + ...
        var half = DiscreteStructures.SeriesCoefficients([Rational.One], [new Rational(2), new Rational(-1)], 3);
        Assert.Equal(new[] { new Rational(1, 2), new Rational(1, 4), new Rational(1, 8) }, half);
        Assert.Throws<InvalidOperationException>(() =>
            DiscreteStructures.ExtractCoefficients([Rational.One], [new Rational(2), new Rational(-1)], 2));
    }
}
