#nullable enable

using System.Collections;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Everything an evaluation needs besides the expression: variable values, the accuracy for
/// irrational results, and user-defined functions.
/// </summary>
/// <remarks>
/// <para>
/// The context <b>is</b> an <see cref="IReadOnlyDictionary{TKey, TValue}"/> of variable values, so it can be
/// passed to every existing <c>Evaluate(IReadOnlyDictionary&lt;string, Rational&gt;)</c> implementation;
/// built-in nodes (powers, functions) detect it and use its <see cref="Digits"/> and <see cref="Functions"/>.
/// </para>
/// <para>Contexts are immutable; the <c>With…</c> methods return modified copies.</para>
/// <code>
/// var ctx = EvaluationContext.Of(x.Is(2), ("y", 3)).WithDigits(50);
/// Rational v = f.Evaluate(ctx);
/// </code>
/// </remarks>
public sealed class EvaluationContext : IReadOnlyDictionary<string, Rational>
{
    private readonly ImmutableDictionary<string, Rational> _values;
    private readonly ImmutableDictionary<Symbol, Rational> _symbolValues;

    /// <summary>A context without variables and with default accuracy.</summary>
    public static EvaluationContext Empty { get; } = new(ImmutableDictionary<string, Rational>.Empty, ImmutableDictionary<Symbol, Rational>.Empty,
        RationalMath.DefaultDigits, ImmutableDictionary<string, Func<Rational, EvaluationContext, Rational>>.Empty);

    private readonly ImmutableDictionary<(string Name, Type Type), object> _numeric;

    private EvaluationContext(ImmutableDictionary<string, Rational> values, ImmutableDictionary<Symbol, Rational> symbolValues, int digits,
        ImmutableDictionary<string, Func<Rational, EvaluationContext, Rational>> functions,
        ImmutableDictionary<(string Name, Type Type), object>? numeric = null)
    {
        _numeric = numeric ?? ImmutableDictionary<(string, Type), object>.Empty;
        _values = values;
        _symbolValues = symbolValues;
        Digits = digits;
        Functions = functions;
    }

    /// <summary>
    /// Accuracy in decimal digits for results that are not rational (roots, $\pi$, $e^x$, $\sin x$, …):
    /// <c>Evaluate</c> returns a value within $10^{-\text{Digits}}$ of the true one, also through a whole expression: every step
    /// carries a bound of its error, and more working digits are used until the bound is small enough
    /// (<see cref="AccuracyException"/> if it cannot be). Rational results are exact.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A registered function without a Lipschitz constant and node types of other modules are compared at two accuracies: that
    /// is a check, not a proof.
    /// </para>
    /// <para>
    /// <c>Compile</c>, <c>EvaluateStepwise</c>, quantities with units and complex values do not give this guarantee: they compute
    /// each step with the accuracy of the context (or of the number type) and errors can grow from step to step.
    /// </para>
    /// </remarks>
    public int Digits { get; }

    /// <summary>User-defined unary functions by name (take precedence over <see cref="FunctionRegistry"/>).</summary>
    public ImmutableDictionary<string, Func<Rational, EvaluationContext, Rational>> Functions { get; }

    /// <summary>Creates a context from bindings, e.g. <c>EvaluationContext.Of(x.Is(2), ("y", 3), Var.Of(z))</c>.</summary>
    public static EvaluationContext Of(params ReadOnlySpan<Binding> bindings) => Empty.With(bindings);

    /// <summary>Creates a context from an existing dictionary of values.</summary>
    public static EvaluationContext From(IReadOnlyDictionary<string, Rational> variables)
        => variables as EvaluationContext
           ?? new EvaluationContext(ImmutableDictionary.CreateRange(variables), Empty._symbolValues, RationalMath.DefaultDigits, Empty.Functions);

    /// <summary>
    /// The context to use for an evaluation that received <paramref name="variables"/>: the context itself
    /// if it is one, otherwise a default-accuracy context over the dictionary.
    /// </summary>
    public static EvaluationContext For(IReadOnlyDictionary<string, Rational> variables)
        => variables as EvaluationContext ?? From(variables);

