using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using MPoly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    // Writes denominators with parameters that are expanded, such as k^2 + 2 a k + a^2, as products of powers of factors
    // linear in k. A denominator that does not split this way stays as it is.
    private static Expression FactorDenominators(Expression e, string index) => e switch
    {
        AddExpression a => Rebuild(a, a.Left, a.Right, index, static (x, y) => x + y),
        SubtractExpression s => Rebuild(s, s.Left, s.Right, index, static (x, y) => x - y),
        MultiplyExpression m => Rebuild(m, m.Left, m.Right, index, static (x, y) => x * y),
        NegateExpression n when FactorDenominators(n.Operand, index) is var o => ReferenceEquals(o, n.Operand) ? n : -o,
        DivideExpression d => FactorDivision(d, index),
        _ => e,
    };

    private static Expression Rebuild(Expression whole, Expression left, Expression right, string index,
        Func<Expression, Expression, Expression> join)
    {
        var l = FactorDenominators(left, index);
        var r = FactorDenominators(right, index);
        return ReferenceEquals(l, left) && ReferenceEquals(r, right) ? whole : join(l, r);
    }

    private static Expression FactorDivision(DivideExpression d, string index)
    {
        var top = FactorDenominators(d.Left, index);
        var bottom = FactorProduct(d.Right, index);
        return ReferenceEquals(top, d.Left) && ReferenceEquals(bottom, d.Right) ? d : top / bottom;
    }

    private static Expression FactorProduct(Expression e, string index)
    {
        switch (e)
        {
            case MultiplyExpression m:
                return Rebuild(m, m.Left, m.Right, index, FactorProduct);

                static Expression Rebuild(Expression whole, Expression left, Expression right, string index,
                    Func<Expression, string, Expression> factor)
                {
                    var l = factor(left, index);
                    var r = factor(right, index);
                    return ReferenceEquals(l, left) && ReferenceEquals(r, right) ? whole : l * r;
                }

            case PowerExpression { Base: var b, Exponent: ConstantExpression { Value: { IsInteger: true } m } } when m > 0 && m <= MaxPoleOrder:
                var inner = FactorProduct(b, index);
                return ReferenceEquals(inner, b) ? e : Expression.Pow(inner, Expression.Constant(m));
            default:
                return FactorPolynomial(e, index) ?? e;
        }
    }

    private static Expression? FactorPolynomial(Expression e, string index)
    {
        var variables = e.GetVariables();
        if (!variables.Contains(index) || variables.Count is < 2 or > 5)
        {
            return null;
        }

        var ring = new MultivariatePolynomialRing([index, .. variables.Where(v => v != index).Order(StringComparer.Ordinal)]);
        if (MultivariateGcd.FromExpression(ring, e) is not { } p || p.DegreeIn(0) is < 2 or > MaxPoleOrder
            || MultivariateGcd.Gcd(p, DerivativeInIndex(ring, p)) is not { } repeated
            || MultivariateGcd.DivideExact(p, repeated) is not { } radical
            || Content(ring, radical) is not { } content
            || MultivariateGcd.DivideExact(radical, content) is not { } squareFree
            || LinearFactors(ring, squareFree) is not { } factors)
        {
            return null;
        }

        var k = Expression.Variable(index);
        Expression? product = null;
        var rest = p;
        foreach (var factor in factors)
        {
            int order = 0;
            while (rest.DegreeIn(0) > 0 && MultivariateGcd.DivideExact(rest, factor) is { } quotient)
            {
                rest = quotient;
                order++;
            }

            if (order == 0)
            {
                return null;
            }

            var slope = CoefficientOfIndex(ring, factor, 1);
            var offset = CoefficientOfIndex(ring, factor, 0);
            Expression linear = slope.IsConstant && slope.LeadingCoefficient == Rational.One ? k : slope.ToExpression() * k;
            linear = offset.IsZero ? linear : linear + offset.ToExpression();
            var power = order == 1 ? linear : Expression.Pow(linear, Expression.Constant(order));
            product = product is null ? power : product * power;
        }

        if (product is null || rest.DegreeIn(0) > 0)
        {
            return null;
        }

        return rest.IsConstant && rest.LeadingCoefficient == Rational.One ? product : rest.ToExpression() * product;
    }

    // the factors of a squarefree polynomial of degree 1 or 2 in the index, or null
    private static List<MPoly>? LinearFactors(MultivariatePolynomialRing<Rational> ring, MPoly p)
    {
        if (p.DegreeIn(0) == 1)
        {
            return [p];
        }

        if (p.DegreeIn(0) != 2)
        {
            return null;
        }

        var a = CoefficientOfIndex(ring, p, 2);
        var b = CoefficientOfIndex(ring, p, 1);
        var c = CoefficientOfIndex(ring, p, 0);
        if (SquareRoot(ring, b * b - ring.One * 4 * a * c) is not { } root)
        {
            return null;
        }

        var factors = new List<MPoly>(2);
        foreach (var numerator in (MPoly[])[b - root, b + root])
        {
            var linear = ring.One * 2 * a * ring.Variable(0) + numerator;
            if (Content(ring, linear) is not { } content || MultivariateGcd.DivideExact(linear, content) is not { } primitive)
            {
                return null;
            }

            factors.Add(primitive);
        }

        return factors;
    }

    // the square root of a polynomial that is a square, term by term from the leading one
    private static MPoly? SquareRoot(MultivariatePolynomialRing<Rational> ring, MPoly p)
    {
        if (p.IsZero)
        {
            return null;
        }

        var lead = p.LeadingMonomial;
        var leading = p.LeadingCoefficient;
        if (leading < 0 || RationalMath.Sqrt(leading, 40) is var scale && scale * scale != leading)
        {
            return null;
        }

        var half = ring.One * scale;
        for (int v = 0; v < ring.Variables.Count; v++)
        {
            if (lead[v] % 2 != 0)
            {
                return null;
            }

            half *= ring.Variable(v).Power(lead[v] / 2);
        }

        var root = half;
        for (int i = 0; i < 100; i++)
        {
            var rest = p - root * root;
            if (rest.IsZero)
            {
                return root;
            }

            var next = ring.One * (rest.LeadingCoefficient / (2 * scale));
            for (int v = 0; v < ring.Variables.Count; v++)
            {
                int exponent = rest.LeadingMonomial[v] - lead[v] / 2;
                if (exponent < 0)
                {
                    return null;
                }

                next *= ring.Variable(v).Power(exponent);
            }

            root += next;
        }

        return null;
    }

    private static MPoly DerivativeInIndex(MultivariatePolynomialRing<Rational> ring, MPoly p)
    {
        var result = ring.Zero;
        for (int d = 1; d <= p.DegreeIn(0); d++)
        {
            result += CoefficientOfIndex(ring, p, d) * d * ring.Variable(0).Power(d - 1);
        }

        return result;
    }

    // the gcd of the coefficients of the powers of the index
    private static MPoly? Content(MultivariatePolynomialRing<Rational> ring, MPoly p)
    {
        var content = ring.Zero;
        for (int d = 0; d <= p.DegreeIn(0); d++)
        {
            var coefficient = CoefficientOfIndex(ring, p, d);
            if (coefficient.IsZero)
            {
                continue;
            }

            if (content.IsZero)
            {
                content = coefficient;
            }
            else if (MultivariateGcd.Gcd(content, coefficient) is { } gcd)
            {
                content = gcd;
            }
            else
            {
                return null;
            }
        }

        return content.IsZero ? null : content;
    }

    private static MPoly CoefficientOfIndex(MultivariatePolynomialRing<Rational> ring, MPoly p, int degree)
    {
        var result = ring.Zero;
        foreach (var (monomial, coefficient) in p.Terms)
        {
            if (monomial[0] != degree)
            {
                continue;
            }

            var term = ring.One * coefficient;
            for (int v = 1; v < ring.Variables.Count; v++)
            {
                term *= ring.Variable(v).Power(monomial[v]);
            }

            result += term;
        }

        return result;
    }
}
