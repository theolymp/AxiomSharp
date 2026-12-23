using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using ConstantExpression = AxiomSharp.Core.Expressions.ConstantExpression;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Logic;

/// <summary>
/// A first-order term $f(t_1, \dots, t_n)$: a function symbol applied to argument terms; with $n = 0$ it is a constant
/// symbol $c$. Variables are <see cref="VariableExpression"/>s; Skolem functions are function terms.
/// </summary>
/// <param name="Name">The function or constant symbol.</param>
/// <param name="Arguments">The argument terms (empty for a constant).</param>
public sealed record FunctionTerm(string Name, IReadOnlyList<Expression> Arguments) : Expression
{
    /// <summary>A symbolic term has no numeric value; interpret it with <see cref="Interpretation{T}"/>.</summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => throw new InvalidOperationException($"The term {this} needs an interpretation of '{Name}' (use Interpretation<T>).");

    /// <summary>The variables occurring in the arguments (a constant has none).</summary>
    public override ImmutableHashSet<string> GetVariables()
        => Arguments.Aggregate(ImmutableHashSet<string>.Empty, (set, a) => set.Union(a.GetVariables()));

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => new FunctionTerm(Name, Arguments.Select(a => a.Simplify()).ToList());

    /// <summary>Generic expression visitors have no node for uninterpreted function symbols.</summary>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => throw new NotSupportedException("First-order function terms cannot be visited by a generic expression visitor.");

    /// <inheritdoc/>
    public override IReadOnlyList<Expression> GetChildren() => Arguments;

    /// <inheritdoc/>
    public override Expression WithChildren(IReadOnlyList<Expression> children) => new FunctionTerm(Name, children.ToList());

    /// <summary>Structural equality: same symbol and equal arguments.</summary>
    public bool Equals(FunctionTerm? other) => other is not null && Name == other.Name && Arguments.SequenceEqual(other.Arguments);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Name);
        foreach (var a in Arguments)
        {
            hash.Add(a);
        }

        return hash.ToHashCode();
    }

    /// <summary><c>f(x, y)</c>, or <c>c</c> for a constant.</summary>
    public override string ToString() => Arguments.Count == 0 ? Name : $"{Name}({string.Join(", ", Arguments)})";

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();
}

/// <summary>Constructors for first-order terms.</summary>
public static class Term
{
    /// <summary>The constant symbol $c$ (a 0-ary function term, not a variable).</summary>
    public static FunctionTerm Constant(string name) => new(name, []);

    /// <summary>The term $f(t_1, \dots, t_n)$.</summary>
    public static FunctionTerm Function(string name, params Expression[] arguments) => new(name, arguments);
}

/// <summary>
/// A finite first-order structure $\mathcal{M} = (D, \cdot^{\mathcal{M}})$: a non-empty finite domain $D$ with
/// interpretations of predicate symbols (relations $P^{\mathcal{M}} \subseteq D^n$), function symbols
/// ($f^{\mathcal{M}}: D^n \to D$), constants ($c^{\mathcal{M}} \in D$), named subsets (unary predicates used by bounded
/// quantifiers) and propositional variables. It evaluates formulas exactly by exhausting the domain.
/// </summary>
/// <remarks>
/// <para>
/// Truth is defined recursively: atoms by the relations, connectives by their truth tables, and
/// $\mathcal{M} \models \forall x\,\varphi$ iff $\mathcal{M} \models \varphi[x \mapsto d]$ for every $d \in D$,
/// $\mathcal{M} \models \exists x\,\varphi$ iff this holds for some $d$. Bounded quantifiers $\forall x \in S$ range over
/// the elements $d$ with $S(d)$. A formula with $k$ nested quantifiers costs $|D|^k$ evaluations.
/// </para>
/// <para>
/// Terms: variables take their value from the assignment (or, if unassigned, from a constant of the same name),
/// <see cref="FunctionTerm"/>s and unary <see cref="FunctionExpression"/>s use the registered functions, numeric constants are
/// converted with the number mapping (built in for <see cref="Rational"/>, <see cref="int"/>, <see cref="long"/> and
/// <see cref="BigInteger"/> domains), and for a <see cref="Rational"/> domain other arithmetic terms (sums, products, …) are
/// evaluated by Core. The atom <c>=</c> (see <see cref="PredicateExpression.Equal"/>) is equality unless redefined.
/// </para>
/// <para>Quantifier decisions (counterexamples of $\forall$, witnesses of $\exists$) are reported through <see cref="Steps"/>.</para>
/// </remarks>
/// <typeparam name="T">Type of the domain elements.</typeparam>
public sealed class Interpretation<T>
{
    private readonly ImmutableDictionary<string, (int Arity, Func<IReadOnlyList<T>, bool> Holds)> _predicates;
    private readonly ImmutableDictionary<string, (int Arity, Func<IReadOnlyList<T>, T> Apply)> _functions;
    private readonly ImmutableDictionary<string, T> _constants;
    private readonly ImmutableDictionary<string, bool> _propositions;
    private readonly Func<Rational, T>? _numbers;
    private readonly ImmutableArray<T> _domain;