    /// <summary>Returns a copy with additional or replaced bindings.</summary>
    public EvaluationContext With(params ReadOnlySpan<Binding> bindings)
    {
        if (bindings.IsEmpty)
        {
            return this;
        }

        var builder = _values.ToBuilder();
        var symbols = _symbolValues.ToBuilder();
        foreach (var b in bindings)
        {
            if (b.Symbol is { } sym)
            {
                symbols[sym] = b.Value;
                if (sym.IsShared)
                {
                    builder[b.Name] = b.Value;   // the shared symbol of a name is what name-based code means
                }
            }
            else
            {
                builder[b.Name] = b.Value;
            }
        }
        return new EvaluationContext(builder.ToImmutable(), symbols.ToImmutable(), Digits, Functions, _numeric);
    }

    /// <summary>Returns a copy with a value bound to a symbol (identity, not name).</summary>
    public EvaluationContext With(Symbol symbol, Rational value) => new(_values, _symbolValues.SetItem(symbol, value), Digits, Functions);

    /// <summary>Looks up the value bound to this exact symbol (see <see cref="Binding.Symbol"/>).</summary>
    public bool TryGetSymbol(Symbol symbol, out Rational value) => _symbolValues.TryGetValue(symbol, out value);

    /// <summary>Returns a copy with one more binding.</summary>
    public EvaluationContext With(string name, Rational value) => new(_values.SetItem(name, value), _symbolValues, Digits, Functions);

    /// <summary>Returns a copy without the given variable.</summary>
    public EvaluationContext Without(string name) => new(_values.Remove(name), _symbolValues, Digits, Functions);

    /// <summary>Returns a copy with a different accuracy for irrational results.</summary>
    public EvaluationContext WithDigits(int digits)
    {
        if (digits < 1 || digits > RationalMath.MaxDigits)
        {
            throw new ArgumentOutOfRangeException(nameof(digits));
        }

        return new EvaluationContext(_values, _symbolValues, digits, Functions, _numeric);
    }

    /// <summary>Returns a copy with a user-defined function, usable as <c>Expression.Function(name, x)</c>.</summary>
    public EvaluationContext WithFunction(string name, Func<Rational, Rational> function)
        => WithFunction(name, (x, _) => function(x));

    /// <summary>
    /// Returns a copy with a user-defined function and a Lipschitz constant $L$: $|f(a) - f(b)| \le L\,|a - b|$ for all arguments
    /// that occur. With it an inexact argument still has a proved error bound.
    /// </summary>
    /// <remarks>The function must return values within $10^{-d}$ of the true ones for the context accuracy $d$.</remarks>
    public EvaluationContext WithFunction(string name, Func<Rational, Rational> function, Rational lipschitz)
    {
        ArgumentNullException.ThrowIfNull(function);
        Func<Rational, EvaluationContext, Rational> bounded = (x, _) => function(x);
        LipschitzConstants.Set(bounded, lipschitz);
        return WithFunction(name, bounded);
    }

    // The Lipschitz constant of the function that a name stands for here.
    internal Rational? LipschitzOf(string name)
        => Functions.TryGetValue(name, out var function) || FunctionRegistry.TryGet(name, out function) ? LipschitzConstants.Get(function) : null;

    // The accuracy of the working digits of a refinement, which may pass the public limit.
    internal EvaluationContext WithWorkingDigits(int digits) => new(_values, _symbolValues, digits, Functions, _numeric);

    /// <summary>Returns a copy with a user-defined function that can use the context (e.g. its accuracy).</summary>
    public EvaluationContext WithFunction(string name, Func<Rational, EvaluationContext, Rational> function)
        => new(_values, _symbolValues, Digits, Functions.SetItem(name.ToLowerInvariant(), function),
            _numeric.RemoveRange(_numeric.Keys.Where(k => k.Name == name.ToLowerInvariant())));

