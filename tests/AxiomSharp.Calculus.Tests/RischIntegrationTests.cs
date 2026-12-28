using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Xunit.Abstractions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Risch algorithm: elementary results are checked by differentiation at sample points and against closed forms
/// derived by hand; non-elementary verdicts are the classical examples whose proofs are sketched in the comments.
/// </summary>
public class RischIntegrationTests(ITestOutputHelper output)
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = new(1, System.Numerics.BigInteger.Pow(10, 18));

    private static Rational At(Expression e, Rational v) => e.Evaluate(EvaluationContext.Of(("x", v)).WithDigits(30));
    private static Expression Exp(Expression u) => Expression.Exp(u);
    private static Expression Ln(Expression u) => Expression.Function("ln", u);

    private Expression Elementary(Expression f)
    {
        var r = RischIntegration.Integrate(f, "x");
        output.WriteLine($"{f}: {r.Outcome} {r.Antiderivative} {r.Explanation}");
        Assert.True(r.Outcome == RischOutcome.Elementary, $"Expected other outcome {f}: {r.Outcome} {r.Explanation}");
        var F = r.Antiderivative!;
        var dF = F.Differentiate("x");
        foreach (var p in new[] { new Rational(5, 3), new Rational(17, 7), new Rational(13, 4) })
        {
            Assert.True(Rational.Abs(At(dF, p) - At(f, p)) < Tol, $"F' != f at {p} for F = {F}");
        }

        return F;
    }

    private void NotElementary(Expression f)
    {
        var r = RischIntegration.Integrate(f, "x");
        output.WriteLine($"Expected other outcome {f}: {r.Outcome} {r.Explanation}");
        Assert.True(r.Outcome == RischOutcome.NotElementary, $"Expected other outcome {f}: {r.Outcome} {r.Explanation}");
    }

    [Fact]
    public void Gaussian_and_exponential_integral_are_not_elementary()
    {
        // e^{x²}: Dy + 2xy = 1 has no rational solution (degree bound -1)
        NotElementary(Exp(x * x));
        NotElementary(Exp(-(x * x)));
        // e^x/x: Dy + y = 1/x, a pole of y at 0 would give a double pole on the left
        NotElementary(Exp(x) / x);
        // 1/ln x: R(z) = 1 - z/x is not constant (residue criterion)
        NotElementary(1 / Ln(x));
        // ln x/(x+1): ∫ 1/(x+1) = ln(x+1) is not a constant multiple of ln x (dilogarithm)
        NotElementary(Ln(x) / (x + 1));
        // e^{e^x} = Ei(e^x)' / … : Dy + e^x y = 1 has no solution in Q(x, e^x)
        NotElementary(Exp(Exp(x)));
        // e^x ln x = (e^x ln x - Ei(x))'
        NotElementary(Exp(x) * Ln(x));
        // x^x = e^{x ln x}
        NotElementary(Expression.Pow(x, x));
    }

    [Fact]
    public void Elementary_exponential_integrals()
    {
        // ∫ x e^{x²} = e^{x²}/2, so F(1) - F(0) = (e - 1)/2
        var F = Elementary(x * Exp(x * x));
        var e = RationalMath.E(30);
        Assert.True(Rational.Abs(At(F, 1) - At(F, 0) - (e - 1) / 2) < Tol);
        // ∫ (x² + 1) e^{x²}... (2x² + 1) e^{x²} = (x e^{x²})'
        var G = Elementary((2 * x * x + 1) * Exp(x * x));
        Assert.True(Rational.Abs(At(G, 1) - At(G, 0) - e) < Tol);
        // ∫ e^x/x - e^x/x² = e^x/x
        Elementary(Exp(x) / x - Exp(x) / (x * x));
        // ∫ x³ e^{x}  and a quotient by e^x
        Elementary(Expression.Pow(x, 3) * Exp(x));
        Elementary(x / Exp(x));
        // e^{2x}/(e^x + 1): substitution u = e^x gives u - ln(u + 1)
        Elementary(Exp(2 * x) / (Exp(x) + 1));
        // e^{x/2} and e^x share the generator e^{x/2}
        Elementary(Exp(x / 2) * Exp(x));
    }

    [Fact]
    public void Elementary_logarithmic_integrals()
    {
        // ∫ ln x = x ln x - x: F(e) - F(1) = 1 checked via F(2) - F(1) = 2 ln 2 - 1
        var F = Elementary(Ln(x));
        var ln2 = RationalMath.Ln(2, 30);
        Assert.True(Rational.Abs(At(F, 2) - At(F, 1) - (2 * ln2 - 1)) < Tol);
        // ∫ ln(x)² = x ln² x - 2x ln x + 2x
        Elementary(Ln(x) * Ln(x));
        // ∫ ln x / x = ln² x / 2
        var G = Elementary(Ln(x) / x);
        Assert.True(Rational.Abs(At(G, 2) - At(G, 1) - ln2 * ln2 / 2) < Tol);
        // ∫ 1/(x ln x) = ln ln x
        Elementary(1 / (x * Ln(x)));
        // ∫ ln(x² + 1)
        Elementary(Ln(x * x + 1));
        // nested: ∫ 1/(x ln x ln ln x) = ln ln ln x
        Elementary(1 / (x * Ln(x) * Ln(Ln(x))));
    }

    [Fact]
    public void ResiduesOfAnIrreducibleCubicInALogarithmicOrExponentialTower()
    {
        // t = ln x: ∫ dx/(x (t³ + t + 1)) = ∫ du/(u³ + u + 1) = Σ_{α³+α+1=0} ln(ln x - α)/(3α² + 1), one RootSum with the generator inside
        var lx = Ln(x);
        var F = Elementary(1 / (x * (Expression.Pow(lx, 3) + lx + 1)));
        Assert.Contains("RootSum", F.ToString());
        Assert.Contains("ln(x)", F.ToString());
        // t = e^x: ∫ e^x/(e^{3x} + e^x + 1) dx = ∫ du/(u³ + u + 1) with u = e^x
        var ex = Exp(x);
        var G = Elementary(ex / (Expression.Pow(ex, 3) + ex + 1));
        Assert.Contains("RootSum", G.ToString());
    }

    [Fact]
    public void Rational_functions_with_quadratic_residues()
    {
        // ∫ 1/(x² - 2) = (1/(2√2)) ln|(x - √2)/(x + √2)|: F(1) - F(0) = ln((√2-1)/(√2+1))/(2√2)
        var F = Elementary(1 / (x * x - 2));
        var s2 = RationalMath.Sqrt(2, 30);
        var expected = RationalMath.Ln((s2 - 1) / (s2 + 1), 30) / (2 * s2);
        Assert.True(Rational.Abs(At(F, 1) - At(F, 0) - expected) < Tol);
        // Rioboo's example: the residues are ±i/2... the naive arctangent of a quotient jumps at x = ±√2, the
        // polynomial arctangents do not. Reference: composite Simpson rule over [0, 2] (h = 1/500, error < 1e-9).
        var f = (Expression.Pow(x, 4) - 3 * x * x + 6) / (Expression.Pow(x, 6) - 5 * Expression.Pow(x, 4) + 5 * x * x + 4);
        var G = Elementary(f);
        double Fd(double t) => (t * t * t * t - 3 * t * t + 6) / (Math.Pow(t, 6) - 5 * Math.Pow(t, 4) + 5 * t * t + 4);
        int n = 1000;
        double h = 2.0 / n, sum = Fd(0) + Fd(2);
        for (int i = 1; i < n; i++)
        {
            sum += (i % 2 == 1 ? 4 : 2) * Fd(i * h);
        }

        Assert.True(Math.Abs((At(G, 2) - At(G, 0)).ToDouble() - sum * h / 3) < 1e-8, $"Expected continuity {(At(G, 2) - At(G, 0)).ToDouble()} vs {sum * h / 3}");
        // 1/(x⁴ + 1): residues ±(1 ± i)√2/8, roots of the irreducible quartic 256z⁴ + 1, which splits over Q(√2, i).
        // Reference: ∫_0^1 dx/(x⁴ + 1) = (π + 2 ln(1 + √2))/(4√2) (partial fractions over x² ± √2 x + 1)
        var quartic = Elementary(1 / (Expression.Pow(x, 4) + 1));
        var q1 = (RationalMath.Pi(30) + 2 * RationalMath.Ln(1 + s2, 30)) / (4 * s2);
        Assert.True(Rational.Abs(At(quartic, 1) - At(quartic, 0) - q1) < Tol, $"Expected {q1.ToDouble()} got {quartic}");
        // ∫ 1/(x³ + x) and a repeated factor (Hermite)
        Elementary(1 / (Expression.Pow(x, 3) + x));
        Elementary(1 / Expression.Pow(x * x + 1, 2));
    }

    [Fact]
    public void Residues_of_degree_three_over_parameters_give_a_root_sum()
    {
        foreach (var f in new[] { 1 / (x * x * x + a), x / (x * x * x + x + a) })
        {
            var r = RischIntegration.Integrate(f, "x");
            output.WriteLine($"{f}: {r.Outcome} {r.Antiderivative}");
            Assert.Equal(RischOutcome.Elementary, r.Outcome);
            var derivative = r.Antiderivative!.Differentiate("x");
            // F' = f at a = 3 (all roots of x^3 + 3 and x^3 + x + 3 are simple) and three points x
            foreach (var xv in new[] { new Rational(1, 2), new Rational(2), new Rational(-3, 2) })
            {
                var values = new Dictionary<string, Rational> { ["x"] = xv, ["a"] = new Rational(3) };
                Assert.True(Rational.Abs(derivative.Evaluate(values) - f.Evaluate(values)) < new Rational(1, 10_000_000_000));
            }
        }
        // the quadratic path is unchanged: the sign of a is unknown
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(1 / (x * x + a), "x").Outcome);
    }

    [Fact]
    public void Quadratic_residues_over_parameters_use_the_real_arctangent_form()
    {
        var b = Expression.Variable("b");
        var c = Expression.Variable("c");
        ExactlyElementary(1 / (x * x + a * a));
        ExactlyElementary(1 / (a * a * x * x + 1));
        ExactlyElementary(x / (x * x + a * a));
        ExactlyElementary(1 / (x * x + 2 * b * x + b * b + c * c));
        ExactlyElementary(Exp(x) / (Exp(x) * Exp(x) + a * a));
        ExactlyElementary(Exp(x) / (Exp(2 * x) + a * a));
        ExactlyElementary(1 / (x * x - a * a));
    }

    private static Expression Tan(Expression u) => Expression.Function("tan", u);

    [Fact]
    public void Tangent_monomial_elementary_cases()
    {
        // t = tan x, Dt = 1 + t^2: the polynomial part loses its top term to D(c t^(n-1)), a leftover p1 t needs p1 = 2 c u' (c constant): c ln(1 + t^2)
        var t = Tan(x);
        Elementary(t);                      // -ln cos x
        Elementary(t * t);                  // tan x - x
        Elementary(t * t * t);              // tan^2 x / 2 + ln cos x
        Elementary((1 + t * t) * t);        // tan^2 x / 2
        Elementary(x * (1 + t * t));        // x tan x + ln cos x
        Elementary(x * Tan(x * x));         // u = x^2: -ln(cos x^2) / 2
        Elementary(1 / t);                  // normal denominator t: ln sin x
        Elementary(1 / (1 + t * t));        // special pole of order 1: cos^2 x = x/2 + sin(2x)/4
        Elementary(x / (1 + t * t));        // c' - 2 i c = x has the rational solution x i / 2 + 1/4
        Elementary(1 / Expression.Pow(1 + t * t, 2));
        Elementary(t / (1 + t * t));        // sin x cos x
    }

    [Fact]
    public void Tangent_monomial_not_elementary_cases()
    {
        var t = Tan(x);
        NotElementary(x * t);               // p1 = x is no constant multiple of 2u' = 2
        NotElementary(t / x);               // p1 = 1/x
        NotElementary(1 / (x * (1 + t * t))); // cos^2 x / x: the special pole has c' - 2 i c = 1/x, which has no rational solution
        NotElementary(x * x * t);
    }

    [Fact]
    public void Tangent_monomial_with_letters()
    {
        // u = a x gives Dt = a (1 + t^2); the same reduction runs over Q(a, b)(x)
        var t = Tan(a * x);
        BinomialLetters(t, RischOutcome.Elementary, "");                       // -ln cos(a x) / a
        BinomialLetters(t * t, RischOutcome.Elementary, "");                   // tan(a x) / a - x
        BinomialLetters(x * (1 + t * t), RischOutcome.Elementary, "");         // x tan(a x) / a + ln cos(a x) / a^2
        BinomialLetters(Expression.Variable("b") * t, RischOutcome.Elementary, "");
        BinomialLetters(1 / (1 + t * t), RischOutcome.Elementary, "");         // special pole: cos^2(a x)
        NotElementary(x * t);                       // p1 = x is no constant multiple of 2a
        NotElementary(t / x);
    }

    [Fact]
    public void Tangent_over_an_exponential_or_logarithm_elementary_cases()
    {
        // K = Q(x)(th), t = tan x over K, Dt = 1 + t^2, th = e^x (D th = th) or ln x (D th = 1/x)
        var t = Tan(x);
        var e = Exp(x);
        var l = Ln(x);
        Elementary(e * t + e * (1 + t * t));              // D(e^x tan x): the t^2 coefficient th forces c = th, nothing is left
        Elementary(l * (1 + t * t) + t / x);              // D(ln x tan x) = ln x (1 + t^2) + tan x / x
        Elementary(e * (1 + t * t) + e * t + t);          // e^x tan x + (-ln cos x): p1 = 1 = 2c with c = 1/2
        Elementary(e / (1 + t * t));                      // e^x cos^2 x: c' - 2i c = th has the solution c = th/(1 - 2i) in Q(i)(x)(th)
        Elementary(e * e * (1 + t * t) + 2 * e * e * t);  // D(e^{2x} tan x)
    }

    [Fact]
    public void Tangent_over_an_exponential_or_logarithm_not_elementary_cases()
    {
        var t = Tan(x);
        var e = Exp(x);
        var l = Ln(x);
        NotElementary(e * t);                  // p1 = th is no constant multiple of 2u' = 2 (the classical e^x tan x)
        NotElementary(l * t);                  // p1 = ln x
        NotElementary(l * (1 + t * t));        // = D(ln x tan x) - tan x / x, and p1 = -1/x is no constant
        NotElementary(e * e * (1 + t * t));    // = D(e^{2x} tan x) - 2 e^{2x} tan x, and p1 = -2 th^2
        NotElementary(l / (1 + t * t));        // top coefficient c1 = i/2, then c0' - 2i c0 = -i/(2x) has a simple pole on the right: no rational solution
    }

    [Fact]
    public void Unsupported_inputs_are_undecided()
    {
        // √x e^x is an exponential over a root: decided by ExponentialOverRoot (erf-type, not elementary)
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(Expression.Sqrt(x) * Exp(x), "x").Outcome);
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(Expression.Sqrt(x) * Expression.Function("tan", x), "x").Outcome);
        // a tangent above two other monomials is not covered
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(Exp(x) * Ln(x) * Tan(x), "x").Outcome);
        // the residues of 1/(x² + a) are ±1/(2√(-a)): the sign of a is not known, so this is not decided
        var a0 = Expression.Variable("a");
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(1 / (x * x + a0), "x").Outcome);
        // 1/(ln⁴x + ln x + 1)/x after t = ln x: sums over roots exist for rational functions of x only
        var t = Ln(x);
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(1 / (x * (Expression.Pow(t, 4) + t + 1)), "x").Outcome);
    }

    private static readonly Expression a = Expression.Variable("a");

    private static Expression Q(int n, int d = 1) => Expression.Constant(new Rational(n, d));
    private static Expression Pw(Expression b, int n, int d = 1) => Expression.Pow(b, Q(n, d));

    private sealed class Both_(IDisposable d1, IDisposable d2) : IDisposable { public void Dispose() { d2.Dispose(); d1.Dispose(); } }

    private void Binomial(Expression f, RischOutcome expected)
    {
        var r = RischIntegration.Integrate(f, "x");
        output.WriteLine($"{f}: {r.Outcome} {r.Antiderivative} {r.Explanation}");
        Assert.Equal(expected, r.Outcome);
        if (expected != RischOutcome.Elementary)
        {
            return;
        }
        // F' = f at sample points (x > 0 covers the rational powers of x)
        var dF = r.Antiderivative!.Differentiate("x");
        foreach (var v in new[] { new Rational(7, 10), new Rational(19, 10), new Rational(3) })
        {
            Assert.True(Rational.Abs(At(dF, v) - At(f, v)) < new Rational(1, 1_000_000_000), $"{f} at {v}");
        }
    }

    // Chebyshev: x^m (a + b x^n)^p is elementary iff p, (m+1)/n or (m+1)/n + p is an integer.
    [Fact]
    public void Binomial_differentials_follow_Chebyshev()
    {
        // m = 0, n = 3, p = -1/2: 1/3 and -1/6 are no integers
        Binomial(Pw(x * x * x + 1, -1, 2), RischOutcome.NotElementary);
        // p = 1/2: (m+1)/n = 1/3, 1/3 + 1/2 = 5/6
        Binomial(Pw(x * x * x + 1, 1, 2), RischOutcome.NotElementary);
        // m = 2, n = 3, p = -1/2: (m+1)/n = 1, substitution t^2 = 1 + x^3, F = (2/3) sqrt(1 + x^3)
        Binomial(x * x * Pw(x * x * x + 1, -1, 2), RischOutcome.Elementary);
        // m = -1/2, n = 1/4, p = 1/3: (m+1)/n = 2, substitution t^3 = 1 + x^(1/4)
        Binomial(Pw(x, -1, 2) * Pw(1 + Pw(x, 1, 4), 1, 3), RischOutcome.Elementary);
        // m = -1, n = 2, p = -1/2: (m+1)/n = 0
        Binomial(1 / (x * Pw(x * x + 1, 1, 2)), RischOutcome.Elementary);
        // m = 0, n = 2, p = 1/3: 1/2 and 5/6 are no integers
        Binomial(Pw(x * x + 1, 1, 3), RischOutcome.NotElementary);
        // m = 0, n = 2, p = -3/2: (m+1)/n + p = -1, third substitution: x/sqrt(1 + x^2)
        Binomial(Pw(x * x + 1, -3, 2), RischOutcome.Elementary);
    }

    [Fact]
    public void Binomial_differentials_with_letters()
    {
        var a = Expression.Variable("a"); var b = Expression.Variable("b");
        // m = 0, n = 3, p = -1/2 and p = 1/2: not elementary for every nonzero a, b
        Binomial(Pw(x * x * x + a, -1, 2), RischOutcome.NotElementary);
        Binomial(Pw(a + b * x * x * x, 1, 2), RischOutcome.NotElementary);
        // (m+1)/n = 1: F = 2 sqrt(a + b x^3) / (3 b)
        BinomialLetters(x * x * Pw(a + b * x * x * x, -1, 2), RischOutcome.Elementary, "x");
        // m = 1, n = 2, p = 1/2: (m+1)/n = 1
        BinomialLetters(x * Pw(a + b * x * x, 1, 2), RischOutcome.Elementary, "x");
        // p = 1: sqrt(x) (a + b x), x = t^2
        BinomialLetters(Pw(x, 1, 2) * (a + b * x), RischOutcome.Elementary, "x");
        // m = -1, n = 2, p = -1/2: elementary, but the residues need sqrt(a): honestly Undecided
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(1 / (x * Pw(a + b * x * x, 1, 2)), "x").Outcome);
        // (m+1)/n + p = -1: F = x / (a sqrt(a + b x^2))
        BinomialLetters(Pw(a + b * x * x, -3, 2), RischOutcome.Elementary, "x");
    }

    [Fact]
    public void Binomial_differentials_with_signed_letters()
    {
        var a = Expression.Variable("a"); var b = Expression.Variable("b");
        var f1 = 1 / (x * Pw(a + b * x * x, 1, 2));
        var f2 = Pw(a + b * x * x, -1, 2);
        static IDisposable Both(Condition c1, Condition c2) { var d1 = Assumptions.That(c1); var d2 = Assumptions.That(c2); return new Both_(d1, d2); }
        (Expression f, (Rational, Rational)[] sets, Func<IDisposable> assume, Rational[] xs)[] cases =
        [
            (f1, [(new Rational(2), new Rational(3)), (new Rational(5, 2), new Rational(7, 3))], () => Both(a > 0, b > 0), new Rational[] { new Rational(1, 10), new Rational(7, 10), new Rational(3) }),
            (f1, [(new Rational(-2), new Rational(3)), (new Rational(-5, 2), new Rational(7, 3))], () => Both(a < 0, b > 0), new Rational[] { new Rational(2), new Rational(3), new Rational(5) }),
            (f2, [(new Rational(2), new Rational(3)), (new Rational(5, 2), new Rational(7, 3))], () => Assumptions.That(b > 0), new Rational[] { new Rational(1, 10), new Rational(7, 10), new Rational(3) }),
            (f2, [(new Rational(2), new Rational(-3)), (new Rational(5, 2), new Rational(-7, 3))], () => Both(a > 0, b < 0), new Rational[] { new Rational(1, 10), new Rational(1, 3), new Rational(1, 2) }),
        ];
        // without assumptions: honestly Undecided
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(f1, "x").Outcome);
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(f2, "x").Outcome);
        foreach (var (f, sets, assume, xs) in cases)
        {
            using (assume())
            {
                var r = RischIntegration.Integrate(f, "x");
                output.WriteLine($"{f}: {r.Outcome} {r.Antiderivative}");
                Assert.Equal(RischOutcome.Elementary, r.Outcome);
                var dF = r.Antiderivative!.Differentiate("x");
                foreach (var (av, bv) in sets)
                {
                    foreach (var v in xs)
                    {
                        var ctx = EvaluationContext.Of(("x", v), ("a", av), ("b", bv)).WithDigits(30);
                        Assert.True(Rational.Abs(dF.Evaluate(ctx) - f.Evaluate(ctx)) < new Rational(1, 10_000_000_000), $"{f} at {v}, a={av}, b={bv}");
                    }
                }
            }
        }
    }

    // F' = f at a = 2, b = 3 and a = 5/2, b = 7/3, at three points x > 0 (tolerance 1e-10)
    private void BinomialLetters(Expression f, RischOutcome expected, string _)
    {
        var r = RischIntegration.Integrate(f, "x");
        output.WriteLine($"{f}: {r.Outcome} {r.Antiderivative} {r.Explanation}");
        Assert.Equal(expected, r.Outcome);
        var dF = r.Antiderivative!.Differentiate("x");
        foreach (var (av, bv) in new[] { (new Rational(2), new Rational(3)), (new Rational(5, 2), new Rational(7, 3)) })
        {
            foreach (var v in new[] { new Rational(7, 10), new Rational(19, 10), new Rational(3) })
            {
                var ctx = EvaluationContext.Of(("x", v), ("a", av), ("b", bv)).WithDigits(30);
                Assert.True(Rational.Abs(dF.Evaluate(ctx) - f.Evaluate(ctx)) < new Rational(1, 10_000_000_000), $"{f} at {v}, a={av}, b={bv}");
            }
        }
    }

    private void ExactlyElementary(Expression f)
    {
        var r = RischIntegration.Integrate(f, "x");
        output.WriteLine($"{f}: {r.Outcome} {r.Antiderivative} {r.Explanation}");
        Assert.Equal(RischOutcome.Elementary, r.Outcome);
        // exact: F' - f simplifies to 0 (no numeric sampling)
        // exp and ln calls are treated as independent symbols E_k, so the check is a rational-function identity in x, a, E_k
        var atoms = new Dictionary<string, Expression>();
        // exp(n x) = (exp x)^n for an integer n, the way the tower shares one generator
        Expression Atomize(Expression e) => e is FunctionExpression { FunctionName: "exp" } ex && ex.Argument.Differentiate("x").ToString() is var ds && int.TryParse(ds, out var nExp) && nExp > 1
            ? Expression.Pow(Atomize(Exp(x)), nExp)
            : e is FunctionExpression
            ? atoms.TryGetValue(e.ToString(), out var v) ? v : atoms[e.ToString()] = Expression.Variable($"E{atoms.Count}")
            : e.GetChildren().Count == 0 ? e : e.WithChildren([.. e.GetChildren().Select(Atomize)]);
        // (ln|u|)' = (ln u)' = u'/u
        Expression StripAbs(Expression e) => e is FunctionExpression { FunctionName: "abs" } ab ? StripAbs(ab.Argument)
            : e.GetChildren().Count == 0 ? e : e.WithChildren([.. e.GetChildren().Select(StripAbs)]);
        var residual = Atomize(StripAbs(r.Antiderivative!).Differentiate("x") - f);
        output.WriteLine($"  residual: {residual}");
        Assert.True(IsIdenticallyZero(residual), $"F' - f = {residual}");
    }

    // exact: the expression is a rational function N/D in its variables; it is zero exactly when the polynomial N is zero
    private static bool IsIdenticallyZero(Expression e)
    {
        var ring = new AxiomSharp.Core.Algebra.MultivariatePolynomialRing([.. e.GetVariables().Order(StringComparer.Ordinal)]);
        (AxiomSharp.Core.Algebra.MultivariatePolynomial<Rational> N, AxiomSharp.Core.Algebra.MultivariatePolynomial<Rational> D) Q(Expression u)
        {
            switch (u)
            {
                case ConstantExpression c: return (ring.Constant(c.Value), ring.One);
                case VariableExpression v: return (ring.Variable(v.Name), ring.One);
                case NegateExpression n: { var (p, q) = Q(n.Operand); return (-p, q); }
                case AddExpression ad: { var (p, q) = Q(ad.Left); var (r, s) = Q(ad.Right); return (p * s + r * q, q * s); }
                case SubtractExpression sb: { var (p, q) = Q(sb.Left); var (r, s) = Q(sb.Right); return (p * s - r * q, q * s); }
                case MultiplyExpression m: { var (p, q) = Q(m.Left); var (r, s) = Q(m.Right); return (p * r, q * s); }
                case DivideExpression d: { var (p, q) = Q(d.Left); var (r, s) = Q(d.Right); return (p * s, q * r); }
                case PowerExpression { Exponent: ConstantExpression { Value.IsInteger: true } k } pw:
                    {
                        var (p, q) = Q(pw.Base);
                        int n = (int)k.Value.Numerator;
                        return n >= 0 ? (p.Power(n), q.Power(n)) : (q.Power(-n), p.Power(-n));
                    }
                default: throw new NotSupportedException(u.ToString());
            }
        }
        return Q(e).N.IsZero;
    }

    [Fact]
    public void Symbolic_parameters_are_part_of_the_constant_field()
    {
        ExactlyElementary(x * Exp(a * x));
        ExactlyElementary(1 / (x * x - a * a));
        ExactlyElementary(Ln(a * x) / x);
        ExactlyElementary(x * Exp(a * x * x));
        ExactlyElementary(1 / (x * (Ln(x) + a)));
        ExactlyElementary(x * Ln(a * x));
        // x^a is not decided: a = -1 would give a logarithm
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(Expression.Pow(x, a), "x").Outcome);
    }

    [Fact]
    public void Symbolic_parameters_give_non_elementary_proofs()
    {
        // e^(a x²): Dy + 2 a x y = 1 has no rational solution for a ≠ 0
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(Exp(a * x * x), "x").Outcome);
        // e^x/(x + a): Dy + y = 1/(x + a) has no rational solution
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(Exp(x) / (x + a), "x").Outcome);
    }

    [Fact]
    public void Elliptic_integrals_are_decided()
    {
        var cubic = Expression.Pow(x, 3) + x + 1;
        // dx/√P and x dx/√P on the curve y² = P of genus 1: no elementary antiderivative
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / Expression.Sqrt(cubic), "x").Outcome);
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate((x + 2) / Expression.Sqrt(cubic), "x").Outcome);
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / Expression.Sqrt(Expression.Pow(x, 4) + 1), "x").Outcome);
        // (3x² + 1)/(2√P) = (√P)': the reduction leaves nothing
        var exact = RischIntegration.Integrate((3 * x * x + 1) / (2 * Expression.Sqrt(cubic)), "x");
        Assert.Equal(RischOutcome.Elementary, exact.Outcome);
        Assert.Equal(Expression.Sqrt(cubic).Tidy(), exact.Antiderivative!.Tidy());
        // x/√(x⁴ + 1) = (arsinh x²)'/2 has residues at infinity: not decided here
        Assert.NotEqual(RischOutcome.NotElementary, RischIntegration.Integrate(x / Expression.Sqrt(Expression.Pow(x, 4) + 1), "x").Outcome);
    }

    [Fact]
    public void Elliptic_integrals_of_the_third_kind_are_decided()
    {
        var root = Expression.Sqrt(Expression.Pow(x, 3) + 1);
        // pole at x = 1: P(1) = 2, the point (1, 1) on 2Y² = x³ + 1, i.e. (2, 4) on y² = x³ + 8. Its double is (-7/4, 13/8) (tangent slope 3x²/(2y) = 3/2):
        // not integral, so by the integrality of torsion points on an integral model (2, 4) has infinite order
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / ((x - 1) * root), "x").Outcome);
        // poles at 1 and 2: P(2) = 9 is a square, (2, 3) has order 6 on y² = x³ + 1, but the class of 2 at x = 1 alone has infinite order
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate((x + 3) / ((x - 1) * (x - 2) * root), "x").Outcome);
        // poles at the roots of x² + 3x + 9: the line y = 5 meets y² = x³ - 2 at (3, 5) and at the two conjugate points (α, 5), so their sum is
        // -(3, 5) = (3, -5). With A = B' = 2x + 3 both residues are 1/5 and only that sum counts; (3, 5) has infinite order (doubling gives
        // (129/100, -383/1000), not integral), so ∫(2x + 3)/((x² + 3x + 9)√(x³ - 2)) is not elementary
        var cubic = Expression.Sqrt(Expression.Pow(x, 3) - 2);
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate((2 * x + 3) / ((Expression.Pow(x, 2) + 3 * x + 9) * cubic), "x").Outcome);
        // on y² = x³ + 1 the same line y = 3 through (2, 3) of order 6 gives a point of finite order: the third-kind part is pseudo-elliptic, its
        // logarithm combines the function with the divisor 6·(2, -3) - 6∞ and the chord y - 3. What is left is 1/(3√(x³ + 1)), of the first kind, so the
        // integral is not elementary, and without that part it is; the slope is compared with the integrand by central differences
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate((2 * x + 2) / ((Expression.Pow(x, 2) + 2 * x + 4) * root), "x").Outcome);
        // (2x + 2)/(x² + 2x + 4) - 1/3 = (-x² + 4x + 2)/(3(x² + 2x + 4))
        var pseudo = (4 * x + 2 - Expression.Pow(x, 2)) / (3 * (Expression.Pow(x, 2) + 2 * x + 4) * root);
        var pseudoFound = RischIntegration.Integrate(pseudo, "x");
        Assert.Equal(RischOutcome.Elementary, pseudoFound.Outcome);
        foreach (var at in new[] { 0.5, 3.0 })
        {
            double F(double t) => pseudoFound.Antiderivative!.Substitute(x, Rational.FromDouble(t)).Evaluate().ToDouble();
            Assert.Equal(pseudo.Substitute(x, Rational.FromDouble(at)).Evaluate().ToDouble(), (F(at + 1e-5) - F(at - 1e-5)) / 2e-5, 1e-6);
        }
        // poles at the roots θ of the irreducible cubic g: y = t(x) = x² - 6x + 14 meets y² = x³ - 2 at (3, 5) and at (θ, t(θ)) for the roots of
        // g = x³ - 10x² + 34x - 66 (x³ - 2 - t² = -(x - 3)g). With A = g'·t every residue ratio c/t is 1, the three points sum to -(3, 5) of infinite order:
        // not elementary. On y² = x³ + 1 the same with t = x² - 4x + 7 through (2, 3) of order 6 and g = x³ - 7x² + 16x - 24 is pseudo-elliptic
        var g1 = Expression.Pow(x, 3) - 10 * Expression.Pow(x, 2) + 34 * x - 66;
        var cubicPoles = (3 * Expression.Pow(x, 2) - 20 * x + 34) * (Expression.Pow(x, 2) - 6 * x + 14) / (g1 * cubic);
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(cubicPoles, "x").Outcome);
        // A = g'·t mod g = 10x² - 10x - 8 (x³ = 7x² - 16x + 24 reduces g'·t = 3x⁴ - 26x³ + 93x² - 162x + 112)
        var g2 = Expression.Pow(x, 3) - 7 * Expression.Pow(x, 2) + 16 * x - 24;
        var cubicPseudo = (10 * Expression.Pow(x, 2) - 10 * x - 8) / (g2 * root);
        var cubicFound = RischIntegration.Integrate(cubicPseudo, "x");
        Assert.Equal(RischOutcome.Elementary, cubicFound.Outcome);
        foreach (var at in new[] { 0.5, 3.0 })
        {
            double F(double t) => cubicFound.Antiderivative!.Substitute(x, Rational.FromDouble(t)).Evaluate().ToDouble();
            Assert.Equal(cubicPseudo.Substitute(x, Rational.FromDouble(at)).Evaluate().ToDouble(), (F(at + 1e-5) - F(at - 1e-5)) / 2e-5, 1e-6);
        }
        // pole at x = 0: (0, 1) has order 3 on y² = x³ + 1 (the tangent there meets the curve three times),
        // and ∫dx/(x√(x³+1)) = ln|(√(x³+1) - 1)/(√(x³+1) + 1)|/3 is elementary (pseudo-elliptic): v = 1 - Y vanishes to order 3 at (0, 1)
        var found = RischIntegration.Integrate(1 / (x * root), "x");
        Assert.Equal(RischOutcome.Elementary, found.Outcome);
        var expected = Expression.Ln(Expression.Abs((root - 1) / (root + 1))) / 3;
        foreach (var at in new[] { new Rational(1, 2), new Rational(3) })
        {
            Assert.Equal(expected.Substitute(x, at).Evaluate().ToDouble(), found.Antiderivative!.Substitute(x, at).Evaluate().ToDouble(), 1e-9);
        }
        // Integrate rationalises with u = √(x³+1) and gets (1/3)ln|u - 1| - (1/3)ln(u + 1) from partial fractions; the final tidy step
        // merges the two logarithms with the same coefficient into the single one above
        var integrated = (1 / (x * root)).Integrate("x");
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(integrated.ToString(), "ln"));
        Assert.Equal(expected.Substitute(x, new Rational(2)).Evaluate().ToDouble(), integrated.Substitute(x, new Rational(2)).Evaluate().ToDouble(), 1e-9);
        // pole at x = 2: (2, 3) has order 6, v = A₁ + B₁Y with deg A₁ = 3, deg B₁ = 1 vanishes to order 6 there. The logarithm leaves
        // 1/((x-2)√P) - L' = -1/(3√P), a first-kind rest: not elementary, but (x + 1)/((x - 2)√P) = 3/((x-2)√P) + 1/√P is (the rest cancels)
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / ((x - 2) * root), "x").Outcome);
        var six = RischIntegration.Integrate((x + 1) / ((x - 2) * root), "x");
        Assert.Equal(RischOutcome.Elementary, six.Outcome);
        // the derivative is checked by Verify inside; here once more at a point: F'(3) by a central difference
        var h = new Rational(1, 100000);
        var slope = (six.Antiderivative!.Substitute(x, 3 + h).Evaluate().ToDouble() - six.Antiderivative!.Substitute(x, 3 - h).Evaluate().ToDouble()) / (2 * h.ToDouble());
        Assert.Equal(4 / Math.Sqrt(28), slope, 1e-6);
        // (x + 1)/(x√(x³+1)) = 1/(x√(x³+1)) + 1/√(x³+1): the pseudo-elliptic part is elementary, a first-kind rest remains
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate((x + 1) / (x * root), "x").Outcome);
    }

    [Fact]
    public void Poles_at_the_roots_of_a_quartic_factor_are_summed_on_the_curve()
    {
        var x = Expression.Variable("x");
        Expression X(int k) => Expression.Pow(x, k);
        // y = 5 meets y² = x³ - 2 at (3, 5) and at the roots of q = x² + 3x + 9. t = 5 + q·(x - 2) = x³ + x² + 3x - 13 agrees with 5 at the roots of q,
        // so t² - (x³ - 2) = q·g with the irreducible g = x⁴ - x³ + x² - 15x + 19. A = g'·t mod g = -7x³ + 17x² + 14x - 33 makes every ratio c/t equal to 1.
        // y - t vanishes at the four points (θ, t(θ)) and at the two conjugate points on y = 5, whose sum is -(3, 5): the θ-points sum to (3, 5),
        // a point of infinite order (its double is not integral), so the integral is not elementary
        var minusTwo = Expression.Sqrt(X(3) - 2);
        var chordCase = (-7 * X(3) + 17 * X(2) + 14 * x - 33) / ((X(4) - X(3) + X(2) - 15 * x + 19) * minusTwo);
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(chordCase, "x").Outcome);
        // t = (x - 1)³ + 4 passes through (-1, -4) and (2, 5) on y² = x³ + 17, t² - (x³ + 17) = (x + 1)(x - 2)·g with g = x⁴ - 5x³ + 12x² - 11x + 4,
        // and A = g'·t mod g = 2x³ - 9x² + 45x - 25. The line y = 3x - 1 through both points meets the curve again at (8, 23), so (-1, -4) + (2, 5) = -(8, 23)
        // and the θ-points sum to (8, 23); doubling it (slope 96/23) gives a non-integral x: infinite order, not elementary
        var seventeen = Expression.Sqrt(X(3) + 17);
        var rationalCase = (2 * X(3) - 9 * X(2) + 45 * x - 25) / ((X(4) - 5 * X(3) + 12 * X(2) - 11 * x + 4) * seventeen);
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(rationalCase, "x").Outcome);
        // with y = √(x³ + 1) and L(s) = ln|(y - s)/(y + s)|: L(s)' = (P's - 2Ps')/((P - s²)y). Take ℓ = 1 - x, which meets the curve at (0, 1) and at the roots of
        // q = x² - x + 2, and t = ℓ + q·(x - 3) = x³ - 4x² + 4x - 5, so t² - P = q·g with g = x⁴ - 7x³ + 15x² - 14x + 12. In F = L(t) - L(ℓ) + L(1)/3 the poles
        // at the roots of q cancel, and so does the one at x = 0 (y - ℓ has a simple zero at (0, 1), y - 1 a triple one): F' = (x⁴ - 5x³ + 17x² - 14x - 2)/(g y).
        // In the decision the θ-points sum to (0, 1), of order 3
        var root = Expression.Sqrt(X(3) + 1);
        Expression L(Expression s) => Expression.Ln(Expression.Abs((root - s) / (root + s)));
        var pseudo = (X(4) - 5 * X(3) + 17 * X(2) - 14 * x - 2) / ((X(4) - 7 * X(3) + 15 * X(2) - 14 * x + 12) * root);
        var expected = L(X(3) - 4 * X(2) + 4 * x - 5) - L(1 - x) + L(Expression.Constant(Rational.One)) / 3;
        var found = RischIntegration.Integrate(pseudo, "x");
        Assert.Equal(RischOutcome.Elementary, found.Outcome);
        double Change(Expression F) => F.Substitute(x, new Rational(3)).Evaluate().ToDouble() - F.Substitute(x, new Rational(1, 2)).Evaluate().ToDouble();
        Assert.Equal(Change(expected), Change(found.Antiderivative!), 1e-9);
        // a quadratic t = x² - 2x - 4 meets the curve only at the four θ-points (g = t² - P = x⁴ - 5x³ - 4x² + 16x + 15), which therefore sum to zero:
        // L(t)' = (2Pt' - P't)/(g y) = (x⁴ + 2x³ + 12x² + 4x - 4)/(g y) is elementary
        var quadratic = (X(4) + 2 * X(3) + 12 * X(2) + 4 * x - 4) / ((X(4) - 5 * X(3) - 4 * X(2) + 16 * x + 15) * root);
        var direct = RischIntegration.Integrate(quadratic, "x");
        Assert.Equal(RischOutcome.Elementary, direct.Outcome);
        Assert.Equal(Change(L(X(2) - 2 * x - 4)), Change(direct.Antiderivative!), 1e-9);
    }

    [Fact]
    public void Irrational_residue_ratios_at_quartic_poles_are_split_by_a_quadratic_subfield()
    {
        var x = Expression.Variable("x");
        Expression X(int k) => Expression.Pow(x, k);
        // g = x⁴ + 3x² + 1 has θ² = (-3 ± √5)/2, so √5 = ±(2θ² + 3) lies in Q(θ). With T = x² + x + 1: P - 5T² = -5g for P = 10x³ + 10x, so P(θ) = 5T(θ)²
        // and on y² = P the poles sit at (θ, √5·T(θ)). L = ln|(y - √5T)/(y + √5T)| has L' = √5(P'T - 2PT')/((P - 5T²)y) = -√5·10(-x⁴ + x³ - x + 1)/(-5g y),
        // so ∫(-x⁴ + x³ - x + 1)/(g y) dx = -√5/10·L: the residue ratio c/t is a multiple of √5, the points (θ, T(θ)) on the twist 5Z² = P sum to zero
        var y = Expression.Sqrt(10 * X(3) + 10 * x);
        var g = X(4) + 3 * X(2) + 1;
        var T = X(2) + x + 1;
        var twist = (-X(4) + X(3) - x + 1) / (g * y);
        var found = RischIntegration.Integrate(twist, "x");
        Assert.Equal(RischOutcome.Elementary, found.Outcome);
        var expected = -Expression.Sqrt(Expression.Constant(new Rational(5))) / 10
            * Expression.Ln(Expression.Abs((y - Expression.Sqrt(Expression.Constant(new Rational(5))) * T) / (y + Expression.Sqrt(Expression.Constant(new Rational(5))) * T)));
        double Change(Expression F) => F.Substitute(x, new Rational(3)).Evaluate().ToDouble() - F.Substitute(x, new Rational(1, 2)).Evaluate().ToDouble();
        Assert.Equal(Change(expected), Change(found.Antiderivative!), 1e-9);
        // the same with D = -3: g = x⁴ - x² + 1 (θ² = (1 ± √-3)/2), T = x² - x - 1 and P = 6x³ - 6x = -3T² + 3g; the logarithm becomes an arctangent,
        // (atan(√3T/y))' = √3(P'T - 2PT')/(2(P + 3T²)y), and ∫(-x⁴ - x³ - x + 1)/(g y) dx = -atan(√3T/y)/√3
        var y3 = Expression.Sqrt(6 * X(3) - 6 * x);
        var arc = (-X(4) - X(3) - x + 1) / ((X(4) - X(2) + 1) * y3);
        var turned = RischIntegration.Integrate(arc, "x");
        Assert.Equal(RischOutcome.Elementary, turned.Outcome);
        var sqrt3 = Expression.Sqrt(Expression.Constant(new Rational(3)));
        double Change3(Expression F) => F.Substitute(x, new Rational(3)).Evaluate().ToDouble() - F.Substitute(x, new Rational(2)).Evaluate().ToDouble();
        Assert.Equal(Change3(-Expression.Atan(sqrt3 * (X(2) - x - 1) / y3) / sqrt3), Change3(turned.Antiderivative!), 1e-9);
        // on y² = 10x³ + 10x the poles are (θ, t(θ)) with t = (2x² + 3)T mod g = 2x³ - x² + 3x + 1, and P - t² = -g(2x - 1)²: y - t touches the curve at
        // (1/2, 5/2), so the θ-points sum to -2(1/2, 5/2). With X = 10x, Y = 10y the point is (5, 25) on Y² = X³ + 100X; doubling (slope 7/2) gives
        // X = 9/4, not integral, so it has infinite order. A = g'·t mod g = 10(x³ + x² + x) gives c/t = 1; added to the twist case the ratio gets the rational part 1
        // and its rational part alone makes the integral non-elementary
        var mixed = (-X(4) + 11 * X(3) + 10 * X(2) + 9 * x + 1) / (g * y);
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(mixed, "x").Outcome);
        // under √(2x³ + 2x) = y/√5 the curve with P(θ) = T(θ)² is the rational one, and (x³ + x² + x)/(g√(2x³ + 2x)) has c/T = t/(10T), a multiple of √5:
        // only the twist component remains, and there the θ-points are the infinite-order points above
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate((X(3) + X(2) + x) / (g * Expression.Sqrt(2 * X(3) + 2 * x)), "x").Outcome);
    }

    [Fact]
    public void Poles_at_branch_points_are_reduced_away()
    {
        var x = Expression.Variable("x");
        var root = Expression.Sqrt(Expression.Pow(x, 3) - 1);
        // (√(x³-1)/(x-1))' = (x³/2 - 3x²/2 + 1)/((x-1)²√(x³-1)): the pole at the branch point x = 1 has no residue
        var exact = (Expression.Pow(x, 3) - 3 * Expression.Pow(x, 2) + 2) / (2 * Expression.Pow(x - 1, 2) * root);
        var found = RischIntegration.Integrate(exact, "x");
        Assert.Equal(RischOutcome.Elementary, found.Outcome);
        // 1/((x-1)√(x³-1)) = (-2/3·√(x³-1)/(x-1))' + (x-1)/(3√(x³-1)), and the rest is elliptic
        var rest = RischIntegration.Integrate(1 / ((x - 1) * root), "x");
        Assert.Equal(RischOutcome.NotElementary, rest.Outcome);
        // irrational residue ratio at the poles ±√-2: Q_α - Q_ᾱ is (-1/2, -3/8) on -8Z² = x³ - 1, a point of infinite order
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / ((Expression.Pow(x, 2) + 2) * root), "x").Outcome);
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / (x * (Expression.Pow(x, 2) + 2) * root), "x").Outcome);
        // with y = √(x³+1): (ln((y - 1 + x)/(y + 1 - x)) - 1/3·ln((y - 1)/(y + 1)))' = (-x² + 2x + 1)/((x² - x + 2)y) (the second log cancels the pole at x = 0);
        // under √(7x³ + 7) = √7·y the ratio c/t at the roots of x² - x + 2 is a multiple of √-7, and Q_α - Q_ᾱ is (0, -1) of order 3 on the twist Z² = x³ + 1
        var twisted = (-Expression.Pow(x, 2) + 2 * x + 1) / ((Expression.Pow(x, 2) - x + 2) * Expression.Sqrt(7 * Expression.Pow(x, 3) + 7));
        var pseudo = RischIntegration.Integrate(twisted, "x");
        Assert.Equal(RischOutcome.Elementary, pseudo.Outcome);
        Assert.Equal(twisted.Evaluate(x.Is(1)).ToDouble(), pseudo.Antiderivative!.Differentiate(x).Evaluate(x.Is(1)).ToDouble(), 1e-10);
    }

    [Fact]
    public void Quartics_without_a_rational_zero_use_a_rational_point()
    {
        // x⁴ + 1 has the rational points at infinity (leading coefficient 1), 2x⁴ + 1 the point (0, 1): x = 1/u makes the leading coefficient 1.
        // Then w = Y - u² - βu maps to a cubic. 1/(x√(x⁴ + 1)) and x/((x² + 1)√(x⁴ + 1)) are elementary (with t = x² they are integrals
        // under the root of a quadratic); the slopes are compared with the integrands by central differences
        foreach (var f in new[]
        {
            1 / (x * Expression.Sqrt(Expression.Pow(x, 4) + 1)),
            1 / (x * Expression.Sqrt(2 * Expression.Pow(x, 4) + 1)),
            x / ((x * x + 1) * Expression.Sqrt(Expression.Pow(x, 4) + 1)),
        })
        {
            var found = RischIntegration.Integrate(f, "x");
            Assert.Equal(RischOutcome.Elementary, found.Outcome);
            foreach (var at in new[] { 0.5, 2.0 })
            {
                double F(double t) => found.Antiderivative!.Substitute(x, Rational.FromDouble(t)).Evaluate().ToDouble();
                Assert.Equal(f.Substitute(x, Rational.FromDouble(at)).Evaluate().ToDouble(), (F(at + 1e-5) - F(at - 1e-5)) / 2e-5, 1e-6);
            }
        }
        // a pole at x = 1 under 2x⁴ + 1 becomes a point of infinite order on the cubic: not elementary
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / ((x - 1) * Expression.Sqrt(2 * Expression.Pow(x, 4) + 1)), "x").Outcome);
    }

    [Fact]
    public void Quartics_without_any_rational_point_are_decided_through_the_leading_coefficient()
    {
        // 3x⁴ + 3 has no rational point: with x = p/q in lowest terms, Y² = 3(p⁴ + q⁴) forces 3 | Y, so 3 | p⁴ + q⁴; fourth powers are 0 or 1 mod 3,
        // so 3 | p and 3 | q, a contradiction (q = 0 gives Y² = 3). Likewise 6 - 3x⁴: Y² = 3(2q⁴ - p⁴) needs 2q⁴ ≡ p⁴ mod 3, again only with 3 | p, q.
        // Neither has a rational root (x⁴ = -1, x⁴ = 2). The decision runs on √(P/a) with a = 3, whose points at infinity are rational:
        // ∫x/√(3x⁴ + 3) dx = ln(x² + √(x⁴ + 1))/(2√3) (t = x²), ∫dx/(x√(3x⁴ + 3)) = -arsinh(1/x²)/(2√3) (t = 1/x²) and
        // ∫x/√(6 - 3x⁴) dx = arcsin(x²/√2)/(2√3) (t = x²; the leading coefficient -3 is negative, so x = 1/u comes first and makes it 6).
        // The slopes of the antiderivatives found are compared with the integrands by central differences.
        var three = Expression.Sqrt(3 * Expression.Pow(x, 4) + 3);
        foreach (var (f, points) in new[]
        {
            (x / three, new[] { 0.5, 2.0 }),
            (1 / (x * three), new[] { 0.5, 2.0 }),
            (x / Expression.Sqrt(6 - 3 * Expression.Pow(x, 4)), new[] { 0.5, 1.1 }),
        })
        {
            var found = RischIntegration.Integrate(f, "x");
            Assert.Equal(RischOutcome.Elementary, found.Outcome);
            foreach (var at in points)
            {
                double F(double t) => found.Antiderivative!.Substitute(x, Rational.FromDouble(t)).Evaluate().ToDouble();
                Assert.Equal(f.Substitute(x, Rational.FromDouble(at)).Evaluate().ToDouble(), (F(at + 1e-5) - F(at - 1e-5)) / 2e-5, 1e-6);
            }
        }
        // x²/√(x⁴ + 1) has no residue (x²/y = 1 - 1/(2x⁴) + … at both points at infinity), so an elementary integral would be b(x)y with a rational b:
        // b'(x⁴ + 1) + 2x³b = x². A pole of order k at a root ρ of x⁴ + 1 leaves (2 - 4k)ρ³ times its leading coefficient, a pole elsewhere one of order k + 1,
        // so b is a polynomial, and degree m gives the leading term (m + 2)x^(m+3) ≠ x². So ∫x²/√(3x⁴ + 3) dx is not elementary.
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(x * x / three, "x").Outcome);
    }

    [Fact]
    public void Conics_without_a_rational_point_are_decided()
    {
        // y^2 = 2x^2 + 3 has no rational point: (Y/q)^2 = 2(p/q)^2 + 3 needs Y^2 = 2p^2 (mod 3), and 2 is not a square mod 3.
        // The slopes of the antiderivatives found are compared with the integrands by central differences
        var root = Expression.Sqrt(2 * Expression.Pow(x, 2) + 3);
        foreach (var f in new[] { 1 / root, 1 / ((x * x + 1) * root) })
        {
            var found = RischIntegration.Integrate(f, "x");
            Assert.Equal(RischOutcome.Elementary, found.Outcome);
            foreach (var at in new[] { 0.5, 2.0 })
            {
                double F(double t) => found.Antiderivative!.Substitute(x, Rational.FromDouble(t)).Evaluate().ToDouble();
                Assert.Equal(f.Substitute(x, Rational.FromDouble(at)).Evaluate().ToDouble(), (F(at + 1e-5) - F(at - 1e-5)) / 2e-5, 1e-6);
            }
        }
    }

    [Fact]
    public void Quartic_roots_with_a_rational_zero_reduce_to_the_cubic_case()
    {
        var root = Expression.Sqrt(Expression.Pow(x, 4) - 1);
        // x = 1 + 1/u turns √(x⁴ - 1) into √(4u³ + 6u² + 4u + 1)/u²; the pole x = 0 becomes u = -1, a point of finite order:
        // ∫dx/(x√(x⁴ - 1)) = arcsec(x²)/2 is elementary, so F' = 1/(x√(x⁴ - 1)) is checked by a central difference at x = 2
        var found = RischIntegration.Integrate(1 / (x * root), "x");
        Assert.Equal(RischOutcome.Elementary, found.Outcome);
        var h = new Rational(1, 100000);
        var slope = (found.Antiderivative!.Substitute(x, 2 + h).Evaluate().ToDouble() - found.Antiderivative!.Substitute(x, 2 - h).Evaluate().ToDouble()) / (2 * h.ToDouble());
        Assert.Equal(1 / (2 * Math.Sqrt(15)), slope, 1e-6);
        // (x + 1)/(x√(x⁴ - 1)) = 1/(x√(x⁴ - 1)) + 1/√(x⁴ - 1): a first-kind rest remains, not elementary
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate((x + 1) / (x * root), "x").Outcome);
        // x = 2 becomes u = 1 with Q(1) = 15: the point (1, 1) on 15Y² = Q(u) has infinite order, so the integral is not elementary
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / ((x - 2) * root), "x").Outcome);
        // x²/√(x⁴ - 1) becomes -(u + 1)²/(u²√Q): a double pole at u = 0, removed by Hermite reduction; a first-kind rest remains
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(x * x / root, "x").Outcome);
    }

    [Fact]
    public void Poles_of_higher_order_under_a_cubic_root_are_reduced_by_Hermite()
    {
        // (√(x³ + 1)/x)' = (3x³/2 - (x³ + 1))/(x²√(x³ + 1)) = (x³ - 2)/(2x²√(x³ + 1))
        var root = Expression.Sqrt(Expression.Pow(x, 3) + 1);
        var found = RischIntegration.Integrate((Expression.Pow(x, 3) - 2) / (2 * x * x * root), "x");
        Assert.Equal(RischOutcome.Elementary, found.Outcome);
        var expected = root / x;
        foreach (var at in new Rational[] { 1, 2 })
        {
            Assert.Equal((expected.Substitute(x, 3) - expected.Substitute(x, at)).Evaluate().ToDouble(),
                (found.Antiderivative!.Substitute(x, 3) - found.Antiderivative!.Substitute(x, at)).Evaluate().ToDouble(), 1e-9);
        }
        // 1/(x²√(x³ + 1)): after the reduction a differential of the first kind is left
        Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(1 / (x * x * root), "x").Outcome);
    }

    [Fact]
    public void Rule_engine_falls_back_to_risch()
    {
        // ∫ e^{2x}/(e^x + 1): not covered by the rule table, found by the Risch fallback
        var F = Antiderivatives.TryIntegrate(Exp(2 * x) / (Exp(x) + 1), "x");
        Assert.NotNull(F);
        Assert.Null(Antiderivatives.TryIntegrate(Exp(x * x), "x"));
    }

    [Fact]
    public void Parameter_sign_from_assumptions_gives_the_real_form()
    {
        var f = 1 / (x * x + a);
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(f, "x").Outcome);
        using (Assumptions.That(a > 0))
        {
            var r = RischIntegration.Integrate(f, "x");
            output.WriteLine(r.Antiderivative?.ToString());
            Assert.Equal(RischOutcome.Elementary, r.Outcome);
            Assert.Contains("atan", r.Antiderivative!.ToString());

        }
        using (Assumptions.That(a < 0))
        {
            var r = RischIntegration.Integrate(f, "x");
            output.WriteLine(r.Antiderivative?.ToString());
            Assert.Equal(RischOutcome.Elementary, r.Outcome);
            Assert.Contains("ln", r.Antiderivative!.ToString());
        }
        Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(f, "x").Outcome);
    }

    [Fact]
    public void User_facing_integration_of_exp_over_parameters_gives_arctangent()
    {
        var f = Exp(x) / (Exp(2 * x) + a * a);
        var F = f.Integrate(x);
        output.WriteLine(F.ToString());
        Assert.Contains("atan", F.ToString());
        Assert.NotNull(Antiderivatives.TryIntegrate(f, "x"));
    }

    /// <summary>The integrands of this class and of the docs, with the exact form of the current result.</summary>
    private static IEnumerable<Expression> PinnedIntegrands() =>
    [
        Exp(x * x), Exp(x) / x, 1 / Ln(x), Ln(x) / (x + 1), Exp(Exp(x)), Exp(x) * Ln(x), Expression.Pow(x, x),
        x * Exp(x * x), (2 * x * x + 1) * Exp(x * x), Exp(x) / x - Exp(x) / (x * x), Expression.Pow(x, 3) * Exp(x),
        x / Exp(x), Exp(2 * x) / (Exp(x) + 1), Exp(x / 2) * Exp(x),
        Ln(x), Ln(x) * Ln(x), Ln(x) / x, 1 / (x * Ln(x)), Ln(x * x + 1), 1 / (x * Ln(x) * Ln(Ln(x))),
        1 / (x * x - 2), (Expression.Pow(x, 4) - 3 * x * x + 6) / (Expression.Pow(x, 6) - 5 * Expression.Pow(x, 4) + 5 * x * x + 4),
        1 / (Expression.Pow(x, 4) + 1), 1 / (Expression.Pow(x, 3) + x), 1 / Expression.Pow(x * x + 1, 2),
        1 / (Expression.Pow(x, 4) + x + 1),
    ];

    private static string Pin(Expression f)
    {
        var s = Steps.Capture(() => RischIntegration.Integrate(f, "x"));
        return $"{s.Value.Outcome} | {s.Value.Antiderivative} | {s.Steps.Count} steps";
    }

    [Fact]
    public void Results_and_steps_are_pinned()
    {
        // Pins the exact output (form of the antiderivative, number of recorded steps) so that a change of the
        // polynomial kernel underneath cannot alter results silently; each result is also verified above.
        var actual = PinnedIntegrands().Select(Pin).ToArray();
        Assert.Equal(PinnedResults, actual);
    }

    private static readonly string[] PinnedResults =
    [
        "NotElementary |  | 4 steps",
        "NotElementary |  | 4 steps",
        "NotElementary |  | 3 steps",
        "NotElementary |  | 6 steps",
        "NotElementary |  | 4 steps",
        "NotElementary |  | 8 steps",
        "NotElementary |  | 4 steps",
        "Elementary | (1/2 * exp((x^2))) | 4 steps",
        "Elementary | (x * exp((x^2))) | 4 steps",
        "Elementary | ((1 / x) * exp(x)) | 4 steps",
        "Elementary | (((((x^3) + (-3 * (x^2))) + (6 * x)) - 6) * exp(x)) | 4 steps",
        "Elementary | (((-x) - 1) / exp(x)) | 4 steps",
        "Elementary | (exp(x) - ln(abs((exp(x) + 1)))) | 6 steps",
        "Elementary | (2/3 * (exp((1/2 * x))^3)) | 4 steps",
        "Elementary | ((x * ln(x)) - x) | 4 steps",
        "Elementary | (((x * (ln(x)^2)) + (-2 * (x * ln(x)))) + (2 * x)) | 5 steps",
        "Elementary | (1/2 * (ln(x)^2)) | 5 steps",
        "Elementary | ln(abs(ln(x))) | 4 steps",
        "Elementary | (((x * ln(((x^2) + 1))) + (-2 * x)) + (2 * atan(x))) | 6 steps",
        "Elementary | ln(abs(ln(ln(x)))) | 4 steps",
        "Elementary | ((1/2 * (((1/2)^(1/2)) * ln(abs((x + (-2 * ((1/2)^(1/2)))))))) + (-1/2 * (((1/2)^(1/2)) * ln(abs((x + (2 * ((1/2)^(1/2))))))))) | 4 steps",
        "Elementary | ((atan((((1/2 * (x^5)) + (-3/2 * (x^3))) + (1/2 * x))) + atan((x^3))) + atan(x)) | 4 steps",
        "Elementary | (((1/8 * ((2^(1/2)) * ln((((x^2) + 1) + ((2^(1/2)) * x))))) + (1/4 * ((2^(1/2)) * atan(((x + (1/2 * (2^(1/2)))) / (1/2 * (2^(1/2)))))))) + ((-1/8 * ((2^(1/2)) * ln((((x^2) + 1) - ((2^(1/2)) * x))))) + (-1/4 * ((2^(1/2)) * atan(((x + (-1/2 * (2^(1/2)))) / (-1/2 * (2^(1/2))))))))) | 4 steps",
        "Elementary | (ln(abs(x)) + (-1/2 * ln(abs(((x^2) + 1))))) | 5 steps",
        "Elementary | ((1/2 * (x / ((x^2) + 1))) + (1/2 * atan(x))) | 5 steps",
        "Elementary | RootSum((((α^4) + α) + 1) = 0, (ln((x - α)) / ((4 * (α^3)) + 1))) | 9 steps",
    ];
}
