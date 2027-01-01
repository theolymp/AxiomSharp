using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Sets;

/// <summary>
/// Ordered pair $(a, b)$, the elements of a Cartesian product of finite sets.
/// </summary>
/// <param name="First">First component $a$.</param>
/// <param name="Second">Second component $b$.</param>
public sealed record PairExpression(Expression First, Expression Second) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => throw new InvalidOperationException("An ordered pair has no numeric value");

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => First.GetVariables().Union(Second.GetVariables());

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var a = First.Simplify();
        var b = Second.Simplify();
        return a.Equals(First) && b.Equals(Second) ? this : new PairExpression(a, b);
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => throw new NotSupportedException("Ordered pairs are not supported by expression visitors");

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"({First.ToString(format, formatProvider)}, {Second.ToString(format, formatProvider)})";

    /// <inheritdoc/>
    public override string ToString() => ToString("G", null);
}

/// <summary>
/// Proper subset relation $A \subset B$, i.e. $A \subseteq B$ and $A \ne B$; evaluates to 1 or 0 for sets with
/// explicit finite elements.
/// </summary>
/// <param name="Left">The candidate subset $A$.</param>
/// <param name="Right">The candidate superset $B$.</param>
public sealed record SetProperSubsetExpression(SetExpression Left, SetExpression Right) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        var proper = SetRewriter.TryProperSubset(Left, Right)
            ?? throw new InvalidOperationException("Cannot decide the relation for these sets (no explicit elements)");
        return proper ? Rational.One : Rational.Zero;
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override Expression Simplify() => SetRewriter.SimplifyRelation(this);

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => throw new NotSupportedException("The proper subset relation is not supported by expression visitors");

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => $"({Left} ⊂ {Right})";

    /// <inheritdoc/>
    public override string ToString() => ToString(null, null);
}

/// <summary>
/// Rewrite engine for set expressions. It is independent of the pattern matcher of the core module: laws are
/// applied bottom-up by plain pattern tests on the expression tree, chains of $\cup$ and $\cap$ are treated as sets,
/// operations on sets with explicit finite elements are carried out, and every rule application is reported
/// through <see cref="Steps"/>.
/// </summary>
/// <remarks>
/// Rules: identity ($A \cup \emptyset = A$, $A \cap U = A$), domination ($A \cup U = U$, $A \cap \emptyset = \emptyset$),
/// idempotence, complement laws ($A \cup A^c = U$, $A \cap A^c = \emptyset$, $(A^c)^c = A$), absorption
/// ($A \cup (A \cap B) = A$, $A \cap (A \cup B) = A$), difference laws ($A \setminus A = \emptyset$,
/// $A \setminus \emptyset = A$, $\emptyset \setminus A = \emptyset$, $(A \setminus B) \cap B = \emptyset$, $A \cup (A \setminus B) = A$),
/// merging of explicit sets, power sets of explicit sets with at most <see cref="MaxExpandedPowerSetElements"/> elements,
/// Cartesian products of explicit sets and the relations $\subseteq$, $\subset$, $\in$ and $\lvert\cdot\rvert$ on explicit sets.
/// </remarks>
public static class SetRewriter
{
    /// <summary>Power sets are expanded to explicit sets of subsets up to this many elements ($2^{10} = 1024$ subsets).</summary>
    public const int MaxExpandedPowerSetElements = 10;

    private const int MaxEnumerated = 1 << 20;

    // ------------------------------------------------------------------------------------------ explicit elements

