using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using Complex = System.Numerics.Complex;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>The generic Matrix&lt;T&gt;/Vector&lt;T&gt;: reference values are hand-computed (determinants by cofactor
/// expansion, inverses by the adjugate) or classic textbook values.</summary>
public class GenericMatrixTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    [Fact]
    public void RingOperationsOnInt()
    {
        Matrix<int> a = [[1, 2], [3, 4]], b = [[5, 6], [7, 8]];
        Assert.Equal(Matrix<int>.FromRows([19, 22], [43, 50]), a * b);   // row by column
        Assert.Equal(Matrix<int>.FromRows([6, 8], [10, 12]), a + b);
        Assert.Equal(Matrix<int>.FromRows([-4, -4], [-4, -4]), a - b);
        Assert.Equal(Matrix<int>.FromRows([-1, -2], [-3, -4]), -a);
        Assert.Equal(Matrix<int>.FromRows([2, 4], [6, 8]), 2 * a);
        Assert.Equal(Matrix<int>.FromRows([1, 3], [2, 4]), a.T);
        Assert.Equal(5, a.Trace);
        Assert.Equal(Matrix<int>.Identity(2), a.Pow(0));
        Assert.Equal(a * a * a, a.Pow(3));
        Assert.Equal<Vector<int>>([17, 39], a * new Vector<int>(5, 6));
        Assert.Equal("[[1, 2], [3, 4]]", a.ToString());
        var (r1, r2) = a;
        Assert.Equal<Vector<int>>([3, 4], r2);
        Assert.True(a == Matrix<int>.FromRows([1, 2], [3, 4]));
    }

    [Fact]
    public void NonSquareProductAndShapeErrors()
    {
        Matrix<int> a = [[1, 2, 3], [4, 5, 6]], b = [[1, 0], [0, 1], [1, 1]];
        Assert.Equal(Matrix<int>.FromRows([4, 5], [10, 11]), a * b);
        Assert.Throws<ArgumentException>(() => a * a);
        Assert.Throws<ArgumentException>(() => a + b);
        Assert.Throws<InvalidOperationException>(() => a.Trace);
    }

    [Fact]
    public void IntegerDeterminantBareiss()
    {
        // 6(-14-40) - 1(28-10) + 1(32+4) = -306
        Assert.Equal(-306, Matrix<int>.FromRows([6, 1, 1], [4, -2, 5], [2, 8, 7]).Det);
        Assert.Equal(-2, Matrix<long>.FromRows([1, 2], [3, 4]).Det);
        Assert.Equal(0, Matrix<int>.FromRows([1, 2, 3], [4, 5, 6], [7, 8, 9]).Det);
        // zero pivot forces a row swap: det [[0,1],[1,0]] = -1
        Assert.Equal(-1, Matrix<int>.FromRows([0, 1], [1, 0]).Det);
        Assert.Equal(1, Matrix<int>.Identity(0).Det);
        // 4x4 triangular: product of the diagonal
        Assert.Equal(120, Matrix<int>.FromRows([1, 2, 3, 4], [0, 2, 5, 6], [0, 0, 3, 7], [0, 0, 0, 20]).Det);
    }

    [Fact]
    public void IntegerDeterminantNeverOverflowsWithInteger()
    {
        // diag(10^12, 10^12, 10^12) exceeds long, exact with Integer: 10^36
        var d = Matrix<Integer>.Diagonal((Integer)1_000_000_000_000, (Integer)1_000_000_000_000, (Integer)1_000_000_000_000);
        Assert.Equal((Integer)BigInteger.Pow(10, 36), d.Det);
        // limitation pinned: fixed width throws instead of wrapping
        Assert.Throws<OverflowException>(() => Matrix<int>.Diagonal(100_000, 100_000).Det);
    }

    [Fact]
    public void RationalFieldOperations()
    {
        Matrix<Rational> a = [[1, 2], [3, 4]];
        Assert.Equal(R(-2), a.Det);
        // adjugate / det: [[4,-2],[-3,1]] / -2
        Assert.Equal(Matrix<Rational>.FromRows([R(-2), R(1)], [R(3, 2), R(-1, 2)]), a.Inverse());
        Assert.Equal(Matrix<Rational>.Identity(2), a * a.Inverse());
        Assert.Equal(2, a.Rank);
        Assert.Equal(Matrix<Rational>.Identity(2), a.Rref());
        Assert.Equal(R(1, 60), Matrix<Rational>.FromRows([R(1, 2), R(1, 3)], [R(1, 4), R(1, 5)]).Det);
        Matrix<Rational> s = [[1, 2, 3], [4, 5, 6], [7, 8, 9]];
        Assert.Equal(2, s.Rank);
        Assert.Equal(Rational.Zero, s.Det);
        Assert.Null(s.TryInverse());
        Assert.Throws<InvalidOperationException>(() => s.Inverse());
        // inverse powers
        Assert.Equal(a.Inverse() * a.Inverse(), a.Inverse().Pow(2));
        Assert.Equal(a.Inverse(), a.Pow(-1));
        Assert.Throws<InvalidOperationException>(() => s.Pow(-1));
    }

    [Fact]
    public void RrefAndNullSpace()
    {
        Matrix<Rational> s = [[1, 2, 3], [4, 5, 6], [7, 8, 9]];
        // rref of the classic example is [[1,0,-1],[0,1,2],[0,0,0]]
        Assert.Equal(Matrix<Rational>.FromRows([R(1), R(0), R(-1)], [R(0), R(1), R(2)], [R(0), R(0), R(0)]), s.Rref());
        var basis = s.NullSpace();
        var v = Assert.Single(basis);
        Assert.Equal<Vector<Rational>>([R(1), R(-2), R(1)], v);
        Assert.Equal(Vector<Rational>.Zero(3), s * v);
        var (_, pivots) = s.RowReduce<ElementField<Rational>>();
        Assert.Equal([0, 1], pivots);
    }

    [Fact]
    public void SolveUniqueInfiniteInconsistent()
    {
        Matrix<Rational> a = [[1, 1], [1, -1]];
        var sol = a.Solve([R(3), R(1)]);   // x + y = 3, x - y = 1
        Assert.True(sol.IsUnique);
        Assert.Equal<Vector<Rational>>([R(2), R(1)], sol.Solution);
        Assert.Equal<Vector<Rational>>([R(2), R(1)], (Vector<Rational>)sol);

        Matrix<Rational> under = [[1, 1]];
        var inf = under.Solve([R(2)]);
        Assert.True(inf.IsConsistent);
        Assert.False(inf.IsUnique);
        Assert.Equal<Vector<Rational>>([R(2), R(0)], inf.Particular!);
        Assert.Equal<Vector<Rational>>([R(-1), R(1)], Assert.Single(inf.NullSpace));
        Assert.Throws<InvalidOperationException>(() => inf.Solution);

        Matrix<Rational> bad = [[1, 1], [2, 2]];
        var none = bad.Solve([R(1), R(3)]);
        Assert.False(none.IsConsistent);
        Assert.Null(none.Particular);
        Assert.Throws<InvalidOperationException>(() => none.Solution);
    }

    [Fact]
    public void PrimeFieldIsExact()
    {
        Matrix<GF<P7>> a = [[1, 2], [3, 4]];
        Assert.Equal((GF<P7>)5, a.Det);                // 4 - 6 = -2 = 5 mod 7
        // det^-1 = 3 (5*3 = 15 = 1); adjugate [[4,-2],[-3,1]] * 3 = [[12,-6],[-9,3]] = [[5,1],[5,3]] mod 7
        Assert.Equal(Matrix<GF<P7>>.FromRows([5, 1], [5, 3]), a.Inverse());
        Assert.Equal(Matrix<GF<P7>>.Identity(2), a * a.Inverse());
        // singular only because of the characteristic: det = -2 = 0 mod 2
        Assert.Equal(GF<P2>.Zero, Matrix<GF<P2>>.FromRows([1, 2], [3, 4]).Det);
        Assert.Equal(1, Matrix<GF<P2>>.FromRows([1, 2], [3, 4]).Rank);
        var x = a.Solve([5, 6]).Solution;              // check by substitution
        Assert.Equal<Vector<GF<P7>>>([5, 6], a * x);
        // [[1,1],[0,1]]^7 = [[1,7],[0,1]] = I mod 7
        Assert.Equal(Matrix<GF<P7>>.Identity(2), Matrix<GF<P7>>.FromRows([1, 1], [0, 1]).Pow(7));
    }

    [Fact]
    public void DoubleIsApproximateButWorks()
    {
        Matrix<double> a = [[2, 1], [1, 3]];
        Assert.Equal(5.0, a.Det, 12);
        var inv = a.Inverse();
        Assert.Equal(0.6, inv[0, 0], 12);
        Assert.Equal(-0.2, inv[0, 1], 12);
        Assert.Equal(2, a.Rank);
        // exactly singular in exact arithmetic; rounding must not fake full rank
        Matrix<double> s = [[1, 2, 3], [4, 5, 6], [7, 8, 9]];
        Assert.Equal(2, s.Rank);
        Assert.Null(s.TryInverse());
        Assert.Equal(0.0, s.Det, 10);
        var sol = a.Solve([3.0, 5.0]).Solution;        // 2x + y = 3, x + 3y = 5 -> x = 0.8, y = 1.4
        Assert.Equal(0.8, sol[0], 12);
        Assert.Equal(1.4, sol[1], 12);
        // partial pivoting: a tiny leading pivot would ruin the naive result
        Matrix<double> p = [[1e-20, 1], [1, 1]];
        Assert.Equal(-1.0, p.Det, 10);
        Matrix<float> f = [[2f, 1f], [1f, 3f]];
        Assert.Equal(5f, f.Det, 4);
    }

    [Fact]
    public void ApproximateRankUsesTheDocumentedTolerance()
    {
        // pinned limitation: a difference of one machine epsilon is below n * eps * max|a| = 2 * eps, so the matrix counts as singular
        double eps = 2.220446049250313e-16;
        Matrix<double> nearly = [[1, 1], [1, 1 + eps]];
        Assert.Equal(1, nearly.Rank);
        Assert.Null(nearly.TryInverse());
        // ... while the same matrix over Rational (exact) is regular
        Matrix<Rational> exact = [[1, 1], [1, new Rational(1) + new Rational(1, 4503599627370496)]];
        Assert.Equal(2, exact.Rank);
    }

    [Fact]
    public void ComplexMatricesPivotOnTheModulus()
    {
        // A = [[1e-20, 1], [1, i]]: det = 1e-20·i - 1 ≈ -1. Without pivoting on |a| the tiny pivot 1e-20 would wipe out i.
        var a = Matrix<Complex>.FromRows([new Complex(1e-20, 0), 1], [1, Complex.ImaginaryOne]);
        Assert.True(Complex.Abs(a.Det - new Complex(-1, 1e-20)) < 1e-15);
        // A x = b with x = (1, i): b = (1e-20 + i, 1 + i·i) = (1e-20 + i, 0)
        var b = new Vector<Complex>([new Complex(1e-20, 1), Complex.Zero]);
        var x = a.Solve(b).Particular!;
        Assert.True(Complex.Abs(x[0] - 1) < 1e-12 && Complex.Abs(x[1] - Complex.ImaginaryOne) < 1e-12);
        Assert.True(Complex.Abs((a * a.Inverse())[1, 1] - 1) < 1e-12);
        // rank with tolerance: second row = i · first row (up to rounding)
        var s = Matrix<Complex>.FromRows([1, new Complex(2, 1)], [Complex.ImaginaryOne, new Complex(-1, 2)]);
        Assert.Equal(1, s.Rank);
        Assert.Single(s.NullSpace());
        // characteristic polynomial of diag(i, -i): λ² + 1, ascending (1, 0, 1)
        var d = Matrix<Complex>.FromRows([Complex.ImaginaryOne, 0], [0, -Complex.ImaginaryOne]);
        var p = d.CharacteristicPolynomial();
        Assert.Equal(2, p.Degree);
        Assert.True(Complex.Abs(p[0] - 1) < 1e-15 && Complex.Abs(p[1]) < 1e-15 && Complex.Abs(p[2] - 1) < 1e-15);
    }

    [Fact]
    public void WitnessFormsForOtherFields()
    {
        var c = Matrix<Complex>.FromRows([new Complex(0, 1), 0], [0, new Complex(0, 1)]);
        Assert.Equal(new Complex(-1, 0), c.Det);                                // i * i, via ApproxComplexField
        var d = Matrix<decimal>.FromRows([1m, 2m], [3m, 4m]);
        Assert.Equal(-2m, d.Determinant<FieldOf<decimal>>(), 26);
    }

    [Fact]
    public void HilbertMatrixDeterminant()
    {
        // Hilbert matrix H_4: det = 1/6048000 (known closed form)
        var data = new Rational[16];
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                data[i * 4 + j] = R(1, i + j + 1);
            }
        }

        var h = Matrix<Rational>.Create(4, 4, data);
        Assert.Equal(R(1, 6048000), h.Det);
        Assert.Equal(Matrix<Rational>.Identity(4), h * h.Inverse());
    }

    [Fact]
    public void FibonacciByMatrixPower()
    {
        var f = Matrix<Integer>.FromRows([1, 1], [1, 0]);
        Assert.Equal(Matrix<Integer>.FromRows([89, 55], [55, 34]), f.Pow(10));
        // F(100) = 354224848179261915075 (independent: iteration in Python), exceeds long
        Assert.Equal(Integer.Parse("354224848179261915075"), f.Pow(100)[0, 1]);
    }

    [Fact]
    public void VectorOperations()
    {
        Vector<int> u = [1, 2, 3], v = [4, 5, 6];
        Assert.Equal(32, u * v);                       // 4 + 10 + 18
        Assert.Equal(32, u.Dot(v));
        Assert.Equal<Vector<int>>([-3, 6, -3], u.Cross(v));
        Assert.Equal<Vector<int>>([5, 7, 9], u + v);
        Assert.Equal<Vector<int>>([3, 6, 9], 3 * u);
        Assert.Equal<Vector<int>>([0, 1, 0], Vector<int>.Unit(3, 1));
        Assert.Equal("[1, 2, 3]", u.ToString());
        var (x, y, z) = u;
        Assert.Equal(6, x + y + z);
        Assert.Equal(Matrix<int>.FromRows([1], [2], [3]), u.ToColumnMatrix());
    }

    [Fact]
    public void ConversionsToAndFromTheSymbolicMatrix()
    {
        Matrix<Rational> a = [[1, R(1, 2)], [3, 4]];
        var symbolic = a.ToSymbolic();
        Assert.Equal(a, symbolic.ToRationalMatrix());
        Assert.Equal(a.Det, symbolic.Determinant.Evaluate(new Dictionary<string, Rational>()));
        Assert.Equal(Matrix<Rational>.FromRows([2, 2], [6, 8]), Matrix<int>.FromRows([1, 1], [3, 4]).Map(x => (Rational)(2 * x)));
    }
}
