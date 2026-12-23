using AxiomSharp.AlgebraicStructures;
using AxiomSharp.AlgebraicStructures.CategoryTheory;
using AxiomSharp.Core.Algebra;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the polynomial, finite-field, group and Lie sections of docs/modules/algebraic-structures.md.</summary>
public class AlgebraExamples
{
    [Fact]
    public void PolynomialRingOverQ()
    {
        #region PolynomialRingOverQ
        var q = new PolynomialRing<Rational>(RationalField.Instance);   // Q[x]
        var a = q.Create(-1, 0, 1);                             // x^2 - 1   (constant term first)
        var b = q.Create(2, -3, 1);                             // x^2 - 3x + 2

        var (quotient, remainder) = q.DivideWithRemainder(q.Create(1, 2, 0, 1), q.Create(1, 0, 1));
        // x^3 + 2x + 1 = x (x^2 + 1) + (x + 1)

        var (g, s, t) = q.ExtendedGcd(a, b);                    // g = x - 1 and s a + t b = g
        var derivative = q.Create(0, -2, 0, 1).Derivative();    // (x^3 - 2x)' = 3x^2 - 2

        var x = Expression.Variable("x");
        Polynomial.TryFrom((x + 1).Power(2) - 1, x, out var p);               // x^2 + 2x
        Solution<Polynomial<Rational>> euclid = Steps.Capture(() => q.Gcd(a, b));
        #endregion

        Assert.Equal("x", quotient.ToString());
        Assert.Equal("x + 1", remainder.ToString());
        Assert.Equal("x - 1", g.ToString());
        Assert.Equal(g, s * a + t * b);
        Assert.Equal("3x^2 - 2", derivative.ToString());
        Assert.Equal("x^2 + 2x", p!.ToString());
        Assert.Contains(euclid.Steps, st => st.Rule == "Euclidean division");
    }

    [Fact]
    public void FactorOverQ()
    {
        #region FactorOverQ
        var q = new PolynomialRing<Rational>(RationalField.Instance);
        // 2x^3 - 3x^2 - 3x + 2 = 2 (x + 1)(x - 1/2)(x - 2): rational root test
        var roots = RationalPolynomials.RationalRoots(q.Create(2, -3, -3, 2));          // -1, 1/2, 2

        // x^4 + 4 has no rational root but factors into quadratics (modular factorisation and Hensel lifting)
        var f = q.Factor(q.Create(4, 0, 0, 0, 1));            // (x^2 - 2x + 2)(x^2 + 2x + 2)

        // repeated factors come from the square-free decomposition: x^5 - x^3 = x^3 (x - 1)(x + 1)
        var g = q.Factor(q.Create(0, 0, 0, -1, 0, 1));
        bool irreducible = q.IsIrreducible(q.Create(1, 0, 0, 0, 1));                   // x^4 + 1: true

        // minimal polynomial of sqrt2 + sqrt3: splits modulo every prime, irreducible over Q
        bool alsoIrreducible = q.IsIrreducible(q.Create(1, 0, -10, 0, 1));             // x^4 - 10x^2 + 1: true
        // x^15 - 1 = (x - 1)(x^2 + x + 1)(x^4 + x^3 + x^2 + x + 1)(x^8 - x^7 + x^5 - x^4 + x^3 - x + 1)
        int count = q.Factor(q.Create(-1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1)).Factors.Count;   // 4
        #endregion

        Assert.Equal(new Rational[] { -1, new(1, 2), 2 }, roots);
        Assert.Equal("1 (x^2 - 2x + 2) (x^2 + 2x + 2)", f.ToString());
        Assert.True(f.IsComplete);
        Assert.Equal("1 (x - 1) (x)^3 (x + 1)", g.ToString());
        Assert.True(irreducible);
        Assert.True(alsoIrreducible);
        Assert.Equal(4, count);
    }

    [Fact]
    public void FactorOverNumberField()
    {
        #region FactorOverNumberField
        // K = Q(θ) with θ^2 = 2, i.e. θ = √2
        var k = new AlgebraicNumberField(-2, 0, 1);
        var sqrt2 = k.Generator;

        // x^4 + 1 = (x^2 - √2 x + 1)(x^2 + √2 x + 1) over Q(√2) (irreducible over Q)
        var f = NumberFieldPolynomials.Factor(k, Polynomial.Of(1, 0, 0, 0, 1));

        // Trager: the norm of x^2 - √2 is (x^2 - √2)(x^2 + √2) = x^4 - 2, irreducible over Q, so x^2 - √2 is irreducible over K
        var ring = k.PolynomialRing();
        var g = ring.Create(-sqrt2, k.Zero, k.One);
        var norm = NumberFieldPolynomials.Norm(g);                                 // x^4 - 2
        bool irreducible = ring.IsIrreducible(g);                                  // true

        // norm and trace of 1 + √2: (1 + √2)(1 - √2) = -1 and (1 + √2) + (1 - √2) = 2
        var n = k.Norm(k.Element(1, 1));
        var t = k.Trace(k.Element(1, 1));
        #endregion

        Assert.Equal("1 (x^2 - θx + 1) (x^2 + θx + 1)", f.ToString());
        Assert.True(f.IsComplete);
        Assert.Equal(Polynomial.Of(-2, 0, 0, 0, 1), norm);
        Assert.True(irreducible);
        Assert.Equal(Rational.NegativeOne, n);
        Assert.Equal((Rational)2, t);
    }

