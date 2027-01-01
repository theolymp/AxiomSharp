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
    private const int MaxIndexProduct = 12;     // two radicals: the size of the determinant that eliminates them

    /// <summary>
    /// Equations with one radical $r = \sqrt[n]{p(t)}$ that, after clearing denominators, read $a(t) + b(t) r^j = 0$ with
    /// polynomials $a, b, p$ with rational coefficients, where $t$ is the variable or one function $F(x)$ of it
    /// ($\sqrt{e^x + 1} = e^x - 1$): solves $(-a)^n = b^n p^j$, keeps a root only if it satisfies the equation before
    /// raising to the power ($p \ge 0$ for even $n$, and $b r^j$ has the sign of $-a$), and inverts $F$.
    /// Two different radicals $r = \sqrt[n]{p(t)}$, $s = \sqrt[m]{q(t)}$ with $nm \le 12$ are eliminated together
    /// (<see cref="EliminateTwo"/>). <c>null</c>: not of these forms, or a sign or a zero cannot be decided.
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

        // the polynomial whose roots are the candidates, and the check of one candidate against the equation
        bool exact = true;
        Polynomial<Rational> polynomial;
        Func<Expression, Verdict?> check;
        if (Isolate(numerator, t) is var (a, b, p, n, j))
        {
            var left = (-a).Pow(n);
            var right = b.Pow(n) * p.Pow(j);
            polynomial = left - right;
            if (polynomial.IsZero || polynomial.Degree > MaxRadicalDegree)
            {
                return null;                        // an identity on an interval, or too large
            }

            var radical = RadicalName(p, n, t);
            var power = j == 1 ? radical : $"{radical}^{j}";
            Add($"Isolate the radical: ({b.ToExpression(t)}) * {power} = {(-a).ToExpression(t)}", numerator, "isolate the radical");
            Add($"Raise both sides to the power {n}: {polynomial.ToExpression(t)} = 0", polynomial.ToExpression(t), "power");
            check = c => CheckOne(c, t, a, b, p, n, j, polynomial, denominator);
        }
        else if (EliminateTwo(h, numerator, denominator, t) is { } two)
        {
            // simple roots are enough: a repeated factor would only repeat candidates
            polynomial = two.Norm / Polynomial.QuietGcd(two.Norm, two.Norm.Derivative());
            Add($"Eliminate {RadicalName(two.P, two.N, t)} and {RadicalName(two.Q, two.M, t)}: the product of the equation over "
                + $"all values of both roots is a polynomial, {two.Norm.ToExpression(t)} = 0", two.Norm.ToExpression(t), "eliminate radicals");
            check = c => CheckTwo(c, two, exact);
        }
        else
        {
            return null;
        }

        bool periodic = false, restricted = false;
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
            if (check(c) is not { } verdict)
            {
                return null;
            }

            if (verdict != Verdict.Solution)
            {
                Add($"Discard {t} = {c}: " + verdict switch
                {
                    Verdict.NotReal => "the radicand is negative",
                    Verdict.Pole => "a denominator of the equation vanishes there",
                    _ => "raising to the power added this root, the two sides differ",
                }, c, "domain check");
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
        return new Outcome(distinct, SolutionMethod.RadicalEquation, exact, [.. steps], periodic)
        { Restricted = restricted, Requirements = [.. requirements.Distinct()], Owners = owners.ToImmutable() };
    }

    // Whether a root of the eliminated polynomial solves the equation; null: undecided
    private enum Verdict { Solution, NotReal, Extraneous, Pole }

    private static string RadicalName(Polynomial<Rational> p, int n, string t)
        => n == 2 ? $"sqrt({p.ToExpression(t)})" : $"({p.ToExpression(t)})^(1/{n})";

    // one radical: the signs of the two sides before raising to the power
    private static Verdict? CheckOne(Expression c, string t, Polynomial<Rational> a, Polynomial<Rational> b, Polynomial<Rational> p,
        int n, int j, Polynomial<Rational> polynomial, Expression? denominator)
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
        if (n % 2 == 0 && sp < 0)
        {
            return Verdict.NotReal;
        }

        if (sa != 0 && sb * radicalSign != -sa)
        {
            return Verdict.Extraneous;
        }

        return (denominator is null ? false : EquationSolver.IsZeroAt(denominator, t, c)) switch
        {
            true => Verdict.Pole,
            false => Verdict.Solution,
            null => null,
        };
    }

    // Two radicals r = p^(1/n), s = q^(1/m): numerator and denominator as sums of c_ij(t) r^i s^j with i < n, j < m
    private sealed record TwoRadicals(Polynomial<Rational> P, int N, Polynomial<Rational> Q, int M,
        Polynomial<Rational>[,] Numerator, Polynomial<Rational>[,]? Denominator, Polynomial<Rational> Norm);

    /// <summary>
    /// For two different radicals $r = \sqrt[n]{p(t)}$ and $s = \sqrt[m]{q(t)}$ the numerator of the equation is
    /// $N = \sum_{i&lt;n,\,j&lt;m} c_{ij}(t)\, r^i s^j$. Multiplication by $N$ is linear in the basis $r^i s^j$, and its determinant
    /// is the product of $N$ over all values $\omega r$, $\eta s$ of the two roots ($\omega^n = \eta^m = 1$), which equals the
    /// iterated resultant in $r$ and $s$: a polynomial in $t$ that vanishes wherever $N$ does. <c>null</c>: not of this form,
    /// the determinant vanishes identically or its degree exceeds the limit.
    /// </summary>
    private static TwoRadicals? EliminateTwo(Expression equation, Expression numerator, Expression? denominator, string t)
    {
        bool IsRadical(Expression x) => x is PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: false } } } w
            && w.Base.GetVariables().Contains(t);

        // the radicals as written, so that the domain of each one is checked even if clearing denominators removes it
        var groups = new List<(Expression Radicand, BigInteger Index)>();
        var found = new[] { equation, numerator, denominator }.OfType<Expression>()
            .SelectMany(e => Occurrences(e, t, IsRadical)).Cast<PowerExpression>().ToList();
        var group = new Dictionary<Expression, int>();
        foreach (var radical in found)
        {
            var exponent = ((ConstantExpression)radical.Exponent).Value;
            if (exponent.Denominator > MaxRadicalIndex || BigInteger.Abs(exponent.Numerator) > MaxRadicalDegree)
            {
                return null;
            }

            int i = groups.FindIndex(g => g.Radicand.Equals(radical.Base) || (g.Radicand - radical.Base).Simplify().IsZero);
            if (i < 0)
            {
                if (groups.Count == 2)
                {
                    return null;
                }

                i = groups.Count;
                groups.Add((radical.Base, BigInteger.One));
            }

            var index = groups[i].Index;
            groups[i] = (groups[i].Radicand, index / BigInteger.GreatestCommonDivisor(index, exponent.Denominator) * exponent.Denominator);
            group[radical] = i;
        }

        if (groups.Count != 2 || groups[0].Index * groups[1].Index > MaxIndexProduct
            || Dense(groups[0].Radicand, t) is not { } p || Dense(groups[1].Radicand, t) is not { } q)
        {
            return null;
        }

        int n = (int)groups[0].Index, m = (int)groups[1].Index;
        var r = FreshName(equation, "r");
        var s = FreshName(equation, "s");

        Polynomial<Rational>[,]? Reduce(Expression e)
        {
            var h = e;
            foreach (var radical in Occurrences(e, t, IsRadical).Cast<PowerExpression>())
            {
                var exponent = ((ConstantExpression)radical.Exponent).Value;
                if (exponent.IsNegative || !group.TryGetValue(radical, out var i))
                {
                    return null;
                }

                h = Replace(h, radical, Expression.Pow(Expression.Variable(i == 0 ? r : s), Expression.Constant(exponent * (i == 0 ? n : m))));
            }

            if (PolynomialSolver.Coefficients(h, r) is not { } outer)
            {
                return null;
            }

            var parts = Zeros(n, m);
            foreach (var (k, coefficient) in outer)
            {
                if (k / n > MaxRadicalDegree || PolynomialSolver.Coefficients(coefficient, s) is not { } inner)
                {
                    return null;
                }

                foreach (var (l, c) in inner)
                {
                    if (l / m > MaxRadicalDegree || Dense(c, t) is not { } dense)
                    {
                        return null;
                    }

                    parts[k % n, l % m] += dense * p.Pow(k / n) * q.Pow(l / m);
                }
            }

            return parts;
        }

        if (Reduce(numerator) is not { } top)
        {
            return null;
        }

        Polynomial<Rational>[,]? bottom = null;
        if (denominator is not null && (bottom = Reduce(denominator)) is null)
        {
            return null;
        }

        // the column of r^a s^b holds the coefficients of N r^a s^b
        var matrix = Zeros(n * m, n * m);
        for (int a = 0; a < n; a++)
        {
            for (int b = 0; b < m; b++)
            {
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < m; j++)
                    {
                        var value = top[i, j];
                        value = i + a >= n ? value * p : value;
                        value = j + b >= m ? value * q : value;
                        matrix[(i + a) % n * m + (j + b) % m, a * m + b] = value;
                    }
                }
            }
        }

        var norm = Determinant(matrix);
        return norm.IsZero || norm.Degree > MaxRadicalDegree ? null : new TwoRadicals(p, n, q, m, top, bottom, norm);
    }

    private static Polynomial<Rational>[,] Zeros(int rows, int columns)
    {
        var result = new Polynomial<Rational>[rows, columns];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                result[i, j] = Polynomial.Of(Rational.Zero);
            }
        }

        return result;
    }

    // fraction-free (Bareiss) elimination: every division by the previous pivot is exact
    private static Polynomial<Rational> Determinant(Polynomial<Rational>[,] a)
    {
        int size = a.GetLength(0);
        var previous = Polynomial.Of(Rational.One);
        bool negate = false;
        for (int k = 0; k < size - 1; k++)
        {
            if (a[k, k].IsZero)
            {
                int row = k + 1;
                while (row < size && a[row, k].IsZero)
                {
                    row++;
                }

                if (row == size)
                {
                    return Polynomial.Of(Rational.Zero);
                }

                for (int j = k; j < size; j++)
                {
                    (a[k, j], a[row, j]) = (a[row, j], a[k, j]);
                }

                negate = !negate;
            }

            for (int i = k + 1; i < size; i++)
            {
                for (int j = k + 1; j < size; j++)
                {
                    a[i, j] = (a[i, j] * a[k, k] - a[i, k] * a[k, j]) / previous;
                }
            }

            previous = a[k, k];
        }

        var last = a[size - 1, size - 1];
        return negate ? -last : last;
    }

    // Evaluates numerator and denominator with the real roots at c. Zero and sign are proven by Real (separation bounds for
    // algebraic numbers), so null means undecided, never a guess. For an exact root c of the norm the product of N over all
    // values of the two roots is zero: if every other factor is proven nonzero, the factor with the real roots is zero.
    private static Verdict? CheckTwo(Expression c, TwoRadicals e, bool isRootOfNorm)
    {
        const int digits = 100;
        try
        {
            var x = c.ToReal();

            Real At(Polynomial<Rational> f)
            {
                var sum = Real.Zero;
                for (int k = f.Degree; k >= 0; k--)
                {
                    sum = sum * x + Real.Of(f[k]);
                }

                return sum;
            }

            Real? RootOf(Polynomial<Rational> radicand, int index, out bool undecided)
            {
                var value = At(radicand);
                undecided = !Real.TryCompare(value, Real.Zero, digits, out int sign);
                if (undecided || index % 2 == 0 && sign < 0)
                {
                    return null;
                }

                return sign == 0 ? Real.Zero : Real.Root(value, index);
            }

            var r = RootOf(e.P, e.N, out bool first);
            var s = RootOf(e.Q, e.M, out bool second);
            if (r is null || s is null)
            {
                // a proven negative radicand of an even root excludes the point, whatever the other one does
                return r is null && !first || s is null && !second ? Verdict.NotReal : null;
            }

            int? SignOf(Polynomial<Rational>[,] parts)
            {
                var sum = Real.Zero;
                var power = Real.One;
                for (int i = 0; i < e.N; i++)
                {
                    var term = power;
                    for (int j = 0; j < e.M; j++)
                    {
                        if (!parts[i, j].IsZero)
                        {
                            sum += At(parts[i, j]) * term;
                        }

                        term *= s;
                    }

                    power *= r;
                }

                return Real.TryCompare(sum, Real.Zero, digits, out int sign) ? sign : null;
            }

            // N(omega^a r, eta^b s) for the primitive roots of unity omega, eta: real or imaginary part proven nonzero
            bool IsNonZeroAt(int a, int b)
            {
                Real re = Real.Zero, im = Real.Zero;
                var power = Real.One;
                for (int i = 0; i < e.N; i++)
                {
                    var term = power;
                    for (int j = 0; j < e.M; j++)
                    {
                        if (!e.Numerator[i, j].IsZero)
                        {
                            var value = At(e.Numerator[i, j]) * term;
                            var (sin, cos) = Real.SinCosPi(Real.Of(new Rational(2 * a * i, e.N) + new Rational(2 * b * j, e.M)));
                            re += value * cos;
                            im += value * sin;
                        }

                        term *= s;
                    }

                    power *= r;
                }

                return Real.TryCompare(re, Real.Zero, digits, out int sign) && sign != 0
                    || Real.TryCompare(im, Real.Zero, digits, out sign) && sign != 0;
            }

            bool OthersAreNonZero()
            {
                for (int k = 1; k < e.N * e.M; k++)
                {
                    if (!IsNonZeroAt(k / e.M, k % e.M))
                    {
                        return false;
                    }
                }

                return true;
            }

            if ((SignOf(e.Numerator) ?? (isRootOfNorm && OthersAreNonZero() ? 0 : null)) is not { } top)
            {
                return null;
            }

            if (top != 0)
            {
                return Verdict.Extraneous;
            }

            if (e.Denominator is null)
            {
                return Verdict.Solution;
            }

            return SignOf(e.Denominator) is not { } bottom ? null : bottom == 0 ? Verdict.Pole : Verdict.Solution;
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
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
