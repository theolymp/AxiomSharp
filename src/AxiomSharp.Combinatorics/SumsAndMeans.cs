using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Combinatorics;

/// <summary>
/// Closed forms and evaluation of finite sums and products with exact <see cref="Rational"/> arithmetic.
/// </summary>
public static partial class FiniteSums
{
    /// <summary>
    /// Sum of an arithmetic progression $a_1 + (a_1 + d) + \dots + (a_1 + (n-1)d) = \frac{n}{2}\bigl(2a_1 + (n-1)d\bigr)$.
    /// </summary>
    public static Rational Arithmetic(Rational first, Rational difference, int n)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        var result = new Rational(n) * (2 * first + (n - 1) * difference) / 2;
        Steps.AddFormula("Arithmetic series", $@"s_{{{n}}} = \frac{{n}}{{2}}\,(2a_1 + (n-1)d) = {result}", rule: "arithmetic series");
        return result;
    }

    /// <summary>
    /// Sum of a geometric progression $a_1 + a_1 q + \dots + a_1 q^{n-1} = a_1 \frac{1-q^n}{1-q}$ ($q \ne 1$;
    /// for $q = 1$ the sum is $n a_1$).
    /// </summary>
    public static Rational Geometric(Rational first, Rational ratio, int n)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        var result = ratio == Rational.One
            ? first * n
            : first * (Rational.One - Rational.Pow(ratio, n)) / (Rational.One - ratio);
        Steps.AddFormula("Geometric series", $@"s_{{{n}}} = a_1\,\frac{{1-q^n}}{{1-q}} = {result}", rule: "geometric series");
        return result;
    }

    /// <summary>
    /// Sum of the infinite geometric series $\sum_{k \ge 0} a q^k = \frac{a}{1-q}$, convergent for $\lvert q \rvert \lt 1$.
    /// </summary>
    /// <exception cref="ArgumentException">$\lvert q \rvert \ge 1$ and $a \ne 0$: the series diverges.</exception>
    public static Rational InfiniteGeometric(Rational first, Rational ratio)
    {
        if (first.IsZero)
        {
            return Rational.Zero;
        }

        if (Rational.Abs(ratio) >= Rational.One)
        {
            throw new ArgumentException("The geometric series converges only for |q| < 1", nameof(ratio));
        }

        var result = first / (Rational.One - ratio);
        Steps.AddFormula("Infinite geometric series", $@"\sum_{{k \ge 0}} a q^k = \frac{{a}}{{1-q}} = {result}", rule: "geometric series");
        return result;
    }

    /// <summary>
    /// Bernoulli numbers $B_0, \dots, B_{m-1}$ with the convention $B_1 = -\tfrac12$, from the recurrence
    /// $\sum_{j=0}^{m} \binom{m+1}{j} B_j = 0$ for $m \ge 1$.
    /// </summary>
    public static Rational[] BernoulliNumbers(int count)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var b = new Rational[count];
        for (int m = 0; m < count; m++)
        {
            if (m == 0) { b[0] = Rational.One; continue; }
            var sum = Rational.Zero;
            for (int j = 0; j < m; j++)
            {
                sum += new Rational(Combinatorics.BinomialCoefficient(m + 1, j)) * b[j];
            }

            b[m] = -sum / (m + 1);
        }
        return b;
    }

    /// <summary>
    /// Coefficients (ascending powers of $n$) of the polynomial $S_p(n) = \sum_{k=1}^{n} k^p$ by Faulhaber's formula
    /// $S_p(n) = \frac{1}{p+1}\sum_{j=0}^{p} \binom{p+1}{j} B_j^{+}\, n^{p+1-j}$, where $B_1^{+} = +\tfrac12$.
    /// </summary>
    public static Rational[] PowerSumPolynomial(int p)
    {
        if (p < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(p));
        }

        var b = BernoulliNumbers(p + 1);
        var coefficients = new Rational[p + 2];
        Array.Fill(coefficients, Rational.Zero);
        for (int j = 0; j <= p; j++)
        {
            var bj = j == 1 ? -b[1] : b[j];
            coefficients[p + 1 - j] = new Rational(Combinatorics.BinomialCoefficient(p + 1, j)) * bj / (p + 1);
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Faulhaber polynomial for p = {p}",
                $@"S_{{{p}}}(n) = " + string.Join(" + ", Enumerable.Range(0, p + 2).Reverse()
                    .Where(i => !coefficients[i].IsZero)
                    .Select(i => $"{LatexFormatter.Format(coefficients[i])}\\,n^{{{i}}}")), rule: "Faulhaber formula");
        }

        return coefficients;
    }

    /// <summary>Power sum $\sum_{k=1}^{n} k^p$ evaluated through <see cref="PowerSumPolynomial"/>.</summary>
    public static Rational PowerSum(int p, int n)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        var c = PowerSumPolynomial(p);
        var result = Rational.Zero;
        for (int i = c.Length - 1; i >= 0; i--)
        {
            result = result * n + c[i]; // Horner
        }

        return result;
    }

    /// <summary>
    /// Evaluates $\sum_{k=\text{from}}^{\text{to}} f(k)$ term by term (the expression is compiled once). An empty
    /// range gives $0$. One step is recorded per term.
    /// </summary>
    public static Rational Sum(Expression f, Expression variable, int from, int to, EvaluationContext? context = null)
    {
        var compiled = f.Compile(context ?? EvaluationContext.Empty, NameOf(variable));
        var total = Rational.Zero;
        for (int k = from; k <= to; k++)
        {
            var term = compiled.Invoke(k);
            total += term;
            if (Steps.IsRecording)
            {
                Steps.AddValue($"Term k = {k}", $"f({k})", term);
            }
        }
        Steps.AddValue("Sum", @"\sum f(k)", total);
        return total;
    }

    private static string NameOf(Expression variable) => variable is VariableExpression v
        ? v.Name
        : throw new ArgumentException("The summation index must be a variable", nameof(variable));

    /// <summary>Evaluates $\prod_{k=\text{from}}^{\text{to}} f(k)$; an empty range gives $1$.</summary>
    public static Rational Product(Expression f, Expression variable, int from, int to, EvaluationContext? context = null)
    {
        var compiled = f.Compile(context ?? EvaluationContext.Empty, NameOf(variable));
        var total = Rational.One;
        for (int k = from; k <= to; k++)
        {
            var factor = compiled.Invoke(k);
            total *= factor;
            if (Steps.IsRecording)
            {
                Steps.AddValue($"Factor k = {k}", $"f({k})", factor);
            }
        }
        Steps.AddValue("Product", @"\prod f(k)", total);
        return total;
    }
}

