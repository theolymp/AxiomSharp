using AxiomSharp.AlgebraicStructures.CategoryTheory;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class LieGroupSeriesTests
{
    private static Matrix<Rational> M(params int[][] rows)
    {
        return Matrix<Rational>.FromFunction(rows.Length, rows[0].Length, (i, j) => rows[i][j]);
    }

    [Fact]
    public void ExponentialAndLogarithmOfNilpotentAreExact()
    {
        // N = shift matrix, N^3 = 0: e^N = I + N + N^2/2 = [[1,1,1/2],[0,1,1],[0,0,1]]
        var gl = new GeneralLinearGroup(3);
        var n = M([0, 1, 0], [0, 0, 1], [0, 0, 0]);
        var exp = gl.ExponentialWithBound(n);
        Assert.True(exp.IsExact);
        // I + N + N^2/2
        var expected = Matrix<Rational>.FromRows([1, 1, new Rational(1, 2)], [0, 1, 1], [0, 0, 1]);
        Assert.Equal(expected, exp.Value);
        // log(I + X), X = N + N^2/2, X^2 = N^2, X^3 = 0: X - X^2/2 = N
        var log = gl.LogarithmWithBound(exp.Value);
        Assert.True(log.IsExact);
        Assert.Equal(n, log.Value);
    }

    [Fact]
    public void ExponentialSeriesHasAProvenBound()
    {
        // A = diag(1, 0): e^A = diag(e, 1); e is compared with an independent 40-digit value
        var a = M([1, 0], [0, 0]);
        var result = new GeneralLinearGroup(2).ExponentialWithBound(a, EvaluationContext.Empty.WithDigits(20));
        Assert.False(result.IsExact);
        Assert.True(result.ErrorBound < Rational.Pow(10, -20));
        Assert.True(Rational.Abs(result.Value[0, 0] - RationalMath.Exp(1, 40)) <= result.ErrorBound);
        Assert.Equal(Rational.One, result.Value[1, 1]);
        // log(diag(1/2, 1)) = diag(-ln 2, 0); ‖A - I‖∞ = 1/2 < 1
        var log = new GeneralLinearGroup(2).LogarithmWithBound(M([1, 0], [0, 1]).Subtract(M([1, 0], [0, 0]).ScalarMultiply(new Rational(1, 2))));
        Assert.True(Rational.Abs(log.Value[0, 0] + RationalMath.Ln(2, 40)) <= log.ErrorBound);
        // 3I is neither unipotent nor close to I: inverse scaling and squaring gives ln 3 * I
        var log3 = new GeneralLinearGroup(2).LogarithmWithBound(M([3, 0], [0, 3]));
        Assert.True(log3.ErrorBound < Rational.Pow(10, -30));
        Assert.True(Rational.Abs(log3.Value[0, 0] - RationalMath.Ln(3, 50)) <= log3.ErrorBound);
        Assert.True(Rational.Abs(log3.Value[0, 1]) <= log3.ErrorBound);
    }

    [Fact]
    public void LogarithmFarFromIdentity()
    {
        var gl = new GeneralLinearGroup(2);
        // R = [[-7/25, -24/25], [24/25, -7/25]] is the rotation by phi = 2 arctan(4/3) (cos phi = (9-16)/25, sin phi = 24/25),
        // phi ≈ 1.85 > pi/2, ‖R - I‖∞ = 56/25: log R = [[0, -phi], [phi, 0]]
        var r = M([-7, -24], [24, -7]).ScalarMultiply(new Rational(1, 25));
        var log = gl.LogarithmWithBound(r);
        var phi = 2 * RationalMath.Atan(new Rational(4, 3), 50);
        Assert.True(log.ErrorBound < Rational.Pow(10, -30));
        Assert.True(Rational.Abs(log.Value[1, 0] - phi) <= log.ErrorBound);
        Assert.True(Rational.Abs(log.Value[0, 1] + phi) <= log.ErrorBound);
        Assert.True(Rational.Abs(log.Value[0, 0]) <= log.ErrorBound);
        // through SO(2) as well
        Assert.True(Rational.Abs(new OrthogonalGroup(2, special: true).Logarithm(r)[1, 0] - phi) < Rational.Pow(10, -30));

        // Jordan block [[2, 1], [0, 2]] = 2 (I + N/2): log = ln 2 I + N/2
        var jordan = gl.LogarithmWithBound(M([2, 1], [0, 2]), EvaluationContext.Empty.WithDigits(25));
        Assert.True(jordan.ErrorBound < Rational.Pow(10, -25));
        Assert.True(Rational.Abs(jordan.Value[0, 0] - RationalMath.Ln(2, 40)) <= jordan.ErrorBound);
        Assert.True(Rational.Abs(jordan.Value[0, 1] - new Rational(1, 2)) <= jordan.ErrorBound);
        Assert.True(Rational.Abs(jordan.Value[1, 0]) <= jordan.ErrorBound);

        // a non-normal 3x3 matrix with eigenvalues 1, 4, 9 (upper triangular): exp(log A) = A within the bound
        var a = M([1, 2, 0], [0, 4, 1], [0, 0, 9]);
        var la = gl3.LogarithmWithBound(a);
        Assert.True(Rational.Abs(la.Value[1, 1] - RationalMath.Ln(4, 50)) <= la.ErrorBound);
        Assert.True(Rational.Abs(la.Value[2, 2] - RationalMath.Ln(9, 50)) <= la.ErrorBound);
        Assert.True(Rational.Abs(la.Value[0, 0]) <= la.ErrorBound);
        var back = gl3.ExponentialWithBound(la.Value, EvaluationContext.Empty.WithDigits(30)).Value;
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                Assert.True(Rational.Abs(back[i, j] - a[i, j]) < Rational.Pow(10, -25));
            }
        }

        // eigenvalue -1 (rotation by pi) and a negative real eigenvalue: no real principal logarithm
        Assert.Throws<ArgumentException>(() => gl.Logarithm(M([-1, 0], [0, -1])));
        Assert.Throws<ArgumentException>(() => gl.Logarithm(M([2, 0], [0, -3])));
    }

    [Fact]
    public void LogarithmWithNormOfAMinusINearOne()
    {
        // A = [[101, 99], [99, 101]]/200 has ‖A - I‖∞ = 99/100 and eigenvalues 1 (vector (1, 1)) and 1/100 (vector (1, -1)),
        // so log A = ln(1/100)/2 * [[1, -1], [-1, 1]] = ln 10 * [[-1, 1], [1, -1]].
        // The plain series of log(I + X) needs several thousand terms here.
        var a = M([101, 99], [99, 101]).ScalarMultiply(new Rational(1, 200));
        var log = new GeneralLinearGroup(2).LogarithmWithBound(a);
        Assert.True(log.Terms < 500, $"{log.Terms} terms");
        Assert.True(log.ErrorBound < Rational.Pow(10, -30));
        var ln10 = RationalMath.Ln(10, 50);
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Assert.True(Rational.Abs(log.Value[i, j] - (i == j ? -ln10 : ln10)) <= log.ErrorBound);
            }
        }

        var back = MatrixSeries.Exp(log.Value, EvaluationContext.Empty.WithDigits(35)).Value;
        Assert.True(Rational.Abs(back[0, 1] - a[0, 1]) < Rational.Pow(10, -29));
    }

    [Fact]
    public void LogarithmOfNonNormalMatrices()
    {
        // upper triangular [[l, c], [0, m]]: log = [[ln l, c (ln m - ln l)/(m - l)], [0, ln m]] (divided difference)
        var gl = new GeneralLinearGroup(2);
        // l = 6/5, m = 4/5, c = 1/5, ‖A - I‖∞ = 2/5 (direct series): the corner is (1/5) ln(2/3)/(-2/5) = ln(3/2)/2
        var near = gl.LogarithmWithBound(Matrix<Rational>.FromRows([new Rational(6, 5), new Rational(1, 5)], [0, new Rational(4, 5)]));
        Assert.True(near.ErrorBound < Rational.Pow(10, -30));
        Assert.True(Rational.Abs(near.Value[0, 1] - RationalMath.Ln(new Rational(3, 2), 50) / 2) <= near.ErrorBound);
        // l = 1, m = 101/100, c = 100: the corner is 100 ln(101/100) * 100
        var far = gl.LogarithmWithBound(Matrix<Rational>.FromRows([1, 100], [0, new Rational(101, 100)]));
        Assert.True(far.ErrorBound < Rational.Pow(10, -30));
        Assert.True(Rational.Abs(far.Value[0, 1] - 10000 * RationalMath.Ln(new Rational(101, 100), 60)) <= far.ErrorBound);
    }

    private static readonly GeneralLinearGroup gl3 = new(3);

    [Fact]
    public void ClosedFormExponentialFromLinearAlgebra()
    {
        // J = [[0,1],[-1,0]]: e^{Jt} = [[cos t, sin t], [-sin t, cos t]]; at t = 1 compare with the series
        var j = M([0, 1], [-1, 0]);
        var closed = new GeneralLinearGroup(2).ExponentialClosedForm(j, Expression.Variable("t"));
        var at1 = new Dictionary<string, Rational> { ["t"] = 1 };
        var series = new GeneralLinearGroup(2).ExponentialWithBound(j);
        var cos1 = RationalMath.Cos(1, 40);
        var sin1 = RationalMath.Sin(1, 40);
        Assert.True(Rational.Abs(closed[0, 0].Evaluate(at1) - cos1) < Rational.Pow(10, -25));
        Assert.True(Rational.Abs(closed[0, 1].Evaluate(at1) - sin1) < Rational.Pow(10, -25));
        Assert.True(Rational.Abs(series.Value[1, 0] + sin1) <= series.ErrorBound + Rational.Pow(10, -39));
    }

    [Fact]
    public void CayleyTransformGivesExactRotations()
    {
        // A = [[0,-1/2],[1/2,0]]: (I - A)^{-1} = 4/5 [[1,-1/2],[1/2,1]], Q = 4/5 [[3/4,-1],[1,3/4]] = [[3/5,-4/5],[4/5,3/5]]
        var so2 = new OrthogonalGroup(2, special: true);
        var a = Matrix<Rational>.FromRows([0, new Rational(-1, 2)], [new Rational(1, 2), 0]);
        var q = so2.Cayley(a);
        var expected = M([3, -4], [4, 3]).ScalarMultiply(new Rational(1, 5));
        Assert.Equal(expected, q);
        Assert.True(so2.IsSpecialOrthogonal(q));
        Assert.Equal(a, so2.InverseCayley(q));
        // the reflection diag(1, -1) is in O(2) but not in SO(2), and has no logarithm
        var reflection = M([1, 0], [0, -1]);
        Assert.True(new OrthogonalGroup(2).Contains(reflection));
        Assert.False(so2.Contains(reflection));
        Assert.Throws<ArgumentException>(() => new OrthogonalGroup(2).Logarithm(reflection));
        // -I has the eigenvalue -1: no Cayley parameter
        Assert.Throws<ArgumentException>(() => so2.InverseCayley(M([-1, 0], [0, -1])));
    }
}

