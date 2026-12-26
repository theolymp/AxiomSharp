#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using BigInteger = System.Numerics.BigInteger;

namespace AxiomSharp.Core.Solving;

internal static partial class FunctionInversion
{
    private const int MaxRadicalIndex = 6;
    private const int MaxRadicalDegree = 24;

    /// <summary>
    /// Equations with one radical $r = \sqrt[n]{p(t)}$ that, after clearing denominators, read $a(t) + b(t) r^j = 0$ with
    /// polynomials $a, b, p$ with rational coefficients, where $t$ is the variable or one function $F(x)$ of it
    /// ($\sqrt{e^x + 1} = e^x - 1$): solves $(-a)^n = b^n p^j$, keeps a root only if it satisfies the equation before
    /// raising to the power ($p \ge 0$ for even $n$, and $b r^j$ has the sign of $-a$), and inverts $F$. <c>null</c>: not of
    /// this form, or a sign cannot be decided.
    /// </summary>
    public static Outcome? SolveRadical(Expression f, string variable)
    {
        bool IsRadical(Expression e) => e is PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: false } } } p
            && p.Base.GetVariables().Contains(variable);
        if (Occurrences(f, variable, IsRadical).Count == 0)
        {
            return null;
        }

        var steps = new List<string>();
        void Add(string description, Expression? e = null, string? rule = null)
        {
            steps.Add(new DerivationStep(description, e, rule).ToString());
            Steps.Add(description, e, rule);
        }

        // the unknown of the radical equation: x itself, or one function of x that replaces every occurrence
        Expression? kernel = null;
        string t = variable;
        var functions = Occurrences(f, variable, e => AsExponential(e, variable) is not null
            || e is FunctionExpression fe && Invertible.Contains(fe.FunctionName));
        Expression h = f;
        Expression? numerator = null, denominator = null;
        if (functions.Count > 0)
        {
            if (Exponentials(Hyperbolic(f, variable), variable) is { } s)
            {
                (kernel, numerator, denominator, t) = s;
            }
            else if (functions.Count == 1)
            {
                (kernel, t) = (functions[0], FreshName(f, "t"));
                h = Replace(f, kernel, Expression.Variable(t));
                if (h.GetVariables().Contains(variable))
                {
                    return null;
                }
            }
            else
            {
                return null;
            }

            Add($"Substitute {t} = {kernel}", numerator ?? h, "substitution");
        }

        if (numerator is null)
        {
            if (EquationSolver.AsFraction(h, t) is not { } fraction)
            {
                return null;
            }

            (numerator, denominator) = (fraction.Numerator, fraction.Denominator);
        }

        if (Isolate(numerator, t) is not var (a, b, p, n, j))
        {
            return null;
        }

        var left = (-a).Pow(n);
        var right = b.Pow(n) * p.Pow(j);
        var polynomial = left - right;
        if (polynomial.IsZero || polynomial.Degree > MaxRadicalDegree)
        {
            return null;                        // an identity on an interval, or too large
        }

        var radical = n == 2 ? $"sqrt({p.ToExpression(t)})" : $"({p.ToExpression(t)})^(1/{n})";
        var power = j == 1 ? radical : $"{radical}^{j}";
        Add($"Isolate the radical: ({b.ToExpression(t)}) * {power} = {(-a).ToExpression(t)}", numerator, "isolate the radical");
        Add($"Raise both sides to the power {n}: {polynomial.ToExpression(t)} = 0", polynomial.ToExpression(t), "power");

        bool exact = true, periodic = false, restricted = false;
        var candidates = new List<Expression>();
        if (polynomial.Degree > 0)
        {
            if (RealRoots(polynomial, t, ref exact) is not { } found)
            {
                return null;
            }

            candidates = found;
        }

        var roots = new List<Expression>();
        var requirements = new List<Requirement>();
        var owners = new RootConditions();
        foreach (var c in candidates)
        {
            int? Sign(Polynomial<Rational> q)
            {
                if (q.IsZero)
                {
                    return 0;
                }

                // an exact zero is not always recognised for radicals: then a common factor with the equation that vanishes
                // at the root decides it
                if (EquationSolver.SignAt(q.ToExpression(t), t, c) is { } sign)
                {
                    return sign;
                }

                var common = Polynomial.QuietGcd(q, polynomial);
                return common.Degree > 0 && ValueOf(common.ToExpression(t).Substitute(t, c)) is { } v && Rational.Abs(v) < Negligible ? 0 : null;
            }

            if (Sign(a) is not { } sa || Sign(b) is not { } sb || Sign(p) is not { } sp)
            {
                return null;
            }

            int radicalSign = sp >= 0 ? (j == 0 ? 1 : sp) : j % 2 == 0 ? 1 : -1;
            bool real = n % 2 != 0 || sp >= 0;
            if (!real || sa != 0 && sb * radicalSign != -sa)
            {
                Add($"Discard {t} = {c}: " + (real ? "raising to the power added this root, the signs of the two sides differ"
                    : "the radicand is negative"), c, "domain check");
                continue;
            }

            if (denominator is not null && EquationSolver.IsZeroAt(denominator, t, c))
            {
                Add($"Discard {t} = {c}: a denominator of the equation vanishes there", c, "domain check");
                continue;
            }

            if (kernel is null)
            {
                roots.Add(c);
                continue;
            }

            int first = requirements.Count;
            var pairs = Invert(kernel, c, variable, Add, requirements, ref periodic);
            var shared = requirements.GetRange(first, requirements.Count - first);
            foreach (var (g, value) in pairs)
            {
                if (InvertInner(g, value, variable, Add, ref exact, ref periodic, ref restricted, requirements, owners, shared) is not { } inner)
                {
                    return null;
                }

                roots.AddRange(inner);
            }
        }

        var distinct = roots.Distinct().ToImmutableArray();
        Add(distinct.IsEmpty ? "No real solution" : "Solutions of the radical equation", null, "radical equation");
        return new Outcome(distinct, "Radical equation", exact, [.. steps], periodic)
        { Restricted = restricted, Requirements = [.. requirements.Distinct()], Owners = owners.ToImmutable() };
    }

    // e = a + b r^j with r = p^(1/n) the only radical of t
    private static (Polynomial<Rational> A, Polynomial<Rational> B, Polynomial<Rational> P, int N, int J)? Isolate(Expression e, string t)
    {
        var radicals = Occurrences(e, t, x => x is PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: false } } } q
            && q.Base.GetVariables().Contains(t)).Cast<PowerExpression>().ToList();
        if (radicals.Count == 0)
        {
            return null;
        }

        var radicand = radicals[0].Base;
        var index = BigInteger.One;
        foreach (var radical in radicals)
        {
            var exponent = ((ConstantExpression)radical.Exponent).Value;
            if (!radical.Base.Equals(radicand) && !(radical.Base - radicand).Simplify().IsZero || exponent.IsNegative
                || exponent.Denominator > MaxRadicalIndex || exponent.Numerator > MaxRadicalDegree)
            {
                return null;
            }

            index = index / BigInteger.GreatestCommonDivisor(index, exponent.Denominator) * exponent.Denominator;
        }

        if (index > MaxRadicalIndex || Dense(radicand, t) is not { } p)
        {
            return null;
        }

        int n = (int)index;
        var r = FreshName(e, "r");
        var h = e;
        foreach (var radical in radicals)
        {
            var exponent = ((ConstantExpression)radical.Exponent).Value * n;
            h = Replace(h, radical, Expression.Pow(Expression.Variable(r), Expression.Constant(exponent)));
        }

        if (PolynomialSolver.Coefficients(h, r) is not { } coefficients)
        {
            return null;
        }

        // r^k = p^(k div n) r^(k mod n)
        var parts = new Polynomial<Rational>[n];
        for (int i = 0; i < n; i++)
        {
            parts[i] = Polynomial.Of(Rational.Zero);
        }

        foreach (var (degree, coefficient) in coefficients)
        {
            if (degree / n > MaxRadicalDegree || Dense(coefficient, t) is not { } c)
            {
                return null;
            }

            parts[degree % n] += c * p.Pow(degree / n);
        }

        var used = Enumerable.Range(1, n - 1).Where(i => !parts[i].IsZero).ToList();
        return used.Count == 1 ? (parts[0], parts[used[0]], p, n, used[0]) : null;
    }

    private static Polynomial<Rational>? Dense(Expression e, string t)
    {
        if (RationalPolynomial(e, t) is not { } coefficients || coefficients.Keys.Any(d => d > MaxRadicalDegree))
        {
            return null;
        }

        var result = Polynomial.Of(Rational.Zero);
        foreach (var (degree, c) in coefficients)
        {
            result += Polynomial.X.Pow(degree).Scale(c);
        }

        return result;
    }

    // the distinct real roots of p, checked against Sturm's theorem; null if one is missing
    private static List<Expression>? RealRoots(Polynomial<Rational> p, string t, ref bool exact)
    {
        if (PolynomialSolver.Solve(p.ToExpression(t), t) is not { } outcome)
        {
            return null;
        }

        exact &= outcome.IsExact;
        var roots = new List<Expression>();
        var values = new List<Rational>();
        foreach (var root in outcome.Roots.Where(r => !r.GetVariables().Contains("i")))
        {
            if (ValueOf(root) is not { } value)
            {
                return null;
            }

            if (values.All(other => Rational.Abs(other - value) >= Negligible))
            {
                values.Add(value);
                roots.Add(root);
            }
        }

        var bound = p.RootBound() + 1;
        var squareFree = p / Polynomial.QuietGcd(p, p.Derivative());
        return roots.Count == Polynomial.CountRoots(squareFree.SturmSequence(), -bound, bound) ? roots : null;
    }
}
