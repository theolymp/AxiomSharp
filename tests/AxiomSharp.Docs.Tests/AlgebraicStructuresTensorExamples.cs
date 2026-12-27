using AxiomSharp.AlgebraicStructures;
using AxiomSharp.AlgebraicStructures.CategoryTheory;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Docs.Tests;

public class AlgebraicStructuresTensorExamples
{
    [Fact]
    public void LinearIndependenceAndRankNullity()
    {
        #region LinearIndependenceAndRankNullity
        var f3 = new FiniteField(3);
        var v = new FiniteVectorSpace(f3, 3);                       // F_3^3, vectors are FiniteVector

        // det [[1,1,0],[0,1,1],[1,0,1]] = 2 ≠ 0 in F_3: independent; over F_2 the sum of the three vectors is 0
        FiniteVector a = [1, 1, 0], b = [0, 1, 1], c = [1, 0, 1];
        bool independent = v.AreLinearlyIndependent([a, b, c]);    // true
        bool overF2 = new FiniteVectorSpace(new FiniteField(2), 3).AreLinearlyIndependent([a, b, c]);   // false

        // T(x, y, z) = (x + y, y + z, x + 2z) has a singular matrix over F_3
        var t = new LinearMap<FiniteVector, int>(v, v,
            x => new[] { (x[0] + x[1]) % 3, (x[1] + x[2]) % 3, (x[0] + 2 * x[2]) % 3 });
        int rank = t.Rank();                                        // 2
        var kernel = t.KernelBasis();                               // [(1, 2, 1)]
        bool rankNullity = t.VerifyRankNullityTheorem();            // 2 + 1 = 3

        // a huge space no longer overflows: 7^20 elements
        var big = new FiniteVectorSpace(new FiniteField(7), 20);
        BigInteger size = big.Cardinality;                          // 79792266297612001
        #endregion

        Assert.True(independent);
        Assert.False(overF2);
        Assert.Equal(2, rank);
        Assert.Equal([new FiniteVector(1, 2, 1)], kernel);
        Assert.True(rankNullity);
        Assert.Equal(BigInteger.Parse("79792266297612001"), size);
        Assert.Null(big.Order);
    }

    [Fact]
    public void ModuleOverResidueRing()
    {
        #region ModuleOverResidueRing
        var m = new FreeResidueModule(6, 2);                        // (Z/6Z)^2 over Z/6Z
        bool axioms = m.VerifyAxioms();                             // all 36 elements checked against 12 scalars
        var annihilator = m.Annihilator([3, 0]);                    // {0, 2, 4}: 2 · 3 = 6 = 0
        #endregion

        Assert.True(axioms);
        Assert.Equal([0, 2, 4], annihilator);
    }

    private static Matrix<Rational> M(int a, int b, int c, int d) =>
        new(new Rational[,] { { a, b }, { c, d } });

    [Fact]
    public void LieExponentialWithBound()
    {
        #region LieExponentialWithBound
        var gl2 = new GeneralLinearGroup(2);

        // nilpotent: exp is a finite sum and exact
        var exact = gl2.ExponentialWithBound(M(0, 1, 0, 0));        // [[1,1],[0,1]], IsExact
        var back = gl2.Logarithm(exact.Value);                      // [[0,1],[0,0]] exactly (unipotent)

        // otherwise: series with a proven bound, here e^{diag(1,0)} = diag(e, 1) to 20 digits
        var approx = gl2.ExponentialWithBound(M(1, 0, 0, 0), EvaluationContext.Empty.WithDigits(20));
        Rational e = approx.Value[0, 0];                            // |e - 2.71828…| <= approx.ErrorBound < 10^-20

        // exact closed form through the Jordan decomposition: e^{Jt} = [[cos t, sin t], [-sin t, cos t]]
        var closed = gl2.ExponentialClosedForm(M(0, 1, -1, 0), Expression.Variable("t"));
        string entry = closed[0, 1].ToString();                     // sin(t)
        #endregion

        Assert.True(exact.IsExact);
        Assert.Equal(M(1, 1, 0, 1), exact.Value);
        Assert.Equal(M(0, 1, 0, 0), back);
        Assert.True(approx.ErrorBound < Rational.Pow(10, -20));
        Assert.True(Rational.Abs(e - RationalMath.Exp(1, 40)) <= approx.ErrorBound);
        Assert.Contains("sin", entry);
        var at = new Dictionary<string, Rational> { ["t"] = new Rational(1, 2) };
        Assert.True(Rational.Abs(closed[0, 1].Evaluate(at) - RationalMath.Sin(new Rational(1, 2), 40)) < Rational.Pow(10, -25));
    }

