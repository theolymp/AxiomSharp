using AxiomSharp.LinearAlgebra;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/linear-algebra.md.</summary>
public class LinearAlgebraExamples
{
    private static readonly Dictionary<string, Rational> NoVars = new();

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
    private static Rational Val(Expression e) => e.Evaluate(NoVars);
    private static Rational[] Flat(Matrix m) =>
        [.. Enumerable.Range(0, m.Rows).SelectMany(i => Enumerable.Range(0, m.Columns).Select(j => Val(m[i, j])))];
    private static Rational[] Flat(Vector v) => [.. v.Elements.Select(Val)];

    [Fact]
    public void MatrixArithmetic()
    {
        #region MatrixArithmetic
        // Short form: collection-expression literals (rows are vectors, entries are exact integers or Expressions)
        Matrix a = [[1, 2], [3, 4]];
        Matrix b = [[0, 1], [1, 0]];
        Vector v = [1, 1];                // also a tuple: Vector w = (1, 1);

        Matrix product = a * b;           // [[2, 1], [4, 3]]
        Matrix transposed = a.T;          // a.Transpose()
        Expression trace = a.Trace;       // 1 + 4
        Vector image = a * v;             // (3, 7)
        var (row1, row2) = a;             // rows as vectors
        var (px, py) = image;             // components

        // Alternatives: text, and the explicit array form
        var aText = Matrix.Parse("[[1, 2], [3, 4]]");
        var aExplicit = new Matrix(new Expression[,] { { 1, 2 }, { 3, 4 } });
        var vExplicit = new Vector(Expression.Constant(1), Expression.Constant(1));
        #endregion

        Assert.Equal(Flat(a), Flat(aExplicit));
        Assert.Equal(Flat(a), Flat(aText));
        Assert.Equal(new Rational(11), Val(row1 * row2));
        Assert.Equal(new Rational(3), Val(px));
        Assert.Equal(new Rational(7), Val(py));
        Assert.Equal(Flat(image), Flat(aExplicit * vExplicit));

        Assert.Equal(new Rational[] { 2, 1, 4, 3 }, Flat(product));
        Assert.Equal(new Rational[] { 1, 3, 2, 4 }, Flat(transposed));
        Assert.Equal(new Rational(5), Val(trace));
        Assert.Equal(new Rational[] { 3, 7 }, Flat(image));
    }

    [Fact]
    public void DeterminantAndInverse()
    {
        #region DeterminantAndInverse
        // det by Laplace expansion along the first row, inverse via the adjugate
        Matrix b = [[2, 1, 1], [1, 3, 2], [1, 0, 0]];
        Expression det = b.Det;                  // -1 (same as b.Determinant)
        Matrix inv = b.Inverse;                  // (1/det) * adj(B)
        Matrix check = b * inv;                  // identity
        Matrix cube = b.Pow(3);                  // B^3

        // linear system B x = (1, 2, 3): A.Solve(rhs) reports unique / infinite / none, .Unique is the solution
        Vector rhs = [1, 2, 3];
        Vector x = b.Solve(rhs).Unique;
        #endregion

        Assert.Equal(Flat(b * b * b), Flat(cube));
        Assert.Equal(Flat(b * x), Flat(rhs));

        Assert.Equal(new Rational(-1), Val(det));
        Assert.Equal(new Rational[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 }, Flat(check));
    }

    [Fact]
    public void SymbolicMatrix()
    {
        #region SymbolicMatrix
        var x = Expression.Variable("x");
        var a = new Matrix(new Expression[,] { { x, C(1) }, { C(2), x } });

        Expression det = a.Determinant;          // x*x - 1*2, stays symbolic
        var at3 = new Dictionary<string, Rational> { ["x"] = 3 };
        Rational value = det.Evaluate(at3);      // 9 - 2 = 7
        #endregion

        Assert.Equal(new Rational(7), value);
        Assert.Contains("x", det.GetVariables());
    }

