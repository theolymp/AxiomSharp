using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Calculus.ComplexAnalysis;

namespace AxiomSharp.Calculus.Tests;

public class ComplexAnalysisTests
{
    private static readonly Expression z = Expression.Variable("z");
    private static readonly VariableExpression x = new("x");
    private static readonly VariableExpression y = new("y");
    private static readonly Expression i = Expression.Variable("i");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(40));

    private static void Close(Rational expected, Rational actual, Rational? tol = null) =>
        Assert.True(Rational.Abs(expected - actual) < (tol ?? Tol), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static void Close(ComplexOf<Rational> expected, ComplexOf<Rational> actual, Rational? tol = null)
    {
        Close(expected.Re, actual.Re, tol);
        Close(expected.Im, actual.Im, tol);
    }

    /// <summary>A decimal literal such as "-0.1549" as an exact rational.</summary>
    private static Rational R(string decimalText)
    {
        bool negative = decimalText.StartsWith('-');
        var t = decimalText.TrimStart('-');
        int dot = t.IndexOf('.');
        var digits = t.Replace(".", "");
        int scale = dot < 0 ? 0 : t.Length - dot - 1;
        var value = new Rational(BigInteger.Parse(digits), BigInteger.Pow(10, scale));
        return negative ? -value : value;
    }

    #region Cauchy–Riemann and holomorphy

    [Fact]
    public void Split_into_real_and_imaginary_part()
    {
        // z² = (x + iy)² = x² - y² + 2ixy; at (2, 3): u = -5, v = 12
        var f = ComplexFunction.FromExpression(z * z, "z");
        Assert.Equal(new ComplexOf<Rational>(-5, 12), f.Evaluate(new ComplexOf<Rational>(2, 3), EvaluationContext.Empty));
        // 1/z = (x - iy)/(x² + y²): at 1 + i: (1 - i)/2
        var g = ComplexFunction.FromExpression(1 / z, "z");
        Assert.Equal(new ComplexOf<Rational>(new Rational(1, 2), new Rational(-1, 2)), g.Evaluate(new ComplexOf<Rational>(1, 1), EvaluationContext.Empty));
        // (z + i)·conj(z) at z = 1 + 2i: (1 + 3i)(1 - 2i) = 1 - 2i + 3i + 6 = 7 + i
        var h = ComplexFunction.FromExpression((z + i) * new FunctionExpression("conj", z), "z");
        Assert.Equal(new ComplexOf<Rational>(7, 1), h.Evaluate(new ComplexOf<Rational>(1, 2), EvaluationContext.Empty));
    }

    [Fact]
    public void Cauchy_Riemann_decided_symbolically()
    {
        // holomorphic: polynomials, e^z, sin z, 1/z, Log z
        foreach (var f in new[] { z * z * z - 2 * z, Expression.Exp(z), Expression.Sin(z), 1 / (z * z + 1), Expression.Ln(z), Expression.Cosh(z) })
        {
            var cr = ComplexFunction.FromExpression(f, "z").CauchyRiemann();
            Assert.True(cr.Holds, f.ToString());
        }
        // e^z: u_x = v_y = e^x cos y exactly
        var e = ComplexFunction.FromExpression(Expression.Exp(z), "z").CauchyRiemann();
        Assert.True(e.IsExact);
        // conj z = x - iy: u_x = 1, v_y = -1, so the first residual is 2
        var conj = ComplexFunction.FromExpression(new FunctionExpression("conj", z), "z").CauchyRiemann();
        Assert.False(conj.Holds);
        Assert.True(conj.IsExact);
        Assert.Equal(Expression.Constant(2), conj.RealResidual);
        // |z|² = x² + y²: residuals 2x and 2y vanish only at 0
        var abs2 = ComplexFunction.FromExpression(z * new FunctionExpression("conj", z), "z");
        Assert.False(abs2.CauchyRiemann().Holds);
        Assert.True(abs2.IsComplexDifferentiableAt(ComplexOf<Rational>.Zero));
        Assert.False(abs2.IsComplexDifferentiableAt(new ComplexOf<Rational>(1, 0)));
        Assert.False(abs2.IsHolomorphicAt(ComplexOf<Rational>.Zero));
    }

    [Fact]
    public void Holomorphy_at_points_and_the_old_IsAnalytic()
    {
        var inv = ComplexFunction.FromExpression(1 / z, "z");
        Assert.True(inv.IsHolomorphicAt(new ComplexOf<Rational>(1, 1)));
        Assert.False(inv.IsHolomorphicAt(ComplexOf<Rational>.Zero));   // 1/(x² + y²) undefined
        // the old API used to accept u = x, v = -y (residuals are non-zero constants)
        Assert.False(new ComplexFunction(x, -y).IsAnalytic(x, y));
        Assert.True(new ComplexFunction(x * x - y * y, 2 * x * y).IsAnalytic(x, y));
        // derivative of z² is 2z: u_x + i v_x = 2x + 2iy
        var d = ComplexFunction.FromExpression(z * z, "z").Derivative();
        Assert.Equal(new ComplexOf<Rational>(2, 4), d.Evaluate(new ComplexOf<Rational>(1, 2), EvaluationContext.Empty));
    }

    #endregion

    #region Möbius transformations

    [Fact]
    public void Mobius_from_three_points()
    {
        var I = ComplexOf<Rational>.I;
        // 1, i, -1 -> 0, 1, ∞ is T(z) = (z - 1)(i + 1)/((z + 1)(i - 1)); T(0) = -(1 + i)/(i - 1) = i
        var t = MobiusTransformation.FromThreePoints(1, I, -1, 0, 1, null);
        Assert.Equal((ComplexOf<Rational>?)ComplexOf<Rational>.Zero, t.Apply(1));
        Assert.Equal((ComplexOf<Rational>?)ComplexOf<Rational>.One, t.Apply(I));
        Assert.Null(t.Apply(-1));
        Assert.Equal((ComplexOf<Rational>?)I, t.Apply(0));
        // the Cayley map (z - i)/(z + i) sends i -> 0, 0 -> -1, ∞ -> 1
        var cayley = new MobiusTransformation(1, -I, 1, I);
        Assert.True(MobiusTransformation.FromThreePoints(I, 0, null, 0, -1, 1).IsSameMap(cayley));
        Assert.Equal(ConformalMappings.CayleyTransform(new ComplexOf<Rational>(2, 3)), cayley.Apply(new ComplexOf<Rational>(2, 3)));
        // composition with the inverse is the identity; (z+1) ∘ (2z) = 2z + 1
        Assert.Equal(MobiusType.Identity, t.Compose(t.Inverse()).Normalized().Classify());
        var shift = new MobiusTransformation(1, 1, 0, 1);
        var scale = new MobiusTransformation(2, 0, 0, 1);
        Assert.Equal((ComplexOf<Rational>?)new ComplexOf<Rational>(7), shift.Compose(scale).Apply(3));
        Assert.Equal((ComplexOf<Rational>?)new ComplexOf<Rational>(8), scale.Compose(shift).Apply(3));
        // cross ratio is invariant: (T z, T z1, T z2, T z3) = (z, z1, z2, z3)
        var m = new MobiusTransformation(new ComplexOf<Rational>(2, 1), 3, 1, new ComplexOf<Rational>(0, -1));
        ComplexOf<Rational>?[] p = [new ComplexOf<Rational>(5, 2), 0, 1, new ComplexOf<Rational>(-1, 3)];
        Assert.Equal(MobiusTransformation.CrossRatio(p[0], p[1], p[2], p[3]),
            MobiusTransformation.CrossRatio(m.Apply(p[0]), m.Apply(p[1]), m.Apply(p[2]), m.Apply(p[3])));
    }

    [Fact]
    public void Mobius_fixed_points_and_classification()
    {
        // (2z + 1)/(z + 1): z² - z - 1 = 0, z = (1 ± √5)/2; τ = 9/1 > 4
        var t = new MobiusTransformation(2, 1, 1, 1);
        Assert.Equal(MobiusType.Hyperbolic, t.Classify());
        var fp = t.FixedPoints();
        var golden = (1 + RationalMath.Sqrt(5, 40)) / 2;
        Close(golden, Value(fp[0].Point!.Real));
        Close(1 - golden, Value(fp[1].Point!.Real));
        // rotation iz: fixed points ∞ and 0, τ = (1 + i)²/i = 2 (elliptic)
        var rot = new MobiusTransformation(ComplexOf<Rational>.I, 0, 0, 1);
        Assert.Equal(MobiusType.Elliptic, rot.Classify());
        Assert.Equal(2, rot.FixedPoints().Count);
        Assert.True(rot.FixedPoints()[0].IsInfinity);
        // translation z + 1: ∞ is a double fixed point (parabolic)
        var tr = new MobiusTransformation(1, 1, 0, 1);
        Assert.Equal(MobiusType.Parabolic, tr.Classify());
        Assert.Equal(2, Assert.Single(tr.FixedPoints()).Multiplicity);
        // 2iz: τ = (1 + 2i)²/(2i) = 2 + 3i/2 (loxodromic)
        Assert.Equal(MobiusType.Loxodromic, new MobiusTransformation(new ComplexOf<Rational>(0, 2), 0, 0, 1).Classify());
        // (z + i/2)/(z + 1): Δ = 4bc = 2i = (1 + i)², fixed points ±(1 + i)/2, checked by T((1+i)/2) = (1/2 + i)/((3 + i)/2) = (1 + i)/2
        var g = new MobiusTransformation(1, new ComplexOf<Rational>(0, new Rational(1, 2)), 1, 1);
        var gp = g.FixedPoints();
        Assert.Equal(new Rational(1, 2), Value(gp[0].Point!.Real));
        Assert.Equal(new Rational(1, 2), Value(gp[0].Point!.Imaginary));
        Assert.Equal((ComplexOf<Rational>?)new ComplexOf<Rational>(new Rational(1, 2), new Rational(1, 2)), g.Apply(new ComplexOf<Rational>(new Rational(1, 2), new Rational(1, 2))));
        // (z + i/4)/(z + 1): Δ = i, √i = (1 + i)/√2 is not Gaussian: fixed points ±(1 + i)/(2√2) ≈ ±0.35355(1 + i)
        var h = new MobiusTransformation(1, new ComplexOf<Rational>(0, new Rational(1, 4)), 1, 1).FixedPoints();
        var s = RationalMath.Sqrt(2, 40) / 4;
        Close(s, Value(h[0].Point!.Real));
        Close(s, Value(h[0].Point!.Imaginary));
        Close(-s, Value(h[1].Point!.Imaginary));
    }

    #endregion

    [Fact]
    public void Line_integral_uses_the_fourth_order_simpson_rule()
    {
        // ∫ z² dz along γ(t) = t + i t², t ∈ [0, 1]: z³/3 from 0 to 1 + i gives (1 + i)³/3 = (-2 + 2i)/3
        var f = ComplexAnalysis.ComplexFunction.FromExpression(z * z, "z");
        ComplexOf<Rational> Gamma(Rational t) => new(t, t * t);
        ComplexOf<Rational> Dgamma(Rational t) => new(1, 2 * t);
        var exact = new ComplexOf<Rational>(new Rational(-2, 3), new Rational(2, 3));
        Rational Err(int n)
        {
            var d = ComplexAnalysis.ComplexIntegration.LineIntegral(f, Gamma, Dgamma, 0, 1, n) - exact;
            return Rational.Abs(d.Re) + Rational.Abs(d.Im);
        }
        var e10 = Err(10);
        var e20 = Err(20);
        // fourth order: halving h divides the error by about 2⁴ = 16
        var ratio = e10 / e20;
        Assert.True(ratio > 12 && ratio < 20, $"{ratio.ToDouble()}");
        Assert.True(Err(200) < new Rational(1, 100_000_000));
        // on the segment γ(t) = t(1 + i) the integrand (1 + i)³t² is a quadratic in t: one Simpson panel is exact
        ComplexOf<Rational> Line(Rational t) => new(t, t);
        var straight = ComplexAnalysis.ComplexIntegration.LineIntegral(f, Line, _ => new ComplexOf<Rational>(1, 1), 0, 1, 1);
        Assert.Equal(exact, straight);
    }

    #region Laurent series and singularities

    [Fact]
    public void Laurent_series_in_disk_and_annulus()
    {
        var f = 1 / (z * (z - 1));
        // 0 < |z| < 1: -1/z · 1/(1 - z) = -Σ z^{n-1}: c_n = -1 for n ≥ -1
        var disk = Laurent(f, "z", ComplexOf<Rational>.Zero, -3, 3);
        Assert.Equal(Rational.Zero, Value(disk.InnerRadius));
        Assert.Equal(Rational.One, Value(disk.OuterRadius!));
        for (int n = -1; n <= 3; n++)
        {
            Assert.Equal(Rational.NegativeOne, Value(disk.Coefficient(n).Real));
        }

        Assert.Equal(Rational.Zero, Value(disk.Coefficient(-2).Real));
        Assert.True(disk.PrincipalPartIsFinite);
        // |z| > 1: 1/z² · 1/(1 - 1/z) = Σ z^{-n-2}: c_{-2} = c_{-3} = … = 1, no c_{-1}, c_0
        var outer = Laurent(f, "z", ComplexOf<Rational>.Zero, -5, 2, radius: 2);
        Assert.Equal(Rational.One, Value(outer.InnerRadius));
        Assert.Null(outer.OuterRadius);
        Assert.False(outer.PrincipalPartIsFinite);
        foreach (var n in new[] { -5, -4, -3, -2 })
        {
            Assert.Equal(Rational.One, Value(outer.Coefficient(n).Real));
        }

        Assert.Equal(Rational.Zero, Value(outer.Coefficient(-1).Real));
        Assert.Equal(Rational.Zero, Value(outer.Coefficient(0).Real));
        // around 1: 1/(w(1 + w)) = Σ (-1)^n w^{n-1}: 1, -1, 1
        var at1 = Laurent(f, "z", 1, -1, 1);
        Assert.Equal(new Rational[] { 1, -1, 1 }, at1.Terms.Select(t => Value(t.Coefficient.Real)).ToArray());
    }

    [Fact]
    public void Laurent_series_at_an_algebraic_centre()
    {
        // at z0 = √2 for 1/(z² - 2) = 1/(w(w + 2√2)) = Σ (-1)^n w^{n-1}/(2√2)^{n+1}:
        // c_{-1} = 1/(2√2) = √2/4, c_0 = -1/8, c_1 = 1/(16√2) = √2/32; the other pole -√2 is 2√2 away
        var sqrt2 = new AlgebraicNumber(0, 1, 0, 0, 2);
        var s = LaurentAt(1 / (z * z - 2), "z", sqrt2, -1, 1);
        var r2 = RationalMath.Sqrt(2, 45);
        Close(r2 / 4, Value(s.Coefficient(-1).Real));
        Close(new Rational(-1, 8), Value(s.Coefficient(0).Real));
        Close(r2 / 32, Value(s.Coefficient(1).Real));
        Close(2 * r2, Value(s.OuterRadius!));
        Assert.Equal(sqrt2, s.AlgebraicCenter);
        // the truncated series at z = √2 + 1/10 against f itself (error ~ |w|²/(2√2)³)
        var at = Value(s.ToExpression(z).Substitute("z", Expression.Sqrt(2) + Expression.Constant(new Rational(1, 10))));
        var exact = 1 / ((r2 + new Rational(1, 10)) * (r2 + new Rational(1, 10)) - 2);
        Assert.True(Rational.Abs(at - exact) < new Rational(1, 1000));
        // a pole in another quadratic field cannot be combined with the centre
        Assert.Throws<NotSupportedException>(() => LaurentAt(1 / ((z * z - 2) * (z * z - 3)), "z", sqrt2, -1, 1));
    }

    [Fact]
    public void Laurent_series_with_complex_and_irrational_poles()
    {
        // 1/(z² + 1) = Σ (-1)^n z^{2n} for |z| < 1
        var g = 1 / (z * z + 1);
        var taylor = Laurent(g, "z", ComplexOf<Rational>.Zero, 0, 4);
        Assert.Equal(new Rational[] { 1, 0, -1, 0, 1 }, Enumerable.Range(0, 5).Select(n => Value(taylor.Coefficient(n).Real)).ToArray());
        Assert.All(Enumerable.Range(0, 5), n => Assert.Equal(Rational.Zero, Value(taylor.Coefficient(n).Imaginary)));
        // around i: 1/(w(w + 2i)) = 1/(2iw) · 1/(1 + w/(2i)): c_{-1} = -i/2 (the residue), c_0 = -1/(2i)² = 1/4; outer radius 2
        var ati = Laurent(g, "z", ComplexOf<Rational>.I, -1, 0);
        Assert.Equal(new Rational(-1, 2), Value(ati.Coefficient(-1).Imaginary));
        Assert.Equal(new Rational(1, 4), Value(ati.Coefficient(0).Real));
        Assert.Equal(new Rational(2), Value(ati.OuterRadius!));
        // 1/(z² - 2) = -(1/2) Σ (z²/2)^n: c_0 = -1/2, c_2 = -1/4 (poles ±√2 combine to rationals)
        var h = Laurent(1 / (z * z - 2), "z", ComplexOf<Rational>.Zero, 0, 2);
        Assert.Equal(Expression.Constant(new Rational(-1, 2)), h.Coefficient(0).Real);
        Assert.Equal(Expression.Constant(new Rational(-1, 4)), h.Coefficient(2).Real);
        Close(RationalMath.Sqrt(2, 40), Value(ComplexSeries.RadiusOfConvergence(1 / (z * z - 2), "z", ComplexOf<Rational>.Zero)!));
        Assert.Null(ComplexSeries.RadiusOfConvergence(z * z, "z", ComplexOf<Rational>.Zero));
        Assert.Throws<ArgumentException>(() => Laurent(g, "z", ComplexOf<Rational>.Zero, 0, 1, radius: 1));   // ±i on the circle
    }

    [Fact]
    public void Expansion_and_classification_at_infinity()
    {
        // (z² + 1)/(z - 2) = z + 2 + 5/(z - 2) = z + 2 + 5 Σ_{n≥0} 2^n z^{-n-1} for |z| > 2: c_1 = 1, c_0 = 2, c_{-1} = 5, c_{-2} = 10, c_{-3} = 20
        var f = (z * z + 1) / (z - 2);
        var atInf = LaurentAtInfinity(f, "z", -3, 1);
        Assert.Equal(new Rational(2), Value(atInf.InnerRadius));
        Assert.Null(atInf.OuterRadius);
        Assert.Equal(new Rational[] { 20, 10, 5, 2, 1 }, Enumerable.Range(-3, 5).Select(n => Value(atInf.Coefficient(n).Real)).ToArray());
        // 1/(z² + 1) at ∞: z^{-2} (1 + z^{-2})^{-1} = z^{-2} - z^{-4} + …
        var g = LaurentAtInfinity(1 / (z * z + 1), "z", -4, 0);
        Assert.Equal(new Rational[] { -1, 0, 1, 0, 0 }, Enumerable.Range(-4, 5).Select(n => Value(g.Coefficient(n).Real)).ToArray());

        // classification via g(w) = f(1/w) at w = 0
        var cubic = ClassifySingularityAtInfinity(z * z * z + z, "z");
        Assert.Equal((SingularityKind.Pole, 3), (cubic.Kind, cubic.Order));      // f ~ z³
        Assert.Equal((SingularityKind.Pole, 1), (ClassifySingularityAtInfinity(f, "z").Kind, ClassifySingularityAtInfinity(f, "z").Order));
        var decaying = ClassifySingularityAtInfinity(1 / (z * z + 1), "z");
        Assert.Equal((SingularityKind.Regular, 2), (decaying.Kind, decaying.Order)); // zero of order 2 at ∞
        Assert.Equal(SingularityKind.Regular, ClassifySingularityAtInfinity((z * z + 1) / (z * z - 1), "z").Kind);
        Assert.Equal(SingularityKind.Essential, ClassifySingularityAtInfinity(Expression.Exp(z), "z").Kind);   // e^{1/w}
        Assert.Equal(SingularityKind.Essential, ClassifySingularityAtInfinity(Expression.Sin(z), "z").Kind);
        Assert.Equal(SingularityKind.BranchPoint, ClassifySingularityAtInfinity(Expression.Sqrt(z), "z").Kind);
    }

    [Fact]
    public void Classification_of_singularities()
    {
        var zero = ComplexOf<Rational>.Zero;
        SingularityKind Kind(Expression f, ComplexOf<Rational> p) => ClassifySingularity(f, "z", p).Kind;
        // rational functions: exact
        var r = ClassifySingularity(1 / Expression.Pow(z * z + 1, 2), "z", ComplexOf<Rational>.I);
        Assert.Equal((SingularityKind.Pole, 2, true), (r.Kind, r.Order, r.IsExact));
        var rem = ClassifySingularity((z * z - 1) / (z - 1), "z", 1);
        Assert.Equal((SingularityKind.Removable, 0, true), (rem.Kind, rem.Order, rem.IsExact));
        // sin z / z: sin z = z - z³/6 + …, removable
        Assert.Equal(SingularityKind.Removable, Kind(Expression.Sin(z) / z, zero));
        // (e^z - 1)/z²: e^z - 1 has a simple zero, so a simple pole
        var p = ClassifySingularity((Expression.Exp(z) - 1) / (z * z), "z", zero);
        Assert.Equal((SingularityKind.Pole, 1), (p.Kind, p.Order));
        Assert.False(p.IsExact);
        // (1 - cos z)/z²: 1 - cos z = z²/2 - …, removable
        Assert.Equal(SingularityKind.Removable, Kind((1 - Expression.Cos(z)) / (z * z), zero));
        // 1/(1 - cos z): pole of order 2; 1/sin z: simple pole
        Assert.Equal(2, ClassifySingularity(1 / (1 - Expression.Cos(z)), "z", zero).Order);
        Assert.Equal(SingularityKind.Pole, Kind(1 / Expression.Sin(z), zero));
        // essential: e^{1/z} = Σ 1/(n! zⁿ), z² e^{1/z}, sin(1/z)
        Assert.Equal(SingularityKind.Essential, Kind(Expression.Exp(1 / z), zero));
        Assert.Equal(SingularityKind.Essential, Kind(z * z * Expression.Exp(1 / z), zero));
        Assert.Equal(SingularityKind.Essential, Kind(Expression.Sin(1 / z), zero));
        // branch points
        Assert.Equal(SingularityKind.BranchPoint, Kind(Expression.Sqrt(z), zero));
        Assert.Equal(SingularityKind.BranchPoint, Kind(Expression.Ln(z), zero));
        // regular points with zeros: sin z - z has a zero of order 3
        var reg = ClassifySingularity(Expression.Sin(z) - z, "z", zero);
        Assert.Equal((SingularityKind.Regular, 3), (reg.Kind, reg.Order));
        // complex point: (e^{z - i} - 1)/(z - i)² has a simple pole at i
        var c = ClassifySingularity((Expression.Exp(z - i) - 1) / Expression.Pow(z - i, 2), "z", ComplexOf<Rational>.I);
        Assert.Equal((SingularityKind.Pole, 1), (c.Kind, c.Order));
    }

    #endregion

    #region Branches of log and powers

    [Fact]
    public void Logarithm_branches_exact()
    {
        // Log(-1) = iπ; Log(1 + i) = ln√2 + iπ/4; log_1(1) = 2πi
        var l = Branches.Log(-1);
        Assert.Equal(Rational.Zero, Value(l.Real));
        Assert.Equal(Expression.Pi, l.Imaginary);
        var l2 = Branches.Log(new ComplexOf<Rational>(1, 1));
        Close(RationalMath.Ln(2, 40) / 2, Value(l2.Real));
        Close(RationalMath.Pi(40) / 4, Value(l2.Imaginary));
        Close(2 * RationalMath.Pi(40), Value(Branches.Log(1, 1).Imaginary));
        // Arg in (-π, π]: Arg(-1 - i) = -3π/4, Arg(-1 + 2i) = π - arctan 2
        Close(-3 * RationalMath.Pi(40) / 4, Value(Branches.Argument(new ComplexOf<Rational>(-1, -1))));
        Close(RationalMath.Pi(40) - RationalMath.Atan(2, 40), Value(Branches.Argument(new ComplexOf<Rational>(-1, 2))));
        // |3 + 4i| = 5: ln 5 exactly
        Assert.Equal(Expression.Ln(Expression.Constant(5)), Branches.LnModulus(new ComplexOf<Rational>(3, 4)));
    }

    [Fact]
    public void Powers_and_roots_branches()
    {
        // cube roots of -8: 2e^{iπ/3} = 1 + i√3, 2e^{iπ} = -2, 2e^{5iπ/3} = 1 - i√3
        var roots = Branches.Roots(-8, 3);
        var s3 = RationalMath.Sqrt(3, 40);
        Close(1, Value(roots[0].Real)); Close(s3, Value(roots[0].Imaginary));
        Close(-2, Value(roots[1].Real)); Close(0, Value(roots[1].Imaginary));
        Close(1, Value(roots[2].Real)); Close(-s3, Value(roots[2].Imaginary));
        // i^i = e^{i·iπ/2} = e^{-π/2} (principal), e^{-5π/2} (k = 1)
        var ii = Branches.Power(ComplexOf<Rational>.I, ComplexOf<Rational>.I);
        Close(RationalMath.Exp(-RationalMath.Pi(40) / 2, 40), Value(ii.Real));
        Close(0, Value(ii.Imaginary));
        Close(RationalMath.Exp(-5 * RationalMath.Pi(40) / 2, 40), Value(Branches.Power(ComplexOf<Rational>.I, ComplexOf<Rational>.I, 1).Real));
        // integer powers are exact Gaussian rationals: (1 + i)^4 = -4
        Assert.Equal(Expression.Constant(-4), Branches.Power(new ComplexOf<Rational>(1, 1), 4).Real);
        // number of values
        Assert.Equal(1, Branches.DistinctPowerValues(2));
        Assert.Equal(3, Branches.DistinctPowerValues(new Rational(2, 3)));
        Assert.Null(Branches.DistinctPowerValues(ComplexOf<Rational>.I));
        // exact square roots: √(3 + 4i) = 2 + i, √(-4) = 2i, √2 not Gaussian
        Assert.Equal(new ComplexOf<Rational>(2, 1), Branches.SqrtExact(new ComplexOf<Rational>(3, 4)));
        Assert.Equal(new ComplexOf<Rational>(0, 2), Branches.SqrtExact(-4));
        Assert.Null(Branches.SqrtExact(2));
    }

    #endregion

    #region Formerly floating-point or placeholder members

    [Fact]
    public void Special_functions_of_a_complex_argument()
    {
        var tol = new Rational(1, BigInteger.Pow(10, 18));
        // Γ(i) = -0.15494982830181068512 - 0.49801566811835604271 i; |Γ(i)|² = π/sinh π (reflection formula)
        var g = SpecialComplexFunctions.Gamma(ComplexOf<Rational>.I);
        Close(new ComplexOf<Rational>(R("-0.15494982830181068512"), R("-0.49801566811835604271")), g, tol);
        Close(RationalMath.Pi(40) / RationalMath.Sinh(RationalMath.Pi(40), 40), g.Re * g.Re + g.Im * g.Im, tol);
        // Γ(z + 1) = zΓ(z) at z = 1/2 + i
        var z0 = new ComplexOf<Rational>(new Rational(1, 2), 1);
        Close(z0 * SpecialComplexFunctions.Gamma(z0), SpecialComplexFunctions.Gamma(z0 + 1), tol);
        // ζ(i) = 0.00330022368532410287 - 0.41815544914132167669 i; first zero 1/2 + 14.134725141734693790 i
        Close(new ComplexOf<Rational>(R("0.00330022368532410287"), R("-0.41815544914132167669")), SpecialComplexFunctions.RiemannZeta(ComplexOf<Rational>.I), tol);
        var zero = SpecialComplexFunctions.RiemannZeta(new ComplexOf<Rational>(new Rational(1, 2), R("14.134725141734693790457251983562")));
        Close(ComplexOf<Rational>.Zero, zero, tol);
        Close(new ComplexOf<Rational>(new Rational(-1, 12)), SpecialComplexFunctions.RiemannZeta(-1), tol);
        // erf(i) = i·erfi(1) = 1.65042575879754287602 i; erf(1 + i) = 1.31615128169794764488 + 0.19045346923783468628 i (power series summed to 50 digits)
        Close(new ComplexOf<Rational>(0, R("1.65042575879754287602")), SpecialComplexFunctions.ErrorFunction(ComplexOf<Rational>.I), tol);
        Close(new ComplexOf<Rational>(R("1.31615128169794764488"), R("0.19045346923783468628")), SpecialComplexFunctions.ErrorFunction(new ComplexOf<Rational>(1, 1)), tol);
        // W(1) = Ω = 0.56714329040978387300; W e^W = z for other branches
        Close(new ComplexOf<Rational>(R("0.56714329040978387300")), SpecialComplexFunctions.LambertW(1), tol);
        foreach (var k in new[] { 0, 1, -1 })
        {
            var a = new ComplexOf<Rational>(1, 1);
            var w = SpecialComplexFunctions.LambertW(a, branch: k);
            Close(a, w * ComplexOf<Rational>.Exp(w), new Rational(1, BigInteger.Pow(10, 15)));
        }
    }

    [Fact]
    public void RealLambertW_agrees_with_the_complex_one()
    {
        // on -1/e < u < 0 the branches 0 and -1 are real: two independent algorithms give the same value
        var u = new Rational(-1, 4);
        var tol = new Rational(1, BigInteger.Pow(10, 15));
        Close(new ComplexOf<Rational>(RationalMath.LambertW(u, 30)), SpecialComplexFunctions.LambertW(u), tol);
        Close(new ComplexOf<Rational>(RationalMath.LambertWm1(u, 30)), SpecialComplexFunctions.LambertW(u, branch: -1), tol);
    }

    [Fact]
    public void Weierstrass_p_satisfies_its_differential_equation()
    {
        // ℘'² = 4℘³ - g₂℘ - g₃, ℘' by the five-point difference quotient (error O(h⁴))
        ComplexOf<Rational> g2 = 1, g3 = new ComplexOf<Rational>(new Rational(1, 2));
        var u = new ComplexOf<Rational>(new Rational(1, 2), new Rational(1, 4));
        var h = new ComplexOf<Rational>(new Rational(1, 1_000_000));
        var ctx = EvaluationContext.Empty.WithDigits(40);
        ComplexOf<Rational> P(ComplexOf<Rational> t) => SpecialComplexFunctions.WeierstrassP(t, g2, g3, ctx);
        var dp = (P(u - 2 * h) - 8 * P(u - h) + 8 * P(u + h) - P(u + 2 * h)) / (12 * h);
        var p = P(u);
        Close(dp * dp, 4 * p * p * p - g2 * p - g3, new Rational(1, BigInteger.Pow(10, 15)));
        // near 0: ℘(u) = u⁻² + g₂u²/20 + g₃u⁴/28 + …
        var small = new ComplexOf<Rational>(new Rational(1, 100));
        Close(new ComplexOf<Rational>(10000 + new Rational(1, 200000) + new Rational(1, 5_600_000_000)), P(small), new Rational(1, BigInteger.Pow(10, 12)));
    }

    [Fact]
    public void Weierstrass_periods_and_accuracy_near_lattice_points()
    {
        // g₂ = 4, g₃ = 0: e = 1, 0, -1, the square (lemniscatic) lattice with the real period π/M(√2, 1) = ϖ = 2.62205755429211981046...
        // (the lemniscate constant, 2∫₀¹ dt/√(1 - t⁴)) and the imaginary period iϖ.
        var varpi = new Rational(BigInteger.Parse("26220575542921198104648395898911194136827549514316"), BigInteger.Pow(10, 49));
        var ctx = EvaluationContext.Empty.WithDigits(30);
        var (w1, w2) = SpecialComplexFunctions.WeierstrassPeriods(4, 0, ctx);
        var tight = new Rational(1, BigInteger.Pow(10, 28));
        Close(varpi * varpi, w1.Re * w1.Re + w1.Im * w1.Im, tight);
        Close(varpi * varpi, w2.Re * w2.Re + w2.Im * w2.Im, tight);
        Assert.True(Rational.Abs((w1 * new ComplexOf<Rational>(w2.Re, -w2.Im)).Re) < tight);   // orthogonal periods
        // near the lattice point ϖ: ℘(ϖ + ε) = ℘(ε) = ε⁻² + g₂ε²/20 + c₄ε⁶ + …, c₄ = 3c₂²/9 = 1/75 (c₂ = 1/5, c₃ = 0)
        var eps = new ComplexOf<Rational>(new Rational(1, 1000), new Rational(1, 2000));
        var expected = (eps * eps).Reciprocal() + eps * eps / 5 + eps * eps * eps * eps * eps * eps / 75;
        var near = SpecialComplexFunctions.WeierstrassP(new ComplexOf<Rational>(varpi) + eps, 4, 0, ctx);
        Close(expected, near, new Rational(1, BigInteger.Pow(10, 18)));   // |℘| ≈ 6.4e5, relative 1e-24
        // far from the origin: ℘(3ϖ + 2iϖ + u) = ℘(u)
        var u = new ComplexOf<Rational>(new Rational(1, 2), new Rational(1, 4));
        var far = SpecialComplexFunctions.WeierstrassP(new ComplexOf<Rational>(3 * varpi, 2 * varpi) + u, 4, 0, ctx);
        Close(SpecialComplexFunctions.WeierstrassP(u, 4, 0, ctx), far, new Rational(1, BigInteger.Pow(10, 25)));
        // a non-rectangular lattice (g₂ = 1, g₃ = 1/2, complex roots): the periods are periods, ℘ stays accurate next to ω₁
        ComplexOf<Rational> g2 = 1, g3 = new ComplexOf<Rational>(new Rational(1, 2));
        var (p1, p2) = SpecialComplexFunctions.WeierstrassPeriods(g2, g3, ctx);
        Assert.True(Rational.Abs((p1 * new ComplexOf<Rational>(p2.Re, -p2.Im)).Im) > new Rational(1, 10));   // independent
        var small = new ComplexOf<Rational>(new Rational(1, 10_000));
        var atOrigin = SpecialComplexFunctions.WeierstrassP(small, g2, g3, ctx);
        Close(atOrigin, SpecialComplexFunctions.WeierstrassP(p1 + small, g2, g3, ctx), new Rational(1, BigInteger.Pow(10, 15)));
        Close(atOrigin, SpecialComplexFunctions.WeierstrassP(p2 - p1 + small, g2, g3, ctx), new Rational(1, BigInteger.Pow(10, 15)));
        Assert.Throws<ArgumentException>(() => SpecialComplexFunctions.WeierstrassPeriods(3, 1, ctx));   // 27 = 27: degenerate
    }

    [Fact]
    public void Branches_with_algebraic_and_symbolic_arguments()
    {
        var s2 = Expression.Sqrt(Expression.Constant(2));
        var s3 = Expression.Sqrt(Expression.Constant(3));
        var pi = RationalMath.Pi(40);
        // √2 + i√2 = 2e^{iπ/4}: Arg = π/4, ln|z| = ln 2
        var w = new ComplexExpression(s2, s2);
        Close(pi / 4, Value(Branches.Argument(w)));
        Close(RationalMath.Ln(2, 40), Value(Branches.LnModulus(w)));
        // -√3 + i = 2e^{5πi/6} (left half-plane: arctan(-1/√3) + π)
        var v = new ComplexExpression(-s3, Expression.Constant(1));
        Close(5 * pi / 6, Value(Branches.Argument(v)));
        Close(5 * pi / 6 + 2 * pi, Value(Branches.Log(v, 1).Imaginary));
        // square roots of √3 + i = 2e^{iπ/6}: ±√2 (cos π/12 + i sin π/12)
        var roots = Branches.Roots(new ComplexExpression(s3, Expression.Constant(1)), 2);
        var r2 = RationalMath.Sqrt(2, 40);
        Close(r2 * RationalMath.Cos(pi / 12, 40), Value(roots[0].Real));
        Close(-r2 * RationalMath.Sin(pi / 12, 40), Value(roots[1].Imaginary));
        // a parameter t: z = t + it, the half-angle form 2 arctan(b/(|z| + a)) gives π/4 for t = 1 and -3π/4 for t = -1
        var t = Expression.Variable("t");
        var arg = Branches.Argument(new ComplexExpression(t, t));
        Close(pi / 4, arg.Evaluate(EvaluationContext.Empty.WithDigits(40).With("t", 1)));
        Close(-3 * pi / 4, arg.Evaluate(EvaluationContext.Empty.WithDigits(40).With("t", -1)));
        // (√2 i)^{√2}: principal value e^{√2 (ln √2 + iπ/2)}, modulus 2^{√2/2}
        var p = Branches.Power(new ComplexExpression(Expression.Constant(0), s2), ComplexExpression.FromReal(s2));
        var modulus = RationalMath.Exp(r2 * RationalMath.Ln(r2, 40), 40);
        Close(modulus * RationalMath.Cos(r2 * pi / 2, 40), Value(p.Real));
    }

    [Fact]
    public void Mobius_fixed_points_with_algebraic_coefficients()
    {
        static ComplexExpression Z(Expression re, Expression im) => new(re, im);
        var s2 = Expression.Sqrt(Expression.Constant(2));
        var zero = Z(0, 0);
        // T(z) = w/z fixes the two roots of z² = w; all cases of the complex square root
        foreach (var (p, q) in new (Expression, Expression)[] { (s2, 0), (-s2, 0), (0, s2), (1, -s2), (-1, s2) })
        {
            var fixedPoints = new SymbolicMobiusTransformation(zero, Z(p, q), Z(1, 0), zero).FixedPoints();
            Assert.Equal(2, fixedPoints.Count);
            foreach (var f in fixedPoints)
            {
                var square = f.Point! * f.Point!;
                Close(Value(p), Value(square.Real));
                Close(Value(q), Value(square.Imaginary));
            }
            Close(0, Value(fixedPoints[0].Point!.Real + fixedPoints[1].Point!.Real));
        }
        // complex c: z = 1/(iz) has z² = -i
        var viaC = new SymbolicMobiusTransformation(zero, Z(1, 0), Z(0, 1), zero).FixedPoints()[0].Point!;
        Close(-1, Value((viaC * viaC).Imaginary));
        // √2 z + 1 fixes ∞ and 1/(1 - √2) = -1 - √2; z + √2 is parabolic
        var affine = new SymbolicMobiusTransformation(Z(s2, 0), Z(1, 0), zero, Z(1, 0)).FixedPoints();
        Assert.True(affine[0].IsInfinity);
        Close(-1 - RationalMath.Sqrt(2, 40), Value(affine[1].Point!.Real));
        Assert.Equal(2, Assert.Single(new SymbolicMobiusTransformation(Z(1, 0), Z(s2, 0), zero, Z(1, 0)).FixedPoints()).Multiplicity);
        Assert.Throws<InvalidOperationException>(() => new SymbolicMobiusTransformation(Z(s2, 0), zero, zero, Z(s2, 0)).FixedPoints());
        Assert.Throws<NotSupportedException>(() => new SymbolicMobiusTransformation(zero, Z(Expression.Variable("a"), 0), Z(1, 0), zero).FixedPoints());
    }

    [Fact]
    public void Mobius_transformation_with_algebraic_coefficients()
    {
        var s2 = Expression.Sqrt(Expression.Constant(2));
        var one = ComplexExpression.FromReal(Expression.Constant(1));
        var iUnit = new ComplexExpression(Expression.Constant(0), Expression.Constant(1));
        ComplexExpression Re(Expression e) => ComplexExpression.FromReal(e);
        // T(z) = √2 z + i from 0 -> i, 1 -> √2 + i, ∞ -> ∞
        var t = SymbolicMobiusTransformation.FromThreePoints(Re(Expression.Constant(0)), one, null, iUnit, new ComplexExpression(s2, Expression.Constant(1)), null);
        var image = t.Apply(new ComplexExpression(Expression.Constant(1), Expression.Constant(1)))!;   // √2(1 + i) + i
        var r2 = RationalMath.Sqrt(2, 40);
        Close(r2, Value(image.Real));
        Close(r2 + 1, Value(image.Imaginary));
        Assert.Null(t.Apply(null));
        // T⁻¹∘T is the identity; τ = (√2 + 1)²/√2 = 2 + 3/√2 ≈ 4.12 > 4: hyperbolic
        var identity = new SymbolicMobiusTransformation(one, Re(Expression.Constant(0)), Re(Expression.Constant(0)), one);
        Assert.True(t.Inverse().Compose(t).IsSameMap(identity));
        Assert.Equal(MobiusType.Hyperbolic, t.Classify());
        // the rotation z -> e^{iπ/4} z with a = (√2/2)(1 + i): τ = (a + 1)²/a = 2 + 2cos(π/4) = 2 + √2 < 4: elliptic
        var half = s2 / 2;
        var rotation = new SymbolicMobiusTransformation(new ComplexExpression(half, half), Re(Expression.Constant(0)), Re(Expression.Constant(0)), one);
        Assert.Equal(MobiusType.Elliptic, rotation.Classify());
        Close(2 + r2, Value(rotation.NormalizedTraceSquared.Real));
        // a parameter in the coefficients: no classification, but composition works symbolically
        var a = Expression.Variable("a");
        var scale = new SymbolicMobiusTransformation(Re(a), Re(Expression.Constant(0)), Re(Expression.Constant(0)), one);
        Assert.Null(scale.Classify());
        var twice = scale.Compose(scale);
        Close(9, twice.A.Real.Evaluate(EvaluationContext.Empty.With("a", 3)));
        // Gaussian-rational maps convert: the Cayley map (z - i)/(z + i) sends i to 0
        var cayley = SymbolicMobiusTransformation.From(new MobiusTransformation(1, -ComplexOf<Rational>.I, 1, ComplexOf<Rational>.I));
        var zero = cayley.Apply(iUnit)!;
        Close(0, Value(zero.Real));
        Close(0, Value(zero.Imaginary));
    }

    [Fact]
    public void Series_integrals_and_harmonic_functions()
    {
        // Taylor coefficients of e^z at 0: 1/n!; of z² at 1 + i: (1+i)² = 2i, 2(1+i), 1, 0
        var exp = ComplexSeries.TaylorCoefficients(ComplexFunction.FromExpression(Expression.Exp(z), "z"), ComplexOf<Rational>.Zero, 3, x, y);
        Assert.Equal(new ComplexOf<Rational>[] { 1, 1, new Rational(1, 2), new Rational(1, 6) }, exp);
        var sq = ComplexSeries.TaylorCoefficients(ComplexFunction.FromExpression(z * z, "z"), new ComplexOf<Rational>(1, 1), 3, x, y);
        Assert.Equal(new ComplexOf<Rational>[] { new ComplexOf<Rational>(0, 2), new ComplexOf<Rational>(2, 2), 1, 0 }, sq);
        // ∮_{|z|=1} dz/z = 2πi (the trapezoidal sum is exact for 1/z)
        var loop = ComplexIntegration.CircularContourIntegral(ComplexFunction.FromExpression(1 / z, "z"), ComplexOf<Rational>.Zero, 1, 16);
        Close(new ComplexOf<Rational>(0, 2 * RationalMath.Pi(40)), loop, new Rational(1, BigInteger.Pow(10, 25)));
        // harmonic: x² - y² (conjugate 2xy), x³ - 3xy² (conjugate 3x²y - y³), e^x cos y (conjugate e^x sin y); x² + y² is not
        Assert.True(HarmonicFunctions.IsHarmonic(x * x - y * y, x, y));
        Assert.False(HarmonicFunctions.IsHarmonic(x * x + y * y, x, y));
        var v1 = HarmonicFunctions.FindHarmonicConjugate(x * x - y * y, x, y);
        Assert.Equal(Rational.Zero, Value((v1 - 2 * x * y).Substitute("x", 3).Substitute("y", 5)));
        var v2 = HarmonicFunctions.FindHarmonicConjugate(Expression.Pow(x, 3) - 3 * x * y * y, x, y);
        Assert.Equal(Rational.Zero, Value((v2 - (3 * x * x * y - Expression.Pow(y, 3))).Substitute("x", 2).Substitute("y", 7)));
        var v3 = HarmonicFunctions.FindHarmonicConjugate(Expression.Exp(x) * Expression.Cos(y), x, y);
        Close(RationalMath.Exp(1, 40) * RationalMath.Sin(2, 40), v3.Evaluate(EvaluationContext.Empty.WithDigits(40).With("x", 1).With("y", 2)));
        // Poisson integral of f(φ) = cos φ is u = r cos θ
        Close(new Rational(1, 2), HarmonicFunctions.PoissonIntegral(Expression.Cos(Expression.Variable("p")), "p", new Rational(1, 2), 0, 64),
            new Rational(1, BigInteger.Pow(10, 15)));
#pragma warning disable CS0618
        Assert.Throws<NotSupportedException>(() => HarmonicFunctions.PoissonIntegral(x, x, y));
#pragma warning restore CS0618
    }

    #endregion
}
