using AxiomSharp.AlgebraicStructures;
using AxiomSharp.AlgebraicStructures.CategoryTheory;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Docs.Tests;

#region Vec3Space
/// <summary>Vectors of F_5^3 as a value type, so the tensor/exterior constructions (which need IEquatable vectors) apply.</summary>
public sealed record Vec3(int X, int Y, int Z);

/// <summary>The vector space F_5^3 with vectors of type <see cref="Vec3"/>.</summary>
public sealed class Vec3Space : VectorSpace<Vec3, int>
{
    private readonly FiniteField _f = new(5);

    public override IEnumerable<Vec3> Elements =>
        from x in Enumerable.Range(0, 5)
        from y in Enumerable.Range(0, 5)
        from z in Enumerable.Range(0, 5)
        select new Vec3(x, y, z);
    public override int? Order => 125;
    public override IField<int> ScalarField => _f;
    public override Vec3 Zero => new(0, 0, 0);
    public override int? Dimension => 3;
    public override IReadOnlyList<Vec3>? Basis => [new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)];

    public override bool Contains(Vec3 v) => _f.Contains(v.X) && _f.Contains(v.Y) && _f.Contains(v.Z);
    public override Vec3 Add(Vec3 a, Vec3 b) => new(_f.Add(a.X, b.X), _f.Add(a.Y, b.Y), _f.Add(a.Z, b.Z));
    public override Vec3 ScalarMultiply(int s, Vec3 v) => new(_f.Multiply(s, v.X), _f.Multiply(s, v.Y), _f.Multiply(s, v.Z));
    public override Vec3 AdditiveInverse(Vec3 v) => new(_f.AdditiveInverse(v.X), _f.AdditiveInverse(v.Y), _f.AdditiveInverse(v.Z));
}
#endregion

