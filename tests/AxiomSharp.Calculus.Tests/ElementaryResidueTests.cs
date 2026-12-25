using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ElementaryResidueTests
{
    private static readonly VariableExpression Z = Expression.Variable("z");
    private static readonly ComplexOf<Rational> Origin = new(0, 0);

    /// <summary>Trapezoidal rule on the circle $|z| = r$, an independent check of the residue sum.</summary>
    private static Complex Numeric(Func<Complex, Complex> f, double r, int n = 2000)
    {
        Complex sum = 0;
        for (var k = 0; k < n; k++)
        {
            var p = Complex.FromPolarCoordinates(r, 2 * Math.PI * k / n);
            sum += f(p) * p;
        }

        return sum * Complex.ImaginaryOne * 2 * Math.PI / n;
    }

    private static void Check(Expression f, Func<Complex, Complex> numeric, Rational radius)
    {
        var value = ComplexAnalysis.ResidueCalculus.ContourIntegral(f, "z", Origin, radius);
        var expected = Numeric(numeric, radius.ToDouble());
        Assert.Equal(expected.Real, value.Real.Evaluate().ToDouble(), 8);
        Assert.Equal(expected.Imaginary, value.Imaginary.Evaluate().ToDouble(), 8);
    }

    [Fact]
    public void Contour_integrals_of_elementary_quotients()
    {
        var sin = Expression.Function("sin", Z);
        var exp = Expression.Exp(Z);
        // residues (-1)^k at kπ; only 0, ±π lie inside |z| = 4, sum -1
        Check(1 / sin, z => 1 / Complex.Sin(z), 4);
        // residues e^{±i}/(±2i), sum sin 1
        Check(exp / (Z * Z + 1), z => Complex.Exp(z) / (z * z + 1), 2);
        // 0 is removable, the residues ±2πi cancel
        Check(Z / (exp - 1), z => z / (Complex.Exp(z) - 1), 7);
        // tan has residue -1 at ±π/2
        Check(Expression.Function("tan", Z), Complex.Tan, 2);
        // 1/sin³ z = z⁻³ + (1/2)/z + ...
        Check(1 / Expression.Pow(sin, 3), z => 1 / Complex.Pow(Complex.Sin(z), 3), 1);
        // simple poles at ±iπ/2 with residues ∓i
        Check(exp / Expression.Function("cosh", Z), z => Complex.Exp(z) / Complex.Cosh(z), 2);
        Check(1 / (exp + 1), z => 1 / (Complex.Exp(z) + 1), 10);
        Check(Expression.Function("cos", Z) / ((Z - 1) * Expression.Function("sinh", 2 * Z)),
            z => Complex.Cos(z) / ((z - 1) * Complex.Sinh(2 * z)), 2);
    }

    [Fact]
    public void Poles_are_listed_nearest_first_and_removable_points_left_out()
    {
        var poles = ComplexAnalysis.ResidueCalculus.Residues(1 / Expression.Function("sin", Z), Z, Origin, 4);
        Assert.Equal(3, poles.Count);
        Assert.All(poles, p => Assert.Equal(1, p.Order));
        Assert.Empty(ComplexAnalysis.ResidueCalculus.Residues(Expression.Function("sin", Z) / Z, Z, Origin, 1));
    }

    [Fact]
    public void Undecidable_and_boundary_cases_are_refused()
    {
        var exp = Expression.Exp(Z);
        Assert.Throws<ArgumentException>(() => ComplexAnalysis.ResidueCalculus.ContourIntegral(exp / (Z * Z - 4), "z", Origin, 2));
        // zeros of sin z - z are not elementary
        Assert.Throws<NotSupportedException>(() => ComplexAnalysis.ResidueCalculus.ContourIntegral(1 / (Expression.Function("sin", Z) - Z), "z", Origin, 1));
        // a double pole off the real axis needs the order of the numerator there, which is unknown for a sum
        Assert.Throws<NotSupportedException>(() => ComplexAnalysis.ResidueCalculus.ContourIntegral((exp + Z) / Expression.Pow(exp - 1, 2), "z", Origin, 7));
    }

    [Fact]
    public void Higher_order_poles_off_the_real_axis()
    {
        var exp = Expression.Exp(Z);
        // e^z has period 2πi and 1/(e^w - 1)^2 = 1/w^2 - 1/w + ..., so the residue is -1 at 0 and at ±2πi
        var poles = ComplexAnalysis.ResidueCalculus.Residues(1 / Expression.Pow(exp - 1, 2), Z, Origin, 7);
        Assert.Equal(3, poles.Count);
        Assert.All(poles, p => Assert.Equal(2, p.Order));
        Assert.All(poles, p => Assert.Equal(-1.0, p.Residue.Real.Evaluate().ToDouble(), 12));
        Assert.All(poles, p => Assert.Equal(0.0, p.Residue.Imaginary.Evaluate().ToDouble(), 12));
        Check(1 / Expression.Pow(exp - 1, 2), z => 1 / Complex.Pow(Complex.Exp(z) - 1, 2), 7);
        Check(1 / Expression.Pow(Expression.Function("sinh", Z), 3), z => 1 / Complex.Pow(Complex.Sinh(z), 3), 4);
        Check(exp / Expression.Pow(Z * Z + 1, 2), z => Complex.Exp(z) / Complex.Pow((z * z) + 1, 2), 2);
    }

    [Fact]
    public void Poles_at_logarithms()
    {
        var exp = Expression.Exp(Z);
        // e^z = 2 at ln 2 + 2πik, residue 1/e^z = 1/2; inside |z| = 7 are k = 0, ±1
        var poles = ComplexAnalysis.ResidueCalculus.Residues(1 / (exp - 2), Z, Origin, 7);
        Assert.Equal(3, poles.Count);
        Assert.All(poles, p => Assert.Equal(1, p.Order));
        Assert.All(poles, p => Assert.Equal(0.5, p.Residue.Real.Evaluate().ToDouble(), 12));
        Assert.Equal(Math.Log(2), poles[0].Location.Real.Evaluate().ToDouble(), 12);
        Check(1 / (exp - 2), z => 1 / (Complex.Exp(z) - 2), 1);
        // e^z + 2 = -2 (e^w - 1) at ln 2 ± iπ: residue -1/4 at each
        Check(1 / Expression.Pow(exp + 2, 2), z => 1 / Complex.Pow(Complex.Exp(z) + 2, 2), 4);
        // e^{2z} - 4 vanishes where e^z = 2 as well, so the pole at ln 2 is double
        var common = 1 / ((exp - 2) * (Expression.Exp(2 * Z) - 4));
        Assert.Equal(2, ComplexAnalysis.ResidueCalculus.Residues(common, Z, Origin, 1).Single().Order);
        Check(common, z => 1 / ((Complex.Exp(z) - 2) * (Complex.Exp(2 * z) - 4)), 1);
        // e^z = 1/2 at -ln 2
        // odd powers keep the sign of the factor, in either order of the subtraction
        Check(1 / Expression.Pow(2 - exp, 3), z => 1 / Complex.Pow(2 - Complex.Exp(z), 3), 1);
        Check(1 / Expression.Pow(exp - 2, 3), z => 1 / Complex.Pow(Complex.Exp(z) - 2, 3), 1);
        Check(Z / Expression.Pow(Expression.Function("cosh", Z), 3), z => z / Complex.Pow(Complex.Cosh(z), 3), 2);
        Check(1 / (exp - Expression.Constant(new Rational(1, 2))), z => 1 / (Complex.Exp(z) - 0.5), 1);
    }

    [Fact]
    public void Shifted_and_scaled_exponential_denominators()
    {
        var exp = Expression.Exp(Z);
        var shifted = Expression.Exp(Z + 1);
        // 2e^z - 4 = 0 at ln 2 + 2πik, residue 1/(2e^z) = 1/4; inside |z| = 7 are k = 0, ±1
        var scaled = ComplexAnalysis.ResidueCalculus.Residues(1 / (2 * exp - 4), Z, Origin, 7);
        Assert.Equal(3, scaled.Count);
        Assert.All(scaled, p => Assert.Equal(0.25, p.Residue.Real.Evaluate().ToDouble(), 12));
        // e^{z+1} = 1 at -1 + 2πik with residue 1/e^{z+1} = 1
        var pole = ComplexAnalysis.ResidueCalculus.Residues(1 / (shifted - 1), Z, Origin, 2).Single();
        Assert.Equal(-1.0, pole.Location.Real.Evaluate().ToDouble(), 12);
        Assert.Equal(1.0, pole.Residue.Real.Evaluate().ToDouble(), 12);
        // 1/(e^w - 1)^2 = 1/w^2 - 1/w + ..., residue -1 at the real point -1 and at -1 ± 2πi
        Check(1 / Expression.Pow(shifted - 1, 2), z => 1 / Complex.Pow(Complex.Exp(z + 1) - 1, 2), 7);
        Check(1 / (Expression.Exp(2 * Z + 1) - 3), z => 1 / (Complex.Exp((2 * z) + 1) - 3), 4);
        Check(Z / (3 - 2 * Expression.Exp(Z - Expression.Constant(new Rational(1, 2)))), z => z / (3 - (2 * Complex.Exp(z - 0.5))), 7);
        Check(1 / Expression.Pow(exp / 2 + 3, 2), z => 1 / Complex.Pow((Complex.Exp(z) / 2) + 3, 2), 4);
        // an irrational factor is still refused
        Assert.Throws<NotSupportedException>(() => ComplexAnalysis.ResidueCalculus.Residues(1 / (exp - Expression.Pi), Z, Origin, 7));
    }

    [Fact]
    public void Removable_points_under_a_numerator_with_unknown_zeros_are_left_out()
    {
        var cosh = Expression.Function("cosh", Z);
        var sinh = Expression.Function("sinh", Z);
        // cosh(iπk) = (-1)^k, so cosh z + 1 vanishes at ±iπ: inside |z| = 4 only 0 is a pole, residue (cosh 0 + 1)/cosh 0 = 2
        var pole = ComplexAnalysis.ResidueCalculus.Residues((cosh + 1) / sinh, Z, Origin, 4).Single();
        Assert.Equal(1, pole.Order);
        Assert.Equal(2.0, pole.Residue.Real.Evaluate().ToDouble(), 12);
        // e^{2z} - e^z = e^z(e^z - 1) vanishes at every zero 2πik of e^z - 1
        var exp = Expression.Exp(Z);
        Assert.Empty(ComplexAnalysis.ResidueCalculus.Residues((Expression.Exp(2 * Z) - exp) / (exp - 1), Z, Origin, 7));
    }

    [Fact]
    public void A_residue_that_cannot_be_told_from_zero_is_refused()
    {
        var exp = Expression.Exp(Z);
        // at ln 4 the numerator e^{2z} - 4 e^z vanishes: either the point is left out or the list is refused, never listed
        var f = (Expression.Exp(2 * Z) - 4 * exp) / (exp - 4);
        try
        {
            Assert.Empty(ComplexAnalysis.ResidueCalculus.Residues(f, Z, Origin, 7));
        }
        catch (NotSupportedException)
        {
        }
    }

    [Theory]
    [InlineData("1/cos(z)", Math.PI / 2)]
    [InlineData("z/(exp(z) - 1)", 2 * Math.PI)]
    [InlineData("tan(z)/z", Math.PI / 2)]
    [InlineData("exp(z)/sin(z - 1)", 1.0)]
    public void Radius_of_convergence_is_the_distance_to_the_nearest_singularity(string f, double expected)
        => Assert.Equal(expected, ComplexAnalysis.ComplexSeries.RadiusOfConvergence(Expression.Parse(f), "z", Origin)!.Evaluate().ToDouble(), 10);

    [Theory]
    [InlineData("sin(z)/z")]
    [InlineData("exp(z)*cos(z)")]
    public void Entire_functions_have_infinite_radius(string f)
        => Assert.Null(ComplexAnalysis.ComplexSeries.RadiusOfConvergence(Expression.Parse(f), "z", Origin));
}
