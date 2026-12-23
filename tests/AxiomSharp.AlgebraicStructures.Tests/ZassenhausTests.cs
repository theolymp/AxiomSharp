using System.Numerics;
using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>
/// Factorisation over Q by modular factorisation, Hensel lifting and recombination. The expected factors are
/// constructed first and multiplied, so the reference does not come from the factoriser.
/// </summary>
public class ZassenhausTests
{
    private static readonly PolynomialRing<Rational> Q = new PolynomialRing<Rational>(RationalField.Instance);
    private static Polynomial<Rational> P(params long[] c) => Q.Create(c.Select(x => (Rational)x));

    private static void AssertFactors(Polynomial<Rational> p, params Polynomial<Rational>[] expected)
    {
        var f = RationalPolynomials.Factor(p);
        Assert.True(f.IsComplete);
        Assert.Equal(expected.Select(Q.MakeMonic).ToHashSet(), f.Factors.Select(x => x.Factor).ToHashSet());
        Assert.Equal(p, f.Expand(Q));
    }

    [Fact]
    public void MinimalPolynomialOfSqrt2PlusSqrt3_IsIrreducible()
    {
        // x^4 - 10x^2 + 1 = prod (x -+ sqrt2 -+ sqrt3) has degree [Q(sqrt2, sqrt3) : Q] = 4, so it is irreducible over Q,
        // although it splits into factors of degree <= 2 modulo every prime (recombination must rule them out).
        var f = P(1, 0, -10, 0, 1);
        AssertFactors(f, f);
        Assert.True(RationalPolynomials.IsIrreducible(f));
    }

    [Fact]
    public void ProductOfTwoQuartics()
    {
        // x^4 + 1 (8th cyclotomic polynomial) and x^4 + x + 1 (irreducible modulo 2, hence over Q) multiply to degree 8
        var a = P(1, 0, 0, 0, 1);
        var b = P(1, 1, 0, 0, 1);
        AssertFactors(a * b, a, b);
    }

    [Fact]
    public void NonMonicFactors_KeepTheUnit()
    {
        // (2x^4 + 1)(3x^4 + 5): x^4 + c is irreducible over Q unless -c is a square or c = 4b^4 (c = 1/2, 5/3 are neither)
        var p = P(1, 0, 0, 0, 2) * P(5, 0, 0, 0, 3);
        var f = RationalPolynomials.Factor(p);
        Assert.Equal((Rational)6, f.Unit);
        Assert.Equal(new[] { Q.Create(new Rational(1, 2), 0, 0, 0, 1), Q.Create(new Rational(5, 3), 0, 0, 0, 1) }.ToHashSet(),
            f.Factors.Select(x => x.Factor).ToHashSet());
        Assert.Equal(p, f.Expand(Q));
    }

    [Fact]
    public void CyclotomicFactorisation()
    {
        // x^12 - 1 = Phi_1 Phi_2 Phi_3 Phi_4 Phi_6 Phi_12 with Phi_12 = x^4 - x^2 + 1
        AssertFactors(P(-1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1),
            P(-1, 1), P(1, 1), P(1, 1, 1), P(1, 0, 1), P(1, -1, 1), P(1, 0, -1, 0, 1));
        // x^15 - 1 = Phi_1 Phi_3 Phi_5 Phi_15, Phi_15 = x^8 - x^7 + x^5 - x^4 + x^3 - x + 1 (degree phi(15) = 8)
        var phi15 = P(1, -1, 0, 1, -1, 1, 0, -1, 1);
        AssertFactors(P(-1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1),
            P(-1, 1), P(1, 1, 1), P(1, 1, 1, 1, 1), phi15);
        Assert.True(RationalPolynomials.IsIrreducible(phi15));
    }

    [Fact]
    public void LargeCoefficients_BeyondTheRationalRootTest()
    {
        // the constant term -2 (10^13 + 1) has divisors above the root-test limit; the linear factor comes from Hensel lifting
        var r = BigInteger.Pow(10, 13) + 1;
        var linear = Q.Create(-(Rational)r, Rational.One);
        AssertFactors(linear * P(2, 0, 1), linear, P(2, 0, 1));
        Assert.Equal([(Rational)r], RationalPolynomials.RationalRoots(linear * P(2, 0, 1)));
    }

    [Fact]
    public void Degree12_ThreeQuartics()
    {
        // x^4 - 10x^2 + 1, x^4 - 2 (Eisenstein at 2) and x^4 + x^3 + x^2 + x + 1 (Phi_5): irreducible quartics
        var a = P(1, 0, -10, 0, 1);
        var b = P(-2, 0, 0, 0, 1);
        var c = P(1, 1, 1, 1, 1);
        AssertFactors(a * b * c, a, b, c);
    }

    [Fact]
    public void Factorisation_ReportsHenselSteps()
    {
        var solution = Steps.Capture(() => RationalPolynomials.Factor(P(4, 0, 0, 0, 1)));
        Assert.Contains("Hensel", solution.Steps.ToString());
        Assert.Equal(2, solution.Value.Factors.Count);
    }

