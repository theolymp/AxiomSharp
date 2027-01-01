using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Logic;

/// <summary>
/// Formulas of first-order predicate logic: predicates $P(t_1, \dots, t_n)$ over terms and the quantifiers
/// $\forall$, $\exists$ (also bounded to a named set). Quantifier bodies are arbitrary formulas, including
/// propositional connectives. Evaluate them with <see cref="Interpretation{T}"/> and rewrite them with
/// <see cref="PredicateLogic"/>.
/// </summary>
public abstract record PredicateExpression : BooleanExpression
{
    /// <summary>Initializes a predicate-logic expression; only derived predicate and quantifier types call this.</summary>
    protected PredicateExpression() { }

    /// <summary>
    /// Creates a predicate P(x) with one variable
    /// </summary>
    public static PredicateExpression CreatePredicate(string name, Expression variable)
        => new UnaryPredicateExpression(name, variable);

    /// <summary>
    /// Creates a predicate P(x, y) with multiple variables
    /// </summary>
    public static PredicateExpression CreatePredicate(string name, params Expression[] variables)
        => new NaryPredicateExpression(name, variables);

    /// <summary>
    /// Creates a universal quantifier ∀x P(x) - "for all x, P(x) is true"
    /// </summary>
    public static PredicateExpression ForAll(Expression variable, BooleanExpression predicate)
        => new UniversalQuantifierExpression(variable, predicate);

    /// <summary>
    /// Creates an existential quantifier ∃x P(x) - "there exists x such that P(x) is true"
    /// </summary>
    public static PredicateExpression Exists(Expression variable, BooleanExpression predicate)
        => new ExistentialQuantifierExpression(variable, predicate);

    /// <summary>
    /// Creates a bounded universal quantifier ∀x∈D P(x) - "for all x in domain D, P(x) is true"
    /// </summary>
    public static PredicateExpression ForAllIn(Expression variable, Expression domain, BooleanExpression predicate)
        => new BoundedUniversalQuantifierExpression(variable, domain, predicate);

    /// <summary>
    /// Creates a bounded existential quantifier ∃x∈D P(x) - "there exists x in domain D such that P(x) is true"
    /// </summary>
    public static PredicateExpression ExistsIn(Expression variable, Expression domain, BooleanExpression predicate)
        => new BoundedExistentialQuantifierExpression(variable, domain, predicate);

    /// <summary>
    /// The equality atom $s = t$ of first-order logic with equality; it is the binary predicate named <c>=</c>, which
    /// <see cref="Interpretation{T}"/> interprets as equality of domain elements unless a predicate <c>=</c> is registered.
    /// </summary>
    public static PredicateExpression Equal(Expression left, Expression right) => new NaryPredicateExpression("=", left, right);
}

/// <summary>
/// Unary predicate P(x) - predicate with one argument
/// </summary>
/// <param name="PredicateName">Name of the predicate symbol $P$.</param>
/// <param name="Argument">The argument term $t$.</param>
public record UnaryPredicateExpression(string PredicateName, Expression Argument) : PredicateExpression
{
    /// <summary>The symbol object of an atom built with <c>P[x]</c>; <c>null</c> for an atom identified by its name.</summary>
    public Predicate? Symbol { get; internal init; }

    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
    {
        // Predicate evaluation requires domain knowledge and interpretation
        // In symbolic form, we cannot evaluate without a model
        throw new InvalidOperationException($"Cannot evaluate predicate {PredicateName}({Argument}) without domain interpretation");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Argument.GetVariables();

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => this;

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => this;

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor)
        => visitor is IPredicateLogicVisitor<T> predicateVisitor
            ? predicateVisitor.VisitUnaryPredicate(this)
            : throw new NotSupportedException($"Visitor {visitor.GetType().Name} does not support predicate logic");

    /// <inheritdoc/>
    public override string ToString() => $"{PredicateName}({Argument})";
}

