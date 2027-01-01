using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Logic;

/// <summary>A literal $P(t_1, \dots, t_n)$ or $\neg P(t_1, \dots, t_n)$ of a first-order clause (a propositional variable is a 0-ary predicate).</summary>
/// <param name="Positive"><c>false</c> for a negated atom.</param>
/// <param name="Predicate">The predicate symbol.</param>
/// <param name="Arguments">The argument terms.</param>
public sealed record ClauseLiteral(bool Positive, string Predicate, ImmutableArray<Expression> Arguments) : IMathFormattable
{
    /// <summary>Structural equality: sign, symbol and equal argument terms.</summary>
    public bool Equals(ClauseLiteral? other) =>
        other is not null && Positive == other.Positive && Predicate == other.Predicate && Arguments.SequenceEqual(other.Arguments);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Positive, Predicate, Arguments.Length);

    /// <summary>The literal with the opposite sign.</summary>
    public ClauseLiteral Negate() => this with { Positive = !Positive };

    /// <summary>LaTeX form, e.g. $\neg P\left(x, f\left(a\right)\right)$.</summary>
    public string ToLatex()
    {
        var atom = Predicate == "=" && Arguments.Length == 2
            ? $"{PredicateLogic.TermLatex(Arguments[0])} = {PredicateLogic.TermLatex(Arguments[1])}"
            : Arguments.Length == 0 ? Predicate : $@"{Predicate}\left({string.Join(", ", Arguments.Select(PredicateLogic.TermLatex))}\right)";
        return Positive ? atom : $@"\neg {atom}";
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var atom = Arguments.Length == 0 ? Predicate : $"{Predicate}({string.Join(", ", Arguments)})";
        return Positive ? atom : "¬" + atom;
    }
}

/// <summary>
/// A clause: the disjunction $L_1 \vee \dots \vee L_k$ of its literals, with its free variables implicitly universally
/// quantified. The empty clause $\square$ is false. <see cref="Parents"/> and <see cref="Rule"/> record how it was derived.
/// </summary>
/// <param name="Id">Number of the clause in the proof search (1-based).</param>
/// <param name="Literals">The literals (no duplicates).</param>
/// <param name="Rule">How the clause was derived.</param>
/// <param name="Parents">Ids of the clauses it was derived from (empty for input clauses).</param>
public sealed record Clause(int Id, ImmutableArray<ClauseLiteral> Literals, ClauseRule Rule, ImmutableArray<int> Parents) : IMathFormattable
{
    /// <summary><c>true</c> for the empty clause $\square$ (a contradiction).</summary>
    public bool IsEmpty => Literals.IsEmpty;

    /// <summary>LaTeX form: the literals joined by $\vee$, or $\square$.</summary>
    public string ToLatex() => IsEmpty ? @"\square" : string.Join(@" \vee ", Literals.Select(l => l.ToLatex()));

    /// <inheritdoc/>
    public override string ToString() => IsEmpty ? "□" : string.Join(" ∨ ", Literals);
}

/// <summary>Outcome of a resolution proof search.</summary>
public enum ResolutionStatus
{
    /// <summary>The empty clause was derived: the clause set is unsatisfiable (the conclusion follows from the premises).</summary>
    Proved,

    /// <summary>The search saturated without the empty clause: the clause set is satisfiable (the conclusion does not follow).</summary>
    NotProvable,

    /// <summary>The clause limit was reached first; first-order validity is only semi-decidable, so no answer.</summary>
    Unknown,
}

/// <summary>How <see cref="Resolution"/> treats the equality predicate <c>=</c>.</summary>
public enum EqualityHandling
{
    /// <summary>
    /// Built-in equality: equality resolution, ordered paramodulation with the Knuth–Bendix ordering, and demodulation
    /// (rewriting with unit equations) as simplification. The default.
    /// </summary>
    Paramodulation,

    /// <summary>The equality axioms (reflexivity, symmetry, transitivity, substitutivity) are added as clauses; plain resolution.</summary>
    Axioms,
}

/// <summary>Result of <see cref="Resolution.Prove(BooleanExpression, IEnumerable{BooleanExpression}, int, EqualityHandling)"/>.</summary>
/// <param name="Status">Proved, not provable (saturated) or unknown (limit reached).</param>
/// <param name="Proof">For <see cref="ResolutionStatus.Proved"/>: the clauses of the refutation, ending with $\square$; otherwise empty.</param>
/// <param name="InputClauses">The clauses of the premises and of the negated conclusion.</param>
/// <param name="ClausesGenerated">Number of clauses created during the search.</param>
public sealed partial record ResolutionResult(ResolutionStatus Status, IReadOnlyList<Clause> Proof, IReadOnlyList<Clause> InputClauses, int ClausesGenerated)
{
    /// <summary><c>true</c> if the conclusion was proved.</summary>
    public bool IsProved => Status == ResolutionStatus.Proved;
}

