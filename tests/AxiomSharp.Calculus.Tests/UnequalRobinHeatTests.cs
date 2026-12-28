using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class UnequalRobinHeatTests
{
    private static readonly E x = E.Variable("x"), t = E.Variable("t");

    private static double At(E e, double xv, double tv) => e.Substitute("x", E.Constant(Rational.FromDouble(xv)))
        .Substitute("t", E.Constant(Rational.FromDouble(tv))).Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    // Crank-Nicolson on [0, 1] with the Robin conditions through central ghost points
    private static double[] Solve(double a0, double b0, double a1, double b1, Func<double, double> g0, Func<double, double> g1,
        Func<double, double, double> source, Func<double, double> f, double end, int n = 200, int steps = 400)
    {
        double h = 1.0 / n, dt = end / steps;
        var u = Enumerable.Range(0, n + 1).Select(i => f(i * h)).ToArray();
        // operator rows: (lower, diagonal, upper, constant(time))
        var lower = new double[n + 1];
        var diag = new double[n + 1];
        var upper = new double[n + 1];
        for (int i = 0; i <= n; i++)
        {
            (lower[i], diag[i], upper[i]) = (1 / (h * h), -2 / (h * h), 1 / (h * h));
        }

        // u_x(0) = (g0 - a0 u)/b0, u_x(1) = (g1 - a1 u)/b1
        diag[0] += 2 * a0 / (b0 * h);
        upper[0] = 2 / (h * h);
        diag[n] -= 2 * a1 / (b1 * h);
        lower[n] = 2 / (h * h);
        double Constant(int i, double s) => source(i * h, s) + (i == 0 ? -2 * g0(s) / (b0 * h) : i == n ? 2 * g1(s) / (b1 * h) : 0);
        for (int step = 0; step < steps; step++)
        {
            double now = step * dt, next = now + dt;
            var rhs = new double[n + 1];
            var d = new double[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double au = diag[i] * u[i] + (i > 0 ? lower[i] * u[i - 1] : 0) + (i < n ? upper[i] * u[i + 1] : 0);
                rhs[i] = u[i] + dt / 2 * (au + Constant(i, now) + Constant(i, next));
                d[i] = 1 - dt / 2 * diag[i];
            }

            for (int i = 1; i <= n; i++)
            {
                double factor = -dt / 2 * lower[i] / d[i - 1];
                d[i] -= factor * (-dt / 2 * upper[i - 1]);
                rhs[i] -= factor * rhs[i - 1];
            }

            u[n] = rhs[n] / d[n];
            for (int i = n - 1; i >= 0; i--)
            {
                u[i] = (rhs[i] + dt / 2 * upper[i] * u[i + 1]) / d[i];
            }
        }

        return u;
    }

    // Sturm oscillation: the n-th eigenfunction has n - 1 zeros inside the interval, so none is missed or repeated
    private static void AssertOrdered(RobinSpectrum spectrum, int digits)
    {
        for (int i = 0; i < spectrum.Eigenpairs.Count; i++)
        {
            var pair = spectrum.Eigenpairs[i];
            Assert.True(pair.ErrorBound <= Rational.Pow(10, -digits));
            var values = Enumerable.Range(1, 399).Select(j => At(pair.Eigenfunction, j / 400.0, 0)).ToArray();
            Assert.Equal(i, values.Zip(values.Skip(1)).Count(p => p.First * p.Second < 0));
        }
    }

    [Fact]
    public void Time_dependent_ends_and_source_match_finite_differences()
    {
        var result = BoundaryValueProblems.HeatEquation(1 + x * x, x, t, 1, 1, new RobinCondition(-1, 1), new RobinCondition(2, 1),
            (E.Sin(t), 1 + t), x * E.Exp(-t), terms: 14, digits: 20);

        AssertOrdered(result.Spectrum, 20);
        var u = Solve(-1, 1, 2, 1, Math.Sin, s => 1 + s, (y, s) => y * Math.Exp(-s), y => 1 + y * y, 0.4);
        foreach (var i in new[] { 0, 50, 100, 150, 200 })
        {
            Assert.InRange(At(result.Solution.PartialSum, i / 200.0, 0.4) - u[i], -2e-3, 2e-3);
        }
    }

    // y = 1 + x solves y(0) - y'(0) = 0 and y(1) - 2y'(1) = 0 (eigenvalue 0); u_x = 3u at x = 1 gives a negative one
    [Theory]
    [InlineData(1, -2, 0)]
    [InlineData(-3, 1, -1)]
    public void Zero_and_negative_eigenvalues(int a1, int b1, int lowestSign)
    {
        var result = BoundaryValueProblems.HeatEquation(x * x, x, t, 1, 1, new RobinCondition(1, -1), new RobinCondition(a1, b1),
            (t, E.Cos(t)), null, terms: 14, digits: 15);

        AssertOrdered(result.Spectrum, 15);
        var lowest = result.Spectrum.Eigenpairs[0].Eigenvalue;
        Assert.Equal(lowestSign, lowest.IsZero ? 0 : lowest.IsNegative ? -1 : 1);
        var u = Solve(1, -1, a1, b1, s => s, Math.Cos, (_, _) => 0, y => y * y, 0.3);
        foreach (var i in new[] { 0, 100, 200 })
        {
            var error = 4e-4 * (1 + Math.Abs(u[i]));    // the discretisation error grows with the solution
            Assert.InRange(At(result.Solution.PartialSum, i / 200.0, 0.3) - u[i], -error, error);
        }
    }

    [Fact]
    public void Closed_form_cases_and_letters_are_refused()
    {
        var robin = new RobinCondition(1, 1);
        Assert.Throws<ArgumentException>(() => BoundaryValueProblems.HeatEquation(x, x, t, 1, 1, robin, robin, (t, t), null, 3, 10));
        Assert.Throws<ArgumentException>(() => BoundaryValueProblems.HeatEquation(x, x, t, 1, 1, RobinCondition.Dirichlet,
            new RobinCondition(0, 1), (t, t), null, 3, 10));
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.HeatEquation(x, x, t, E.Variable("a"), 1, robin,
            new RobinCondition(2, 1), (t, t), null, 3, 10));
    }

    // u_x = -50u at 0 gives the boundary mode close to e^(-50x), eigenvalue close to -2500
    [Fact]
    public void Steep_boundary_mode_is_computed_to_full_accuracy()
    {
        var x = Expression.Variable("x");
        var solution = BoundaryValueProblems.HeatEquation(1, x, Expression.Variable("t"), 1, 1, new RobinCondition(50, 1),
            new RobinCondition(0, 1), (0, 0), source: null, terms: 2, digits: 10);
        var mode = solution.Spectrum.Eigenpairs[0].Eigenfunction;
        var context = EvaluationContext.Empty.WithDigits(80);
        Rational At(int end) => mode.Substitute("x", Expression.Constant(end)).Evaluate(context);

        // exactly X(1)/X(0) = 1/cosh s with s within 1e-19 of 50
        var ratio = At(1) / At(0) * (RationalMath.Exp(50, 60) / 2);
        Assert.InRange(ratio.ToDouble(), 0.999, 1.001);
    }

    [Fact]
    public async Task Nearly_zero_eigenvalue_ends_in_a_refusal_or_a_result()
    {
        var x = Expression.Variable("x");
        var run = Task.Run(() => Record.Exception(() => BoundaryValueProblems.HeatEquation(1, x, Expression.Variable("t"), 1, 1,
            new RobinCondition(1, 2), new RobinCondition(1, 1 - Rational.Pow(10, -25)), (0, 0), source: null, terms: 2, digits: 10)));
        var error = await run.WaitAsync(TimeSpan.FromSeconds(60));
        Assert.True(error is null or NotSupportedException or InvalidOperationException, error?.ToString());
    }
}