    /// <summary>
    /// Returns a copy with the floating-point version of a function for <c>Compile&lt;T&gt;</c>. Call it after
    /// <see cref="WithFunction(string, Func{Rational, Rational})"/>, which removes it.
    /// </summary>
    public EvaluationContext WithNumericFunction<T>(string name, Func<T, T> function, NumericBlockFunction<T>? block = null)
        where T : INumber<T>
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(function);
        return new(_values, _symbolValues, Digits, Functions,
            _numeric.SetItem((name.ToLowerInvariant(), typeof(T)), new NumericKernel<T>(function, block)));
    }

    // the context's version, else the registered one unless the context replaces the function
    internal NumericKernel<T>? FindNumeric<T>(string key)
        where T : INumber<T>
        => _numeric.TryGetValue((key, typeof(T)), out var kernel) ? (NumericKernel<T>)kernel
            : Functions.ContainsKey(key) ? null
            : FunctionRegistry.FindNumeric<T>(key);

    /// <summary>Evaluates a unary function by name: context functions first, then the <see cref="FunctionRegistry"/>.</summary>
    public Rational CallFunction(string name, Rational argument)
    {
        var key = name.ToLowerInvariant();
        if (Functions.TryGetValue(key, out var f))
        {
            return f(argument, this);
        }

        if (FunctionRegistry.TryGet(key, out var g))
        {
            return g(argument, this);
        }

        if (Expression.IsFractionalPolyLog(key, out var fraction))
        {
            return RationalMath.PolyLog(fraction, argument, Digits);
        }

        if (Expression.IsPolyLog(key, out var order))
        {
            return RationalMath.PolyLog(order, argument, Digits);
        }

        // without AxiomSharp.AdvancedFunctions: ζ at the integers, as the special values of the polylogarithm need it
        if (key == "zeta" && argument.IsInteger && argument >= 2 && argument <= 1000)
        {
            return RationalMath.Round(RationalMath.ZetaInteger((int)argument.Numerator, Digits + 5), Digits);
        }

        if (KnownFunctions.Package(key) is { } package)
        {
            throw new NotSupportedException(
                $"Function '{name}' is not known: it is computed by the package {package}. Reference it in your project.");
        }

        if (name.EndsWith('\'') || name.StartsWith("d/d", StringComparison.Ordinal))
        {
            throw new NotSupportedException($"'{name}' stands for a derivative without a rule and cannot be evaluated.");
        }

        throw new NotSupportedException(
            $"Function '{name}' is not known. Register it with FunctionRegistry.Register or EvaluationContext.WithFunction.");
    }

    internal static bool IsLambert(string name) => name is "lambertw" or "lambertwm";

    // The Lambert W functions lose half the digits at -1/e, and an argument next to 0 needs relative accuracy.
    internal Rational LambertArgument(Expression argument)
    {
        int digits = Math.Min(RationalMath.MaxDigits, 2 * Digits + 15);
        int limit = Math.Max(digits, Math.Min(RationalMath.MaxDigits, 8 * digits + 500));
        var value = argument.Evaluate(WithDigits(digits));
        while (digits < limit && argument is not (ConstantExpression or VariableExpression)
               && Rational.Abs(value) < new Rational(1, System.Numerics.BigInteger.Pow(10, digits - Digits - 5)))
        {
            digits = Math.Min(limit, 2 * digits);
            value = argument.Evaluate(WithDigits(digits));
        }

        return value;
    }

    /// <summary>True if the name stands for the built-in function (replaced neither here nor in the registry).</summary>
    internal bool IsBuiltIn(string name)
    {
        var key = name.ToLowerInvariant();
        return !Functions.ContainsKey(key) && FunctionRegistry.IsBuiltIn(key);
    }

    /// <summary>Returns true if a function with this name can be evaluated in this context.</summary>
    public bool HasFunction(string name)
        => Functions.ContainsKey(name.ToLowerInvariant()) || FunctionRegistry.Contains(name);

    #region IReadOnlyDictionary

    /// <inheritdoc/>
    public Rational this[string key] => TryGetValue(key, out var v) ? v
        : throw new KeyNotFoundException($"Variable '{key}' has no value in this evaluation context.");

    /// <inheritdoc/>
    public IEnumerable<string> Keys => _values.Keys;

    /// <inheritdoc/>
    public IEnumerable<Rational> Values => _values.Values;

    /// <inheritdoc/>
    public int Count => _values.Count;

    /// <inheritdoc/>
    public bool ContainsKey(string key) => _values.ContainsKey(key);

    /// <summary>Looks up a variable; the symbol <c>π</c> resolves to $\pi$ at the context's accuracy unless bound explicitly.</summary>
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out Rational value)
    {
        if (_values.TryGetValue(key, out value))
        {
            return true;
        }

        if (key == "π") { value = RationalMath.Pi(Digits); return true; }
        value = default;
        return false;
    }

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<string, Rational>> GetEnumerator() => _values.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    #endregion

    /// <inheritdoc/>
    public override string ToString()
        => $"{{{string.Join(", ", _values.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key} = {kv.Value}"))}}} ({Digits} digits)";
}

