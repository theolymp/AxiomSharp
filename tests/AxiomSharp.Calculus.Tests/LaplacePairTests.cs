using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Every inverse of a non-rational transform is checked by integrating $\int_0^\infty e^{-st}f(t)\,dt$ numerically and
/// comparing with $F(s)$ at two points.
/// </summary>
public class LaplacePairTests
{
    private static readonly VariableExpression t = new("t");
    private static readonly VariableExpression s = new("s");

    private static double Value(Expression e, VariableExpression v, double at)
        => e.Evaluate(EvaluationContext.Empty.WithDigits(25).With(v.Name, Rational.FromDouble(at))).ToDouble();

    // t = eᵘ with the trapezoidal rule: the integrand decays doubly exponentially at both ends
    private static double Quadrature(Expression f, double s0)
    {
        const double h = 0.05;
        var sum = 0.0;
        for (var u = -60.0; u <= Math.Log(60 / s0); u += h)
        {
            var at = Math.Exp(u);
            var weight = at * Math.Exp(-s0 * at);
            if (weight > 1e-18)
            {
                sum += weight * Value(f, t, at);
            }
        }

        return sum * h;
    }

    private static void Check(Expression F, double tolerance = 1e-7)
    {
        var f = Transforms.Laplace.InverseTransform(F, s, t);
        Assert.False(f.ToString()!.Contains("InverseLaplace"), F.ToString() + " => " + f);
        foreach (var at in new[] { 1.5, 3.0 })
        {
            var (expected, actual) = (Value(F, s, at), Quadrature(f, at));
            Assert.True(Math.Abs(expected - actual) <= tolerance, $"{F} => {f}: {expected} vs {actual}");
        }
    }

    [Fact]
    public void Exponentials_of_the_square_root()
    {
        var root = Expression.Sqrt(s);
        Check(Expression.Exp(-root));
        Check(Expression.Exp(-2 * root) / s);
        Check(Expression.Exp(-root) / root);
        Check(Expression.Exp(-root) / Expression.Pow(s, Expression.Constant(new Rational(3, 2))));
    }

    [Fact]
    public void Fractional_powers_and_roots_of_quadratics()
    {
        // t^{ν-1} has an integrable singularity at 0; the substitution t = eᵘ resolves it
        Check(1 / Expression.Sqrt(s));
        Check(3 / Expression.Sqrt(s + 1));
        Check(1 / Expression.Sqrt(s * s + 1));
        Check(1 / (s * Expression.Sqrt(s + 4)));
        Check(1 / (Expression.Sqrt(s) + 1));
        Check(Expression.Exp(-1 / s) / s);
    }

    [Fact]
    public void Arctangent_and_logarithms()
    {
        Check(Expression.Atan(2 / s));
        // Si has no numerical evaluation in an expression context: check by the forward transform instead
        var si = Transforms.Laplace.InverseTransform(Expression.Atan(1 / s) / s, s, t);
        Assert.Equal(Value(Expression.Atan(1 / s) / s, s, 2), Value(Transforms.Laplace.Transform(si, t, s), s, 2), 1e-12);
        Check(Expression.Ln((s + 2) / (s + 1)));
        Check(Expression.Ln(1 + 4 / (s * s)));
    }

    [Fact]
    public void Letters_need_a_proof_of_their_sign()
    {
        var a = new VariableExpression("a");
        var f = Transforms.Laplace.InverseTransform(Expression.Exp(-a * Expression.Sqrt(s)), s, t);
        Assert.Contains("InverseLaplace", f.ToString());
    }

    [Fact]
    public void Delayed_pieces_and_Laguerre_polynomials()
    {
        var u = Expression.Function("heaviside", t - 1);
        var delayed = Transforms.Laplace.Transform(u * Expression.BesselJ(Expression.Constant(0), t - 1), t, s);
        Assert.Equal(Math.Exp(-2) / Math.Sqrt(5), Value(delayed, s, 2), 1e-12);
        var root = Transforms.Laplace.Transform(u * Expression.Sqrt(t - 1), t, s);
        Assert.Equal(Math.Exp(-2) * Math.Sqrt(Math.PI) / (2 * Math.Pow(2, 1.5)), Value(root, s, 2), 1e-12);
        // L{L_n} = (s-1)^n/s^{n+1}
        var laguerre = Transforms.Laplace.Transform(Expression.LaguerreL(Expression.Constant(3), t), t, s);
        Assert.Equal(1.0 / 16, Value(laguerre, s, 2), 1e-12);
    }

    [Fact]
    public void Region_of_convergence()
    {
        static Expression? Bound(Expression f) => Transforms.Laplace.ConvergenceAbscissa(f, t);
        Assert.Equal("3", Bound(Expression.Exp(3 * t) * Expression.Sin(t))!.ToString());
        Assert.Equal("2", Bound(Expression.Function("sinh", 2 * t) + 1)!.ToString());
        Assert.Equal("-1", Bound(t * Expression.Exp(-t))!.ToString());
        Assert.Contains("infinity", Bound(Expression.Exp(-(t * t)))!.ToString());
        Assert.Null(Bound(1 / (t - 1)));
    }

    [Fact]
    public void Growing_functions_get_no_region_that_is_too_large()
    {
        static string Region(Expression f) => string.Join("; ", Steps.Capture(() => Transforms.Laplace.Transform(f, t, s)).Steps
            .Where(step => step.Description == "Region of convergence").Select(step => $"{step}"));
        // Ei(2t) grows like e^{2t}/(2t): its integral converges for Re s > 2 only
        Assert.DoesNotContain("s > 0", Region(Expression.Function("ei", 2 * t)));
        Assert.DoesNotContain("s > 0", Region(1 + Expression.Function("ei", 2 * t)));
        Assert.Contains("s > 3", Region(Expression.Exp(3 * t)));
        // the square root of e^{2t} grows like e^t: no region is stated
        Assert.Empty(Region(Expression.Sqrt(Expression.Exp(2 * t))));
        Assert.Equal("0", Transforms.Laplace.ConvergenceAbscissa(Expression.Function("ei", -t), t)!.ToString());
    }
}