/// <summary>
/// Resolution theorem proving for first-order logic: clause form, most general unifiers and a refutation search
/// (binary resolution and factoring, given-clause loop with subsumption).
/// </summary>
/// <remarks>
/// <para>
/// $\Gamma \models \psi$ holds iff $\Gamma \cup \{\neg\psi\}$ is unsatisfiable. Every formula is Skolemised (miniscoped, then
/// existential variables replaced by new function symbols, equisatisfiable) and its quantifier-free matrix is brought into
/// conjunctive normal form; the conjuncts are the clauses. The resolution rule
/// $\dfrac{A \vee C \qquad \neg B \vee D}{(C \vee D)\sigma}$ with $\sigma = \mathrm{mgu}(A, B)$ and the factoring rule
/// $\dfrac{A \vee B \vee C}{(A \vee C)\sigma}$ with $\sigma = \mathrm{mgu}(A, B)$ are sound and, as a calculus, refutation complete: a clause set is
/// unsatisfiable iff the empty clause can be derived. Clauses are processed lightest first (fair), so every derivable
/// clause is eventually produced; a clause subsumed by an older one ($C\theta \subseteq D$) is discarded.
/// </para>
/// <para>
/// Free variables of the premises and the conclusion are read as universally quantified. If the predicate <c>=</c>
/// occurs, it is built in (<see cref="EqualityHandling.Paramodulation"/>): equality resolution
/// $\dfrac{s \neq t \vee C}{C\sigma}$ with $\sigma = \mathrm{mgu}(s, t)$, paramodulation
/// $\dfrac{l = r \vee C \qquad D[u]}{(C \vee D[r])\sigma}$ with $\sigma = \mathrm{mgu}(l, u)$, $u$ not a variable and not
/// $r\sigma \succ l\sigma$ in the Knuth–Bendix ordering $\succ$, and demodulation: a unit equation $l = r$ rewrites every
/// instance $l\theta$ with $l\theta \succ r\theta$ to $r\theta$ in new and in processed clauses. Literals $t \neq t$ are deleted and
/// clauses containing $t = t$ dropped. <see cref="EqualityHandling.Axioms"/> adds the equality axioms instead (reflexivity,
/// symmetry, transitivity and substitutivity for every function and predicate symbol), which is correct but slow. Terms other than variables and
/// <see cref="FunctionTerm"/>s (numbers, Core arithmetic) are uninterpreted: two of them unify only if they have the same
/// node type and unifiable children, e.g. $x + 1$ with $y + 1$, never $1 + 1$ with $2$.
/// </para>
/// </remarks>
public static class Resolution
{
    /// <summary>Default limit on the number of clauses generated by a search.</summary>
    public const int DefaultMaxClauses = 20000;

    /// <summary>
    /// Proves $\text{premises} \models \text{conclusion}$ by refuting premises $\cup \{\neg \text{conclusion}\}$.
    /// </summary>
    public static ResolutionResult Prove(BooleanExpression conclusion, params IEnumerable<BooleanExpression> premises)
        => Prove(conclusion, premises, DefaultMaxClauses);

    /// <summary>
    /// Proves $\text{premises} \models \text{conclusion}$ with at most <paramref name="maxClauses"/> generated clauses.
    /// </summary>
    public static ResolutionResult Prove(BooleanExpression conclusion, IEnumerable<BooleanExpression> premises, int maxClauses,
        EqualityHandling equality = EqualityHandling.Paramodulation)
    {
        ArgumentNullException.ThrowIfNull(conclusion);
        var formulas = premises.Select(Close).Append(new NotExpression(Close(conclusion))).ToList();
        return Refute(formulas, maxClauses, equality);
    }

    /// <summary>Decides whether the sentence is valid (true in every structure), within the clause limit.</summary>
    public static ResolutionResult IsValid(BooleanExpression formula, int maxClauses = DefaultMaxClauses,
        EqualityHandling equality = EqualityHandling.Paramodulation)
        => Prove(formula, [], maxClauses, equality);

    /// <summary>
    /// Searches for a refutation of the conjunction of <paramref name="formulas"/> (free variables universal):
    /// <see cref="ResolutionStatus.Proved"/> means unsatisfiable.
    /// </summary>
    public static ResolutionResult Refute(IEnumerable<BooleanExpression> formulas, int maxClauses = DefaultMaxClauses,
        EqualityHandling equality = EqualityHandling.Paramodulation)
    {
        var list = SymbolSeparation.Separate([.. formulas.Select(Close)]);
        using (Steps.Section("Resolution"))
        {
            var prover = new Prover(maxClauses);
            var inputs = ToClauseLiterals(list);
            foreach (var lits in inputs)
            {
                prover.AddInput(lits, ClauseRule.Input);
            }

            if (prover.Symbols.Equality)
            {
                if (equality == EqualityHandling.Axioms)
                {
                    foreach (var lits in EqualityAxioms(prover.Symbols))
                    {
                        prover.AddInput(lits, ClauseRule.EqualityAxiom);
                    }
                }
                else
                {
                    prover.Equational = true;
                }
            }
            if (Steps.IsRecording)
            {
                foreach (var c in prover.Inputs)
                {
                    Steps.AddFormula($"Clause {c.Id} ({c.Rule.Describe()})", c.ToLatex(), "clause form");
                }
            }

            var result = prover.Run();
            if (Steps.IsRecording)
            {
                if (result.Status == ResolutionStatus.Proved)
                {
                    foreach (var c in result.Proof.Where(c => c.Parents.Length > 0))
                    {
                        Steps.AddFormula($"Clause {c.Id}: {c.Rule.Describe()} of {string.Join(" and ", c.Parents)}", c.ToLatex(), c.Rule.Describe());
                    }
                }

                Steps.Add(result.Status switch
                {
                    ResolutionStatus.Proved => "The empty clause was derived: the clause set is unsatisfiable",
                    ResolutionStatus.NotProvable => "No new clauses can be derived: the clause set is satisfiable",
                    _ => $"Clause limit {maxClauses} reached without a decision",
                }, null, rule: "resolution");
            }
            return result;
        }
    }

    /// <summary>
    /// The clause form of a formula (free variables universal): Skolem normal form, then the conjunctive normal form of the
    /// matrix. Tautological clauses are dropped. Equisatisfiable with the input.
    /// </summary>
    public static IReadOnlyList<Clause> ToClauses(BooleanExpression formula)
    {
        var lits = ToClauseLiterals(SymbolSeparation.Separate([Close(formula)]));
        return [.. lits.Select((l, i) => new Clause(i + 1, l, ClauseRule.Input, []))];
    }

