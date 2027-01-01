using Xunit;

namespace AxiomSharp.Biology.Tests;

public class HeredityTests
{
    private static readonly Gene A = Gene.Simple("a", "A", "a");
    private static readonly Gene B = Gene.Simple("b", "B", "b");

    private static Expression C(int n, int d) => Expression.Constant(new Rational(n, d));

    [Fact]
    public void DihybridCross()
    {
        var parent = Parent.Of(GenePair.Of(A.Dominant, A.Recessive), GenePair.Of(B.Dominant, B.Recessive));
        var cross = Cross.Of(parent, parent);
        // 9 : 3 : 3 : 1 of the 16 combinations of gametes.
        Assert.Equal(C(9, 16), cross.Phenotype(GenePair.Of(A.Dominant, A.Dominant), GenePair.Of(B.Dominant, B.Dominant)));
        Assert.Equal(C(3, 16), cross.Phenotype(GenePair.Of(A.Dominant, A.Dominant), GenePair.Of(B.Recessive, B.Recessive)));
        Assert.Equal(C(3, 16), cross.Phenotype(GenePair.Of(A.Recessive, A.Recessive), GenePair.Of(B.Dominant, B.Dominant)));
        Assert.Equal(C(1, 16), cross.Phenotype(GenePair.Of(A.Recessive, A.Recessive), GenePair.Of(B.Recessive, B.Recessive)));
        Assert.Equal(9, cross.Genotypes.Count);
    }

    [Fact]
    public void LinkedGenesInCoupling()
    {
        var r = Expression.Variable("r");
        var parent = Parent.Linked((A.Dominant, B.Dominant), (A.Recessive, B.Recessive), r);
        var cross = Cross.Of(parent, parent);
        var recessive = cross.Phenotype(GenePair.Of(A.Recessive, A.Recessive), GenePair.Of(B.Recessive, B.Recessive));
        var both = cross.Phenotype(GenePair.Of(A.Dominant, A.Dominant), GenePair.Of(B.Dominant, B.Dominant));
        // aabb needs the gamete ab, (1 - r)/2, twice; the double dominant share is 1/2 more than that.
        foreach (var value in new[] { Rational.Zero, new Rational(1, 10), new Rational(1, 2) })
        {
            var expected = (Rational.One - value) * (Rational.One - value) / 4;
            Assert.Equal(expected, recessive.Evaluate(("r", value)));
            Assert.Equal(new Rational(1, 2) + expected, both.Evaluate(("r", value)));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => Parent.Linked((A.Dominant, B.Dominant), (A.Recessive, B.Recessive), C(3, 4)));
    }

    [Fact]
    public void QueriesMatchByGene()
    {
        var first = Parent.Of(GenePair.Of(A.Dominant, A.Recessive), GenePair.Of(B.Dominant, B.Recessive));
        var second = Parent.Of(GenePair.Of(B.Dominant, B.Recessive), GenePair.Of(A.Dominant, A.Recessive));
        var cross = Cross.Of(first, second);
        var (aa, bb) = (GenePair.Of(A.Recessive, A.Recessive), GenePair.Of(B.Dominant, B.Recessive));
        // 1/4 for aa times 1/2 for Bb, whichever gene is named first
        Assert.Equal(C(1, 8), cross.Genotype(bb, aa));
        Assert.Equal(C(1, 8), cross.Genotype(aa, bb));
        Assert.Equal(C(3, 16), cross.Phenotype(bb, aa));
        var other = Gene.Simple("c", "C", "c");
        var cc = GenePair.Of(other.Dominant, other.Dominant);
        Assert.Throws<ArgumentException>(() => cross.Genotype(aa));
        Assert.Throws<ArgumentException>(() => cross.Genotype(aa, aa));
        Assert.Throws<ArgumentException>(() => cross.Phenotype(aa, cc));
        Assert.Throws<ArgumentException>(() => cross.Phenotype(aa, bb, cc));
        Assert.Throws<ArgumentException>(() => Cross.Of(first, Parent.Of(cc, aa)));

        var changed = A.With(A.Dominant, A.Recessive, Dominance.Incomplete);
        var message = Assert.Throws<ArgumentException>(() => GenePair.Of(A.Dominant, changed.Recessive)).Message;
        Assert.Contains("With(...)", message);
        message = Assert.Throws<ArgumentException>(() => cross.Genotype(GenePair.Of(changed.Dominant, changed.Dominant), bb)).Message;
        Assert.Contains("With(...)", message);
        Assert.Throws<ArgumentException>(() => A.With(A.Dominant, B.Recessive, Dominance.Codominant));
        var chained = changed.With(A.Dominant, A.Dominant, Dominance.Complete);
        Assert.Equal(Dominance.Incomplete, chained.Between(chained.Dominant, chained.Recessive));
    }

