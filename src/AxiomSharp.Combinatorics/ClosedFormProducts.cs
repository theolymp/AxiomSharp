using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

/// <summary>A closed form of $\prod_{k=\text{from}}^{n} f(k)$; see <see cref="FiniteProducts.ClosedForm"/>.</summary>
/// <param name="Value">The product as an expression in the upper bound $n$ (and the parameters of the factor).</param>
/// <param name="UpperBound">The variable $n$ of <see cref="Value"/>.</param>
/// <param name="LowerBound">The lower bound of the product.</param>
/// <param name="ValidFrom">
/// <see cref="Value"/> equals the product for every integer $n \ge$ this number. It is <c>LowerBound - 1</c> (the empty
/// product), except when a factor vanishes at $k = z \ge$ <c>LowerBound</c>: then <see cref="Value"/> is $0$ and this is $z$.
/// </param>
public sealed record ClosedProduct(Expression Value, VariableExpression UpperBound, int LowerBound, int ValidFrom);

/// <summary>Finite products with a symbolic upper bound.</summary>
public static class FiniteProducts
{
    private const int MaxLowerBound = 1_000_000;
    private const int MaxShift = 400;
    private const int MaxFactorial = 1000;
    private const int MaxFactoredDegree = 16;

    /// <summary>
    /// Finds a closed form of $\prod_{k=\text{from}}^{n} f(k)$ with a symbolic upper bound $n$. The factor is a product of
    /// a rational function of $k$ with rational coefficients, whose zeros and poles are rational or zeros of quadratics
    /// with a positive discriminant, constants free of $k$, powers $q^{p(k)}$ with $q$ free of $k$ and an integer-valued
    /// polynomial $p$, and integer powers of linear factors $ak+b$ with parameters in $a$ or $b$.
    /// </summary>
    /// <remarks>
    /// <para>With $(k - r)$ for the linear factors, $\prod_{k=m}^{n}(k-r) = \Gamma(n+1-r)/\Gamma(m-r)$. Gamma values whose
    /// arguments differ by integers are reduced to one of them, so telescoping products become rational; what remains is
    /// written with <c>factorial</c> for integer and half-integer $r$ and with the function <c>gamma</c> otherwise (evaluable
    /// after referencing <c>AxiomSharp.AdvancedFunctions</c>). An irrational real $r$ keeps its own two <c>gamma</c>
    /// values, with a square root in the argument. Powers become $q^{\sum p(k)}$ by Faulhaber's formula.</para>
    /// <para>A factor with parameters is $\prod_{k=m}^{n}(ak+b) = a^{n-m+1}\,\Gamma(n+1+b/a)/\Gamma(m+b/a)$. The value is
    /// valid for $a \ne 0$ and if $m + b/a$ is not one of $0, -1, -2, \dots$ (there a factor vanishes or the gamma quotient
    /// is undefined); parameter values are not checked. These conditions are reported as <see cref="Steps"/>.</para>
    /// <para>Irreducible factors $p(k)$ and $p(k+s)$ with an integer $s$ telescope for every degree, also with complex zeros:
    /// $\prod_{k=1}^{n}\frac{k^2+k+1}{k^2-k+1} = n^2+n+1$. A rational function of $k$ and up to four letters is factored first, so
    /// that $k^2-x^2$ or $\frac{k^2+x}{(k+1)^2+x}$ are read, too.</para>
    /// <para>For a parameter $q$ the value assumes $q \ne 0$ if $p$ takes negative values.</para>
    /// <para>Gamma values are written for irreducible quadratics with real zeros, cubics with three real zeros (written with
    /// cosines) and quartics that are biquadratic after a shift and have four real zeros. Other factors up to degree $16$
    /// ($k^2+1$, $k^3-2$) give $\exp\sum_{p(\alpha)=0}(\ln\Gamma(n+1-\alpha)-\ln\Gamma(m-\alpha))$, a root sum of
    /// <c>lngamma</c>. Returns <c>null</c> for anything else, for example $2^k + 1$.</para>
    /// </remarks>
    /// <param name="f">The factor.</param>
    /// <param name="variable">The index $k$.</param>
    /// <param name="from">The lower bound.</param>
    /// <param name="upper">The upper bound $n$, a variable different from the index.</param>
    /// <exception cref="ArgumentException">
    /// The index or the bound is not a variable, both are the same, or the factor has a pole at an integer $k \ge$
    /// <paramref name="from"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">$\lvert$<paramref name="from"/>$\rvert$ exceeds one million.</exception>
    public static ClosedProduct? ClosedForm(Expression f, Expression variable, int from, Expression upper)
    {
        ArgumentNullException.ThrowIfNull(f);
        var k = variable as VariableExpression ?? throw new ArgumentException("The index must be a variable", nameof(variable));
        var n = upper as VariableExpression ?? throw new ArgumentException("The upper bound must be a variable", nameof(upper));
        if (k.Name == n.Name)
        {
            throw new ArgumentException("The upper bound must differ from the index", nameof(upper));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(from, -MaxLowerBound);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, MaxLowerBound);

        using (Steps.Section("Closed form of a finite product"))
        {
            var parameters = new ParameterFactors();
            var rest = SplitParameters(f, k, 1, parameters);
            ProductTerm? term;
            using (Steps.Suppress())
            {
                term = ProductTerm.Read(parameters.IsEmpty ? f : rest, k.Name, from)?.Reduced();
            }

            if (term is null)
            {
                return WithLetters(f, k, n, from);
            }

            var closed = Solve(term, n, from);
            return closed is null || parameters.IsEmpty ? closed : WithParameters(closed, parameters, n, from);
        }
    }

