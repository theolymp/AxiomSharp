using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>
/// Multivariate gcd and factorisation over Q. Every input is built as a product of known factors whose irreducibility is
/// argued in the comments; the result is compared with these factors (made monic) and its expansion with the input.
/// </summary>
public class MultivariateFactorTests
{
    private static readonly MultivariatePolynomialRing R = new("x", "y", "z");
    private static readonly MultivariatePolynomial<Rational> X = R.Variable("x"), Y = R.Variable("y"), Z = R.Variable("z");

    private static Factored<MultivariatePolynomial<Rational>, Rational> AssertFactors(MultivariatePolynomial<Rational> f, Rational unit, params (MultivariatePolynomial<Rational> Factor, int Multiplicity)[] expected)
    {
        var result = MultivariatePolynomials.Factor(f);
        Assert.True(result.IsComplete);
        Assert.Equal(f, result.Expand(f.Ring));
        Assert.Equal(unit, result.Unit);
        var actual = result.Factors.Select(p => (p.Factor, p.Multiplicity)).ToHashSet();
        Assert.Equal(expected.Select(e => (e.Factor.MakeMonic(), e.Multiplicity)).ToHashSet(), actual);
        return result;
    }

    [Fact]
    public void DifferenceOfSquaresAndLinearFactors()
    {
        // x^2 - y^2 = (x - y)(x + y); linear polynomials are irreducible
        AssertFactors(X * X - Y * Y, 1, (X - Y, 1), (X + Y, 1));
        // 6 x^2 y + 6 x y^2 = 6 x y (x + y): content 6 y in x, then x (x + y)
        AssertFactors(6 * X * X * Y + 6 * X * Y * Y, 6, (X, 1), (Y, 1), (X + Y, 1));
    }

    [Fact]
    public void ThreeVariablesWithNonMonicLeadingCoefficients()
    {
        // x y + 1, y x^2 + z and x - 2 y z + 3 are irreducible (unit -2: the leading term of the last one is -2 y z in grevlex): the first and last are linear in x with coprime coefficients,
        // y x^2 + z is linear in z. The leading coefficient y (in x) of the product vanishes at y = 0.
        var a = X * Y + 1;
        var b = Y * X * X + Z;
        var c = X - 2 * Y * Z + 3;
        AssertFactors(a * b * c, -2, (a, 1), (b, 1), (c, 1));
        // (y x^2 + 1)(y^2 x + y + 1): both linear in a variable (y x^2 + 1 in... x^2 y + 1 is linear in y; y^2 x + y + 1 in x)
        var d = Y * X * X + 1;
        var e = Y * Y * X + Y + 1;
        AssertFactors(3 * d * e, 3, (d, 1), (e, 1));
    }

    [Fact]
    public void RepeatedFactorsAndContent()
    {
        // 2 (x + y)^2 (y^2 + 1)^3 (x z - 1): square-free decomposition plus a content in x that is a cube
        var f = 2 * (X + Y).Power(2) * (Y * Y + 1).Power(3) * (X * Z - 1);
        AssertFactors(f, 2, (X + Y, 2), (Y * Y + 1, 3), (X * Z - 1, 1));
    }

    [Fact]
    public void ExtraneousImageFactorsNeedRecombination()
    {
        // (x^2 - y)(x^2 - 2y): every integer point y = a gives the image (x^2 - a)(x^2 - 2a); for a = 1, 2, 8, ... one of them
        // splits further, so the lifted factors must be recombined. Both factors are irreducible (linear in y).
        AssertFactors((X * X - Y) * (X * X - 2 * Y), 1, (X * X - Y, 1), (X * X - 2 * Y, 1));
        // x^4 - y^4 = (x - y)(x + y)(x^2 + y^2); x^2 + y^2 has no rational linear factor (x/y = ±i)
        AssertFactors(X.Power(4) - Y.Power(4), 1, (X - Y, 1), (X + Y, 1), (X * X + Y * Y, 1));
    }

