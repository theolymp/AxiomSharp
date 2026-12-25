using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

public class KarnaughMapTests
{
    private static bool Eval(BooleanExpression e, IReadOnlyList<string> vars, int row)
    {
        int n = vars.Count;
        var a = new Dictionary<string, bool>();
        for (int j = 0; j < n; j++)
        {
            a[vars[j]] = ((row >> (n - 1 - j)) & 1) == 1;
        }

        return e.Evaluate(a);
    }

    [Fact]
    public void Svg_OutlinesAndLegend()
    {
        // two groups: the four corners (wraps both ways) and the 2x2 block in the middle
        var map = KarnaughMap.From([0, 2, 5, 7, 8, 10, 13, 15]);
        var xml = System.Xml.Linq.XDocument.Parse(map.ToSvg());
        var paths = xml.Descendants().Where(e => e.Name.LocalName == "path").Select(e => (string)e.Attribute("d")!).ToList();
        Assert.Equal(2, paths.Count);
        static int Lines(string d) => d.Count(ch => ch == 'M');
        Assert.All(paths, d => Assert.Equal(8, Lines(d)));      // 4 cells with 2 closed sides each, the corners open at the map edge
        Assert.Contains(paths, d => d.Contains("M64 "));        // a corner line starts on the left edge of the map (x = 64)
        // the full map is one closed outline: 4 sides of length 4
        var full = System.Xml.Linq.XDocument.Parse(KarnaughMap.From(Enumerable.Range(0, 16)).ToSvg());
        Assert.Equal(16, Lines((string)full.Descendants().Single(e => e.Name.LocalName == "path").Attribute("d")!));
        // 6 variables: 4 grids of 16 cells; names are escaped; no groups without ones
        var names = new[] { "a<", "b", "c", "d", "e", "f" };
        var six = System.Xml.Linq.XDocument.Parse(KarnaughMap.From([], variables: names).ToSvg());
        Assert.Equal(64, six.Descendants().Count(e => e.Name.LocalName == "rect"));
    }

    [Fact]
    public void AllMinimalForms()
    {
        // cyclic function m(0,1,2,5,6,7): six prime implicants of two cells in a ring, no essential one, exactly two covers with three
        var map = KarnaughMap.From([0, 1, 2, 5, 6, 7], variables: ["a", "b", "c"]);
        Assert.Equal(2, map.MinimalDnfs.Count);
        Assert.Equal(map.MinimalDnf.ToString(), map.MinimalDnfs[0].ToString());
        Assert.NotEqual(map.MinimalDnfs[0].ToString(), map.MinimalDnfs[1].ToString());
        foreach (var f in map.MinimalDnfs)
        {
            for (int row = 0; row < 8; row++)
            {
                Assert.Equal(row is not (3 or 4), Eval(f, map.Variables, row));
            }
        }

        Assert.Single(map.MinimalCnfs);                          // the zeros 3 and 4 are not adjacent
        // constants: one form each
        Assert.Single(KarnaughMap.From([0, 1, 2, 3]).MinimalDnfs);
        Assert.Single(KarnaughMap.From([0, 1, 2, 3]).MinimalCnfs);

        var result = QuineMcCluskey.Minimize(["a", "b", "c"], [0, 1, 2, 5, 6, 7], []);
        Assert.Equal(2, result.MinimalExpressions.Count);
        Assert.Equal(result.Expression.ToString(), result.MinimalExpressions[0].ToString());
    }

