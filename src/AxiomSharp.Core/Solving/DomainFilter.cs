#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Applies the domain and the guards of the solved variable to a solver result: discards solutions that are not
/// allowed, and states the conditions the remaining solutions need (denominators, roots, logarithms, the variable's own
/// bounds in terms of the other symbols).
/// </summary>
internal static class DomainFilter
{
    public static EquationSolver.SolutionResult Apply(Expression equation, string name, Symbol? symbol, EquationSolver.SolutionResult result,
        bool? unitIntroduced = null)
    {
        // an i that the equation does not contain was brought in by the method: it is the imaginary unit of complex roots
        bool unit = unitIntroduced ?? !ContainsUnit(equation);
        Expression simplified;
        using (Steps.Suppress())
        {
            simplified = equation.Simplify();
        }

        if (result.Solutions.IsEmpty)
        {
            return result.Method == SolutionMethod.Identity && symbol is not null ? OfIdentity(equation, simplified, symbol, result) : result;
        }
        // declared domain for the checks (guards carry their own reasons); the effective domain decides the real reading
        var domain = symbol is null ? Domain.Dynamic : symbol.Domain;
        bool real = symbol is not null && Assumptions.DomainOf(symbol).IsReal;
        var all = symbol is null ? [] : symbol.Guards.Concat(Assumptions.Current.Where(g => g.Condition.Symbols.Contains(symbol))).ToList();
        var guards = all.Where(g => g.Strength != GuardStrength.Expect).ToList();
        var expects = all.Where(g => g.Strength == GuardStrength.Expect).ToList();
        var warnings = ImmutableArray.CreateBuilder<string>();

        var kept = ImmutableArray.CreateBuilder<Expression>();
        var discarded = ImmutableArray.CreateBuilder<EquationSolver.DiscardedSolution>();
        // what the solver found for one solution only; without that assignment its conditions concern every solution
        var owned = result.SolutionRequirements;
        var common = owned.IsEmpty ? result.Requirements : [];
        var assigned = owned.Values.SelectMany(v => v).Select(r => r.Condition).ToHashSet();
        var requirements = new List<Requirement>(result.Requirements.Where(r => !owned.IsEmpty && !assigned.Contains(r.Condition)));
        var perSolution = ImmutableDictionary.CreateBuilder<Expression, ImmutableArray<Requirement>>();
        var variable = symbol is null ? null : new VariableExpression(symbol);

        foreach (var s in result.Solutions)
        {
            string? why = null;
            var own = new List<Requirement>([.. common, .. result.RequirementsOf(s)]);

            if (s.GetVariables().IsEmpty)
            {
                why = CheckNumeric(s, name, symbol, domain, guards, expects, own, warnings);
            }
            else
            {
                if (variable is not null && !domain.IsDynamic)
                {
                    own.Add(new(domain.ToCondition(s), $"{name} ∈ {domain}"));
                }

                foreach (var g in guards)
                {
                    own.Add(new(g.Condition.ReplaceSymbols(new Dictionary<Symbol, Expression> { [symbol!] = s }), g.Reason.Length == 0 ? "guard" : g.Reason));
                }
            }

            if (why is null && symbol is not null)
            {
                why = CheckDefinition(equation, simplified, symbol, s, own);
            }

            if (why is null)
            {
                foreach (var r in s.DefinitionConditions(real))
                {
                    own.Add(r);
                }

                var decided = new List<Requirement>();
                foreach (var r in own)
                {
                    var c = r.Condition.Simplify();
                    if (c is Condition.Constant { Value: true } || IsAlwaysTrue(c) || unit && IsTrueOfTheUnit(c))
                    {
                        continue;
                    }

                    if (c is Condition.Constant { Value: false } || IsNeverTrue(c)) { why = r.Reason.Length == 0 ? r.Condition.ToString() : $"{r.Condition} ({r.Reason})"; break; }
                    decided.Add(new(c, r.Reason));
                }
                if (why is null)
                {
                    requirements.AddRange(decided);
                    var mine = Prune(decided);
                    if (mine.Count > 0)
                    {
                        perSolution[s] = [.. mine];
                    }
                }
            }

            if (why is null)
            {
                kept.Add(s);
            }
            else
            {
                discarded.Add(new(s, why));
                Steps.Add($"Discard {name} = {s}: violates {why}", s, rule: "domain check");
            }
        }

        var pruned = Prune([.. requirements.Select(r => r with { Condition = r.Condition.Simplify() })
            .Where(r => r.Condition is not Condition.Constant { Value: true } && !IsAlwaysTrue(r.Condition) && !(unit && IsTrueOfTheUnit(r.Condition)))]);
        foreach (var r in pruned)
        {
            Steps.Add($"Condition: {r}", rule: "domain check");
        }

        if (discarded.Count == 0 && pruned.Count == 0 && warnings.Count == 0 && result.Requirements.IsEmpty)
        {
            return result;
        }

        var stepsList = result.TransformationSteps;
        if (discarded.Count > 0)
        {
            stepsList = stepsList.Add("Discarded solutions outside the domain or guards of the variable");
        }

        if (pruned.Count > 0)
        {
            stepsList = stepsList.Add("Solutions are valid under: " + string.Join("; ", pruned.Select(p => p.ToString())));
        }

        return result with
        {
            Solutions = kept.ToImmutable(),
            TransformationSteps = stepsList,
            Requirements = [.. pruned],
            SolutionRequirements = perSolution.ToImmutable(),
            Discarded = discarded.ToImmutable(),
            Warnings = warnings.ToImmutable(),
        };
    }

