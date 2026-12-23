using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Further exact checks of the function spaces, spectra and operator norms of the FunctionalAnalysis module.</summary>
public class FunctionalAnalysisTests
{
    private static ImmutableArray<Rational> V(params int[] c) => [.. c.Select(x => new Rational(x))];
    private static Polynomial<Rational> P(params Rational[] c) => Polynomial.Of(c);
    private static readonly Rational Tight = new(1, BigInteger.Pow(10, 20));

    [Fact]
    public void PolynomialFromExpressionRoundTrips()
    {
        var x = Expression.Variable("x");
        // (x + 1)^2 (x - 2) / 2 = (x^3 - 3x - 2)/2
        var p = Polynomial<Rational>.FromExpression(Expression.Pow(x + 1, Expression.Constant(2)) * (x - 2) / 2);
        Assert.Equal(P(-1, new Rational(-3, 2), 0, new Rational(1, 2)), p);
        Assert.Equal(p, Polynomial<Rational>.FromExpression(p.ToExpression()));
        Assert.False(Polynomial<Rational>.TryFromExpression(Expression.Function("sin", x), "x", out _));
        // a bound parameter is a constant
        var a = Expression.Variable("a");
        Assert.Equal(P(0, 3), Polynomial<Rational>.FromExpression(a * x, "x", EvaluationContext.Of(("a", 3))));
    }

    [Fact]
    public void ChebyshevSecondKindAndRecurrencesAgree()
    {
        // weight sqrt(1 - x^2): U_2 = 4x^2 - 1 = 4 (x^2 - 1/4), U_3 = 8x^3 - 4x = 8 (x^3 - x/2)
        var u = new PolynomialHilbertSpace(PolynomialInnerProduct.ChebyshevSecondKind()).OrthogonalPolynomials(3);
        Assert.Equal(new Rational(4) * u[2], OrthogonalPolynomials.ChebyshevU(2));
        Assert.Equal(new Rational(8) * u[3], OrthogonalPolynomials.ChebyshevU(3));
        // ||U_n||^2 = pi/2: U_1 = 2x, int 4x^2 sqrt(1-x^2) = 4 pi/8
        var space = new PolynomialHilbertSpace(PolynomialInnerProduct.ChebyshevSecondKind());
        Assert.Equal(new Rational(1, 2), space.Weight.RationalPart(OrthogonalPolynomials.ChebyshevU(1), OrthogonalPolynomials.ChebyshevU(1)));
    }

    [Fact]
    public void ClassicalPolynomialsHaveStandardValues()
    {
        // P_4 = (35x^4 - 30x^2 + 3)/8; H_3 = 8x^3 - 12x; L_3 = (-x^3 + 9x^2 - 18x + 6)/6; T_4 = 8x^4 - 8x^2 + 1
        Assert.Equal(P(new Rational(3, 8), 0, new Rational(-30, 8), 0, new Rational(35, 8)), OrthogonalPolynomials.Legendre(4));
        Assert.Equal(P(0, -12, 0, 8), OrthogonalPolynomials.Hermite(3));
        Assert.Equal(P(1, -3, new Rational(3, 2), new Rational(-1, 6)), OrthogonalPolynomials.Laguerre(3));
        Assert.Equal(P(1, 0, -8, 0, 8), OrthogonalPolynomials.ChebyshevT(4));
        // T_n(cos t) = cos nt at t = pi/3: T_4(1/2) = cos(4 pi/3) = -1/2
        Assert.Equal(new Rational(-1, 2), OrthogonalPolynomials.ChebyshevT(4).Evaluate(new Rational(1, 2)));
    }

    [Fact]
    public void HermiteNormHasSqrtPiFactor()
    {
        // ||H_2||^2 = sqrt(pi) 2^2 2! = 8 sqrt(pi)
        var space = new PolynomialHilbertSpace(PolynomialInnerProduct.Hermite());
        var h2 = OrthogonalPolynomials.Hermite(2);
        Assert.Equal(new Rational(8), space.Weight.RationalPart(h2, h2));
        Assert.True(Rational.Abs(space.InnerProduct.Compute(h2, h2) - 8 * RationalMath.Sqrt(RationalMath.Pi(40), 40)) < Tight);
    }