    [Fact]
    public void GrayCodeNeighboursDifferInOneVariable()
    {
        foreach (int n in new[] { 2, 3, 4, 5, 6, 7, 8 })
        {
            var map = KarnaughMap.From([0], variables: Enumerable.Range(0, n).Select(i => $"v{i}").ToList());
            for (int l = 0; l < map.Layers; l++)
            {
                for (int r = 0; r < map.Rows; r++)
                {
                    for (int c = 0; c < map.Columns; c++)
                    {
                        int cell = map.CellNumber(l, r, c);
                        int[] neighbours =
                        [
                            map.CellNumber(l, r, (c + 1) % map.Columns),
                            map.CellNumber(l, (r + 1) % map.Rows, c),
                            map.CellNumber((l + 1) % map.Layers, r, c),
                        ];
                        foreach (var nb in neighbours.Where(x => x != cell))
                        {
                            Assert.Equal(1, int.PopCount(cell ^ nb)); // exactly one variable differs
                        }
                    }
                }
            }
            // every cell number occurs exactly once
            var all = from l in Enumerable.Range(0, map.Layers)
                      from r in Enumerable.Range(0, map.Rows)
                      from c in Enumerable.Range(0, map.Columns)
                      select map.CellNumber(l, r, c);
            Assert.Equal(Enumerable.Range(0, 1 << n), all.Order());
        }
    }

    [Fact]
    public void TextbookFourVariableMap()
    {
        // f = sum m(0, 2, 5, 7, 8, 10, 13, 15) = (not b and not d) or (b and d): two groups of four, the first wraps
        var map = KarnaughMap.From(minterms: [0, 2, 5, 7, 8, 10, 13, 15]);
        Assert.Equal(["a", "b", "c", "d"], map.Variables);
        Assert.Equal(2, map.Groups.Count);
        Assert.All(map.Groups, g => Assert.Equal(4, g.Size));
        Assert.Contains(map.Groups, g => g.Pattern == "-0-0" && g.WrapsAround);
        Assert.Contains(map.Groups, g => g.Pattern == "-1-1" && !g.WrapsAround);
        BooleanExpression b = "b", d = "d";
        Assert.True(PropositionalLogic.AreEquivalent(!b & !d | b & d, map.MinimalDnf));
        Assert.Equal(KarnaughCell.One, map[0, 0, 0]);
        string text = map.ToString();
        Assert.StartsWith("ab\\cd", text);
        Assert.Contains("00", text);
    }

    [Fact]
    public void DontCaresAreUsedWhenUseful()
    {
        // odd BCD digits with the unused codes 10..15 as don't cares give f = d
        var map = KarnaughMap.From(minterms: [1, 3, 5, 7, 9], dontCares: [10, 11, 12, 13, 14, 15]);
        Assert.Equal(BooleanExpression.Variable("d"), map.MinimalDnf);
        Assert.Single(map.Groups);
        Assert.Equal(KarnaughCell.DontCare, map[10]);
    }

    [Fact]
    public void XorNeedsTwoGroupsOfTwoAndCnfAgrees()
    {
        BooleanExpression p = "p", q = "q";
        var map = (p ^ q).ToKarnaughMap();
        Assert.Equal(2, map.Groups.Count);
        Assert.True(PropositionalLogic.AreEquivalent(p ^ q, map.MinimalDnf));
        Assert.True(PropositionalLogic.AreEquivalent(p ^ q, map.MinimalCnf));
        Assert.Equal((p | q) & (!p | !q), map.MinimalCnf);
    }

    [Fact]
    public void ConstantsAndErrors()
    {
        Assert.Equal(BooleanExpression.False, KarnaughMap.From([], variables: ["x", "y"]).MinimalDnf);
        Assert.Equal(BooleanExpression.True, KarnaughMap.From([0, 1, 2, 3]).MinimalDnf);
        Assert.Equal(BooleanExpression.True, KarnaughMap.From([0, 1, 2, 3]).MinimalCnf);
        Assert.Throws<ArgumentException>(() => KarnaughMap.From([0], variables: []));
        Assert.Throws<ArgumentException>(() => KarnaughMap.From([0], variables: Enumerable.Range(0, 9).Select(i => $"v{i}").ToList()));
        Assert.Throws<ArgumentOutOfRangeException>(() => KarnaughMap.From([8], variables: ["a", "b", "c"]));
    }

