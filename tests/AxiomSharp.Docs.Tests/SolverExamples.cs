using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples of docs/articles/solving.md.</summary>
public class SolverExamples
{
    [Fact]
    public void ClosedForms()
    {
        #region ClosedForms
        var x = Var.New();

        var family = new EquationSolver().Solve(Fn.Sin(-2 * x) - new Rational(1, 2), x); // -pi/12 + k pi, -5 pi/12 + k pi
        var number = new EquationSolver().Solve(1 - x / 2 - Expression.Pi, x);           // -2 pi + 2
        #endregion

        Assert.Equal(["-1/12 * pi + k * pi", "-5/12 * pi + k * pi"], family.Solutions.Select(s => s.ToString()));
        Assert.Equal("-2 * pi + 2", Assert.Single(number.Solutions).ToString());
    }

    [Fact]
    public void FirstSystem()
    {
        #region First
        var scope = new SymbolScope();
        scope.Variables(out var x, out var y);

        var s = Solver.Solve([(x + y, 10), (x * y, 21)], [x, y], x > y);

        var (a, b) = s.Point;                    // x = 7, y = 3
        var reason = s.DiscardedPoints[0];       // x = 3, y = 7 violates x > y
        var status = s.Status;                   // Complete: there are no other real solutions
        var method = s.Method;                   // Substitution
        #endregion

        Assert.Equal(("7", "3"), (a.ToString(), b.ToString()));
        Assert.Equal("x = 3, y = 7", reason.Point.ToString());
        Assert.Equal(SolutionStatus.Complete, status);
        Assert.Equal(SolutionMethod.Substitution, method);
    }

    [Fact]
    public void WordProblemWithTwoUnknowns()
    {
        #region Problem
        var scope = new SymbolScope();
        scope.Length(out var width);
        scope.Length(out var height);

        var garden = new Problem("A garden with 40 m of fence and 96 m² of area")
            .Equation(2 * width + 2 * height, 40)
            .Equation(width * height, 96)
            .Require(width >= height, "the width is the longer side")
            .Find(width, height)
            .Solve();

        string size = garden.ToString();         // width = 12, height = 8
        string worked = garden.Steps.ToString(); // the worked solution
        #endregion

        Assert.Equal("width = 12, height = 8", size);
        Assert.Contains("the width is the longer side", worked);
    }

    [Fact]
    public void Integers()
    {
        #region Integers
        var scope = new SymbolScope();
        scope.Integer(out var m);
        scope.Integer(out var n);

        var all = Solver.Solve([(3 * m + 5 * n, 1)], [m, n]);                        // m = 5t + 2, n = -1 - 3t
        var coins = Solver.Solve([(5 * m + 3 * n, 29)], [m, n], m >= 0, n >= 0);     // m = 1, n = 8; m = 4, n = 3
        var never = Solver.Solve([(6 * m + 4 * n, 1)], [m, n]);                      // proven: no solution
        #endregion

        Assert.Equal("m = 5 * t + 2, n = -1 - 3 * t", all.ToString());
        Assert.Equal(["m = 1, n = 8", "m = 4, n = 3"], coins.Points.Select(p => p.ToString()).Order());
        Assert.True(never.HasNoSolution);
    }

    [Fact]
    public void Optima()
    {
        #region Optima
        var scope = new SymbolScope();
        scope.Variables(out var x, out var y);
        scope.Integer(out var tables);
        scope.Integer(out var chairs);

        // the largest rectangle with the perimeter 40
        var field = Solver.Maximize(x * y, [x, y], (x + y).EqualTo(20));          // x = 10, y = 10 with the value 100

        // the global minimum, not only a stationary point
        var cost = Solver.Minimize(x + 1 / x, [x], x > 0);                        // x = 1 with the value 2

        // a linear program with whole numbers
        var plan = Solver.Maximize(5 * tables + 4 * chairs, [tables, chairs],
            6 * tables + 4 * chairs <= 24, tables + 2 * chairs <= 6, tables >= 0, chairs >= 0);   // 4 tables, value 20

        // inequalities in several unknowns: a point, or the proof that there is none
        var some = Solver.Solve(x + y < 1 & x > 0 & y > 0, x, y);
        var none = Solver.Solve(x < y & y < x, x, y);

        var never = Solver.Minimize(1 / x, [x], x > 0);                           // not attained, bound 0
        #endregion

        Assert.Equal("x = 10, y = 10 with the value 100", field.ToString());
        Assert.Equal("x = 1 with the value 2", cost.ToString());
        Assert.Equal("tables = 4, chairs = 0 with the value 20", plan.ToString());
        Assert.Single(some.Points);
        Assert.True(none.HasNoSolution);
        Assert.Equal("not attained, bound 0", never.ToString());
    }

