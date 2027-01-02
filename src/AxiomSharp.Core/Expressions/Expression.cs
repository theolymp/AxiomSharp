#nullable enable

using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// An exact symbolic formula: a tree of numbers, variables, operations and functions. Build it with the operators,
/// with <see cref="Parse"/> or with members such as <see cref="Sin"/>; then simplify, evaluate, differentiate, integrate, solve
/// or print it. Values are immutable: every operation returns a new expression.
/// </summary>
/// <example><code>
/// var x = Expression.Variable("x");
/// Expression f = x * x - 4;
/// var roots = f.Solve(x).Solutions;      // -2 and 2
/// var value = f.Evaluate(x.Is(3));       // 5
/// </code></example>
public abstract partial record Expression : IFormattable, IMathFormattable,
    IAdditionOperators<Expression, Expression, Expression>, ISubtractionOperators<Expression, Expression, Expression>,
    IMultiplyOperators<Expression, Expression, Expression>, IDivisionOperators<Expression, Expression, Expression>,
    IUnaryNegationOperators<Expression, Expression>, IAdditiveIdentity<Expression, Expression>,
    IMultiplicativeIdentity<Expression, Expression>, IEqualityOperators<Expression, Expression, bool>
{
    /// <summary>The constant $0$, the additive identity (BCL generic math; <c>Matrix&lt;Expression&gt;</c>).</summary>
    public static Expression AdditiveIdentity => Constant(Rational.Zero);

    /// <summary>The constant $1$, the multiplicative identity (BCL generic math).</summary>
    public static Expression MultiplicativeIdentity => Constant(Rational.One);

    /// <summary>
    /// Evaluates this expression with the given variable values.
    /// </summary>
    /// <param name="variables">Dictionary mapping variable names to their values</param>
    /// <returns>The evaluated result as a Rational number</returns>
    public abstract Rational Evaluate(IReadOnlyDictionary<string, Rational> variables);

    // Trees of exact operations (numbers, variables, + - * /, whole powers) need no bound: their value without the bookkeeping,
    // or false for anything else and for deep trees.
    internal virtual bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        value = default;
        return false;
    }

    private protected const int ExactDepth = 100;

    // The value with a bound of its error, see BallEvaluator.
    internal virtual Ball EvaluateBall(in BallState state) => BallEvaluator.Foreign(this, state);

    /// <summary>
    /// Gets all variables used in this expression.
    /// </summary>
    /// <returns>Set of variable names</returns>
    public abstract ImmutableHashSet<string> GetVariables();

    /// <summary>
    /// Returns <c>true</c> if the variable <paramref name="name"/> occurs in this expression. Same answer as
    /// <c>GetVariables().Contains(name)</c>, but without building the set (stops at the first match).
    /// </summary>
    /// <param name="name">The variable name; <c>null</c> never occurs.</param>
    public virtual bool ContainsVariable(string name) => name is not null && GetVariables().Contains(name);

    /// <summary>
    /// Simplifies this expression using algebraic rules with caching for performance.
    /// </summary>
    /// <returns>A simplified expression</returns>
    /// <example><code>
    /// var x = Expression.Variable("x");
    /// var f = (x + x - x + 0 * x).Simplify();   // x
    /// </code></example>
    public virtual Expression Simplify()
    {
        if (s_simplifying)
        {
            return SimplifyOnce();
        }

        s_simplifying = true;
        try
        {
            // Rules can build new nodes that other rules still apply to (4·(-1/x) = -4/x), so the outermost call
            // repeats until nothing changes. The bound guards against two rules that undo each other.
            var input = this;
            var result = SimplifyOnce();
            for (int pass = 0; pass < 3 && !ReferenceEquals(input, result) && !input.Equals(result); pass++)
            {
                input = result;
                result = input.SimplifyOnce();
            }

            return result;
        }
        finally
        {
            s_simplifying = false;
        }
    }

    [ThreadStatic]
    private static bool s_simplifying;

    private Expression SimplifyOnce()
    {
        // numbers marked as approximations keep their mark, and no cache may answer with an exact twin
        if (Approximation.In(this))
        {
            return Approximation.Through(this, static e => e.Simplify());
        }

        // While steps are recorded the cache is bypassed, otherwise a cache hit would hide the steps.
        if (Steps.IsRecording || Simplification.RationalFunctions.IsSuppressed || Assumptions.HasAmbient)
        {
            return SimplifyInternal();
        }

        // A long sum or product and nested functions form a deep spine: it is simplified bottom-up in a loop, not by recursion.
        return SpineChild(this) is { } child && SpineChild(child) is not null
            ? SimplifySpine(this)
            : Optimization.ExpressionCache.GetOrComputeSimplified(this, () => SimplifyInternal());
    }

    // The built-in +, -, *, / nodes (not subclasses): their left spines are walked iteratively.
    private protected static bool IsChainOperator(Expression node)
    {
        var type = node.GetType();
        return type == typeof(AddExpression) || type == typeof(SubtractExpression)
            || type == typeof(MultiplyExpression) || type == typeof(DivideExpression);
    }

    // The value and bound of a chain of +, -, *, /: down the left spine (divisors first), then up again.
    private protected Ball EvaluateChain(in BallState state)
    {
        var spine = new Stack<(BinaryExpression Node, Ball Divisor)>();
        Expression node = this;
        Ball result;
        while (true)
        {
            var binary = (BinaryExpression)node;
            Ball divisor = default;
            if (binary is MultiplyExpression && (StepFactor.IsOff(binary.Left, state.Variables) || StepFactor.IsOff(binary.Right, state.Variables))
                || binary is DivideExpression && StepFactor.IsOff(binary.Left, state.Variables))
            {
                result = Ball.Exact(Rational.Zero);
                break;
            }

            if (binary is DivideExpression)
            {
                divisor = BallEvaluator.Divisor(binary.Right, state);
            }

            spine.Push((binary, divisor));
            node = binary.Left;
            if (!IsChainOperator(node))
            {
                result = BallEvaluator.Child(node, state);
                break;
            }
        }

        while (spine.TryPop(out var step))
        {
            result = step.Node switch
            {
                AddExpression add => BallEvaluator.Sum(result, BallEvaluator.Child(add.Right, state), negate: false),
                SubtractExpression subtract => BallEvaluator.Sum(result, BallEvaluator.Child(subtract.Right, state), negate: true),
                MultiplyExpression multiply => BallEvaluator.Product(result, BallEvaluator.Child(multiply.Right, state)),
                _ => BallEvaluator.Quotient(result, step.Divisor),
            };
        }

        return result;
    }

    // The next node of the spine: the left operand of a chain operator or the argument of a function.
    private protected static Expression? SpineChild(Expression node) =>
        IsChainOperator(node) ? ((BinaryExpression)node).Left
        : node.GetType() == typeof(FunctionExpression) ? ((FunctionExpression)node).Argument
        : null;

    // Same order of work as the recursion: the cache is asked from the top down, then the nodes without a cached
    // result are combined from the bottom up, each left operand before its right operand.
    private static Expression SimplifySpine(Expression root)
    {
        bool cached = !(Steps.IsRecording || Simplification.RationalFunctions.IsSuppressed || Assumptions.HasAmbient);
        var spine = new Stack<Expression>();
        Expression node = root;
        Expression? result = null;
        while (SpineChild(node) is { } child && !(cached && Optimization.ExpressionCache.TryGetSimplified(node, out result)))
        {
            spine.Push(node);
            node = child;
        }

        result ??= node.Simplify();
        while (spine.TryPop(out var parent))
        {
            var inner = result;
            result = cached
                ? Optimization.ExpressionCache.GetOrComputeSimplified(parent, () => CombineSpine(parent, inner))
                : CombineSpine(parent, inner);
        }

        return result;
    }

    private static Expression CombineSpine(Expression node, Expression child) => node is BinaryExpression binary
        ? binary.Combine(child, binary.Right.Simplify())
        : ((FunctionExpression)node).Combine(child);

    // Fills the hashes below a node bottom-up, so hashing a deep tree does not recurse once per level.
    private protected static void HashBelow(Expression node)
    {
        var pending = new Stack<Expression>();
        while (Unhashed(node) is { } below)
        {
            pending.Push(below);
            node = below;
        }

        while (pending.TryPop(out var next))
        {
            _ = next.GetHashCode();
        }
    }

    private static Expression? Unhashed(Expression node)
    {
        var below = node is BinaryExpression binary ? binary.Left : (node as FunctionExpression)?.Argument;
        return below is BinaryExpression { HasHash: false } or FunctionExpression { HasHash: false } ? below : null;
    }

    // Structural equality along the spine in a loop (the equality of these nodes is the contract and the operands).
    private protected static bool SpineEquals(Expression a, Expression b)
    {
        while (true)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a.GetType() != b.GetType() || SpineChild(a) is not { } childA || SpineChild(b) is not { } childB
                || SpineChild(childA) is null)
            {
                return EqualityComparer<Expression>.Default.Equals(a, b);
            }

            bool same = a is BinaryExpression binary
                ? EqualityComparer<Expression>.Default.Equals(binary.Right, ((BinaryExpression)b).Right)
                : string.Equals(((FunctionExpression)a).FunctionName, ((FunctionExpression)b).FunctionName, StringComparison.Ordinal);
            if (!same)
            {
                return false;
            }

            a = childA;
            b = childB;
        }
    }

    /// <summary>
    /// Internal simplification logic without caching - to be overridden by subclasses.
    /// </summary>
    /// <returns>A simplified expression</returns>
    protected abstract Expression SimplifyInternal();

    private protected static int Hashed(int h)
    {
        // a product with an odd word spreads neighbouring values over all buckets; 0 stands for "not computed yet"
        ulong m = (uint)h * 0x41B75B46EE6C85EDUL;
        h = (int)(m ^ (m >> 32));
        return h == 0 ? 1 : h;
    }

    /// <summary>Folds <c>left op right</c> through the scalar leaf among the operands (null when no domain folds it).</summary>
    private protected static Expression? FoldScalar(char op, Expression left, Expression right) =>
        left is IScalarLeaf l ? l.TryFold(op, left, right) : ((IScalarLeaf)right).TryFold(op, left, right);

    /// <summary>
    /// Checks if this expression is constant (contains no variables).
    /// </summary>
    public virtual bool IsConstant => GetVariables().IsEmpty;

    /// <summary>
    /// Checks if this expression is zero.
    /// </summary>
    public virtual bool IsZero => this is ConstantExpression { Value: var v } && v.IsZero;

    /// <summary>
    /// Checks if this expression is one.
    /// </summary>
    public virtual bool IsOne => this is ConstantExpression { Value: var v } && v.IsOne;

    /// <summary>
    /// Accepts a visitor for expression transformation.
    /// </summary>
    /// <typeparam name="T">Return type of the visitor</typeparam>
    /// <param name="visitor">The visitor to accept</param>
    /// <returns>Result of the visitor operation</returns>
    public abstract T Accept<T>(IExpressionVisitor<T> visitor);

    /// <summary>
    /// Addition operator.
    /// </summary>
    public static Expression operator +(Expression left, Expression right) => new AddExpression(left, right);

    /// <summary>
    /// Subtraction operator.
    /// </summary>
    public static Expression operator -(Expression left, Expression right) => new SubtractExpression(left, right);

    /// <summary>
    /// Multiplication operator.
    /// </summary>
    public static Expression operator *(Expression left, Expression right) => new MultiplyExpression(left, right);

    /// <summary>
    /// Division operator.
    /// </summary>
    public static Expression operator /(Expression left, Expression right) => new DivideExpression(left, right);

    /// <summary>
    /// Unary negation operator.
    /// </summary>
    public static Expression operator -(Expression operand) => new NegateExpression(operand);

    /// <summary>
    /// Power operator with optimized performance.
    /// </summary>
    public static Expression Pow(Expression @base, Expression exponent) => new PowerExpression(@base, exponent);

    #region Comparison Methods

    /// <summary>
    /// Checks if this expression is greater than another when evaluated with given variables.
    /// </summary>
    /// <param name="other">The expression to compare with</param>
    /// <param name="variables">Variable values for evaluation</param>
    /// <returns>True if this expression evaluates to a value greater than the other</returns>
    public bool IsGreaterThan(Expression other, IReadOnlyDictionary<string, Rational> variables)
    {
        var thisValue = this.Evaluate(variables);
        var otherValue = other.Evaluate(variables);
        return thisValue > otherValue;
    }

    /// <summary>
    /// Checks if this expression is less than another when evaluated with given variables.
    /// </summary>
    /// <param name="other">The expression to compare with</param>
    /// <param name="variables">Variable values for evaluation</param>
    /// <returns>True if this expression evaluates to a value less than the other</returns>
    public bool IsLessThan(Expression other, IReadOnlyDictionary<string, Rational> variables)
    {
        var thisValue = this.Evaluate(variables);
        var otherValue = other.Evaluate(variables);
        return thisValue < otherValue;
    }

    /// <summary>
    /// Checks if this expression is greater than or equal to another when evaluated with given variables.
    /// </summary>
    /// <param name="other">The expression to compare with</param>
    /// <param name="variables">Variable values for evaluation</param>
    /// <returns>True if this expression evaluates to a value greater than or equal to the other</returns>
    public bool IsGreaterThanOrEqual(Expression other, IReadOnlyDictionary<string, Rational> variables)
    {
        var thisValue = this.Evaluate(variables);
        var otherValue = other.Evaluate(variables);
        return thisValue >= otherValue;
    }

    /// <summary>
    /// Checks if this expression is less than or equal to another when evaluated with given variables.
    /// </summary>
    /// <param name="other">The expression to compare with</param>
    /// <param name="variables">Variable values for evaluation</param>
    /// <returns>True if this expression evaluates to a value less than or equal to the other</returns>
    public bool IsLessThanOrEqual(Expression other, IReadOnlyDictionary<string, Rational> variables)
    {
        var thisValue = this.Evaluate(variables);
        var otherValue = other.Evaluate(variables);
        return thisValue <= otherValue;
    }

    /// <summary>
    /// Checks if this expression equals another when evaluated with given variables.
    /// </summary>
    /// <param name="other">The expression to compare with</param>
    /// <param name="variables">Variable values for evaluation</param>
    /// <returns>True if this expression evaluates to the same value as the other</returns>
    public bool IsEqualTo(Expression other, IReadOnlyDictionary<string, Rational> variables)
    {
        var thisValue = this.Evaluate(variables);
        var otherValue = other.Evaluate(variables);
        return thisValue == otherValue;
    }

    #endregion

    /// <summary>
    /// Convenience method for integer powers with optimized performance.
    /// </summary>
    public Expression Power(int exponent) => new PowerExpression(this, new ConstantExpression(new Rational(exponent, 1)));

    /// <summary>
    /// Convenience method for rational powers.
    /// </summary>
    public Expression Power(Rational exponent) => new PowerExpression(this, new ConstantExpression(exponent));

    /// <summary>
    /// Expands this expression (distributes multiplication over addition).
    /// </summary>
    public virtual Expression Expand()
    {
        return Approximation.In(this)
            ? Approximation.Through(this, static e => e.Expand())
            : Optimization.ExpressionCache.GetOrComputeExpanded(this, () => ExpandInternal());
    }

    /// <summary>
    /// Internal expansion logic without caching.
    /// </summary>
    protected virtual Expression ExpandInternal() => ExpandNode(this, new Dictionary<Expression, Expression>(ReferenceEqualityComparer.Instance));

    // Distributing builds new products from already expanded operands, so the same node objects are expanded many times.
    // They are remembered by reference for one call; asking the global cache for every node compared whole trees.
    private static Expression Expanded(Expression node, Dictionary<Expression, Expression> done)
    {
        if (node is ConstantExpression or VariableExpression)
        {
            return node;
        }

        if (!done.TryGetValue(node, out var result))
        {
            result = ExpandNode(node, done);
            done[node] = result;
        }

        return result;
    }

    private static Expression ExpandNode(Expression node, Dictionary<Expression, Expression> done)
    {
        return node switch
        {
            MultiplyExpression mul => ExpandMultiply(mul, done),
            PowerExpression pow => ExpandPower(pow, done),
            AddExpression add => new AddExpression(Expanded(add.Left, done), Expanded(add.Right, done)),
            SubtractExpression sub => new SubtractExpression(Expanded(sub.Left, done), Expanded(sub.Right, done)),
            DivideExpression div => new DivideExpression(Expanded(div.Left, done), Expanded(div.Right, done)),
            NegateExpression neg => new NegateExpression(Expanded(neg.Operand, done)),
            FunctionExpression func when func.GetType() != typeof(FunctionExpression) => func.WithChildren([.. func.GetChildren().Select(c => Expanded(c, done))]),
            FunctionExpression func => new FunctionExpression(func.FunctionName, Expanded(func.Argument, done)),
            _ => node
        };
    }

    /// <summary>
    /// Expands multiplication expressions using distributive law.
    /// </summary>
    private static Expression ExpandMultiply(MultiplyExpression multiply, Dictionary<Expression, Expression> done)
    {
        var left = Expanded(multiply.Left, done);
        var right = Expanded(multiply.Right, done);

        // Distribute: (a + b) * c = a*c + b*c
        if (left is AddExpression leftAdd)
        {
            return new AddExpression(
                ExpandMultiply(new MultiplyExpression(leftAdd.Left, right), done),
                ExpandMultiply(new MultiplyExpression(leftAdd.Right, right), done)
            );
        }

        // Distribute: a * (b + c) = a*b + a*c
        if (right is AddExpression rightAdd)
        {
            return new AddExpression(
                ExpandMultiply(new MultiplyExpression(left, rightAdd.Left), done),
                ExpandMultiply(new MultiplyExpression(left, rightAdd.Right), done)
            );
        }

        // Distribute over differences: (a - b) * c = a*c - b*c, a * (b - c) = a*b - a*c
        if (left is SubtractExpression leftSub)
        {
            return new SubtractExpression(
                ExpandMultiply(new MultiplyExpression(leftSub.Left, right), done),
                ExpandMultiply(new MultiplyExpression(leftSub.Right, right), done)
            );
        }

        if (right is SubtractExpression rightSub)
        {
            return new SubtractExpression(
                ExpandMultiply(new MultiplyExpression(left, rightSub.Left), done),
                ExpandMultiply(new MultiplyExpression(left, rightSub.Right), done)
            );
        }

        return new MultiplyExpression(left, right);
    }

    /// <summary>
    /// Expands power expressions for integer exponents.
    /// </summary>
    private static Expression ExpandPower(PowerExpression power, Dictionary<Expression, Expression> done)
    {
        var baseExpanded = Expanded(power.Base, done);
        var exponent = power.Exponent;

        // Only expand for small positive integer exponents
        if (exponent is ConstantExpression { Value: var expValue } &&
            expValue.Denominator.IsOne &&
            expValue.Numerator > 0 &&
            expValue.Numerator <= 10)
        {
            var exp = (int)expValue.Numerator;

            // Expand (a + b)^n using binomial theorem
            if (baseExpanded is AddExpression add)
            {
                return ExpandBinomial(add.Left, add.Right, exp, done);
            }
        }

        return new PowerExpression(baseExpanded, exponent);
    }

    /// <summary>
    /// Expands binomial expressions using the binomial theorem.
    /// </summary>
    private static Expression ExpandBinomial(Expression a, Expression b, int n, Dictionary<Expression, Expression> done)
    {
        if (n == 0)
        {
            return new ConstantExpression(Rational.One);
        }

        if (n == 1)
        {
            return new AddExpression(a, b);
        }

        // For small n, expand explicitly for better performance
        return n switch
        {
            2 => new AddExpression(
                new AddExpression(new PowerExpression(a, new ConstantExpression(new Rational(2, 1))),
                                new MultiplyExpression(new ConstantExpression(new Rational(2, 1)), new MultiplyExpression(a, b))),
                new PowerExpression(b, new ConstantExpression(new Rational(2, 1)))),
            3 => ExpandCube(a, b),
            _ => ExpandMultiply(new MultiplyExpression(new AddExpression(a, b), ExpandBinomial(a, b, n - 1, done)), done)
        };
    }

    /// <summary>
    /// Expands (a + b)³ = a³ + 3a²b + 3ab² + b³
    /// </summary>
    private static Expression ExpandCube(Expression a, Expression b)
    {
        var a3 = new PowerExpression(a, new ConstantExpression(new Rational(3, 1)));
        var a2b = new MultiplyExpression(new ConstantExpression(new Rational(3, 1)),
                    new MultiplyExpression(new PowerExpression(a, new ConstantExpression(new Rational(2, 1))), b));
        var ab2 = new MultiplyExpression(new ConstantExpression(new Rational(3, 1)),
                    new MultiplyExpression(a, new PowerExpression(b, new ConstantExpression(new Rational(2, 1)))));
        var b3 = new PowerExpression(b, new ConstantExpression(new Rational(3, 1)));

        return new AddExpression(new AddExpression(a3, a2b), new AddExpression(ab2, b3));
    }

    /// <summary>
    /// Implicit conversion from integers.
    /// </summary>
    public static implicit operator Expression(int value) => new ConstantExpression(new Rational(value, 1));

    /// <summary>
    /// Implicit conversion from rational numbers.
    /// </summary>
    public static implicit operator Expression(Rational value) => new ConstantExpression(value);

    /// <summary>
    /// Implicit conversion from decimal numbers, exact: <c>0.7m</c> is the rational number $7/10$.
    /// </summary>
    public static implicit operator Expression(decimal value) => new ConstantExpression(Rational.FromDecimal(value));

    /// <summary>
    /// The process-wide shared symbol of this name (low level, unscoped): the same name gives the same variable
    /// everywhere, independent of any ambient scope. For the variable of the current scope use <c>Var.Get(name)</c>,
    /// for fresh, distinct variables <c>Var.New()</c>.
    /// </summary>
    /// <example><code>
    /// var x = Expression.Variable("x");
    /// Expression f = 3 * x + 1;           // 7 at x = 2
    /// </code></example>
    public static VariableExpression Variable(string name) => new(name);

    /// <summary>
    /// Creates a constant expression.
    /// </summary>
    /// <example><code>
    /// var third = Expression.Constant(new Rational(1, 3));
    /// var one = (3 * third).Simplify();   // 1, exactly
    /// </code></example>
    public static Expression Constant(Rational value) => new ConstantExpression(value);

    /// <summary>
    /// Creates a constant expression for π (pi)
    /// </summary>
    public static Expression Pi => new FunctionExpression("pi", Constant(new Rational(1)));

    #region Standard Functions

    /// <summary>
    /// Natural logarithm $\ln x$. The canonical function name is <c>ln</c>; the legacy name <c>log</c>
    /// (also natural) is still evaluated, differentiated and simplified, and simplifies to <c>ln</c>.
    /// </summary>
    public static Expression Log(Expression argument) => new FunctionExpression(KnownFunctions.Ln, argument);

    /// <summary>
    /// Logarithm to the given base, $\log_b x = \ln x / \ln b$.
    /// </summary>
    public static Expression Log(Expression argument, Expression @base) => Log(argument) / Log(@base);

    /// <summary>Euler's number $e$ (symbolic constant, exact until evaluated).</summary>
    public static Expression E => new FunctionExpression("e", Constant(Rational.One));

    /// <summary>Principal branch $W_0$ of the Lambert $W$ function ($w e^w = x$, $w \ge -1$, $x \ge -1/e$).</summary>
    public static Expression LambertW(Expression argument) => new FunctionExpression(KnownFunctions.LambertW, argument);

    /// <summary>Lower real branch $W_{-1}$ of the Lambert $W$ function ($w e^w = x$, $w \le -1$, $-1/e \le x \lt 0$).</summary>
    public static Expression LambertWm1(Expression argument) => new FunctionExpression(KnownFunctions.LambertWm1, argument);

    /// <summary>
    /// The binomial coefficient $\binom nk$, built from the existing operations: there is no node of its own.
    /// </summary>
    /// <remarks>
    /// <para>A constant integer lower argument gives $0$ for $k \lt 0$, the exact number if $n$ is a rational constant, and for
    /// $k \le 100$ the polynomial $n(n-1)\cdots(n-k+1)/k!$, which is exact for every rational $n$.</para>
    /// <para>Otherwise the result is the quotient $\frac{n!}{k!\,(n-k)!}$. It is defined where the three factorials are: for
    /// $0 \le k \le n$ in integers. Outside this range (for example $k \gt n$) its evaluation throws instead of returning $0$,
    /// unless a module with the gamma function is referenced and no argument is a pole.</para>
    /// </remarks>
    /// <param name="n">The upper argument.</param>
    /// <param name="k">The lower argument.</param>
    /// <exception cref="ArgumentException">$k$ is a constant that is not an integer.</exception>
    /// <exception cref="ArgumentOutOfRangeException">$n$ and $k$ are constants and $k \gt 10000$.</exception>
    /// <exception cref="NotSupportedException">$n$ is a negative integer constant and $k$ is symbolic.</exception>
    public static Expression Binomial(Expression n, Expression k)
    {
        ArgumentNullException.ThrowIfNull(n);
        ArgumentNullException.ThrowIfNull(k);
        var upper = n.GetVariables().IsEmpty && n.Simplify() is ConstantExpression { Value: var u } ? u : (Rational?)null;
        if (k.GetVariables().IsEmpty && k.Simplify() is ConstantExpression { Value: var j })
        {
            if (!j.IsInteger)
            {
                throw new ArgumentException($"The lower argument of a binomial coefficient must be an integer, not {j}.", nameof(k));
            }

            if (j < 0)
            {
                return Constant(Rational.Zero);
            }

            if (upper is { } value)
            {
                // C(m, j) = C(m, m - j) for an integer m >= j
                if (value.IsInteger && value >= j && value - j < j)
                {
                    j = value - j;
                }

                if (value.IsInteger && value >= 0 && value < j)
                {
                    return Constant(Rational.Zero);
                }

                ArgumentOutOfRangeException.ThrowIfGreaterThan(j, 10_000, nameof(k));
                var product = Rational.One;
                for (int i = 1; i <= (int)j.Numerator; i++)
                {
                    product = product * (value - i + 1) / i;
                }

                return Constant(product);
            }

            if (j <= 100)
            {
                Expression falling = Constant(Rational.One);
                var factorial = System.Numerics.BigInteger.One;
                for (int i = 0; i < (int)j.Numerator; i++)
                {
                    var factor = i == 0 ? n : n - i;
                    falling = i == 0 ? factor : falling * factor;
                    factorial *= i + 1;
                }

                return factorial.IsOne ? falling : falling / Constant(new Rational(factorial));
            }
        }

        if (upper is { IsInteger: true } negative && negative < 0)
        {
            throw new NotSupportedException(
                "A negative upper argument with a symbolic lower argument has no factorial form; use (-1)^k binom(k - n - 1, k).");
        }

        return Function("factorial", n) / (Function("factorial", k) * Function("factorial", n - k));
    }

    /// <summary>
    /// The polylogarithm $\operatorname{Li}_s(x) = \sum_{k\ge1} x^k/k^s$ of integer order $s$. Orders $s \le 1$ are returned in elementary
    /// form ($-\ln(1-x)$ and rational functions); $s \ge 2$ is the function <c>polylog{s}</c>, evaluated for real $x \le 1$.
    /// </summary>
    public static Expression PolyLog(int order, Expression argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(order, 1000);
        ArgumentOutOfRangeException.ThrowIfLessThan(order, -100);
        if (order >= 2)
        {
            return new FunctionExpression(KnownFunctions.PolyLog + order.ToString(CultureInfo.InvariantCulture), argument);
        }

        if (order == 1)
        {
            return -new FunctionExpression(KnownFunctions.Ln, 1 - argument);
        }

        if (order == 0)
        {
            return argument / (1 - argument);
        }

        // x A(x)/(1 - x)^(n+1) with the Eulerian polynomial A of degree n - 1
        var row = RationalMath.EulerianNumbers(-order);
        Expression numerator = argument;
        for (int m = 1; m < row.Length; m++)
        {
            numerator += new ConstantExpression(new Rational(row[m])) * Expression.Pow(argument, new ConstantExpression(m + 1));
        }

        return numerator / Expression.Pow(1 - argument, new ConstantExpression(1 - order));
    }

    /// <summary>
    /// The polylogarithm of rational order $s$; an integer $s$ gives <see cref="PolyLog(int, Expression)"/>, otherwise the function
    /// <c>polylog{s}</c> (for example <c>polylog3/2</c>), evaluated as <see cref="RationalMath.PolyLog(Rational, Rational, int)"/>.
    /// </summary>
    public static Expression PolyLog(Rational order, Expression argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Rational.Abs(order), 1000, nameof(order));
        return order.IsInteger
            ? PolyLog((int)order.Numerator, argument)
            : new FunctionExpression(KnownFunctions.PolyLog + order.Numerator.ToString(CultureInfo.InvariantCulture) + "/"
                + order.Denominator.ToString(CultureInfo.InvariantCulture), argument);
    }

    // "polylog-3/2" -> -3/2
    internal static bool IsFractionalPolyLog(string name, out Rational order)
    {
        order = Rational.Zero;
        if (!name.StartsWith("polylog", StringComparison.OrdinalIgnoreCase) || name.IndexOf('/') is var slash && slash < 0
            || !int.TryParse(name.AsSpan(7, slash - 7), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var p)
            || !int.TryParse(name.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var q) || q < 2)
        {
            return false;
        }

        order = new Rational(p, q);
        return !order.IsInteger;
    }

    // "polylog3" -> 3
    internal static bool IsPolyLog(string name, out int order)
    {
        order = 0;
        return name.StartsWith("polylog", StringComparison.OrdinalIgnoreCase)
               && int.TryParse(name.AsSpan(7), NumberStyles.None, CultureInfo.InvariantCulture, out order) && order is >= 2 and <= 1000;
    }

    /// <summary>Arc sine $\arcsin x$.</summary>
    public static Expression Asin(Expression argument) => new FunctionExpression(KnownFunctions.Asin, argument);

    /// <summary>Arc cosine $\arccos x$.</summary>
    public static Expression Acos(Expression argument) => new FunctionExpression(KnownFunctions.Acos, argument);

    /// <summary>Arc tangent $\arctan x$.</summary>
    public static Expression Atan(Expression argument) => new FunctionExpression(KnownFunctions.Atan, argument);

    /// <summary>Hyperbolic sine.</summary>
    public static Expression Sinh(Expression argument) => new FunctionExpression(KnownFunctions.Sinh, argument);

    /// <summary>Hyperbolic cosine.</summary>
    public static Expression Cosh(Expression argument) => new FunctionExpression(KnownFunctions.Cosh, argument);

    /// <summary>Hyperbolic tangent.</summary>
    public static Expression Tanh(Expression argument) => new FunctionExpression(KnownFunctions.Tanh, argument);

    /// <summary>Floor function $\lfloor x \rfloor$.</summary>
    public static Expression Floor(Expression argument) => new FunctionExpression(KnownFunctions.Floor, argument);

    /// <summary>Ceiling function $\lceil x \rceil$.</summary>
    public static Expression Ceiling(Expression argument) => new FunctionExpression(KnownFunctions.Ceiling, argument);

    /// <summary>Sign function $\operatorname{sgn} x \in \{-1, 0, 1\}$.</summary>
    public static Expression Sign(Expression argument) => new FunctionExpression(KnownFunctions.Sign, argument);

    /// <summary>The $n$-th root $\sqrt[n]{x} = x^{1/n}$.</summary>
    public static Expression Root(Expression argument, Expression n) => Pow(argument, 1 / n);

    /// <summary>
    /// Exponential function (e^x).
    /// </summary>
    /// <example><code>
    /// var x = Expression.Variable("x");
    /// var f = Expression.Exp(2 * x);      // e^(2x)
    /// var df = f.Differentiate(x);        // 2 e^(2x) (module AxiomSharp.Calculus)
    /// </code></example>
    public static Expression Exp(Expression argument) => new FunctionExpression(KnownFunctions.Exp, argument);

    /// <summary>
    /// Sine function.
    /// </summary>
    /// <example><code>
    /// var x = Expression.Variable("x");
    /// var f = Expression.Sin(x);
    /// var df = f.Differentiate(x);        // cos(x) (module AxiomSharp.Calculus)
    /// </code></example>
    public static Expression Sin(Expression argument) => new FunctionExpression(KnownFunctions.Sin, argument);

    /// <summary>
    /// Cosine function.
    /// </summary>
    public static Expression Cos(Expression argument) => new FunctionExpression(KnownFunctions.Cos, argument);

    /// <summary>
    /// Tangent function.
    /// </summary>
    public static Expression Tan(Expression argument) => new FunctionExpression(KnownFunctions.Tan, argument);

    /// <summary>
    /// Creates a general function expression with the specified name.
    /// </summary>
    public static Expression Function(string functionName, Expression argument) => new FunctionExpression(functionName, argument);

    /// <summary>
    /// Square root function.
    /// </summary>
    /// <example><code>
    /// var two = Expression.Sqrt(2);
    /// var square = (two * two).Simplify();   // 2, not 2.0000000000000004
    /// </code></example>
    public static Expression Sqrt(Expression argument) => Pow(argument, new ConstantExpression(new Rational(1, 2)));


    /// <summary>
    /// Absolute value function.
    /// </summary>
    public static Expression Abs(Expression argument) => new FunctionExpression(KnownFunctions.Abs, argument);

    #endregion

    #region Formatting

    /// <inheritdoc/>
    public override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <summary>
    /// Formats the value with the given format string and the current culture.
    /// </summary>
    public string ToString(string? format) => ToString(format, null);

    /// <summary>
    /// Formats the value. Format specifiers are type specific, see the remarks of the type.
    /// </summary>
    public abstract string ToString(string? format, IFormatProvider? formatProvider);

    #endregion
}