    /// <summary>Creates a structure with domain <paramref name="domain"/> (duplicates removed) and no symbols yet.</summary>
    public Interpretation(IEnumerable<T> domain)
        : this([.. domain.Distinct()], ImmutableDictionary<string, (int, Func<IReadOnlyList<T>, bool>)>.Empty,
            ImmutableDictionary<string, (int, Func<IReadOnlyList<T>, T>)>.Empty, ImmutableDictionary<string, T>.Empty,
            ImmutableDictionary<string, bool>.Empty, DefaultNumbers())
    {
        if (_domain.Length == 0)
        {
            throw new ArgumentException("The domain of a structure is not empty.", nameof(domain));
        }
    }

    private Interpretation(ImmutableArray<T> domain,
        ImmutableDictionary<string, (int, Func<IReadOnlyList<T>, bool>)> predicates,
        ImmutableDictionary<string, (int, Func<IReadOnlyList<T>, T>)> functions,
        ImmutableDictionary<string, T> constants, ImmutableDictionary<string, bool> propositions, Func<Rational, T>? numbers)
    {
        _domain = domain;
        _predicates = predicates;
        _functions = functions;
        _constants = constants;
        _propositions = propositions;
        _numbers = numbers;
    }

    /// <summary>The domain $D$.</summary>
    public IReadOnlyList<T> Domain => _domain;

    #region Builder

    /// <summary>Interprets the unary predicate symbol <paramref name="name"/> by <paramref name="holds"/>.</summary>
    public Interpretation<T> WithPredicate(string name, Func<T, bool> holds) => WithPredicate(name, 1, a => holds(a[0]));

    /// <summary>Interprets the binary predicate symbol <paramref name="name"/> by <paramref name="holds"/>.</summary>
    public Interpretation<T> WithPredicate(string name, Func<T, T, bool> holds) => WithPredicate(name, 2, a => holds(a[0], a[1]));

    /// <summary>Interprets the predicate symbol <paramref name="name"/> of the given arity ($-1$ = any arity).</summary>
    public Interpretation<T> WithPredicate(string name, int arity, Func<IReadOnlyList<T>, bool> holds)
        => new(_domain, _predicates.SetItem(name, (arity, holds)), _functions, _constants, _propositions, _numbers);

    /// <summary>Interprets <paramref name="name"/> as the relation consisting of the listed tuples.</summary>
    public Interpretation<T> WithRelation(string name, IEnumerable<T[]> tuples)
    {
        var list = tuples.Select(t => t.ToArray()).ToList();
        int arity = list.Count == 0 ? -1 : list[0].Length;
        return WithPredicate(name, arity, a => list.Any(t => t.SequenceEqual(a)));
    }

    /// <summary>Interprets <paramref name="name"/> as a named subset $S \subseteq D$ (a unary predicate, used by $\forall x \in S$).</summary>
    public Interpretation<T> WithSubset(string name, IEnumerable<T> elements)
    {
        var set = elements.ToHashSet();
        return WithPredicate(name, x => set.Contains(x));
    }

    /// <summary>Interprets the unary function symbol <paramref name="name"/>.</summary>
    public Interpretation<T> WithFunction(string name, Func<T, T> apply) => WithFunction(name, 1, a => apply(a[0]));

    /// <summary>Interprets the binary function symbol <paramref name="name"/>.</summary>
    public Interpretation<T> WithFunction(string name, Func<T, T, T> apply) => WithFunction(name, 2, a => apply(a[0], a[1]));

    /// <summary>Interprets the function symbol <paramref name="name"/> of the given arity ($-1$ = any arity).</summary>
    public Interpretation<T> WithFunction(string name, int arity, Func<IReadOnlyList<T>, T> apply)
        => new(_domain, _predicates, _functions.SetItem(name, (arity, apply)), _constants, _propositions, _numbers);

    /// <summary>Interprets the constant symbol <paramref name="name"/> as <paramref name="value"/>.</summary>
    public Interpretation<T> WithConstant(string name, T value)
        => new(_domain, _predicates, _functions, _constants.SetItem(name, value), _propositions, _numbers);

