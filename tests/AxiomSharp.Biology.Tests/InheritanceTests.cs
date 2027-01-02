using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Biology.Tests;

public class InheritanceTests
{
    private static Rational V(Expression e) => ((ConstantExpression)e.Simplify()).Value;

    private static Rational R(int n, int d = 1) => new(n, d);

    [Fact]
    public void CrossesAgreeWithEnumerationOfAllGametes()
    {
        var genes = new[] { Gene.Simple("seed", "Y", "y"), Gene.Simple("shape", "R", "r"), Gene.Simple("height", "T", "t") };
        var mother = genes.Select(g => GenePair.Of(g.Dominant, g.Recessive)).ToArray();
        var father = new[] { mother[0], GenePair.Of(genes[1].Recessive, genes[1].Recessive), mother[2] };
        var cross = Cross.Of(Parent.Of(mother), Parent.Of(father));
        var counts = new Dictionary<string, int>();
        for (var m = 0; m < 8; m++)
        {
            for (var f = 0; f < 8; f++)
            {
                var shown = string.Join(" ", Enumerable.Range(0, 3).Select(i =>
                {
                    var a = (m >> i & 1) == 0 ? mother[i].First : mother[i].Second;
                    var b = (f >> i & 1) == 0 ? father[i].First : father[i].Second;
                    return a == genes[i].Dominant || b == genes[i].Dominant ? genes[i].Dominant.Symbol : genes[i].Recessive.Symbol;
                }));
                counts[shown] = counts.GetValueOrDefault(shown) + 1;
            }
        }

        Assert.Equal(counts.Count, cross.Phenotypes.Count);
        foreach (var (trait, p) in cross.Phenotypes)
        {
            Assert.Equal(new Rational(counts[trait.ToString()], 64), V(p));
        }

        Assert.StartsWith("<svg", Cross.PunnettSvg(Parent.Of(mother), Parent.Of(father)));
    }

    [Fact]
    public void XLinkedCrossAndChiSquare()
    {
        var gene = Gene.Simple("vision", "B", "b");
        var (normal, affected) = (gene.Dominant, gene.Recessive);
        var cross = XLinkedCross.Of(GenePair.Of(normal, affected), normal);
        Assert.Equal(R(1), cross.Children.Aggregate(R(0), (s, c) => s + V(c.Probability)));
        var recessive = GenePair.Of(affected, affected).Trait;
        Assert.Equal(R(1, 4), V(cross.Phenotype(Sex.Male, recessive)));
        Assert.Equal(R(0), V(cross.Phenotype(Sex.Female, recessive)));

        var pea = Gene.Simple("seed", "Y", "y");
        var hetero = GenePair.Of(pea.Dominant, pea.Recessive);
        var f2 = Cross.Of(Parent.Of(hetero), Parent.Of(hetero));
        var yellow = GenePair.Of(pea.Dominant, pea.Dominant);
        var green = GenePair.Of(pea.Recessive, pea.Recessive);
        var result = f2.ChiSquare(([yellow], 80), ([green], 20));
        // (80-75)^2/75 + (20-25)^2/25 = 4/3
        Assert.Equal(R(4, 3), V(result.TestStatistic));
        Assert.Equal(1, result.DegreesOfFreedom);
        Assert.Throws<ArgumentException>(() => f2.ChiSquare(([yellow], 1), ([hetero], 2)));
    }

    [Fact]
    public void PedigreeProbabilities()
    {
        var gene = Gene.Simple("trait", "A", "a");
        var (a, b) = (gene.Dominant, gene.Recessive);
        var family = new Pedigree();
        var mother = family.Add("mother");
        var father = family.Add("father");
        var sick = family.Add("sick", mother, father);
        var healthy = family.Add("healthy", mother, father);
        var recessive = GenePair.Of(b, b).Trait;
        var dominant = GenePair.Of(a, a).Trait;
        var analysis = new PedigreeAnalysis(Linkage.Autosomal, (a, R(99, 100)), (b, R(1, 100)))
            .Observe(mother, dominant).Observe(father, dominant).Observe(sick, recessive);
        Assert.Equal(R(1), analysis.Probability(mother, GenePair.Of(a, b)));
        Assert.Equal(R(1, 4), analysis.Probability(healthy, recessive));
        analysis.Observe(healthy, dominant);
        Assert.Equal(R(2, 3), analysis.Probability(healthy, GenePair.Of(a, b)));

        // X-linked: the son of a carrier, with an affected brother of the mother
        var x = new Pedigree();
        var grandmother = x.Add("grandmother");
        var grandfather = x.Add("grandfather");
        var uncle = x.Add("uncle", grandmother, grandfather);
        var daughter = x.Add("daughter", grandmother, grandfather);
        var husband = x.Add("husband");
        var son = x.Add("son", daughter, husband);
        var linked = new PedigreeAnalysis(Linkage.XLinked, (a, R(999_999, 1_000_000)), (b, R(1, 1_000_000)))
            .IsOfSex(uncle, Sex.Male).IsOfSex(daughter, Sex.Female).IsOfSex(son, Sex.Male)
            .Observe(uncle, recessive).Observe(grandfather, dominant).Observe(husband, dominant).Observe(grandmother, dominant);
        Assert.Equal(R(1, 4), linked.Probability(son, recessive));
        Assert.Throws<InvalidOperationException>(() => new PedigreeAnalysis(Linkage.XLinked, (a, R(1, 2)), (b, R(1, 2))).Probability(uncle, recessive));
        Assert.Throws<ArgumentException>(() => new PedigreeAnalysis(Linkage.Autosomal, (a, R(1, 2))));
    }
}
