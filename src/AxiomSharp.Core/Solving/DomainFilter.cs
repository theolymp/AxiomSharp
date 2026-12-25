#nullable enable

using System.Collections.Immutable;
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
    public static EquationSolver.SolutionResult Apply(Expression equation, string name, Symbol? symbol, EquationSolver.SolutionResult result)
    {
        if (result.Solutions.IsEmpty)
        {
            return result;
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
        var requirements = new List<Requirement>(result.Requirements);
        var variable = symbol is null ? null : new VariableExpression(symbol);

        foreach (var s in result.Solutions)
        {
            string? why = null;
            var own = new List<Requirement>();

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
                    if (c is Condition.Constant { Value: true })
                    {
                        continue;
                    }

                    if (c is Condition.Constant { Value: false }) { why = r.Reason.Length == 0 ? r.Condition.ToString() : $"{r.Condition} ({r.Reason})"; break; }
                    decided.Add(new(c, r.Reason));
                }
                if (why is null)
                {
                    requirements.AddRange(decided);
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

        var pruned = Prune(requirements);
        foreach (var r in pruned)
        {
            Steps.Add($"Condition: {r}", rule: "domain check");
        }

        if (discarded.Count == 0 && pruned.Count == 0 && warnings.Count == 0)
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
            Discarded = discarded.ToImmutable(),
            Warnings = warnings.ToImmutable(),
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
        for (int i = 0; i < unknowns.Length; i++)
        {
            var one = Apply(equations[i], new VariableExpression(unknowns[i]).Name, unknowns[i], result with
            {
                Solutions = [result.Solutions[i]],
                TransformationSteps = [],
                Requirements = [],
            });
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
        if (!domain.IsDynamic && !domain.Contains(value))
        {
            return $"{name} ∈ {domain}";
        }

        foreach (var g in guards)
        {
            var syms = g.Condition.Symbols;
            if (syms.Count == 1 && syms[0] == symbol)
            {
                if (!g.Condition.Holds(new Binding(name, value, symbol)))
                {
                    return g.Reason.Length == 0 ? g.Condition.ToString() : $"{g.Condition} ({g.Reason})";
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
            if (syms.Count == 1 && syms[0] == symbol && !g.Condition.Holds(new Binding(name, value, symbol)))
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
    private static List<Requirement> Prune(List<Requirement> all)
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
            bool implied = false;
            if (OneSymbol(a.Condition) is { } sym)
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

    private static Symbol? OneSymbol(Condition c) => c.Symbols is [var s] ? s : null;
}
