using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Antiderivatives of arcoth, arsech and arcsch.</summary>
public class AreaFunctionIntegralTests
{
    // the derivative of the antiderivative is compared with the function by central differences, which is independent
    // of the differentiation rules
    [Fact]
    public void DifferenceQuotientsOfTheAntiderivativeGiveTheFunction()
    {
        var x = Var.New();
        var random = new Random(91);
        var h = new Rational(1, 10_000_000);
        var cases = new (Expression F, Func<Random, Rational> Point)[]
        {
            (Fn.Acoth(x), r => (r.Next(2) == 0 ? -1 : 1) * new Rational(r.Next(110, 900), 100)),
            (Fn.Asech(x), r => new Rational(r.Next(5, 95), 100)),
            (Fn.Acsch(x), r => (r.Next(2) == 0 ? -1 : 1) * new Rational(r.Next(10, 500), 100)),
        };
        foreach (var (f, point) in cases)
        {
            var integral = f.Integrate(x);
            for (int i = 0; i < 70; i++)
            {
                var at = point(random);
                var slope = (integral.Evaluate((x.Name, at + h)) - integral.Evaluate((x.Name, at - h))) / (2 * h);
                Assert.Equal(f.Evaluate((x.Name, at)).ToDouble(), slope.ToDouble(), 1e-7);
            }
        }
    }
}