/// <summary>
/// Represents a constant numerical value.
/// </summary>
/// <param name="Value">The exact value</param>
public record ConstantExpression(Rational Value) : Expression
{
    /// <summary>The value is only a numerical approximation of a number that has no closed form here (a proved root, for
    /// example); it is written with <c>≈</c>. Equality compares the values and ignores this mark.</summary>
    public bool IsApproximate
    {
        get;
        internal init
        {
            field = value;
            Approximation.Any |= value;
        }
    }

    // the decimals an approximation was computed to, 0 if unknown; only the text depends on it
    internal int Digits { get; init; }

    /// <summary>Equal values are equal constants.</summary>
    public virtual bool Equals(ConstantExpression? other)
        => ReferenceEquals(this, other) || other is not null && EqualityContract == other.EqualityContract && Value == other.Value;

    /// <inheritdoc/>
    public override int GetHashCode() => Value.GetHashCode();

    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables) => Value;

    internal override bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        value = Value;
        return true;
    }

    internal override Ball EvaluateBall(in BallState state) => Ball.Exact(Value);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => ImmutableHashSet<string>.Empty;

    /// <inheritdoc/>
    public override bool ContainsVariable(string name) => false;

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitConstant(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => IsApproximate && format is null or "" or "G"
            ? "≈ " + (Digits > 0 ? RationalMath.DecimalText(Value, Digits) : Value.ToDouble().ToString("R", System.Globalization.CultureInfo.InvariantCulture))
            : Value.ToString(format, formatProvider);

    internal static ConstantExpression Approximately(Rational value) => new(value) { IsApproximate = true };

    // an approximation that is printed with the decimals it was computed to
    internal static ConstantExpression Approximately(Rational value, int digits) => new(value) { IsApproximate = true, Digits = digits };
}

