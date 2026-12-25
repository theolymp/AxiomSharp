using AxiomSharp.AlgebraicStructures.CategoryTheory;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>Vectors of F_5^3 as a value type.</summary>
public sealed record V3(int X, int Y, int Z);

/// <summary>The vector space F_5^3.</summary>
public sealed class F5Cubed : VectorSpace<V3, int>
{
    private readonly FiniteField _f = new(5);
    public override IEnumerable<V3> Elements =>
        from x in Enumerable.Range(0, 5) from y in Enumerable.Range(0, 5) from z in Enumerable.Range(0, 5) select new V3(x, y, z);
    public override int? Order => 125;
    public override IField<int> ScalarField => _f;
    public override V3 Zero => new(0, 0, 0);
    public override int? Dimension => 3;
    public override IReadOnlyList<V3>? Basis => [new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)];
    public override bool Contains(V3 v) => _f.Contains(v.X) && _f.Contains(v.Y) && _f.Contains(v.Z);
    public override V3 Add(V3 a, V3 b) => new(_f.Add(a.X, b.X), _f.Add(a.Y, b.Y), _f.Add(a.Z, b.Z));
    public override V3 ScalarMultiply(int s, V3 v) => new(_f.Multiply(s, v.X), _f.Multiply(s, v.Y), _f.Multiply(s, v.Z));
    public override V3 AdditiveInverse(V3 v) => new(_f.AdditiveInverse(v.X), _f.AdditiveInverse(v.Y), _f.AdditiveInverse(v.Z));
}

/// <summary>F_5^n with vectors named by numbers; only the basis matters for dimension counts.</summary>
public sealed class F5Named(int n) : VectorSpace<int, int>
{
    private readonly FiniteField _f = new(5);
    public override IEnumerable<int> Elements => Enumerable.Range(0, n + 1);
    public override int? Order => null;
    public override IField<int> ScalarField => _f;
    public override int Zero => 0;
    public override int? Dimension => n;
    public override IReadOnlyList<int>? Basis => [.. Enumerable.Range(1, n)];
    public override bool Contains(int v) => v >= 0 && v <= n;
    public override int Add(int a, int b) => 0;
    public override int ScalarMultiply(int s, int v) => 0;
    public override int AdditiveInverse(int v) => v;
}

public class TensorLieCategoryTests
{
    private static readonly F5Cubed V = new();
    private static readonly IField<int> F = V.ScalarField;
    private static readonly V3 E0 = new(1, 0, 0), E1 = new(0, 1, 0), E2 = new(0, 0, 1);

    [Fact]
    public void WedgeProductIsAlternating()
    {
        var ext = TensorFactory.ExteriorAlgebra(V, F);
        // e1 ^ e0 = -e0 ^ e1, and -1 = 4 in F_5
        Assert.Equal(4, ext.WedgeProduct(E1, E0).Coefficient(0, 1));
        Assert.Equal(1, ext.WedgeProduct(E1, E0).Coefficient(1, 0));
        // (e0 + e1) ^ (e0 - e1) = -e0^e1 + e1^e0 = -2 e0^e1, -2 = 3 in F_5
        Assert.Equal(3, ext.WedgeProduct(new V3(1, 1, 0), new V3(1, 4, 0)).Coefficient(0, 1));
        // v ^ v = 0 for a non-basis vector
        Assert.True(ext.WedgeProduct(new V3(1, 2, 3), new V3(1, 2, 3)).IsZero);
        // dependent vectors give 0
        Assert.True(ext.CreateKForm(E0, E1, new V3(1, 1, 0)).IsZero);
    }

    [Fact]
    public void TopWedgeIsTheDeterminant()
    {
        // det [[1,2,0],[0,1,3],[2,0,1]] = 1(1 - 0) - 2(0 - 6) + 0 = 13 = 3 (mod 5)
        var ext = TensorFactory.ExteriorAlgebra(V, F);
        var form = ext.CreateKForm(new V3(1, 2, 0), new V3(0, 1, 3), new V3(2, 0, 1));
        Assert.Equal(3, form.Coefficient(0, 1, 2));
        Assert.Equal(3, form.Degree);
    }

