namespace AxiomSharp.Physics;

// a finite sum of rational multiples of powers of pi; pi is transcendental, so it is zero only if all coefficients are
internal sealed class PiNumber
{
    private readonly ImmutableSortedDictionary<int, Rational> _terms;

    private PiNumber(ImmutableSortedDictionary<int, Rational> terms) => _terms = terms;

    public static PiNumber Zero { get; } = new(ImmutableSortedDictionary<int, Rational>.Empty);

    public static PiNumber Of(Rational value, int power = 0) =>
        value.IsZero ? Zero : new(ImmutableSortedDictionary<int, Rational>.Empty.Add(power, value));

    public bool IsZero => _terms.Count == 0;

    public static PiNumber operator +(PiNumber a, PiNumber b)
    {
        var sum = a._terms;
        foreach (var (power, value) in b._terms)
        {
            var total = sum.GetValueOrDefault(power) + value;
            sum = total.IsZero ? sum.Remove(power) : sum.SetItem(power, total);
        }

        return new(sum);
    }

    public static PiNumber operator -(PiNumber a) => a * Of(-1);

    public static PiNumber operator -(PiNumber a, PiNumber b) => a + (-b);

    public static PiNumber operator *(PiNumber a, PiNumber b)
    {
        var result = Zero;
        foreach (var (p, x) in a._terms)
        {
            foreach (var (q, y) in b._terms)
            {
                result += Of(x * y, p + q);
            }
        }

        return result;
    }

    // the sign of a sum that is not zero: refine until the value stands clear of the rounding error
    public int Sign
    {
        get
        {
            if (IsZero)
            {
                return 0;
            }

            if (_terms.Values.All(v => !v.IsNegative))
            {
                return 1;
            }

            if (_terms.Values.All(v => v.IsNegative))
            {
                return -1;
            }

            for (var digits = 30; ; digits *= 2)
            {
                var value = ToExpression().Evaluate(digits);
                if (Rational.Abs(value) > new Rational(1, BigInteger.Pow(10, digits / 2)))
                {
                    return value.IsNegative ? -1 : 1;
                }
            }
        }
    }

    public Expression ToExpression()
    {
        Expression? sum = null;
        foreach (var (power, value) in _terms)
        {
            Expression term = Expression.Constant(value);
            if (power != 0)
            {
                Expression pi = Expression.Pi;
                var factor = Math.Abs(power) == 1 ? pi : Expression.Pow(pi, Expression.Constant(new Rational(Math.Abs(power))));
                term = power > 0 ? (value.IsOne ? factor : term * factor) : term / factor;
            }

            sum = sum is null ? term : sum + term;
        }

        return sum?.Simplify() ?? Expression.Constant(Rational.Zero);
    }

    // c pi^k built by +, -, *, / (by one term) and integer powers; null for anything else
    public static PiNumber? TryRead(Expression e)
    {
        switch (e)
        {
            case ConstantExpression { IsApproximate: false } c:
                return Of(c.Value);
            case FunctionExpression { FunctionName: "pi" }:
                return Of(Rational.One, 1);
            case NegateExpression n:
                return TryRead(n.Operand) is { } x ? -x : null;
            case AddExpression a:
                return TryRead(a.Left) is { } al && TryRead(a.Right) is { } ar ? al + ar : null;
            case SubtractExpression s:
                return TryRead(s.Left) is { } sl && TryRead(s.Right) is { } sr ? sl - sr : null;
            case MultiplyExpression m:
                return TryRead(m.Left) is { } ml && TryRead(m.Right) is { } mr ? ml * mr : null;
            case DivideExpression d:
                if (TryRead(d.Left) is not { } top || TryRead(d.Right) is not { _terms.Count: 1 } bottom)
                {
                    return null;
                }

                var (power, value) = bottom._terms.First();
                return top * Of(Rational.One / value, -power);
            case PowerExpression { Base: var b, Exponent: ConstantExpression { Value: var k } }
                when k.Denominator.IsOne && k.Numerator >= -8 && k.Numerator <= 8 && TryRead(b) is { } root:
                var times = (int)k.Numerator;
                if (times < 0)
                {
                    if (root._terms.Count != 1)
                    {
                        return null;
                    }

                    var (degree, coefficient) = root._terms.First();
                    root = Of(Rational.One / coefficient, -degree);
                }

                var product = Of(Rational.One);
                for (var i = 0; i < Math.Abs(times); i++)
                {
                    product *= root;
                }

                return product;
            default:
                return null;
        }
    }
}
