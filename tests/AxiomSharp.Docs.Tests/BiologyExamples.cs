using AxiomSharp.Biology;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class BiologyExamples
{
    [Fact]
    public void Sequences()
    {
        #region Sequences
        var dna = Dna.Parse("ATGGCCTAA");
        var other = dna.ReverseComplement();                        // TTAGGCCAT
        var protein = dna.Transcribe().Translate();                 // MA
        var result = Alignment.Align(Dna.Parse("GATTACA"), Dna.Parse("GCATGCT"), Scoring.Simple(1, -1, -1));
        var (score, count) = (result.Score, result.Count);          // 0, the number of best alignments
        var distance = Alignment.EditDistance<char>("kitten".ToCharArray(), "sitting".ToCharArray()); // 3
        #endregion

        Assert.Equal(Dna.Parse("TTAGGCCAT"), other);
        Assert.Equal(Protein.Parse("MA"), protein);
        Assert.Equal((Rational.Zero, result.All.Count()), (score, (int)count));
        Assert.Equal(3, distance);
    }

    [Fact]
    public void Heredity()
    {
        #region Heredity
        var a = Gene.Simple("seed shape", "A", "a");
        var b = Gene.Simple("seed colour", "B", "b");
        var r = Expression.Variable("r");
        var parent = Parent.Linked((a.Dominant, b.Dominant), (a.Recessive, b.Recessive), r);
        var cross = Cross.Of(parent, parent);
        var recessive = cross.Phenotype(GenePair.Of(a.Recessive, a.Recessive), GenePair.Of(b.Recessive, b.Recessive)); // (1 - r)^2/4
        var exact = HardyWeinberg.ExactTest(new[,] { { 10, 2 }, { 0, 10 } });

        var family = new Pedigree();
        var (mother, father) = (family.Add("mother"), family.Add("father"));
        var (son, daughter) = (family.Add("son", mother, father), family.Add("daughter", mother, father));
        var f = family.Inbreeding(family.Add("child", daughter, son)); // 1/4
        #endregion

        Assert.Equal(new Rational(81, 400), recessive.Evaluate(("r", new Rational(1, 10))));
        Assert.True(exact < new Rational(1, 1000));
        Assert.Equal(new Rational(1, 4), f);
    }

    [Fact]
    public void Populations()
    {
        #region Populations
        var moran = new Moran(10, 2);
        var fixation = moran.FixationProbability();                  // 512/1023
        var symbolic = new Moran(3, Expression.Variable("r")).FixationProbability();
        var time = new WrightFisher(2, 2).ExpectedAbsorptionTime();  // 9/5
        var rounded = new WrightFisher(200, new Rational(11, 10)).FixationProbability(1, 20);
        var heterozygosity = new WrightFisher(8).Heterozygosity(4, 2); // 1/2, 7/16, 49/128
        #endregion

        Assert.InRange(rounded, new Rational(1, 6), new Rational(1, 5));
        Assert.Equal(Expression.Constant(new Rational(512, 1023)), fixation);
        Assert.Equal(new Rational(1, 3), symbolic.Evaluate(("r", 1)));
        Assert.Equal(Expression.Constant(new Rational(9, 5)), time);
        Assert.Equal([new Rational(1, 2), new Rational(7, 16), new Rational(49, 128)], heterozygosity.ToArray());
    }
}
