using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Combinatorics;

public static partial class InfiniteProducts
{
    private const int MaxFamilyFrom = 1000;
    private const int MaxFamilyExponent = 1_000_000;

    // c * atom^Power, atom = cos/cosh/sin/... (argument) or x^(t * b^k)
    private sealed record Term(Rational Coefficient, Expression? Atom, int Power);

    private static InfiniteProduct? Telescoping(Expression f, string k, int from)
    {
        var terms = new List<Term>();
        if (!Uses(f, k) || !Collect(f, Rational.One, terms, k) || Math.Abs(from) > MaxFamilyFrom)
        {
            return null;
        }

        var constant = terms.Where(t => t.Atom is null).Aggregate(Rational.Zero, (s, t) => s + t.Coefficient);
        var others = terms.Where(t => t.Atom is not null).ToList();
        if (others.Count == 0)
        {
            return null;
        }

        var result = others is [{ Atom: FunctionExpression g } single] && Uses(g.Argument, k)
            ? Trigonometric(g, single.Coefficient, single.Power, constant, k, from)
            : Dyadic(others, constant, k, from);
        if (result is not null)
        {
            Steps.Add($"{result.Behaviour}: a telescoping family, partial products of {f}");
        }

        return result;
    }

    private static bool Uses(Expression e, string k)
        => e is VariableExpression v ? v.Name == k : e.GetChildren().Any(c => Uses(c, k));

    private static bool HasLetters(Expression e) => e is VariableExpression || e.GetChildren().Any(HasLetters);

    private static bool Collect(Expression e, Rational factor, List<Term> terms, string k)
    {
        switch (e)
        {
            case ConstantExpression c:
                terms.Add(new(factor * c.Value, null, 0));
                return true;
            case AddExpression a:
                return Collect(a.Left, factor, terms, k) && Collect(a.Right, factor, terms, k);
            case SubtractExpression s:
                return Collect(s.Left, factor, terms, k) && Collect(s.Right, -factor, terms, k);
            case NegateExpression n:
                return Collect(n.Operand, -factor, terms, k);
            case MultiplyExpression { Left: ConstantExpression c } m:
                return Collect(m.Right, factor * c.Value, terms, k);
            case MultiplyExpression { Right: ConstantExpression c } m:
                return Collect(m.Left, factor * c.Value, terms, k);
            case DivideExpression { Right: ConstantExpression c } d when !c.Value.IsZero:
                return Collect(d.Left, factor / c.Value, terms, k);
            default:
                var (atom, power) = e is PowerExpression { Exponent: ConstantExpression n2 } p && n2.Value.IsInteger && n2.Value > 0 && n2.Value <= 1000
                    ? (p.Base, (int)n2.Value.Numerator)
                    : (e, 1);
                terms.Add(new(factor, atom, power));
                return Uses(e, k);
        }
    }

    // e = coefficient * ratio^k with a coefficient free of k and a positive rational ratio
    private static (Expression Coefficient, Rational Ratio)? Geometric(Expression e, string k)
    {
        if (!Uses(e, k))
        {
            return (e, Rational.One);
        }

        switch (e)
        {
            case NegateExpression n:
                return Geometric(n.Operand, k) is var (nc, nr) ? (-nc, nr) : null;
            case MultiplyExpression m:
                return Geometric(m.Left, k) is var (lc, lr) && Geometric(m.Right, k) is var (rc, rr) ? (Times(lc, rc), lr * rr) : null;
            case DivideExpression d:
                return Geometric(d.Left, k) is var (tc, tr) && Geometric(d.Right, k) is var (bc, br) ? (Over(tc, bc), tr / br) : null;
            case PowerExpression { Base: ConstantExpression b } p when b.Value > 0:
                if (Linear(p.Exponent, k) is not var (slope, shift) || !slope.IsInteger || !shift.IsInteger
                    || Rational.Abs(slope) > 20 || Rational.Abs(shift) > 1000)
                {
                    return null;
                }

                return (Expression.Constant(Rational.Pow(b.Value, (int)shift.Numerator)), Rational.Pow(b.Value, (int)slope.Numerator));
            default:
                return null;
        }
    }

    private static (Rational Slope, Rational Shift)? Linear(Expression e, string k) => e switch
    {
        ConstantExpression c => (Rational.Zero, c.Value),
        VariableExpression v when v.Name == k => (Rational.One, Rational.Zero),
        NegateExpression n => Linear(n.Operand, k) is var (s, t) ? (-s, -t) : null,
        AddExpression a => Linear(a.Left, k) is var (s, t) && Linear(a.Right, k) is var (u, v) ? (s + u, t + v) : null,
        SubtractExpression a => Linear(a.Left, k) is var (s, t) && Linear(a.Right, k) is var (u, v) ? (s - u, t - v) : null,
        MultiplyExpression { Left: ConstantExpression c } m => Linear(m.Right, k) is var (s, t) ? (c.Value * s, c.Value * t) : null,
        MultiplyExpression { Right: ConstantExpression c } m => Linear(m.Left, k) is var (s, t) ? (c.Value * s, c.Value * t) : null,
        _ => null,
    };

