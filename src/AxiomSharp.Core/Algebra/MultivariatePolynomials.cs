using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// A monomial $x^\alpha = x_1^{\alpha_1} \cdots x_n^{\alpha_n}$, stored as its exponent vector $\alpha \in \mathbb{N}^n$.
/// </summary>
public sealed class Monomial : IEquatable<Monomial>
{
    private readonly int[] exponents;
    private readonly int hash;

    /// <summary>Creates $x^\alpha$ from the exponents $\alpha_1, \dots, \alpha_n$ (all $\ge 0$).</summary>
    public Monomial(params int[] exponents)
    {
        ArgumentNullException.ThrowIfNull(exponents);
        if (exponents.Any(e => e < 0))
        {
            throw new ArgumentException("Exponents must be non-negative.", nameof(exponents));
        }

        this.exponents = (int[])exponents.Clone();
        var h = new HashCode();
        foreach (var e in this.exponents) { h.Add(e); TotalDegree += e; }
        hash = h.ToHashCode();
    }

    private Monomial(int[] exponents, bool _)
    {
        this.exponents = exponents;
        var h = new HashCode();
        foreach (var e in exponents) { h.Add(e); TotalDegree += e; }
        hash = h.ToHashCode();
    }

    /// <summary>The monomial $1 = x^0$ in $n$ variables.</summary>
    public static Monomial One(int variables) => new(new int[variables], true);

    /// <summary>The monomial $x_i$ in $n$ variables.</summary>
    public static Monomial Variable(int variables, int index)
    {
        var e = new int[variables];
        e[index] = 1;
        return new(e, true);
    }

    /// <summary>Number of variables $n$.</summary>
    public int Count => exponents.Length;

    /// <summary>The exponent $\alpha_i$.</summary>
    public int this[int index] => exponents[index];

    /// <summary>Total degree $|\alpha| = \alpha_1 + \dots + \alpha_n$.</summary>
    public int TotalDegree { get; }

    /// <summary>True for the monomial 1.</summary>
    public bool IsOne => TotalDegree == 0;

    /// <summary>$x^\alpha x^\beta = x^{\alpha + \beta}$.</summary>
    public Monomial Multiply(Monomial other)
    {
        var e = new int[exponents.Length];
        for (int i = 0; i < e.Length; i++)
        {
            e[i] = exponents[i] + other.exponents[i];
        }

        return new(e, true);
    }

