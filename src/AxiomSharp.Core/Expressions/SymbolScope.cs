#nullable enable

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Factory for fresh symbols whose names are known: <c>scope.Variable(out var x)</c> creates a variable named
/// <c>x</c> (the name is taken from the C# declaration), a new symbol distinct from every other one.
/// </summary>
/// <remarks>
/// <code>
/// var scope = new SymbolScope();
/// scope.Variable(out var x);                  // name "x" from the declaration
/// scope.Variables(out var a, out var b);      // "a" and "b"
/// var v0 = scope.Variable("v_0");             // explicit name, parsed: v with subscript 0
/// scope.Vector(3, out var v);                 // declared kind: vector of dimension 3
/// var u = scope.Unnamed();                    // no name at all
/// </code>
/// Two scopes (or two calls) that use the same name create <b>different</b> symbols; see <see cref="Symbol"/>.
/// <para>
/// <b>Domains.</b> A variable can be given the set it ranges over: <c>scope.Variable(out var x, Domain.PositiveReals)</c>,
/// or with the short forms <c>scope.Positive(out var x)</c>, <c>scope.Integer(out var n)</c>, <c>scope.Count(out var k)</c>,
/// <c>scope.Length(out var l)</c> (non-negative by default, overridable). Without a domain a variable is
/// <see cref="Domain.Dynamic"/>; <c>new SymbolScope(Domain.Reals)</c> makes every scalar of the scope real by default and
/// <c>new SymbolScope(policy: DomainPolicy.Explicit)</c> rejects scalars without a domain.
/// </para>
/// <para>
/// <b>Ambient scopes.</b> <c>using var scope = SymbolScope.Begin();</c> makes the scope current for the rest of the
/// block (and the async calls it starts). Inside it <c>Var.New()</c> registers with the scope and takes its default domain,
/// and <c>Expression.Variable("x")</c> means "the x of this scope": it returns the variable of that name (looking
/// outwards through enclosing scopes) or declares it. A nested scope may declare a name again; the inner variable
/// <b>shadows</b> the outer one and both render apart (<c>x</c>, <c>x_(2)</c>).
/// </para>
/// <para>
/// <b>Declare or reuse.</b> Like a dictionary: <see cref="Variable(string, SymbolKind?)"/> declares and throws if the scope
/// already has that name, <see cref="GetOrAdd(string, Domain?)"/> reuses it, <see cref="TryGet"/> only looks it up.
/// </para>
/// </remarks>
public sealed class SymbolScope : IDisposable
{
    private static readonly AsyncLocal<SymbolScope?> Ambient = new();
    private static SymbolScope? _global;

    private readonly ConcurrentQueue<VariableExpression> _created = new();
    // Name -> variable of this scope; null marks a name given to several fresh variables (ambiguous).
    private readonly Dictionary<string, VariableExpression?> _byName = new(StringComparer.Ordinal);
    private bool _active;

    /// <summary>Creates a scope; scalars without an explicit domain get <paramref name="defaultDomain"/> (dynamic if <c>null</c>).</summary>
    /// <param name="defaultDomain">Default domain for scalar variables, or <c>null</c> for "dynamic".</param>
    /// <param name="policy">With <see cref="DomainPolicy.Explicit"/> a scalar without any domain is an error.</param>
    public SymbolScope(Domain? defaultDomain = null, DomainPolicy policy = DomainPolicy.Default)
    {
        DefaultDomain = defaultDomain;
        Policy = policy;
    }

    private SymbolScope(Domain? defaultDomain, DomainPolicy policy, SymbolScope? parent) : this(defaultDomain, policy)
        => Parent = parent;

    /// <summary>The scope that was current when this one was begun, or <c>null</c>.</summary>
    public SymbolScope? Parent { get; }

    /// <summary>
    /// The process-wide root scope, created on first use. It holds the variables asked for by name outside any local
    /// scope (<c>Expression.Variable("x")</c>: the same name gives the same variable everywhere in the process). It keeps
    /// nothing else: <c>Var.New()</c> outside a local scope is not recorded (so the root does not grow with every fresh
    /// variable), it has no default domain, and disposing it does nothing. Local scopes (<see cref="Begin"/>) do not
    /// see its variables, so what other code asked for by name never leaks into them.
    /// </summary>
    public static SymbolScope Global
        => _global ?? Interlocked.CompareExchange(ref _global, new SymbolScope(null, DomainPolicy.Default) { IsGlobal = true }, null) ?? _global!;

