using System.Collections.Concurrent;
#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

// Evaluation without dictionaries, substitution, compilation, LaTeX and step-by-step evaluation.
public abstract partial record Expression
{
    #region Structure

    /// <summary>
    /// The direct sub-expressions of this node (operands of an operator, argument of a function).
    /// Empty for constants, variables and node types that do not expose their structure.
    /// Module-specific node types can override <see cref="GetChildren"/> and <see cref="WithChildren"/>
    /// to take part in substitution, step-by-step evaluation and LaTeX output.
    /// </summary>
    /// <remarks>A method rather than a property, so it does not appear in the records' generated
    /// <c>ToString</c> and in structural comparisons.</remarks>
    public virtual IReadOnlyList<Expression> GetChildren() => this switch
    {
        _ when GetType() == typeof(AddExpression) || GetType() == typeof(SubtractExpression) ||
               GetType() == typeof(MultiplyExpression) || GetType() == typeof(DivideExpression) ||
               GetType() == typeof(PowerExpression) => [((BinaryExpression)this).Left, ((BinaryExpression)this).Right],
        NegateExpression n when GetType() == typeof(NegateExpression) => [n.Operand],
        FunctionExpression f when GetType() == typeof(FunctionExpression) => [f.Argument],
        _ => [],
    };

    /// <summary>Returns a node of the same kind with the given children (see <see cref="GetChildren"/>).</summary>
    public virtual Expression WithChildren(IReadOnlyList<Expression> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        if (children.Count != GetChildren().Count)
        {
            throw new ArgumentException($"Expected {GetChildren().Count} children, got {children.Count}.", nameof(children));
        }

        if (children.Count == 0)
        {
            return this;
        }

        var t = GetType();
        if (t == typeof(AddExpression))
        {
            return new AddExpression(children[0], children[1]);
        }

        if (t == typeof(SubtractExpression))
        {
            return new SubtractExpression(children[0], children[1]);
        }

        if (t == typeof(MultiplyExpression))
        {
            return new MultiplyExpression(children[0], children[1]);
        }

        if (t == typeof(DivideExpression))
        {
            return new DivideExpression(children[0], children[1]);
        }

        if (t == typeof(PowerExpression))
        {
            return new PowerExpression(children[0], children[1]);
        }

        if (t == typeof(NegateExpression))
        {
            return new NegateExpression(children[0]);
        }

        if (this is FunctionExpression f && t == typeof(FunctionExpression))
        {
            return new FunctionExpression(f.FunctionName, children[0]);
        }

        throw new NotSupportedException($"{t.Name} exposes children but does not override WithChildren.");
    }

    #endregion

    #region Evaluation without dictionaries

    /// <summary>
    /// Evaluates the expression with named values – no dictionary needed:
    /// <c>f.Evaluate(x.Is(2), ("y", 3), Var.Of(z))</c>. Without arguments, evaluates a constant expression.
    /// </summary>
    /// <example><code>
    /// var x = Expression.Variable("x");
    /// var y = Expression.Variable("y");
    /// var f = x * x + y;
    /// var value = f.Evaluate(x.Is(2), ("y", 3));   // 7
    /// </code></example>
    public Rational Evaluate(params ReadOnlySpan<Binding> bindings) => Evaluate(EvaluationContext.Of(bindings));

    /// <summary>Evaluates with named values and a given accuracy (decimal digits) for irrational results.</summary>
    public Rational Evaluate(int digits, params ReadOnlySpan<Binding> bindings)
        => Evaluate(EvaluationContext.Of(bindings).WithDigits(digits));

    /// <summary>Evaluates to a <see cref="double"/> (computed exactly or to the default accuracy, then rounded once).</summary>
    public double EvaluateDouble(params ReadOnlySpan<Binding> bindings) => BallEvaluator.EvaluateDouble(this, EvaluationContext.Of(bindings));

    /// <summary>
    /// Binds this variable to a value: <c>f.Evaluate(x.Is(2))</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">This expression is not a <see cref="VariableExpression"/>.</exception>
    public Binding Is(Rational value) => this is VariableExpression v
        ? Binding.Checked(v, value)
        : throw new InvalidOperationException($"Only variables can be bound, not '{ToString("G", null)}'.");