    /// <summary>
    /// Whether the equation is defined at <paramref name="s"/>: the reason if it is not. Open conditions are added to
    /// <paramref name="own"/>. Solutions with letters are only checked for parts that simplification removes.
    /// </summary>
    private static string? CheckDefinition(Expression equation, Expression simplified, Symbol symbol, Expression s, List<Requirement> own)
    {
        var value = new Dictionary<Symbol, Expression> { [symbol] = s };
        bool numeric = s.GetVariables().IsEmpty;
        foreach (var part in DefinitionOfEquation.Parts(equation, SystemDispatch.IsReal(s, equation)))
        {
            // with letters, the methods that keep a part invert it and so stay in its domain
            if (!numeric && (!DefinitionOfEquation.Lost(simplified, part.Node) || DefinitionOfEquation.Keeps(simplified, part)))
            {
                continue;
            }

            var (holds, condition) = Holds(part, value);
            if (holds == true)
            {
                continue;
            }

            if (holds == false)
            {
                return $"{part.Condition} ({part.Reason})";
            }

            own.Add(new(condition, part.Reason));
        }

        return null;
    }

    /// <summary>Whether the condition holds with these values (<c>null</c>: not decided), and the condition with them put in.</summary>
    public static (bool? Holds, Condition Condition) Holds(DefinitionOfEquation.Part part, Dictionary<Symbol, Expression> values)
    {
        var condition = part.Condition.ToCondition().ReplaceSymbols(values).Simplify();
        if (condition is Condition.Constant { Value: var known })
        {
            return (known, condition);
        }

        if (IsAlwaysTrue(condition) || IsNeverTrue(condition))
        {
            return (IsAlwaysTrue(condition), condition);
        }

        var left = part.Condition.Left.ReplaceSymbols(values);
        if (!left.GetVariables().IsEmpty || EquationSolver.SignOfConstant(left) is not { } sign)
        {
            return (null, condition);
        }

        return (part.Condition.Kind switch
        {
            InequalityKind.Greater => sign > 0,
            InequalityKind.GreaterOrEqual => sign >= 0,
            InequalityKind.Less => sign < 0,
            InequalityKind.LessOrEqual => sign <= 0,
            _ => sign != 0,
        }, condition);
    }

    // every x solves it, as far as the equation is defined
    private static EquationSolver.SolutionResult OfIdentity(Expression equation, Expression simplified, Symbol symbol, EquationSolver.SolutionResult result)
    {
        var needed = DefinitionOfEquation.Parts(equation, Assumptions.DomainOf(symbol).IsReal || symbol.Domain.IsDynamic)
            .Where(p => DefinitionOfEquation.Lost(simplified, p.Node))
            .Select(p => new Requirement(p.Condition.ToCondition().Simplify(), p.Reason))
            .Where(r => r.Condition is not Condition.Constant { Value: true } && !IsAlwaysTrue(r.Condition))
            .ToList();
        if (needed.Count == 0)
        {
            return result;
        }

        var all = Prune([.. result.Requirements, .. needed]);
        return result with
        {
            Requirements = [.. all],
            TransformationSteps = result.TransformationSteps.Add("Every x where the equation is defined: " + string.Join(", ", all.Select(r => r.Condition))),
        };
    }

