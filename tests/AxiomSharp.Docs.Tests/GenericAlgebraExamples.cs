using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.LinearAlgebra;
// System.Numerics.Vector<T> is imported globally in this project, so the generic vector gets an alias here
using RVector = AxiomSharp.LinearAlgebra.Vector<AxiomSharp.Core.NumberSystems.Rational>;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the generic algebra section of docs/modules/core.md and the generic matrix section of docs/modules/linear-algebra.md.</summary>
public class GenericAlgebraExamples
{
    [Fact]
    public void GcdAndModularInverse()
    {
        #region GcdAndModularInverse
        // Explicit form: name the witness (here the integers' Euclidean domain)
        long g = Euclid.Gcd<long, IntegerEuclid<long>>(240, 46);

        // Short form: the witness is inferred for every signed integer type
        Assert.Equal(g, Euclid.Gcd(240L, 46L));
        Assert.Equal(2, Euclid.Gcd(240, 46));
        var (gcd, x, y) = Euclid.ExtendedGcd(240, 46);   // 240 x + 46 y = 2
        Assert.Equal((2, -9, 47), (gcd, x, y));
        Assert.Equal(5, Euclid.ModInverse(3, 7));        // 3 * 5 = 15 = 1 (mod 7)

        const long p = (1L << 61) - 1;                   // a Mersenne prime; p² does not fit long
        Assert.Equal(1, Euclid.ModPow(3, p - 1, p));     // Fermat's little theorem
        Assert.Equal(445, Euclid.ModPow(4, 13, 497));

        // Polynomials over a field work the same way, here over GF(7): x^2 - 1 and x^2 + 3x + 2 share x + 1
        var t = Polynomial.XOver(WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance);
        var common = Euclid.Gcd(t * t - (GF<P7>)1, t * t + (GF<P7>)3 * t + (GF<P7>)2);
        Assert.Equal(t + (GF<P7>)1, common);
        #endregion
    }

    [Fact]
    public void PrimeFieldElements()
    {
        #region PrimeFieldElements
        // Explicit form: construct and compute
        GF<P7> a = new(3), b = new(5);
        Assert.Equal(new GF<P7>(1), a * b);              // 15 = 1 (mod 7)

        // Short form: integers convert implicitly (reduced mod 7), / is exact division
        GF<P7> c = 3;
        Assert.Equal<GF<P7>>(5, 1 / c);                  // 3 * 5 = 1
        Assert.Equal<GF<P7>>(1, c.Pow(6));               // Fermat
        Assert.Equal(7, GF<P7>.Modulus);
        #endregion
    }

    [Fact]
    public void FieldWitnessesByHand()
    {
        #region FieldWitnessesByHand
        // Explicit form: a generic algorithm names the witness of the type
        double viaWitness = FieldMath.Horner<double, ApproxField<double>>([1, 2, 3], 2);   // 1 + 2*2 + 3*4

        // Short form: types that are their own field need no witness
        Assert.Equal(viaWitness, FieldMath.Horner<double>([1, 2, 3], 2));
        Assert.Equal(17.0, viaWitness);
        Assert.False(ApproxField<double>.IsExact);       // double is an approximate field, documented as such
        #endregion
    }

    [Fact]
    public void GenericMatrixRingAndField()
    {
        #region GenericMatrixRingAndField
        // Explicit form: construct from rows, call the named members
        var a = Matrix<Rational>.FromRows([1, 2], [3, 4]);
        Assert.Equal(-2, a.Determinant());
        Assert.Equal(Matrix<Rational>.Identity(2), a.Multiply(a.Inverse()));

        // Short form: collection literal, operators and fluent members; exact for Rational, GF(p), Integer ...
        Matrix<Rational> m = [[1, 2], [3, 4]];
        Assert.Equal(-2, m.Det);
        Assert.Equal(Matrix<Rational>.Identity(2), m * m.Inverse());
        Assert.Equal(2, m.Rank);
        Assert.Equal(Matrix<Rational>.Identity(2), m.Rref());
        Assert.Equal(m * m * m, m.Pow(3));

        // The same code over a prime field (determinant -2 = 5 mod 7) and over double
        Matrix<GF<P7>> f = [[1, 2], [3, 4]];
        Assert.Equal<GF<P7>>(5, f.Det);
        Matrix<double> d = [[2, 1], [1, 3]];
        Assert.Equal(5.0, d.Det, 12);

        // Integer matrices: fraction-free (Bareiss) determinant, no overflow with Integer
        Matrix<Integer> fib = [[1, 1], [1, 0]];
        Assert.Equal(Integer.Parse("354224848179261915075"), fib.Pow(100)[0, 1]);   // Fibonacci number F(100)
        #endregion
    }