    [Fact]
    public void NonlinearIntegers()
    {
        #region NonlinearIntegers
        var scope = new SymbolScope();
        scope.Integer(out var a);
        scope.Integer(out var b);

        var circle = Solver.Solve(a * a + b * b - 25, a, b);                           // all 12 points
        var tiles = Solver.Solve([(a * b, 12)], [a, b], a > 0, b >= a);                // (1, 12), (2, 6), (3, 4)
        var none = Solver.Solve(a * a - 3 * b * b - 2, a, b);                          // proof: no solution modulo 3
        var pell = Solver.Solve([(a * a - 2 * b * b, 1)], [a, b], a > 0, b > 0);       // one family with a parameter k = 0, 1, 2, ...
        var third = pell.Point.At(2);                                                  // (3, 2), (17, 12), (99, 70)
        var golden = Solver.Solve([(a * a + a * b - b * b, 1)], [a, b], a > 0, b > 0);  // (1, 1), (2, 3), (5, 8): Fibonacci numbers
        var triangular = Solver.Solve([(2 * b, a * a + a)], [a, b]);                    // a = k, b = (k^2 + k)/2 for every integer k
        var curve = Solver.Solve(a * a * a - b * b - 2, a, b);                         // (3, 5), (3, -5), status Partial
        #endregion

        Assert.Equal((12, SolutionStatus.Complete), (circle.Points.Length, circle.Status));
        Assert.Equal(["1,12", "2,6", "3,4"], tiles.Points.Select(p => string.Join(",", p.Values)));
        Assert.True(none.HasNoSolution);
        Assert.Equal((1, SolutionStatus.Complete), (pell.Points.Length, pell.Status));
        Assert.Equal("a = 99, b = 70", third.ToString());
        Assert.Equal(["a = 1, b = 1", "a = 2, b = 3", "a = 5, b = 8"], Enumerable.Range(0, 3).Select(k => golden.Point.At(k).ToString()));
        Assert.Equal((SolutionStatus.Complete, "a = 4, b = 10"), (triangular.Status, triangular.Point.At(4).ToString()));
        Assert.Equal((2, SolutionStatus.Partial), (curve.Points.Length, curve.Status));
    }

    [Fact]
    public void Alternatives()
    {
        #region Alternatives
        var scope = new SymbolScope();
        scope.Variables(out var a, out var b, out var end);

        // two jobs of 3 h and 2 h on one machine: a before b, or b before a; a may start at 1, b at 0
        var plan = Solver.Minimize(end, [a, b, end],
            a + 3 <= b | b + 2 <= a,
            a >= 1 & b >= 0,
            a + 3 <= end & b + 2 <= end);                       // 5: b at 0, then a at 2

        var clash = Solver.Solve((a > b | a > b + 1) & b > a, a, b);      // no solution
        var apart = Solver.Solve(!a.EqualTo(b) & a + b <= 0 & a >= 0 & b >= -1, a, b);   // one example point
        #endregion

        Assert.Equal("5", plan.Value!.ToString());
        Assert.Equal(["2", "0", "5"], plan.Point.Values.Select(v => v.ToString()));
        Assert.True(clash.HasNoSolution);
        Assert.Equal(SolutionStatus.Partial, apart.Status);
    }

    [Fact]
    public void Decisions()
    {
        #region Decisions
        var scope = new SymbolScope();
        scope.Binary(out var big);                  // yes or no: is the machine switched on?
        scope.Binary(out var small);
        scope.NonNegative(out var x);               // pieces made on each machine
        scope.NonNegative(out var y);

        // switching on costs 10 and 2, a piece costs 1 and 3, each machine makes at most 8 pieces, 10 are needed
        var plan = Solver.Minimize(10 * big + x + 2 * small + 3 * y, [big, small, x, y],
            (x + y).EqualTo(10) & x <= 8 * big & (!small).Implies(y.EqualTo(0)) & y <= 8);      // 26: both, x = 8, y = 2

        scope.Binary(out var a);
        scope.Binary(out var b);
        scope.Binary(out var c);
        var choices = Solver.Solve((a | b) & a.Implies(c) & (a + b + c).EqualTo(2), a, b, c);   // a and c, or b and c
        #endregion

        Assert.Equal("26", plan.Value!.ToString());
        Assert.Equal(["1", "1", "8", "2"], plan.Point.Values.Select(v => v.ToString()));
        Assert.Equal(["a = 1, b = 0, c = 1", "a = 0, b = 1, c = 1"], choices.Points.Select(p => p.ToString()));
        Assert.Equal(SolutionStatus.Complete, choices.Status);
    }

