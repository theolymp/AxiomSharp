using System.Numerics;
using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

public class BddTests
{
    private static readonly BooleanVariable A = new("a"), B = new("b"), C = new("c"), D = new("d");

    private static IEnumerable<Dictionary<string, bool>> Assignments(params BooleanVariable[] variables) =>
        Enumerable.Range(0, 1 << variables.Length).Select(m => variables.Select((v, i) => (v.Name, Value: (m >> i & 1) == 1))
            .ToDictionary(p => p.Name, p => p.Value));

    [Fact]
    public void AgreesWithTheTruthTable()
    {
        BooleanExpression formula = (A & B) | (!C ^ D) | (A & !D);
        var bdd = Bdd.Of(formula);
        var all = Assignments(A, B, C, D).ToList();

        foreach (var values in all)
        {
            bdd.Evaluate(values).Should().Be(formula.Evaluate(values));
            bdd.ToExpression().Evaluate(values).Should().Be(formula.Evaluate(values));
        }

        bdd.CountModels().Should().Be(all.Count(formula.Evaluate));
        (!bdd).CountModels().Should().Be(16 - bdd.CountModels());
        var model = bdd.AnyModel()!;
        bdd.Evaluate([.. model.Value]).Should().BeTrue();
        bdd.Restrict(A.Is(true)).IsTrue.Should().BeFalse();
        bdd.Exists(A).Should().Be(bdd.Restrict(A.Is(true)) | bdd.Restrict(A.Is(false)));
        bdd.ForAll(A).Should().Be(bdd.Restrict(A.Is(true)) & bdd.Restrict(A.Is(false)));
    }

    [Fact]
    public void EqualFunctionsAreEqualDiagrams()
    {
        var space = new BddSpace(A, B, C);
        space.Of(!(A & B)).Should().Be(space.Of(!A | !B));
        space.Of((A | !A) & C).Should().Be(space.Of(C));
        Bdd.Of(A ^ B).Should().Be(Bdd.Of((B & !A) | (A & !B)));
        space.Of(A).Implies(space.Of(A | B)).IsTrue.Should().BeTrue();
        space.Of(!(A & B)).Difference(space.Of(!A | !B)).Should().BeNull();
        space.Of(A & B).Difference(space.Of(A)).Should().NotBeNull();
    }

    [Fact]
    public void TheOrderDecidesTheSizeAndSiftingFindsAGoodOne()
    {
        var x = Enumerable.Range(0, 4).Select(i => new BooleanVariable($"x{i}")).ToArray();
        var y = Enumerable.Range(0, 4).Select(i => new BooleanVariable($"y{i}")).ToArray();
        BooleanExpression formula = (x[0] & y[0]) | (x[1] & y[1]) | (x[2] & y[2]) | (x[3] & y[3]);

        var bad = new BddSpace([.. x, .. y]).Of(formula);
        var good = bad.InOrder(x[0], y[0], x[1], y[1], x[2], y[2], x[3], y[3]);

        // pairs next to each other need one node per variable, all x first 2^5 - 2 = 30; both plus the two terminals
        good.NodeCount.Should().Be(10);
        bad.NodeCount.Should().Be(32);
        bad.Sifted().NodeCount.Should().Be(10);
        bad.Sifted().Should().Be(good);

        // 4^4 - 3^4 assignments have at least one pair of ones
        good.CountModels().Should().Be(new BigInteger(175));
    }

    [Fact]
    public void CountsBeyondSixtyFourBits()
    {
        var x = Enumerable.Range(0, 100).Select(i => new BooleanVariable($"v{i}")).ToArray();
        var formula = x.Skip(1).Aggregate((BooleanExpression)x[0], (f, v) => f | v);

        Bdd.Of(formula).CountModels().Should().Be(BigInteger.Pow(2, 100) - 1);
    }

    [Fact]
    public void MisuseThrows()
    {
        var mixed = () => Bdd.Of(A) & Bdd.Of(B);
        mixed.Should().Throw<InvalidOperationException>();
        var unknown = () => new BddSpace(A).Of(B);
        unknown.Should().Throw<ArgumentException>().WithMessage("*b*");
        Bdd.Of(A & B).ToSvg().Should().StartWith("<svg");
    }
}