/// <summary>
/// A variable in a formula, such as $x$. Create it with <c>Expression.Variable("x")</c> and use it with the operators;
/// declare a domain to say which values it takes. It stands for a <see cref="Symbol"/>.
/// </summary>
/// <remarks>
/// Equality is the identity of the <see cref="Symbol"/>, never the name: two variables with the same name
/// are equal only if they share the symbol. <c>new VariableExpression("x")</c> and <c>Expression.Variable("x")</c>
/// use the shared symbol of that name (<see cref="Symbol.Named"/>); fresh symbols come from <see cref="SymbolScope"/>.
/// </remarks>
/// <param name="Symbol">The symbol this variable stands for.</param>
public partial record VariableExpression(Symbol Symbol) : Expression
{
    /// <summary>Creates a variable for the shared symbol of this name (see <see cref="Symbol.Named"/>).</summary>
    public VariableExpression(string name) : this(Symbol.Named(name)) { }

    /// <summary>The name as text (display metadata, not identity); <c>#n</c> for an unnamed symbol.</summary>
    public string Name => Symbol.ToString();

    /// <summary>The declared kind of the symbol.</summary>
    public SymbolKind Kind => Symbol.Kind;

    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (variables is EvaluationContext ctx && ctx.TryGetSymbol(Symbol, out var bound))
        {
            return bound;
        }

