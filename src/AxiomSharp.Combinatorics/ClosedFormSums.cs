using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

/// <summary>A closed form of $\sum_{k=\text{from}}^{n} f(k)$; see <see cref="FiniteSums.ClosedForm"/>.</summary>
/// <param name="Value">The sum as an expression in the upper bound $n$ (and the parameters of the summand).</param>
/// <param name="UpperBound">The variable $n$ of <see cref="Value"/>.</param>
/// <param name="LowerBound">The lower bound of the sum.</param>
/// <param name="ValidFrom">
/// <see cref="Value"/> equals the sum for every integer $n \ge$ this number for which the summand is defined; usually
/// <c>LowerBound - 1</c> (the empty sum).
/// </param>
/// <param name="Exceptions">
/// Cases in which parameter bases equal $1$ and <see cref="Value"/> is undefined, one for every non-empty set of the bases.
/// </param>
public sealed partial record ClosedSum(Expression Value, VariableExpression UpperBound, int LowerBound, int ValidFrom,
    IReadOnlyList<SumCase> Exceptions)
{
    /// <summary>
    /// What the parameters must satisfy for <see cref="Value"/> to be defined: $a \ne 0$ for a term $c/(ak+b)^m$ with a
    /// symbolic coefficient $a$ of the index, and $s \ne t$ for poles $-s$, $-t$ of a partial fraction decomposition that
    /// coincide for particular parameter values, unless the known ranges of the parameters already guarantee it. Empty
    /// otherwise.
    /// </summary>
    public ImmutableArray<Requirement> Requirements { get; init; } = [];

    /// <summary>
    /// For sine and cosine terms with symbolic frequencies: the cases in which <see cref="Value"/> divides by
    /// $\sin(f/2) = 0$, one for every non-empty set of the distinct symbolic frequencies. Empty otherwise.
    /// </summary>
    public IReadOnlyList<SumAngleCase> AngleCases { get; init; } = [];

    /// <summary>The upper bound of the sum: <see cref="UpperBound"/> or $an+b$.</summary>
    public Expression Upper
    {
        get => field ?? UpperBound;
        init;
    }
}

/// <summary>A case in which the general formula of a <see cref="ClosedSum"/> does not apply.</summary>
/// <param name="Bases">
/// Bases $q$ of factors $q^k$ of the summand. The case applies when exactly these bases, of all parameter bases, equal $1$.
/// </param>
/// <param name="Value">The sum in this case.</param>
public sealed partial record SumCase(IReadOnlyList<Expression> Bases, Expression Value);

/// <summary>A case of a trigonometric sum in which the general formula of a <see cref="ClosedSum"/> does not apply.</summary>
/// <param name="Frequencies">
/// Frequencies $f$ of terms $\sin(fk+p)$ or $\cos(fk+p)$. The case applies when exactly these frequencies, of all symbolic
/// frequencies, are integer multiples of $2\pi$.
/// </param>
/// <param name="Value">The sum in this case.</param>
public sealed partial record SumAngleCase(IReadOnlyList<Expression> Frequencies, Expression Value);

public static partial class FiniteSums
{
    private const int MaxDegree = 200;
    private const int MaxAtoms = 200;
    private const int MaxLeadingTerms = 1000;
    private const int MaxLowerBound = 1_000_000;
    private const int MaxParameterBases = 4;

