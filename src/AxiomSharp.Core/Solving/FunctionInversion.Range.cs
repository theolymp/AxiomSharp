using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

internal static partial class FunctionInversion
{
    // bounds of the real values of an inner argument; null: unbounded on that side
    private sealed record Range(Rational? Lower, Rational? Upper, bool Strict = false);

    /// <summary>
    /// A family $g(x) = v_0 + P k$ has real roots only while the right-hand side lies in the range of $g$. The index is
    /// shifted (or reversed) so that exactly $k \ge 0$ remains. For a value that contains a parameter the bounds of the range
    /// are added to <paramref name="requirements"/> instead, as conditions on the parameter and $k$.
    /// <c>null</c>: the range of $g$ is not known.
    /// </summary>
    private static Expression? RestrictFamily(Expression g, Expression value, string variable,
        Action<string, Expression?, string?> add, List<Requirement> requirements, ref bool restricted)
    {
        var k = Expression.Variable(PeriodParameter);
        if (HasParameter(value))
        {
            if (RangeOf(g, variable) is not { } bounds)
            {
                return null;
            }

            var reason = $"{g} = {value} is real";
            if (bounds.Lower is { } low)
            {
                var limit = Expression.Constant(low);
                requirements.Add(new Requirement(bounds.Strict ? value > limit : value >= limit, reason));
            }

            if (bounds.Upper is { } high)
            {
                var limit = Expression.Constant(high);
                requirements.Add(new Requirement(bounds.Strict ? value < limit : value <= limit, reason));
            }

            return value;
        }

        Rational first, second;
        try
        {
            var ctx = EvaluationContext.Empty.WithDigits(60);
            first = value.Evaluate(ctx.With(PeriodParameter, Rational.Zero));
            second = value.Evaluate(ctx.With(PeriodParameter, Rational.One));
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException)
        {
            return value;
        }

        if (RangeOf(g, variable) is not { } range)
        {
            return null;
        }

        var period = second - first;
        if (period.Numerator.Sign <= 0 || (range.Lower is null && range.Upper is null))
        {
            return value;
        }

        if (range.Lower is not null && range.Upper is not null)
        {
            return null;
        }

        var bound = range.Lower ?? range.Upper!.Value;
        var q = (bound - first) / period;
        var nearest = Rational.Floor(q + new Rational(1, 2));
        bool attained = Rational.Abs(q - nearest) < Negligible;
        Expression index;
        if (range.Lower is not null)
        {
            var from = attained ? nearest + (range.Strict ? Rational.One : Rational.Zero) : Rational.Floor(q) + Rational.One;
            index = from.IsZero ? k : k + Expression.Constant(from);
        }
        else
        {
            var to = attained ? nearest - (range.Strict ? Rational.One : Rational.Zero) : Rational.Floor(q);
            index = to.IsZero ? -k : Expression.Constant(to) - k;
        }

        var result = Replace(value, k, index).Simplify();
        restricted = true;
        var relation = range.Lower is not null ? (range.Strict ? ">" : ">=") : (range.Strict ? "<" : "<=");
        add($"{g} is real only for values {relation} {bound.ToDouble().ToString("G6", System.Globalization.CultureInfo.InvariantCulture)}: "
            + $"{g} = {result} with {PeriodParameter} >= 0", result, "range of the argument");
        return result;
    }

    // g = r / x^2 with a number r != 0
    private static Rational? ReciprocalSquare(Expression g, string variable)
    {
        if (EquationSolver.AsFraction(g, variable) is not ({ } numerator, { } below)
            || PolynomialSolver.Coefficients(numerator.Simplify(), variable) is not { } n
            || PolynomialSolver.Coefficients(below.Expand().Simplify(), variable) is not { } d
            || n.Any(c => c.Key != 0 && !c.Value.Simplify().IsZero)
            || d.Any(c => c.Key != 2 && !c.Value.Simplify().IsZero)
            || n.GetValueOrDefault(0)?.Simplify() is not ConstantExpression { Value: { IsZero: false } top, IsApproximate: false }
            || d.GetValueOrDefault(2)?.Simplify() is not ConstantExpression { Value: { IsZero: false } lead, IsApproximate: false })
        {
            return null;
        }

        return top / lead;
    }