    /// <summary>
    /// The elements of <paramref name="set"/> if they can be computed: explicit sets, $\emptyset$, and unions,
    /// intersections, differences, complements (in an explicit universe), power sets (at most 16 elements) and
    /// Cartesian products of such sets; an intersection or difference with a listed left side (either side for $\cap$) also
    /// when membership in the other side is decided for every listed element (<see cref="TryContains"/>, e.g. for
    /// $\{1, 2, 3\} \cap \{x \mid P(x)\}$). Returns <c>null</c> otherwise.
    /// </summary>
    public static ImmutableHashSet<Expression>? TryEnumerate(SetExpression set)
    {
        switch (set)
        {
            case EmptySetExpression:
                return ImmutableHashSet<Expression>.Empty;
            case FiniteSetExpression f:
                return f.Elements;
            case SetUnionExpression u:
                return Both(u.Left, u.Right, (a, b) => a.Union(b));
            case SetIntersectionExpression i:
                return Both(i.Left, i.Right, (a, b) => a.Intersect(b))
                    ?? Filter(TryEnumerate(i.Left), i.Right, keep: true) ?? Filter(TryEnumerate(i.Right), i.Left, keep: true);
            case SetDifferenceExpression d:
                return Both(d.Left, d.Right, (a, b) => a.Except(b)) ?? Filter(TryEnumerate(d.Left), d.Right, keep: false);
            case SetComplementExpression c:
                return Both(c.UniversalSet, c.Set, (u, a) => u.Except(a)) ?? Filter(TryEnumerate(c.UniversalSet), c.Set, keep: false);
            case PowerSetExpression p:
                {
                    var inner = TryEnumerate(p.Set);
                    if (inner is null || inner.Count > 16)
                    {
                        return null;
                    }

                    return Subsets(inner.ToList()).ToImmutableHashSet();
                }
            case CartesianProductExpression x:
                return Both(x.Left, x.Right, (a, b) =>
                {
                    var pairs = ImmutableHashSet.CreateBuilder<Expression>();
                    foreach (var l in a)
                    {
                        foreach (var r in b)
                        {
                            pairs.Add(new PairExpression(l, r));
                        }
                    }

                    return pairs.ToImmutable();
                });
            default:
                return null;
        }

        // the listed elements whose membership in the other set is decided (kept if it equals keep); null if one is undecided
        static ImmutableHashSet<Expression>? Filter(ImmutableHashSet<Expression>? listed, SetExpression other, bool keep)
        {
            if (listed is null)
            {
                return null;
            }

            var result = ImmutableHashSet.CreateBuilder<Expression>();
            foreach (var e in listed)
            {
                if (TryContains(other, e) is not { } member)
                {
                    return null;
                }

                if (member == keep)
                {
                    result.Add(e);
                }
            }
            return result.ToImmutable();
        }

        ImmutableHashSet<Expression>? Both(SetExpression l, SetExpression r, Func<ImmutableHashSet<Expression>, ImmutableHashSet<Expression>, ImmutableHashSet<Expression>> op)
        {
            var a = TryEnumerate(l);
            if (a is null)
            {
                return null;
            }

            var b = TryEnumerate(r);
            if (b is null)
            {
                return null;
            }

            if ((long)a.Count * Math.Max(1, b.Count) > MaxEnumerated && set is CartesianProductExpression)
            {
                return null;
            }

            return op(a, b);
        }
    }

