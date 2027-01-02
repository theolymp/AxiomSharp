using System.Globalization;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>
/// One trigonometric function of a linear argument against a constant: the ends come in closed form. Periodic equations
/// joined with single points or with other periodic equations.
/// </summary>
public class ClosedWaveTests
{
    private static readonly string[] Names = ["sin", "cos", "tan", "cot", "sec", "csc"];

    [Fact]
    public void TheEndsAreExact()
    {
        var x = Var.New();
        var pi = Expression.Pi;
        Rational half = new(1, 2), third = new(1, 3);
        // the ends are arcsin, arccos, arctan and arccot of the threshold and the poles, moved by the argument
        foreach (var (condition, expected) in new (Condition, string)[]
        {
            (Fn.Sin(x) > new Rational(3, 10), "(arcsin(3/10) + 2 * k * pi, pi - arcsin(3/10) + 2 * k * pi), k ∈ ℤ"),
            (Fn.Sin(x) <= -half, "[7/6 * pi + 2 * k * pi, 11/6 * pi + 2 * k * pi], k ∈ ℤ"),
            (Fn.Sin(x) < 1, "(-3/2 * pi + 2 * k * pi, 1/2 * pi + 2 * k * pi), k ∈ ℤ"),
            (Fn.Sin(x) >= 1, "{1/2 * pi + 2 * k * pi}, k ∈ ℤ"),
            (Fn.Cos(2 * x) > new Rational(1, 10), "(-1/2 * arccos(1/10) + k * pi, 1/2 * arccos(1/10) + k * pi), k ∈ ℤ"),
            (Fn.Tan(x) >= 1, "[1/4 * pi + k * pi, 1/2 * pi + k * pi), k ∈ ℤ"),
            // 2x - 1 in (-pi/2, arctan(-3)) modulo pi
            (Fn.Tan(2 * x - 1) < -3, "(1/4 * pi + 1/2 * k * pi + 1/2, 1/2 * arctan(-3) + 1/2 * pi + 1/2 * k * pi + 1/2), k ∈ ℤ"),
            (Fn.Cot(x) > half, "(k * pi, arccot(1/2) + k * pi), k ∈ ℤ"),
            (Fn.Cot(x) < 0, "(1/2 * pi + k * pi, pi + k * pi), k ∈ ℤ"),
            (Fn.Cot(x) < -1, "(3/4 * pi + k * pi, pi + k * pi), k ∈ ℤ"),
            (Fn.Cot(x) > Fn.Sqrt(3), "(k * pi, 1/6 * pi + k * pi), k ∈ ℤ"),
            (Fn.Sec(x) > 2, "(1/3 * pi + 2 * k * pi, 1/2 * pi + 2 * k * pi) ∪ (3/2 * pi + 2 * k * pi, 5/3 * pi + 2 * k * pi), k ∈ ℤ"),
            (Fn.Csc(x) <= -2, "(pi + 2 * k * pi, 7/6 * pi + 2 * k * pi] ∪ [11/6 * pi + 2 * k * pi, 2 * pi + 2 * k * pi), k ∈ ℤ"),
            (Fn.Sin(pi * x) > half, "(2 * k + 1/6, 2 * k + 5/6), k ∈ ℤ"),
            (1 - Fn.Cos(x) > third, "(arccos(2/3) + 2 * k * pi, -arccos(2/3) + 2 * pi + 2 * k * pi), k ∈ ℤ"),
            (Fn.Sin(x) > new Rational(3, 10) | Fn.Cos(2 * x) > new Rational(1, 10),
                "(-1/2 * arccos(1/10) + 2 * k * pi, 1/2 * arccos(1/10) + pi + 2 * k * pi), k ∈ ℤ"),
        })
        {
            var result = condition.Solve(x);
            Assert.Equal(expected, result.ToString());
            Assert.True(result.IsExact);
        }
    }

    [Fact]
    public void RandomInequalitiesMatchDirectEvaluation()
    {
        var x = Var.New();
        var random = new Random(110);
        var done = 0;
        for (var i = 0; done < 320; i++)
        {
            var ofPi = random.Next(4) == 0;
            var first = Atom(x, random, ofPi);
            var (condition, holds) = (random.Next(3), i) switch
            {
                (0, _) => first,
                (1, _) => Join(first, Atom(x, random, ofPi), and: true),
                _ => Join(first, Atom(x, random, ofPi), and: false),
            };
            var result = condition.Solve(x);
            done++;
            var member = Membership(result);
            for (var n = 0; n < 2000; n++)
            {
                var at = (random.NextDouble() * 30) - 15;
                var expected = holds(at);
                // points at an end up to rounding are decided by the exact tests above
                if (holds(at - 1e-7) == expected && holds(at + 1e-7) == expected)
                {
                    Assert.True(member(at) == expected, $"{condition} at {at.ToString(CultureInfo.InvariantCulture)}: {result}");
                }
            }
        }
    }