    /// <summary>Creates several variables at once: <c>var (x, y) = Expression.Variables("x", "y");</c></summary>
    public static VariableSet Variables(params string[] names) => new([.. names.Select(Variable)]);

    #endregion

    #region Substitution

    /// <summary>Replaces every occurrence of the variable <paramref name="name"/> by <paramref name="replacement"/>.</summary>
    public virtual Expression Substitute(string name, Expression replacement)
    {
        // The homonym check walks the whole tree, so it runs once at the top of a substitution, not at every level.
        bool outermost = !s_inSubstitute;
        if (outermost && Symbol.HasHomonyms)
        {
            _ = SymbolNamed(name);   // throws if the name is ambiguous
        }

        if (this is VariableExpression v)
        {
            return v.Name == name ? replacement : this;
        }

        bool builtIn = IsBuiltInOperator(this);
        if (!builtIn && !GetVariables().Contains(name))
        {
            return this;
        }

        s_inSubstitute = true;
        try
        {
            return builtIn ? Rebuild(this, name, replacement) : SubstituteChildren(name, replacement);
        }
        finally
        {
            if (outermost)
            {
                s_inSubstitute = false;
            }
        }
    }

    private static bool IsBuiltInOperator(Expression node)
    {
        var type = node.GetType();
        return type == typeof(AddExpression) || type == typeof(SubtractExpression) || type == typeof(MultiplyExpression)
            || type == typeof(DivideExpression) || type == typeof(PowerExpression)
            || type == typeof(NegateExpression) || type == typeof(FunctionExpression);
    }

    // The built-in operator nodes depend on a variable exactly when a child does: they are rebuilt from their
    // substituted children directly, without first collecting the variables of the whole subtree. This recursion
    // runs once per level of the tree, so it is kept small: deep trees must fit on a 1 MB thread stack.
    private static Expression Rebuild(Expression node, string name, Expression replacement)
    {
        if (!IsBuiltInOperator(node))
        {
            return node.Substitute(name, replacement);
        }

        if (node is BinaryExpression binary)
        {
            var left = Rebuild(binary.Left, name, replacement);
            var right = Rebuild(binary.Right, name, replacement);
            return ReferenceEquals(left, binary.Left) && ReferenceEquals(right, binary.Right) ? node : NewBinary(node, left, right);
        }

        var child = node is NegateExpression negate ? negate.Operand : ((FunctionExpression)node).Argument;
        var result = Rebuild(child, name, replacement);
        return ReferenceEquals(result, child) ? node : NewUnary(node, result);
    }

    private static Expression NewBinary(Expression node, Expression left, Expression right) => node switch
    {
        AddExpression => new AddExpression(left, right),
        SubtractExpression => new SubtractExpression(left, right),
        MultiplyExpression => new MultiplyExpression(left, right),
        DivideExpression => new DivideExpression(left, right),
        _ => new PowerExpression(left, right),
    };

    private static Expression NewUnary(Expression node, Expression child) => node is FunctionExpression function
        ? new FunctionExpression(function.FunctionName, child)
        : new NegateExpression(child);

    private Expression SubstituteChildren(string name, Expression replacement)
    {
        var children = GetChildren();
        if (children.Count == 0)
        {
            throw new NotSupportedException(
                $"{GetType().Name} depends on '{name}' but does not expose its structure (override GetChildren/WithChildren or Substitute).");
        }

        var replaced = new Expression[children.Count];
        bool changed = false;
        for (int i = 0; i < children.Count; i++)
        {
            replaced[i] = children[i].Substitute(name, replacement);
            changed |= !ReferenceEquals(replaced[i], children[i]);
        }

        return changed ? WithChildren(replaced) : this;
    }

    [ThreadStatic]
    private static bool s_inSubstitute;

    /// <summary>Replaces a variable by another expression: <c>f.Substitute(x, y + 1)</c>.</summary>
    public Expression Substitute(Expression variable, Expression replacement)
    {
        var symbol = Binding.SymbolOf(variable);
        // Without homonyms a name identifies the symbol, and node types with their own Substitute(string) take part.
        if (!Symbol.HasHomonyms)
        {
            return Substitute(symbol.ToString(), replacement);
        }

        return SubstituteSymbol(symbol, replacement);
    }

