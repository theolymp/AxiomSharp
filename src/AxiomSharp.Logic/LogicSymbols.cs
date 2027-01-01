using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Logic;

/// <summary>
/// A non-logical symbol of a first-order signature: a <see cref="Predicate"/>, a <see cref="FunctionSymbol"/> or a
/// <see cref="ConstantSymbol"/> with a fixed number of arguments (its arity). A symbol is identified by the object, not
/// by its name: two symbols called <c>P</c> are different symbols, and neither is the predicate written
/// <c>CreatePredicate("P", …)</c>. The name is used for output only.
/// </summary>
public abstract class LogicSymbol
{
    private static int _counter;

    private protected LogicSymbol(string prefix, string? name, int arity)
    {
        if (name is not null && (string.IsNullOrWhiteSpace(name) || name == "="))
        {
            throw new ArgumentException($"'{name}' cannot name a symbol (empty, or the reserved equality sign).", nameof(name));
        }

        Name = name ?? $"{prefix}{Interlocked.Increment(ref _counter)}";
        Arity = arity;
    }

    /// <summary>The name shown in formulas.</summary>
    public string Name { get; }

    /// <summary>The number of arguments $n$ of the symbol (0 for a constant).</summary>
    public int Arity { get; }

    /// <summary>The name of the symbol.</summary>
    public override string ToString() => Name;

    private protected static int Positive(int arity, string what)
        => arity >= 1 ? arity : throw new ArgumentOutOfRangeException(nameof(arity), arity, $"A {what} takes at least one argument.");

    private protected Expression[] Checked(Expression[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Length != Arity)
        {
            throw new ArgumentException($"{Name} takes {Arity} argument(s), but {arguments.Length} were given.", nameof(arguments));
        }

        foreach (var a in arguments)
        {
            ArgumentNullException.ThrowIfNull(a, nameof(arguments));
        }

        return [.. arguments];
    }
}

/// <summary>
/// A predicate symbol $P$ of arity $n \ge 1$; <c>P[x]</c> is the atom $P(x)$. Interpret it with
/// <see cref="Interpretation{T}.With(Predicate, Func{T, bool})"/>.
/// </summary>
public sealed class Predicate : LogicSymbol
{
    private Predicate(int arity, string? name) : base("P", name, Positive(arity, "predicate")) { }

    /// <summary>
    /// A new predicate symbol of the given arity; in <c>var P = Predicate.New();</c> the source generator takes the name
    /// from the declared variable.
    /// </summary>
    [CapturesName]
    public static Predicate New(int arity = 1, string? name = null) => new(arity, name);

    /// <summary>The atom $P(t_1, \dots, t_n)$.</summary>
    /// <exception cref="ArgumentException">The number of terms differs from the arity.</exception>
    public PredicateExpression this[params Expression[] arguments]
    {
        get
        {
            var terms = Checked(arguments);
            return terms.Length == 1
                ? new UnaryPredicateExpression(Name, terms[0]) { Symbol = this }
                : new NaryPredicateExpression(Name, terms) { Symbol = this };
        }
    }
}

/// <summary>A function symbol $f$ of arity $n \ge 1$; <c>f[x]</c> is the term $f(x)$.</summary>
public sealed class FunctionSymbol : LogicSymbol
{
    private FunctionSymbol(int arity, string? name) : base("f", name, Positive(arity, "function symbol")) { }

    /// <summary>
    /// A new function symbol of the given arity; in <c>var f = FunctionSymbol.New();</c> the name is taken from the
    /// declared variable.
    /// </summary>
    [CapturesName]
    public static FunctionSymbol New(int arity = 1, string? name = null) => new(arity, name);

    /// <summary>The term $f(t_1, \dots, t_n)$.</summary>
    /// <exception cref="ArgumentException">The number of terms differs from the arity.</exception>
    public FunctionTerm this[params Expression[] arguments] => new(Name, Checked(arguments)) { Symbol = this };
}