/// <summary>The four classical means of positive numbers; see <see cref="Means.Chain"/>.</summary>
/// <param name="Harmonic">$H = n / \sum 1/x_i$.</param>
/// <param name="Geometric">$G = (\prod x_i)^{1/n}$, exact if the product is a perfect $n$-th power.</param>
/// <param name="Arithmetic">$A = \frac1n \sum x_i$.</param>
/// <param name="Quadratic">$Q = \sqrt{\frac1n \sum x_i^2}$, exact if the radicand is a perfect square.</param>
/// <param name="IsOrdered">Whether $H \le G \le A \le Q$ holds (decided exactly, without roots).</param>
/// <param name="AllEqual">Whether all numbers are equal, the only case of equality.</param>
public sealed record MeanChain(Rational Harmonic, Rational Geometric, Rational Arithmetic, Rational Quadratic,
    bool IsOrdered, bool AllEqual);

/// <summary>
/// Means of positive rational numbers and the inequalities between them. Arithmetic, harmonic and the radicands of the
/// geometric and quadratic mean are exact rationals; roots are exact for perfect powers and accurate to
/// <see cref="EvaluationContext.Digits"/> otherwise.
/// </summary>
public static class Means
{
    private static void Require(IReadOnlyList<Rational> x, bool positive)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Count == 0)
        {
            throw new ArgumentException("At least one value is required", nameof(x));
        }

        if (positive && x.Any(v => !v.IsPositive))
        {
            throw new ArgumentException("All values must be positive", nameof(x));
        }
    }

    /// <summary>Arithmetic mean $A = \frac{1}{n}\sum x_i$.</summary>
    public static Rational Arithmetic(IReadOnlyList<Rational> x)
    {
        Require(x, false);
        var sum = Rational.Zero;
        foreach (var v in x)
        {
            sum += v;
        }

        var mean = sum / x.Count;
        Steps.AddValue("Arithmetic mean", @"A", mean);
        return mean;
    }

    /// <summary>Weighted arithmetic mean $\sum w_i x_i / \sum w_i$ (weights positive).</summary>
    public static Rational WeightedArithmetic(IReadOnlyList<Rational> x, IReadOnlyList<Rational> weights)
    {
        Require(x, false);
        if (weights.Count != x.Count)
        {
            throw new ArgumentException("One weight per value is required", nameof(weights));
        }

        if (weights.Any(w => !w.IsPositive))
        {
            throw new ArgumentException("Weights must be positive", nameof(weights));
        }

        Rational num = Rational.Zero, den = Rational.Zero;
        for (int i = 0; i < x.Count; i++) { num += weights[i] * x[i]; den += weights[i]; }
        var mean = num / den;
        Steps.AddValue("Weighted mean", @"\bar x_w", mean);
        return mean;
    }

    /// <summary>Harmonic mean $H = n / \sum 1/x_i$ (values positive).</summary>
    public static Rational Harmonic(IReadOnlyList<Rational> x)
    {
        Require(x, true);
        var sum = Rational.Zero;
        foreach (var v in x)
        {
            sum += Rational.One / v;
        }

        var mean = x.Count / sum;
        Steps.AddValue("Harmonic mean", @"H", mean);
        return mean;
    }

    /// <summary>Geometric mean $G = \sqrt[n]{x_1 \cdots x_n}$ (values positive).</summary>
    public static Rational Geometric(IReadOnlyList<Rational> x, EvaluationContext? context = null)
    {
        Require(x, true);
        var product = Rational.One;
        foreach (var v in x)
        {
            product *= v;
        }

        var mean = RationalMath.Root(product, x.Count, (context ?? EvaluationContext.Empty).Digits);
        Steps.AddValue("Geometric mean", @"G", mean, approximate: !IsPerfectPower(product, x.Count));
        return mean;
    }

    /// <summary>Quadratic mean (root mean square) $Q = \sqrt{\frac1n \sum x_i^2}$.</summary>
    public static Rational Quadratic(IReadOnlyList<Rational> x, EvaluationContext? context = null)
    {
        Require(x, false);
        var radicand = MeanSquare(x);
        var mean = RationalMath.Sqrt(radicand, (context ?? EvaluationContext.Empty).Digits);
        Steps.AddValue("Quadratic mean", @"Q", mean, approximate: !IsPerfectPower(radicand, 2));
        return mean;
    }

    /// <summary>
    /// Power mean $M_p = \bigl(\frac1n \sum x_i^p\bigr)^{1/p}$ for an integer $p \ne 0$ (values positive);
    /// $M_{-1} = H$, $M_1 = A$, $M_2 = Q$. It is non-decreasing in $p$.
    /// </summary>
    public static Rational Power(IReadOnlyList<Rational> x, int p, EvaluationContext? context = null)
    {
        Require(x, true);
        if (p == 0)
        {
            return Geometric(x, context); // limit p -> 0
        }

        var sum = Rational.Zero;
        foreach (var v in x)
        {
            sum += Rational.Pow(v, p);
        }

        var radicand = sum / x.Count;
        int digits = (context ?? EvaluationContext.Empty).Digits;
        return p > 0
            ? RationalMath.Root(radicand, p, digits)
            : Rational.One / RationalMath.Root(radicand, -p, digits);
    }

    /// <summary>
    /// Computes $H, G, A, Q$ and decides $H \le G \le A \le Q$ exactly: with $P = \prod x_i$ the comparisons
    /// $H^n \le P$, $P \le A^n$ and $A^2 \le \frac1n\sum x_i^2$ involve only rationals. Equality holds throughout
    /// exactly when all numbers are equal.
    /// </summary>
    public static MeanChain Chain(IReadOnlyList<Rational> x, EvaluationContext? context = null)
    {
        Require(x, true);
        int n = x.Count;
        using (Steps.Section("Means and their order"))
        {
            var h = Harmonic(x);
            var a = Arithmetic(x);
            var g = Geometric(x, context);
            var q = Quadratic(x, context);

            var product = Rational.One;
            foreach (var v in x)
            {
                product *= v;
            }

            bool hg = Rational.Pow(h, n) <= product;
            bool ga = product <= Rational.Pow(a, n);
            bool aq = a * a <= MeanSquare(x);
            Steps.AddFormula("Harmonic <= geometric", $@"H^{{n}} \le \prod x_i : {hg}", rule: "AM-GM-HM");
            Steps.AddFormula("Geometric <= arithmetic", $@"\prod x_i \le A^{{n}} : {ga}", rule: "AM-GM");
            Steps.AddFormula("Arithmetic <= quadratic", $@"A^2 \le \frac1n \sum x_i^2 : {aq}", rule: "QM-AM");
            return new MeanChain(h, g, a, q, hg && ga && aq, x.All(v => v == x[0]));
        }
    }

    private static Rational MeanSquare(IReadOnlyList<Rational> x)
    {
        var sum = Rational.Zero;
        foreach (var v in x)
        {
            sum += v * v;
        }

        return sum / x.Count;
    }

    private static bool IsPerfectPower(Rational r, int k) =>
        RationalMath.Root(r, k, 20) is var root && Rational.Pow(root, k) == r;
}

