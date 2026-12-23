namespace AxiomSharp.AlgebraicStructures.Tests;

public class PolynomialRingTests
{
    private static readonly PolynomialRing<Rational> Q = new PolynomialRing<Rational>(RationalField.Instance);
    private static Polynomial<Rational> P(params int[] c) => Q.Create(c.Select(x => (Rational)x));

    [Fact]
    public void DivisionWithRemainder()
    {
        // x^3 + 2x + 1 = x (x^2 + 1) + (x + 1): x(x^2+1) = x^3 + x, difference x + 1
        var (q, r) = Q.DivideWithRemainder(P(1, 2, 0, 1), P(1, 0, 1));
        Assert.Equal(P(0, 1), q);
        Assert.Equal(P(1, 1), r);
        // (x^2 - 1)/(x - 1) = x + 1 exactly
        Assert.Equal(P(1, 1), P(-1, 0, 1) / P(-1, 1));
        Assert.True((P(-1, 0, 1) % P(-1, 1)).IsZero);
    }

    [Fact]
    public void RingOperationsAndPrinting()
    {
        var x = Q.X;
        // (x + 1)^3 = x^3 + 3x^2 + 3x + 1 (binomial theorem)
        Assert.Equal(P(1, 3, 3, 1), Q.Power(x + Q.One, 3));
        Assert.Equal("x^3 + 3x^2 + 3x + 1", Q.Power(x + Q.One, 3).ToString());
        Assert.Equal("x^2 - 2", P(-2, 0, 1).ToString());
        Assert.Equal(@"x^{2} - 2", P(-2, 0, 1).ToLatex());
        // derivative of x^3 - 2x is 3x^2 - 2
        Assert.Equal(P(-2, 0, 3), P(0, -2, 0, 1).Derivative());
        // Horner: 2^3 - 2*2 = 4
        Assert.Equal((Rational)4, P(0, -2, 0, 1).Evaluate(2));
        // composition p(q) with p = x^2, q = x + 1 gives x^2 + 2x + 1
        Assert.Equal(P(1, 2, 1), Q.Compose(P(0, 0, 1), P(1, 1)));
        Assert.Equal(-1, Q.Zero.Degree);
    }

    [Fact]
    public void GcdAndBezout()
    {
        // x^2 - 1 = (x-1)(x+1), x^2 - 3x + 2 = (x-1)(x-2): common factor x - 1
        var a = P(-1, 0, 1);
        var b = P(2, -3, 1);
        var (g, s, t) = Q.ExtendedGcd(a, b);
        Assert.Equal(P(-1, 1), g);
        Assert.Equal(g, s * a + t * b);
        // lcm = (x-1)(x+1)(x-2) = x^3 - 2x^2 - x + 2
        Assert.Equal(P(2, -1, -2, 1), Q.Lcm(a, b));
    }

    [Fact]
    public void EuclidReportsSteps()
    {
        var solution = Steps.Capture(() => Q.Gcd(P(-1, 0, 1), P(2, -3, 1)));
        Assert.Contains(solution.Steps, s => s.Rule == "Euclidean division");
        Assert.Contains(solution.Steps, s => s.Rule == "monic gcd");
    }

    [Fact]
    public void SquareFreeFactorizationOverQ()
    {
        // f = x (x - 1)^2 (x + 2)^3: the parts with exponent 1, 2, 3 are x, x - 1, x + 2
        var f = Q.X * Q.Power(P(-1, 1), 2) * Q.Power(P(2, 1), 3);
        var parts = Q.SquareFreeFactorization(f);
        Assert.Equal(3, parts.Count);
        Assert.Equal(new FactorPower<Polynomial<Rational>>(P(0, 1), 1), parts[0]);
        Assert.Equal(new FactorPower<Polynomial<Rational>>(P(-1, 1), 2), parts[1]);
        Assert.Equal(new FactorPower<Polynomial<Rational>>(P(2, 1), 3), parts[2]);
        Assert.False(Q.IsSquareFree(f));
        Assert.True(Q.IsSquareFree(P(-1, 0, 1)));
    }

    [Fact]
    public void RationalRoots()
    {
        // 2x^3 - 3x^2 - 3x + 2 = (x + 1)(2x - 1)(x - 2)
        var roots = RationalPolynomials.RationalRoots(P(2, -3, -3, 2));
        Assert.Equal(new Rational[] { -1, new(1, 2), 2 }, roots);
    }

    [Fact]
    public void FactorOverQ_CyclotomicPieces()
    {
        // x^4 - 1 = (x - 1)(x + 1)(x^2 + 1); x^2 + 1 has no rational root
        var f = RationalPolynomials.Factor(P(-1, 0, 0, 0, 1));
        Assert.True(f.IsComplete);
        Assert.Equal(new[] { P(-1, 1), P(1, 1), P(1, 0, 1) }.OrderBy(p => p.ToString(), StringComparer.Ordinal).ToHashSet(),
            f.Factors.Select(x => x.Factor).ToHashSet());
        // x^6 - 1 = (x-1)(x+1)(x^2+x+1)(x^2-x+1): the 1st, 2nd, 3rd and 6th cyclotomic polynomials
        var g = RationalPolynomials.Factor(P(-1, 0, 0, 0, 0, 0, 1));
        Assert.Equal(4, g.Factors.Count);
        Assert.Contains(g.Factors, x => x.Factor == P(1, -1, 1));
        Assert.Contains(g.Factors, x => x.Factor == P(1, 1, 1));
        Assert.Equal(P(-1, 0, 0, 0, 0, 0, 1), g.Expand(Q));
    }