    [Fact]
    public void DominanceKinds()
    {
        var plain = new Gene("ABO", Dominance.Complete, "A", "B", "O");
        var blood = plain.With(plain.Alleles[0], plain.Alleles[1], Dominance.Codominant);
        var (a, b, o) = (blood.Alleles[0], blood.Alleles[1], blood.Alleles[2]);
        var cross = Cross.Of(Parent.Of(GenePair.Of(a, o)), Parent.Of(GenePair.Of(b, o)));
        Assert.Equal(4, cross.Phenotypes.Count);
        Assert.All(cross.Phenotypes.Values, p => Assert.Equal(C(1, 4), p));
        Assert.Equal("A+B", GenePair.Of(b, a).Trait.ToString());

        var red = new Gene("colour", Dominance.Incomplete, "R", "W");
        var pink = Parent.Of(GenePair.Of(red.Dominant, red.Recessive));
        Assert.Equal(3, Cross.Of(pink, pink).Phenotypes.Count);
        Assert.Throws<ArgumentException>(() => GenePair.Of(a, red.Dominant));
    }

    [Fact]
    public void HardyWeinbergDirections()
    {
        var table = HardyWeinberg.Genotypes(C(1, 3), C(2, 3));
        Assert.Equal(C(4, 9), table[0, 1]);
        Assert.Equal(C(1, 3), HardyWeinberg.RecessiveAllele(C(1, 9)));
        var (p, q) = HardyWeinberg.FromHeterozygotes(C(4, 9));
        Assert.Equal((C(1, 3), C(2, 3)), (p, q));
        // 1 AA, 2 Aa, 1 aa: 4 alleles of each kind.
        Assert.Equal([new Rational(1, 2), new Rational(1, 2)], HardyWeinberg.AlleleFrequencies(new[,] { { 1, 2 }, { 0, 1 } }).ToArray());
    }

    [Fact]
    public void ExactTestAgainstEveryPairing()
    {
        // Brute force: all pairings of the copies 0 0 0 1 1 2 into three individuals, each ordering equally likely.
        int[] copies = [0, 0, 0, 1, 1, 2];
        var tables = new Dictionary<string, int>();
        var total = 0;
        foreach (var order in Orders([.. Enumerable.Range(0, 6)]))
        {
            var pairs = Enumerable.Range(0, 3).Select(i => (X: copies[order[2 * i]], Y: copies[order[(2 * i) + 1]]));
            var key = string.Join(",", pairs.Select(x => $"{Math.Min(x.X, x.Y)}{Math.Max(x.X, x.Y)}").Order());
            tables[key] = tables.GetValueOrDefault(key) + 1;
            total++;
        }

        // observed: 00, 01, 12
        var observed = tables["00,01,12"];
        var expected = new Rational(tables.Values.Where(v => v <= observed).Sum(), total);
        Assert.Equal(expected, HardyWeinberg.ExactTest(new[,] { { 1, 1, 0 }, { 0, 0, 1 }, { 0, 0, 0 } }));
    }

    private static IEnumerable<List<int>> Orders(List<int> items) => items.Count == 0
        ? [[]]
        : items.SelectMany(x => Orders([.. items.Where(y => y != x)]).Select(rest => (List<int>)[x, .. rest]));

    [Fact]
    public void InbreedingOfCousinsAndHalfSiblings()
    {
        var family = new Pedigree();
        var (grandmother, grandfather) = (family.Add("gm"), family.Add("gf"));
        var (mother, aunt) = (family.Add("m", grandmother, grandfather), family.Add("a", grandmother, grandfather));
        var cousin1 = family.Add("c1", mother, family.Add("x"));
        var cousin2 = family.Add("c2", aunt, family.Add("y"));
        Assert.Equal(new Rational(1, 16), family.Inbreeding(family.Add("child", cousin1, cousin2)));

        var shared = family.Add("shared");
        var half1 = family.Add("h1", family.Add("p"), shared);
        var half2 = family.Add("h2", family.Add("q"), shared);
        Assert.Equal(new Rational(1, 8), family.Inbreeding(family.Add("child2", half1, half2)));
        Assert.Equal(new Rational(1, 4), family.Kinship(mother, aunt));
        Assert.Throws<ArgumentException>(() => family.SetParents(grandmother, cousin1, null));
    }
}