    /// <summary>True for <see cref="Global"/>.</summary>
    public bool IsGlobal { get; private init; }

    /// <summary>The ambient local scope of the current flow (see <see cref="Begin"/>), or <see cref="Global"/>: there is always a scope.</summary>
    public static SymbolScope Current => Ambient.Value ?? Global;

    // The ambient local scope, or null outside any.
    internal static SymbolScope? Local => Ambient.Value;

    /// <summary>
    /// Begins an ambient scope: <c>using var scope = SymbolScope.Begin(Domain.Reals);</c>. It is current until it is
    /// disposed; an enclosing scope becomes its <see cref="Parent"/> and lends it its default domain when none is given.
    /// </summary>
    /// <param name="defaultDomain">Default domain for scalars (inherited from the enclosing scope if <c>null</c>).</param>
    /// <param name="policy">With <see cref="DomainPolicy.Explicit"/> a scalar without any domain is an error.</param>
    public static SymbolScope Begin(Domain? defaultDomain = null, DomainPolicy policy = DomainPolicy.Default)
    {
        var parent = Ambient.Value;
        var scope = new SymbolScope(defaultDomain ?? parent?.DefaultDomain, policy, parent) { _active = true };
        Ambient.Value = scope;
        return scope;
    }

    /// <summary>Ends an ambient scope: its parent becomes current again. Does nothing for a scope created with <c>new</c>.</summary>
    public void Dispose()
    {
        if (!_active)
        {
            return;
        }

        _active = false;
        if (ReferenceEquals(Ambient.Value, this))
        {
            Ambient.Value = Parent;
        }
    }

    // Runs a name-based algorithm outside any ambient scope, so its internal Expression.Variable(name) calls
    // refer to the shared symbols it works with (see SymbolIsolation).
    internal static T WithoutAmbient<T>(Func<T> action)
    {
        var saved = Ambient.Value;
        if (saved is null)
        {
            return action();
        }

        Ambient.Value = null;
        try { return action(); }
        finally { Ambient.Value = saved; }
    }

    /// <summary>The domain scalars get when none is given, or <c>null</c> (dynamic).</summary>
    public Domain? DefaultDomain { get; }

    /// <summary>Whether a scalar without a domain is allowed.</summary>
    public DomainPolicy Policy { get; }

    internal Domain? Resolve(Domain? domain, SymbolKind? kind, string? name)
    {
        bool scalar = kind is null || kind.Equals(SymbolKind.Unknown) || kind.Equals(SymbolKind.Scalar);
        if (!scalar)
        {
            return domain;
        }

        domain ??= DefaultDomain;
        if (domain is null && Policy == DomainPolicy.Explicit)
        {
            throw new InvalidOperationException($"Variable '{name ?? "#"}' has no domain, but the scope requires explicit domains (DomainPolicy.Explicit).");
        }

        return domain;
    }

    /// <summary>All variables created by this scope, in creation order.</summary>
    public IReadOnlyList<VariableExpression> Created => [.. _created];

    /// <summary>
    /// The variable with that name in this scope or, if it has none, in the enclosing scopes; <c>null</c> if there is
    /// none. Throws if the nearest scope with that name holds several different variables of it.
    /// </summary>
    public VariableExpression? Find(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (IsGlobal)
        {
            return Symbol.TryGetNamed(name) is { } shared ? new VariableExpression(shared) : null;
        }

        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            lock (scope._byName)
            {
                if (!scope._byName.TryGetValue(name, out var hit))
                {
                    continue;
                }

                return hit ?? throw new InvalidOperationException(
                    $"The scope holds several different variables named '{name}'; use the variable object.");
            }
        }
        return null;
    }

    /// <summary>Looks a name up like <see cref="Find"/>: <c>if (scope.TryGet("x", out var x)) …</c>.</summary>
    public bool TryGet(string name, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out VariableExpression? variable)
        => (variable = Find(name)) is not null;