    /// <summary>
    /// The same checks for the solution of a system, where <c>result.Solutions[i]</c> belongs to <c>unknowns[i]</c>:
    /// the values form one tuple, which is kept or discarded as a whole.
    /// </summary>
    public static EquationSolver.SolutionResult ApplyToTuple(Expression[] equations, Symbol[] unknowns, EquationSolver.SolutionResult result)
    {
        if (result.Solutions.Length != unknowns.Length)
        {
            return result;
        }

        var values = new Dictionary<Symbol, Expression>();
        for (int i = 0; i < unknowns.Length; i++)
        {
            values[unknowns[i]] = result.Solutions[i];
        }

        var discarded = new List<EquationSolver.DiscardedSolution>();
        var requirements = new List<Requirement>();
        var warnings = ImmutableArray.CreateBuilder<string>();
        var steps = result.TransformationSteps;
        bool unit = !equations.Any(ContainsUnit);
        for (int i = 0; i < unknowns.Length; i++)
        {
            var one = Apply(equations[i], new VariableExpression(unknowns[i]).Name, unknowns[i], result with
            {
                Solutions = [result.Solutions[i]],
                TransformationSteps = [],
                Requirements = [],
                SolutionRequirements = ImmutableDictionary<Expression, ImmutableArray<Requirement>>.Empty,
            }, unit);
            discarded.AddRange(one.Discarded);
            warnings.AddRange(one.Warnings);
            steps = steps.AddRange(one.TransformationSteps);
            // a guard may relate several unknowns: put in the other values as well
            foreach (var r in one.Requirements)
            {
                var c = r.Condition.ReplaceSymbols(values).Simplify();
                if (c is Condition.Constant { Value: true })
                {
                    continue;
                }

                if (c is Condition.Constant { Value: false })
                {
                    discarded.Add(new(result.Solutions[i], r.Reason.Length == 0 ? r.Condition.ToString() : $"{r.Condition} ({r.Reason})"));
                }
                else
                {
                    requirements.Add(new(c, r.Reason));
                }
            }
        }

        var pruned = Prune(requirements);
        if (discarded.Count == 0 && pruned.Count == 0 && warnings.Count == 0)
        {
            return result;
        }

        return result with
        {
            Solutions = discarded.Count == 0 ? result.Solutions : [],
            TransformationSteps = steps,
            Requirements = [.. pruned],
            Discarded = [.. discarded],
            Warnings = warnings.ToImmutable(),
        };
    }

    // null if allowed; otherwise the violated domain / guard
    private static string? CheckNumeric(Expression s, string name, Symbol? symbol, Domain domain, List<Guard> guards, List<Guard> expects,
        List<Requirement> own, ImmutableArray<string>.Builder warnings)
    {
        if (symbol is null || (domain.IsDynamic && guards.Count == 0 && expects.Count == 0))
        {
            return null;
        }

        Expression exact;
        using (Steps.Suppress())
        {
            exact = s.Simplify();
        }

        Rational value;
        if (exact is ConstantExpression c)
        {
            value = c.Value;
        }
        else
        {
            if (domain.Set <= NumberSet.Rational)
            {
                return $"{name} ∈ {SetName(domain)} ({s} is irrational)";
            }

            try { value = s.Evaluate(60); }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException)
            {
                return domain.IsReal ? $"{name} ∈ {domain} ({s} is not real)" : null;
            }
        }
        // a value that is not a constant is only known to some digits: conditions are decided on the expression itself
        bool? Truth(Condition condition) => exact is ConstantExpression ? null
            : RelationDecision.Truth(condition.Substitute(name, exact));

        if (!domain.IsDynamic && !domain.Contains(value)
            && (exact is ConstantExpression || Truth(domain.ToCondition(new VariableExpression(name))) != true))
        {
            return $"{name} ∈ {domain}";
        }