    [Fact]
    public void FamiliesAndPointsAreJoined()
    {
        var x = Var.New();
        Assert.Equal("{2 * k * pi, pi + 2 * k * pi, 5 : k ∈ ℤ}", (Fn.Sin(x).EqualTo(0) | x.EqualTo(5)).Solve(x).ToString());
        // two lists with requirements on one of them get two parameters
        Assert.Equal("{1 / (k * pi), 1 / (1/2 * pi + 2 * m * pi), 1 / (-1/2 * pi + 2 * m * pi) : k, m ∈ ℤ, k ≠ 0}",
            (Fn.Sin(1 / x).EqualTo(0) | Fn.Cos(1 / x).EqualTo(0)).Solve(x).ToString());
        Assert.Equal("{1 / (k * pi), 0 : k ∈ ℤ, k ≠ 0}", (Fn.Sin(1 / x).EqualTo(0) | x.EqualTo(0)).Solve(x).ToString());
        // a family together with a half-line keeps both: the zeros k pi up to 5 = 1.59... pi stand beside the half-line
        Assert.Equal("({k * pi}, k ∈ ℤ) ∪ (5, ∞)", (Fn.Sin(x).EqualTo(0) | x > 5).Solve(x).ToString());
    }

    [Fact]
    public void RandomEquationsWithPointsMatchDirectEvaluation()
    {
        var x = Var.New();
        var random = new Random(2);
        for (var i = 0; i < 300; i++)
        {
            var cosine = random.Next(2) == 0;
            var p = new Rational(random.Next(1, 4) * (random.Next(2) == 0 ? 1 : -1), random.Next(1, 3));
            var q = new Rational(random.Next(-5, 6), 3);
            var c = new Rational(random.Next(-4, 5), 4);
            var point = new Rational(random.Next(-20, 21), 4);
            var argument = (Expression)p * x + q;
            var wave = cosine ? Fn.Cos(argument) : Fn.Sin(argument);
            var condition = wave.EqualTo(c) | x.EqualTo(point);
            var result = condition.Solve(x);
            double P = p.ToDouble(), Q = q.ToDouble(), C = c.ToDouble(), V = point.ToDouble();
            var members = result.Families.IsDefaultOrEmpty
                ? result.Solution.Intervals.Select(j => Number(j.Lower!)).ToList()
                : result.Families.SelectMany(f => f.GetVariables().Count == 0
                    ? [Number(f)]
                    : Enumerable.Range(-20, 41).Select(k => Number(f.Substitute(f.GetVariables().First(), k)))).ToList();
            bool Holds(double t) => Math.Abs((cosine ? Math.Cos((P * t) + Q) : Math.Sin((P * t) + Q)) - C) < 1e-13 || Math.Abs(t - V) < 1e-8;

            // every member is a solution
            Assert.All(members, m => Assert.True(Holds(m), $"{condition}: {m}"));
            // every solution, found independently from the inverse function, is a member; other points are not solutions
            var ends = cosine ? new[] { Math.Acos(C), -Math.Acos(C) } : [Math.Asin(C), Math.PI - Math.Asin(C)];
            for (var n = 0; n < 2000; n++)
            {
                var at = n % 2 == 0 ? (random.NextDouble() * 16) - 8 : (ends[n / 2 % 2] + (2 * Math.PI * random.Next(-3, 4)) - Q) / P;
                Assert.True(members.Exists(m => Math.Abs(m - at) < 1e-8) == Holds(at), $"{condition} at {at}: {result}");
            }
        }
    }

    [Fact]
    public void NestedAbsoluteValuesAreCompleteInBothOrders()
    {
        var x = Var.New();
        var (inner, outer) = (Fn.Abs(x) - 1, Fn.Abs(Fn.Abs(x) - 1));
        // ||x| - 1| = |x| - 1 exactly where |x| >= 1
        foreach (var condition in new[] { inner.EqualTo(outer), outer.EqualTo(inner) })
        {
            Assert.Equal("(-∞, -1] ∪ [1, ∞)", condition.Solve(x).Solution.ToString());
        }
    }