    [Fact]
    public void GenericLinearSystems()
    {
        #region GenericLinearSystems
        // Explicit form: the witness is named
        Matrix<Rational> a = [[1, 1], [1, -1]];
        var sol = a.Solve<ElementField<Rational>>([3, 1]);   // x + y = 3, x - y = 1

        // Short form: the witness is found from the element type
        Assert.Equal(sol.Solution, a.Solve([3, 1]).Solution);
        Assert.Equal<RVector>([2, 1], sol.Solution);

        // Under-determined: a particular solution plus a null-space basis
        Matrix<Rational> under = [[1, 1]];
        var s = under.Solve([2]);
        Assert.Equal<RVector>([2, 0], s.Particular!);
        Assert.Equal<RVector>([-1, 1], Assert.Single(s.NullSpace));
        Assert.False(under.Solve([2]).IsUnique);
        Assert.False(((Matrix<Rational>)[[1, 1], [2, 2]]).Solve([1, 3]).IsConsistent);   // inconsistent
        #endregion
    }

    [Fact]
    public void EigenvaluesOutsideTheRationals()
    {
        #region NonRationalEigenvalues
        Matrix<Rational> a = [[1, 1], [1, 0]];                 // l^2 - l - 1: no rational eigenvalue
        var eigen = a.Eigen();
        Assert.Empty(eigen.Eigenspaces);

        var golden = eigen.NonRationalEigenvalues()[1];        // (1 + sqrt 5)/2, exact
        var phi = golden.Exact!.Value;
        Assert.Equal(phi + 1, phi * phi);
        var v = golden.ExactEigenvectors[0];
        Assert.Equal(phi * v[0], v[0] + v[1]);                 // first row of A v = l v
        Assert.True(eigen.IsDiagonalizableOverComplex());
        #endregion
    }

    [Fact]
    public void GenericDecompositionsAndEigen()
    {
        #region GenericDecompositions
        Matrix<Rational> a = [[2, 1, 1], [4, 3, 3], [8, 7, 9]];

        // LU: P A = L U with partial pivoting (explicit witness form first, then the short form)
        var lu = a.LU<ElementField<Rational>>();
        Assert.Equal(lu, a.LU());
        Assert.Equal(lu.P * a, lu.L * lu.U);
        Assert.Equal<Rational>(4, lu.Sign * lu.U[0, 0] * lu.U[1, 1] * lu.U[2, 2]);   // det

        // QR over Q needs no square roots: orthogonal (not normalised) columns, unit upper triangular R
        var qr = a.QR();
        Assert.Equal(a, qr.Q * qr.R);
        Assert.True((qr.Q.T * qr.Q)[0, 1].IsZero);

        // characteristic polynomial (a Polynomial<Rational>, division-free) and rational eigen-system
        Matrix<Rational> b = [[2, 1], [1, 2]];
        Assert.Equal(Polynomial.Of(3, -4, 1), b.CharacteristicPolynomial());   // l^2 - 4 l + 3
        var eigen = b.Eigen();
        Assert.Equal<Rational[]>([1, 3], [.. eigen.Values]);
        Assert.Equal<RVector>([1, 1], eigen.Eigenspaces[1].Eigenvectors[0]);

        // floating point: Householder QR and Jacobi eigenvalues of a symmetric matrix
        Matrix<double> s = [[2, 1], [1, 2]];
        Assert.Equal(1.0, s.SymmetricEigen().Values[0], 1e-12);
        Assert.Equal(1.0, (s.QR().Q.T * s.QR().Q)[0, 0], 1e-12);

        // any square matrix: QR algorithm; a rotation by 90 degrees has the eigenvalues -i and i
        Matrix<double> rotation = [[0, -1], [1, 0]];
        Assert.Equal(1.0, rotation.Eigen().Values[1].Imaginary, 1e-12);
        Assert.Equal(rotation.T, rotation.Pow(-1));
        #endregion
    }

    [Fact]
    public void GenericCholeskyAndSvd()
    {
        #region GenericCholeskySvd
        // exact L D L^T of a symmetric rational matrix: no square roots
        Matrix<Rational> a = [[4, 12, -16], [12, 37, -43], [-16, -43, 98]];
        var ldlt = a.Ldlt();
        Assert.Equal<Rational[]>([4, 1, 9], [.. ldlt.D]);
        Assert.True(ldlt.IsPositiveDefinite);                        // short form: a.IsPositiveDefinite
        Assert.Equal(a, ldlt.L * ldlt.DiagonalMatrix * ldlt.L.T);

        // indefinite: 2xy + z^2 has two positive and one negative square
        Matrix<Rational> form = [[0, 1, 0], [1, 0, 0], [0, 0, 1]];
        Assert.Equal((2, 1, 0), form.Ldlt().Inertia);

        // exact Cholesky A = L L^T: square roots stay symbolic, here the last entry is sqrt 2
        Matrix<Rational> b = [[4, 2], [2, 3]];
        var exact = b.Cholesky();
        Assert.Equal(Expression.Sqrt(Expression.Constant(new Rational(2))), exact[1, 1]);

        // numeric Cholesky A = L L^T (throws for a matrix that is not positive definite)
        Matrix<double> s = [[4, 12, -16], [12, 37, -43], [-16, -43, 98]];
        var l = s.Cholesky();
        Assert.Equal(3.0, l[2, 2], 1e-12);

        // thin SVD A = U S V^T, singular values descending; shortcuts for the values and the condition number
        Matrix<double> m = [[3, 0], [4, 5]];
        var svd = m.SVD();
        Assert.Equal(3 * Math.Sqrt(5), svd.S[0], 1e-12);
        Assert.Equal(svd.S[0], m.SingularValues()[0]);
        Assert.Equal(3.0, m.ConditionNumber(), 1e-12);
        Assert.Equal(2, svd.Rank());

        // exactly: the squared singular values are the rational eigenvalues of A^T A
        Matrix<Rational> r = [[3, 0], [4, 5]];
        Assert.Equal<Rational[]>([5, 45], [.. r.SquaredSingularValues().Values]);
        #endregion
    }