    [Fact]
    public void PolynomialsOverFiniteFields()
    {
        #region PolynomialsOverFiniteFields
        var f2 = new PolynomialRing<int>(new FiniteField(2));   // F_2[x]
        bool irr = f2.IsIrreducible(f2.Create(1, 1, 0, 0, 1));  // x^4 + x + 1: true (Rabin's test)

        // x^8 - x over F_2 is the product of all irreducibles of degree 1 and 3
        var f = f2.Factor(f2.Create(0, 1, 0, 0, 0, 0, 0, 0, 1));

        // characteristic 3: x^6 + 1 = (x^2 + 1)^3, found through a cube root of the coefficients
        var f3 = new PolynomialRing<int>(new FiniteField(3));
        var cube = f3.Factor(f3.Create(1, 0, 0, 0, 0, 0, 1));
        #endregion

        Assert.True(irr);
        Assert.Equal("1 (x) (x + 1) (x^3 + x + 1) (x^3 + x^2 + 1)", f.ToString());
        Assert.Equal("1 (x^2 + 1)^3", cube.ToString());
    }

    [Fact]
    public void GaloisFields()
    {
        #region GaloisFields
        var gf9 = new GaloisField(3, 2);                // F_3[x]/(x^2 + 1): alpha^2 = -1
        var a = gf9.Generator;                          // alpha
        var product = gf9.Multiply(gf9.Element(1, 1), gf9.Element(1, 1));   // (1 + alpha)^2 = 2 alpha
        var inverse = gf9.MultiplicativeInverse(gf9.Element(1, 1));         // (1 + alpha)^-1 = 2 + alpha
        var order = gf9.ElementOrder(a);                // 4: alpha is not primitive
        var g = gf9.PrimitiveElement();                 // alpha + 1, of order 8
        var frobenius = gf9.Frobenius(a);               // alpha^3 = -alpha = 2 alpha
        var minimal = gf9.MinimalPolynomial(a);         // x^2 + 1

        // Conway polynomial C(3,2) = x^2 + 2x + 2: its alpha is primitive (order 8)
        var conway = GaloisField.Conway(3, 2);
        var conwayOrder = conway.ElementOrder(conway.Generator);   // 8
        #endregion

        Assert.Equal("x^2 + 1", gf9.Modulus.ToString());
        Assert.Equal("2α", gf9.Format(product));
        Assert.Equal("α + 2", gf9.Format(inverse!));
        Assert.Equal(gf9.One, gf9.Multiply(gf9.Element(1, 1), inverse!));
        Assert.Equal(4, (int)order);
        Assert.Equal("α + 1", gf9.Format(g));
        Assert.Equal(8, (int)gf9.ElementOrder(g));
        Assert.Equal("2α", gf9.Format(frobenius));
        Assert.Equal("x^2 + 1", minimal.ToString());
        Assert.Equal(new[] { 2, 2, 1 }, conway.Modulus.Coefficients.ToArray());
        Assert.Equal(8, (int)conwayOrder);
    }

    [Fact]
    public void PermutationGroups()
    {
        #region PermutationGroups
        var sigma = Permutation.Parse("(1 2 3)(4 5)", 5);
        int order = sigma.Order;                        // lcm(3, 2) = 6
        int sign = sigma.Sign;                          // -1: (3 - 1) + (2 - 1) transpositions
        var tau = Permutation.Parse("(1 2)", 3) * Permutation.Parse("(2 3)", 3);   // (2 3) first: (1 2 3)

        var s4 = PermutationGroup.Symmetric(4);         // order 24
        var h = s4.GenerateSubgroup(Permutation.Parse("(1 2 3 4)", 4));             // cyclic, order 4
        var lagrange = s4.CheckLagrange(h);             // 24 = 6 * 4
        bool normal = s4.IsNormalSubgroup(h);           // false

        var v4 = s4.AsSubgroup([Permutation.Identity(4), Permutation.Parse("(1 2)(3 4)", 4),
                                Permutation.Parse("(1 3)(2 4)", 4), Permutation.Parse("(1 4)(2 3)", 4)]);
        var quotient = s4.Quotient(v4);                 // S_4 / V_4, order 6, non-abelian
        var classes = s4.ConjugacyClasses().Select(c => c.Count).Order().ToArray();  // 1, 3, 6, 6, 8
        #endregion

        Assert.Equal(6, order);
        Assert.Equal(-1, sign);
        Assert.Equal("(1 2 3)", tau.ToString());
        Assert.Equal(new LagrangeCheck(24, 4, 6, true), lagrange);
        Assert.False(normal);
        Assert.Equal(6, quotient.Order);
        Assert.False(quotient.IsAbelian);
        Assert.Equal(new[] { 1, 3, 6, 6, 8 }, classes);
    }

