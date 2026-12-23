#nullable enable

using System.Collections.Immutable;

namespace AxiomSharp.Core.Expressions;

/// <summary>The sort of a symbol, see <see cref="SymbolKind"/>.</summary>
public enum KindCategory
{
    /// <summary>Nothing declared or inferred (dynamic).</summary>
    Unknown,
    /// <summary>A single number.</summary>
    Scalar,
    /// <summary>A vector, optionally of known dimension.</summary>
    Vector,
    /// <summary>A matrix, optionally of known size.</summary>
    Matrix,
    /// <summary>A function.</summary>
    Function,
    /// <summary>A set.</summary>
    Set,
    /// <summary>A proposition (truth value).</summary>
    Proposition,
}

/// <summary>
/// The <b>kind</b> (sort) of a symbol: scalar, vector of dimension $n$, $m\times n$ matrix, function, set, proposition.
/// </summary>
/// <remarks>
/// Besides the set a symbol ranges over (domain, a later stage), a symbol has a kind. Kinds are declared with the
/// typed factories of <see cref="SymbolScope"/> or inferred from a formula by <see cref="KindInference"/>.
/// </remarks>
/// <param name="Category">The sort.</param>
/// <param name="Rows">Dimension of a vector / rows of a matrix / arity of a function; <c>null</c> if not known.</param>
/// <param name="Columns">Columns of a matrix; <c>null</c> if not known or not a matrix.</param>
public sealed record SymbolKind(KindCategory Category, int? Rows = null, int? Columns = null)
{
    /// <summary>Nothing known (dynamic).</summary>
    public static SymbolKind Unknown { get; } = new(KindCategory.Unknown);

    /// <summary>A scalar.</summary>
    public static SymbolKind Scalar { get; } = new(KindCategory.Scalar);

    /// <summary>A set.</summary>
    public static SymbolKind Set { get; } = new(KindCategory.Set);

    /// <summary>A proposition.</summary>
    public static SymbolKind Proposition { get; } = new(KindCategory.Proposition);

    /// <summary>A vector of the given dimension (unknown if <c>null</c>).</summary>
    public static SymbolKind Vector(int? dimension = null) => new(KindCategory.Vector, dimension);

    /// <summary>A matrix of the given size (unknown parts if <c>null</c>).</summary>
    public static SymbolKind Matrix(int? rows = null, int? columns = null) => new(KindCategory.Matrix, rows, columns);

    /// <summary>A function of the given number of arguments.</summary>
    public static SymbolKind Function(int arity = 1) => new(KindCategory.Function, arity);

    /// <summary>True if the kind is not <see cref="Unknown"/>.</summary>
    public bool IsKnown => Category != KindCategory.Unknown;

    /// <summary>True for a scalar.</summary>
    public bool IsScalar => Category == KindCategory.Scalar;

    /// <summary>
    /// Unifies two kinds: equal categories with compatible sizes give the more specific one; otherwise <c>null</c>.
    /// </summary>
    public static SymbolKind? Unify(SymbolKind a, SymbolKind b)
    {
        if (!a.IsKnown)
        {
            return b;
        }

        if (!b.IsKnown)
        {
            return a;
        }

        if (a.Category != b.Category)
        {
            return null;
        }

        int? r = Merge(a.Rows, b.Rows, out bool okR), c = Merge(a.Columns, b.Columns, out bool okC);
        return okR && okC ? new SymbolKind(a.Category, r, c) : null;
    }

    private static int? Merge(int? x, int? y, out bool ok)
    {
        ok = x is null || y is null || x == y;
        return x ?? y;
    }

    /// <summary>Readable form: <c>scalar</c>, <c>vector[3]</c>, <c>matrix[2×2]</c>, <c>function/1</c>.</summary>
    public override string ToString() => Category switch
    {
        KindCategory.Unknown => "unknown",
        KindCategory.Scalar => "scalar",
        KindCategory.Vector => Rows is { } n ? $"vector[{n}]" : "vector",
        KindCategory.Matrix => Rows is { } r || Columns is { } ? $"matrix[{Rows?.ToString() ?? "?"}×{Columns?.ToString() ?? "?"}]" : "matrix",
        KindCategory.Function => $"function/{Rows ?? 1}",
        KindCategory.Set => "set",
        _ => "proposition",
    };
}

/// <summary>Where a kind came from.</summary>
public enum KindOrigin
{
    /// <summary>Declared with the symbol.</summary>
    Declared,
    /// <summary>Concluded from the structure of the formula.</summary>
    Inferred,
    /// <summary>No non-scalar context was found, so scalar was assumed (never silent: reported here).</summary>
    Defaulted,
}