    [Fact]
    public void VectorProducts()
    {
        #region VectorProducts
        var a = new Vector(C(1), C(2), C(3));
        var b = new Vector(C(4), C(5), C(6));
        var c = new Vector(C(0), C(0), C(1));

        Expression dot = a.DotProduct(b);                 // 4 + 10 + 18 = 32
        Vector cross = a.CrossProduct(b);                 // (-3, 6, -3)
        Expression triple = VectorGeometry.TripleScalarProduct(a, b, c); // a . (b x c) = -3
        bool coplanar = VectorGeometry.AreCoplanar(a, b, c);            // false
        #endregion

        Assert.Equal(new Rational(32), Val(dot));
        Assert.Equal(new Rational[] { -3, 6, -3 }, Flat(cross));
        Assert.Equal(new Rational(-3), Val(triple));
        Assert.False(coplanar);
    }

    [Fact]
    public void LinesAndPlanes()
    {
        #region LinesAndPlanes
        // plane through (0,0,1) with normal (0,0,1): z = 1;  line through the origin along (1,1,1)
        var plane = new VectorGeometry.Plane(new Vector(C(0), C(0), C(1)), new Vector(C(0), C(0), C(1)));
        var line = new VectorGeometry.ParametricLine(new Vector(C(0), C(0), C(0)), new Vector(C(1), C(1), C(1)));

        Vector? hit = VectorGeometry.IntersectionLineAndPlane(line, plane);   // (1, 1, 1)
        var (_, _, _, d) = plane.GetGeneralForm();                            // 0x + 0y + 1z + d = 0, d = -1
        bool onPlane = plane.ContainsPoint(new Vector(C(5), C(7), C(1)));     // true
        Vector foot = VectorGeometry.ProjectPointOntoLine(
            new Vector(C(2), C(0), C(0)), line);                              // (2/3, 2/3, 2/3)
        #endregion

        Assert.NotNull(hit);
        Assert.Equal(new Rational[] { 1, 1, 1 }, Flat(hit!));
        Assert.Equal(new Rational(-1), Val(d));
        Assert.True(onPlane);
        Assert.Equal(new[] { new Rational(2, 3), new Rational(2, 3), new Rational(2, 3) }, Flat(foot));
    }

    [Fact]
    public void LuAndRank()
    {
        #region LuAndRank
        var a = M(new[,] { { 2, 1 }, { 4, 5 } });
        var lu = Decompositions.LU(a);                 // A = L U (no pivoting is performed)
        Matrix back = lu.L * lu.U;

        int rank = M(new[,] { { 1, 2 }, { 3, 4 } }).ComputeRank();         // full rank: 2
        #endregion

        Assert.Equal(Flat(a), Flat(back));
        Assert.Equal(new Rational[] { 1, 0, 2, 1 }, Flat(lu.L));
        Assert.Equal(2, rank);
    }

    [Fact]
    public void ExactPredicatesAndRank()
    {
        #region ExactPredicates
        var u = new Vector(C(1), C(0), C(0));
        var w = new Vector(C(2), C(0), C(0));

        bool parallel = VectorGeometry.IsParallel(u, w);                         // true: u x w = 0, no square root needed
        Expression rankBound = M(new[,] { { 1, 2 }, { 2, 4 } }).Rank;          // 1: the second row is twice the first
        int rankElim = M(new[,] { { 1, 2 }, { 2, 4 } }).ComputeRank();         // 1, as an int

        var plane1 = new VectorGeometry.Plane(new Vector(C(0), C(0), C(0)), new Vector(C(0), C(0), C(1)));   // z = 0
        var plane2 = new VectorGeometry.Plane(new Vector(C(0), C(0), C(0)), new Vector(C(1), C(0), C(0)));   // x = 0
        var intersection = VectorGeometry.IntersectionOfPlanes(plane1, plane2);   // the y axis
        bool onLine = new VectorGeometry.ParametricLine(u, w).ContainsPoint(new Vector(C(5), C(0), C(0)));
        Vector reflected = VectorGeometry.ReflectVectorAcrossPlane(new Vector(C(1), C(2), C(3)), plane1.Normal);  // (1, 2, -3)
        Matrix hadamard = MatrixOperations.HadamardProduct(M(new[,] { { 1, 1 }, { 1, 1 } }), M(new[,] { { 1, 2 }, { 3, 4 } }));
        #endregion

        Assert.True(parallel);
        Assert.Equal(new Rational(1), Val(rankBound));
        Assert.Equal(1, rankElim);
        Assert.NotNull(intersection);
        Assert.True(VectorGeometry.IsParallel(intersection!.Direction, new Vector(C(0), C(1), C(0))));
        Assert.True(onLine);
        Assert.Equal(new Rational[] { 1, 2, -3 }, Flat(reflected));
        Assert.Equal(new Rational[] { 1, 2, 3, 4 }, Flat(hadamard));
        Assert.True(VectorGeometry.IsParallel(new Vector(C(1), C(2)), new Vector(C(2), C(4))));
    }

