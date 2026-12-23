using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Logic;

/// <summary>
/// Syntactic operations on first-order formulas: free and bound variables, capture-avoiding substitution, negation
/// normal form (with the quantifier negation laws), prenex normal form and Skolemisation. Rewrites are reported through
/// <see cref="Steps"/>.
/// </summary>
/// <remarks>
/// <para>
/// Individual variables are the <see cref="VariableExpression"/>s inside predicate arguments; a quantifier binds its variable
/// in its body. Constants should be written as <see cref="Term.Constant"/> (0-ary function terms), otherwise they count as
/// free variables. Propositional variables (<see cref="BooleanVariable"/>) are 0-ary predicates. The set of a bounded
/// quantifier $\forall x \in S$ is a predicate symbol $S$, not a variable.
/// </para>
/// <para>
/// The laws used: $\neg\forall x\,\varphi \equiv \exists x\,\neg\varphi$, $\neg\exists x\,\varphi \equiv \forall x\,\neg\varphi$,
/// $\forall x \in S\,\varphi \equiv \forall x\,(\neg S(x) \vee \varphi)$, $\exists x \in S\,\varphi \equiv \exists x\,(S(x) \wedge \varphi)$ and,
/// for $x$ not free in $\psi$, $(Q x\,\varphi) \circ \psi \equiv Q x\,(\varphi \circ \psi)$ with $Q \in \{\forall, \exists\}$,
/// $\circ \in \{\wedge, \vee\}$.
/// </para>
/// </remarks>
public static class PredicateLogic
{
    #region Variables

    /// <summary>The free individual variables $\mathrm{FV}(\varphi)$, sorted by name.</summary>
    public static ImmutableSortedSet<string> FreeVariables(BooleanExpression formula) => Free(formula).ToImmutableSortedSet(StringComparer.Ordinal);

    /// <summary>The variables bound by some quantifier in the formula, sorted by name.</summary>
    public static ImmutableSortedSet<string> BoundVariables(BooleanExpression formula)
    {
        var result = ImmutableSortedSet.CreateBuilder<string>(StringComparer.Ordinal);
        Visit(formula);
        return result.ToImmutable();

        void Visit(BooleanExpression f)
        {
            if (Quantifier.TryMatch(f, out var q)) { result.Add(q.Variable); Visit(q.Body); return; }
            foreach (var c in Children(f))
            {
                Visit(c);
            }
        }
    }

    /// <summary>True if the formula has no free variables (a sentence).</summary>
    public static bool IsSentence(BooleanExpression formula) => Free(formula).Count == 0;

    /// <summary>True if the formula is in prenex form: a quantifier prefix followed by a quantifier-free matrix.</summary>
    public static bool IsPrenex(BooleanExpression formula)
    {
        while (Quantifier.TryMatch(formula, out var q))
        {
            formula = q.Body;
        }

        return !ContainsQuantifier(formula);
    }

    private static ImmutableHashSet<string> Free(BooleanExpression f) => f switch
    {
        UnaryPredicateExpression u => u.Argument.GetVariables(),
        NaryPredicateExpression n => n.Arguments.Aggregate(ImmutableHashSet<string>.Empty, (s, a) => s.Union(a.GetVariables())),
        _ when Quantifier.TryMatch(f, out var q) => Free(q.Body).Remove(q.Variable),
        _ => Children(f).Aggregate(ImmutableHashSet<string>.Empty, (s, c) => s.Union(Free(c))),
    };

    private static HashSet<string> AllNames(BooleanExpression f)
    {
        var names = new HashSet<string>(Free(f));
        names.UnionWith(BoundVariables(f));
        return names;
    }

    #endregion

    #region Substitution

    /// <summary>
    /// Capture-avoiding substitution $\varphi[x := t]$: replaces the free occurrences of <paramref name="variable"/> by
    /// <paramref name="term"/>. A quantifier $Q y$ with $y$ free in $t$ is first renamed to a fresh variable, so no variable of
    /// $t$ becomes bound.
    /// </summary>
    public static BooleanExpression Substitute(BooleanExpression formula, Expression variable, Expression term)
        => Substitute(formula, NameOf(variable), term);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static BooleanExpression Substitute(BooleanExpression formula, VariableExpression variable, Expression term)
        => Substitute(formula, variable.Name, term);