    /// <summary>
    /// Swinnerton-Dyer polynomial $\prod (x \pm \sqrt{q_1} \pm \dots \pm \sqrt{q_k})$, built by $P \mapsto A^2 - q B^2$ with
    /// $P(x + \sqrt q) = A(x) + \sqrt q\, B(x)$. It has degree $2^k$, is irreducible over Q (the sum of the square roots of
    /// distinct primes generates a field of degree $2^k$) and splits into linear and quadratic factors modulo every prime.
    /// </summary>
    private static Polynomial<Rational> SwinnertonDyer(params int[] primes)
    {
        var p = Q.X;
        foreach (var q in primes)
        {
            var a = Q.Zero;
            var b = Q.Zero;
            for (int k = 0; k <= p.Degree; k++)
            {
                for (int i = 0; i <= k; i++)
                {
                    // a_k x^k -> a_k C(k, i) x^(k-i) s^i, s^2 = q
                    var c = p[k] * (Rational)Binomial(k, i) * (Rational)BigInteger.Pow(q, i / 2);
                    var term = Q.Multiply(Q.Constant(c), Q.Power(Q.X, k - i));
                    if (i % 2 == 0)
                    {
                        a = Q.Add(a, term);
                    }
                    else
                    {
                        b = Q.Add(b, term);
                    }
                }
            }

            p = Q.Subtract(Q.Multiply(a, a), Q.Scale(q, Q.Multiply(b, b)));
        }
        return p;
    }

    private static BigInteger Binomial(int n, int k)
    {
        BigInteger r = 1;
        for (int i = 1; i <= k; i++)
        {
            r = r * (n - k + i) / i;
        }

        return r;
    }

    [Fact]
    public void SwinnertonDyer_Degree4_MatchesTheMinimalPolynomial()
    {
        // (x^2 - 5)^2 - 24 x^2 = x^4 - 10x^2 + 1: the minimal polynomial of sqrt2 + sqrt3 (check of the test helper)
        Assert.Equal(P(1, 0, -10, 0, 1), SwinnertonDyer(2, 3));
    }

    [Fact]
    public void SwinnertonDyer32_IsIrreducible_ByLatticeRecombination()
    {
        // degree 32, at least 16 modular factors for every prime: recombined by lattice reduction
        var f = SwinnertonDyer(2, 3, 5, 7, 11);
        Assert.Equal(32, f.Degree);
        var solution = Steps.Capture(() => RationalPolynomials.Factor(f));
        Assert.True(solution.Value.IsComplete);
        Assert.Single(solution.Value.Factors);
        Assert.Contains("LLL", solution.Steps.ToString());
    }

    [Fact]
    public void SwinnertonDyer64_IsIrreducible_WithoutSubsetSearch()
    {
        // degree 64, at least 32 modular factors: the subset search would need ~2^31 products; a very small candidate
        // budget shows that the lattice decides alone
        var f = SwinnertonDyer(2, 3, 5, 7, 11, 13);
        Assert.Equal(64, f.Degree);
        var result = RationalPolynomials.Factor(f, maxCandidates: 10);
        Assert.True(result.IsComplete);
        Assert.Single(result.Factors);
        Assert.True(RationalPolynomials.IsIrreducible(f));
    }

    [Fact]
    public void ProductOfSwinnertonDyerPolynomials_SplitsIntoTheTwoFactors()
    {
        // SD(2,3,5,7)(x) * SD(2,3,5,7,11)(x + 1) * (x^2 + 1): three irreducible factors of degree 16, 32 and 2 with
        // more than 25 modular factors in total
        var a = SwinnertonDyer(2, 3, 5, 7);
        var b = Q.Compose(SwinnertonDyer(2, 3, 5, 7, 11), P(1, 1));
        var c = P(1, 0, 1);
        var f = RationalPolynomials.Factor(Q.Multiply(Q.Multiply(a, b), c), maxCandidates: 10);
        Assert.True(f.IsComplete);
        Assert.Equal(new[] { a, b, c }.ToHashSet(), f.Factors.Select(x => x.Factor).ToHashSet());
    }

    [Fact]
    public void Lll_ReducesAThreeDimensionalBasis()
    {
        // b1 = (1,1,1), b2 = (-1,0,2), b3 = (3,5,6) (determinant -3) reduce to (0,1,0), (1,0,1), (-1,0,2) (determinant -3,
        // the same lattice): mu_21 = mu_31 = 0, mu_32 = 1/2, |b*|^2 = 1, 2, 9/2, and the Lovasz conditions
        // 2 >= (3/4 - 0) 1 and 9/2 >= (3/4 - 1/4) 2 hold
        var reduced = IntegerLattice.Lll([[1, 1, 1], [-1, 0, 2], [3, 5, 6]]);
        Assert.Equal(new BigInteger[] { 0, 1, 0 }, reduced[0]);
        Assert.Equal(new BigInteger[] { 1, 0, 1 }, reduced[1]);
        Assert.Equal(new BigInteger[] { -1, 0, 2 }, reduced[2]);
    }

    [Fact]
    public void Lll_RejectsDependentVectors()
    {
        Assert.Throws<ArgumentException>(() => IntegerLattice.Lll([[1, 2], [2, 4]]));
    }

    [Fact]
    public void CoefficientsBeyondDoubleRange_DoNotStallTheBound()
    {
        // ||F||_2^2 ~ 10^340 exceeds the double range (the coefficient bound uses an exact integer square root);
        // x^2 + 10^170 x + 3 is irreducible: its discriminant 10^340 - 12 lies strictly between (10^170 - 1)^2 and
        // (10^170)^2; x^2 + x + 5 has discriminant -19
        var big = Q.Create(3, (Rational)BigInteger.Pow(10, 170), 1);
        var small = P(5, 1, 1);
        AssertFactors(Q.Multiply(big, small), big, small);
    }
}
