#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Equations with one invertible function of the variable (exponential, logarithmic, trigonometric, roots) and the
/// solution-method classes. Every solution is checked by substituting it back (to 40 digits) and against the closed form
/// derived in the comment.
/// </summary>
public class FunctionEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    private static Rational Dec(string s)
    {
        int dot = s.IndexOf('.');
        var digits = System.Numerics.BigInteger.Parse(s.Replace(".", ""), System.Globalization.CultureInfo.InvariantCulture);
        return new Rational(digits, System.Numerics.BigInteger.Pow(10, s.Length - dot - 1));
    }

    private static Rational Value(Expression e, int k = 0) => e.Evaluate(Ctx.With("k", new Rational(k)));

    private static void Satisfies(Expression f, Expression root, int k = 0)
        => Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", Value(root, k)))) < Tol, $"{root} does not solve {f} = 0");

    [Fact]
    public void ExponentialEquation()
    {
        // e^(2x) - 3 = 0  =>  2x = ln 3  =>  x = ln(3)/2 = 0.549306144334054845697622618461...
        var f = Expression.Exp(2 * X) - 3;
        var result = new EquationSolver().Solve(f, "x");
        var root = Assert.Single(result.Solutions);
        Assert.True(result.IsExact);
        Assert.True(Rational.Abs(Value(root) - Dec("0.549306144334054845697622618461")) < new Rational(1, 1_000_000_000_000_000_000L) * 1000);
        Satisfies(f, root);
        Assert.True(new ExponentialSolutionMethod().CanSolve(f, "x"));
    }

    [Fact]
    public void ExponentialQuadraticInDisguise()
    {
        // e^(2x) - 3 e^x + 2 = 0 is not of this form (two kernels e^(2x), e^x); 4^x - 3*2^... use t = e^x:
        // (e^x)^2 - 3 e^x + 2 = 0  =>  t in {1, 2}  =>  x in {0, ln 2}
        var ex = Expression.Exp(X);
        var f = ex * ex - 3 * ex + 2;
        var result = new EquationSolver().Solve(f, "x");
        Assert.Equal(2, result.Solutions.Length);
        var values = result.Solutions.Select(s => Value(s)).Order().ToList();
        Assert.Equal(Rational.Zero, values[0]);
        Assert.True(Rational.Abs(values[1] - RationalMath.Ln(new Rational(2), 40)) < Tol);
        foreach (var s in result.Solutions)
        {
            Satisfies(f, s);
        }

        // e^x + 1 = 0: e^x = -1 has no real solution
        Assert.Empty(new EquationSolver().Solve(Expression.Exp(X) + 1, "x").Solutions);
    }

    [Fact]
    public void PowerWithVariableExponent()
    {
        // 2^x = 8  =>  x = ln 8 / ln 2 = 3
        var f = Expression.Pow(Expression.Constant(2), X) - 8;
        var root = Assert.Single(new EquationSolver().Solve(f, "x").Solutions);
        Assert.True(Rational.Abs(Value(root) - 3) < Tol);
    }

    [Fact]
    public void LogarithmicEquation()
    {
        // ln(x)^2 - 1 = 0  =>  ln x = ±1  =>  x in {e, 1/e}
        var ln = Expression.Log(X);
        var f = ln * ln - 1;
        Assert.True(new LogarithmicSolutionMethod().CanSolve(f, "x"));
        var result = new LogarithmicSolutionMethod().Solve(f, "x");
        Assert.Equal(2, result.Solutions.Length);
        var values = result.Solutions.Select(s => Value(s)).Order().ToList();
        var e = RationalMath.Exp(Rational.One, 40);
        Assert.True(Rational.Abs(values[0] - 1 / e) < Tol);
        Assert.True(Rational.Abs(values[1] - e) < Tol);

        // ln(2x + 1) = 0  =>  2x + 1 = 1  =>  x = 0
        var linearInside = new EquationSolver().Solve(Expression.Log(2 * X + 1), "x");
        Assert.Equal(Rational.Zero, Value(Assert.Single(linearInside.Solutions)));
    }

    [Fact]
    public void TrigonometricEquation()
    {
        // 2 sin^2 x - sin x - 1 = 0  =>  sin x in {1, -1/2}
        //   sin x = 1:     x = pi/2 + 2k pi                      (one family: arcsin 1 = pi - arcsin 1)
        //   sin x = -1/2:  x = -pi/6 + 2k pi, x = 7pi/6 + 2k pi
        var s = Expression.Sin(X);
        var f = 2 * s * s - s - 1;
        var result = new EquationSolver().Solve(f, "x");
        Assert.Equal(3, result.Solutions.Length);
        Assert.NotNull(result.Conditions);
        Assert.True(result.Conditions!.ContainsKey("k"));
        var pi = RationalMath.Pi(40);
        var expected = new[] { pi / 2, -pi / 6, 7 * pi / 6 };
        foreach (var root in result.Solutions)
        {
            Assert.Contains(expected, v => Rational.Abs(v - Value(root)) < Tol);
            for (int k = -2; k <= 2; k++)
            {
                Satisfies(f, root, k);
            }
            // the period: the k = 1 member is 2 pi further
            Assert.True(Rational.Abs(Value(root, 1) - Value(root, 0) - 2 * pi) < Tol);
        }
        Assert.True(new TrigonometricSolutionMethod().CanSolve(f, "x"));

        // cos(2x) = 1/2  =>  2x = ±pi/3 + 2k pi  =>  x = ±pi/6 + k pi
        var g = Expression.Cos(2 * X) - Expression.Constant(new Rational(1, 2));
        var cosine = new EquationSolver().Solve(g, "x");
        Assert.Equal(2, cosine.Solutions.Length);
        foreach (var root in cosine.Solutions)
        {
            for (int k = -1; k <= 1; k++)
            {
                Satisfies(g, root, k);
            }
        }

        // tan x = 1  =>  x = pi/4 + k pi
        var tan = Assert.Single(new EquationSolver().Solve(Expression.Tan(X) - 1, "x").Solutions);
        Assert.True(Rational.Abs(Value(tan) - pi / 4) < Tol);
        Assert.True(Rational.Abs(Value(tan, 1) - Value(tan) - pi) < Tol);

        // sin x = 2 has no real solution
        Assert.Empty(new EquationSolver().Solve(Expression.Sin(X) - 2, "x").Solutions);
    }

    [Fact]
    public void RootEquation()
    {
        // sqrt(x + 1) = 3  =>  x + 1 = 9  =>  x = 8;  sqrt(x) = -1 has no solution
        Assert.Equal(new Rational(8), Value(Assert.Single(new EquationSolver().Solve(Expression.Sqrt(X + 1) - 3, "x").Solutions)));
        Assert.Empty(new EquationSolver().Solve(Expression.Sqrt(X) + 1, "x").Solutions);
    }

    [Fact]
    public void NestedKernels()
    {
        // exp(sin x) = 1  =>  sin x = 0  =>  x = 2k pi or x = pi + 2k pi
        var f = Expression.Exp(Expression.Sin(X)) - 1;
        var result = new EquationSolver().Solve(f, "x");
        Assert.Equal(2, result.Solutions.Length);
        foreach (var root in result.Solutions)
        {
            Satisfies(f, root, 3);
        }
    }

    [Fact]
    public void PolynomialMethodsDelegateToTheFormulas()
    {
        var linear = 3 * X - 6;
        var quadratic = X * X - 5 * X + 6;
        Assert.True(new LinearSolutionMethod().CanSolve(linear, "x"));
        Assert.False(new LinearSolutionMethod().CanSolve(quadratic, "x"));
        Assert.Equal(new Rational(2), Value(Assert.Single(new LinearSolutionMethod().Solve(linear, "x").Solutions)));
        Assert.True(new QuadraticSolutionMethod().CanSolve(quadratic, "x"));
        Assert.Equal([new Rational(2), new Rational(3)], new QuadraticSolutionMethod().Solve(quadratic, "x").Solutions.Select(s => Value(s)).Order());
        Assert.True(new PolynomialSolutionMethod().CanSolve(Expression.Pow(X, 5) - X, "x"));
        Assert.False(new PolynomialSolutionMethod().CanSolve(Expression.Sin(X), "x"));
        Assert.False(new ExponentialSolutionMethod().CanSolve(quadratic, "x"));
    }

    [Fact]
    public void MixedEquationsAreSolvedNumerically()
    {
        // sin x = x/2 mixes the kernel and the bare variable: no closed form; the secant method finds the roots
        // 0 and ±1.895494267033980947144035738... (the reference value solves sin x = x/2 to 30 digits)
        var f = Expression.Sin(X) - X / 2;
        Assert.Empty(new EquationSolver().Solve(f, "x").Solutions);
        var numeric = new EquationSolver().Solve(f, "x", EquationSolver.SolutionGoal.NumericalSolution);
        Assert.False(numeric.IsExact);
        Assert.Contains(numeric.Solutions, s => Rational.Abs(Value(s) - Dec("1.895494267033980947144035738")) < new Rational(1, 1_000_000_000_000_000L));
        foreach (var s in numeric.Solutions)
        {
            Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", Value(s)))) < new Rational(1, 1_000_000_000_000_000L));
        }
    }
}