/// <summary>
/// N-ary predicate P(x₁, x₂, ..., xₙ) - predicate with multiple arguments
/// </summary>
/// <param name="PredicateName">Name of the predicate symbol $P$.</param>
/// <param name="Arguments">The argument terms $t_1, \dots, t_n$.</param>
public partial record NaryPredicateExpression(string PredicateName, IReadOnlyList<Expression> Arguments) : PredicateExpression
{
    /// <summary>The symbol object of an atom built with <c>P[x, y]</c>; <c>null</c> for an atom identified by its name.</summary>
    public Predicate? Symbol { get; internal init; }

    /// <summary>Creates the predicate $P(t_1, \dots, t_n)$ from its name and the argument terms.</summary>
    public NaryPredicateExpression(string predicateName, params Expression[] arguments)
        : this(predicateName, arguments.ToList().AsReadOnly()) { }

    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
    {
        throw new InvalidOperationException($"Cannot evaluate predicate {PredicateName}({string.Join(", ", Arguments)}) without domain interpretation");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Arguments.SelectMany(arg => arg.GetVariables()).ToImmutableHashSet();

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => this;

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => this;

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor)
        => visitor is IPredicateLogicVisitor<T> predicateVisitor
            ? predicateVisitor.VisitNaryPredicate(this)
            : throw new NotSupportedException($"Visitor {visitor.GetType().Name} does not support predicate logic");

    /// <summary>Structural equality: same predicate name and equal argument terms.</summary>
    public virtual bool Equals(NaryPredicateExpression? other)
        => other is not null && PredicateName == other.PredicateName && ReferenceEquals(Symbol, other.Symbol) && Arguments.SequenceEqual(other.Arguments);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(PredicateName);
        hash.Add(Symbol);
        foreach (var a in Arguments)
        {
            hash.Add(a);
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() => PredicateName == "=" && Arguments.Count == 2
        ? $"{Arguments[0]} = {Arguments[1]}"
        : $"{PredicateName}({string.Join(", ", Arguments)})";
}

/// <summary>
/// Universal quantifier ∀x P(x) - "for all x, P(x) is true"
/// </summary>
/// <param name="BoundVariable">The variable $x$ bound by the quantifier.</param>
/// <param name="Predicate">The quantified predicate $P(x)$.</param>
public record UniversalQuantifierExpression(Expression BoundVariable, BooleanExpression Predicate) : PredicateExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
    {
        // Universal quantification requires domain interpretation
        throw new InvalidOperationException($"Cannot evaluate ∀{BoundVariable} {Predicate} without domain specification");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        // Quantified variable is bound, so remove it from free variables
        var predicateVars = Predicate.GetVariables();
        var boundVar = BoundVariable.GetVariables();
        return predicateVars.Except(boundVar).ToImmutableHashSet();
    }

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor)
        => visitor is IPredicateLogicVisitor<T> predicateVisitor
            ? predicateVisitor.VisitUniversalQuantifier(this)
            : throw new NotSupportedException($"Visitor {visitor.GetType().Name} does not support predicate logic");

    /// <inheritdoc/>
    public override string ToString() => $"∀{BoundVariable} {Predicate}";
}

/// <summary>
/// Existential quantifier ∃x P(x) - "there exists x such that P(x) is true"
/// </summary>
/// <param name="BoundVariable">The variable $x$ bound by the quantifier.</param>
/// <param name="Predicate">The quantified predicate $P(x)$.</param>
public record ExistentialQuantifierExpression(Expression BoundVariable, BooleanExpression Predicate) : PredicateExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
    {
        throw new InvalidOperationException($"Cannot evaluate ∃{BoundVariable} {Predicate} without domain specification");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        var predicateVars = Predicate.GetVariables();
        var boundVar = BoundVariable.GetVariables();
        return predicateVars.Except(boundVar).ToImmutableHashSet();
    }

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor)
        => visitor is IPredicateLogicVisitor<T> predicateVisitor
            ? predicateVisitor.VisitExistentialQuantifier(this)
            : throw new NotSupportedException($"Visitor {visitor.GetType().Name} does not support predicate logic");

    /// <inheritdoc/>
    public override string ToString() => $"∃{BoundVariable} {Predicate}";
}