    [Fact]
    public void GaussianEliminationWithSteps()
    {
        #region GaussianEliminationSteps
        var a = M(new[,] { { 0, 1, 2 }, { 1, 1, 1 }, { 2, 3, 4 } });

        // every row operation is reported as a step with the intermediate matrix in LaTeX
        Solution<RowEchelon> s = Steps.Capture(() => LinearSystems.RowReduce(a));
        int rank = s.Value.Rank;                                   // 2
        string firstStep = s.Steps[1].Description;                 // "The entry in row 1, column 1 is zero: exchange rows 1 and 2"

        var solution = LinearSystems.Solve(M(new[,] { { 1, 1 }, { 1, -1 } }), new Vector(C(3), C(1)));
        Vector x = solution.Particular!;                           // (2, 1)
        #endregion

        Assert.Equal(2, rank);
        Assert.Contains("exchange rows 1 and 2", firstStep);
        Assert.True(s.Steps.Count > 4);
        Assert.Equal(new Rational[] { 2, 1 }, Flat(x));
    }

    [Fact]
    public void EigenvaluesExactAndApproximate()
    {
        #region EigenvaluesExample
        // [[2,1],[1,2]]: characteristic polynomial l^2 - 4l + 3, rational roots 1 and 3
        var exact = Decompositions.Eigenvalues(M(new[,] { { 2, 1 }, { 1, 2 } }));
        // [[1,1],[1,0]]: roots (1 -+ sqrt 5) / 2 stay an exact expression with a square root
        var golden = Decompositions.Eigenvalues(M(new[,] { { 1, 1 }, { 1, 0 } }));
        Rational phi = golden.Eigenvalues[1].Evaluate(NoVars);     // 1.6180339887...
        #endregion

        Assert.Equal(new Rational(1), Val(exact.Eigenvalues[0]));
        Assert.Equal(new Rational(3), Val(exact.Eigenvalues[1]));
        Assert.True(Rational.Abs(phi - (1 + RationalMath.Sqrt(new Rational(5))) / 2) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void ParameterCasesExample()
    {
        #region ParameterCases
        var t = Expression.Variable("t");
        // A(t) = [[t, 1, 1], [1, t, 1], [1, 1, t]], det A = (t - 1)^2 (t + 2)
        var a = new Matrix(new[,] { { t, C(1), C(1) }, { C(1), t, C(1) }, { C(1), C(1), t } });
        var ranks = ParametricLinearSystems.RankCases(a, t);
        // t - 1 = 0: rank 1;  t + 2 = 0: rank 2;  otherwise (Condition null): rank 3

        // x + y + z = 1, ..., with right-hand side (1, t, t^2): solvable for t = 1 (infinitely many), not for t = -2
        var cases = ParametricLinearSystems.SolveCases(a, new Vector([C(1), t, t * t]), t);

        // the division-free Berkowitz algorithm gives the characteristic polynomial of a symbolic matrix
        var chi = Decompositions.CharacteristicPolynomial(a);                 // (lambda - t)^3 - 3(lambda - t) - 2, expanded
        #endregion

        Assert.Equal([1, 2, 3], ranks.Select(c => c.Rank).Order());
        Assert.Equal(1, ranks.Single(c => c.Condition is { } f && f.Factor.Coefficients.SequenceEqual([-1, 1])).Rank);
        Assert.Equal(LinearSystemKind.Infinite, cases.Single(c => c.Condition is { } f && f.Factor.Coefficients.SequenceEqual([-1, 1])).Kind);
        Assert.Equal(LinearSystemKind.Inconsistent, cases.Single(c => c.Condition is { } f && f.Factor.Coefficients.SequenceEqual([2, 1])).Kind);
        Assert.Equal(LinearSystemKind.Unique, cases.Single(c => c.Condition is null).Kind);
        // at t = 4, lambda = 7: (7 - 4)^3 - 3 (7 - 4) - 2 = 16
        Assert.Equal(new Rational(16), chi.Evaluate(("t", 4), ("lambda", 7)));
    }

    [Fact]
    public void SymbolicCubicEigenvaluesExample()
    {
        #region SymbolicCubicEigenvalues
        var a = Expression.Variable("a");
        // symmetric [[a,1,0],[1,a,1],[0,1,a]]: p = -2, q = 0, Delta = p^3/27 = -8/27 < 0, three real eigenvalues a, a ± sqrt2
        var m = new Matrix(new[,] { { a, C(1), C(0) }, { C(1), a, C(1) }, { C(0), C(1), a } });
        var cubic = Decompositions.SymbolicCubicEigenvalues(m);    // Trace, P, Q, Discriminant, Cardano, Trigonometric
        var eig = Decompositions.Eigenvalues(m);                   // lambda = a is a root: a, a - sqrt2, a + sqrt2 (cubic.Factored), eigenvectors r1 × r2
        var at5 = eig.Eigenvalues.Elements.Select(l => l.Evaluate(("a", 5))).Order().ToList();   // 5 - sqrt2, 5, 5 + sqrt2
        #endregion

        Assert.Equal(new Rational(-8, 27), cubic.Discriminant.Evaluate(("a", 5)));
        var s2 = RationalMath.Sqrt(2, 40);
        var tol = Rational.Pow(10, -20);
        Assert.True(Rational.Abs(at5[0] - (5 - s2)) < tol);
        Assert.True(Rational.Abs(at5[1] - 5) < tol);
        Assert.True(Rational.Abs(at5[2] - (5 + s2)) < tol);
    }

    [Fact]
    public void SymbolicEigenvaluesLargeExample()
    {
        #region SymbolicEigenvaluesLarge
        var a = Expression.Variable("a");
        // a I + path graph P4: with lambda = a + mu the polynomial is mu^4 - 3 mu^2 + 1 = (mu^2 - mu - 1)(mu^2 + mu - 1)
        var m = new Matrix(new[,] { { a, C(1), C(0), C(0) }, { C(1), a, C(1), C(0) }, { C(0), C(1), a, C(1) }, { C(0), C(0), C(1), a } });
        var spectrum = Decompositions.SymbolicEigenvalues(m);      // a ± (1 ± sqrt5)/2, IsComplete = true
        var at5 = spectrum.Eigenvalues.Select(l => l.Evaluate(("a", 5))).Order().ToList();   // 5 ± 1.618.., 5 ± 0.618..
        #endregion

        Assert.True(spectrum.IsComplete);
        var r5 = RationalMath.Sqrt(5, 40);
        var tol = Rational.Pow(10, -20);
        Assert.True(Rational.Abs(at5[0] - (5 - (1 + r5) / 2)) < tol);
        Assert.True(Rational.Abs(at5[3] - (5 + (1 + r5) / 2)) < tol);
    }

    [Fact]
    public void OrthogonalQrAndPolarExample()
    {
        #region OrthogonalQrAndPolar
        var a = new Matrix(new Expression[,] { { 1, 2 }, { 2, 4 } });// rank 1: the thin QR refuses it
        var (q, r) = Decompositions.OrthogonalQR(a);             // Q orthogonal with sqrt(5), R = [[sqrt5, 2 sqrt5], [0, 0]]
        var polar = Decompositions.Polar(new Matrix(new Expression[,] { { 1, 1 }, { 0, 1 } }));   // U = [[2, 1], [-1, 2]] / sqrt5
        var t = Expression.Variable("t");                          // a real letter
        var letters = Decompositions.Polar(new Matrix(new Expression[,] { { t, 1 }, { 0, 1 } }));   // Conditions: det = t
        #endregion

        Assert.Equal("t", Assert.Single(letters.Conditions).ToString());
        var tol = Rational.Pow(10, -20);
        var root5 = RationalMath.Sqrt(5, 40);
        Assert.True(Rational.Abs(r[0, 1].Evaluate() - 2 * root5) < tol);
        Assert.True(Rational.Abs(q[1, 0].Evaluate() - 2 / root5) < tol);
        Assert.True(Rational.Abs(polar.U[0, 1].Evaluate() - 1 / root5) < tol);
        Assert.True(Rational.Abs(polar.H[1, 1].Evaluate() - 3 / root5) < tol);
    }

    [Fact]
    public void StructuredEigenvaluesExample()
    {
        #region StructuredEigenvalues
        var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));
        var m = new Matrix(new[,] { { a, b, b, b, b }, { b, a, b, b, b }, { b, b, a, b, b }, { b, b, b, a, b }, { b, b, b, b, a } });
        var eigen = Decompositions.Eigenvalues(m);        // a - b (four times) and a + 4b, with eigenvectors

        var skew = new Matrix(new[,] { { a, b, 0, 0 }, { 0, a, b, 0 }, { 0, 0, a, b }, { -b, 0, 0, a } });
        var turned = Decompositions.SymbolicEigenvalues(skew);   // a + b w over the four roots of w^4 = -1
        #endregion

        var values = Enumerable.Range(0, 5).Select(k => eigen.Eigenvalues[k].Evaluate(("a", 7), ("b", 2))).Order().ToList();
        Assert.Equal([5, 5, 5, 5, 15], values);
        Assert.Equal(4, turned.Eigenvalues.Length);
    }

