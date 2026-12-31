using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class EssentialShiftedResidueTests
{
    private static readonly VariableExpression z = new("z");

    // c_n = mean of f(z) (z - z0)^(-n) over the circle |z - z0| = r (trapezoidal rule, exponentially convergent)
    private static Complex Contour(Func<Complex, Complex> f, double center, int n, double r = 0.3)
    {
        const int N = 4096;
        Complex sum = 0;
        for (int k = 0; k < N; k++)
        {
            var w = Complex.FromPolarCoordinates(r, 2 * Math.PI * k / N);
            sum += f(center + w) * Complex.Pow(w, -n);
        }

        return sum / N;
    }

    private static void Agree(Complex numeric, Expression exact)
    {
        Assert.Equal(numeric.Real, exact.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble(), 1e-8);
        Assert.Equal(0, numeric.Imaginary, 1e-8);
    }

    [Fact]
    public void Exponential_over_a_linear_factor()
    {
        var residue = ComplexAnalysis.ResidueCalculus.ResidueAt(E.Exp(1 / z) / (1 - z), z, 0);
        Assert.NotNull(residue);
        // Σ_{n≥1} 1/n! = e - 1
        Assert.Equal(Math.E - 1, residue.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble(), 1e-12);
        Agree(Contour(w => Complex.Exp(1 / w) / (1 - w), 0, -1), residue);
    }

    [Fact]
    public void Coefficients_on_both_sides_agree_with_contour_integrals()
    {
        var cases = new (Expression F, Func<Complex, Complex> Numeric)[]
        {
            (E.Exp(1 / z) / (1 - z), w => Complex.Exp(1 / w) / (1 - w)),
            (E.Exp(2 / z) / (2 - z), w => Complex.Exp(2 / w) / (2 - w)),
            (E.Exp(1 / E.Pow(z, 2)) / (1 + 3 * z), w => Complex.Exp(1 / (w * w)) / (1 + 3 * w)),
        };
        foreach (var (f, numeric) in cases)
        {
            // radius below the pole at |z| >= 1/3
            var c = ComplexAnalysis.LaurentCoefficients(f, z, 0, -3, 2);
            Assert.NotNull(c);
            for (int n = -3; n <= 2; n++)
            {
                var exact = c[n + 3].Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();
                var value = Contour(numeric, 0, n, 0.28).Real;
                Assert.Equal(value, exact, 1e-7 * Math.Max(1, Math.Abs(value)));
            }
        }
    }

    [Fact]
    public void Cosine_of_a_quotient_with_a_pole()
    {
        var residue = ComplexAnalysis.ResidueCalculus.ResidueAt(E.Cos(z / (z - 1)), z, 1);
        Assert.NotNull(residue);
        // cos(1 + 1/w) = cos 1 cos(1/w) - sin 1 sin(1/w)
        Assert.Equal(-Math.Sin(1), residue.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble(), 1e-12);
        Agree(Contour(w => Complex.Cos(w / (w - 1)), 1, -1, 0.5), residue);
        var sine = ComplexAnalysis.ResidueCalculus.ResidueAt(E.Sin(2 * z / (z - 1)), z, 1);
        Assert.NotNull(sine);
        Agree(Contour(w => Complex.Sin(2 * w / (w - 1)), 1, -1, 1), sine);
    }

    [Fact]
    public void A_series_without_a_closed_form_is_refused()
    {
        // the residue is Σ_{n≥1} 1/(n! (2n-1)!)
        Assert.Null(ComplexAnalysis.ResidueCalculus.ResidueAt(E.Exp(1 / E.Pow(z, 2) + z), z, 0));
    }
}