    /// <summary>
    /// Decides $x \in A$ without listing $A$ where possible: $x \in A \cup B \iff x \in A \vee x \in B$ (likewise $\cap$, $\setminus$,
    /// complement), $X \in \mathcal{P}(A) \iff X \subseteq A$, $(a, b) \in A \times B \iff a \in A \wedge b \in B$, every element belongs
    /// to a universal set, and $x \in \{v \mid P(v)\}$ iff $P(x) \ne 0$ (evaluated with $v := x$). Elements of explicit sets are
    /// compared structurally; a missing element is a definite "no" only if no variables are involved. Returns <c>null</c> if the answer cannot be determined.
    /// </summary>
    public static bool? TryContains(SetExpression set, Expression element)
    {
        switch (set)
        {
            case EmptySetExpression: return false;
            case FiniteSetExpression f:
                if (f.Elements.Contains(element) || f.Elements.Contains(element.Simplify()))
                {
                    return true;
                }
                // not found: certain only if neither side contains variables (x might equal 1 in x ∈ {1, 2})
                return element.GetVariables().IsEmpty && f.Elements.All(e => e.GetVariables().IsEmpty) ? false : null;
            case UniversalSetExpression: return true;
            case SymbolicSetExpression w:
                {
                    if (w.VariableExpr is not VariableExpression v || !element.GetVariables().IsEmpty || !w.Predicate.GetVariables().Remove(v.Name).IsEmpty)
                    {
                        return null;
                    }

                    try
                    {
                        var value = element.Evaluate(new Dictionary<string, Rational>());
                        return !w.Predicate.Evaluate(new Dictionary<string, Rational> { [v.Name] = value }).IsZero;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException)
                    {
                        return null;
                    }
                }
            case SetUnionExpression u: return Or(TryContains(u.Left, element), TryContains(u.Right, element));
            case SetIntersectionExpression i: return And(TryContains(i.Left, element), TryContains(i.Right, element));
            case SetDifferenceExpression d: return And(TryContains(d.Left, element), Not(TryContains(d.Right, element)));
            case SetComplementExpression c: return And(TryContains(c.UniversalSet, element), Not(TryContains(c.Set, element)));
            case PowerSetExpression p: return element is SetExpression x ? TrySubset(x, p.Set) : false;
            case CartesianProductExpression product:
                return element is PairExpression pair ? And(TryContains(product.Left, pair.First), TryContains(product.Right, pair.Second)) : false;
            default: return null;
        }
    }

    /// <summary>
    /// Decides $A \subseteq B$: $\emptyset \subseteq B$, $A \subseteq U$, $A \subseteq A$, $A \cup B \subseteq C \iff A \subseteq C \wedge B \subseteq C$,
    /// $A \subseteq B \cap C \iff A \subseteq B \wedge A \subseteq C$, $\mathcal{P}(A) \subseteq \mathcal{P}(B) \iff A \subseteq B$, otherwise element by
    /// element when the elements of $A$ can be listed (membership in $B$ by <see cref="TryContains"/>). <c>null</c> if undecided.
    /// </summary>
    public static bool? TrySubset(SetExpression a, SetExpression b)
    {
        if (a is EmptySetExpression || b is UniversalSetExpression || SameSet(a, b))
        {
            return true;
        }

        if (a is SetUnionExpression u)
        {
            return And(TrySubset(u.Left, b), TrySubset(u.Right, b));
        }

        if (b is SetIntersectionExpression i)
        {
            return And(TrySubset(a, i.Left), TrySubset(a, i.Right));
        }

        if (a is PowerSetExpression pa && b is PowerSetExpression pb)
        {
            return TrySubset(pa.Set, pb.Set);
        }

        if (TryEnumerate(a) is { } elements)
        {
            bool? all = true;
            foreach (var e in elements)
            {
                all = And(all, TryContains(b, e));
                if (all == false)
                {
                    return false;
                }
            }
            return all;
        }
        return null;
    }

    /// <summary>Decides $A \subset B$ ($A \subseteq B$ and $B \not\subseteq A$); <c>null</c> if undecided.</summary>
    public static bool? TryProperSubset(SetExpression a, SetExpression b)
    {
        var forward = TrySubset(a, b);
        if (forward != true)
        {
            return forward;
        }

        return Not(TrySubset(b, a));
    }

    private static bool? And(bool? a, bool? b) => a == false || b == false ? false : a == true && b == true ? true : null;
    private static bool? Or(bool? a, bool? b) => a == true || b == true ? true : a == false && b == false ? false : null;
    private static bool? Not(bool? a) => a is null ? null : !a.Value;

    private static IEnumerable<Expression> Subsets(List<Expression> elements)
    {
        int n = elements.Count;
        for (int mask = 0; mask < (1 << n); mask++)
        {
            var chosen = Enumerable.Range(0, n).Where(j => (mask >> j & 1) == 1).Select(j => elements[j]);
            yield return Make(chosen);
        }
    }

