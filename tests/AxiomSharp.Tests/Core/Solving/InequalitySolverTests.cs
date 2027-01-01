#nullable enable

using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Exact solution sets of inequalities; every expected set is derived by hand in the comment.</summary>
public class InequalitySolverTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static Expression N(long n) => Expression.Constant(new Rational(n));
    private static Expression Q(long p, long q) => Expression.Constant(new Rational(p, q));
    private static Rational R(long p, long q = 1) => new(p, q);

    private static InequalityResult Solve(Expression lhs, InequalityKind kind, Expression rhs) => InequalitySolver.Solve(lhs, kind, rhs, X);

    private static void AssertSet(IntervalSet expected, InequalityResult actual)
    {
        Assert.True(expected.Equals(actual.Solution), $"expected {expected}, got {actual.Solution}");
        Assert.True(actual.IsExact);
    }

    private static Rational Value(Expression e, int digits = 60) => e.Evaluate(EvaluationContext.Empty.WithDigits(digits));
    private static readonly Rational Tiny = new(BigInteger.One, BigInteger.Pow(10, 40));

    // ---- polynomial inequalities --------------------------------------------------------------------

    [Fact]
    public void Linear_DividingByNegativeCoefficientReversesTheRelation()
    {
        // 3 - 2x >= 7  <=>  -2x >= 4  <=>  x <= -2
        AssertSet(IntervalSet.Of(RealInterval.AtMost(N(-2))), Solve(3 - 2 * X, InequalityKind.GreaterOrEqual, 7));
    }

    [Fact]
    public void Quadratic_OutsideTheRoots()
    {
        // x^2 - 5x + 6 = (x - 2)(x - 3) is positive outside its roots 2 and 3 (upward parabola)
        var r = Solve(X * X - 5 * X + 6, InequalityKind.Greater, 0);
        AssertSet(IntervalSet.Of(RealInterval.LessThan(N(2)), RealInterval.GreaterThan(N(3))), r);
        Assert.Equal("(-∞, 2) ∪ (3, ∞)", r.Solution.ToString());
        Assert.Equal("(-\\infty, 2) \\cup (3, \\infty)", r.Solution.ToLatex());
    }

    [Fact]
    public void EvenMultiplicityRoot_DoesNotChangeTheSign()
    {
        // (x - 1)^2 (x + 2) >= 0: (x - 1)^2 >= 0 everywhere, so the sign is that of x + 2 except at x = 1 where the
        // product is 0 (allowed by >=): [-2, 1) ∪ {1} ∪ (1, ∞) = [-2, ∞)
        var f = Expression.Pow(X - 1, N(2)) * (X + 2);
        AssertSet(IntervalSet.Of(RealInterval.AtLeast(N(-2))), Solve(f, InequalityKind.GreaterOrEqual, 0));
        // strict: the double root 1 is removed: (-2, 1) ∪ (1, ∞)
        AssertSet(IntervalSet.Of(RealInterval.Open(N(-2), N(1)), RealInterval.GreaterThan(N(1))), Solve(f, InequalityKind.Greater, 0));
    }

    [Fact]
    public void SquareIsNeverNegative()
    {
        // (x - 1)^2 <= 0 only at x = 1; x^2 + 1 > 0 for all x, x^2 + 1 < 0 never
        AssertSet(IntervalSet.Points(N(1)), Solve(Expression.Pow(X - 1, N(2)), InequalityKind.LessOrEqual, 0));
        AssertSet(IntervalSet.All, Solve(X * X + 1, InequalityKind.Greater, 0));
        AssertSet(IntervalSet.Empty, Solve(X * X + 1, InequalityKind.Less, 0));
    }

    [Fact]
    public void NotEqual_RemovesTheRoots()
    {
        // x^2 - 4 != 0  <=>  x != ±2
        AssertSet(IntervalSet.Of(RealInterval.LessThan(N(-2)), RealInterval.Open(N(-2), N(2)), RealInterval.GreaterThan(N(2))),
            Solve(X * X, InequalityKind.NotEqual, 4));
    }

    [Fact]
    public void IrrationalRoots_StayExact()
    {
        // x^2 < 2  <=>  -√2 < x < √2 (√2 ≈ 1.41421356)
        var r = Solve(X * X, InequalityKind.Less, 2);
        Assert.True(r.IsExact);
        var i = Assert.Single(r.Solution.Intervals);
        Assert.True(Rational.Abs(Value(i.Upper!) * Value(i.Upper!) - 2) < Tiny);
        Assert.True(Rational.Abs(Value(i.Lower!) + Value(i.Upper!)) < Tiny);
        Assert.Contains("sqrt", i.Upper!.ToLatex());
        Assert.True(r.Contains(R(141, 100)));
        Assert.False(r.Contains(R(142, 100)));
        Assert.False(r.Contains(R(-142, 100)));
    }

    [Fact]
    public void LinearWithIrrationalBoundary_IsExact()
    {
        // x < √2 has the exact boundary √2
        var r = Solve(X, InequalityKind.Less, Expression.Sqrt(N(2)));
        Assert.True(r.IsExact);
        var i = Assert.Single(r.Solution.Intervals);
        Assert.Null(i.Lower);
        Assert.True(Rational.Abs(Value(i.Upper!) * Value(i.Upper!) - 2) < Tiny);
    }

    [Fact]
    public void CubicWithThreeIrrationalRoots_UsesTheTrigonometricForm()
    {
        // x^3 - 3x + 1 = 0 has the roots 2cos(2π/9) ≈ 1.532, 2cos(4π/9) ≈ 0.347, 2cos(8π/9) ≈ -1.879 (substitute
        // x = 2cos t: 8cos^3 t - 6cos t = 2cos 3t = -1). Leading coefficient positive: negative left of the smallest
        // root and between the two others.
        var r = Solve(X * X * X - 3 * X + 1, InequalityKind.Less, 0);
        Assert.True(r.IsExact);
        Assert.Equal(2, r.Solution.Intervals.Length);
        Assert.True(r.Contains(-2) && r.Contains(1));
        Assert.False(r.Contains(0) || r.Contains(2) || r.Contains(R(-18, 10)));
        var roots = new[] { r.Solution.Intervals[0].Upper!, r.Solution.Intervals[1].Lower!, r.Solution.Intervals[1].Upper! };
        foreach (var root in roots)
        {
            var v = Value(root);
            Assert.True(Rational.Abs(v * v * v - 3 * v + 1) < Tiny);
        }
    }

    [Fact]
    public void QuinticWithoutSolutionFormula_KeepsTheRootExactly()
    {
        // x^5 - x - 1 is irreducible over Q and not solvable in radicals; its only real root is ≈ 1.1673039783
        // (f' = 5x^4 - 1 vanishes at ±5^(-1/4) ≈ ±0.669 and the local maximum f(-0.669) ≈ -0.46 is negative: one real root)
        var r = Solve(Expression.Pow(X, N(5)) - X - 1, InequalityKind.Greater, 0);
        Assert.True(r.IsExact);
        var i = Assert.Single(r.Solution.Intervals);
        Assert.Null(i.Upper);
        var root = Assert.IsType<RootOfExpression>(i.Lower);
        Assert.Equal(0, root.Index);
        Assert.True(Rational.Abs(Value(i.Lower!) - R(11673039783, 10_000_000_000)) < R(1, 10_000_000_000));

        // (x^5 - 3x - 1)(x - 2) <= 0: x^5 - 3x - 1 is irreducible (no rational root ±1; a quadratic times cubic factor
        // with constant terms ±1 needs a^3 - 2a - 1 = 0 (a = -1, which fails the x coefficient) or a^3 + 2a + 1 = 0) with three real roots
        // r0 < r1 < r2 (sign changes in (-2,-1), (-1,0), (1,2)); the solution set is checked by membership at sample points
        var q = Solve((Expression.Pow(X, N(5)) - 3 * X - 1) * (X - 2), InequalityKind.LessOrEqual, 0);
        Assert.True(q.IsExact);
        // f(x) = (x^5 - 3x - 1)(x - 2): f(-2) = (-32 + 6 - 1)(-4) > 0, f(-1) = (1)(-3) < 0, f(0) = 2 > 0, f(1.5) = (7.59 - 5.5)(-0.5) < 0, f(3) > 0
        Assert.False(q.Contains(-2));
        Assert.True(q.Contains(-1));
        Assert.False(q.Contains(0));
        Assert.True(q.Contains(R(3, 2)));
        Assert.True(q.Contains(2));
        Assert.False(q.Contains(3));
    }

    // ---- rational inequalities ----------------------------------------------------------------------

    [Fact]
    public void Quotient_ExcludesThePole()
    {
        // (x + 1)/(x - 2) <= 0: the quotient has the sign of (x + 1)(x - 2), negative between -1 and 2; it is 0 at
        // x = -1 (allowed) and undefined at x = 2: [-1, 2)
        AssertSet(IntervalSet.Of(RealInterval.ClosedOpen(N(-1), N(2))), Solve((X + 1) / (X - 2), InequalityKind.LessOrEqual, 0));
    }

    [Fact]
    public void CancelledFactor_KeepsItsPoleExcluded()
    {
        // (x^2 - 1)/(x - 1) = x + 1 for x != 1, so > 0 means x > -1 without x = 1
        AssertSet(IntervalSet.Of(RealInterval.Open(N(-1), N(1)), RealInterval.GreaterThan(N(1))),
            Solve((X * X - 1) / (X - 1), InequalityKind.Greater, 0));
    }

    [Fact]
    public void QuotientOnBothSides_IsNotMultipliedOut()
    {
        // 1/x < 2  <=>  (1 - 2x)/x < 0  <=>  x < 0 or x > 1/2 (multiplying by x would lose the case x < 0)
        AssertSet(IntervalSet.Of(RealInterval.LessThan(N(0)), RealInterval.GreaterThan(Q(1, 2))), Solve(1 / X, InequalityKind.Less, 2));
    }

    [Fact]
    public void DoublePoleInTheDenominator()
    {
        // (x - 3)/(x + 1)^2 >= 0: the denominator is positive for x != -1, so x - 3 >= 0: [3, ∞)
        AssertSet(IntervalSet.Of(RealInterval.AtLeast(N(3))), Solve((X - 3) / Expression.Pow(X + 1, N(2)), InequalityKind.GreaterOrEqual, 0));
    }

    // ---- absolute values ----------------------------------------------------------------------------

    [Fact]
    public void AbsLessThanConstant()
    {
        // |2x - 3| < 5  <=>  -5 < 2x - 3 < 5  <=>  -1 < x < 4
        AssertSet(IntervalSet.Of(RealInterval.Open(N(-1), N(4))), Solve(Expression.Abs(2 * X - 3), InequalityKind.Less, 5));
    }

    [Fact]
    public void AbsGreaterThanConstant()
    {
        // |x| > 2  <=>  x < -2 or x > 2
        AssertSet(IntervalSet.Of(RealInterval.LessThan(N(-2)), RealInterval.GreaterThan(N(2))), Solve(Expression.Abs(X), InequalityKind.Greater, 2));
    }

    [Fact]
    public void AbsAgainstAbs()
    {
        // |x - 1| <= |x + 2|: both sides non-negative, square: x^2 - 2x + 1 <= x^2 + 4x + 4 <=> -6x <= 3 <=> x >= -1/2
        // (distance to 1 at most the distance to -2: x right of the midpoint -1/2)
        AssertSet(IntervalSet.Of(RealInterval.AtLeast(Q(-1, 2))),
            Solve(Expression.Abs(X - 1), InequalityKind.LessOrEqual, Expression.Abs(X + 2)));
    }

    // ---- square roots -------------------------------------------------------------------------------

    [Fact]
    public void SqrtGreaterThanLinear()
    {
        // √(x + 3) > x + 1, domain x >= -3. Where x + 1 < 0 (x < -1) it holds; where x >= -1 square:
        // x + 3 > x^2 + 2x + 1 <=> x^2 + x - 2 < 0 <=> -2 < x < 1. Together [-3, -1) ∪ [-1, 1) = [-3, 1).
        // Check: x = 1 gives √4 = 2 = 1 + 1 (not >), x = 0 gives √3 > 1.
        AssertSet(IntervalSet.Of(RealInterval.ClosedOpen(N(-3), N(1))), Solve(Expression.Sqrt(X + 3), InequalityKind.Greater, X + 1));
    }

    [Fact]
    public void SqrtGreaterThanIdentity_HasIrrationalEndpoint()
    {
        // √(x + 3) > x, domain x >= -3: x < 0 holds; x >= 0: x + 3 > x^2 <=> x^2 - x - 3 < 0 <=> x < (1 + √13)/2.
        // Together [-3, (1 + √13)/2) with (1 + √13)/2 ≈ 2.3028
        var r = Solve(Expression.Sqrt(X + 3), InequalityKind.Greater, X);
        Assert.True(r.IsExact);
        var i = Assert.Single(r.Solution.Intervals);
        Assert.Equal(new Rational(-3), Value(i.Lower!));
        Assert.True(i.LowerClosed);
        Assert.False(i.UpperClosed);
        var u = Value(i.Upper!);
        Assert.True(Rational.Abs(u * u - u - 3) < Tiny && u > 2);
        Assert.True(r.Contains(R(23, 10)));
        Assert.False(r.Contains(R(231, 100)));
    }

    [Fact]
    public void SqrtAtMostLinear()
    {
        // √x <= x - 2: domain x >= 0, needs x - 2 >= 0, then x <= (x - 2)^2 <=> x^2 - 5x + 4 >= 0 <=> x <= 1 or x >= 4: [4, ∞)
        AssertSet(IntervalSet.Of(RealInterval.AtLeast(N(4))), Solve(Expression.Sqrt(X), InequalityKind.LessOrEqual, X - 2));
    }

    [Fact]
    public void SqrtLessThanConstant()
    {
        // √(x - 1) < 3  <=>  0 <= x - 1 < 9  <=>  1 <= x < 10
        AssertSet(IntervalSet.Of(RealInterval.ClosedOpen(N(1), N(10))), Solve(Expression.Sqrt(X - 1), InequalityKind.Less, 3));
    }

    [Fact]
    public void NegativeMultipleOfSqrt_ReversesTheRelation()
    {
        // 4 - 2√x > 0  <=>  √x < 2  <=>  0 <= x < 4
        AssertSet(IntervalSet.Of(RealInterval.ClosedOpen(N(0), N(4))), Solve(4 - 2 * Expression.Sqrt(X), InequalityKind.Greater, 0));
    }

    // ---- systems ------------------------------------------------------------------------------------

    [Fact]
    public void System_IntersectsTheSolutionSets()
    {
        // x > -1 and x^2 < 4 (-2 < x < 2) and |x - 1| >= 1/2 (x <= 1/2 or x >= 3/2): (-1, 1/2] ∪ [3/2, 2)
        var r = InequalitySolver.SolveSystem(
        [
            new Inequality(X, InequalityKind.Greater, -1),
            new Inequality(X * X, InequalityKind.Less, 4),
            new Inequality(Expression.Abs(X - 1), InequalityKind.GreaterOrEqual, Q(1, 2)),
        ], X);
        AssertSet(IntervalSet.Of(RealInterval.OpenClosed(N(-1), Q(1, 2)), RealInterval.ClosedOpen(Q(3, 2), N(2))), r);
    }

    [Fact]
    public void Steps_ContainTheSignChart()
    {
        var solution = Steps.Capture(() => Solve(X * X - 5 * X + 6, InequalityKind.Greater, 0));
        Assert.Contains(solution.Steps, s => s.Rule == "sign chart" && s.Formula!.Contains("\\begin{array}"));
        Assert.Contains(solution.Steps, s => s.Description == "Move all terms to one side");
        Assert.Contains(solution.Value.Steps, s => s.Contains("Real roots of the numerator"));
    }

    [Fact]
    public void SquareRoot_InADenominator()
    {
        var root = Expression.Sqrt(X);
        var cases = new (Expression F, InequalityKind Kind, Func<double, double> Value)[]
        {
            (1 / root - 2, InequalityKind.Less, x => 1 / Math.Sqrt(x) - 2),                       // x > 1/4
            (1 / (root - 1) - 1, InequalityKind.GreaterOrEqual, x => 1 / (Math.Sqrt(x) - 1) - 1),  // 1 < x <= 4
            (X / root - 3, InequalityKind.Less, x => x / Math.Sqrt(x) - 3),                        // 0 < x < 9
            (1 / (1 + 1 / root), InequalityKind.GreaterOrEqual, x => 1 / (1 + 1 / Math.Sqrt(x))),  // x > 0, the pole of 1/√x stays excluded
            (1 / Expression.Sqrt(X - 1) - X + 1, InequalityKind.Greater, x => 1 / Math.Sqrt(x - 1) - x + 1),   // 1 < x < 2
        };
        foreach (var (f, kind, value) in cases)
        {
            var solution = Solve(f, kind, 0);
            // independent check on a grid with the endpoints 0, 1/4, 1, 2, 4, 9 and points between them
            foreach (var x in new[] { -1, 0, 0.125, 0.25, 0.5, 1, 1.5, 2, 3, 4, 6, 9, 12 })
            {
                double v = value(x);
                bool defined = x > 0 && double.IsFinite(v);   // 0 is no solution in any case (pole, negative radicand, or -2 >= 0)
                bool expected = defined && kind switch { InequalityKind.Less => v < -1e-12, InequalityKind.Greater => v > 1e-12, _ => v >= -1e-12 };
                Assert.True(expected == solution.Contains(new Rational((long)(x * 8), 8)), $"{f} {kind} 0 at {x}: {solution}");
            }
        }
        Assert.Equal("(1/4, ∞)", Solve(1 / root, InequalityKind.Less, 2).ToString());
        Assert.Equal("(0, 4)", Solve(Expression.Pow(X, Expression.Constant(new Rational(3, 2))) / X, InequalityKind.Less, 2).ToString());
    }

    [Fact]
    public void OtherVariables_AreRejected()
    {
        Assert.Throws<NotSupportedException>(() => Solve(X, InequalityKind.Less, Expression.Variable("a")));
        Assert.Throws<NotSupportedException>(() => Solve(X * Expression.Sin(X), InequalityKind.Less, 0));
    }

    // ---- interval sets ------------------------------------------------------------------------------

    [Fact]
    public void IntervalSet_NormalFormAndOperations()
    {
        // [1, 2) ∪ [2, 3] touch at 2 (2 belongs to the second): [1, 3]; (1, 2) ∪ (2, 3) do not merge
        Assert.Equal("[1, 3]", IntervalSet.Of(RealInterval.ClosedOpen(N(1), N(2)), RealInterval.Closed(N(2), N(3))).ToString());
        Assert.Equal(2, IntervalSet.Of(RealInterval.Open(N(1), N(2)), RealInterval.Open(N(2), N(3))).Intervals.Length);

        var a = IntervalSet.Of(RealInterval.LessThan(N(2)), RealInterval.AtLeast(N(3)));
        Assert.Equal("(-\\infty, 2) \\cup [3, \\infty)", a.ToLatex());
        // complement of (-∞, 2) ∪ [3, ∞) is [2, 3)
        Assert.Equal("[2, 3)", a.Complement().ToString());
        Assert.True(a.Complement().Complement().Equals(a));
        // (-∞, 2) ∪ [3, ∞) intersected with [0, 5]: [0, 2) ∪ [3, 5]
        Assert.Equal("[0, 2) ∪ [3, 5]", a.Intersect(IntervalSet.Of(RealInterval.Closed(N(0), N(5)))).ToString());
        Assert.Equal("{2}", IntervalSet.Of(RealInterval.Closed(N(2), N(3))).Except(IntervalSet.Of(RealInterval.OpenClosed(N(2), N(3)))).ToString());
        Assert.True(IntervalSet.Empty.Complement().IsAll);
        Assert.True(a.Contains(3) && !a.Contains(2) && a.Contains(R(3, 2)));
        Assert.Equal("∅", IntervalSet.Empty.ToString());
    }

    [Fact]
    public void Other_functions_by_certified_roots()
    {
        static string L(Expression left, InequalityKind kind, Expression right) => Solve(left, kind, right).ToString();
        var (pi, sin) = (Expression.Pi, Expression.Sin(X));
        Assert.Equal("(0, ∞)", L(sin, InequalityKind.Less, X));                        // sin x < x for x > 0
        Assert.Equal("(-∞, ∞)", L(Expression.Exp(X), InequalityKind.GreaterOrEqual, X + 1));
        Assert.Equal("(-∞, ln(2))", L(Expression.Exp(X), InequalityKind.Less, 2));
        Assert.Equal("(0, 1]", L(X * Expression.Log(X), InequalityKind.LessOrEqual, 0));     // ln x needs x > 0
        Assert.Equal("[1, ∞)", L(Expression.Log(X), InequalityKind.GreaterOrEqual, 0));
        Assert.Equal("(0, 1) ∪ (1, ∞)", L(1 / Expression.Log(X), InequalityKind.NotEqual, 0));

        // a bounded range leaves finitely many roots: sin x > 1/2 for pi/6 < x < 5pi/6
        var s = InequalitySolver.SolveSystem([new Inequality(sin, InequalityKind.Greater, new Rational(1, 2)), new Inequality(X, InequalityKind.Greater, 0), new Inequality(X, InequalityKind.Less, 6)], X);
        Assert.True(s.IsExact);
        var piece = Assert.Single(s.Solution.Intervals);
        Assert.Equal((pi / 6).Evaluate(30), piece.Lower!.Evaluate(30));
        Assert.Equal((5 * pi / 6).Evaluate(30), piece.Upper!.Evaluate(30));

        // cos x < x: the only root 0.739085... has no closed form
        var cos = Solve(Expression.Cos(X), InequalityKind.Less, X);
        Assert.False(cos.IsExact);
        Assert.True(cos.Contains(new Rational(7391, 10000)) && !cos.Contains(new Rational(7390, 10000)));
    }


    [Fact]
    public void CloseIrrationalRoots_AreSeparatedAndNotDropped()
    {
        // f = (x^2 - A)(x^2 - (A + 1)) with A = 10^100 is negative exactly when A < x^2 < A + 1, i.e. a < |x| < b
        // with a = 10^50 and b = sqrt(A + 1). Since b - a = 1/(a + b) is about 5 * 10^-51, the two roots of
        // each factor lie closer than 10^-45 and the solution is (-b, -a) and (a, b).
        var a = new Rational(BigInteger.Pow(10, 50));
        var A = Expression.Constant(new Rational(BigInteger.Pow(10, 100)));
        var B = Expression.Constant(new Rational(BigInteger.Pow(10, 100) + 1));
        var f = (X * X - A) * (X * X - B);
        var r = Solve(f, InequalityKind.Less, N(0));
        Assert.True(r.IsExact);
        var ulp = new Rational(BigInteger.One, BigInteger.Pow(10, 51));
        Assert.True(r.Contains(a + ulp));                // inside (a, b): a + 10^-51 < b
        Assert.True(r.Contains(-a - ulp));               // inside (-b, -a)
        Assert.False(r.Contains(a + ulp * 10));          // 10^-50 > b - a: beyond b
        Assert.False(r.Contains(a - ulp));               // below a: |x| < a makes f positive
        Assert.False(r.Contains(a));                     // the root itself is excluded by the strict relation
    }
}
