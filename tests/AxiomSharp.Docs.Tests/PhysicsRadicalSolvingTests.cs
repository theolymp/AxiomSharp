using AxiomSharp.Physics;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Docs.Tests;

/// <summary>Solving laws for unknowns under roots and inside functions without a stored rearrangement.</summary>
public class PhysicsRadicalSolvingTests
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));
    private static Expression X(string n) => Expression.Variable(n);
    private static Expression C(Rational r) => Expression.Constant(r);
    private static PhysicalVariable D(string n) => new(n, n, n, "");

    // T = 2 pi sqrt(L/g), with no listed rearrangement
    private static readonly PhysicalFormula Pendulum = new("pendulum", "test", X("T"), 2 * Expression.Pi * Expression.Sqrt(X("L") / X("g")),
        [new PhysicalVariable("T", "T", "period", "s"),
         new PhysicalVariable("L", "L", "length", "m"),
         new PhysicalVariable("g", "g", "gravity", "m/s^2")]);

    private static PhysicalFormula Law(Expression left, Expression right, params string[] names)
        => new("law", "test", left, right, names.Select(D));

    [Fact]
    public void Pendulum_is_solved_for_length_and_gravity()
    {
        // independent: L = g T^2 / (4 pi^2); with T = 2 s, g = 9.81 m/s^2: L = 9.81 / pi^2 = 0.99396...
        var pi = RationalMath.Pi(40);
        var g = new Rational(981, 100);
        var expectedL = g / (pi * pi);
        var all = Pendulum.SolveAll("L", ("T", 2), ("g", g));
        Assert.Single(all);
        Assert.True(Rational.Abs(all[0] - expectedL) < Tol);
        Assert.True(Rational.Abs(Pendulum.Solve("L", ("T", 2), ("g", g)) - expectedL) < Tol);
        // g = 4 pi^2 L / T^2: L = 1 m, T = 2 s gives g = pi^2
        Assert.True(Rational.Abs(Pendulum.Solve("g", ("T", 2), ("L", 1)) - pi * pi) < Tol);

        // symbolic isolation: L = (T / (2 pi))^2 g evaluates to the same value
        var l = Pendulum.SolveFor("L");
        Assert.DoesNotContain("T", l.GetVariables().Except(["T", "g"]));
        Assert.True(Rational.Abs(l.Evaluate(EvaluationContext.Of(("T", 2), ("g", g))) - expectedL) < Tol);
        var gExpr = Pendulum.SolveFor("g");
        Assert.True(Rational.Abs(gExpr.Evaluate(EvaluationContext.Of(("T", 2), ("L", 1))) - pi * pi) < Tol);
        // sqrt(L/g) has dimension (L / (L T^-2))^(1/2) = T: the law stays consistent
        Assert.True(Pendulum.IsDimensionallyConsistent());
        Assert.Equal(new Dimensions { Length = new Rational(1, 2) }, Pendulum.DimensionOf(Expression.Sqrt(X("L"))));
    }

    [Fact]
    public void Free_fall_speed_is_solved_for_the_height_and_spurious_roots_are_discarded()
    {
        // v = sqrt(2 g h): h = v^2 / (2 g) = 196 / (2 * 49/5) = 10, exactly
        var law = Law(X("v"), Expression.Sqrt(2 * X("g") * X("h")), "v", "g", "h");
        Assert.Equal([new Rational(10)], law.SolveAll("h", ("v", 14), ("g", new Rational(49, 5))));
        // v = -14 squares to the same candidate h = 10, but sqrt(196) = 14 != -14: no solution
        Assert.Empty(law.SolveAll("h", ("v", -14), ("g", new Rational(49, 5))));
        // symbolic: h = v^2 / (2 g)
        Assert.Equal(new Rational(10), law.SolveFor("h").Evaluate(EvaluationContext.Of(("v", 14), ("g", new Rational(49, 5)))));
    }

    [Fact]
    public void Squaring_introduces_a_spurious_root_that_is_removed()
    {
        // y = sqrt(x + 7) - x with y = -5: x + 7 = (x - 5)^2, x^2 - 11x + 18 = 0, x = 2 or 9;
        // x = 9: sqrt 16 - 9 = -5 (valid), x = 2: sqrt 9 - 2 = 1 (spurious)
        var law = Law(X("y"), Expression.Sqrt(X("x") + 7) - X("x"), "x", "y");
        var capture = Steps.Capture(() => law.SolveAll("x", ("y", -5)));
        Assert.Equal([new Rational(9)], capture.Value);
        Assert.Contains(capture.Steps, s => s.Rule == "eliminate a radical");
        Assert.Contains(capture.Steps, s => s.Rule == "check for spurious solutions" && s.Description.Contains("discard"));
    }

    [Fact]
    public void Several_and_nested_radicals()
    {
        // sqrt x + sqrt(x + 1) = 3: squaring twice gives 100 = 36 (x + 1), x = 16/9 (4/3 + 5/3 = 3)
        var two = Law(X("y"), Expression.Sqrt(X("x")) + Expression.Sqrt(X("x") + 1), "x", "y");
        Assert.Equal([new Rational(16, 9)], two.SolveAll("x", ("y", 3)));
        // sqrt(1 + sqrt x) = 2: 1 + sqrt x = 4, x = 9
        var nested = Law(X("y"), Expression.Sqrt(1 + Expression.Sqrt(X("x"))), "x", "y");
        Assert.Equal([new Rational(9)], nested.SolveAll("x", ("y", 2)));
        // cube root: x^(1/3) + 1 = 3, x = 8
        var cube = Law(X("y"), Expression.Pow(X("x"), C(new Rational(1, 3))) + 1, "x", "y");
        Assert.Equal([new Rational(8)], cube.SolveAll("x", ("y", 3)));
        // x^(3/2) = 8: x = 4
        var power = Law(X("y"), Expression.Pow(X("x"), C(new Rational(3, 2))), "x", "y");
        Assert.Equal([new Rational(4)], power.SolveAll("x", ("y", 8)));
        // radical in a denominator: 1/sqrt x = 1/2, x = 4
        var reciprocal = Law(X("y"), 1 / Expression.Sqrt(X("x")), "x", "y");
        Assert.Equal([new Rational(4)], reciprocal.SolveAll("x", ("y", new Rational(1, 2))));
    }

    [Fact]
    public void Unknowns_inside_functions_use_the_inverse_function()
    {
        // radioactive decay N = N0 exp(-lambda t): t = ln(N0/N) / lambda = 2 ln 4 = 4 ln 2 for N0 = 8, N = 2, lambda = 1/2
        var decay = Law(X("N"), X("N0") * Expression.Exp(-X("lambda") * X("t")), "N", "N0", "lambda", "t");
        var t = decay.Solve("t", ("N", 2), ("N0", 8), ("lambda", new Rational(1, 2)));
        Assert.True(Rational.Abs(t - 4 * RationalMath.Ln(2, 40)) < Tol);
        var tExpr = decay.SolveFor("t");
        Assert.True(Rational.Abs(tExpr.Evaluate(EvaluationContext.Of(("N", 2), ("N0", 8), ("lambda", new Rational(1, 2)))) - t) < Tol);

        // Snell's law for theta1 (only theta2 is listed): n1 sin theta1 = n2 sin theta2
        var snell = PhysicsFormulas.Optics.Snell;
        var theta1 = snell.Solve("theta1", ("n1", 2), ("n2", 1), ("theta2", 1));
        // check: 2 sin(theta1) = sin(1)
        Assert.True(Rational.Abs(2 * RationalMath.Sin(theta1, 40) - RationalMath.Sin(1, 40)) < Tol);
        // total internal reflection: sin theta1 = 2 sin(1) > 1 has no real solution
        Assert.Empty(snell.SolveAll("theta1", ("n1", 1), ("n2", 2), ("theta2", 1)));
    }
}
