using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

// Polynomial division and partial fractions of a rational function of an index k over the field of parameters: the
// denominator is a product of powers of factors a k + b that are linear in k, the coefficients are expressions free of k.
internal static class ParameterFractions
{
    private const int MaxPower = 21;
    private const int MaxTotalDegree = 30;

    // coefficient / (k + shift)^order
    internal sealed record Pole(Expression Coefficient, Expression Shift, int Order);

    // Quotient[j] is the coefficient of k^j; Nonzero lists what the decomposition has divided by
    internal sealed record Result(IReadOnlyList<Expression> Quotient, IReadOnlyList<Pole> Poles, IReadOnlyList<Expression> Nonzero,
        int NumeratorDegree, int DenominatorDegree);

    private static Expression Zero => Expression.Constant(Rational.Zero);

    private static Expression One => Expression.Constant(Rational.One);

    private static bool IsNull(Expression e) => e is ConstantExpression { Value.IsZero: true };

    private static bool IsUnit(Expression e) => e is ConstantExpression c && c.Value == Rational.One;

    private static Expression Plus(Expression x, Expression y) => IsNull(x) ? y : IsNull(y) ? x : x + y;

    private static Expression Times(Expression x, Expression y)
        => IsNull(x) || IsNull(y) ? Zero : IsUnit(x) ? y : IsUnit(y) ? x : x * y;

    // null unless the term has a factor a k + b with a parameter in a or b and, if direct is false, besides it either k in
    // the numerator or a second factor with k (a finite sum treats a single factor under a numerator free of k directly)
    public static Result? Decompose(Expression term, string index, bool direct = false)
    {
        using (Steps.Suppress())
        {
            var reader = new Reader(index);
            if (!reader.Factor(term, 1) || reader.Factors.Count == 0
                || !reader.Factors.Any(f => f.A.GetVariables().Count > 0 || f.B.GetVariables().Count > 0)
                || (!direct && reader.Numerator.Count < 2 && reader.Factors.Count < 2))
            {
                return null;
            }

            return Split(reader);
        }
    }

    private static Result? Split(Reader reader)
    {
        var scale = reader.Scale;
        var nonzero = new List<Expression>();
        var poles = new List<(Expression Shift, int Order)>();
        foreach (var (a, b, order) in reader.Factors)
        {
            if (a.GetVariables().Count > 0)
            {
                nonzero.Add(a);
            }

            var leading = order == 1 ? a : Expression.Pow(a, order);
            scale = IsUnit(leading) ? scale : scale / leading;
            var shift = IsNull(b) ? Zero : (b / a).Simplify();
            int i = 0;
            for (; i < poles.Count; i++)
            {
                var same = Vanishes(shift - poles[i].Shift);
                if (same is null)
                {
                    return null;
                }

                if (same.Value)
                {
                    break;
                }
            }

            if (i < poles.Count)
            {
                poles[i] = (poles[i].Shift, poles[i].Order + order);
            }
            else
            {
                poles.Add((shift, order));
            }
        }

        var numerator = reader.Numerator.Select(c => Times(scale, c).Simplify()).ToList();
        while (numerator.Count > 0 && IsNull(numerator[^1]))
        {
            numerator.RemoveAt(numerator.Count - 1);
        }

        int degree = poles.Sum(p => p.Order);
        if (degree > MaxTotalDegree || numerator.Count > MaxTotalDegree + 1 || poles.Any(p => p.Order > MaxPower))
        {
            return null;
        }

        var parts = new List<Pole>();
        for (int i = 0; i < poles.Count; i++)
        {
            var (shift, order) = poles[i];

            // the numerator in t = k + shift, up to t^(order-1)
            var series = new Expression[order];
            for (int r = 0; r < order; r++)
            {
                Expression sum = Zero;
                for (int j = r; j < numerator.Count; j++)
                {
                    var power = j == r ? One : Expression.Pow(-shift, j - r);
                    sum = Plus(sum, Times(Times(Expression.Constant(Binomial(j, r)), numerator[j]), power));
                }

                series[r] = sum;
            }

            // times (t + d)^(-m) = d^(-m) sum_r binom(-m, r) (t/d)^r for every other pole
            for (int other = 0; other < poles.Count; other++)
            {
                if (other == i)
                {
                    continue;
                }

                var d = (poles[other].Shift - shift).Simplify();
                if (d.GetVariables().Count > 0)
                {
                    nonzero.Add(d);
                }

                int m = poles[other].Order;
                var factor = new Expression[order];
                var c = Rational.One;
                for (int r = 0; r < order; r++)
                {
                    factor[r] = Expression.Constant(c) / Expression.Pow(d, m + r);
                    c = c * (-m - r) / (r + 1);
                }

                var product = new Expression[order];
                for (int r = 0; r < order; r++)
                {
                    Expression sum = Zero;
                    for (int j = 0; j <= r; j++)
                    {
                        sum = Plus(sum, Times(series[j], factor[r - j]));
                    }

                    product[r] = sum;
                }

                series = product;
            }

            for (int r = 0; r < order; r++)
            {
                var coefficient = series[r].Simplify();
                if (!IsNull(coefficient))
                {
                    parts.Add(new Pole(coefficient, shift, order - r));
                }
            }
        }

        return new Result(Quotient(numerator, poles), parts, nonzero, numerator.Count - 1, degree);
    }

