using BigInteger = System.Numerics.BigInteger;

namespace AxiomSharp.Geometry;

/// <summary>
/// Exact decisions on expressions: zero test, sign and folding of constants. Used instead of structural
/// comparison of expression trees, which fails for mathematically equal but differently written expressions.
/// </summary>
internal static class ExactTests
{
    internal static bool TryValue(Expression e, EvaluationContext? context, out Rational value)
    {
        try
        {
            value = e.Evaluate(context ?? EvaluationContext.Empty);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or KeyNotFoundException or DivideByZeroException)
        {
            value = Rational.Zero;
            return false;
        }
    }

    internal static bool IsRational(Expression e, EvaluationContext? context)
    {
        switch (e)
        {
            case ConstantExpression:
                return true;
            case VariableExpression v:
                return (context ?? EvaluationContext.Empty).ContainsKey(v.Name);
            case PowerExpression p:
                return p.Exponent is ConstantExpression { Value.IsInteger: true } && IsRational(p.Base, context);
            case FunctionExpression f:
                return f.FunctionName == KnownFunctions.Abs && IsRational(f.Argument, context);
            case NegateExpression n:
                return IsRational(n.Operand, context);
            case BinaryExpression b:
                return IsRational(b.Left, context) && IsRational(b.Right, context);
            default:
                return false;
        }
    }

    private static readonly Rational[] Samples =
        [new(7, 3), new(-11, 5), new(13, 2), new(17), new(-19, 7), new(23, 11), new(29, 4)];

    /// <summary>
    /// Zero test. Exact for rational arithmetic; values of roots/transcendental functions vanish within half the
    /// evaluation accuracy; unbound symbols are tested at several sample points (polynomial identity testing).
    /// </summary>
    internal static bool IsZero(Expression e, EvaluationContext? context = null)
    {
        if (e is ConstantExpression c)
        {
            return c.Value.IsZero;
        }

        context ??= EvaluationContext.Empty;
        var eps = new Rational(1, BigInteger.Pow(10, Math.Max(4, context.Digits / 2)));
        if (TryValue(e, context, out var v))
        {
            return v.IsZero || (!IsRational(e, context) && Rational.Abs(v) < eps);
        }

        var vars = e.GetVariables().Where(n => !context.ContainsKey(n)).ToList();
        if (vars.Count == 0)
        {
            return false;
        }

        int vanished = 0;
        for (int k = 0; k < Samples.Length; k++)
        {
            var sample = context;
            for (int i = 0; i < vars.Count; i++)
            {
                sample = sample.With(vars[i], Samples[(k * 3 + i * 5) % Samples.Length]);
            }

            if (!TryValue(e, sample, out var sv))
            {
                continue;
            }

            if (sv.IsZero || (!IsRational(e, sample) && Rational.Abs(sv) < eps)) { vanished++; continue; }
            return false;
        }
        return vanished >= 2;
    }

    /// <summary>Exact sign of an expression that evaluates (−1, 0, 1); <c>null</c> if it cannot be evaluated.</summary>
    internal static int? Sign(Expression e, EvaluationContext? context = null)
    {
        if (!TryValue(e, context, out var v))
        {
            return null;
        }

        if (IsZero(e, context))
        {
            return 0;
        }

        return v.IsPositive ? 1 : -1;
    }

    internal static Expression Fold(Expression e, EvaluationContext? context = null)
        => IsRational(e, context) && TryValue(e, context, out var v) ? Expression.Constant(v) : e.Simplify();
}