/// <summary>Elementary inequalities, decided exactly for rational data.</summary>
public static class Inequalities
{
    /// <summary>
    /// Cauchy-Schwarz inequality $\bigl(\sum a_i b_i\bigr)^2 \le \sum a_i^2 \cdot \sum b_i^2$. Returns both sides;
    /// equality holds exactly when the vectors are linearly dependent.
    /// </summary>
    public static (Rational Left, Rational Right, bool Holds) CauchySchwarz(IReadOnlyList<Rational> a, IReadOnlyList<Rational> b)
    {
        if (a.Count != b.Count)
        {
            throw new ArgumentException("The vectors must have equal length");
        }

        Rational dot = Rational.Zero, aa = Rational.Zero, bb = Rational.Zero;
        for (int i = 0; i < a.Count; i++) { dot += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
        var left = dot * dot;
        var right = aa * bb;
        Steps.AddFormula("Cauchy-Schwarz", $@"{LatexFormatter.Format(left)} \le {LatexFormatter.Format(right)}", rule: "Cauchy-Schwarz inequality");
        return (left, right, left <= right);
    }

    /// <summary>
    /// Bernoulli inequality $(1+x)^n \ge 1 + nx$ for $x \ge -1$ and integer $n \ge 0$. Returns both sides.
    /// </summary>
    public static (Rational Left, Rational Right, bool Holds) Bernoulli(Rational x, int n)
    {
        if (x < new Rational(-1))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "x must be at least -1");
        }

        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        var left = Rational.Pow(Rational.One + x, n);
        var right = Rational.One + n * x;
        Steps.AddFormula("Bernoulli inequality", $@"(1+x)^n = {LatexFormatter.Format(left)} \ge {LatexFormatter.Format(right)} = 1 + nx", rule: "Bernoulli inequality");
        return (left, right, left >= right);
    }

    /// <summary>
    /// Triangle inequality $\lvert \sum x_i \rvert \le \sum \lvert x_i \rvert$ for a list of numbers. Returns both sides.
    /// </summary>
    public static (Rational Left, Rational Right, bool Holds) Triangle(IReadOnlyList<Rational> x)
    {
        var sum = Rational.Zero;
        var abs = Rational.Zero;
        foreach (var v in x) { sum += v; abs += Rational.Abs(v); }
        return (Rational.Abs(sum), abs, Rational.Abs(sum) <= abs);
    }
}