    [Fact]
    public void Puzzles()
    {
        #region Puzzles
        var scope = new SymbolScope();

        // 8 queens: the queen of row i is in column q[i]; no shared column, no shared diagonal
        var q = scope.Variables("q", 8, Domain.Between(1, 8));
        var queens = Solver.Solve(Condition.AllDifferent(q)
            & Condition.AllDifferent(q.Select((v, i) => v + i))
            & Condition.AllDifferent(q.Select((v, i) => v - i)), q);                // all 92 positions

        // TWO + TWO = FOUR, every letter is another digit
        var letters = scope.Variables("d", 6, Domain.Between(0, 9));
        var (t, w, o, f, u, r) = (letters[0], letters[1], letters[2], letters[3], letters[4], letters[5]);
        var sum = Solver.Solve([(2 * (100 * t + 10 * w + o), 1000 * f + 100 * o + 10 * u + r)], letters,
            Condition.AllDifferent(letters), t > 0, f > 0);                          // 7 solutions, e.g. 734 + 734 = 1468
        #endregion

        Assert.Equal((92, SolutionStatus.Complete), (queens.Points.Length, queens.Status));
        Assert.Equal((7, SolutionStatus.Complete), (sum.Points.Length, sum.Status));
        Assert.Contains(sum.Points, p => string.Concat(p.Values) == "734168");
    }

    [Fact]
    public void DifferentialSystems()
    {
        #region OdeSystem
        var rotation = Solver.DifferentialSystem((t, x, y) => [y, -x]);                // x' = y, y' = -x
        var orbit = rotation.At(0, 1, 0);                                    // x(0) = 1, y(0) = 0: cos t, -sin t

        var hunt = Solver.DifferentialSystem((t, x, y) => [x - x * y, x * y - y]);     // prey and predators, no closed form
        double[] later = hunt.At(0, 2, 1).ValueAt(5);                        // numbers of both at t = 5
        #endregion

        Assert.Equal("x = cos(t); y = -sin(t)", orbit.ToString());
        Assert.Equal(SolutionStatus.Unknown, hunt.Status);
        Assert.Equal(3 - Math.Log(2), later[0] + later[1] - Math.Log(later[0] * later[1]), 1e-8);   // constant along every solution
    }

    [Fact]
    public void DifferentialEquations()
    {
        #region Ode
        var decay = Solver.Differential((x, y, dy) => dy + y - x);                     // y' + y = x, with the constant C
        var start = decay.At(0, 1);                                          // y(0) = 1: x - 1 + 2e^(-x)

        var spring = Solver.Differential((x, y, dy, d2y) => d2y + y).At(0, 1, 0);      // y(0) = 1, y'(0) = 0: cos x
        var rope = Solver.Differential((x, y, dy, d2y) => d2y - y).Through((0, 0), (1, 1));   // boundary values

        var pendulum = Solver.Differential((x, y, dy, d2y) => d2y + Expression.Sin(y));       // no closed form ...
        double angle = pendulum.At(0, 1, 0).ValueAt(2);                             // ... but a value: -0.3062...
        #endregion

        Assert.Equal("C", Assert.Single(decay.Constants).Name);
        Assert.Equal(1 + 2 * Math.Exp(-2), start.ValueAt(2), 1e-12);
        Assert.Equal("y = cos(x)", spring.ToString());
        Assert.Equal(Math.Sinh(0.5) / Math.Sinh(1), rope.ValueAt(new AxiomSharp.Core.NumberSystems.Rational(1, 2)), 1e-12);
        Assert.Equal(SolutionStatus.Unknown, pendulum.Status);
        Assert.Equal(-0.306200958, angle, 1e-8);            // also by a classical Runge-Kutta run, see OdeTests
    }

