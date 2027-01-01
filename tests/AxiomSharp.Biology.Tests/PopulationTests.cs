using Xunit;

namespace AxiomSharp.Biology.Tests;

public class PopulationTests
{
    private static Expression C(Rational value) => Expression.Constant(value);

    [Fact]
    public void NeutralFixation()
    {
        Assert.Equal(C(new Rational(3, 10)), new Moran(10).FixationProbability(3));
        Assert.Equal(C(new Rational(3, 8)), new WrightFisher(8).FixationProbability(3));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    [InlineData(1, 1)]
    public void MoranClosedFormsAgreeWithTheChain(int numerator, int denominator)
    {
        var r = new Rational(numerator, denominator);
        var model = new Moran(6, C(r));
        var absorption = model.Chain().AbsorptionProbabilities();
        var column = absorption.RecurrentClasses.ToList().FindIndex(c => c.Contains(6));
        var times = model.Chain().ExpectedAbsorptionTimes();
        for (var i = 1; i < 6; i++)
        {
            Assert.Equal(C(absorption.Probabilities[i - 1, column]), model.FixationProbability(i));
            Assert.Equal(C(times[i]), model.ExpectedAbsorptionTime(i));
        }

        if (r != Rational.One)
        {
            var expected = (Rational.One - (Rational.One / r)) / (Rational.One - Rational.Pow(Rational.One / r, 6));
            Assert.Equal(C(expected), model.FixationProbability());
        }
    }

    [Fact]
    public void FitnessWithALetter()
    {
        var model = new Moran(5, Expression.Variable("r"));
        var numeric = new Moran(5, 3);
        Assert.Equal(numeric.FixationProbability(2), model.FixationProbability(2).Substitute("r", 3).Simplify());
        Assert.Equal(numeric.ExpectedAbsorptionTime(2), model.ExpectedAbsorptionTime(2).Substitute("r", 3).Simplify());
        Assert.Equal(new Rational(2, 5), model.FixationProbability(2).Evaluate(("r", 1)));
        Assert.Throws<NotSupportedException>(() => model.Chain());
        Assert.Throws<ArgumentOutOfRangeException>(() => new Moran(5, 0));
    }

    [Fact]
    public void WrightFisherRoundedAgreesWithExact()
    {
        var model = new WrightFisher(12, new Rational(11, 10));
        var chain = model.Chain().AbsorptionProbabilities();
        var column = chain.RecurrentClasses.ToList().FindIndex(c => c.Contains(12));
        var times = model.Chain().ExpectedAbsorptionTimes();
        var tolerance = Rational.Pow(new Rational(1, 10), 40);
        foreach (var i in new[] { 1, 6, 11 })
        {
            Assert.Equal(C(chain.Probabilities[i - 1, column]), model.FixationProbability(i));
            Assert.Equal(C(times[i]), model.ExpectedAbsorptionTime(i));
            Assert.True(Rational.Abs(model.FixationProbability(i, 40) - chain.Probabilities[i - 1, column]) < tolerance);
            Assert.True(Rational.Abs(model.ExpectedAbsorptionTime(i, 40) - times[i]) < tolerance);
        }

        var large = new WrightFisher(71, 2);
        Assert.Contains("digits", Assert.Throws<NotSupportedException>(() => large.FixationProbability()).Message);
        Assert.Throws<NotSupportedException>(() => large.ExpectedAbsorptionTime());
    }

    [Fact]
    public void WrightFisherWithSelectionAndHeterozygosity()
    {
        // Two copies, one is A with fitness 2: the next generation draws A with 2/3 twice, fixation 4/9, loss 1/9, mixed 4/9.
        var model = new WrightFisher(2, 2);
        Assert.Equal(C(new Rational(4, 5)), model.FixationProbability());
        Assert.Equal(C(new Rational(9, 5)), model.ExpectedAbsorptionTime());
        Assert.Equal([new Rational(1, 2), new Rational(2, 9)], model.Heterozygosity(1, 1).ToArray());

        // neutral: H shrinks by 1 - 1/M (Wright-Fisher) and 1 - 2/N^2 (Moran); compared with the chain
        foreach (PopulationModel neutral in new PopulationModel[] { new WrightFisher(6), new Moran(6) })
        {
            var distribution = neutral.Chain().DistributionAfter([0, 0, 1, 0, 0, 0, 0], 3);
            var h = Enumerable.Range(0, 7).Aggregate(Rational.Zero, (s, i) => s + (distribution[i] * new Rational(2 * i * (6 - i), 36)));
            Assert.Equal(h, neutral.Heterozygosity(2, 3)[3]);
        }
    }
}
