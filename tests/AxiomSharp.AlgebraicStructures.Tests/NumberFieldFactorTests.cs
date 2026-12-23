using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>
/// Factorisation over number fields Q(θ) (Trager's norm method). The expected factors are derived by hand from the roots
/// (e.g. x^4 + 1 = (x^2 - √2 x + 1)(x^2 + √2 x + 1)) and the product of the result is compared with the input.
/// </summary>
public class NumberFieldFactorTests
{
    private static readonly AlgebraicNumberField Sqrt2 = new(-2, 0, 1);           // θ^2 = 2
    private static readonly AlgebraicNumberField I = new(1, 0, 1);                // θ^2 = -1
    private static readonly AlgebraicNumberField CubeRoot2 = new(-2, 0, 0, 1);    // θ^3 = 2

    private static Polynomial<NumberFieldElement> P(AlgebraicNumberField k, params NumberFieldElement[] c) => k.PolynomialRing().Create(c);
    private static NumberFieldElement R(AlgebraicNumberField k, Rational r) => k.FromRational(r);

    private static Factored<Polynomial<NumberFieldElement>, NumberFieldElement> AssertFactors(Polynomial<NumberFieldElement> f, params Polynomial<NumberFieldElement>[] expected)
    {
        var result = NumberFieldPolynomials.Factor(f);
        Assert.True(result.IsComplete);
        Assert.Equal(expected.ToHashSet(), result.Factors.Select(x => x.Factor).ToHashSet());
        Assert.Equal(f, result.Expand(f.Domain));
        return result;
    }

    [Fact]
    public void NormTraceAndMinimalPolynomial()
    {
        // a = 1 + √2: conjugate 1 - √2, so N(a) = 1 - 2 = -1, Tr(a) = 2, and a is a root of (x - 1)^2 - 2 = x^2 - 2x - 1
        var a = Sqrt2.Element(1, 1);
        Assert.Equal(Rational.NegativeOne, Sqrt2.Norm(a));
        Assert.Equal((Rational)2, Sqrt2.Trace(a));
        Assert.Equal(Polynomial.Of(-1, -2, 1), Sqrt2.CharacteristicPolynomial(a));
        // a rational element: characteristic polynomial (x - 3)^2, minimal polynomial x - 3
        Assert.Equal(Polynomial.Of(9, -6, 1), Sqrt2.CharacteristicPolynomial(Sqrt2.FromRational(3)));
        Assert.Equal(Polynomial.Of(-3, 1), Sqrt2.MinimalPolynomial(Sqrt2.FromRational(3)));
        // θ^2 in Q(∛2) is ∛4, a root of x^3 - 4; N(θ^2) = 4
        Assert.Equal(Polynomial.Of(-4, 0, 0, 1), CubeRoot2.MinimalPolynomial(CubeRoot2.Element(0, 0, 1)));
        Assert.Equal((Rational)4, CubeRoot2.Norm(CubeRoot2.Element(0, 0, 1)));
        // the norm of the polynomial x - θ is the defining polynomial
        Assert.Equal(Polynomial.Of(-2, 0, 0, 1), NumberFieldPolynomials.Norm(P(CubeRoot2, -CubeRoot2.Generator, CubeRoot2.One)));
    }

    [Fact]
    public void ReducibleModulus_IsRejected()
    {
        // x^2 - 1 = (x - 1)(x + 1) does not define a field
        Assert.Throws<ArgumentException>(() => new AlgebraicNumberField(-1, 0, 1));
    }

    [Fact]
    public void DefiningPolynomial_SplitsOverItsField()
    {
        // x^2 - 2 = (x - √2)(x + √2)
        var t = Sqrt2.Generator;
        var f = NumberFieldPolynomials.Embed(Sqrt2, Polynomial.Of(-2, 0, 1));
        AssertFactors(f, P(Sqrt2, -t, Sqrt2.One), P(Sqrt2, t, Sqrt2.One));
    }

    [Fact]
    public void CubeRootOfTwo_LinearTimesQuadratic()
    {
        // x^3 - 2 = (x - θ)(x^2 + θ x + θ^2) over Q(∛2); the quadratic has the complex roots ω θ, ω^2 θ, not in this real field
        var k = CubeRoot2;
        var t = k.Generator;
        var f = NumberFieldPolynomials.Embed(k, Polynomial.Of(-2, 0, 0, 1));
        AssertFactors(f, P(k, -t, k.One), P(k, t * t, t, k.One));
    }

