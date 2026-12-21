using AxiomSharp.Combinatorics;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the combinatorial probability section of docs/modules/combinatorics.md.</summary>
public class ProbabilityExamples
{
    [Fact]
    public void ClassicalProbability()
    {
        #region ClassicalProbability
        // Laplace: favourable over possible equally likely outcomes
        Rational sumSeven = Probability.Laplace(6, 36);                      // 1/6
        Rational sixInFour = Probability.AtLeastOnce(1.Over(6), 4);  // 1 - (5/6)^4 = 671/1296
        Rational birthday = Probability.SharedBirthday(23);                   // 1 - V(365,23)/365^23 ≈ 0.5073

        // Rules: complement, addition, conditional probability
        Rational union = Probability.Union(1.Over(2), 1.Over(2), 1.Over(3));  // 2/3
        Rational conditional = Probability.Conditional(1.Over(3), 1.Over(2));          // 2/3
        #endregion

        Assert.Equal(new Rational(1, 6), sumSeven);
        Assert.Equal(new Rational(671, 1296), sixInFour);
        Assert.True(Math.Abs(birthday.ToDouble() - 0.5072972343) < 1e-9);
        Assert.Equal(new Rational(2, 3), union);
        Assert.Equal(new Rational(2, 3), conditional);
    }

    [Fact]
    public void BayesTheorem()
    {
        #region BayesTheorem
        // Diagnostic test: prevalence 1 %, sensitivity 99 %, false-positive rate 5 %
        var solution = Steps.Capture(() =>
            Probability.Bayes(1.Over(100), 99.Over(100), 5.Over(100)));
        Rational sick = solution.Value;              // 0.0099 / (0.0099 + 0.0495) = 1/6
        int steps = solution.Steps.Count;            // total probability, then one Bayes step per hypothesis

        // Partition with two urns chosen by a fair coin: P(urn j | red ball)
        Rational[] posteriors = Probability.Bayes([new(1, 2), new(1, 2)], [new(2, 5), new(4, 5)]);  // 1/3, 2/3
        #endregion

        Assert.Equal(new Rational(1, 6), sick);
        Assert.Equal(3, steps);
        Assert.Equal(new Rational(2, 3), posteriors[1]);
    }

    [Fact]
    public void UrnModels()
    {
        #region UrnModels
        // 3 red among 10 balls, 5 draws, exactly 2 red
        Rational with = Probability.UrnWithReplacement(10, 3, 5, 2);       // binomial: 3087/10000
        Rational without = Probability.UrnWithoutReplacement(10, 3, 5, 2); // hypergeometric: C(3,2) C(7,3) / C(10,5) = 105/252 = 5/12
        Rational lotto3 = Probability.UrnWithoutReplacement(49, 6, 6, 3);  // 246820/13983816 ≈ 1.77 %
        Rational colours = Probability.MultivariateHypergeometric([5, 3, 2], [2, 1, 1]);  // 60/210 = 2/7
        #endregion

        Assert.Equal(new Rational(3087, 10000), with);
        Assert.Equal(new Rational(5, 12), without);
        Assert.Equal(new Rational(246820, 13983816), lotto3);
        Assert.Equal(new Rational(2, 7), colours);
    }

    [Fact]
    public void ProbabilitySpaces()
    {
        #region ProbabilitySpaces
        var die = FiniteProbabilitySpace<int>.Uniform([1, 2, 3, 4, 5, 6]);
        var twoDice = die.Product(die);                                     // 36 outcomes, each 1/36

        Rational pSum8 = twoDice.P(o => o.Item1 + o.Item2 == 8);            // 5/36
        Rational given = twoDice.P(o => o.Item1 == 6, o => o.Item1 + o.Item2 >= 10);   // 3/6 = 1/2
        bool independent = twoDice.AreIndependent(o => o.Item1 % 2 == 0, o => o.Item1 + o.Item2 == 7); // true
        Rational mean = twoDice.Expectation(o => o.Item1 + o.Item2);        // 7
        Rational variance = twoDice.Variance(o => o.Item1 + o.Item2);       // 35/6

        // Pairwise independent, but not mutually independent: two coins, A = 1st heads, B = 2nd heads, C = equal
        var coins = FiniteProbabilitySpace<bool>.Uniform([true, false]).Product(FiniteProbabilitySpace<bool>.Uniform([true, false]));
        bool mutual = coins.AreMutuallyIndependent(o => o.Item1, o => o.Item2, o => o.Item1 == o.Item2);  // false
        #endregion

        Assert.Equal(new Rational(5, 36), pSum8);
        Assert.Equal(new Rational(1, 2), given);
        Assert.True(independent);
        Assert.Equal(new Rational(7), mean);
        Assert.Equal(new Rational(35, 6), variance);
        Assert.False(mutual);
    }
}
