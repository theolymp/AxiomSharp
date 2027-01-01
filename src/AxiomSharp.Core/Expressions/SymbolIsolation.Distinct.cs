#nullable enable

namespace AxiomSharp.Core.Expressions;

public static partial class SymbolIsolation
{
    /// <summary>
    /// Runs <paramref name="operation"/>, which may identify variables by name, with at most one symbol per name: if different symbols of
    /// the expressions and variables share a name, all but one of them are replaced by stand-ins <c>x_(2)</c>, <c>x_(3)</c>, ... with the same
    /// domain and guards. The variables keep their names before all other symbols. <paramref name="restore"/> maps the expressions of
    /// the result back to the original symbols; leave it out for a result without symbols, such as a number. Without such a clash this is a plain call.
    /// </summary>
    public static T Distinct<T>(Expression[] expressions, VariableExpression[] variables, Func<Expression[], VariableExpression[], T> operation,
        Func<T, Func<Expression, Expression>, T>? restore = null)
    {
        ArgumentNullException.ThrowIfNull(expressions);
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(operation);
        foreach (var e in expressions)
        {
            ArgumentNullException.ThrowIfNull(e, nameof(expressions));
        }

        if (Renaming.For(expressions.SelectMany(e => e.GetSymbols()), variables) is not { } names)
        {
            return operation(expressions, variables);
        }

        var result = names.Run(() => operation([.. expressions.Select(names.Forward)], [.. variables.Select(names.Forward)]));
        return restore is null ? result : restore(result, names.Back);
    }

    /// <summary><see cref="Distinct{T}(Expression[], VariableExpression[], Func{Expression[], VariableExpression[], T}, Func{T, Func{Expression, Expression}, T})"/> for one expression and one variable and a result without symbols.</summary>
    public static T Distinct<T>(Expression expression, VariableExpression variable, Func<Expression, string, T> operation)
        => Distinct([expression], [variable], (e, v) => operation(e[0], v[0].Name));

    /// <summary>For analyses that keep their letters as names: rejects two different variables of one name.</summary>
    internal static void RequireDistinctNames(IEnumerable<Expression?> expressions)
    {
        if (Symbol.HasHomonyms && expressions.SelectMany(e => e?.GetSymbols() ?? []).Distinct().GroupBy(s => s.ToString())
                .FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new ArgumentException(
                $"Two different variables are named '{twice.Key}', and this analysis knows its letters by name only; rename one of them.");
        }
    }

    /// <summary>
    /// The variable that the name means among the symbols of the expressions: the only symbol of that name, otherwise the shared one.
    /// </summary>
    /// <exception cref="ArgumentException">Several symbols of that name and no shared one.</exception>
    internal static VariableExpression Meant(IEnumerable<Symbol> symbols, string name)
    {
        var matches = symbols.Where(s => s.ToString() == name).Distinct().ToList();
        return matches.Count == 0 ? new VariableExpression(name)
            : new VariableExpression(matches.Count == 1 ? matches[0] : matches.FirstOrDefault(s => s.IsShared)
                ?? throw new ArgumentException($"The expression has several variables named '{name}'; pass the variable itself.", nameof(name)));
    }

    /// <summary>A one-to-one renaming that gives symbols of the same name different names.</summary>
    internal sealed class Renaming
    {
        private readonly Dictionary<Symbol, Expression> _forward = [];
        private readonly Dictionary<Symbol, Expression> _back = [];

        /// <summary>The renaming for the symbols, or <c>null</c> if no two of them share a name.</summary>
        public static Renaming? For(IEnumerable<Symbol> symbols, IEnumerable<VariableExpression> first)
        {
            if (!Symbol.HasUnshared)
            {
                return null;
            }

            var all = first.Select(v => v.Symbol).Concat(symbols.OrderByDescending(s => s.IsShared)).Distinct().ToList();
            var groups = all.GroupBy(s => s.ToString()).Where(g => g.Count() > 1).ToList();
            if (groups.Count == 0)
            {
                return null;
            }

            var result = new Renaming();
            var taken = all.Select(s => s.ToString()).ToHashSet(StringComparer.Ordinal);
            foreach (var group in groups)
            {
                // an algorithm may build the variable from its name; in the result that means the symbol that kept the name
                if (!group.First().IsShared)
                {
                    result._back[Symbol.Named(group.Key)] = new VariableExpression(group.First());
                }

                int k = 2;
                foreach (var s in group.Skip(1))
                {
                    string name;
                    do
                    {
                        name = $"{group.Key}_({k++})";
                    }
                    while (!taken.Add(name));
                    var standIn = Symbol.Create(name, kind: s.Kind, domain: s.Domain);
                    result._forward[s] = new VariableExpression(standIn);
                    result._back[standIn] = result._back[Symbol.Named(name)] = new VariableExpression(s);
                }
            }
            foreach (var s in all)
            {
                if (result._forward.TryGetValue(s, out var standIn))
                {
                    foreach (var g in s.Guards)
                    {
                        ((VariableExpression)standIn).Symbol.AddGuard(result.Forward(g));
                    }
                }
            }

            return result;
        }

        public Expression Forward(Expression e) => e.ReplaceSymbols(_forward);
        public VariableExpression Forward(VariableExpression v) => _forward.TryGetValue(v.Symbol, out var r) ? (VariableExpression)r : v;
        public Guard Forward(Guard g) => new(g.Condition.ReplaceSymbols(_forward), g.Reason, g.Strength, g.IsDefault);
        public Expression Back(Expression e) => e.ReplaceSymbols(_back);
        public VariableExpression Back(VariableExpression v) => _back.TryGetValue(v.Symbol, out var r) ? (VariableExpression)r : v;
        public Condition Back(Condition c) => c.ReplaceSymbols(_back);

        /// <summary>Runs the operation with the assumptions and the recorded steps translated.</summary>
        public T Run<T>(Func<T> operation)
        {
            var pushed = Assumptions.Current.Where(g => g.Condition.Symbols.Any(_forward.ContainsKey)).Select(g => Assumptions.Push(Forward(g))).ToList();
            var recording = Steps.IsRecording ? Steps.Record() : null;
            try { return SymbolScope.WithoutAmbient(operation); }
            finally
            {
                foreach (var p in Enumerable.Reverse(pushed))
                {
                    p.Dispose();
                }

                if (recording is not null)
                {
                    recording.Dispose();
                    foreach (var step in recording.Steps)
                    {
                        Steps.Add(step.Expression is null ? step : step with { Expression = Back(step.Expression) });
                    }
                }
            }
        }
    }
}