    /// <summary>Capture-avoiding substitution of the variable named <paramref name="variable"/> by <paramref name="term"/>.</summary>
    public static BooleanExpression Substitute(BooleanExpression formula, string variable, Expression term)
    {
        var termVariables = term.GetVariables();
        return Sub(formula);

        BooleanExpression Sub(BooleanExpression f)
        {
            switch (f)
            {
                case UnaryPredicateExpression u: return new UnaryPredicateExpression(u.PredicateName, u.Argument.Substitute(variable, term));
                case NaryPredicateExpression n: return new NaryPredicateExpression(n.PredicateName, n.Arguments.Select(a => a.Substitute(variable, term)).ToList());
            }
            if (Quantifier.TryMatch(f, out var q))
            {
                if (q.Variable == variable || !Free(q.Body).Contains(variable))
                {
                    return f;
                }

                var body = q.Body;
                var y = q.Variable;
                if (termVariables.Contains(y))
                {
                    var avoid = AllNames(body);
                    avoid.UnionWith(termVariables);
                    avoid.Add(variable);
                    var fresh = Fresh(y, avoid);
                    body = Substitute(body, y, new VariableExpression(fresh));
                    Steps.Add($"Rename the bound variable {y} to {fresh} so that {term} is not captured", rule: "capture-avoiding substitution");
                    y = fresh;
                }
                return q.With(y, Sub(body));
            }
            return MapChildren(f, Sub);
        }
    }

    #endregion

    #region Normal forms

    /// <summary>
    /// Negation normal form: eliminates $\Rightarrow$, $\Leftrightarrow$, $\oplus$ and pushes negations down to the atoms with
    /// De Morgan's laws, double negation and the quantifier negation laws $\neg\forall x\,\varphi \equiv \exists x\,\neg\varphi$,
    /// $\neg\exists x\,\varphi \equiv \forall x\,\neg\varphi$ (also for bounded quantifiers). The result is equivalent.
    /// </summary>
    public static BooleanExpression ToNegationNormalForm(BooleanExpression formula)
    {
        var result = Nnf(formula);
        Record("Negation normal form", "negation normal form", result);
        return result;
    }

    /// <summary>
    /// Prenex normal form $Q_1 x_1 \dots Q_k x_k\, \mu$ with a quantifier-free matrix $\mu$: negation normal form, bounded
    /// quantifiers expanded, bound variables renamed apart, then the quantifiers pulled out of $\wedge$ and $\vee$ from left to
    /// right. The result is equivalent to the input.
    /// </summary>
    public static BooleanExpression ToPrenexNormalForm(BooleanExpression formula) => ToPrenexNormalForm(formula, miniscope: false);

    /// <summary>
    /// Prenex normal form; with <paramref name="miniscope"/> the quantifiers are first pushed inward (<see cref="Miniscope"/>)
    /// and, when the prefixes of the two sides of $\wedge$ or $\vee$ are merged, existential quantifiers are placed before
    /// universal ones where the order of each side allows it. This keeps the prefix short and puts as few universal
    /// quantifiers as possible in front of each existential one. The result is equivalent to the input.
    /// </summary>
    public static BooleanExpression ToPrenexNormalForm(BooleanExpression formula, bool miniscope)
    {
        var g = miniscope ? Mini(Unbound(Nnf(formula))) : Unbound(Nnf(formula));
        g = RenameApart(g);
        var (prefix, matrix) = Pull(g, existentialsFirst: miniscope);
        var result = Build(prefix, matrix);
        Record("Prenex normal form", "prenex normal form", result);
        return result;
    }

