using System.Numerics;

namespace AxiomSharp.Calculus;

/// <summary>
/// Function expression with more than one argument (e.g. EllipticF(phi, k), Integral(f, x)).
/// Core's <see cref="FunctionExpression"/> only carries a single argument; the first argument is
/// stored in the base class so single-argument consumers keep working, all arguments are in <see cref="Args"/>.
/// </summary>
public record MultiArgFunctionExpression : FunctionExpression
{
    /// <summary>All arguments of the function, in call order (the first one is also exposed as <c>Argument</c> of the base class).</summary>
    public ImmutableArray<Expression> Args { get; }

    /// <summary>Creates a function expression <c>name(a1, ..., an)</c> from an arbitrary number of arguments.</summary>
    public MultiArgFunctionExpression(string functionName, IEnumerable<Expression> args)
        : this(functionName, args.ToImmutableArray()) { }

    private MultiArgFunctionExpression(string functionName, ImmutableArray<Expression> args)
        : base(functionName, args.Length > 0 ? args[0] : Expression.Constant(Rational.Zero))
    {
        Args = args;
    }

    /// <summary>Structural equality: same function name and pairwise equal arguments.</summary>
    public virtual bool Equals(MultiArgFunctionExpression? other) =>
        other is not null && FunctionName == other.FunctionName && Args.SequenceEqual(other.Args);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(FunctionName);
        foreach (var a in Args)
        {
            h.Add(a);
        }

        return h.ToHashCode();
    }

    /// <summary>
    /// Evaluates <c>max(a, b)</c>, <c>min(a, b)</c>, <c>beta(a, b)</c> and the Bessel functions of integer order
    /// <c>besselj(n, x)</c>, <c>bessely(n, x)</c>, <c>besseli(n, x)</c>, <c>besselk(n, x)</c> and the incomplete elliptic integrals <c>EllipticF(phi, k)</c>, <c>EllipticE(phi, k)</c> with modulus $k$ and <c>EllipticPi(n, phi, k)</c> (accuracy from the
    /// <see cref="EvaluationContext"/>); other names, including the unevaluated marker <c>integral(f, x)</c>, throw
    /// <see cref="NotSupportedException"/>.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        var name = FunctionName.ToLowerInvariant();
        if (name is "integral")
        {
            throw new NotSupportedException("An unevaluated integral marker integral(f, x) cannot be evaluated: no antiderivative was found.");
        }

        var values = Args.Select(a => a.Evaluate(variables)).ToArray();
        int digits = EvaluationContext.For(variables).Digits;
        int Order() => values[0].IsInteger && BigInteger.Abs(values[0].Numerator) <= 10_000
            ? (int)values[0].Numerator
            : throw new NotSupportedException($"{FunctionName} is only evaluable for integer order.");
        return name switch
        {
            "max" when values.Length == 2 => values[0] >= values[1] ? values[0] : values[1],
            "min" when values.Length == 2 => values[0] <= values[1] ? values[0] : values[1],
            "beta" when values.Length == 2 => AdvancedFunctions.RationalSpecialFunctions.Beta(values[0], values[1], digits),
            "besselj" when values.Length == 2 => AdvancedFunctions.RationalSpecialFunctions.BesselJ(Order(), values[1], digits),
            "bessely" when values.Length == 2 => AdvancedFunctions.RationalSpecialFunctions.BesselY(Order(), values[1], digits),
            "besseli" when values.Length == 2 => AdvancedFunctions.RationalSpecialFunctions.BesselI(Order(), values[1], digits),
            "besselk" when values.Length == 2 => AdvancedFunctions.RationalSpecialFunctions.BesselK(Order(), values[1], digits),
            "ellipticf" when values.Length == 2 => AdvancedFunctions.RationalSpecialFunctions.EllipticF(values[0], values[1], digits),
            "elliptice" when values.Length == 2 => AdvancedFunctions.RationalSpecialFunctions.EllipticE(values[0], values[1], digits),
            "ellipticpi" when values.Length == 3 => AdvancedFunctions.RationalSpecialFunctions.EllipticPi(values[0], values[1], values[2], digits),
            _ => throw new NotSupportedException($"Function '{FunctionName}' with {values.Length} arguments cannot be evaluated numerically.")
        };
    }

    /// <inheritdoc/>
    public override IReadOnlyList<Expression> GetChildren() => Args;

    /// <inheritdoc/>
    public override Expression WithChildren(IReadOnlyList<Expression> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        if (children.Count != Args.Length)
        {
            throw new ArgumentException($"Expected {Args.Length} children.", nameof(children));
        }

        return new MultiArgFunctionExpression(FunctionName, children);
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() =>
        Args.Aggregate(ImmutableHashSet<string>.Empty, (set, a) => set.Union(a.GetVariables()));

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() =>
        new MultiArgFunctionExpression(FunctionName, Args.Select(a => a.Simplify()));

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) =>
        $"{FunctionName}({string.Join(", ", Args)})";
}

