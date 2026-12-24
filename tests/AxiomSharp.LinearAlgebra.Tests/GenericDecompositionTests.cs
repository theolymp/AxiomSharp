using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Generic LU, QR, characteristic polynomial and eigen-systems of Matrix&lt;T&gt;. Expected values are worked
/// by hand (elimination, Gram-Schmidt, trace / minor sums / determinant for the characteristic polynomial).</summary>
public class GenericDecompositionTests
{
    private static Rational R(long n, long d = 1) => new(n, d);
    private static Matrix<Rational> Q(params Rational[][] rows) => Matrix<Rational>.FromRows(rows);

    [Fact]
    public void LuOfRationalMatrix()
    {
        // Elimination without row exchange: l21 = 4/2 = 2, l31 = 8/2 = 4, then (7-4)=3 against pivot (3-2)=1 gives l32 = 3.
        var a = Q([2, 1, 1], [4, 3, 3], [8, 7, 9]);
        var lu = a.LU();
        Assert.Equal(Q([1, 0, 0], [2, 1, 0], [4, 3, 1]), lu.L);
        Assert.Equal(Q([2, 1, 1], [0, 1, 1], [0, 0, 2]), lu.U);
        Assert.Equal(Matrix<Rational>.Identity(3), lu.P);
        Assert.Equal(lu.P * a, lu.L * lu.U);
        Assert.Equal(R(4), a.Det);                       // 2 * 1 * 2, cofactor expansion: 12 - 12 + 4
        Assert.Equal(1, lu.Sign);
    }

    [Fact]
    public void LuUsesRowExchangeWhenPivotIsZero()
    {
        var a = Q([0, 1], [1, 0]);                       // first non-zero pivot of column 0 sits in row 1
        var lu = a.LU();
        Assert.Equal(a, lu.P);
        Assert.Equal(Matrix<Rational>.Identity(2), lu.L);
        Assert.Equal(Matrix<Rational>.Identity(2), lu.U);
        Assert.Equal(-1, lu.Sign);
    }

    [Fact]
    public void LuOfSingularAndRectangularMatrices()
    {
        var s = Q([1, 2], [2, 4]).LU();                  // second row = 2 * first row
        Assert.Equal(Q([1, 0], [2, 1]), s.L);
        Assert.Equal(Q([1, 2], [0, 0]), s.U);
        var r = Q([1, 2, 3], [4, 5, 6]);                 // 5 - 4*2 = -3, 6 - 4*3 = -6
        var lu = r.LU();
        Assert.Equal(Q([1, 0], [4, 1]), lu.L);
        Assert.Equal(Q([1, 2, 3], [0, -3, -6]), lu.U);
        Assert.Equal(lu.P * r, lu.L * lu.U);
        var skip = Q([0, 1], [0, 2]).LU();               // column 0 has no pivot: U is [[0,1],[0,0]]
        Assert.Equal(Q([0, 1], [0, 0]), skip.U);
    }

    [Fact]
    public void LuOverFiniteField()
    {
        Matrix<GF<P7>> a = [[1, 2], [3, 4]];             // l = 3, u22 = 4 - 3*2 = -2 = 5 (mod 7)
        var lu = a.LU();
        Assert.Equal(Matrix<GF<P7>>.FromRows([1, 0], [3, 1]), lu.L);
        Assert.Equal(Matrix<GF<P7>>.FromRows([1, 2], [0, 5]), lu.U);
    }

    [Fact]
    public void LuOfDoublePivotsOnLargestMagnitude()
    {
        Matrix<double> a = [[1, 2], [3, 4]];             // pivot 3: l = 1/3, u22 = 2 - 4/3 = 2/3
        var lu = a.LU();
        Assert.Equal(Matrix<double>.FromRows([0, 1], [1, 0]), lu.P);
        Assert.Equal(1.0 / 3, lu.L[1, 0], 1e-15);
        Assert.Equal(4.0, lu.U[0, 1], 1e-15);
        Assert.Equal(2.0 / 3, lu.U[1, 1], 1e-15);
        Assert.Equal(-2.0, lu.Sign * lu.U[0, 0] * lu.U[1, 1], 1e-14); // det = 4 - 6
    }

