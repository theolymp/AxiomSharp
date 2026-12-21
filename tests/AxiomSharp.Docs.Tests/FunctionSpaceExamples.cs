using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// Samples for docs/modules/functional-analysis.md: function spaces, orthogonal polynomials, best approximation,
/// exact operator norms and spectra.
/// </summary>
public class FunctionSpaceExamples
{
    private static ImmutableArray<Rational> V(params int[] c) => [.. c.Select(x => new Rational(x))];
    private static Polynomial<Rational> P(params int[] c) => Polynomial.Of(c.Select(x => new Rational(x)));
    private static Polynomial<Rational> P(params Rational[] c) => Polynomial.Of(c);
    private static readonly Rational Tight = new(1, BigInteger.Pow(10, 20));

    [Fact]
    public void LegendreByGramSchmidt()
    {
        #region LegendreByGramSchmidt
        // <p, q> = integral of p q over [-1, 1]; Gram-Schmidt on 1, x, x^2, x^3
        var space = new PolynomialHilbertSpace(PolynomialInnerProduct.Legendre());
        var monic = space.OrthogonalPolynomials(3);         // 1, x, x^2 - 1/3, x^3 - 3/5 x

        var p2 = OrthogonalPolynomials.Legendre(2);         // (3x^2 - 1)/2 from the recurrence
        Rational p2Squared = space.InnerProduct.Compute(p2, p2);   // 2/(2n+1) = 2/5
        #endregion

        // x^2 - <x^2,1>/<1,1> = x^2 - (2/3)/2; x^3 - <x^3,x>/<x,x> x = x^3 - (2/5)/(2/3) x
        Assert.Equal(P(new Rational(-1, 3), 0, 1), monic[2]);
        Assert.Equal(P(0, new Rational(-3, 5), 0, 1), monic[3]);
        // the recurrence polynomial is a multiple of the monic one: P_2 = 3/2 pi_2, P_3 = 5/2 pi_3
        Assert.Equal(new Rational(3, 2) * monic[2], p2);
        Assert.Equal(new Rational(5, 2) * monic[3], OrthogonalPolynomials.Legendre(3));
        // int (3x^2-1)^2/4 = (9*2/5 - 6*2/3 + 2)/4 = (18/5 - 4 + 2)/4 = 2/5
        Assert.Equal(new Rational(2, 5), p2Squared);
        Assert.Equal(Rational.One, p2.Evaluate(Rational.One));
    }

    [Fact]
    public void WeightedOrthogonalPolynomials()
    {
        #region WeightedOrthogonalPolynomials
        // weight 1/sqrt(1 - x^2): moments are rational multiples of pi, the factor cancels in Gram-Schmidt
        var chebyshev = new PolynomialHilbertSpace(PolynomialInnerProduct.ChebyshevFirstKind());
        var t = chebyshev.OrthogonalPolynomials(3);                 // 1, x, x^2 - 1/2, x^3 - 3/4 x
        Expression t2Squared = chebyshev.NormSquared(OrthogonalPolynomials.ChebyshevT(2));   // pi/2

        // weight e^{-x^2} on the real line (factor sqrt(pi)) and e^{-x} on [0, inf)
        var hermite = new PolynomialHilbertSpace(PolynomialInnerProduct.Hermite()).OrthogonalPolynomials(2);
        var laguerre = new PolynomialHilbertSpace(PolynomialInnerProduct.Laguerre()).OrthogonalPolynomials(2);
        #endregion

        // T_2 = 2x^2 - 1 = 2 pi_2, T_3 = 4x^3 - 3x = 4 pi_3
        Assert.Equal(new Rational(2) * t[2], OrthogonalPolynomials.ChebyshevT(2));
        Assert.Equal(new Rational(4) * t[3], OrthogonalPolynomials.ChebyshevT(3));
        // ||T_2||^2 = int (4x^4 - 4x^2 + 1) w = pi (4*3/8 - 4*1/2 + 1) = pi/2
        Assert.Equal((Expression.Constant(new Rational(1, 2)) * Expression.Pi).ToString(), t2Squared.ToString());
        Assert.True(Rational.Abs(chebyshev.InnerProduct.Compute(t[2], t[2]) * 8 - RationalMath.Pi()) < Tight); // pi (3/8 - 1/2 + 1/4) = pi/8 for the monic one
        // H_2 = 4x^2 - 2 = 4 (x^2 - 1/2); L_2 = (x^2 - 4x + 2)/2
        Assert.Equal(new Rational(4) * hermite[2], OrthogonalPolynomials.Hermite(2));
        Assert.Equal(P(2, -4, 1), laguerre[2]);
        Assert.Equal(new Rational(1, 2) * laguerre[2], OrthogonalPolynomials.Laguerre(2));
    }