    /// <summary>Explicit set of the given elements, or $\emptyset$ if there are none.</summary>
    public static SetExpression Make(IEnumerable<Expression> elements)
    {
        var set = elements.ToImmutableHashSet();
        return set.Count == 0 ? EmptySetExpression.Instance : new FiniteSetExpression(set);
    }

    // ------------------------------------------------------------------------------------------ LaTeX

    /// <summary>LaTeX of a set expression: $\{1, 2\}$, $A \cup B$, $A \cap B$, $A \setminus B$, $A^{c}$, $\mathcal{P}(A)$, $A \times B$.</summary>
    public static string ToLatex(Expression e) => e switch
    {
        EmptySetExpression => @"\emptyset",
        FiniteSetExpression f => @"\left\{" + string.Join(", ", f.Elements.OrderBy(ExpressionText.PlainKey, StringComparer.Ordinal).Select(ExpressionText.PlainKey)) + @"\right\}",
        UniversalSetExpression => "U",
        SymbolicSetExpression s => @"\left\{" + ExpressionText.PlainKey(s.VariableExpr) + @" \mid " + ExpressionText.PlainKey(s.Predicate) + @"\right\}",
        SetUnionExpression u => Wrap(u.Left) + @" \cup " + Wrap(u.Right),
        SetIntersectionExpression i => Wrap(i.Left) + @" \cap " + Wrap(i.Right),
        SetDifferenceExpression d => Wrap(d.Left) + @" \setminus " + Wrap(d.Right),
        SetComplementExpression c => Wrap(c.Set) + "^{c}",
        PowerSetExpression p => @"\mathcal{P}\left(" + ToLatex(p.Set) + @"\right)",
        CartesianProductExpression x => Wrap(x.Left) + @" \times " + Wrap(x.Right),
        SetSubsetExpression s => ToLatex(s.Left) + @" \subseteq " + ToLatex(s.Right),
        SetProperSubsetExpression s => ToLatex(s.Left) + @" \subset " + ToLatex(s.Right),
        SetMembershipExpression m => ExpressionText.PlainKey(m.Element) + @" \in " + ToLatex(m.Set),
        SetCardinalityExpression c => @"\left|" + ToLatex(c.Set) + @"\right|",
        _ => ExpressionText.PlainKey(e),
    };

    private static string Wrap(SetExpression e) => e is SetUnionExpression or SetIntersectionExpression or SetDifferenceExpression or CartesianProductExpression
        ? @"\left(" + ToLatex(e) + @"\right)"
        : ToLatex(e);