    [Fact]
    public void LuOfDecimalThroughExplicitWitness()
    {
        Matrix<decimal> a = [[2m, 1m], [4m, 3m]];        // pivot 4: l = 1/2, u22 = 1 - 3/2 = -1/2
        var lu = a.LU<FieldOf<decimal>>();
        Assert.Equal(0.5m, lu.L[1, 0]);
        Assert.Equal(-0.5m, lu.U[1, 1]);
    }

    [Fact]
    public void ExactQrHasOrthogonalColumnsAndUnitUpperR()
    {
        // q1 = (1,1), r12 = (q1.a2)/(q1.q1) = 1/2, q2 = (1,0) - 1/2 (1,1) = (1/2,-1/2)
        var a = Q([1, 1], [1, 0]);
        var qr = a.QR();
        Assert.Equal(Q([1, R(1, 2)], [1, R(-1, 2)]), qr.Q);
        Assert.Equal(Q([1, R(1, 2)], [0, 1]), qr.R);
        Assert.Equal(a, qr.Q * qr.R);
    }

    [Fact]
    public void ExactQrOfThreeColumns()
    {
        // a1=(1,0,1), a2=(1,1,0), a3=(0,1,1): q2=(1/2,1,-1/2) (r12=1/2), r13=1/2, r23=1/3, q3=(-2/3,2/3,2/3)
        var a = Q([1, 1, 0], [0, 1, 1], [1, 0, 1]);
        var qr = a.QR();
        Assert.Equal(Q([1, R(1, 2), R(-2, 3)], [0, 1, R(2, 3)], [1, R(-1, 2), R(2, 3)]), qr.Q);
        Assert.Equal(Q([1, R(1, 2), R(1, 2)], [0, 1, R(1, 3)], [0, 0, 1]), qr.R);
        Assert.Equal(a, qr.Q * qr.R);
        var gram = qr.Q.T * qr.Q;                        // diagonal (2, 3/2, 4/3)
        Assert.Equal(Matrix<Rational>.Diagonal(R(2), R(3, 2), R(4, 3)), gram);
    }

    [Fact]
    public void ExactQrOfDependentColumnsGivesZeroColumn()
    {
        var qr = Q([1, 2], [2, 4]).QR();                 // a2 = 2 a1: r12 = 10/5 = 2, q2 = a2 - 2 a1 = 0
        Assert.Equal(Q([1, 0], [2, 0]), qr.Q);
        Assert.Equal(Q([1, 2], [0, 1]), qr.R);
    }

    [Fact]
    public void HouseholderQrOfDouble()
    {
        Matrix<double> a = [[3, 1], [4, 2]];             // |r11| = |(3,4)| = 5, |det| = 2 = |r11 r22| so |r22| = 0.4
        var qr = a.QR();
        Assert.Equal(5.0, Math.Abs(qr.R[0, 0]), 1e-14);
        Assert.Equal(0.4, Math.Abs(qr.R[1, 1]), 1e-14);
        Assert.Equal(0.0, qr.R[1, 0]);
        AssertClose(a, qr.Q * qr.R, 1e-13);
        AssertClose(Matrix<double>.Identity(2), qr.Q.T * qr.Q, 1e-13);
        Matrix<double> tall = [[1, 0], [1, 1], [1, 2]];  // 3x2: Q is 3x3 orthogonal
        var t = tall.QR();
        Assert.Equal(3, t.Q.Columns);
        AssertClose(tall, t.Q * t.R, 1e-13);
        AssertClose(Matrix<double>.Identity(3), t.Q.T * t.Q, 1e-13);
    }