    [Fact]
    public void BestApproximation()
    {
        #region BestApproximation
        // best mean-square approximation of x^2 on [0, 1] by straight lines
        var space = new PolynomialHilbertSpace(PolynomialInnerProduct.Interval(0, 1));
        var x = Expression.Variable("x");
        var best = space.BestApproximation(x * x, 1);

        var line = best.Projection;                         // x - 1/6
        Rational error = best.ResidualNormSquared;          // ||x^2 - x + 1/6||^2 = 1/180
        #endregion

        // normal equations [[1, 1/2], [1/2, 1/3]] c = [1/3, 1/4] give c0 = -1/6, c1 = 1
        Assert.Equal(P(new Rational(-1, 6), Rational.One), line);
        // int (x^2 - x + 1/6)^2 = 1/5 - 1/2 + 4/9 - 1/6 + 1/36 = (36 - 90 + 80 - 30 + 5)/180
        Assert.Equal(new Rational(1, 180), error);
        // the residual is orthogonal to the subspace
        Assert.Equal(Rational.Zero, space.InnerProduct.Compute(best.Residual, Polynomial.Of(1)));
        Assert.Equal(Rational.Zero, space.InnerProduct.Compute(best.Residual, Polynomial.Monomial(1, 1)));
    }

    [Fact]
    public void FourierCoefficientsInFunctionSpace()
    {
        #region FourierCoefficientsInFunctionSpace
        // L^2(-pi, pi): coefficients of f(x) = x with respect to the orthogonal system sin x, sin 2x, sin 3x
        var x = Expression.Variable("x");
        var l2 = new FunctionHilbertSpace("x", -Expression.Pi, Expression.Pi);
        Expression[] sines = [.. Enumerable.Range(1, 3).Select(k => Expression.Function("sin", Expression.Constant(k) * x))];
        var b = l2.FourierCoefficients(x, sines);           // 2(-1)^{k+1}/k: 2, -1, 2/3 (30 digits)
        #endregion

        // <x, sin kx> = 2 pi (-1)^{k+1}/k and <sin kx, sin kx> = pi
        Assert.True(Rational.Abs(b[0] - 2) < Tight);
        Assert.True(Rational.Abs(b[1] + 1) < Tight);
        Assert.True(Rational.Abs(b[2] - new Rational(2, 3)) < Tight);
    }

    [Fact]
    public void ExactMatrixNorms()
    {
        #region ExactMatrixNorms
        var a = new MatrixOperator([V(1, -2), V(3, 4)]);
        Rational one = a.OneNorm;                  // largest column sum: |-2| + |4| = 6
        Rational inf = a.InfinityNorm;             // largest row sum: |3| + |4| = 7
        Rational twoSquared = a.SpectralNormSquared();   // lambda_max(A^T A) = 15 + 5 sqrt 5

        var ones = new MatrixOperator([V(1, 1), V(1, 1)]);
        Rational two = ones.OperatorNorm;          // sqrt(lambda_max [[2,2],[2,2]]) = sqrt 4 = 2, exact
        #endregion

        Assert.Equal(new Rational(6), one);
        Assert.Equal(new Rational(7), inf);
        // A^T A = [[10, 10], [10, 20]]: lambda = (30 +- sqrt(900 - 400))/2 = 15 +- 5 sqrt 5
        Assert.True(Rational.Abs(twoSquared - (15 + 5 * RationalMath.Sqrt(5))) < Tight);
        Assert.Equal(new Rational(2), two);
    }

    [Fact]
    public void ComplexSpectrum()
    {
        #region ComplexSpectrum
        // rotation by 90 degrees: chi(lambda) = lambda^2 + 1, spectrum {-i, i} (exact)
        var rotation = new MatrixOperator([V(0, -1), V(1, 0)]);
        var sigma = rotation.Spectrum();
        Rational rho = rotation.SpectralRadius();            // |i| = 1
        bool normal = rotation.IsNormal, selfAdjoint = rotation.IsSelfAdjoint;   // true, false

        // companion matrix of lambda^3 - 2: one real and two complex eigenvalues (Weierstrass iteration)
        var companion = new MatrixOperator([V(0, 0, 2), V(1, 0, 0), V(0, 1, 0)]);
        var cubeRoots = companion.Spectrum();                // 2^{1/3} e^{2 pi i k/3}
        #endregion

        Assert.Equal([new ComplexOf<Rational>(0, -1), new ComplexOf<Rational>(0, 1)], sigma.Select(s => s.Value));
        Assert.All(sigma, s => Assert.True(s.IsExact));
        Assert.Equal(Rational.One, rho);
        Assert.True(normal);
        Assert.False(selfAdjoint);
        // each eigenvalue z satisfies z^3 = 2; one real root, a conjugate pair with Re = -2^{1/3}/2
        Assert.Equal(3, cubeRoots.Length);
        foreach (var z in cubeRoots.Select(s => s.Value))
        {
            var z3 = z * z * z;
            Assert.True(Rational.Abs(z3.Re - 2) < Tight && Rational.Abs(z3.Im) < Tight);
        }
        Assert.Single(cubeRoots, s => s.Value.Im.IsZero);
        var cbrt2 = RationalMath.Root(2, 3);
        Assert.True(Rational.Abs(cubeRoots[0].Value.Re + cbrt2 / 2) < Tight);
    }

