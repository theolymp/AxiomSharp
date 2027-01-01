using System.Globalization;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Biology.Tests;

public class DescentTests
{
    // a random tree on the taxa with positive rational lengths, joined from random pairs or triples
    private static DescentTree RandomTree(Random random, IReadOnlyList<Taxon> taxa, bool multi = false)
    {
        var nodes = taxa.Select(DescentTree.Leaf).ToList();
        while (nodes.Count > 1)
        {
            var size = multi && nodes.Count > 2 && random.Next(3) == 0 ? 3 : 2;
            var branches = new DescentEdge[size];
            for (var k = 0; k < size; k++)
            {
                var at = random.Next(nodes.Count);
                branches[k] = nodes[at].At(new Rational(random.Next(1, 20), random.Next(1, 7)));
                nodes.RemoveAt(at);
            }

            nodes.Add(DescentTree.Join(branches));
        }

        return nodes[0];
    }

    private static List<Taxon> Taxa(int n) => [.. Enumerable.Range(0, n).Select(i => Taxon.New("t" + i))];

    [Fact]
    public void NeighbourJoiningGivesBackRandomAdditiveTrees()
    {
        var random = new Random(101);
        for (var round = 0; round < 200; round++)
        {
            var taxa = Taxa(random.Next(3, 10));
            var tree = RandomTree(random, taxa);
            var matrix = tree.Distances();
            Assert.True(matrix.IsAdditive);
            var built = matrix.NeighbourJoining();
            Assert.True(built.ReproducesDistances);
            Assert.False(built.HasNegativeLengths);
            foreach (var a in taxa)
            {
                foreach (var b in taxa)
                {
                    Assert.Equal(matrix[a, b], built.Tree.Distance(a, b));
                }
            }
        }
    }

    [Fact]
    public void UpgmaByHandAndOnUltrametricTrees()
    {
        var a = Taxon.New();
        var b = Taxon.New();
        var c = Taxon.New();
        var d = Taxon.New();
        var matrix = new DistanceMatrix((a, b, 2), (a, c, 6), (b, c, 6), (a, d, 10), (b, d, 10), (c, d, 10));
        Assert.True(matrix.IsUltrametric);
        Assert.True(matrix.IsAdditive);
        using var trace = Steps.Record();
        var built = matrix.Upgma();
        // joins at heights 1, 3 and 5
        Assert.Equal("(((a:1,b:1):2,c:3):2,d:5);", built.Tree.ToNewick());
        Assert.True(built.ReproducesDistances);
        Assert.False(built.HasTies);
        Assert.Equal(3, built.Joins.Length);

        var skew = new DistanceMatrix((a, b, 2), (a, c, 4), (b, c, 5));
        Assert.False(skew.IsUltrametric);
        Assert.Equal(3, skew.NonUltrametric().Length);
        Assert.True(skew.IsAdditive);
        // average (4+5)/2, root at 9/4
        Assert.Equal("((a:1,b:1):1.25,c:2.25);", skew.Upgma().Tree.ToNewick());
        Assert.False(skew.Upgma().ReproducesDistances);
    }

    [Fact]
    public void AdditivityIsTheFourPointCondition()
    {
        var t = Taxa(4);
        // a square: sides 1, diagonals 2, the two diagonal pairs sum to 4 and exceed both side pairs
        var square = new DistanceMatrix((t[0], t[1], 1), (t[1], t[2], 1), (t[2], t[3], 1), (t[3], t[0], 1), (t[0], t[2], 2), (t[1], t[3], 2));
        Assert.False(square.IsAdditive);
        Assert.Equal(4, square.NonAdditive().Length);
        Assert.False(square.NeighbourJoining().ReproducesDistances);
        Assert.False(new DistanceMatrix((t[0], t[1], 10), (t[0], t[2], 1), (t[1], t[2], 1)).IsAdditive); // no triangle
    }

