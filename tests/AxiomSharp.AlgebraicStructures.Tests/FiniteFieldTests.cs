namespace AxiomSharp.AlgebraicStructures.Tests;

public class FiniteFieldTests
{
    private static PolynomialRing<int> Over(int p) => new(new FiniteField(p));

    [Fact]
    public void IrreducibilityOverF2()
    {
        var f2 = Over(2);
        // x^2 + x + 1 has no root in F_2 (values 1, 1) and degree 2: irreducible
        Assert.True(f2.IsIrreducible(f2.Create(1, 1, 1)));
        // x^4 + x + 1 is irreducible (no root, not divisible by the only irreducible quadratic x^2 + x + 1)
        Assert.True(f2.IsIrreducible(f2.Create(1, 1, 0, 0, 1)));
        // x^4 + x^2 + 1 = (x^2 + x + 1)^2 in characteristic 2
        Assert.False(f2.IsIrreducible(f2.Create(1, 0, 1, 0, 1)));
    }

    [Theory]
    // number of monic irreducible polynomials of degree n over F_q: (1/n) sum_{d | n} mu(d) q^(n/d)
    [InlineData(2, 2, 1)]   // (4 - 2)/2
    [InlineData(2, 3, 2)]   // (8 - 2)/3
    [InlineData(2, 4, 3)]   // (16 - 4)/4
    [InlineData(3, 2, 3)]   // (9 - 3)/2
    [InlineData(5, 2, 10)]  // (25 - 5)/2
    public void CountOfIrreduciblesMatchesGaussFormula(int p, int n, int expected)
    {
        var ring = Over(p);
        int count = 0;
        var digits = new int[n + 1];
        digits[n] = 1;
        for (int k = 0; k < (int)Math.Pow(p, n); k++)
        {
            if (ring.IsIrreducible(ring.Create(digits)))
            {
                count++;
            }

            for (int i = 0; i < n && ++digits[i] == p; i++)
            {
                digits[i] = 0;
            }
        }
        Assert.Equal(expected, count);
    }