    /// <summary>
    /// Most general unifier of two terms (Robinson's algorithm with occurs check), as an idempotent substitution
    /// $\{x \mapsto t\}$; <c>null</c> if the terms are not unifiable.
    /// </summary>
    public static IReadOnlyDictionary<string, Expression>? Unify(Expression s, Expression t)
    {
        var sigma = new Dictionary<string, Expression>();
        if (!Unifier.Unify(s, t, sigma))
        {
            return null;
        }

        return sigma.ToDictionary(kv => kv.Key, kv => Unifier.Apply(kv.Value, sigma));
    }

    /// <summary>Applies a substitution to a term.</summary>
    public static Expression Apply(Expression term, IReadOnlyDictionary<string, Expression> substitution)
        => Unifier.Apply(term, substitution);

    #region Clause form

    // universal closure of the free variables
    private static BooleanExpression Close(BooleanExpression f)
    {
        foreach (var x in PredicateLogic.FreeVariables(f).Reverse())
        {
            f = PredicateExpression.ForAll(new VariableExpression(x), f);
        }

        return f;
    }

    private static List<ImmutableArray<ClauseLiteral>> ToClauseLiterals(List<BooleanExpression> formulas)
    {
        // Skolemise every formula separately and give the new symbols names that are unique across all formulas.
        var used = new HashSet<string>();
        foreach (var f in formulas)
        {
            used.UnionWith(PredicateLogic.Symbols(f));
        }

        int counter = 0;
        var clauses = new List<ImmutableArray<ClauseLiteral>>();
        foreach (var f in formulas)
        {
            HashSet<string> before = PredicateLogic.Symbols(f);
            BooleanExpression skolem;
            using (Steps.Record())
            {
                skolem = PredicateLogic.Skolemize(f);
            }

            var rename = new Dictionary<string, string>();
            foreach (var name in PredicateLogic.Symbols(skolem).Where(n => !before.Contains(n)))
            {
                string fresh;
                do
                {
                    fresh = "sk" + ++counter;
                }
                while (used.Contains(fresh));
                used.Add(fresh);
                rename[name] = fresh;
            }
            var matrix = Matrix(skolem);
            foreach (var clause in Cnf(matrix))
            {
                var lits = clause.Select(l => rename.Count == 0 ? l : l with { Arguments = [.. l.Arguments.Select(a => RenameSymbols(a, rename))] })
                    .Distinct().ToImmutableArray();
                if (!IsTautology(lits))
                {
                    clauses.Add(lits);
                }
            }
        }
        return clauses;
    }

    private static Expression RenameSymbols(Expression t, Dictionary<string, string> rename) => t switch
    {
        FunctionTerm f => new FunctionTerm(rename.GetValueOrDefault(f.Name, f.Name), [.. f.Arguments.Select(a => RenameSymbols(a, rename))]),
        _ when t.GetChildren().Count == 0 => t,
        _ => t.WithChildren([.. t.GetChildren().Select(c => RenameSymbols(c, rename))]),
    };

    private static BooleanExpression Matrix(BooleanExpression f)
    {
        while (PredicateLogic.Quantifier.TryMatch(f, out var q))
        {
            f = q.Body;
        }

        return f;
    }

    // CNF of a quantifier-free formula in negation normal form, as a list of clauses (lists of literals).
    private static List<List<ClauseLiteral>> Cnf(BooleanExpression f)
    {
        switch (f)
        {
            case BooleanConstant { Value: true }: return [];
            case BooleanConstant { Value: false }: return [[]];
            case AndExpression a: return [.. Cnf(a.Left), .. Cnf(a.Right)];
            case OrExpression o:
                {
                    var left = Cnf(o.Left);
                    var right = Cnf(o.Right);
                    var result = new List<List<ClauseLiteral>>(left.Count * right.Count);
                    foreach (var l in left)
                    {
                        foreach (var r in right)
                        {
                            result.Add([.. l, .. r]);
                        }
                    }

                    return result;
                }
            case NotExpression { Operand: var atom }: return [[Atom(atom, false)]];
            default: return [[Atom(f, true)]];
        }
    }

    private static ClauseLiteral Atom(BooleanExpression f, bool positive) => f switch
    {
        UnaryPredicateExpression u => new ClauseLiteral(positive, u.PredicateName, [u.Argument]),
        NaryPredicateExpression n => new ClauseLiteral(positive, n.PredicateName, [.. n.Arguments]),
        BooleanVariable b => new ClauseLiteral(positive, b.Name, []),
        _ => throw new NotSupportedException($"'{f}' is not an atom of first-order logic."),
    };

    private static bool IsTautology(ImmutableArray<ClauseLiteral> lits)
    {
        for (int i = 0; i < lits.Length; i++)
        {
            for (int j = i + 1; j < lits.Length; j++)
            {
                if (lits[i].Positive != lits[j].Positive && lits[i].Predicate == lits[j].Predicate && lits[i].Arguments.SequenceEqual(lits[j].Arguments))
                {
                    return true;
                }
            }
        }

        return false;
    }

    #endregion

    #region Equality

    private sealed class SymbolTable
    {
        public bool Equality;
        public readonly Dictionary<string, int> Functions = [];
        public readonly Dictionary<string, int> Predicates = [];

        public void Add(ImmutableArray<ClauseLiteral> lits)
        {
            foreach (var l in lits)
            {
                if (l.Predicate == "=")
                {
                    Equality = true;
                }
                else
                {
                    Predicates.TryAdd(l.Predicate, l.Arguments.Length);
                }

                foreach (var a in l.Arguments)
                {
                    Term(a);
                }
            }
        }

        private void Term(Expression t)
        {
            if (t is FunctionTerm f && f.Arguments.Count > 0)
            {
                Functions.TryAdd(f.Name, f.Arguments.Count);
            }

            foreach (var c in t.GetChildren())
            {
                Term(c);
            }
        }
    }