    // a rational function whose numerator and denominator are not products of linear factors as written
    private static ClosedProduct? WithLetters(Expression f, VariableExpression k, VariableExpression n, int from)
    {
        ClosedProduct? closed;
        var conditions = new List<Expression>();
        using (Steps.Suppress())
        {
            closed = InfiniteProducts.LetterProduct.Create(f, k, from)?.Finite(n, term => Solve(term, n, from), conditions);
        }

        if (closed is not null && Steps.IsRecording)
        {
            foreach (var condition in conditions.Where(c => c.GetVariables().Count > 0).Distinct())
            {
                Steps.Add("The formula assumes that this is not 0", condition, rule: "condition");
            }

            Steps.Add("Factor the rational function, cancel factors that differ by a shift of the index and use gamma quotients for the rest",
                closed.Value, rule: "gamma quotient");
        }

        return closed;
    }

    // the factors a k + b with a parameter in a or b, written as a (k + b/a)
    private sealed class ParameterFactors
    {
        public List<(Expression Value, int Exponent)> Coefficients { get; } = [];

        public List<(Expression Value, int Exponent)> Shifts { get; } = [];

        public bool IsEmpty => Coefficients.Count == 0 && Shifts.Count == 0;

        public static void Add(List<(Expression Value, int Exponent)> list, Expression value, int exponent)
        {
            int i = list.FindIndex(x => Equals(x.Value, value));
            if (i < 0)
            {
                list.Add((value, exponent));
            }
            else
            {
                list[i] = (value, list[i].Exponent + exponent);
            }
        }
    }