    [Fact]
    public void XToTheFourPlusOne_OverDifferentFields()
    {
        var x4 = Polynomial.Of(1, 0, 0, 0, 1);
        // over Q(√2): x^4 + 1 = (x^2 + 1)^2 - 2x^2 = (x^2 - √2 x + 1)(x^2 + √2 x + 1)
        var s = Sqrt2.Generator;
        AssertFactors(NumberFieldPolynomials.Embed(Sqrt2, x4), P(Sqrt2, Sqrt2.One, -s, Sqrt2.One), P(Sqrt2, Sqrt2.One, s, Sqrt2.One));
        // over Q(i): x^4 + 1 = (x^2 - i)(x^2 + i)
        var i = I.Generator;
        AssertFactors(NumberFieldPolynomials.Embed(I, x4), P(I, -i, I.Zero, I.One), P(I, i, I.Zero, I.One));
        // over Q(ζ), ζ^4 = -1 (8th roots of unity): the roots are ζ, ζ^3, ζ^5 = -ζ, ζ^7 = -ζ^3
        var z8 = new AlgebraicNumberField(1, 0, 0, 0, 1);
        var z = z8.Generator;
        AssertFactors(NumberFieldPolynomials.Embed(z8, x4),
            P(z8, -z, z8.One), P(z8, z, z8.One), P(z8, -z.Pow(3), z8.One), P(z8, z.Pow(3), z8.One));
        // over Q(√3) it stays irreducible: its quadratic subfields are Q(i), Q(√2), Q(√-2)
        Assert.True(NumberFieldPolynomials.IsIrreducible(NumberFieldPolynomials.Embed(new AlgebraicNumberField(-3, 0, 1), x4)));
    }

    [Fact]
    public void MinimalPolynomialOfSqrt2PlusSqrt3_OverQSqrt2()
    {
        // x^4 - 10x^2 + 1 = prod (x ∓ √2 ∓ √3); grouping by the sign of √2:
        // (x - √2 - √3)(x - √2 + √3) = x^2 - 2√2 x - 1 and (x + √2 - √3)(x + √2 + √3) = x^2 + 2√2 x - 1
        var s = Sqrt2.Generator;
        var f = NumberFieldPolynomials.Embed(Sqrt2, Polynomial.Of(1, 0, -10, 0, 1));
        AssertFactors(f, P(Sqrt2, R(Sqrt2, -1), -2 * s, Sqrt2.One), P(Sqrt2, R(Sqrt2, -1), 2 * s, Sqrt2.One));
    }

    [Fact]
    public void RepeatedFactors_AndNonRationalCoefficients()
    {
        // f = √2 (x - 1)(x^2 - 2)^2: unit √2, (x - 1)^1, (x - √2)^2, (x + √2)^2
        var k = Sqrt2;
        var s = k.Generator;
        var ring = k.PolynomialRing();
        var linear = P(k, R(k, -1), k.One);
        var minus = P(k, -s, k.One);
        var plus = P(k, s, k.One);
        var f = ring.Scale(s, linear * minus * minus * plus * plus);
        var result = NumberFieldPolynomials.Factor(f);
        Assert.True(result.IsComplete);
        Assert.Equal(s, result.Unit);
        Assert.Equal(new HashSet<(Polynomial<NumberFieldElement>, int)> { (linear, 1), (minus, 2), (plus, 2) },
            result.Factors.Select(x => (x.Factor, x.Multiplicity)).ToHashSet());
        Assert.Equal(f, result.Expand(ring));
        // x^2 - √2 has the roots ±2^(1/4), of degree 4 over Q, so it is irreducible over Q(√2)
        Assert.True(NumberFieldPolynomials.IsIrreducible(P(k, -s, k.Zero, k.One)));
        // and x^2 - 3 is irreducible (√3 is not in Q(√2))
        Assert.True(ring.IsIrreducible(P(k, R(k, -3), k.Zero, k.One)));
    }

