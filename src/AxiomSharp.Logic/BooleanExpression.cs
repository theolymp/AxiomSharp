using AxiomSharp.Core.Expressions;
#nullable enable

namespace AxiomSharp.Logic;

/// <summary>
/// Represents a boolean expression in the symbolic logic system.
/// </summary>
public abstract record BooleanExpression
{
    /// <summary>
    /// Evaluates the expression with the given variable assignments.
    /// </summary>
    public abstract bool Evaluate(IReadOnlyDictionary<string, bool> variables);

    /// <summary>Evaluates the expression for values given by the variables themselves: <c>f.Evaluate(p.Is(true), q.Is(false))</c>.</summary>
    /// <exception cref="ArgumentException">A variable gets both values.</exception>
    public bool Evaluate(params ReadOnlySpan<BooleanBinding> values)
    {
        var variables = new Dictionary<string, bool>(values.Length, StringComparer.Ordinal);
        foreach (var binding in values)
        {
            ArgumentNullException.ThrowIfNull(binding, nameof(values));
            if (!variables.TryAdd(binding.Variable.Name, binding.Value) && variables[binding.Variable.Name] != binding.Value)
            {
                throw new ArgumentException($"'{binding.Variable.Name}' gets both values.", nameof(values));
            }
        }

        return Evaluate(variables);
    }

    /// <summary>This variable with a value, for <see cref="Evaluate(ReadOnlySpan{BooleanBinding})"/>.</summary>
    /// <exception cref="ArgumentException">The formula is not a single variable.</exception>
    public BooleanBinding Is(bool value) => new(AsVariable(this), value);

    internal static BooleanVariable AsVariable(BooleanExpression formula)
        => formula as BooleanVariable ?? throw new ArgumentException($"'{formula}' is not a variable.", nameof(formula));

    internal static List<string> NamesOf(IReadOnlyList<BooleanExpression> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        var names = variables.Select(v => AsVariable(v).Name).ToList();
        return names.Distinct(StringComparer.Ordinal).Count() == names.Count
            ? names : throw new ArgumentException("Each variable can be listed once.", nameof(variables));
    }

    /// <summary>
    /// Gets all variable names used in this expression.
    /// </summary>
    public abstract ImmutableHashSet<string> GetVariables();

    /// <summary>
    /// Simplifies the expression using boolean algebra rules.
    /// </summary>
    /// <remarks>
    /// Delegates to <see cref="BooleanNormalForms.Simplify"/>: constants, idempotence, complement, double negation,
    /// absorption and the local laws of $\oplus$, $\Rightarrow$ and $\Leftrightarrow$. It is not a complete minimizer
    /// (see <see cref="QuineMcCluskey"/>).
    /// </remarks>
    public abstract BooleanExpression Simplify();

    /// <summary>
    /// Converts the expression to its normal form, the disjunctive normal form obtained by rewriting.
    /// </summary>
    /// <remarks>
    /// Eliminates $\Rightarrow$, $\Leftrightarrow$ and $\oplus$, pushes negations inwards (De Morgan), distributes $\wedge$
    /// over $\vee$ and removes contradictory and absorbed terms (<see cref="BooleanNormalForms.ToDNF"/>). For the
    /// conjunctive normal form use <see cref="BooleanNormalForms.ToCNF"/>, for minimal forms <see cref="QuineMcCluskey"/>.
    /// Predicates are atoms; quantified formulas are atoms of the outer form, their bodies are normalised as well.
    /// </remarks>
    public abstract BooleanExpression ToNormalForm();

    /// <summary>
    /// Accepts a visitor for pattern matching and transformation.
    /// </summary>
    public abstract T Accept<T>(IBooleanExpressionVisitor<T> visitor);

    // Convenience methods for creating Boolean expressions
    /// <summary>
    /// A Boolean variable named after the C# variable it is assigned to, as <c>Var.New()</c> does:
    /// <c>var rain = BooleanExpression.Variable();</c>. Two variables of the same name are the same statement.
    /// </summary>
    [CapturesName]
    public static BooleanExpression Variable(string? name = null) =>
        new BooleanVariable(name ?? $"#{Interlocked.Increment(ref s_unnamed)}");
    /// <summary>Creates several propositional variables at once: <c>var (a, b, c) = BooleanExpression.Variables("a", "b", "c");</c></summary>
    private static int s_unnamed;

