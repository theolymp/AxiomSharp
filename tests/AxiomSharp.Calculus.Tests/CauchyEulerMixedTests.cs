using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class CauchyEulerMixedTests
{
    private static double At(E e, double x) => e.Substitute("x", E.Constant(Rational.Parse(((long)Math.Round(x * 1e12)) + "/1000000000000"))).Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    // independent route: RK4 shooting for (x^α y')' + (c + λ) x^(α-2) y = 0, as y' = v / x^α
    private static (double Y, double Flux) Shoot(double a, double b, double alpha, double c, double lambda, double y, double v)
    {
        const int steps = 4000;
        double h = (b - a) / steps, x = a;
        (double, double) F(double s, double u, double w) => (w / Math.Pow(s, alpha), -(c + lambda) * Math.Pow(s, alpha - 2) * u);
        for (int i = 0; i < steps; i++, x += h)
        {
            var (k1, l1) = F(x, y, v);
            var (k2, l2) = F(x + h / 2, y + h / 2 * k1, v + h / 2 * l1);
            var (k3, l3) = F(x + h / 2, y + h / 2 * k2, v + h / 2 * l2);
            var (k4, l4) = F(x + h, y + h * k3, v + h * l3);
            y += h / 6 * (k1 + 2 * k2 + 2 * k3 + k4);
            v += h / 6 * (l1 + 2 * l2 + 2 * l3 + l4);
        }

        return (y, v);
    }

    [Theory]
    [InlineData(true, 3, 2)]
    [InlineData(false, 3, 2)]
    [InlineData(true, 4, 5)]    // μ = (3/2) ln 5 > 1: one mode with sinh
    [InlineData(false, -2, 3)]
    public void Eigenvalues_satisfy_the_boundary_value_problem(bool dirichletFirst, int alpha, int b)
    {
        var (left, right) = dirichletFirst ? (BoundaryCondition.Dirichlet, BoundaryCondition.Neumann) : (BoundaryCondition.Neumann, BoundaryCondition.Dirichlet);
        var spectrum = BoundaryValueProblems.SturmLiouvilleCauchyEuler(E.Variable("x"), 1, b, left, right, alpha, 0, 3, 10);
        int zeros = 0;
        foreach (var pair in spectrum.Eigenpairs)
        {
            double lambda = pair.Eigenvalue.ToDouble();
            var (y, flux) = dirichletFirst ? Shoot(1, b, alpha, 0, lambda, 0, 1) : Shoot(1, b, alpha, 0, lambda, 1, 0);
            Assert.True(Math.Abs(dirichletFirst ? flux : y) < 1e-5, $"λ = {lambda}: {(dirichletFirst ? flux : y)}");
            Assert.True(pair.ErrorBound.ToDouble() < 1e-9 * (1 + Math.Abs(lambda)));
            Assert.Equal(0, At(pair.Eigenfunction, dirichletFirst ? 1 : b), 8);

            // Sturm oscillation: the n-th eigenfunction has n - 1 zeros inside
            var signs = Enumerable.Range(1, 199).Select(i => Math.Sign(At(pair.Eigenfunction, 1 + (b - 1) * i / 200.0))).ToList();
            Assert.Equal(zeros++, signs.Zip(signs.Skip(1)).Count(s => s.First != s.Second));
        }
    }

    [Fact]
    public void Other_ends_use_the_closed_forms()
        => Assert.Throws<ArgumentException>(() => BoundaryValueProblems.SturmLiouvilleCauchyEuler(E.Variable("x"), 1, 2,
            BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet, 3, 0, 2, 10));

    // α = 3 on [1, b]: μ = ln b, so these b lie just below and above μ = 1 (b = e)
    [Theory]
    [InlineData("2718/1000")]
    [InlineData("2719/1000")]
    [InlineData("2718281828/1000000000")]
    [InlineData("2718281829/1000000000")]
    [InlineData("2718281828459045/1000000000000000")]
    public void Lowest_mode_near_mu_one(string end)
    {
        var b = Rational.Parse(end);
        var spectrum = BoundaryValueProblems.SturmLiouvilleCauchyEuler(E.Variable("x"), 1, b, BoundaryCondition.Dirichlet,
            BoundaryCondition.Neumann, 3, 0, 2, 20);
        var lowest = spectrum.Eigenpairs[0];
        var log = RationalMath.Ln(b, 60);
        Assert.Equal(log > 1, lowest.IsBelowPotential);
        Assert.Equal(log > 1, lowest.Eigenvalue < 1);

        // independent route: expanding θ cot θ = μ at θ = 0 gives λ - h² = 3(1 - μ)/L² (1 + O(1 - μ))
        var ratio = (lowest.Eigenvalue - 1) / (3 * (1 - log) / (log * log));
        Assert.InRange(ratio.ToDouble(), 0.999, 1.001);

        double length = b.ToDouble();
        var (_, flux) = Shoot(1, length, 3, 0, spectrum.Eigenpairs[1].Eigenvalue.ToDouble(), 0, 1);
        Assert.InRange(flux, -1e-5, 1e-5);
    }

    [Fact]
    public void Mu_that_cannot_be_told_from_one_is_refused()
        => Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.SturmLiouvilleCauchyEuler(E.Variable("x"), 1,
            RationalMath.Exp(1, 80), BoundaryCondition.Dirichlet, BoundaryCondition.Neumann, 3, 0, 2, 10));

    [Fact]
    public void Tiny_root_keeps_a_nonzero_eigenfunction()
    {
        // h ln 2 = 1 - 5e-25, so the lowest root k is about 2e-12
        var alpha = Rational.Parse("3885390081777926814719848/1000000000000000000000000");
        var lowest = BoundaryValueProblems.SturmLiouvilleCauchyEuler(E.Variable("x"), 1, 2, BoundaryCondition.Dirichlet,
            BoundaryCondition.Neumann, alpha, 0, 1, 5).Eigenpairs[0];
        Assert.True(lowest.Frequency > 0);
    }

    [Theory]
    [InlineData("101/100", "2", 12)]
    [InlineData("1000001/1000000", "3", 3)]       // short interval, large k
    [InlineData("2", "41", 8)]                    // large mu
    [InlineData("2", "-39", 8)]                   // large negative mu
    public void Error_bounds_keep_the_requested_digits(string end, string alpha, int count)
    {
        var spectrum = BoundaryValueProblems.SturmLiouvilleCauchyEuler(E.Variable("x"), 1, Rational.Parse(end),
            BoundaryCondition.Dirichlet, BoundaryCondition.Neumann, Rational.Parse(alpha), 0, count, 10);
        var finer = BoundaryValueProblems.SturmLiouvilleCauchyEuler(E.Variable("x"), 1, Rational.Parse(end),
            BoundaryCondition.Dirichlet, BoundaryCondition.Neumann, Rational.Parse(alpha), 0, count, 20);
        Assert.Equal(count, spectrum.Eigenpairs.Count);
        Assert.All(spectrum.Eigenpairs.Zip(finer.Eigenpairs), p =>
        {
            Assert.True(p.First.ErrorBound <= Rational.Pow(10, -10));
            Assert.True(Rational.Abs(p.First.Eigenvalue - p.Second.Eigenvalue) <= p.First.ErrorBound + p.Second.ErrorBound);
        });
    }
}
