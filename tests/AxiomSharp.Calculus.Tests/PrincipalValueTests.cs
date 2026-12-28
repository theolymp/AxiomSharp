using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class PrincipalValueTests
{
    private static readonly VariableExpression X = (VariableExpression)E.Variable("x");

    private static double Value(E e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)
        .WithFunction("Si", t => Rational.Parse(Series(t.ToDouble(), 1))).WithFunction("Ci", t => Rational.Parse(Series(t.ToDouble(), 0)))).ToDouble();

    // Si and Ci from their power series, accurate for the small arguments used here
    private static string Series(double t, int sine)
    {
        double sum = sine == 1 ? 0 : 0.5772156649015329 + Math.Log(t), term = 1;
        for (int n = 1; n <= 80; n++)
        {
            term *= t / n;
            if (n % 2 == sine)
            {
                sum += (n / 2 % 2 == 0 ? 1 : -1) * term / n;
            }
        }

        return ((long)Math.Round(sum * 1e12)) + "/1000000000000";
    }

    private static double Line(E f) => Value(ComplexAnalysis.ResidueCalculus.CauchyPrincipalValue(f, X));
    private static double Interval(E f, int a, int b) => Value(ComplexAnalysis.ResidueCalculus.CauchyPrincipalValue(f, X, a, b));

    // independent route: midpoint rule on pieces placed symmetrically about each pole
    private static double Quadrature(Func<double, double> f, double a, double b, params double[] poles)
    {
        var cuts = new List<double> { a, b };
        foreach (var p in poles)
        {
            double h = Math.Min(Math.Min(p - a, b - p), poles.Where(q => q != p).Select(q => Math.Abs(q - p) / 2).DefaultIfEmpty(1e9).Min());
            cuts.AddRange([p - h, p + h]);
        }

        cuts.Sort();
        double sum = 0;
        for (int k = 0; k + 1 < cuts.Count; k++)
        {
            double h = (cuts[k + 1] - cuts[k]) / 100_000;
            for (int i = 0; i < 100_000; i++)
            {
                sum += f(cuts[k] + (i + 0.5) * h) * h;
            }
        }

        return sum;
    }

    [Fact]
    public void Over_the_real_line()
    {
        // Dirichlet integral π; PV cos x/(x - 1) = -π sin 1; sin(-2x)/(x(x² + 1)) gives -π(1 - e^{-2})
        Assert.Equal(Math.PI, Line(E.Sin(X) / X), 10);
        Assert.Equal(-Math.PI * Math.Sin(1), Line(E.Cos(X) / (X - 1)), 10);
        Assert.Equal(-Math.PI * (1 - Math.Exp(-2)), Line(E.Sin(-2 * X) / (X * (X * X + 1))), 10);
        // residues by hand: at 1 it is 1/2, at i it is -1/4 + i/4
        Assert.Equal(-Math.PI / 2, Line(1 / ((X - 1) * (X * X + 1))), 10);
        // PV ∫ dx/(x³ - r³) = -π/(√3 r²)
        Assert.Equal(-Math.PI / (Math.Sqrt(3) * Math.Pow(2, 2.0 / 3)), Line(1 / (X * X * X - 2)), 10);
    }

    [Fact]
    public void Over_finite_intervals()
    {
        Assert.Equal(Math.Log(2), Interval(1 / X, -1, 2), 12);
        double r = Math.Sqrt(2);
        Assert.Equal(Quadrature(t => (t + 3) / ((t * t - 2) * (t * t + 1)), 0, 3, r),
            Interval((X + 3) / ((X * X - 2) * (X * X + 1)), 0, 3), 6);
        Assert.Equal(Quadrature(t => t * t * t * t / ((t * t - 2) * (t - 3)), -2, 2, -r, r),
            Interval(X * X * X * X / ((X * X - 2) * (X - 3)), -2, 2), 6);
        Assert.Equal(Quadrature(t => Math.Cos(2 * t) / (t - 1), 0, 3, 1), Interval(E.Cos(2 * X) / (X - 1), 0, 3), 6);
        Assert.Equal(Quadrature(t => t * t * Math.Sin(-2 * t) / ((t - 1) * (t + 5)), 0, 3, 1),
            Interval(X * X * E.Sin(-2 * X) / ((X - 1) * (X + 5)), 0, 3), 6);
    }

    [Fact]
    public void Refusals()
    {
        Assert.Throws<NotSupportedException>(() => Line(1 / (X * X * (X * X + 1))));
        Assert.Throws<NotSupportedException>(() => Interval(1 / (X * X), -1, 1));
        Assert.Throws<ArgumentException>(() => Interval(1 / X, 0, 1));
        Assert.Throws<ArgumentException>(() => Line(X / (X * X - 1)));
        // convergent integrals keep their own methods, which never take a principal value
        Assert.Throws<ArgumentException>(() => ComplexAnalysis.ResidueCalculus.RealIntegral(1 / ((X - 1) * (X * X + 1)), X));
    }

    // ∫ dx/(2x-1) = ln|2x-1|/2, ∫ dx/(3x) = ln|x|/3; for the third 1/((2x-1)(x²+1)) = (4/(2x-1) - 2x/(x²+1) - 1/(x²+1))/5,
    // so the principal value on (0, 2) is (2 ln 3 - ln 5 - arctan 2)/5
    [Fact]
    public void Denominators_with_a_leading_coefficient()
    {
        Assert.Equal(Math.Log(3) / 2, Value(ComplexAnalysis.ResidueCalculus.CauchyPrincipalValue(1 / (2 * X - 1), X, 0, 2)), 12);
        Assert.Equal(Math.Log(2) / 3, Value(ComplexAnalysis.ResidueCalculus.CauchyPrincipalValue(1 / (3 * X), X, -1, 2)), 12);
        Assert.Equal((2 * Math.Log(3) - Math.Log(5) - Math.Atan(2)) / 5,
            Value(ComplexAnalysis.ResidueCalculus.CauchyPrincipalValue(1 / ((2 * X - 1) * (X * X + 1)), X, 0, 2)), 12);
    }
}