    // x = x; x != y | y = x; x != y | y != z | x = z; substitutivity for every function and predicate argument.
    private static IEnumerable<ImmutableArray<ClauseLiteral>> EqualityAxioms(SymbolTable symbols)
    {
        static Expression V(string n) => new VariableExpression(n);
        static ClauseLiteral Eq(bool pos, Expression a, Expression b) => new(pos, "=", [a, b]);
        yield return [Eq(true, V("x"), V("x"))];
        yield return [Eq(false, V("x"), V("y")), Eq(true, V("y"), V("x"))];
        yield return [Eq(false, V("x"), V("y")), Eq(false, V("y"), V("z")), Eq(true, V("x"), V("z"))];
        foreach (var (name, arity) in symbols.Functions.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            for (int k = 0; k < arity; k++)
            {
                var xs = Enumerable.Range(0, arity).Select(i => V("u" + i)).ToArray();
                var ys = xs.ToArray();
                ys[k] = V("w");
                yield return [Eq(false, xs[k], V("w")), Eq(true, new FunctionTerm(name, xs), new FunctionTerm(name, ys))];
            }
        }

        foreach (var (name, arity) in symbols.Predicates.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            for (int k = 0; k < arity; k++)
            {
                var xs = Enumerable.Range(0, arity).Select(i => V("u" + i)).ToImmutableArray();
                var ys = xs.SetItem(k, V("w"));
                yield return [Eq(false, xs[k], V("w")), new ClauseLiteral(false, name, xs), new ClauseLiteral(true, name, ys)];
            }
        }
    }

    #endregion

    #region Unification

    private static class Unifier
    {
        public static Expression Walk(Expression t, IReadOnlyDictionary<string, Expression> sigma)
        {
            while (t is VariableExpression v && sigma.TryGetValue(v.Name, out var bound))
            {
                t = bound;
            }

            return t;
        }