    [Fact]
    public void FactorXToThePMinusX()
    {
        // Fermat: every a in F_5 is a root of x^5 - x, so x^5 - x = x(x+1)(x+2)(x+3)(x+4)
        var f5 = Over(5);
        var f = f5.Factor(f5.Create(0, 4, 0, 0, 0, 1));
        Assert.Equal(5, f.Factors.Count);
        Assert.All(f.Factors, x => Assert.Equal(1, x.Factor.Degree));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, f.Factors.Select(x => x.Factor[0]).Order().ToArray());
    }

    [Fact]
    public void QuadraticResidues()
    {
        // -1 is a square mod 5 (2^2 = 4), so x^2 + 1 = (x + 2)(x + 3); mod 7 it is not (7 = 3 mod 4): irreducible
        var f5 = Over(5);
        var f = f5.Factor(f5.Create(1, 0, 1));
        Assert.Equal(new[] { f5.Create(2, 1), f5.Create(3, 1) }, f.Factors.Select(x => x.Factor).ToArray());
        var f7 = Over(7);
        Assert.True(f7.IsIrreducible(f7.Create(1, 0, 1)));
    }

    [Fact]
    public void SquareFreeInCharacteristicP()
    {
        // over F_3: (x + 1)^3 = x^3 + 1 and (x^2 + 1)^3 = x^6 + 1 (Frobenius: (a + b)^3 = a^3 + b^3)
        var f3 = Over(3);
        var cube = f3.Factor(f3.Create(1, 0, 0, 1));
        Assert.Equal(new FactorPower<Polynomial<int>>(f3.Create(1, 1), 3, true), Assert.Single(cube.Factors));
        var sixth = f3.Factor(f3.Create(1, 0, 0, 0, 0, 0, 1));
        Assert.Equal(new FactorPower<Polynomial<int>>(f3.Create(1, 0, 1), 3, true), Assert.Single(sixth.Factors));
        // x^2 (x + 1)^3 over F_3: multiplicities 2 and 3
        var mixed = f3.Multiply(f3.Monomial(1, 2), f3.Create(1, 0, 0, 1));
        var parts = f3.SquareFreeFactorization(mixed);
        Assert.Equal(new[] { (2, f3.Create(0, 1)), (3, f3.Create(1, 1)) }, parts.Select(x => (x.Multiplicity, x.Factor)).ToArray());
    }

    [Fact]
    public void FactorisationRoundTripOverF7()
    {
        var f7 = Over(7);
        // arbitrary degree-8 polynomial; the factorisation must multiply back and consist of irreducibles
        var p = f7.Create(3, 1, 4, 1, 5, 2, 6, 5, 3);
        var f = f7.Factor(p);
        Assert.True(f.IsComplete);
        Assert.Equal(p, f.Expand(f7));
        Assert.All(f.Factors, x => Assert.True(f7.IsIrreducible(x.Factor)));
        // deterministic seed: same result twice
        Assert.Equal(f.ToString(), f7.Factor(p).ToString());
    }

    [Fact]
    public void FactorOverF2UsesTraceSplitting()
    {
        // x^8 - x over F_2 is the product of all monic irreducibles of degree 1 and 3: x, x+1, x^3+x+1, x^3+x^2+1
        var f2 = Over(2);
        var f = f2.Factor(f2.Create(0, 1, 0, 0, 0, 0, 0, 0, 1));
        Assert.Equal(new[] { 1, 1, 3, 3 }, f.Factors.Select(x => x.Factor.Degree).ToArray());
        Assert.Equal(f2.Create(0, 1, 0, 0, 0, 0, 0, 0, 1), f.Expand(f2));
    }

    [Fact]
    public void GF4Arithmetic()
    {
        // GF(4) = F_2[x]/(x^2 + x + 1): alpha^2 = alpha + 1, alpha^3 = 1, alpha^-1 = alpha + 1
        var gf = new GaloisField(2, 2);
        var a = gf.Generator;
        Assert.True(gf.Element(1, 1, 1).IsZero);                  // alpha^2 + alpha + 1 = 0
        Assert.Equal(gf.Element(1, 1), gf.Multiply(a, a));
        Assert.Equal(gf.One, gf.Power(a, 3));
        Assert.Equal(gf.Element(1, 1), gf.MultiplicativeInverse(a));
        Assert.Equal(4, gf.Order);
        Assert.True(gf.VerifyAxioms());
        Assert.Equal("GF(2^2)", gf.ToString());
        Assert.Equal("α + 1", gf.Format(gf.Element(1, 1)));
    }

    [Fact]
    public void GF8ModulusAndPrimitiveElements()
    {
        // first irreducible cubic over F_2 in the order (a0, a1, a2): x^3 + 1 has root 1, x^3 + x + 1 is irreducible
        var gf = new GaloisField(2, 3);
        Assert.Equal(new[] { 1, 1, 0, 1 }, gf.Modulus.Coefficients.ToArray());
        // |GF(8)*| = 7 is prime: every element except 0 and 1 is primitive, phi(7) = 6 of them
        Assert.Equal(6, gf.Elements.Count(gf.IsPrimitive));
        // Fermat in GF(q): a^q = a for all a
        Assert.All(gf.Elements, x => Assert.Equal(x, gf.Power(x, 8)));
    }

    [Fact]
    public void GF9FrobeniusTraceNorm()
    {
        // GF(9) = F_3[x]/(x^2 + 1) (first irreducible quadratic): alpha^2 = -1
        var gf = new GaloisField(3, 2);
        var a = gf.Generator;
        Assert.Equal(new[] { 1, 0, 1 }, gf.Modulus.Coefficients.ToArray());
        // alpha^4 = 1, so alpha has order 4 and is not primitive; there are phi(8) = 4 primitive elements
        Assert.Equal((BigInteger)4, gf.ElementOrder(a));
        Assert.Equal(4, gf.Elements.Count(gf.IsPrimitive));
        Assert.Equal((BigInteger)8, gf.ElementOrder(gf.PrimitiveElement()));
        // Frobenius: alpha^3 = alpha^2 alpha = -alpha = 2 alpha; applying it twice gives alpha back (order n = 2)
        Assert.Equal(gf.Element(0, 2), gf.Frobenius(a));
        Assert.Equal(a, gf.Frobenius(a, 2));
        // Tr(alpha) = alpha + alpha^3 = 0, N(alpha) = alpha^4 = 1, minimal polynomial x^2 + 1
        Assert.Equal(0, gf.Trace(a));
        Assert.Equal(1, gf.Norm(a));
        Assert.Equal(new[] { 1, 0, 1 }, gf.MinimalPolynomial(a).Coefficients.ToArray());
        // minimal polynomial of an element of F_3: x - c
        Assert.Equal(1, gf.MinimalPolynomial(gf.Element(2)).Degree);
    }

    [Fact]
    public void GF16CyclicMultiplicativeGroup()
    {
        // GF(16)*: cyclic of order 15; element orders divide 15 and phi(15) = 8 elements are primitive
        var gf = new GaloisField(2, 4);
        var orders = gf.Elements.Where(x => !x.IsZero).Select(x => (int)gf.ElementOrder(x)).ToList();
        Assert.All(orders, o => Assert.Equal(0, 15 % o));
        Assert.Equal(8, orders.Count(o => o == 15));
        // every non-zero element is a power of a primitive element g
        var g = gf.PrimitiveElement();
        var powers = Enumerable.Range(0, 15).Select(k => gf.Power(g, k)).ToHashSet();
        Assert.Equal(15, powers.Count);
    }

    [Fact]
    public void FactorOverGaloisField()
    {
        // x^2 + 1 is irreducible over F_3 but splits over GF(9) as (x - alpha)(x + alpha)
        var gf = new GaloisField(3, 2);
        var ring = new PolynomialRing<Polynomial<int>>(gf, "x");
        var f = ring.Create(gf.One, gf.Zero, gf.One);
        var factors = ring.Factor(f);
        Assert.Equal(2, factors.Factors.Count);
        Assert.All(factors.Factors, x => Assert.Equal(1, x.Factor.Degree));
        Assert.Equal(f, factors.Expand(ring));
    }

    [Fact]
    public void RejectsReducibleModulus()
    {
        var f2 = Over(2);
        Assert.Throws<ArgumentException>(() => new GaloisField(new FiniteField(2), f2.Create(1, 0, 1)));
    }

    [Fact]
    public void LargePrimeMultiplicationDoesNotOverflow()
    {
        // 65521 is prime; (65520)^2 = (-1)^2 = 1 mod 65521 (int multiplication would overflow)
        var f = new FiniteField(65521);
        Assert.Equal(1, f.Multiply(65520, 65520));
    }
    [Theory]
    // published Conway polynomial values (ascending coefficients); n = 1: x - g for the least primitive root g mod p
    [InlineData(2, 4, new[] { 1, 1, 0, 0, 1 })]                     // x^4 + x + 1
    [InlineData(2, 8, new[] { 1, 0, 1, 1, 1, 0, 0, 0, 1 })]         // x^8 + x^4 + x^3 + x^2 + 1
    [InlineData(2, 6, new[] { 1, 1, 0, 1, 1, 0, 1 })]               // x^6 + x^4 + x^3 + x + 1
    [InlineData(3, 2, new[] { 2, 2, 1 })]                           // x^2 + 2x + 2
    [InlineData(3, 3, new[] { 1, 2, 0, 1 })]                        // x^3 + 2x + 1
    [InlineData(3, 4, new[] { 2, 0, 0, 2, 1 })]                     // x^4 + 2x^3 + 2
    [InlineData(5, 2, new[] { 2, 4, 1 })]                           // x^2 + 4x + 2
    [InlineData(7, 1, new[] { 4, 1 })]                              // x - 3 (3 is the least primitive root mod 7)
    public void ConwayPolynomials_MatchTheTables(int p, int n, int[] expected)
    {
        var f = GaloisField.ConwayPolynomial(p, n);
        Assert.Equal(expected, f.Coefficients.ToArray());
    }

    [Fact]
    public void ConwayField_HasPrimitiveAndCompatibleGenerator()
    {
        // GF(2^4): the generator has order 15 (lexicographically first irreducible x^4 + x + 1 happens to agree here);
        // GF(2^2) inside: alpha^((16 - 1)/(4 - 1)) = alpha^5 must be a root of C(2,2) = x^2 + x + 1
        var gf = GaloisField.Conway(2, 4);
        Assert.True(gf.IsPrimitive(gf.Generator));
        var b = gf.Power(gf.Generator, 5);
        Assert.True(gf.Add(gf.Add(gf.Multiply(b, b), b), gf.One).IsZero);
        // GF(3^2) with the first irreducible modulus x^2 + 1: alpha has order 4, not primitive; the Conway field's alpha is
        var plain = new GaloisField(3, 2);
        Assert.False(plain.IsPrimitive(plain.Generator));
        var conway = GaloisField.Conway(3, 2);
        Assert.True(conway.IsPrimitive(conway.Generator));
    }
}