    // long division by the monic product of the (k + shift)^order
    private static List<Expression> Quotient(List<Expression> numerator, List<(Expression Shift, int Order)> poles)
    {
        var divisor = new List<Expression> { One };
        foreach (var (shift, order) in poles)
        {
            for (int i = 0; i < order; i++)
            {
                divisor = Product(divisor, [shift, One]);
            }
        }

        int degree = divisor.Count - 1;
        var rest = numerator.ToList();
        var quotient = Enumerable.Repeat(Zero, Math.Max(0, numerator.Count - degree)).ToList();
        for (int i = quotient.Count - 1; i >= 0; i--)
        {
            var lead = rest[i + degree].Simplify();
            quotient[i] = lead;
            for (int j = 0; j < degree; j++)
            {
                rest[i + j] = Plus(rest[i + j], -Times(lead, divisor[j]));
            }
        }

        return quotient;
    }

    private static List<Expression> Product(List<Expression> x, List<Expression> y)
    {
        var result = Enumerable.Repeat(Zero, x.Count + y.Count - 1).ToList();
        for (int i = 0; i < x.Count; i++)
        {
            for (int j = 0; j < y.Count; j++)
            {
                result[i + j] = Plus(result[i + j], Times(x[i], y[j]));
            }
        }

        return result;
    }

    private static Rational Binomial(int n, int k)
    {
        var result = Rational.One;
        for (int i = 1; i <= k; i++)
        {
            result = result * (n - k + i) / i;
        }

        return result;
    }

    // true: identically zero; false: not zero at a sample point; null: zero there but not proven
    private static bool? Vanishes(Expression difference)
    {
        var simplified = difference.Simplify();
        if (simplified is ConstantExpression { Value: var z })
        {
            return z.IsZero;
        }

        var values = EvaluationContext.Empty;
        int i = 0;
        foreach (var name in simplified.GetVariables().Order(StringComparer.Ordinal))
        {
            values = values.With(name, new Rational(17 + i, 7 + 2 * i++));
        }

        try
        {
            return simplified.Evaluate(values).IsZero ? null : false;
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }

    private sealed class Reader(string index)
    {
        public Expression Scale { get; private set; } = One;

        public List<Expression> Numerator { get; private set; } = [One];

        public List<(Expression A, Expression B, int Order)> Factors { get; } = [];

        private bool Free(Expression e) => !e.GetVariables().Contains(index);

        // multiplies the term read so far by e^exponent
        public bool Factor(Expression e, int exponent)
        {
            if (Free(e))
            {
                var power = Math.Abs(exponent) == 1 ? e : Expression.Pow(e, Math.Abs(exponent));
                if (exponent < 0 && IsNull(e.Simplify()))
                {
                    throw new ArgumentException("The summand divides by zero");
                }

                Scale = exponent > 0 ? Times(Scale, power) : Scale / power;
                return true;
            }

            switch (e)
            {
                case MultiplyExpression m:
                    return Factor(m.Left, exponent) && Factor(m.Right, exponent);
                case DivideExpression d:
                    return Factor(d.Left, exponent) && Factor(d.Right, -exponent);
                case NegateExpression n:
                    Scale = exponent % 2 == 0 ? Scale : -Scale;
                    return Factor(n.Operand, exponent);
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } p } } pw
                    when Rational.Abs(p) <= MaxPower && Math.Abs(exponent * (int)p.Numerator) <= MaxPower:
                    return p.IsZero || Factor(pw.Base, exponent * (int)p.Numerator);
            }

            if (Polynomial(e) is not { } poly)
            {
                return false;
            }

            if (exponent > 0)
            {
                for (int i = 0; i < exponent; i++)
                {
                    if (Numerator.Count + poly.Count > MaxTotalDegree + 2)
                    {
                        return false;
                    }

                    Numerator = Product(Numerator, poly);
                }

                return true;
            }

            if (poly.Count != 2)
            {
                return false;
            }

            var a = poly[1].Simplify();
            if (IsNull(a))
            {
                return false;
            }

            Factors.Add((a, poly[0].Simplify(), -exponent));
            return true;
        }

        private List<Expression>? Polynomial(Expression e)
        {
            if (Free(e))
            {
                return [e];
            }

            switch (e)
            {
                case VariableExpression:
                    return [Zero, One];
                case AddExpression add:
                    return Polynomial(add.Left) is { } a && Polynomial(add.Right) is { } b ? Sum(a, b) : null;
                case SubtractExpression sub:
                    return Polynomial(sub.Left) is { } c && Polynomial(sub.Right) is { } d ? Sum(c, [.. d.Select(x => -x)]) : null;
                case NegateExpression neg:
                    return Polynomial(neg.Operand) is { } o ? [.. o.Select(x => -x)] : null;
                case MultiplyExpression mul:
                    return Polynomial(mul.Left) is { } l && Polynomial(mul.Right) is { } r && l.Count + r.Count <= MaxTotalDegree + 2
                        ? Product(l, r) : null;
                case DivideExpression div when Free(div.Right):
                    return Polynomial(div.Left) is { } q ? [.. q.Select(x => x / div.Right)] : null;
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } p } } pw
                    when !p.IsNegative && p <= MaxPower:
                    if (Polynomial(pw.Base) is not { } root)
                    {
                        return null;
                    }

                    var result = new List<Expression> { One };
                    for (int i = 0; i < (int)p.Numerator; i++)
                    {
                        if (result.Count + root.Count > MaxTotalDegree + 2)
                        {
                            return null;
                        }

                        result = Product(result, root);
                    }

                    return result;
                default:
                    return null;
            }
        }

        private static List<Expression> Sum(List<Expression> x, List<Expression> y)
        {
            var result = new List<Expression>();
            for (int i = 0; i < Math.Max(x.Count, y.Count); i++)
            {
                result.Add(Plus(i < x.Count ? x[i] : Zero, i < y.Count ? y[i] : Zero));
            }

            return result;
        }
    }
}