    [Fact]
    public void SymmetricAlgebraIsCommutative()
    {
        var sym = TensorFactory.SymmetricAlgebra(V, F);
        Assert.Equal(sym.SymmetricProduct(E0, E1), sym.SymmetricProduct(E1, E0));
        // (e0 + e1)^2 = e0^2 + 2 e0 e1 + e1^2
        var s = sym.SymmetricProduct(new V3(1, 1, 0), new V3(1, 1, 0));
        Assert.Equal(2, s.CoefficientOf(0, 1));
        Assert.Equal(1, s.CoefficientOf(0, 0));
        // dim S^2(F^3) = C(4, 2) = 6 monomials x^2, y^2, z^2, xy, xz, yz
        Assert.Equal(6, sym.GradedDimension(2));
    }

    [Fact]
    public void GradedDimension_DoesNotWrapAroundInt()
    {
        var sym = TensorFactory.SymmetricAlgebra(V, F);
        // dim S^k(F^3) = C(k + 2, 2) = (k + 2)(k + 1) / 2: 2147450880 for k = 65534 still fits, 2147516416 for k = 65535 does not
        Assert.Equal(2147450880, sym.GradedDimension(65534));
        Assert.Throws<OverflowException>(() => sym.GradedDimension(65535));
        Assert.Throws<OverflowException>(() => sym.GradedDimension(int.MaxValue));
    }

    [Fact]
    public void TotalDimension_DoesNotWrapAroundInt()
    {
        // 2^30 = 1073741824 fits into an int, 2^31 and 2^32 do not
        var fits = new F5Named(30);
        var tooLarge = new F5Named(32);
        Assert.Equal(1073741824, TensorFactory.ExteriorAlgebra(fits, F).TotalDimension);
        Assert.Equal(1073741824, TensorFactory.CliffordAlgebra(fits, _ => 0, F).Dimension);
        foreach (var space in new[] { new F5Named(31), tooLarge })
        {
            Assert.Throws<OverflowException>(() => TensorFactory.ExteriorAlgebra(space, F).TotalDimension);
            Assert.Throws<OverflowException>(() => TensorFactory.CliffordAlgebra(space, _ => 0, F).Dimension);
        }
    }

    [Fact]
    public void CliffordRelations()
    {
        // Q = x^2 + y^2 + z^2 over F_5; the standard basis is orthogonal
        var cl = TensorFactory.CliffordAlgebra(V, v => (v.X * v.X + v.Y * v.Y + v.Z * v.Z) % 5, F);
        // e0 e0 = Q(e0) = 1; e0 e1 + e1 e0 = 0
        Assert.Equal(cl.FromScalar(1), cl.CliffordProduct(E0, E0));
        Assert.True(cl.CliffordProduct(E0, E1).Add(cl.CliffordProduct(E1, E0)).IsZero);
        // (e0 e1)^2 = e0 e1 e0 e1 = -e0 e0 e1 e1 = -1 = 4
        var b = cl.CliffordProduct(E0, E1);
        Assert.Equal(cl.FromScalar(4), b.Multiply(b));
        // v v = Q(v): (1,2,3): 1 + 4 + 9 = 14 = 4
        Assert.Equal(cl.FromScalar(4), cl.CliffordProduct(new V3(1, 2, 3), new V3(1, 2, 3)));
        Assert.Equal(2, b.Grade);
        Assert.Equal((4, 4), cl.GradedDimensions());
        // Q(x, y, z) = xy + z^2: Q(e0 + e1) = 1 != Q(e0) + Q(e1) = 0, the basis is not orthogonal; P(e0, e1) = 1, e0^2 = e1^2 = 0
        var nc = TensorFactory.CliffordAlgebra(V, v => (v.X * v.Y + v.Z * v.Z) % 5, F);
        Assert.False(nc.IsOrthogonalBasis);
        Assert.Equal(1, nc.PolarForm(0, 1));
        Assert.Equal(nc.FromScalar(1), nc.CliffordProduct(E0, E1).Add(nc.CliffordProduct(E1, E0)));
        Assert.True(nc.CliffordProduct(E0, E0).IsZero);
        // (e0 e1)^2 = e0 (1 - e0 e1) e1 = e0 e1 - e0^2 e1^2 = e0 e1: an idempotent
        var p = nc.CliffordProduct(E0, E1);
        Assert.Equal(p, p.Multiply(p));
        // v v = Q(v) and v w + w v = P(v, w): v = (1,2,3), w = (1,0,0): Q(v) = 2 + 9 = 1, P = Q(2,2,3) - Q(v) - Q(w) = 3 - 1 - 0 = 2
        var v1 = new V3(1, 2, 3);
        var w1 = new V3(1, 0, 0);
        Assert.Equal(nc.FromScalar(1), nc.CliffordProduct(v1, v1));
        Assert.Equal(nc.FromScalar(2), nc.CliffordProduct(v1, w1).Add(nc.CliffordProduct(w1, v1)));
    }

