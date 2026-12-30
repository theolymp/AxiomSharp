using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Transforms with decaying factors, compared with the trapezoidal rule for $\int f(t)e^{-i\omega t}\,dt$.</summary>
public class FourierDecayTests
{
    private static readonly VariableExpression t = new("t");
    private static readonly VariableExpression w = new("w");

    private static double Value(Expression e, params (string Name, Rational Value)[] at)
    {
        var context = EvaluationContext.Empty.WithDigits(25);
        foreach (var (name, value) in at)
        {
            context = context.With(name, value);
        }

        return e.Evaluate(context).ToDouble();
    }

    [Fact]
    public void Gaussian_over_a_quadratic()
    {
        var f = Expression.Exp(-(t * t)) / (t * t + 4);
        var F = Transforms.Fourier.Transform(f, t, w);
        foreach (var omega in new[] { 0.0, 0.5, 3.0 })
        {
            // the integrand is analytic in the strip |Im t| < 2 and decays like a Gaussian
            var sum = 0.0;
            const double h = 0.1;
            for (var x = -8.0; x <= 8.0; x += h)
            {
                sum += h * Math.Exp(-x * x) / (x * x + 4) * Math.Cos(omega * x);
            }

            Assert.Equal(sum, Value(F.Real, ("w", Rational.FromDouble(omega))), 1e-9);
        }
    }

    [Fact]
    public void Decay_rates_given_by_letters_need_a_proof_of_their_sign()
    {
        var scope = new SymbolScope();
        var a = scope.Variable("a", Domain.PositiveReals);
        var gauss = Transforms.Fourier.Transform(Expression.Exp(-a * t * t), t, w);
        // √(π/a) e^{-ω²/(4a)} at a = 2, ω = 1
        Assert.Equal(Math.Sqrt(Math.PI / 2) * Math.Exp(-0.125), Value(gauss.Real, ("a", 2), ("w", 1)), 1e-12);
        var two = Transforms.Fourier.Transform(Expression.Exp(-a * Expression.Abs(t)), t, w);
        Assert.Equal(4.0 / 5, Value(two.Real, ("a", 2), ("w", 1)), 1e-12);
        var one = Transforms.Fourier.Transform(Expression.Function("heaviside", t) * Expression.Exp(-a * t), t, w);
        Assert.Equal(2.0 / 5, Value(one.Real, ("a", 2), ("w", 1)), 1e-12);
        Assert.Equal(-1.0 / 5, Value(one.Imaginary, ("a", 2), ("w", 1)), 1e-12);

        var b = new VariableExpression("b");
        Assert.Contains("\u222b", Transforms.Fourier.Transform(Expression.Exp(-b * t * t), t, w).ToString());
    }
}