/// <summary>
/// Global table of the unary functions that <see cref="FunctionExpression"/> can evaluate.
/// Modules register their special functions here (for example the Gamma function).
/// </summary>
/// <remarks>
/// Built in: <c>sqrt, cbrt, abs, sign, floor, ceil, exp, ln/log, log10, lg, log2, ld, sin, cos, tan, cot,
/// sec, csc, arcsin/asin, arccos/acos, arctan/atan, arccot, sinh, cosh, tanh, coth, sech, csch,
/// arsinh/asinh, arcosh/acosh, artanh/atanh, asec, acsc, arcoth, arsech, arcsch, round, frac</c>, and the constants <c>pi</c> and <c>e</c> (argument ignored).
/// Names are case-insensitive. Results are exact where the value is rational, otherwise accurate to
/// <see cref="EvaluationContext.Digits"/>.
/// </remarks>
public static class FunctionRegistry
{
    private static ImmutableDictionary<(string Name, Type Type), object> _numeric = ImmutableDictionary<(string, Type), object>.Empty;

    private static readonly Lock Gate = new();
    private static readonly FrozenDictionary<string, Func<Rational, EvaluationContext, Rational>> BuiltInFunctions =
        BuiltIns().ToFrozenDictionary();
    private static FrozenDictionary<string, Func<Rational, EvaluationContext, Rational>> _functions = BuiltInFunctions;

