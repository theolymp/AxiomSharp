using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class PdeTimeDependentTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression t = Expression.Variable("t");
    private static readonly Expression zero = 0;
    private static readonly EndCondition fix = EndCondition.Dirichlet(0);

    private static Rational At(Expression e, Rational xv, Rational tv)
        => e.Evaluate(EvaluationContext.Empty.WithDigits(40).With("x", xv).With("t", tv));

    private static Rational Exp(Rational v) => RationalMath.Exp(v, 40);
    private static Rational Sin(Rational v) => RationalMath.Sin(v, 40);
    private static Rational Cos(Rational v) => RationalMath.Cos(v, 40);

    private static void Close(Rational expected, Rational actual)
        => Assert.True(Rational.Abs(expected - actual) < Rational.Pow(10, -12), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static void Same(Expression solution, Func<Rational, Rational, Rational> expected)
    {
        foreach (var (xv, tv) in new (Rational, Rational)[] { (new(1, 3), new(1, 2)), (2, new(7, 4)), (1, 0) })
        {
            Close(expected(xv, tv), At(solution, xv, tv));
        }
    }

    private static SeparatedSolution Heat(Expression f, Expression source)
        => BoundaryValueProblems.HeatEquation(f, x, t, 1, Expression.Pi, fix, fix, source: source, terms: 3);

    private static SeparatedSolution Wave(Expression source)
        => BoundaryValueProblems.WaveEquation(zero, zero, x, t, 1, Expression.Pi, fix, fix, source: source, terms: 3);

    [Fact]
    public void Heat_modes_solve_the_forced_equation()
    {
        // T' + 4T = cos t, T(0) = 0: T = (4 cos t + sin t - 4 e^{-4t}) / 17 (substitute); the mode sin x decays freely
        Same(Heat(Expression.Sin(x), Expression.Sin(2 * x) * Expression.Cos(t)).PartialSum,
            (a, b) => Exp(-b) * Sin(a) + Sin(2 * a) * (4 * Cos(b) + Sin(b) - 4 * Exp(-4 * b)) / 17);
        // resonance T' + T = e^{-t}: T = t e^{-t}
        Same(Heat(zero, Expression.Exp(-t) * Expression.Sin(x)).PartialSum, (a, b) => b * Exp(-b) * Sin(a));
        // T' + T = t e^{-t} cos t: (e^t T)' = t cos t, so T = e^{-t} (t sin t + cos t - 1)
        Same(Heat(zero, t * Expression.Exp(-t) * Expression.Cos(t) * Expression.Sin(x)).PartialSum,
            (a, b) => Exp(-b) * (b * Sin(b) + Cos(b) - 1) * Sin(a));
    }

    [Fact]
    public void Wave_modes_solve_the_forced_equation()
    {
        // resonance T'' + T = sin t, T(0) = T'(0) = 0: T = (sin t - t cos t) / 2
        Same(Wave(Expression.Sin(x) * Expression.Sin(t)).PartialSum, (a, b) => (Sin(b) - b * Cos(b)) / 2 * Sin(a));
        // T'' + 4T = t: T = t/4 - sin(2t)/8
        Same(Wave(t * Expression.Sin(2 * x)).PartialSum, (a, b) => (b / 4 - Sin(2 * b) / 8) * Sin(2 * a));
        // T'' + T = e^{2t}: T = (e^{2t} - cos t - 2 sin t) / 5
        Same(Wave(Expression.Exp(2 * t) * Expression.Sin(x)).PartialSum,
            (a, b) => (Exp(2 * b) - Cos(b) - 2 * Sin(b)) / 5 * Sin(a));
    }

    [Fact]
    public void Mixed_and_insulated_ends_with_a_source()
    {
        // u(0) = u_x(π) = 0: sin(x/2) has k = 1/2, so u = t e^{-t/4} sin(x/2) solves u_t = u_xx + e^{-t/4} sin(x/2)
        var mixed = BoundaryValueProblems.HeatEquation(zero, x, t, 1, Expression.Pi, EndCondition.Dirichlet(0),
            EndCondition.Neumann(0), Expression.Exp(-(t / 4)) * Expression.Sin(x / 2), 3);
        Same(mixed.PartialSum, (a, b) => b * Exp(-b / 4) * Sin(a / 2));
        // insulated ends, source independent of x: the mean alone, u' = t resp. u'' = e^t
        var (left, right) = (EndCondition.Neumann(0), EndCondition.Neumann(0));
        Same(BoundaryValueProblems.HeatEquation(zero, x, t, 1, Expression.Pi, left, right, t, 3).PartialSum, (_, b) => b * b / 2);
        Same(BoundaryValueProblems.WaveEquation(zero, zero, x, t, 1, Expression.Pi, left, right, Expression.Exp(t), 3).PartialSum,
            (_, b) => Exp(b) - 1 - b);
    }

    [Theory]
    [InlineData(false, "DD")]
    [InlineData(false, "DN")]
    [InlineData(false, "ND")]
    [InlineData(false, "NN")]
    [InlineData(true, "DD")]
    [InlineData(true, "DN")]
    [InlineData(true, "ND")]
    [InlineData(true, "NN")]
    public void Time_dependent_end_values_follow_a_separable_solution(bool wave, string ends)
    {
        // u = g(t) h(x) with g = e^{-t}, h'' = -h (heat) or g = cos t (wave). The lifting w = g w0(x) carries the end values
        // and v = g (h - w0) has the Fourier coefficients g(t) b_n, so the partial sum obeys u - w = g(t) (u(x,0) - w0).
        var g = wave ? Expression.Cos(t) : Expression.Exp(-t);
        var h = ends switch
        {
            "DD" => Expression.Cos(x),
            "NN" => Expression.Sin(x),
            _ => Expression.Cos(x) + Expression.Sin(x),
        };
        // h(0), h(π), h'(0), h'(π) for the three functions above
        var (left, right, w0) = ends switch
        {
            "DD" => (EndCondition.Dirichlet(g), EndCondition.Dirichlet(-g), 1 - 2 * x / Expression.Pi),
            "DN" => (EndCondition.Dirichlet(g), EndCondition.Neumann(-g), 1 - x),
            "ND" => (EndCondition.Neumann(g), EndCondition.Dirichlet(-g), x - Expression.Pi - 1),
            _ => (EndCondition.Neumann(g), EndCondition.Neumann(-g), x - x * x / Expression.Pi),
        };
        var u = wave
            ? BoundaryValueProblems.WaveEquation(h, zero, x, t, 1, Expression.Pi, left, right, terms: 3)
            : BoundaryValueProblems.HeatEquation(h, x, t, 1, Expression.Pi, left, right, terms: 3);
        foreach (var (xv, tv) in new (Rational, Rational)[] { (new(1, 3), new(1, 2)), (2, new(7, 4)) })
        {
            var w = At(w0, xv, 0);
            var scale = wave ? Cos(tv) : Exp(-tv);
            Close(scale * (At(u.PartialSum, xv, 0) - w), At(u.PartialSum, xv, tv) - scale * w);
        }
    }

    // h = 1 or -1 on [0, 1]: X_1 = pi cos(pi x) + h sin(pi x), X_2 = 2 pi cos(2 pi x) + h sin(2 pi x) and X_0 = e^{hx}. With
    // c = 2 the data are exact with three modes; sin(2 pi t) X_1 is resonant (ck = 2 pi) and e^{2t} X_0 is resonant (|ch| = 2).
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Wave_with_equal_robin_ratio_satisfies_equation_ends_and_initial_data(int h)
    {
        Expression a = t * t, b = Expression.Sin(t), sigma = h, pi = Expression.Pi;
        var mode0 = Expression.Exp(sigma * x);
        var mode1 = pi * Expression.Cos(pi * x) + sigma * Expression.Sin(pi * x);
        var mode2 = 2 * pi * Expression.Cos(2 * pi * x) + sigma * Expression.Sin(2 * pi * x);
        var c1 = (a - b) / sigma;
        var w = (c1 - a) / sigma + c1 * x;
        var q = w.Differentiate("t").Differentiate("t")
                + (Expression.Exp(2 * t) + Expression.Cos(t)) * mode0 + Expression.Sin(2 * pi * t) * mode1;
        var f = w.Substitute("t", zero) + 3 * mode0 + mode2;
        var g = w.Differentiate("t").Substitute("t", zero) + mode1 - mode0;
        var robin = new RobinCondition(-h, 1);
        var u = BoundaryValueProblems.WaveEquation(f, g, x, t, 2, Rational.One, robin, robin, (a, b), q, terms: 3).PartialSum;

        var residual = u.Differentiate("t").Differentiate("t") - 4 * u.Differentiate("x").Differentiate("x") - q;
        var end = u.Differentiate("x") - sigma * u;
        var velocity = u.Differentiate("t");
        foreach (var (xv, tv) in new (Rational, Rational)[] { (new(1, 3), new(1, 2)), (new(4, 5), new(7, 4)) })
        {
            Close(0, At(residual, xv, tv));
            Close(At(a, 0, tv), At(end, 0, tv));
            Close(At(b, 0, tv), At(end, 1, tv));
            Close(At(f, xv, 0), At(u, xv, 0));
            Close(At(g, xv, 0), At(velocity, xv, 0));
        }
    }

    [Fact]
    public void Unsupported_time_dependence_is_refused()
    {
        Assert.Throws<NotSupportedException>(() => Heat(zero, Expression.Ln(1 + t) * Expression.Sin(x)));
        Assert.Throws<NotSupportedException>(() => Heat(zero, Expression.Sin(x * t)));
    }
}