    public static BooleanVariableSet Variables(params string[] names) => new([.. names.Select(Variable)]);
    /// <summary>Returns the truth constant $\top$ (<c>true</c>) or $\bot$ (<c>false</c>) for <paramref name="value"/>.</summary>
    public static BooleanExpression Constant(bool value) => value ? BooleanConstant.TrueValue : BooleanConstant.FalseValue;
    /// <summary>The constant $\top$ (always true).</summary>
    public static BooleanExpression True => BooleanConstant.TrueValue;
    /// <summary>The constant $\bot$ (always false).</summary>
    public static BooleanExpression False => BooleanConstant.FalseValue;

    // Boolean algebra operations
    /// <summary>Conjunction $p \wedge q$: true iff both operands are true.</summary>
    public BooleanExpression And(BooleanExpression other) => new AndExpression(this, other);
    /// <summary>Disjunction $p \vee q$: true iff at least one operand is true.</summary>
    public BooleanExpression Or(BooleanExpression other) => new OrExpression(this, other);
    /// <summary>Negation $\neg p$.</summary>
    public BooleanExpression Not() => new NotExpression(this);
    /// <summary>Implication $p \Rightarrow q$, equivalent to $\neg p \vee q$.</summary>
    public BooleanExpression Implies(BooleanExpression other) => new ImpliesExpression(this, other);
    /// <summary>Equivalence $p \Leftrightarrow q$: true iff both operands have the same truth value.</summary>
    public BooleanExpression Iff(BooleanExpression other) => new IffExpression(this, other);
    /// <summary>Exclusive or $p \oplus q = (p \wedge \neg q) \vee (\neg p \wedge q)$.</summary>
    public BooleanExpression Xor(BooleanExpression other) => new XorExpression(this, other);


    // Operator overloads for more natural syntax

    /// <summary>
    /// Logical AND operator (&amp;)
    /// </summary>
    public static BooleanExpression operator &(BooleanExpression left, BooleanExpression right)
        => new AndExpression(left, right);

    /// <summary>
    /// Logical OR operator (|)
    /// </summary>
    public static BooleanExpression operator |(BooleanExpression left, BooleanExpression right)
        => new OrExpression(left, right);

    /// <summary>
    /// Logical NOT operator (!)
    /// </summary>
    public static BooleanExpression operator !(BooleanExpression operand)
        => new NotExpression(operand);

    /// <summary>Negation $\neg p$ written <c>~p</c>, the same as <c>!p</c>.</summary>
    public static BooleanExpression operator ~(BooleanExpression operand)
        => new NotExpression(operand);

    /// <summary>Negation $\neg p$ written <c>-p</c>, the same as <c>!p</c>; there is no binary minus.</summary>
    public static BooleanExpression operator -(BooleanExpression operand)
        => new NotExpression(operand);

    /// <summary>
    /// Logical XOR operator (^)
    /// </summary>
    public static BooleanExpression operator ^(BooleanExpression left, BooleanExpression right)
        => new XorExpression(left, right);

    /// <summary>
    /// Implication operator: <c>p &gt;&gt; q</c> is $p \Rightarrow q$, see <see cref="Implies(BooleanExpression)"/>.
    /// Shift binds tighter than <c>&amp;</c> and <c>|</c>, so parenthesise mixed formulas: <c>(p &amp; q) &gt;&gt; r</c>.
    /// </summary>
    public static BooleanExpression operator >>(BooleanExpression antecedent, BooleanExpression consequent)
        => new ImpliesExpression(antecedent, consequent);

    /// <summary>
    /// Truth value for conditions: <c>if (f)</c> and <c>f ? a : b</c> are <c>true</c> exactly when <paramref name="operand"/>
    /// is closed (no free variables) and evaluates to $\top$. A formula with free variables has no truth value of its
    /// own and counts as not true here (use <see cref="Evaluate"/>, <see cref="BooleanAlgebra.IsTautology"/> or
    /// <see cref="BooleanAlgebra.IsSatisfiable"/>). With <c>operator false</c> this also makes <c>p || q</c> and
    /// <c>p &amp;&amp; q</c> build <c>p | q</c> and <c>p &amp; q</c>; only a closed left operand short-circuits, and then
    /// the result ($\top$ resp. $\bot$) is equivalent to the full formula.
    /// </summary>
    /// <remarks>
    /// There is deliberately no implicit conversion to <see cref="bool"/>: overload resolution would prefer
    /// <c>Console.WriteLine(bool)</c> or <c>StringBuilder.Append(bool)</c> over the <c>object</c> overloads, so printing
    /// a formula would evaluate it.
    /// </remarks>
    public static bool operator true(BooleanExpression operand)
        => operand is not null && operand.GetVariables().IsEmpty && operand.Evaluate(NoVariables);