    [Fact]
    public void FitchMatchesTheEnumerationOfAllInnerStates()
    {
        var random = new Random(102);
        for (var round = 0; round < 300; round++)
        {
            var taxa = Taxa(random.Next(2, 6));
            var tree = RandomTree(random, taxa, multi: true);
            var seen = taxa.ToDictionary(t => t, _ => (DnaBase)random.Next(4));
            var price = new int[4, 4];
            for (var i = 0; i < 4; i++)
            {
                for (var j = 0; j < 4; j++)
                {
                    price[i, j] = i == j ? 0 : random.Next(1, 6);
                }
            }

            var unit = tree.Fitch(t => seen[t]);
            Assert.Equal(Enumerate(tree, seen, (x, y) => x == y ? 0 : 1), unit.Changes);
            Assert.Equal(unit.Changes, Total(tree, unit.StateAt, (x, y) => x == y ? 0 : 1));
            var weighted = tree.Sankoff(Enum.GetValues<DnaBase>(), (x, y) => price[(int)x, (int)y], t => seen[t]);
            Assert.Equal((Rational)Enumerate(tree, seen, (x, y) => price[(int)x, (int)y]), weighted.Cost);
            Assert.Equal(weighted.Cost, (Rational)Total(tree, weighted.StateAt, (x, y) => price[(int)x, (int)y]));
        }
    }

    private static int Total(DescentTree node, Func<DescentTree, DnaBase> state, Func<DnaBase, DnaBase, int> cost)
        => node.Children.Sum(c => cost(state(node), state(c.Child)) + Total(c.Child, state, cost));

    private static int Enumerate(DescentTree tree, Dictionary<Taxon, DnaBase> seen, Func<DnaBase, DnaBase, int> cost)
    {
        var inner = new List<DescentTree>();
        void Collect(DescentTree node)
        {
            if (node.Taxon is null)
            {
                inner.Add(node);
                foreach (var c in node.Children)
                {
                    Collect(c.Child);
                }
            }
        }

        Collect(tree);
        return Enumerable.Range(0, 1 << (2 * inner.Count)).Min(code =>
            Total(tree, n => n.Taxon is { } t ? seen[t] : (DnaBase)((code >> (2 * inner.IndexOf(n))) & 3), cost));
    }

    [Fact]
    public void SitesAreCountedOneByOne()
    {
        var a = Taxon.New();
        var b = Taxon.New();
        var c = Taxon.New();
        var d = Taxon.New();
        var tree = DescentTree.Join(DescentTree.Join(a, b), DescentTree.Join(c, d));
        var dna = new Dictionary<Taxon, Dna> { [a] = Dna.Parse("AAG"), [b] = Dna.Parse("AAG"), [c] = Dna.Parse("ACG"), [d] = Dna.Parse("ACT") };
        var result = tree.FitchBySite(t => dna[t]);
        Assert.Equal([0, 1, 1], result.Sites.ToArray());
        Assert.Equal(2, result.Changes);
        dna[d] = Dna.Parse("A");
        Assert.Contains("differ in length", Assert.Throws<ArgumentException>(() => tree.FitchBySite(t => dna[t])).Message);
    }

    [Fact]
    public void NewickIsWrittenAndRead()
    {
        var human = Taxon.New();
        var sea_lion = Taxon.New();
        var it = Taxon.New("O'Brien x");
        var tree = DescentTree.Join(DescentTree.Join(human.At(new Rational(1, 4)), sea_lion.At(new Rational(1, 3))).At(2), it);
        const string text = "((human:0.25,'sea_lion':1/3):2,'O''Brien x');";
        Assert.Equal(text, tree.ToNewick());
        Assert.Equal("((human:0.25,'sea_lion':0.33):2.00,'O''Brien x');", tree.ToNewick(2));
        var back = DescentTree.Parse(text, human, sea_lion, it);
        Assert.Equal(text, back.ToNewick());
        Assert.Equal(new Rational(7, 12), back.Distance(human, sea_lion));
        var read = DescentTree.Parse(" ( a_b : 1.5e-1 , [note] c )inner : 0 ; ");
        Assert.Equal("a b", read.Taxa[0].Name);
        Assert.Equal(new Rational(3, 20), read.Children[0].Length);
        Assert.Null(read.Children[1].Length);
        Assert.Throws<InvalidOperationException>(() => read.Distance(read.Taxa[0], read.Taxa[1]));
        foreach (var bad in new[] { "", "(a,b)", "(a);", "(a,a);", "(a,);", "(a,b));", "(a:x,b);", "(a,b):1;", "('a,b);", "(a,[b);", "(a,b); c" })
        {
            Assert.Contains("position", Assert.Throws<FormatException>(() => DescentTree.Parse(bad)).Message);
        }

        Assert.Contains("none of the given", Assert.Throws<FormatException>(() => DescentTree.Parse("(human,ape);", human)).Message);
        Assert.Throws<FormatException>(() => DescentTree.Parse(new string('(', 5000)));
        Assert.Throws<FormatException>(() => DescentTree.Parse("(a:1/0,b);"));
    }

