using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

/// <summary>The outcome of the Routh test of a polynomial: the array, the sign changes of its first column and the root count per half plane.</summary>
/// <param name="Degree">The degree $n$ of the tested polynomial.</param>
/// <param name="Rows">The array rows from $s^{n}$ down to $s^{0}$ (a row may contain the symbol <c>epsilon</c> of the zero-pivot rule).</param>
/// <param name="FirstColumn">The first entry of every row.</param>
/// <param name="SignChanges">The number of sign changes in the first column (with $\varepsilon \to 0^{+}$).</param>
/// <param name="RightHalfPlaneRoots">Roots with positive real part, counted with multiplicity.</param>
/// <param name="ImaginaryAxisRoots">Roots on the imaginary axis (including the origin), counted with multiplicity.</param>
/// <param name="LeftHalfPlaneRoots">Roots with negative real part, counted with multiplicity.</param>
/// <param name="AuxiliaryPolynomial">The auxiliary polynomial of the first all-zero row (its roots are symmetric about the origin), or <c>null</c>.</param>
/// <param name="UsedEpsilon">Whether a zero pivot had to be replaced by the symbol $\varepsilon$.</param>
public sealed partial record RouthResult(
    int Degree,
    IReadOnlyList<IReadOnlyList<Expression>> Rows,
    ImmutableArray<Expression> FirstColumn,
    int SignChanges,
    int RightHalfPlaneRoots,
    int ImaginaryAxisRoots,
    int LeftHalfPlaneRoots,
    Polynomial<Rational>? AuxiliaryPolynomial,
    bool UsedEpsilon)
{
    /// <summary>Whether all roots lie in the open left half plane (asymptotic stability).</summary>
    public bool IsStable => RightHalfPlaneRoots == 0 && ImaginaryAxisRoots == 0;

    /// <summary>
    /// Whether the roots were counted with a Cauchy index instead of the array, because the $\varepsilon$ rule was followed by a second
    /// zero pivot or a zero row, or was used while $p$ has roots in pairs $r, -r$. <see cref="Rows"/> and <see cref="FirstColumn"/> then end
    /// where the array broke down (if it did),
    /// <see cref="SignChanges"/> is set to <see cref="RightHalfPlaneRoots"/> and <see cref="AuxiliaryPolynomial"/> is
    /// $\gcd(p(s), p(-s))$ (or <c>null</c> when that is constant).
    /// </summary>
    public bool UsedCauchyIndex { get; init; }
}

/// <summary>
/// The Routh–Hurwitz stability criterion, exact over $\mathbb{Q}$ and with one symbolic gain.
/// </summary>
/// <remarks>
/// For $p(s) = a_n s^n + \dots + a_0$ the first two array rows hold $a_n, a_{n-2}, \dots$ and $a_{n-1}, a_{n-3}, \dots$, and
/// every further entry is $r_{i,j} = (r_{i-1,0}\,r_{i-2,j+1} - r_{i-2,0}\,r_{i-1,j+1}) / r_{i-1,0}$. The number of sign changes in the
/// first column is the number of roots in the open right half plane; $p$ is stable exactly when there is none and the
/// column has no zero. A zero pivot in a row that is not zero is replaced by $\varepsilon \to 0^{+}$ (all entries stay
/// exact rational functions of $\varepsilon$); an all-zero row is replaced by the derivative of the auxiliary polynomial
/// built from the row above, whose roots are the (symmetric) roots of $p$ that are not separated by the axis.
/// When the $\varepsilon$ rule is followed by a second zero pivot or a zero row, or is used while $p$ has roots in pairs $\pm r$,
/// <see cref="Analyze(Polynomial{Rational})"/> counts the roots
/// exactly without the array: $g = \gcd(p(s), p(-s))$ collects the roots that occur in pairs $\pm r$, and $p/g$ has no root on the
/// axis, so the Cauchy index of $\operatorname{Im}/\operatorname{Re}$ of $(p/g)(i\omega)$, evaluated with a Sturm chain, gives its split.
/// </remarks>
public static partial class Routh
{
    /// <summary>Runs the Routh test on the polynomial with coefficients $c_k$ of $s^{k}$ (ascending, as <see cref="Polynomial{T}"/> stores them).</summary>
    public static RouthResult Analyze(Polynomial<Rational> polynomial)
    {
        ArgumentNullException.ThrowIfNull(polynomial);
        if (polynomial.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no Routh array.", nameof(polynomial));
        }

        var p = polynomial.LeadingCoefficient.IsNegative ? -polynomial : polynomial;
        Steps.AddFormula("Polynomial to test", p.ToLatex("s"));
        var coefficients = Enumerable.Range(0, p.Degree + 1).Select(k => Rf.Of(p[p.Degree - k])).ToArray();
        var raw = Build(coefficients, symbolic: false);
        // the epsilon rule miscounts roots on the axis when p also has roots in pairs r, -r
        return raw.BrokeDown || (raw.UsedEpsilon && !PairedPart(p).IsConstant) ? CountByCauchyIndex(p, raw) : Evaluate(raw);
    }