    private Expression SubstituteSymbol(Symbol symbol, Expression replacement)
    {
        if (this is VariableExpression v)
        {
            return v.Symbol == symbol ? replacement : this;
        }

        var children = GetChildren();
        if (children.Count == 0)
        {
            return this;
        }

        var replaced = new Expression[children.Count];
        bool changed = false;
        for (int i = 0; i < children.Count; i++)
        {
            replaced[i] = children[i].SubstituteSymbol(symbol, replacement);
            changed |= !ReferenceEquals(replaced[i], children[i]);
        }
        return changed ? WithChildren(replaced) : this;
    }

    /// <summary>Replaces symbols (by identity) by expressions, simultaneously; node types without exposed structure are left unchanged.</summary>
    public Expression ReplaceSymbols(IReadOnlyDictionary<Symbol, Expression> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (this is VariableExpression v)
        {
            return map.TryGetValue(v.Symbol, out var r) ? r : this;
        }

        if (IsChainOperator(this))
        {
            var spine = new Stack<BinaryExpression>();
            Expression bottom = this;
            while (IsChainOperator(bottom))
            {
                spine.Push((BinaryExpression)bottom);
                bottom = ((BinaryExpression)bottom).Left;
            }

            var result = bottom.ReplaceSymbols(map);
            while (spine.TryPop(out var node))
            {
                var right = node.Right.ReplaceSymbols(map);
                result = ReferenceEquals(result, node.Left) && ReferenceEquals(right, node.Right) ? node : NewBinary(node, result, right);
            }

            return result;
        }

        var children = GetChildren();
        if (children.Count == 0)
        {
            return this;
        }

        var replaced = new Expression[children.Count];
        bool changed = false;
        for (int i = 0; i < children.Count; i++)
        {
            replaced[i] = children[i].ReplaceSymbols(map);
            changed |= !ReferenceEquals(replaced[i], children[i]);
        }
        return changed ? WithChildren(replaced) : this;
    }

    /// <summary>The distinct symbols of this expression (identity, not names), in order of first occurrence; opaque node types contribute none.</summary>
    public IReadOnlyList<Symbol> GetSymbols()
    {
        var seen = new List<Symbol>();
        // Shared sub-expressions are visited once, so a tree that reuses nodes is walked in linear time.
        var visited = new HashSet<Expression>(ReferenceEqualityComparer.Instance);
        // An explicit stack (children pushed last first) gives the depth-first order without recursion.
        var pending = new Stack<Expression>();
        pending.Push(this);
        while (pending.TryPop(out var e))
        {
            if (e is VariableExpression v)
            {
                if (!seen.Contains(v.Symbol))
                {
                    seen.Add(v.Symbol);
                }

                continue;
            }

            if (!visited.Add(e))
            {
                continue;
            }

            var children = e.GetChildren();
            for (int i = children.Count - 1; i >= 0; i--)
            {
                pending.Push(children[i]);
            }
        }

        return seen;
    }

    /// <summary>
    /// Resolves a name against the symbols of this expression: the symbol with that name, or <c>null</c> if there is none.
    /// </summary>
    /// <exception cref="AmbiguousSymbolException">Two different symbols of this expression have that name.</exception>
    public Symbol? SymbolNamed(string name)
    {
        Symbol? found = null;
        foreach (var s in GetSymbols())
        {
            if (s.Name != name)
            {
                continue;
            }

            if (found is not null)
            {
                throw new AmbiguousSymbolException(name);
            }

            found = s;
        }
        return found;
    }

    /// <summary>Replaces variables by constants: <c>f.Substitute(x.Is(2))</c> (partial evaluation).</summary>
    public Expression Substitute(params ReadOnlySpan<Binding> bindings)
    {
        var result = this;
        foreach (var b in bindings)
        {
            var value = new ConstantExpression(b.Value);
            // the binding knows its variable: where the name fits several, the variable itself decides
            result = b.Symbol is { } symbol && Symbol.HasHomonyms && result.GetSymbols().Count(s => s.ToString() == b.Name) > 1
                ? SymbolIsolation.Distinct<Expression>([result], [new VariableExpression(symbol)], (e, v) => e[0].Substitute(v[0].Name, value),
                    static (r, back) => back(r))
                : result.Substitute(b.Name, value);
        }

        return result;
    }

    #endregion

    #region Compilation