    [Fact]
    public void EigenvectorsAndLargeRationalRoots()
    {
        #region EigenvectorsAndLargeRationalRoots
        // eigenvectors: A = [[2, 1], [1, 2]] has lambda = 1 with v = (-1, 1) and lambda = 3 with v = (1, 1)
        var a = new MatrixOperator([V(2, 1), V(1, 2)]);
        var system = a.EigenSystem();
        var v3 = system.Eigenvalues[1].Eigenvectors[0];                   // (1, 1)

        // chi = (lambda - r)(lambda^2 - 2) with r = 10^15 + 37: a_0 = 2r is too large for the divisor search,
        // r is recognised from its approximation, and lambda^2 - 2 is then solved in closed form
        Rational r = BigInteger.Pow(10, 15) + 37;
        var cubic = Polynomial.Of([2 * r, -2, -r, Rational.One]);
        var roots = FiniteSpectrum.Roots(cubic);                           // -sqrt2, sqrt2, r: r exact
        #endregion

        Assert.Equal(new Rational(3), system.Eigenvalues[1].Exact!.Value.A);
        Assert.Equal(new Rational(1), v3[0].Evaluate(EvaluationContext.Empty));
        Assert.Equal(new Rational(1), v3[1].Evaluate(EvaluationContext.Empty));
        Assert.Equal(3, roots.Length);
        var big = Assert.Single(roots, s => s.Value.Re == r);
        Assert.True(big.IsExact);
        var sqrt2 = RationalMath.Sqrt(2);
        Assert.Contains(roots, s => Rational.Abs(s.Value.Re - sqrt2) < Tight && s.ExactReal is not null);
        Assert.Contains(roots, s => Rational.Abs(s.Value.Re + sqrt2) < Tight);
    }

    [Fact]
    public void DegenerateIntegralOperator()
    {
        #region DegenerateIntegralOperator
        // (Tf)(x) = int_0^1 (1 + x y) f(y) dy has rank 2: eigenvalues of the moment matrix [[1, 1/2], [1/2, 1/3]]
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var t = new IntegralOperator(1 + x * y, 0, 1);

        var eigenvalues = t.Eigenvalues();                   // (4 -+ sqrt 13)/6
        Rational norm = t.OperatorNorm;                      // exact operator norm (4 + sqrt 13)/6
        Rational hs = t.HilbertSchmidtNorm;                  // sqrt(29/18), only an upper bound
        #endregion

        // eigenvalues of M: trace 4/3, determinant 1/3 - 1/4 = 1/12
        Assert.Equal(2, eigenvalues.Length);
        Assert.True(Rational.Abs(eigenvalues[0].Value.Re + eigenvalues[1].Value.Re - new Rational(4, 3)) < Tight);
        Assert.True(Rational.Abs(eigenvalues[0].Value.Re * eigenvalues[1].Value.Re - new Rational(1, 12)) < Tight);
        // T is self-adjoint, so ||T|| is the largest eigenvalue
        Assert.True(Rational.Abs(norm - (4 + RationalMath.Sqrt(13)) / 6) < Tight);
        // HS^2 = int int (1 + xy)^2 = 1 + 2/4 + 1/9 = 29/18 = sum of squared eigenvalues
        Assert.True(Rational.Abs(hs * hs - new Rational(29, 18)) < Tight);
        Assert.True(hs > norm);
    }

    [Fact]
    public void DifferentialOperatorOnPolynomials()
    {
        #region DifferentialOperatorOnPolynomials
        // d/dx on polynomials of degree <= 3 in the basis 1, x, x^2, x^3
        var d = new DifferentialOperator(1).OnPolynomials(3);
        var derivative = d.Apply(V(5, 0, 0, 1));             // x^3 + 5 -> 3x^2: (0, 0, 3, 0)
        var spectrum = d.Spectrum();                         // {0} with multiplicity 4 (nilpotent)
        Rational norm = d.OneNorm;                           // largest column sum: 3
        #endregion

        Assert.Equal(V(0, 0, 3, 0).ToArray(), derivative.ToArray());
        Assert.Equal(ComplexOf<Rational>.Zero, Assert.Single(spectrum).Value);
        Assert.Equal(4, spectrum[0].Multiplicity);
        Assert.Equal(new Rational(3), norm);
    }

    [Fact]
    public void CauchyIndex()
    {
        #region CauchyIndex
        // x_n = 2^{-n}, n = 0..6, in R^1 with the Euclidean norm (compared as squares, no roots)
        var space = new FiniteRealHilbertSpace(1);
        var seq = Enumerable.Range(0, 7).Select(n => ImmutableArray.Create(1.Over(1 << n))).ToList();
        int index = space.CauchyIndex(seq, 1.Over(10));   // 4: from n = 4 on all terms are closer than 1/10
        #endregion

        // 1/8 - 1/64 = 7/64 >= 1/10 but 1/16 - 1/64 = 3/64 < 1/10
        Assert.Equal(4, index);
        Assert.False(space.IsCauchySequence(seq, new Rational(1, 10)));
        Assert.True(space.IsCauchySequence(seq.Skip(4), new Rational(1, 10)));
    }
}