    [Fact]
    public void LegendreExpansionAndParseval()
    {
        // x^3 = pi_3 + 3/5 pi_1 in the monic Legendre polynomials
        var space = new PolynomialHilbertSpace(PolynomialInnerProduct.Legendre());
        var (basis, c) = space.Expand(Polynomial.Monomial(1, 3), 3);
        Assert.Equal(new[] { Rational.Zero, new Rational(3, 5), Rational.Zero, Rational.One }, c.ToArray());
        Assert.Equal(Rational.Zero, space.BesselGap(Polynomial.Monomial(1, 3), basis));
        // projection onto degree <= 1 loses ||pi_3||^2 = 2/7 - 12/25 + 6/25 = 8/175
        Assert.Equal(new Rational(8, 175), space.BesselGap(Polynomial.Monomial(1, 3), [.. basis.Take(2)]));
    }

    [Fact]
    public void DiscreteLeastSquaresLine()
    {
        // points (0,0), (1,1), (2,4): slope = sum (x-1)(y-5/3) / sum (x-1)^2 = 4/2 = 2, intercept 5/3 - 2 = -1/3
        var space = new PolynomialHilbertSpace(PolynomialInnerProduct.Discrete([0, 1, 2]));
        var fit = space.BestApproximation(Polynomial.Monomial(1, 2), 1);
        Assert.Equal(P(new Rational(-1, 3), 2), fit.Projection);
        // residuals 1/3, -2/3, 1/3: squared sum 6/9
        Assert.Equal(new Rational(2, 3), fit.ResidualNormSquared);
        Assert.Throws<ArgumentException>(() => space.OrthogonalPolynomials(3));
    }

    [Fact]
    public void WeightedMomentsBySymbolicIntegration()
    {
        // weight x on [0, 1]: mu_k = 1/(k+2); monic pi_1 = x - mu_1/mu_0 = x - 2/3
        var x = Expression.Variable("x");
        var space = new PolynomialHilbertSpace(PolynomialInnerProduct.Weighted(x, "x", 0, 1));
        Assert.Equal(P(new Rational(-2, 3), 1), space.OrthogonalPolynomials(1)[1]);
    }

    [Fact]
    public void FunctionSpaceProjectionIsExactForPolynomials()
    {
        var x = Expression.Variable("x");
        var l2 = new FunctionHilbertSpace("x", 0, 1);
        var r = l2.ProjectOntoSpan(x * x, [Expression.Constant(1), x]);
        // same normal equations as in the polynomial space: c0 = -1/6, c1 = 1, error 1/180
        Assert.Equal(new[] { new Rational(-1, 6), Rational.One }, r.Coefficients.ToArray());
        Assert.Equal(new Rational(1, 180), r.ResidualNormSquared);
        Assert.True(l2.VerifyParallelogramLaw(x, x * x));
        Assert.True(l2.VerifyCauchySchwarz(x, x * x));
    }

    [Fact]
    public void FunctionSpaceProjectsExponentialOntoConstants()
    {
        // best constant for e^x on [0, 1] is its mean e - 1
        var x = Expression.Variable("x");
        var l2 = new FunctionHilbertSpace("x", 0, 1);
        var c = l2.FourierCoefficients(Expression.Function("exp", x), [Expression.Constant(1)]);
        Assert.True(Rational.Abs(c[0] - (RationalMath.E() - 1)) < Tight);
    }

    [Fact]
    public void SpectrumWithMultiplicitiesAndMixedFactors()
    {
        // Jordan block: eigenvalue 2 twice
        var j = new MatrixOperator([V(2, 1), V(0, 2)]);
        var s = Assert.Single(j.Spectrum());
        Assert.Equal(new ComplexOf<Rational>(2), s.Value);
        Assert.Equal(2, s.Multiplicity);
        Assert.False(j.IsNormal);

        // block diag(rotation, 2): (lambda^2 + 1)(lambda - 2)
        var m = new MatrixOperator([V(0, -1, 0), V(1, 0, 0), V(0, 0, 2)]);
        Assert.Equal(P(-2, 1, -2, 1), m.CharacteristicPolynomial());
        Assert.Equal([new ComplexOf<Rational>(0, -1), new ComplexOf<Rational>(0, 1), new ComplexOf<Rational>(2)], m.ComputeEigenvalues());

        // irrational real pair: [[1, 1], [1, 0]] has (1 -+ sqrt 5)/2
        var fib = new MatrixOperator([V(1, 1), V(1, 0)]).Spectrum();
        Assert.All(fib, v => Assert.False(v.IsExact));
        Assert.True(Rational.Abs(fib[1].Value.Re - (1 + RationalMath.Sqrt(5)) / 2) < Tight);
        Assert.NotNull(fib[1].ExactReal);
    }

