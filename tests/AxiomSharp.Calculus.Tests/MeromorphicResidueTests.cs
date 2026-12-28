using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class MeromorphicResidueTests
{
    private readonly VariableExpression z = Expression.Variable("z");

    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    private Expression[] Coefficients(Expression f, Expression center, int min, int max)
    {
        var c = ComplexAnalysis.LaurentCoefficients(f, z, center, min, max);
        Assert.NotNull(c);
        return [.. c];
    }

    [Fact]
    public void Exponential_over_a_power()
    {
        // e^z/z^3 = z^-3 + z^-2 + z^-1/2 + 1/6 + z/24
        var c = Coefficients(Expression.Exp(z) / Expression.Pow(z, new Rational(3)), 0, -3, 1);
        double[] expected = [1, 1, 0.5, 1.0 / 6, 1.0 / 24];
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], Value(c[i]), 14);
        }
    }

    [Fact]
    public void Bernoulli_generating_function_and_trigonometric_quotients()
    {
        // z/(e^z - 1) = 1 - z/2 + z^2/12 - z^4/720 (Bernoulli numbers over n!)
        var b = Coefficients(z / (Expression.Exp(z) - 1), 0, -1, 4);
        double[] expected = [0, 1, -0.5, 1.0 / 12, 0, -1.0 / 720];
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], Value(b[i]), 14);
        }

        // cot z = 1/z - z/3 - z^3/45
        var cot = Coefficients(Expression.Cos(z) / Expression.Sin(z), 0, -1, 3);
        double[] cotExpected = [1, 0, -1.0 / 3, 0, -1.0 / 45];
        for (int i = 0; i < cotExpected.Length; i++)
        {
            Assert.Equal(cotExpected[i], Value(cot[i]), 14);
        }
    }

    [Fact]
    public void Residues_at_multiples_of_pi()
    {
        // sin z = -sin(z - pi), so 1/sin z has residue -1 at pi and +1 at 2 pi
        Assert.Equal(-1, Value(ComplexAnalysis.ResidueCalculus.ResidueAt(1 / Expression.Sin(z), z, Expression.Pi)!), 14);
        Assert.Equal(1, Value(ComplexAnalysis.ResidueCalculus.ResidueAt(1 / Expression.Sin(z), z, 2 * Expression.Pi)!), 14);

        // tan z has residue -1 at pi/2
        Assert.Equal(-1, Value(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Tan(z), z, Expression.Pi / 2)!), 14);

        // 1/(z sin z) at pi: 1/(pi * cos pi) = -1/pi
        Assert.Equal(-1 / Math.PI, Value(ComplexAnalysis.ResidueCalculus.ResidueAt(1 / (z * Expression.Sin(z)), z, Expression.Pi)!), 14);

        // 1/sin^2 z is even about its pole: residue 0
        Assert.Equal(0, Value(ComplexAnalysis.ResidueCalculus.ResidueAt(1 / (Expression.Sin(z) * Expression.Sin(z)), z, Expression.Pi)!), 14);
    }

    [Fact]
    public void Exponential_constant_at_a_rational_centre()
    {
        // e^z/(z-2)^2 = e^2 (1 + w + ...)/w^2 with w = z-2: residue e^2
        var r = ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(z) / Expression.Pow(z - 2, new Rational(2)), z, 2)!;
        Assert.Equal(Math.Exp(2), Value(r), 12);
    }

    [Fact]
    public void Unsupported_inputs_give_null()
    {
        // essential singularity, branch point, unsupported centre, sine at a rational non-zero point, different exponentials
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(Expression.Exp(1 / z)), z, 0));
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Ln(z), z, 0));
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(1 / z, z, Expression.Sqrt(2)));
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(1 / Expression.Sin(z), z, 1));
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt((Expression.Exp(z) + Expression.Exp(z + 1)) / z, z, 0));
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(1 / (Expression.Sin(z) - Expression.Sin(z)), z, 0));
        Assert.Throws<ArgumentException>(() => ComplexAnalysis.LaurentCoefficients(z, z, 0, 2, 1));
    }
}