    [Fact]
    public void CancellingTermsKeepTheirPointsOfDefinition()
    {
        var x = Var.New();
        // floor(x) = 2 on [2, 3); the two fractions and logarithms are not defined at 2
        foreach (var f in new[] { Fn.Floor(x) - 2 + 1 / (x - 2) - 1 / (x - 2), Fn.Floor(x) - 2 + Fn.Ln(x - 2) - Fn.Ln(x - 2) })
        {
            Assert.Equal("(2, 3)", f.EqualTo(0).Solve(x).Solution.ToString());
        }
    }

    [Fact]
    public void AnUndecidedPoleStaysUnknown()
    {
        var x = Var.New();
        Expression one = 1;
        Assert.True(EquationSolver.IsZeroAt(x - 1, x.Name, one));
        Assert.False(EquationSolver.IsZeroAt(x - 2, x.Name, one));
        // ln(x - 1) is not defined at 1
        Assert.True(EquationSolver.IsZeroAt(Fn.Ln(x - 1), x.Name, one));
        // nothing is known about a function that cannot be evaluated
        Assert.Null(EquationSolver.IsZeroAt(Expression.Function("unknownfunction", x), x.Name, Fn.Sqrt(2)));
    }

    [Fact]
    public void AClosedFormSolveAllocatesLittle()
    {
        var x = Var.New();
        var condition = Fn.Sin(x) > new Rational(3, 10);
        condition.Solve(x);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 20; i++)
        {
            condition.Solve(x);
        }

        var bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / 20;
        Assert.True(bytes < 150_000, $"{bytes} bytes");
    }

    private static (Condition, Func<double, bool>) Join((Condition C, Func<double, bool> F) a, (Condition C, Func<double, bool> F) b, bool and)
        => and ? (a.C & b.C, t => a.F(t) && b.F(t)) : (a.C | b.C, t => a.F(t) || b.F(t));

    // a F(p x + q) + b R c with an end in the inside of the range of F, so that it neither always nor never holds
    private static (Condition, Func<double, bool>) Atom(VariableExpression x, Random random, bool ofPi)
    {
        var name = Names[random.Next(Names.Length)];
        var p = new Rational(random.Next(1, 4) * (random.Next(2) == 0 ? 1 : -1), random.Next(1, 3));
        var q = new Rational(random.Next(-5, 6), random.Next(1, 4));
        var a = new Rational(random.Next(1, 4) * (random.Next(2) == 0 ? 1 : -1), random.Next(1, 3));
        var b = new Rational(random.Next(-3, 4), 2);
        var threshold = name switch
        {
            "sin" or "cos" => new Rational(random.Next(-10, 11), 10),
            "sec" or "csc" => new Rational(random.Next(-30, 31), 10),
            _ => new Rational(random.Next(-30, 31), 10),
        };
        if (threshold.IsZero && name is "sec" or "csc")
        {
            threshold = Rational.One;
        }

        var argument = ofPi ? (Expression)p * Expression.Pi * x + q : (Expression)p * x + q;
        var left = (Expression)a * Expression.Function(name, argument) + b;
        var right = (Expression)((a * threshold) + b);
        var slope = p.ToDouble() * (ofPi ? Math.PI : 1);
        double A = a.ToDouble(), B = b.ToDouble(), R = ((a * threshold) + b).ToDouble(), Q = q.ToDouble();
        double Value(double t)
        {
            var u = (slope * t) + Q;
            return name switch
            {
                "sin" => Math.Sin(u),
                "cos" => Math.Cos(u),
                "tan" => Math.Tan(u),
                "cot" => Math.Cos(u) / Math.Sin(u),
                "sec" => 1 / Math.Cos(u),
                _ => 1 / Math.Sin(u),
            };
        }

        double Difference(double t) => (A * Value(t)) + B - R;
        return random.Next(4) switch
        {
            0 => (left > right, t => Difference(t) > 0),
            1 => (left >= right, t => Difference(t) >= 0),
            2 => (left < right, t => Difference(t) < 0),
            _ => (left <= right, t => Difference(t) <= 0),
        };
    }

    private static double Number(Expression e) => e.Evaluate(20).ToDouble();

    private static Func<double, bool> Membership(InequalityResult result)
    {
        var periodic = result.Periodic;
        var period = periodic is null ? 0 : Number(periodic.Period);
        var cells = (periodic is null ? result.Solution : periodic.Cells).Intervals
            .Select(i => (From: i.Lower is null ? double.NegativeInfinity : Number(i.Lower), To: i.Upper is null ? double.PositiveInfinity : Number(i.Upper)))
            .ToList();
        return t =>
        {
            var at = periodic is null ? t : t - (period * Math.Floor(t / period));
            return cells.Exists(c => at > c.From && at < c.To);
        };
    }
}