    // takes the parameter factors out of f and returns what is left; exponent is the power with which f occurs
    private static Expression SplitParameters(Expression f, VariableExpression k, int exponent, ParameterFactors found)
    {
        switch (f)
        {
            case MultiplyExpression m:
                return SplitParameters(m.Left, k, exponent, found) * SplitParameters(m.Right, k, exponent, found);
            case DivideExpression d:
                return SplitParameters(d.Left, k, exponent, found) / SplitParameters(d.Right, k, -exponent, found);
            case NegateExpression negate:
                return -SplitParameters(negate.Operand, k, exponent, found);
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } m } } power
                when Rational.Abs(m) <= MaxShift:
                var inner = new ParameterFactors();
                var left = SplitParameters(power.Base, k, 1, inner);
                if (inner.IsEmpty)
                {
                    return f;
                }

                int times = (int)m.Numerator * exponent;
                foreach (var (value, e) in inner.Coefficients)
                {
                    ParameterFactors.Add(found.Coefficients, value, e * times);
                }

                foreach (var (value, e) in inner.Shifts)
                {
                    ParameterFactors.Add(found.Shifts, value, e * times);
                }

                return Expression.Pow(left, power.Exponent);
            case AddExpression or SubtractExpression when Linear(f, k.Name) is var (slope, intercept):
                Expression a, shift;
                using (Steps.Suppress())
                {
                    a = slope.Simplify();
                    if (a is ConstantExpression { Value.IsZero: true }
                        || (a.GetVariables().Count == 0 && intercept.Simplify().GetVariables().Count == 0))
                    {
                        return f;
                    }

                    shift = (intercept / a).Simplify();
                }

                if (a is not ConstantExpression { Value: var one } || one != Rational.One)
                {
                    ParameterFactors.Add(found.Coefficients, a, exponent);
                }

                // a number as shift belongs to the rational part, where its zeros and poles are seen
                if (shift is ConstantExpression number)
                {
                    return number.Value.IsZero ? k : k + number;
                }

                ParameterFactors.Add(found.Shifts, shift, exponent);
                return Expression.Constant(1);
            default:
                return f;
        }
    }

    // f = a k + b with a and b free of k, or null
    private static (Expression A, Expression B)? Linear(Expression f, string k)
    {
        if (!f.GetVariables().Contains(k))
        {
            return (Expression.Constant(0), f);
        }

        switch (f)
        {
            case VariableExpression:
                return (Expression.Constant(1), Expression.Constant(0));
            case NegateExpression negate:
                return Linear(negate.Operand, k) is var (na, nb) ? (-na, -nb) : null;
            case AddExpression add:
                return Linear(add.Left, k) is var (a, b) && Linear(add.Right, k) is var (c, d) ? (a + c, b + d) : null;
            case SubtractExpression subtract:
                return Linear(subtract.Left, k) is var (p, q) && Linear(subtract.Right, k) is var (r, t) ? (p - r, q - t) : null;
            case MultiplyExpression multiply:
                var (free, other) = multiply.Left.GetVariables().Contains(k)
                    ? (multiply.Right, multiply.Left)
                    : (multiply.Left, multiply.Right);
                return !free.GetVariables().Contains(k) && Linear(other, k) is var (u, v) ? (free * u, free * v) : null;
            case DivideExpression divide when !divide.Right.GetVariables().Contains(k)
                && divide.Right.Simplify() is not ConstantExpression { Value.IsZero: true }:
                return Linear(divide.Left, k) is var (x, y) ? (x / divide.Right, y / divide.Right) : null;
            default:
                return null;
        }
    }

    // prod_{k=from}^{n} a (k + p) = a^(n - from + 1) Gamma(n + 1 + p) / Gamma(from + p)
    private static ClosedProduct WithParameters(ClosedProduct closed, ParameterFactors found, VariableExpression n, int from)
    {
        var value = closed.Value;
        foreach (var (a, e) in found.Coefficients.Where(c => c.Exponent != 0))
        {
            value *= Expression.Pow(a, e * Shifted(n, 1 - from));
            if (Steps.IsRecording && a.GetVariables().Count > 0)
            {
                Steps.Add("The formula assumes that this coefficient is not 0", a, rule: "condition");
            }
        }

        foreach (var (shift, e) in found.Shifts.Where(s => s.Exponent != 0))
        {
            value *= Raised(Expression.Function("gamma", n + 1 + shift) / Expression.Function("gamma", shift + from), e);
            if (Steps.IsRecording)
            {
                Steps.Add($"The formula assumes that {from} + p is not 0, -1, -2, ... for this shift p", shift, rule: "condition");
            }
        }

        Steps.Add("Write every factor a k + b as a (k + b/a) and use gamma quotients", value, rule: "gamma quotient");
        using (Steps.Suppress())
        {
            return closed with { Value = value.Simplify() };
        }
    }

    // the monic irreducible factors; false if the degree is too high
    private static bool TryFactor(Poly rest, int sign, List<(Poly Factor, int Exponent)> factors)
    {
        if (rest.Degree > MaxFactoredDegree)
        {
            return false;
        }

        if (rest.Degree > 0)
        {
            using (Steps.Suppress())
            {
                factors.AddRange(PolynomialRoots.Factor(rest.Coefficients).Factors
                    .Select(f => (f.Factor.Scale(Rational.One / f.Factor.LeadingCoefficient), sign * f.Multiplicity)));
            }
        }

        return true;
    }

    // Reduces factors p(k), p(k + s) with an integer s to one of them: prod_{k=m}^{n} p(k + s) is prod p(k) times
    // prod_{j<s} p(n + 1 + j) and a constant. These polynomials in n go to num and den; null if they get too large.
    private static List<(Poly Factor, int Exponent)>? Telescope(List<(Poly Factor, int Exponent)> factors, ref Poly num, ref Poly den)
    {
        var left = new List<(Poly Factor, int Exponent)>();
        var groups = new List<List<(Poly Factor, int Shift, int Exponent)>>();
        using (Steps.Suppress())
        {
            foreach (var (factor, exponent) in factors)
            {
                if (groups.Find(g => Distance(g[0].Factor, factor) is not null) is { } group)
                {
                    group.Add((factor, Distance(group[0].Factor, factor)!.Value, exponent));
                }
                else
                {
                    groups.Add([(factor, 0, exponent)]);
                }
            }

            foreach (var group in groups)
            {
                var (p, least, _) = group.MinBy(g => g.Shift);
                foreach (var (_, shift, e) in group)
                {
                    for (int j = 0; j < shift - least; j++)
                    {
                        var power = Shift(p, 1 + j).Pow(Math.Abs(e));
                        (num, den) = e > 0 ? (num * power, den) : (num, den * power);
                        if (num.Degree > MaxShift || den.Degree > MaxShift)
                        {
                            return null;
                        }
                    }
                }

                int total = group.Sum(g => g.Exponent);
                if (total != 0)
                {
                    left.Add((p, total));
                }
            }
        }

        return left;
    }

    // the integer s with q(k) = p(k + s) for monic p and q, or null
    private static int? Distance(Poly p, Poly q)
    {
        if (p.Degree != q.Degree || (q[p.Degree - 1] - p[p.Degree - 1]) / p.Degree is not { IsInteger: true } s
            || Rational.Abs(s) > MaxShift)
        {
            return null;
        }

        return Shift(p, (int)s.Numerator) == q ? (int)s.Numerator : null;
    }

    private static Poly Shift(Poly p, int s)
    {
        var x = Polynomial.Of(new Rational(s), Rational.One);
        var value = Polynomial.Of(p.LeadingCoefficient);
        for (int j = p.Degree - 1; j >= 0; j--)
        {
            value = value * x + Polynomial.Of(p[j]);
        }

        return value;
    }

    // the zeros of quadratics with a positive discriminant; false if there is any other factor
    // The zeros of irreducible factors all of whose zeros are real and have an explicit form: quadratics with a nonnegative
    // discriminant, cubics with three real zeros (cosines) and biquadratic quartics with four (nested square roots).
    private static void SplitRoots(List<(Poly Factor, int Exponent)> factors, List<(Expression Root, int Exponent)> roots,
        List<(Poly Factor, int Exponent)> others)
    {
        using (Steps.Suppress())
        {
            foreach (var (factor, exponent) in factors)
            {
                if (RealRoots(factor) is { } real)
                {
                    roots.AddRange(real.Select(r => (r.Simplify(), exponent)));
                }
                else
                {
                    others.Add((factor, exponent));
                }
            }
        }
    }

    private static Expression[]? RealRoots(Poly factor)
    {
        static Expression C(Rational value) => Expression.Constant(value);
        static Expression[] Quadratic(Rational p, Rational discriminant)
        {
            var root = Expression.Sqrt(C(discriminant));
            return [(C(-p) - root) / 2, (C(-p) + root) / 2];
        }

        var lead = factor[factor.Degree];
        if (factor.Degree == 2)
        {
            var p = factor[1] / lead;
            var discriminant = p * p - 4 * factor[0] / lead;
            return discriminant.IsNegative ? null : Quadratic(p, discriminant);
        }

        if (factor.Degree == 3)
        {
            // k = t - a/3 gives t^3 + p t + q
            Rational a = factor[2] / lead, b = factor[1] / lead, c = factor[0] / lead;
            var p = b - a * a / 3;
            var q = 2 * a * a * a / 27 - a * b / 3 + c;
            if (-4 * p * p * p - 27 * q * q <= 0)
            {
                return null;
            }

            // t_j = 2 sqrt(-p/3) cos((acos(3q/(2p) sqrt(-3/p)) - 2 pi j)/3), with p < 0
            var radius = 2 * Expression.Sqrt(C(-p / 3));
            var angle = Expression.Acos(C(3 * q / (2 * p)) * Expression.Sqrt(C(-3 / p)));
            return [.. Enumerable.Range(0, 3).Select(j => radius * Expression.Cos((angle - 2 * j * Expression.Pi) / 3) - C(a / 3))];
        }

        if (factor.Degree == 4)
        {
            // k = t - a/4 gives t^4 + p t^2 + q t + r; only q = 0 is handled
            Rational a = factor[3] / lead, b = factor[2] / lead, c = factor[1] / lead, d = factor[0] / lead;
            var p = b - 3 * a * a / 8;
            var q = c - a * b / 2 + a * a * a / 8;
            var r = d - a * c / 4 + a * a * b / 16 - 3 * a * a * a * a / 256;
            var discriminant = p * p - 4 * r;
            // four real zeros iff both values of t^2 are positive
            if (!q.IsZero || discriminant <= 0 || p >= 0 || r <= 0)
            {
                return null;
            }

            return [.. Quadratic(p, discriminant).SelectMany(u => new[]
            {
                -Expression.Sqrt(u) - C(a / 4),
                Expression.Sqrt(u) - C(a / 4),
            })];
        }

        return null;
    }

    private static ClosedProduct? Solve(ProductTerm term, VariableExpression n, int from)
    {
        if (term.Num.IsZero)
        {
            return Vanishing(n, from, from);
        }

        List<(Rational Root, int Multiplicity)> zeros, poles;
        Poly numRest, denRest;
        using (Steps.Suppress())
        {
            var zero = term.Num.RationalRoots().Where(r => r.IsInteger && r >= from).ToList();
            if (zero.Count > 0)
            {
                return zero.Min() > MaxLowerBound ? null : Vanishing(n, from, (int)zero.Min().Numerator);
            }

            (zeros, numRest) = term.Num.RationalRootsWithMultiplicity();
            (poles, denRest) = term.Den.RationalRootsWithMultiplicity();
        }

        var exponents = zeros.Concat(poles.Select(p => (p.Root, Multiplicity: -p.Multiplicity))).ToList();
        var num = Polynomial.Of(Rational.One);
        var den = Polynomial.Of(Rational.One);
        var factors = new List<(Poly Factor, int Exponent)>();
        var irrational = new List<(Expression Root, int Exponent)>();
        if (!TryFactor(numRest, 1, factors) || !TryFactor(denRest, -1, factors)
            || Telescope(factors, ref num, ref den) is not { } left)
        {
            return null;
        }

        // factors without real radical roots: log-gamma sums over their roots
        var others = new List<(Poly Factor, int Exponent)>();
        SplitRoots(left, irrational, others);
        var (otherSign, validFrom) = (1, from - 1);
        foreach (var (factor, e) in others)
        {
            if (!AlgebraicFactors.TrySign(factor, from, out var sign, out var last))
            {
                return null;
            }

            (otherSign, validFrom) = (e % 2 == 0 ? otherSign : otherSign * sign, Math.Max(validFrom, last));
        }

        var special = new List<(Expression Value, int Exponent)>();
        var constant = Rational.One;
        var divisors = new List<(Expression Value, int Exponent)>();

        // one gamma function for all zeros and poles that differ by integers
        foreach (var group in exponents.GroupBy(x => x.Root - Rational.Floor(x.Root)))
        {
            var fraction = group.Key;
            var reference = group.Max(x => x.Root);
            if (!fraction.IsZero)
            {
                var largest = fraction + (from - 1);
                reference = reference < largest ? reference : largest;
            }

            if (from - reference > MaxFactorial || group.Any(x => Rational.Abs(x.Root - reference) > MaxShift))
            {
                return null;
            }

            int total = 0;
            foreach (var (root, e) in group)
            {
                total += e;
                int shift = (int)(root - reference).Numerator;
                // Gamma(n+1-r) / Gamma(n+1-reference) as a product of linear factors in n
                for (int j = Math.Min(shift, 0); j < Math.Max(shift, 0); j++)
                {
                    var linear = Polynomial.Of(-reference - j, Rational.One);
                    var power = linear.Pow(Math.Abs(e));
                    if ((shift < 0) == (e > 0))
                    {
                        num *= power;
                    }
                    else
                    {
                        den *= power;
                    }

                    if (num.Degree > MaxShift || den.Degree > MaxShift)
                    {
                        return null;
                    }
                }
            }

            if (total == 0)
            {
                continue;
            }

            if (fraction.IsZero)
            {
                special.Add((Expression.Function("factorial", Shifted(n, -reference)), total));
                constant /= Rational.Pow(new Rational(Combinatorics.Factorial((int)(from - 1 - reference).Numerator)), total);
            }
            else if (fraction == new Rational(1, 2))
            {
                // Gamma(M + 1/2) is proportional to (2M)! / (4^M M!)
                var half = new Rational(1, 2);
                var m = Shifted(n, half - reference);
                special.Add((Expression.Function("factorial", 2 * m)
                    / (Expression.Pow(Expression.Constant(4), m) * Expression.Function("factorial", m)), total));
                int start = (int)(from - 1 + half - reference).Numerator;
                var atStart = new Rational(Combinatorics.Factorial(2 * start),
                    Combinatorics.Factorial(start) * System.Numerics.BigInteger.Pow(4, start));
                constant /= Rational.Pow(atStart, total);
            }
            else
            {
                special.Add((Expression.Function("gamma", Shifted(n, 1 - reference)), total));
                divisors.Add((Expression.Function("gamma", Expression.Constant(from - reference)), total));
            }
        }

        // prod_{k=from}^{n} (k - r) = Gamma(n + 1 - r) / Gamma(from - r), with no pole since r is irrational
        foreach (var (root, e) in irrational)
        {
            special.Add((Expression.Function("gamma", n + 1 - root), e));
            divisors.Add((Expression.Function("gamma", from - root), e));
        }

        using (Steps.Suppress())
        {
            var g = PolyMath.Gcd(num, den);
            num /= g;
            den /= g;
        }

        // the empty product n = from - 1 is 1
        constant *= den.Evaluate(from - 1) / num.Evaluate(from - 1);
        var lead = Rational.One / den.LeadingCoefficient;
        num = num.Scale(lead);
        den = den.Scale(lead);

        constant *= otherSign;                              // the log-gamma sums give absolute values
        var value = num.Scale(constant).ToExpression(n);
        if (den.Degree > 0)
        {
            value /= den.ToExpression(n);
        }

        foreach (var (factor, e) in special)
        {
            value = e > 0 ? value * Raised(factor, e) : value / Raised(factor, -e);
        }

        foreach (var (factor, e) in divisors)
        {
            value = e > 0 ? value / Raised(factor, e) : value * Raised(factor, -e);
        }

        foreach (var (factor, e) in others)
        {
            var sum = AlgebraicFactors.LogGammaSum(factor, n + 1) - AlgebraicFactors.LogGammaSum(factor, Expression.Constant(from));
            value *= Expression.Exp(e == 1 ? sum : e * sum);
        }

        if (Steps.IsRecording)
        {
            Steps.Add("Write every linear factor as a quotient of gamma functions and reduce integer shifts", value,
                rule: "gamma quotient");
        }

        var powers = term.Powers.ToList();
        // the leading coefficient of the rational function is the factor left after the monic linear factors
        var coefficient = term.Num.LeadingCoefficient / term.Den.LeadingCoefficient;
        if (coefficient != Rational.One)
        {
            powers.Add((Expression.Constant(coefficient), Polynomial.Of(Rational.One)));
        }

        foreach (var (q, exponent) in powers)
        {
            var total = ExponentSum(exponent, from);
            if (total.IsZero)
            {
                continue;
            }

            var factor = Expression.Pow(q, total.ToExpression(n));
            value *= factor;
            Steps.Add("Add the exponents by Faulhaber's formula", factor, rule: "Faulhaber formula");
        }

        using (Steps.Suppress())
        {
            return new ClosedProduct(value.Simplify(), n, from, validFrom);
        }
    }

    private static ClosedProduct Vanishing(VariableExpression n, int from, int zero)
    {
        var value = Expression.Constant(Rational.Zero);
        Steps.Add($"The factor vanishes at index {zero}, so the product is 0 from there on", value, rule: "zero factor");
        return new ClosedProduct(value, n, from, zero);
    }

    private static Expression Shifted(VariableExpression n, Rational shift)
        => shift.IsZero ? n : shift.IsNegative ? n - Expression.Constant(-shift) : n + Expression.Constant(shift);

    private static Expression Raised(Expression e, int power)
        => power == 1 ? e : Expression.Pow(e, Expression.Constant(power));

    // sum_{k=from}^{n} p(k) as a polynomial in n
    private static Poly ExponentSum(Poly p, int from)
    {
        var total = Polynomial.Of(Rational.Zero);
        using (Steps.Suppress())
        {
            for (int i = 0; i <= p.Degree; i++)
            {
                if (!p[i].IsZero)
                {
                    total += Polynomial.Of(FiniteSums.PowerSumPolynomial(i)).Scale(p[i]);
                }
            }
        }

        return total - Polynomial.Of(total.Evaluate(from - 1));
    }
}
