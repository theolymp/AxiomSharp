using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class FiniteFieldFactorTests
{
    private static MultivariatePolynomialRing<int> Ring(int p, params string[] variables) => new(new FiniteField(p), null, variables);

    // the product of the factorisation is the input again, and every factor divides it
    private static Factored<MultivariatePolynomial<int>, int> Check(MultivariatePolynomial<int> f, int factors, int maxCandidates = 100_000)
    {
        var found = MultivariatePolynomials.Factor(f, maxCandidates);
        var product = found.Factors.Aggregate(f.Ring.Constant(found.Unit), (a, b) => a * b.Factor.Power(b.Multiplicity));
        Assert.Equal(f, product);
        Assert.Equal(factors, found.Factors.Sum(p => p.Multiplicity));
        foreach (var p in found.Factors)
        {
            Assert.True(Groebner.Divide(f, [p.Factor]).Remainder.IsZero, $"{p.Factor} does not divide {f}");
        }

        return found;
    }

    [Fact]
    public void Products_over_a_prime_field()
    {
        var ring = Ring(7, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        // (x + y + 1)(x - y + 2)(x + 3y): three factors of degree 1
        var f = (x + y + ring.Constant(1)) * (x - y + ring.Constant(2)) * (x + ring.Constant(3) * y);
        var found = Check(f, 3);
        Assert.All(found.Factors, p => Assert.Equal(1, p.Factor.TotalDegree));
        // squares and cubes keep their multiplicity
        Check((x + y) * (x + y) * (x * x + y + ring.Constant(1)), 3);
        Check((x * y + ring.Constant(1)).Power(3), 3);
        // an irreducible polynomial stays whole
        Check(x * x * x + y * y + ring.Constant(3), 1);
    }

    [Fact]
    public void Three_variables_and_a_content()
    {
        var ring = Ring(5, "x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        // the content (y + z) times two factors in x
        Check((y + z) * (x + y * z) * (x - y + ring.Constant(2) * z), 3);
        Check((x * y + z) * (x * z + y) * (x + y + z), 3);
    }

    [Fact]
    public void Small_fields_use_an_extension()
    {
        var ring = Ring(2, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        // every point of F_2² makes x² + xy + y² a square, so the evaluation goes to F_4; it is irreducible (x² + xy + y² + 1, too)
        Check(x * x + x * y + y * y, 1);
        Check((x * x + x * y + y * y) * (x + y + ring.Constant(1)), 2);
        Check(x * x + x * y + y * y + ring.Constant(1), 1);
        // in characteristic 2 the square (x + y + 1)² = x² + y² + 1 has vanishing derivatives: the square root is taken
        Check(x * x + y * y + ring.Constant(1), 2);
        // over F_3, too
        var three = Ring(3, "x", "y");
        var (u, v) = (three.Variable("x"), three.Variable("y"));
        Check((u * u + v * v + three.Constant(1)) * (u + v), 2);
    }

    [Fact]
    public void Factors_of_an_extension_field()
    {
        // GF(4) = F_2[t]/(t² + t + 1): x² + x + t is irreducible, (x + t)(x + t + 1) = x² + x + t² + t = x² + x + 1
        var field = new GaloisField(2, 2);
        var ring = new MultivariatePolynomialRing<Polynomial<int>>(field, (MonomialOrder?)null, "x", "y");
        var x = ring.Variable("x");
        var t = ring.Constant(field.Element(0, 1));
        var f = (x + t) * (x + t + ring.One) * (x * x + ring.Variable("y"));
        var found = MultivariatePolynomials.Factor(f, 100_000);
        Assert.Equal(3, found.Factors.Sum(p => p.Multiplicity));
        var product = found.Factors.Aggregate(ring.Constant(found.Unit), (a, b) => a * b.Factor.Power(b.Multiplicity));
        Assert.Equal(f, product);
    }

    [Fact]
    public void Small_extension_fields_use_a_larger_extension()
    {
        // over F_4 the x-derivative y⁴ + y of x² + (y⁴ + y)x + y vanishes at every point, so every image is a square: the
        // lifting runs over F_16 = F_4², and the Frobenius orbits c ↦ c⁴ are multiplied back
        var field = new GaloisField(2, 2);
        var ring = new MultivariatePolynomialRing<Polynomial<int>>(field, (MonomialOrder?)null, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var t = ring.Constant(field.Element(0, 1));
        var f = (x * x + (y.Power(4) + y) * x + y) * (x + t * y + ring.One);
        var solution = Steps.Capture(() => MultivariatePolynomials.Factor(f, 100_000));
        var found = solution.Value;
        Assert.Equal(2, found.Factors.Sum(p => p.Multiplicity));
        Assert.Equal(f, found.Factors.Aggregate(ring.Constant(found.Unit), (a, b) => a * b.Factor.Power(b.Multiplicity)));
        Assert.Contains("Frobenius", solution.Steps.ToString());
    }

    [Fact]
    public void Many_factors_without_a_subset_search()
    {
        // eight factors of degree 1: the Kronecker search would try 2^8 products, the lifting one per factor
        var ring = Ring(101, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var f = Enumerable.Range(1, 8).Aggregate(ring.One, (a, k) => a * (x + ring.Constant(k) * y + ring.Constant(k * k % 101)));
        var found = Check(f, 8, maxCandidates: 40);
        Assert.True(found.IsComplete);
    }

    [Fact]
    public void Pth_powers_take_the_inverse_Frobenius()
    {
        // over F_3, c^3 = c and (a + b)^3 = a^3 + b^3, so f = g³ has no non-vanishing derivative and g is read off the exponents;
        // five factors of degree 1 would need more than the 10 candidates of a Kronecker subset search
        var ring = Ring(3, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var g = (x + y) * (x + y + ring.Constant(1)) * (x + ring.Constant(2) * y + ring.Constant(2)) * (x + ring.Constant(2) * y) * (x + y + ring.Constant(2));
        var solution = Steps.Capture(() => Check(g.Power(3), 15, maxCandidates: 10));
        var found = solution.Value;
        Assert.True(found.IsComplete);
        Assert.All(found.Factors, p => { Assert.Equal(1, p.Factor.TotalDegree); Assert.Equal(3, p.Multiplicity); });
        Assert.Contains("p-th root", solution.Steps.ToString());
        // p² as multiplicity: the root is taken twice
        var nine = Check((x * y + x + ring.Constant(2)).Power(9), 9, maxCandidates: 10);
        Assert.Equal(9, Assert.Single(nine.Factors).Multiplicity);
    }

    [Fact]
    public void Multiplicities_divisible_by_the_characteristic_stay_in_the_square_free_decomposition()
    {
        // over F_2: multiplicities 1, 2, 4 and 5 side by side; the factors have total degree 1 or are linear in y, hence irreducible
        var ring = Ring(2, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var (a, b, c, d) = (x + y, x + ring.One, x * x + y, x * y + ring.One);
        var found = Check(a * b.Power(2) * c.Power(4) * d.Power(5), 12, maxCandidates: 10);
        Assert.True(found.IsComplete);
        Assert.Equal([1, 2, 4, 5], found.Factors.Select(p => p.Multiplicity).Order());
        Assert.Equal(4, found.Factors.Single(p => p.Factor.Equals(c)).Multiplicity);

        // over F_3: (y² + x)³ (x + y)⁴ (x + 1)
        var three = Ring(3, "x", "y");
        var (u, v) = (three.Variable("x"), three.Variable("y"));
        var mixed = Check((v * v + u).Power(3) * (u + v).Power(4) * (u + three.Constant(1)), 8, maxCandidates: 10);
        Assert.Equal([1, 3, 4], mixed.Factors.Select(p => p.Multiplicity).Order());
    }

    [Fact]
    public void Pth_roots_of_extension_field_coefficients()
    {
        // GF(4) with t² = t + 1: (x + t·y)² = x² + (t + 1)·y², so the root must map t + 1 back to t = (t + 1)^(q/p) = (t + 1)²
        var field = new GaloisField(2, 2);
        var ring = new MultivariatePolynomialRing<Polynomial<int>>(field, (MonomialOrder?)null, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var t = ring.Constant(field.Element(0, 1));
        var square = x * x + (t + ring.One) * y * y;
        var found = MultivariatePolynomials.Factor(square, 100_000);
        var factor = Assert.Single(found.Factors);
        Assert.Equal(x + t * y, factor.Factor);
        Assert.Equal(2, factor.Multiplicity);
        Assert.True(found.IsComplete);
    }
}
