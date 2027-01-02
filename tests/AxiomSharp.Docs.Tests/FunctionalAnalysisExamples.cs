using System.Collections.Immutable;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/functional-analysis.md (norms, inner products, operators).</summary>
public class FunctionalAnalysisExamples
{
    [Fact]
    public void AffineBounds()
    {
        #region AffineBounds
        var x = Var.New();

        var u = AffineForm.From(0, 10);
        var zero = u - u;                       // exactly 0: one symbol
        var product = (u * (10 - u)).ToInterval();   // [0, 25]

        var bounds = AffineArithmetic.Bound(x * (10 - x), x.Over(0, 10));
        // bounds.Interval is [0, 100], bounds.Bound is [0, 25], the true range
        #endregion

        Assert.Equal(AffineForm.Constant(0), zero);
        Assert.Equal(new RationalInterval(0, 25), product);
        Assert.Equal(new RationalInterval(0, 100), bounds.Interval);
        Assert.Equal(new RationalInterval(0, 25), bounds.Bound);
    }

    private static ImmutableArray<Rational> V(params int[] c) =>
        [.. c.Select(x => new Rational(x))];

    [Fact]
    public void ExactNorms()
    {
        #region ExactNorms
        var x = V(3, -4, 12);

        Rational l1 = new PNorm(Rational.One).Compute(x);   // |3| + |-4| + |12| = 19
        Rational max = new MaximumNorm().Compute(x);        // max |x_i| = 12
        #endregion

        Assert.Equal(new Rational(19), l1);
        Assert.Equal(new Rational(12), max);
    }

    [Fact]
    public void BanachDistance()
    {
        #region BanachDistance
        // R^3 with the maximum norm: d(x, y) = ||x - y||_inf
        var space = new FiniteRealBanachSpace(3, new MaximumNorm());
        var x = V(1, 2, 3);
        var y = V(4, 0, 3);

        Rational d = space.Distance(x, y);                       // max(3, 2, 0) = 3
        var e2 = space.StandardBasisVector(1);                   // 1 in position 1
        bool cauchy = space.IsCauchySequence([x, x, x], 1.Over(10)); // constant sequence
        #endregion

        Assert.Equal(new Rational(3), d);
        Assert.Equal(Rational.One, e2[1]);
        Assert.True(cauchy);
    }

    [Fact]
    public void InnerProductAndProjection()
    {
        #region InnerProductAndProjection
        var hilbert = new FiniteRealHilbertSpace(3);
        var u = V(1, 2, 3);
        var v = V(1, 1, 0);

        Rational uv = hilbert.InnerProduct.Compute(u, v);   // 1*1 + 2*1 + 3*0 = 3
        var p = hilbert.Project(u, v);                      // (3/2) * (1, 1, 0)
        var rest = hilbert.Add(u, hilbert.Scale(Rational.NegativeOne, p));
        Rational orth = hilbert.InnerProduct.Compute(rest, v);  // 0: u - proj is orthogonal to v
        #endregion

        Assert.Equal(new Rational(3), uv);
        Assert.Equal(new[] { new Rational(3, 2), new Rational(3, 2), Rational.Zero }, p.ToArray());
        Assert.Equal(Rational.Zero, orth);
    }

    [Fact]
    public void Functionals()
    {
        #region Functionals
        var x = V(2, 5, -1);

        var e2 = new CoordinateFunctional(1);                 // x -> x_2
        Rational second = e2.Apply(x);                        // 5

        // Riesz: f(x) = <x, a> with a = (1, 2, 3); norm of f given by the supplied norm
        var a = V(1, 2, 3);
        var riesz = new RieszFunctional(a, new EuclideanInnerProduct(), new MaximumNorm());
        Rational fx = riesz.Apply(x);                         // 2 + 10 - 3 = 9
        #endregion

        Assert.Equal(new Rational(5), second);
        Assert.Equal(Rational.One, e2.OperatorNorm);
        Assert.Equal(new Rational(9), fx);
    }

    [Fact]
    public void MatrixOperators()
    {
        #region MatrixOperators
        ImmutableArray<ImmutableArray<Rational>> m =
        [
            V(2, 1),
            V(0, 3),
        ];
        var t = new MatrixOperator(m);

        var y = t.Apply(V(1, 1));              // (3, 3)
        Rational det = t.Determinant();        // 2*3 - 1*0 = 6

        // Composition (S o T)(x) = S(T(x)); ||S o T|| is bounded by ||S|| ||T|| (product used here)
        var twice = LinearOperator<ImmutableArray<Rational>, ImmutableArray<Rational>>.Compose(t, t);
        var z = twice.Apply(V(1, 0));          // T(T(1, 0)) = T(2, 0) = (4, 0)
        #endregion

        Assert.Equal(V(3, 3).ToArray(), y.ToArray());
        Assert.Equal(new Rational(6), det);
        Assert.Equal(V(4, 0).ToArray(), z.ToArray());
    }