    [Fact]
    public void TensorComponentsProductAndContraction()
    {
        var q = RationalField.Instance;
        // u = (1, 2), w = (3, 4) as covector: u ⊗ w is (1,1) with components u^i w_j; contraction = w(u) = 3 + 8 = 11
        var u = new Tensor<Rational>(1, 0, 2, q);
        u.SetComponent(1, 0); u.SetComponent(2, 1);
        var w = new Tensor<Rational>(0, 1, 2, q);
        w.SetComponent(3, 0); w.SetComponent(4, 1);
        var uw = Tensor<Rational>.TensorProduct(u, w);
        Assert.Equal((Rational)8, uw.GetComponent(1, 1));
        Assert.Equal((Rational)11, uw.Contract(0, 0).GetComponent());
        // trace of the (1,1) tensor [[1, 2], [3, 4]] is 5
        var m = new Tensor<Rational>(1, 1, 2, q);
        m.SetComponent(1, 0, 0); m.SetComponent(2, 0, 1); m.SetComponent(3, 1, 0); m.SetComponent(4, 1, 1);
        Assert.Equal((Rational)5, m.Contract(0, 0).GetComponent());
    }

    [Fact]
    public void SumTensorUsesTheTargetSpace()
    {
        // cross product is bilinear: 2 (e0 x e1) + 3 (e1 x e2) = 2 e2 + 3 e0
        static V3 Cross(V3 a, V3 b) => new(((a.Y * b.Z - a.Z * b.Y) % 5 + 5) % 5, ((a.Z * b.X - a.X * b.Z) % 5 + 5) % 5, ((a.X * b.Y - a.Y * b.X) % 5 + 5) % 5);
        var product = TensorFactory.TensorProduct(V, V, F);
        var sum = new SumTensor<V3, int>(F);
        sum.AddTerm(2, product.CreateSimpleTensor(E0, E1));
        sum.AddTerm(3, product.CreateSimpleTensor(E1, E2));
        Assert.Equal(new V3(3, 0, 2), product.UniversalProperty(Cross, V)(sum));
        Assert.Throws<NotSupportedException>(() => sum.Evaluate(Cross));
    }

    private static Matrix<Rational> M(int a, int b, int c, int d) => new(new Rational[,] { { a, b }, { c, d } });

    [Fact]
    public void LieAlgebraDimensionsAndBases()
    {
        var q = RationalField.Instance;
        // dim gl_n = n^2, sl_n = n^2 - 1, so_n = n(n-1)/2, sp_2n = n(2n+1)
        Assert.Equal(4, new MatrixLieAlgebra(2, q).Dimension);
        Assert.Equal(8, new SpecialLinearLieAlgebra(3, q).Dimension);
        Assert.Equal(3, new OrthogonalLieAlgebra(3, q).Dimension);
        Assert.Equal(10, new SymplecticLieAlgebra(2, q).Dimension);
        var sp4 = new SymplecticLieAlgebra(2, q);
        Assert.All(sp4.Basis, b => Assert.True(sp4.IsInAlgebra(b)));
        Assert.True(new OrthogonalLieAlgebra(2, q).IsAbelian);
        Assert.False(new SpecialLinearLieAlgebra(2, q).IsAbelian);
    }

