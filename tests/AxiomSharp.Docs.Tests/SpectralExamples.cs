using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// Samples for docs/modules/linear-algebra.md (eigenvalues, Jordan form, matrix exponential, SVD, linear systems) and
/// docs/modules/core.md (polynomials of any degree).
/// </summary>
public class SpectralExamples
{
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));

    private static Expression C(int n) => n;
    private static Matrix M(int[,] a)
    {
        var e = new Expression[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < e.GetLength(0); i++)
        {
            for (int j = 0; j < e.GetLength(1); j++)
            {
                e[i, j] = C(a[i, j]);
            }
        }

        return new Matrix(e);
    }
    private static Rational Val(Expression e, EvaluationContext? ctx = null) => e.Evaluate(ctx ?? Ctx);

    [Fact]
    public void TracelessEigenvalues()
    {
        #region TracelessEigenvalues
        var a = new Matrix(new Expression[,] { { 0, Fn.Cosh(1) }, { 1, 0 } });
        var roots = a.Eigenvalues();                            // -sqrt(cosh(1)), sqrt(cosh(1))
        var turn = M(new[,] { { 0, -1 }, { 1, -1 } }).Eigenvalues();   // -1/2 - 1/2 * sqrt(3) * i, ...
        #endregion
        Assert.Equal(["-sqrt(cosh(1))", "sqrt(cosh(1))"], roots.Elements.Select(e => e.ToString()));
        Assert.Equal(["-1/2 - 1/2 * sqrt(3) * i", "-1/2 + 1/2 * sqrt(3) * i"], turn.Elements.Select(e => e.ToString()));
    }

    [Fact]
    public void ComplexEigenvalues()
    {
        #region ComplexEigenvalues
        // [[1,-2],[2,1]]: chi = lambda^2 - 2 lambda + 5, eigenvalues 1 - 2i and 1 + 2i (exact, in Q(i))
        EigenSystem sys = Spectral.Eigen(M(new[,] { { 1, -2 }, { 2, 1 } }));
        EigenvalueInfo first = sys.Eigenvalues[0];
        AlgebraicNumber lambda = first.Exact!.Value;                  // 1 - 2i
        ImmutableArray<AlgebraicNumber> v = first.ExactEigenvectors[0]; // (-i, 1)
        string latex = lambda.ToLatex();                             // "1 - 2\,i"
        int algebraic = first.AlgebraicMultiplicity;                 // 1
        int geometric = first.GeometricMultiplicity;                 // 1
        #endregion

        Assert.Equal(AlgebraicNumber.Gaussian(1, -2), lambda);
        Assert.Equal(new[] { -AlgebraicNumber.I, AlgebraicNumber.One }, v.ToArray());
        // A v = lambda v: first row 1*(-i) - 2*1 = -2 - i and (1 - 2i)(-i) = -i + 2i^2 = -2 - i
        Assert.Equal(lambda * v[0], v[0] - new Rational(2) * v[1]);
        Assert.Equal(@"1 - 2\,i", latex);
        Assert.Equal((1, 1), (algebraic, geometric));
    }

    [Fact]
    public void CubicEigenvalues()
    {
        #region CubicEigenvalues
        // companion matrix of lambda^3 - 2: chi is irreducible over Q, the eigenvalues lie in no field Q(sqrt d, i)
        EigenSystem sys = Spectral.Eigen(M(new[,] { { 0, 0, 2 }, { 1, 0, 0 }, { 0, 1, 0 } }));
        EigenvalueInfo real = sys.Eigenvalues.Single(e => e.IsReal);
        string value = real.Value.ToString();                         // Cardano's formula: cbrt(2)
        bool closed = real.IsClosedForm;                              // true
        NumberField k = real.Field!;                                  // Q[x]/(x^3 - 2), lambda = theta
        ImmutableArray<NumberFieldElement> v = real.FieldEigenvectors[0]; // exact over Q(theta): (theta^2, theta, 1) up to a factor
        Vector exact = real.ClosedFormEigenvectors[0];                // the same vector with theta = cbrt(2)
        #endregion

        Assert.True(closed);
        Assert.Equal("cbrt(2)", value);
        Assert.True(Rational.Abs(Val(real.Value) - RationalMath.Root(2, 3, 45)) < Tol);
        // A v = theta v over K: A = [[0,0,2],[1,0,0],[0,1,0]] maps (v0, v1, v2) to (2 v2, v0, v1)
        Assert.Equal(k.Generator * v[0], new Rational(2) * v[2]);
        Assert.Equal(k.Generator * v[1], v[0]);
        Assert.Equal(k.Generator * v[2], v[1]);
        var w = exact.Elements.Select(x => Val(x)).ToArray();
        var lambda = Val(real.Value);
        Assert.True(Rational.Abs(2 * w[2] - lambda * w[0]) < Tol && Rational.Abs(w[0] - lambda * w[1]) < Tol);
    }

    [Fact]
    public void MultiplicitiesAndDiagonalisation()
    {
        #region MultiplicitiesAndDiagonalisation
        // [[4,1],[2,3]]: chi = (lambda - 2)(lambda - 5), two distinct eigenvalues => diagonalisable
        var a = M(new[,] { { 4, 1 }, { 2, 3 } });
        Diagonalization d = Spectral.Diagonalize(a);   // A = P D P^-1, D = diag(2, 5)
        Matrix check = a * d.P - d.P * d.D;            // zero matrix

        // [[2,1],[0,2]]: lambda = 2 twice, but rank(A - 2I) = 1 => only one eigenvector
        EigenvalueInfo e = Spectral.Eigen(M(new[,] { { 2, 1 }, { 0, 2 } })).Eigenvalues[0];
        bool defective = e.IsDefective;               // algebraic 2 > geometric 1
        #endregion

        Assert.Equal(new Rational(2), Val(d.D[0, 0]));
        Assert.Equal(new Rational(5), Val(d.D[1, 1]));
        Assert.All(check.Elements.Cast<Expression>(), x => Assert.Equal(Rational.Zero, Val(x)));
        Assert.True(defective);
        Assert.Equal((2, 1), (e.AlgebraicMultiplicity, e.GeometricMultiplicity));
    }

    [Fact]
    public void SymmetricMatrices()
    {
        #region SymmetricMatrices
        var a = M(new[,] { { 2, 1, 1 }, { 1, 2, 1 }, { 1, 1, 2 } });
        OrthogonalDiagonalization od = Spectral.OrthogonalDiagonalize(a);   // eigenvalues 1, 1, 4
        Matrix identity = od.Q.Transpose() * od.Q;                          // Q is orthogonal

        DefinitenessResult def = Spectral.ClassifyDefiniteness(a);
        // leading minors 2, 3, 4 > 0 => positive definite (Sylvester)

        // principal axes of q = 5x^2 + 4xy + 2y^2: eigenvalues 1 and 6
        var x = Var.New();
        var y = Var.New();
        PrincipalAxisTransformation pa = Spectral.PrincipalAxes(5 * x * x + 4 * x * y + 2 * y * y, [x, y]);
        Expression normal = pa.NormalForm;                                  // y1^2 + 6 y2^2
        #endregion

        Assert.Equal(new Rational[] { 1, 1, 4 }, Enumerable.Range(0, 3).Select(i => Val(od.D[i, i])).ToArray());
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                Assert.True(Rational.Abs(Val(identity[i, j]) - (i == j ? 1 : 0)) < Tol);
            }
        }

        Assert.Equal(Definiteness.PositiveDefinite, def.Kind);
        Assert.Equal(new Rational[] { 2, 3, 4 }, def.LeadingMinors.ToArray());
        Assert.Equal(new Rational(1 * 4 + 6 * 9), normal.Evaluate(EvaluationContext.Empty.With("y1", 2).With("y2", 3)));
    }

    [Fact]
    public void JordanForm()
    {
        #region JordanForm
        // chi = (lambda - 1)(lambda - 2)(lambda - 4)^2 and rank(A - 4I) = 3: one block J_2(4)
        var a = M(new[,] { { 5, 4, 2, 1 }, { 0, 1, -1, -1 }, { -1, -1, 3, 0 }, { 1, 1, -1, 2 } });
        JordanDecomposition jd = Spectral.Jordan(a);
        int[] sizes = [.. jd.Blocks.Select(b => b.Size)];   // [1, 1, 2]
        Matrix check = a * jd.P - jd.P * jd.J;              // zero: A P = P J
        #endregion

        Assert.Equal(new[] { 1, 1, 2 }, sizes);
        Assert.All(check.Elements.Cast<Expression>(), x => Assert.Equal(Rational.Zero, Val(x)));
        Assert.Equal(new Rational(4), Val(jd.J[2, 2]));
        Assert.Equal(new Rational(1), Val(jd.J[2, 3]));
    }

    [Fact]
    public void JordanNumberField()
    {
        #region JordanNumberField
        // companion matrix of (x^3 - 3x + 1)^2 = x^6 - 6x^4 + 2x^3 + 9x^2 - 6x + 1: the cubic is irreducible over Q
        // (its three real roots 2cos(2 pi k/9)-type values have no closed form in square roots), each root is a double
        // eigenvalue with a single eigenvector
        var a = M(new[,]
        {
            { 0, 0, 0, 0, 0, -1 }, { 1, 0, 0, 0, 0, 6 }, { 0, 1, 0, 0, 0, -9 },
            { 0, 0, 1, 0, 0, -2 }, { 0, 0, 0, 1, 0, 6 }, { 0, 0, 0, 0, 1, 0 },
        });
        JordanDecomposition jd = Spectral.Jordan(a);         // ranks and chains exact over Q(theta), theta^3 = 3 theta - 1
        int[] sizes = [.. jd.Blocks.Select(b => b.Size)];  // [2, 2, 2]: exact block sizes
        bool exact = jd.IsExact;                            // false: eigenvalues and chains are rounded to 30 digits
        Matrix residual = a * jd.P - jd.P * jd.J;           // A P - P J: of the order of the rounding
        #endregion

        Assert.Equal(new[] { 2, 2, 2 }, sizes);
        Assert.False(exact);
        Assert.All(residual.Elements.Cast<Expression>(), x => Assert.True(Rational.Abs(Val(x)) < new Rational(1, BigInteger.Pow(10, 20))));
    }

    [Fact]
    public void MatrixExponential()
    {
        #region MatrixExponential
        var t = Expression.Variable("t");
        // x'' + 2x' + 2x = 0 as a system x1' = x2, x2' = -2 x1 - 2 x2; eigenvalues -1 +- i
        var a = M(new[,] { { 0, 1 }, { -2, -2 } });
        Matrix e = MatrixFunctions.Exp(a, t);             // entries e^{-t}(cos t + sin t), e^{-t} sin t, ...
        Vector x = MatrixFunctions.SolveLinearOde(a, new Vector(C(1), C(0)), t);
        // x1(t) = e^{-t}(cos t + sin t)
        #endregion

        foreach (var tv in new[] { new Rational(1, 2), new Rational(2) })
        {
            var ctx = Ctx.With("t", tv);
            var (s, c) = RationalMath.SinCos(tv, 40);
            var em = RationalMath.Exp(-tv, 40);
            Assert.True(Rational.Abs(Val(x[0], ctx) - em * (c + s)) < Tol);
            Assert.True(Rational.Abs(Val(e[0, 1], ctx) - em * s) < Tol);           // x2(0) = 1 gives x1 = e^{-t} sin t
            Assert.True(Rational.Abs(Val(x[1], ctx) + 2 * em * s) < Tol);          // x2 = x1' = -2 e^{-t} sin t
        }
    }

    [Fact]
    public void SingularValuesAndPseudoInverse()
    {
        #region SingularValuesAndPseudoInverse
        // 2x3 matrix: A A^T = [[17,8],[8,17]] has eigenvalues 25, 9 => singular values 5, 3
        var a = M(new[,] { { 3, 2, 2 }, { 2, 3, -2 } });
        var svd = Decompositions.SingularValueDecomposition(a);   // U 2x2, Sigma 2x3, V 3x3
        Expression sigma1 = svd.Sigma[0, 0];                      // 5

        // rank-deficient matrix: exact Moore-Penrose pseudo-inverse
        Matrix pinv = Decompositions.PseudoInverse(M(new[,] { { 1, 2 }, { 2, 4 } }));   // A / 25
        // least squares line through (0,1), (1,3), (2,4): y = 7/6 + 3/2 x
        Vector fit = LinearSystems.LeastSquares(M(new[,] { { 1, 0 }, { 1, 1 }, { 1, 2 } }), new Vector(C(1), C(3), C(4)));
        #endregion

        Assert.Equal(new Rational(5), Val(sigma1));
        Assert.Equal(new Rational(3), Val(svd.Sigma[1, 1]));
        Assert.Equal((2, 3, 3), (svd.Sigma.Rows, svd.Sigma.Columns, svd.V.Rows));
        Assert.Equal(new Rational(4, 25), Val(pinv[1, 1]));
        Assert.Equal(new Rational(7, 6), Val(fit[0]));
        Assert.Equal(new Rational(3, 2), Val(fit[1]));
    }

    [Fact]
    public void GeneralSolutionAndCramer()
    {
        #region GeneralSolutionAndCramer
        // x + y + z = 6, x - y = 0: rank A = rank (A|b) = 2 < 3 unknowns => one free parameter
        var s = LinearSystems.Solve(M(new[,] { { 1, 1, 1 }, { 1, -1, 0 } }), new Vector(C(6), C(0)));
        var t = Var.New();
        Vector general = s.GeneralSolution(t)!;     // (3 - t/2, 3 - t/2, t)
        (int rank, int augmented) = (s.Rank, s.AugmentedRank);

        // Cramer: 2x + y = 5, x - y = 1 => D = -3, D1 = -6, D2 = -3
        Vector cramer = LinearSystems.Cramer(M(new[,] { { 2, 1 }, { 1, -1 } }), new Vector(C(5), C(1)));
        #endregion

        var ctx = EvaluationContext.Empty.With("t", 4);
        Assert.Equal(new Rational[] { 1, 1, 4 }, general.Elements.Select(e => e.Evaluate(ctx)).ToArray());
        Assert.Equal((2, 2), (rank, augmented));
        Assert.Equal(new Rational[] { 2, 1 }, cramer.Elements.Select(e => Val(e)).ToArray());
    }

    [Fact]
    public void CharacteristicPolynomialInOwnVariable()
    {
        #region CharacteristicPolynomialInOwnVariable
        var t = Var.New();
        var a = M(new[,] { { 2, 1 }, { 1, 2 } });
        Expression chi = a.CharacteristicPolynomial(t);          // t^2 - 4t + 3, in the variable t itself
        Expression zero = (chi - (t - 1) * (t - 3)).Expand().Simplify();
        #endregion

        Assert.Equal("0", zero.ToString());
        Assert.Contains(t, chi.GetSymbols().Select(s => new VariableExpression(s)));
    }

    [Fact]
    public void PolynomialFactorisation()
    {
        #region PolynomialFactorisation
        var x = Expression.Variable("x");
        // x^6 - 1 = (x - 1)(x + 1)(x^2 - x + 1)(x^2 + x + 1)
        Factored<Polynomial<Rational>, Rational> f = PolynomialRoots.Factor(Expression.Pow(x, C(6)) - 1, "x");
        Expression product = f.ToExpression(x);
        bool proven = f.IsComplete;                       // every factor proven irreducible

        // x^4 + 4 has no rational root but splits: (x^2 - 2x + 2)(x^2 + 2x + 2)
        Factored<Polynomial<Rational>, Rational> g = PolynomialRoots.Factor(Expression.Pow(x, C(4)) + 4, "x");
        #endregion

        Assert.Equal(4, f.Factors.Count);
        Assert.True(proven);
        foreach (var v in new[] { 2, 3, -5 })
        {
            Assert.Equal(new Rational(BigInteger.Pow(v, 6) - 1), product.Evaluate(EvaluationContext.Empty.With("x", v)));
        }

        Assert.Equal(new[] { 2, 2 }, g.Factors.Select(h => h.Degree).ToArray());
    }

    [Fact]
    public void RootsWithErrorBounds()
    {
        #region RootsWithErrorBounds
        var x = Expression.Variable("x");
        // x^5 - x - 1 is irreducible: no formula, so the five roots are approximated with a guaranteed bound
        var ctx = EvaluationContext.Empty.WithDigits(30);
        ImmutableArray<PolynomialRoot> roots = PolynomialRoots.Roots(Expression.Pow(x, C(5)) - x - 1, "x", ctx);
        PolynomialRoot real = roots.Single(r => r.IsReal);   // 1.16730397826141868425604589985...
        Rational bound = real.ErrorBound;                     // <= 10^-30: the root lies in [Real - bound, Real + bound]

        // roots in a field Q(sqrt d, i) stay exact: x^4 + 1 -> (+-1 +- i) sqrt2 / 2
        ImmutableArray<PolynomialRoot> exact = PolynomialRoots.Roots(Expression.Pow(x, C(4)) + 1, "x");
        #endregion

        Assert.Equal(5, roots.Length);
        Assert.Equal(4, roots.Count(r => !r.IsReal));
        Assert.True(bound <= new Rational(1, BigInteger.Pow(10, 30)));
        // sign change of p around the disk proves the enclosure independently
        Rational P(Rational v) => v * v * v * v * v - v - 1;
        Assert.True(P(real.Real - bound - Tol).IsNegative && P(real.Real + bound + Tol).IsPositive);
        Assert.All(exact, r => Assert.True(r.IsExact));
        Assert.Contains(exact, r => r.Exact == new AlgebraicNumber(0, new Rational(1, 2), 0, new Rational(1, 2), 2));
    }
}