/// <summary>
/// Bounded universal quantifier ∀x∈D P(x) - "for all x in domain D, P(x) is true"
/// </summary>
/// <param name="BoundVariable">The variable $x$ bound by the quantifier.</param>
/// <param name="Domain">The domain $D$ of the bounded quantifier.</param>
/// <param name="Predicate">The quantified predicate $P(x)$.</param>
public record BoundedUniversalQuantifierExpression(Expression BoundVariable, Expression Domain, BooleanExpression Predicate) : PredicateExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
    {
        throw new InvalidOperationException($"Cannot evaluate ∀{BoundVariable}∈{Domain} {Predicate} without domain interpretation");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        var predicateVars = Predicate.GetVariables();
        var domainVars = Domain.GetVariables();
        var boundVar = BoundVariable.GetVariables();
        return predicateVars.Union(domainVars).Except(boundVar).ToImmutableHashSet();
    }

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor)
        => visitor is IPredicateLogicVisitor<T> predicateVisitor
            ? predicateVisitor.VisitBoundedUniversalQuantifier(this)
            : throw new NotSupportedException($"Visitor {visitor.GetType().Name} does not support predicate logic");

    /// <inheritdoc/>
    public override string ToString() => $"∀{BoundVariable}∈{Domain} {Predicate}";
}

/// <summary>
/// Bounded existential quantifier ∃x∈D P(x) - "there exists x in domain D such that P(x) is true"
/// </summary>
/// <param name="BoundVariable">The variable $x$ bound by the quantifier.</param>
/// <param name="Domain">The domain $D$ of the bounded quantifier.</param>
/// <param name="Predicate">The quantified predicate $P(x)$.</param>
public record BoundedExistentialQuantifierExpression(Expression BoundVariable, Expression Domain, BooleanExpression Predicate) : PredicateExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
    {
        throw new InvalidOperationException($"Cannot evaluate ∃{BoundVariable}∈{Domain} {Predicate} without domain interpretation");
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        var predicateVars = Predicate.GetVariables();
        var domainVars = Domain.GetVariables();
        var boundVar = BoundVariable.GetVariables();
        return predicateVars.Union(domainVars).Except(boundVar).ToImmutableHashSet();
    }

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor)
        => visitor is IPredicateLogicVisitor<T> predicateVisitor
            ? predicateVisitor.VisitBoundedExistentialQuantifier(this)
            : throw new NotSupportedException($"Visitor {visitor.GetType().Name} does not support predicate logic");

    /// <inheritdoc/>
    public override string ToString() => $"∃{BoundVariable}∈{Domain} {Predicate}";
}

/// <summary>
/// Visitor interface for predicate logic expressions
/// </summary>
public interface IPredicateLogicVisitor<T> : IBooleanExpressionVisitor<T>
{
    /// <summary>Visits a <see cref="UnaryPredicateExpression"/> node.</summary>
    /// <param name="unaryPredicate">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitUnaryPredicate(UnaryPredicateExpression unaryPredicate);
    /// <summary>Visits a <see cref="NaryPredicateExpression"/> node.</summary>
    /// <param name="naryPredicate">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitNaryPredicate(NaryPredicateExpression naryPredicate);
    /// <summary>Visits a <see cref="UniversalQuantifierExpression"/> node.</summary>
    /// <param name="universalQuantifier">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitUniversalQuantifier(UniversalQuantifierExpression universalQuantifier);
    /// <summary>Visits a <see cref="ExistentialQuantifierExpression"/> node.</summary>
    /// <param name="existentialQuantifier">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitExistentialQuantifier(ExistentialQuantifierExpression existentialQuantifier);
    /// <summary>Visits a <see cref="BoundedUniversalQuantifierExpression"/> node.</summary>
    /// <param name="boundedUniversalQuantifier">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitBoundedUniversalQuantifier(BoundedUniversalQuantifierExpression boundedUniversalQuantifier);
    /// <summary>Visits a <see cref="BoundedExistentialQuantifierExpression"/> node.</summary>
    /// <param name="boundedExistentialQuantifier">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitBoundedExistentialQuantifier(BoundedExistentialQuantifierExpression boundedExistentialQuantifier);
}