    [Fact]
    public void RandomTreesSurviveTheNotation()
    {
        var random = new Random(103);
        for (var round = 0; round < 100; round++)
        {
            var taxa = Taxa(random.Next(2, 8));
            var tree = RandomTree(random, taxa, multi: true);
            Assert.Equal(tree.ToNewick(), DescentTree.Parse(tree.ToNewick(), [.. taxa]).ToNewick());
        }
    }

    [Fact]
    public void MisuseOfTreesAndMatrices()
    {
        var a = Taxon.New();
        var b = Taxon.New();
        var c = Taxon.New();
        Assert.Throws<ArgumentException>(() => DescentTree.Join(a, a));
        Assert.Throws<ArgumentException>(() => DescentTree.Join(a));
        Assert.Throws<ArgumentOutOfRangeException>(() => a.At(-1));
        Assert.Throws<ArgumentException>(() => new DistanceMatrix((a, b, -1)));
        Assert.Throws<ArgumentException>(() => new DistanceMatrix((a, b, 1), (b, a, 1)));
        Assert.Throws<ArgumentException>(() => new DistanceMatrix((a, a, 0)));
        Assert.Contains("missing", Assert.Throws<ArgumentException>(() => new DistanceMatrix((a, b, 1), (a, c, 1))).Message);
        Assert.Throws<ArgumentException>(() => new DistanceMatrix((a, b, 1))[a, c]);
        var tree = DescentTree.Join(a, b);
        Assert.Contains("no name for a taxon", Assert.Throws<ArgumentException>(() => DescentTree.Leaf(Taxon.New())).Message);
        Assert.Throws<ArgumentException>(() => tree.Distance(a, c));
        Assert.Throws<ArgumentException>(() => tree.Sankoff([DnaBase.A], (_, _) => 1, _ => DnaBase.C));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.Sankoff([DnaBase.A], (_, _) => -1, _ => DnaBase.A));
    }

    private static double Number(Expression e)
        => double.Parse(Real.FromExpression(e).ToString(20), CultureInfo.InvariantCulture);

    [Fact]
    public void TransitionMatrixAgreesWithTheExponentialSeries()
    {
        foreach (var model in new[] { SubstitutionModel.JukesCantor(new Rational(1, 5)), SubstitutionModel.Kimura(new Rational(2, 5), new Rational(1, 10)) })
        {
            var t = new Rational(3, 2);
            var q = model.RateMatrix;
            var p = model.TransitionMatrix(t);
            var rate = new double[4, 4];
            var term = new double[4, 4];
            var sum = new double[4, 4];
            for (var i = 0; i < 4; i++)
            {
                for (var j = 0; j < 4; j++)
                {
                    rate[i, j] = q[i, j].EvaluateDouble() * t.ToDouble();
                    term[i, j] = sum[i, j] = i == j ? 1 : 0;
                }
            }

            for (var n = 1; n < 40; n++)
            {
                var next = new double[4, 4];
                for (var i = 0; i < 4; i++)
                {
                    for (var j = 0; j < 4; j++)
                    {
                        next[i, j] = Enumerable.Range(0, 4).Sum(k => term[i, k] * rate[k, j]) / n;
                        sum[i, j] += next[i, j];
                    }
                }

                term = next;
            }

            for (var i = 0; i < 4; i++)
            {
                for (var j = 0; j < 4; j++)
                {
                    Assert.Equal(sum[i, j], Number(p[i, j]), 1e-12);
                }
            }
        }
    }

    [Fact]
    public void DistancesAndTheWayBack()
    {
        var alpha = Var.New();
        var t = Var.New();
        var model = SubstitutionModel.JukesCantor((AxiomSharp.Units.Quantities.Si<AxiomSharp.Units.Quantities.Frequency>)alpha);
        var change = model.Probability(DnaBase.A, DnaBase.C, (AxiomSharp.Units.Quantities.Si<AxiomSharp.Units.Quantities.Duration>)t);
        Assert.Equal(3 * (1 - Math.Exp(-4 * 0.5 * 2)) / 4, 3 * change.EvaluateDouble(("alpha", 0.5), ("t", 2)), 1e-12);

        var jc = SubstitutionModel.JukesCantorDistance(new Rational(1, 10));
        Assert.Equal(-0.75 * Math.Log(1 - 4.0 / 30), Number(jc.Value), 1e-14);
        Assert.Equal(0.1, Number(SubstitutionModel.JukesCantorDifferences(jc.Value)), 1e-14);
        Assert.Equal((Expression)0, SubstitutionModel.JukesCantorDistance(0).Value);

        // the shares that the model itself predicts give back (alpha + 2 beta) t
        var kimura = SubstitutionModel.Kimura(new Rational(2, 5), new Rational(1, 10));
        var p = Number(kimura.Probability(DnaBase.A, DnaBase.G, 1));
        var q = 2 * Number(kimura.Probability(DnaBase.A, DnaBase.C, 1));
        var d = SubstitutionModel.KimuraDistance(Rational.FromDouble(p), Rational.FromDouble(q));
        Assert.Equal(0.6, Number(d.Value), 1e-12);
        Assert.Equal((Expression)new Rational(3, 5), kimura.SubstitutionsPerSite(1));

        var x = Dna.Parse("AAAAACCCCC");
        var y = Dna.Parse("GAAAACCCCA");
        Assert.Equal(-0.5 * Math.Log(0.7) - 0.25 * Math.Log(0.8), Number(SubstitutionModel.KimuraDistance(x, y).Value), 1e-14);
        Assert.Equal(-0.75 * Math.Log(1 - 4.0 / 15), Number(SubstitutionModel.JukesCantorDistance(x, y).Value), 1e-14);
        Assert.Equal(DistanceStatus.Finite, jc.Status);

        var far = SubstitutionModel.JukesCantorDistance(new Rational(3, 4));
        Assert.Equal(DistanceStatus.Saturated, far.Status);
        Assert.Throws<InvalidOperationException>(() => far.Value);
        Assert.Equal(DistanceStatus.Saturated, SubstitutionModel.KimuraDistance(new Rational(1, 2), 0).Status);
        Assert.Throws<ArgumentOutOfRangeException>(() => SubstitutionModel.JukesCantorDistance(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => SubstitutionModel.KimuraDistance(new Rational(3, 5), new Rational(3, 5)));
        Assert.Throws<ArgumentException>(() => SubstitutionModel.JukesCantorDistance(x, Dna.Parse("A")));
        Assert.Throws<ArgumentOutOfRangeException>(() => SubstitutionModel.JukesCantor(0));
    }

    [Fact]
    public void AdditivityOfManyTaxa()
    {
        // a star: leaf k hangs on a branch of length k + 1, so the distances are sums of two branches
        var taxa = Enumerable.Range(0, 30).Select(k => Taxon.New("t" + k)).ToArray();
        Rational Star(Taxon a, Taxon b) => a == b ? 0 : Array.IndexOf(taxa, a) + Array.IndexOf(taxa, b) + 2;
        Assert.True(new DistanceMatrix(taxa, Star).IsAdditive);

        // one distance longer by 1 breaks the four-point condition for this pair with any other two
        var (first, last) = (taxa[3], taxa[29]);
        var changed = new DistanceMatrix(taxa, (a, b) => Star(a, b) + ((a, b) == (first, last) || (a, b) == (last, first) ? 1 : 0));
        var witness = changed.NonAdditive();
        Assert.Contains(first, witness);
        Assert.Contains(last, witness);
    }
}