    /// <summary>
    /// The variable with that name (see <see cref="Find"/>), or a new one declared in this scope: the explicit form of
    /// "reuse". <c>Expression.Variable("x")</c> calls it on the ambient scope.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="domain">Domain of a newly declared variable (the scope default if <c>null</c>).</param>
    public VariableExpression GetOrAdd(string name, Domain? domain = null)
    {
        if (IsGlobal)
        {
            return new VariableExpression(Symbol.Named(name));
        }

        if (Find(name) is { } found)
        {
            return found;
        }

        lock (_byName)
        {
            if (_byName.TryGetValue(name, out var raced) && raced is not null)
            {
                return raced;
            }

            return Add(Symbol.Create(name, domain: Resolve(domain, null, name)), declare: true);
        }
    }

    /// <summary>
    /// A fresh variable with that name, for generated code (<c>var x = scope.Variable();</c> becomes this call): unlike
    /// <see cref="Variable(string, SymbolKind?)"/> it does not reject a name the scope already has, because a declaration in
    /// a loop runs repeatedly.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public VariableExpression Fresh(string name, Domain? domain = null)
        => Add(Symbol.Create(name, domain: Resolve(domain, null, name)));

    // declare: an explicit declaration by name, which must not repeat a name of this scope.
    internal VariableExpression Add(Symbol s, bool declare = false)
    {
        var v = new VariableExpression(s);
        if (IsGlobal)
        {
            return v;   // the root records only the shared by-name symbols
        }

        if (s.Name is { } name)
        {
            lock (_byName)
            {
                if (_byName.ContainsKey(name))
                {
                    if (declare)
                    {
                        throw new ArgumentException($"The scope already has a variable named '{name}'; use GetOrAdd(\"{name}\") to reuse it, or a nested scope (SymbolScope.Begin()) to shadow it.", nameof(s));
                    }

                    _byName[name] = null;
                }
                else
                {
                    _byName[name] = v;
                }
            }
        }
        _created.Enqueue(v);
        return v;
    }

    /// <summary>
    /// A variable named after the C# variable it is assigned to: <c>var x = scope.Variable();</c> is $x$ (name supplied
    /// by the AxiomSharp source generator, see <see cref="Var.New(Domain?)"/>; unnamed without it).
    /// </summary>
    public VariableExpression Variable() => Add(Symbol.Unnamed(domain: Resolve(null, null, null)));

    /// <summary>As <see cref="Variable()"/>, with a domain: <c>var n = scope.Variable(Domain.Naturals);</c>.</summary>
    /// <param name="domain">The set the variable ranges over.</param>
    public VariableExpression Variable(Domain domain) => Add(Symbol.Unnamed(domain: Resolve(domain, null, null)));

    /// <summary>Creates a variable with an explicit name (parsed into a structured symbol, see <see cref="Symbol"/>).</summary>
    /// <exception cref="ArgumentException">The scope already has a variable with that name (use <see cref="GetOrAdd"/>).</exception>
    public VariableExpression Variable(string name, SymbolKind? kind = null) => Add(Symbol.Create(name, kind: kind, domain: Resolve(null, kind, name)), declare: true);

    /// <summary>Creates a variable with an explicit name and domain: <c>scope.Variable("x", Domain.PositiveReals)</c>.</summary>
    public VariableExpression Variable(string name, Domain domain, SymbolKind? kind = null)
        => Add(Symbol.Create(name, kind: kind, domain: Resolve(domain, kind, name)), declare: true);

    /// <summary>Creates a variable with a name, accent, style and optional display names.</summary>
    public VariableExpression Variable(string name, Accent accent, SymbolStyle style = SymbolStyle.Italic,
        string? latex = null, string? mathMl = null, SymbolKind? kind = null)
        => Add(Symbol.Create(name, accent, style, latex, mathMl, kind, Resolve(null, kind, name)), declare: true);

    /// <summary>
    /// Creates a variable named after the C# variable it is assigned to: <c>scope.Variable(out var x)</c> is $x$.
    /// </summary>
    public VariableExpression Variable(out VariableExpression variable, Domain? domain = null, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, domain);

