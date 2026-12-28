using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class EssentialResidueTests
{
    private static readonly VariableExpression z = new("z");

    private static Rational Value(Expression? e) => Assert.IsType<ConstantExpression>(e).Value;

    [Fact]
    public void Residues_at_essential_singularities()
    {
        // e^{1/z} = Σ z^{-n}/n!, sin and cos alike; the residue of z^m g(c/z) is the coefficient with n = m + 1
        Assert.Equal(1, Value(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(1 / z), z, 0)));
        Assert.Equal(new Rational(4, 3), Value(ComplexAnalysis.ResidueCalculus.ResidueAt(z * z * Expression.Exp(2 / z), z, 0)));
        Assert.Equal(new Rational(-1, 6), Value(ComplexAnalysis.ResidueCalculus.ResidueAt(z * z * Expression.Sin(1 / z), z, 0)));
        Assert.Equal(new Rational(-1, 2), Value(ComplexAnalysis.ResidueCalculus.ResidueAt(z * Expression.Cos(1 / z), z, 0)));
        Assert.Equal(0, Value(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(1 / (z * z)), z, 0)));
    }

    [Fact]
    public void Principal_part_matches_the_contour_integral()
    {
        var f = (z + 2 / z + 3) * Expression.Exp(1 / z) - Expression.Sin(-1 / (z * z)) / z + z;
        var c = ComplexAnalysis.LaurentCoefficients(f, z, 0, -5, 1)!;
        for (int n = -5; n <= 1; n++)
        {
            // independent route: c_n = (1/2π) ∫ f(e^{iθ}) e^{-inθ} dθ, trapezoidal rule on the unit circle
            var sum = System.Numerics.Complex.Zero;
            const int points = 256;
            for (int k = 0; k < points; k++)
            {
                var w = System.Numerics.Complex.FromPolarCoordinates(1, 2 * Math.PI * k / points);
                var value = (w + 2 / w + 3) * System.Numerics.Complex.Exp(1 / w) - System.Numerics.Complex.Sin(-1 / (w * w)) / w + w;
                sum += value * System.Numerics.Complex.Pow(w, -n);
            }

            Assert.True((sum / points - (double)Value(c[n + 5]).Numerator / (double)Value(c[n + 5]).Denominator).Magnitude < 1e-10, $"c_{n}");
        }
    }

    [Fact]
    public void Other_essential_singularities_are_refused()
    {
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(1 / z) * Expression.Exp(1 / z), z, 0));
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(1 / z) / (1 - z), z, 0));
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Sin(1 / z + z), z, 0));
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Tan(1 / z), z, 0));
    }
}