    [Fact]
    public void CharacteristicPolynomialIsDivisionFree()
    {
        // 2x2 symmetric: lambda^2 - 4 lambda + 3
        Assert.Equal<Rational[]>([3, -4, 1], [.. Q([2, 1], [1, 2]).CharacteristicPolynomial().Coefficients]);
        // trace 11, principal 2-minors 4 + 3 + 24 = 31, det 22: lambda^3 - 11 lambda^2 + 31 lambda - 22
        var a = Q([1, 2, 3], [0, 4, 5], [1, 0, 6]);
        Assert.Equal<Rational[]>([-22, 31, -11, 1], [.. a.CharacteristicPolynomial().Coefficients]);
        Assert.Equal<Rational[]>([1], [.. Matrix<Rational>.Identity(0).CharacteristicPolynomial().Coefficients]);
        // the same over GF(5): (-22, 31, -11, 1) = (3, 1, 4, 1)
        Matrix<GF<P5>> g = [[1, 2, 3], [0, 4, 5], [1, 0, 6]];
        Assert.Equal<GF<P5>[]>([3, 1, 4, 1], [.. g.CharacteristicPolynomial().Coefficients]);
        // over int through the ring witness (no division needed)
        Matrix<int> m = [[2, 1], [1, 2]];
        Assert.Equal<int[]>([3, -4, 1], [.. m.CharacteristicPolynomial<RingOf<int>>().Coefficients]);
        Assert.Throws<InvalidOperationException>(() => Q([1, 2, 3]).CharacteristicPolynomial());
    }

    [Fact]
    public void RationalEigenvaluesAndEigenvectors()
    {
        var a = Q([2, 1], [1, 2]);                       // lambda = 1, 3
        var e = a.Eigen();
        Assert.True(e.IsFullySplit);
        Assert.Equal<Rational[]>([1, 3], [.. e.Values]);
        Assert.Equal<Vector<Rational>>([-1, 1], e.Eigenspaces[0].Eigenvectors[0]);   // ker [[1,1],[1,1]]
        Assert.Equal<Vector<Rational>>([1, 1], e.Eigenspaces[1].Eigenvectors[0]);    // ker [[-1,1],[1,-1]]
        Assert.True(e.IsDiagonalizable);
        Assert.Equal<IReadOnlyList<Rational>>([1, 3], a.RationalEigenvalues);
    }

    [Fact]
    public void DefectiveAndRepeatedEigenvalues()
    {
        var jordan = Q([1, 1], [0, 1]).Eigen();          // (lambda-1)^2, only (1,0) in the kernel of [[0,1],[0,0]]
        var s = Assert.Single(jordan.Eigenspaces);
        Assert.Equal(2, s.AlgebraicMultiplicity);
        Assert.Equal(1, s.GeometricMultiplicity);
        Assert.True(s.IsDefective);
        Assert.False(jordan.IsDiagonalizable);
        var diag = Q([2, 0, 0], [0, 2, 0], [0, 0, 3]).Eigen();
        Assert.Equal(2, diag.Eigenspaces[0].GeometricMultiplicity);
        Assert.True(diag.IsDiagonalizable);
    }

    [Fact]
    public void IrrationalEigenvaluesStayInTheRemainder()
    {
        var e = Q([0, 1], [2, 0]).Eigen();               // lambda^2 - 2
        Assert.Empty(e.Eigenspaces);
        Assert.Equal<Rational[]>([-2, 0, 1], [.. e.Remainder]);
        Assert.False(e.IsFullySplit);
        // (lambda - 1)(lambda^2 - 2): rational part 1 with eigenvector e1, remainder lambda^2 - 2
        var m = Q([1, 0, 0], [0, 0, 1], [0, 2, 0]).Eigen();
        Assert.Equal<Rational[]>([1], [.. m.Values]);
        Assert.Equal<Vector<Rational>>([1, 0, 0], m.Eigenspaces[0].Eigenvectors[0]);
        Assert.Equal<Rational[]>([-2, 0, 1], [.. m.Remainder]);
    }

    private static void AssertExactEigenpairs(Matrix<Rational> a, EigenvalueInfo e)
    {
        Assert.NotEmpty(e.ExactEigenvectors);
        foreach (var v in e.ExactEigenvectors)
        {
            Assert.Contains(v, x => !x.IsZero);
            for (int i = 0; i < a.Rows; i++)
            {
                var row = AlgebraicNumber.Zero;
                for (int j = 0; j < a.Columns; j++)
                {
                    row += AlgebraicNumber.Of(a[i, j]) * v[j];
                }

                Assert.Equal(e.Exact!.Value * v[i], row);
            }
        }
    }

