using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using MultiPoly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class InfiniteProducts
{
    private const int MaxLetters = 4;
    private const int MaxLetterShift = 400;
    private const int MaxLetterPower = 16;
    private const int MaxSquare = 30;

    private static InfiniteProduct? WithLetters(Expression f, VariableExpression k, int from)
    {
        InfiniteProduct? result;
        using (Steps.Suppress())
        {
            result = LetterProduct.Create(f, k, from)?.Evaluate();
        }

        return result is null ? null : Result(result.Behaviour, result.Value, result.Behaviour == ProductBehaviour.ZeroFactor
            ? "a factor is 0" : "R(k) = 1 + O(1/k^2) for all values of the letters", f) with
        { Requirements = result.Requirements };
    }

    // R = N/D in Q[k, letters]; the variable k has the index 0
    internal sealed partial class LetterProduct(MultivariatePolynomialRing<Rational> ring, Dictionary<string, VariableExpression> letters, int from)
    {
        private MultiPoly _n = ring.One;
        private MultiPoly _d = ring.One;

        // the value: every entry is a factor with its exponent
        private readonly List<(Expression Value, int Exponent)> _parts = [];

        public static LetterProduct? Create(Expression f, VariableExpression k, int from)
        {
            var letters = new Dictionary<string, VariableExpression>();
            Collect(f, k.Name, letters);
            if (letters.Count is 0 or > MaxLetters)
            {
                return null;
            }

            var ring = new MultivariatePolynomialRing([k.Name, .. letters.Keys.Order(StringComparer.Ordinal)]);
            var product = new LetterProduct(ring, letters, from);
            if (product.Read(f) is not (var n, var d))
            {
                return null;
            }

            (product._n, product._d) = (n, d);
            return product;
        }

        private static void Collect(Expression e, string k, Dictionary<string, VariableExpression> letters)
        {
            if (e is VariableExpression v && v.Name != k)
            {
                letters.TryAdd(v.Name, v);
            }

            foreach (var child in e.GetChildren())
            {
                Collect(child, k, letters);
            }
        }

        private (MultiPoly N, MultiPoly D)? Read(Expression e)
        {
            switch (e)
            {
                case ConstantExpression c: return (ring.Constant(c.Value), ring.One);
                case VariableExpression v: return (ring.Variable(v.Name), ring.One);
                case NegateExpression n: return Read(n.Operand) is (var on, var od) ? (-on, od) : null;
                case AddExpression a: return Sum(a.Left, a.Right, 1);
                case SubtractExpression s: return Sum(s.Left, s.Right, -1);
                case MultiplyExpression m when Read(m.Left) is (var ln, var ld) && Read(m.Right) is (var rn, var rd):
                    return (ln * rn, ld * rd);
                case DivideExpression d when Read(d.Left) is (var ln, var ld) && Read(d.Right) is (var rn, var rd) && !rn.IsZero:
                    return (ln * rd, ld * rn);
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } p } } power
                    when Rational.Abs(p) <= MaxLetterPower && Read(power.Base) is (var bn, var bd) && (!p.IsNegative || !bn.IsZero):
                    int exponent = (int)Rational.Abs(p).Numerator;
                    var (top, bottom) = (bn.Power(exponent), bd.Power(exponent));
                    return p.IsNegative ? (bottom, top) : (top, bottom);
                default: return null;
            }

            (MultiPoly, MultiPoly)? Sum(Expression left, Expression right, int sign) =>
                Read(left) is (var ln, var ld) && Read(right) is (var rn, var rd)
                    ? ld.Equals(rd) ? (ln + rn * sign, ld) : (ln * rd + rn * ld * sign, ld * rd)
                    : null;
        }

        private readonly List<Requirement> _requirements = [];

        private bool _stateRequirements;

        public InfiniteProduct? Evaluate()
        {
            _stateRequirements = true;
            if (_n.IsZero)
            {
                return new(ProductBehaviour.ZeroFactor, Expression.Constant(Rational.Zero));
            }

            // R(k) = 1 + O(1/k^2) for all values: the same degree, leading and next coefficient
            int degree = _n.DegreeIn(0);
            if (degree != _d.DegreeIn(0) || !Part(_n, degree).Equals(Part(_d, degree))
                || (degree > 0 && !Part(_n, degree - 1).Equals(Part(_d, degree - 1))))
            {
                return null;
            }

            var exponents = new Dictionary<MultiPoly, int>();
            Factors(_n, 1, exponents);
            Factors(_d, -1, exponents);

            // factors in k alone have rational coefficients and go to the evaluation without letters
            var (num, den) = (Polynomial.Of(Rational.One), Polynomial.Of(Rational.One));
            var linear = new List<(MultiPoly Factor, int Exponent)>();
            foreach (var (factor, exponent) in exponents.Where(e => e.Value != 0 && e.Key.DegreeIn(0) > 0))
            {
                int deg = factor.DegreeIn(0);
                if (factor.IsUnivariateIn(0))
                {
                    var p = Univariate(factor);
                    if (exponent > 0 && deg == 1 && -p[0] / p[1] is { IsInteger: true } zero && zero >= from)
                    {
                        return new(ProductBehaviour.ZeroFactor, Expression.Constant(Rational.Zero));
                    }

                    for (int j = 0; j < Math.Abs(exponent); j++)
                    {
                        (num, den) = exponent > 0 ? (num * p, den) : (num, den * p);
                    }
                }
                else if (deg == 1)
                {
                    linear.Add((factor, exponent));
                }
                else if (deg != 2 || !Quadratic(factor, exponent))
                {
                    return new(ProductBehaviour.Converges, null);
                }
            }

            Telescope(linear);
            Reflect(linear);
            foreach (var (factor, exponent) in linear.Where(l => l.Exponent != 0))
            {
                _parts.Add((Expression.Function("gamma", Argument(factor)), -exponent));
            }

            var numbers = num.Degree == 0 && den.Degree == 0 ? Expression.Constant(Rational.One) : GammaQuotient(num, den, from);
            return new(ProductBehaviour.Converges, numbers is null ? null : Value(numbers)) { Requirements = [.. _requirements.Distinct()] };
        }

        private void Factors(MultiPoly p, int sign, Dictionary<MultiPoly, int> exponents)
        {
            foreach (var f in MultivariatePolynomials.Factor(p).Factors)
            {
                // the same factor of N and D has to look the same
                var monic = f.Factor * (Rational.One / f.Factor.LeadingCoefficient);
                if (sign < 0 && monic.DegreeIn(0) == 1 && monic.IsUnivariateIn(0)
                    && -Number(Part(monic, 0)) / Number(Part(monic, 1)) is { IsInteger: true } pole && pole >= from)
                {
                    throw new ArgumentException($"The factor has a pole at {ring.Variables[0]} = {pole}.", nameof(p));
                }

                exponents[monic] = exponents.GetValueOrDefault(monic) + sign * f.Multiplicity;
            }
        }

        // a factor in k alone, monic
        private Poly Univariate(MultiPoly factor)
        {
            var p = Polynomial.Of([.. Enumerable.Range(0, factor.DegreeIn(0) + 1).Select(j => Number(Part(factor, j)))]);
            return p.Scale(Rational.One / p.LeadingCoefficient);
        }

        private static Rational Number(MultiPoly p) => p.IsZero ? Rational.Zero : p.LeadingCoefficient;

        // the coefficient of k^j
        private MultiPoly Part(MultiPoly p, int j) => ring.Create(p.Terms.Where(t => t.Monomial[0] == j)
            .Select(t => (new Monomial([0, .. t.Monomial.Exponents.Skip(1)]), t.Coefficient)));

        private Expression Typed(MultiPoly p) =>
            letters.Values.Aggregate(p.ToExpression(), (e, letter) => e.Substitute(letter.Name, letter));

        private Expression Quotient(MultiPoly n, MultiPoly d) =>
            Ratio(n, d) is { } c ? Expression.Constant(c) : (Typed(n) / Typed(d)).Simplify();

        // the value is even in s, so the signs of n and d are free
        private Expression Size(MultiPoly n, MultiPoly d) =>
            Quotient(Number(n).IsNegative ? -n : n, Number(d).IsNegative ? -d : d);

        // n/d if it is a number
        private static Rational? Ratio(MultiPoly n, MultiPoly d)
        {
            if (n.IsZero)
            {
                return Rational.Zero;
            }

            var c = n.LeadingCoefficient / d.LeadingCoefficient;
            return n.Equals(d * c) ? c : null;
        }

        // m - r for the root r = -b/a of a k + b
        private Expression Argument(MultiPoly factor)
        {
            var (a, b) = (Part(factor, 1), Part(factor, 0));
            return Quotient(a * from + b, a);
        }

        // zeros and poles with an integer distance: Gamma(y) / Gamma(y - d) is a product of |d| factors
        private void Telescope(List<(MultiPoly Factor, int Exponent)> linear)
        {
            for (int i = 0; i < linear.Count; i++)
            {
                for (int j = 0; j < linear.Count && linear[i].Exponent > 0; j++)
                {
                    if (linear[j].Exponent >= 0)
                    {
                        continue;
                    }

                    var (a, b) = (Part(linear[i].Factor, 1), Part(linear[i].Factor, 0));
                    var (c, e) = (Part(linear[j].Factor, 1), Part(linear[j].Factor, 0));
                    if (Ratio(e * a - b * c, a * c) is not { IsInteger: true } distance || Rational.Abs(distance) > MaxLetterShift)
                    {
                        continue;
                    }

                    int d = (int)distance.Numerator;
                    int common = Math.Min(linear[i].Exponent, -linear[j].Exponent);
                    for (int s = Math.Min(-d, 0); s < Math.Max(-d, 0); s++)
                    {
                        Add(Quotient(c * (from + s) + e, c), d > 0 ? common : -common);
                    }

                    linear[i] = (linear[i].Factor, linear[i].Exponent - common);
                    linear[j] = (linear[j].Factor, linear[j].Exponent + common);
                }
            }
        }

        // two zeros or two poles with an integer sum
        private void Reflect(List<(MultiPoly Factor, int Exponent)> linear)
        {
            for (int i = 0; i < linear.Count; i++)
            {
                for (int j = i + 1; j < linear.Count; j++)
                {
                    if (linear[i].Exponent == 0 || Math.Sign(linear[i].Exponent) != Math.Sign(linear[j].Exponent))
                    {
                        continue;
                    }

                    var (a, b) = (Part(linear[i].Factor, 1), Part(linear[i].Factor, 0));
                    var (c, e) = (Part(linear[j].Factor, 1), Part(linear[j].Factor, 0));
                    if (Ratio(-(b * c) - e * a, a * c) is not { IsInteger: true } sum)
                    {
                        continue;
                    }

                    int common = Math.Sign(linear[i].Exponent) * Math.Min(Math.Abs(linear[i].Exponent), Math.Abs(linear[j].Exponent));
                    if (!Pair(Size(e * a - b * c, a * c * 2), 1, sum, common))
                    {
                        continue;
                    }

                    linear[i] = (linear[i].Factor, linear[i].Exponent - common);
                    linear[j] = (linear[j].Factor, linear[j].Exponent - common);
                }
            }
        }

        // a k^2 + b k + c with the zeros -b/2a +- s, s^2 = (b^2 - 4ac)/4a^2
        private bool Quadratic(MultiPoly factor, int exponent)
        {
            return Ratio(-Part(factor, 1), Part(factor, 2)) is { IsInteger: true } sum && HalfDistance(factor) is var (size, sign)
                && Pair(size, sign, sum, exponent);
        }

        // |s| and the sign of s^2 for the zeros -b/2a +- s of a k^2 + b k + c, or null if the sign is open
        private (Expression Size, int Sign)? HalfDistance(MultiPoly factor)
        {
            var (a, b, c) = (Part(factor, 2), Part(factor, 1), Part(factor, 0));
            var parts = MultivariatePolynomials.Factor(b * b - a * c * 4);
            var (unit, whole) = (parts.Unit, Rational.One);
            for (int j = 2; j <= MaxSquare; j++)
            {
                while ((unit.Numerator % (j * j)).IsZero && !unit.IsZero)
                {
                    (unit, whole) = (unit / (j * j), whole * j);
                }
            }

            var (square, rest) = (ring.Constant(whole), ring.Constant(unit));
            foreach (var f in parts.Factors)
            {
                square *= f.Factor.Power(f.Multiplicity / 2);
                rest = f.Multiplicity % 2 == 0 ? rest : rest * f.Factor;
            }

            var radicand = Typed(rest);
            int sign = rest.IsConstant ? (Number(rest).IsNegative ? -1 : 1) : Assumptions.IsPositive(radicand) ? 1 : Assumptions.IsNegative(radicand) ? -1 : 0;
            // only the infinite product can state a requirement
            if (sign == 0 && !_stateRequirements)
            {
                return null;
            }

            if (sign == 0)
            {
                // either sign gives a formula: take the one that makes a sum of squares or a sinh, and state it
                sign = unit.IsNegative ? -1 : 1;
                _requirements.Add(new Requirement((sign * radicand).Simplify() > Expression.Constant(Rational.Zero), "the branch of the square root"));
            }

            var root = Expression.Sqrt((sign * radicand).Simplify()).Simplify();
            return ((root * Size(square, a * 2)).Simplify(), sign);
        }

        // The zeros c +- s with 2c = sum and s^2 = sign * size^2 occur with this exponent. Their gamma values
        // Gamma(m - c - s) Gamma(m - c + s) are pi s/sin(pi s) or pi/cos(pi s) times factors j^2 - s^2.
        private bool Pair(Expression size, int sign, Rational sum, int exponent)
        {
            var twice = 2 * from - sum;
            var floor = Rational.Floor(twice / 2);
            if (Rational.Abs(floor) > MaxLetterShift)
            {
                return false;
            }

            int h = (int)floor.Numerator;
            bool odd = !(twice / 2).IsInteger;
            var offset = odd ? new Rational(1, 2) : Rational.Zero;
            int start = odd ? 0 : 1;
            for (int j = Math.Min(h, start); j < Math.Max(h, start); j++)
            {
                var square = Expression.Constant((j + offset) * (j + offset));
                Add((sign > 0 ? square - size.Power(2) : square + size.Power(2)).Simplify(), h > start ? -exponent : exponent);
            }

            var angle = (Expression.Pi * size).Simplify();
            if (odd)
            {
                Add(Expression.Pi, -exponent);
                Add(sign > 0 ? Expression.Cos(angle) : Expression.Cosh(angle), exponent);
            }
            else
            {
                Add(Expression.Pi, -exponent);
                Add(size, -exponent);
                Add(sign > 0 ? Expression.Sin(angle) : Expression.Sinh(angle), exponent);
            }

            return true;
        }

        private void Add(Expression value, int exponent)
        {
            int i = _parts.FindIndex(p => Equals(p.Value, value));
            if (i < 0)
            {
                _parts.Add((value, exponent));
            }
            else
            {
                _parts[i] = (value, _parts[i].Exponent + exponent);
            }
        }

        // the factors of a product or quotient, so that equal ones cancel
        private void Split(Expression e, int exponent)
        {
            switch (e)
            {
                case MultiplyExpression m:
                    Split(m.Left, exponent);
                    Split(m.Right, exponent);
                    break;
                case DivideExpression d:
                    Split(d.Left, exponent);
                    Split(d.Right, -exponent);
                    break;
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } n } } p when Rational.Abs(n) <= MaxLetterShift:
                    Split(p.Base, exponent * (int)n.Numerator);
                    break;
                default:
                    Add(e, exponent);
                    break;
            }
        }

        private Expression Value(Expression numbers)
        {
            Split(numbers, 1);
            Expression top = Expression.Constant(Rational.One);
            var bottom = top;
            foreach (var (value, e) in _parts.Where(p => p.Exponent != 0))
            {
                var raised = Math.Abs(e) == 1 ? value : value.Power(Math.Abs(e));
                (top, bottom) = e > 0 ? (top * raised, bottom) : (top, bottom * raised);
            }

            return (top / bottom).Simplify();
        }
    }
}