    /// <summary>Runs the Routh test on an expression that is a polynomial in <paramref name="s"/> with rational coefficients.</summary>
    public static RouthResult Analyze(Expression polynomial, VariableExpression s)
    {
        ArgumentNullException.ThrowIfNull(polynomial);
        if (!Polynomial.TryFrom(polynomial, s, out var p))
        {
            throw new ArgumentException($"{polynomial} is not a polynomial in {s.Name} with rational coefficients.", nameof(polynomial));
        }

        return Analyze(p);
    }

    /// <summary>
    /// The set of gains $K$ for which the polynomial $p(s, K)$ has all its roots in the open left half plane.
    /// <paramref name="characteristic"/> must be a polynomial in $s$ whose coefficients are polynomials in $K$ with rational coefficients.
    /// </summary>
    /// <remarks>
    /// A first-column entry that vanishes for every $K$ means a vanishing Hurwitz minor for every $K$, so no gain gives a stable polynomial
    /// and the result is empty (this also covers a coefficient that is zero for every $K$).
    /// </remarks>
    public static IntervalSet StabilityRange(Expression characteristic, VariableExpression s, VariableExpression k)
    {
        ArgumentNullException.ThrowIfNull(characteristic);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(k);
        return SymbolIsolation.Distinct([characteristic], [s, k], (e, v) => StabilityRangeDistinct(e[0], v[0], v[1]));
    }

    private static IntervalSet StabilityRangeDistinct(Expression characteristic, VariableExpression s, VariableExpression k)
    {
        // Anything but a polynomial in s would never differentiate to zero, so reject it before the loop.
        if (!IsPolynomialIn(characteristic, s.Name))
        {
            throw new ArgumentException($"The characteristic polynomial must be a polynomial in {s.Name}.", nameof(characteristic));
        }
        // coefficient of s^i: the i-th derivative at s = 0 divided by i!
        var coefficients = new List<Polynomial<Rational>>();
        var derivative = characteristic;
        Rational factorial = Rational.One;
        for (int i = 0; i < 64; i++)
        {
            var c = derivative.Substitute(s.Name, Expression.Constant(Rational.Zero)).Tidy() / Expression.Constant(factorial);
            if (!Polynomial.TryFrom(c.Tidy(), k, out var ck))
            {
                throw new ArgumentException($"The coefficient of {s.Name}^{i} is not a polynomial in {k.Name} with rational coefficients.", nameof(characteristic));
            }

            coefficients.Add(ck);
            derivative = DifferentialCalculus.Differentiate(derivative, s).Tidy();
            if (derivative.IsZero)
            {
                break;
            }

            factorial *= new Rational(i + 1);
        }
        return StabilityRange(coefficients);
    }

