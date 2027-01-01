using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Calculus;
using AxiomSharp.Circuits;
using AxiomSharp.Combinatorics;
using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Optimization;
using Xunit;
using LaMatrix = AxiomSharp.LinearAlgebra.Matrix;
using ParametricLinearSystems = AxiomSharp.LinearAlgebra.ParametricLinearSystems;

namespace AxiomSharp.IntegrationTests;

/// <summary>
/// Two variables that share a name are different variables. Every result on homonyms is compared with the same call on
/// variables with different names (<c>p</c>, <c>q</c>); where only names can be kept, a clear exception is expected.
/// </summary>
public class HomonymVariableTests
{
    private static readonly VariableExpression A = Var.New("x"), B = Var.New("x"), C = Var.New("c");
    private static readonly VariableExpression P = Var.New("p"), Q = Var.New("q");

    // Renames p and q to the two variables called x, by identity.
    private static Expression OnHomonyms(Expression e) =>
        e.ReplaceSymbols(new Dictionary<Symbol, Expression> { [P.Symbol] = A, [Q.Symbol] = B });

    // An identity check by exact values that differ for the two variables.
    private static void SameValues(Expression expected, Expression actual)
    {
        Assert.All(actual.GetSymbols(), s => Assert.Contains(s, new[] { A.Symbol, B.Symbol, C.Symbol }));
        foreach (var (a, b, c) in new[] { (2, 3, 5), (-7, 11, 13), (4, -9, 2) })
        {
            Assert.Equal(expected.Evaluate(P.Is(a), Q.Is(b), C.Is(c)), actual.Evaluate(A.Is(a), B.Is(b), C.Is(c)));
        }
    }

    private static void Refused(Action call, string name = "x") =>
        Assert.Contains($"'{name}'", Assert.ThrowsAny<ArgumentException>(call).Message);

    [Fact]
    public void FactorTreatsAnUnlistedHomonymLikeAnyOtherVariable()
    {
        // 2a+3b is not a polynomial in a alone with rational coefficients, just as 2p+3q is none in p.
        Assert.ThrowsAny<ArgumentException>(() => MultivariatePolynomials.Factor((2 * P) + (3 * Q), P));
        Assert.ThrowsAny<ArgumentException>(() => MultivariatePolynomials.Factor((2 * A) + (3 * B), A));
        Assert.ThrowsAny<ArgumentException>(() => MultivariatePolynomials.Factor((A * A) + (2 * A * B) + (3 * B * B), A));
        Assert.ThrowsAny<ArgumentException>(() => MultivariatePolynomials.Factor((A * A) - (B * C), A, C));
        Assert.ThrowsAny<ArgumentException>(() => MultivariatePolynomials.Factor((A * A) - (B * B), A));
        Assert.ThrowsAny<ArgumentException>(() => MultivariatePolynomials.Factor((A * A) - (B * B), "x"));
        var constant = Assert.ThrowsAny<ArgumentException>(() => MultivariatePolynomials.Factor((A * A) - (B * C)));
        Assert.Contains("name the variables", constant.Message);
    }

    [Fact]
    public void FactorOfListedHomonymsMultipliesBack()
    {
        foreach (var f in new[] { (P * P) - (Q * Q), (P * P * C) - (Q * Q * C), (P * P) + (2 * P * Q) + (Q * Q), (2 * P) + (3 * Q) })
        {
            var h = OnHomonyms(f);
            var factored = MultivariatePolynomials.Factor(h, A, B, C);
            SameValues(MultivariatePolynomials.Factor(f, P, Q, C), factored);
            SameValues(f, factored);
        }
    }

    [Fact]
    public void RingOverTypedVariablesKnowsItsSymbols()
    {
        var ring = new MultivariatePolynomialRing(A);
        Assert.Null(ring.TryFromExpression(A + B));
        Assert.Null(ring.TryFromExpression(B));
        Refused(() => ring.FromExpression(A + B));
        var f = ring.FromExpression((A * A) + 1);
        Assert.Same(A.Symbol, Assert.Single(f.ToExpression().GetSymbols()));
        Assert.Equal(5, f.Evaluate(A.Is(2)));
        Assert.ThrowsAny<ArgumentException>(() => f.Evaluate(B.Is(2)));
        Assert.ThrowsAny<ArgumentException>(() => f.Substitute(B, 2));
        Assert.NotEqual(ring, new MultivariatePolynomialRing(B));
        Refused(() => new MultivariatePolynomialRing(A, B));
    }

    [Fact]
    public void GroebnerEliminationRefusesTwoVariablesOfOneName()
    {
        var ring = new MultivariatePolynomialRing(A, C);
        var ideal = new PolynomialIdeal(ring, [ring.FromExpression(A - (C * C))]);
        Refused(() => ideal.Eliminate(B));
        Assert.Empty(ideal.Eliminate(A).GroebnerBasis);
        Assert.Same(C.Symbol, Assert.Single(ideal.Eliminate(A).Ring.Variable("c").ToExpression().GetSymbols()));
    }

