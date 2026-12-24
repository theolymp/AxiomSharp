using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

// a factor of a product: Num(k)/Den(k) * prod Base^Exponent(k), with every Base free of k
internal sealed record ProductTerm(Poly Num, Poly Den, IReadOnlyList<(Expression Base, Poly Exponent)> Powers)
{
    private const int MaxDegree = 200;

    private static Poly One => Polynomial.Of(Rational.One);

    // null: not of this form; ArgumentException: division by zero at an integer k >= from
    internal static ProductTerm? Read(Expression e, string index, int from)
    {
        if (e is ConstantExpression c)
        {
            return new(Polynomial.Of(c.Value), One, []);
        }

        if (!Depends(e, index))
        {
            // numbers written as expressions, like 1/2, belong to the rational part
            return e.Simplify() is ConstantExpression number
                ? new(Polynomial.Of(number.Value), One, [])
                : new(One, One, [(e, One)]);
        }

        ProductTerm? Sub(Expression x) => Read(x, index, from);
        switch (e)
        {
            case VariableExpression:
                return new(Polynomial.X, One, []);
            case NegateExpression negate:
                return Sub(negate.Operand) is { } o ? o with { Num = -o.Num } : null;
            case AddExpression add:
                return Sub(add.Left) is { } a && Sub(add.Right) is { } b ? Add(a, b) : null;
            case SubtractExpression subtract:
                return Sub(subtract.Left) is { } s && Sub(subtract.Right) is { } t ? Add(s, t with { Num = -t.Num }) : null;
            case MultiplyExpression multiply:
                return Sub(multiply.Left) is { } m && Sub(multiply.Right) is { } n ? Times(m, n) : null;
            case DivideExpression divide:
                return Sub(divide.Left) is { } p && Sub(divide.Right) is { } q ? Times(p, q.Invert(index, from)) : null;
            case PowerExpression power:
                return ReadPower(power, index, from);
            default:
                return null;
        }
    }

    private static bool Depends(Expression e, string index) => e.GetVariables().Contains(index);

    private static ProductTerm? Add(ProductTerm a, ProductTerm b)
    {
        if (a.Powers.Count > 0 || b.Powers.Count > 0)
        {
            return null;
        }

        var sum = a.Den == b.Den ? new ProductTerm(a.Num + b.Num, a.Den, [])
            : new ProductTerm(a.Num * b.Den + b.Num * a.Den, a.Den * b.Den, []);
        return sum.Num.Degree > MaxDegree || sum.Den.Degree > MaxDegree ? null : sum;
    }

    private static ProductTerm? Times(ProductTerm a, ProductTerm b)
    {
        var num = a.Num * b.Num;
        var den = a.Den * b.Den;
        if (num.Degree > MaxDegree || den.Degree > MaxDegree)
        {
            return null;
        }

        var powers = a.Powers.ToList();
        foreach (var (q, exponent) in b.Powers)
        {
            int i = powers.FindIndex(x => Equals(x.Base, q));
            if (i < 0)
            {
                powers.Add((q, exponent));
            }
            else
            {
                powers[i] = (q, powers[i].Exponent + exponent);
            }
        }

        return new(num, den, powers);
    }

    private ProductTerm Invert(string index, int from)
    {
        if (Num.IsZero || Powers.Any(p => p.Base.Simplify() is ConstantExpression { Value.IsZero: true }))
        {
            throw new ArgumentException("The factor divides by zero");
        }

        var poles = Num.RationalRoots().Where(r => r.IsInteger && r >= from).ToList();
        if (poles.Count > 0)
        {
            throw new ArgumentException($"The factor has a pole at {index} = {poles.Min()}, inside the range of the product");
        }

        return new(Den, Num, [.. Powers.Select(p => (p.Base, -p.Exponent))]);
    }

    private static ProductTerm? ReadPower(PowerExpression power, string index, int from)
    {
        if (!Depends(power.Exponent, index))
        {
            if (power.Exponent.Simplify() is not ConstantExpression { Value: { IsInteger: true } m }
                || Rational.Abs(m) > MaxDegree || Read(power.Base, index, from) is not { } b)
            {
                return null;
            }

            if (m < 0)
            {
                b = b.Invert(index, from);
            }

            ProductTerm? result = new(One, One, []);
            for (int i = 0; i < (int)BigInteger.Abs(m.Numerator) && result is not null; i++)
            {
                result = Times(result, b);
            }

            return result;
        }

        // constant^polynomial
        if (Depends(power.Base, index) || Read(power.Exponent, index, from) is not { Powers.Count: 0, Den.Degree: 0 } x
            || x.Num.Degree > 20)
        {
            return null;
        }

        var exponent = x.Num.Scale(Rational.One / x.Den[0]);
        // integer values at deg + 1 consecutive integers make every value an integer
        for (int i = 0; i <= Math.Max(exponent.Degree, 0); i++)
        {
            if (!exponent.Evaluate(from + i).IsInteger)
            {
                return null;
            }
        }

        var q = power.Base.Simplify();
        return q is ConstantExpression { Value.IsZero: true } ? null : new(One, One, [(q, exponent)]);
    }

    // gcd and root search would only clutter the worked solution
    internal ProductTerm Reduced()
    {
        using (Steps.Suppress())
        {
            var g = PolyMath.Gcd(Num, Den);
            var num = Num / g;
            var den = Den / g;
            var lead = Rational.One / den.LeadingCoefficient;
            return this with { Num = num.Scale(lead), Den = den.Scale(lead) };
        }
    }
}