    [Fact]
    public void FactorOverQ_FindsQuadraticAndCubicFactors()
    {
        // x^4 + 4 = (x^2 - 2x + 2)(x^2 + 2x + 2) (Sophie Germain identity a^4 + 4b^4), no rational roots
        var f = RationalPolynomials.Factor(P(4, 0, 0, 0, 1));
        Assert.True(f.IsComplete);
        Assert.Equal(2, f.Factors.Count);
        Assert.Contains(f.Factors, x => x.Factor == P(2, -2, 1));
        Assert.Contains(f.Factors, x => x.Factor == P(2, 2, 1));
        // (x^3 - 2)(x^3 + 3) = x^6 + x^3 - 6: both cubics are irreducible (no rational cube roots of 2, -3)
        var g = RationalPolynomials.Factor(P(-6, 0, 0, 1, 0, 0, 1));
        Assert.Equal(2, g.Factors.Count);
        Assert.Contains(g.Factors, x => x.Factor == P(-2, 0, 0, 1));
        Assert.Contains(g.Factors, x => x.Factor == P(3, 0, 0, 1));
    }

    [Fact]
    public void IrreducibilityOverQ()
    {
        // x^4 + 1 is the 8th cyclotomic polynomial, irreducible over Q
        Assert.True(Q.IsIrreducible(P(1, 0, 0, 0, 1)));
        // x^4 + 4 factors (see above), x^2 - 2 is irreducible (sqrt 2 irrational)
        Assert.False(Q.IsIrreducible(P(4, 0, 0, 0, 1)));
        Assert.True(Q.IsIrreducible(P(-2, 0, 1)));
        Assert.False(Q.IsIrreducible(P(5)));
    }

    [Fact]
    public void FactorKeepsLeadingCoefficientAndMultiplicities()
    {
        // 3 (x - 1/3)^2 (x + 1) expanded; factors are monic, unit is 3
        var p = Q.Scale(3, Q.Power(Q.Create(new Rational(-1, 3), 1), 2) * P(1, 1));
        var f = Q.Factor(p);
        Assert.Equal((Rational)3, f.Unit);
        Assert.Contains(f.Factors, x => x.Factor == Q.Create(new Rational(-1, 3), 1) && x.Multiplicity == 2);
        Assert.Contains(f.Factors, x => x.Factor == P(1, 1) && x.Multiplicity == 1);
        Assert.Equal(p, f.Expand(Q));
    }

    [Fact]
    public void ExpressionConversion()
    {
        var x = Expression.Variable("x");
        // (x + 1)^2 - 1 = x^2 + 2x
        Assert.True(Polynomial.TryFrom((x + 1).Power(2) - 1, x, out var p));
        Assert.Equal(P(0, 2, 1), p);
        var e = p.ToExpression(x);
        Assert.Equal((Rational)15, e.Evaluate(x.Is(3)));   // 9 + 6
        Assert.False(Polynomial.TryFrom(Expression.Sin(x), x, out _));
    }

    [Fact]
    public void RingOverZ6IsNotADomain()
    {
        // In Z_6[x]: (2x)(3x) = 6x^2 = 0, so Z_6[x] has zero divisors; division by a unit leading coefficient works
        var z6 = new PolynomialRing<int>(new IntegerModuloRing(6));
        var product = z6.Multiply(z6.Create(0, 2), z6.Create(0, 3));
        Assert.True(product.IsZero);
        Assert.False(z6.IsIntegralDomain);
        // x^2 + 1 = (x + 5)(x + 1) + 2 in Z_6[x]: (x+5)(x+1) = x^2 + 6x + 5 = x^2 + 5, remainder 1 - 5 = -4 = 2
        var (q, r) = z6.DivideWithRemainder(z6.Create(1, 0, 1), z6.Create(1, 1));
        Assert.Equal(z6.Create(5, 1), q);
        Assert.Equal(z6.Create(2), r);
        Assert.Throws<ArgumentException>(() => z6.DivideWithRemainder(z6.Create(1, 0, 1), z6.Create(1, 2)));
        Assert.Throws<NotSupportedException>(() => z6.Gcd(z6.X, z6.One));
    }
}

public class KaratsubaTests
{
    private static readonly PolynomialRing<Rational> Q = new PolynomialRing<Rational>(RationalField.Instance);

