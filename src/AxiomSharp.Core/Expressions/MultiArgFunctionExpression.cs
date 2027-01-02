using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Function expression with more than one argument, such as <c>atan2(y, x)</c>, <c>EllipticF(phi, k)</c> or
/// <c>besselj(n, x)</c>. The first argument is also the <c>Argument</c> of <see cref="FunctionExpression"/>; all arguments are
/// in <see cref="Args"/>. The known functions are built by the members of <see cref="Fn"/>.
/// </summary>
public record MultiArgFunctionExpression : FunctionExpression
{
    /// <summary>All arguments of the function, in call order.</summary>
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
        other is not null && EqualityContract == other.EqualityContract && FunctionName == other.FunctionName
        && Args.SequenceEqual(other.Args);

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
    /// Evaluates the function registered for this name and number of arguments with
    /// <see cref="FunctionRegistry.Register(string, int, Func{IReadOnlyList{Rational}, EvaluationContext, Rational})"/>:
    /// <c>min</c>, <c>max</c> and <c>atan2</c> are built in; <c>AxiomSharp.AdvancedFunctions</c> adds <c>beta</c>, the Bessel
    /// functions of integer order, <c>polygamma</c>, the incomplete elliptic integrals and the hypergeometric functions.
    /// Other names, including the unevaluated marker <c>integral(f, x)</c>, throw <see cref="NotSupportedException"/>.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (FunctionName.Equals("integral", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException("An unevaluated integral marker integral(f, x) cannot be evaluated: no antiderivative was found.");
        }

        var values = Args.Select(a => a.Evaluate(variables)).ToArray();
        if (FunctionRegistry.TryGet(FunctionName, values.Length, out var function))
        {
            return function(values, EvaluationContext.For(variables));
        }

        var needs = KnownFunctions.Package(FunctionName) is { } package
            ? $" It is computed by the package {package}: reference it in your project." : "";
        throw new NotSupportedException($"Function '{FunctionName}' with {values.Length} arguments cannot be evaluated numerically.{needs}");
    }

    // min and max move at most as far as their arguments, atan2 by 1/r per unit; other functions are compared at two accuracies.
    internal override Ball EvaluateBall(in BallState state)
    {
        var name = FunctionName.ToLowerInvariant();
        if (GetType() != typeof(MultiArgFunctionExpression) || name is not ("min" or "max" or "atan2"))
        {
            return base.EvaluateBall(state);
        }

        var balls = new Ball[Args.Length];
        var values = new Rational[Args.Length];
        var error = double.NegativeInfinity;
        var flags = BallFlags.None;
        for (int i = 0; i < balls.Length; i++)
        {
            balls[i] = BallEvaluator.Child(Args[i], state);
            if (balls[i].IsUnknown)
            {
                return Ball.Unknown(balls[i].Flags);
            }

            values[i] = balls[i].Value;
            error = Math.Max(error, balls[i].Error);
            flags |= balls[i].Flags;
        }

        if (!FunctionRegistry.TryGet(FunctionName, values.Length, out var function))
        {
            return base.EvaluateBall(state);
        }

        var value = function(values, state.Context);
        if (name != "atan2")
        {
            return new Ball(value, error, flags);
        }

        var kernel = BallEvaluator.Kernel(state.Digits);
        if (double.IsNegativeInfinity(error))
        {
            return new Ball(value, values[0].IsZero && values[1].IsPositive ? double.NegativeInfinity : kernel, flags);
        }

        // away from the origin and from the cut on the negative axis
        var (y, x) = (values[0], values[1]);
        var size = Math.Max(Ball.Lower(x), Ball.Lower(y));
        if (size < error + 1 || (x.IsNegative && !balls[0].IsExact && Ball.Lower(y) < error + 1))
        {
            return Ball.Unknown(flags);
        }

        return new Ball(value, Ball.Add(error + 3 - size, kernel), flags);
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
    protected override Expression SimplifyInternal()
    {
        var args = Args.Select(a => a.Simplify()).ToArray();
        return FunctionName == KnownFunctions.Atan2 && args is [var y, var x]
            && Simplification.RadicalReduction.Atan2SpecialAngle(y, x) is { } angle
                ? angle
                : new MultiArgFunctionExpression(FunctionName, args);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) =>
        $"{FunctionName}({string.Join(", ", Args)})";
}
