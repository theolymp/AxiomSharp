using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class EigenbasisTests
{
    private static readonly VariableExpression x = Expression.Variable("x");
    private static readonly VariableExpression t = Expression.Variable("t");

    private static double At(Expression e, double atX, double atT = 0)
        => e.Evaluate(EvaluationContext.Empty.WithDigits(30).With("x", (Rational)(decimal)atX).With("t", (Rational)(decimal)atT)).ToDouble();

    private static double Integral(Func<double, double> f, double a, double b)
    {
        const int n = 200;
        double h = (b - a) / n, sum = f(a) + f(b);
        for (int i = 1; i < n; i++)
        {
            sum += (i % 2 == 1 ? 4 : 2) * f(a + i * h);
        }

        return sum * h / 3;
    }

    private static void Orthonormal(SturmLiouvilleBasis basis, double a, double b)
    {
        for (int i = 0; i < basis.Pairs.Count; i++)
        {
            for (int j = i; j < basis.Pairs.Count; j++)
            {
                var (u, v) = (basis.Pairs[i].Eigenfunction, basis.Pairs[j].Eigenfunction);
                var inner = Integral(s => At(u, s) * At(v, s) * At(basis.Weight, s), a, b);
                Assert.Equal(i == j ? 1 : 0, inner, 6);
            }
        }
    }

    [Theory]
    [InlineData(BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet)]
    [InlineData(BoundaryCondition.Neumann, BoundaryCondition.Neumann)]
    [InlineData(BoundaryCondition.Dirichlet, BoundaryCondition.Neumann)]
    public void Constant_coefficient_bases_are_orthonormal(BoundaryCondition left, BoundaryCondition right)
    {
        var basis = BoundaryValueProblems.SturmLiouvilleBasis(x, 2, left, right, 3, r: 3);
        Orthonormal(basis, 0, 2);
        var c = basis.Coefficients(x * x);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(Integral(s => s * s * At(basis.Pairs[i].Eigenfunction, s) * 3, 0, 2), At(c[i], 0), 6);
        }
    }

    [Theory]
    [InlineData(BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet, 1)]
    [InlineData(BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet, 3)]
    [InlineData(BoundaryCondition.Neumann, BoundaryCondition.Neumann, 1)]
    [InlineData(BoundaryCondition.Neumann, BoundaryCondition.Neumann, 4)]
    [InlineData(BoundaryCondition.Dirichlet, BoundaryCondition.Neumann, 1)]
    public void Cauchy_Euler_bases_solve_the_equation_and_are_orthonormal(BoundaryCondition left, BoundaryCondition right, int alpha)
    {
        var basis = BoundaryValueProblems.SturmLiouvilleCauchyEuler(x, 1, 2, left, right, alpha, c: 2, count: 3);
        Orthonormal(basis, 1, 2);
        foreach (var pair in basis.Pairs)
        {
            var y = pair.Eigenfunction;
            var d = y.Differentiate("x");
            var residual = x * x * d.Differentiate("x") + alpha * x * d + (2 + pair.Eigenvalue) * y;
            Assert.Equal(0, At(residual, 1.3), 9);
            foreach (var (end, kind) in new[] { (1.0, left), (2.0, right) })
            {
                Assert.Equal(0, At(kind == BoundaryCondition.Dirichlet ? y : d, end), 9);
            }
        }

        var c = basis.Coefficients(x);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(Integral(s => s * At(basis.Pairs[i].Eigenfunction, s) * At(basis.Weight, s), 1, 2), At(c[i], 0), 6);
        }
    }

    [Fact]
    public void Mixed_Cauchy_Euler_ends_with_a_drift_are_refused()
        => Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.SturmLiouvilleCauchyEuler(
            x, 1, 2, BoundaryCondition.Dirichlet, BoundaryCondition.Neumann, 3));

    [Fact]
    public void Heat_equation_with_equal_Robin_ratio_and_time_dependent_data()
    {
        // u_x - u = t at 0 and = 1 at 1, source x
        var robin = new RobinCondition(-1, 1);
        var f = x * x;
        var u = BoundaryValueProblems.HeatEquation(f, x, t, Expression.Constant(new Rational(1)), 1, robin, robin,
            (t, Expression.Constant(new Rational(1))), source: x, terms: 12).PartialSum;
        var ux = u.Differentiate("x");
        foreach (var time in new[] { 0.1, 0.7 })
        {
            Assert.Equal(time, At(ux - u, 0, time), 9);
            Assert.Equal(1, At(ux - u, 1, time), 9);
        }

        // the truncated equation: the error is the tail of the projections of q - w_t, small in mean square
        var defect = u.Differentiate("t") - ux.Differentiate("x") - x;
        Assert.True(Math.Abs(Integral(s => At(defect, s, 0.5) * Math.Exp(s), 0, 1)) < 1e-8);
        Assert.Equal(At(f, 0.4), At(u, 0.4, 0), 2);
    }

    [Fact]
    public void Different_Robin_ratios_with_time_dependent_data_are_refused()
        => Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.HeatEquation(x, x, t, Expression.Constant(new Rational(1)), 1,
            new RobinCondition(-1, 1), new RobinCondition(1, 1), (t, Expression.Constant(new Rational(0)))));

    [Fact]
    public void Dirichlet_and_Neumann_ends_with_scaled_coefficients_match_the_end_condition_overload()
    {
        // 2u = 2t at 0 and 3u_x = 3 at 1 are u = t and u_x = 1
        Expression one = Expression.Constant(new Rational(1)), two = Expression.Constant(new Rational(2)), three = Expression.Constant(new Rational(3));
        var scaled = BoundaryValueProblems.HeatEquation(x * x, x, t, one, 1, new RobinCondition(2, 0), new RobinCondition(0, 3),
            (two * t, three), source: x, terms: 4).PartialSum;
        var direct = BoundaryValueProblems.HeatEquation(x * x, x, t, one, one, new EndCondition(BoundaryCondition.Dirichlet, t),
            new EndCondition(BoundaryCondition.Neumann, one), x, 4).PartialSum;
        foreach (var (at, time) in new[] { (0.25, 0.1), (0.5, 0.4), (0.9, 1.0) })
        {
            var point = new Dictionary<string, Rational> { ["x"] = new Rational((int)(at * 100), 100), ["t"] = new Rational((int)(time * 10), 10) };
            Assert.Equal(direct.Evaluate(point).ToDouble(), scaled.Evaluate(point).ToDouble(), 9);
        }
    }
}