    /// <summary>
    /// The set of gains $K$ with a stable polynomial $\sum_i c_i(K)\,s^{i}$, the coefficients $c_i$ being polynomials in $K$ (ascending in $i$).
    /// </summary>
    public static IntervalSet StabilityRange(IReadOnlyList<Polynomial<Rational>> coefficients)
    {
        ArgumentNullException.ThrowIfNull(coefficients);
        int n = coefficients.Count - 1;
        while (n >= 0 && coefficients[n].IsZero)
        {
            n--;
        }

        if (n < 0)
        {
            throw new ArgumentException("All coefficients are zero.", nameof(coefficients));
        }

        var rf = Enumerable.Range(0, n + 1).Select(i => new Rf(coefficients[n - i], Polynomial.Of(1))).ToArray();

        // Delta_j = e_0 e_1 ... e_j (the Hurwitz minors times a_n) are polynomials in K; the polynomial is stable iff all have the sign pattern
        // of a stable array, and the sign of every Delta_j is constant between consecutive real roots, so one exact test per gap decides.
        List<PolynomialRoot> critical = [];
        using (Steps.Section("Routh array with the gain K as a symbol"))
        {
            var raw = Build(rf, symbolic: true);
            if (raw.NeverStable)
            {
                Steps.Add("A first-column entry is zero for every K (a Hurwitz minor vanishes identically): no gain makes the polynomial stable");
                return IntervalSet.Empty;
            }
            var product = Rf.Of(Rational.One);
            for (int j = 0; j < raw.Rows.Count; j++)
            {
                product *= raw.Rows[j][0];
                foreach (var part in new[] { product.Num, product.Den })
                {
                    if (part.IsConstant)
                    {
                        continue;
                    }

                    critical.AddRange(PolynomialRoots.Roots(part.Coefficients).Where(r => r.IsReal));
                }
            }
        }
        critical.Sort((a, b) => a.Real.CompareTo(b.Real));
        var points = new List<PolynomialRoot>();
        foreach (var r in critical)
        {
            if (points.Count == 0 || points[^1].Real + points[^1].ErrorBound + r.ErrorBound < r.Real)
            {
                points.Add(r);
            }
        }

        Steps.Add($"Critical gains (roots of the first-column products): {(points.Count == 0 ? "none" : string.Join(", ", points.Select(r => r.Value.ToString())))}");

        var intervals = new List<RealInterval>();
        for (int g = 0; g <= points.Count; g++)
        {
            Rational sample = points.Count == 0 ? Rational.Zero
                : g == 0 ? points[0].Real - Rational.One
                : g == points.Count ? points[^1].Real + Rational.One
                : (points[g - 1].Real + points[g].Real) / new Rational(2);
            var numeric = Polynomial<Rational>.Create(Polynomial.Of(1).Domain, Enumerable.Range(0, n + 1).Select(i => coefficients[i].Evaluate(sample)));
            bool stable;
            using (Steps.Suppress())
            {
                stable = Analyze(numeric).IsStable;
            }

            Steps.Add($"Test gain K = {sample} between the critical gains: {(stable ? "stable" : "not stable")}");
            if (!stable)
            {
                continue;
            }

            intervals.Add(points.Count == 0 ? RealInterval.All
                : g == 0 ? RealInterval.LessThan(points[0].Value)
                : g == points.Count ? RealInterval.GreaterThan(points[^1].Value)
                : RealInterval.Open(points[g - 1].Value, points[g].Value));
        }
        var result = IntervalSet.Of(intervals);
        Steps.AddFormula("Stability range of K", result.ToLatex());
        return result;
    }

    private sealed class RawArray
    {
        public required int Degree { get; init; }
        public required List<Rf[]> Rows { get; init; }
        public Polynomial<Rational>? Auxiliary { get; set; }
        public int AuxiliaryRow { get; set; } = -1;
        public bool UsedEpsilon { get; set; }
        public bool NeverStable { get; set; }
        /// <summary>The array cannot be continued; only the first <see cref="ValidRows"/> rows are meaningful.</summary>
        public bool BrokeDown => ValidRows >= 0;
        public int ValidRows { get; set; } = -1;
    }

    private static RawArray Build(Rf[] a, bool symbolic)
    {
        int n = a.Length - 1;
        int width = n / 2 + 1;
        var rows = new List<Rf[]>();
        for (int i = 0; i <= n; i++)
        {
            rows.Add(Enumerable.Repeat(Rf.Zero, width).ToArray());
        }

        for (int j = 0; j < width; j++)
        {
            if (2 * j <= n)
            {
                rows[0][j] = a[2 * j];
            }

            if (2 * j + 1 <= n)
            {
                rows[1][j] = a[2 * j + 1];
            }
        }
        var raw = new RawArray { Degree = n, Rows = rows };
        for (int i = 2; i <= n + 1; i++)
        {
            int last = i - 1;   // the row whose validity is settled before the next one is computed
            if (rows[last].All(x => x.IsZero))
            {
                if (symbolic) { raw.NeverStable = true; return raw; }
                int power = n - (last - 1);   // power of the row above
                var above = rows[last - 1];
                var coefficients = new Rational[power + 1];
                for (int j = 0; 2 * j <= power; j++)
                {
                    if (!above[j].IsConstant) { raw.ValidRows = last; return raw; }
                    coefficients[power - 2 * j] = above[j].Num[0];
                }
                var aux = Polynomial<Rational>.Create(Polynomial.Of(1).Domain, coefficients);
                if (raw.Auxiliary is null) { raw.Auxiliary = aux; raw.AuxiliaryRow = last - 1; }
                Steps.AddFormula($"Zero row s^{{{n - last}}}: auxiliary polynomial from the row above", aux.ToLatex("s"));
                for (int j = 0; power - 2 * j > 0; j++)
                {
                    rows[last][j] = above[j] * Rf.Of(new Rational(power - 2 * j));
                }

                Steps.Add($"Replace the zero row by the derivative of the auxiliary polynomial {aux.Derivative().ToString("s")}");
            }
            if (i > n)
            {
                break;
            }

            var prev = rows[last];
            var prevPrev = rows[last - 1];
            if (prev[0].IsZero)
            {
                if (symbolic) { raw.NeverStable = true; return raw; }
                if (raw.UsedEpsilon) { raw.ValidRows = last; return raw; }
                prev[0] = Rf.Parameter;
                raw.UsedEpsilon = true;
                Steps.Add($"Zero pivot in the row of s^{n - last}: replace it by epsilon > 0, epsilon -> 0");
            }
            var pivot = prev[0];
            for (int j = 0; j < width - 1; j++)
            {
                rows[i][j] = (pivot * prevPrev[j + 1] - prevPrev[0] * prev[j + 1]) / pivot;
            }

            if (Steps.IsRecording)
            {
                Steps.Add($"Row of s^{n - i}: " + string.Join(", ", rows[i].Take(width - 1).Where(x => !x.IsZero).Select(x => x.ToExpression("epsilon").ToString())));
            }
        }
        return raw;
    }

