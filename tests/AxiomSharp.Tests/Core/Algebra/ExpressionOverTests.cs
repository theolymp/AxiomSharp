using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.Algebra;

/// <summary><see cref="Expression{R}"/>: expressions whose constants lie in a coefficient domain.</summary>
public class ExpressionOverTests
{
    private static readonly ICoefficientRing<GF<P7>> F7 = WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance;
    private static readonly ICoefficientRing<BigInteger> Z = WitnessRing<BigInteger, RingOf<BigInteger>>.Instance;

    [Fact]
    public void SharedSimplify_FoldsScalarLeavesOfOneDomain()
    {
        // Plain Expression.Simplify() (no Expression<R> wrapper): GF(7) 3 + 5 = 8 = 1, 3 * 5 = 15 = 1
        Expression Leaf(int v) => new ScalarExpression<GF<P7>>((GF<P7>)v, F7);
        Assert.Equal(Leaf(1), new AddExpression(Leaf(3), Leaf(5)).Simplify());
        Assert.Equal(Leaf(1), new MultiplyExpression(Leaf(3), Leaf(5)).Simplify());
        Assert.Equal(Leaf(5), new SubtractExpression(Leaf(2), Leaf(4)).Simplify()); // -2 = 5
        // an integer lifts into the domain: 3 + 5 with 5 a plain integer is 1
        Assert.Equal(Leaf(1), new AddExpression(Leaf(3), Expression.Constant(5)).Simplify());
        // x * 7 = 0 and x + 0 = x
        var x = Expression.Variable("x");
        Assert.Equal(Leaf(0), new MultiplyExpression(x, Leaf(0)).Simplify());
        Assert.Equal(x, new AddExpression(x, Leaf(0)).Simplify());
        Assert.Equal(x, new MultiplyExpression(Leaf(1), x).Simplify());
        // ℤ
        var z = new AddExpression(new ScalarExpression<BigInteger>(4, Z), new ScalarExpression<BigInteger>(9, Z)).Simplify();
        Assert.Equal(new ScalarExpression<BigInteger>(13, Z), z);
    }

    [Fact]
    public void SharedSimplify_ComplexOfRational()
    {
        var domain = WitnessField<ComplexOf<Rational>, ElementField<ComplexOf<Rational>>>.Instance;
        Expression C(int re, int im) => new ScalarExpression<ComplexOf<Rational>>(new ComplexOf<Rational>(new Rational(re), new Rational(im)), domain);
        // (1 + 2i)(3 - i) = 3 - i + 6i + 2 = 5 + 5i
        Assert.Equal(C(5, 5), new MultiplyExpression(C(1, 2), C(3, -1)).Simplify());
        Assert.Equal(C(4, 1), new AddExpression(C(1, 2), C(3, -1)).Simplify());
    }

    [Fact]
    public void SharedSimplify_MixedDomainsAndRationalsStayUnfolded()
    {
        var a = new ScalarExpression<GF<P7>>((GF<P7>)3, F7);
        var b = new ScalarExpression<BigInteger>(5, Z);
        var mixed = new AddExpression(a, b);
        Assert.Equal(mixed, mixed.Simplify());
        // a rational that is no integer cannot be lifted
        var half = new AddExpression(a, Expression.Constant(new Rational(1, 2)));
        Assert.Equal(half, half.Simplify());
        // trees over ℚ fold as before
        Assert.Equal(Expression.Constant(7), new AddExpression(Expression.Constant(3), Expression.Constant(4)).Simplify());
    }

    [Fact]
    public void Constants_FoldInTheDomain()
    {
        // GF(7): 3 + 5 = 8 = 1, 3 * 5 = 15 = 1, 7 * x = 0, x / 3 = 5x (3^{-1} = 5)
        var x = F7.Variable("x");
        Assert.True((F7.Constant(3) + F7.Constant(5)).TryGetConstant(out var sum));
        Assert.Equal((GF<P7>)1, sum);
        Assert.Equal(F7.Constant(1), F7.Constant(3) * F7.Constant(5));
        Assert.True((x * 7).TryGetConstant(out var zero) && F7.IsZero(zero));
        Assert.Equal(x * (GF<P7>)5, x / (GF<P7>)3);
        Assert.Equal(x, x * 1 + 0);
    }

    [Fact]
    public void Leaves_PrintAndCarryTheirDomain()
    {
        var x = F7.Variable("x");
        var e = x * (GF<P7>)3 + (GF<P7>)2;
        Assert.Contains("3", e.ToString());
        Assert.Equal(["x"], e.Variables);
        var leaf = Assert.IsType<ScalarExpression<GF<P7>>>(F7.Constant(4).Tree);
        Assert.Throws<InvalidOperationException>(() => leaf.Evaluate(new Dictionary<string, Rational>()));
        Assert.NotEqual(F7.Constant(4).Tree, Expression.Constant(4));      // a GF(7) constant is not the rational 4
    }

    [Fact]
    public void Integers_And_Rationals()
    {
        // over Z the constants are integers; 2 / 3 stays a division in the tree (3 is not a unit)
        var y = Z.Variable("y");
        Assert.True((Z.Constant(6) * Z.Constant(7)).TryGetConstant(out var p) && p == 42);
        Assert.IsType<DivideExpression>((y / (BigInteger)3).Tree);
        // over Q the leaves are ordinary ConstantExpressions, so Expression<Rational> is a view of Expression
        var q = WitnessField<Rational, FieldOf<Rational>>.Instance;
        var half = q.Constant(new Rational(1, 2));
        Assert.Equal(Expression.Constant(new Rational(1, 2)), half.Tree);
        Assert.Equal(new Rational(1, 4), (half * half).Tree.Evaluate(new Dictionary<string, Rational>()));
        Assert.Equal(Z.Constant(8), Z.Constant(2).Pow(3));
    }