    [Fact]
    public void PolynomialRingFactor_DispatchesAndFormats()
    {
        // x^2 + 1 over Q(i) through PolynomialRing.Factor: (x - i)(x + i)
        var ring = I.PolynomialRing();
        var f = ring.Create(I.One, I.Zero, I.One);
        var result = ring.Factor(f);
        Assert.Equal(2, result.Factors.Count);
        Assert.Equal(f, result.Expand(ring));
        Assert.Equal("x^2 + (θ + 1/2)x - θ", ring.Create(-I.Generator, I.Element(new Rational(1, 2), 1), I.One).ToString());
        Assert.Equal(@"x^{2} + \left(\theta + \frac{1}{2}\right) x - \theta",
            ring.Create(-I.Generator, I.Element(new Rational(1, 2), 1), I.One).ToLatex());
    }

    [Fact]
    public void Factorisation_ReportsSteps()
    {
        var f = NumberFieldPolynomials.Embed(Sqrt2, Polynomial.Of(-2, 0, 1));
        var captured = Steps.Capture(() => NumberFieldPolynomials.Factor(f));
        Assert.Contains("Trager", captured.Steps.ToString());
    }

    [Fact]
    public void ResultantByEuclid()
    {
        var q = new PolynomialRing<Rational>(RationalField.Instance);
        // Res(x^2 - 2, x^2 - 3) = (2 - 3)(2 - 3) = 1 (product of b over the roots ±√2 of a)
        Assert.Equal(Rational.One, q.Resultant(Polynomial.Of(-2, 0, 1), Polynomial.Of(-3, 0, 1)));
        // Res(x^2 + 1, x^3 - x) = (i^3 - i)((-i)^3 + i) = (-2i)(2i) = 4, symmetric up to (-1)^(2*3) = 1
        Assert.Equal((Rational)4, q.Resultant(Polynomial.Of(1, 0, 1), Polynomial.Of(0, -1, 0, 1)));
        Assert.Equal((Rational)4, q.Resultant(Polynomial.Of(0, -1, 0, 1), Polynomial.Of(1, 0, 1)));
        // Res(2x - 1, x^2 + 1) = 2^2 (1/4 + 1) = 5; Res(x + 1, x) = lc(x + 1) * (x at the root -1) = -1
        Assert.Equal((Rational)5, q.Resultant(Polynomial.Of(-1, 2), Polynomial.Of(1, 0, 1)));
        Assert.Equal(Rational.NegativeOne, q.Resultant(Polynomial.Of(1, 1), Polynomial.Of(0, 1)));
        // a common factor x - 1 gives 0
        Assert.Equal(Rational.Zero, q.Resultant(Polynomial.Of(2, -3, 1), Polynomial.Of(-1, 1)));
    }

    [Fact]
    public void NormAsResultantMatchesTheDeterminant()
    {
        // K = Q(θ), θ^5 = θ + 1 (irreducibility is checked by the constructor);
        // the norm of a = 1 - 2θ + θ^3/3 must equal det M_a, computed here by an independent Gaussian elimination
        var k = new AlgebraicNumberField(-1, -1, 0, 0, 0, 1);
        var a = k.Element(1, -2, 0, new Rational(1, 3));
        Assert.Equal(Det(k.MultiplicationMatrix(a)), k.Norm(a));
        // N(g) for g = x^2 + θ x - 1 has degree 10 and N(g)(c) = N(g(c)) at any rational c
        var g = P(k, R(k, -1), k.Generator, k.One);
        var norm = NumberFieldPolynomials.Norm(g);
        Assert.Equal(10, norm.Degree);
        foreach (var c in new Rational[] { 17, new(-5, 2) })
        {
            Assert.Equal(Det(k.MultiplicationMatrix(g.Evaluate(R(k, c)))), norm.Evaluate(c));
        }
    }

    private static Rational Det(Rational[,] m)
    {
        int n = m.GetLength(0);
        var a = (Rational[,])m.Clone();
        var det = Rational.One;
        for (int c = 0; c < n; c++)
        {
            int p = c;
            while (p < n && a[p, c].IsZero)
            {
                p++;
            }

            if (p == n)
            {
                return Rational.Zero;
            }

            if (p != c) { for (int j = 0; j < n; j++) { (a[c, j], a[p, j]) = (a[p, j], a[c, j]); } det = -det; }
            det *= a[c, c];
            for (int i = c + 1; i < n; i++)
            {
                var f = a[i, c] / a[c, c];
                for (int j = c; j < n; j++)
                {
                    a[i, j] -= f * a[c, j];
                }
            }
        }
        return det;
    }
}

public class ModularGcdTests
{
    private static readonly AlgebraicNumberField K = new(-2, 0, 1);   // Q(sqrt 2)

