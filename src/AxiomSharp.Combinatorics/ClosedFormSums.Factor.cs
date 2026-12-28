using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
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
        foreach (var candidate in factors)
        {
            // k + a + 2 rather than 2k + 2a + 4, so that shifts that differ by integers are recognised
            var lead = CoefficientOfIndex(ring, candidate, 1);
            var factor = lead.IsConstant ? candidate * (1 / lead.LeadingCoefficient) : candidate;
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

    // the factors of a squarefree polynomial in the index, or null: any degree up to 2, and up to MaxAffineDegree as long as
    // the further roots are affine in the parameters
    private static List<MPoly>? LinearFactors(MultivariatePolynomialRing<Rational> ring, MPoly p)
    {
        if (p.DegreeIn(0) == 1)
        {
            return [p];
        }

        if (p.DegreeIn(0) != 2)
        {
            if (p.DegreeIn(0) is < 1 or > MaxAffineDegree || AffineFactor(ring, p) is not { } factor
                || MultivariateGcd.DivideExact(p, factor) is not { } quotient || LinearFactors(ring, quotient) is not { } others)
            {
                return null;
            }

            others.Add(factor);
            return others;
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

    private const int MaxAffineDegree = 6;

    // A factor k - (c_0 + c_1 a_1 + ... + c_m a_m) with rational c_i, cleared of denominators, or null. The candidates come
    // from the rational roots at a base point and at its neighbours in every parameter; each is confirmed by exact division.
    private static MPoly? AffineFactor(MultivariatePolynomialRing<Rational> ring, MPoly p)
    {
        var parameters = ring.Variables.Count - 1;
        var point = new Rational[parameters + 1];
        for (int v = 1; v <= parameters; v++)
        {
            point[v] = 89 + 112 * v * v;
        }

        var bases = RationalRootsAt(p, point);
        var steps = new List<Rational>[parameters + 1];
        for (int v = 1; v <= parameters; v++)
        {
            point[v] += 1;
            steps[v] = RationalRootsAt(p, point);
            point[v] -= 1;
        }

        foreach (var root in bases)
        {
            IEnumerable<Rational[]> candidates = [new Rational[parameters + 1]];
            for (int v = 1; v <= parameters; v++)
            {
                int parameter = v;
                candidates = candidates.SelectMany(c => steps[parameter].Select(moved =>
                {
                    var next = (Rational[])c.Clone();
                    next[parameter] = moved - root;
                    return next;
                }));
            }

            foreach (var c in candidates)
            {
                c[0] = root;
                var denominator = System.Numerics.BigInteger.One;
                for (int v = 1; v <= parameters; v++)
                {
                    c[0] -= c[v] * point[v];
                }

                foreach (var x in c)
                {
                    denominator *= x.Denominator / System.Numerics.BigInteger.GreatestCommonDivisor(denominator, x.Denominator);
                }

                var scale = new Rational(denominator, System.Numerics.BigInteger.One);
                var linear = ring.Variable(0) * scale - ring.One * (c[0] * scale);
                for (int v = 1; v <= parameters; v++)
                {
                    linear -= ring.Variable(v) * (c[v] * scale);
                }

                if (MultivariateGcd.DivideExact(p, linear) is not null)
                {
                    return linear;
                }
            }
        }

        return null;
    }

    private static List<Rational> RationalRootsAt(MPoly p, Rational[] point)
    {
        var coefficients = new Rational[p.DegreeIn(0) + 1];
        Array.Fill(coefficients, Rational.Zero);
        foreach (var (monomial, coefficient) in p.Terms)
        {
            var term = coefficient;
            for (int v = 1; v < point.Length; v++)
            {
                for (int i = 0; i < monomial[v]; i++)
                {
                    term *= point[v];
                }
            }

            coefficients[monomial[0]] += term;
        }

        if (Array.FindLastIndex(coefficients, c => !c.IsZero) < 1)
        {
            return [];
        }

        return [.. PolynomialRoots.Factor(coefficients).Factors.Where(f => f.Factor.Degree == 1)
            .Select(f => -f.Factor.Coefficients[0] / f.Factor.Coefficients[1])];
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