    [Fact]
    public void KaratsubaAgreesWithSchoolbookAndClosedForms()
    {
        // (1 + x + ... + x^{n-1})^2 has the coefficients 1, 2, ..., n, ..., 2, 1 (number of ways to write k = i + j).
        int n = 100;
        var ones = Q.Create(Enumerable.Repeat(Rational.One, n));
        var sq = Q.Multiply(ones, ones);
        Assert.Equal(2 * n - 2, sq.Degree);
        for (int k = 0; k <= 2 * n - 2; k++)
        {
            Assert.Equal((Rational)(k < n ? k + 1 : 2 * n - 1 - k), sq[k]);
        }

        // (1 + x)^64 via repeated squaring: binomial coefficients C(64, k).
        var p = Q.Power(Q.Create(1, 1), 64);
        BigInteger c = 1;
        for (int k = 0; k <= 64; k++) { Assert.Equal(new Rational(c), p[k]); c = c * (64 - k) / (k + 1); }

        // Random unbalanced and balanced sizes against the schoolbook product.
        var rng = new Random(7);
        foreach (var (la, lb) in new[] { (30, 30), (57, 31), (200, 25), (101, 77), (24, 24), (25, 300) })
        {
            var a = Q.Create(Enumerable.Range(0, la).Select(_ => new Rational(rng.Next(-50, 50), rng.Next(1, 9))));
            var b = Q.Create(Enumerable.Range(0, lb).Select(_ => new Rational(rng.Next(-50, 50), rng.Next(1, 9))));
            Assert.Equal(Q.MultiplySchoolbook(a, b), Q.Multiply(a, b));
        }

        // Also over GF(7), where cancellations to zero happen often.
        var gf = new PolynomialRing<int>(new FiniteField(7));
        var u = gf.Create(Enumerable.Range(0, 90).Select(i => (i * i + 3) % 7));
        var v = gf.Create(Enumerable.Range(0, 70).Select(i => (5 * i + 1) % 7));
        Assert.Equal(gf.MultiplySchoolbook(u, v), gf.Multiply(u, v));
    }

    [Fact]
    public void RuntimeRingsAreCoefficientDomains()
    {
        // Z/6: 5 * 5 = 25 = 1 (mod 6), so 5 is a unit; 2 is a zero divisor (2 * 3 = 0); 6 * 1 = 0, characteristic 6.
        AxiomSharp.Core.Algebra.ICoefficientRing<int> z6 = new IntegerModuloRing(6);
        Assert.False(z6.IsField);
        Assert.Equal(6, z6.Characteristic);
        Assert.True(z6.TryInverse(5, out var inv)); Assert.Equal(5, inv);
        Assert.False(z6.TryInverse(2, out _));
        Assert.Equal(4, z6.Subtract(1, 3));    // 1 - 3 = -2 = 4
        // F_7 is a field of characteristic 7; 3 * 5 = 1.
        AxiomSharp.Core.Algebra.ICoefficientRing<int> f7 = new FiniteField(7);
        Assert.True(f7.IsField);
        Assert.Equal(7, f7.Characteristic);
        Assert.True(f7.TryInverse(3, out var i7)); Assert.Equal(5, i7);
    }

    [Fact]
    public void RingLawsOverZ6AndValueEqualityOfModularRings()
    {
        // Z/6 has zero divisors: (2x)(3x) = 6x^2 = 0, so deg(pq) < deg p + deg q is possible.
        var z6 = new PolynomialRing<int>(new IntegerModuloRing(6));
        Assert.True((z6.Create(0, 2) * z6.Create(0, 3)).IsZero);
        var r = new Random(6);
        Polynomial<int> Random() => z6.Create(Enumerable.Range(0, r.Next(0, 12)).Select(_ => r.Next(0, 6)));
        for (int n = 0; n < 30; n++)
        {
            var (a, b, c) = (Random(), Random(), Random());
            Assert.Equal(a * (b + c), a * b + a * c);
            Assert.Equal((a * b) * c, a * (b * c));
            Assert.Equal(a * b, b * a);
            Assert.True((a - a).IsZero);
            // Division by a monic divisor works over any ring: a = q m + r, deg r < deg m.
            var m = z6.Create(1, 5, 1);
            var (q, rem) = a.DivRem(m);
            Assert.Equal(a, q * m + rem);
            Assert.True(rem.Degree < 2);
        }
        // 2x + 1 has the leading coefficient 2, no unit in Z/6.
        Assert.Throws<ArgumentException>(() => z6.Create(0, 0, 1) / z6.Create(1, 2));
        // Two F_7 instances are the same domain: their polynomials compare equal and mix.
        var p = new PolynomialRing<int>(new FiniteField(7)).Create(1, 1);
        var q7 = new PolynomialRing<int>(new FiniteField(7)).Create(1, 1);
        Assert.Equal(p, q7);
        Assert.Equal(p.GetHashCode(), q7.GetHashCode());
        Assert.Equal(new PolynomialRing<int>(new FiniteField(7)).Create(1, 2, 1), p * q7);   // (x + 1)^2
        Assert.NotEqual(p, new PolynomialRing<int>(new IntegerModuloRing(7)).Create(1, 1)); // different structure types
    }
}
