using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Calculus.ComplexAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the complex analysis section of docs/modules/calculus.md.</summary>
public class ComplexFunctionsExamples
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(40));

    [Fact]
    public void EssentialResidue()
    {
        #region EssentialResidue
        var z = Expression.Variable("z");
        var f = z * z * Expression.Exp(1 / z);

        var residue = ComplexAnalysis.ResidueCalculus.ResidueAt(f, z, 0);          // 1/6
        var principal = ComplexAnalysis.LaurentCoefficients(f, z, 0, -3, -1);      // 1/120, 1/24, 1/6
        var bessel = ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(z + 1 / z), z, 0);    // I_1(2)
        var a = Expression.Variable("a");
        var divided = ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(1 / z) / (1 - z), z, 0);    // e - 1
        var shifted = ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Cos(z / (z - 1)), z, 1);       // -sin 1
        Expression? lettered;
        using (Assumptions.That(a.NotEqualTo(0)))
        {
            lettered = ComplexAnalysis.ResidueCalculus.ResidueAt(Expression.Exp(z) / Expression.Sin(a * z), z, 0);    // 1/a
        }
        #endregion

        Assert.Equal("1/6", residue!.ToString());
        Assert.Equal("besseli[1](2)", bessel!.ToString());
        Assert.Equal(0.5, lettered!.Evaluate(EvaluationContext.Empty.WithDigits(20).With("a", 2)).ToDouble(), 12);
        Assert.Equal(["1/120", "1/24", "1/6"], principal!.Select(c => c.ToString()));
        Assert.Equal(Math.E - 1, divided!.Evaluate(EvaluationContext.Empty.WithDigits(20)).ToDouble(), 1e-12);
        Assert.Equal(-Math.Sin(1), shifted!.Evaluate(EvaluationContext.Empty.WithDigits(20)).ToDouble(), 1e-12);
    }

    [Fact]
    public void CauchyRiemann()
    {
        #region CauchyRiemann
        var z = Expression.Variable("z");

        // e^z = e^x cos y + i e^x sin y
        ComplexFunction f = ComplexFunction.FromExpression(Expression.Exp(z), "z");
        CauchyRiemannResult cr = f.CauchyRiemann();          // u_x - v_y = 0, u_y + v_x = 0 exactly

        // |z|^2 = z·conj(z) = x^2 + y^2: complex differentiable at 0 only, holomorphic nowhere
        var abs2 = ComplexFunction.FromExpression(z * new FunctionExpression("conj", z), "z");
        bool atZero = abs2.IsComplexDifferentiableAt(ComplexOf<Rational>.Zero);      // true
        bool holomorphic = abs2.IsHolomorphicAt(ComplexOf<Rational>.Zero);           // false
        #endregion

        Assert.True(cr.Holds && cr.IsExact);
        Assert.True(atZero);
        Assert.False(holomorphic);
        Assert.False(abs2.CauchyRiemann().Holds);
    }

    [Fact]
    public void Mobius()
    {
        #region Mobius
        var i = ComplexOf<Rational>.I;

        // the map with 1 -> 0, i -> 1, -1 -> ∞ (null stands for ∞)
        MobiusTransformation t = MobiusTransformation.FromThreePoints(1, i, -1, 0, 1, null);
        ComplexOf<Rational>? image = t.Apply(0);                         // i: the unit disk goes to the upper half-plane

        // fixed points of (2z + 1)/(z + 1): z^2 - z - 1 = 0
        var g = new MobiusTransformation(2, 1, 1, 1);
        IReadOnlyList<MobiusFixedPoint> fixedPoints = g.FixedPoints();   // (1 ± √5)/2
        MobiusType type = g.Classify();                                   // Hyperbolic: τ = (a+d)^2/(ad-bc) = 9

        // composition = product of the coefficient matrices
        var composed = g.Compose(g.Inverse());                            // the identity
        #endregion

        Assert.Equal((ComplexOf<Rational>?)i, image);
        Assert.Null(t.Apply(-1));
        var golden = (1 + RationalMath.Sqrt(5, 40)) / 2;
        Assert.True(Rational.Abs(golden - Value(fixedPoints[0].Point!.Real)) < Tol);
        Assert.Equal(MobiusType.Hyperbolic, type);
        Assert.Equal(MobiusType.Identity, composed.Normalized().Classify());
    }

    [Fact]
    public void LaurentCasesWithLetters()
    {
        #region LaurentCases
        var (z, a, i) = (Expression.Variable("z"), Expression.Variable("a"), Expression.Variable("i"));

        var atZero = LaurentCases(1 / (z * (z - a)), z, 0, minPower: -2, maxPower: 1);  // simple pole for a ≠ 0, 1/z² for a = 0
        var general = atZero[0].Value.Coefficient(-1);                                  // -1/a
        int order = atZero.For(a.Is(0)).PoleOrder;                                      // 2
        Expression radius = atZero[0].Value.OuterRadius!;                               // |a|

        var atRoot = LaurentCases(1 / (z * z + a * a), z, i * a, minPower: -1, maxPower: 0);
        var residue = atRoot.For(a.Is(3)).Coefficient(-1);                              // 1/(2ia) = -i/6
        #endregion

        Assert.Equal(new Rational(-1, 5), general.Real.Evaluate(a.Is(5)));
        Assert.Equal(2, order);
        Assert.Equal(new Rational(3), radius.Evaluate(a.Is(-3)));
        Assert.Equal(new Rational(-1, 6), residue.Imaginary.Evaluate());
    }

    [Fact]
    public void LaurentSeries()
    {
        #region LaurentSeries
        var z = Expression.Variable("z");
        var f = 1 / (z * (z - 1));

        // 0 < |z| < 1:  f = -1/z - 1 - z - z^2 - ...
        LaurentSeries disk = Laurent(f, "z", ComplexOf<Rational>.Zero, minPower: -2, maxPower: 2);

        // 1 < |z| < ∞ (annulus through |z| = 2):  f = 1/z^2 + 1/z^3 + ...
        LaurentSeries outside = Laurent(f, "z", ComplexOf<Rational>.Zero, minPower: -4, maxPower: 0, radius: 2);

        // Taylor series of 1/(z^2 - 2) at 0 converges for |z| < √2
        Expression? radius = ComplexSeries.RadiusOfConvergence(1 / (z * z - 2), "z", ComplexOf<Rational>.Zero);

        // around the pole √2 (an algebraic centre): (√2/4)/(z - √2) - 1/8 + ...
        LaurentSeries atRoot = LaurentAt(1 / (z * z - 2), "z", new AlgebraicNumber(0, 1, 0, 0, 2), minPower: -1, maxPower: 0);
        #endregion

        Assert.Equal(Rational.NegativeOne, Value(disk.Coefficient(-1).Real));
        Assert.Equal(Rational.NegativeOne, Value(disk.Coefficient(2).Real));
        Assert.Equal(Rational.One, Value(disk.OuterRadius!));
        Assert.Equal(Rational.Zero, Value(outside.Coefficient(-1).Real));
        Assert.Equal(Rational.One, Value(outside.Coefficient(-4).Real));
        Assert.Null(outside.OuterRadius);
        Assert.True(Rational.Abs(RationalMath.Sqrt(2, 40) - Value(radius!)) < Tol);
        Assert.True(Rational.Abs(RationalMath.Sqrt(2, 40) / 4 - Value(atRoot.Coefficient(-1).Real)) < Tol);
        Assert.Equal(new Rational(-1, 8), Value(atRoot.Coefficient(0).Real));
    }

    [Fact]
    public void MeromorphicResidues()
    {
        #region MeromorphicResidues
        var z = Expression.Variable("z");

        // e^z / z^3 = z^-3 + z^-2 + z^-1/2 + ...
        Expression? half = ResidueCalculus.ResidueAt(Expression.Exp(z) / (z * z * z), z, 0);

        // 1/sin z at pi
        Expression? minusOne = ResidueCalculus.ResidueAt(1 / Expression.Sin(z), z, Expression.Pi);

        // z/(e^z - 1): the Bernoulli numbers over n!
        var bernoulli = LaurentCoefficients(z / (Expression.Exp(z) - 1), z, 0, 0, 2);
        #endregion

        Assert.Equal(new Rational(1, 2), half!.Evaluate());
        Assert.Equal(new Rational(-1), minusOne!.Evaluate());
        Assert.Equal(new Rational(1, 12), bernoulli![2].Evaluate());
    }

    [Fact]
    public void RadicalPoleResidues()
    {
        #region RadicalPoleResidues
        var z = Expression.Variable("z");
        var cbrt2 = Expression.Pow(2, new Rational(1, 3));

        // the pole is given as a radical; the residue of 1/(z - 2^(1/3)) there is 1
        var single = ResidueCalculus.Residues(1 / (z - cbrt2), "z");

        // √3 is also a root of z² - 3: one pole of order 2, not two simple ones
        var shared = ResidueCalculus.Residues(1 / ((z - Expression.Sqrt(3)) * (z * z - 3)), "z");

        // a complex exponent: the three poles of e^{iz}/(z³ - 2)
        var waves = ResidueCalculus.Residues(Expression.Exp(Expression.Variable("i") * z) / (z * z * z - 2), "z");
        #endregion
        Assert.Equal(1.0, single.Single().Residue.Real.Evaluate(EvaluationContext.Empty).ToDouble(), 12);
        Assert.Equal([1, 2], shared.Select(p => p.Order).Order());
        Assert.Equal(3, waves.Count);
    }

    [Fact]
    public void PrincipalValues()
    {
        #region PrincipalValues
        var x = Expression.Variable("x");

        // real line: PV ∫ cos x/(x - 1) dx = -π sin 1
        var line = ResidueCalculus.CauchyPrincipalValue(Expression.Cos(x) / (x - 1), "x");

        // finite interval: PV ∫_{-1}^{2} dx/x = ln 2
        var interval = ResidueCalculus.CauchyPrincipalValue(1 / x, "x", -1, 2);
        #endregion
        Assert.Equal(-Math.PI * Math.Sin(1), line.Evaluate(EvaluationContext.Empty).ToDouble(), 10);
        Assert.Equal(Math.Log(2), interval.Evaluate(EvaluationContext.Empty).ToDouble(), 10);
    }

    [Fact]
    public void BinomialResidues()
    {
        #region BinomialResidues
        var z = Expression.Variable("z");

        // poles ±3^(1/4), ±i 3^(1/4)
        var poles = ResidueCalculus.Residues(z / Expression.Pow(Expression.Pow(z, 4) - 3, 2), "z");

        // e^z/(z^4 + 2) at the four roots 2^(1/4) e^(iπ(2k+1)/4)
        var exponential = ResidueCalculus.Residues(Expression.Exp(z) / (Expression.Pow(z, 4) + 2), "z");
        #endregion

        Assert.Equal(4, poles.Count);
        Assert.Equal(4, exponential.Count);
        // with w = z^2 the residue is -1/(24 sqrt(3)) at z = 3^(1/4)
        var first = poles[0].Residue.Real.Evaluate(EvaluationContext.Empty.WithDigits(20)).ToDouble();
        Assert.Equal(-1 / (24 * Math.Sqrt(3)), first, 12);
    }

    [Fact]
    public void MixedRadicalResidues()
    {
        #region MixedRadicalResidues
        var z = Expression.Variable("z");
        var rho = Expression.Pow(2, Expression.Constant(new Rational(1, 3)));

        // z^3 - 2 has one root at the pole of the first factor: a double pole, and two complex simple ones
        var poles = ResidueCalculus.Residues(1 / ((z - rho) * (Expression.Pow(z, 3) - 2)), "z");
        #endregion

        Assert.Equal(3, poles.Count);
        Assert.Equal(2, poles.Max(p => p.Order));
        // the residues of a function decaying like 1/z^4 add up to 0
        var sum = poles.Sum(p => p.Residue.Real.Evaluate(EvaluationContext.Empty.WithDigits(20)).ToDouble());
        Assert.Equal(0, sum, 1e-12);
    }

    [Fact]
    public void PeriodicIntegrals()
    {
        #region PeriodicIntegrals
        var x = Expression.Variable("x");
        var a = Expression.Variable("a");

        Expression value = ResidueCalculus.PeriodicIntegral(1 / (2 + Expression.Cos(x)), x);          // 2π/√3
        var cases = ResidueCalculus.PeriodicIntegralCases(1 / (a + Expression.Cos(x)), x);           // ±2π/√(a² - 1)

        var line = ImproperIntegrals.Evaluate(x * Expression.Sin(2 * x) / (x * x + 1), x, null, null); // π e^(-2)
        #endregion

        var at = EvaluationContext.Empty.WithDigits(30);
        Assert.Equal(2 * Math.PI / Math.Sqrt(3), value.Evaluate(at).ToDouble(), 12);
        Assert.Equal(2 * Math.PI / Math.Sqrt(8), cases.For(a.Is(3)).Evaluate(at.With("a", 3)).ToDouble(), 12);
        Assert.Equal(Math.PI * Math.Exp(-2), line.Exact!.Evaluate(at).ToDouble(), 12);
    }

    [Fact]
    public void Singularities()
    {
        #region Singularities
        var z = Expression.Variable("z");

        var removable = ClassifySingularity(Expression.Sin(z) / z, "z", ComplexOf<Rational>.Zero);              // Removable
        var pole = ClassifySingularity((Expression.Exp(z) - 1) / (z * z), "z", ComplexOf<Rational>.Zero);       // Pole, order 1
        var exact = ClassifySingularity(1 / Expression.Pow(z * z + 1, 2), "z", ComplexOf<Rational>.I); // Pole, order 2 (exact)
        var essential = ClassifySingularity(Expression.Exp(1 / z), "z", ComplexOf<Rational>.Zero);             // Essential
        var branch = ClassifySingularity(Expression.Sqrt(z), "z", ComplexOf<Rational>.Zero);                   // BranchPoint
        #endregion

        Assert.Equal(SingularityKind.Removable, removable.Kind);
        Assert.Equal((SingularityKind.Pole, 1), (pole.Kind, pole.Order));
        Assert.Equal((SingularityKind.Pole, 2, true), (exact.Kind, exact.Order, exact.IsExact));
        Assert.Equal(SingularityKind.Essential, essential.Kind);
        Assert.Equal(SingularityKind.BranchPoint, branch.Kind);
    }

    [Fact]
    public void LogarithmBranches()
    {
        #region LogarithmBranches
        // Log(-1) = iπ, the branch k = 1 of log(1 + i) = ln√2 + i(π/4 + 2π)
        ComplexExpression principal = Branches.Log(-1);
        ComplexExpression k1 = Branches.Log(new ComplexOf<Rational>(1, 1), branch: 1);

        // i^i = e^{-π/2} (principal value) and the three cube roots of -8
        ComplexExpression ii = Branches.Power(ComplexOf<Rational>.I, ComplexOf<Rational>.I);
        IReadOnlyList<ComplexExpression> roots = Branches.Roots(-8, 3);  // 1 + i√3, -2, 1 - i√3
        #endregion

        Assert.Equal(Expression.Pi, principal.Imaginary);
        var pi = RationalMath.Pi(40);
        Assert.True(Rational.Abs(9 * pi / 4 - Value(k1.Imaginary)) < Tol);
        Assert.True(Rational.Abs(RationalMath.Exp(-pi / 2, 40) - Value(ii.Real)) < Tol);
        Assert.True(Rational.Abs(-2 - Value(roots[1].Real)) < Tol);
        Assert.True(Rational.Abs(RationalMath.Sqrt(3, 40) - Value(roots[0].Imaginary)) < Tol);
    }

    [Fact]
    public void SymbolicMobius()
    {
        #region SymbolicMobius
        var root2 = Expression.Sqrt(2);
        ComplexExpression Point(Expression re, Expression im) => new(re, im);

        // T(z) = √2 z + i through 0 -> i, 1 -> √2 + i, ∞ -> ∞
        var t = SymbolicMobiusTransformation.FromThreePoints(
            Point(0, 0), Point(1, 0), null,
            Point(0, 1), Point(root2, 1), null);
        ComplexExpression image = t.Apply(Point(1, 1))!;     // √2 + i(√2 + 1)
        MobiusType? kind = t.Classify();                      // Hyperbolic: τ = (√2 + 1)²/√2 ≈ 4.12

        // the principal argument of √2 + i√2 is π/4
        Expression arg = Branches.Argument(Point(root2, root2));
        #endregion

        var r2 = RationalMath.Sqrt(2, 40);
        Assert.True(Rational.Abs(Value(image.Real) - r2) < Tol);
        Assert.True(Rational.Abs(Value(image.Imaginary) - r2 - 1) < Tol);
        Assert.Equal(MobiusType.Hyperbolic, kind);
        Assert.True(Rational.Abs(Value(arg) - RationalMath.Pi(40) / 4) < Tol);
    }
}