    [Fact]
    public void KillingForms()
    {
        var q = RationalField.Instance;
        var sl2 = new SpecialLinearLieAlgebra(2, q);
        var e = M(0, 1, 0, 0); var f = M(0, 0, 1, 0); var h = M(1, 0, 0, -1);
        // sl_2: B(x, y) = 4 tr(xy): B(H, H) = 8, B(E, F) = 4, B(E, E) = 0
        Assert.Equal((Rational)8, sl2.KillingForm(h, h));
        Assert.Equal((Rational)4, sl2.KillingForm(e, f));
        Assert.Equal(Rational.Zero, sl2.KillingForm(e, e));
        // ad H in the basis has eigenvalues 2, 0, -2 (trace 0)
        Assert.Equal(Rational.Zero, sl2.AdjointMatrix(h).Trace);
        // gl_2: B(x, y) = 4 tr(xy) - 2 tr(x) tr(y); B(I, I) = 8 - 8 = 0 (I is central), B(H, H) = 8
        var gl2 = new MatrixLieAlgebra(2, q);
        Assert.Equal(Rational.Zero, gl2.KillingForm(M(1, 0, 0, 1), M(1, 0, 0, 1)));
        Assert.Equal((Rational)8, gl2.KillingForm(h, h));
        // so_3: B(x, y) = (n - 2) tr(xy) = tr(xy); for the rotation generator L = E21 - E12 tr(L^2) = -2
        var so3 = new OrthogonalLieAlgebra(3, q);
        var l = new Matrix<Rational>(new Rational[,] { { 0, -1, 0 }, { 1, 0, 0 }, { 0, 0, 0 } });
        Assert.Equal((Rational)(-2), so3.KillingForm(l, l));
    }

    [Fact]
    public void JacobiAndExponentialOfNilpotentMatrix()
    {
        var algebra = new SpecialLinearGroup(2).LieAlgebra;
        var e = M(0, 1, 0, 0); var f = M(0, 0, 1, 0); var h = M(1, 0, 0, -1);
        Assert.True(algebra.VerifyJacobiIdentity(e, f, h));
        // E^2 = 0, so exp(E) = I + E exactly
        Assert.Equal(M(1, 1, 0, 1), new SpecialLinearGroup(2).Exponential(e));
        Assert.True(Matrix<Rational>.Identity(2).Subtract(M(1, 0, 0, 1)).IsZero);
    }

    [Fact]
    public void ProductsAndCoproductsInSet()
    {
        var x = new SetObject("X", "integers", typeof(int));
        var a = new SetObject("A", "integers", typeof(int));
        var b = new SetObject("B", "integers", typeof(int));
        var product = SetConstructions.Product(a, b);
        var f1 = new SetMorphism("f1", x, a, v => (int)v + 1);
        var f2 = new SetMorphism("f2", x, b, v => (int)v * 2);
        var u = product.UniversalMorphism(x, [f1, f2]);
        // u(3) = (4, 6); pi_1 u = f1 and pi_2 u = f2
        Assert.Equal(((object)4, (object)6), u.Function(3));
        Assert.Equal(4, product.LeftProjection.Function(u.Function(3)));
        Assert.Equal(6, product.RightProjection.Function(u.Function(3)));
        // coproduct: [g1, g2] o iota_1 = g1, [g1, g2] o iota_2 = g2
        var y = new SetObject("Y", "strings", typeof(string));
        var coproduct = SetConstructions.Coproduct(a, b);
        var g = coproduct.UniversalMorphism(y, new SetMorphism("g1", a, y, v => $"a{v}"), new SetMorphism("g2", b, y, v => $"b{v}"));
        Assert.Equal("a1", g.Function(coproduct.LeftInjection.Function(1)));
        Assert.Equal("b1", g.Function(coproduct.RightInjection.Function(1)));
        // without a pairing there is no generic construction
        var abstractProduct = new Product<SetObject, SetMorphism>(product.LimitObject, a, b, product.LeftProjection, product.RightProjection);
        Assert.Throws<NotSupportedException>(() => abstractProduct.UniversalMorphism(x, [f1, f2]));
    }