    [Fact]
    public void ParametricLinearAlgebraNeverMergesHomonyms()
    {
        var m = new LaMatrix(new Expression[,] { { A, B }, { B, A } });
        Refused(() => ParametricLinearAlgebra.RankCases(m, A));
        Refused(() => ParametricLinearAlgebra.RankCases(m, "x"));
        Refused(() => ParametricLinearAlgebra.RankCases(m, A, B));
        Refused(() => ParametricLinearSystems.RankCases(m, A));
        Refused(() => ParametricLinearAlgebra.RankCases(new LaMatrix(new Expression[,] { { A, 0 }, { 0, B } }), "x"));

        // One variable of the name: the ring keeps that symbol.
        var cases = ParametricLinearAlgebra.RankCases(new LaMatrix(new Expression[,] { { A, 1 }, { 1, A } }), "x");
        Assert.Equal([2, 1], cases.Select(c => c.Rank));
        Assert.All(cases[1].Vanishing.GroebnerBasis, g => Assert.Same(A.Symbol, Assert.Single(g.ToExpression().GetSymbols())));
    }

    [Fact]
    public void CompileAndEvaluateBindBySymbol()
    {
        var f = A + (10 * B);
        Assert.Equal(21, f.Compile(EvaluationContext.Empty, A, B).Invoke(1, 2));
        Assert.Equal(21, f.Compile(A, B).Invoke(1, 2));
        Assert.Equal(21.0, f.Compile<double>(A, B).Invoke(1, 2), 1e-12);
        Assert.Equal(21, f.Evaluate(A.Is(1), B.Is(2)));
        Assert.ThrowsAny<ArgumentException>(() => f.Compile(EvaluationContext.Empty, A));
        Assert.ThrowsAny<ArgumentException>(() => f.Compile(EvaluationContext.Empty, "x"));
        // A value bound by name is documented to reach every variable of that name.
        Assert.Equal(11, f.Evaluate(("x", 1)));
    }

    [Fact]
    public void TidyAndPolynomialReadingKeepHomonymsApart()
    {
        SameValues(P - Q, (A - B).Tidy());
        SameValues((P * P) - (Q * Q), ((A * A) - (B * B)).Tidy());
        Assert.False(Polynomial.TryFrom(A + B, A, out _));
        Assert.False(Polynomial.TryFrom(B, A, out _));
        Assert.False(Polynomial.TryFrom(A + B, "x", out _));
    }

    [Fact]
    public void CoordinateTypesRefuseHomonyms()
    {
        Refused(() => new MultivariableFunction(A + (10 * B), A, B));
        Refused(() => new MultivariableFunction(A + (10 * B), A));
        Refused(() => new MultivariableFunction(B, A));
        Refused(() => new VectorField([A, B], [A, B]));
        Refused(() => new HessianMatrix(new Expression[,] { { B } }, [A]));
        var f = new MultivariableFunction(A * A, A);
        Assert.Equal(9, f.Evaluate(3));
        Assert.ThrowsAny<ArgumentException>(() => f.PartialDerivative(B));
    }

    [Fact]
    public void AnalysesThatKeepLettersAsNamesRefuseHomonyms()
    {
        Circuit divider = [new VoltageSource("U", "in", "0", 1), new Resistor("R1", "in", "out", A), new Resistor("R2", "out", "0", B)];
        Refused(() => divider.SolveDc());
        var s = Var.New("s");
        Refused(() => new ParametricTransferFunction(A, (s * B) + 1, s));
        Refused(() => RouthHurwitzOf((s * s) + (A * s) + B, s));
    }

    private static void RouthHurwitzOf(Expression characteristic, VariableExpression s) => Routh.StabilityConditions(characteristic, s);

    [Fact]
    public void StabilityRangeSeparatesTheVariableFromTheGain()
    {
        // s^3 + 2 s^2 + 3 s + K is stable exactly for 0 < K < 2 * 3 (Routh), with s and K both called x.
        var range = Routh.StabilityRange((A * A * A) + (2 * A * A) + (3 * A) + B, A, B);
        var s = Var.New("s");
        Assert.Equal(Routh.StabilityRange((s * s * s) + (2 * s * s) + (3 * s) + Q, s, Q).ToString(), range.ToString());
        // An unlisted homonym of the gain is a second parameter, which this test does not take.
        Assert.ThrowsAny<ArgumentException>(() => Routh.StabilityRange((s * s * s) + (2 * s * s) + (A * s) + B, s, B));
    }

