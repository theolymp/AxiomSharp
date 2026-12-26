using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using MultiPoly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class InfiniteProducts
{
    internal sealed partial class LetterProduct
    {
        // prod_{k=from}^{n} N(k)/D(k): solve gives the part without letters, conditions the expressions that must not be 0
        public ClosedProduct? Finite(VariableExpression n, Func<ProductTerm, ClosedProduct?> solve, List<Expression> conditions)
        {
            if (letters.ContainsKey(n.Name))
            {
                return null;
            }

            if (_n.IsZero)
            {
                return new(Expression.Constant(Rational.Zero), n, from, from);
            }

            var exponents = new Dictionary<MultiPoly, int>();
            Factors(_n, 1, exponents);
            Factors(_d, -1, exponents);

            var num = Polynomial.Of(_n.LeadingCoefficient / _d.LeadingCoefficient);
            var den = Polynomial.Of(Rational.One);
            var count = (n + (1 - from)).Simplify();
            var groups = new List<List<(MultiPoly Factor, int Shift, int Exponent)>>();
            foreach (var (factor, exponent) in exponents.Where(e => e.Value != 0))
            {
                int degree = factor.DegreeIn(0);
                if (degree == 0)
                {
                    Add(Expression.Pow(Typed(factor), (exponent * count).Simplify()), 1);
                }
                else if (factor.IsUnivariateIn(0))
                {
                    var p = Univariate(factor);
                    for (int j = 0; j < Math.Abs(exponent); j++)
                    {
                        (num, den) = exponent > 0 ? (num * p, den) : (num, den * p);
                    }
                }
                else if (groups.Find(g => Distance(g[0].Factor, factor) is not null) is { } group)
                {
                    group.Add((factor, Distance(group[0].Factor, factor)!.Value, exponent));
                }
                else
                {
                    groups.Add([(factor, 0, exponent)]);
                }
            }

            // a zero of the part without letters makes the product 0
            var numbers = solve(new ProductTerm(num, den, []).Reduced());
            if (numbers is null or { Value: ConstantExpression { Value.IsZero: true } })
            {
                return numbers;
            }

            foreach (var group in groups)
            {
                var (p, least, _) = group.MinBy(g => g.Shift);
                foreach (var (_, shift, e) in group)
                {
                    // prod p(k + d) = prod p(k) * prod_{j<d} p(n + 1 + j)/p(from + j)
                    for (int j = 0; j < shift - least; j++)
                    {
                        var start = Typed(At(p, from + j));
                        conditions.Add(start);
                        Add(Typed(Shift(p, 1 + j)).Substitute(ring.Variables[0], n).Simplify(), e);
                        Add(start.Simplify(), -e);
                    }
                }

                int total = group.Sum(g => g.Exponent);
                if (total != 0 && !Gammas(p, total, n, count, conditions))
                {
                    return null;
                }
            }

            return numbers with { Value = Value(numbers.Value) };
        }

        // the product of a (k - r) over the zeros r, as gamma quotients; false if the zeros are not known to be real
        private bool Gammas(MultiPoly p, int exponent, VariableExpression n, Expression count, List<Expression> conditions)
        {
            int degree = p.DegreeIn(0);
            var lead = Part(p, degree);
            List<Expression> zeros;
            if (degree == 1)
            {
                zeros = [Quotient(-Part(p, 0), lead)];
            }
            else if (degree == 2 && HalfDistance(p) is (var size, 1))
            {
                var centre = Quotient(-Part(p, 1), lead * 2);
                zeros = [(centre - size).Simplify(), (centre + size).Simplify()];
            }
            else
            {
                return false;
            }

            if (Ratio(lead, ring.One) != Rational.One)
            {
                Add(Expression.Pow(Typed(lead), (exponent * count).Simplify()), 1);
                conditions.Add(Typed(lead));
            }

            foreach (var zero in zeros)
            {
                var start = Expression.Function("gamma", (from - zero).Simplify());
                Add(Expression.Function("gamma", (n + 1 - zero).Simplify()), exponent);
                Add(start, -exponent);
                conditions.Add(1 / start);
            }

            return true;
        }

        // the integer s with q(k) = p(k + s), or null
        private int? Distance(MultiPoly p, MultiPoly q)
        {
            int degree = p.DegreeIn(0);
            if (degree != q.DegreeIn(0) || !Part(p, degree).Equals(Part(q, degree))
                || Ratio(Part(q, degree - 1) - Part(p, degree - 1), Part(p, degree) * degree) is not { IsInteger: true } s
                || Rational.Abs(s) > MaxLetterShift)
            {
                return null;
            }

            return Shift(p, (int)s.Numerator).Equals(q) ? (int)s.Numerator : null;
        }

        private MultiPoly Shift(MultiPoly p, int s) => Compose(p, ring.Variable(ring.Variables[0]) + ring.Constant(s));

        private MultiPoly At(MultiPoly p, int k) => Compose(p, ring.Constant(k));

        private MultiPoly Compose(MultiPoly p, MultiPoly k)
        {
            int degree = p.DegreeIn(0);
            var value = Part(p, degree);
            for (int j = degree - 1; j >= 0; j--)
            {
                value = value * k + Part(p, j);
            }

            return value;
        }
    }
}