    /// <summary>True if $x^\alpha \mid x^\beta$, i.e. $\alpha_i \le \beta_i$ for all $i$.</summary>
    public bool Divides(Monomial other)
    {
        for (int i = 0; i < exponents.Length; i++)
        {
            if (exponents[i] > other.exponents[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>$x^\alpha / x^\beta = x^{\alpha - \beta}$ for $x^\beta \mid x^\alpha$.</summary>
    public Monomial Divide(Monomial divisor)
    {
        var e = new int[exponents.Length];
        for (int i = 0; i < e.Length; i++)
        {
            e[i] = exponents[i] - divisor.exponents[i];
            if (e[i] < 0)
            {
                throw new ArgumentException("The divisor does not divide the monomial.", nameof(divisor));
            }
        }
        return new(e, true);
    }

    /// <summary>$\operatorname{lcm}(x^\alpha, x^\beta) = x^{\max(\alpha, \beta)}$ (componentwise).</summary>
    public Monomial Lcm(Monomial other)
    {
        var e = new int[exponents.Length];
        for (int i = 0; i < e.Length; i++)
        {
            e[i] = Math.Max(exponents[i], other.exponents[i]);
        }

        return new(e, true);
    }

    /// <summary>True if no variable occurs in both monomials ($\operatorname{lcm} = $ product).</summary>
    public bool IsCoprimeTo(Monomial other)
    {
        for (int i = 0; i < exponents.Length; i++)
        {
            if (exponents[i] > 0 && other.exponents[i] > 0)
            {
                return false;
            }
        }

        return true;
    }

    internal int[] Exponents => exponents;

    /// <inheritdoc/>
    public bool Equals(Monomial? other)
    {
        if (other is null || other.hash != hash || other.exponents.Length != exponents.Length)
        {
            return false;
        }

        for (int i = 0; i < exponents.Length; i++)
        {
            if (exponents[i] != other.exponents[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as Monomial);
    /// <inheritdoc/>
    public override int GetHashCode() => hash;
    /// <summary>The exponent vector, e.g. <c>(2, 0, 1)</c>.</summary>
    public override string ToString() => "(" + string.Join(", ", exponents) + ")";
}

/// <summary>
/// A monomial order: a total order on monomials with $1 \le x^\alpha$ and $x^\alpha \lt x^\beta \Rightarrow
/// x^{\alpha+\gamma} \lt x^{\beta+\gamma}$ (a well-order compatible with multiplication).
/// </summary>
public abstract class MonomialOrder : IComparer<Monomial>
{
    /// <summary>Lexicographic order: $x^\alpha \gt x^\beta$ if the first non-zero entry of $\alpha - \beta$ is positive.</summary>
    public static MonomialOrder Lex { get; } = new LexOrder();

    /// <summary>Graded lexicographic order: total degree first, ties broken lexicographically.</summary>
    public static MonomialOrder GradedLex { get; } = new GradedLexOrder();

    /// <summary>
    /// Graded reverse lexicographic order: total degree first, ties broken by the <em>last</em> non-zero entry of
    /// $\alpha - \beta$ being negative.
    /// </summary>
    public static MonomialOrder GradedReverseLex { get; } = new GradedReverseLexOrder();

    /// <summary>
    /// Block (elimination) order for the first <paramref name="count"/> variables: compares the graded reverse lexicographic
    /// order of the first block, then of the remaining variables. Every polynomial whose leading monomial contains none of the
    /// first <paramref name="count"/> variables is free of them.
    /// </summary>
    public static MonomialOrder Elimination(int count) => count >= 0 ? new BlockOrder(count) : throw new ArgumentOutOfRangeException(nameof(count));

    /// <summary>Negative if $a \lt b$, zero if equal, positive if $a \gt b$.</summary>
    public abstract int Compare(Monomial? a, Monomial? b);

    private static int Grevlex(int[] a, int[] b, int from, int to)
    {
        int da = 0, db = 0;
        for (int i = from; i < to; i++) { da += a[i]; db += b[i]; }
        if (da != db)
        {
            return da.CompareTo(db);
        }

        for (int i = to - 1; i >= from; i--)
        {
            if (a[i] != b[i])
            {
                return b[i].CompareTo(a[i]);
            }
        }

        return 0;
    }

    private sealed class LexOrder : MonomialOrder
    {
        public override int Compare(Monomial? a, Monomial? b)
        {
            for (int i = 0; i < a!.Count; i++)
            {
                if (a[i] != b![i])
                {
                    return a[i].CompareTo(b[i]);
                }
            }

            return 0;
        }
        public override string ToString() => "lex";
    }

    private sealed class GradedLexOrder : MonomialOrder
    {
        public override int Compare(Monomial? a, Monomial? b)
        {
            if (a!.TotalDegree != b!.TotalDegree)
            {
                return a.TotalDegree.CompareTo(b.TotalDegree);
            }

            return Lex.Compare(a, b);
        }
        public override string ToString() => "grlex";
    }

    private sealed class GradedReverseLexOrder : MonomialOrder
    {
        public override int Compare(Monomial? a, Monomial? b) => Grevlex(a!.Exponents, b!.Exponents, 0, a.Count);
        public override string ToString() => "grevlex";
    }

    private sealed class BlockOrder(int count) : MonomialOrder
    {
        public int BlockSize { get; } = count;
        public override int Compare(Monomial? a, Monomial? b)
        {
            int k = Math.Min(BlockSize, a!.Count);
            int c = Grevlex(a.Exponents, b!.Exponents, 0, k);
            return c != 0 ? c : Grevlex(a.Exponents, b.Exponents, k, a.Count);
        }
        public override bool Equals(object? obj) => obj is BlockOrder o && o.BlockSize == BlockSize;
        public override int GetHashCode() => BlockSize;
        public override string ToString() => $"elimination({BlockSize})";
    }
}

/// <summary>
/// The polynomial ring $R[x_1, \dots, x_n]$ over a coefficient ring $R$ with named variables and a monomial order, which
/// fixes leading terms. Over $\mathbb{Q}$ use <see cref="MultivariatePolynomialRing"/>.
/// </summary>
/// <typeparam name="T">The coefficient type.</typeparam>
public class MultivariatePolynomialRing<T> : IEquatable<MultivariatePolynomialRing<T>>
{
    private readonly string[] variables;

    // The symbol behind each name where it is known (rings over typed variables); null entries stand for the name alone.
    private Symbol?[]? symbols;

    /// <summary>Creates $R[x_1, \dots, x_n]$; variable order = order of the names ($x_1 \gt x_2 \gt \dots$).</summary>
    /// <param name="domain">The coefficient ring $R$.</param>
    /// <param name="order">Monomial order (default graded reverse lexicographic).</param>
    /// <param name="variables">Distinct variable names.</param>
    public MultivariatePolynomialRing(ICoefficientRing<T> domain, MonomialOrder? order, params string[] variables)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(variables);
        if (variables.GroupBy(v => v).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new ArgumentException($"Variable names must be distinct: two variables are named '{twice.Key}'.", nameof(variables));
        }

        Domain = domain;
        this.variables = (string[])variables.Clone();
        Order = order ?? MonomialOrder.GradedReverseLex;
    }

    /// <summary>Creates $R[x_1, \dots, x_n]$ with the graded reverse lexicographic order.</summary>
    public MultivariatePolynomialRing(ICoefficientRing<T> domain, params string[] variables) : this(domain, null, variables) { }

    /// <summary>
    /// Creates $R[x, y, \dots]$ over typed variables. The ring remembers the symbols: another variable that only has the same
    /// name is not one of its variables.
    /// </summary>
    public MultivariatePolynomialRing(ICoefficientRing<T> domain, params VariableList variables) : this(domain, null, variables.Names) =>
        Bind(variables);

    internal void Bind(VariableList list) => symbols = [.. list.Symbols];

    /// <summary>For a ring built from names: each name means the symbol of that name in the expressions (the shared one of several).</summary>
    internal void Resolve(IEnumerable<Symbol> occurring)
    {
        var all = occurring.ToList();
        symbols = [.. variables.Select(name => all.Exists(s => s.Name == name) ? SymbolIsolation.Meant(all, name).Symbol : null)];
    }

    /// <summary>Takes over the symbols that <paramref name="source"/> knows for the names of this ring.</summary>
    internal MultivariatePolynomialRing<T> Adopt(MultivariatePolynomialRing<T> source)
    {
        if (source.symbols is not null)
        {
            symbols = [.. variables.Select(source.SymbolOf)];
        }

        return this;
    }

    /// <summary>
    /// This ring with the symbols that only <paramref name="other"/> knows: an operation between two equal rings works in it,
    /// so that the result does not depend on the order of the operands.
    /// </summary>
    internal MultivariatePolynomialRing<T> Join(MultivariatePolynomialRing<T> other)
    {
        Symbol?[] filled = [.. variables.Select(v => SymbolOf(v) ?? other.SymbolOf(v))];
        if (filled.SequenceEqual(variables.Select(SymbolOf)))
        {
            return this;
        }

        if (Equals(other) && filled.SequenceEqual(variables.Select(other.SymbolOf)))
        {
            return other;
        }

        var joined = (MultivariatePolynomialRing<T>)MemberwiseClone();
        joined.symbols = filled;
        return joined;
    }

    internal Symbol? SymbolOf(string name) => Array.IndexOf(variables, name) is >= 0 and var i ? symbols?[i] : null;

    /// <summary>Whether <paramref name="symbol"/> can be the variable of this ring that has its name.</summary>
    internal bool Holds(Symbol symbol) =>
        (symbols is not null && symbols.Any(own => own == symbol))   // an unnamed variable is known only by its object
        || (Array.IndexOf(variables, symbol.Name) is >= 0 and var i && symbols?[i] is null);

    /// <summary>A name of a ring variable that <paramref name="expression"/> also uses for another symbol, or <c>null</c>.</summary>
    internal string? Clash(Expression expression)
    {
        if (!Symbol.HasHomonyms)
        {
            return null;
        }

        foreach (var group in expression.GetSymbols().GroupBy(s => s.Name))
        {
            if (group.Key is { } name && variables.Contains(name) && (group.Count() > 1 || !Holds(group.First())))
            {
                return name;
            }
        }

        return null;
    }

    internal VariableExpression VariableExpressionAt(int i) =>
        symbols?[i] is { } s ? new VariableExpression(s) : Expression.Variable(variables[i]);

    private bool SameSymbols(MultivariatePolynomialRing<T> other) =>
        symbols is null || other.symbols is null
        || variables.All(v => SymbolOf(v) is not { } a || other.SymbolOf(v) is not { } b || a == b);

    /// <summary>The coefficient ring $R$.</summary>
    public ICoefficientRing<T> Domain { get; }

    /// <summary>The variable names, in the order $x_1 \gt x_2 \gt \dots$ used by the monomial order.</summary>
    public IReadOnlyList<string> Variables => variables;

    /// <summary>The monomial order.</summary>
    public MonomialOrder Order { get; }

    /// <summary>The zero polynomial.</summary>
    public MultivariatePolynomial<T> Zero => new(this, []);

    /// <summary>The constant 1.</summary>
    public MultivariatePolynomial<T> One => Constant(Domain.One);

    /// <summary>The constant polynomial $c$.</summary>
    public MultivariatePolynomial<T> Constant(T c) => Domain.IsZero(c) ? Zero : new(this, [(Monomial.One(variables.Length), c)]);

    /// <summary>The variable with the given name.</summary>
    public MultivariatePolynomial<T> Variable(string name) => Variable(IndexOf(name));

    /// <summary>The variable $x_{i+1}$ (zero-based index).</summary>
    public MultivariatePolynomial<T> Variable(int index) => new(this, [(Monomial.Variable(variables.Length, index), Domain.One)]);

    /// <summary>All variables $x_1, \dots, x_n$ as polynomials.</summary>
    public MultivariatePolynomial<T>[] Generators() => [.. Enumerable.Range(0, variables.Length).Select(Variable)];

    /// <summary>The term $c\, x^\alpha$.</summary>
    public MultivariatePolynomial<T> Term(T c, Monomial monomial)
    {
        if (monomial.Count != variables.Length)
        {
            throw new ArgumentException("Wrong number of exponents.", nameof(monomial));
        }

        return Domain.IsZero(c) ? Zero : new(this, [(monomial, c)]);
    }

    /// <summary>The polynomial $\sum c_\alpha x^\alpha$ (like monomials are combined, zero terms dropped).</summary>
    public MultivariatePolynomial<T> Create(IEnumerable<(Monomial Monomial, T Coefficient)> terms)
    {
        var sum = new Dictionary<Monomial, T>();
        foreach (var (m, c) in terms)
        {
            if (m.Count != variables.Length)
            {
                throw new ArgumentException("Wrong number of exponents.", nameof(terms));
            }

            sum[m] = sum.TryGetValue(m, out var old) ? Domain.Add(old, c) : c;
        }
        return FromDictionary(sum);
    }

    /// <summary>Zero-based index of a variable.</summary>
    public int IndexOf(string name)
    {
        int i = Array.IndexOf(variables, name);
        return i >= 0 ? i : throw new ArgumentException($"'{name}' is not a variable of {this}.", nameof(name));
    }

    /// <summary>A ring with the same coefficients and variables and another monomial order.</summary>
    public MultivariatePolynomialRing<T> WithOrder(MonomialOrder order) =>
        new MultivariatePolynomialRing<T>(Domain, order, variables).Adopt(this);

    /// <summary>Maps a polynomial of a ring with (a superset of) the same variable names into this ring.</summary>
    /// <exception cref="ArgumentException">A variable that occurs in <paramref name="p"/> is missing in this ring.</exception>
    public MultivariatePolynomial<T> Embed(MultivariatePolynomial<T> p)
    {
        if (p.Ring.Equals(this))
        {
            var joined = Join(p.Ring);
            return ReferenceEquals(joined, p.Ring) ? p : joined.FromSorted([.. p.Terms.Select(t => (t.Monomial, t.Coefficient))]);
        }

        var map = p.Ring.variables.Select(v =>
            SymbolOf(v) is { } a && p.Ring.SymbolOf(v) is { } b && a != b ? -1 : Array.IndexOf(variables, v)).ToArray();
        var terms = new List<(Monomial, T)>();
        foreach (var (m, c) in p.Terms)
        {
            var e = new int[variables.Length];
            for (int i = 0; i < map.Length; i++)
            {
                if (m[i] == 0)
                {
                    continue;
                }

                if (map[i] < 0)
                {
                    throw new ArgumentException($"The variable '{p.Ring.variables[i]}' does not belong to {this}.", nameof(p));
                }

                e[map[i]] = m[i];
            }
            terms.Add((new Monomial(e), c));
        }
        return Create(terms);
    }

    internal MultivariatePolynomial<T> FromDictionary(Dictionary<Monomial, T> terms)
    {
        var list = new List<(Monomial, T)>(terms.Count);
        foreach (var kv in terms)
        {
            if (!Domain.IsZero(kv.Value))
            {
                list.Add((kv.Key, kv.Value));
            }
        }

        list.Sort((a, b) => Order.Compare(b.Item1, a.Item1));
        return new(this, list);
    }

    internal MultivariatePolynomial<T> FromSorted(List<(Monomial, T)> terms) => new(this, terms);

    /// <summary>
    /// Same domain, order and variable names, and no name stands for two different symbols. A ring that was built from names
    /// does not know the symbol of a name and equals every ring that does, so this equality is not transitive: two rings over
    /// different variables $x$ both equal the ring over the name <c>x</c>, but not each other.
    /// </summary>
    public bool Equals(MultivariatePolynomialRing<T>? other) =>
        other is not null && (ReferenceEquals(this, other) || (Polynomial<T>.SameDomain(Domain, other.Domain)
            && Order.Equals(other.Order) && variables.SequenceEqual(other.variables) && SameSymbols(other)));
    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as MultivariatePolynomialRing<T>);
    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Order, string.Join(",", variables));
    /// <summary>E.g. <c>Q[x, y] (lex)</c>.</summary>
    public override string ToString() =>
        $"{(typeof(T) == typeof(Rational) ? "Q" : Domain.ToString())}[{string.Join(", ", variables)}] ({Order})";
}

/// <summary>
/// The polynomial ring $\mathbb{Q}[x_1, \dots, x_n]$: <c>new MultivariatePolynomialRing("x", "y")</c>; its elements are
/// <see cref="MultivariatePolynomial{T}"/> over <see cref="Rational"/>.
/// </summary>
public sealed class MultivariatePolynomialRing : MultivariatePolynomialRing<Rational>
{
    internal static ICoefficientRing<Rational> Q => WitnessField<Rational, FieldOf<Rational>>.Instance;

    /// <summary>Creates $\mathbb{Q}[x_1, \dots, x_n]$; variable order = order of the names ($x_1 \gt x_2 \gt \dots$).</summary>
    /// <param name="order">Monomial order (default graded reverse lexicographic).</param>
    /// <param name="variables">Distinct variable names.</param>
    public MultivariatePolynomialRing(MonomialOrder? order, params string[] variables) : base(Q, order, variables) { }

    /// <summary>Creates $\mathbb{Q}[x_1, \dots, x_n]$ with the graded reverse lexicographic order.</summary>
    public MultivariatePolynomialRing(params string[] variables) : base(Q, null, variables) { }

    /// <summary>Creates $\mathbb{Q}[x, y, \dots]$ over typed variables: <c>new MultivariatePolynomialRing(x, y)</c>.</summary>
    public MultivariatePolynomialRing(params VariableList variables) : base(Q, null, variables.Names) => Bind(variables);

    /// <summary>Creates the ring over typed variables with a monomial order.</summary>
    public MultivariatePolynomialRing(MonomialOrder? order, params VariableList variables) : base(Q, order, variables.Names) => Bind(variables);
}

/// <summary>Members of $\mathbb{Q}[x_1, \dots, x_n]$ that need rational coefficients: expressions and named bindings.</summary>
public static class RationalMultivariatePolynomials
{
    extension(MultivariatePolynomialRing<Rational> ring)
    {
        /// <summary>
        /// Converts a polynomial expression (sums, differences, products, negation, division by constants, non-negative
        /// integer powers) in the ring's variables into the ring.
        /// </summary>
        /// <exception cref="ArgumentException">The expression is not a polynomial in these variables with rational coefficients.</exception>
        public MultivariatePolynomial<Rational> FromExpression(Expression expression) =>
            ring.TryFromExpression(expression) ?? throw new ArgumentException(
                ring.Clash(expression) is { } name
                    ? $"'{expression}' contains another variable named '{name}' than the one of {ring}; the two are not the same."
                    : ring.Variables.Count == 0
                        ? $"'{expression}' is not a constant; name the variables of the polynomial."
                        : $"'{expression}' is not a polynomial in {string.Join(", ", ring.Variables)} with rational coefficients.",
                nameof(expression));

        /// <summary>Like <c>FromExpression</c>, but <c>null</c> when the expression is not a polynomial in the ring's variables.</summary>
        public MultivariatePolynomial<Rational>? TryFromExpression(Expression expression) => ring.TryFromExpression(expression, 10_000);

        internal MultivariatePolynomial<Rational>? TryFromExpression(Expression expression, int maxPower)
        {
            ArgumentNullException.ThrowIfNull(expression);
            return !Approximation.In(expression) && ring.Clash(expression) is null ? ring.Read(expression, maxPower) : null;
        }

        internal MultivariatePolynomial<Rational>? Read(Expression expression, int maxPower)
        {
            switch (expression)
            {
                case ConstantExpression c: return ring.Constant(c.Value);
                case VariableExpression v when ring.Variables.Contains(v.Name): return ring.Variable(v.Name);
                case AddExpression a: return Both(ring, a.Left, a.Right, maxPower) is (var l, var r) ? l + r : null;
                case SubtractExpression s: return Both(ring, s.Left, s.Right, maxPower) is (var l2, var r2) ? l2 - r2 : null;
                case MultiplyExpression m: return Both(ring, m.Left, m.Right, maxPower) is (var l3, var r3) ? l3 * r3 : null;
                case NegateExpression n: return ring.Read(n.Operand, maxPower) is { } o ? -o : null;
                case DivideExpression d when ring.Read(d.Right, maxPower) is { IsConstant: true, IsZero: false } divisor:
                    return ring.Read(d.Left, maxPower) is { } q ? q * (1 / divisor.LeadingCoefficient) : null;
                case PowerExpression p when p.Exponent is ConstantExpression { Value: var k } && k.IsInteger && k >= 0 && k <= maxPower:
                    return ring.Read(p.Base, maxPower)?.Power((int)k.Numerator);
            }
            return null;
        }
    }

    private static (MultivariatePolynomial<Rational>, MultivariatePolynomial<Rational>)? Both(
        MultivariatePolynomialRing<Rational> ring, Expression left, Expression right, int maxPower) =>
        ring.Read(left, maxPower) is { } l && ring.Read(right, maxPower) is { } r ? (l, r) : null;

    extension(MultivariatePolynomial<Rational> f)
    {
        /// <summary>The value at a point given by bindings for all variables that occur, e.g. <c>f.Evaluate(x.Is(1), ("y", 2))</c>.</summary>
        /// <exception cref="ArgumentException">A variable that occurs has no value.</exception>
        public Rational Evaluate(params ReadOnlySpan<Binding> bindings)
        {
            var point = new List<(string, Rational)>(bindings.Length);
            var bound = new Dictionary<string, Symbol>();
            foreach (var b in bindings)
            {
                if (b.Symbol is { } symbol)
                {
                    if (f.Ring.SymbolOf(b.Name) is { } own && own != symbol)
                    {
                        continue;   // a value for another variable of the same name
                    }

                    if (!bound.TryAdd(b.Name, symbol) && bound[b.Name] != symbol)
                    {
                        throw new ArgumentException(
                            $"Values for two different variables named '{b.Name}': the polynomial only knows the name.", nameof(bindings));
                    }
                }

                point.Add((b.Name, b.Value));
            }

            return f.ValueAt([.. point]);
        }

        /// <summary>Substitutes $x_i = a$ for a typed variable.</summary>
        public MultivariatePolynomial<Rational> Substitute(VariableExpression variable, Rational value) =>
            f.Ring.Variables.Contains(variable.Name) && !f.Ring.Holds(variable.Symbol)
                ? throw new ArgumentException($"'{variable.Name}' here is another variable than the one of {f.Ring}.", nameof(variable))
                : f.Substitute(variable.Name, value);

        /// <summary>The expression $\sum c_\alpha x^\alpha$ (leading term first, negative coefficients as subtraction).</summary>
        public Expression ToExpression()
        {
            if (f.IsZero)
            {
                return Expression.Constant(Rational.Zero);
            }

            Expression? result = null;
            foreach (var (m, c) in f.Terms)
            {
                Expression? power = null;
                for (int i = 0; i < m.Count; i++)
                {
                    if (m[i] == 0)
                    {
                        continue;
                    }

                    Expression v = f.Ring.VariableExpressionAt(i);
                    var e = m[i] == 1 ? v : v.Power(m[i]);
                    power = power is null ? e : power * e;
                }
                var abs = Rational.Abs(c);
                Expression term = power is null ? Expression.Constant(abs) : abs.IsOne ? power : Expression.Constant(abs) * power;
                result = result is null ? (c.IsNegative ? -term : term) : c.IsNegative ? result - term : result + term;
            }
            return result!;
        }
    }
}

/// <summary>
/// An immutable polynomial $f = \sum_\alpha c_\alpha x^\alpha \in R[x_1, \dots, x_n]$; the terms are sorted by the ring's
/// monomial order, largest (the leading term) first. Over $\mathbb{Q}$ it is <c>MultivariatePolynomial&lt;Rational&gt;</c>.
/// </summary>
/// <typeparam name="T">The coefficient type.</typeparam>
public sealed class MultivariatePolynomial<T> : IEquatable<MultivariatePolynomial<T>>, IMathFormattable
{
    private readonly List<(Monomial Monomial, T Coefficient)> terms;

    internal MultivariatePolynomial(MultivariatePolynomialRing<T> ring, List<(Monomial, T)> sortedTerms)
    {
        Ring = ring;
        terms = sortedTerms;
    }

    /// <summary>The ring the polynomial belongs to.</summary>
    public MultivariatePolynomialRing<T> Ring { get; }

    private ICoefficientRing<T> D => Ring.Domain;

    /// <summary>The non-zero terms $c_\alpha x^\alpha$, leading term first.</summary>
    public IReadOnlyList<(Monomial Monomial, T Coefficient)> Terms => terms;

    /// <summary>True for the zero polynomial.</summary>
    public bool IsZero => terms.Count == 0;

    /// <summary>True for constants (including zero).</summary>
    public bool IsConstant => terms.Count == 0 || (terms.Count == 1 && terms[0].Monomial.IsOne);

    /// <summary>The leading monomial $\operatorname{LM}(f)$ with respect to the ring's order.</summary>
    /// <exception cref="InvalidOperationException">The polynomial is zero.</exception>
    public Monomial LeadingMonomial => IsZero ? throw new InvalidOperationException("The zero polynomial has no leading term.") : terms[0].Monomial;

    /// <summary>The leading coefficient $\operatorname{LC}(f)$ (0 for the zero polynomial).</summary>
    public T LeadingCoefficient => IsZero ? D.Zero : terms[0].Coefficient;

    /// <summary>The total degree $\max |\alpha|$ (−1 for zero).</summary>
    public int TotalDegree => IsZero ? -1 : terms.Max(t => t.Monomial.TotalDegree);

    /// <summary>Degree in the variable with the given zero-based index.</summary>
    public int DegreeIn(int variable) => IsZero ? -1 : terms.Max(t => t.Monomial[variable]);

    /// <summary>True if only the given variable (zero-based index) occurs.</summary>
    public bool IsUnivariateIn(int variable) =>
        terms.All(t => Enumerable.Range(0, Ring.Variables.Count).All(i => i == variable || t.Monomial[i] == 0));

    /// <summary>A polynomial in one variable only, as an element of $R[x]$.</summary>
    /// <exception cref="InvalidOperationException">Other variables occur.</exception>
    public Polynomial<T> ToUnivariate(int variable)
    {
        if (!IsUnivariateIn(variable))
        {
            throw new InvalidOperationException($"{this} is not univariate in {Ring.Variables[variable]}.");
        }

        var c = new T[Math.Max(DegreeIn(variable), 0) + 1];
        Array.Fill(c, D.Zero);
        foreach (var (m, a) in terms)
        {
            c[m[variable]] = a;
        }

        return Polynomial<T>.Create(D, c);
    }

    /// <summary>$f / \operatorname{LC}(f)$ (zero stays zero).</summary>
    /// <exception cref="InvalidOperationException">The leading coefficient is not invertible in $R$.</exception>
    public MultivariatePolynomial<T> MakeMonic()
    {
        if (IsZero || D.AreEqual(LeadingCoefficient, D.One))
        {
            return this;
        }

        return D.TryInverse(LeadingCoefficient, out var inverse) ? this * inverse
            : throw new InvalidOperationException($"The leading coefficient {LeadingCoefficient} is not invertible.");
    }

    /// <summary>$f^k$ for $k \ge 0$ by repeated squaring.</summary>
    public MultivariatePolynomial<T> Power(int k)
    {
        if (k < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(k));
        }

        var result = Ring.One;
        var b = this;
        while (k > 0)
        {
            if ((k & 1) == 1)
            {
                result *= b;
            }

            k >>= 1;
            if (k > 0)
            {
                b *= b;
            }
        }
        return result;
    }

    /// <summary>The value at a point given by (name, value) pairs for all variables that occur, e.g. <c>f.ValueAt(("x", a), ("y", b))</c>.</summary>
    /// <exception cref="ArgumentException">A variable that occurs has no value.</exception>
    public T ValueAt(params ReadOnlySpan<(string Name, T Value)> point)
    {
        var values = new T[Ring.Variables.Count];
        var known = new bool[values.Length];
        foreach (var (name, value) in point) { int i = Ring.IndexOf(name); values[i] = value; known[i] = true; }
        var sum = D.Zero;
        foreach (var (m, c) in terms)
        {
            var t = c;
            for (int i = 0; i < m.Count; i++)
            {
                if (m[i] == 0)
                {
                    continue;
                }

                if (!known[i])
                {
                    throw new ArgumentException($"No value for '{Ring.Variables[i]}'.", nameof(point));
                }

                t = D.Multiply(t, Pow(values[i], m[i]));
            }
            sum = D.Add(sum, t);
        }
        return sum;
    }

    /// <summary>Substitutes $x_i = a$ (the variable stays in the ring and no longer occurs).</summary>
    public MultivariatePolynomial<T> Substitute(string variable, T value)
    {
        int index = Ring.IndexOf(variable);
        var sum = new Dictionary<Monomial, T>();
        foreach (var (m, c) in terms)
        {
            var e = (int[])m.Exponents.Clone();
            var coefficient = D.Multiply(c, Pow(value, e[index]));
            e[index] = 0;
            var key = new Monomial(e);
            sum[key] = sum.TryGetValue(key, out var old) ? D.Add(old, coefficient) : coefficient;
        }
        return Ring.FromDictionary(sum);
    }

    private T Pow(T a, int k)
    {
        var result = D.One;
        while (k > 0)
        {
            if ((k & 1) == 1)
            {
                result = D.Multiply(result, a);
            }

            k >>= 1;
            if (k > 0)
            {
                a = D.Multiply(a, a);
            }
        }
        return result;
    }

    /// <summary>LaTeX form, e.g. <c>x^{2} y - 3 z + 1</c>.</summary>
    public string ToLatex() => Format(latex: true);

    /// <summary>Plain text, e.g. <c>x^2*y - 3*z + 1</c>.</summary>
    public override string ToString() => Format(latex: false);

    private string Format(bool latex)
    {
        if (IsZero)
        {
            return "0";
        }

        var formatter = D as ICoefficientFormatter<T>;
        var sb = new StringBuilder();
        foreach (var (m, c) in terms)
        {
            bool negative = formatter?.IsNegative(c) ?? Polynomial<T>.IsNegative(c);
            var abs = negative ? D.Negate(c) : c;
            if (sb.Length == 0)
            {
                if (negative)
                {
                    sb.Append('-');
                }
            }
            else
            {
                sb.Append(negative ? " - " : " + ");
            }

            var factors = new List<string>();
            for (int i = 0; i < m.Count; i++)
            {
                if (m[i] == 0)
                {
                    continue;
                }

                var name = Ring.Variables[i];
                factors.Add(m[i] == 1 ? name : latex ? $"{name}^{{{m[i]}}}" : $"{name}^{m[i]}");
            }
            bool compound;
            string coefficient = abs is Rational r
                ? (latex ? LatexFormatter.Format(r) : r.ToString())
                : formatter is not null ? formatter.Format(abs, latex, out compound) : Polynomial<T>.FormatCoefficient(abs, latex, out compound);
            if (abs is not Rational && factors.Count > 0 && (coefficient.Contains(' ') || coefficient.Contains('+')))
            {
                coefficient = latex ? $@"\left({coefficient}\right)" : $"({coefficient})";
            }

            if (factors.Count == 0)
            {
                sb.Append(coefficient);
            }
            else
            {
                if (!D.AreEqual(abs, D.One))
                {
                    factors.Insert(0, coefficient);
                }

                sb.Append(string.Join(latex ? " " : "*", factors));
            }
        }
        return sb.ToString();
    }

    private static MultivariatePolynomialRing<T> Common(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b) =>
        a.Ring.Equals(b.Ring) ? a.Ring.Join(b.Ring) : throw new ArgumentException($"The polynomials belong to different rings {a.Ring} and {b.Ring}.");

    /// <summary>Sum.</summary>
    public static MultivariatePolynomial<T> operator +(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b) => Combine(a, b, negate: false);

    /// <summary>Difference.</summary>
    public static MultivariatePolynomial<T> operator -(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b) => Combine(a, b, negate: true);

    /// <summary>Negation.</summary>
    public static MultivariatePolynomial<T> operator -(MultivariatePolynomial<T> a) =>
        a.Ring.FromSorted([.. a.terms.Select(t => (t.Monomial, a.D.Negate(t.Coefficient)))]);

    /// <summary>Product.</summary>
    public static MultivariatePolynomial<T> operator *(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b)
    {
        var ring = Common(a, b);
        var d = ring.Domain;
        var sum = new Dictionary<Monomial, T>();
        foreach (var (ma, ca) in a.terms)
        {
            foreach (var (mb, cb) in b.terms)
            {
                var m = ma.Multiply(mb);
                var c = d.Multiply(ca, cb);
                sum[m] = sum.TryGetValue(m, out var old) ? d.Add(old, c) : c;
            }
        }

        return ring.FromDictionary(sum);
    }

    /// <summary>Scalar multiple.</summary>
    public static MultivariatePolynomial<T> operator *(MultivariatePolynomial<T> a, T c)
    {
        var d = a.D;
        if (d.IsZero(c))
        {
            return a.Ring.Zero;
        }

        var result = new List<(Monomial, T)>(a.terms.Count);
        foreach (var (m, x) in a.terms)
        {
            var v = d.Multiply(x, c);
            if (!d.IsZero(v))
            {
                result.Add((m, v));   // zero divisors (e.g. over Z/6) can annihilate terms
            }
        }
        return a.Ring.FromSorted(result);
    }

    /// <summary>Scalar multiple.</summary>
    public static MultivariatePolynomial<T> operator *(T c, MultivariatePolynomial<T> a) => a * c;

    /// <summary>Sum with a constant.</summary>
    public static MultivariatePolynomial<T> operator +(MultivariatePolynomial<T> a, T c) => a + a.Ring.Constant(c);

    /// <summary>Difference with a constant.</summary>
    public static MultivariatePolynomial<T> operator -(MultivariatePolynomial<T> a, T c) => a - a.Ring.Constant(c);

    /// <summary>$a \pm b$ by merging the sorted term lists.</summary>
    private static MultivariatePolynomial<T> Combine(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b, bool negate)
    {
        var ring = Common(a, b);
        var d = ring.Domain;
        var order = ring.Order;
        var result = new List<(Monomial, T)>(a.terms.Count + b.terms.Count);
        int i = 0, j = 0;
        while (i < a.terms.Count || j < b.terms.Count)
        {
            int c = i == a.terms.Count ? -1 : j == b.terms.Count ? 1 : order.Compare(a.terms[i].Monomial, b.terms[j].Monomial);
            if (c > 0)
            {
                result.Add(a.terms[i++]);
            }
            else if (c < 0) { var y = b.terms[j].Coefficient; result.Add((b.terms[j].Monomial, negate ? d.Negate(y) : y)); j++; }
            else
            {
                var v = negate ? d.Subtract(a.terms[i].Coefficient, b.terms[j].Coefficient) : d.Add(a.terms[i].Coefficient, b.terms[j].Coefficient);
                if (!d.IsZero(v))
                {
                    result.Add((a.terms[i].Monomial, v));
                }

                i++; j++;
            }
        }
        return ring.FromSorted(result);
    }

    /// <inheritdoc/>
    public bool Equals(MultivariatePolynomial<T>? other)
    {
        if (other is null || !Ring.Equals(other.Ring) || terms.Count != other.terms.Count)
        {
            return false;
        }

        for (int i = 0; i < terms.Count; i++)
        {
            if (!terms[i].Monomial.Equals(other.terms[i].Monomial) || !D.AreEqual(terms[i].Coefficient, other.terms[i].Coefficient))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as MultivariatePolynomial<T>);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var (m, c) in terms) { h.Add(m); h.Add(c); }
        return h.ToHashCode();
    }

    /// <summary>Value equality.</summary>
    public static bool operator ==(MultivariatePolynomial<T>? a, MultivariatePolynomial<T>? b) => a is null ? b is null : a.Equals(b);

    /// <summary>Value inequality.</summary>
    public static bool operator !=(MultivariatePolynomial<T>? a, MultivariatePolynomial<T>? b) => !(a == b);
}