    [Fact]
    public void IrreduciblePolynomials()
    {
        // x^2 - 2 y^2 = (x - √2 y)(x + √2 y) only over Q(√2); x^4 + y^4 = (x^2 + √2 x y + y^2)(x^2 - √2 x y + y^2) likewise;
        // x^2 + y^2 + z^2 - 1 (a sphere) has no linear factor and is not a product of two linear forms (its quadric has rank 4)
        Assert.True(MultivariatePolynomials.IsIrreducible(X * X - 2 * Y * Y));
        Assert.True(MultivariatePolynomials.IsIrreducible(X.Power(4) + Y.Power(4)));
        Assert.True(MultivariatePolynomials.IsIrreducible(X * X + Y * Y + Z * Z - 1));
        Assert.False(MultivariatePolynomials.IsIrreducible((X + Y + Z) * (X - Y)));
        Assert.False(MultivariatePolynomials.IsIrreducible(R.Constant(5)));
    }

    [Fact]
    public void LargerProduct()
    {
        // four factors of degrees 1, 2, 2, 3 in three variables (each linear in one variable with coprime coefficients)
        var factors = new[] { X + Y + Z, X * Y - Z * Z + 1, X * X * Z + Y - 4, X * Y * Z + X - Y.Power(3) + 2 };
        var f = factors.Aggregate(R.One, (p, q) => p * q);
        // unit: product of the leading coefficients (grevlex: -y^3 leads x y z + x - y^3 + 2)
        AssertFactors(f, -1, [.. factors.Select(q => (q, 1))]);
    }

    [Fact]
    public void GcdLcmContent()
    {
        // gcd((x + y)^2 (x - z), (x + y)(x - z)^3 y) = (x + y)(x - z); lcm = (x + y)^2 (x - z)^3 y
        var a = (X + Y).Power(2) * (X - Z);
        var b = (X + Y) * (X - Z).Power(3) * Y;
        Assert.Equal(((X + Y) * (X - Z)).MakeMonic(), MultivariatePolynomials.Gcd(a, b));
        Assert.Equal(((X + Y).Power(2) * (X - Z).Power(3) * Y).MakeMonic(), MultivariatePolynomials.Lcm(a, b));
        Assert.Equal(R.One, MultivariatePolynomials.Gcd(X + Y, X - Y));
        Assert.Equal(R.One, MultivariatePolynomials.Gcd(X * X + 1, Y + 2));    // no common variable
        // content in x of (y^2 - 1) x^2 + (y - 1) x is y - 1; the primitive part is (y + 1) x^2 + x
        var f = (Y * Y - 1) * X * X + (Y - 1) * X;
        Assert.Equal(Y - 1, MultivariatePolynomials.Content(f, "x"));
        Assert.Equal((Y + 1) * X * X + X, MultivariatePolynomials.PrimitivePart(f, "x"));
    }

    [Fact]
    public void SparseGcdInSixVariables()
    {
        // g = x1^5 x2 + x3^4 x4^2 x5 + x6^3 + 3 and two sparse cofactors: the dense degree box has 6^6 points per prime,
        // the sparse interpolation needs a few univariate gcds per point of the last variable
        var ring = new MultivariatePolynomialRing("a", "b", "c", "d", "e", "f");
        var (a, b, c, d, e, f) = (ring.Variable("a"), ring.Variable("b"), ring.Variable("c"), ring.Variable("d"), ring.Variable("e"), ring.Variable("f"));
        var g = a.Power(5) * b + c.Power(4) * d * d * e + f.Power(3) + 3;
        var u = a * c.Power(3) + b * f * f + d.Power(4) - 7;
        var v = b.Power(3) * e + a * d * f + c * c - 2;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var found = MultivariatePolynomials.ModularGcd(g * u, g * v);
        Assert.Equal(g.MakeMonic(), found);
        Assert.True(watch.Elapsed.TotalSeconds < 20, $"{watch.Elapsed}");
    }

    [Fact]
    public void ExpressionOverload()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var factored = MultivariatePolynomials.Factor(x * x * y - y * y * y, "x", "y");
        // y (x - y)(x + y): the expanded product equals the input
        var ring = new MultivariatePolynomialRing("x", "y");
        Assert.Equal(ring.FromExpression(x * x * y - y * y * y), ring.FromExpression(factored));
        Assert.Equal(3, MultivariatePolynomials.Factor(ring.FromExpression(factored)).Factors.Count);
    }
}
