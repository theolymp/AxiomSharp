using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Logic;

/// <summary>
/// Rewriting of Boolean expressions: negation normal form, disjunctive and conjunctive normal forms derived by
/// rewriting (not from the truth table), a stronger <see cref="Simplify"/> and LaTeX output. Every transformation
/// reports its rule applications through <see cref="Steps"/>. Opaque nodes (such as predicates and quantifiers)
/// are treated as atoms.
/// </summary>
public static class BooleanNormalForms
{
    // ------------------------------------------------------------------------------------------ LaTeX

    /// <summary>
    /// LaTeX of a Boolean expression: $\neg p$, $p \wedge q$, $p \vee q$, $p \oplus q$, $p \Rightarrow q$,
    /// $p \Leftrightarrow q$; chains of the same associative connective are not parenthesized.
    /// </summary>
    public static string ToLatex(BooleanExpression expression) => Latex(expression, 0);

    // precedence: higher binds tighter
    private static int Prec(BooleanExpression e) => e switch
    {
        ImpliesExpression or IffExpression => 1,
        UniversalQuantifierExpression or ExistentialQuantifierExpression
            or BoundedUniversalQuantifierExpression or BoundedExistentialQuantifierExpression => 1,
        XorExpression => 2,
        OrExpression => 3,
        AndExpression => 4,
        NotExpression => 5,
        _ => 6,
    };

    private static string Latex(BooleanExpression e, int parentPrec)
    {
        string text = e switch
        {
            BooleanConstant c => c.Value ? @"\top" : @"\bot",
            BooleanVariable v => v.Name,
            NotExpression n => @"\neg " + Latex(n.Operand, IsQuantifier(n.Operand) ? 0 : 5),
            AndExpression => string.Join(@" \wedge ", Flatten<AndExpression>(e).Select(x => Latex(x, 4))),
            OrExpression => string.Join(@" \vee ", Flatten<OrExpression>(e).Select(x => Latex(x, 3))),
            XorExpression x => Latex(x.Left, 2) + @" \oplus " + Latex(x.Right, 2),
            ImpliesExpression i => Latex(i.Antecedent, 2) + @" \Rightarrow " + Latex(i.Consequent, 2),
            IffExpression i => Latex(i.Left, 2) + @" \Leftrightarrow " + Latex(i.Right, 2),
            UnaryPredicateExpression u => $@"{u.PredicateName}\left({PredicateLogic.TermLatex(u.Argument)}\right)",
            NaryPredicateExpression { PredicateName: "=", Arguments.Count: 2 } eq
                => $"{PredicateLogic.TermLatex(eq.Arguments[0])} = {PredicateLogic.TermLatex(eq.Arguments[1])}",
            NaryPredicateExpression np => $@"{np.PredicateName}\left({string.Join(", ", np.Arguments.Select(PredicateLogic.TermLatex))}\right)",
            UniversalQuantifierExpression q => $@"\forall {PredicateLogic.TermLatex(q.BoundVariable)}\, {Body(q.Predicate)}",
            ExistentialQuantifierExpression q => $@"\exists {PredicateLogic.TermLatex(q.BoundVariable)}\, {Body(q.Predicate)}",
            BoundedUniversalQuantifierExpression q
                => $@"\forall {PredicateLogic.TermLatex(q.BoundVariable)} \in {PredicateLogic.TermLatex(q.Domain)}\, {Body(q.Predicate)}",
            BoundedExistentialQuantifierExpression q
                => $@"\exists {PredicateLogic.TermLatex(q.BoundVariable)} \in {PredicateLogic.TermLatex(q.Domain)}\, {Body(q.Predicate)}",
            _ => @"\mathrm{" + e.ToString().Replace("_", @"\_") + "}",
        };
        return Prec(e) <= parentPrec && Prec(e) < 6 ? $@"\left({text}\right)" : text;
    }

    private static bool IsQuantifier(BooleanExpression e) => e is UniversalQuantifierExpression or ExistentialQuantifierExpression
        or BoundedUniversalQuantifierExpression or BoundedExistentialQuantifierExpression;

    // the body of a quantifier: nested quantifiers and atoms without, connectives with parentheses
    private static string Body(BooleanExpression body) => Latex(body, IsQuantifier(body) ? 0 : 5);

    // ------------------------------------------------------------------------------------------ helpers