    /// <summary>
    /// Finds a closed form of $\sum_{k=\text{from}}^{n} f(k)$ with a symbolic upper bound $n$ (or $an+b$). The summand is a sum of
    /// terms $c \cdot R(k) \cdot q^k \cdot \prod_i (a_i k + b_i)!^{\,e_i}$ with a factor $c$ free of $k$, a rational
    /// function $R$ with rational coefficients and integers $a_i \ge 1$, $b_i$, $e_i$.
    /// </summary>
    /// <remarks>
    /// <para>Polynomials use Faulhaber's formula, polynomials times $q^k$ (with a number or a parameter as $q$) use
    /// $\sum p(k) q^k = \bigl[q^k y(k)\bigr]$ with $y = \sum_j (-q)^j \Delta^j p / (q-1)^{j+1}$, all other terms Gosper's
    /// algorithm, whose antidifference is checked as an identity of rational functions before it is used.</para>
    /// <para>Rational functions without a rational antidifference whose poles are integers or half-integers are summed with
    /// harmonic numbers (functions <c>harmonic</c>, <c>harmonic2</c>, ...). Summands with
    /// factorials that contain both the index and the bound are read as definite binomial sums:
    /// $\sum \frac{p(k)}{d(k)}\binom nk x^k y^{n-k}$ with $d$ a product of distinct factors $k+a$, $1 \le a \le 10$;
    /// $\sum \frac{p(k)}{k+1}\binom nk^2 x^n$ and $\sum \frac{p(k)}{k+1}\binom{n+k}{k}$; and, with a constant factor,
    /// $\sum (-1)^k\binom nk^2$ and $\sum \binom{n+k}{k} 2^{-k}$. Other sums over the whole support of the summand are
    /// closed if <see cref="Telescope"/> finds a recurrence of order one. With parameters the factors of that recurrence
    /// that contain one become quotients of gamma functions, as in $\sum_k\binom nk\binom m{n-k} = \binom{m+n}n$; such a
    /// value needs <c>AxiomSharp.AdvancedFunctions</c> for evaluation and is undefined where an argument of a gamma
    /// function is a non-positive integer.</para>
    /// <para>Other rational poles and terms $c/(qk+p)^m$ with a number $q$ and a parameter $p$ are summed with the digamma and
    /// polygamma functions (<c>digamma</c>, <c>polygamma1</c>, ...), with $s = p/q$,
    /// $\sum_{k=\text{from}}^{n} \frac{1}{(k+s)^m} = \frac{(-1)^{m-1}}{(m-1)!}\bigl(\psi^{(m-1)}(n+s+1) - \psi^{(m-1)}(\text{from}+s)\bigr)$,
    /// which is undefined where $k+s$ is a non-positive integer.</para>
    /// <para>The coefficient of $k$ may contain parameters if the term has a constant part: $c/(ak+b)^m$ is summed as
    /// $(c/a^m)/(k+b/a)^m$, and <see cref="ClosedSum.Requirements"/> states $a \ne 0$.</para>
    /// <para>A term that is a rational function of $k$ with parameters in its denominator, $N(k)/\prod_i(a_ik+b_i)^{m_i}$
    /// with $k$ in $N$ or several factors, is first divided in $k$ and decomposed into partial fractions over the parameters;
    /// <see cref="ClosedSum.Requirements"/> states $a_i \ne 0$ and that poles which differ for general parameters do
    /// differ.</para>
    /// <para>Terms $c\,k^d$ times sines and cosines of $fk+p$ (with $c$, $f$, $p$ free of $k$), also their products and powers,
    /// are summed through $\sum p(k)e^{ifk}$ and finite differences of $p$. The formula divides by $\sin(f/2)$. A frequency
    /// that is a rational number, a rational multiple of a square root or of $\pi$ is classified exactly (a multiple of $2\pi$
    /// is summed as a polynomial); for a frequency with letters <see cref="ClosedSum.AngleCases"/> gives the values at
    /// $f \in 2\pi\mathbb{Z}$. Other constant frequencies give <c>null</c>.</para>
    /// <para>The upper bound may be $an+b$ with integers $1 \le a \le 12$, $\lvert b\rvert \le 30$; the value is then an
    /// expression in $n$. A summand without a factorial of both $k$ and $n$ is summed up to $m$ and $m = an+b$ is
    /// substituted. Otherwise the summand is read with $1/j! = 0$ for negative $j$, and the bounds must be proved to
    /// contain every non-zero term from $\text{from}$ on: either the sum up to $n$ is closed, $an+b \ge n$ and the terms
    /// with $k > n$ vanish, or a recurrence of order one exists whose support lies in the bounds.</para>
    /// <para>Returns <c>null</c> if no closed form of this kind is found; for rational $q$ Gosper's algorithm then has no
    /// hypergeometric antidifference for one of the groups of terms with equal $q$, factorials and $c$.</para>
    /// </remarks>
    /// <param name="f">The summand.</param>
    /// <param name="variable">The summation index $k$.</param>
    /// <param name="from">The lower bound.</param>
    /// <param name="upper">The upper bound: a variable $n$ different from the index, or $an+b$.</param>
    /// <exception cref="ArgumentException">
    /// The index is not a variable, the bound is not $n$ or $an+b$ in a variable $n$ other than the index, or the summand has a pole at an integer $k \ge$
    /// <paramref name="from"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">$\lvert$<paramref name="from"/>$\rvert$ exceeds one million.</exception>
    public static ClosedSum? ClosedForm(Expression f, Expression variable, int from, Expression upper)
    {
        ArgumentNullException.ThrowIfNull(f);
        var k = variable as VariableExpression ?? throw new ArgumentException("The summation index must be a variable", nameof(variable));
        ArgumentNullException.ThrowIfNull(upper);
        if (upper is not VariableExpression n)
        {
            return ClosedFormAffine(f, k, from, upper);
        }

        if (k.Name == n.Name)
        {
            throw new ArgumentException("The upper bound must differ from the summation index", nameof(upper));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(from, -MaxLowerBound);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, MaxLowerBound);

        using (Steps.Section("Closed form of a finite sum"))
        {
            if (HasTrigonometric(f, k.Name))
            {
                return Trigonometric(f, k, n, from);
            }

            if (HasMixedFactorial(f, k.Name, n.Name))
            {
                return Summation.Binomial(f, k, n, from) ?? Telescoping.ClosedForm(f, k, n, from);
            }

            var poles = new List<(Expression Numerator, Expression Shift, int Order)>();
            var slopes = new List<Expression>();
            var factored = FactorDenominators(f, k.Name);
            var remaining = ParameterPoles(factored, k.Name, from, poles, slopes);
            if (poles.Count > 0)
            {
                return WithParameterPoles(remaining, poles, k, n, from) is { } sum
                    ? sum with { Requirements = [.. sum.Requirements.Concat(slopes.SelectMany(a => (1 / a).DefinitionConditions())).Distinct()] }
                    : null;
            }

            List<SummandTerm>? terms;
            using (Steps.Suppress())
            {
                terms = new SummandReader(k, from).Read(factored);
            }

            return terms is null ? null : Summation.Solve(terms, k, n, from);
        }
    }