    /// <summary>
    /// Miniscoping: negation normal form with every quantifier pushed as far inward as the laws
    /// $\forall x\,(\varphi \wedge \psi) \equiv \forall x\,\varphi \wedge \forall x\,\psi$,
    /// $\exists x\,(\varphi \vee \psi) \equiv \exists x\,\varphi \vee \exists x\,\psi$,
    /// $Q x\,(\varphi \circ \psi) \equiv \varphi \circ Q x\,\psi$ and $Q x\,\varphi \equiv \varphi$ (for $x \notin \mathrm{FV}(\varphi)$) allow;
    /// quantifiers of the same kind are exchanged ($Q x\, Q y\,\varphi \equiv Q y\, Q x\,\varphi$) when that lets the inner one move
    /// further in. Bounded quantifiers are expanded. The result is equivalent to the input.
    /// </summary>
    public static BooleanExpression Miniscope(BooleanExpression formula)
    {
        var result = Mini(Unbound(Nnf(formula)));
        Record("Miniscoped form", "miniscoping", result);
        return result;
    }

    /// <summary>
    /// Skolem normal form of a sentence: only universal quantifiers remain, every existential variable $y$ is replaced by a
    /// new function term $s(x_1, \dots, x_k)$ (a new constant if $k = 0$). The formula is first miniscoped
    /// (<see cref="Miniscope"/>), and the arguments $x_1, \dots, x_k$ are the universal variables in whose scope $\exists y\,\varphi$
    /// stands and that occur free in $\varphi$, so the Skolem functions get the smallest arity these rewrites allow. The result is
    /// equisatisfiable with the input, not equivalent. The new symbols are named <c>sk1</c>, <c>sk2</c>, … (skipping names
    /// already used).
    /// </summary>
    public static BooleanExpression Skolemize(BooleanExpression formula) => Skolemize(formula, miniscope: true);

    /// <summary>
    /// Skolem normal form; with <paramref name="miniscope"/> = <c>false</c> the classical variant: the prenex form
    /// (<see cref="ToPrenexNormalForm(BooleanExpression)"/>) with every existential variable replaced by a function of all
    /// universal variables in front of it.
    /// </summary>
    public static BooleanExpression Skolemize(BooleanExpression formula, bool miniscope)
    {
        if (miniscope)
        {
            return SkolemizeMiniscoped(formula);
        }

        var prenex = ToPrenexNormalForm(formula);
        var symbols = Symbols(prenex);
        var (prefix, matrix) = Pull(prenex, false);
        var universals = new List<(bool, string)>();
        int counter = 0;
        foreach (var (universal, x) in prefix)
        {
            if (universal) { universals.Add((true, x)); continue; }
            var skolem = SkolemTerm(symbols, ref counter, universals.Select(u => u.Item2));
            matrix = Substitute(matrix, x, skolem);
            ReportSkolem(x, skolem);
        }
        var result = Build(universals, matrix);
        Record("Skolem normal form", "Skolemisation", result);
        return result;
    }

    private static BooleanExpression SkolemizeMiniscoped(BooleanExpression formula)
    {
        var g = RenameApart(Miniscope(formula));
        var symbols = Symbols(g);
        int counter = 0;
        var universals = new List<string>();
        var skolemized = Visit(g);
        var (prefix, matrix) = Pull(skolemized, false);
        var result = Build(prefix, matrix);
        Record("Skolem normal form", "Skolemisation", result);
        return result;

        BooleanExpression Visit(BooleanExpression f)
        {
            if (!Quantifier.TryMatch(f, out var q))
            {
                return MapChildren(f, Visit);
            }

            if (q.Universal)
            {
                universals.Add(q.Variable);
                var body = Visit(q.Body);
                universals.RemoveAt(universals.Count - 1);
                return q.With(q.Variable, body);
            }
            var free = Free(q.Body);
            var skolem = SkolemTerm(symbols, ref counter, universals.Where(free.Contains));
            ReportSkolem(q.Variable, skolem);
            return Visit(Substitute(q.Body, q.Variable, skolem));
        }
    }

    private static Expression SkolemTerm(HashSet<string> symbols, ref int counter, IEnumerable<string> arguments)
    {
        string name;
        do
        {
            name = "sk" + ++counter;
        }
        while (symbols.Contains(name));
        symbols.Add(name);
        Expression[] args = [.. arguments.Select(u => (Expression)new VariableExpression(u))];
        return args.Length == 0 ? Term.Constant(name) : Term.Function(name, args);
    }