/// <summary>Module set-up: makes the special functions of AxiomSharp.AdvancedFunctions evaluable by name.</summary>
internal static class CalculusModule
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2255", Justification = "Registers evaluable function names once.")]
    internal static void Initialize()
    {
        AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        Transforms.RegisterFunctions();
    }
}

/// <summary>
/// Compatibility layer: n-ary views and extra factories that the Calculus module relies on,
/// layered on top of Core's binary / single-argument expression model.
/// </summary>
public static class CoreCompat
{
    internal static void Flatten<T>(Expression e, List<Expression> into) where T : BinaryExpression
    {
        if (e is T b)
        {
            Flatten<T>(b.Left, into);
            Flatten<T>(b.Right, into);
        }
        else
        {
            into.Add(e);
        }
    }

    internal static OperandList Flat<T>(T e) where T : BinaryExpression
    {
        var list = new List<Expression>();
        Flatten<T>(e, list);
        return new OperandList(list);
    }

    /// <summary>Builds a (left-nested) sum from n summands; empty sum is 0.</summary>
    public static Expression Sum(IEnumerable<Expression> terms) =>
        terms.Aggregate((Expression?)null, (acc, t) => acc is null ? t : new AddExpression(acc, t)) ?? Expression.Constant(Rational.Zero);

    /// <summary>Builds a (left-nested) product from n factors; empty product is 1.</summary>
    public static Expression Product(IEnumerable<Expression> factors) =>
        factors.Aggregate((Expression?)null, (acc, t) => acc is null ? t : new MultiplyExpression(acc, t)) ?? Expression.Constant(Rational.One);

    /// <summary>Builds a function expression with any number of arguments.</summary>
    public static Expression FunctionOf(string name, IEnumerable<Expression> args)
    {
        var list = args.ToList();
        return list.Count == 1 ? new FunctionExpression(name, list[0]) : new MultiArgFunctionExpression(name, list);
    }

    /// <summary>Replace every occurrence of variable <paramref name="name"/> by <paramref name="replacement"/>.</summary>
    public static Expression SubstituteVariable(Expression e, string name, Expression replacement) => e switch
    {
        VariableExpression v when v.Name == name => replacement,
        ConstantExpression or VariableExpression => e,
        AddExpression a => new AddExpression(SubstituteVariable(a.Left, name, replacement), SubstituteVariable(a.Right, name, replacement)),
        SubtractExpression s => new SubtractExpression(SubstituteVariable(s.Left, name, replacement), SubstituteVariable(s.Right, name, replacement)),
        MultiplyExpression m => new MultiplyExpression(SubstituteVariable(m.Left, name, replacement), SubstituteVariable(m.Right, name, replacement)),
        DivideExpression d => new DivideExpression(SubstituteVariable(d.Left, name, replacement), SubstituteVariable(d.Right, name, replacement)),
        PowerExpression p => new PowerExpression(SubstituteVariable(p.Base, name, replacement), SubstituteVariable(p.Exponent, name, replacement)),
        NegateExpression n => new NegateExpression(SubstituteVariable(n.Operand, name, replacement)),
        MultiArgFunctionExpression mf => new MultiArgFunctionExpression(mf.FunctionName, mf.Args.Select(x => SubstituteVariable(x, name, replacement))),
        FunctionExpression f when f.GetType() != typeof(FunctionExpression) => f.WithChildren([.. f.GetChildren().Select(c => SubstituteVariable(c, name, replacement))]),
        FunctionExpression f => new FunctionExpression(f.FunctionName, SubstituteVariable(f.Argument, name, replacement)),
        _ => e
    };