    /// <summary>Gives the propositional variable <paramref name="name"/> (a <see cref="BooleanVariable"/>) a truth value.</summary>
    public Interpretation<T> WithProposition(string name, bool value)
        => new(_domain, _predicates, _functions, _constants, _propositions.SetItem(name, value), _numbers);

    /// <summary>Sets the mapping of numeric constants (<see cref="ConstantExpression"/>) to domain elements.</summary>
    public Interpretation<T> WithNumbers(Func<Rational, T> map)
        => new(_domain, _predicates, _functions, _constants, _propositions, map);

    #endregion

    #region Evaluation

    /// <summary>Evaluates <paramref name="formula"/> under the assignment of its free variables (missing ones must be constants).</summary>
    public bool Evaluate(BooleanExpression formula, params (string Variable, T Value)[] assignment)
        => Evaluate(formula, assignment.ToImmutableDictionary(a => a.Variable, a => a.Value));

    /// <summary>Evaluates <paramref name="formula"/> under the given assignment of variables to domain elements.</summary>
    public bool Evaluate(BooleanExpression formula, IReadOnlyDictionary<string, T> assignment)
        => Holds(formula, assignment.ToImmutableDictionary());

    /// <summary>True if the sentence (formula without free variables) holds: $\mathcal{M} \models \varphi$.</summary>
    public bool IsModelOf(BooleanExpression sentence)
    {
        var free = PredicateLogic.FreeVariables(sentence).Where(v => !_constants.ContainsKey(v)).ToList();
        if (free.Count > 0)
        {
            throw new ArgumentException($"The formula has free variables {string.Join(", ", free)}; use Evaluate with an assignment.", nameof(sentence));
        }

        return Holds(sentence, ImmutableDictionary<string, T>.Empty);
    }

    /// <summary>All assignments of the free variables (sorted by name) under which <paramref name="formula"/> holds.</summary>
    public IEnumerable<IReadOnlyDictionary<string, T>> SatisfyingAssignments(BooleanExpression formula)
    {
        var free = PredicateLogic.FreeVariables(formula).Where(v => !_constants.ContainsKey(v)).ToList();
        return Assignments(free, 0, ImmutableDictionary<string, T>.Empty).Where(a => Holds(formula, a));
    }

    private IEnumerable<ImmutableDictionary<string, T>> Assignments(List<string> variables, int i, ImmutableDictionary<string, T> current)
    {
        if (i == variables.Count) { yield return current; yield break; }
        foreach (var d in Domain)
        {
            foreach (var a in Assignments(variables, i + 1, current.SetItem(variables[i], d)))
            {
                yield return a;
            }
        }
    }

    /// <summary>The value $t^{\mathcal{M}}[\beta] \in D$ of a term under an assignment $\beta$.</summary>
    public T EvaluateTerm(Expression term, IReadOnlyDictionary<string, T> assignment)
    {
        switch (term)
        {
            case VariableExpression v:
                if (assignment.TryGetValue(v.Name, out var value))
                {
                    return value;
                }

                if (_constants.TryGetValue(v.Name, out var c))
                {
                    return c;
                }

                if (_functions.TryGetValue(v.Name, out var f0) && f0.Arity is 0 or -1)
                {
                    return f0.Apply([]);
                }

                throw new InvalidOperationException($"The variable {v.Name} has no value (not assigned, not a constant).");
            case FunctionTerm ft:
                if (ft.Arguments.Count == 0 && _constants.TryGetValue(ft.Name, out var constant))
                {
                    return constant;
                }

                return ApplyFunction(ft.Name, ft.Arguments.Select(a => EvaluateTerm(a, assignment)).ToList());
            case FunctionExpression fe when _functions.ContainsKey(fe.FunctionName):
                return ApplyFunction(fe.FunctionName, [EvaluateTerm(fe.Argument, assignment)]);
            case ConstantExpression number when _numbers is not null:
                return _numbers(number.Value);
        }
        if (typeof(T) == typeof(Rational))
        {
            var values = assignment.ToDictionary(a => a.Key, a => (Rational)(object)a.Value!);
            foreach (var (name, c) in _constants)
            {
                values.TryAdd(name, (Rational)(object)c!);
            }

            return (T)(object)term.Evaluate(values);
        }
        throw new NotSupportedException($"The term {term} cannot be interpreted in this structure.");
    }

    private T ApplyFunction(string name, IReadOnlyList<T> args)
    {
        if (!_functions.TryGetValue(name, out var f))
        {
            throw new InvalidOperationException($"The function symbol {name} has no interpretation.");
        }

        if (f.Arity >= 0 && f.Arity != args.Count)
        {
            throw new InvalidOperationException($"{name} has arity {f.Arity}, but {args.Count} arguments were given.");
        }

        return f.Apply(args);
    }

