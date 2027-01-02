using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>The interval rule of the gamma function, seen through certified roots.</summary>
public class GammaEnclosureTests
{
    // Gamma(x) = Gamma(t) has the root t; between two poles left of 0, and right of 0, every other root is found too:
    // the signs of Gamma(x) - v sampled with 50 digits change exactly next to the returned roots
    [Fact]
    public void RootsAgreeWithSampledSigns()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var x = Var.New();
        var random = new Random(1137);
        for (int i = 0; i < 40; i++)
        {
            int left = random.Next(-4, 2);
            var (low, high) = left > 0 ? (new Rational(1, 10), new Rational(6)) : (left - 1 + new Rational(1, 20), left - new Rational(1, 20));
            var v = (left > 0 || left % 2 == 0 ? 1 : -1) * new Rational(random.Next(1, 60), 7);
            var f = Fn.Gamma(x) - v;

            var found = CertifiedRoots.Find(f, x, low, high);

            Assert.True(found.IsComplete, $"{f} on [{low}, {high}]: {found}");
            Rational At(Rational t) => RationalSpecialFunctions.Gamma(t, 50) - v;
            int previous = At(low).Numerator.Sign, changes = 0;
            var before = low;
            for (int k = 1; k <= 60; k++)
            {
                var t = low + (high - low) * new Rational(k, 60);
                int sign = At(t).Numerator.Sign;
                if (sign != previous)
                {
                    changes++;
                    Assert.Contains(found.Roots, r => r.Value >= before && r.Value <= t);
                }

                (before, previous) = (t, sign);
            }

            Assert.Equal(changes, found.Roots.Length);
        }
    }
}