/// <summary>A constant symbol $c$: a term without arguments that is not a variable.</summary>
public sealed class ConstantSymbol : LogicSymbol
{
    private ConstantSymbol(string? name) : base("c", name, 0) => Term = new(Name, []) { Symbol = this };

    /// <summary>A new constant symbol; in <c>var c = ConstantSymbol.New();</c> the name is taken from the declared variable.</summary>
    [CapturesName]
    public static ConstantSymbol New(string? name = null) => new(name);

    /// <summary>The constant as a term.</summary>
    public FunctionTerm Term { get; }

    /// <summary>A constant symbol is used wherever a term is expected.</summary>
    public static implicit operator Expression(ConstantSymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.Term;
    }
}

internal static class SymbolSeparation
{
    /// <summary>
    /// Replaces symbol objects by names that are pairwise different, so that an algorithm working on names (resolution)
    /// never identifies two different symbols. A name used by a single symbol and by no name-only atom or term is kept.
    /// </summary>
    public static List<BooleanExpression> Separate(IReadOnlyList<BooleanExpression> formulas)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var symbols = new List<LogicSymbol>();
        foreach (var f in formulas)
        {
            Visit(f);
        }

        if (symbols.Count == 0)
        {
            return [.. formulas];
        }

        var all = new HashSet<string>(taken, StringComparer.Ordinal);
        all.UnionWith(symbols.Select(s => s.Name));
        foreach (var f in formulas)
        {
            all.UnionWith(PredicateLogic.Symbols(f));
        }

        var names = new Dictionary<LogicSymbol, string>();
        foreach (var s in symbols)
        {
            string name = s.Name;
            if (!taken.Add(name))
            {
                for (int i = 2; !all.Add(name = $"{s.Name}_{i}"); i++)
                {
                }

                taken.Add(name);
            }

            names[s] = name;
        }

        return [.. formulas.Select(Formula)];

        void Use(LogicSymbol? symbol, string name)
        {
            if (symbol is null)
            {
                taken.Add(name);
            }
            else if (!symbols.Contains(symbol))
            {
                symbols.Add(symbol);
            }
        }

        void Visit(BooleanExpression f)
        {
            switch (f)
            {
                case UnaryPredicateExpression u: Use(u.Symbol, u.PredicateName); VisitTerm(u.Argument); return;
                case NaryPredicateExpression n:
                    Use(n.Symbol, n.PredicateName);
                    foreach (var a in n.Arguments)
                    {
                        VisitTerm(a);
                    }

                    return;
                case BooleanVariable b: taken.Add(b.Name); return;
            }

            PredicateLogic.MapChildren(f, c => { Visit(c); return c; });
        }

        void VisitTerm(Expression t)
        {
            if (t is FunctionTerm ft)
            {
                Use(ft.Symbol, ft.Name);
            }

            foreach (var c in t.GetChildren())
            {
                VisitTerm(c);
            }
        }

        BooleanExpression Formula(BooleanExpression f) => f switch
        {
            UnaryPredicateExpression u => new UnaryPredicateExpression(u.Symbol is { } p ? names[p] : u.PredicateName, Rename(u.Argument)),
            NaryPredicateExpression n => new NaryPredicateExpression(n.Symbol is { } p ? names[p] : n.PredicateName, [.. n.Arguments.Select(Rename)]),
            _ => PredicateLogic.MapChildren(f, Formula),
        };

        Expression Rename(Expression t)
        {
            var children = t.GetChildren();
            var renamed = children.Select(Rename).ToList();
            if (t is FunctionTerm ft)
            {
                return new FunctionTerm(ft.Symbol is { } s ? names[s] : ft.Name, renamed);
            }

            return children.Zip(renamed).All(p => ReferenceEquals(p.First, p.Second)) ? t : t.WithChildren(renamed);
        }
    }
}
