using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Tests.Core.Solving;

public class CertifiedRootsTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static string Roots(Expression f, Rational? a = null, Rational? b = null)
    {
        var r = CertifiedRoots.Find(f, X, a, b);
        Assert.All(r.Roots, root => Assert.True(root.Lower <= root.Value && root.Value <= root.Upper));
        return r + "";
    }

    [Fact]
    public void Roots_on_the_whole_line_with_proof()
    {
        // f' = cos x - 1 <= 0; third derivative -cos x is not 0 near 0: triple root
        Assert.Equal("{0 (multiplicity 3)}", Roots(Fn.Sin(X) - X));
        Assert.Equal("{≈ -1.895494267033981, 0, ≈ 1.895494267033981}", Roots(Fn.Sin(X) - X / 2));
        // the fixed point of cos, 0.739085133215160641655312087673...
        var dottie = Assert.Single(CertifiedRoots.Find(Fn.Cos(X) - X, X).Roots);
        Assert.True(Rational.Abs(dottie.Value - new Rational(System.Numerics.BigInteger.Parse("739085133215160641655312087673"), System.Numerics.BigInteger.Pow(10, 30))) < new Rational(2, System.Numerics.BigInteger.Pow(10, 30)));
        Assert.Equal("{}", Roots(Fn.Exp(X) - X));
        Assert.Equal("{0 (multiplicity 2)}", Roots(Fn.Exp(X) - X - 1));
        Assert.Equal("{0 (multiplicity 3)}", Roots(Fn.Exp(X) - 1 - X - X * X / 2));
        // e^x = x^3: 1.857183860207835336... and 4.536403654973527422...
        Assert.Equal(2, CertifiedRoots.Find(Fn.Exp(X) - X * X * X, X).Roots.Length);
        // x e^(-x) = 1/10: monotone tail; 0.1118325591589629649 and 3.577152063957297219
        var w = CertifiedRoots.Find(X * Fn.Exp(-X) - new Rational(1, 10), X);
        Assert.True(w.IsComplete);
        Assert.Equal([0.11183255915896297, 3.5771520639572972], w.Roots.Select(r => r.Value.ToDouble()).ToArray(), (p, q) => Math.Abs(p - q) < 1e-14);
    }

    [Fact]
    public void Bounded_ranges_include_their_ends()
    {
        Assert.Equal("{0, pi(1), (2 * pi(1))}", Roots(Fn.Sin(X), 0, 7));
        Assert.Equal("{1}", Roots(X * X - 1, 1, 5));
        Assert.Equal("{}", Roots(X * X - 1, new Rational(1001, 1000), 5));
        // double roots without a sign change
        Assert.Equal("{0 (multiplicity 2)}", Roots(1 - Fn.Cos(X), -1, 1));
        Assert.Equal(2, Assert.Single(CertifiedRoots.Find(Fn.Sin(X) - 1, X, 0, 4).Roots).Multiplicity);
        // 1.0001 - sin x only comes close to 0
        Assert.Equal("{}", Roots(new Rational(10001, 10000) - Fn.Sin(X), 0, 100));
    }

    [Fact]
    public void Domains_and_poles_are_respected()
    {
        Assert.Equal("{}", Roots(Fn.Sin(X) / X, -3, 3));               // 0 is no point of the domain
        Assert.Equal("{1}", Roots(X * Fn.Ln(X)));                         // nor here
        Assert.Equal("{0, 1}", Roots(Fn.Sqrt(X) - X));                  // the domain begins at the root
        Assert.Equal("{}", Roots(1 / X));
        Assert.Equal("{-1, 1}", Roots(Fn.Abs(X) - 1));
        Assert.Equal("{}", Roots(Fn.Ln(X) - X));                          // ln x <= x - 1
        // tan x = x: poles at pi/2 + k pi; 4.493409457909064 and 7.725251836937707
        Assert.Equal("{0 (multiplicity 3), ≈ 4.493409457909064, ≈ 7.725251836937707}", Roots(Fn.Tan(X) - X, 0, 10));
        Assert.Equal("{≈ 0.5671432904097838}", Roots(Fn.Ln(X) + X));     // the omega constant
    }

    [Fact]
    public void Polynomials_with_multiplicities()
    {
        Assert.Equal("{-1 (multiplicity 3), 2 (multiplicity 2)}", Roots((Expression.Pow(X + 1, 3) * Expression.Pow(X - 2, 2)).Expand()));
        Assert.Equal("{(-(2^(1/2))) (multiplicity 2), (2^(1/2)) (multiplicity 2)}", Roots(Expression.Pow(X, 4) - 4 * Expression.Pow(X, 2) + 4));
    }

    [Fact]
    public void Undecided_ranges_are_reported()
    {
        var all = CertifiedRoots.Find(Fn.Sin(X), X);                       // infinitely many
        Assert.False(all.IsComplete);
        Assert.Null(all.Undecided[0].Lower);
        Assert.Contains(all.Roots, r => r.Value.IsZero);
        // cos x = 1 - h has the roots +-sqrt(2h) approximately: separated for h = 10^-12, below the accuracy of double for h = 10^-18
        Assert.Equal(2, CertifiedRoots.Find(Fn.Cos(X) - 1 + new Rational(1, 1_000_000_000_000), X, -1, 1).Roots.Length);
        var close = CertifiedRoots.Find(Fn.Cos(X) - 1 + new Rational(1, 1_000_000_000_000_000_000), X, -1, 1);
        Assert.Empty(close.Roots);
        Assert.InRange(Assert.Single(close.Undecided).Upper!.Value.ToDouble(), 1.4e-9, 1e-6);
        var gap = Fn.Cos(X) - X;
        Assert.Equal(2, Assert.Single(CertifiedRoots.Find(Expression.Pow(gap, 2), X).Roots).Multiplicity);
        var open = CertifiedRoots.Find(Fn.Cos(X) * Fn.Cos(X) - 2 * X * Fn.Cos(X) + X * X, X, 0, 1);
        Assert.InRange(0.7390851332151607, Assert.Single(open.Undecided).Lower!.Value.ToDouble(), open.Undecided[0].Upper!.Value.ToDouble());
        Assert.Throws<NotSupportedException>(() => CertifiedRoots.Find(X + Expression.Variable("y"), X));
        Assert.Throws<ArgumentException>(() => CertifiedRoots.Find(X - X, X));
    }

    [Fact]
    public void Equations_and_problems_use_the_proof()
    {
        var solver = new EquationSolver();
        var none = solver.Solve(Fn.Exp(X) - X, X);
        Assert.True(none is { IsComplete: true, IsExact: true, Solutions.IsEmpty: true });
        Assert.Empty(solver.Solve(Fn.Cos(X) - X, X).Solutions);           // no closed form: only with the numerical goal
        var one = solver.Solve(Fn.Cos(X) - X, X, EquationSolver.SolutionGoal.NumericalSolution);
        Assert.True(one is { IsComplete: true, IsExact: false, Solutions.Length: 1 });

        var p = new Problem().Equation(X * Fn.Sin(X) - 1).Require(X >= 0 & X <= 10).Solve();
        Assert.Equal(SolutionStatus.Complete, p.Status);
        Assert.Equal([1.114157, 2.772605, 6.439117, 9.317243], p.Points.Select(s => Math.Round(s[X].Evaluate(20).ToDouble(), 6)));
        Assert.Equal(SolutionStatus.Partial, new Problem().Equation(X * Fn.Sin(X) - 1).Solve().Status);
        Assert.True(new Problem().Equation(Fn.Exp(X) - X).Solve().HasNoSolution);

        // an equation as a condition: before, no closed form looked like no solution
        var dottie = Fn.Cos(X).EqualTo(X).Solve(X);
        Assert.False(dottie.IsExact);
        Assert.Equal(0.7390851332151607, Assert.Single(dottie.Solution.Intervals).Lower!.Evaluate(20).ToDouble(), 14);
    }

    [Fact]
    public void Enclosures_contain_the_values()
    {
        // random points of random intervals: value and derivatives (by a difference quotient) lie in the enclosures
        Expression[] functions = [Fn.Sin(X), Fn.Cos(X), Fn.Tan(X), Fn.Exp(X), Fn.Ln(X), Fn.Sqrt(X), Fn.Atan(X), Fn.Asin(X), Fn.Acos(X), Fn.Sinh(X), Fn.Cosh(X), Fn.Tanh(X),
            1 / X, Expression.Pow(X, 3), Expression.Pow(X, -2), Expression.Pow(X, new Rational(3, 2)), Fn.Abs(X), Expression.Pow(X, 2) * Fn.Exp(-X), Fn.Sin(X * X) / (1 + X * X)];
        var random = new Random(3);
        foreach (var f in functions)
        {
            for (int i = 0; i < 60; i++)
            {
                double lo = random.NextDouble() * 4 - 2, hi = lo + random.NextDouble() * Math.Pow(10, -random.Next(4)), v = lo + random.NextDouble() * (hi - lo);
                if (IntervalJet.Of(f, "x", new(lo, hi), 2) is not { } j)
                {
                    continue;
                }

                Rational at, next;
                var p = Bounds.Exact(v)!.Value;
                var h = new Rational(1, 1_000_000_000_000);
                try { at = f.Evaluate(X.Is(p)); next = f.Evaluate(X.Is(p + h)); }
                catch (Exception e) when (e is ArithmeticException or ArgumentException or InvalidOperationException) { Assert.False(j.Smooth, $"{f} at {v}"); continue; }
                Assert.True(j[0].Lo <= at.ToDouble() && at.ToDouble() <= j[0].Hi, $"{f} on [{lo}, {hi}] at {v}: {j[0]}");
                double slope = ((next - at) / h).ToDouble(), tolerance = 1e-6 * (1 + Math.Abs(slope));
                Assert.True(j[1].Lo - tolerance <= slope && slope <= j[1].Hi + tolerance, $"{f}' on [{lo}, {hi}] at {v}: {slope} {j[1]}");
            }
        }
    }
}