    // splits the terms c/(q k+p)^m off an additive summand, written as (c/q^m)/(k+p/q)^m, where q or p contains parameters
    // (both free of k); symbolic q are collected in slopes; returns the rest or null
    private static Expression? ParameterPoles(Expression f, string index, int from, List<(Expression, Expression, int)> poles,
        List<Expression> slopes)
    {
        bool Free(Expression e) => !e.GetVariables().Contains(index);
        static Expression? Join(Expression? x, Expression? y) => x is null ? y : y is null ? x : x + y;

        // e = slope * k + rest
        (Rational Slope, Expression? Offset)? Linear(Expression e)
        {
            switch (e)
            {
                case VariableExpression v when v.Name == index:
                    return (Rational.One, null);
                case var free when Free(free):
                    return (Rational.Zero, free);
                case AddExpression add:
                    return Linear(add.Left) is { } a && Linear(add.Right) is { } b ? (a.Slope + b.Slope, Join(a.Offset, b.Offset)) : null;
                case SubtractExpression sub:
                    return Linear(sub.Left) is { } c && Linear(sub.Right) is { } d
                        ? (c.Slope - d.Slope, Join(c.Offset, d.Offset is null ? null : -d.Offset)) : null;
                case NegateExpression neg:
                    return Linear(neg.Operand) is { } o ? (-o.Slope, o.Offset is null ? null : -o.Offset) : null;
                case MultiplyExpression { Left: ConstantExpression q, Right: var r }:
                    return Linear(r) is { } x ? (q.Value * x.Slope, x.Offset is null ? null : q * x.Offset) : null;
                case MultiplyExpression { Left: var l, Right: ConstantExpression q }:
                    return Linear(l) is { } y ? (q.Value * y.Slope, y.Offset is null ? null : q * y.Offset) : null;
                default:
                    return null;
            }
        }

        // e = a k + b, read from the structure; null coefficients stand for 0
        (Expression? A, Expression? B)? Parts(Expression e)
        {
            (Expression?, Expression?)? Scaled(Expression part, Func<Expression, Expression> by)
                => Parts(part) is var (a, b) ? (a is null ? null : by(a), b is null ? null : by(b)) : null;

            switch (e)
            {
                case VariableExpression v when v.Name == index:
                    return (Expression.Constant(Rational.One), null);
                case var free when Free(free):
                    return (null, free);
                case AddExpression add:
                    return Parts(add.Left) is var (a1, b1) && Parts(add.Right) is var (a2, b2) ? (Join(a1, a2), Join(b1, b2)) : null;
                case SubtractExpression sub:
                    return Parts(sub.Left) is var (c1, d1) && Parts(sub.Right) is var (c2, d2)
                        ? (Join(c1, c2 is null ? null : -c2), Join(d1, d2 is null ? null : -d2)) : null;
                case NegateExpression neg:
                    return Scaled(neg.Operand, x => -x);
                case MultiplyExpression { Left: var q, Right: var r } when Free(q):
                    return Scaled(r, x => q * x);
                case MultiplyExpression { Left: var l, Right: var q } when Free(q):
                    return Scaled(l, x => x * q);
                case DivideExpression { Left: var l, Right: var q } when Free(q):
                    return Scaled(l, x => x / q);
                default:
                    return null;
            }
        }

        // a k + b with parameters in a and a constant part b; null otherwise
        (Expression A, Expression B)? SymbolicLinear(Expression e)
        {
            if (Parts(e) is not ({ } a, { } b))
            {
                return null;
            }

            using (Steps.Suppress())
            {
                var slope = a.Simplify();
                return slope.GetVariables().Count == 0 ? null : (slope, b);
            }
        }

        // the number z with b = z a, if there is one: proposed by inserting values for the parameters, proven by b - z a = 0
        static Rational? ConstantRatio(Expression b, Expression a)
        {
            var values = EvaluationContext.Empty;
            int i = 0;
            foreach (var name in a.GetVariables().Union(b.GetVariables()).Order(StringComparer.Ordinal))
            {
                values = values.With(name, new Rational(17 + i, 7 + 2 * i++));
            }

            Rational z;
            try { z = b.Evaluate(values) / a.Evaluate(values); }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException) { return null; }
            using (Steps.Suppress())
            {
                return (b - Expression.Constant(z) * a).Simplify() is ConstantExpression { Value.IsZero: true } ? z : null;
            }
        }