    [Fact]
    public void ExactConstrainedOptimizationSolvesHomonyms()
    {
        // min a^2 + b^2 with a + b = 1: a = b = 1/2.
        ConstrainedOptimization.Constraint[] line = [new(A + B - 1, ConstrainedOptimization.ConstraintType.Equality)];
        var point = Assert.Single(ConstrainedOptimization.KktPoints((A * A) + (B * B), line, A, B)!);
        Assert.Equal(new Rational(1, 2), point.Value);
        var component = Assert.Single(ConstrainedOptimization.CriticalSet((A * A) + (B * B), line, A, B)!);
        Assert.Equal(Expression.Constant(new Rational(1, 2)), component.Value);
        Assert.All(component.Equations, e =>
        {
            Assert.All(e.GetSymbols(), symbol => Assert.Contains(symbol, new[] { A.Symbol, B.Symbol }));
            Assert.Equal(0, e.Evaluate(A.Is(new Rational(1, 2)), B.Is(new Rational(1, 2))));
        });
    }

    [Fact]
    public void InfiniteProductsKeepHomonymousParametersApart()
    {
        // prod (1 - a b / k^2) = sin(pi sqrt(ab)) / (pi sqrt(ab)); with a = 1/4, b = 1 this is sin(pi/2) / (pi/2) = 2/pi.
        var k = Var.New("k");
        var value = InfiniteProducts.Evaluate(1 - (A * B / (k * k)), k, 1)!.Value!;
        Assert.Equal(new[] { A.Symbol, B.Symbol }.ToHashSet(), value.GetSymbols().ToHashSet());
        var expected = InfiniteProducts.Evaluate(1 - (P * Q / (k * k)), k, 1)!.Value!;
        Assert.Equal(OnHomonyms(expected), value);
    }

    [Fact]
    public void TelescopingRefusesParametersItCannotTellApart()
    {
        var (k, n) = (Var.New("k"), Var.New("n"));
        Refused(() => FiniteSums.Telescope(Expression.Binomial(n, k) * Expression.Power(A, k) * Expression.Power(B, n - k), k, n));
    }

    [Fact]
    public void QuadraticProgrammingSolvesHomonymousUnknowns()
    {
        // min (a-1)^2 + (b-2)^2 without constraints: (1, 2).
        var result = QuadraticProgramming.Minimize(((A - 1) * (A - 1)) + ((B - 2) * (B - 2)), [], new Expression[] { A, B });
        Assert.Equal(1, result.Solution![0]);
        Assert.Equal(2, result.Solution![1]);
        Assert.ThrowsAny<ArgumentException>(() => QuadraticProgramming.Minimize((A * A) + B, [], new Expression[] { A }));
    }

    [Fact]
    public void RingsBuiltFromNamesTakeTheSymbolsOfTheOtherOperandInBothOrders()
    {
        var named = new MultivariatePolynomialRing("x", "c");
        var typed = new MultivariatePolynomialRing(A, C);
        // p = x + c knows names only, q = x knows that x is A.
        var p = named.Variable("x") + named.Variable("c");
        var q = typed.Variable("x");
        void Typed(MultivariatePolynomial<Rational> result)
        {
            var symbols = result.ToExpression().GetSymbols();
            Assert.Contains(A.Symbol, symbols);
            Assert.All(symbols, s => Assert.Contains(s, new[] { A.Symbol, C.Symbol }));
        }

        Typed(p + q);
        Typed(q + p);
        Typed(p - q + q);
        Typed(p * q);
        Typed(q * p);
        // gcd((x + c) x, x) = x, quotient and remainder of (x + c) x by x.
        Typed(AxiomSharp.AlgebraicStructures.MultivariatePolynomials.Gcd(p * named.Variable("x"), q));
        Typed(AxiomSharp.AlgebraicStructures.MultivariatePolynomials.Gcd(q, p * named.Variable("x")));
        Typed(AxiomSharp.AlgebraicStructures.MultivariatePolynomials.Lcm(p, q));
        Typed(AxiomSharp.AlgebraicStructures.MultivariatePolynomials.Lcm(q, p));
        Typed(Groebner.Divide(p * named.Variable("x"), [q]).Quotients[0]);
        Typed(Groebner.Divide(q, [named.Variable("c")]).Remainder);
        // <x + c, x> = <x, c>: the basis element x is A in both orders.
        foreach (var generators in new[] { new[] { p, q }, [q, p] })
        {
            var basis = Groebner.Basis(generators);
            Assert.Equal(2, basis.Count);
            Assert.All(basis, b => Assert.Contains(b.ToExpression().GetSymbols().Single(), new[] { A.Symbol, C.Symbol }));
        }

        Typed(new PolynomialIdeal(named, [q]).Generators[0]);
        Typed(new PolynomialIdeal(p, q).Generators[0]);
        Typed((new PolynomialIdeal(p) + new PolynomialIdeal(q)).Generators[0]);

        // another variable called x is not A: the two typed rings differ although both equal the one built from names
        var other = new MultivariatePolynomialRing(B, C);
        Assert.Equal(named, typed);
        Assert.Equal(named, other);
        Assert.NotEqual(typed, other);
        Assert.ThrowsAny<ArgumentException>(() => (p + q) + other.Variable("x"));
    }
}
