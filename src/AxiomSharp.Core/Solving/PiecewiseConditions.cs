using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Equations whose solution sets are unions of intervals or follow from a simpler equation: $\lfloor u\rfloor = c$,
/// $\lceil u\rceil = c$ and $\operatorname{sign} u = c$ hold on whole step intervals, $|u|$ is split into the cases
/// $u \ge 0$ and $u &lt; 0$ (a case may hold identically, as in $|x| = x$), and a periodic function of a reciprocal is
/// solved for its argument first.
/// </summary>
internal static class PiecewiseConditions
{
    private static readonly Expression s_zero = Expression.Constant(Rational.Zero);

    /// <summary>The solution of $f = 0$, or null if none of the special forms applies.</summary>
    public static InequalityResult? Solve(Expression f, VariableExpression x)
    {
        var found = Branches(f, x);
        if (found is null || !found.Families.IsDefaultOrEmpty || found.Periodic is not null || found.Mixture is not null || found.Shifted is not null
            || found.Solution.IsEmpty)
        {
            return found;
        }

        // the cases simplify, so |x|/x = 1 would hold at 0 as well: only points where f as written is defined count
        var set = found.Solution;
        foreach (var part in DefinitionOfEquation.Parts(f, real: true))
        {
            set = set.Intersect(part.Condition.ToCondition().Simplify().Solve(x).FiniteSolution);
        }

        return found with { Solution = set };
    }

    private static InequalityResult? Branches(Expression f, VariableExpression x)
    {
        // sqrt(u^2) is |u|, with the same domain
        f = Magnitudes(f, x);
        var nodes = Nodes(f, x).ToList();
        if (nodes.Count == 0)
        {
            return null;
        }

        if (nodes.Find(IsStep) is { } step)
        {
            if (Isolate(f, step, x) is { } value)
            {
                return Step((FunctionExpression)step, value, x);
            }

            if (step.FunctionName == KnownFunctions.Sign)
            {
                var u = step.Argument;
                return Cases(f, step, x,
                    (Holds(u, RelationKind.Greater, x), Expression.Constant(Rational.One)),
                    (Holds(u, RelationKind.Less, x), Expression.Constant(-Rational.One)),
                    (Zeros(u, x), s_zero));
            }

            throw new NotSupportedException($"'{f} = 0' has infinitely many step intervals; only a step function compared with a number is solved.");
        }

        var absolute = nodes.FindAll(n => n.FunctionName == KnownFunctions.Abs);
        if (absolute.Count > 0 && absolute.Distinct().Count() <= 4 && HasIdentity(f, x))
        {
            // the innermost first, so that the argument contains no other absolute value
            var node = absolute.Find(n => !Nodes(n.Argument, x).Any(m => m.FunctionName == KnownFunctions.Abs))!;
            var u = node.Argument;
            return Cases(f, node, x,
                (Holds(u, RelationKind.GreaterOrEqual, x), u),
                (Holds(u, RelationKind.Less, x), new NegateExpression(u)));
        }

        foreach (var wave in nodes)
        {
            if (wave.FunctionName is KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan
                && Reciprocal(wave.Argument, x) is { } w
                && Isolate(f, wave, x) is { } value)
            {
                return Periodic(wave, value, w, x);
            }
        }

        return null;
    }

    private static Expression Magnitudes(Expression e, VariableExpression x)
    {
        var radicand = e switch
        {
            FunctionExpression { FunctionName: KnownFunctions.Sqrt } root => root.Argument,
            PowerExpression { Exponent: ConstantExpression { Value: var half } } p when half == new Rational(1, 2) => p.Base,
            _ => null,
        };
        var u = radicand switch
        {
            MultiplyExpression m when m.Left.Equals(m.Right) => m.Left,
            PowerExpression { Exponent: ConstantExpression { Value: var two } } p when two == new Rational(2) => p.Base,
            _ => null,
        };
        if (u is not null && u.GetVariables().Contains(x.Name))
        {
            return Expression.Function(KnownFunctions.Abs, Magnitudes(u, x));
        }

        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        Expression[] replaced = [.. children.Select(c => Magnitudes(c, x))];
        return replaced.SequenceEqual(children, ReferenceEqualityComparer.Instance) ? e : e.WithChildren([.. replaced]);
    }

    private static bool IsStep(FunctionExpression g)
        => g.FunctionName is KnownFunctions.Floor or KnownFunctions.Ceiling or KnownFunctions.Sign;