    /// <summary>Counterpart of the <c>true</c> operator: <c>true</c> exactly for a closed formula that evaluates to $\bot$.</summary>
    public static bool operator false(BooleanExpression operand)
        => operand is not null && operand.GetVariables().IsEmpty && !operand.Evaluate(NoVariables);

    private static readonly IReadOnlyDictionary<string, bool> NoVariables =
        System.Collections.Immutable.ImmutableDictionary<string, bool>.Empty;

    /// <summary>Lifts <c>true</c>/<c>false</c> to the constants $\top$/$\bot$, so <c>p &amp; true</c> and <c>p &gt;&gt; false</c> work.</summary>
    public static implicit operator BooleanExpression(bool value) => Constant(value);

    /// <summary>Parses a formula written on paper, see <see cref="BooleanParser"/>: <c>BooleanExpression.Parse("p -&gt; (q | !r)")</c>.</summary>
    public static BooleanExpression Parse(string text) => BooleanParser.Parse(text);

    /// <summary>
    /// Implicit parse: <c>BooleanExpression p = "p";</c> is the variable $p$ and <c>p &amp; "q"</c> or
    /// <c>"p -&gt; q"</c> as an operand is parsed with <see cref="BooleanParser"/>.
    /// </summary>
    public static implicit operator BooleanExpression(string text) => BooleanParser.Parse(text);

    /// <summary>
    /// Writes the formula compactly in the given notation with as few parentheses as possible:
    /// <c>f.ToString(BooleanStyle.Symbols)</c>. <see cref="Parse"/> reads a propositional formula back to the same tree,
    /// provided the variable names are identifiers other than the reserved words. <c>ToString()</c> keeps the explicit
    /// form <c>(NOT(a) AND b)</c>, which <see cref="Parse"/> reads back under the same conditions.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="BooleanStyle.Engineering"/> with a name of two or more letters, which would be read as a product.
    /// </exception>
    public string ToString(BooleanStyle style) => BooleanPrinter.Print(this, style);

    /// <summary>Karnaugh map of this formula (1 to 8 variables), see <see cref="KarnaughMap"/>.</summary>
    public KarnaughMap ToKarnaughMap() => KarnaughMap.From(this);

    // Extended operations (Informatik)
    /// <summary>
    /// NAND operation: ¬(p ∧ q) = p↑q (Sheffer function)
    /// </summary>
    public BooleanExpression Nand(BooleanExpression other) => new AndExpression(this, other).Not();

    /// <summary>
    /// NOR operation: ¬(p ∨ q) = p↓q (Nicod function)
    /// </summary>
    public BooleanExpression Nor(BooleanExpression other) => new OrExpression(this, other).Not();
}
/// <summary>
/// Represents a boolean constant (true or false).
/// </summary>
/// <param name="Value">The truth value.</param>
public sealed record BooleanConstant(bool Value) : BooleanExpression
{
    /// <summary>The shared <see cref="BooleanConstant"/> instance for $\top$.</summary>
    public static readonly BooleanConstant TrueValue = new(true);
    /// <summary>The shared <see cref="BooleanConstant"/> instance for $\bot$.</summary>
    public static readonly BooleanConstant FalseValue = new(false);

    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables) => Value;

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => ImmutableHashSet<string>.Empty;

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => this;

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => this;

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor) => visitor.VisitConstant(this);

    /// <inheritdoc/>
    public override string ToString() => Value ? "TRUE" : "FALSE";
}

/// <summary>
/// Represents a boolean variable.
/// </summary>
/// <param name="Name">The variable name.</param>
public sealed record BooleanVariable(string Name) : BooleanExpression
{
    // tells created nets of the same name apart; not part of equality, hashing or printing
    internal object? Identity { get; init; }

    /// <summary>Variables are equal when their names are equal.</summary>
    public bool Equals(BooleanVariable? other) => other is not null && string.Equals(Name, other.Name, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(typeof(BooleanVariable), Name);

    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
    {
        if (!variables.TryGetValue(Name, out var value))
        {
            throw new ArgumentException($"Variable '{Name}' not found in assignments.");
        }

        return value;
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => ImmutableHashSet.Create(Name);

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => this;

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => this;

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor) => visitor.VisitVariable(this);

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>
/// Represents a NOT operation (negation).
/// </summary>
/// <param name="Operand">The negated operand.</param>
public sealed record NotExpression(BooleanExpression Operand) : BooleanExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
        => !Operand.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Operand.GetVariables();

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor) => visitor.VisitNot(this);