/// <summary>A kind of a symbol with the reason it was assigned (shown in worked solutions).</summary>
public sealed record InferredKind(SymbolKind Kind, KindOrigin Origin, string Reason)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Kind} ({Origin.ToString().ToLowerInvariant()}: {Reason})";
}

/// <summary>A place where the kinds of a formula do not fit together.</summary>
public sealed record KindConflict(Expression Where, string Message)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Message} in {Where}";
}

/// <summary>Result of <see cref="KindInference.Infer(Expression[])"/>.</summary>
public sealed class KindInferenceResult
{
    internal KindInferenceResult(IReadOnlyDictionary<Symbol, InferredKind> kinds, IReadOnlyList<KindConflict> conflicts, IReadOnlyList<Symbol> ambiguous)
    {
        Kinds = kinds;
        Conflicts = conflicts;
        Ambiguous = ambiguous;
    }

    /// <summary>Kind of every symbol that could be determined, with origin and reason.</summary>
    public IReadOnlyDictionary<Symbol, InferredKind> Kinds { get; }

    /// <summary>Conflicts (e.g. a vector added to a scalar); empty if the formula is consistent.</summary>
    public IReadOnlyList<KindConflict> Conflicts { get; }

    /// <summary>Symbols whose kind stays open because the formula allows several readings.</summary>
    public IReadOnlyList<Symbol> Ambiguous { get; }

    /// <summary>True if there are no conflicts.</summary>
    public bool IsConsistent => Conflicts.Count == 0;

    /// <summary>The kind of a symbol (<see cref="SymbolKind.Unknown"/> if not determined).</summary>
    public SymbolKind KindOf(Expression variable)
        => variable is VariableExpression v && Kinds.TryGetValue(v.Symbol, out var k) ? k.Kind : SymbolKind.Unknown;

    /// <summary>Throws if the formula has kind conflicts.</summary>
    public KindInferenceResult ThrowIfInconsistent()
        => Conflicts.Count == 0 ? this : throw new InvalidOperationException("Kind conflict: " + string.Join("; ", Conflicts));
}

/// <summary>
/// Infers the kinds of symbols from the structure of formulas, like type inference: a constant is a scalar,
/// <c>+</c> needs equal kinds, a quotient needs a scalar denominator, a function argument is a scalar,
/// matrix × vector gives a vector.
/// </summary>
/// <remarks>
/// <code>
/// var scope = new SymbolScope();
/// scope.Variable(out var x); scope.Variable(out var y);
/// var r = KindInference.Infer(x + y, Expression.Constant(5));   // x + y = 5
/// r.KindOf(x);   // scalar, inferred: "added to y ... equal to the scalar 5"
/// </code>
/// Declared kinds (<see cref="Symbol.Kind"/>) are respected; every inferred kind records its reason;
/// conflicts are reported with the place; what stays open is listed in
/// <see cref="KindInferenceResult.Ambiguous"/>.
/// </remarks>
public static class KindInference
{
    /// <summary>Infers the kinds in a formula (a single expression).</summary>
    public static KindInferenceResult Infer(Expression expression) => Infer([expression]);

    /// <summary>
    /// Infers the kinds in an equation system: all <paramref name="sides"/> must have the same kind
    /// (<c>Infer(lhs, rhs)</c> for <c>lhs = rhs</c>).
    /// </summary>
    public static KindInferenceResult Infer(params Expression[] sides) => new Engine().Run(sides);

    private sealed class Engine
    {
        private readonly Dictionary<Symbol, InferredKind> _kinds = [];
        private readonly List<KindConflict> _conflicts = [];
        private readonly HashSet<Symbol> _symbols = [];
        private bool _changed;