    private static Expression Times(Expression a, Expression b) => (a, b) switch
    {
        (ConstantExpression x, ConstantExpression y) => Expression.Constant(x.Value * y.Value),
        (ConstantExpression { Value: var x }, _) when x == Rational.One => b,
        (_, ConstantExpression { Value: var y }) when y == Rational.One => a,
        (ConstantExpression { Value: var x }, MultiplyExpression { Left: ConstantExpression { Value: var y } } m) => Times(Expression.Constant(x * y), m.Right),
        _ => a * b,
    };

    private static Expression Over(Expression a, Expression b) => (a, b) switch
    {
        (ConstantExpression x, ConstantExpression y) when !y.Value.IsZero => Expression.Constant(x.Value / y.Value),
        (_, ConstantExpression y) when !y.Value.IsZero => Times(Expression.Constant(Rational.One / y.Value), a),
        _ => a / b,
    };

    // q with e = q * pi
    private static Rational? PiMultiple(Expression e) => e switch
    {
        FunctionExpression { FunctionName: "pi" } => Rational.One,
        NegateExpression n => -PiMultiple(n.Operand),
        MultiplyExpression { Left: ConstantExpression c } m => c.Value * PiMultiple(m.Right),
        MultiplyExpression { Right: ConstantExpression c } m => c.Value * PiMultiple(m.Left),
        DivideExpression { Right: ConstantExpression c } d when !c.Value.IsZero => PiMultiple(d.Left) / c.Value,
        _ => null,
    };

    private static InfiniteProduct? Trigonometric(FunctionExpression g, Rational coefficient, int power, Rational constant,
        string k, int from)
    {
        if (Geometric(g.Argument, k) is not var (a, ratio))
        {
            return null;
        }

        var third = new Rational(4, 3);
        var (name, p, c0, c1, r) = (g.FunctionName, power, constant, coefficient, ratio);
        var half = new Rational(1, 2);
        bool plain = name is "cos" or "cosh" && p == 1 && c0.IsZero && c1 == Rational.One && r == half;
        bool shifted = name is "cos" or "cosh" && p == 1 && c0 == -1 && c1 == 2 && r == half;
        bool triple = p == 2 && c0 == Rational.One && r == new Rational(1, 3) && (name == "sin" && c1 == -third || name == "sinh" && c1 == third);
        bool tangent = p == 2 && c0 == Rational.One && r == half && (name == "tan" && c1 == -1 || name == "tanh" && c1 == Rational.One);
        if (!plain && !shifted && !triple && !tangent)
        {
            return null;
        }

        var theta = Times(Expression.Constant(Rational.Pow(ratio, from)), a);
        var zero = theta is ConstantExpression { Value.IsZero: true };
        if (zero)
        {
            return new InfiniteProduct(ProductBehaviour.Converges, Expression.Constant(Rational.One));
        }

        // constants other than rationals and multiples of pi could be a disguised zero or hit a zero or pole
        bool letters = HasLetters(theta);
        var pi = letters ? null : PiMultiple(theta);
        if (!letters && theta is not ConstantExpression && (pi is null || name == "tan"))
        {
            return null;
        }

        if (pi is { } q)
        {
            if (q.IsZero)
            {
                return new InfiniteProduct(ProductBehaviour.Converges, Expression.Constant(Rational.One));
            }

            // zero factors: cos at odd multiples of pi/2, the others at pi/3 modulo pi
            var zeroFactor = name switch
            {
                "cos" when plain => (2 * q).IsInteger,
                "cos" => (3 * q).IsInteger && OddPartPrimeToThree(3 * q),
                "sin" => (3 * q).IsInteger,
                _ => false,
            };
            if (zeroFactor)
            {
                return new InfiniteProduct(ProductBehaviour.ZeroFactor, Expression.Constant(Rational.Zero));
            }
        }

        var argument = Times(Expression.Constant(triple ? 3 : 2), theta);
        var two = Expression.Constant(new Rational(2));
        var hyperbolic = name.EndsWith('h');
        Expression value;
        if (shifted)
        {
            value = (two * Expression.Function(name, argument) + Expression.Constant(Rational.One)) / Expression.Constant(new Rational(3));
        }
        else if (tangent)
        {
            value = argument / Expression.Function(name, argument);
        }
        else
        {
            value = Expression.Function(hyperbolic ? "sinh" : "sin", argument) / argument;
        }

        var product = new InfiniteProduct(ProductBehaviour.Converges, value);
        if (!letters)
        {
            return product;
        }

        // A factor is zero exactly where the value is (for tan: at theta = +-pi/4 within the bounds), so excluding these
        // points keeps the limit non-zero.
        var zeroValue = Expression.Constant(Rational.Zero);
        var requirements = new List<Requirement>();
        if (shifted)
        {
            if (!hyperbolic)
            {
                var numerator = two * Expression.Cos(argument) + Expression.Constant(Rational.One);
                requirements.Add(new(numerator.NotEqualTo(zeroValue), "no factor is zero"));
            }
        }
        else
        {
            requirements.Add(new(argument.NotEqualTo(zeroValue), "the formula divides by it"));
        }

        if (name is "cos" or "sin" && !shifted)
        {
            requirements.Add(new(Expression.Sin(argument).NotEqualTo(zeroValue), "no factor is zero"));
        }

        if (name == "tan")
        {
            var bound = Expression.Pi / two;
            requirements.Add(new(theta < bound, "no factor has a pole"));
            requirements.Add(new(theta > -bound, "no factor has a pole"));
            requirements.Add(new(Expression.Cos(argument).NotEqualTo(zeroValue), "no factor is zero"));
        }

        return product with { Requirements = [.. requirements] };
    }

