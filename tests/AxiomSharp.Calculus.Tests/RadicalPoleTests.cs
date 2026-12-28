using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Poles given by radicals and complex exponents; every residue is compared with a numeric contour integral.</summary>
public class RadicalPoleTests
{
    private static readonly VariableExpression Z = (VariableExpression)E.Variable("z");
    private static readonly E I = E.Variable("i");
    private static readonly E Cbrt2 = E.Pow(2, new Rational(1, 3));
    private static readonly double C2 = Math.Cbrt(2), S2 = Math.Sqrt(2), S3 = Math.Sqrt(3);

    private static double Value(E e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    // (1/2πi) ∮ f dz around each pole by the trapezoidal rule, which converges geometrically on circles
    private static void Check(E f, Func<Complex, Complex> numeric, params int[] orders)
    {
        var residues = ComplexAnalysis.ResidueCalculus.Residues(f, Z);
        Assert.Equal(orders.Order(), residues.Select(r => r.Order).Order());
        var poles = residues.Select(r => new Complex(Value(r.Location.Real), Value(r.Location.Imaginary))).ToList();
        for (int k = 0; k < poles.Count; k++)
        {
            double radius = poles.Count == 1 ? 0.5 : poles.Where((_, j) => j != k).Min(q => (q - poles[k]).Magnitude) / 2;
            Complex sum = 0;
            for (int m = 0; m < 200; m++)
            {
                var w = Complex.FromPolarCoordinates(radius, 2 * Math.PI * m / 200);
                sum += numeric(poles[k] + w) * w / 200;
            }

            var residue = new Complex(Value(residues[k].Residue.Real), Value(residues[k].Residue.Imaginary));
            Assert.True((sum - residue).Magnitude < 1e-9, $"pole {poles[k]}: {residue} instead of {sum}");
        }
    }

    [Fact]
    public void Complex_exponents_with_cubic_quadratic_and_binomial_factors()
    {
        var e = E.Exp(I * Z);
        Func<Complex, Complex> g = w => Complex.Exp(Complex.ImaginaryOne * w);
        Check(e / (Z * Z * Z - 2), w => g(w) / (w * w * w - 2), 1, 1, 1);
        Check(e / (Z * Z - 2), w => g(w) / (w * w - 2), 1, 1);
        Check(e / (Z * Z * Z * Z - 2), w => g(w) / (w * w * w * w - 2), 1, 1, 1, 1);
        Check(e / E.Pow(Z * Z * Z + Z + 1, 2), w => g(w) / Complex.Pow(w * w * w + w + 1, 2), 2, 2, 2);
        Check(E.Exp((1 + I) * Z) / (E.Pow(Z * Z + Z + 1, 2) * (Z - 1)),
            w => Complex.Exp(new Complex(1, 1) * w) / (Complex.Pow(w * w + w + 1, 2) * (w - 1)), 1, 2, 2);
    }

    [Fact]
    public void Poles_given_by_radicals()
    {
        Check(1 / (Z - Cbrt2), w => 1 / (w - C2), 1);
        Check(1 / (E.Pow(Z - Cbrt2, 2) * (Z - 1) * (Z * Z + 1)), w => 1 / (Complex.Pow(w - C2, 2) * (w - 1) * (w * w + 1)), 2, 1, 1, 1);
        Check(Z / ((Z - E.Sqrt(2)) * (Z - E.Sqrt(3))), w => w / ((w - S2) * (w - S3)), 1, 1);
        Check(E.Exp(2 * Z) / ((Z - I * E.Sqrt(2)) * (Z - Cbrt2)),
            w => Complex.Exp(2 * w) / ((w - new Complex(0, S2)) * (w - C2)), 1, 1);
        Check(1 / ((Z - E.Sqrt(2)) * (Z * Z + Z + 1) * (Z * Z - 5)),
            w => 1 / ((w - S2) * (w * w + w + 1) * (w * w - 5)), 1, 1, 1, 1, 1);
    }

    [Fact]
    public void Equal_and_cancelled_poles_are_recognised_exactly()
    {
        Check(1 / ((Z - E.Sqrt(3)) * (Z - E.Sqrt(2)) * (Z * Z - 3)), w => 1 / ((w - S3) * (w - S2) * (w * w - 3)), 2, 1, 1);
        Check(1 / ((Z - E.Sqrt(8)) * (Z - 2 * E.Sqrt(2))), w => 1 / Complex.Pow(w - 2 * S2, 2), 2);
        Check((Z - E.Sqrt(2)) / ((Z * Z - 2) * (Z - Cbrt2)), w => 1 / ((w + S2) * (w - C2)), 1, 1);
    }

    [Fact]
    public void A_cubic_factor_beside_a_cube_root_is_still_refused()
        => Assert.Throws<NotSupportedException>(() => ComplexAnalysis.ResidueCalculus.Residues(1 / ((Z - Cbrt2) * (Z * Z * Z - 2)), Z));
}