    [Fact]
    public void FunctorLawsAndNaturality()
    {
        var set = new SetCategory();
        var a = new SetObject("A", "integers", typeof(int));
        var b = new SetObject("B", "integers", typeof(int));
        set.AddSet(a); set.AddSet(b);
        var succ = new SetMorphism("succ", a, b, v => (int)v + 1);
        set.AddFunction(succ);
        static bool SameOnSamples(SetMorphism p, SetMorphism q) => Enumerable.Range(-3, 7).All(k => Equals(p.Function(k), q.Function(k)));
        var identity = new Functor<SetObject, SetMorphism, SetObject, SetMorphism>(set, set, o => o, m => m);
        Assert.True(identity.VerifyFunctorLaws(SameOnSamples));
        // eta_X = id_X is natural; eta_X = (x -> 0) is not: succ(0) = 1 but eta(succ(x)) = 0
        var natural = new NaturalTransformation<SetObject, SetMorphism, SetObject, SetMorphism>(identity, identity, set.Identity);
        Assert.True(natural.VerifyNaturality(SameOnSamples));
        var constant = new NaturalTransformation<SetObject, SetMorphism, SetObject, SetMorphism>(identity, identity,
            o => new SetMorphism($"zero_{o.Id}", o, o, _ => 0));
        Assert.False(constant.VerifyNaturality(SameOnSamples));
    }
}

public class TensorAlgebraNormalFormTests
{
    private static readonly F5Cubed V = new();
    private static readonly IField<int> F = V.ScalarField;
    private static readonly V3 E0 = new(1, 0, 0), E1 = new(0, 1, 0);

    [Fact]
    public void NormalFormExpandsBilinearly()
    {
        var t = new TensorAlgebra<V3, int>(V, F);
        // (e0 + 2 e1) ⊗ (3 e0 + e1) = 3 e0⊗e0 + e0⊗e1 + 6 e1⊗e0 + 2 e1⊗e1, 6 = 1 in F_5
        var x = t.TensorProduct(t.FromVector(new V3(1, 2, 0)), t.FromVector(new V3(3, 1, 0)));
        var nf = x.NormalForm();
        Assert.Equal(3, nf.CoefficientOf(0, 0));
        Assert.Equal(1, nf.CoefficientOf(0, 1));
        Assert.Equal(1, nf.CoefficientOf(1, 0));
        Assert.Equal(2, nf.CoefficientOf(1, 1));
        Assert.Equal(4, nf.Terms.Count());
        Assert.True(nf.IsHomogeneous);
        // not commutative: e0⊗e1 != e1⊗e0, but the same tree built differently has the same normal form
        var a = t.TensorProduct(t.FromVector(E0), t.FromVector(E1));
        var b = t.TensorProduct(t.FromVector(E1), t.FromVector(E0));
        Assert.NotEqual(a, b);
        var sum = t.Add(t.Add(t.Scale(3, t.TensorProduct(t.FromVector(E0), t.FromVector(E0))), a),
            t.Add(b, t.Scale(2, t.TensorProduct(t.FromVector(E1), t.FromVector(E1)))));
        Assert.Equal(x, sum);
        // x - x = 0, scalars and mixed degrees
        Assert.True(t.Add(x, t.Scale(4, x)).NormalForm().IsZero);
        var mixed = t.Add(t.FromScalar(2), t.FromVector(E0)).NormalForm();
        Assert.False(mixed.IsHomogeneous);
        Assert.Equal(2, mixed.CoefficientOf());
        Assert.Equal(t.BasisWord(0), mixed.Component(1));
        Assert.Equal(new BigInteger(27), t.GradedDimension(3));
        // associativity: (e0 ⊗ e1) ⊗ e0 = e0 ⊗ (e1 ⊗ e0) as the word e0⊗e1⊗e0
        var left = t.TensorProduct(a, t.FromVector(E0));
        var right = t.TensorProduct(t.FromVector(E0), b);
        Assert.Equal(left, right);
        Assert.Equal("e0⊗e1⊗e0", left.ToString());
        // the universal property respects sums: e_i -> i + 1 in F_5 (multiplication and addition mod 5)
        int image = sum.Evaluate(v => (v.X * 1 + v.Y * 2) % 5, (p, q) => p * q % 5, c => c % 5, (p, q) => (p + q) % 5);
        // x = (e0 + 2 e1)(3 e0 + e1) -> (1 + 4)(3 + 2) = 0 (mod 5)
        Assert.Equal(0, image);
    }
}
