using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.LinearAlgebra.Tests;

public class LinearAlgebraTests
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 15));

    private static Expression C(int n) => Expression.Constant(new Rational(n));
    private static Expression Q(int n, int d) => Expression.Constant(new Rational(n, d));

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

    private static Vector V(params int[] a) => new([.. a.Select(C)]);

    private static Rational Val(Expression e) => e.Evaluate(EvaluationContext.Empty);

    private static void AssertClose(Matrix expected, Matrix actual)
    {
        Assert.Equal(expected.Rows, actual.Rows);
        Assert.Equal(expected.Columns, actual.Columns);
        for (int i = 0; i < expected.Rows; i++)
        {
            for (int j = 0; j < expected.Columns; j++)
            {
                Assert.True(Rational.Abs(Val(expected[i, j]) - Val(actual[i, j])) < Tol, $"entry ({i},{j}): {Val(expected[i, j])} vs {Val(actual[i, j])}");
            }
        }
    }

    // ---- rank, elimination ----------------------------------------------------------------------------------

    [Fact]
    public void Rank_IsExact()
    {
        Assert.Equal(1, Decompositions.Rank(M(new[,] { { 1, 2 }, { 2, 4 } })));
        Assert.Equal(new Rational(1), Val(M(new[,] { { 1, 2 }, { 2, 4 } }).Rank));
        Assert.Equal(2, Decompositions.Rank(M(new[,] { { 1, 2, 3 }, { 4, 5, 6 }, { 7, 8, 9 } })));
        Assert.Equal(3, Decompositions.Rank(M(new[,] { { 1, 2, 3 }, { 4, 5, 6 }, { 7, 8, 10 } })));
        Assert.Equal(0, Decompositions.Rank(M(new[,] { { 0, 0 }, { 0, 0 } })));
        Assert.Equal(2, Decompositions.Rank(M(new[,] { { 1, 0, 1 }, { 0, 1, 1 } })));
    }

    [Fact]
    public void Rank_SymbolicEntriesAreSimplifiedBeforeTheZeroTest()
    {
        var x = Expression.Variable("x");
        var a = new Matrix(new Expression[,] { { x, C(2) }, { x + x, C(4) } });
        Assert.Equal(1, Decompositions.Rank(a, EvaluationContext.Of(x.Is(3))));
    }

    [Fact]
    public void RowReduce_ReportsEveryRowOperation()
    {
        var a = M(new[,] { { 0, 1, 2 }, { 1, 1, 1 }, { 2, 3, 4 } });
        var s = Steps.Capture(() => LinearSystems.RowReduce(a));
        Assert.Equal(2, s.Value.Rank);
        Assert.Equal(1, s.Value.RowSwaps);
        Assert.Contains(s.Steps, st => st.Description.Contains("exchange rows 1 and 2"));
        Assert.Contains(s.Steps, st => st.Description.StartsWith("Row 3 :="));
        // reduced form of this rank-2 matrix: [[1,0,-1],[0,1,2],[0,0,0]]
        var expected = M(new[,] { { 1, 0, -1 }, { 0, 1, 2 }, { 0, 0, 0 } });
        AssertClose(expected, s.Value.Matrix);
        Assert.Equal([0, 1], s.Value.PivotColumns.ToArray());
    }

    [Fact]
    public void Solve_UniqueInfiniteInconsistent()
    {
        var unique = LinearSystems.Solve(M(new[,] { { 1, 1 }, { 1, -1 } }), V(3, 1));
        Assert.Equal(LinearSystemKind.Unique, unique.Kind);
        Assert.Equal(new Rational(2), Val(unique.Particular![0]));
        Assert.Equal(new Rational(1), Val(unique.Particular[1]));

        var infinite = LinearSystems.Solve(M(new[,] { { 1, 1 } }), V(2));
        Assert.Equal(LinearSystemKind.Infinite, infinite.Kind);
        Assert.Equal(new Rational(2), Val(infinite.Particular![0]));
        Assert.Equal(new Rational(0), Val(infinite.Particular[1]));
        Assert.Single(infinite.NullSpace);
        Assert.Equal(new Rational(-1), Val(infinite.NullSpace[0][0]));
        Assert.Equal(new Rational(1), Val(infinite.NullSpace[0][1]));

        var none = LinearSystems.Solve(M(new[,] { { 1, 1 }, { 1, 1 } }), V(1, 2));
        Assert.Equal(LinearSystemKind.Inconsistent, none.Kind);
    }

    [Fact]
    public void Determinant_ByEliminationAndExpansion()
    {
        var b = M(new[,] { { 2, 1, 1 }, { 1, 3, 2 }, { 1, 0, 0 } });
        Assert.Equal(new Rational(-1), Val(LinearSystems.Determinant(b)));
        Assert.Equal(new Rational(-1), Val(b.Determinant));
        // a row exchange flips the sign
        Assert.Equal(new Rational(-1), Val(LinearSystems.Determinant(M(new[,] { { 0, 1 }, { 1, 0 } }))));
        // 4x4: det of diag(1,2,3,4) with one off-diagonal entry is still 24
        var c = M(new[,] { { 1, 5, 0, 0 }, { 0, 2, 0, 0 }, { 0, 0, 3, 7 }, { 0, 0, 0, 4 } });
        Assert.Equal(new Rational(24), Val(LinearSystems.Determinant(c)));
        Assert.Equal(new Rational(24), Val(c.Determinant));
        Assert.Equal(new Rational(0), Val(LinearSystems.Determinant(M(new[,] { { 1, 2 }, { 2, 4 } }))));
    }

    [Fact]
    public void Determinant_ExpansionReportsTheMinors()
    {
        var b = M(new[,] { { 2, 1, 1 }, { 1, 3, 2 }, { 1, 0, 0 } });
        var s = Steps.Capture(() => b.Determinant);
        Assert.Contains(s.Steps, st => st.Description.Contains("Laplace expansion"));
        Assert.Equal(3, s.Steps.Count(st => st.Description.StartsWith("Minor of the entry")));
    }

    [Fact]
    public void Inverse_GaussJordan()
    {
        var a = M(new[,] { { 4, 7 }, { 2, 6 } });
        var inv = a.Inverse;
        AssertClose(new Matrix(new Expression[,] { { Q(3, 5), Q(-7, 10) }, { Q(-1, 5), Q(2, 5) } }), inv);
        AssertClose(MatrixOperations.Identity(2), a * inv);
        Assert.Throws<InvalidOperationException>(() => M(new[,] { { 1, 2 }, { 2, 4 } }).Inverse);
        var steps = Steps.Capture(() => a.Inverse).Steps;
        Assert.Contains(steps, st => st.Description.StartsWith("Divide row 1"));
    }

    [Fact]
    public void Inverse_SymbolicStillWorks()
    {
        var x = Expression.Variable("x");
        var a = new Matrix(new Expression[,] { { x, C(1) }, { C(1), C(1) } });
        var inv = a.Inverse;
        var at3 = EvaluationContext.Of(x.Is(3));
        Assert.Equal(new Rational(1, 2), inv[0, 0].Evaluate(at3));
    }

    // ---- structural predicates -----------------------------------------------------------------------------

    [Fact]
    public void Predicates_UseSimplificationNotStructuralEquality()
    {
        var x = Expression.Variable("x");
        var a = new Matrix(new Expression[,] { { C(1), x + C(0) }, { x, C(1) } });
        Assert.True(a.IsSymmetric);
        Assert.True(MatrixOperations.IsSymmetric(a));
        var d = new Matrix(new Expression[,] { { C(1), x - x }, { C(0), C(1) } });
        Assert.True(d.IsDiagonal);
        Assert.True(d.IsIdentity);
    }

    [Fact]
    public void Hadamard_IsEntrywise()
    {
        var h = MatrixOperations.HadamardProduct(M(new[,] { { 1, 1 }, { 1, 1 } }), M(new[,] { { 1, 2 }, { 3, 4 } }));
        AssertClose(M(new[,] { { 1, 2 }, { 3, 4 } }), h);
        var g = MatrixOperations.HadamardProduct(M(new[,] { { 2, 3 }, { 4, 5 } }), M(new[,] { { 1, 2 }, { 3, 4 } }));
        AssertClose(M(new[,] { { 2, 6 }, { 12, 20 } }), g);
    }

    [Fact]
    public void IsOrthogonal_ComparesWithTheIdentity()
    {
        var rot = new Matrix(new Expression[,] { { Q(3, 5), Q(-4, 5) }, { Q(4, 5), Q(3, 5) } });
        Assert.True(MatrixOperations.IsOrthogonal(rot));
        Assert.False(MatrixOperations.IsOrthogonal(M(new[,] { { 1, 1 }, { 0, 1 } })));
        Assert.False(MatrixOperations.IsOrthogonal(M(new[,] { { 2, 0 }, { 0, 1 } })));
    }

    [Fact]
    public void Parse_KeepsFractionsAndDecimals()
    {
        var m = Matrix.Parse("[[1, 2.5], [1/3, 4]]");
        Assert.Equal(new Rational(5, 2), Val(m[0, 1]));
        Assert.Equal(new Rational(1, 3), Val(m[1, 0]));
    }

    // ---- LU, QR, Cholesky ----------------------------------------------------------------------------------

    [Fact]
    public void LU_ExchangesRowsOnZeroPivot()
    {
        var a = M(new[,] { { 0, 2, 1 }, { 1, 1, 1 }, { 2, 1, 0 } });
        var lu = Decompositions.LU(a);
        AssertClose(lu.P * a, lu.L * lu.U);
        Assert.True(MatrixOperations.IsLowerTriangular(lu.L));
        Assert.True(MatrixOperations.IsUpperTriangular(lu.U));
        Assert.False(lu.P.IsIdentity);
    }

    [Fact]
    public void LU_WithoutExchangeKeepsIdentityPermutation()
    {
        var a = M(new[,] { { 2, 1 }, { 4, 5 } });
        var lu = Decompositions.LU(a);
        Assert.True(lu.P.IsIdentity);
        AssertClose(M(new[,] { { 1, 0 }, { 2, 1 } }), lu.L);
        AssertClose(M(new[,] { { 2, 1 }, { 0, 3 } }), lu.U);
    }

    [Fact]
    public void QR_ReconstructsAndIsOrthonormal()
    {
        var a = M(new[,] { { 1, 1 }, { 1, 0 }, { 0, 1 } });
        var qr = Decompositions.QR(a);
        AssertClose(a, qr.Q * qr.R);
        AssertClose(MatrixOperations.Identity(2), qr.Q.Transpose() * qr.Q);
        Assert.True(MatrixOperations.IsUpperTriangular(new Matrix(new Expression[,] { { qr.R[0, 0], qr.R[0, 1] }, { C(0), qr.R[1, 1] } })));

        // perfect squares give exact rational entries: (3,4) has length 5
        var exact = Decompositions.QR(M(new[,] { { 3 }, { 4 } }));
        Assert.Equal(new Rational(5), Val(exact.R[0, 0]));
        Assert.IsType<ConstantExpression>(exact.R[0, 0]);
        Assert.Equal(new Rational(3, 5), Val(exact.Q[0, 0]));
    }

    [Fact]
    public void QR_DependentColumnsThrow()
        => Assert.Throws<InvalidOperationException>(() => Decompositions.QR(M(new[,] { { 1, 2 }, { 2, 4 } })));

    [Fact]
    public void Cholesky_FactorsPositiveDefinite()
    {
        var a = M(new[,] { { 4, 2 }, { 2, 3 } });
        var l = Decompositions.Cholesky(a);
        AssertClose(a, l * l.Transpose());
        Assert.Equal(new Rational(2), Val(l[0, 0]));
        Assert.Equal(new Rational(1), Val(l[1, 0]));
        Assert.Throws<InvalidOperationException>(() => Decompositions.Cholesky(M(new[,] { { 1, 2 }, { 2, 1 } })));
    }

    // ---- eigenvalues ---------------------------------------------------------------------------------------

    [Fact]
    public void Eigenvalues_RationalAreExact()
    {
        var e = Decompositions.Eigenvalues(M(new[,] { { 2, 1 }, { 1, 2 } }));
        Assert.Equal(new Rational(1), Val(e.Eigenvalues[0]));
        Assert.Equal(new Rational(3), Val(e.Eigenvalues[1]));
        Assert.IsType<ConstantExpression>(e.Eigenvalues[0]);
        // A v = lambda v for every column
        var a = M(new[,] { { 2, 1 }, { 1, 2 } });
        for (int k = 0; k < 2; k++)
        {
            var v = e.Eigenvectors.GetColumn(k);
            var av = a * v;
            for (int i = 0; i < 2; i++)
            {
                Assert.Equal(Val(e.Eigenvalues[k]) * Val(v[i]), Val(av[i]));
            }
        }
    }

    [Fact]
    public void Eigenvalues_ClosedFormForIrrationalQuadratic()
    {
        var e = Decompositions.Eigenvalues(M(new[,] { { 1, 1 }, { 1, 0 } }));
        var sqrt5 = RationalMath.Sqrt(new Rational(5));
        var low = (1 - sqrt5) / 2;
        var high = (1 + sqrt5) / 2;
        Assert.True(Rational.Abs(Val(e.Eigenvalues[0]) - low) < Tol);
        Assert.True(Rational.Abs(Val(e.Eigenvalues[1]) - high) < Tol);
        Assert.False(e.Eigenvalues[1] is ConstantExpression, "stays an exact expression with a root");
    }

    [Fact]
    public void Eigenvalues_ThreeByThreeSymmetric()
    {
        var a = M(new[,] { { 2, 1, 0 }, { 1, 3, 1 }, { 0, 1, 4 } });
        var e = Decompositions.Eigenvalues(a);
        var values = e.Eigenvalues.Elements.Select(Val).ToArray();
        Assert.True(Rational.Abs(values.Aggregate(Rational.Zero, (s, v) => s + v) - 9) < Tol);   // trace
        Assert.True(Rational.Abs(values.Aggregate(Rational.One, (s, v) => s * v) - 18) < Tol);   // determinant
        for (int k = 0; k < 3; k++)
        {
            var v = e.Eigenvectors.GetColumn(k);
            var av = a * v;
            for (int i = 0; i < 3; i++)
            {
                Assert.True(Rational.Abs(Val(av[i]) - values[k] * Val(v[i])) < Tol, $"residual column {k}");
            }
        }
    }

    [Fact]
    public void Eigenvalues_RepeatedAndDefective()
    {
        var id = Decompositions.Eigenvalues(MatrixOperations.Identity(3));
        Assert.All(id.Eigenvalues.Elements, ev => Assert.Equal(new Rational(1), Val(ev)));
        Assert.True(id.Eigenvectors.Rank is { } r && Val(r) == 3);

        var defective = Decompositions.Eigenvalues(M(new[,] { { 1, 1 }, { 0, 1 } }));
        Assert.Equal(new Rational(1), Val(defective.Eigenvalues[0]));
        Assert.Equal(new Rational(1), Val(defective.Eigenvalues[1]));
        // A - I = [[0,1],[0,0]]: eigenvector (1,0); the generalised eigenvector v solves (A - I)v = (1,0), e.g. (0,1),
        // so the columns form an invertible matrix with (A - I)·col1 = 0 and (A - I)·col2 = col1
        Assert.Equal(2, Decompositions.Rank(defective.Eigenvectors));
        var p = defective.Eigenvectors;
        var n = M(new[,] { { 0, 1 }, { 0, 0 } });
        var np = n * p;
        Assert.Equal(new Rational(0), Val(np[0, 0]));
        Assert.Equal(new Rational(0), Val(np[1, 0]));
        Assert.Equal(Val(p[0, 0]), Val(np[0, 1]));
        Assert.Equal(Val(p[1, 0]), Val(np[1, 1]));
    }

    [Fact]
    public void Eigenvalues_ComplexAreExact()
    {
        // rotation by 90 degrees: chi = lambda^2 + 1, eigenvalues -i and i (sorted by imaginary part)
        var e = Decompositions.Eigenvalues(M(new[,] { { 0, -1 }, { 1, 0 } }));
        Assert.Equal(-Expression.Variable("i"), e.Eigenvalues[0]);
        Assert.Equal(Expression.Variable("i"), e.Eigenvalues[1]);
    }

    [Fact]
    public void Eigenvalues_SymbolicTwoByTwo()
    {
        var x = Expression.Variable("x");
        var a = new Matrix(new Expression[,] { { x, C(1) }, { C(0), C(2) } });
        var e = Decompositions.Eigenvalues(a);
        var ctx = EvaluationContext.Of(x.Is(5));
        var values = e.Eigenvalues.Elements.Select(v => v.Evaluate(ctx)).OrderBy(v => v).ToArray();
        Assert.Equal(new Rational(2), values[0]);
        Assert.Equal(new Rational(5), values[1]);
    }

    [Fact]
    public void CharacteristicPolynomial_OfTwoByTwo()
    {
        var p = Decompositions.CharacteristicPolynomial(M(new[,] { { 2, 1 }, { 1, 2 } }));
        // lambda^2 - 4 lambda + 3
        Assert.Equal(new Rational(3), p.Evaluate(EvaluationContext.Of(("lambda", 0))));
        Assert.Equal(new Rational(0), p.Evaluate(EvaluationContext.Of(("lambda", 1))));
        Assert.Equal(new Rational(0), p.Evaluate(EvaluationContext.Of(("lambda", 3))));
    }

    [Fact]
    public void PowerIteration_FindsDominantEigenvalue()
    {
        var (value, vector) = Decompositions.PowerIteration(M(new[,] { { 2, 1 }, { 1, 2 } }));
        Assert.True(Rational.Abs(Val(value) - 3) < Tol);
        Assert.True(Rational.Abs(Val(vector[0]) - Val(vector[1])) < Tol);
    }

    [Fact]
    public void ConditionNumber_IsRatioOfSingularValues()
    {
        Assert.Equal(new Rational(4), Val(Decompositions.ConditionNumber(M(new[,] { { 1, 0 }, { 0, 4 } }))));
        Assert.Equal(new Rational(3), Val(Decompositions.ConditionNumber(M(new[,] { { 3, 0 }, { 0, 1 } }))));
        Assert.Throws<InvalidOperationException>(() => Decompositions.ConditionNumber(M(new[,] { { 1, 2 }, { 2, 4 } })));
    }

    [Fact]
    public void SingularValueDecomposition_Reconstructs()
    {
        var a = M(new[,] { { 1, 2 }, { 3, 4 }, { 5, 6 } });
        var svd = Decompositions.SingularValueDecomposition(a);
        AssertClose(a, svd.U * svd.Sigma * svd.V.Transpose());
        AssertClose(MatrixOperations.Identity(2), svd.V.Transpose() * svd.V);
        Assert.True(Val(svd.Sigma[0, 0]) > Val(svd.Sigma[1, 1]));

        var diag = Decompositions.SingularValueDecomposition(M(new[,] { { 3, 0 }, { 0, 4 } }));
        Assert.Equal(new Rational(4), Val(diag.Sigma[0, 0]));
        Assert.Equal(new Rational(3), Val(diag.Sigma[1, 1]));
    }

    // ---- vector geometry -----------------------------------------------------------------------------------

    [Fact]
    public void IsParallel_IsExactInAnyDimension()
    {
        Assert.True(VectorGeometry.IsParallel(V(1, 0, 0), V(2, 0, 0)));
        Assert.True(VectorGeometry.IsParallel(V(1, 2, 3), V(-2, -4, -6)));
        Assert.False(VectorGeometry.IsParallel(V(1, 0, 0), V(0, 1, 0)));
        Assert.True(VectorGeometry.IsParallel(V(1, 2), V(2, 4)));
        Assert.True(VectorGeometry.IsParallel(V(1, 2, 3, 4), V(2, 4, 6, 8)));
        Assert.False(VectorGeometry.IsParallel(V(1, 2, 3, 4), V(2, 4, 6, 9)));
        Assert.True(VectorGeometry.IsParallel(V(0, 0, 0), V(1, 2, 3)));
        var x = Expression.Variable("x");
        var sym = new Vector(x, x + x, C(0));
        Assert.True(VectorGeometry.IsParallel(sym, V(1, 2, 0), EvaluationContext.Of(x.Is(7))));
    }

    [Fact]
    public void IsOrthogonal_Vectors()
    {
        Assert.True(VectorGeometry.IsOrthogonal(V(1, 2, 3), V(3, 0, -1)));
        Assert.False(VectorGeometry.IsOrthogonal(V(1, 2, 3), V(1, 0, 0)));
    }

    [Fact]
    public void Line_ContainsPoint()
    {
        var line = new VectorGeometry.ParametricLine(V(1, 2, 3), V(1, 1, 1));
        Assert.True(line.ContainsPoint(V(3, 4, 5)));
        Assert.True(line.ContainsPoint(V(1, 2, 3)));
        Assert.False(line.ContainsPoint(V(3, 4, 6)));
    }

    [Fact]
    public void IntersectionOfPlanes_ReturnsALineOnBothPlanes()
    {
        var p1 = new VectorGeometry.Plane(V(3, 0, 0), V(1, 1, 1));   // x + y + z = 3
        var p2 = new VectorGeometry.Plane(V(0, 0, 0), V(1, -1, 0));  // x - y = 0
        var line = VectorGeometry.IntersectionOfPlanes(p1, p2);
        Assert.NotNull(line);
        Assert.True(VectorGeometry.IsParallel(line!.Direction, V(1, 1, -2)));
        foreach (var t in new[] { 0, 1, -2 })
        {
            var pt = line.GetPoint(C(t));
            Assert.True(p1.ContainsPoint(pt));
            Assert.True(p2.ContainsPoint(pt));
        }
        Assert.Equal(new Rational(1), Val(line.Point[0]));

        var parallel = new VectorGeometry.Plane(V(0, 0, 1), V(0, 0, 2));
        Assert.Null(VectorGeometry.IntersectionOfPlanes(new VectorGeometry.Plane(V(0, 0, 0), V(0, 0, 1)), parallel));
    }

    [Fact]
    public void Projection_AndReflection_OnPlanes()
    {
        var plane = new VectorGeometry.Plane(V(0, 0, 1), V(0, 0, 1));
        var foot = VectorGeometry.ProjectPointOntoPlane(V(1, 2, 3), plane);
        Assert.Equal([1, 2, 1], foot.Elements.Select(e => (int)Val(e).Numerator));
        var skew = VectorGeometry.ProjectPointOntoPlane(V(1, 1, 1), new VectorGeometry.Plane(V(0, 0, 0), V(1, 1, 1)));
        Assert.True(Val(skew[0]).IsZero && Val(skew[1]).IsZero && Val(skew[2]).IsZero);

        var reflected = VectorGeometry.ReflectVectorAcrossPlane(V(1, 2, 3), V(0, 0, 2));
        Assert.Equal([1, 2, -3], reflected.Elements.Select(e => (int)Val(e).Numerator));
    }

    [Fact]
    public void DistanceToPlane_AndLine()
    {
        var plane = new VectorGeometry.Plane(V(0, 0, 0), V(0, 3, 4));
        Assert.Equal(new Rational(8), Val(plane.DistanceToPoint(V(0, 0, 10))));
        var line = new VectorGeometry.ParametricLine(V(0, 0, 0), V(0, 0, 1));
        Assert.Equal(new Rational(5), Val(line.DistanceToPoint(V(3, 4, 7))));
        var parallel = new VectorGeometry.ParametricLine(V(3, 4, 0), V(0, 0, 2));
        Assert.Equal(new Rational(5), Val(VectorGeometry.DistanceBetweenParallelLines(line, parallel)));
        var angle = VectorGeometry.AngleBetweenVectors(V(1, 0, 0), V(1, 1, 0));
        Assert.True(Rational.Abs(Val(angle) - RationalMath.Pi() / 4) < Tol);
    }
}
