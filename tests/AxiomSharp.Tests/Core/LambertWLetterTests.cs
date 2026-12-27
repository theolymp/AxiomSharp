#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core;

/// <summary>Lambert W solutions of equations with letters, and the conditions on the letters.</summary>
public class LambertWLetterTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression A = Expression.Variable("a");
    private static readonly Expression B = Expression.Variable("b");
    private static readonly Expression K = Expression.Variable("k");
    private static readonly Expression C = Expression.Variable("c");

    private static Rational R(long n, long d = 1) => new(n, d);
    private static Rational Tol => Rational.Pow(R(1, 10), 30);

    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(50);

    // a condition that cannot be evaluated (ln of a negative number, division by 0) is not satisfied
    private static bool Holds(Requirement r, EvaluationContext values)
    {
        try { return r.Condition.Holds(values); }
        catch (Exception e) when (e is ArithmeticException or ArgumentException) { return false; }
    }

    // the solutions allowed for these values must be exactly those of the equation with the values put in
    private static void Check(Expression f, int count, params (string Name, Rational Value)[] values)
    {
        var solver = new EquationSolver();
        var symbolic = solver.Solve(f, "x");
        var context = values.Aggregate(Ctx, (c, v) => c.With(v.Name, v.Value));
        var found = symbolic.Solutions.Where(s => symbolic.RequirementsOf(s).All(r => Holds(r, context)))
            .Select(s => s.Evaluate(context)).Order().ToList();
        Assert.Equal(count, found.Count);
        foreach (var x in found)
        {
            Assert.True(Rational.Abs(f.Evaluate(context.With("x", x))) < Tol, $"residual at {x}");
        }

        var numeric = values.Aggregate(f, (e, v) => e.Substitute(v.Name, Expression.Constant(v.Value)));
        var direct = solver.Solve(numeric.Simplify(), "x").Solutions.Select(s => s.Evaluate(Ctx)).Order().ToList();
        Assert.Equal(count, direct.Count);
        Assert.All(found.Zip(direct), p => Assert.True(Rational.Abs(p.First - p.Second) < Tol));
    }

    [Fact]
    public void XExpX()
    {
        // x e^x has its minimum -1/e = -0.3678794411714423... at -1: two roots between it and 0
        var f = X * Expression.Exp(X) - A;
        Check(f, 1, ("a", 2));
        Check(f, 2, ("a", R(-1, 4)));
        Check(f, 2, ("a", R(-36787944117, 100000000000)));
        Check(f, 1, ("a", 0));
        Check(f, 0, ("a", -1));
        Assert.True(new EquationSolver().Solve(f, "x").IsComplete);
    }

    [Fact]
    public void XLnX()
    {
        // x = e^w with w e^w = a
        var f = X * Expression.Log(X) - A;
        Check(f, 1, ("a", 3));
        Check(f, 2, ("a", R(-1, 4)));
        Check(f, 0, ("a", -1));
    }

    [Fact]
    public void LinearTimesExponential()
    {
        // w = k (x + b/a) and w e^w = (c k / a) e^(b k / a)
        var f = (A * X + B) * Expression.Exp(K * X) - C;
        Check(f, 1, ("a", 2), ("b", 1), ("k", 3), ("c", 5));
        Check(f, 2, ("a", 1), ("b", 0), ("k", 1), ("c", R(-1, 4)));
        Check(f, 0, ("a", 1), ("b", 0), ("k", 1), ("c", -1));
        Check(f, 1, ("a", -2), ("b", 3), ("k", -1), ("c", R(1, 4)));

        // a = 0 or k = 0 is not covered: no solution is offered there, and the result says it is not complete
        var r = new EquationSolver().Solve(f, "x");
        Assert.False(r.IsComplete);
        foreach (var zero in new[] { "a", "k" })
        {
            var context = new[] { "a", "b", "c", "k" }.Aggregate(Ctx, (c, n) => c.With(n, n == zero ? 0 : 1));
            Assert.All(r.Solutions, s => Assert.False(r.RequirementsOf(s).All(q => Holds(q, context))));
        }
    }

    [Fact]
    public void VanishingProductNeedsNoConditionOnTheRate()
    {
        // e^(kx) is never 0, so x e^(kx) = 0 only at x = 0, for every k
        var r = new EquationSolver().Solve(X * Expression.Exp(K * X), "x");
        Assert.True(Assert.Single(r.Solutions).IsZero);
        Assert.Empty(r.RequirementsOf(r.Solutions[0]));
        Assert.True(r.IsComplete);

        // (a x + b) e^(kx) = 0 needs a != 0 only
        var linear = new EquationSolver().Solve((A * X + B) * Expression.Exp(K * X), "x");
        Assert.Equal("a ≠ 0", Assert.Single(linear.RequirementsOf(Assert.Single(linear.Solutions))).Condition.ToString());
    }

    [Fact]
    public void ExponentialEqualsLinear()
    {
        // w = -(x + b/a) and w e^w = -e^(-b/a) / a
        var f = Expression.Exp(X) - A * X - B;
        Check(f, 1, ("a", -1), ("b", 2));
        Check(f, 2, ("a", 3), ("b", 0));
        Check(f, 0, ("a", 1), ("b", 0));
        Assert.False(new EquationSolver().Solve(f, "x").IsComplete);
    }

    [Fact]
    public void XToTheX()
    {
        // ln 0.9 = -0.105 lies between -1/e and 0; ln(1/4) < -1/e
        var f = Expression.Pow(X, X) - A;
        Check(f, 1, ("a", 4));
        Check(f, 2, ("a", R(9, 10)));
        var r = new EquationSolver().Solve(f, "x");
        Assert.False(r.IsComplete);
        foreach (var a in new[] { R(1, 4), R(0), R(-1) })
        {
            Assert.All(r.Solutions, s => Assert.False(r.RequirementsOf(s).All(q => Holds(q, Ctx.With("a", a)))));
        }
    }

    [Fact]
    public void AssumptionsRemoveBranches()
    {
        var scope = new SymbolScope();
        scope.Positive(out var p);
        // W_-1 needs u < 0
        var one = new EquationSolver().Solve(X * Expression.Exp(X) - p, "x");
        Assert.Equal(Fn.LambertW(p), Assert.Single(one.Solutions));

        var n = scope.Variable("n", Domain.NegativeReals);
        Assert.Equal(2, new EquationSolver().Solve(X * Expression.Exp(X) - n, "x").Solutions.Length);

        // p != 0 is known, so nothing is left open
        var linear = new EquationSolver().Solve(Expression.Exp(X) - p * X, "x");
        Assert.True(linear.IsComplete);
    }
}