/// <summary>Samples for docs/modules/algebraic-structures.md.</summary>
public class AlgebraicStructuresExamples
{
    [Fact]
    public void FiniteFieldFactorisation()
    {
        #region FiniteFieldFactorisation
        // F_2[x, y]: no point of F_2² gives a square-free image, so the lifting runs over F_4
        var ring = new AxiomSharp.Core.Algebra.MultivariatePolynomialRing<int>(new FiniteField(2), "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var f = (x * x + x * y + y * y) * (x + y + ring.One);

        var factored = MultivariatePolynomials.Factor(f);
        var factors = factored.Factors.Select(p => p.Factor.ToString()).ToList();     // x + y + 1, x² + xy + y²
        #endregion

        Assert.Equal(2, factored.Factors.Count);
        Assert.Equal(["x + y + 1", "x^2 + x*y + y^2"], factors.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void CyclicAndDihedralGroups()
    {
        #region CyclicAndDihedralGroups
        // Z_12 under addition mod 12
        var z12 = new CyclicGroup(12);
        // short form: elements carry their group, so the group law is an operator (* = the group's operation)
        var (seven, eight, five) = (z12.Element(7), z12.Element(8), z12.Element(5));
        int sum = (seven * eight).Value;          // 3
        int inv = (~five).Value;                  // 7
        int power = (five ^ 3).Value;             // 5+5+5 = 15 = 3 (mod 12)
        // explicit form: the same calls on the group object
        int sumExplicit = z12.Operation(7, 8);
        int invExplicit = z12.Inverse(5);
        int powerExplicit = z12.Power(5, 3);

        // D_4: symmetries of the square, order 8, not abelian
        var d4 = new DihedralGroup(4);
        var r = new DihedralElement(DihedralElementType.Rotation, 1);    // quarter turn
        var s = new DihedralElement(DihedralElementType.Reflection, 0);  // reflection

        // s r s = r^-1
        var srs = d4.Operation(d4.Operation(s, r), s);
        // short form: (s * r * s) == ~r, with elements bound to D_4
        var (rE, sE) = (d4.Element(r), d4.Element(s));
        bool conjugation = sE * rE * sE == ~rE;
        bool nonAbelian = !d4.IsAbelian;
        bool axioms = d4.VerifyAxioms();
        #endregion

        Assert.Equal(3, sum);
        Assert.Equal((sumExplicit, invExplicit, powerExplicit), (sum, inv, power));
        Assert.True(conjugation);
        Assert.Equal(7, inv);
        Assert.Equal(3, power);
        Assert.True(z12.IsAbelian);
        Assert.Equal(8, d4.Order);
        Assert.Equal(d4.Inverse(r), srs);
        Assert.Equal("r^3", srs.ToString());
        Assert.True(nonAbelian);
        Assert.True(axioms);
    }

    [Fact]
    public void RingsAndFields()
    {
        #region RingsAndFields
        // Z/6Z has zero divisors: 2 * 3 = 0, so it is a ring but no integral domain
        var z6 = new IntegerModuloRing(6);
        var (two, three) = (z6.Element(2), z6.Element(3));
        int zeroDivisor = (two * three).Value;    // 0
        int explicitForm = z6.Multiply(2, 3);     // the same through the ring object
        bool domain6 = z6.IsIntegralDomain;       // false

        // F_7 is a field: every non-zero element is invertible
        var f7 = new FiniteField(7);
        int inverse = f7.MultiplicativeInverse(3);  // 5, because 3 * 5 = 15 = 1 (mod 7)
        int quotient = f7.Divide(4, 2);             // 2
        // short form with operators: + - * / ^ on elements bound to F_7
        var (a, b) = (f7.Element(4), f7.Element(2));
        int third = (f7.Element(1) / f7.Element(3)).Value;   // 5
        int expr = (a * b - a / b + (b ^ 3)).Value;          // 8 - 2 + 8 = 14 = 0 (mod 7)

        // Non-prime moduli are rejected for fields
        bool rejected = false;
        try { _ = new FiniteField(6); } catch (ArgumentException) { rejected = true; }
        #endregion

        Assert.Equal(0, zeroDivisor);
        Assert.Equal(explicitForm, zeroDivisor);
        Assert.Equal(0, expr);
        Assert.Equal(quotient, (a / b).Value);
        Assert.False(domain6);
        Assert.True(z6.VerifyAxioms());
        Assert.Equal(5, inverse);
        Assert.Equal(2, quotient);
        Assert.Equal(5, third);
        Assert.True(f7.IsIntegralDomain);
        Assert.True(rejected);
        Assert.Throws<DivideByZeroException>(() => f7.Divide(1, 0));
    }

    [Fact]
    public void VectorSpaceOverFiniteField()
    {
        #region VectorSpaceOverFiniteField
        var f3 = new FiniteField(3);
        var v = new FiniteVectorSpace(f3, 2);          // F_3^2 with 9 elements

        int[] a = [1, 2];
        int[] b = [2, 2];
        int[] sum = v.Add(a, b);                       // [0, 1]
        int[] scaled = v.ScalarMultiply(2, a);         // [2, 1]

        // 2 * e1 + 1 * e2
        var combination = v.LinearCombination([(2, v.Basis[0]), (1, v.Basis[1])]);   // [2, 1]
        int count = v.Elements.Count();                // 3^2 = 9
        #endregion

        Assert.Equal([0, 1], sum);
        Assert.Equal([2, 1], scaled);
        Assert.Equal([2, 1], combination);
        Assert.Equal(9, count);
        Assert.Equal(9, v.Order);
        Assert.Equal(2, v.Dimension);
        Assert.True(v.VerifyAxioms());
        Assert.Equal([2, 1], v.AdditiveInverse(a));
    }

    [Fact]
    public void GroupHomomorphisms()
    {
        #region GroupHomomorphisms
        // Reduction mod 3 is a homomorphism Z_6 -> Z_3 with kernel {0, 3}
        var reduce = new GroupHomomorphism<int, int>(new CyclicGroup(6), new CyclicGroup(3), x => x % 3);
        var kernel = reduce.Kernel().ToList();                // [0, 3]
        int imageSize = reduce.Image().Distinct().Count();    // 3 (surjective)
        bool iso = reduce.IsIsomorphism();                    // false: kernel is not trivial

        // Multiplication by 5 is an automorphism of Z_6 (5 is a unit mod 6)
        var auto = new GroupHomomorphism<int, int>(new CyclicGroup(6), new CyclicGroup(6), x => 5 * x % 6);
        bool autoIso = auto.IsIsomorphism();                  // true

        // A map that does not send the identity to the identity is rejected at construction
        bool rejected = false;
        try { _ = new GroupHomomorphism<int, int>(new CyclicGroup(6), new CyclicGroup(3), x => (x + 1) % 3); }
        catch (ArgumentException) { rejected = true; }
        #endregion

        Assert.Equal([0, 3], kernel);
        Assert.Equal(3, imageSize);
        Assert.False(iso);
        Assert.True(autoIso);
        Assert.True(rejected);
    }

    [Fact]
    public void CategoryOfSets()
    {
        #region CategoryOfSets
        var set = new SetCategory();
        var a = new SetObject("A", "integers", typeof(int));
        var b = new SetObject("B", "integers", typeof(int));
        var c = new SetObject("C", "strings", typeof(string));
        set.AddSet(a); set.AddSet(b); set.AddSet(c);

        var f = new SetMorphism("f", a, b, x => (int)x + 1);
        var g = new SetMorphism("g", b, c, x => $"n={x}");
        set.AddFunction(f); set.AddFunction(g);

        var gf = set.Compose(g, f);                    // g ∘ f : A -> C
        object value = gf.Function(1);                 // "n=2"
        bool composable = set.CanCompose(g, f);        // true
        bool reversed = set.CanCompose(f, g);          // false: g ends in C, f starts in A
        var homAB = set.Hom(a, b).ToList();            // [f]
        object identity = set.Identity(a).Function(41);    // 41
        #endregion

        Assert.Equal("n=2", value);
        Assert.Equal("g∘f", gf.Id);
        Assert.Same(a, gf.Source);
        Assert.Same(c, gf.Target);
        Assert.True(composable);
        Assert.False(reversed);
        Assert.Single(homAB);
        Assert.Same(f, homAB[0]);
        Assert.Equal(41, identity);
        Assert.Throws<ArgumentException>(() => set.Compose(f, g));
    }

    [Fact]
    public void LieAlgebraSl2()
    {
        #region LieAlgebraSl2
        static Matrix<Rational> M(int a, int b, int c, int d) =>
            new(new Rational[,] { { a, b }, { c, d } });

        var e = M(0, 1, 0, 0);
        var f = M(0, 0, 1, 0);
        var h = M(1, 0, 0, -1);

        var sl2 = new SpecialLinearGroup(2);
        var algebra = sl2.LieAlgebra;                       // sl(2), bracket [A,B] = AB - BA

        var ef = algebra.LieBracket(e, f);                  // [E,F] = H
        var he = algebra.LieBracket(h, e);                  // [H,E] = 2E

        // Jacobi identity [E,[F,H]] + [F,[H,E]] + [H,[E,F]] = 0
        bool jacobi = algebra.VerifyJacobiIdentity(e, f, h);
        var expE = sl2.Exponential(e);                      // E^2 = 0, so exp(E) = I + E = [[1,1],[0,1]]

        // SL(2) is closed under products and inverses (determinant 1)
        var a = M(1, 1, 0, 1);
        var b = M(1, 0, 1, 1);
        var ab = sl2.Multiply(a, b);                        // [[2,1],[1,1]]
        var aInv = sl2.Inverse(a);                          // [[1,-1],[0,1]]
        Rational det = ab.Determinant();                    // 1
        #endregion

        Assert.Equal(h, ef);
        Assert.Equal(M(0, 2, 0, 0), he);
        Assert.True(jacobi);
        Assert.Equal(M(1, 1, 0, 1), expE);
        Assert.Equal(M(2, 1, 1, 1), ab);
        Assert.Equal(M(1, -1, 0, 1), aInv);
        Assert.Equal(Rational.One, det);
        Assert.Equal(3, new SpecialLinearGroup(2).Dimension);
    }

    [Fact]
    public void RationalFunctionSystem()
    {
        #region RationalFunctionSystem
        AxiomSharp.Core.Expressions.Expression a = AxiomSharp.Core.Expressions.Expression.Variable("a");
        var result = AxiomSharp.AlgebraicStructures.MultivariatePolynomials.SolveRationalFunctions(
            new Matrix(new[,] { { 1 / a } }), new Matrix(new AxiomSharp.Core.Expressions.Expression[,] { { 1 } }));
        var x = result.Solution[0, 0];   // a
        var det = result.Determinant;    // 1/a, under a != 0
        #endregion

        Assert.Equal(a, x);
        Assert.Equal("(1 / a)", det.ToString());
        Assert.Single(result.Conditions);
    }

    [Fact]
    public void ExteriorAndTensorConstructions()
    {
        #region ExteriorAndTensorConstructions
        var v = new Vec3Space();                            // F_5^3, see Vec3Space above
        var field = v.ScalarField;
        var e1 = v.Basis![0];
        var e2 = v.Basis![1];

        // Dimension counts: dim Λ(V) = 2^n, dim Λ^k(V) = C(n,k), dim(V ⊗ V) = n^2
        var ext = TensorFactory.ExteriorAlgebra(v, field);
        int total = ext.TotalDimension;                     // 8
        int[] graded = [.. Enumerable.Range(0, 4).Select(ext.GradedDimension)];   // [1, 3, 3, 1]
        int tensorDim = TensorFactory.TensorProduct(v, v, field).Dimension;       // 9

        // v ∧ v = 0 and e1 ∧ e2 has degree 2
        var zero = ext.WedgeProduct(e1, e1);                // degree 0 (the zero element)
        var plane = ext.WedgeProduct(e1, e2);               // degree 2
        #endregion

        Assert.Equal(8, total);
        Assert.Equal([1, 3, 3, 1], graded);
        Assert.Equal(9, tensorDim);
        Assert.Equal(0, zero.Degree);
        Assert.Equal(2, plane.Degree);
        Assert.Equal(8, TensorFactory.CliffordAlgebra(v, x => (x.X * x.X + x.Y * x.Y + x.Z * x.Z) % 5, field).Dimension);
    }

    [Fact]
    public void AxiomChecksCoverGroupsUpToOrder1000()
    {
        // Commutativity is tested exhaustively for |G| <= 1000 (associativity for |G| <= 100): D_12 is non-abelian.
        Assert.False(new DihedralGroup(12).IsAbelian);
        Assert.False(new DihedralGroup(10).IsAbelian);
    }

    [Fact]
    public void HomomorphismCheckTestsTheOperation()
    {
        // For finite sources (|G| <= 1000) the constructor checks phi(ab) = phi(a)phi(b) for all pairs:
        // squaring is no homomorphism of (Z_3, +) and is rejected.
        Assert.Throws<ArgumentException>(() => new GroupHomomorphism<int, int>(new CyclicGroup(3), new CyclicGroup(3), x => x * x % 3));
    }
}
