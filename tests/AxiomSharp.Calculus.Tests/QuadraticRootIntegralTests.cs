using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class QuadraticRootIntegralTests
{
    private static readonly VariableExpression x = Expression.Variable("x");

    // F' = f checked at several points inside the domain (numerical derivative of F against f)
    private static void Check(Expression f, params double[] points)
    {
        var F = Antiderivatives.TryIntegrate(f, x);
        Assert.NotNull(F);
        foreach (var p in points)
        {
            double At(Expression e, double v) => e.Substitute(x, Rational.FromDouble(v)).Evaluate().ToDouble();
            const double h = 1e-5;
            Assert.Equal(At(f, p), (At(F!, p + h) - At(F!, p - h)) / (2 * h), 1e-6);
        }
    }

    [Fact]
    public void Complex_poles_with_the_root_of_a_quadratic()
    {
        // ∫ dx/((x² + 1)√(x² + 2)) = arctan(x/√(x² + 2))
        Check(1 / ((x * x + 1) * Expression.Sqrt(x * x + 2)), -1.5, 0.3, 2);
        // a shifted root, a complex pair x² + x + 1 and an odd part: x/((x² + x + 1)√(x² + 2x + 3))
        Check(x / ((x * x + x + 1) * Expression.Sqrt(x * x + 2 * x + 3)), -2, 0.5, 1.7);
        // a root under the fraction line of a negative leading coefficient: 1/((x² + 4)√(1 - x²)) on (-1, 1)
        Check(1 / ((x * x + 4) * Expression.Sqrt(1 - x * x)), -0.6, 0.1, 0.8);
        // the root in the numerator: √(x² + 1)/(x² + 3)
        Check(Expression.Sqrt(x * x + 1) / (x * x + 3), -1, 0.4, 3);
    }
}
