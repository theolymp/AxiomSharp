#nullable enable

using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

// Keeps the mark ConstantExpression.IsApproximate through algebra. Constant arithmetic with a marked operand gives a
// marked constant (an exact zero factor still gives the exact 0). Next to variables a marked constant is replaced by a
// letter of its own while a transformation runs, so that no rule reads its digits, and put back afterwards.
internal static class Approximation
{
    // set with the first marked constant; until then no tree has to be searched
    internal static volatile bool Any;

    internal static bool In(Expression e)
    {
        if (!Any)
        {
            return false;
        }

        while (true)
        {
            switch (e)
            {
                case ConstantExpression c:
                    return c.IsApproximate;
                case VariableExpression:
                    return false;
                case BinaryExpression b:
                    if (In(b.Right))
                    {
                        return true;
                    }

                    e = b.Left;
                    break;
                case NegateExpression n:
                    e = n.Operand;
                    break;
                default:
                    foreach (var child in e.GetChildren())
                    {
                        if (In(child))
                        {
                            return true;
                        }
                    }

                    return false;
            }
        }
    }

    // applies a transformation to a tree with marked constants without losing the mark
    internal static Expression Through(Expression e, Func<Expression, Expression> transform)
    {
        var folded = Fold(e);
        if (!In(folded))
        {
            return transform(folded);
        }

        var letters = new Dictionary<Rational, (VariableExpression Letter, ConstantExpression Constant)>();
        var symbolic = Map(folded, c => c.IsApproximate ? Letter(c) : c);
        var values = letters.Values.ToDictionary(p => p.Letter.Name, p => p.Constant, StringComparer.Ordinal);
        return Fold(Restore(transform(symbolic), values));

        Expression Letter(ConstantExpression c)
        {
            if (!letters.TryGetValue(c.Value, out var x))
            {
                letters[c.Value] = x = (Expression.Variable($"\u2248{letters.Count}"), c);
            }

            return x.Letter;
        }
    }

    private static Expression Restore(Expression e, Dictionary<string, ConstantExpression> values)
    {
        if (e is VariableExpression v)
        {
            return values.TryGetValue(v.Name, out var c) ? c : v;
        }

        return Rebuild(e, child => Restore(child, values));
    }

    // folds +, -, *, /, negation and integer powers of constants where a marked one takes part
    internal static Expression Fold(Expression e)
    {
        e = Rebuild(e, Fold);
        if (e is NegateExpression { Operand: ConstantExpression { IsApproximate: true } m })
        {
            return ConstantExpression.Approximately(-m.Value);
        }

        if (e is not BinaryExpression { Left: ConstantExpression a, Right: ConstantExpression b } || !(a.IsApproximate || b.IsApproximate))
        {
            return e;
        }

        bool Zero(ConstantExpression c) => !c.IsApproximate && c.Value.IsZero;
        var t = e.GetType();
        if (t == typeof(MultiplyExpression))
        {
            return Zero(a) || Zero(b) ? Expression.Constant(Rational.Zero) : ConstantExpression.Approximately(a.Value * b.Value);
        }

        if (t == typeof(AddExpression))
        {
            return ConstantExpression.Approximately(a.Value + b.Value);
        }

        if (t == typeof(SubtractExpression))
        {
            return ConstantExpression.Approximately(a.Value - b.Value);
        }

        if (t == typeof(DivideExpression) && !b.Value.IsZero)
        {
            return Zero(a) ? a : ConstantExpression.Approximately(a.Value / b.Value);
        }

        if (t == typeof(PowerExpression) && !b.IsApproximate && b.Value.IsInteger && System.Numerics.BigInteger.Abs(b.Value.Numerator) <= 64
            && !(a.Value.IsZero && b.Value.Numerator.Sign <= 0))
        {
            return b.Value.IsZero ? Expression.Constant(Rational.One) : ConstantExpression.Approximately(Rational.Pow(a.Value, (int)b.Value.Numerator));
        }

        return e;
    }

    // the tree with every mark removed, for exact algorithms whose results are marked afterwards
    internal static Expression Strip(Expression e) => In(e) ? Map(e, c => c.IsApproximate ? Expression.Constant(c.Value) : c) : e;

    // a result computed from approximate input: a constant term becomes a marked number
    internal static Expression Result(Expression e)
    {
        if (e is ConstantExpression c)
        {
            return c.IsApproximate ? c : ConstantExpression.Approximately(c.Value);
        }

        if (!e.GetVariables().IsEmpty)
        {
            return e;
        }

        try
        {
            return ConstantExpression.Approximately(BallEvaluator.EvaluateRelative(e, EvaluationContext.Empty, 30));
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException)
        {
            return MarkAll(e);
        }
    }

    // every number of a numerically computed term, such as a complex root a + b i
    internal static Expression MarkAll(Expression e) => Map(e, c => c.Value.IsZero ? c : ConstantExpression.Approximately(c.Value));

    private static Expression Map(Expression e, Func<ConstantExpression, Expression> constant)
        => e is ConstantExpression c ? constant(c) : Rebuild(e, child => Map(child, constant));

    private static Expression Rebuild(Expression e, Func<Expression, Expression> map)
    {
        var children = e.GetChildren();
        Expression[]? changed = null;
        for (int i = 0; i < children.Count; i++)
        {
            var child = map(children[i]);
            if (!ReferenceEquals(child, children[i]))
            {
                (changed ??= [.. children])[i] = child;
            }
        }

        return changed is null ? e : e.WithChildren(changed);
    }
}
