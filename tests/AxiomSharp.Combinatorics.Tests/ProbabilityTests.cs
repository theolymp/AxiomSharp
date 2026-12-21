using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

/// <summary>Combinatorial probability; expected values derived by counting in the comments.</summary>
public class ProbabilityTests
{
    private static readonly FiniteProbabilitySpace<int> Die = FiniteProbabilitySpace<int>.Uniform(Enumerable.Range(1, 6));

    [Fact]
    public void Laplace_TwoDiceSumSeven()
    {
        // 6 of the 36 ordered pairs have sum 7: (1,6), (2,5), ..., (6,1)
        Assert.Equal(new Rational(1, 6), Probability.Laplace(6, 36));
        var pairs = from a in Enumerable.Range(1, 6) from b in Enumerable.Range(1, 6) select (a, b);
        Assert.Equal(new Rational(1, 6), Probability.Laplace(pairs, p => p.a + p.b == 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => Probability.Laplace(7, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => Probability.Laplace(0, 0));
    }

    [Fact]
    public void Rules_ComplementUnionConditional()
    {
        // One die: A = even {2,4,6}, B = at least 4 {4,5,6}, A and B = {4,6}
        var pA = new Rational(1, 2); var pB = new Rational(1, 2); var pAB = new Rational(1, 3);
        Assert.Equal(new Rational(2, 3), Probability.Union(pA, pB, pAB));       // {2,4,5,6}
        Assert.Equal(new Rational(1, 2), Probability.Complement(pA));
        Assert.Equal(new Rational(2, 3), Probability.Conditional(pAB, pB));     // {4,6} within {4,5,6}
        Assert.Equal(pAB, Probability.Intersection(pB, new Rational(2, 3)));
        Assert.Throws<ArgumentException>(() => Probability.Conditional(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Probability.Complement(new Rational(3, 2)));
    }

    [Fact]
    public void AtLeastOneSixInFourRolls()
    {
        // 1 - (5/6)^4 = 1 - 625/1296 = 671/1296 (slightly above 1/2)
        Assert.Equal(new Rational(671, 1296), Probability.AtLeastOnce(new Rational(1, 6), 4));
    }

    [Fact]
    public void Bayes_DiagnosticTest()
    {
        // Prevalence 1 %, sensitivity 99 %, false-positive rate 5 %:
        // P(+) = 0.01 * 0.99 + 0.99 * 0.05 = 0.0099 + 0.0495 = 0.0594, P(D | +) = 0.0099 / 0.0594 = 1/6
        var posterior = Probability.Bayes(new Rational(1, 100), new Rational(99, 100), new Rational(5, 100));
        Assert.Equal(new Rational(1, 6), posterior);
    }

    [Fact]
    public void TotalProbabilityAndBayes_TwoUrns()
    {
        // A fair coin picks urn 1 (2 red, 3 white) or urn 2 (4 red, 1 white); one ball is drawn.
        // P(red) = 1/2 * 2/5 + 1/2 * 4/5 = 3/5; P(urn 2 | red) = (1/2 * 4/5) / (3/5) = 2/3
        Rational[] priors = [new(1, 2), new(1, 2)];
        Rational[] likelihoods = [new(2, 5), new(4, 5)];
        Assert.Equal(new Rational(3, 5), Probability.TotalProbability(priors, likelihoods));
        var posteriors = Probability.Bayes(priors, likelihoods);
        Assert.Equal(new Rational(1, 3), posteriors[0]);
        Assert.Equal(new Rational(2, 3), posteriors[1]);
        Assert.Throws<ArgumentException>(() => Probability.TotalProbability([new(1, 2)], [new(1, 2)])); // not a partition
    }

    [Fact]
    public void Bayes_StepsAreRecorded()
    {
        var solution = Steps.Capture(() => Probability.Bayes(new Rational(1, 100), new Rational(99, 100), new Rational(5, 100)));
        Assert.Equal(new Rational(1, 6), solution.Value);
        Assert.Contains(solution.Steps, s => s.Rule == "Bayes");
        Assert.Contains(solution.Steps, s => s.Rule == "total probability");
    }

    [Fact]
    public void UrnWithReplacementIsBinomial()
    {
        // 3 red of 10, 5 draws with replacement, exactly 2 red: C(5,2) (3/10)^2 (7/10)^3 = 10 * 9/100 * 343/1000 = 3087/10000
        Assert.Equal(new Rational(3087, 10000), Probability.UrnWithReplacement(10, 3, 5, 2));
        // The probabilities of k = 0..5 sum to 1 (binomial theorem)
        var sum = Enumerable.Range(0, 6).Aggregate(Rational.Zero, (s, k) => s + Probability.UrnWithReplacement(10, 3, 5, k));
        Assert.Equal(Rational.One, sum);
    }

    [Fact]
    public void UrnWithoutReplacementIsHypergeometric()
    {
        // Lottery 6 of 49, exactly 3 right: C(6,3) C(43,3) / C(49,6) = 20 * 12341 / 13983816
        Assert.Equal(new Rational(20 * 12341, 13983816), Probability.UrnWithoutReplacement(49, 6, 6, 3));
        Assert.Equal(new Rational(1, 13983816), Probability.UrnWithoutReplacement(49, 6, 6, 6));
        Assert.Equal(Rational.Zero, Probability.UrnWithoutReplacement(5, 2, 3, 3));   // only 2 marked balls

        // Cross-check by enumeration: urn {R,R,R,W,W}, draw 2: 6 of the C(5,2) = 10 subsets have one red ball
        var balls = new[] { "R1", "R2", "R3", "W1", "W2" };
        var subsets = Combinations.GenerateWithoutRepetition(balls, 2);
        var enumerated = Probability.Laplace(subsets, s => s.Count(b => b[0] == 'R') == 1);
        Assert.Equal(new Rational(3, 5), enumerated);
        Assert.Equal(enumerated, Probability.UrnWithoutReplacement(5, 3, 2, 1));
    }

    [Fact]
    public void SeveralColours()
    {
        // 5 red, 3 blue, 2 green; draw 4 without replacement, (2, 1, 1): C(5,2) C(3,1) C(2,1) / C(10,4) = 60/210 = 2/7
        Assert.Equal(new Rational(2, 7), Probability.MultivariateHypergeometric([5, 3, 2], [2, 1, 1]));
        // A die rolled 6 times shows every face once: 6!/(1!...1!) * (1/6)^6 = 720/46656 = 5/324
        var sixth = new Rational(1, 6);
        Assert.Equal(new Rational(5, 324), Probability.Multinomial([sixth, sixth, sixth, sixth, sixth, sixth], [1, 1, 1, 1, 1, 1]));
        Assert.Throws<ArgumentException>(() => Probability.Multinomial([new(1, 2)], [1]));
    }

    [Fact]
    public void BirthdayProblem()
    {
        // 23 people: 1 - 365*364*...*343 / 365^23 = 0.507297234323985... (the classical value just above 1/2)
        var p = Probability.SharedBirthday(23);
        Assert.True(Math.Abs(p.ToDouble() - 0.5072972343239857) < 1e-12);
        Assert.True(Probability.SharedBirthday(22) < new Rational(1, 2));   // 0.4756...
        Assert.Equal(Rational.One, Probability.SharedBirthday(366));        // pigeonhole principle
        // Small exact case: 2 people, 3 days: 1 - (3*2)/9 = 1/3
        Assert.Equal(new Rational(1, 3), Probability.SharedBirthday(2, 3));
    }

    [Fact]
    public void Independence_DiceEvents()
    {
        var two = Die.Product(Die);
        Func<(int, int), bool> firstEven = o => o.Item1 % 2 == 0;
        // Sum 7: P = 1/6, P(first even and sum 7) = |{(2,5),(4,3),(6,1)}|/36 = 1/12 = 1/2 * 1/6 -> independent
        Assert.True(two.AreIndependent(firstEven, o => o.Item1 + o.Item2 == 7));
        // Sum 8: P = 5/36, P(first even and sum 8) = |{(2,6),(4,4),(6,2)}|/36 = 1/12 != 5/72 -> dependent
        Assert.False(two.AreIndependent(firstEven, o => o.Item1 + o.Item2 == 8));
        Assert.True(Probability.AreIndependent(new Rational(1, 2), new Rational(1, 6), new Rational(1, 12)));
    }

    [Fact]
    public void Independence_PairwiseButNotMutual()
    {
        // Two fair coins: A = first heads, B = second heads, C = both equal. Each has probability 1/2, every pair
        // intersects in one outcome (1/4 = 1/2 * 1/2), but A and B and C = {HH} has 1/4 != 1/8.
        var coin = FiniteProbabilitySpace<bool>.Uniform([true, false]);
        var two = coin.Product(coin);
        Func<(bool, bool), bool> a = o => o.Item1, b = o => o.Item2, c = o => o.Item1 == o.Item2;
        Assert.True(two.AreIndependent(a, b));
        Assert.True(two.AreIndependent(a, c));
        Assert.True(two.AreIndependent(b, c));
        Assert.False(two.AreMutuallyIndependent(a, b, c));
        Assert.True(two.AreMutuallyIndependent(a, b));
    }

    [Fact]
    public void FiniteSpace_ConditionalProbability()
    {
        // Two children (boy/girl equally likely, independent): P(two boys | at least one boy) = (1/4) / (3/4) = 1/3
        var families = FiniteProbabilitySpace<string>.Uniform(["BB", "BG", "GB", "GG"]);
        Assert.Equal(new Rational(1, 3), families.P(f => f == "BB", f => f.Contains('B')));
        Assert.Equal(new Rational(3, 4), families.P(f => f.Contains('B')));
        Assert.Throws<ArgumentException>(() => families.P(f => true, f => f == "XX"));
    }

    [Fact]
    public void FiniteSpace_RandomVariables()
    {
        var two = Die.Product(Die);
        Func<(int, int), Rational> sum = o => o.Item1 + o.Item2;
        // E[X1 + X2] = 7/2 + 7/2 = 7; Var = 2 * Var(X1) = 2 * (91/6 - 49/4) = 2 * 35/12 = 35/6
        Assert.Equal(new Rational(7), two.Expectation(sum));
        Assert.Equal(new Rational(35, 6), two.Variance(sum));
        var distribution = two.Distribution(o => o.Item1 + o.Item2);
        Assert.Equal(11, distribution.Count);
        Assert.Equal(new Rational(1, 6), distribution[7]);
        Assert.Equal(new Rational(1, 36), distribution[12]);

        // A loaded die given by its weights
        var loaded = new FiniteProbabilitySpace<int>(new Dictionary<int, Rational> { [1] = new(1, 2), [6] = new(1, 2) });
        Assert.Equal(new Rational(7, 2), loaded.Expectation(x => x));
        Assert.Throws<ArgumentException>(() => new FiniteProbabilitySpace<int>(new Dictionary<int, Rational> { [1] = new(1, 2) }));
    }
}