    [Fact]
    public void LieLogarithmFarFromIdentity()
    {
        #region LieLogarithmFarFromIdentity
        var gl2 = new GeneralLinearGroup(2);
        // rotation by phi = 2 arctan(4/3) ≈ 1.85: cos phi = -7/25, sin phi = 24/25, ‖R - I‖∞ = 56/25 > 1/2
        var r = M(-7, -24, 24, -7).ScalarMultiply(1.Over(25));
        var log = gl2.LogarithmWithBound(r);                        // inverse scaling and squaring
        Rational phi = log.Value[1, 0];                             // |phi - 2 arctan(4/3)| <= log.ErrorBound < 10^-30

        // a rotation by pi has the eigenvalue -1: no real principal logarithm (ArgumentException)
        bool rejected = false;
        try { gl2.Logarithm(M(-1, 0, 0, -1)); } catch (ArgumentException) { rejected = true; }
        #endregion

        Assert.True(log.ErrorBound < Rational.Pow(10, -30));
        Assert.True(Rational.Abs(phi - 2 * RationalMath.Atan(new Rational(4, 3), 50)) <= log.ErrorBound);
        Assert.True(Rational.Abs(log.Value[0, 1] + phi) <= 2 * log.ErrorBound);
        Assert.True(rejected);
    }