public class CategoryPopulationTests
{
    [Fact]
    public void GroupCategoryContainsAllCyclicHomomorphisms()
    {
        // |Hom(Z_m, Z_n)| = gcd(m, n); over {1,2,3,4,6}^2 the gcds sum to 5 + 8 + 9 + 10 + 14 = 46
        var grp = CategoryExamples.GroupCategory();
        Assert.Equal(5, grp.Objects.Count());
        Assert.Equal(46, grp.Morphisms.Count());
        var z = grp.Objects.ToDictionary(o => o.Id);
        Assert.Equal(["Z4→Z6:x↦0x", "Z4→Z6:x↦3x"], grp.Hom(z["Z4"], z["Z6"]).Select(h => h.Id).Order());
        Assert.True(grp.VerifyAxioms());
        // Z6 -> Z3 (x ↦ x) then Z3 -> Z6 (x ↦ 2x) is x ↦ 2x on Z6; the other way round x ↦ 2x on Z3
        var reduce = grp.Morphisms.Single(h => h.Id == "Z6→Z3:x↦1x");
        var embed = grp.Morphisms.Single(h => h.Id == "Z3→Z6:x↦2x");
        Assert.Equal("Z6→Z6:x↦2x", grp.Compose(embed, reduce).Id);
        Assert.Equal("Z3→Z3:x↦2x", grp.Compose(reduce, embed).Id);
        Assert.Equal(4, embed.Apply(2));
        // x ↦ x is not a homomorphism Z4 -> Z6: φ(2 + 2) = φ(0) = 0 but φ(2) + φ(2) = 4
        Assert.Throws<ArgumentException>(() => GroupMorphism.Create<int, int>("bad", z["Z4"], z["Z6"], x => x));
        Assert.Throws<ArgumentException>(() => embed.Apply(5));   // 5 is not in Z3
    }

