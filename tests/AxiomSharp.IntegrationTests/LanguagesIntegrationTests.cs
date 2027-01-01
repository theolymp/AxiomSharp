using AxiomSharp.Combinatorics;
using AxiomSharp.Languages;

namespace AxiomSharp.IntegrationTests;

public class LanguagesIntegrationTests
{
    [Fact]
    public void WordCountsAreFibonacciNumbersAndTheGrowthRateSolvesTheirEquation()
    {
        // binary words without "11": F(n+2) of length n, growing with the positive root of x^2 - x - 1
        var automaton = Regular.Parse("(0|10)*1?").ToAutomaton();
        for (var n = 0; n <= 80; n++)
        {
            Assert.Equal(DiscreteStructures.Fibonacci(n + 2), automaton.CountWords(n));
        }

        var rate = automaton.GrowthRate().Evaluate();
        var residual = (rate * rate) - rate - 1;
        Assert.True(Math.Abs(residual.ToDouble()) < 1e-12);
    }
}