        Expression? Split(Expression e, bool negative)
        {
            switch (e)
            {
                case AddExpression add:
                    return Join(Split(add.Left, negative), Split(add.Right, negative));
                case SubtractExpression sub:
                    return Join(Split(sub.Left, negative), Split(sub.Right, !negative));
                case NegateExpression neg:
                    return Split(neg.Operand, !negative);
                case var leaf when ParameterFractions.Decompose(leaf, index) is { } fractions:
                    foreach (var pole in fractions.Poles)
                    {
                        if (pole.Shift is ConstantExpression { Value: var at } && at.IsInteger && -at >= from)
                        {
                            throw new ArgumentException($"The summand has a pole at k = {-at}", nameof(f));
                        }

                        poles.Add((negative ? -pole.Coefficient : pole.Coefficient, pole.Shift, pole.Order));
                    }

                    slopes.AddRange(fractions.Nonzero);
                    Expression? quotient = null;
                    for (int j = 0; j < fractions.Quotient.Count; j++)
                    {
                        var q = negative ? -fractions.Quotient[j] : fractions.Quotient[j];
                        quotient = Join(quotient, j == 0 ? q : q * Expression.Pow(Expression.Variable(index), j));
                    }

                    return quotient;
                case DivideExpression d when Free(d.Left):
                    var (den, order) = d.Right is PowerExpression { Base: var b, Exponent: ConstantExpression { Value: var m } }
                        && m.IsInteger && m >= 1 && m <= MaxPoleOrder ? (b, (int)m.Numerator) : (d.Right, 1);
                    // a parameter times a factor with k is left to the reader of general summands, which pulls the parameter out
                    var factored = den is MultiplyExpression { Left: var u, Right: var w }
                        && ((Free(u) && u.GetVariables().Count > 0) || (Free(w) && w.GetVariables().Count > 0));
                    if (!factored && SymbolicLinear(den) is var (a, p))
                    {
                        var shift = ConstantRatio(p, a) is { } ratio ? Expression.Constant(ratio) : (p / a).Simplify();
                        if (shift is ConstantExpression { Value: var z } && z.IsInteger && -z >= from)
                        {
                            throw new ArgumentException($"The summand has a pole at k = {-z}", nameof(f));
                        }

                        Expression top = negative ? -d.Left : d.Left;
                        poles.Add((top / (order == 1 ? a : Expression.Pow(a, order)), shift, order));
                        slopes.Add(a);
                        return null;
                    }

                    if (Linear(den) is { Offset: { } rest, Slope: var slope } && !slope.IsZero && rest.GetVariables().Count > 0)
                    {
                        Expression numerator = negative ? -d.Left : d.Left;
                        if (slope != Rational.One)
                        {
                            numerator /= Expression.Constant(Rational.Pow(slope, order));
                            rest /= Expression.Constant(slope);
                        }

                        poles.Add((numerator, rest, order));
                        return null;
                    }

                    break;
            }

            return negative ? -e : e;
        }