    /// <inheritdoc/>
    public override string ToString() => $"NOT({Operand})";
}

/// <summary>
/// Represents an AND operation (conjunction).
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public sealed record AndExpression(BooleanExpression Left, BooleanExpression Right) : BooleanExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
        => Left.Evaluate(variables) && Right.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor) => visitor.VisitAnd(this);

    /// <inheritdoc/>
    public override string ToString() => $"({Left} AND {Right})";
}

/// <summary>
/// Represents an OR operation (disjunction).
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public sealed record OrExpression(BooleanExpression Left, BooleanExpression Right) : BooleanExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
        => Left.Evaluate(variables) || Right.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor) => visitor.VisitOr(this);

    /// <inheritdoc/>
    public override string ToString() => $"({Left} OR {Right})";
}

/// <summary>
/// Represents an XOR operation (exclusive or).
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public sealed record XorExpression(BooleanExpression Left, BooleanExpression Right) : BooleanExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
        => Left.Evaluate(variables) ^ Right.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor) => visitor.VisitXor(this);

    /// <inheritdoc/>
    public override string ToString() => $"({Left} XOR {Right})";
}

/// <summary>
/// Represents an IMPLIES operation (implication).
/// </summary>
/// <param name="Antecedent">The premise $p$ of $p \Rightarrow q$.</param>
/// <param name="Consequent">The conclusion $q$ of $p \Rightarrow q$.</param>
public sealed record ImpliesExpression(BooleanExpression Antecedent, BooleanExpression Consequent) : BooleanExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
        => !Antecedent.Evaluate(variables) || Consequent.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Antecedent.GetVariables().Union(Consequent.GetVariables());

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor) => visitor.VisitImplies(this);

    /// <inheritdoc/>
    public override string ToString() => $"({Antecedent} => {Consequent})";
}

/// <summary>
/// Represents an IFF operation (if and only if / biconditional).
/// </summary>
/// <param name="Left">Left operand.</param>
/// <param name="Right">Right operand.</param>
public sealed record IffExpression(BooleanExpression Left, BooleanExpression Right) : BooleanExpression
{
    /// <inheritdoc/>
    public override bool Evaluate(IReadOnlyDictionary<string, bool> variables)
        => Left.Evaluate(variables) == Right.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Left.GetVariables().Union(Right.GetVariables());

    /// <inheritdoc/>
    public override BooleanExpression Simplify() => BooleanNormalForms.Simplify(this);

    /// <inheritdoc/>
    public override BooleanExpression ToNormalForm() => BooleanNormalForms.ToDNF(this);

    /// <inheritdoc/>
    public override T Accept<T>(IBooleanExpressionVisitor<T> visitor) => visitor.VisitIff(this);

    /// <inheritdoc/>
    public override string ToString() => $"({Left} IFF {Right})";
}

/// <summary>
/// Visitor pattern interface for boolean expressions.
/// </summary>
public interface IBooleanExpressionVisitor<out T>
{
    /// <summary>Visits a <see cref="BooleanConstant"/> node.</summary>
    /// <param name="constant">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitConstant(BooleanConstant constant);
    /// <summary>Visits a <see cref="BooleanVariable"/> node.</summary>
    /// <param name="variable">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitVariable(BooleanVariable variable);
    /// <summary>Visits a <see cref="NotExpression"/> node.</summary>
    /// <param name="not">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitNot(NotExpression not);
    /// <summary>Visits a <see cref="AndExpression"/> node.</summary>
    /// <param name="and">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitAnd(AndExpression and);
    /// <summary>Visits a <see cref="OrExpression"/> node.</summary>
    /// <param name="or">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitOr(OrExpression or);
    /// <summary>Visits a <see cref="XorExpression"/> node.</summary>
    /// <param name="xor">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitXor(XorExpression xor);
    /// <summary>Visits a <see cref="ImpliesExpression"/> node.</summary>
    /// <param name="implies">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitImplies(ImpliesExpression implies);
    /// <summary>Visits a <see cref="IffExpression"/> node.</summary>
    /// <param name="iff">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitIff(IffExpression iff);
}

/// <summary>A propositional variable together with its truth value.</summary>
/// <param name="Variable">The variable.</param>
/// <param name="Value">Its value.</param>
public sealed record BooleanBinding(BooleanVariable Variable, bool Value);