    extension(FunctionExpression f)
    {
        /// <summary>Function name (alias of <see cref="FunctionExpression.FunctionName"/>).</summary>
        public string Name => f.FunctionName;

        /// <summary>All arguments of the function (one for ordinary functions).</summary>
        public OperandList Arguments =>
            new(f is MultiArgFunctionExpression m ? m.Args : [f.Argument]);
    }

    extension(AddExpression e)
    {
        /// <summary>Flattened summands of a (left/right nested) sum.</summary>
        public OperandList Operands => Flat(e);
        /// <summary>Alias of <c>Operands</c>: the flattened operands of a nested binary expression.</summary>
        public OperandList Terms => Flat(e);
    }

    extension(MultiplyExpression e)
    {
        /// <summary>Flattened factors of a (left/right nested) product.</summary>
        public OperandList Operands => Flat(e);
        /// <summary>Alias of <c>Operands</c>: the flattened operands of a nested binary expression.</summary>
        public OperandList Terms => Flat(e);
    }

    extension(NegateExpression e)
    {
        /// <summary>The operand of a negation $-u$ (alias of <c>Operand</c>).</summary>
        public Expression Expression => e.Operand;
    }

    extension(DivideExpression e)
    {
        /// <summary>Numerator $f$ of a quotient $f/g$ (alias of <c>Left</c>).</summary>
        public Expression Dividend => e.Left;
        /// <summary>Denominator $g$ of a quotient $f/g$ (alias of <c>Right</c>).</summary>
        public Expression Divisor => e.Right;
    }

    extension(Expression e)
    {
        /// <summary>Returns <c>true</c> if the variable <paramref name="name"/> occurs in the expression.</summary>
        public bool ContainsVariable(string name) => e.ContainsVariable(name);

        /// <summary>Returns <c>true</c> if the expression depends on the variable <paramref name="name"/> (same test as <c>ContainsVariable</c>).</summary>
        public bool DependsOn(string name) => e.ContainsVariable(name);

        /// <summary>Replaces every occurrence of the variable <paramref name="name"/> by <paramref name="replacement"/>; see <see cref="SubstituteVariable"/>.</summary>
        public Expression Substitute(string name, Expression replacement) => SubstituteVariable(e, name, replacement);
    }

    extension(Expression)
    {
        /// <summary>Power $b^{e}$; alias of <c>Expression.Pow</c>.</summary>
        public static Expression Power(Expression @base, Expression exponent) => Expression.Pow(@base, exponent);
        /// <summary>Creates a symbolic variable; alias of <c>Expression.Variable</c>.</summary>
        public static Expression Symbol(string name) => Expression.Variable(name);

        /// <summary>Creates a function expression with two or more arguments (a <see cref="MultiArgFunctionExpression"/>).</summary>
        public static Expression Function(string name, Expression a, Expression b, params Expression[] rest) =>
            new MultiArgFunctionExpression(name, new[] { a, b }.Concat(rest));

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression Integral(Expression integrand, VariableExpression variable)
            => SymbolIsolation.Run(integrand, variable, (e__, n__) => Integral(e__, n__));

        /// <summary>Unevaluated integral marker <c>integral(f, x)</c> for the integrand <paramref name="integrand"/> in the variable named <paramref name="variable"/>.</summary>
        public static Expression Integral(Expression integrand, string variable) =>
            new MultiArgFunctionExpression("integral", new[] { integrand, Expression.Variable(variable) });
        /// <summary>Unevaluated integral marker <c>integral(f, x)</c> for the integrand <paramref name="integrand"/> in the variable expression <paramref name="variable"/>.</summary>
        public static Expression Integral(Expression integrand, Expression variable) =>
            new MultiArgFunctionExpression("integral", new[] { integrand, variable });

        /// <summary>Symbolic maximum $\max(a, b)$; only evaluable for exactly two arguments.</summary>
        public static Expression Max(Expression a, Expression b) => new MultiArgFunctionExpression("max", new[] { a, b });
        /// <summary>Symbolic minimum $\min(a, b)$; only evaluable for exactly two arguments.</summary>
        public static Expression Min(Expression a, Expression b) => new MultiArgFunctionExpression("min", new[] { a, b });

