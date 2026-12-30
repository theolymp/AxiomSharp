using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Third-kind integrals with a pole that is linear in sine or cosine, compared with Simpson's rule.</summary>
public class EllipticTrigPoleTests
{
    private static readonly VariableExpression x = new("x");

    // a = 3, b = 1 gives D < 0 (sine, m = 1/2) and D > 0 (cosine); m = 1/9 with the sine gives D = 0
    [Theory]
    [InlineData(3, 1, "1/2", false)]
    [InlineData(3, 1, "1/2", true)]
    [InlineData(3, -2, "1/5", false)]
    [InlineData(2, 1, "1/4", false)]
    [InlineData(-3, 1, "1/2", true)]
    public void Matches_quadrature(int a, int b, string modulus, bool cosine)
    {
        var parts = modulus.Split('/');
        var m = new Rational(int.Parse(parts[0]), int.Parse(parts[1]));
        var T = cosine ? Expression.Cos(x) : Expression.Sin(x);
        var root = Expression.Sqrt(1 - Expression.Constant(m) * Expression.Pow(Expression.Sin(x), Expression.Constant(2)));
        var f = 1 / ((a + b * T) * root);
        var F = f.Integrate(x);
        Assert.NotNull(F);

        double At(Expression e, double v) => e.Evaluate(EvaluationContext.Empty.WithDigits(20).With("x", Rational.FromDouble(v))).ToDouble();

        // over a range that crosses π/2 and π: the antiderivative must have no jumps
        const int n = 400;
        const double end = 4.0;
        var sum = At(f, 0) + At(f, end);
        for (var i = 1; i < n; i++)
        {
            sum += (i % 2 == 1 ? 4 : 2) * At(f, end * i / n);
        }

        Assert.Equal(sum * end / n / 3, At(F!, end) - At(F!, 0), 1e-8);
    }
}