    [Fact]
    public void DifferentialOperatorOnExpressions()
    {
        #region DifferentialOperatorOnExpressions
        // D^2 = d^2/dx^2 applied to a symbolic expression
        var x = Expression.Variable("x");
        var d2 = new DifferentialOperator(order: 2);
        Expression f = x * x * x;                                  // x^3
        Expression result = d2.Apply(f);                           // 6x (symbolic)

        Rational at2 = result.Evaluate(("x", 2));
        #endregion

        Assert.Equal(new Rational(12), at2);
    }

    [Fact]
    public void EuclideanNormIsExactWhenRational()
    {
        #region EuclideanNormExample
        // ||x||_2 = sqrt(sum x_i^2): exact if the sum is a rational square, accurate to 30 digits otherwise
        Rational five = new EuclideanNorm().Compute(V(3, 4));        // 5
        Rational root2 = new EuclideanNorm().Compute(V(1, 1));       // 1.41421356...
        #endregion

        Assert.Equal(new Rational(5), five);
        Assert.True(Rational.Abs(root2 * root2 - 2) < new Rational(1, 1_000_000_000_000));
        Assert.Equal(new Rational(25), new EuclideanInnerProduct().Compute(V(3, 4), V(3, 4)));
    }

    [Fact]
    public void ZeroVectorIsZero()
    {
        #region ZeroVectorExample
        var space = new FiniteRealBanachSpace(2, new MaximumNorm());
        Rational entry = space.Zero[0];                       // 0
        Rational other = space.StandardBasisVector(1)[0];     // 0
        #endregion

        Assert.Equal(Rational.Zero, entry);
        Assert.Equal(Rational.Zero, other);
    }

    [Fact]
    public void OperatorsAndGramSchmidt()
    {
        #region OperatorExamples
        var d = new DifferentialOperator(1);
        bool bounded = d.IsBounded;                           // false: differentiation is unbounded

        var hilbert = new FiniteRealHilbertSpace(2);
        var orthogonal = hilbert.GramSchmidtOrthogonal([V(1, 1), V(1, 0)]);   // (1,1), (1/2,-1/2): exact
        var orthonormal = hilbert.GramSchmidt([V(3, 4), V(1, 0)]);            // (3/5,4/5), (4/5,-3/5)

        var op = new MatrixOperator(ImmutableArray.Create(V(3, 0), V(0, 4)));
        Rational spectral = op.OperatorNorm;                  // 4 (the Frobenius norm would be 5)
        #endregion

        Assert.False(bounded);
        Assert.Throws<NotSupportedException>(() => d.OperatorNorm);
        Assert.Equal(new Rational[] { new(1, 2), new(-1, 2) }, orthogonal[1].ToArray());
        Assert.Equal(new Rational[] { new(4, 5), new(-3, 5) }, orthonormal[1].ToArray());
        Assert.Equal(new Rational(4), spectral);
        Assert.Equal(new Rational(5), op.FrobeniusNorm);
    }
    [Fact]
    public void CertifiedIntegralSpectrum()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        #region CertifiedIntegralSpectrum
        // min(x, y) on [0, 1]: eigenvalues 1/((k - 1/2)^2 pi^2) = 0.4053, 0.0450, 0.0162, ...
        var min = new IntegralOperator((x + y - Expression.Abs(x - y)) / 2, 0, 1);
        SpectralEnclosure s = min.CertifiedSpectrum(degree: 10);   // L2 projection, exact error bound
        RationalInterval first = s.Eigenvalues[0];                  // [0.40271, 0.40796] contains 4/pi^2
        Rational eps = s.ErrorBound;                                // ||K - K_10||_HS < 0.0026

        // e^{xy} on [0, 1]: Taylor polynomial with interval remainder
        var exp = new IntegralOperator(Expression.Exp(x * y), 0, 1).CertifiedSpectrum(degree: 16);
        RationalInterval norm = exp.OperatorNorm;                   // 1.3530301 < ||T|| < 1.3530302
        #endregion