    [Fact]
    public void FourByFourComplexSpectrum()
    {
        // (lambda^2 + 1)(lambda^2 - 2 lambda + 5) has no rational roots and is not quadratic: i, -i, 1 + 2i, 1 - 2i
        // companion matrix of lambda^4 - 2 lambda^3 + 6 lambda^2 - 2 lambda + 5
        var c = new MatrixOperator([V(0, 0, 0, -5), V(1, 0, 0, 2), V(0, 1, 0, -6), V(0, 0, 1, 2)]);
        var sigma = c.Spectrum().Select(v => v.Value).ToList();
        ComplexOf<Rational>[] expected = [new(0, -1), new(0, 1), new(1, -2), new(1, 2)];
        Assert.Equal(4, sigma.Count);
        for (int k = 0; k < 4; k++)
        {
            Assert.True(Rational.Abs(sigma[k].Re - expected[k].Re) < Tight && Rational.Abs(sigma[k].Im - expected[k].Im) < Tight);
        }
        // spectral radius |1 + 2i| = sqrt 5 is bounded by every operator norm
        var rho = c.SpectralRadius();
        Assert.True(Rational.Abs(rho - RationalMath.Sqrt(5)) < Tight);
        Assert.True(rho <= c.OneNorm && rho <= c.InfinityNorm);
    }

    [Fact]
    public void AdjointAndOperatorNormFor()
    {
        var a = new MatrixOperator([V(1, 2, 3), V(4, 5, 6)]);
        var adj = a.Adjoint();
        Assert.Equal(3, adj.RowCount);
        // <Ax, y> = <x, A^T y> for x = (1, 0, -1), y = (2, 1)
        var ip = new EuclideanInnerProduct();
        Assert.Equal(ip.Compute(a.Apply(V(1, 0, -1)), V(2, 1)), ip.Compute(V(1, 0, -1), adj.Apply(V(2, 1))));
        Assert.Equal(new Rational(9), a.OperatorNormFor(1));      // column sums 5, 7, 9
        Assert.Equal(new Rational(15), a.OperatorNormFor(null));  // row sums 6, 15
        Assert.True(new MatrixOperator([V(2, 1), V(1, 2)]).IsSelfAdjoint);
        Assert.Throws<NotSupportedException>(() => a.OperatorNormFor(3));
    }

    [Fact]
    public void RankOneIntegralOperatorIsExact()
    {
        // K = x y on [0, 1]: T f = x int y f, eigenfunction x with eigenvalue int y^2 = 1/3; ||T|| = 1/3
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var t = new IntegralOperator(x * y, 0, 1);
        var e = Assert.Single(t.Eigenvalues());
        Assert.True(e.IsExact);
        Assert.Equal(new ComplexOf<Rational>(new Rational(1, 3)), e.Value);
        Assert.Equal(new Rational(1, 3), t.OperatorNorm);
    }

    [Fact]
    public void NormAxiomsAndLinearityAreExact()
    {
        var space = new FiniteRealBanachSpace(2, new MaximumNorm());
        Assert.True(new MaximumNorm().VerifyNormAxioms(V(1, -3), V(2, 2), new Rational(-1, 2), space.Add, space.Scale, space.Zero));
        // a "norm" violating homogeneity is detected exactly: ||x|| = (max |x_i|)^2
        Assert.False(new SquaredMax().VerifyNormAxioms(V(1, -3), V(2, 2), 2, space.Add, space.Scale, space.Zero));
        Assert.True(new CoordinateFunctional(0).VerifyLinearity(V(1, 2), V(3, 4), 5, -7, space.Add, space.Scale));
    }

    private sealed class SquaredMax : Norm<ImmutableArray<Rational>>
    {
        public override Rational Compute(ImmutableArray<Rational> element)
        {
            var m = new MaximumNorm().Compute(element);
            return m * m;
        }
    }
}