    private static RouthResult Evaluate(RawArray raw)
    {
        int n = raw.Degree;
        var signs = raw.Rows.Select(r => r[0].SignAtZeroPlus()).ToArray();
        int Changes(int from)
        {
            int c = 0;
            for (int i = from; i < signs.Length - 1; i++)
            {
                if (signs[i] * signs[i + 1] < 0)
                {
                    c++;
                }
            }

            return c;
        }
        int rhp = Changes(0);
        int imaginary = 0;
        if (raw.Auxiliary is { } aux)
        {
            imaginary = aux.Degree - 2 * Changes(raw.AuxiliaryRow);
        }
        // A zero in the first column that is not a replaced pivot cannot occur after the zero-row rule; guard anyway.
        int left = n - rhp - imaginary;
        var rows = raw.Rows.Select(r => (IReadOnlyList<Expression>)[.. r.Select(x => x.ToExpression("epsilon"))]).ToArray();
        var result = new RouthResult(n, rows, [.. rows.Select(r => r[0])], rhp, rhp, imaginary, left, raw.Auxiliary, raw.UsedEpsilon);
        Steps.Add($"Sign changes in the first column: {rhp}; roots in the right half plane: {rhp}, on the imaginary axis: {imaginary}, in the left half plane: {left}");
        Steps.Add(result.IsStable ? "All roots lie in the open left half plane: stable" : "Not stable");
        return result;
    }

    /// <summary>Exact root count per half plane without the array, for a polynomial with positive leading coefficient.</summary>
    private static RouthResult CountByCauchyIndex(Polynomial<Rational> p, RawArray raw)
    {
        var g = PairedPart(p);
        var q = p / g;
        Steps.Add("The array cannot decide this case after the epsilon rule: count the roots with a Cauchy index instead");
        Steps.AddFormula("Roots in pairs r, -r: g(s) = gcd(p(s), p(-s))", g.ToLatex("s"));

        // g(s) = s^m h(s^2): a root on the axis is s = 0, or s^2 = x for a root x < 0 of h (two roots each)
        int m = 0;
        while (g[m].IsZero)
        {
            m++;
        }

        var h = Polynomial<Rational>.Create(p.Domain, Enumerable.Range(0, (g.Degree - m) / 2 + 1).Select(k => g[m + 2 * k]));
        int imaginary = m;
        // repeating with gcd(d, d') counts every root with its multiplicity
        for (var d = h; d.Degree > 0;)
        {
            var (chain, last) = SturmChain(d, d.Derivative());
            imaginary += 2 * (SignVariations(chain, x => x.Degree % 2 == 0 ? x.LeadingCoefficient : -x.LeadingCoefficient)
                - SignVariations(chain, x => x[0]));
            d = last.MakeMonic();
        }

        var (re, im) = OnImaginaryAxis(q);
        int leftMinusRight = LeftMinusRight(re, im, q.Degree);

        int paired = (g.Degree - imaginary) / 2;
        int right = (q.Degree - leftMinusRight) / 2 + paired;
        int left = p.Degree - right - imaginary;
        var rows = raw.Rows.Take(raw.BrokeDown ? raw.ValidRows : raw.Rows.Count).Select(r => (IReadOnlyList<Expression>)[.. r.Select(x => x.ToExpression("epsilon"))]).ToArray();
        var result = new RouthResult(p.Degree, rows, [.. rows.Select(r => r[0])], right, right, imaginary, left, g.IsConstant ? null : g, raw.UsedEpsilon)
        {
            UsedCauchyIndex = true,
        };
        Steps.Add($"Roots in the right half plane: {right}, on the imaginary axis: {imaginary}, in the left half plane: {left}");
        Steps.Add(result.IsStable ? "All roots lie in the open left half plane: stable" : "Not stable");
        return result;
    }