    [Fact]
    public void Simplify_Substitute_Evaluate()
    {
        // GF(7): (x + 3) * (2 + 5) folds to 0 once 2 + 5 = 0 is seen; built from the raw tree to bypass the operators
        var x = F7.Variable("x");
        var raw = Expression<GF<P7>>.Over(F7, new MultiplyExpression((x + (GF<P7>)3).Tree,
            new AddExpression(F7.Constant(2).Tree, F7.Constant(5).Tree)));
        Assert.Equal(F7.Constant(0), raw.Simplify());
        // e = x^2 + 3x + 1 at x = 4: 16 + 12 + 1 = 29 = 1 (mod 7)
        var e = x.Pow(2) + x * (GF<P7>)3 + (GF<P7>)1;
        Assert.Equal((GF<P7>)1, e.Evaluate(("x", (GF<P7>)4)));
        Assert.Equal(F7.Constant(1), e.Substitute("x", F7.Constant(4)));
        Assert.Throws<ArgumentException>(() => e.Evaluate());
    }

    [Fact]
    public void Polynomials_RoundTrip()
    {
        // GF(7)[x, y]: f = 3x^2y + 5y - 1 -> expression -> polynomial again; univariate 2x^3 + 4 likewise
        var ring = new MultivariatePolynomialRing<GF<P7>>(F7, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var f = (GF<P7>)3 * x * x * y + (GF<P7>)5 * y - (GF<P7>)1;
        Assert.Equal(f, f.ToExpressionOver().ToPolynomial(ring));
        var p = Polynomial<GF<P7>>.Create(F7, [(GF<P7>)4, default, default, (GF<P7>)2]);
        Assert.Equal(p, p.ToExpressionOver().ToPolynomial("x"));
        // (x + 1)^7 / 2 over GF(7) is 4x^7 + 4 (Frobenius, 2^{-1} = 4)
        var e = (F7.Variable("x") + 1).Pow(7) / (GF<P7>)2;
        Assert.Equal(Polynomial<GF<P7>>.Create(F7, [(GF<P7>)4, default, default, default, default, default, default, (GF<P7>)4]), e.ToPolynomial("x"));
        Assert.Throws<ArgumentException>(() => F7.Variable("z").ToPolynomial(ring));
    }

    [Fact]
    public void Differentiate_InTheDomain()
    {
        // GF(7): (x^7 + 3x^2)' = 7x^6 + 6x = 6x, and (x y^2)'_y = 2xy
        var (x, y) = (F7.Variable("x"), F7.Variable("y"));
        var f = x.Pow(7) + x.Pow(2) * 3;
        Assert.Equal((x * 6).ToPolynomial("x"), f.Differentiate("x").ToPolynomial("x"));
        var ring = new MultivariatePolynomialRing<GF<P7>>(F7, "x", "y");
        Assert.Equal((x * y * 2).ToPolynomial(ring), (x * y.Pow(2)).Differentiate("y").ToPolynomial(ring));
        Assert.Equal(F7.Constant(0), F7.Constant(5).Differentiate("x"));
    }

    [Fact]
    public void Functions_ChainRule_And_FunctionDomain()
    {
        // (sin(x^2))' = cos(x^2) * 2x, symbolically over any domain
        var x = F7.Variable("x");
        var f = Expression<GF<P7>>.Over(F7, Expression.Sin(x.Pow(2).Tree));
        var expected = Expression<GF<P7>>.Over(F7, Expression.Cos(x.Pow(2).Tree)) * (x * 2);
        Assert.Equal(expected.Tree, f.Differentiate("x").Tree);
        // a domain that knows the "square" function folds it: square(3) + 1 = 10
        var q = new SquaringRationals();
        var e = Expression<Rational>.Over(q, new FunctionExpression("square", Expression.Variable("t"))) + 1;
        Assert.Equal(new Rational(10), e.Evaluate(("t", new Rational(3))));
        Assert.Throws<ArgumentException>(() => f.Evaluate(("x", (GF<P7>)1)));    // GF(7) has no sine
    }

    // ℚ with one extra named function, to test IFunctionDomain<R>
    private sealed class SquaringRationals : ICoefficientRing<Rational>, IFunctionDomain<Rational>
    {
        private static readonly ICoefficientRing<Rational> Q = WitnessField<Rational, FieldOf<Rational>>.Instance;
        public Rational Zero => Q.Zero;
        public long Characteristic => 0;
        public bool IsField => true;
        public Rational One => Q.One;
        public Rational Add(Rational a, Rational b) => a + b;
        public Rational Subtract(Rational a, Rational b) => a - b;
        public Rational Multiply(Rational a, Rational b) => a * b;
        public Rational Negate(Rational a) => -a;
        public bool IsZero(Rational a) => a.IsZero;
        public bool AreEqual(Rational a, Rational b) => a == b;
        public bool TryInverse(Rational a, out Rational inverse) => Q.TryInverse(a, out inverse);
        public bool TryApply(string name, Rational argument, out Rational value)
        {
            value = argument * argument;
            return name == "square";
        }
    }
}
