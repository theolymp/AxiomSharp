using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

public static partial class InequalitySolver
{
    // Letters only in the constant parts of the arguments of trigonometric functions, all of them q (a x + h) + r with the
    // same h / a, rational q, a number a and a constant r: with t = x + h / a there are no letters left, and the solutions
    // are those for t moved by -h / a. null: not of this form, and the general methods decide (and refuse).
    private static InequalityResult? SolveShifted(List<Inequality> list, string variable, EvaluationContext? context)
    {
        if (list.All(q => q.Left.GetVariables().Concat(q.Right.GetVariables()).All(v => v == variable || v == "i")))
        {
            return null;
        }

        Expression? shift = null;
        var requirements = new List<Requirement>();
        var rewritten = new List<Inequality>();
        var x = list.SelectMany(q => new[] { q.Left, q.Right }).Select(e => Find(e)).FirstOrDefault(found => found is not null);
        if (x is null)
        {
            return null;
        }

        foreach (var q in list)
        {
            if (Rewrite(q.Left) is not { } left || Rewrite(q.Right) is not { } right)
            {
                return null;
            }

            rewritten.Add(q with { Left = left, Right = right });
        }

        if (shift is null || shift.IsZero)
        {
            return null;
        }

        InequalityResult found;
        using (Steps.Suppress())
        {
            found = SolveSystem(rewritten, variable, context);
        }

        var moved = (-shift).Simplify();
        var line = $"With t = {variable} - ({moved}) the letters drop out of the inequality";
        if (found.Periodic is { } periodic)
        {
            var set = new ShiftedPeriodicSet(periodic, moved);
            string[] lines = [line, $"The solutions for t move by {moved}: {set}"];
            foreach (var step in lines)
            {
                Steps.Add(step, null, "substitution");
            }

            return found with { Periodic = null, Shifted = set, Steps = [.. lines], Requirements = [.. requirements.Distinct()] };
        }

        // nothing or everything for t is nothing or everything for x
        return found is { Mixture: null, Shifted: null, Families.IsDefaultOrEmpty: true } && (found.Solution.IsEmpty || found.Solution.IsAll)
            && requirements.Count == 0
            ? found with { Steps = found.Steps.Insert(0, line) }
            : null;

        Expression? Find(Expression e) => e is VariableExpression v && v.Name == variable ? e
            : e.GetChildren().Select(Find).FirstOrDefault(found => found is not null);

        Expression? Rewrite(Expression e)
        {
            var letters = e.GetVariables();
            if (letters.IsEmpty)
            {
                return e;
            }

            if (e is FunctionExpression
                {
                    FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan
                    or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc,
                } wave && letters.Contains(variable))
            {
                if (FunctionInversion.LinearWithLetters(wave.Argument, variable) is not var (slope, letter, number)
                    || !slope.GetVariables().IsEmpty)
                {
                    return null;
                }

                var own = (letter / slope).Simplify();
                shift ??= own;
                if (!(own - shift).Expand().Simplify().IsZero)
                {
                    return null;
                }

                foreach (var part in DefinitionOfEquation.Parts(wave.Argument, real: true))
                {
                    var condition = part.Condition;
                    if (condition.Kind != InequalityKind.NotEqual)
                    {
                        return null;
                    }

                    if (!condition.Left.GetVariables().IsEmpty)
                    {
                        requirements.Add(new(new Condition.Relation(condition.Left, RelationKind.NotEqual, condition.Right), part.Reason));
                    }
                }

                var argument = slope * x;
                return Expression.Function(wave.FunctionName, (number.IsZero ? argument : argument + number).Simplify());
            }

            // outside the waves neither the variable nor a letter may occur
            return e switch
            {
                AddExpression a when Rewrite(a.Left) is { } l && Rewrite(a.Right) is { } r => l + r,
                SubtractExpression s when Rewrite(s.Left) is { } l && Rewrite(s.Right) is { } r => l - r,
                MultiplyExpression m when Rewrite(m.Left) is { } l && Rewrite(m.Right) is { } r => l * r,
                DivideExpression d when Rewrite(d.Left) is { } l && Rewrite(d.Right) is { } r => l / r,
                NegateExpression n when Rewrite(n.Operand) is { } o => -o,
                PowerExpression { Exponent: ConstantExpression exponent } p when Rewrite(p.Base) is { } b => Expression.Pow(b, exponent),
                _ => null,
            };
        }
    }

    /// <summary>
    /// Why an inequality with periodic parts and letters has no described solution set, as a further sentence of the refusal;
    /// empty if no letter stands in the argument of a trigonometric function of the variable.
    /// </summary>
    internal static string LetterReason(IEnumerable<Expression> sides, string variable)
    {
        var shifts = new SortedSet<string>(StringComparer.Ordinal);
        var factors = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var side in sides)
        {
            Visit(side);
        }

        if (factors.Count == 0 && shifts.Count == 0)
        {
            return string.Empty;
        }

        var names = string.Join(", ", factors.Union(shifts));
        var what = factors.Count > 0 ? $"{string.Join(", ", factors)} multiplies {variable} inside a periodic function"
            : $"{names} {(shifts.Count == 1 ? "shifts" : "shift")} a periodic part";
        return $" {what}. Described by cases are joint conditions (&) in which all periodic parts have the same letter factor (or none) and one shift, or two shifts without a factor, next to linear bounds; here the order of the ends depends on {names} in another way. Give {names} a value.";

        void Visit(Expression e)
        {
            if (e is FunctionExpression
                {
                    FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan
                    or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc,
                } wave && wave.Argument.GetVariables().Contains(variable)
                && FunctionInversion.LinearWithLetters(wave.Argument, variable) is var (slope, letter, _))
            {
                factors.UnionWith(slope.GetVariables());
                if (slope.GetVariables().IsEmpty)
                {
                    shifts.UnionWith(letter.GetVariables());
                }
            }

            foreach (var child in e.GetChildren())
            {
                Visit(child);
            }
        }
    }
}