        /// <summary>Natural logarithm $\ln x$ as function expression <c>ln</c>.</summary>
        public static Expression Ln(Expression x) => new FunctionExpression("ln", x);
        /// <summary>Hyperbolic sine $\sinh x$ as function expression <c>sinh</c>.</summary>
        public static Expression Sinh(Expression x) => new FunctionExpression("sinh", x);
        /// <summary>Hyperbolic cosine $\cosh x$ as function expression <c>cosh</c>.</summary>
        public static Expression Cosh(Expression x) => new FunctionExpression("cosh", x);
        /// <summary>Hyperbolic tangent $\tanh x$ as function expression <c>tanh</c>.</summary>
        public static Expression Tanh(Expression x) => new FunctionExpression("tanh", x);
        /// <summary>Hyperbolic secant $\operatorname{sech} x = 1/\cosh x$ as function expression <c>sech</c>.</summary>
        public static Expression Sech(Expression x) => new FunctionExpression("sech", x);
        /// <summary>Hyperbolic cosecant $\operatorname{csch} x = 1/\sinh x$ as function expression <c>csch</c>.</summary>
        public static Expression Csch(Expression x) => new FunctionExpression("csch", x);
        /// <summary>Hyperbolic cotangent $\coth x$ as function expression <c>coth</c>.</summary>
        public static Expression Coth(Expression x) => new FunctionExpression("coth", x);
        /// <summary>Secant $\sec x = 1/\cos x$ as function expression <c>sec</c>.</summary>
        public static Expression Sec(Expression x) => new FunctionExpression("sec", x);
        /// <summary>Cosecant $\csc x = 1/\sin x$ as function expression <c>csc</c>.</summary>
        public static Expression Csc(Expression x) => new FunctionExpression("csc", x);
        /// <summary>Cotangent $\cot x$ as function expression <c>cot</c>.</summary>
        public static Expression Cot(Expression x) => new FunctionExpression("cot", x);
        /// <summary>Arcsine $\arcsin x$ as function expression named <c>arcsin</c>.</summary>
        public static Expression Asin(Expression x) => new FunctionExpression("arcsin", x);
        /// <summary>Arccosine $\arccos x$ as function expression named <c>arccos</c>.</summary>
        public static Expression Acos(Expression x) => new FunctionExpression("arccos", x);
        /// <summary>Arctangent $\arctan x$ as function expression named <c>arctan</c>.</summary>
        public static Expression Atan(Expression x) => new FunctionExpression("arctan", x);
        /// <summary>Gamma function $\Gamma(x)$ as function expression <c>gamma</c> (symbolic only).</summary>
        public static Expression Gamma(Expression x) => new FunctionExpression("gamma", x);
        /// <summary>Digamma function $\psi(x) = \Gamma'(x)/\Gamma(x)$ as function expression <c>digamma</c> (symbolic only).</summary>
        public static Expression Digamma(Expression x) => new FunctionExpression("digamma", x);
    }

    extension(Rational)
    {
        /// <summary>Smaller of two exact rational numbers.</summary>
        public static Rational Min(Rational a, Rational b) => a <= b ? a : b;
        /// <summary>Larger of two exact rational numbers.</summary>
        public static Rational Max(Rational a, Rational b) => a >= b ? a : b;
        /// <summary>Square root of an exact rational number (delegates to the Core rational extension).</summary>
        public static Rational Sqrt(Rational value) => AxiomSharp.Core.Extensions.RationalExtensions.Sqrt(value);
    }
}


/// <summary>Read-only operand list exposing both <c>Count</c> and <c>Length</c>.</summary>
public sealed class OperandList : IReadOnlyList<Expression>
{
    private readonly IReadOnlyList<Expression> _items;
    /// <summary>Wraps an existing read-only list of operands.</summary>
    public OperandList(IReadOnlyList<Expression> items) => _items = items;
    /// <summary>Number of operands.</summary>
    public int Count => _items.Count;
    /// <summary>Number of operands (alias of <c>Count</c>).</summary>
    public int Length => _items.Count;
    /// <summary>Operand at the given zero-based <paramref name="index"/>.</summary>
    public Expression this[int index] => _items[index];
    /// <summary>Enumerates the operands in order.</summary>
    public IEnumerator<Expression> GetEnumerator() => _items.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
