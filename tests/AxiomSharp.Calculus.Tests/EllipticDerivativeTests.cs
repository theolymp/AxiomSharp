using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Partial derivatives of the elliptic integrals in every argument. Each symbolic derivative is compared with a central
/// difference (f(t + h) - f(t - h)) / 2h of the numeric evaluation, h = 1e-5; the error of the difference is O(h^2) = 1e-10, far below the tolerance 1e-6.
/// </summary>
public class EllipticDerivativeTests
{
    private static readonly Expression n = Expression.Variable("n");
    private static readonly Expression p = Expression.Variable("p");
    private static readonly Expression k = Expression.Variable("k");
    private static readonly Rational H = new(1, 100000);

    private static MultiArgFunctionExpression F(Expression a, Expression b) => new("EllipticF", [a, b]);
    private static MultiArgFunctionExpression E(Expression a, Expression b) => new("EllipticE", [a, b]);
    private static MultiArgFunctionExpression Pi(Expression a, Expression b, Expression c) => new("EllipticPi", [a, b, c]);

    private static double Eval(Expression e, params (string, Rational)[] vars)
    {
        var ctx = EvaluationContext.Of(vars[0]).WithDigits(30);
        foreach (var v in vars.Skip(1))
        {
            ctx = ctx.With(v.Item1, v.Item2);
        }

        return e.Evaluate(ctx).ToDouble();
    }

    private static void Check(Expression f, string variable, params (string, Rational)[] point)
    {
        var d = Eval(f.Differentiate(variable), point);
        double At(Rational shift) => Eval(f, point.Select(q => q.Item1 == variable ? (q.Item1, q.Item2 + shift) : q).ToArray());
        var numeric = (At(H) - At(-H)) / (2 * 1e-5);
        Assert.True(Math.Abs(d - numeric) < 1e-6, $"d/d{variable} {f}: symbolic {d}, central difference {numeric}");
    }

    // sample points (n, phi, k): inside the domain n sin^2 phi < 1, k^2 sin^2 phi < 1
    private static readonly (string, Rational)[][] Points =
    [
        [("n", new(3, 10)), ("p", new(7, 10)), ("k", new(1, 2))],
        [("n", new(-2, 5)), ("p", new(11, 10)), ("k", new(3, 10))],
        [("n", new(1, 5)), ("p", new(1, 2)), ("k", new(4, 5))],
    ];

    [Fact]
    public void First_kind_in_phi_and_k()
    {
        foreach (var pt in Points) { Check(F(p, k), "p", pt); Check(F(p, k), "k", pt); }
    }

    [Fact]
    public void Second_kind_in_phi_and_k()
    {
        foreach (var pt in Points) { Check(E(p, k), "p", pt); Check(E(p, k), "k", pt); }
    }

    [Fact]
    public void Third_kind_in_n_phi_and_k()
    {
        foreach (var pt in Points)
        {
            foreach (var v in new[] { "n", "p", "k" })
            {
                Check(Pi(n, p, k), v, pt);
            }
        }
    }

    [Fact]
    public void Complete_integrals_in_the_modulus()
    {
        // dK/dk = E(k)/(k(1-k^2)) - K/k, dE/dk = (E(k) - K)/k
        foreach (var kv in new[] { new Rational(1, 2), new Rational(3, 10), new Rational(4, 5) })
        {
            Check(Expression.Function("EllipticK", k), "k", ("k", kv));
            Check(Expression.Function("EllipticE", k), "k", ("k", kv));
        }
    }

    [Fact]
    public void Chain_rule_through_every_argument()
    {
        var x = Expression.Variable("x");
        // d/dx F(x^2, x/3) = F_phi 2x + F_k / 3
        Check(F(x * x, x / 3), "x", ("x", new Rational(3, 4)));
        Check(E(x * x, x / 3), "x", ("x", new Rational(1, 2)));
        Check(Pi(x / 2, x * x, x / 3), "x", ("x", new Rational(3, 4)));
        // arcsin amplitude keeps the old simplification: d/dx F(arcsin x, 1/2) = 1/sqrt((1-x^2)(1-x^2/4))
        Check(F(Expression.Function("arcsin", x), Expression.Constant(new Rational(1, 2))), "x", ("x", new Rational(1, 3)));
        // an argument without the variable contributes nothing
        Assert.DoesNotContain("EllipticF", F(x, Expression.Constant(new Rational(1, 2))).Differentiate("x").ToString());
    }
}