        var pi = RationalMath.Pi(40);
        Assert.True(first.Contains(4 / (pi * pi)));
        Assert.True(eps < new Rational(26, 10_000));
        Assert.True(s.Eigenvalues.Length >= 3);
        Assert.True(norm.Lower > new Rational(13530301, 10_000_000) && norm.Upper < new Rational(13530302, 10_000_000));
    }

    [Fact]
    public void HermitianSpectralTheorem()
    {
        #region HermitianSpectralTheorem
        ComplexOf<Rational> Z(int re, int im = 0) => new(re, im);
        var h = new ComplexHilbertSpace(2);
        ComplexOf<Rational> ip = h.InnerProduct([Z(1, 1), Z(2)], [Z(0, 1), Z(1, -1)]);   // (1+i)(-i) + 2(1+i) = 3 + i

        // A = [[2, i], [-i, 2]] is Hermitian (A* = A) with eigenvalues 1 and 3
        var a = new ComplexMatrixOperator(new[,] { { Z(2), Z(0, 1) }, { Z(0, -1), Z(2) } });
        bool hermitian = a.IsHermitian;                                       // true
        HermitianSpectralDecomposition s = a.SpectralDecomposition();
        HermitianEigenvalue three = s.Eigenvalues[1];                         // lambda = 3
        var p = three.Projection;                                             // P_3 = (1/2)[[1, i], [-i, 1]]
        var back = s.Reconstruct();                                           // 1 P_1 + 3 P_3 = A (exact)
        #endregion

        Assert.Equal(Z(3, 1), ip);
        Assert.True(hermitian);
        Assert.Equal(new Rational(3), three.Approximation);
        Assert.Equal(AlgebraicNumber.Gaussian(0, new Rational(1, 2)), p[0][1]);
        Assert.Equal(new[] { Z(2), Z(0, 1), Z(0, -1), Z(2) }, back.SelectMany(r => r).ToArray());
    }

    [Fact]
    public void NormalSpectralTheoremExample()
    {
        ComplexOf<Rational> Z(int re, int im = 0) => new(re, im);
        #region NormalSpectralTheorem
        // rotation by 90 degrees: normal (A A* = A* A = I) but not Hermitian, eigenvalues -i and i
        var a = new ComplexMatrixOperator(new[,] { { Z(0), Z(-1) }, { Z(1), Z(0) } });
        var s = a.NormalSpectralDecomposition();
        var lambda = s.Eigenvalues[1].Exact;                 // i
        var v = s.Eigenvalues[1].Eigenvectors[0];            // (1/2, -i/2): A v = i v
        var p = s.Eigenvalues[1].Projection;                 // 1/2 [[1, i], [-i, 1]]
        var back = s.Reconstruct(1);                         // sum of lambda P_lambda = A, exactly
        #endregion

        Assert.Equal(AlgebraicNumber.I, lambda);
        Assert.True((v[1] - AlgebraicNumber.Gaussian(0, new Rational(-1, 2))).IsZero);
        Assert.True((p[0][1] - AlgebraicNumber.Gaussian(0, new Rational(1, 2))).IsZero);
        Assert.Equal(new[] { Z(0), Z(-1), Z(1), Z(0) }, back.SelectMany(r => r).ToArray());
    }

    [Fact]
    public void ComplexFunctionSpaceExample()
    {
        #region ComplexFunctionSpace
        var x = Expression.Variable("x");
        // L^2(-pi, pi) of complex functions, <f, g> = int f conj(g) dx
        var h = new ComplexFunctionHilbertSpace("x", -Expression.Pi, Expression.Pi);
        var e1 = ComplexFunction.Exponential(1, x);                          // e^{ix} = cos x + i sin x
        Rational norm2 = h.NormSquared(e1);                                   // 2 pi
        var c = h.FourierCoefficients(ComplexFunction.FromReal(x), [e1]);     // c_1 = -i for f(x) = x

        // improper inner product with the weight e^{-x} on [0, infinity): <x, x> = int x^2 e^{-x} dx = 2
        var laguerre = new ExpressionInnerProduct("x", 0, ExpressionInnerProduct.PositiveInfinity, Expression.Exp(-x));
        Rational xx = laguerre.Compute(x, x);
        #endregion

        Assert.True(Rational.Abs(norm2 - 2 * RationalMath.Pi()) < new Rational(1, BigInteger.Pow(10, 25)));
        Assert.True(Rational.Abs(c[0].Im + 1) < new Rational(1, BigInteger.Pow(10, 25)));
        Assert.True(Rational.Abs(c[0].Re) < new Rational(1, BigInteger.Pow(10, 25)));
        Assert.Equal(new Rational(2), xx);
    }
}