    [Fact]
    public void NumberFieldGcdIsTheCommonFactor()
    {
        // g = x^2 - sqrt2 x + 1/3 (irreducible over Q(sqrt2): discriminant 2 - 4/3 = 2/3 is not a square in Q(sqrt2)),
        // u = x^3 + (1/2) x + sqrt2, v = x^2 - 7 coprime to u and g, so gcd(g u, g v) = g.
        var r = K.PolynomialRing();
        var t = K.Generator;
        var g = r.Create(K.FromRational(new Rational(1, 3)), -t, K.One);
        var u = r.Create(t, K.FromRational(new Rational(1, 2)), K.Zero, K.One);
        var v = r.Create(K.FromRational(-7), K.Zero, K.One);
        Assert.Equal(g, NumberFieldPolynomials.Gcd(r.Multiply(g, u), r.Multiply(g, v)));
        Assert.Equal(g, r.Gcd(r.Multiply(g, u), r.Multiply(g, v)));
        // the Euclid result agrees
        Assert.Equal(g, r.ExtendedGcd(r.Multiply(g, u), r.Multiply(g, v)).Gcd);
        // coprime inputs
        Assert.Equal(r.One, NumberFieldPolynomials.Gcd(u, v));
        // x^2 - 2 = (x - sqrt2)(x + sqrt2) and x^2 - 2 sqrt2 x + 2 = (x - sqrt2)^2: gcd x - sqrt2
        Assert.Equal(r.Create(-t, K.One), NumberFieldPolynomials.Gcd(r.Create(K.FromRational(-2), K.Zero, K.One), r.Create(K.FromRational(2), -2 * t, K.One)));
    }

    [Fact]
    public void NumberFieldGcdOfHighDegree()
    {
        // Q(theta), theta^3 = theta + 1: g = prod_{k=1..6} (x - k theta - 1/k) of degree 6, cofactors of degree 8.
        var k3 = new AlgebraicNumberField(-1, -1, 0, 1);
        var r = k3.PolynomialRing();
        var th = k3.Generator;
        var g = r.One;
        for (int k = 1; k <= 6; k++)
        {
            g = r.Multiply(g, r.Create(-(new Rational(k) * th) - k3.FromRational(new Rational(1, k)), k3.One));
        }

        var u = r.Add(r.Power(r.X, 8), r.Create(th, k3.FromRational(3)));
        var v = r.Add(r.Power(r.X, 8), r.Create(k3.FromRational(-5), th * th));
        var gcd = NumberFieldPolynomials.Gcd(r.Multiply(g, u), r.Multiply(g, v));
        Assert.Equal(g, gcd);
        Assert.Equal(g, r.ExtendedGcd(r.Multiply(g, u), r.Multiply(g, v)).Gcd);
    }

    [Fact]
    public void MultivariateModularGcd()
    {
        var ring = new MultivariatePolynomialRing("x", "y", "z");
        var (x, y, z) = (ring.Variable(0), ring.Variable(1), ring.Variable(2));
        // g = 3 x^2 y - z^3 + 2/5, a = g (x y z + 7), b = g (x^3 - y^2 + z): gcd = monic g.
        var g = 3 * x * x * y - z.Power(3) + new Rational(2, 5);
        var a = g * (x * y * z + 7);
        var b = g * (x.Power(3) - y * y + z);
        Assert.Equal(g.MakeMonic(), MultivariatePolynomials.Gcd(a, b));
        Assert.Equal(g.MakeMonic(), MultivariateModularGcdAccess(a, b));
        // (x + y)^3 (x - z) and (x + y)^2 (y + z)^2: gcd (x + y)^2
        Assert.Equal((x + y).Power(2).MakeMonic(), MultivariatePolynomials.Gcd((x + y).Power(3) * (x - z), (x + y).Power(2) * (y + z).Power(2)));
        // coprime: x + y and x - y (an unlucky evaluation y = 0 gives gcd x)
        Assert.Equal(ring.One, MultivariatePolynomials.Gcd(x + y, x - y));
        Assert.Equal(ring.One, MultivariateModularGcdAccess(x * x + y, x * x - y));
    }

    private static MultivariatePolynomial<Rational>? MultivariateModularGcdAccess(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b) =>
        MultivariatePolynomials.ModularGcd(a, b);
}