    /// <summary>
    /// Compiles the expression into a function of the given variables in this order, so it can be called
    /// positionally without names or dictionaries: <c>var f = expr.Compile(x, y); f.Invoke(2, 3)</c>.
    /// Free variables that are not parameters must be supplied through an overload with a context.
    /// It computes with exact fractions, which is much slower than a fixed number type: where rounded results are enough,
    /// use <c>Compile&lt;double&gt;</c> (see <see cref="Compile{T}(Expression[])"/>).
    /// </summary>
    public CompiledExpression Compile(params Expression[] parameters)
        => new(this, parameters.Select(Binding.NameOf).ToImmutableArray(), null, parameters.Select(Binding.SymbolOf).ToImmutableArray());

    /// <summary>
    /// Compiles with named parameters and a context for accuracy, functions and further constants. It computes with exact
    /// fractions; <see cref="Compile{T}(EvaluationContext, Expression[])"/> is the much faster rounded form.
    /// </summary>
    public CompiledExpression Compile(EvaluationContext context, params string[] parameters) => new(this, [.. parameters], context);

    /// <summary>
    /// Compiles with typed parameters and a context: <c>f.Compile(context, x, y)</c>. It computes with exact fractions;
    /// <see cref="Compile{T}(EvaluationContext, Expression[])"/> is the much faster rounded form.
    /// </summary>
    public CompiledExpression Compile(EvaluationContext context, params VariableList parameters) =>
        new(this, [.. parameters.Names], context, [.. parameters.Symbols]);

    /// <summary>
    /// Compiles into a fast function of the type <typeparamref name="T"/>: <c>var f = expr.Compile&lt;double&gt;(x);</c>.
    /// Constants are rounded once; all further arithmetic is that of <typeparamref name="T"/>, so results are rounded
    /// values and special cases give infinities or NaN. Exact results come from <see cref="Compile(Expression[])"/>.
    /// </summary>
    /// <typeparam name="T"><see cref="double"/>, <see cref="float"/>, <see cref="Half"/> or <see cref="decimal"/>.</typeparam>
    public CompiledFunction<T> Compile<T>(params Expression[] parameters)
        where T : INumber<T>
        => CompiledFunction.Create<T>([this], parameters);

    /// <summary>The same with a context for further constants and functions.</summary>
    public CompiledFunction<T> Compile<T>(EvaluationContext context, params Expression[] parameters)
        where T : INumber<T>
        => CompiledFunction.Create<T>([this], parameters, context);

    /// <summary>
    /// The same with rewrites that may change rounding and edge cases: <c>expr.Compile&lt;double&gt;(NumericCompileOptions.Fast, x)</c>.
    /// </summary>
    public CompiledFunction<T> Compile<T>(NumericCompileOptions options, params Expression[] parameters)
        where T : INumber<T>
        => CompiledFunction.Create<T>([this], parameters, null, options);

    #endregion

    #region LaTeX and worked evaluation

    /// <summary>LaTeX representation, e.g. <c>\frac{x + 1}{2}</c> (see <see cref="LatexFormatter"/>).</summary>
    /// <example><code>
    /// var x = Expression.Variable("x");
    /// var tex = Expression.Sqrt(x + 1).ToLatex();   // \sqrt{x + 1}
    /// </code></example>
    public string ToLatex() => LatexFormatter.Format(this);

    /// <summary>Format-neutral formula tree of the expression (the same formula as <see cref="ToLatex"/>).</summary>
    public Notation.MathNode ToMathNode() => LatexFormatter.ToMathNode(this);

    /// <summary>Typst math form, e.g. <c>frac(x + 1, 2)</c> (the content between <c>$ … $</c>).</summary>
    public string ToTypst() => ToMathNode().ToTypst();

    /// <summary>Presentation MathML: a complete <c>&lt;math&gt;</c> element.</summary>
    /// <param name="display">True for a display (block) formula.</param>
    public string ToMathMl(bool display = false) => ToMathNode().ToMathMl(display);

    /// <summary>
    /// Evaluates the expression step by step: first the variables are substituted, then one operation is
    /// carried out per step (innermost first, left to right). Also records into an active
    /// <see cref="Steps"/> recording.
    /// </summary>
    public Solution<Rational> EvaluateStepwise(params ReadOnlySpan<Binding> bindings)
        => EvaluateStepwise(EvaluationContext.Of(bindings));