    [Fact]
    public void ForgetfulFunctorSatisfiesTheFunctorLaws()
    {
        var u = (Functor<GroupObject, GroupMorphism, SetObject, SetMorphism>)CategoryExamples.ForgetfulFunctor();
        Assert.True(u.VerifyFunctorLaws(SetMorphism.ExtensionallyEqual));
        Assert.Equal(6, u.MapObject(u.SourceCategory.Objects.Single(o => o.Id == "Z6")).Elements!.Count);
    }

    [Fact]
    public void VectorSpaceCategoryComposesMatrices()
    {
        var vect = CategoryExamples.VectorSpaceCategory();
        Assert.True(vect.VerifyAxioms(LinearMapMorphism.SameMap));
        var q = vect.Objects.ToDictionary(o => o.Id);
        var iota = vect.Hom(q["Q2"], q["Q3"]).Single(h => h.Id.StartsWith("ι"));
        var pi = vect.Hom(q["Q3"], q["Q2"]).Single(h => h.Id.StartsWith("π"));
        // π ∘ ι = id on Q^2; ι ∘ π = diag(1, 1, 0) is a new map
        Assert.Equal("id_Q2", vect.Compose(pi, iota).Id);
        var e = vect.Compose(iota, pi);
        Assert.Equal([new Rational(4), new Rational(5), Rational.Zero], e.Apply(4, 5, 6));
        var swap = vect.Hom(q["Q2"], q["Q2"]).Single(h => h.Id == "swap:Q2");
        Assert.Equal("id_Q2", vect.Compose(swap, swap).Id);
        Assert.Throws<ArgumentException>(() => vect.Compose(iota, iota));   // Q3 is not Q2
        Assert.Throws<ArgumentException>(() => LinearMapMorphism.FromMatrix("bad", q["Q2"], q["Q3"], new Matrix<Rational>(2, 3)));
    }