    private bool Atom(string name, IReadOnlyList<Expression> arguments, ImmutableDictionary<string, T> beta)
        => Relation(name, arguments.Select(a => EvaluateTerm(a, beta)).ToList());

    private bool Relation(string name, IReadOnlyList<T> args)
    {
        if (_predicates.TryGetValue(name, out var p))
        {
            if (p.Arity >= 0 && p.Arity != args.Count)
            {
                throw new InvalidOperationException($"{name} has arity {p.Arity}, but {args.Count} arguments were given.");
            }

            return p.Holds(args);
        }
        if (name == "=" && args.Count == 2)
        {
            return EqualityComparer<T>.Default.Equals(args[0], args[1]);
        }

        throw new InvalidOperationException($"The predicate symbol {name} has no interpretation.");
    }

    private bool Holds(BooleanExpression f, ImmutableDictionary<string, T> beta)
    {
        switch (f)
        {
            case BooleanConstant c: return c.Value;
            case BooleanVariable v:
                if (_propositions.TryGetValue(v.Name, out var b))
                {
                    return b;
                }

                if (_predicates.ContainsKey(v.Name))
                {
                    return Atom(v.Name, [], beta);
                }

                throw new InvalidOperationException($"The proposition {v.Name} has no truth value.");
            case NotExpression n: return !Holds(n.Operand, beta);
            case AndExpression a: return Holds(a.Left, beta) && Holds(a.Right, beta);
            case OrExpression o: return Holds(o.Left, beta) || Holds(o.Right, beta);
            case XorExpression x: return Holds(x.Left, beta) != Holds(x.Right, beta);
            case ImpliesExpression i: return !Holds(i.Antecedent, beta) || Holds(i.Consequent, beta);
            case IffExpression e: return Holds(e.Left, beta) == Holds(e.Right, beta);
            case UnaryPredicateExpression u: return Atom(u.PredicateName, [u.Argument], beta);
            case NaryPredicateExpression np: return Atom(np.PredicateName, np.Arguments, beta);
            case UniversalQuantifierExpression q: return Quantify(true, q.BoundVariable, null, q.Predicate, f, beta);
            case ExistentialQuantifierExpression q: return Quantify(false, q.BoundVariable, null, q.Predicate, f, beta);
            case BoundedUniversalQuantifierExpression q: return Quantify(true, q.BoundVariable, q.Domain, q.Predicate, f, beta);
            case BoundedExistentialQuantifierExpression q: return Quantify(false, q.BoundVariable, q.Domain, q.Predicate, f, beta);
            default: throw new NotSupportedException($"{f.GetType().Name} cannot be evaluated in a structure.");
        }
    }

    private bool Quantify(bool universal, Expression variable, Expression? bound, BooleanExpression body,
        BooleanExpression formula, ImmutableDictionary<string, T> beta)
    {
        string x = PredicateLogic.NameOf(variable);
        IEnumerable<T> range = Domain;
        if (bound is not null)
        {
            string set = bound is VariableExpression s ? s.Name
                : throw new NotSupportedException($"A bounded quantifier needs a named set, not {bound}.");
            range = Domain.Where(d => Relation(set, [d]));
        }
        foreach (var d in range)
        {
            bool value = Holds(body, beta.SetItem(x, d));
            if (value == universal)
            {
                continue;
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula(universal ? $"Counterexample {x} = {d}" : $"Witness {x} = {d}",
                    $@"{BooleanNormalForms.ToLatex(formula)} \text{{ is {(universal ? "false" : "true")}}}",
                    universal ? "universal quantifier" : "existential quantifier");
            }

            return !universal;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula(universal ? $"No counterexample for {x} in the domain" : $"No witness for {x} in the domain",
                $@"{BooleanNormalForms.ToLatex(formula)} \text{{ is {(universal ? "true" : "false")}}}",
                universal ? "universal quantifier" : "existential quantifier");
        }

        return universal;
    }

    private static Func<Rational, T>? DefaultNumbers()
    {
        if (typeof(T) == typeof(Rational))
        {
            return r => (T)(object)r;
        }

        if (typeof(T) == typeof(int))
        {
            return r => r.IsInteger ? (T)(object)(int)r.Numerator : throw new InvalidOperationException($"{r} is not an integer.");
        }

        if (typeof(T) == typeof(long))
        {
            return r => r.IsInteger ? (T)(object)(long)r.Numerator : throw new InvalidOperationException($"{r} is not an integer.");
        }

        if (typeof(T) == typeof(BigInteger))
        {
            return r => r.IsInteger ? (T)(object)r.Numerator : throw new InvalidOperationException($"{r} is not an integer.");
        }

        return null;
    }

    #endregion
}