    [Fact]
    public void OneVariableMapIsOneRowOfTwoCells()
    {
        // f = x: row 0 is x = 0, row 1 is x = 1; the single 1 at cell 1 is one group of size 1 with term x.
        BooleanExpression x = "x";
        var map = x.ToKarnaughMap();
        Assert.Equal(1, map.VariableCount);
        Assert.Equal(1, map.Rows);
        Assert.Equal(2, map.Columns);
        Assert.Equal([1], map.Minterms);
        Assert.Equal(x, map.MinimalDnf);
        // zeros: the product of sums is x as well
        Assert.Equal(x, map.MinimalCnf);
        // f = not x
        var negated = (!x).ToKarnaughMap();
        Assert.Equal(!x, negated.MinimalDnf);
        // x or not x covers both cells: constant true
        Assert.Equal(BooleanExpression.True, KarnaughMap.From([0, 1], variables: ["x"]).MinimalDnf);
        Assert.False(string.IsNullOrEmpty(map.ToSvg()));
        Assert.False(string.IsNullOrEmpty(map.ToLatex()));
        Assert.False(string.IsNullOrEmpty(map.ToString()));
    }

    [Fact]
    public void SixVariableMapSpansLayers()
    {
        // f = a and b is independent of c..f: one group of 16 cells that covers all four layers' worth of cells
        var map = KarnaughMap.From(minterms: Enumerable.Range(48, 16), variables: ["a", "b", "c", "d", "e", "f"]);
        Assert.Equal(1, map.Layers == 4 ? 1 : 0);
        Assert.Single(map.Groups);
        Assert.Equal("11----", map.Groups[0].Pattern);
        // f = c and d and e and f: the group spans all four layers (the layer variables a, b are eliminated)
        var spanning = KarnaughMap.From(minterms: [15, 31, 47, 63], variables: ["a", "b", "c", "d", "e", "f"]);
        Assert.Single(spanning.Groups);
        Assert.Equal("--1111", spanning.Groups[0].Pattern);
        Assert.Equal(4, spanning.Groups[0].Size);
    }

    [Fact]
    public void EightVariableMapSpansSixteenLayers()
    {
        string[] names = ["a", "b", "c", "d", "e", "f", "g", "h"];
        // f = a and h: cells with bit 7 and bit 0 set; the group fixes 2 variables, so it has 2^6 = 64 cells
        var map = KarnaughMap.From(Enumerable.Range(0, 256).Where(m => (m & 0x81) == 0x81), variables: names);
        Assert.Equal(16, map.Layers);
        Assert.Equal(["a", "b", "c", "d"], map.LayerVariables);
        var group = Assert.Single(map.Groups);
        Assert.Equal("1------1", group.Pattern);
        Assert.Equal(64, group.Size);
        // the complement of a 7-variable function: f = not a (128 cells) has the single group 0-------
        var half = KarnaughMap.From(Enumerable.Range(0, 128), variables: names);
        Assert.Equal("0-------", Assert.Single(half.Groups).Pattern);
        // the maxterms of "a and h" are covered by the clauses (not a) and (not h): two groups of zeros, 128 cells each
        Assert.Equal(["-------0", "0-------"], map.ZeroGroups.Select(g => g.Pattern).Order(StringComparer.Ordinal));
        // layers are Gray ordered, so the first and the last layer are neighbours (they differ in variable a only)
        Assert.Equal(1, int.PopCount(map.CellNumber(0, 0, 0) ^ map.CellNumber(15, 0, 0)));
        // seven variables: the parity function has 64 isolated ones, hence 64 groups
        var parity = KarnaughMap.From(Enumerable.Range(0, 128).Where(m => int.PopCount(m) % 2 == 1), variables: names[..7]);
        Assert.Equal(64, parity.Groups.Count);
        Assert.All(parity.Groups, g => Assert.Equal(1, g.Size));
    }

