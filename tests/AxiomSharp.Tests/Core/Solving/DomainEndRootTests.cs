using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Sums of monotone terms that vanish together at an end of the domain, where the derivative is unbounded.</summary>
public class DomainEndRootTests
{
    // every term vanishes at r and grows with t = s (x - r) >= 0, s = +-1: the sum is 0 at r and positive beyond it
    [Fact]
    public void SumsOfGrowingTermsAreZeroOnlyAtTheEnd()
    {
        var x = Var.New();
        var random = new Random(1135);
        for (int i = 0; i < 50; i++)
        {
            var r = new Rational(random.Next(-6, 7), 2);
            int s = random.Next(2) == 0 ? 1 : -1, sign = random.Next(2) == 0 ? 1 : -1;
            Expression t = s * (x - r);
            Expression Term(int kind) => kind switch
            {
                0 => Fn.Sqrt(t),
                1 => Fn.Acosh(1 + t),
                2 => Fn.Ln(1 + t),
                _ => random.Next(1, 5) * t,
            };
            var sum = sign * (Term(random.Next(2)) + Term(random.Next(4)));

            var positive = sign > 0 ? (sum > 0).Solve(x) : (sum < 0).Solve(x);
            var notPositive = sign > 0 ? (sum <= 0).Solve(x) : (sum >= 0).Solve(x);
            var zero = sum.EqualTo(0).Solve(x);

            foreach (var d in new[] { new Rational(-7, 3), new Rational(-1, 1000), Rational.Zero, new Rational(1, 1000), new Rational(9, 4) })
            {
                var at = r + d;
                int side = s * d.Numerator.Sign;
                Assert.True(positive.Contains(at) == side > 0, $"{sum} at {at}: {positive}");
                Assert.True(notPositive.Contains(at) == (d.IsZero), $"{sum} at {at}: {notPositive}");
                Assert.True(zero.Contains(at) == d.IsZero, $"{sum} at {at}: {zero}");
            }
        }
    }

    [Fact]
    public void AnIrrationalEndIsNamedExactly()
    {
        var x = Var.New();

        var result = (Fn.Sqrt(x * x - 2) + Fn.Acosh(x * x - 1) <= 0).Solve(x);

        Assert.Equal("{-sqrt(2)} ∪ {sqrt(2)}", result.ToString());
        Assert.True(result.IsExact);
    }
}
