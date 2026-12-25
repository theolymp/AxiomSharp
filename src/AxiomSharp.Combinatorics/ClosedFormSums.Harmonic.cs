using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    private const int MaxPole = 5000;
    private const int MaxPoleOrder = 21;               // polygamma1 ... polygamma20 are the registered functions
    private const int MaxHarmonicStart = 10_000;

    // harmonic(n) = H_n and harmonicm(n) = H_n^(m) = sum_{i=1}^{n} 1/i^m
    private static void RegisterHarmonic(int order)
    {
        var name = HarmonicName(order);
        if (!FunctionRegistry.Contains(name))
        {
            FunctionRegistry.Register(name, (x, _) => x.IsInteger && x >= 0 && x <= 100_000
                ? HarmonicNumber((int)x.Numerator, order)
                : throw new ArgumentException($"{name} needs an integer from 0 to 100000"));
        }
    }

    private static string HarmonicName(int order)
        => order == 1 ? "harmonic" : "harmonic" + order.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static Rational HarmonicNumber(int n, int order)
    {
        var sum = Rational.Zero;
        for (int i = 1; i <= n; i++)
        {
            sum += Rational.Pow(new Rational(i), -order);
        }

        return sum;
    }

    // sum_{k=from}^{n} 1/(k+s)^m = (-1)^(m-1)/(m-1)! (psi^(m-1)(n+s+1) - psi^(m-1)(from+s)), psi^(0) = digamma
    private static Expression PolygammaSum(Expression above, Expression below, int order)
    {
        var name = order == 1 ? "digamma" : "polygamma" + (order - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Expression difference = Expression.Function(name, above) - Expression.Function(name, below);
        if (order == 1)
        {
            return difference;
        }

        Rational factor = order % 2 == 1 ? 1 : -1;
        for (int i = 2; i < order; i++)
        {
            factor /= i;
        }

        return Expression.Constant(factor) * difference;
    }

    private static partial class Summation
    {
        // A rational summand whose poles are integers or half-integers: partial fractions c/(k+s)^m, each summed with
        // harmonic numbers (other poles: digamma and polygamma). F(n) below satisfies F(n) - F(n-1) = f(n) for every n >= 1; the constant is found by adding
        // the first terms one by one.
        private static Part? Harmonic(SummandTerm term, VariableExpression n, int from)
        {
            if (term.Factorials.Count > 0 || term.Base is not null || term.Ratio != Rational.One)
            {
                return null;
            }

            var poles = new List<(Rational Root, int Order)>();
            var rest = term.Den;
            foreach (var root in Quietly(() => term.Den.RationalRoots().Distinct().ToList()))
            {
                if (Rational.Abs(root) > MaxPole)
                {
                    return null;
                }

                var linear = Polynomial.Of(-root, Rational.One);
                int order = 0;
                while (rest.Degree > 0 && rest.Evaluate(root).IsZero)
                {
                    rest /= linear;
                    order++;
                }

                // poles that are neither integers nor half-integers are summed with the polygamma functions
                if (!(2 * root).IsInteger && order > MaxPoleOrder)
                {
                    return null;
                }

                poles.Add((root, order));
            }

            if (rest.Degree > 0)
            {
                return null;
            }

            var quotient = term.Num / term.Den;
            var remainder = term.Num - quotient * term.Den;

            var atN = new SortedDictionary<int, Rational>();      // coefficients of H^(m)(n)
            var atTwoN = new SortedDictionary<int, Rational>();   // coefficients of H^(m)(2n)
            var fractions = new SortedDictionary<(int Slope, int Offset, int Order), Rational>(); // c / (slope n + offset)^m
            var polygammas = new List<(Rational Shift, int Order, Rational Residue)>();         // c / (k + shift)^order
            foreach (var (root, multiplicity) in poles)
            {
                var cofactor = term.Den;
                for (int i = 0; i < multiplicity; i++)
                {
                    cofactor /= Polynomial.Of(-root, Rational.One);
                }

                // power series of remainder / cofactor around the pole
                var around = Polynomial.Of(root, Rational.One);
                var a = remainder.Compose(around);
                var b = cofactor.Compose(around);
                var h = new Rational[multiplicity];
                for (int j = 0; j < multiplicity; j++)
                {
                    var value = j <= a.Degree ? a[j] : Rational.Zero;
                    for (int i = 1; i <= j && i <= b.Degree; i++)
                    {
                        value -= b[i] * h[j - i];
                    }

                    h[j] = value / b[0];
                }

                var shift = -root;
                if (!(2 * root).IsInteger)
                {
                    polygammas.AddRange(Enumerable.Range(0, multiplicity).Where(j => !h[j].IsZero)
                        .Select(j => (shift, multiplicity - j, h[j])));
                    continue;
                }

                for (int j = 0; j < multiplicity; j++)
                {
                    if (!h[j].IsZero)
                    {
                        Accumulate(shift, multiplicity - j, h[j], atN, atTwoN, fractions);
                    }
                }
            }

            int start = Math.Max(from - 1, 0);
            foreach (var (root, _) in poles)
            {
                if (root.IsInteger)
                {
                    start = Math.Max(start, (int)root.Numerator);
                }
            }

            if (start > MaxHarmonicStart || start - from > MaxHarmonicStart)
            {
                return null;
            }

            var constant = Rational.Zero;
            for (int k = from; k <= start; k++)
            {
                constant += remainder.Evaluate(k) / term.Den.Evaluate(k);
                foreach (var (shift, order, residue) in polygammas)
                {
                    constant -= residue / Rational.Pow(k + shift, order);
                }
            }

            var parts = new List<Expression>();
            void Harmonics(SortedDictionary<int, Rational> coefficients, Expression argument, int argumentAtStart)
            {
                foreach (var (order, c) in coefficients)
                {
                    if (c.IsZero)
                    {
                        continue;
                    }

                    RegisterHarmonic(order);
                    Expression h = Expression.Function(HarmonicName(order), argument);
                    parts.Add(c == Rational.One ? h : Expression.Constant(c) * h);
                    constant -= c * HarmonicNumber(argumentAtStart, order);
                }
            }

            Harmonics(atN, n, start);
            Harmonics(atTwoN, 2 * n, 2 * start);
            foreach (var ((slope, offset, order), c) in fractions)
            {
                if (c.IsZero)
                {
                    continue;
                }

                Expression linear = slope == 1 ? n : slope * n;
                if (offset != 0)
                {
                    linear += offset;
                }

                parts.Add(Expression.Constant(c) / (order == 1 ? linear : Expression.Pow(linear, order)));
                constant -= c / Rational.Pow(new Rational((long)slope * start + offset), order);
            }

            foreach (var (shift, order, residue) in polygammas)
            {
                var sum = PolygammaSum(n + Expression.Constant(shift + 1), Expression.Constant(from + shift), order);
                parts.Add(Expression.Constant(residue) * sum);
            }

            if (!quotient.IsZero)
            {
                parts.Add(PowerSums(quotient, n, from));
            }

            if (!constant.IsZero)
            {
                parts.Add(Expression.Constant(constant));
            }

            var total = Total(parts);
            Steps.Add("Split into partial fractions c/(k+s)^m and sum each with harmonic numbers", total, rule: "harmonic numbers");
            return new Part(total, start);
        }

        // adds c F(n) with F(n) - F(n-1) = 1/(n+s)^m
        private static void Accumulate(Rational s, int m, Rational c, SortedDictionary<int, Rational> atN,
            SortedDictionary<int, Rational> atTwoN, SortedDictionary<(int, int, int), Rational> fractions)
        {
            void Fraction(int slope, int offset, Rational value)
                => fractions[(slope, offset, m)] = fractions.GetValueOrDefault((slope, offset, m)) + value;

            if (s.IsInteger)
            {
                // H(n+s) = H(n) + sum_{i=1}^{s} 1/(n+i)^m, and minus the sum over s < i <= 0 for negative s
                int t = (int)s.Numerator;
                atN[m] = atN.GetValueOrDefault(m) + c;
                for (int i = 1; i <= t; i++)
                {
                    Fraction(1, i, c);
                }

                for (int i = t + 1; i <= 0; i++)
                {
                    Fraction(1, i, -c);
                }

                return;
            }

            // s = t + 1/2: 1/(n+s)^m = 2^m/(2n+2t+1)^m and O(n) = sum_{j=1}^{n} 1/(2j-1)^m = H(2n) - 2^(-m) H(n)
            int u = (int)Rational.Floor(s).Numerator + 1;
            var scaled = c * Rational.Pow(new Rational(2), m);
            atTwoN[m] = atTwoN.GetValueOrDefault(m) + scaled;
            atN[m] = atN.GetValueOrDefault(m) - c;
            for (int i = 1; i <= u; i++)
            {
                Fraction(2, 2 * i - 1, scaled);
            }

            for (int i = u + 1; i <= 0; i++)
            {
                Fraction(2, 2 * i - 1, -scaled);
            }
        }
    }
}
