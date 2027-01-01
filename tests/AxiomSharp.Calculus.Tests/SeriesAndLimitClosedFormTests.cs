using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Arithmetic-geometric, logarithmic and alternating zeta series; limits of reciprocal arguments and 1^∞.</summary>
public class SeriesAndLimitClosedFormTests
{
    private static readonly Expression N = Expression.Variable("n");
    private static readonly VariableExpression X = Expression.Variable("x");

    // the closed form against the partial sum of the first "terms" terms
    private static void Sums(Expression term, int start, int terms = 200, double tolerance = 1e-12)
    {
        var sum = SeriesAnalysis.Sum(term, N, start);
        Assert.NotNull(sum);
        double partial = 0;
        for (int k = start; k < start + terms; k++)
        {
            partial += term.Substitute("n", Expression.Constant(new Rational(k))).Evaluate().ToDouble();
        }

        Assert.Equal(partial, sum.Evaluate().ToDouble(), tolerance);
    }

    [Fact]
    public void Arithmetic_geometric_series()
    {
        Sums(N / Expression.Pow(2, N), 1);                                        // 2
        Sums(N * N / Expression.Pow(2, N), 1);                                    // 6
        Sums(N * Expression.Pow(new Rational(1, 3), N), 1);                       // 3/4
        Sums((N + 1) / Expression.Pow(3, N), 0);
        Sums(N * Expression.Pow(new Rational(-1, 2), N), 3);
        Sums(Expression.Pow(-1, N) * N / Expression.Pow(2, N), 1);
        Sums((2 * N - 1) / Expression.Pow(2, N + 1), 1);
        Sums(N * Expression.Pow(2, N) / Expression.Pow(3, N), 1);
        Assert.Null(SeriesAnalysis.Sum(N * Expression.Pow(2, N), N));             // divergent
    }

    [Fact]
    public void Logarithmic_series()
    {
        Sums(1 / (N * Expression.Pow(2, N)), 1);                                  // ln 2
        Sums(3 / (N * Expression.Pow(4, N)), 3);
        Sums(Expression.Pow(-1, N + 1) / (N * Expression.Pow(2, N)), 1);          // ln(3/2)
    }

    [Fact]
    public void Alternating_zeta_series()
    {
        // the error of an alternating partial sum is below the first omitted term
        Sums(Expression.Pow(-1, N) / (N * N), 1, 2000, 1e-6);                     // -pi^2/12
        Sums(Expression.Pow(-1, N + 1) / (N * N), 1, 2000, 1e-6);
        Sums(3 * Expression.Pow(-1, N) / (5 * N * N), 2, 2000, 1e-6);
        Sums(Expression.Pow(-1, N + 1) / Expression.Pow(N, 4), 1, 2000, 1e-9);    // 7 pi^4/720
    }

    [Fact]
    public void Limits_with_reciprocal_arguments_at_infinity()
    {
        void At(Expression f, int sign, double expected)
        {
            var limit = Limits.LimitAtInfinity(f, X, sign);
            // found as a term; exact as a number only if that term is a rational constant
            Assert.NotNull(limit.Symbolic);
            Assert.Equal(limit.Symbolic is ConstantExpression, limit.IsExact);
            Assert.Equal(expected, limit.Value!.Value.ToDouble(), 1e-9);
        }

        At(X * Expression.Sin(1 / X), 1, 1);
        At(X * Expression.Sin(1 / X), -1, 1);
        At(X * (Expression.Exp(1 / X) - 1), 1, 1);
        At(X * (Expression.Exp(1 / X) - 1), -1, 1);
        At(X * X * (1 - Expression.Cos(2 / X)), 1, 2);
        At(X * Expression.Ln(1 + 3 / X), 1, 3);
        At(Expression.Pow(Expression.Cos(1 / X), X * X), 1, Math.Exp(-0.5));
    }

    [Fact]
    public void Limits_of_the_form_one_to_the_infinity()
    {
        void At0(Expression f, double expected)
        {
            var limit = Limits.Limit(f, X, 0);
            // found as a term; exact as a number only if that term is a rational constant
            Assert.NotNull(limit.Symbolic);
            Assert.Equal(limit.Symbolic is ConstantExpression, limit.IsExact);
            Assert.Equal(expected, limit.Value!.Value.ToDouble(), 1e-9);
        }

        At0(Expression.Pow(Expression.Sin(X) / X, 1 / (X * X)), Math.Exp(-1.0 / 6));
        At0(Expression.Pow(Expression.Tan(X) / X, 1 / (X * X)), Math.Exp(1.0 / 3));
        At0(Expression.Pow(Expression.Cos(X), 1 / (X * X)), Math.Exp(-0.5));
        At0(Expression.Pow(Expression.Exp(X) + X, 1 / X), Math.Exp(2));
    }

    [Fact]
    public void Taylor_series_at_a_removable_singularity()
    {
        void Near(Expression f, int order, Func<double, double> exact)
        {
            double t = 0.1;
            var value = f.Taylor(X, at: 0, order: order).Substitute("x", new Rational(1, 10)).Evaluate().ToDouble();
            Assert.Equal(exact(t), value, Math.Pow(t, order + 1));
        }

        Near(Expression.Sin(X) / X, 6, t => Math.Sin(t) / t);
        Near(X / (Expression.Exp(X) - 1), 6, t => t / (Math.Exp(t) - 1));     // 1 - x/2 + x^2/12 - x^4/720 + x^6/30240
        Near((1 - Expression.Cos(X)) / (X * X), 4, t => (1 - Math.Cos(t)) / (t * t));
        Assert.Throws<ArgumentException>(() => (Expression.Cos(X) / X).Taylor(X, at: 0, order: 3));
    }
}