    [Fact]
    public void OdeDigits()
    {
        #region OdeDigits
        var pendulum = Solver.Differential((x, y, dy, d2y) => d2y + Expression.Sin(y)).At(0, 1, 0);
        var angle = pendulum.ValueAt(2, 30);                                   // 30 decimals, a Rational

        var growth = Solver.Differential((x, y, dy) => dy - y).At(0, 1);
        var e = growth.ValueAt(1, 50);                                         // closed form e^x
        #endregion

        Assert.Equal(-0.306200958, angle.ToDouble(), 1e-8);
        Assert.True(AxiomSharp.Core.NumberSystems.Rational.Abs(e - AxiomSharp.Core.NumberSystems.RationalMath.E(60))
            < new AxiomSharp.Core.NumberSystems.Rational(1, System.Numerics.BigInteger.Pow(10, 50)));
    }

    [Fact]
    public void PolynomialOptima()
    {
        #region PolynomialOptima
        using var scope = new SymbolScope();
        scope.Variables(out var x, out var y);

        var valley = Solver.Minimize(x * x + x * y + y * y - 3 * x, [x, y]);                          // -3 at (2, -1)
        var circle = Solver.Maximize(x * y, [x, y], (x * x + y * y).EqualTo(8));                      // 4 at (2, 2) and (-2, -2)
        var nearest = Solver.Minimize((x - 3).Power(2) + (y - 2).Power(2), [x, y], x + y <= 3 & x >= 0 & y >= 0);   // 2 at (2, 1)
        var means = Solver.Minimize(x + y + 1 / (x * y), [x, y], x > 0 & y > 0);                        // 3 at (1, 1)
        var ellipse = Solver.Minimize((x - 2).Power(2) + (y - 1).Power(2), [x, y], x * x / 4 + y * y <= 1);   // x ≈ 1.665, y ≈ 0.554
        var product = Solver.Maximize(x * y * (6 - x - y), [x, y], x > 0 & y > 0 & x + y < 6);         // 8 at (2, 2)
        #endregion

        Assert.Equal("x = 2, y = -1 with the value -3", valley.ToString());
        Assert.Equal((2, "4"), (circle.Points.Length, circle.Value!.ToString()));
        Assert.Equal("x = 2, y = 1 with the value 2", nearest.ToString());
        Assert.Equal("x = 1, y = 1 with the value 3", means.ToString());
        Assert.Equal("x = 2, y = 2 with the value 8", product.ToString());
        Assert.StartsWith("x ≈ 1.6649685", ellipse.ToString());
        Assert.True(ellipse.IsExact);
    }

    [Fact]
    public void SymmetricOptima()
    {
        var (x, y) = Expression.Variables("x", "y");
        #region SymmetricOptima
        var ratio = Solver.Minimize(x / y + y / x, [x, y], x > 0 & y > 0);       // 2 at (1, 1)
        string reason = ratio.Steps.ToString();                                  // ... every positive multiple of a solution is a solution, too
        var line = Solver.Minimize((x + y - 1).Power(2), [x, y]);                // 0 at (1, 0)
        #endregion

        Assert.Equal("x = 1, y = 1 with the value 2", ratio.ToString());
        Assert.Contains("Every positive multiple of a solution is a solution, too", reason);
        Assert.Equal("x = 1, y = 0 with the value 0", line.ToString());
    }

    [Fact]
    public void OdeSystemParameters()
    {
        #region OdeSystemParameters
        using var scope = new SymbolScope();
        scope.Variable(out var a, Domain.PositiveReals);
        scope.Variable(out var b, Domain.PositiveReals);

        // substance x decays into y with the rate a, y decays with the rate b
        var chain = Solver.DifferentialSystem((t, x, y) => [-a * x, a * x - b * y]).At(0, 1, 0);
        var conditions = chain.Requirements;                                 // a and b are different
        double[] different = chain.For(a.Is(1), b.Is(3)).ValueAt(2);
        double[] equal = chain.For(a.Is(1), b.Is(1)).ValueAt(2);             // solved again: t e^(-t)
        #endregion

        Assert.False(Assert.Single(conditions).Condition.Holds(a.Is(1), b.Is(1)));
        Assert.Equal((Math.Exp(-2) - Math.Exp(-6)) / 2, different[1], 1e-12);
        Assert.Equal(2 * Math.Exp(-2), equal[1], 1e-12);
    }