    /// <summary>Registers (or replaces) a function, e.g. <c>FunctionRegistry.Register("gamma", (x, ctx) =&gt; …)</c>.</summary>
    public static void Register(string name, Func<Rational, EvaluationContext, Rational> function)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(function);
        lock (Gate)
        {
            var copy = new Dictionary<string, Func<Rational, EvaluationContext, Rational>>(_functions) { [name.ToLowerInvariant()] = function };
            _functions = copy.ToFrozenDictionary();
            _snapshot = new object();
            DropNumeric(name.ToLowerInvariant());
        }
    }

    private static readonly FrozenDictionary<(string Name, int Arguments), Func<IReadOnlyList<Rational>, EvaluationContext, Rational>> BuiltInSeveral =
        new Dictionary<(string, int), Func<IReadOnlyList<Rational>, EvaluationContext, Rational>>
        {
            [("min", 2)] = (x, _) => x[0] <= x[1] ? x[0] : x[1],
            [("max", 2)] = (x, _) => x[0] >= x[1] ? x[0] : x[1],
            [("atan2", 2)] = (x, c) => RationalMath.Atan2(x[0], x[1], c.Digits),
        }.ToFrozenDictionary();
    private static FrozenDictionary<(string Name, int Arguments), Func<IReadOnlyList<Rational>, EvaluationContext, Rational>> _several = BuiltInSeveral;

    /// <summary>
    /// Registers a function with a Lipschitz constant $L$: $|f(a) - f(b)| \le L\,|a - b|$ for all arguments that occur. With it
    /// an inexact argument still has a proved error bound; without it the value counts as checked, not proved.
    /// </summary>
    public static void Register(string name, Func<Rational, EvaluationContext, Rational> function, Rational lipschitz)
    {
        ArgumentNullException.ThrowIfNull(function);
        Func<Rational, EvaluationContext, Rational> bounded = (x, context) => function(x, context);
        LipschitzConstants.Set(bounded, lipschitz);
        Register(name, bounded);
    }

    /// <summary>
    /// Registers (or replaces) a function of <paramref name="arguments"/> arguments (two or more), used by
    /// <see cref="MultiArgFunctionExpression"/>.
    /// </summary>
    public static void Register(string name, int arguments, Func<IReadOnlyList<Rational>, EvaluationContext, Rational> function)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(function);
        ArgumentOutOfRangeException.ThrowIfLessThan(arguments, 2);
        lock (Gate)
        {
            var copy = new Dictionary<(string, int), Func<IReadOnlyList<Rational>, EvaluationContext, Rational>>(_several)
            {
                [(name.ToLowerInvariant(), arguments)] = function
            };
            _several = copy.ToFrozenDictionary();
            _snapshot = new object();
        }
    }

    /// <summary>Looks up a function of several arguments by (case-insensitive) name and number of arguments.</summary>
    public static bool TryGet(string name, int arguments, [MaybeNullWhen(false)] out Func<IReadOnlyList<Rational>, EvaluationContext, Rational> function)
    {
        var key = (name.ToLowerInvariant(), arguments);
        return _several.TryGetValue(key, out function) || (Modules.Value && _several.TryGetValue(key, out function));
    }

    /// <summary>
    /// Registers the floating-point version of a function, used by <c>Compile&lt;T&gt;</c>: <paramref name="function"/> for
    /// single calls and optionally <paramref name="block"/> for <c>InvokeBlock</c> (input and result of equal length).
    /// Register the exact version with <see cref="Register"/> first: registering it again removes the floating-point one.
    /// </summary>
    public static void RegisterNumeric<T>(string name, Func<T, T> function, NumericBlockFunction<T>? block = null)
        where T : INumber<T>
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(function);
        _ = Modules.Value;  // a module loaded later must not replace what is registered here
        SetNumeric(name.ToLowerInvariant(), new NumericKernel<T>(function, block));
    }

    // Also for the modules themselves, which register while they are being loaded.
    internal static void SetNumeric<T>(string key, NumericKernel<T> kernel)
        where T : INumber<T>
    {
        lock (Gate)
        {
            _numeric = _numeric.SetItem((key, typeof(T)), kernel);
        }
    }

    internal static NumericKernel<T>? FindNumeric<T>(string key)
        where T : INumber<T>
    {
        _ = Modules.Value;
        return _numeric.TryGetValue((key, typeof(T)), out var kernel) ? (NumericKernel<T>)kernel : null;
    }

    private static void DropNumeric(string key)
        => _numeric = _numeric.RemoveRange(_numeric.Keys.Where(k => k.Name == key));

    /// <summary>Looks up a function by (case-insensitive) name.</summary>
    public static bool TryGet(string name, [MaybeNullWhen(false)] out Func<Rational, EvaluationContext, Rational> function)
    {
        var key = name.ToLowerInvariant();
        return _functions.TryGetValue(key, out function) || (Modules.Value && _functions.TryGetValue(key, out function));
    }

    /// <summary>Identity of the current registry contents: changes whenever a function is registered (for caches of evaluated values).</summary>
    internal static object Snapshot => _snapshot;

    private static object _snapshot = new();

    internal static bool IsBuiltIn(string key)
        => BuiltInFunctions.TryGetValue(key, out var builtIn) && _functions.TryGetValue(key, out var current) && builtIn == current;

    /// <summary>Returns true if a function with this name is registered.</summary>
    public static bool Contains(string name) => TryGet(name, out _);

    /// <summary>Names of all registered functions.</summary>
    public static IEnumerable<string> Names => Modules.Value ? _functions.Keys : [];

    // The runtime runs a referenced module only when one of its types is used, but an expression can name a special function
    // without that. The modules that register functions are therefore asked for by name before a function counts as unknown.
    private static readonly Lazy<bool> Modules = new(LoadModules);

    private static bool LoadModules()
    {
        var before = _functions;
        var severalBefore = _several;
        // literal names, so that trimming keeps the types
        Run(Type.GetType("AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration, AxiomSharp.AdvancedFunctions", throwOnError: false));
        Run(Type.GetType("AxiomSharp.Calculus.Transforms, AxiomSharp.Calculus", throwOnError: false));

        // a function that the user registered earlier stays, a built-in gives way to a module; the lock is not held above because the modules register on their own
        lock (Gate)
        {
            var merged = new Dictionary<string, Func<Rational, EvaluationContext, Rational>>(_functions);
            foreach (var (name, function) in before)
            {
                if (!BuiltInFunctions.TryGetValue(name, out var builtIn) || builtIn != function)
                {
                    // where a module replaced it, the module's floating-point version goes with the module's function
                    if (!merged.TryGetValue(name, out var fromModule) || fromModule != function)
                    {
                        DropNumeric(name);
                    }

                    merged[name] = function;
                }
            }

            var mergedSeveral = new Dictionary<(string, int), Func<IReadOnlyList<Rational>, EvaluationContext, Rational>>(_several);
            foreach (var (key, function) in severalBefore)
            {
                if (!BuiltInSeveral.TryGetValue(key, out var builtIn) || builtIn != function)
                {
                    mergedSeveral[key] = function;
                }
            }

            _functions = merged.ToFrozenDictionary();
            _several = mergedSeveral.ToFrozenDictionary();
            _snapshot = new object();
        }

        return true;

        static void Run(Type? type)
        {
            if (type is not null)
            {
                RuntimeHelpers.RunModuleConstructor(type.Module.ModuleHandle);
            }
        }
    }

    private static Rational Factorial(Rational x)
    {
        if (!x.IsInteger || x < 0 || x > 100_000)
        {
            throw new ArgumentException("factorial needs an integer from 0 to 100000 (reference AxiomSharp.AdvancedFunctions for other arguments)");
        }

        var product = System.Numerics.BigInteger.One;
        for (int i = 2; i <= (int)x.Numerator; i++)
        {
            product *= i;
        }

        return new Rational(product);
    }

    private static Dictionary<string, Func<Rational, EvaluationContext, Rational>> BuiltIns()
    {
        static Rational Inv(Rational v, string name) => v.IsZero ? throw new DivideByZeroException($"{name} is undefined here.") : v.Reciprocal();

        var f = new Dictionary<string, Func<Rational, EvaluationContext, Rational>>
        {
            ["sqrt"] = (x, c) => RationalMath.Sqrt(x, c.Digits),
            // integers only; AxiomSharp.AdvancedFunctions replaces it by the gamma function
            ["factorial"] = (x, _) => Factorial(x),
            ["cbrt"] = (x, c) => RationalMath.Root(x, 3, c.Digits),
            ["abs"] = (x, _) => Rational.Abs(x),
            ["sign"] = (x, _) => x.Numerator.Sign,
            ["kronecker"] = (x, _) => x.IsZero ? Rational.One : Rational.Zero,
            ["sgn"] = (x, _) => x.Numerator.Sign,
            ["floor"] = (x, _) => Rational.Floor(x),
            ["ceil"] = (x, _) => Rational.Ceiling(x),
            ["exp"] = (x, c) => RationalMath.Exp(x, c.Digits),
            ["ln"] = (x, c) => RationalMath.Ln(x, c.Digits),
            ["log"] = (x, c) => RationalMath.Ln(x, c.Digits),
            ["log10"] = (x, c) => RationalMath.Log(x, 10, c.Digits),
            ["lg"] = (x, c) => RationalMath.Log(x, 10, c.Digits),
            ["log2"] = (x, c) => RationalMath.Log(x, 2, c.Digits),
            ["ld"] = (x, c) => RationalMath.Log(x, 2, c.Digits),
            ["lb"] = (x, c) => RationalMath.Log(x, 2, c.Digits),
            ["sin"] = (x, c) => RationalMath.Sin(x, c.Digits),
            ["cos"] = (x, c) => RationalMath.Cos(x, c.Digits),
            ["tan"] = (x, c) => RationalMath.Tan(x, c.Digits),
            ["cot"] = (x, c) => RationalMath.Reciprocal(RationalMath.Tan, x, c.Digits, "cot", poleAtZero: true),
            ["sec"] = (x, c) => RationalMath.Reciprocal(RationalMath.Cos, x, c.Digits, "sec", poleAtZero: false),
            ["csc"] = (x, c) => RationalMath.Reciprocal(RationalMath.Sin, x, c.Digits, "csc", poleAtZero: true),
            ["arcsin"] = (x, c) => RationalMath.Asin(x, c.Digits),
            ["arccos"] = (x, c) => RationalMath.Acos(x, c.Digits),
            ["arctan"] = (x, c) => RationalMath.Atan(x, c.Digits),
            ["arccot"] = (x, c) => x.IsZero ? RationalMath.Pi(c.Digits) / 2 : RationalMath.Atan(x.Reciprocal(), c.Digits) + (x.IsNegative ? RationalMath.Pi(c.Digits) : 0),
            ["sinh"] = (x, c) => RationalMath.Sinh(x, c.Digits),
            ["cosh"] = (x, c) => RationalMath.Cosh(x, c.Digits),
            ["tanh"] = (x, c) => RationalMath.Tanh(x, c.Digits),
            ["coth"] = (x, c) => RationalMath.Reciprocal(RationalMath.Tanh, x, c.Digits, "coth", poleAtZero: true),
            ["sech"] = (x, c) => RationalMath.Reciprocal(RationalMath.Cosh, x, c.Digits, "sech", poleAtZero: false),
            ["csch"] = (x, c) => RationalMath.Reciprocal(RationalMath.Sinh, x, c.Digits, "csch", poleAtZero: true),
            ["lambertw"] = (x, c) => RationalMath.LambertW(x, c.Digits),
            ["lambertwm"] = (x, c) => RationalMath.LambertWm1(x, c.Digits),
            // area functions: arsinh x = ln(x + √(x²+1)), arcosh x = ln(x + √(x²-1)), artanh x = ½ ln((1+x)/(1-x))
            // odd: for large negative x the sum x + sqrt(x² + 1) would cancel
            ["arsinh"] = (x, c) => x < -16 ? -RationalMath.Ln(-x + RationalMath.Sqrt(x * x + 1, c.Digits + 10), c.Digits)
                : RationalMath.Ln(x + RationalMath.Sqrt(x * x + 1, c.Digits + 10), c.Digits),
            ["arcosh"] = (x, c) => x < 1 ? throw new ArgumentOutOfRangeException(nameof(x), "arcosh requires x ≥ 1.")
                : RationalMath.Ln(x + RationalMath.Sqrt(x * x - 1, c.Digits + 10), c.Digits),
            ["artanh"] = (x, c) => Rational.Abs(x) >= 1 ? throw new ArgumentOutOfRangeException(nameof(x), "artanh requires |x| < 1.")
                : RationalMath.Ln((1 + x) / (1 - x), c.Digits + 2) / 2,
            // the other inverse functions through the reciprocal
            ["asec"] = (x, c) => RationalMath.Acos(Inv(x, "asec"), c.Digits),
            ["acsc"] = (x, c) => RationalMath.Asin(Inv(x, "acsc"), c.Digits),
            ["arcoth"] = (x, c) => Rational.Abs(x) <= 1 ? throw new ArgumentOutOfRangeException(nameof(x), "arcoth requires |x| > 1.")
                : RationalMath.Ln((x + 1) / (x - 1), c.Digits + 2) / 2,
            ["arsech"] = (x, c) => x <= 0 || x > 1 ? throw new ArgumentOutOfRangeException(nameof(x), "arsech requires 0 < x ≤ 1.")
                : RationalMath.Ln((1 + RationalMath.Sqrt(1 - x * x, Math.Min(RationalMath.MaxDigits, c.Digits + 10))) / x, c.Digits),
            // arcsch is odd; for |x| the two terms of the logarithm are both positive, so nothing cancels
            ["arcsch"] = (x, c) =>
            {
                var y = Rational.Abs(Inv(x, "arcsch"));
                var value = RationalMath.Ln(y + RationalMath.Sqrt(y * y + 1, Math.Min(RationalMath.MaxDigits, c.Digits + 10)), c.Digits);
                return x.IsNegative ? -value : value;
            },
            ["round"] = (x, _) => Rational.Round(x),
            ["frac"] = (x, _) => x - Rational.Floor(x),
            ["pi"] = (_, c) => RationalMath.Pi(c.Digits),
            ["e"] = (_, c) => RationalMath.E(c.Digits),
        };
        f["asin"] = f["arcsin"]; f["acos"] = f["arccos"]; f["atan"] = f["arctan"]; f["acot"] = f["arccot"];
        f["asinh"] = f["arsinh"]; f["acosh"] = f["arcosh"]; f["atanh"] = f["artanh"];
        f["arsinh"] = f["arsinh"]; f["arcsinh"] = f["arsinh"]; f["arccosh"] = f["arcosh"]; f["arctanh"] = f["artanh"];
        f["ceiling"] = f["ceil"];
        f["arcsec"] = f["asec"]; f["arccsc"] = f["acsc"]; f["signum"] = f["sign"];
        f["acoth"] = f["arccoth"] = f["arcoth"]; f["asech"] = f["arcsech"] = f["arsech"]; f["acsch"] = f["arccsch"] = f["arcsch"];
        return f;
    }
}

// Lipschitz constants of registered functions, by delegate.
internal static class LipschitzConstants
{
    private static readonly ConditionalWeakTable<Delegate, StrongBox<Rational>> Table = [];

    public static void Set(Delegate function, Rational constant)
    {
        if (constant.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(constant), "A Lipschitz constant is not negative.");
        }

        Table.AddOrUpdate(function, new StrongBox<Rational>(constant));
    }

    public static Rational? Get(Delegate function) => Table.TryGetValue(function, out var box) ? box.Value : null;
}