    /// <summary>The real polynomials $R$, $I$ with $q(j\omega) = R(\omega) + jI(\omega)$.</summary>
    internal static (Polynomial<Rational> Re, Polynomial<Rational> Im) OnImaginaryAxis(Polynomial<Rational> q) =>
        (Polynomial<Rational>.Create(q.Domain, Enumerable.Range(0, q.Degree + 1).Select(k => k % 4 == 0 ? q[k] : k % 4 == 2 ? -q[k] : Rational.Zero)),
        Polynomial<Rational>.Create(q.Domain, Enumerable.Range(0, q.Degree + 1).Select(k => k % 4 == 1 ? q[k] : k % 4 == 3 ? -q[k] : Rational.Zero)));

    /// <summary>
    /// The number of roots in the left minus that in the right half plane of a polynomial of the given degree without roots on the
    /// imaginary axis: the argument of $q(j\omega)$ changes by $\pi$ times it over the real line.
    /// </summary>
    internal static int LeftMinusRight(Polynomial<Rational> re, Polynomial<Rational> im, int degree)
    {
        int Index(Polynomial<Rational> numerator, Polynomial<Rational> denominator)
        {
            var chain = SturmChain(denominator, numerator).Chain;
            return SignVariations(chain, x => x.Degree % 2 == 0 ? x.LeadingCoefficient : -x.LeadingCoefficient)
                - SignVariations(chain, x => x.LeadingCoefficient);
        }

        return degree % 2 == 0 ? -Index(im, re) : Index(re, im);
    }

    /// <summary>The monic $\gcd(p(s), p(-s))$: the roots of $p$ that occur in pairs $r, -r$.</summary>
    internal static Polynomial<Rational> PairedPart(Polynomial<Rational> p)
    {
        var mirrored = Polynomial<Rational>.Create(p.Domain, Enumerable.Range(0, p.Degree + 1).Select(k => k % 2 == 0 ? p[k] : -p[k]));
        return SturmChain(p, mirrored).Last.MakeMonic();
    }

    /// <summary>The Sturm chain $a, b, -(a \bmod b), \dots$ and its last nonzero member, a greatest common divisor of $a$ and $b$.</summary>
    internal static (List<Polynomial<Rational>> Chain, Polynomial<Rational> Last) SturmChain(Polynomial<Rational> a, Polynomial<Rational> b)
    {
        List<Polynomial<Rational>> chain = [a];
        while (!b.IsZero)
        {
            chain.Add(b);
            (a, b) = (b, -(a % b));
        }
        return (chain, chain[^1]);
    }

    internal static int SignVariations(List<Polynomial<Rational>> chain, Func<Polynomial<Rational>, Rational> value)
    {
        int changes = 0, previous = 0;
        foreach (var member in chain)
        {
            var v = value(member);
            if (v.IsZero)
            {
                continue;
            }

            int sign = v.IsNegative ? -1 : 1;
            if (previous * sign < 0)
            {
                changes++;
            }

            previous = sign;
        }
        return changes;
    }

    /// <summary>True when <paramref name="e"/> is built from sums, products, negations and non-negative integer powers of anything free of <paramref name="name"/> and <paramref name="name"/> itself.</summary>
    private static bool IsPolynomialIn(Expression e, string name)
    {
        if (!e.GetVariables().Contains(name))
        {
            return true;
        }

        return e switch
        {
            VariableExpression => true,
            AddExpression a => IsPolynomialIn(a.Left, name) && IsPolynomialIn(a.Right, name),
            SubtractExpression d => IsPolynomialIn(d.Left, name) && IsPolynomialIn(d.Right, name),
            MultiplyExpression m => IsPolynomialIn(m.Left, name) && IsPolynomialIn(m.Right, name),
            NegateExpression n => IsPolynomialIn(n.Operand, name),
            PowerExpression { Exponent: ConstantExpression { Value: var q } } p
                => q.Denominator.IsOne && q.Numerator.Sign >= 0 && IsPolynomialIn(p.Base, name),
            _ => false,
        };
    }
}
