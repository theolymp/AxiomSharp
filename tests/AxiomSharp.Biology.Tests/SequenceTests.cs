using System.Numerics;
using Xunit;

namespace AxiomSharp.Biology.Tests;

public class SequenceTests
{
    [Fact]
    public void NotationAndStrands()
    {
        var dna = Dna.Parse("ATGGCCTAA");
        Assert.Equal("TACCGGATT", dna.Complement().ToString());
        Assert.Equal("TTAGGCCAT", dna.ReverseComplement().ToString());
        Assert.Equal(dna, dna.ReverseComplement().ReverseComplement());
        Assert.Equal("AUGGCCUAA", dna.Transcribe().ToString());
        Assert.Equal(dna, dna.Transcribe().ReverseTranscribe());
        var error = Assert.Throws<FormatException>(() => Dna.Parse("ACGU"));
        Assert.Contains("position 4", error.Message);
    }

    [Fact]
    public void Translation()
    {
        // AUG methionine, GCC alanine, UAA stop.
        var rna = Rna.Parse("AUGGCCUAAGG");
        Assert.Equal(Protein.Parse("MA"), rna.Translate());
        Assert.Equal("MA*", rna.Translate(0, TranslationEnd.WholeSequence).ToString());
        Assert.Equal(6, Dna.Parse("ATGGCCTAA").ReadingFrames().Length);
    }

    [Fact]
    public void TheStandardCodeHasItsKnownDegeneracy()
    {
        var bases = Enum.GetValues<RnaBase>();
        var counts = (from a in bases from b in bases from c in bases select GeneticCode.Translate(a, b, c))
            .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        // 64 codons: six for Leu, Ser, Arg; four for Val, Pro, Thr, Ala, Gly; three for Ile and stop; one for Met and Trp; two for the rest.
        Assert.Equal(21, counts.Count);
        foreach (var (acid, expected) in new[] { (AminoAcid.L, 6), (AminoAcid.S, 6), (AminoAcid.R, 6), (AminoAcid.V, 4), (AminoAcid.P, 4), (AminoAcid.T, 4), (AminoAcid.A, 4), (AminoAcid.G, 4), (AminoAcid.I, 3), (AminoAcid.Stop, 3), (AminoAcid.M, 1), (AminoAcid.W, 1), (AminoAcid.F, 2), (AminoAcid.Y, 2), (AminoAcid.C, 2), (AminoAcid.H, 2), (AminoAcid.Q, 2), (AminoAcid.N, 2), (AminoAcid.K, 2), (AminoAcid.D, 2), (AminoAcid.E, 2) })
        {
            Assert.Equal(expected, counts[acid]);
        }

        Assert.Equal(AminoAcid.W, GeneticCode.Translate(RnaBase.U, RnaBase.G, RnaBase.G));
        Assert.Equal(AminoAcid.K, GeneticCode.Translate(RnaBase.A, RnaBase.A, RnaBase.A));
    }

    [Fact]
    public void KnownDistancesAndScores()
    {
        Assert.Equal(3, Alignment.EditDistance<char>("kitten".ToCharArray(), "sitting".ToCharArray()));
        var result = Alignment.Align(Dna.Parse("GATTACA"), Dna.Parse("GCATGCT").Select(x => x).ToArray(), Scoring.Simple(1, -1, -1));
        Assert.Equal(Rational.Zero, result.Score);
    }

    // every alignment of two words as columns: (i, j) consumed counts
    private static IEnumerable<List<(int I, int J)>> Paths(int i, int j)
    {
        if (i == 0 && j == 0)
        {
            yield return [];
            yield break;
        }

        foreach (var (di, dj) in new[] { (1, 1), (1, 0), (0, 1) })
        {
            if (i >= di && j >= dj)
            {
                foreach (var path in Paths(i - di, j - dj))
                {
                    path.Add((di, dj));
                    yield return path;
                }
            }
        }
    }

    private static Rational Value(string a, string b, List<(int I, int J)> path, Scoring s)
    {
        var total = Rational.Zero;
        int i = 0, j = 0;
        var last = (1, 1);
        foreach (var (di, dj) in path)
        {
            total += di == 1 && dj == 1 ? (a[i] == b[j] ? s.Match : s.Mismatch) : (last == (di, dj) ? s.GapExtend : s.GapOpen);
            (i, j, last) = (i + di, j + dj, (di, dj));
        }

        return total;
    }

    public static TheoryData<string, string> Words => new() { { "ACGT", "AGT" }, { "AAAA", "AA" }, { "GCGA", "CGCA" }, { "TTT", "AAA" }, { "A", "" } };

    [Theory]
    [MemberData(nameof(Words))]
    public void GlobalAndLocalAgreeWithAllAlignments(string a, string b)
    {
        foreach (var scoring in new[] { Scoring.Simple(1, -1, -1), Scoring.Affine(2, -1, -3, -1), Scoring.Simple(1, 0, 0) })
        {
            // brute force over every alignment of the whole words
            var values = Paths(a.Length, b.Length).Select(p => Value(a, b, p, scoring)).ToList();
            var global = Alignment.Align<char>(a.ToCharArray(), b.ToCharArray(), scoring);
            Assert.Equal(values.Max(), global.Score);
            Assert.Equal((BigInteger)values.Count(v => v == values.Max()), global.Count);
            var all = global.All.Select(x => x.ToString()).ToList();
            Assert.Equal((int)global.Count, all.Distinct().Count());

            // local: every pair of segments, paired first and last columns, no prefix or suffix of score <= 0
            var local = new List<Rational>();
            for (var i = 0; i < a.Length; i++)
            {
                for (var j = 0; j < b.Length; j++)
                {
                    for (var k = i + 1; k <= a.Length; k++)
                    {
                        for (var l = j + 1; l <= b.Length; l++)
                        {
                            foreach (var path in Paths(k - i, l - j).Where(p => p[0] == (1, 1) && p[^1] == (1, 1)))
                            {
                                var (x, y) = (a[i..k], b[j..l]);
                                var total = Value(x, y, path, scoring);
                                if (Enumerable.Range(1, path.Count - 1).All(c => Value(x, y, path[..c], scoring) is var head && head > Rational.Zero && total - head > Rational.Zero))
                                {
                                    local.Add(total);
                                }
                            }
                        }
                    }
                }
            }

            var found = Alignment.Align<char>(a.ToCharArray(), b.ToCharArray(), scoring, AlignmentKind.Local);
            var best = local.Where(v => v > Rational.Zero).DefaultIfEmpty(Rational.Zero).Max();
            Assert.Equal(best, found.Score);
            if (best > Rational.Zero)
            {
                Assert.Equal((BigInteger)local.Count(v => v == best), found.Count);
                Assert.Equal((int)found.Count, found.All.Count());
            }
        }
    }

    [Fact]
    public void SemiGlobalOverlap()
    {
        // The overlap CGT of ACGT and CGTA costs nothing outside it: score 3.
        var result = Alignment.Align(Dna.Parse("ACGT"), Dna.Parse("CGTA"), Scoring.Simple(1, -1, -1), AlignmentKind.SemiGlobal);
        Assert.Equal((Rational)3, result.Score);
        Assert.Equal("ACGT-" + Environment.NewLine + "-CGTA", result.Best.ToString());
        Assert.Throws<ArgumentException>(() => Alignment.Align(Dna.Parse("A"), Dna.Parse("A"), Scoring.Simple(1, -1, 1)));
    }
}