    /// <summary>Exact minimal number of terms by exhaustive search over all subcubes inside ones + don't cares.</summary>
    private static int BruteForceMinimalTerms(int n, HashSet<int> ones, HashSet<int> free)
    {
        if (ones.Count == 0)
        {
            return 0;
        }

        var allowed = ones.Union(free).ToHashSet();
        var cubes = new List<HashSet<int>>();
        for (int mask = 0; mask < (1 << n); mask++)       // mask = eliminated variables
        {
            for (int value = 0; value < (1 << n); value++)
            {
                if ((value & mask) != 0)
                {
                    continue;
                }

                var cells = Enumerable.Range(0, 1 << n).Where(m => (m & ~mask) == value).ToHashSet();
                if (cells.IsSubsetOf(allowed) && cells.Overlaps(ones))
                {
                    cubes.Add(cells);
                }
            }
        }

        int best = int.MaxValue;
        void Search(HashSet<int> uncovered, int used)
        {
            if (used >= best)
            {
                return;
            }

            if (uncovered.Count == 0) { best = used; return; }
            int first = uncovered.Min();
            foreach (var cube in cubes.Where(c => c.Contains(first)))
            {
                Search(uncovered.Except(cube).ToHashSet(), used + 1);
            }
        }
        Search(ones.ToHashSet(), 0);
        return best;
    }

    [Theory]
    [InlineData(2, 16)]
    [InlineData(3, 256)]
    [InlineData(4, 300)]
    public void CoverEqualsFunctionAndIsMinimal(int n, int samples)
    {
        var vars = Enumerable.Range(0, n).Select(i => $"v{i}").ToList();
        var rng = new Random(12345 + n);
        for (int s = 0; s < samples; s++)
        {
            var ones = new HashSet<int>();
            var free = new HashSet<int>();
            for (int m = 0; m < (1 << n); m++)
            {
                int pick = n <= 3 ? ((s >> m) & 1) : rng.Next(3 + (s % 3));   // exhaustive for n <= 3
                if (pick == 1)
                {
                    ones.Add(m);
                }
                else if (n == 4 && pick == 2)
                {
                    free.Add(m);
                }
            }
            var map = KarnaughMap.From(ones, free, vars);

            // the DNF equals the function on all required cells, is 0 on all zero cells
            for (int m = 0; m < (1 << n); m++)
            {
                if (ones.Contains(m)) { Assert.True(Eval(map.MinimalDnf, vars, m)); Assert.True(Eval(map.MinimalCnf, vars, m)); }
                else if (!free.Contains(m)) { Assert.False(Eval(map.MinimalDnf, vars, m)); Assert.False(Eval(map.MinimalCnf, vars, m)); }
            }
            Assert.Equal(BruteForceMinimalTerms(n, ones, free), map.Groups.Count);
            // product of sums: minimal number of clauses equals the brute force count for the zeros
            var zeros = Enumerable.Range(0, 1 << n).Where(m => !ones.Contains(m) && !free.Contains(m)).ToHashSet();
            Assert.Equal(BruteForceMinimalTerms(n, zeros, free), map.ZeroGroups.Count);
            // every group is a power of two of cells and uses only ones and don't cares
            Assert.All(map.Groups, g => Assert.All(g.Cells, c => Assert.True(ones.Contains(c) || free.Contains(c))));
        }
    }

    [Fact]
    public void MoreThanTwentySixGroupsGetTwoLetterNames()
    {
        // parity of 6 variables has no two adjacent ones: each of the 32 minterms is its own group, so names run A..Z, AA..AF
        var ones = Enumerable.Range(0, 64).Where(m => int.PopCount(m) % 2 == 1);
        var latex = KarnaughMap.From(ones).ToLatex();
        Assert.Contains(@"\mathrm{Z}:", latex);
        Assert.Contains(@"\mathrm{AF}:", latex);
        Assert.DoesNotContain(@"\mathrm{[}", latex);
    }