    /// <summary>Step-by-step evaluation in a given context (see <see cref="EvaluateStepwise(ReadOnlySpan{Binding})"/>).</summary>
    public Solution<Rational> EvaluateStepwise(IReadOnlyDictionary<string, Rational> variables)
    {
        var context = EvaluationContext.For(variables);
        var derivation = new Derivation();
        void Record(DerivationStep step)
        {
            derivation.Add(step);
            Steps.Add(step);
        }

        Record(new DerivationStep("Expression", this));

        var current = this;
        // Values are looked up by symbol first (x.Is(4) binds that very x), then by name.
        var free = GetSymbols().ToList();
        if (free.Count > 0)
        {
            bool Lookup(Symbol symbol, out Rational value)
                => context.TryGetSymbol(symbol, out value) || (symbol.Name is { } n && context.TryGetValue(n, out value));
            var missing = free.Where(sym => !Lookup(sym, out _)).Select(sym => sym.ToString()).ToList();
            if (missing.Count > 0)
            {
                throw new ArgumentException($"No value for variable(s) {string.Join(", ", missing)}.");
            }

            var values = new Dictionary<Symbol, Expression>();
            foreach (var sym in free)
            {
                Lookup(sym, out var value);
                values[sym] = new ConstantExpression(value);
            }
            current = current.ReplaceSymbols(values);
            var text = string.Join(", ", free.Select(sym => (Name: sym.ToString(), Value: values[sym]))
                .OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => $"{p.Name} = {p.Value}"));
            Record(new DerivationStep($"Substitute {text}", current));
        }

        bool approximate = false;
        while (current is not ConstantExpression)
        {
            var (next, reduced, value, isApprox) = ReduceInnermost(current, context);
            approximate |= isApprox;
            current = next;
            Record(new DerivationStep($"Compute {reduced.ToLatex()} = {LatexFormatter.Format(value)}", current,
                IsApproximate: approximate));
        }

        return new Solution<Rational>(((ConstantExpression)current).Value, derivation);
    }

    // Finds the leftmost innermost node whose children are all constants, evaluates it and returns the new tree.
    private static (Expression Result, Expression Reduced, Rational Value, bool Approximate) ReduceInnermost(Expression e, EvaluationContext context)
    {
        var children = e.GetChildren();
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is ConstantExpression)
            {
                continue;
            }

            var (child, reduced, value, approx) = ReduceInnermost(children[i], context);
            var copy = children.ToArray();
            copy[i] = child;
            return (e.WithChildren(copy), reduced, value, approx);
        }

        var result = e.Evaluate(context);
        bool approximate = e is FunctionExpression || (e is PowerExpression { Right: ConstantExpression { Value.IsInteger: false } });
        approximate &= !result.Denominator.IsOne && result.Denominator.GetBitLength() > 64 && result.Denominator.IsPowerOfTwo;
        return (new ConstantExpression(result), e, result, approximate);
    }

    #endregion
}

/// <summary>A fixed list of variables that can be deconstructed: <c>var (x, y, z) = Expression.Variables("x", "y", "z");</c></summary>
public sealed class VariableSet(IReadOnlyList<VariableExpression> variables) : IReadOnlyList<VariableExpression>
{
    /// <inheritdoc/>
    public VariableExpression this[int index] => variables[index];

    /// <inheritdoc/>
    public int Count => variables.Count;

    /// <inheritdoc/>
    public IEnumerator<VariableExpression> GetEnumerator() => variables.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

#pragma warning disable CS1591
    public void Deconstruct(out VariableExpression a, out VariableExpression b) { Check(2); a = variables[0]; b = variables[1]; }
    public void Deconstruct(out VariableExpression a, out VariableExpression b, out VariableExpression c) { Check(3); a = variables[0]; b = variables[1]; c = variables[2]; }
    public void Deconstruct(out VariableExpression a, out VariableExpression b, out VariableExpression c, out VariableExpression d) { Check(4); a = variables[0]; b = variables[1]; c = variables[2]; d = variables[3]; }
    public void Deconstruct(out VariableExpression a, out VariableExpression b, out VariableExpression c, out VariableExpression d, out VariableExpression e) { Check(5); a = variables[0]; b = variables[1]; c = variables[2]; d = variables[3]; e = variables[4]; }
#pragma warning restore CS1591