        public KindInferenceResult Run(Expression[] sides)
        {
            foreach (var s in sides)
            {
                Collect(s);
            }

            foreach (var s in _symbols.Where(s => s.Kind.IsKnown))
            {
                _kinds[s] = new InferredKind(s.Kind, KindOrigin.Declared, "declared");
            }

            for (int pass = 0; pass < 8; pass++)
            {
                _changed = false;
                _conflicts.Clear();
                SymbolKind? common = null;
                Expression? first = null;
                foreach (var side in sides)
                {
                    var k = KindOf(side);
                    if (!k.IsKnown)
                    {
                        continue;
                    }

                    if (common is null) { common = k; first = side; }
                    else
                    {
                        var u = SymbolKind.Unify(common, k);
                        if (u is null)
                        {
                            _conflicts.Add(new KindConflict(side, $"{k} does not equal {common} (kind of {first})"));
                        }
                        else
                        {
                            common = u;
                        }
                    }
                }
                if (common is not null)
                {
                    foreach (var side in sides)
                    {
                        Assign(side, common, $"equal to {first} of kind {common}");
                    }
                }

                if (!_changed)
                {
                    break;
                }
            }

            // Defaults: symbols never involved in a non-scalar context are scalars (recorded, not silent).
            var ambiguous = new List<Symbol>();
            bool nonScalarPresent = _kinds.Values.Any(k => k.Kind.IsKnown && !k.Kind.IsScalar);
            foreach (var s in _symbols)
            {
                if (_kinds.ContainsKey(s))
                {
                    continue;
                }

                if (nonScalarPresent && sides.Any(side => Mixes(side, s)))
                {
                    ambiguous.Add(s);
                }
                else
                {
                    _kinds[s] = new InferredKind(SymbolKind.Scalar, KindOrigin.Defaulted, "no non-scalar context");
                }
            }
            return new KindInferenceResult(_kinds, [.. _conflicts], ambiguous);
        }

        private void Collect(Expression e)
        {
            if (e is VariableExpression v) { _symbols.Add(v.Symbol); return; }
            foreach (var c in e.GetChildren())
            {
                Collect(c);
            }
        }

        // true if s is multiplied or added with something of non-scalar or unknown kind
        private bool Mixes(Expression e, Symbol s)
        {
            if (e is VariableExpression)
            {
                return false;
            }

            if (e is MultiplyExpression or AddExpression or SubtractExpression)
            {
                var children = e.GetChildren();
                bool here = children.Any(c => Contains(c, s)) && children.Any(c => !Contains(c, s) && KindOfQuiet(c) is { IsScalar: false });
                if (here)
                {
                    return true;
                }
            }
            return e.GetChildren().Any(c => Mixes(c, s));
        }

        private static bool Contains(Expression e, Symbol s)
            => e is VariableExpression v ? v.Symbol == s : e.GetChildren().Any(c => Contains(c, s));

        private SymbolKind KindOfQuiet(Expression e)
        {
            var saveC = _conflicts.Count; var saveCh = _changed;
            var k = KindOf(e);
            if (_conflicts.Count > saveC)
            {
                _conflicts.RemoveRange(saveC, _conflicts.Count - saveC);
            }

            _changed = saveCh;
            return k;
        }

        private SymbolKind Known(Symbol s) => _kinds.TryGetValue(s, out var k) ? k.Kind : SymbolKind.Unknown;

        private void Conflict(Expression where, string message) => _conflicts.Add(new KindConflict(where, message));

        /// <summary>Requires <paramref name="e"/> to be of kind <paramref name="k"/>; pushes the kind down to variables.</summary>
        private void Assign(Expression e, SymbolKind k, string reason)
        {
            if (!k.IsKnown)
            {
                return;
            }

            switch (e)
            {
                case VariableExpression v:
                    var old = Known(v.Symbol);
                    var u = SymbolKind.Unify(old, k);
                    if (u is null) { Conflict(e, $"{v.Symbol} is {old} but must be {k} ({reason})"); return; }
                    if (!u.Equals(old))
                    {
                        _kinds[v.Symbol] = new InferredKind(u, KindOrigin.Inferred, reason);
                        _changed = true;
                    }
                    break;
                case AddExpression or SubtractExpression:
                    foreach (var c in e.GetChildren())
                    {
                        Assign(c, k, reason);
                    }

                    break;
                case NegateExpression n:
                    Assign(n.Operand, k, reason);
                    break;
                case DivideExpression d:
                    Assign(d.Left, k, reason);
                    Assign(d.Right, SymbolKind.Scalar, $"denominator of {d}");
                    break;
                case MultiplyExpression m:
                    var kl = KindOfQuiet(m.Left);
                    var kr = KindOfQuiet(m.Right);
                    if (k.IsScalar) { Assign(m.Left, SymbolKind.Scalar, reason); Assign(m.Right, SymbolKind.Scalar, reason); }
                    else if (kl.IsScalar)
                    {
                        Assign(m.Right, k, reason);
                    }
                    else if (kr.IsScalar)
                    {
                        Assign(m.Left, k, reason);
                    }
                    else if (kl.Category == KindCategory.Matrix && !kr.IsKnown)
                    {
                        // M (m×n) times X = k: vector(m) -> X vector(n); matrix(m,p) -> X matrix(n,p)
                        if (k.Category == KindCategory.Vector)
                        {
                            Assign(m.Right, SymbolKind.Vector(kl.Columns), $"{reason}; {m.Left} is {kl} and the product is {k}");
                        }
                        else if (k.Category == KindCategory.Matrix)
                        {
                            Assign(m.Right, SymbolKind.Matrix(kl.Columns, k.Columns), $"{reason}; {m.Left} is {kl} and the product is {k}");
                        }
                    }
                    break;
            }
        }