    [Fact]
    public void SymbolicLeastSquaresExample()
    {
        #region SymbolicLeastSquares
        var t = Expression.Variable("t");
        var a = new Matrix(new Expression[,] { { 1, 0 }, { 1, 1 }, { 1, t } });   // fit a line at x = 0, 1, t
        var x = LinearSystems.LeastSquares(a, new Vector(new Expression[] { 1, 3, 2 * t + 1 }));
        #endregion

        // y = 2x + 1 goes through all three points
        Assert.Equal(1, x[0].Evaluate(("t", 5)));
        Assert.Equal(2, x[1].Evaluate(("t", 5)));
    }

    [Fact]
    public void SymbolicDefectiveExample()
    {
        #region SymbolicDefective
        var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));
        Matrix m = [[a, b], [0, a]];          // a twice; one eigenvector where b != 0
        var eigen = Decompositions.Eigenvalues(m);                   // IsComplete = false
        var space = eigen.Eigenspaces[0];                            // algebraic 2, geometric 1
        var chain = space.Chains[0];                                 // (A - aI) chain[0] = 0, (A - aI) chain[1] = chain[0]
        var condition = eigen.Conditions[0];                         // b: must not vanish
        #endregion

        Assert.False(eigen.IsComplete);
        Assert.Equal((2, 1), (space.AlgebraicMultiplicity, space.GeometricMultiplicity));
        Assert.Equal("b", condition.ToString());
        var env = new Dictionary<string, Rational> { ["a"] = 3, ["b"] = 5 };
        // at a = 3, b = 5: N = A - aI = [[0, 5], [0, 0]], so N (u, v) = (5 v, 0)
        Assert.Equal(Rational.Zero, chain[0][1].Evaluate(env));
        Assert.Equal(chain[0][0].Evaluate(env), 5 * chain[1][1].Evaluate(env));
    }

    [Fact]
    public void SymbolicJordanExample()
    {
        #region SymbolicJordan
        var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));
        Matrix m = [[a, b], [0, a]];
        var jordan = Spectral.Jordan(m);                             // one block J_2(a), where b != 0
        Matrix check = m * jordan.P - jordan.P * jordan.J;           // zero: A P = P J
        #endregion

        Assert.Equal(2, Assert.Single(jordan.Blocks).Size);
        Assert.Equal("b", Assert.Single(jordan.Conditions).ToString());
        Assert.All(check.Elements.Cast<Expression>(), x => Assert.True(x.Expand().Simplify().IsZero));
    }

    [Fact]
    public void UserMatrixFunctionExample()
    {
        #region UserMatrixFunction
        // f(x) = arctan x on the Jordan block [[1, 1], [0, 1]]: f(A) = [[f(1), f'(1)], [0, f(1)]] with f'(x) = 1/(1 + x^2)
        var x = Expression.Variable("x");
        Expression f = new FunctionExpression("arctan", x);
        var a = new Matrix(new[,] { { C(1), C(1) }, { C(0), C(1) } });
        var arctanA = MatrixFunctions.Apply(a,
            (lambda, k) => Enumerable.Range(0, k).Aggregate(f, (g, _) => AxiomSharp.Calculus.SymbolicDifferentiation.Differentiate(g, "x"))
                .Substitute(x, lambda.ToExpression()),
            @"\arctan A");
        // [[pi/4, 1/2], [0, pi/4]]
        #endregion

        Assert.Equal(new Rational(1, 2), arctanA[0, 1].Evaluate(NoVars));
        Assert.True(Rational.Abs(arctanA[0, 0].Evaluate(NoVars) - RationalMath.Pi() / 4) < new Rational(1, 1_000_000_000_000));
        Assert.Equal(Rational.Zero, arctanA[1, 0].Evaluate(NoVars));
    }

    [Fact]
    public void MatrixTypesettingExample()
    {
        #region MatrixTypesetting
        var a = Expression.Variable("a");
        var m = new Matrix(new[,] { { C(1) / C(2), a }, { C(0), C(3) } });
        string latex = m.ToLatex();    // \begin{pmatrix}\frac{1}{2} & a \\ 0 & 3\end{pmatrix}
        string typst = m.ToTypst();    // mat(delim: "(", frac(1, 2), a; 0, 3)
        string mathMl = m.ToMathMl();  // <math ...><mrow>( <mtable> ... ) </mrow></math>; a Vector prints as a one-column matrix
        #endregion

        Assert.Equal(@"\begin{pmatrix}\frac{1}{2} & a \\ 0 & 3\end{pmatrix}", latex);
        Assert.Equal("mat(delim: \"(\", frac(1, 2), a; 0, 3)", typst);
        Assert.Contains("<mtable>", mathMl);
    }

    [Fact]
    public void ExactRationalSvd()
    {
        #region ExactRationalSvd
        Matrix<Rational> a = [[3, 0], [4, 5]];

        var (u, sigma, v) = a.SVD()!;          // sigma = diag(3 sqrt 5, sqrt 5)
        #endregion

        // A^T A = [[25, 20], [20, 25]] has the eigenvalues 45 and 5
        Assert.Equal(45, (sigma[0, 0] * sigma[0, 0]).Evaluate().ToDouble(), 10);
        Assert.Equal(5, (sigma[1, 1] * sigma[1, 1]).Evaluate().ToDouble(), 10);
        Assert.Equal(2, u.Rows);
        Assert.Equal(2, v.Rows);
    }
}