/// <summary>
/// Extension methods for creating predicate logic expressions with fluent syntax
/// </summary>
public static class PredicateLogicExtensions
{
    /// <summary>
    /// Creates a universal quantifier: x.ForAll(P) creates ∀x P(x)
    /// </summary>
    public static PredicateExpression ForAll(this Expression variable, BooleanExpression predicate)
        => PredicateExpression.ForAll(variable, predicate);

    /// <summary>
    /// Creates an existential quantifier: x.Exists(P) creates ∃x P(x)
    /// </summary>
    public static PredicateExpression Exists(this Expression variable, BooleanExpression predicate)
        => PredicateExpression.Exists(variable, predicate);

    /// <summary>
    /// Creates a bounded universal quantifier: x.ForAllIn(Domain, P) creates ∀x∈Domain P(x)
    /// </summary>
    public static PredicateExpression ForAllIn(this Expression variable, Expression domain, BooleanExpression predicate)
        => PredicateExpression.ForAllIn(variable, domain, predicate);

    /// <summary>
    /// Creates a bounded existential quantifier: x.ExistsIn(Domain, P) creates ∃x∈Domain P(x)
    /// </summary>
    public static PredicateExpression ExistsIn(this Expression variable, Expression domain, BooleanExpression predicate)
        => PredicateExpression.ExistsIn(variable, domain, predicate);
}

/// <summary>
/// Domain for predicate interpretation - enables evaluation of quantified expressions
/// </summary>
public interface IDomain<T>
{
    /// <summary>
    /// All elements in the domain
    /// </summary>
    IEnumerable<T> Elements { get; }

    /// <summary>
    /// Check if an element belongs to this domain
    /// </summary>
    bool Contains(T element);

    /// <summary>
    /// Apply a predicate to an element
    /// </summary>
    bool EvaluatePredicate(string predicateName, T element);

    /// <summary>
    /// Apply a multi-argument predicate
    /// </summary>
    bool EvaluatePredicate(string predicateName, params T[] arguments);
}

/// <summary>
/// Finite domain implementation for predicate evaluation
/// </summary>
public class FiniteDomain<T> : IDomain<T>
{
    private readonly HashSet<T> _elements;
    private readonly Dictionary<string, Func<T, bool>> _unaryPredicates;
    private readonly Dictionary<string, Func<T[], bool>> _naryPredicates;
    private readonly Dictionary<Predicate, Func<T[], bool>> _symbols = [];

    /// <summary>Creates a finite domain $D$ from <paramref name="elements"/>; duplicates are removed.</summary>
    public FiniteDomain(IEnumerable<T> elements)
    {
        _elements = new HashSet<T>(elements);
        _unaryPredicates = new Dictionary<string, Func<T, bool>>();
        _naryPredicates = new Dictionary<string, Func<T[], bool>>();
    }

    /// <summary>All elements of the domain $D$.</summary>
    public IEnumerable<T> Elements => _elements;

    /// <summary>Tests whether <paramref name="element"/> belongs to $D$.</summary>
    public bool Contains(T element) => _elements.Contains(element);

    /// <summary>Registers (or replaces) the unary predicate <paramref name="name"/> as the interpretation $P^D \subseteq D$.</summary>
    public void AddPredicate(string name, Func<T, bool> predicate)
        => _unaryPredicates[name] = predicate;

    /// <summary>Registers (or replaces) the n-ary predicate <paramref name="name"/> as a relation on $D^n$.</summary>
    public void AddPredicate(string name, Func<T[], bool> predicate)
        => _naryPredicates[name] = predicate;

    /// <summary>Registers (or replaces) the interpretation of the unary predicate symbol <paramref name="predicate"/>.</summary>
    /// <exception cref="ArgumentException">The symbol does not take one argument.</exception>
    public void AddPredicate(Predicate predicate, Func<T, bool> holds)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(holds);
        if (predicate.Arity != 1)
        {
            throw new ArgumentException($"{predicate} takes {predicate.Arity} arguments, the relation takes one.", nameof(holds));
        }

