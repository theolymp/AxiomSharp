using System.Numerics;
using AxiomSharp.Languages;

namespace AxiomSharp.Languages.Tests;

public class CountingTests
{
    // words over {0,1} without "11": the last letter is 0 (any shorter word before) or "01", so a(n) = a(n-1) + a(n-2)
    private static FiniteAutomaton<char> NoDoubleOne() => Regular.Parse("(0|10)*1?").ToAutomaton();

    [Fact]
    public void Fibonacci()
    {
        var automaton = NoDoubleOne();
        Assert.Equal([1, 2, 3, 5, 8, 13, 21], Enumerable.Range(0, 7).Select(n => (int)automaton.CountWords(n)));
        var recurrence = automaton.Recurrence();
        Assert.Equal([1, 1], recurrence.Coefficients.Select(c => (int)c));

        // (1 + x) / (1 - x - x^2)
        var g = automaton.GeneratingFunction();
        Assert.Equal([1, 1], g.Numerator.Select(c => (int)c));
        Assert.Equal([1, -1, -1], g.Denominator.Select(c => (int)c));

        var closed = automaton.ClosedForm()!;
        Assert.Equal(automaton.CountWords(90), closed.At(90));
        Assert.Equal(2, closed.Terms.Length);

        // the golden ratio 1.6180339887...
        var phi = automaton.GrowthRate().Evaluate();
        Assert.True(Math.Abs(phi.ToDouble() - 1.6180339887498949) < 1e-12);
    }

    [Fact]
    public void NoTwoEqualNeighbours()
    {
        // 3 letters: 3 choices for the first letter, 2 for every further one
        var b = new AutomatonBuilder<char>('a', 'b', 'c');
        var start = b.Add(accepting: true);
        var after = "abc".Select(c => b.Add(accepting: true, name: c.ToString())).ToList();
        b.Start(start);
        for (var i = 0; i < 3; i++)
        {
            b[start, "abc"[i]] = after[i];
            for (var j = 0; j < 3; j++)
            {
                if (i != j)
                {
                    b[after[i], "abc"[j]] = after[j];
                }
            }
        }

        var automaton = b.Build();
        Assert.Equal(BigInteger.One, automaton.CountWords(0));
        for (var n = 1; n < 30; n++)
        {
            Assert.Equal(3 * BigInteger.Pow(2, n - 1), automaton.CountWords(n));
        }

        // beyond the direct iteration: the powers of the recurrence
        Assert.Equal(3 * BigInteger.Pow(2, 29_999), automaton.CountWords(30_000));
        Assert.Equal(new Rational(2), automaton.GrowthRate().Evaluate());
        var closed = automaton.ClosedForm()!;

        // the recurrence a(n) = 2 a(n-1) starts at n = 2, as a(1) = 3 is not 2 a(0)
        Assert.Equal(2, closed.From);
        Assert.Equal(3 * BigInteger.Pow(2, 39), closed.At(40));
    }

    [Fact]
    public void LargeLengthsByPowersMatchTheIteration()
    {
        // direct count below 20000, powers of the recurrence above; Fibonacci F(n+2) by doubling as the reference
        static (BigInteger F, BigInteger Next) Fib(int n)
        {
            if (n == 0)
            {
                return (0, 1);
            }

            var (a, b) = Fib(n / 2);
            var (c, d) = (a * ((2 * b) - a), (a * a) + (b * b));
            return n % 2 == 0 ? (c, d) : (d, c + d);
        }

        Assert.Equal(Fib(10_002).F, NoDoubleOne().CountWords(10_000));
        Assert.Equal(Fib(50_002).F, NoDoubleOne().CountWords(50_000));
    }