    [Fact]
    public void TypedArrowsCheckTypesAndSets()
    {
        var succ = new Arrow<int, int>("succ", x => x + 1);
        var show = new Arrow<int, string>("show", x => $"n={x}");
        Assert.Equal("n=3", succ.Then(show).Apply(2));
        Assert.Equal("n=3", Arrow.Compose(show, succ).Apply(2));
        Assert.Equal("show∘succ", succ.Then(show).Id);
        // on the finite set {0,1,2} the successor leaves the set at 2
        var three = SetObject.Finite("N3", "{0,1,2}", [0, 1, 2]);
        var bounded = new Arrow<int, int>("succ3", x => x + 1, three, three);
        Assert.Equal(2, bounded.Apply(1));
        Assert.Throws<InvalidOperationException>(() => bounded.Apply(2));
        Assert.Throws<ArgumentException>(() => bounded.Apply(7));
        // composing arrows whose objects do not match is rejected even if the types match
        Assert.Throws<ArgumentException>(() => succ.Then(bounded));
        // a string set cannot be the source of an int arrow
        Assert.Throws<ArgumentException>(() => new Arrow<int, int>("bad", x => x, new SetObject("S", "strings", typeof(string))));
        // the untyped SetMorphism.Apply checks the element type
        Assert.Throws<ArgumentException>(() => bounded.ToSetMorphism().Apply("x"));
    }
}