        public static bool Unify(Expression s, Expression t, Dictionary<string, Expression> sigma)
        {
            s = Walk(s, sigma);
            t = Walk(t, sigma);
            if (s is VariableExpression vs)
            {
                if (t is VariableExpression vt && vt.Name == vs.Name)
                {
                    return true;
                }

                if (Occurs(vs.Name, t, sigma))
                {
                    return false;
                }

                sigma[vs.Name] = t;
                return true;
            }
            if (t is VariableExpression)
            {
                return Unify(t, s, sigma);
            }

            if (s is FunctionTerm fs)
            {
                if (t is not FunctionTerm ft || fs.Name != ft.Name || !ReferenceEquals(fs.Symbol, ft.Symbol) || fs.Arguments.Count != ft.Arguments.Count)
                {
                    return false;
                }

                for (int i = 0; i < fs.Arguments.Count; i++)
                {
                    if (!Unify(fs.Arguments[i], ft.Arguments[i], sigma))
                    {
                        return false;
                    }
                }

                return true;
            }
            if (t is FunctionTerm || s.GetType() != t.GetType())
            {
                return false;
            }

            var cs = s.GetChildren();
            var ct = t.GetChildren();
            if (cs.Count == 0 || ct.Count == 0)
            {
                return cs.Count == ct.Count && s.Equals(t);
            }

            if (cs.Count != ct.Count)
            {
                return false;
            }
            // same node type, unify the children (and require equal node data, e.g. the function name)
            if (!s.WithChildren(ct).Equals(t))
            {
                return false;
            }

            for (int i = 0; i < cs.Count; i++)
            {
                if (!Unify(cs[i], ct[i], sigma))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Occurs(string x, Expression t, IReadOnlyDictionary<string, Expression> sigma)
        {
            t = Walk(t, sigma);
            if (t is VariableExpression v)
            {
                return v.Name == x;
            }

            foreach (var c in t.GetChildren())
            {
                if (Occurs(x, c, sigma))
                {
                    return true;
                }
            }

            return false;
        }

        public static Expression Apply(Expression t, IReadOnlyDictionary<string, Expression> sigma)
        {
            if (sigma.Count == 0)
            {
                return t;
            }

            t = Walk(t, sigma);
            if (t is VariableExpression)
            {
                return t;
            }

            if (t is FunctionTerm f)
            {
                return f.Arguments.Count == 0 ? f : f with { Arguments = [.. f.Arguments.Select(a => Apply(a, sigma))] };
            }

            var children = t.GetChildren();
            return children.Count == 0 ? t : t.WithChildren([.. children.Select(c => Apply(c, sigma))]);
        }

        // simultaneous variable renaming (no chasing of bindings)
        public static Expression Rename(Expression t, IReadOnlyDictionary<string, Expression> map)
        {
            if (t is VariableExpression v)
            {
                return map.TryGetValue(v.Name, out var r) ? r : t;
            }

            if (t is FunctionTerm f)
            {
                return f.Arguments.Count == 0 ? f : f with { Arguments = [.. f.Arguments.Select(a => Rename(a, map))] };
            }

            var children = t.GetChildren();
            return children.Count == 0 ? t : t.WithChildren([.. children.Select(c => Rename(c, map))]);
        }

        public static ClauseLiteral Apply(ClauseLiteral l, IReadOnlyDictionary<string, Expression> sigma)
            => sigma.Count == 0 ? l : l with { Arguments = [.. l.Arguments.Select(a => Apply(a, sigma))] };

        public static bool UnifyAtoms(ClauseLiteral a, ClauseLiteral b, Dictionary<string, Expression> sigma)
        {
            if (a.Predicate != b.Predicate || a.Arguments.Length != b.Arguments.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Arguments.Length; i++)
            {
                if (!Unify(a.Arguments[i], b.Arguments[i], sigma))
                {
                    return false;
                }
            }

            return true;
        }

        // one-way matching: pattern θ = target (variables of the target are constants)
        public static bool Match(Expression pattern, Expression target, Dictionary<string, Expression> theta)
        {
            if (pattern is VariableExpression v)
            {
                if (theta.TryGetValue(v.Name, out var bound))
                {
                    return bound.Equals(target);
                }

                theta[v.Name] = target;
                return true;
            }
            if (pattern is FunctionTerm fp)
            {
                if (target is not FunctionTerm ft || fp.Name != ft.Name || !ReferenceEquals(fp.Symbol, ft.Symbol) || fp.Arguments.Count != ft.Arguments.Count)
                {
                    return false;
                }

                for (int i = 0; i < fp.Arguments.Count; i++)
                {
                    if (!Match(fp.Arguments[i], ft.Arguments[i], theta))
                    {
                        return false;
                    }
                }

                return true;
            }
            if (target is FunctionTerm || pattern.GetType() != target.GetType())
            {
                return false;
            }

            var cp = pattern.GetChildren();
            var ct = target.GetChildren();
            if (cp.Count == 0 || ct.Count == 0)
            {
                return cp.Count == ct.Count && pattern.Equals(target);
            }

            if (cp.Count != ct.Count || !pattern.WithChildren(ct).Equals(target))
            {
                return false;
            }

            for (int i = 0; i < cp.Count; i++)
            {
                if (!Match(cp[i], ct[i], theta))
                {
                    return false;
                }
            }

            return true;
        }
    }

    #endregion

    #region Term ordering

    /// <summary>
    /// Knuth–Bendix ordering with weight 1 for every symbol and variable and the precedence "higher arity first, then by name":
    /// $s \succ t$ iff every variable occurs in $s$ at least as often as in $t$ and either $|s| > |t|$, or $|s| = |t|$ and the head
    /// of $s$ is greater, or both have the same head and the first differing arguments satisfy $s_i \succ t_i$;
    /// also $s \succ x$ for a variable $x$ occurring in $s \neq x$.
    /// </summary>
    internal static class TermOrdering
    {
        public static bool Greater(Expression s, Expression t)
        {
            if (s is VariableExpression)
            {
                return false;
            }

            if (t is VariableExpression v)
            {
                return s.GetVariables().Contains(v.Name);
            }

            var vs = VariableCounts(s);
            foreach (var (x, n) in VariableCounts(t))
            {
                if (vs.GetValueOrDefault(x) < n)
                {
                    return false;
                }
            }

            int ws = Weight(s), wt = Weight(t);
            if (ws != wt)
            {
                return ws > wt;
            }

            var cs = s.GetChildren();
            var ct = t.GetChildren();
            int c = cs.Count.CompareTo(ct.Count);
            if (c == 0)
            {
                c = string.CompareOrdinal(Head(s), Head(t));
            }

            if (c != 0)
            {
                return c > 0;
            }
            // same precedence: only comparable if it is really the same symbol
            if (cs.Count == 0 || !s.WithChildren(ct).Equals(t))
            {
                return false;
            }

            for (int i = 0; i < cs.Count; i++)
            {
                if (!cs[i].Equals(ct[i]))
                {
                    return Greater(cs[i], ct[i]);
                }
            }

            return false;
        }

        private static string Head(Expression t) => t switch
        {
            FunctionTerm f => f.Name,
            FunctionExpression fe => "#" + fe.FunctionName,
            _ when t.GetChildren().Count == 0 => "#" + t,
            _ => "#" + t.GetType().Name,
        };

        private static int Weight(Expression t)
        {
            int w = 1;
            foreach (var c in t.GetChildren())
            {
                w += Weight(c);
            }

            return w;
        }

        private static Dictionary<string, int> VariableCounts(Expression t)
        {
            var counts = new Dictionary<string, int>();
            Count(t);
            return counts;

            void Count(Expression u)
            {
                if (u is VariableExpression v) { counts[v.Name] = counts.GetValueOrDefault(v.Name) + 1; return; }
                foreach (var c in u.GetChildren())
                {
                    Count(c);
                }
            }
        }
    }

    #endregion

    #region Proof search

    private sealed class Prover(int maxClauses)
    {
        public readonly SymbolTable Symbols = new();
        public readonly List<Clause> Inputs = [];
        private readonly List<Clause> _all = [];
        private readonly List<Clause> _processed = [];
        private readonly PriorityQueue<Clause, (int Weight, int Id)> _queue = new();
        private int _renameCounter;
        private readonly List<Clause> _demodulators = [];
        private readonly HashSet<int> _removed = [];

        /// <summary>Built-in equality: equality resolution, paramodulation and demodulation.</summary>
        public bool Equational;

        public void AddInput(ImmutableArray<ClauseLiteral> lits, ClauseRule rule)
        {
            Symbols.Add(lits);
            var c = New(lits, rule, []);
            Inputs.Add(c);
            _queue.Enqueue(c, (Weight(c), c.Id));
        }

        private Clause New(ImmutableArray<ClauseLiteral> lits, ClauseRule rule, ImmutableArray<int> parents)
        {
            if (parents.Length > 0)
            {
                lits = Canonical(lits);
            }

            var c = new Clause(_all.Count + 1, lits, rule, parents);
            _all.Add(c);
            return c;
        }

        private static int Weight(Clause c)
        {
            int w = 0;
            foreach (var l in c.Literals)
            {
                w++; foreach (var a in l.Arguments)
                {
                    w += Size(a);
                }
            }
            return w;
        }

        private static int Size(Expression t)
        {
            int s = 1;
            foreach (var c in t.GetChildren())
            {
                s += Size(c);
            }

            return s;
        }

        public ResolutionResult Run()
        {
            Clause? empty = Inputs.FirstOrDefault(c => c.IsEmpty);
            while (empty is null && _queue.TryDequeue(out var queued, out _))
            {
                if (_all.Count > maxClauses)
                {
                    return Unknown();
                }

                if (_removed.Contains(queued.Id))
                {
                    continue;
                }

                Clause? given = queued;
                if (Equational)
                {
                    given = Simplify(given);
                    if (given is null)
                    {
                        continue;
                    }

                    if (given.IsEmpty) { empty = given; break; }
                }
                if (_processed.Any(p => Subsumes(p, given)))
                {
                    continue;
                }

                _processed.Add(given);
                if (Equational && IsUnitEquation(given))
                {
                    _demodulators.Add(given);
                    empty = BackwardDemodulate(given);
                    if (empty is not null)
                    {
                        break;
                    }
                }
                foreach (var (lits, rule, parents) in Inferences(given))
                {
                    empty ??= Offer(lits, rule, parents);
                    if (empty is not null)
                    {
                        break;
                    }

                    if (_all.Count > maxClauses)
                    {
                        return Unknown();
                    }
                }
            }
            if (empty is null)
            {
                return new(ResolutionStatus.NotProvable, [], Inputs, _all.Count);
            }

            return new(ResolutionStatus.Proved, ProofOf(empty), Inputs, _all.Count);
        }

        private ResolutionResult Unknown() => new(ResolutionStatus.Unknown, [], Inputs, _all.Count);

        private IEnumerable<(ImmutableArray<ClauseLiteral> Literals, ClauseRule Rule, ImmutableArray<int> Parents)> Inferences(Clause given)
        {
            foreach (var lits in Factors(given))
            {
                yield return (lits, ClauseRule.Factoring, [given.Id]);
            }

            if (Equational)
            {
                foreach (var lits in EqualityResolvents(given))
                {
                    yield return (lits, ClauseRule.EqualityResolution, [given.Id]);
                }
            }

            foreach (var other in _processed.ToList())
            {
                if (_removed.Contains(other.Id))
                {
                    continue;
                }

                ImmutableArray<int> parents = other.Id == given.Id ? [given.Id] : [other.Id, given.Id];
                foreach (var lits in Resolvents(given, other))
                {
                    yield return (lits, ClauseRule.Resolution, parents);
                }

                if (!Equational)
                {
                    continue;
                }

                var renamed = Rename(given.Literals);
                foreach (var lits in Paramodulants(renamed, other.Literals))
                {
                    yield return (lits, ClauseRule.Paramodulation, parents);
                }

                if (other.Id != given.Id)
                {
                    foreach (var lits in Paramodulants(other.Literals, renamed))
                    {
                        yield return (lits, ClauseRule.Paramodulation, [other.Id, given.Id]);
                    }
                }
            }
        }

        private Clause? Offer(ImmutableArray<ClauseLiteral> lits, ClauseRule rule, ImmutableArray<int> parents)
        {
            if (IsTautology(lits) || Equational && HasTrivialEquation(lits))
            {
                return null;
            }

            Clause? c = New(lits, rule, parents);
            if (Equational)
            {
                c = Simplify(c);
                if (c is null)
                {
                    return null;
                }
            }
            return Enqueue(c);
        }

        private Clause? Enqueue(Clause c)
        {
            if (c.IsEmpty)
            {
                return c;
            }

            if (_processed.Any(p => Subsumes(p, c)))
            {
                return null;
            }

            _queue.Enqueue(c, (Weight(c), c.Id));
            return null;
        }

        private List<Clause> ProofOf(Clause empty)
        {
            var needed = new SortedSet<int>();
            var stack = new Stack<int>([empty.Id]);
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                if (!needed.Add(id))
                {
                    continue;
                }

                foreach (var p in _all[id - 1].Parents)
                {
                    stack.Push(p);
                }
            }
            return [.. needed.Select(id => _all[id - 1])];
        }

        // C subsumes D if C θ ⊆ D for a substitution θ (and C has at most as many literals)
        private static bool Subsumes(Clause c, Clause d)
        {
            if (c.Literals.Length > d.Literals.Length)
            {
                return false;
            }

            return Cover(0, new Dictionary<string, Expression>());

            bool Cover(int i, Dictionary<string, Expression> theta)
            {
                if (i == c.Literals.Length)
                {
                    return true;
                }

                var l = c.Literals[i];
                foreach (var m in d.Literals)
                {
                    if (m.Positive != l.Positive || m.Predicate != l.Predicate || m.Arguments.Length != l.Arguments.Length)
                    {
                        continue;
                    }

                    if (MatchCover(l, m) || l.Predicate == "=" && l.Arguments.Length == 2 && MatchCover(Swap(l), m))
                    {
                        return true;
                    }
                }
                return false;

                bool MatchCover(ClauseLiteral l, ClauseLiteral m)
                {
                    var t = new Dictionary<string, Expression>(theta);
                    for (int k = 0; k < l.Arguments.Length; k++)
                    {
                        if (!Unifier.Match(l.Arguments[k], m.Arguments[k], t))
                        {
                            return false;
                        }
                    }

                    return Cover(i + 1, t);
                }
            }
        }

        private static ClauseLiteral Swap(ClauseLiteral l) => l with { Arguments = [l.Arguments[1], l.Arguments[0]] };

        private IEnumerable<ImmutableArray<ClauseLiteral>> Factors(Clause c)
        {
            var lits = c.Literals;
            for (int i = 0; i < lits.Length; i++)
            {
                for (int j = i + 1; j < lits.Length; j++)
                {
                    if (lits[i].Positive != lits[j].Positive)
                    {
                        continue;
                    }

                    var sigma = new Dictionary<string, Expression>();
                    if (Unifier.UnifyAtoms(lits[i], lits[j], sigma))
                    {
                        yield return [.. lits.Where((_, k) => k != j).Select(l => Unifier.Apply(l, sigma)).Distinct()];
                    }
                    // equations also factor with the sides exchanged
                    if (!Equational || !IsEquation(lits[i]) || !IsEquation(lits[j]))
                    {
                        continue;
                    }

                    sigma = [];
                    if (Unifier.UnifyAtoms(lits[i], Swap(lits[j]), sigma))
                    {
                        yield return [.. lits.Where((_, k) => k != j).Select(l => Unifier.Apply(l, sigma)).Distinct()];
                    }
                }
            }
        }

        private IEnumerable<ImmutableArray<ClauseLiteral>> Resolvents(Clause given, Clause other)
        {
            // standardise apart: rename the variables of the given clause
            var renamed = Rename(given.Literals);
            var b = other.Literals;
            for (int i = 0; i < renamed.Length; i++)
            {
                for (int j = 0; j < b.Length; j++)
                {
                    if (renamed[i].Positive == b[j].Positive || renamed[i].Predicate != b[j].Predicate)
                    {
                        continue;
                    }

                    var sigma = new Dictionary<string, Expression>();
                    if (Unifier.UnifyAtoms(renamed[i], b[j], sigma))
                    {
                        yield return [.. renamed.Where((_, k) => k != i).Concat(b.Where((_, k) => k != j)).Select(l => Unifier.Apply(l, sigma)).Distinct()];
                    }
                    // an equation is symmetric: s = t also resolves against t' != s'
                    if (!Equational || renamed[i].Predicate != "=" || renamed[i].Arguments.Length != 2)
                    {
                        continue;
                    }

                    sigma = [];
                    if (Unifier.UnifyAtoms(Swap(renamed[i]), b[j], sigma))
                    {
                        yield return [.. renamed.Where((_, k) => k != i).Concat(b.Where((_, k) => k != j)).Select(l => Unifier.Apply(l, sigma)).Distinct()];
                    }
                }
            }
        }

        #region Equality reasoning

        private static bool IsUnitEquation(Clause c)
            => c.Literals.Length == 1 && c.Literals[0] is { Positive: true, Predicate: "=", Arguments.Length: 2 };

        private static bool IsEquation(ClauseLiteral l) => l.Predicate == "=" && l.Arguments.Length == 2;

        // a clause containing t = t is true
        private static bool HasTrivialEquation(ImmutableArray<ClauseLiteral> lits)
            => lits.Any(l => l.Positive && IsEquation(l) && l.Arguments[0].Equals(l.Arguments[1]));

        // s != t or C  ~>  C sigma with sigma = mgu(s, t)
        private static IEnumerable<ImmutableArray<ClauseLiteral>> EqualityResolvents(Clause c)
        {
            var lits = c.Literals;
            for (int i = 0; i < lits.Length; i++)
            {
                if (lits[i].Positive || !IsEquation(lits[i]))
                {
                    continue;
                }

                var sigma = new Dictionary<string, Expression>();
                if (!Unifier.Unify(lits[i].Arguments[0], lits[i].Arguments[1], sigma))
                {
                    continue;
                }

                yield return [.. lits.Where((_, k) => k != i).Select(l => Unifier.Apply(l, sigma)).Distinct()];
            }
        }

        // l = r or C, D[u]  ~>  (C or D[r]) sigma with sigma = mgu(l, u), u not a variable, not r sigma > l sigma
        // (the clauses must have disjoint variables)
        private static IEnumerable<ImmutableArray<ClauseLiteral>> Paramodulants(ImmutableArray<ClauseLiteral> from, ImmutableArray<ClauseLiteral> into)
        {
            for (int i = 0; i < from.Length; i++)
            {
                if (!from[i].Positive || !IsEquation(from[i]))
                {
                    continue;
                }

                for (int side = 0; side < 2; side++)
                {
                    var l = from[i].Arguments[side];
                    var r = from[i].Arguments[1 - side];
                    if (l is VariableExpression || TermOrdering.Greater(r, l))
                    {
                        continue;
                    }

                    for (int j = 0; j < into.Length; j++)
                    {
                        for (int k = 0; k < into[j].Arguments.Length; k++)
                        {
                            foreach (var (u, replace) in Positions(into[j].Arguments[k]))
                            {
                                var sigma = new Dictionary<string, Expression>();
                                if (!Unifier.Unify(l, u, sigma))
                                {
                                    continue;
                                }

                                var ls = Unifier.Apply(l, sigma);
                                var rs = Unifier.Apply(r, sigma);
                                if (ls.Equals(rs) || TermOrdering.Greater(rs, ls))
                                {
                                    continue;
                                }

                                var rewritten = into[j] with { Arguments = into[j].Arguments.SetItem(k, replace(r)) };
                                yield return [.. from.Where((_, m) => m != i)
                                    .Concat(into.Select((lit, m) => m == j ? rewritten : lit))
                                    .Select(lit => Unifier.Apply(lit, sigma)).Distinct()];
                            }
                        }
                    }
                }
            }
        }

        // the non-variable subterms of t, each with a function that puts a replacement at its position
        private static IEnumerable<(Expression Subterm, Func<Expression, Expression> Replace)> Positions(Expression t)
        {
            if (t is VariableExpression)
            {
                yield break;
            }

            yield return (t, r => r);
            var children = t.GetChildren();
            for (int i = 0; i < children.Count; i++)
            {
                int index = i;
                foreach (var (sub, replace) in Positions(children[index]))
                {
                    yield return (sub, r =>
                    {
                        var list = children.ToArray();
                        list[index] = replace(r);
                        return t.WithChildren(list);
                    }
                    );
                }
            }
        }

        // demodulation with the processed unit equations (except the clause itself), deletion of t != t,
        // null if the clause becomes trivially true
        private Clause? Simplify(Clause c)
        {
            var used = new List<int>();
            var lits = c.Literals;
            var result = ImmutableArray.CreateBuilder<ClauseLiteral>(lits.Length);
            bool changed = false;
            foreach (var l in lits)
            {
                // at the top of a side of a positive equation s = t, s -> r is only used if t > r (then the instance of the
                // demodulator is smaller than the literal it simplifies, which keeps the calculus complete)
                // (if both sides have the same normal form, the literal is true and the clause redundant anyway)
                bool guarded = l.Positive && IsEquation(l);
                var local = new List<int>();
                var args = l.Arguments.Select(a => Normalize(a, c.Id, local)).ToImmutableArray();
                if (guarded && !args[0].Equals(args[1]))
                {
                    local.Clear();
                    args = [.. l.Arguments.Select((a, k) => Normalize(a, c.Id, local, l.Arguments[1 - k]))];
                }
                used.AddRange(local);
                var nl = l with { Arguments = args };
                if (!args.SequenceEqual(l.Arguments))
                {
                    changed = true;
                }

                if (IsEquation(nl) && nl.Arguments[0].Equals(nl.Arguments[1]))
                {
                    if (nl.Positive)
                    {
                        return null;   // t = t: the clause is true
                    }

                    changed = true;                 // t != t is false: delete the literal
                    continue;
                }
                if (!result.Contains(nl))
                {
                    result.Add(nl);
                }
                else
                {
                    changed = true;
                }
            }
            if (!changed)
            {
                return c;
            }

            var simplified = result.ToImmutable();
            if (IsTautology(simplified))
            {
                return null;
            }

            return New(simplified, ClauseRule.Demodulation, [c.Id, .. used.Distinct()]);
        }

        // rewrite to normal form: innermost, with l theta -> r theta whenever l theta > r theta
        private Expression Normalize(Expression t, int self, List<int> used, Expression? topGuard = null)
        {
            if (_demodulators.Count == 0 || t is VariableExpression)
            {
                return t;
            }

            for (int guard = 0; guard < 10000; guard++)
            {
                var children = t.GetChildren();
                if (children.Count > 0)
                {
                    var normal = children.Select(ch => Normalize(ch, self, used)).ToArray();
                    if (!normal.SequenceEqual(children))
                    {
                        t = t.WithChildren(normal);
                    }
                }
                var step = RewriteAtRoot(t, self, used, topGuard);
                if (step is null)
                {
                    return t;
                }

                t = step;
            }
            return t;
        }

        private Expression? RewriteAtRoot(Expression t, int self, List<int> used, Expression? topGuard)
        {
            foreach (var d in _demodulators)
            {
                if (d.Id == self || _removed.Contains(d.Id))
                {
                    continue;
                }

                var eq = d.Literals[0].Arguments;
                for (int side = 0; side < 2; side++)
                {
                    var l = eq[side];
                    var r = eq[1 - side];
                    if (l is VariableExpression)
                    {
                        continue;
                    }

                    var theta = new Dictionary<string, Expression>();
                    if (!Unifier.Match(l, t, theta))
                    {
                        continue;
                    }

                    var rt = Unifier.Rename(r, theta);
                    if (!TermOrdering.Greater(t, rt) || topGuard is not null && !TermOrdering.Greater(topGuard, rt))
                    {
                        continue;
                    }

                    used.Add(d.Id);
                    return rt;
                }
            }
            return null;
        }

        // a new unit equation rewrites the processed clauses: rewritten ones are removed and their simplified forms queued
        private Clause? BackwardDemodulate(Clause demodulator)
        {
            foreach (var p in _processed.ToList())
            {
                if (p.Id == demodulator.Id)
                {
                    continue;
                }

                var s = Simplify(p);
                if (ReferenceEquals(s, p))
                {
                    continue;
                }

                _processed.Remove(p);
                _removed.Add(p.Id);
                if (s is null)
                {
                    continue;
                }

                if (s.IsEmpty)
                {
                    return s;
                }

                Enqueue(s);
            }
            return null;
        }

        #endregion

        // derived clauses name their variables x1, x2, ... in order of appearance (variants then look alike)
        private static ImmutableArray<ClauseLiteral> Canonical(ImmutableArray<ClauseLiteral> lits)
        {
            var sigma = new Dictionary<string, Expression>();
            foreach (var l in lits)
            {
                foreach (var a in l.Arguments)
                {
                    Collect(a);
                }
            }

            return sigma.Count == 0 ? lits : [.. lits.Select(l => l with { Arguments = [.. l.Arguments.Select(a => Unifier.Rename(a, sigma))] }).Distinct()];

            void Collect(Expression t)
            {
                if (t is VariableExpression v) { if (!sigma.ContainsKey(v.Name)) { sigma[v.Name] = new VariableExpression("x" + (sigma.Count + 1)); } return; }
                foreach (var c in t.GetChildren())
                {
                    Collect(c);
                }
            }
        }

        private ImmutableArray<ClauseLiteral> Rename(ImmutableArray<ClauseLiteral> lits)
        {
            var names = new HashSet<string>();
            foreach (var l in lits)
            {
                foreach (var a in l.Arguments)
                {
                    names.UnionWith(a.GetVariables());
                }
            }

            if (names.Count == 0)
            {
                return lits;
            }

            int n = ++_renameCounter;
            var sigma = names.ToDictionary(x => x, x => (Expression)new VariableExpression($"{x}§{n}"));
            return [.. lits.Select(l => l with { Arguments = [.. l.Arguments.Select(a => Unifier.Rename(a, sigma))] })];
        }
    }

    #endregion
}
