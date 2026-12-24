using Xunit;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus.Tests;

public class ImproperIrrationalPoleTests
{
    // the poles at pi/2, pi and sqrt(2) lie inside [1/10, 4]; the limits of the antiderivative at the ends alone are finite
    [Fact]
    public void IrrationalPolesInside_AreNotReportedConvergent()
    {
        var x = Expression.Variable("x");
        Expression[] fs = [1 / (Expression.Cos(x) * Expression.Cos(x)), Expression.Tan(x), 1 / Expression.Sin(x), 1 / (x * x - 2)];
        foreach (var f in fs)
        {
            var result = ImproperIntegrals.Evaluate(f, x, new Rational(1, 10), 4);

            Assert.False(result.Converges, f.ToString());
            Assert.Null(result.Value);
        }
    }
}