        return Split(f, false);
    }

    // see PolygammaSum; undefined where k+p is a non-positive integer
    private static ClosedSum? WithParameterPoles(Expression? remaining, List<(Expression Numerator, Expression Shift, int Order)> poles,
        VariableExpression k, VariableExpression n, int from)
    {
        ClosedSum? rest = null;
        if (remaining is not null)
        {
            rest = ClosedForm(remaining, k, from, n);
            if (rest is null)
            {
                return null;
            }
        }

        Expression value = rest?.Value ?? Expression.Constant(0);
        foreach (var (numerator, shift, order) in poles)
        {
            value += numerator * PolygammaSum(n + 1 + shift, shift + from, order);
        }

        Steps.Add("Sum c/(k+p)^m with the digamma and polygamma functions", value, rule: "digamma");
        using (Steps.Suppress())
        {
            return new ClosedSum(value.Simplify(), n, from, rest is null ? from - 1 : Math.Max(rest.ValidFrom, from - 1),
                rest?.Exceptions ?? []);
        }
    }

    // c * Num(k)/Den(k) * (Ratio * Base)^k * prod (a k + b)!^e, with Coefficient = c and Base free of k
    private sealed record SummandTerm(Expression? Coefficient, Poly Num, Poly Den, Rational Ratio, Expression? Base,
        SortedDictionary<(int A, int B), int> Factorials);

    private sealed class SummandReader(VariableExpression index, int from)
    {
        private static Poly One => Polynomial.Of(Rational.One);

        private static SummandTerm Plain(Poly num, Expression? coefficient = null)
            => new(coefficient, num, One, Rational.One, null, []);

        private bool Depends(Expression e) => e.GetVariables().Contains(index.Name);

        public List<SummandTerm>? Read(Expression e)
        {
            if (e is ConstantExpression c)
            {
                return [Plain(Polynomial.Of(c.Value))];
            }

            if (!Depends(e))
            {
                return [Plain(One, e)];
            }

            switch (e)
            {
                case VariableExpression:
                    return [Plain(Polynomial.X)];
                case NegateExpression negate:
                    return Read(negate.Operand) is { } o ? [.. o.Select(Negated)] : null;
                case AddExpression add:
                    return Read(add.Left) is { } a1 && Read(add.Right) is { } a2 ? Merge([.. a1, .. a2]) : null;
                case SubtractExpression sub:
                    return Read(sub.Left) is { } s1 && Read(sub.Right) is { } s2 ? Merge([.. s1, .. s2.Select(Negated)]) : null;
                case MultiplyExpression mul:
                    return Read(mul.Left) is { } m1 && Read(mul.Right) is { } m2 ? Times(m1, m2) : null;
                case DivideExpression div:
                    return Read(div.Left) is { } d1 && Read(div.Right) is { } d2 && Invert(d2) is { } inverse ? Times(d1, inverse) : null;
                case PowerExpression power:
                    return ReadPower(power);
                case FunctionExpression { FunctionName: KnownFunctions.Factorial } fact:
                    return ReadFactorial(fact.Argument);
                default:
                    return null;
            }
        }

        private static SummandTerm Negated(SummandTerm t) => t with { Num = -t.Num };

        // e = a k + b with rational a and b free of k
        private (Rational A, Expression? B, Rational Number)? Affine(Expression e)
        {
            if (Read(e) is not { } terms)
            {
                return null;
            }

            var a = Rational.Zero;
            var number = Rational.Zero;
            Expression? rest = null;
            foreach (var t in terms)
            {
                if (t.Factorials.Count > 0 || t.Base is not null || t.Ratio != Rational.One || t.Den.Degree > 0 || t.Num.Degree > 1)
                {
                    return null;
                }

                var p = t.Num.Scale(Rational.One / t.Den[0]);
                if (t.Coefficient is null)
                {
                    a += p[1];
                    number += p[0];
                }
                else if (p.Degree <= 0)
                {
                    var part = p[0] == Rational.One ? t.Coefficient : Expression.Constant(p[0]) * t.Coefficient;
                    rest = rest is null ? part : rest + part;
                }
                else
                {
                    return null;
                }
            }

            return (a, rest, number);
        }

        private List<SummandTerm>? ReadFactorial(Expression argument)
        {
            if (Affine(argument) is not ({ IsInteger: true } a, null, { IsInteger: true } b)
                || a < 1 || a > 12 || Rational.Abs(b) > 50 || from < 0 || a * from + b < 0)
            {
                return null;
            }

            return [new SummandTerm(null, One, One, Rational.One, null, new() { [((int)a.Numerator, (int)b.Numerator)] = 1 })];
        }

        private List<SummandTerm>? ReadPower(PowerExpression power)
        {
            if (!Depends(power.Exponent))
            {
                if (power.Exponent.Simplify() is not ConstantExpression { Value: { IsInteger: true } m }
                    || Rational.Abs(m) > MaxDegree || Read(power.Base) is not { } b)
                {
                    return null;
                }

                if (m < 0)
                {
                    if (Invert(b) is not { } inverse)
                    {
                        return null;
                    }

                    b = inverse;
                }

                List<SummandTerm>? result = [Plain(One)];
                for (int i = 0; i < (int)BigInteger.Abs(m.Numerator) && result is not null; i++)
                {
                    result = Times(result, b);
                }

                return result;
            }

            if (Depends(power.Base) || Affine(power.Exponent) is not ({ IsInteger: true } a, var symbolic, var shift)
                || Rational.Abs(a) > 50)
            {
                return null;
            }

            int step = (int)a.Numerator;
            var q = power.Base.Simplify();
            var ratio = Rational.One;
            Expression? baseOfK = null, coefficient = null;
            var scalar = Rational.One;
            if (q is ConstantExpression { Value: var z })
            {
                // 0^(k-1) would need the factor 0^(-1)
                if (z.IsZero && (step < 0 || from < 0 || symbolic is not null || shift < 0))
                {
                    return null;
                }

                ratio = Rational.Pow(z, step);
                if (symbolic is null && shift.IsInteger && Rational.Abs(shift) <= MaxDegree)
                {
                    scalar = Rational.Pow(z, (int)shift.Numerator);
                }
                else
                {
                    coefficient = Expression.Pow(q, symbolic is null ? Expression.Constant(shift) : symbolic + shift);
                }
            }
            else
            {
                baseOfK = step == 1 ? q : Expression.Pow(q, step).Simplify();
                if (symbolic is not null || !shift.IsZero)
                {
                    var exponent = symbolic is null ? Expression.Constant(shift) : shift.IsZero ? symbolic : symbolic + shift;
                    coefficient = Expression.Pow(q, exponent).Simplify();
                }
            }

            return [new SummandTerm(coefficient, Polynomial.Of(scalar), One, ratio, baseOfK, [])];
        }

        private List<SummandTerm>? Invert(List<SummandTerm> terms)
        {
            if (terms.Count == 0 || (terms.Count == 1 && terms[0].Num.IsZero))
            {
                throw new ArgumentException("The summand divides by zero");
            }

            if (terms.Count != 1)
            {
                return null;
            }

            var t = terms[0];
            var pole = t.Num.RationalRoots().Where(r => r.IsInteger && r >= from).ToList();
            if (pole.Count > 0)
            {
                throw new ArgumentException($"The summand has a pole at {index.Name} = {pole.Min()}, inside the range of summation");
            }

            if (t.Coefficient?.Simplify() is ConstantExpression { Value.IsZero: true })
            {
                throw new ArgumentException("The summand divides by zero");
            }

            if (t.Ratio.IsZero)
            {
                return null;
            }

            var factorials = new SortedDictionary<(int, int), int>();
            foreach (var (key, e) in t.Factorials)
            {
                factorials[key] = -e;
            }

            return
            [
                new SummandTerm(t.Coefficient is null ? null : (Expression.Constant(Rational.One) / t.Coefficient).Simplify(),
                    t.Den, t.Num, Rational.One / t.Ratio,
                    t.Base is null ? null : (Expression.Constant(Rational.One) / t.Base).Simplify(), factorials),
            ];
        }

        private static List<SummandTerm>? Times(List<SummandTerm> left, List<SummandTerm> right)
        {
            if (left.Count * right.Count > MaxAtoms)
            {
                return null;
            }

            var result = new List<SummandTerm>();
            foreach (var x in left)
            {
                foreach (var y in right)
                {
                    var factorials = new SortedDictionary<(int, int), int>(x.Factorials);
                    foreach (var (key, e) in y.Factorials)
                    {
                        factorials[key] = factorials.GetValueOrDefault(key) + e;
                        if (factorials[key] == 0)
                        {
                            factorials.Remove(key);
                        }
                    }

                    var num = x.Num * y.Num;
                    var den = x.Den * y.Den;
                    if (num.Degree > MaxDegree || den.Degree > MaxDegree)
                    {
                        return null;
                    }

                    result.Add(new SummandTerm(Product(x.Coefficient, y.Coefficient), num, den, x.Ratio * y.Ratio,
                        Product(x.Base, y.Base), factorials));
                }
            }

            return Merge(result);
        }

        private static Expression? Product(Expression? a, Expression? b)
            => a is null ? b : b is null ? a : (a * b).Simplify();

        // adds the rational parts of terms that agree in everything else
        internal static List<SummandTerm> Merge(List<SummandTerm> terms)
        {
            var result = new List<SummandTerm>();
            foreach (var t in terms)
            {
                int i = result.FindIndex(r => r.Ratio == t.Ratio && Equals(r.Base, t.Base)
                    && Equals(r.Coefficient, t.Coefficient) && r.Factorials.SequenceEqual(t.Factorials));
                if (i < 0)
                {
                    result.Add(t);
                    continue;
                }

                var r = result[i];
                result[i] = r.Den == t.Den
                    ? r with { Num = r.Num + t.Num }
                    : r with { Num = r.Num * t.Den + t.Num * r.Den, Den = r.Den * t.Den };
            }

            result.RemoveAll(r => r.Num.IsZero);
            return result;
        }
    }
}