    private static T Rule<T>(string description, string rule, T result) where T : Expression
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(description, ToLatex(result), rule);
        }

        return result;
    }

    // ------------------------------------------------------------------------------------------ Simplify

    /// <summary>
    /// Simplifies a set expression with the laws listed in the class remarks. The result denotes the same set; chains of
    /// $\cup$ and $\cap$ keep their order of first appearance and the original association is kept when no rule applies.
    /// </summary>
    public static SetExpression Simplify(SetExpression expression)
    {
        var result = Simp(expression);
        return result;
    }

    /// <summary>Simplifies $\subseteq$, $\subset$, $\in$ and $\lvert\cdot\rvert$: decided for explicit sets, otherwise operands are simplified.</summary>
    public static Expression SimplifyRelation(Expression relation)
    {
        switch (relation)
        {
            case SetSubsetExpression s:
                {
                    var l = Simp(s.Left);
                    var r = Simp(s.Right);
                    if (l is EmptySetExpression || SameSet(l, r) || r is UniversalSetExpression)
                    {
                        return Rule("The empty set is a subset of every set; every set is a subset of itself", "subset laws", Truth(true));
                    }

                    if (TrySubset(l, r) is { } subset)
                    {
                        return Rule("Compare the elements", "subset", Truth(subset));
                    }

                    return SameSet(l, s.Left) && SameSet(r, s.Right) ? s : new SetSubsetExpression(l, r);
                }
            case SetProperSubsetExpression s:
                {
                    var l = Simp(s.Left);
                    var r = Simp(s.Right);
                    if (SameSet(l, r))
                    {
                        return Rule("A set is not a proper subset of itself", "proper subset", Truth(false));
                    }

                    if (TryProperSubset(l, r) is { } proper)
                    {
                        return Rule("Compare the elements", "proper subset", Truth(proper));
                    }

                    return SameSet(l, s.Left) && SameSet(r, s.Right) ? s : new SetProperSubsetExpression(l, r);
                }
            case SetMembershipExpression m:
                {
                    var set = Simp(m.Set);
                    var element = m.Element.Simplify();
                    if (set is EmptySetExpression)
                    {
                        return Rule("Nothing is an element of the empty set", "membership", Truth(false));
                    }

                    if ((TryContains(set, element) ?? TryContains(set, m.Element)) is { } member)
                    {
                        return Rule("Look the element up", "membership", Truth(member));
                    }

                    return SameSet(set, m.Set) && element.Equals(m.Element) ? m : new SetMembershipExpression(element, set);
                }
            case SetCardinalityExpression c:
                {
                    var set = Simp(c.Set);
                    if (TryEnumerate(set) is { } elements)
                    {
                        return Rule("Count the elements", "cardinality", new ConstantExpression(new Rational(elements.Count)));
                    }

                    return SameSet(set, c.Set) ? c : new SetCardinalityExpression(set);
                }
            default:
                return relation;
        }
    }

    private static ConstantExpression Truth(bool value) => new(value ? Rational.One : Rational.Zero);

    /// <summary>Structural equality of two set expressions (explicit sets compare as sets).</summary>
    public static bool SameSet(SetExpression a, SetExpression b) => a.Equals(b);

    private static SetExpression Simp(SetExpression e)
    {
        switch (e)
        {
            case FiniteSetExpression f:
                {
                    var simplified = f.Elements.Select(x => x.Simplify()).ToImmutableHashSet();
                    if (simplified.Count == 0)
                    {
                        return Rule("An explicit set without elements is the empty set", "empty set", EmptySetExpression.Instance);
                    }

                    return simplified.SetEquals(f.Elements) ? f : new FiniteSetExpression(simplified);
                }
            case SymbolicSetExpression s:
                {
                    var predicate = s.Predicate.Simplify();
                    if (predicate is ConstantExpression { Value: var v })
                    {
                        if (v.IsZero)
                        {
                            return Rule("The predicate is never satisfied", "empty set", EmptySetExpression.Instance);
                        }

                        return Rule("The predicate is always satisfied", "universal set", new UniversalSetExpression(s.VariableExpr));
                    }
                    return predicate.Equals(s.Predicate) ? s : new SymbolicSetExpression(s.VariableExpr, predicate);
                }
            case SetUnionExpression u:
                return Chain(new SetUnionExpression(Simp(u.Left), Simp(u.Right)), union: true);
            case SetIntersectionExpression i:
                return Chain(new SetIntersectionExpression(Simp(i.Left), Simp(i.Right)), union: false);
            case SetDifferenceExpression d:
                return Difference(Simp(d.Left), Simp(d.Right), d);
            case SetComplementExpression c:
                return Complement(Simp(c.Set), Simp(c.UniversalSet), c);
            case PowerSetExpression p:
                {
                    var inner = Simp(p.Set);
                    if (inner is EmptySetExpression)
                    {
                        return Rule("The power set of the empty set contains only the empty set", "power set", new FiniteSetExpression(ImmutableHashSet.Create<Expression>(EmptySetExpression.Instance)));
                    }

                    if (inner is FiniteSetExpression f && f.Elements.Count <= MaxExpandedPowerSetElements)
                    {
                        return Rule($"List all {1 << f.Elements.Count} subsets", "power set", (SetExpression)new FiniteSetExpression(Subsets(f.Elements.ToList()).ToImmutableHashSet()));
                    }

                    return SameSet(inner, p.Set) ? p : new PowerSetExpression(inner);
                }
            case CartesianProductExpression x:
                {
                    var l = Simp(x.Left);
                    var r = Simp(x.Right);
                    if (l is EmptySetExpression || r is EmptySetExpression)
                    {
                        return Rule("A product with the empty set is empty", "Cartesian product", EmptySetExpression.Instance);
                    }

                    if (l is FiniteSetExpression a && r is FiniteSetExpression b && (long)a.Elements.Count * b.Elements.Count <= 4096)
                    {
                        var pairs = ImmutableHashSet.CreateBuilder<Expression>();
                        foreach (var p1 in a.Elements)
                        {
                            foreach (var p2 in b.Elements)
                            {
                                pairs.Add(new PairExpression(p1, p2));
                            }
                        }

                        return Rule("Form all ordered pairs", "Cartesian product", (SetExpression)new FiniteSetExpression(pairs.ToImmutable()));
                    }
                    return SameSet(l, x.Left) && SameSet(r, x.Right) ? x : new CartesianProductExpression(l, r);
                }
            default:
                return e;
        }
    }

    private static List<SetExpression> Flatten(SetExpression e, bool union)
    {
        var result = new List<SetExpression>();
        void Visit(SetExpression x)
        {
            if (union && x is SetUnionExpression u) { Visit(u.Left); Visit(u.Right); }
            else if (!union && x is SetIntersectionExpression i) { Visit(i.Left); Visit(i.Right); }
            else
            {
                result.Add(x);
            }
        }
        Visit(e);
        return result;
    }

    private static SetExpression JoinChain(List<SetExpression> operands, bool union)
    {
        var result = operands[0];
        for (int k = 1; k < operands.Count; k++)
        {
            result = union ? new SetUnionExpression(result, operands[k]) : new SetIntersectionExpression(result, operands[k]);
        }

        return result;
    }

    private static bool IsComplementOf(SetExpression a, SetExpression b)
        => (a is SetComplementExpression ca && SameSet(ca.Set, b)) || (b is SetComplementExpression cb && SameSet(cb.Set, a));

    private static SetExpression Chain(SetExpression node, bool union)
    {
        var original = Flatten(node, union);
        var list = new List<SetExpression>();
        bool hasUniversal = false;
        FiniteSetExpression? merged = null;
        int mergedPosition = -1;
        string symbol = union ? "union" : "intersection";

        foreach (var x in original)
        {
            if (union)
            {
                if (x is EmptySetExpression) { continue; }
                if (x is UniversalSetExpression)
                {
                    hasUniversal = true;
                }
            }
            else
            {
                if (x is EmptySetExpression)
                {
                    return Rule("Intersection with the empty set", "domination law", EmptySetExpression.Instance);
                }

                if (x is UniversalSetExpression)
                {
                    continue;
                }
            }
            if (list.Any(y => SameSet(y, x)))
            {
                continue;       // idempotence
            }

            list.Add(x);
        }

        if (union && hasUniversal)
        {
            return Rule("Union with the universal set", "domination law", list.First(x => x is UniversalSetExpression));
        }

        // explicit sets are merged into one
        var finite = list.OfType<FiniteSetExpression>().ToList();
        if (finite.Count > 1)
        {
            var elements = union ? finite.SelectMany(f => f.Elements).ToImmutableHashSet()
                                 : finite.Skip(1).Aggregate(finite[0].Elements, (acc, f) => acc.Intersect(f.Elements));
            merged = new FiniteSetExpression(elements);
            mergedPosition = list.IndexOf(finite[0]);
            list = list.Where(x => x is not FiniteSetExpression).ToList();
            list.Insert(Math.Min(mergedPosition, list.Count), merged);
            if (!union && elements.Count == 0)
            {
                return Rule("The explicit sets have no common element", "intersection of explicit sets", EmptySetExpression.Instance);
            }
        }

        // complement laws
        for (int i = 0; i < list.Count; i++)
        {
            for (int j = i + 1; j < list.Count; j++)
            {
                if (IsComplementOf(list[i], list[j]))
                {
                    if (union)
                    {
                        var universe = list[i] is SetComplementExpression c1 ? c1.UniversalSet : ((SetComplementExpression)list[j]).UniversalSet;
                        return Rule("A set and its complement", "complement law", universe);
                    }
                    return Rule("A set and its complement", "complement law", EmptySetExpression.Instance);
                }
            }
        }

        // absorption: A u (A n B) = A, A n (A u B) = A, and A u (A \ B) = A, (A \ B) n B = empty
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = 0; i < list.Count && !changed; i++)
            {
                var dual = union ? (list[i] as SetIntersectionExpression is { } ie ? Flatten(ie, false) : null)
                                 : (list[i] as SetUnionExpression is { } ue ? Flatten(ue, true) : null);
                if (dual is not null && list.Where((_, k) => k != i).Any(o => dual.Any(d => SameSet(d, o))))
                {
                    Rule("Absorption", "absorption law", list[i]);
                    list.RemoveAt(i);
                    changed = true;
                    continue;
                }
                if (union && list[i] is SetDifferenceExpression diff && list.Where((_, k) => k != i).Any(o => SameSet(o, diff.Left)))
                {
                    list.RemoveAt(i);
                    changed = true;
                    Steps.Add("A u (A \\ B) = A", rule: "difference law");
                    continue;
                }
                if (!union && list[i] is SetDifferenceExpression d2 && list.Where((_, k) => k != i).Any(o => SameSet(o, d2.Right)))
                {
                    return Rule("(A \\ B) n B", "difference law", EmptySetExpression.Instance);
                }
            }
        }

        if (list.Count == 0)
        {
            return union ? EmptySetExpression.Instance : (SetExpression)original.OfType<UniversalSetExpression>().FirstOrDefault()!
                ?? throw new InvalidOperationException("Intersection of nothing");
        }

        if (list.Count == original.Count && list.Zip(original).All(p => SameSet(p.First, p.Second)))
        {
            return node;
        }

        var result = JoinChain(list, union);
        if (merged is not null && list.Count == 1)
        {
            return Rule($"Merge the explicit sets of the {symbol}", $"{symbol} of explicit sets", result);
        }

        return Rule($"Simplify the {symbol}", "set algebra laws", result);
    }

    private static SetExpression Difference(SetExpression l, SetExpression r, SetDifferenceExpression original)
    {
        if (r is EmptySetExpression)
        {
            return Rule("A \\ ∅", "difference law", l);
        }

        if (l is EmptySetExpression)
        {
            return Rule("∅ \\ A", "difference law", EmptySetExpression.Instance);
        }

        if (SameSet(l, r))
        {
            return Rule("A \\ A", "difference law", EmptySetExpression.Instance);
        }

        if (r is UniversalSetExpression)
        {
            return Rule("A \\ U", "difference law", EmptySetExpression.Instance);
        }

        if (l is FiniteSetExpression a && r is FiniteSetExpression b)
        {
            return Rule("Remove the elements of the second set", "difference of explicit sets", Make(a.Elements.Except(b.Elements)));
        }

        return SameSet(l, original.Left) && SameSet(r, original.Right) ? original : new SetDifferenceExpression(l, r);
    }

    private static SetExpression Complement(SetExpression s, SetExpression u, SetComplementExpression original)
    {
        if (s is EmptySetExpression)
        {
            return Rule("The complement of the empty set", "complement law", u);
        }

        if (SameSet(s, u))
        {
            return Rule("The complement of the universe", "complement law", EmptySetExpression.Instance);
        }

        if (s is SetComplementExpression c && SameSet(c.UniversalSet, u))
        {
            return Rule("Double complement", "complement law", c.Set);
        }

        if (s is FiniteSetExpression a && u is FiniteSetExpression b)
        {
            return Rule("Remove the elements from the universe", "complement of explicit sets", Make(b.Elements.Except(a.Elements)));
        }

        return SameSet(s, original.Set) && SameSet(u, original.UniversalSet) ? original : new SetComplementExpression(s, u);
    }
}