    private static IEnumerable<FunctionExpression> Nodes(Expression e, VariableExpression x)
    {
        if (e is FunctionExpression g && g.Argument.GetVariables().Contains(x.Name))
        {
            yield return g;
        }

        foreach (var child in e.GetChildren())
        {
            foreach (var node in Nodes(child, x))
            {
                yield return node;
            }
        }
    }

    private static Expression Replace(Expression e, Expression target, Expression replacement)
    {
        if (e.Equals(target))
        {
            return replacement;
        }

        var children = e.GetChildren();
        return children.Count == 0 ? e : e.WithChildren([.. children.Select(c => Replace(c, target, replacement))]);
    }

    // f = a g + b with numbers a != 0 and b gives g = -b / a
    private static Rational? Isolate(Expression f, Expression node, VariableExpression x)
    {
        var t = Expression.Variable("t_step");
        var g = Replace(f, node, t);
        // terms such as 1/(x - 2) - 1/(x - 2) cancel; where they are not defined is removed from the solutions afterwards
        if (g.GetVariables().Contains(x.Name) && Defined(g, x))
        {
            g = g.Expand().Simplify();
        }

        if (g.GetVariables().Contains(x.Name))
        {
            return null;
        }

        if (At(g, t, Rational.Zero) is not { } b || At(g, t, Rational.One) is not { } one || one == b
            || At(g, t, new Rational(2)) is not { } two || two - one != one - b
            || !(g - Expression.Constant(one - b) * t - Expression.Constant(b)).Expand().Simplify().IsZero)
        {
            return null;
        }

        return -b / (one - b);

        static Rational? At(Expression g, VariableExpression t, Rational value)
            => g.Substitute(t.Name, Expression.Constant(value)).Simplify() is ConstantExpression { IsApproximate: false } c ? c.Value : null;
    }

    // whether DefinitionOfEquation knows everywhere e is undefined, so that cancelling a part of e loses nothing
    private static bool Defined(Expression e, VariableExpression x)
        => (e is not PowerExpression { Exponent: not ConstantExpression } || !e.GetVariables().Contains(x.Name))
            && (e is not FunctionExpression g || !g.Argument.GetVariables().Contains(x.Name) || g.FunctionName is
                KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan or KnownFunctions.Cot or KnownFunctions.Sec
                or KnownFunctions.Csc or KnownFunctions.Exp or KnownFunctions.Ln or KnownFunctions.Sqrt or KnownFunctions.Abs)
            && e.GetChildren().All(c => Defined(c, x));

    private static IntervalSet Holds(Expression u, RelationKind kind, VariableExpression x)
        => new Condition.Relation(u, kind, s_zero).Solve(x).FiniteSolution;

    private static IntervalSet Zeros(Expression u, VariableExpression x)
    {
        var found = new Condition.Relation(u, RelationKind.Equal, s_zero).Solve(x);
        return found.Families.IsDefaultOrEmpty ? found.Solution
            : throw new NotSupportedException($"'{u}' has infinitely many zeros.");
    }

    private static InequalityResult Result(IntervalSet set, string description, bool exact = true)
        => new(set, exact, InequalityMethod.ConditionCombination, []) { Description = description };

    // floor u = c holds for c <= u < c + 1, ceil u = c for c - 1 < u <= c, both only for integers c
    private static InequalityResult Step(FunctionExpression step, Rational c, VariableExpression x)
    {
        var u = step.Argument;
        var bound = Expression.Constant(c);
        if (step.FunctionName == KnownFunctions.Sign)
        {
            var set = c.IsOne ? Holds(u, RelationKind.Greater, x)
                : c == -Rational.One ? Holds(u, RelationKind.Less, x)
                : c.IsZero ? Zeros(u, x)
                : IntervalSet.Empty;
            return Result(set, "Step intervals of the sign");
        }

        if (!c.IsInteger)
        {
            return Result(IntervalSet.Empty, "A step function takes integer values only");
        }

        bool floor = step.FunctionName == KnownFunctions.Floor;
        var steps = InequalitySolver.SolveSystem(
            [
                new(u, floor ? InequalityKind.GreaterOrEqual : InequalityKind.Greater, floor ? bound : Expression.Constant(c - 1)),
                new(u, floor ? InequalityKind.Less : InequalityKind.LessOrEqual, floor ? Expression.Constant(c + 1) : bound),
            ], x);
        return Result(steps.FiniteSolution, "Step intervals", steps.IsExact);
    }