        foreach (var g in guards)
        {
            var syms = g.Condition.Symbols;
            if (syms.Count == 1 && syms[0] == symbol)
            {
                var holds = exact is ConstantExpression ? g.Condition.Holds(new Binding(name, value, symbol)) : Truth(g.Condition);
                if (holds == false)
                {
                    return g.Reason.Length == 0 ? g.Condition.ToString() : $"{g.Condition} ({g.Reason})";
                }

                if (holds is null)
                {
                    own.Add(new(g.Condition.Substitute(name, exact), g.Reason.Length == 0 ? "guard" : g.Reason));
                }
            }
            else
            {
                own.Add(new(g.Condition.Substitute(name, exact), g.Reason.Length == 0 ? "guard" : g.Reason));
            }
        }
        foreach (var g in expects)
        {
            var syms = g.Condition.Symbols;
            if (syms.Count == 1 && syms[0] == symbol
                && (exact is ConstantExpression ? !g.Condition.Holds(new Binding(name, value, symbol)) : Truth(g.Condition) == false))
            {
                var w = $"{name} = {s} violates the expectation {g.Condition}" + (g.Reason.Length == 0 ? "" : $" ({g.Reason})");
                warnings.Add(w);
                Steps.Add("Warning: " + w, s, rule: "plausibility");
            }
        }
        return null;
    }

    private static string SetName(Domain d) => d.Set == NumberSet.Integer ? "ℤ" : "ℚ";

    /// <summary>Removes duplicates and conditions implied by another condition on the same single symbol.</summary>
    internal static List<Requirement> Prune(List<Requirement> all)
    {
        var distinct = new List<Requirement>();
        foreach (var r in all)
        {
            if (!distinct.Any(d => d.Condition.Equals(r.Condition)))
            {
                distinct.Add(r);
            }
        }

        var result = new List<Requirement>();
        for (int i = 0; i < distinct.Count; i++)
        {
            var a = distinct[i];
            // the same two sides in a stronger relation: u > 0 makes u >= 0 and u != 0 superfluous
            bool implied = distinct.Any(b => Implies(b.Condition, a.Condition));
            if (!implied && OneSymbol(a.Condition) is { } sym)
            {
                var v = new VariableExpression(sym);
                var sa = a.Condition.ToIntervals(v);
                for (int j = 0; j < distinct.Count && !implied && sa is not null; j++)
                {
                    if (i == j || OneSymbol(distinct[j].Condition) != sym)
                    {
                        continue;
                    }

                    var sb = distinct[j].Condition.ToIntervals(v);
                    if (sb is null)
                    {
                        continue;
                    }
                    // b implies a (b is stronger); keep a only if they are equivalent and a comes first
                    bool bStronger = sa.Intersect(sb).Equals(sb);
                    bool equivalent = bStronger && sb.Intersect(sa).Equals(sa);
                    implied = bStronger && (!equivalent || j < i);
                }
            }
            if (!implied)
            {
                result.Add(a);
            }
        }
        return result;
    }

    // b is a strictly stronger relation between the same two expressions as a
    private static bool Implies(Condition b, Condition a)
        => b is Condition.Relation s && a is Condition.Relation w && s.Left.Equals(w.Left) && s.Right.Equals(w.Right)
           && (s.Kind, w.Kind) is (RelationKind.Greater, RelationKind.GreaterOrEqual) or (RelationKind.Greater, RelationKind.NotEqual)
               or (RelationKind.Less, RelationKind.LessOrEqual) or (RelationKind.Less, RelationKind.NotEqual)
               or (RelationKind.Equal, RelationKind.GreaterOrEqual) or (RelationKind.Equal, RelationKind.LessOrEqual);

    // an exponential is never zero, and it is positive when its exponent is known to be real
    private static bool IsAlwaysTrue(Condition c)
    {
        if (c is not Condition.Relation { Right: var right, Left: var left, Kind: var kind } || !right.IsZero
            || FunctionInversion.AsExponentialOfAnything(left) is not { } exponent)
        {
            return false;
        }

        return kind == RelationKind.NotEqual
            || kind is RelationKind.Greater or RelationKind.GreaterOrEqual && exponent.Range is not null;
    }

    private static bool ContainsUnit(Expression e) => e.GetVariables().Contains("i");

    // a condition on i alone that the imaginary unit certainly satisfies, such as i != 0 or (i/2)^2 != -1
    private static bool IsTrueOfTheUnit(Condition c)
    {
        if (c is not Condition.Relation { Kind: RelationKind.NotEqual } r || OneSymbol(c) is not { } symbol || symbol.ToString() != "i")
        {
            return false;
        }

        try
        {
            using (Steps.Suppress())
            {
                return AtUnit(r.Left - r.Right) is { } value && Rational.Abs(value.Re) + Rational.Abs(value.Im) > new Rational(1, BigInteger.Pow(10, 20));
            }
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException)
        {
            return false;
        }
    }

    // the value with the imaginary unit put in for i, to 40 digits
    private static ComplexOf<Rational>? AtUnit(Expression e)
    {
        if (e.GetVariables().IsEmpty)
        {
            return new(e.Evaluate(40), Rational.Zero);
        }

        return e switch
        {
            VariableExpression v when v.Name == "i" => ComplexOf<Rational>.I,
            NegateExpression n => AtUnit(n.Operand) is { } a ? -a : null,
            AddExpression b => AtUnit(b.Left) is { } l && AtUnit(b.Right) is { } m ? l + m : null,
            SubtractExpression b => AtUnit(b.Left) is { } l && AtUnit(b.Right) is { } m ? l - m : null,
            MultiplyExpression b => AtUnit(b.Left) is { } l && AtUnit(b.Right) is { } m ? l * m : null,
            DivideExpression b => AtUnit(b.Left) is { } l && AtUnit(b.Right) is { } m && m != ComplexOf<Rational>.Zero ? l / m : null,
            PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } p when Rational.Abs(k) <= 16 && AtUnit(p.Base) is { } a
                => Enumerable.Repeat(a, Math.Abs((int)k.Numerator)).Aggregate(ComplexOf<Rational>.One, (x, y) => k.IsNegative ? x / y : x * y),
            _ => null,
        };
    }

    // a condition on one letter that no real value satisfies, such as sqrt(4a + 1) <= -1
    private static bool IsNeverTrue(Condition c)
        => OneSymbol(c) is { } symbol && c.ToIntervals(new VariableExpression(symbol)) is { IsEmpty: true };

    private static Symbol? OneSymbol(Condition c) => c.Symbols is [var s] ? s : null;
}