    private static void ReportSkolem(string x, Expression skolem)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Replace the existential variable {x} by {skolem}", $"{x} := {TermLatex(skolem)}", "Skolemisation");
        }
    }

    // miniscoping of a formula in negation normal form without bounded quantifiers
    private static BooleanExpression Mini(BooleanExpression f)
    {
        if (Quantifier.TryMatch(f, out var q))
        {
            return Push(q.Universal, q.Variable, Mini(q.Body));
        }

        return f switch
        {
            AndExpression a => new AndExpression(Mini(a.Left), Mini(a.Right)),
            OrExpression o => new OrExpression(Mini(o.Left), Mini(o.Right)),
            _ => f,
        };
    }

    // Q x body with body already miniscoped: push the quantifier as far in as possible
    private static BooleanExpression Push(bool universal, string x, BooleanExpression body)
    {
        string Q() => universal ? @"\forall" : @"\exists";
        if (!Free(body).Contains(x))
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Drop the quantifier over {x}: {x} does not occur",
                $@"{Q()} {x}\, \varphi \equiv \varphi \quad ({x} \notin \mathrm{{FV}}(\varphi))", "miniscoping");
            }

            return body;
        }
        bool isAnd = body is AndExpression;
        if (body is AndExpression or OrExpression)
        {
            var (l, r) = body is AndExpression a ? (a.Left, a.Right) : (((OrExpression)body).Left, ((OrExpression)body).Right);
            string op = isAnd ? @"\wedge" : @"\vee";
            if (universal == isAnd)
            {
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Distribute the quantifier over {x} over {(isAnd ? "∧" : "∨")}",
                        $@"{Q()} {x}\, (\varphi {op} \psi) \equiv {Q()} {x}\, \varphi {op} {Q()} {x}\, \psi", "miniscoping");
                }

                return Combine(isAnd, Push(universal, x, l), Push(universal, x, r));
            }
            var parts = new List<BooleanExpression>();
            Flatten(body, isAnd, parts);
            var with = parts.Where(p => Free(p).Contains(x)).ToList();
            var without = parts.Where(p => !Free(p).Contains(x)).ToList();
            if (without.Count == 0)
            {
                return Make(universal, x, body);
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Move the quantifier over {x} past the parts without {x}",
                    $@"{Q()} {x}\, (\varphi {op} \psi) \equiv \varphi {op} {Q()} {x}\, \psi \quad ({x} \notin \mathrm{{FV}}(\varphi))", "miniscoping");
            }

            var inner = with.Count == 1 ? Push(universal, x, with[0]) : Make(universal, x, with.Aggregate((p, s) => Combine(isAnd, p, s)));
            // keep the order of the parts: the quantified group takes the place of its first member
            int first = parts.FindIndex(p => Free(p).Contains(x));
            var ordered = parts.Select((p, i) => (Part: p, Index: i))
                .Where(t => t.Index == first || !Free(t.Part).Contains(x))
                .Select(t => t.Index == first ? inner : t.Part);
            return ordered.Aggregate((p, s) => Combine(isAnd, p, s));
        }
        if (Quantifier.TryMatch(body, out var q) && q.Universal == universal)
        {
            // Q x Q y phi == Q y Q x phi: try to move x further in below y
            var inner = Push(universal, x, q.Body);
            if (inner.Equals(Make(universal, x, q.Body)))
            {
                return Make(universal, x, body);
            }

            return Push(q.Universal, q.Variable, inner);
        }
        return Make(universal, x, body);
    }

    private static void Flatten(BooleanExpression f, bool isAnd, List<BooleanExpression> parts)
    {
        if (isAnd && f is AndExpression a) { Flatten(a.Left, true, parts); Flatten(a.Right, true, parts); }
        else if (!isAnd && f is OrExpression o) { Flatten(o.Left, false, parts); Flatten(o.Right, false, parts); }
        else
        {
            parts.Add(f);
        }
    }

    private static BooleanExpression Combine(bool isAnd, BooleanExpression l, BooleanExpression r)
        => isAnd ? new AndExpression(l, r) : new OrExpression(l, r);

    private static BooleanExpression Make(bool universal, string x, BooleanExpression body)
    {
        var v = new VariableExpression(x);
        return universal ? PredicateExpression.ForAll(v, body) : PredicateExpression.Exists(v, body);
    }

    private static BooleanExpression Nnf(BooleanExpression f)
    {
        switch (f)
        {
            case NotExpression n: return Neg(n.Operand);
            case AndExpression a: return new AndExpression(Nnf(a.Left), Nnf(a.Right));
            case OrExpression o: return new OrExpression(Nnf(o.Left), Nnf(o.Right));
            case ImpliesExpression i:
                return Recorded("Eliminate the implication", "implication", new OrExpression(Neg(i.Antecedent), Nnf(i.Consequent)));
            case IffExpression e:
                return Recorded("Eliminate the equivalence", "equivalence",
                    new AndExpression(new OrExpression(Neg(e.Left), Nnf(e.Right)), new OrExpression(Nnf(e.Left), Neg(e.Right))));
            case XorExpression x:
                return Recorded("Eliminate the exclusive or", "exclusive or",
                    new OrExpression(new AndExpression(Nnf(x.Left), Neg(x.Right)), new AndExpression(Neg(x.Left), Nnf(x.Right))));
        }
        if (Quantifier.TryMatch(f, out var q))
        {
            return q.With(q.Variable, Nnf(q.Body));
        }

        return f;
    }

    // NNF of the negation of f
    private static BooleanExpression Neg(BooleanExpression f)
    {
        switch (f)
        {
            case BooleanConstant c: return BooleanExpression.Constant(!c.Value);
            case NotExpression n: return Recorded("Remove a double negation", "double negation", Nnf(n.Operand));
            case AndExpression a: return Recorded("De Morgan", "De Morgan", new OrExpression(Neg(a.Left), Neg(a.Right)));
            case OrExpression o: return Recorded("De Morgan", "De Morgan", new AndExpression(Neg(o.Left), Neg(o.Right)));
            case ImpliesExpression i: return Recorded("Negate the implication", "implication", new AndExpression(Nnf(i.Antecedent), Neg(i.Consequent)));
            case IffExpression e:
                return Recorded("Negate the equivalence", "equivalence",
                    new OrExpression(new AndExpression(Nnf(e.Left), Neg(e.Right)), new AndExpression(Neg(e.Left), Nnf(e.Right))));
            case XorExpression x:
                return Recorded("Negate the exclusive or", "exclusive or",
                    new AndExpression(new OrExpression(Neg(x.Left), Nnf(x.Right)), new OrExpression(Nnf(x.Left), Neg(x.Right))));
        }
        if (Quantifier.TryMatch(f, out var q))
        {
            return Recorded(q.Universal ? "Negate the universal quantifier" : "Negate the existential quantifier",
                "quantifier negation", q.Flip(Neg(q.Body)));
        }

        return new NotExpression(f);
    }

    // forall x in S phi = forall x (not S(x) or phi); exists x in S phi = exists x (S(x) and phi)
    private static BooleanExpression Unbound(BooleanExpression f)
    {
        if (Quantifier.TryMatch(f, out var q))
        {
            var body = Unbound(q.Body);
            if (q.Domain is null)
            {
                return q.With(q.Variable, body);
            }

            var member = new UnaryPredicateExpression(NameOf(q.Domain), new VariableExpression(q.Variable));
            var x = new VariableExpression(q.Variable);
            return Recorded("Expand the bounded quantifier", "bounded quantifier", q.Universal
                ? PredicateExpression.ForAll(x, new OrExpression(new NotExpression(member), body))
                : PredicateExpression.Exists(x, new AndExpression(member, body)));
        }
        return MapChildren(f, Unbound);
    }

    private static BooleanExpression RenameApart(BooleanExpression formula)
    {
        var used = new HashSet<string>(Free(formula));
        var avoid = AllNames(formula);
        return Visit(formula);

        BooleanExpression Visit(BooleanExpression f)
        {
            if (!Quantifier.TryMatch(f, out var q))
            {
                return MapChildren(f, Visit);
            }

            var y = q.Variable;
            var body = q.Body;
            if (used.Contains(y))
            {
                var fresh = Fresh(y, avoid);
                avoid.Add(fresh);
                body = Substitute(body, y, new VariableExpression(fresh));
                Steps.Add($"Rename the bound variable {y} to {fresh} (variables apart)", rule: "renaming of bound variables");
                y = fresh;
            }
            used.Add(y);
            return q.With(y, Visit(body));
        }
    }

    private static (List<(bool Universal, string Variable)> Prefix, BooleanExpression Matrix) Pull(BooleanExpression f, bool existentialsFirst)
    {
        if (Quantifier.TryMatch(f, out var q))
        {
            var (prefix, matrix) = Pull(q.Body, existentialsFirst);
            prefix.Insert(0, (q.Universal, q.Variable));
            return (prefix, matrix);
        }
        if (f is AndExpression or OrExpression)
        {
            var (l, r) = f is AndExpression a ? (a.Left, a.Right) : (((OrExpression)f).Left, ((OrExpression)f).Right);
            var (pl, ml) = Pull(l, existentialsFirst);
            var (pr, mr) = Pull(r, existentialsFirst);
            BooleanExpression matrix = f is AndExpression ? new AndExpression(ml, mr) : new OrExpression(ml, mr);
            if (pl.Count + pr.Count > 0 && Steps.IsRecording)
            {
                string op = f is AndExpression ? @"\wedge" : @"\vee";
                Steps.AddFormula($"Pull {pl.Count + pr.Count} quantifier(s) out of {(f is AndExpression ? "∧" : "∨")}",
                    $@"(Q x\, \varphi) {op} \psi \equiv Q x\, (\varphi {op} \psi) \quad (x \notin \mathrm{{FV}}(\psi))", "prenex rule");
            }
            if (!existentialsFirst) { pl.AddRange(pr); return (pl, matrix); }
            // the two prefixes bind different variables that are not free on the other side, so any interleaving that keeps
            // the order of each side is equivalent; take existential quantifiers first
            var merged = new List<(bool Universal, string Variable)>(pl.Count + pr.Count);
            int i = 0, j = 0;
            while (i < pl.Count || j < pr.Count)
            {
                if (i < pl.Count && !pl[i].Universal)
                {
                    merged.Add(pl[i++]);
                }
                else if (j < pr.Count && !pr[j].Universal)
                {
                    merged.Add(pr[j++]);
                }
                else if (i < pl.Count)
                {
                    merged.Add(pl[i++]);
                }
                else
                {
                    merged.Add(pr[j++]);
                }
            }
            return (merged, matrix);
        }
        return ([], f);
    }

    private static BooleanExpression Build(IEnumerable<(bool Universal, string Variable)> prefix, BooleanExpression matrix)
    {
        var result = matrix;
        foreach (var (universal, x) in prefix.Reverse())
        {
            var v = new VariableExpression(x);
            result = universal ? PredicateExpression.ForAll(v, result) : PredicateExpression.Exists(v, result);
        }
        return result;
    }

    #endregion

    #region Helpers

    internal static string NameOf(Expression variable) => variable is VariableExpression v
        ? v.Name
        : throw new ArgumentException($"A quantifier binds a variable, not {variable}.", nameof(variable));

    private static string Fresh(string baseName, ISet<string> avoid)
    {
        for (int i = 1; ; i++)
        {
            var candidate = baseName + i;
            if (!avoid.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    internal static HashSet<string> Symbols(BooleanExpression formula)
    {
        var symbols = AllNames(formula);
        Visit(formula);
        return symbols;

        void Visit(BooleanExpression f)
        {
            switch (f)
            {
                case UnaryPredicateExpression u: symbols.Add(u.PredicateName); Terms(u.Argument); return;
                case NaryPredicateExpression n: symbols.Add(n.PredicateName); n.Arguments.ToList().ForEach(Terms); return;
                case BooleanVariable b: symbols.Add(b.Name); return;
            }
            if (Quantifier.TryMatch(f, out var q)) { Visit(q.Body); return; }
            foreach (var c in Children(f))
            {
                Visit(c);
            }
        }

        void Terms(Expression t)
        {
            if (t is FunctionTerm ft)
            {
                symbols.Add(ft.Name);
            }

            if (t is FunctionExpression fe)
            {
                symbols.Add(fe.FunctionName);
            }

            foreach (var c in t.GetChildren())
            {
                Terms(c);
            }
        }
    }

    private static bool ContainsQuantifier(BooleanExpression f)
        => Quantifier.TryMatch(f, out _) || Children(f).Any(ContainsQuantifier);

    private static IEnumerable<BooleanExpression> Children(BooleanExpression f) => f switch
    {
        NotExpression n => [n.Operand],
        AndExpression a => [a.Left, a.Right],
        OrExpression o => [o.Left, o.Right],
        XorExpression x => [x.Left, x.Right],
        ImpliesExpression i => [i.Antecedent, i.Consequent],
        IffExpression e => [e.Left, e.Right],
        _ when Quantifier.TryMatch(f, out var q) => [q.Body],
        _ => [],
    };

    private static BooleanExpression MapChildren(BooleanExpression f, Func<BooleanExpression, BooleanExpression> map) => f switch
    {
        NotExpression n => new NotExpression(map(n.Operand)),
        AndExpression a => new AndExpression(map(a.Left), map(a.Right)),
        OrExpression o => new OrExpression(map(o.Left), map(o.Right)),
        XorExpression x => new XorExpression(map(x.Left), map(x.Right)),
        ImpliesExpression i => new ImpliesExpression(map(i.Antecedent), map(i.Consequent)),
        IffExpression e => new IffExpression(map(e.Left), map(e.Right)),
        _ when Quantifier.TryMatch(f, out var q) => q.With(q.Variable, map(q.Body)),
        _ => f,
    };

    private static BooleanExpression Recorded(string description, string rule, BooleanExpression result)
    {
        Record(description, rule, result);
        return result;
    }

    private static void Record(string description, string rule, BooleanExpression result)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(description, BooleanNormalForms.ToLatex(result), rule);
        }
    }

    /// <summary>LaTeX of a term: variables, function terms $f(t_1, \dots, t_n)$, otherwise the Core formatter.</summary>
    internal static string TermLatex(Expression term) => term switch
    {
        VariableExpression v => v.Name,
        FunctionTerm { Arguments.Count: 0 } c => c.Name,
        FunctionTerm f => $@"{f.Name}\left({string.Join(", ", f.Arguments.Select(TermLatex))}\right)",
        _ => LatexFormatter.Format(term),
    };

    /// <summary>A quantifier node in a uniform view (kind, variable, optional bounding set, body).</summary>
    internal readonly record struct Quantifier(bool Universal, string Variable, Expression? Domain, BooleanExpression Body)
    {
        public static bool TryMatch(BooleanExpression f, out Quantifier q)
        {
            switch (f)
            {
                case UniversalQuantifierExpression u: q = new(true, NameOf(u.BoundVariable), null, u.Predicate); return true;
                case ExistentialQuantifierExpression e: q = new(false, NameOf(e.BoundVariable), null, e.Predicate); return true;
                case BoundedUniversalQuantifierExpression bu: q = new(true, NameOf(bu.BoundVariable), bu.Domain, bu.Predicate); return true;
                case BoundedExistentialQuantifierExpression be: q = new(false, NameOf(be.BoundVariable), be.Domain, be.Predicate); return true;
                default: q = default; return false;
            }
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>

        public BooleanExpression With(VariableExpression variable, BooleanExpression body)

            => With(variable.Name, body);


        public BooleanExpression With(string variable, BooleanExpression body) => Make(Universal, variable, body);

        public BooleanExpression Flip(BooleanExpression body) => Make(!Universal, Variable, body);

        private BooleanExpression Make(bool universal, string variable, BooleanExpression body)
        {
            var v = new VariableExpression(variable);
            return Domain is null
                ? universal ? PredicateExpression.ForAll(v, body) : PredicateExpression.Exists(v, body)
                : universal ? PredicateExpression.ForAllIn(v, Domain, body) : PredicateExpression.ExistsIn(v, Domain, body);
        }
    }

    #endregion
}