    [Fact]
    public void LatexAndStepsAreProduced()
    {
        BooleanExpression a = "a", b = "b", c = "c";
        var run = Steps.Capture(() => ((a & b) | (!a & c)).ToKarnaughMap());
        Assert.Contains(run.Steps, s => s.Description == "Fill the cells");
        Assert.Contains(run.Steps, s => s.Description.StartsWith("Group 1"));
        var latex = run.Value.ToLatex();
        Assert.Contains(@"\begin{array}", latex);
        Assert.Contains(@"\mathrm{A}", latex);
    }

    [Fact]
    public void TypstTableHasGrayLabelsGroupLettersAndLegend()
    {
        // f = sum m(0, 1) + d(3) over a, b: a is the row, b the column. Minterms 0 and 1 are the row a = 0, the one group, term not a.
        // The don't care 3 (a = 1, b = 1) stays outside.
        // Outline: label column 64pt, cells 36pt, inset 2pt. The group is the two cells of row 0 (y from 36 to 72), so the top line
        // is at y = 38, the bottom at 70; horizontally from 66 to the common border at 100 and on to 134.
        var typst = KarnaughMap.From([0, 1], [3], ["a", "b"]).ToTypst();
        const string Stroke = "stroke: (paint: rgb(\"#0072B2\"), thickness: 1.5pt, cap: \"round\")";
        Assert.Equal($"""
            #block(width: 136pt)[
            #table(
              columns: (64pt, 36pt, 36pt),
              rows: 36pt,
              align: center + horizon,
              table.header([$a backslash b$], [0], [1]),
              [0], [$1_"A"$], [$1_"A"$],
              [1], [$0$], [$times$],
            )
            #place(top + left, dx: 66pt, dy: 38pt, line(length: 34pt, {Stroke}))
            #place(top + left, dx: 66pt, dy: 70pt, line(length: 34pt, {Stroke}))
            #place(top + left, dx: 66pt, dy: 38pt, line(angle: 90deg, length: 32pt, {Stroke}))
            #place(top + left, dx: 100pt, dy: 38pt, line(length: 34pt, {Stroke}))
            #place(top + left, dx: 100pt, dy: 70pt, line(length: 34pt, {Stroke}))
            #place(top + left, dx: 134pt, dy: 38pt, line(angle: 90deg, length: 32pt, {Stroke}))
            ]
            - #text(fill: rgb("#0072B2"))[A]: $not a$
            """.ReplaceLineEndings(Environment.NewLine), typst);
    }

    [Fact]
    public void TypstAndTikzDrawWrappedOutlines()
    {
        // m(0,2,5,7,8,10,13,15): the four corners (wraps both ways) and the middle 2x2 block; each corner cell and each block
        // cell closes two sides, so 8 lines per group, as in the SVG picture
        var map = KarnaughMap.From([0, 2, 5, 7, 8, 10, 13, 15]);
        var typst = map.ToTypst();
        Assert.Equal(16, typst.Split("#place(").Length - 1);
        Assert.Contains("dx: 64pt", typst);       // a corner line starts on the left edge of the cells
        var tikz = map.ToTikz();
        Assert.StartsWith(@"\begin{tikzpicture}", tikz);
        Assert.EndsWith(@"\end{tikzpicture}", tikz);
        var groups = tikz.Split('\n').Where(l => l.Contains("line cap=round")).ToList();
        Assert.Equal(2, groups.Count);
        Assert.All(groups, l => Assert.Equal(8, l.Split(" -- ").Length - 1));
        Assert.Contains(@"\definecolor{karnaugh1}{HTML}{D55E00}", tikz);
        Assert.Contains(@"\mathrm{B}: b \wedge d", tikz);
    }

    [Fact]
    public void TypstHasOneTablePerLayerAndTwoLetterNames()
    {
        // parity of 6 variables: 4 layers selected by a, b and 32 groups of one cell each
        var typst = KarnaughMap.From(Enumerable.Range(0, 64).Where(m => int.PopCount(m) % 2 == 1)).ToTypst();
        Assert.Equal(4, typst.Split("#table(").Length - 1);
        Assert.Contains("$a = 1, b = 1$", typst);
        Assert.Contains("[AF]: $", typst);
    }
}
