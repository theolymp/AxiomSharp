#nullable enable

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Lets name-based algorithms work correctly on fresh symbols (from a scope or <c>Var.New()</c>) and on expressions
/// that contain different symbols with the same name: such symbols are temporarily replaced by shared symbols with
/// unique names (<c>x_(1)</c>, <c>x_(2)</c>), the name-based operation runs, and the result is mapped back, so it
/// refers to the original symbol objects.
/// </summary>
public static partial class SymbolIsolation
{
    /// <summary>
    /// Resolves the variable <paramref name="name"/> against the symbols of <paramref name="expression"/> and runs
    /// <paramref name="operation"/> for it: a single fresh symbol of that name (from a scope or <c>Var.New()</c>) is
    /// isolated as in <see cref="Run(Expression, VariableExpression, Func{Expression, string, Expression})"/>; with
    /// several symbols of the name the shared one is meant; otherwise the plain call. Used by the string overloads
    /// (<c>f.Integrate("x")</c>), so a name means the <c>x</c> of the formula.
    /// </summary>
    /// <exception cref="ArgumentException">Several fresh symbols of that name and no shared one.</exception>
    public static Expression Run(Expression expression, string name, Func<Expression, string, Expression> operation)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(operation);
        if (Approximation.In(expression))
        {
            return Approximation.Through(expression, e => Run(e, name, operation));
        }

        if (!Symbol.HasHomonyms && !Symbol.HasUnshared)
        {
            return operation(expression, name);
        }

        var matches = expression.GetSymbols().Where(s => s.Name == name).Distinct().ToList();
        if (matches.Count == 0 || (matches.Count == 1 && matches[0].IsShared))
        {
            return operation(expression, name);
        }

        var meant = matches.Count == 1 ? matches[0]
            : matches.FirstOrDefault(s => s.IsShared)
              ?? throw new ArgumentException($"The expression has several variables named '{name}'; pass the variable itself.", nameof(name));
        return Run(expression, new VariableExpression(meant), operation);
    }

    /// <summary>
    /// Runs <paramref name="operation"/> (which identifies the variable by name) for the symbol
    /// <paramref name="variable"/> of <paramref name="expression"/>. Without homonyms this is a plain call.
    /// </summary>
    public static Expression Run(Expression expression, VariableExpression variable, Func<Expression, string, Expression> operation)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(operation);
        if (Approximation.In(expression))
        {
            return Approximation.Through(expression, e => Run(e, variable, operation));
        }

        return Run([expression], variable, (e, name) => operation(e[0], name), static (result, restore, _) => restore(result));
    }

    /// <summary>
    /// Runs <paramref name="operation"/> for several expressions with the same variable, such as both factors of a product. All of
    /// them must be passed in <paramref name="expressions"/>: one that the operation captures instead keeps the original symbol,
    /// and the operation treats it as a constant. <paramref name="restore"/> gets the result and the functions that map its
    /// expressions and its texts back to the original symbols.
    /// </summary>
    public static T Run<T>(Expression[] expressions, VariableExpression variable, Func<Expression[], string, T> operation,
        Func<T, Func<Expression, Expression>, Func<string, string>, T> restore)
    {
        ArgumentNullException.ThrowIfNull(expressions);
        ArgumentNullException.ThrowIfNull(variable);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(restore);
        if (!Symbol.HasHomonyms && !Symbol.HasUnshared)
        {
            return SymbolScope.WithoutAmbient(() => operation(expressions, variable.Name));
        }

        var symbols = expressions.SelectMany(e => e.GetSymbols()).Distinct().ToList();
        if (!symbols.Contains(variable.Symbol))
        {
            symbols.Add(variable.Symbol);
        }
        // Isolate every fresh symbol (the algorithm would otherwise rebuild it as the shared symbol of its name)
        // and every symbol whose name is shared by another one.
        var isolate = symbols.Where(s => !s.IsShared || symbols.Count(t => t.Name == s.Name) > 1).ToList();
        if (isolate.Count == 0)
        {
            return SymbolScope.WithoutAmbient(() => operation(expressions, variable.Name));
        }

        var taken = new HashSet<string>(symbols.Select(s => s.Name).OfType<string>(), StringComparer.Ordinal);
        var forward = new Dictionary<Symbol, Expression>();
        var back = new Dictionary<Symbol, Expression>();
        var counters = new Dictionary<string, int>();
        foreach (var s in isolate)
        {
            string stem = s.Name ?? "u";
            string tempName;
            do
            {
                counters[stem] = counters.GetValueOrDefault(stem) + 1;
                tempName = $"{stem}_({counters[stem]})";
            } while (!taken.Add(tempName));
            var temp = Symbol.Named(tempName);
            forward[s] = new VariableExpression(temp);
            back[temp] = new VariableExpression(s);
        }
        string variableName = forward.TryGetValue(variable.Symbol, out var mapped) ? ((VariableExpression)mapped).Name : variable.Name;
        Expression[] isolated = [.. expressions.Select(e => e.ReplaceSymbols(forward))];
        var originals = back.ToDictionary(p => p.Key, p => ((VariableExpression)p.Value).Symbol);
        T Isolated() => Assumptions.WithStandIns(originals, () => SymbolScope.WithoutAmbient(() => operation(isolated, variableName)));
        Expression Original(Expression e) => e.ReplaceSymbols(back);
        string OriginalText(string text) => back.Aggregate(text, (t, pair) => t.Replace(pair.Key.Name!, pair.Value.ToString(), StringComparison.Ordinal));
        string OriginalLatex(string latex) => back.Aggregate(latex, (t, pair) => t
            .Replace(new VariableExpression(pair.Key).ToLatex(), pair.Value.ToLatex(), StringComparison.Ordinal)
            .Replace(pair.Key.Name!, pair.Value.ToLatex(), StringComparison.Ordinal));
        if (!Steps.IsRecording)
        {
            return restore(Isolated(), Original, OriginalText);
        }

        // the worked solution names the original symbols, also if the operation throws
        var recording = Steps.Record();
        try
        {
            return restore(Isolated(), Original, OriginalText);
        }
        finally
        {
            recording.Dispose();
            foreach (var step in recording.Steps)
            {
                Steps.Add(step with
                {
                    Description = OriginalText(step.Description),
                    Expression = step.Expression is null ? null : Original(step.Expression),
                    Rule = step.Rule is null ? null : OriginalText(step.Rule),
                    Latex = step.Latex is null ? null : OriginalLatex(step.Latex),
                });
            }
        }
    }
}