        if (variables.TryGetValue(Name, out var value))
        {
            return value;
        }

        throw new ArgumentException($"Variable '{Name}' not found in the provided variables.");
    }

    internal override bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        if (Name == "π")
        {
            value = default;
            return false;
        }

        value = Evaluate(variables);
        return true;
    }

    // A value that is given is exact; an unbound π is the context's approximation.
    internal override Ball EvaluateBall(in BallState state)
    {
        var value = Evaluate(state.Variables);
        return Name == "π" && value == RationalMath.Pi(state.Digits) ? new Ball(value, BallEvaluator.Kernel(state.Digits)) : Ball.Exact(value);
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => ImmutableHashSet.Create(Name);

    /// <inheritdoc/>
    public override bool ContainsVariable(string name) => name is not null && string.Equals(Name, name, StringComparison.Ordinal);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitVariable(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => SymbolNaming.IndexOf(Symbol) is { } n ? $"{Name}_({n})" : Name;
}

/// <summary>
/// Base class for binary operations.
/// </summary>
/// <param name="Left">The left operand</param>
/// <param name="Right">The right operand</param>
public abstract record BinaryExpression(Expression Left, Expression Right) : Expression
{
    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        // One builder for the whole tree (a union of one set per node allocates far more). The built-in nodes are
        // walked here; every other node is asked for its own set.
        var variables = ImmutableHashSet.CreateBuilder<string>();
        var pending = new Stack<Expression>();
        pending.Push(Right);
        var node = Left;
        while (true)
        {
            var type = node.GetType();
            if (IsChainOperator(node) || type == typeof(PowerExpression))
            {
                var binary = (BinaryExpression)node;
                pending.Push(binary.Right);
                node = binary.Left;
                continue;
            }

            if (type == typeof(FunctionExpression))
            {
                node = ((FunctionExpression)node).Argument;
                continue;
            }

            if (type == typeof(NegateExpression))
            {
                node = ((NegateExpression)node).Operand;
                continue;
            }

            if (type == typeof(VariableExpression))
            {
                variables.Add(((VariableExpression)node).Name);
            }
            else if (type != typeof(ConstantExpression))
            {
                variables.UnionWith(node.GetVariables());
            }

            if (!pending.TryPop(out node!))
            {
                return variables.ToImmutable();
            }
        }
    }


    /// <inheritdoc/>
    public override bool ContainsVariable(string name)
    {
        var node = this;
        while (IsChainOperator(node.Left))
        {
            if (node.Right.ContainsVariable(name))
            {
                return true;
            }

            node = (BinaryExpression)node.Left;
        }

        return node.Left.ContainsVariable(name) || node.Right.ContainsVariable(name);
    }

    // Combines the already simplified operands; overridden by the four chain operators.
    internal virtual Expression Combine(Expression left, Expression right)
        => throw new NotSupportedException($"{GetType().Name} is not a chain operator.");

    /// <summary>Structural hash, computed once per node (the nodes are immutable); the cached field takes no part in equality.</summary>
    public override int GetHashCode()
    {
        var h = _hash;
        if (h == 0)
        {
            HashBelow(this);

            _hash = h = Hashed(HashCode.Combine(EqualityContract, Left, Right));
        }

        return h;
    }

    private int _hash;

    internal bool HasHash => _hash != 0;

    // 'with' must not copy the cached hash (the changed property would make it stale).
    protected BinaryExpression(BinaryExpression original) : base(original) { Left = original.Left; Right = original.Right; }

    /// <summary>Structural equality as the compiler generates it, but without the cached hash field.</summary>
    public virtual bool Equals(BinaryExpression? other)
    {
        if ((object)this == other)
        {
            return true;
        }

        if (other is null || EqualityContract != other.EqualityContract || !base.Equals((Expression?)other))
        {
            return false;
        }

        return IsChainOperator(this)
            ? SpineEquals(Left, other.Left) && EqualityComparer<Expression>.Default.Equals(Right, other.Right)
            : EqualityComparer<Expression>.Default.Equals(Left, other.Left) && EqualityComparer<Expression>.Default.Equals(Right, other.Right);
    }

}