public class TensorIndexNotationTests
{
    private static readonly RationalField Q = RationalField.Instance;

    private static Rational[,] R(int[,] a)
    {
        var r = new Rational[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < a.GetLength(0); i++)
        {
            for (int j = 0; j < a.GetLength(1); j++)
            {
                r[i, j] = a[i, j];
            }
        }

        return r;
    }

    [Fact]
    public void KroneckerDeltaAndTrace()
    {
        var delta = Tensor<Rational>.KroneckerDelta(3, Q);
        // δ^i_j δ^j_k = δ^i_k and δ^i_i = n = 3
        Assert.True(Tensor<Rational>.Einstein("^i_j,^j_k->^i_k", delta, delta).HasSameComponents(delta));
        Assert.Equal(new Rational(3), delta.Einstein("^i_i").ScalarValue);
    }

    [Fact]
    public void LeviCivitaIdentitiesAndDeterminant()
    {
        Assert.Equal(-1, Tensor<Rational>.PermutationSign(1, 0, 2));
        Assert.Equal(1, Tensor<Rational>.PermutationSign(1, 2, 0));
        Assert.Equal(0, Tensor<Rational>.PermutationSign(0, 0, 1));
        var eps = Tensor<Rational>.LeviCivita(3, Q);
        var epsUp = Tensor<Rational>.LeviCivita(3, Q, contravariant: true);
        Assert.Equal(6, eps.Components.Count());   // 3! non-zero components
        // ε_{ijk} ε^{ijk} = 3! = 6
        Assert.Equal(new Rational(6), Tensor<Rational>.Einstein("_ijk,^ijk->", eps, epsUp).ScalarValue);
        // ε_{ijk} ε^{imn} = δ^m_j δ^n_k - δ^n_j δ^m_k (result indices ^mn_jk)
        var lhs = Tensor<Rational>.Einstein("_ijk,^imn->^mn_jk", eps, epsUp);
        var rhs = Tensor<Rational>.FromComponents(2, 2, 3, Q, ix =>
            (ix[0] == ix[2] && ix[1] == ix[3] ? 1 : 0) - (ix[1] == ix[2] && ix[0] == ix[3] ? 1 : 0));
        Assert.True(lhs.HasSameComponents(rhs));
        // det with columns c0 = (2,1,0), c1 = (1,3,1), c2 = (0,1,4): 2(12 - 1) - 1(4 - 0) + 0 = 18
        var c0 = Tensor<Rational>.Vector(Q, 2, 1, 0);
        var c1 = Tensor<Rational>.Vector(Q, 1, 3, 1);
        var c2 = Tensor<Rational>.Vector(Q, 0, 1, 4);
        Assert.Equal(new Rational(18), Tensor<Rational>.Einstein("_ijk,^i,^j,^k->", eps, c0, c1, c2).ScalarValue);
    }