    private void Check(int n)
    {
        if (variables.Count != n)
        {
            throw new InvalidOperationException($"Cannot deconstruct {variables.Count} variables into {n}.");
        }
    }
}

/// <summary>
/// An expression compiled into a positional function of its parameters (no name lookups at call time).
/// </summary>
/// <remarks>
/// <code>
/// var (x, y) = Expression.Variables("x", "y");
/// var f = (x * x + y).Compile(x, y);
/// Rational a = f.Invoke(2, 3);          // 7
/// Func&lt;Rational, Rational, Rational&gt; g = f.ToFunc2();
/// </code>
/// Core node types are compiled to closures; other node types are evaluated through their
/// <see cref="Expression.Evaluate(IReadOnlyDictionary{string, Rational})"/> with the bound parameters.
/// </remarks>
public sealed class CompiledExpression
{
    private readonly Func<Rational[], Rational> _body;
    private readonly EvaluationContext _context;

    private readonly Dictionary<Symbol, int>? _symbolIndex;

    // subexpressions that occur more than once; each is evaluated once per argument array (null: nothing is shared)
    private readonly Sharing? _sharing;
    private readonly bool _cacheFunctions;

    internal CompiledExpression(Expression expression, ImmutableArray<string> parameters, EvaluationContext? context,
        ImmutableArray<Symbol> parameterSymbols = default)
        : this(expression, parameters, context, parameterSymbols, null)
    {
    }

    private CompiledExpression(Expression expression, ImmutableArray<string> parameters, EvaluationContext? context,
        ImmutableArray<Symbol> parameterSymbols, Sharing? sharing, bool cacheFunctions = false)
    {
        _cacheFunctions = cacheFunctions;
        Expression = expression;
        Parameters = parameters;
        if (parameterSymbols.IsDefault && Symbol.HasUnshared)
        {
            // a parameter name means the only variable of that name, or the shared one
            var occurring = expression.GetSymbols();
            parameterSymbols = [.. parameters.Select(n => SymbolIsolation.Meant(occurring, n).Symbol)];
        }

        if (!parameterSymbols.IsDefault)
        {
            _symbolIndex = [];
            for (int i = 0; i < parameterSymbols.Length; i++)
            {
                _symbolIndex[parameterSymbols[i]] = i;
            }
        }
        _context = context ?? EvaluationContext.Empty;
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int pi = 0; pi < parameters.Length; pi++)
        {
            index[parameters[pi]] = pi;   // homonyms: the symbol index decides
        }

        var unbound = expression.GetVariables().Where(v => !index.ContainsKey(v) && !_context.TryGetValue(v, out _)).ToList();
        if (_symbolIndex is not null && Symbol.HasHomonyms)
        {
            unbound = expression.GetSymbols().Where(s => !_symbolIndex.ContainsKey(s) && !_context.TryGetValue(s.ToString(), out _)).Select(s => s.ToString()).ToList();
        }

        if (unbound.Count > 0)
        {
            throw new ArgumentException($"Variable(s) {string.Join(", ", unbound)} are neither parameters nor bound in the context.");
        }