/// <summary>
/// Represents addition of two expressions.
/// </summary>
/// <param name="Left">The left summand</param>
/// <param name="Right">The right summand</param>
public record AddExpression(Expression Left, Expression Right) : BinaryExpression(Left, Right)
{
    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => TryExact(variables, 0, out var exact) ? exact : BallEvaluator.Evaluate(this, variables);

    internal override bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        if (depth < ExactDepth && Left.TryExact(variables, depth + 1, out var left) && Right.TryExact(variables, depth + 1, out var right))
        {
            value = left + right;
            return true;
        }

        value = default;
        return false;
    }

    internal override Ball EvaluateBall(in BallState state) => EvaluateChain(state);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => Combine(Left.Simplify(), Right.Simplify());

    internal override Expression Combine(Expression left, Expression right)
    {

        // 0 + x = x
        if (left.IsZero)
        {
            return right;
        }

        if (right.IsZero)
        {
            return left;
        }

        // Constant folding
        if (left is ConstantExpression leftConst && right is ConstantExpression rightConst)
        {
            var folded = new ConstantExpression(leftConst.Value + rightConst.Value);
            Steps.Add("Add the constants", folded, "constant folding");
            return folded;
        }

        // Scalar leaves of one coefficient domain fold with the domain's arithmetic
        if ((left is IScalarLeaf || right is IScalarLeaf) && FoldScalar('+', left, right) is { } scalar)
        {
            Steps.Add("Add the constants", scalar, "constant folding");
            return scalar;
        }

        // Collect like terms: x + x = 2x
        var plain = new AddExpression(left, right);
        var collected = Simplification.LikeTerms.SimplifySum(plain);
        if (Steps.IsRecording && !collected.Equals(plain))
        {
            Steps.Add("Collect like terms", collected, "collect like terms");
        }

        return collected;
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitAdd(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ExpressionText.FullBrackets ? $"({Left} + {Right})" : ExpressionText.Print(this);
}

/// <summary>
/// Represents subtraction of two expressions.
/// </summary>
/// <param name="Left">The minuend</param>
/// <param name="Right">The subtrahend</param>
public record SubtractExpression(Expression Left, Expression Right) : BinaryExpression(Left, Right)
{
    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => TryExact(variables, 0, out var exact) ? exact : BallEvaluator.Evaluate(this, variables);

    internal override bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        if (depth < ExactDepth && Left.TryExact(variables, depth + 1, out var left) && Right.TryExact(variables, depth + 1, out var right))
        {
            value = left - right;
            return true;
        }

        value = default;
        return false;
    }

    internal override Ball EvaluateBall(in BallState state) => EvaluateChain(state);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => Combine(Left.Simplify(), Right.Simplify());

    internal override Expression Combine(Expression left, Expression right)
    {

        // x - 0 = x
        if (right.IsZero)
        {
            return left;
        }
        // 0 - x = -x
        if (left.IsZero)
        {
            return Simplification.LikeTerms.SimplifySum(new NegateExpression(right));
        }

        // Constant folding
        if (left is ConstantExpression leftConst && right is ConstantExpression rightConst)
        {
            var folded = new ConstantExpression(leftConst.Value - rightConst.Value);
            Steps.Add("Subtract the constants", folded, "constant folding");
            return folded;
        }

        // Scalar leaves of one coefficient domain fold with the domain's arithmetic
        if ((left is IScalarLeaf || right is IScalarLeaf) && FoldScalar('-', left, right) is { } scalar)
        {
            Steps.Add("Subtract the constants", scalar, "constant folding");
            return scalar;
        }

        // Collect like terms: 3x - x = 2x, x - x = 0
        var plain = new SubtractExpression(left, right);
        var collected = Simplification.LikeTerms.SimplifySum(plain);
        if (Steps.IsRecording && !collected.Equals(plain))
        {
            Steps.Add("Collect like terms", collected, "collect like terms");
        }

        return collected;
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitSubtract(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ExpressionText.FullBrackets ? $"({Left} - {Right})" : ExpressionText.Print(this);
}

/// <summary>
/// Represents multiplication of two expressions.
/// </summary>
/// <param name="Left">The left factor</param>
/// <param name="Right">The right factor</param>
public record MultiplyExpression(Expression Left, Expression Right) : BinaryExpression(Left, Right)
{
    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    /// <remarks>A step function factor $u(g) = 0$ switches the product off: the other factor is then not evaluated, so $u(t-2)/\sqrt{t-2}$
    /// is $0$ for $t \lt 2$.</remarks>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => TryExact(variables, 0, out var exact) ? exact : BallEvaluator.Evaluate(this, variables);

    internal override bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        if (depth < ExactDepth && !StepFactor.IsOff(Left, variables) && !StepFactor.IsOff(Right, variables)
            && Left.TryExact(variables, depth + 1, out var left) && Right.TryExact(variables, depth + 1, out var right))
        {
            value = left * right;
            return true;
        }

        value = default;
        return false;
    }

    internal override Ball EvaluateBall(in BallState state) => EvaluateChain(state);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => Combine(Left.Simplify(), Right.Simplify());

    internal override Expression Combine(Expression left, Expression right)
    {

        // 0 * x = 0
        if (left.IsZero || right.IsZero)
        {
            return left is IScalarLeaf && left.IsZero ? left : right is IScalarLeaf && right.IsZero ? right : new ConstantExpression(Rational.Zero);
        }
        // 1 * x = x
        if (left.IsOne)
        {
            return right;
        }

        if (right.IsOne)
        {
            return left;
        }

        // Constant folding
        if (left is ConstantExpression leftConst && right is ConstantExpression rightConst)
        {
            var folded = new ConstantExpression(leftConst.Value * rightConst.Value);
            Steps.Add("Multiply the constants", folded, "constant folding");
            return folded;
        }

        // Scalar leaves of one coefficient domain fold with the domain's arithmetic
        if ((left is IScalarLeaf || right is IScalarLeaf) && FoldScalar('*', left, right) is { } scalar)
        {
            Steps.Add("Multiply the constants", scalar, "constant folding");
            return scalar;
        }

        // Collect numeric factors and merge equal bases: x * x = x^2, 2x * 3x = 6x^2
        var plain = new MultiplyExpression(left, right);
        var collected = Simplification.LikeTerms.SimplifyProduct(plain);
        if (Steps.IsRecording && !collected.Equals(plain))
        {
            Steps.Add("Combine factors", collected, "combine like factors");
        }

        return collected;
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitMultiply(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ExpressionText.FullBrackets ? $"({Left} * {Right})" : ExpressionText.Print(this);
}

/// <summary>
/// Represents division of two expressions.
/// </summary>
/// <param name="Left">The dividend (numerator)</param>
/// <param name="Right">The divisor (denominator)</param>
public record DivideExpression(Expression Left, Expression Right) : BinaryExpression(Left, Right)
{
    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => TryExact(variables, 0, out var exact) ? exact : BallEvaluator.Evaluate(this, variables);

    internal override bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        if (depth < ExactDepth && !StepFactor.IsOff(Left, variables) && Right.TryExact(variables, depth + 1, out var right))
        {
            if (right.IsZero)
            {
                throw new DivideByZeroException("Cannot divide by zero.");
            }

            if (Left.TryExact(variables, depth + 1, out var left))
            {
                value = left / right;
                return true;
            }
        }

        value = default;
        return false;
    }

    internal override Ball EvaluateBall(in BallState state)
        => EvaluateChain(state);

    // pi, e and roots of positive numbers: positive without any evaluation
    private static bool IsPositiveNumber(Expression e) => e switch
    {
        FunctionExpression f => f.Equals(Expression.Pi) || f.Equals(Expression.E),
        PowerExpression { Base: ConstantExpression b, Exponent: ConstantExpression } => b.Value > Rational.Zero,
        _ => false,
    };

    // additionally ln of a positive rational other than 1
    private static bool IsNonZeroNumber(Expression e) => IsPositiveNumber(e)
        || e is FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: ConstantExpression { Value: var a } }
            && a > Rational.Zero && !a.IsOne;

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => Combine(Left.Simplify(), Right.Simplify());

    internal override Expression Combine(Expression left, Expression right)
    {

        // 0 / x = 0 (if x ≠ 0)
        if (left.IsZero && !right.IsZero)
        {
            return new ConstantExpression(Rational.Zero);
        }
        // x / 1 = x
        if (right.IsOne)
        {
            return left;
        }

        // Constant folding
        if (left is ConstantExpression leftConst && right is ConstantExpression rightConst)
        {
            if (rightConst.Value.IsZero)
            {
                throw new DivideByZeroException("Cannot divide by zero.");
            }

            var folded = new ConstantExpression(leftConst.Value / rightConst.Value);
            Steps.Add("Divide the constants", folded, "constant folding");
            return folded;
        }

        // Division by a constant is multiplication by its reciprocal: 2x / 2 = x
        if (right is ConstantExpression { Value: var divisor } && !divisor.IsZero)
        {
            return Simplification.LikeTerms.SimplifyProduct(new DivideExpression(left, right));
        }

        // ln 8 / ln 2 = 3, ln 16 / (2 ln 2) = 2
        if (right is FunctionExpression or MultiplyExpression { Left: ConstantExpression } or AddExpression or SubtractExpression or NegateExpression
            && Simplification.LogarithmSums.Quotient(left, right) is { } ratio)
        {
            var folded = new ConstantExpression(ratio);
            Steps.Add("The quotient of the logarithms is rational", folded, "logarithm of a power");
            return folded;
        }

        // a/(c/ln b) = (a/c)·ln b for a logarithm of a number that is not 0: 1/(2/ln 2) = ln(2)/2
        if (right is DivideExpression { Left: ConstantExpression { Value: { IsZero: false } c }, Right: var u } && u is FunctionExpression { FunctionName: KnownFunctions.Ln } && IsNonZeroNumber(u))
        {
            var product = new MultiplyExpression(new DivideExpression(left, new ConstantExpression(c)), u).Simplify();
            Steps.Add("Divide by a fraction: multiply by its reciprocal", product, "reciprocal");
            return product;
        }

        // c / c = 1 for a number that is certainly not 0: sqrt(2)/sqrt(2), pi/pi
        if (IsPositiveNumber(right) && left.Equals(right))
        {
            var one = new ConstantExpression(Rational.One);
            Steps.Add("A number divided by itself is 1", one, "cancel common factor");
            return one;
        }

        // 3/sqrt(2)/sqrt(5) = 3/(sqrt(2)*sqrt(5)), -1/-ln(2) = 1/ln(2)
        if (Simplification.LikeTerms.NumericQuotient(new DivideExpression(left, right)) is { } numeric)
        {
            return numeric;
        }

        // P(x)/Q(x) with a non-constant gcd: cancel it, (x^2 - 1)/(x - 1) = x + 1
        if (Simplification.RationalFunctions.TryCancel(left, right) is { } cancelled)
        {
            return cancelled;
        }

        return new DivideExpression(left, right);
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitDivide(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ExpressionText.FullBrackets ? $"({Left} / {Right})" : ExpressionText.Print(this);
}

/// <summary>
/// Represents exponentiation of two expressions.
/// </summary>
/// <param name="Base">The base</param>
/// <param name="Exponent">The exponent</param>
public record PowerExpression(Expression Base, Expression Exponent) : BinaryExpression(Base, Exponent)
{
    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => TryExact(variables, 0, out var exact) ? exact : BallEvaluator.Evaluate(this, variables);

    internal override bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        if (depth < ExactDepth && Base.TryExact(variables, depth + 1, out var b) && Exponent.TryExact(variables, depth + 1, out var y)
            && y.IsInteger && y.Numerator >= int.MinValue && y.Numerator <= int.MaxValue)
        {
            value = Rational.Power(b, (int)y.Numerator);
            return true;
        }

        value = default;
        return false;
    }

    // Integer exponents are exact; rational exponents x^(p/q) are exact for perfect powers (see RationalMath.Pow).
    internal override Ball EvaluateBall(in BallState state) => BallEvaluator.Power(Base, Exponent, state);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var @base = Base.Simplify();
        var exponent = Exponent.Simplify();

        // x^0 = 1
        if (exponent.IsZero)
        {
            return new ConstantExpression(Rational.One);
        }
        // x^1 = x
        if (exponent.IsOne)
        {
            return @base;
        }
        // 0^x = 0 (if x > 0)
        if (@base.IsZero && exponent is ConstantExpression { Value: var exp } && exp > Rational.Zero)
        {
            return new ConstantExpression(Rational.Zero);
        }
        // 1^x = 1
        if (@base.IsOne)
        {
            return new ConstantExpression(Rational.One);
        }

        // Constant folding: integer exponents and exact roots (4^(1/2) = 2, 8^(2/3) = 4)
        if (@base is ConstantExpression baseConst && exponent is ConstantExpression expConst)
        {
            if (expConst.Value.Denominator.IsOne && expConst.Value.Numerator >= int.MinValue && expConst.Value.Numerator <= int.MaxValue
                && !(baseConst.Value.IsZero && expConst.Value.Numerator < 0))
            {
                var result = Rational.Power(baseConst.Value, (int)expConst.Value.Numerator);
                Steps.Add("Evaluate the power", new ConstantExpression(result), "constant folding");
                return new ConstantExpression(result);
            }
            if (Simplification.LikeTerms.ExactPower(baseConst.Value, expConst.Value) is { } exact)
            {
                Steps.Add("Evaluate the exact root", new ConstantExpression(exact), "exact root");
                return new ConstantExpression(exact);
            }
            if (Simplification.RadicalReduction.Reduce(baseConst.Value, expConst.Value) is { } reduced)
            {
                Steps.Add("Take perfect powers out of the root", reduced, "partial root");
                return reduced;
            }
            return new PowerExpression(@base, exponent);
        }

        // nested square roots of numbers: √(5 + 2√6) = √2 + √3
        if (exponent is ConstantExpression { Value: var half } && half == new Rational(1, 2) && @base is AddExpression or SubtractExpression
            && Simplification.RadicalReduction.DenestSquareRoot(@base) is { } denested)
        {
            Steps.Add("Denest the square root", denested, "denesting");
            return denested;
        }

        // sqrt(c pi^2) = sqrt(c) pi: pi and e are positive, so no absolute value is needed
        if (exponent is ConstantExpression { Value: var rootOf } && rootOf == new Rational(1, 2) && RootOfConstantSquare(@base) is { } root)
        {
            Steps.Add("Take the square of a positive constant out of the root", root, "partial root");
            return root;
        }

        // square roots of perfect squares: sqrt(x^2 + 2x + 1) = |x + 1|
        if (exponent is ConstantExpression { Value: var sqrtExponent } && sqrtExponent == new Rational(1, 2) && @base is AddExpression or SubtractExpression
            && Simplification.RadicalReduction.PerfectSquareRoot(@base) is { } square)
        {
            Steps.Add("The radicand is a perfect square", square, "root of a square");
            return square.Simplify();
        }

        // integer powers of roots of numbers: (2^(1/2))^2 = 2, (8^(1/3))^2 = 4; for an integer n always (c^a)^n = c^(a n)
        if (@base is PowerExpression { Base: ConstantExpression rootBase, Exponent: ConstantExpression rootExponent }
            && exponent is ConstantExpression { Value: { Denominator.IsOne: true } n } && BigInteger.Abs(n.Numerator) <= 64)
        {
            return new PowerExpression(rootBase, new ConstantExpression(rootExponent.Value * n)).Simplify();
        }

        // roots and powers of powers that need a sign: (x^2)^(1/2) = x for x >= 0
        if (Assumptions.Active && AssumptionRules.Power(@base, exponent) is { } refined)
        {
            return refined;
        }

        // (x^a)^n = x^(a n), (2x)^2 = 4x^2
        var plain = new PowerExpression(@base, exponent);
        var combined = Simplification.LikeTerms.SimplifyProduct(plain);
        if (Steps.IsRecording && !combined.Equals(plain))
        {
            Steps.Add("Combine powers", combined, "power rule");
        }

        return combined;
    }

    private static Expression? RootOfConstantSquare(Expression radicand)
    {
        var (factor, rest) = radicand is MultiplyExpression { Left: ConstantExpression c, Right: var r } ? (c.Value, r) : (Rational.One, radicand);
        if (factor <= Rational.Zero || rest is not PowerExpression { Base: FunctionExpression f, Exponent: ConstantExpression { Value: var k } }
            || !(f.Equals(Expression.Pi) || f.Equals(Expression.E)) || !k.IsInteger || !(k / new Rational(2)).IsInteger)
        {
            return null;
        }

        Expression power = k == new Rational(2) ? f : new PowerExpression(f, new ConstantExpression(k / new Rational(2)));
        return factor.IsOne ? power
            : new MultiplyExpression(new PowerExpression(new ConstantExpression(factor), new ConstantExpression(new Rational(1, 2))), power).Simplify();
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitPower(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) =>
        !ExpressionText.FullBrackets ? ExpressionText.Print(this) :
        Exponent is ConstantExpression { Value: var e } && (!e.IsInteger || e.IsNegative) ? $"({BaseText}^({Exponent}))" : $"({BaseText}^{Exponent})";

    // -1^n and 1/2^n would read as -(1^n) and 1/(2^n)
    private string BaseText => Base is ConstantExpression { Value: var b } && (!b.IsInteger || b.IsNegative) ? $"({Base})" : Base.ToString();
}

/// <summary>
/// Represents unary negation.
/// </summary>
/// <param name="Operand">The negated expression</param>
public record NegateExpression(Expression Operand) : Expression
{
    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => TryExact(variables, 0, out var exact) ? exact : BallEvaluator.Evaluate(this, variables);

    internal override bool TryExact(IReadOnlyDictionary<string, Rational> variables, int depth, out Rational value)
    {
        if (depth < ExactDepth && Operand.TryExact(variables, depth + 1, out var x))
        {
            value = -x;
            return true;
        }

        value = default;
        return false;
    }

    internal override Ball EvaluateBall(in BallState state)
    {
        var x = BallEvaluator.Child(Operand, state);
        return x with { Value = -x.Value };
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Operand.GetVariables();

    /// <inheritdoc/>
    public override bool ContainsVariable(string name) => Operand.ContainsVariable(name);

    /// <summary>Structural hash, computed once per node (the nodes are immutable); the cached field takes no part in equality.</summary>
    public override int GetHashCode()
    {
        var h = _hash;
        if (h == 0)
        {
            _hash = h = Hashed(HashCode.Combine(EqualityContract, Operand));
        }

        return h;
    }

    private int _hash;

    // 'with' must not copy the cached hash (the changed property would make it stale).
    protected NegateExpression(NegateExpression original) : base(original) { Operand = original.Operand; }

    /// <summary>Structural equality as the compiler generates it, but without the cached hash field.</summary>
    public virtual bool Equals(NegateExpression? other)
        => (object)this == other || (other is not null && EqualityContract == other.EqualityContract && base.Equals((Expression?)other) && EqualityComparer<Expression>.Default.Equals(Operand, other.Operand));


    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var operand = Operand.Simplify();

        // Double negation: -(-x) = x
        if (operand is NegateExpression negated)
        {
            return negated.Operand;
        }

        // Constant folding
        if (operand is ConstantExpression constant)
        {
            return new ConstantExpression(-constant.Value);
        }

        // a negative constant factor absorbs the sign: -((-c)/u) = c/u, -((-c)·u) = c·u
        if (operand is DivideExpression { Left: ConstantExpression { Value.IsNegative: true } top } quotient)
        {
            return new DivideExpression(new ConstantExpression(-top.Value), quotient.Right);
        }

        if (operand is MultiplyExpression { Left: ConstantExpression { Value.IsNegative: true } factor } product)
        {
            return new MultiplyExpression(new ConstantExpression(-factor.Value), product.Right).Simplify();
        }

        return new NegateExpression(operand);
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitNegate(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
    {
        if (!ExpressionText.FullBrackets)
        {
            return ExpressionText.Print(this);
        }

        // a negative operand keeps its parentheses: (-(-1)), not (--1)
        var operand = $"{Operand}";
        return operand.StartsWith('-') ? $"(-({operand}))" : $"(-{operand})";
    }
}

/// <summary>
/// Represents a function call with a single argument.
/// Known functions are built with the members of <see cref="Fn"/> (<c>Fn.Tanh(x)</c>) and named by the constants of
/// <see cref="KnownFunctions"/>; this constructor is for functions of your own, registered in <c>FunctionRegistry</c>.
/// </summary>
/// <param name="FunctionName">The function name, e.g. <c>log</c></param>
/// <param name="Argument">The argument expression</param>
public record FunctionExpression(string FunctionName, Expression Argument) : Expression
{
    /// <summary>Prints the expression with <c>ToString("G")</c> (replaces the compiler-generated record output).</summary>
    public sealed override string ToString() => SymbolNaming.Run(() => ToString("G", null));

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables) => BallEvaluator.Evaluate(this, variables);

    // Functions come from the evaluation context and the global FunctionRegistry (sqrt, abs, ln, sin, arcsin,
    // sinh, pi, … and functions registered by other modules); exact where the result is rational.
    internal override Ball EvaluateBall(in BallState state)
    {
        if (GetType() != typeof(FunctionExpression))
        {
            return base.EvaluateBall(state);
        }

        var x = EvaluationContext.IsLambert(FunctionName) ? LambertBall(state) : BallEvaluator.Child(Argument, state);
        return BallFunctions.Apply(FunctionName, Argument, x, state);
    }

    // The argument of a Lambert function with the digits that keep it apart from 0 and from the branch point.
    private Ball LambertBall(in BallState state)
    {
        int digits = Math.Min(RationalMath.MaxDigits, 2 * state.Digits + 15);
        var x = BallEvaluator.Child(Argument, state.At(digits));
        while (digits < RationalMath.MaxDigits && !x.IsExact
            && x.Value.Numerator.Sign != 0 && Ball.Upper(x.Value) * 0.30103 < state.Digits - digits + 5)
        {
            digits = Math.Min(RationalMath.MaxDigits, 2 * digits);
            x = BallEvaluator.Child(Argument, state.At(digits));
        }

        return x;
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Innermost().GetVariables();

    /// <inheritdoc/>
    public override bool ContainsVariable(string name)
        => GetType() == typeof(FunctionExpression) ? Innermost().ContainsVariable(name) : base.ContainsVariable(name); // subclasses may carry more than the argument

    // The argument below all directly nested functions.
    private Expression Innermost()
    {
        var node = Argument;
        while (node.GetType() == typeof(FunctionExpression))
        {
            node = ((FunctionExpression)node).Argument;
        }

        return node;
    }

    /// <summary>Structural hash, computed once per node (the nodes are immutable); the cached field takes no part in equality.</summary>
    public override int GetHashCode()
    {
        var h = _hash;
        if (h == 0)
        {
            HashBelow(this);
            _hash = h = Hashed(HashCode.Combine(EqualityContract, FunctionName, Argument));
        }

        return h;
    }

    private int _hash;

    internal bool HasHash => _hash != 0;

    // 'with' must not copy the cached hash (the changed property would make it stale).
    protected FunctionExpression(FunctionExpression original) : base(original) { FunctionName = original.FunctionName; Argument = original.Argument; }

    /// <summary>Structural equality as the compiler generates it, but without the cached hash field.</summary>
    public virtual bool Equals(FunctionExpression? other)
        => (object)this == other || (other is not null && EqualityContract == other.EqualityContract && base.Equals((Expression?)other) && EqualityComparer<string>.Default.Equals(FunctionName, other.FunctionName) && SpineEquals(Argument, other.Argument));


    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => Combine(Argument.Simplify());

    // Applies the function rules to the already simplified argument.
    internal Expression Combine(Expression argument)
    {
        // Function-specific simplifications
        return FunctionName.ToLowerInvariant() switch
        {
            "log" => new FunctionExpression(KnownFunctions.Ln, argument).Simplify(), // legacy alias of the canonical natural-log name
            "exp" when argument.IsZero => new ConstantExpression(Rational.One), // exp(0) = 1
            "exp" when argument is FunctionExpression { FunctionName: "ln", Argument: ConstantExpression { Value: var a } argumentOfLog }
                && a > Rational.Zero => argumentOfLog, // exp(ln a) = a for a > 0
            "kronecker" when argument is ConstantExpression { Value: var d } => new ConstantExpression(d.IsZero ? Rational.One : Rational.Zero), // δ_{i,k} with i − k known
            "sin" or "cos" or "tan" when Simplification.RadicalReduction.SpecialAngle(FunctionName.ToLowerInvariant(), argument) is { } angle => angle,
            "sin" or "cos" or "tan" when Simplification.RadicalReduction.NormalizeTrig(FunctionName.ToLowerInvariant(), argument) is { } normal => normal,
            "sin" when argument.IsZero => new ConstantExpression(Rational.Zero), // sin(0) = 0
            "cos" when argument.IsZero => new ConstantExpression(Rational.One), // cos(0) = 1
            "tan" when argument.IsZero => new ConstantExpression(Rational.Zero), // tan(0) = 0
            "ln" when argument.IsOne => new ConstantExpression(Rational.Zero), // ln(1) = 0
            "ln" when argument is FunctionExpression { FunctionName: "e" } => new ConstantExpression(Rational.One), // ln(e) = 1
            // ln(exp q) = q for a rational q, which is real: no branch of the logarithm is involved
            "ln" when argument is FunctionExpression { FunctionName: "exp", Argument: ConstantExpression q } => q,
            "ln" when argument is PowerExpression { Base: FunctionExpression { FunctionName: "e" }, Exponent: ConstantExpression k } => k,
            "arcsin" or "asin" or "arctan" or "atan" or "sinh" or "tanh" or "erf" or "abs" when argument.IsZero
                => new ConstantExpression(Rational.Zero), // odd functions vanish at 0
            "lambertw" or "lambertwm" when LambertValue(FunctionName.ToLowerInvariant(), argument) is { } w => new ConstantExpression(w),
            "cosh" when argument.IsZero => new ConstantExpression(Rational.One), // cosh(0) = 1
            "arccos" or "acos" when argument.IsOne => new ConstantExpression(Rational.Zero), // arccos(1) = 0
            "arcsin" or "asin" or "arccos" or "acos" or "arctan" or "atan" when Simplification.RadicalReduction.InverseSpecialAngle(FunctionName.ToLowerInvariant(), argument) is { } inverse => inverse,
            // simplifications that are only valid under assumptions about the symbols (domains, guards, Assumptions.That)
            "sqrt" or "abs" or "ln" or "exp" when Assumptions.Active && AssumptionRules.Function(FunctionName.ToLowerInvariant(), argument) is { } r => r,
            _ when IsPolyLog(FunctionName, out var s) && PolyLogValue(s, argument) is { } value => value,
            _ => new FunctionExpression(FunctionName, argument)
        };
    }

    // Li_s at 0, ±1 and, for s = 2 and 3, at 1/2
    private static Expression? PolyLogValue(int s, Expression argument)
    {
        if (argument is not ConstantExpression { Value: var x })
        {
            return null;
        }

        if (x.IsZero)
        {
            return new ConstantExpression(Rational.Zero);
        }

        if (x.IsOne)
        {
            return Zeta(s);
        }

        if (x == -Rational.One)
        {
            var factor = 1 - new Rational(1, System.Numerics.BigInteger.One << (s - 1));
            return (new ConstantExpression(-factor) * Zeta(s)).Simplify();
        }

        if (x != Rational.Half || s > 3)
        {
            return null;
        }

        var ln2 = new FunctionExpression(KnownFunctions.Ln, new ConstantExpression(2));
        var squared = Expression.Pow(Expression.Pi, new ConstantExpression(2));
        return (s == 2
            ? squared / 12 - Expression.Pow(ln2, new ConstantExpression(2)) / 2
            : new ConstantExpression(new Rational(7, 8)) * Zeta(3) - squared * ln2 / 12 + Expression.Pow(ln2, new ConstantExpression(3)) / 6).Simplify();
    }

    // ζ(2n) = |B_2n| (2π)^(2n)/(2 (2n)!), odd values stay as zeta(s)
    private static Expression Zeta(int s)
    {
        if (s % 2 == 1 || s > 60)
        {
            return new FunctionExpression(KnownFunctions.Zeta, new ConstantExpression(s));
        }

        var factorial = System.Numerics.BigInteger.One;
        for (int i = 2; i <= s; i++)
        {
            factorial *= i;
        }

        var coefficient = Rational.Abs(RationalMath.EvenBernoulli(s / 2)[s / 2 - 1]) * (System.Numerics.BigInteger.One << (s - 1)) / factorial;
        return (new ConstantExpression(coefficient) * Expression.Pow(Expression.Pi, new ConstantExpression(s))).Simplify();
    }

    // W(r e^r) = r for a rational r on the range of the branch
    private static Rational? LambertValue(string name, Expression argument)
        => Solving.ExponentialForm.Split(argument) is var (q, t) && t.Simplify() is ConstantExpression { Value: var r } && q == r
           && (name == "lambertw" ? r >= -Rational.One : r <= -Rational.One) ? r : null;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => visitor.VisitFunction(this);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) =>
        !ExpressionText.FullBrackets ? ExpressionText.Print(this)
        : FunctionName == "pi" && Argument is ConstantExpression { Value.IsOne: true } ? "pi" : $"{FunctionName}({Argument})";
}

// whether a step function factor of a product (or of the numerator of a quotient) is 0 at the given point
internal static class StepFactor
{
    public static bool IsOff(Expression e, IReadOnlyDictionary<string, Rational> variables)
    {
        while (true)
        {
            switch (e)
            {
                case FunctionExpression { FunctionName: KnownFunctions.Heaviside or "step" } step:
                    return step.Evaluate(variables).IsZero;
                case MultiplyExpression m:
                    if (IsOff(m.Right, variables))
                    {
                        return true;
                    }

                    e = m.Left;
                    break;
                case DivideExpression q:
                    e = q.Left;
                    break;
                case NegateExpression n:
                    e = n.Operand;
                    break;
                default:
                    return false;
            }
        }
    }
}