    [Fact]
    public void MatrixProductInIndexNotation()
    {
        // [[1,2],[3,4]]·[[0,1],[1,0]] = [[2,1],[4,3]]
        var a = Tensor<Rational>.Mixed11(Q, R(new[,] { { 1, 2 }, { 3, 4 } }));
        var b = Tensor<Rational>.Mixed11(Q, R(new[,] { { 0, 1 }, { 1, 0 } }));
        var ab = Tensor<Rational>.Einstein("^i_j,^j_k->^i_k", a, b);
        Assert.True(ab.HasSameComponents(Tensor<Rational>.Mixed11(Q, R(new[,] { { 2, 1 }, { 4, 3 } }))));
        // a repeated upper label violates the convention
        Assert.Throws<ArgumentException>(() => Tensor<Rational>.Einstein("^i_j,^i_k->^j_k", a, b));
        Assert.Throws<ArgumentException>(() => Tensor<Rational>.Einstein("^i_j,^j_k->^i", a, b));   // free k missing
    }

    [Fact]
    public void RaisingAndLoweringWithAMetric()
    {
        // Minkowski metric diag(-1,1,1,1): v_μ = (-2,1,0,3) for v^μ = (2,1,0,3), v^μ v_μ = -4 + 1 + 0 + 9 = 6
        var eta = Tensor<Rational>.Covariant2(Q, R(new[,] { { -1, 0, 0, 0 }, { 0, 1, 0, 0 }, { 0, 0, 1, 0 }, { 0, 0, 0, 1 } }));
        var v = Tensor<Rational>.Vector(Q, 2, 1, 0, 3);
        var lowered = v.LowerIndex(0, eta);
        Assert.Equal([new Rational(-2), new Rational(1), Rational.Zero, new Rational(3)], Enumerable.Range(0, 4).Select(i => lowered[i]));
        Assert.Equal(new Rational(6), Tensor<Rational>.Einstein("^a,_a->", v, lowered).ScalarValue);
        Assert.True(lowered.RaiseIndex(0, eta).HasSameComponents(v));
        // g = [[2,1],[1,1]] (det 1), g^{-1} = [[1,-1],[-1,2]]: (1,2) lowers to (4,3) and raises back
        var g = Tensor<Rational>.Covariant2(Q, R(new[,] { { 2, 1 }, { 1, 1 } }));
        var inverse = Tensor<Rational>.InverseMetric(g);
        Assert.Equal(new Rational(-1), inverse[0, 1]);
        Assert.Equal(new Rational(2), inverse[1, 1]);
        var w = Tensor<Rational>.Vector(Q, 1, 2).LowerIndex(0, g);
        Assert.Equal(new Rational(4), w[0]);
        Assert.Equal(new Rational(3), w[1]);
        Assert.True(w.RaiseIndex(0, g).HasSameComponents(Tensor<Rational>.Vector(Q, 1, 2)));
        Assert.Throws<ArgumentException>(() => v.LowerIndex(0, Tensor<Rational>.Covariant2(Q, R(new[,] { { 1, 2 }, { 0, 1 } }))));
    }

    [Fact]
    public void ChangeOfBasis()
    {
        // P = [[1,1],[0,1]], P^{-1} = [[1,-1],[0,1]]: P^{-1} A P = [[1,-1],[0,1]]·[[1,3],[3,7]] = [[-2,-4],[3,7]], trace 5 kept
        var p = R(new[,] { { 1, 1 }, { 0, 1 } });
        var a = Tensor<Rational>.Mixed11(Q, R(new[,] { { 1, 2 }, { 3, 4 } }));
        var a2 = a.ChangeBasis(p);
        Assert.True(a2.HasSameComponents(Tensor<Rational>.Mixed11(Q, R(new[,] { { -2, -4 }, { 3, 7 } }))));
        Assert.Equal(new Rational(5), a2.Einstein("^i_i").ScalarValue);
        // a bilinear form transforms as P^T g P: I -> [[1,0],[1,1]]·[[1,1],[0,1]] = [[1,1],[1,2]]
        var g = Tensor<Rational>.Covariant2(Q, R(new[,] { { 1, 0 }, { 0, 1 } }));
        Assert.True(g.ChangeBasis(p).HasSameComponents(Tensor<Rational>.Covariant2(Q, R(new[,] { { 1, 1 }, { 1, 2 } }))));
    }
}