    [Fact]
    public void OdeParameters()
    {
        #region OdeParameters
        using var scope = new SymbolScope();
        scope.Variable(out var m, Domain.PositiveReals);                     // mass
        scope.Variable(out var c, Domain.PositiveReals);                     // damping
        scope.Variable(out var k, Domain.PositiveReals);                     // spring
        scope.Variables(out var w, out var F);                               // driving force F cos(wx)

        var free = Solver.Differential((x, y, dy, d2y) => m * d2y + k * y);            // C1 cos(sqrt(k/m) x) + C2 sin(sqrt(k/m) x)
        var damped = Solver.Differential((x, y, dy, d2y) => m * d2y + c * dy + k * y); // three cases: sign of c^2 - 4km
        var swing = damped.For(m.Is(1), c.Is(2), k.Is(5)).At(0, 1, 0);       // e^(-x) (cos 2x + sin 2x / 2)

        var driven = Solver.Differential((x, y, dy, d2y) => d2y + k * y - F * Expression.Cos(w * x));
        var conditions = driven.Requirements;                                // no resonance: k - w^2 is not 0

        var beam = Solver.Differential(4, (x, y) => y[4] + 4 * k * y[0]);    // e^(rx) and e^(-rx) times cos(rx) and sin(rx), r = k^(1/4)
        #endregion

        Assert.Equal(SolutionStatus.Complete, beam.Status);
        Assert.Equal(Math.Cos(1) * Math.Cosh(1), beam.At(0, 1, 0, 0, 0).For(k.Is(1)).ValueAt(1), 1e-12);

        Assert.Empty(free.Requirements);
        Assert.Equal("y = C1 * cos(sqrt(k / m) * x) + C2 * sin(sqrt(k / m) * x)", free.ToString());
        Assert.Equal(3, damped.Cases.Length);
        Assert.Equal(Math.Exp(-1) * (Math.Cos(2) + Math.Sin(2) / 2), swing.ValueAt(1), 1e-12);
        var resonance = Assert.Single(conditions);
        Assert.Equal("no resonance", resonance.Reason);
        Assert.False(resonance.Condition.Holds(k.Is(4), w.Is(2)));
        Assert.True(resonance.Condition.Holds(k.Is(4), w.Is(3)));
    }

    [Fact]
    public void Kinds()
    {
        #region Kinds
        var scope = new SymbolScope();
        scope.Variables(out var x, out var y);

        var line = Solver.Solve([(x + y, 10)], [x, y]);                          // x = 10 - y, y free
        var circle = Solver.Solve([(x * x + y * y, 5), (x * y, 2)], [x, y]);     // four points, by a Gröbner basis
        var none = Solver.Solve([(x + y, 1), (x + y, 2)], [x, y]);               // proven: no solution
        var range = Solver.Solve(x * x < 4 & x > 0, x);                          // x ∈ (0, 2)
        var fixpoint = Solver.Solve(Expression.Cos(x) - x, x);                   // x ≈ 0.739085..., approximate, but proved to be the only one
        #endregion

        Assert.Equal("x = 10 - y, y free", line.ToString());
        Assert.Equal(6, line.Point[x].Evaluate(y.Is(4)));
        Assert.Equal(4, circle.Points.Length);
        Assert.Equal((SolutionMethod.GroebnerBasis, SolutionStatus.Complete), (circle.Method, circle.Status));
        Assert.True(none.HasNoSolution);
        Assert.Equal("x ∈ (0, 2)", range.ToString());
        Assert.False(fixpoint.IsExact);
        Assert.Equal(0.7390851332151607, fixpoint.Single.Evaluate(20).ToDouble(), 1e-14);
        Assert.Equal(SolutionStatus.Complete, fixpoint.Status);
    }

    [Fact]
    public void Periodic()
    {
        #region Periodic
        new SymbolScope().Variable(out var x);

        var all = Solver.Solve(2 * Expression.Sin(x) - 1, x);                              // x = π/6 + 2kπ; x = 5π/6 + 2kπ
        var next = all.Points[0].At(1);                                                    // k = 1
        var some = Solver.Solve([(2 * Expression.Sin(x), 1)], [x], x > 0, x < 2);          // x = π/6
        #endregion

        Assert.Equal(2, all.Points.Length);
        Assert.Equal(Math.PI / 6 + 2 * Math.PI, next[x].EvaluateDouble(), 1e-12);
        Assert.Equal(Math.PI / 6, some.Point[x].EvaluateDouble(), 1e-12);
    }
}