    [Fact]
    public void QuadraticFactorsGiveExactIrrationalAndComplexEigenpairs()
    {
        var a = Q([0, 1], [2, 0]);                       // lambda = -sqrt 2, sqrt 2
        var e = a.Eigen().NonRationalEigenvalues();
        Assert.Equal(2, e.Length);
        Assert.All(e, x => Assert.True(x.IsExact && x.IsReal));
        Assert.All(e, x => Assert.Equal(AlgebraicNumber.Of(2), x.Exact!.Value * x.Exact.Value));
        Assert.All(e, x => AssertExactEigenpairs(a, x));

        var rotation = Q([3, 0, 0], [0, 0, -1], [0, 1, 0]);   // lambda = 3 (rational), -i, i
        var system = rotation.Eigen();
        var c = system.NonRationalEigenvalues();
        Assert.Equal(2, c.Length);
        Assert.All(c, x => Assert.False(x.IsReal));
        Assert.All(c, x => Assert.Equal(AlgebraicNumber.Of(-1), x.Exact!.Value * x.Exact.Value));
        Assert.All(c, x => AssertExactEigenpairs(rotation, x));
        Assert.True(system.IsDiagonalizableOverComplex());
        Assert.False(system.IsDiagonalizable);           // not over Q
    }

    [Fact]
    public void RepeatedQuadraticFactorIsDefective()
    {
        // two copies of the companion matrix of x^2 - 2, coupled: chi = (x^2 - 2)^2, one eigenvector per root
        var a = Q([0, 2, 1, 0], [1, 0, 0, 1], [0, 0, 0, 2], [0, 0, 1, 0]);
        var system = a.Eigen();
        var e = system.NonRationalEigenvalues();
        Assert.Equal(2, e.Length);
        Assert.All(e, x => Assert.Equal((2, 1), (x.AlgebraicMultiplicity, x.GeometricMultiplicity)));
        Assert.All(e, x => AssertExactEigenpairs(a, x));
        Assert.False(system.IsDiagonalizableOverComplex());
    }

    [Fact]
    public void CubicFactorGivesEigenvectorsExactOverTheNumberField()
    {
        var a = Q([0, 0, 2], [1, 0, 0], [0, 1, 0]);      // chi = x^3 - 2: one real and two non-real roots
        var e = a.Eigen().NonRationalEigenvalues();
        Assert.Equal(3, e.Length);
        foreach (var x in e)
        {
            Assert.Equal<Rational[]>([-2, 0, 0, 1], [.. x.MinimalPolynomial]);
            Assert.True(x.ErrorBound > 0);
            var k = x.Field!;
            var v = Assert.Single(x.FieldEigenvectors);
            for (int i = 0; i < 3; i++)
            {
                var row = k.Zero;
                for (int j = 0; j < 3; j++)
                {
                    row += k.FromRational(a[i, j]) * v[j];
                }

                Assert.Equal(k.Generator * v[i], row);
            }
        }
    }

    [Fact]
    public void FullySplitSystemHasNoNonRationalEigenvalues()
    {
        Assert.Empty(Q([2, 1], [1, 2]).Eigen().NonRationalEigenvalues());
        Assert.Throws<InvalidOperationException>(() => new RationalEigenSystem([], [-2, 0, 1]).NonRationalEigenvalues());
    }

    [Fact]
    public void EveryEigenpairSatisfiesTheDefinition()
    {
        var a = Q([5, R(1, 2), 0], [0, 3, 1], [0, 0, 5]);   // triangular: lambda = 3, 5, 5
        foreach (var space in a.Eigen().Eigenspaces)
        {
            foreach (var v in space.Eigenvectors)
            {
                Assert.Equal(space.Value * v, a * v);
            }
        }
    }