    [Fact]
    public void ResidueRingsAndCayleyTables()
    {
        #region ResidueRingsAndCayleyTables
        var z12 = new IntegerModuloRing(12);
        var units = z12.Units;                          // 1, 5, 7, 11
        var zeroDivisors = z12.ZeroDivisors;            // 2, 3, 4, 6, 8, 9, 10
        int? inverse = z12.Inverse(7);                  // 7, since 49 = 4 * 12 + 1
        bool cyclic = new IntegerModuloRing(8).UnitGroup().IsCyclic();   // false: all units square to 1

        // the Klein four-group from its Cayley table i * j = i XOR j
        var table = new int[4, 4];
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                table[i, j] = i ^ j;
            }
        }

        var klein = CayleyTableGroup<int>.FromTable(table);
        int[] orders = [.. klein.Elements.Select(klein.ElementOrder)];  // 1, 2, 2, 2
        #endregion

        Assert.Equal(new[] { 1, 5, 7, 11 }, units);
        Assert.Equal(new[] { 2, 3, 4, 6, 8, 9, 10 }, zeroDivisors);
        Assert.Equal(7, inverse);
        Assert.False(cyclic);
        Assert.Equal(new[] { 1, 2, 2, 2 }, orders);
    }

    [Fact]
    public void ExteriorAndCliffordProducts()
    {
        #region ExteriorAndCliffordProducts
        var v = new Vec3Space();                        // F_5^3, see Vec3Space
        var field = v.ScalarField;
        var e0 = new Vec3(1, 0, 0);
        var e1 = new Vec3(0, 1, 0);

        var ext = TensorFactory.ExteriorAlgebra(v, field);
        var w = ext.WedgeProduct(e1, e0);               // e1 ^ e0 = -e0 ^ e1
        var volume = ext.CreateKForm(new Vec3(1, 2, 0), new Vec3(0, 1, 3), new Vec3(2, 0, 1));  // det = 13 = 3

        // Q(v) = x^2 + y^2 + z^2: e0 e0 = 1, (e0 e1)^2 = -1
        var cl = TensorFactory.CliffordAlgebra(v, u => (u.X * u.X + u.Y * u.Y + u.Z * u.Z) % 5, field);
        var bivector = cl.CliffordProduct(e0, e1);
        var square = bivector.Multiply(bivector);       // -1 = 4 in F_5
        #endregion

        Assert.Equal(4, w.Coefficient(0, 1));
        Assert.Equal(3, volume.Coefficient(0, 1, 2));
        Assert.Equal(cl.FromScalar(4), square);
    }

    [Fact]
    public void KillingForm()
    {
        #region KillingForm
        static Matrix<Rational> M(int a, int b, int c, int d) => new(new Rational[,] { { a, b }, { c, d } });
        var sl2 = new SpecialLinearLieAlgebra(2, RationalField.Instance);
        int dim = sl2.Dimension;                        // 3 = 2^2 - 1
        var h = M(1, 0, 0, -1);
        var adH = sl2.AdjointMatrix(h);                 // ad H in the basis of sl(2)
        Rational b = sl2.KillingForm(h, h);             // tr(ad H ad H) = 2^2 + 0 + (-2)^2 = 8
        #endregion

        Assert.Equal(3, dim);
        Assert.Equal(Rational.Zero, adH.Trace);
        Assert.Equal((Rational)8, b);
    }

    [Fact]
    public void ProductsInSet()
    {
        #region ProductsInSet
        var x = new SetObject("X", "integers", typeof(int));
        var a = new SetObject("A", "integers", typeof(int));
        var b = new SetObject("B", "integers", typeof(int));
        var product = SetConstructions.Product(a, b);
        var f1 = new SetMorphism("f1", x, a, n => (int)n + 1);
        var f2 = new SetMorphism("f2", x, b, n => (int)n * 2);

        var u = product.UniversalMorphism(x, [f1, f2]); // <f1, f2>: x -> (x + 1, 2x)
        object pair = u.Function(3);                    // (4, 6)
        object first = product.LeftProjection.Function(pair);   // 4 = f1(3)
        #endregion

        Assert.Equal(((object)4, (object)6), pair);
        Assert.Equal(4, first);
    }

    [Fact]
    public void PullbackInSet()
    {
        #region PullbackInSet
        var x = new SetObject("X", "integers", typeof(int));
        var a = new SetObject("A", "integers", typeof(int));
        var b = new SetObject("B", "integers", typeof(int));
        var pb = new SetObject("P", "pairs", typeof(object));
        var p1 = new SetMorphism("p1", pb, a, pair => ((ValueTuple<object, object>)pair).Item1);
        var p2 = new SetMorphism("p2", pb, b, pair => ((ValueTuple<object, object>)pair).Item2);
        var pullback = new Pullback<SetObject, SetMorphism>(pb, a, b, p1, p2,
            (v, h1, h2) => new SetMorphism($"<{h1.Id}, {h2.Id}>", v, pb, n => (h1.Function(n), h2.Function(n))));

        var h1 = new SetMorphism("h1", x, a, n => (int)n);       // x
        var h2 = new SetMorphism("h2", x, b, n => (int)n + 3);   // x + 3, same residue mod 3 as x
        var u = pullback.UniversalMorphism(x, [h1, h2]);
        object pair = u.Function(4);                             // (4, 7)
        #endregion

        Assert.Equal(((object)4, (object)7), pair);
    }

    [Fact]
    public void PushoutAndLimit()
    {
        #region PushoutAndLimit
        var c = SetObject.Finite("C", "point", new[] { 0 });
        var a = SetObject.Finite("A", "A", new[] { 0, 1, 2 });
        var b = SetObject.Finite("B", "B", new[] { 0, 1 });
        var f = new SetMorphism("f", c, a, _ => 0);
        var g = new SetMorphism("g", c, b, _ => 0);
        var pushout = SetConstructions.Pushout(f, g);              // glue the two points 0
        int glued = pushout.PushoutObject.Elements!.Count;         // 3 + 2 - 1 = 4

        var parity = new SetMorphism("r", a, b, x => (int)x % 2);
        var graph = SetConstructions.Limit([a, b], parity);        // the graph of r: (0, 0), (1, 1), (2, 0)
        var id = new SetMorphism("id", a, a, x => x);
        var u = graph.UniversalMorphism(a, [id, parity]);          // x -> (x, r(x))
        var image = (CompatibleFamily)u.Apply(2);                  // (2, 0)
        #endregion

        Assert.Equal(4, glued);
        Assert.Equal(3, graph.LimitObject.Elements!.Count);
        Assert.Equal(new CompatibleFamily(2, 0), image);
        var toB = new SetMorphism("h", a, b, x => (int)x % 2);
        var idB = new SetMorphism("idB", b, b, x => x);
        var induced = pushout.UniversalMorphism(b, toB, idB);
        Assert.Equal(1, induced.Apply(pushout.LeftInjection.Apply(1)));
        Assert.Throws<ArgumentException>(() => pushout.UniversalMorphism(b, new SetMorphism("one", a, b, _ => 1), idB));
        Assert.Single(SetConstructions.Limit([]).LimitObject.Elements!);
        Assert.Equal(6, SetConstructions.Limit([a, b]).LimitObject.Elements!.Count);
    }

    [Fact]
    public void SchreierSims()
    {
        #region SchreierSims
        Permutation P(string cycles) => Permutation.Parse(cycles, 48);
        var cube = new PermutationGroup(48,                 // the six face turns of the Rubik's cube on its 48 movable facets
            P("(1 3 8 6)(2 5 7 4)(9 33 25 17)(10 34 26 18)(11 35 27 19)"),
            P("(9 11 16 14)(10 13 15 12)(1 17 41 40)(4 20 44 37)(6 22 46 35)"),
            P("(17 19 24 22)(18 21 23 20)(6 25 43 16)(7 28 42 13)(8 30 41 11)"),
            P("(25 27 32 30)(26 29 31 28)(3 38 43 19)(5 36 45 21)(8 33 48 24)"),
            P("(33 35 40 38)(34 37 39 36)(3 9 46 32)(2 12 47 29)(1 14 48 27)"),
            P("(41 43 48 46)(42 45 47 44)(14 22 30 38)(15 23 31 39)(16 24 32 40)"));
        var order = cube.Size;                              // 43252003274489856000 = 2^27 3^14 5^3 7^2 11
        bool twist = cube.Contains(P("(1 9 35)"));          // false: a single twisted corner is unreachable
        var m11 = new PermutationGroup(11, Permutation.Parse("(1 2 3 4 5 6 7 8 9 10 11)", 11),
                                           Permutation.Parse("(3 7 11 8)(4 10 5 6)", 11));   // Mathieu group, order 7920
        #endregion

        Assert.Equal(System.Numerics.BigInteger.Parse("43252003274489856000"), order);
        Assert.False(twist);
        Assert.Equal(7920, m11.Order);
    }
}