        private SymbolKind KindOf(Expression e)
        {
            switch (e)
            {
                case ConstantExpression:
                    return SymbolKind.Scalar;
                case VariableExpression v:
                    return Known(v.Symbol);
                case AddExpression or SubtractExpression:
                    {
                        var l = KindOf(e.GetChildren()[0]);
                        var r = KindOf(e.GetChildren()[1]);
                        var u = SymbolKind.Unify(l, r);
                        if (u is null) { Conflict(e, $"cannot combine {l} and {r} by addition"); return SymbolKind.Unknown; }
                        if (u.IsKnown)
                        {
                            Assign(e.GetChildren()[0], u, $"added to {e.GetChildren()[1]} of kind {r}");
                            Assign(e.GetChildren()[1], u, $"added to {e.GetChildren()[0]} of kind {l}");
                        }
                        return u;
                    }
                case NegateExpression n:
                    return KindOf(n.Operand);
                case DivideExpression d:
                    {
                        var l = KindOf(d.Left);
                        var r = KindOf(d.Right);
                        if (r.IsKnown && !r.IsScalar)
                        {
                            Conflict(d, $"the denominator is {r}, not a scalar");
                        }
                        else
                        {
                            Assign(d.Right, SymbolKind.Scalar, $"denominator of {d}");
                        }

                        return l;
                    }
                case PowerExpression p:
                    {
                        var b = KindOf(p.Left);
                        var x = KindOf(p.Right);
                        if (x.IsKnown && !x.IsScalar)
                        {
                            Conflict(p, $"the exponent is {x}, not a scalar");
                        }
                        else
                        {
                            Assign(p.Right, SymbolKind.Scalar, $"exponent of {p}");
                        }

                        if (b.Category == KindCategory.Matrix && b.Rows is { } r1 && b.Columns is { } c1 && r1 != c1)
                        {
                            Conflict(p, $"only a square matrix has powers, got {b}");
                        }
                        else if (b.Category is KindCategory.Vector or KindCategory.Set or KindCategory.Function or KindCategory.Proposition)
                        {
                            Conflict(p, $"a {b} has no power");
                        }

                        return b;
                    }
                case MultiplyExpression m:
                    {
                        var l = KindOf(m.Left);
                        var r = KindOf(m.Right);
                        if (l.IsScalar)
                        {
                            return r;
                        }

                        if (r.IsScalar)
                        {
                            return l;
                        }

                        if (!l.IsKnown || !r.IsKnown)
                        {
                            return SymbolKind.Unknown;
                        }

                        if (l.Category == KindCategory.Matrix && r.Category == KindCategory.Matrix)
                        {
                            if (l.Columns is { } a && r.Rows is { } b && a != b) { Conflict(m, $"cannot multiply {l} by {r}"); return SymbolKind.Unknown; }
                            return SymbolKind.Matrix(l.Rows, r.Columns);
                        }
                        if (l.Category == KindCategory.Matrix && r.Category == KindCategory.Vector)
                        {
                            if (l.Columns is { } a && r.Rows is { } b && a != b) { Conflict(m, $"cannot multiply {l} by {r}"); return SymbolKind.Unknown; }
                            return SymbolKind.Vector(l.Rows);
                        }
                        Conflict(m, $"no product of {l} and {r}");
                        return SymbolKind.Unknown;
                    }
                case FunctionExpression f:
                    {
                        var a = KindOf(f.Argument);
                        if (a.IsKnown && !a.IsScalar)
                        {
                            Conflict(f, $"the argument of {f.FunctionName} is {a}, not a scalar");
                        }
                        else
                        {
                            Assign(f.Argument, SymbolKind.Scalar, $"argument of {f.FunctionName}");
                        }

                        return SymbolKind.Scalar;
                    }
                default:
                    foreach (var c in e.GetChildren())
                    {
                        KindOf(c);
                    }

                    return SymbolKind.Unknown;
            }
        }
    }
}