    [Fact]
    public void CountsAgainstBruteForce()
    {
        var random = new Random(5);
        var words = Brute.Words("ab", 9).ToList();
        for (var round = 0; round < 100; round++)
        {
            var e = Brute.Random(random, 4);
            var automaton = e.ToAutomaton("ab");
            var accepted = words.Where(w => Brute.Matches(e, w)).ToList();
            var counts = Enumerable.Range(0, 10).Select(n => new BigInteger(accepted.Count(w => w.Length == n))).ToArray();
            Assert.Equal(counts, Enumerable.Range(0, 10).Select(n => automaton.CountWords(n)).ToArray());

            var recurrence = automaton.Recurrence();
            for (var n = recurrence.From; n < 10; n++)
            {
                var sum = recurrence.Coefficients.Select((c, i) => c * counts[n - 1 - i]).Aggregate(BigInteger.Zero, (x, y) => x + y);
                Assert.Equal(counts[n], sum);
            }

            if (automaton.ClosedForm() is { } closed)
            {
                for (var n = closed.From; n < 10; n++)
                {
                    Assert.Equal(counts[n], closed.At(n));
                }
            }

            Assert.Equal(accepted.Where(w => w.Length <= 5), automaton.Words().TakeWhile(w => w.Length <= 5).Select(w => new string([.. w])));
        }
    }

    [Fact]
    public void PolynomialFactorsAndRepeatedRoots()
    {
        // a* b*: n+1 words of length n, root 1 twice
        var automaton = Regular.Parse("a*b*").ToAutomaton();
        var closed = automaton.ClosedForm()!;
        Assert.Contains(closed.Terms, t => t.Power == 1);
        Assert.Equal(1001, closed.At(1000));
        Assert.Equal(new Rational(1), automaton.GrowthRate().Evaluate());
    }

    [Fact]
    public void RootsBeyondSquareRoots()
    {
        // no "111": a(n) = a(n-1) + a(n-2) + a(n-3), the tribonacci constant 1.839286755214161...
        var automaton = Regular.Parse("(0|10|110)*(ε|1|11)").ToAutomaton();
        Assert.Equal([1, 1, 1], automaton.Recurrence().Coefficients.Select(c => (int)c));
        Assert.Null(automaton.ClosedForm());
        var rate = Assert.IsType<AxiomSharp.Core.Solving.RootOfExpression>(automaton.GrowthRate());
        Assert.True(Math.Abs(rate.Approximate(20).Value.Re.ToDouble() - 1.839286755214161) < 1e-12);
    }

    [Fact]
    public void FiniteAndEmptyLanguages()
    {
        var finite = Regular.Parse("ab|c").ToAutomaton();
        Assert.Equal(["c", "ab"], finite.Words().Select(w => new string([.. w])));
        Assert.Equal(BigInteger.Zero, finite.CountWords(100_000));
        Assert.Empty(finite.Recurrence().Coefficients);
        Assert.Equal(Rational.Zero, finite.GrowthRate().Evaluate());

        var none = Regular.Empty<char>().ToAutomaton();
        Assert.Empty(none.Words());
        Assert.Empty(none.GeneratingFunction().Numerator);
        Assert.Null(none.RandomWord(3, new Random(1)));
    }

    [Fact]
    public void LongWordsAreEnumeratedWithoutRecursion()
        => Assert.Equal(20_000, Regular.Parse("a*").ToAutomaton().Words().Skip(20_000).First().Length);

    [Fact]
    public void RandomWordsAreUniform()
    {
        // 8 words of length 4 without "11"; 8000 draws give about 1000 each, standard deviation 30
        var automaton = NoDoubleOne();
        var random = new Random(1);
        var drawn = Enumerable.Range(0, 8000).Select(_ => new string([.. automaton.RandomWord(4, random)!.Value])).GroupBy(w => w).ToList();
        Assert.Equal(8, drawn.Count);
        Assert.All(drawn, g => Assert.InRange(g.Count(), 850, 1150));
        Assert.True(automaton.Accepts(automaton.RandomWord(2000, random)!.Value));
    }
}