    private static List<BooleanExpression> Flatten<T>(BooleanExpression e) where T : BooleanExpression
    {
        var result = new List<BooleanExpression>();
        void Visit(BooleanExpression x)
        {
            switch (x)
            {
                case AndExpression a when typeof(T) == typeof(AndExpression): Visit(a.Left); Visit(a.Right); break;
                case OrExpression o when typeof(T) == typeof(OrExpression): Visit(o.Left); Visit(o.Right); break;
                default: result.Add(x); break;
            }
        }
        Visit(e);
        return result;
    }

    private static BooleanExpression Join<T>(IReadOnlyList<BooleanExpression> operands) where T : BooleanExpression
    {
        bool and = typeof(T) == typeof(AndExpression);
        if (operands.Count == 0)
        {
            return and ? BooleanExpression.True : BooleanExpression.False;
        }

        var result = operands[0];
        for (int i = 1; i < operands.Count; i++)
        {
            result = and ? new AndExpression(result, operands[i]) : new OrExpression(result, operands[i]);
        }

        return result;
    }

    private static void Record(string description, string rule, BooleanExpression result)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(description, ToLatex(result), rule);
        }
    }

    // ------------------------------------------------------------------------------------------ NNF

    /// <summary>
    /// Negation normal form: $\Rightarrow$, $\Leftrightarrow$ and $\oplus$ are eliminated, negations are pushed
    /// down to the atoms by De Morgan's laws and double negations are removed. Constants are folded under negation.
    /// </summary>
    public static BooleanExpression ToNegationNormalForm(BooleanExpression expression)
    {
        using var section = Steps.Section("Negation normal form");
        return Nnf(expression, false);
    }

    private static BooleanExpression Nnf(BooleanExpression e, bool negate)
    {
        switch (e)
        {
            case BooleanConstant c:
                return BooleanExpression.Constant(c.Value ^ negate);
            case NotExpression n:
                if (!negate && Steps.IsRecording && n.Operand is NotExpression)
                {
                    Steps.AddFormula("Remove a double negation", ToLatex(n), "double negation");
                }

                return Nnf(n.Operand, !negate);
            case AndExpression a:
                {
                    var l = Nnf(a.Left, negate);
                    var r = Nnf(a.Right, negate);
                    if (negate)
                    {
                        var result = new OrExpression(l, r);
                        Record("De Morgan: the negation of a conjunction is a disjunction of negations", "De Morgan", result);
                        return result;
                    }
                    return new AndExpression(l, r);
                }
            case OrExpression o:
                {
                    var l = Nnf(o.Left, negate);
                    var r = Nnf(o.Right, negate);
                    if (negate)
                    {
                        var result = new AndExpression(l, r);
                        Record("De Morgan: the negation of a disjunction is a conjunction of negations", "De Morgan", result);
                        return result;
                    }
                    return new OrExpression(l, r);
                }
            case ImpliesExpression i:
                {
                    // a => b  ==  not a or b
                    var rewritten = new OrExpression(new NotExpression(i.Antecedent), i.Consequent);
                    Record("Eliminate the implication", "a => b = not a or b", rewritten);
                    return Nnf(rewritten, negate);
                }
            case IffExpression i:
                {
                    // a <=> b  ==  (a and b) or (not a and not b)
                    var rewritten = new OrExpression(new AndExpression(i.Left, i.Right),
                        new AndExpression(new NotExpression(i.Left), new NotExpression(i.Right)));
                    Record("Eliminate the equivalence", "a <=> b = (a and b) or (not a and not b)", rewritten);
                    return Nnf(rewritten, negate);
                }
            case XorExpression x:
                {
                    // a xor b  ==  (a and not b) or (not a and b)
                    var rewritten = new OrExpression(new AndExpression(x.Left, new NotExpression(x.Right)),
                        new AndExpression(new NotExpression(x.Left), x.Right));
                    Record("Eliminate the exclusive or", "a xor b = (a and not b) or (not a and b)", rewritten);
                    return Nnf(rewritten, negate);
                }
            default:
                return negate ? new NotExpression(e) : e; // atom (variable or opaque node)
        }
    }

    // ------------------------------------------------------------------------------------------ DNF / CNF

    private readonly record struct Literal(BooleanExpression Atom, bool Negated)
    {
        public Literal Complement => this with { Negated = !Negated };
        public BooleanExpression ToExpression() => Negated ? new NotExpression(Atom) : Atom;
    }

    /// <summary>
    /// Disjunctive normal form by rewriting: NNF, distribution of $\wedge$ over $\vee$, removal of contradictory
    /// terms $p \wedge \neg p$ and of terms absorbed by shorter ones ($p \vee (p \wedge q) = p$). The result is a
    /// disjunction of conjunctions of literals ($\bot$ if every term vanishes, $\top$ for the empty conjunction).
    /// </summary>
    public static BooleanExpression ToDNF(BooleanExpression expression) => ToNormalForm(expression, dnf: true);

    /// <summary>
    /// Conjunctive normal form by rewriting: the dual of <see cref="ToDNF"/> with removal of tautological clauses
    /// $p \vee \neg p$ and of clauses absorbed by shorter ones.
    /// </summary>
    public static BooleanExpression ToCNF(BooleanExpression expression) => ToNormalForm(expression, dnf: false);

    private static BooleanExpression ToNormalForm(BooleanExpression expression, bool dnf)
    {
        using var section = Steps.Section(dnf ? "Disjunctive normal form" : "Conjunctive normal form");
        var nnf = ToNegationNormalForm(NormalizeQuantifierBodies(expression, dnf));
        var groups = Normalize(nnf, dnf);

        // groups: outer connective (or for DNF) over inner groups (and for DNF) of literals
        var inner = groups.Select(g => g.Count == 0
                ? (dnf ? BooleanExpression.True : BooleanExpression.False)
                : Join2(g.Select(l => l.ToExpression()).ToList(), dnf ? typeof(AndExpression) : typeof(OrExpression)))
            .ToList();
        var result = inner.Count == 0
            ? (dnf ? BooleanExpression.False : BooleanExpression.True)
            : Join2(inner, dnf ? typeof(OrExpression) : typeof(AndExpression));
        Record(dnf ? "Distribute, drop contradictions and absorbed terms" : "Distribute, drop tautologies and absorbed clauses",
            dnf ? "distributive law, absorption" : "distributive law, absorption", result);
        return result;
    }

    private static BooleanExpression Join2(IReadOnlyList<BooleanExpression> operands, Type connective)
        => connective == typeof(AndExpression) ? Join<AndExpression>(operands) : Join<OrExpression>(operands);

    /// <summary>
    /// Returns the groups of literals: for DNF the terms of the disjunction, for CNF the clauses of the conjunction.
    /// </summary>
    private static List<List<Literal>> Normalize(BooleanExpression nnf, bool dnf)
    {
        switch (nnf)
        {
            case BooleanConstant c:
                // DNF: TRUE = one empty term, FALSE = no term; CNF: the reverse
                return c.Value == dnf ? [[]] : [];
            case NotExpression n:
                return [[new Literal(n.Operand, true)]];
            case AndExpression a:
                return dnf ? Product(a.Left, a.Right, true) : Union(a.Left, a.Right, false);
            case OrExpression o:
                return dnf ? Union(o.Left, o.Right, true) : Product(o.Left, o.Right, false);
            default:
                return [[new Literal(nnf, false)]];
        }

        List<List<Literal>> Union(BooleanExpression l, BooleanExpression r, bool d)
        {
            var all = Normalize(l, d).Concat(Normalize(r, d)).ToList();
            return Absorb(all);
        }

        List<List<Literal>> Product(BooleanExpression l, BooleanExpression r, bool d)
        {
            var left = Normalize(l, d);
            var right = Normalize(r, d);
            var result = new List<List<Literal>>();
            foreach (var x in left)
            {
                foreach (var y in right)
                {
                    var merged = new List<Literal>(x);
                    foreach (var lit in y)
                    {
                        if (!merged.Contains(lit))
                        {
                            merged.Add(lit);
                        }
                    }

                    if (IsContradictory(merged))
                    {
                        continue; // p and not p (DNF) / p or not p (CNF)
                    }

                    result.Add(merged);
                }
            }

            return Absorb(result);
        }
    }

    private static bool IsContradictory(List<Literal> literals)
        => literals.Any(l => literals.Contains(l.Complement));

    /// <summary>Removes duplicate groups and groups that are supersets of another group (absorption).</summary>
    private static List<List<Literal>> Absorb(List<List<Literal>> groups)
    {
        var result = new List<List<Literal>>();
        foreach (var g in groups)
        {
            if (result.Any(existing => existing.All(g.Contains)))
            {
                continue;   // g is absorbed by (or equals) an earlier group
            }

            result.RemoveAll(existing => g.All(existing.Contains));          // g absorbs earlier groups
            result.Add(g);
        }
        return result;
    }

    // ------------------------------------------------------------------------------------------ Simplify

    /// <summary>
    /// Simplifies with the laws of Boolean algebra: constants (identity, annihilator), idempotence, complement,
    /// double negation, absorption ($p \vee (p \wedge q) = p$, $p \wedge (p \vee q) = p$), the "negated absorption"
    /// $p \vee (\neg p \wedge q) = p \vee q$ and its dual, and the local laws of $\oplus$, $\Rightarrow$ and
    /// $\Leftrightarrow$. Chains of $\wedge$ and $\vee$ are treated as sets. The result is equivalent to the input
    /// and never larger, but not necessarily minimal; use <see cref="QuineMcCluskey"/> for minimal forms.
    /// </summary>
    public static BooleanExpression Simplify(BooleanExpression expression)
    {
        var result = SimplifyNode(expression);
        if (!result.Equals(expression))
        {
            Record("Simplified expression", "Boolean algebra laws", result);
        }

        return result;
    }

    private static BooleanExpression SimplifyNode(BooleanExpression e)
    {
        switch (e)
        {
            case NotExpression n:
                {
                    var operand = SimplifyNode(n.Operand);
                    if (operand is NotExpression nn)
                    {
                        return nn.Operand;                     // double negation
                    }

                    if (operand is BooleanConstant c)
                    {
                        return BooleanExpression.Constant(!c.Value);
                    }

                    return ReferenceEquals(operand, n.Operand) || operand.Equals(n.Operand) ? n : new NotExpression(operand);
                }
            case AndExpression a:
                return SimplifyChain(new AndExpression(SimplifyNode(a.Left), SimplifyNode(a.Right)), true);
            case OrExpression o:
                return SimplifyChain(new OrExpression(SimplifyNode(o.Left), SimplifyNode(o.Right)), false);
            case XorExpression x:
                return SimplifyXor(SimplifyNode(x.Left), SimplifyNode(x.Right));
            case ImpliesExpression i:
                return SimplifyImplies(SimplifyNode(i.Antecedent), SimplifyNode(i.Consequent));
            case IffExpression i:
                return SimplifyIff(SimplifyNode(i.Left), SimplifyNode(i.Right));
            default:
                return PredicateLogic.Quantifier.TryMatch(e, out var q) ? SimplifyQuantifier(e, q) : e;
        }
    }

    // Q x φ: simplify the body; over a (non-empty) domain ∀x c = ∃x c = c for a constant c and Q x φ = φ if x is not free
    // in φ; a bounded ∀x∈S true is true and ∃x∈S false is false.
    private static BooleanExpression SimplifyQuantifier(BooleanExpression e, PredicateLogic.Quantifier q)
    {
        var body = SimplifyNode(q.Body);
        if (body is BooleanConstant c && (q.Domain is null || c.Value == q.Universal))
        {
            return c;
        }

        if (q.Domain is null && !PredicateLogic.FreeVariables(body).Contains(q.Variable))
        {
            return body;
        }

        return body.Equals(q.Body) ? e : q.With(q.Variable, body);
    }

    // normal forms inside the bodies of quantifiers (the quantified formulas themselves stay atoms of the outer form)
    private static BooleanExpression NormalizeQuantifierBodies(BooleanExpression e, bool dnf) => e switch
    {
        NotExpression n => new NotExpression(NormalizeQuantifierBodies(n.Operand, dnf)),
        AndExpression a => new AndExpression(NormalizeQuantifierBodies(a.Left, dnf), NormalizeQuantifierBodies(a.Right, dnf)),
        OrExpression o => new OrExpression(NormalizeQuantifierBodies(o.Left, dnf), NormalizeQuantifierBodies(o.Right, dnf)),
        XorExpression x => new XorExpression(NormalizeQuantifierBodies(x.Left, dnf), NormalizeQuantifierBodies(x.Right, dnf)),
        ImpliesExpression i => new ImpliesExpression(NormalizeQuantifierBodies(i.Antecedent, dnf), NormalizeQuantifierBodies(i.Consequent, dnf)),
        IffExpression i => new IffExpression(NormalizeQuantifierBodies(i.Left, dnf), NormalizeQuantifierBodies(i.Right, dnf)),
        _ when PredicateLogic.Quantifier.TryMatch(e, out var q) => q.With(q.Variable, ToNormalForm(q.Body, dnf)),
        _ => e,
    };

    private static BooleanExpression Neg(BooleanExpression e) => SimplifyNode(new NotExpression(e));

    private static bool IsComplementPair(BooleanExpression a, BooleanExpression b)
        => (a is NotExpression na && na.Operand.Equals(b)) || (b is NotExpression nb && nb.Operand.Equals(a));

    private static BooleanExpression SimplifyChain(BooleanExpression node, bool and)
    {
        var operands = and ? Flatten<AndExpression>(node) : Flatten<OrExpression>(node);
        var original = operands.ToList();
        var identity = BooleanExpression.Constant(and);      // TRUE for and, FALSE for or
        var absorbing = BooleanExpression.Constant(!and);    // FALSE for and, TRUE for or

        // constants, duplicates
        var list = new List<BooleanExpression>();
        foreach (var x in operands)
        {
            if (x.Equals(absorbing))
            {
                return absorbing;
            }

            if (x.Equals(identity) || list.Contains(x))
            {
                continue;
            }

            list.Add(x);
        }

        // complement: p and not p / p or not p
        for (int i = 0; i < list.Count; i++)
        {
            for (int j = i + 1; j < list.Count; j++)
            {
                if (IsComplementPair(list[i], list[j]))
                {
                    return absorbing;
                }
            }
        }

        // absorption: p or (p and q) = p; p and (p or q) = p   (dual operands are those of the other connective)
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = 0; i < list.Count && !changed; i++)
            {
                var inner = DualOperands(list[i], and);
                if (inner is null)
                {
                    continue;
                }
                // absorbed by another operand that appears among the inner operands
                if (list.Where((_, k) => k != i).Any(other => inner.Contains(other)))
                {
                    list.RemoveAt(i);
                    changed = true;
                    break;
                }
                // negated absorption: p or (not p and q) = p or q
                for (int k = 0; k < list.Count && !changed; k++)
                {
                    if (k == i)
                    {
                        continue;
                    }

                    var idx = inner.FindIndex(y => IsComplementPair(y, list[k]));
                    if (idx < 0)
                    {
                        continue;
                    }

                    var rest = inner.Where((_, m) => m != idx).ToList();
                    list[i] = and ? Join<OrExpression>(rest) : Join<AndExpression>(rest);
                    list[i] = SimplifyNode(list[i]);
                    changed = true;
                }
            }
            if (changed)
            {
                var flat = new List<BooleanExpression>();
                foreach (var x in list)
                {
                    foreach (var y in and ? Flatten<AndExpression>(x) : Flatten<OrExpression>(x))
                    {
                        if (y.Equals(absorbing))
                        {
                            return absorbing;
                        }

                        if (!y.Equals(identity) && !flat.Contains(y))
                        {
                            flat.Add(y);
                        }
                    }
                }
                list = flat;
            }
        }

        if (list.Count == original.Count && list.SequenceEqual(original))
        {
            return node; // nothing to do: keep the original association
        }

        return and ? Join<AndExpression>(list) : Join<OrExpression>(list);
    }

    /// <summary>For an operand of an AND chain returns the operands of its OR, and vice versa; null for other nodes.</summary>
    private static List<BooleanExpression>? DualOperands(BooleanExpression x, bool inAnd)
        => inAnd ? (x is OrExpression ? Flatten<OrExpression>(x) : null)
                 : (x is AndExpression ? Flatten<AndExpression>(x) : null);

    private static BooleanExpression SimplifyXor(BooleanExpression left, BooleanExpression right)
    {
        if (left is BooleanConstant { Value: false })
        {
            return right;
        }

        if (right is BooleanConstant { Value: false })
        {
            return left;
        }

        if (left is BooleanConstant { Value: true })
        {
            return Neg(right);
        }

        if (right is BooleanConstant { Value: true })
        {
            return Neg(left);
        }

        if (left.Equals(right))
        {
            return BooleanExpression.False;
        }

        if (IsComplementPair(left, right))
        {
            return BooleanExpression.True;
        }

        return new XorExpression(left, right);
    }

    private static BooleanExpression SimplifyImplies(BooleanExpression a, BooleanExpression c)
    {
        if (a is BooleanConstant { Value: false })
        {
            return BooleanExpression.True;
        }

        if (a is BooleanConstant { Value: true })
        {
            return c;
        }

        if (c is BooleanConstant { Value: true })
        {
            return BooleanExpression.True;
        }

        if (c is BooleanConstant { Value: false })
        {
            return Neg(a);
        }

        if (a.Equals(c))
        {
            return BooleanExpression.True;
        }

        return new ImpliesExpression(a, c);
    }

    private static BooleanExpression SimplifyIff(BooleanExpression left, BooleanExpression right)
    {
        if (left.Equals(right))
        {
            return BooleanExpression.True;
        }

        if (left is BooleanConstant { Value: true })
        {
            return right;
        }

        if (right is BooleanConstant { Value: true })
        {
            return left;
        }

        if (left is BooleanConstant { Value: false })
        {
            return Neg(right);
        }

        if (right is BooleanConstant { Value: false })
        {
            return Neg(left);
        }

        if (IsComplementPair(left, right))
        {
            return BooleanExpression.False;
        }

        return new IffExpression(left, right);
    }
}