    /// <summary>
    /// Creates a real variable restricted by a predicate: <c>scope.Variable(out var z, v =&gt; v &gt; 100 &amp; v &lt; 200)</c>.
    /// The parameter is the symbolic variable, so the predicate is analysed, not run (see <see cref="Domain.Where(Func{VariableExpression, Condition})"/>).
    /// </summary>
    public VariableExpression Variable(out VariableExpression variable, Func<VariableExpression, Condition> where, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.Dynamic.Where(where));

    /// <summary>Creates a variable in the given domain restricted by a predicate: <c>scope.Variable(out var z, Domain.Integers, v =&gt; v &gt; 100 &amp; v &lt; 200)</c>.</summary>
    public VariableExpression Variable(out VariableExpression variable, Domain domain, Func<VariableExpression, Condition> where, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, domain.Where(where));

    /// <summary>Creates a real variable $x \in \mathbb{R}$.</summary>
    public VariableExpression Real(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.Reals);

    /// <summary>Creates a complex variable $z \in \mathbb{C}$ (explicitly, not dynamic).</summary>
    public VariableExpression Complex(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.Complexes);

    /// <summary>Creates a positive real variable $x \in \mathbb{R}^+$.</summary>
    public VariableExpression Positive(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.PositiveReals);

    /// <summary>Creates a non-negative real variable $x \ge 0$.</summary>
    public VariableExpression NonNegative(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.NonNegativeReals);

    /// <summary>Creates an integer variable $n \in \mathbb{Z}$.</summary>
    public VariableExpression Integer(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.Integers);

    /// <summary>Creates a natural-number variable $n \in \mathbb{N} = \{0, 1, 2, \dots\}$.</summary>
    public VariableExpression Natural(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.Naturals);

    /// <summary>Creates numbered variables $x_1, \dots, x_n$: <c>var queens = scope.Variables("q", 8, Domain.Between(1, 8));</c>.</summary>
    public VariableExpression[] Variables(string name, int count, Domain? domain = null)
        => [.. Enumerable.Range(1, count).Select(i => domain is null ? Variable($"{name}{i}") : Variable($"{name}{i}", domain))];

    /// <summary>Creates a yes-or-no variable $b \in \{0, 1\}$. It is a number in expressions (<c>50 * open</c>) and a condition
    /// with the logical operators: <c>!open | x &lt;= 5</c>, <c>open.Implies(x &lt;= 5)</c>, <c>open.IsTrue()</c>.</summary>
    public VariableExpression Binary(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.Binary);

    /// <summary>Creates a counting variable (number of things): $n \in \mathbb{N}$.</summary>
    public VariableExpression Count(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, null, Domain.Naturals);