    private static Range? RangeOf(Expression g, string variable)
    {
        if (!g.GetVariables().Contains(variable))
        {
            return null;
        }

        if (ReciprocalSquare(g, variable) is { } quotient)
        {
            return quotient.IsNegative ? new(null, Rational.Zero, Strict: true) : new(Rational.Zero, null, Strict: true);
        }

        if (PolynomialSolver.Coefficients(g.Simplify(), variable) is { } symbolic
            && symbolic.Where(c => !c.Value.Simplify().IsZero).Select(c => c.Key).DefaultIfEmpty(0).Max() == 1)
        {
            return new(null, null);
        }

        if (RationalPolynomial(g, variable) is { } p)
        {
            int degree = p.Keys.Max();
            var lead = p[degree];
            var constant = p.GetValueOrDefault(0);
            if (degree % 2 != 0)
            {
                return new(null, null);
            }

            Rational extreme;
            if (degree == 2)
            {
                var b = p.GetValueOrDefault(1);
                extreme = constant - b * b / (4 * lead);
            }
            else if (p.Keys.All(d => d == 0 || d == degree))
            {
                extreme = constant;
            }
            else
            {
                return null;
            }

            return lead.IsNegative ? new(null, extreme) : new(extreme, null);
        }

        switch (g)
        {
            case FunctionExpression { FunctionName: KnownFunctions.Exp, Argument: var h } when IsLinear(h):
                return new(Rational.Zero, null, Strict: true);
            case PowerExpression { Base: var a, Exponent: var h } when !a.GetVariables().Contains(variable)
                    && TryNumber(a) is { } positive && positive > Rational.Zero && positive != Rational.One && IsLinear(h):
                return new(Rational.Zero, null, Strict: true);
            case FunctionExpression { FunctionName: KnownFunctions.Ln or "log" or KnownFunctions.Log10 or KnownFunctions.Log2, Argument: var h } when IsLinear(h):
                return new(null, null);
            case PowerExpression { Base: var h, Exponent: ConstantExpression { Value: var e } } when IsLinear(h) && e > Rational.Zero && !e.IsInteger:
                return e.Denominator.IsEven ? new(Rational.Zero, null) : null;
            case NegateExpression n:
                return Scale(RangeOf(n.Operand, variable), -Rational.One, Rational.Zero);
            case AddExpression { Right: ConstantExpression { Value: var c } } s:
                return Scale(RangeOf(s.Left, variable), Rational.One, c);
            case AddExpression { Left: ConstantExpression { Value: var c } } s:
                return Scale(RangeOf(s.Right, variable), Rational.One, c);
            case SubtractExpression { Right: ConstantExpression { Value: var c } } s:
                return Scale(RangeOf(s.Left, variable), Rational.One, -c);
            case SubtractExpression { Left: ConstantExpression { Value: var c } } s:
                return Scale(RangeOf(s.Right, variable), -Rational.One, c);
            case MultiplyExpression { Left: ConstantExpression { Value: { IsZero: false } c } } m:
                return Scale(RangeOf(m.Right, variable), c, Rational.Zero);
            case MultiplyExpression { Right: ConstantExpression { Value: { IsZero: false } c } } m:
                return Scale(RangeOf(m.Left, variable), c, Rational.Zero);
            case DivideExpression { Right: ConstantExpression { Value: { IsZero: false } c } } d:
                return Scale(RangeOf(d.Left, variable), Rational.One / c, Rational.Zero);
            default:
                return null;
        }

        bool IsLinear(Expression h) => RationalPolynomial(h, variable) is { } q && q.Keys.Max() == 1;

        // the range of factor * g + shift
        static Range? Scale(Range? r, Rational factor, Rational shift)
        {
            if (r is null)
            {
                return null;
            }

            Rational? lower = r.Lower * factor + shift, upper = r.Upper * factor + shift;
            return factor.IsNegative ? r with { Lower = upper, Upper = lower } : r with { Lower = lower, Upper = upper };
        }
    }
}
