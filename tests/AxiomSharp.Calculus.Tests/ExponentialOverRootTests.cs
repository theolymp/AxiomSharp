using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// $\int e^{rx}(A + B\sqrt{q})\,dx$ with linear $q$: elementary results are checked by differentiation; the not elementary
/// verdicts are the erf-type integrals $\int\sqrt x\,e^x\,dx$ and $\int\frac{e^x}{\sqrt x}\,dx$ (both equal to erfi forms up to
/// elementary terms) and their relatives, which Liouville's theorem excludes.
/// </summary>
public class ExponentialOverRootTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = new(1, System.Numerics.BigInteger.Pow(10, 18));

    private static Rational At(Expression e, Rational v) => e.Evaluate(EvaluationContext.Of(("x", v)).WithDigits(30));
    private static Expression Sqrt(Expression u) => Expression.Sqrt(u);
    private static Expression Exp(Expression u) => Expression.Exp(u);

    private static void Elementary(Expression f)
    {
        var r = RischIntegration.Integrate(f, "x");
        Assert.True(r.Outcome == RischOutcome.Elementary, $"Expected elementary {f}: {r.Outcome} {r.Explanation}");
        var dF = r.Antiderivative!.Differentiate("x");
        foreach (var p in new[] { new Rational(5, 3), new Rational(17, 7), new Rational(13, 4) })
        {
            Assert.True(Rational.Abs(At(dF, p) - At(f, p)) < Tol, $"F' != f at {p} for F = {r.Antiderivative}");
        }
    }

    private static void NotElementary(Expression f)
    {
        var r = RischIntegration.Integrate(f, "x");
        Assert.True(r.Outcome == RischOutcome.NotElementary, $"Expected not elementary {f}: {r.Outcome} {r.Explanation}");
    }

    [Fact]
    public void Several_exponential_rates_are_left_to_the_other_deciders()
    {
        // sinh(x/2) + sinh(x/3) needs a common exponential, which this class does not handle: no exception, no verdict
        var r = RischIntegration.Integrate(Sqrt(x) * (Expression.Function("sinh", x / 2) + Expression.Function("sinh", x / 3)), "x");
        Assert.NotEqual(RischOutcome.NotElementary, r.Outcome);
    }

    [Fact]
    public void Erf_type_integrals_are_not_elementary()
    {
        // ∫ √x e^x dx: by parts it is √x e^x − ½∫ e^x/√x dx, and ∫ e^x/√x dx = √π erfi(√x)
        NotElementary(Sqrt(x) * Exp(x));
        // ∫ e^x/√(x+1) dx = e^{-1}√π erfi(√(x+1))
        NotElementary(Exp(x) / Sqrt(x + 1));
        NotElementary(Exp(x) / Sqrt(x));
        NotElementary(Exp(2 * x) * Sqrt(x));
        NotElementary(Exp(-x) * Sqrt(2 * x + 3));
        // x^{3/2} = x·√x: by parts this reduces to a non-zero multiple of ∫ √x e^x dx
        NotElementary(Exp(x) * Expression.Pow(x, new Rational(3, 2)));
        NotElementary(Exp(x) * Sqrt(x) * (x - 1));
        // ∫ e^x √(x+1) dx = e^x √(x+1) − ½∫ e^x/√(x+1) dx; the erf-type remainder is not elementary
        NotElementary(Exp(x) * Sqrt(x + 1));
        // 1/(√(x+1)+1) = (√(x+1)−1)/x: the e^x/x component a' + a = −1/x has no rational solution
        NotElementary(Exp(x) / (Sqrt(x + 1) + 1));
    }

    [Fact]
    public void Elementary_when_the_radical_part_is_a_derivative()
    {
        // e^x(√(x+1) + 1/(2√(x+1))) = d/dx(e^x √(x+1))
        Elementary(Exp(x) * (Sqrt(x + 1) + 1 / (2 * Sqrt(x + 1))));
        // e^x(√x + 1/(2√x)) = d/dx(e^x √x)
        Elementary(Exp(x) * (Sqrt(x) + 1 / (2 * Sqrt(x))));
    }

    [Fact]
    public void Constructed_antiderivatives_are_recovered()
    {
        // F = e^{rx} z with z = a + b√q; f = F' = e^{rx}(z' + r z) must come out elementary
        Expression Derivative(Expression z, Rational r) => Exp(Expression.Constant(r) * x) * (z.Differentiate("x") + Expression.Constant(r) * z);
        Elementary(Derivative(Sqrt(x) / (x + 2) + x * Sqrt(x), new Rational(-3)));
        Elementary(Derivative(Sqrt(x + 1) / (x * x + 1) + 2 * Sqrt(x + 1), new Rational(2)));
        Elementary(Derivative((x - 1) / Sqrt(x) + 3 * x * Sqrt(x), new Rational(1, 2)));
        Elementary(Derivative(Sqrt(x + 1) * (x + 3) / (2 * x - 1), new Rational(-1)));
    }

    [Fact]
    public void Public_integral_keeps_the_unevaluated_form_for_not_elementary_integrands()
    {
        var f = Sqrt(x) * Exp(x);
        var result = SymbolicIntegration.Integrate(f, "x");
        Assert.Contains("integral", result.ToString());
    }

    [Fact]
    public void Public_integral_handles_constant_factors_that_Risch_leaves_undecided()
    {
        // ln 2 and e^2 are constants: RischIntegration reports Undecided, the public integral returns the closed form
        var ln2 = Expression.Function("ln", 2);
        foreach (var f in new[] { ln2 / (x * x + 1), Expression.Exp(2) * x })
        {
            Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(f, "x").Outcome);
            var F = SymbolicIntegration.Integrate(f, "x");
            Assert.DoesNotContain("integral", F.ToString());
            var dF = F.Differentiate("x");
            foreach (var p in new[] { new Rational(5, 3), new Rational(17, 7) })
            {
                Assert.True(Rational.Abs(At(dF, p) - At(f, p)) < Tol, $"F' != f for {F}");
            }
        }
    }
}