    // 3q = 2^j u with u = +-1 mod 6 (the zeros of 2 cos - 1 at q / 2^j = +-1/3 modulo 2)
    private static bool OddPartPrimeToThree(Rational value)
    {
        var n = System.Numerics.BigInteger.Abs(value.Numerator);
        while (!n.IsZero && n.IsEven)
        {
            n /= 2;
        }

        return !n.IsZero && n % 3 != 0;
    }

    private static InfiniteProduct? Dyadic(List<Term> others, Rational constant, string k, int from)
    {
        if (constant != Rational.One || from < 0)
        {
            return null;
        }

        Expression? x = null;
        int ratio = 0;
        var exponents = new SortedDictionary<int, Rational>();
        foreach (var term in others)
        {
            if (term.Atom is not PowerExpression power || Uses(power.Base, k) || Geometric(power.Exponent, k) is not var (t, b)
                || t is not ConstantExpression { Value: var multiple } || !multiple.IsInteger || multiple <= 0 || multiple > 1000
                || !b.IsInteger || b < 2 || b > 1000
                || x is not null && (!x.Equals(power.Base) || ratio != (int)b.Numerator))
            {
                return null;
            }

            (x, ratio) = (power.Base, (int)b.Numerator);
            var e = (int)multiple.Numerator * term.Power;
            exponents[e] = exponents.GetValueOrDefault(e) + term.Coefficient;
        }

        if (x is null || exponents.Count == 0 || exponents.Keys.Max() != exponents.Count)
        {
            return null;
        }

        bool all = exponents.Values.All(c => c == Rational.One) && exponents.Count == ratio - 1;
        bool alternating = ratio == 2 && exponents.Count == 2 && exponents[1] == -1 && exponents[2] == Rational.One;
        if (!all && !alternating)
        {
            return null;
        }

        var first = System.Numerics.BigInteger.Pow(ratio, Math.Min(from, 40));
        if (first > MaxFamilyExponent)
        {
            return null;
        }

        var one = Expression.Constant(Rational.One);
        if (x is ConstantExpression { Value: var v })
        {
            if (Rational.Abs(v) > 1)
            {
                return new InfiniteProduct(ProductBehaviour.DivergesToInfinity, null);
            }

            if (Rational.Abs(v) == 1)
            {
                // y_k is 1, or -1 (only for k = 0 if b is even, for all k if b is odd)
                if (v == Rational.One)
                {
                    return alternating
                        ? new InfiniteProduct(ProductBehaviour.Converges, one)
                        : new InfiniteProduct(ProductBehaviour.DivergesToInfinity, null);
                }

                if (alternating)
                {
                    return new InfiniteProduct(ProductBehaviour.Converges, Expression.Constant(from == 0 ? 3 : 1));
                }

                if (ratio % 2 == 1)
                {
                    return new InfiniteProduct(ProductBehaviour.Converges, one);
                }

                return from == 0
                    ? new InfiniteProduct(ProductBehaviour.ZeroFactor, Expression.Constant(Rational.Zero))
                    : new InfiniteProduct(ProductBehaviour.DivergesToInfinity, null);
            }
        }
        else if (!HasLetters(x))
        {
            return null;
        }

        var y = first.IsOne ? x
            : x is ConstantExpression c && first <= 10_000 ? Expression.Constant(Rational.Pow(c.Value, (int)first))
            : Expression.Pow(x, Expression.Constant(new Rational(first)));
        var value = alternating
            ? one / (one + y + Expression.Pow(y, Expression.Constant(new Rational(2))))
            : one / (one - y);
        var product = new InfiniteProduct(ProductBehaviour.Converges, value);
        if (x is ConstantExpression)
        {
            return product;
        }

        return product with
        {
            Requirements =
            [
                new Requirement(x < one, "convergence"),
                new Requirement(x > -one, "convergence"),
            ],
        };
    }
}