    [Fact]
    public void LazyPowerSeries()
    {
        #region LazyPowerSeries
        var x = PowerSeries.X;
        var exp = x.Exp();                                   // 1 + x + 1/2 x^2 + 1/6 x^3 + ...
        var fibonacci = 1 / (1 - x - x * x);                 // coefficients 1, 1, 2, 3, 5, 8, ...
        var catalan = PowerSeries.Fix(c => 1 + x * c * c);   // C = 1 + x C^2: 1, 1, 2, 5, 14, 42, ...
        var log = (1 + x).Log();                             // x - 1/2 x^2 + 1/3 x^3 - ...
        var root = (1 + x).Sqrt();                           // 1 + 1/2 x - 1/8 x^2 + ...
        Rational f30 = fibonacci[30];                        // only the coefficients up to 30 are computed
        #endregion
        Assert.Equal(new Rational(1, 120), exp[5]);
        Assert.Equal<Rational[]>([1, 1, 2, 3, 5, 8], [.. fibonacci.Coefficients.Terms(6)]);
        Assert.Equal<Rational[]>([1, 1, 2, 5, 14, 42], [.. catalan.Coefficients.Terms(6)]);
        Assert.Equal(new Rational(-1, 4), log[4]);
        Assert.Equal(new Rational(-1, 8), root[2]);
        Assert.Equal(1346269, f30);
        Assert.Equal<Rational[]>([1, 1, 0, 0, 0], [.. log.Exp().Coefficients.Terms(5)]);   // exp(log(1+x)) = 1 + x
        Assert.Equal(PowerSeries.Of(1, 1).Truncate(4), (root * root).Truncate(4));
        Assert.Equal("1 + x + (1/2)x^2 + (1/6)x^3 + (1/24)x^4 + (1/120)x^5 + O(x^6)", exp.ToString());
        Assert.StartsWith("x - (1/2)x^2 + (1/3)x^3", log.ToString());
    }

    [Fact]
    public void RetractionDownTheTower()
    {
        #region RetractionDownTheTower
        var x = Expression.Variable("x");
        Expression sum = 2 + Expression.Constant(new Rational(1, 2)) * 4;
        Rational value = sum.Retract();                       // 4: simplified, then read off
        BigInteger four = value.Retract();                    // 4 ∈ Q → 4 ∈ Z
        bool symbolic = (x + 1).TryRetract(out Rational _);   // false: has a variable
        bool half = new Rational(1, 2).TryRetract(out BigInteger _);   // false: not an integer
        Rational a = AlgebraicNumber.Make(3, 0, 0, 0, 2).Retract();     // 3 + 0√2 → 3
        Rational c = Polynomial.Of(7).Retract();               // constant polynomial → 7
        #endregion
        Assert.Equal(4, value);
        Assert.Equal(new BigInteger(4), four);
        Assert.False(symbolic);
        Assert.False(half);
        Assert.Equal(3, a);
        Assert.Equal(7, c);
        Assert.Throws<InvalidCastException>(() => Polynomial.Of(1, 1).Retract());
        Assert.Throws<InvalidCastException>(() => (x * 2).Retract());
        Assert.Throws<InvalidCastException>(() => AlgebraicNumber.Make(0, 1, 0, 0, 2).Retract());
    }

    [Fact]
    public void MultivariateOverAnyRing()
    {
        #region MultivariateOverAnyRing
        var f7 = WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance;
        var ring = new MultivariatePolynomialRing<GF<P7>>(f7, "x", "y");   // GF(7)[x, y]
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var frobenius = (x + y).Power(7);                                  // x^7 + y^7 in characteristic 7
        var monic = ((GF<P7>)3 * x + y).MakeMonic();                       // x + 5*y, since 3 * 5 = 1 mod 7
        #endregion
        Assert.Equal(x.Power(7) + y.Power(7), frobenius);
        Assert.Equal("x + 5*y", monic.ToString());
    }

    [Fact]
    public void ExpressionOverAField()
    {
        #region ExpressionOverAField
        var f7 = WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance;
        var x = f7.Variable("x");                          // an Expression<GF<P7>>
        var e = x * 7 + f7.Constant(3) * f7.Constant(5);   // 7x = 0 and 3 * 5 = 15 = 1 in GF(7)
        var third = x / (GF<P7>)3;                         // x * 5, since 3 * 5 = 1
        #endregion
        Assert.Equal(f7.Constant(1), e);
        Assert.Equal(x * (GF<P7>)5, third);
    }
}