    [Fact]
    public void JacobiEigenvaluesOfSymmetricMatrices()
    {
        Matrix<double> a = [[2, 1], [1, 2]];
        var e = a.SymmetricEigen();
        Assert.Equal(1.0, e.Values[0], 1e-12);
        Assert.Equal(3.0, e.Values[1], 1e-12);
        // chain matrix: char. polynomial l^3 - 9 l^2 + 24 l - 18 = (l - 3)(l^2 - 6 l + 6), roots 3 - sqrt3, 3, 3 + sqrt3
        Matrix<double> b = [[4, 1, 0], [1, 3, 1], [0, 1, 2]];
        var f = b.SymmetricEigen();
        Assert.Equal(3 - Math.Sqrt(3), f.Values[0], 1e-12);
        Assert.Equal(3.0, f.Values[1], 1e-12);
        Assert.Equal(3 + Math.Sqrt(3), f.Values[2], 1e-12);
        AssertClose(b * f.Vectors, f.Vectors * Matrix<double>.Diagonal([.. f.Values]), 1e-12);
        AssertClose(Matrix<double>.Identity(3), f.Vectors.T * f.Vectors, 1e-12);
        Matrix<double> asym = [[1, 2], [0, 1]];
        Assert.Throws<ArgumentException>(() => asym.SymmetricEigen());
    }

    [Fact]
    public void FromFunctionAndIsZero()
    {
        var m = Matrix<Rational>.FromFunction(2, 3, (i, j) => 10 * i + j);   // [[0,1,2],[10,11,12]]
        Assert.Equal(Q([0, 1, 2], [10, 11, 12]), m);
        Assert.False(m.IsZero);
        Assert.True(Matrix<Rational>.Zero(2, 2).IsZero);
    }

    // ---- pinned limitations (docs/modules/linear-algebra.md) ----

    [Fact]
    public void RationalRootSearchWithHugeConstantCoefficients()
    {
        // the divisors of 10^13 and 3 * 10^13 are not enumerated: the roots come from isolating intervals
        Assert.Equal<Rational[]>([1, 10_000_000_000_000], [.. Q([1, 0], [0, 10_000_000_000_000]).Eigen().Values]);
        var third = new Rational(10_000_000_000_001, 3);
        Assert.Equal<Rational[]>([-third, 0, third], [.. Q([third, 0, 0], [0, -third, 0], [0, 0, 0]).Eigen().Values.Order()]);
        // x^2 = 2 * 10^26 has irrational roots
        Assert.False(Q([0, 20_000_000_000_000], [10_000_000_000_000, 0]).Eigen().IsFullySplit);
    }

    [Fact]
    public void ExactQrNeedsAnOrderedField()
    {
        // over GF(5) the vector (1,2) has 1 + 4 = 0: Gram-Schmidt cannot proceed
        Matrix<GF<P5>> a = [[1], [2]];
        Assert.Throws<InvalidOperationException>(() => a.QR());
    }

    [Fact]
    public void ExactQrOverGfHandlesDependentColumnsWithNonIsotropicPivots()
    {
        // over GF(5): c1 = (1,0), c2 = 2 c1 = (2,0), c3 = (0,1). q1 = c1 (norm 1), c2 - 2 q1 = 0 (zero column, norm 0), c3 is independent.
        // The isotropic-vector error is only for a non-zero vector with q . q = 0, so a dependent column must not throw.
        Matrix<GF<P5>> a = [[1, 2, 0], [0, 0, 1]];
        var qr = a.QR();
        GF<P5> zero = 0, two = 2;
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal(zero, qr.Q[i, 1]);
        }

        Assert.Equal(two, qr.R[0, 1]);
        Assert.Equal(zero, qr.R[1, 2]);
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                var s = zero;
                for (int k = 0; k < 3; k++)
                {
                    s += qr.Q[i, k] * qr.R[k, j];
                }

                Assert.Equal(a[i, j], s);
            }
        }
    }

    private static void AssertClose(Matrix<double> expected, Matrix<double> actual, double tol)
    {
        Assert.Equal(expected.Rows, actual.Rows);
        Assert.Equal(expected.Columns, actual.Columns);
        for (int i = 0; i < expected.Rows; i++)
        {
            for (int j = 0; j < expected.Columns; j++)
            {
                Assert.Equal(expected[i, j], actual[i, j], tol);
            }
        }
    }
}