    /// <summary>
    /// Creates a length: real and, by default, non-negative (a guard "lengths are non-negative", see <see cref="Guard"/>).
    /// <c>allowNegative: true</c> gives a signed quantity without the guard; the guard can also be removed later with
    /// <see cref="VariableExpression.WithoutDefaultGuards"/>.
    /// </summary>
    public VariableExpression Length(out VariableExpression variable, bool allowNegative = false, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
    {
        variable = Create(declaration, null, Domain.Reals);
        if (!allowNegative)
        {
            variable.Symbol.AddGuard(new Guard(variable >= 0, "lengths are non-negative", GuardStrength.Require, isDefault: true));
        }

        return variable;
    }

    /// <summary>Creates a probability: real, with the default guard $0 \le p \le 1$.</summary>
    public VariableExpression Probability(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
    {
        variable = Create(declaration, null, Domain.Reals);
        variable.Symbol.AddGuard(new Guard(variable.IsIn(0, 1), "probabilities lie in [0, 1]", GuardStrength.Require, isDefault: true));
        return variable;
    }

    /// <summary>Creates two variables named after the C# variables.</summary>
    public void Variables(out VariableExpression a, out VariableExpression b,
        [CallerArgumentExpression(nameof(a))] string? da = null, [CallerArgumentExpression(nameof(b))] string? db = null)
    {
        a = Create(da, null);
        b = Create(db, null);
    }

    /// <summary>Creates three variables named after the C# variables.</summary>
    public void Variables(out VariableExpression a, out VariableExpression b, out VariableExpression c,
        [CallerArgumentExpression(nameof(a))] string? da = null, [CallerArgumentExpression(nameof(b))] string? db = null,
        [CallerArgumentExpression(nameof(c))] string? dc = null)
    {
        a = Create(da, null);
        b = Create(db, null);
        c = Create(dc, null);
    }

    /// <summary>Creates four variables named after the C# variables.</summary>
    public void Variables(out VariableExpression a, out VariableExpression b, out VariableExpression c, out VariableExpression d,
        [CallerArgumentExpression(nameof(a))] string? da = null, [CallerArgumentExpression(nameof(b))] string? db = null,
        [CallerArgumentExpression(nameof(c))] string? dc = null, [CallerArgumentExpression(nameof(d))] string? dd = null)
    {
        a = Create(da, null);
        b = Create(db, null);
        c = Create(dc, null);
        d = Create(dd, null);
    }

    /// <summary>Creates several variables by name: <c>var (x, y) = scope.Variables("x", "y");</c></summary>
    public VariableSet Variables(params string[] names) => new([.. names.Select(n => Variable(n))]);

    /// <summary>Creates a variable without a name (rendered <c>#n</c>); the identity is the object.</summary>
    public VariableExpression Unnamed(SymbolKind? kind = null, Domain? domain = null) => Add(Symbol.Unnamed(kind, Resolve(domain, kind, null)));

    /// <summary>Creates a scalar variable named after the C# variable.</summary>
    public VariableExpression Scalar(out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, SymbolKind.Scalar);

    /// <summary>Creates a vector variable of the given dimension named after the C# variable.</summary>
    public VariableExpression Vector(int dimension, out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, SymbolKind.Vector(dimension));

    /// <summary>Creates a matrix variable of the given size named after the C# variable.</summary>
    public VariableExpression Matrix(int rows, int columns, out VariableExpression variable, [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        => variable = Create(declaration, SymbolKind.Matrix(rows, columns));

    /// <summary>
    /// A family of indexed symbols $a_{i}$, $a_{i,j}$: <c>var a = scope.Indexed("a"); a[1, 2]</c> is $a_{1,2}$.
    /// The same indices always give the same variable. Symbolic indices (<c>a[i]</c>) give an
    /// <see cref="IndexedExpression"/> that becomes the member once the indices are integers.
    /// </summary>
    /// <param name="name">Base name of the family.</param>
    /// <param name="kind">Kind of the members (scalar if <c>null</c>).</param>
    /// <param name="domain">Domain of the members (the scope's default if <c>null</c>).</param>
    public IndexedFamily Indexed(string name, SymbolKind? kind = null, Domain? domain = null) => new(this, name, kind, domain);

    /// <summary>
    /// A family named after the C# variable it is assigned to: <c>var a = scope.Indexed();</c> is the family $a$
    /// (name supplied by the AxiomSharp source generator, see <see cref="Var.New(Domain?)"/>).
    /// </summary>
    /// <exception cref="InvalidOperationException">The source generator is not active, so there is no name.</exception>
    public IndexedFamily Indexed()
        => throw new InvalidOperationException("scope.Indexed() takes its name from the declaration through the AxiomSharp source generator; enable it or pass the name: scope.Indexed(\"a\").");

    /// <summary>As <see cref="Indexed()"/>, with the domain of the members: <c>var a = scope.Indexed(Domain.Reals);</c>.</summary>
    /// <param name="domain">The set the members range over.</param>
    /// <exception cref="InvalidOperationException">The source generator is not active, so there is no name.</exception>
    public IndexedFamily Indexed(Domain domain) => Indexed();

    private VariableExpression Create(string? declaration, SymbolKind? kind, Domain? domain = null)
    {
        var name = IdentifierOf(declaration);
        domain = Resolve(domain, kind, name);
        return name is null ? Add(Symbol.Unnamed(kind, domain)) : Add(Symbol.Create(name, kind: kind, domain: domain));
    }

    // "out var x" / "out VariableExpression x" / "out x" -> x; anything else (discard, member access) -> null
    internal static string? IdentifierOf(string? declaration)
    {
        if (declaration is null)
        {
            return null;
        }

        var s = declaration.Trim();
        int space = s.LastIndexOf(' ');
        if (space >= 0)
        {
            s = s[(space + 1)..];
        }

        s = s.TrimStart('@');
        if (s.Length == 0 || s == "_" || !(char.IsLetter(s[0]) || s[0] == '_') || !s.All(c => char.IsLetterOrDigit(c) || c == '_'))
        {
            return null;
        }

        return s;
    }

    /// <summary>A family of indexed variables, see <see cref="SymbolScope.Indexed(string, SymbolKind?, Domain)"/>.</summary>
    public sealed class IndexedFamily
    {
        private static readonly ConditionalWeakTable<Symbol, Membership> Members = new();
        private sealed record Membership(IndexedFamily Family, ImmutableArray<Expression> Indices);

        private readonly SymbolScope _scope;
        private readonly ConcurrentDictionary<string, VariableExpression> _members = new();
        private readonly SymbolKind? _kind;
        private readonly Domain? _domain;

        internal IndexedFamily(SymbolScope scope, string name, SymbolKind? kind, Domain? domain)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            _scope = scope;
            Name = name;
            _kind = kind;
            _domain = domain;
        }

        /// <summary>Base name of the family.</summary>
        public string Name { get; }

        /// <summary>The member with the given indices: <c>a[1]</c> is $a_1$, <c>a[1, 2]</c> is $a_{1,2}$.</summary>
        public VariableExpression this[params ReadOnlySpan<int> indices]
        {
            get
            {
                var parts = new string[indices.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i] = indices[i].ToString();
                }

                return Member(parts);
            }
        }

        /// <summary>
        /// The member with the given indices: integer constants give the member variable (<c>a[2 + 1]</c> is
        /// <c>a[3]</c>), symbolic ones an <see cref="IndexedExpression"/>: <c>a[i]</c> is $a_i$ and becomes $a_3$
        /// when <c>i = 3</c> is substituted.
        /// </summary>
        public Expression this[params Expression[] indices] => Of(indices);

        internal Expression Of(IReadOnlyList<Expression> indices)
        {
            ArgumentNullException.ThrowIfNull(indices);
            if (indices.Count == 0)
            {
                throw new ArgumentException("At least one index is required.");
            }

            var parts = new string[indices.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                if (indices[i] is not ConstantExpression { Value: { IsInteger: true } k })
                {
                    return new IndexedExpression(this, [.. indices]);
                }

                parts[i] = k.Numerator.ToString();
            }
            return Member(parts);
        }

        private VariableExpression Member(string[] parts)
        {
            if (parts.Length == 0)
            {
                throw new ArgumentException("At least one index is required.");
            }

            return _members.GetOrAdd(string.Join(',', parts), _ =>
            {
                var member = _scope.Add(Symbol.FromParts(Name, parts, kind: _kind, domain: _scope.Resolve(_domain, _kind, Name)));
                Members.AddOrUpdate(member.Symbol, new Membership(this, [.. parts.Select(p => (Expression)new ConstantExpression(BigInteger.Parse(p)))]));
                return member;
            });
        }

        /// <summary>
        /// Whether <paramref name="variable"/> is a member of a family (<c>a[3]</c>), and which family and indices.
        /// </summary>
        public static bool TryGetMember(VariableExpression variable, [NotNullWhen(true)] out IndexedFamily? family, out ImmutableArray<Expression> indices)
        {
            ArgumentNullException.ThrowIfNull(variable);
            if (Members.TryGetValue(variable.Symbol, out var m)) { family = m.Family; indices = m.Indices; return true; }
            family = null; indices = default;
            return false;
        }
    }
}

/// <summary>Whether a scalar variable may be created without a domain.</summary>
public enum DomainPolicy
{
    /// <summary>A variable without domain is dynamic (no assumption, see <see cref="Domain.Dynamic"/>).</summary>
    Default,
    /// <summary>A scalar without a domain (and without a scope default) is an error.</summary>
    Explicit,
}