    // whether some choice of the signs inside the absolute values turns the equation into 0 = 0; the innermost first,
    // and the nodes are looked up again after each choice, since it changes the arguments of the outer ones
    private static bool HasIdentity(Expression f, VariableExpression x)
    {
        var node = Nodes(f, x).FirstOrDefault(n => n.FunctionName == KnownFunctions.Abs
            && !Nodes(n.Argument, x).Any(m => m.FunctionName == KnownFunctions.Abs));
        return node is null
            ? f.Expand().Simplify().IsZero
            : HasIdentity(Replace(f, node, node.Argument), x) || HasIdentity(Replace(f, node, new NegateExpression(node.Argument)), x);
    }

    // the union over the cases of (region of the case) and (solutions of the equation with the case's value)
    private static InequalityResult Cases(Expression f, Expression node, VariableExpression x, params (IntervalSet Region, Expression Value)[] cases)
    {
        var all = IntervalSet.Empty;
        foreach (var (region, value) in cases)
        {
            if (region.IsEmpty)
            {
                continue;
            }

            var branch = Replace(f, node, value).Expand().Simplify();
            if (branch.GetVariables().Contains(x.Name))
            {
                var found = new Condition.Relation(branch, RelationKind.Equal, s_zero).Solve(x);
                if (!found.Families.IsDefaultOrEmpty)
                {
                    throw new NotSupportedException($"A case of '{f} = 0' has infinitely many solutions.");
                }

                all = all.Union(region.Intersect(found.Solution));
            }
            else if (branch.IsZero)
            {
                all = all.Union(region);
            }
            else if (branch is not ConstantExpression)
            {
                throw new NotSupportedException($"'{f} = 0' is not decided in all cases.");
            }
        }

        return Result(all, "Case analysis");
    }

    // w = n / (a x + b) with numbers n != 0 and a != 0
    private static (Rational N, Rational A, Rational B)? Reciprocal(Expression w, VariableExpression x)
    {
        if (EquationSolver.AsFraction(w, x.Name) is not { } q || q.Denominator is null
            || PolynomialSolver.Coefficients(q.Numerator.Simplify(), x.Name) is not { } n
            || PolynomialSolver.Coefficients(q.Denominator.Simplify(), x.Name) is not { } d
            || n.Keys.Any(k => k != 0) || d.Keys.Any(k => k > 1)
            || n.GetValueOrDefault(0) is not ConstantExpression { Value.IsZero: false } top
            || d.GetValueOrDefault(1) is not ConstantExpression { Value.IsZero: false } a)
        {
            return null;
        }

        return d.GetValueOrDefault(0) switch
        {
            null => (top.Value, a.Value, Rational.Zero),
            ConstantExpression b => (top.Value, a.Value, b.Value),
            _ => null,
        };
    }

    // F(n / (a x + b)) = c: all u = E(k) with F(u) = c, then x = (n / E(k) - b) / a where E(k) != 0
    private static InequalityResult Periodic(FunctionExpression wave, Rational c, (Rational N, Rational A, Rational B) w, VariableExpression x)
    {
        var u = Expression.Variable("u_wave");
        var equation = new FunctionExpression(wave.FunctionName, u) - Expression.Constant(c);
        var inner = new EquationSolver().Solve(equation, u.Name);
        if (inner.Solutions.IsEmpty)
        {
            return inner.IsExact ? Result(IntervalSet.Empty, inner.Description)
                : throw new NotSupportedException($"The solutions of '{equation} = 0' are not known.");
        }

        var k = Expression.Variable(FunctionInversion.PeriodParameter);
        // F(0) = c: then u = 0 is one of the solutions, they are the multiples of the period, and k = 0 has no x
        bool atZero = wave.FunctionName == KnownFunctions.Cos ? c.IsOne : c.IsZero;
        ImmutableArray<Expression> arguments = !atZero ? inner.Solutions
            : [(wave.FunctionName == KnownFunctions.Cos ? Expression.Constant(new Rational(2)) * Expression.Pi : Expression.Pi) * k];

        ImmutableArray<Expression> families = [.. arguments.Select(e =>
        {
            Expression root = Expression.Constant(w.N / w.A) / e;
            if (!w.B.IsZero)
            {
                root = Expression.Constant(-w.B / w.A) + root;
            }

            return root.Simplify();
        })];
        var requirements = inner.Requirements;
        if (atZero)
        {
            requirements = requirements.Add(new Requirement(
                new Condition.Relation(k, RelationKind.NotEqual, s_zero), "the argument is never 0"));
        }

        return new InequalityResult(IntervalSet.Empty, inner.IsExact, InequalityMethod.EquationSolver, inner.TransformationSteps)
        {
            Description = inner.Description,
            Families = families,
            Requirements = requirements,
        };
    }
}