        _symbols[predicate] = a => holds(a[0]);
    }

    /// <summary>Registers (or replaces) the interpretation of the predicate symbol <paramref name="predicate"/> of any arity.</summary>
    public void AddPredicate(Predicate predicate, Func<T[], bool> holds)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(holds);
        _symbols[predicate] = holds;
    }

    /// <summary>Evaluates the predicate symbol <paramref name="predicate"/> at <paramref name="arguments"/>.</summary>
    /// <exception cref="ArgumentException">The number of arguments differs from the arity.</exception>
    /// <exception cref="InvalidOperationException">The symbol has no interpretation.</exception>
    public bool EvaluatePredicate(Predicate predicate, params T[] arguments)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        if (arguments.Length != predicate.Arity)
        {
            throw new ArgumentException($"{predicate} takes {predicate.Arity} argument(s), but {arguments.Length} were given.", nameof(arguments));
        }

        return _symbols.TryGetValue(predicate, out var holds) ? holds(arguments)
            : throw new InvalidOperationException($"The predicate symbol {predicate} has no interpretation in this domain.");
    }

    /// <summary>Evaluates the unary predicate <paramref name="predicateName"/> at <paramref name="element"/>; an unregistered name yields <c>false</c>.</summary>
    public bool EvaluatePredicate(string predicateName, T element)
        => _unaryPredicates.TryGetValue(predicateName, out var predicate) && predicate(element);

    /// <summary>Evaluates the n-ary predicate <paramref name="predicateName"/> at <paramref name="arguments"/>; an unregistered name yields <c>false</c>.</summary>
    public bool EvaluatePredicate(string predicateName, params T[] arguments)
        => _naryPredicates.TryGetValue(predicateName, out var predicate) && predicate(arguments);

    /// <summary>
    /// The structure with this domain and the registered predicates (unary ones with arity 1, n-ary ones with any arity),
    /// for evaluating composite formulas.
    /// </summary>
    public Interpretation<T> ToInterpretation()
    {
        var result = new Interpretation<T>(_elements);
        foreach (var (name, p) in _naryPredicates)
        {
            result = result.WithPredicate(name, -1, a => p([.. a]));
        }

        foreach (var (name, p) in _unaryPredicates)
        {
            result = result.WithPredicate(name, p);
        }

        foreach (var (symbol, p) in _symbols)
        {
            result = result.With(symbol, a => p([.. a]));
        }

        return result;
    }
}

/// <summary>
/// Quantifier evaluator for finite domains
/// </summary>
public static class QuantifierEvaluator
{
    /// <summary>
    /// Evaluate universal quantifier over finite domain
    /// </summary>
    /// <remarks>
    /// Evaluates only a single registered predicate name, not a composite formula: $\forall x \in D: P(x)$.
    /// </remarks>
    public static bool EvaluateForAll<T>(IDomain<T> domain, string predicateName)
        => domain.Elements.All(element => domain.EvaluatePredicate(predicateName, element));

    /// <summary>
    /// Evaluate existential quantifier over finite domain
    /// </summary>
    public static bool EvaluateExists<T>(IDomain<T> domain, string predicateName)
        => domain.Elements.Any(element => domain.EvaluatePredicate(predicateName, element));

    /// <summary>$\forall x \in D: P(x)$ for a unary predicate symbol.</summary>
    public static bool EvaluateForAll<T>(FiniteDomain<T> domain, Predicate predicate)
        => domain.Elements.All(element => domain.EvaluatePredicate(predicate, element));

    /// <summary>$\exists x \in D: P(x)$ for a unary predicate symbol.</summary>
    public static bool EvaluateExists<T>(FiniteDomain<T> domain, Predicate predicate)
        => domain.Elements.Any(element => domain.EvaluatePredicate(predicate, element));

    /// <summary>
    /// Evaluates an arbitrary sentence, e.g. $\forall x\,(P(x) \Rightarrow Q(x))$, over the domain and its registered
    /// predicates (see <see cref="Interpretation{T}"/>).
    /// </summary>
    public static bool Evaluate<T>(FiniteDomain<T> domain, BooleanExpression sentence) => domain.ToInterpretation().IsModelOf(sentence);
}