    [Fact]
    public void MatrixSeriesToDigits()
    {
        #region MatrixSeriesDigits
        Matrix<Rational> a = [[2, 1], [1, 2]];                      // eigenvalues 3 and 1
        var context = EvaluationContext.Empty.WithDigits(20);
        var log = MatrixSeries.Log(a, context);                     // ln 3 / 2 in every entry, within log.ErrorBound < 10^-20
        var back = MatrixSeries.Exp(log.Value, context);            // A again, up to the two bounds
        #endregion

        // eigenvectors (1, 1) and (1, -1) with eigenvalues 3 and 1: log A = ln 3 / 2 * [[1, 1], [1, 1]]
        var half = RationalMath.Ln(3, 40) / 2;
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Assert.True(Rational.Abs(log.Value[i, j] - half) <= log.ErrorBound);
                Assert.True(Rational.Abs(back.Value[i, j] - a[i, j]) < Rational.Pow(10, -18));
            }
        }
    }

    [Fact]
    public void MatrixFunctionsWithBounds()
    {
        #region MatrixFunctionsWithBound
        var context = EvaluationContext.Empty.WithDigits(20);
        Matrix<Rational> a = [[5, 4], [1, 2]];                      // eigenvalues 6 and 1
        var root = MatrixSeries.Sqrt(a, context);                   // within root.ErrorBound < 10^-20
        var cube = MatrixSeries.Pow(a, 1.Over(3), context);         // principal third root
        var cos = MatrixSeries.Cos(a, context);                     // also Sin, Sinh, Cosh

        // exact where possible
        var exact = MatrixSeries.Sqrt(a * a);                       // a again, IsExact
        var inverse = MatrixSeries.Pow(a, -2);                      // exact
        var third = MatrixSeries.Pow(a * a * a, 1.Over(3));         // a again, IsExact
        #endregion

        Assert.True(root.ErrorBound < Rational.Pow(10, -20) && cube.ErrorBound < Rational.Pow(10, -20));
        // on the eigenvector (1, -1) the eigenvalue is 1, on (4, 1) it is 6: f(A) = (f(1) [[1,-4],[-1,4]] + f(6) [[4,4],[1,1]])/5
        var one = RationalMath.Cos(1, 40);
        var six = RationalMath.Cos(6, 40);
        Assert.True(Rational.Abs(cos.Value[0, 0] - (one + 4 * six) / 5) <= 2 * cos.ErrorBound);
        Assert.True(Rational.Abs(root.Value[0, 1] - 4 * (RationalMath.Sqrt(6, 40) - 1) / 5) <= 2 * root.ErrorBound);
        Assert.True(Rational.Abs(cube.Value[1, 0] - (RationalMath.Root(6, 3, 40) - 1) / 5) <= 2 * cube.ErrorBound);
        Assert.True(exact.IsExact);
        Assert.Equal(a, exact.Value);
        Assert.True(third.IsExact);
        Assert.Equal(a, third.Value);
        Assert.Equal(Matrix<Rational>.Identity(2), inverse.Value * a * a);
    }

    [Fact]
    public void TensorAlgebraNormalForm()
    {
        #region TensorAlgebraNormalForm
        var v = new Vec3Space();                                    // F_5^3, see Vec3Space
        var t = new TensorAlgebra<Vec3, int>(v, v.ScalarField);
        var e0 = t.FromVector(new Vec3(1, 0, 0));
        var e1 = t.FromVector(new Vec3(0, 1, 0));
        // (e0 + e1) ⊗ (e0 - e1) = e0⊗e0 - e0⊗e1 + e1⊗e0 - e1⊗e1 (no commutation), -1 = 4 in F_5
        var x = t.TensorProduct(t.Add(e0, e1), t.Add(e0, t.Scale(4, e1)));
        string normal = x.NormalForm().ToString();                 // "e0⊗e0 + 4 e0⊗e1 + e1⊗e0 + 4 e1⊗e1"
        // equal elements built differently compare equal through the normal form
        bool same = x.Equals(t.Add(t.Add(t.TensorProduct(e0, e0), t.Scale(4, t.TensorProduct(e0, e1))),
                                   t.Add(t.TensorProduct(e1, e0), t.Scale(4, t.TensorProduct(e1, e1)))));
        #endregion

        Assert.Equal("e0⊗e0 + 4 e0⊗e1 + e1⊗e0 + 4 e1⊗e1", normal);
        Assert.True(same);
        Assert.NotEqual(t.TensorProduct(e0, e1), t.TensorProduct(e1, e0));
    }

    [Fact]
    public void CayleyTransform()
    {
        #region CayleyTransform
        var so2 = new OrthogonalGroup(2, special: true);            // SO(2): A^T A = I and det A = 1
        var skew = M(0, -1, 1, 0).ScalarMultiply(1.Over(2));
        var q = so2.Cayley(skew);                                   // (I - A)^{-1}(I + A) = [[3/5,-4/5],[4/5,3/5]]
        bool rotation = so2.IsSpecialOrthogonal(q);                 // true, exactly
        var parameter = so2.InverseCayley(q);                       // back to A
        bool reflection = so2.Contains(M(1, 0, 0, -1));             // false: det = -1
        #endregion

        Assert.Equal(M(3, -4, 4, 3).ScalarMultiply(new Rational(1, 5)), q);
        Assert.True(rotation);
        Assert.Equal(skew, parameter);
        Assert.False(reflection);
    }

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
    public void TensorIndexNotation()
    {
        #region TensorIndexNotation
        var q = RationalField.Instance;
        var delta = Tensor<Rational>.KroneckerDelta(3, q);          // δ^i_j
        var eps = Tensor<Rational>.LeviCivita(3, q);                // ε_ijk
        var epsUp = Tensor<Rational>.LeviCivita(3, q, contravariant: true);

        Rational trace = delta.Einstein("^i_i").ScalarValue;        // δ^i_i = 3
        Rational full = Tensor<Rational>.Einstein("_ijk,^ijk->", eps, epsUp).ScalarValue;   // 3! = 6

        // ε_ijk ε^imn = δ^m_j δ^n_k − δ^n_j δ^m_k
        var lhs = Tensor<Rational>.Einstein("_ijk,^imn->^mn_jk", eps, epsUp);
        var rhs = Tensor<Rational>.FromComponents(2, 2, 3, q, ix =>
            (ix[0] == ix[2] && ix[1] == ix[3] ? 1 : 0) - (ix[1] == ix[2] && ix[0] == ix[3] ? 1 : 0));
        bool identity = lhs.HasSameComponents(rhs);                 // true

        // determinant as ε_ijk a^i b^j c^k
        var det = Tensor<Rational>.Einstein("_ijk,^i,^j,^k->", eps,
            Tensor<Rational>.Vector(q, 2, 1, 0), Tensor<Rational>.Vector(q, 1, 3, 1), Tensor<Rational>.Vector(q, 0, 1, 4)).ScalarValue;   // 18
        #endregion

        Assert.Equal(new Rational(3), trace);
        Assert.Equal(new Rational(6), full);
        Assert.True(identity);
        Assert.Equal(new Rational(18), det);
    }

    [Fact]
    public void RaisingAndLoweringIndices()
    {
        #region RaisingAndLoweringIndices
        var q = RationalField.Instance;
        // Minkowski metric η = diag(−1, 1, 1, 1)
        var eta = Tensor<Rational>.Covariant2(q, R(new[,] { { -1, 0, 0, 0 }, { 0, 1, 0, 0 }, { 0, 0, 1, 0 }, { 0, 0, 0, 1 } }));
        var v = Tensor<Rational>.Vector(q, 2, 1, 0, 3);             // v^μ
        var vLow = v.LowerIndex(0, eta);                            // v_μ = η_μν v^ν = (−2, 1, 0, 3)
        Rational norm = Tensor<Rational>.Einstein("^a,_a->", v, vLow).ScalarValue;   // −4 + 1 + 0 + 9 = 6
        bool roundTrip = vLow.RaiseIndex(0, eta).HasSameComponents(v);              // η^μν v_ν = v^μ

        // change of basis b'_j = Σ_i P^i_j b_i: A' = P^{-1} A P keeps the trace
        var a = Tensor<Rational>.Mixed11(q, R(new[,] { { 1, 2 }, { 3, 4 } }));
        var a2 = a.ChangeBasis(R(new[,] { { 1, 1 }, { 0, 1 } }));  // [[−2, −4], [3, 7]]
        Rational trace = a2.Einstein("^i_i").ScalarValue;           // 5
        #endregion

        Assert.Equal(new Rational(-2), vLow[0]);
        Assert.Equal(new Rational(3), vLow[3]);
        Assert.Equal(new Rational(6), norm);
        Assert.True(roundTrip);
        Assert.Equal(new Rational(-4), a2[0, 1]);
        Assert.Equal(new Rational(5), trace);
    }

    [Fact]
    public void PopulatedCategories()
    {
        #region PopulatedCategories
        // Grp on Z_1, Z_2, Z_3, Z_4, Z_6 with all homomorphisms x ↦ kx (n | km)
        var grp = CategoryExamples.GroupCategory();
        int arrows = grp.Morphisms.Count();                         // Σ gcd(m, n) = 46
        var z = grp.Objects.ToDictionary(o => o.Id);
        int homZ4Z6 = grp.Hom(z["Z4"], z["Z6"]).Count();            // gcd(4, 6) = 2
        bool axioms = grp.VerifyAxioms();                           // identities and associativity

        // Vect over Q on Q^0 … Q^3 with matrix morphisms: π ∘ ι = id
        var vect = CategoryExamples.VectorSpaceCategory();
        var q = vect.Objects.ToDictionary(o => o.Id);
        var iota = vect.Hom(q["Q2"], q["Q3"]).Single(h => h.Id.StartsWith("ι"));
        var pi = vect.Hom(q["Q3"], q["Q2"]).Single(h => h.Id.StartsWith("π"));
        string composite = vect.Compose(pi, iota).Id;               // "id_Q2"

        // the forgetful functor Grp → Set satisfies the functor laws (functions compared pointwise)
        var forget = (Functor<GroupObject, GroupMorphism, SetObject, SetMorphism>)CategoryExamples.ForgetfulFunctor();
        bool functor = forget.VerifyFunctorLaws(SetMorphism.ExtensionallyEqual);
        #endregion

        Assert.Equal(46, arrows);
        Assert.Equal(2, homZ4Z6);
        Assert.True(axioms);
        Assert.Equal("id_Q2", composite);
        Assert.True(functor);
    }

    [Fact]
    public void TypedArrows()
    {
        #region TypedArrows
        var succ = new Arrow<int, int>("succ", x => x + 1);
        var show = new Arrow<int, string>("show", x => $"n = {x}");
        string text = succ.Then(show).Apply(2);                     // "n = 3"; show.Then(succ) does not compile

        var small = SetObject.Finite("N3", "{0, 1, 2}", [0, 1, 2]);
        var bounded = new Arrow<int, int>("succ3", x => x + 1, small, small);
        bool leaves = false;
        try { bounded.Apply(2); } catch (InvalidOperationException) { leaves = true; }   // 3 is not in {0, 1, 2}
        #endregion

        Assert.Equal("n = 3", text);
        Assert.True(leaves);
    }

    [Fact]
    public void MaybeMonadFromAdjunction()
    {
        #region MaybeMonad
        // C = Set with X = {1, 2}, Y = {"a", "b"} and f: X -> Y; D = pointed sets (a set with a base point)
        var x = SetObject.Finite("X", "{1, 2}", [1, 2]);
        var y = SetObject.Finite("Y", "{a, b}", ["a", "b"]);
        var f = new SetMorphism("f", x, y, v => (int)v == 1 ? "a" : "b");
        var set = new SetCategory();
        set.AddSet(x); set.AddSet(y); set.AddFunction(f);

        // F(X) = X + {Nothing} with base point Nothing, F(g) = g on Just values; G forgets the base point
        PointedSet Plus(SetObject s) => new("M(" + s.Id + ")", s.Elements!.Select(e => (object)new Just(e)).Prepend(Nothing.Value), Nothing.Value);
        SetMorphism Lift(SetMorphism g) => new("M(" + g.Id + ")", Plus(g.Source), Plus(g.Target),
            v => v is Just j ? new Just(g.Apply(j.Value)) : Nothing.Value);
        var pointed = new SetCategory();
        pointed.AddSet(Plus(x)); pointed.AddSet(Plus(y)); pointed.AddFunction(Lift(f));
        var free = new Functor<SetObject, SetMorphism, SetObject, SetMorphism>(set, pointed, Plus, Lift);
        var forget = new Functor<SetObject, SetMorphism, SetObject, SetMorphism>(pointed, set, s => s, g => g);

        // unit eta_X(x) = Just x, counit eps_Y: F(G(Y)) -> Y sends Nothing to the base point of Y and Just y to y
        var adjunction = new Adjunction<SetObject, SetMorphism, SetObject, SetMorphism>(free, forget,
            s => new SetMorphism("η_" + s.Id, s, Plus(s), v => new Just(v)),
            p => new SetMorphism("ε_" + p.Id, Plus(p), p, v => v is Just j ? j.Value : ((PointedSet)p).BasePoint));
        bool triangles = adjunction.VerifyTriangleIdentities(SetMorphism.ExtensionallyEqual, SetMorphism.ExtensionallyEqual);

        // the induced monad T = G F is "Maybe": mu_X = G(eps_FX) flattens Just(Just x) to Just x and Just(Nothing) to Nothing
        var maybe = adjunction.ToMonad();
        bool laws = maybe.VerifyLaws(SetMorphism.ExtensionallyEqual);
        var flattened = maybe.Multiplication(x).Apply(new Just(new Just(2)));                 // Just(2)
        // Kleisli composition: a partial "inverse" h: Y -> T X after f
        var h = new SetMorphism("h", y, Plus(x), v => (string)v == "a" ? new Just(1) : Nothing.Value);
        var roundTrip = maybe.KleisliCompose(h, maybe.Category.Compose(maybe.Unit(y), f), x);   // X -> T X
        #endregion

        Assert.True(triangles);
        Assert.True(laws);
        Assert.Equal(new Just(2), flattened);
        Assert.Equal(new Just(1), roundTrip.Apply(1));
        Assert.Equal(Nothing.Value, roundTrip.Apply(2));
        // a broken multiplication (always Nothing) violates the unit law mu ∘ eta_T = id
        var broken = new Monad<SetObject, SetMorphism>(set, maybe.Functor, maybe.Unit,
            s => new SetMorphism("bad", Plus(Plus(s)), Plus(s), _ => Nothing.Value));
        Assert.False(broken.VerifyLaws(SetMorphism.ExtensionallyEqual));
    }
}

/// <summary>A value of the Maybe monad.</summary>
public sealed record Just(object Value);

/// <summary>The extra point of the Maybe monad.</summary>
public sealed record Nothing
{
    /// <summary>The single instance.</summary>
    public static readonly Nothing Value = new();
}

/// <summary>A finite set with a base point (an object of the category of pointed sets).</summary>
public sealed class PointedSet(string id, IEnumerable<object> elements, object basePoint)
    : SetObject(id, id, typeof(object), null, elements)
{
    /// <summary>The base point.</summary>
    public object BasePoint { get; } = basePoint;
}