        _sharing = sharing ?? Sharing.Of([expression], _context);
        _body = Build(expression, index);
    }

    /// <summary>
    /// Compiles an expression that remembers the values of its built-in functions by argument, for callers that evaluate it
    /// on a grid, where the same arguments (the sine of a coordinate, the exponential of the time) come back many times.
    /// </summary>
    internal static CompiledExpression CompileCached(Expression expression, params string[] parameters)
        => new(expression, [.. parameters], null, default, null, cacheFunctions: true);

    /// <summary>
    /// Compiles several expressions over the same parameters so that a subexpression common to them is evaluated only once
    /// when they are called through <see cref="InvokeShared"/> with the same argument array.
    /// </summary>
    internal static CompiledExpression[] CompileGroup(IReadOnlyList<Expression> expressions, EvaluationContext context,
        params string[] parameters)
    {
        var sharing = Sharing.Of(expressions, context);
        return [.. expressions.Select(e => new CompiledExpression(e, [.. parameters], context, default, sharing))];
    }

    /// <summary>
    /// <see cref="Invoke"/> without copying the arguments; values of shared subexpressions are remembered for this array, so
    /// the caller must not change it afterwards.
    /// </summary>
    internal Rational InvokeShared(Rational[] arguments) => _body(arguments);

    /// <summary>The compiled expression.</summary>
    public Expression Expression { get; }

    /// <summary>Parameter names in call order.</summary>
    public ImmutableArray<string> Parameters { get; }

    /// <summary>Evaluates with positional arguments (one per parameter, in order).</summary>
    public Rational Invoke(params ReadOnlySpan<Rational> arguments)
    {
        if (arguments.Length != Parameters.Length)
        {
            throw new ArgumentException($"Expected {Parameters.Length} argument(s) ({string.Join(", ", Parameters)}), got {arguments.Length}.");
        }

        return _body(arguments.ToArray());
    }

    /// <summary>As a delegate of one variable.</summary>
    public Func<Rational, Rational> ToFunc1() { Require(1); return a => _body([a]); }

    /// <summary>As a delegate of two variables.</summary>
    public Func<Rational, Rational, Rational> ToFunc2() { Require(2); return (a, b) => _body([a, b]); }

    /// <summary>As a delegate of three variables.</summary>
    public Func<Rational, Rational, Rational, Rational> ToFunc3() { Require(3); return (a, b, c) => _body([a, b, c]); }

    private void Require(int n)
    {
        if (Parameters.Length != n)
        {
            throw new InvalidOperationException($"The function has {Parameters.Length} parameter(s), not {n}.");
        }
    }

    // The left spine of +, -, *, / becomes one loop, so neither compiling nor calling a long sum recurses per term.
    private Func<Rational[], Rational> BuildChain(BinaryExpression root, Dictionary<string, int> index)
    {
        var spine = new List<BinaryExpression>();
        Expression node = root;
        while (node.GetType() is var type && (type == typeof(AddExpression) || type == typeof(SubtractExpression)
            || type == typeof(MultiplyExpression) || type == typeof(DivideExpression))
            && (ReferenceEquals(node, root) || _sharing?.Shared.Contains(node) != true))
        {
            spine.Add((BinaryExpression)node);
            node = ((BinaryExpression)node).Left;
        }

        var first = Build(node, index);
        var steps = new (Type Operator, Func<Rational[], Rational> Right)[spine.Count];
        for (int i = 0; i < steps.Length; i++)
        {
            var binary = spine[spine.Count - 1 - i];
            steps[i] = (binary.GetType(), Build(binary.Right, index));
        }

        return a =>
        {
            var value = first(a);
            foreach (var (op, right) in steps)
            {
                var r = right(a);
                if (op == typeof(AddExpression))
                {
                    value += r;
                }
                else if (op == typeof(SubtractExpression))
                {
                    value -= r;
                }
                else if (op == typeof(MultiplyExpression))
                {
                    value *= r;
                }
                else
                {
                    if (r.IsZero)
                    {
                        throw new DivideByZeroException();
                    }

                    value /= r;
                }
            }

            return value;
        };
    }

    private Func<Rational[], Rational> Build(Expression e, Dictionary<string, int> index)
    {
        if (_sharing is null || !_sharing.Shared.Contains(e))
        {
            return BuildNode(e, index);
        }

        if (!_sharing.Built.TryGetValue(e, out var once))
        {
            _sharing.Built[e] = once = Remember(BuildNode(e, index));
        }

        return once;
    }

    // Values by argument, up to a bound that keeps the memory of a long run small.
    private static Func<Rational[], Rational> Cached(Func<Rational, Rational> function, Func<Rational[], Rational> argument)
    {
        const int Capacity = 4096;
        var values = new ConcurrentDictionary<Rational, Rational>();
        int count = 0;
        return a =>
        {
            var x = argument(a);
            if (values.TryGetValue(x, out var known))
            {
                return known;
            }

            var value = function(x);
            if (Volatile.Read(ref count) < Capacity && values.TryAdd(x, value))
            {
                Interlocked.Increment(ref count);
            }

            return value;
        };
    }

    private sealed record Memo(Rational[] Arguments, Rational Value);

    // The last value together with the argument array it belongs to (one reference, so concurrent calls cannot mix them up).
    private static Func<Rational[], Rational> Remember(Func<Rational[], Rational> body)
    {
        Memo? memo = null;
        return a =>
        {
            var last = Volatile.Read(ref memo);
            if (last is not null && ReferenceEquals(last.Arguments, a))
            {
                return last.Value;
            }

            var value = body(a);
            Volatile.Write(ref memo, new Memo(a, value));
            return value;
        };
    }

    private sealed class Sharing(HashSet<Expression> shared)
    {
        public HashSet<Expression> Shared { get; } = shared;

        public Dictionary<Expression, Func<Rational[], Rational>> Built { get; } = [];

        // Repeated subexpressions, found without recursion. Nothing is shared when a node may not be a pure function of its
        // operands: a function of the caller or a node type that is evaluated by name.
        public static Sharing? Of(IReadOnlyList<Expression> expressions, EvaluationContext context)
        {
            var seen = new HashSet<Expression>();
            var repeated = new HashSet<Expression>();
            var open = new Stack<Expression>(expressions);
            while (open.TryPop(out var e))
            {
                if (e is ConstantExpression or VariableExpression)
                {
                    continue;
                }

                if (!seen.Add(e))
                {
                    repeated.Add(e);
                    continue;
                }

                var t = e.GetType();
                if (t == typeof(AddExpression) || t == typeof(SubtractExpression) || t == typeof(MultiplyExpression)
                    || t == typeof(DivideExpression) || t == typeof(PowerExpression))
                {
                    open.Push(((BinaryExpression)e).Right);
                    open.Push(((BinaryExpression)e).Left);
                }
                else if (t == typeof(NegateExpression))
                {
                    open.Push(((NegateExpression)e).Operand);
                }
                else if (t == typeof(FunctionExpression) && context.IsBuiltIn(((FunctionExpression)e).FunctionName)
                    && !EvaluationContext.IsLambert(((FunctionExpression)e).FunctionName))
                {
                    open.Push(((FunctionExpression)e).Argument);
                }
                else
                {
                    return null;
                }
            }

            return repeated.Count == 0 ? null : new Sharing(repeated);
        }
    }

    private Func<Rational[], Rational> BuildNode(Expression e, Dictionary<string, int> index)
    {
        var ctx = _context;
        switch (e)
        {
            case ConstantExpression c: { var v = c.Value; return _ => v; }
            case VariableExpression v when _symbolIndex is not null && _symbolIndex.TryGetValue(v.Symbol, out var si): return a => a[si];
            case VariableExpression v when (_symbolIndex is null || !Symbol.HasHomonyms) && index.TryGetValue(v.Name, out var i): return a => a[i];
            case VariableExpression v: { var value = ctx[v.Name]; return _ => value; }
        }

        var t = e.GetType();
        if (t == typeof(AddExpression) || t == typeof(SubtractExpression) || t == typeof(MultiplyExpression) || t == typeof(DivideExpression))
        {
            return BuildChain((BinaryExpression)e, index);
        }
        if (t == typeof(NegateExpression))
        {
            var o = Build(((NegateExpression)e).Operand, index);
            return a => -o(a);
        }
        if (t == typeof(PowerExpression))
        {
            var p = (PowerExpression)e;
            var b = Build(p.Left, index);
            if (p.Right is ConstantExpression { Value.IsInteger: true } k && k.Value.Numerator >= int.MinValue && k.Value.Numerator <= int.MaxValue)
            {
                int n = (int)k.Value.Numerator;
                return a => Rational.Pow(b(a), n);
            }
            var x = Build(p.Right, index);
            int digits = ctx.Digits;
            return a => RationalMath.Pow(b(a), x(a), digits);
        }
        if (t == typeof(FunctionExpression) && !EvaluationContext.IsLambert(((FunctionExpression)e).FunctionName))
        {
            var f = (FunctionExpression)e;
            var arg = Build(f.Argument, index);
            var name = f.FunctionName;
            return _cacheFunctions && ctx.IsBuiltIn(name)
                ? Cached(x => ctx.CallFunction(name, x), arg)
                : a => ctx.CallFunction(name, arg(a));
        }

        // Unknown node type: evaluate through the normal API with the parameters bound by name.
        var names = index.OrderBy(p => p.Value).Select(p => p.Key).ToArray();
        return a =>
        {
            var c = ctx;
            for (int i = 0; i < names.Length; i++)
            {
                c = c.With(names[i], a[i]);
            }

            return e.Evaluate(c);
        };
    }
}
