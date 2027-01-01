using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.SignalProcessing;

/// <summary>The stability class of a polynomial or filter with respect to the unit circle.</summary>
public enum Stability
{
    /// <summary>All roots lie strictly inside the unit circle.</summary>
    Stable,

    /// <summary>No root lies outside, but simple roots lie on the unit circle (bounded but not asymptotically stable).</summary>
    Marginal,

    /// <summary>A root lies outside the unit circle, or a repeated root on it.</summary>
    Unstable,
}

/// <summary>One inequality of the Jury test with its truth value.</summary>
public sealed record JuryCondition(string Description, bool Satisfied);

/// <summary>The result of the Jury test: the class, the conditions checked and the rows of the Jury table.</summary>
public sealed partial record JuryResult(Stability Stability, IReadOnlyList<JuryCondition> Conditions, IReadOnlyList<Rational[]> Table)
{
    /// <summary>Whether all roots lie strictly inside the unit circle.</summary>
    public bool IsStable => Stability == Stability.Stable;
}

/// <summary>The Jury stability criterion for polynomials in $z$: all roots inside the unit circle, exactly over $\mathbb{Q}$.</summary>
public static class Jury
{
    /// <summary>The largest degree accepted.</summary>
    public const int MaxDegree = 64;

    /// <summary>
    /// Tests $P(z) = a_n z^n + \dots + a_0$ ($a_n > 0$ after a sign change): all roots satisfy $|z| &lt; 1$ exactly when
    /// $P(1) > 0$, $(-1)^n P(-1) > 0$, $|a_0| &lt; a_n$ and, for $n \ge 3$, $|b_0| > |b_{n-1}|$ and so on for every row of the Jury table
    /// ($b_k = a_0 a_k - a_n a_{n-k}$, then the same rule on the new row).
    /// A failed inequality does not say how it fails. The class is then decided exactly: the roots on the circle are common roots of $P$ and
    /// $z^n P(1/z)$; their gcd $G$ must be squarefree with all roots on the circle (Sturm count of $Q$ on $(-2, 2)$ for
    /// $G(z) = z^m Q(z + 1/z)$) and $P/G$ must have all roots inside for <see cref="Stability.Marginal"/>; otherwise the class is
    /// <see cref="Stability.Unstable"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The zero polynomial or a degree above <see cref="MaxDegree"/>.</exception>
    public static JuryResult Analyze(Polynomial<Rational> polynomial)
    {
        ArgumentNullException.ThrowIfNull(polynomial);
        if (polynomial.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no stability class.", nameof(polynomial));
        }

        if (polynomial.Degree > MaxDegree)
        {
            throw new ArgumentException($"The degree is limited to {MaxDegree}.", nameof(polynomial));
        }

        int n = polynomial.Degree;
        var conditions = new List<JuryCondition>();
        var table = new List<Rational[]>();
        if (n == 0)
        {
            return new JuryResult(Stability.Stable, conditions, table);
        }

        if (polynomial.LeadingCoefficient.IsNegative)
        {
            polynomial = -polynomial;
        }

        using var section = Steps.Section("Jury test");
        Steps.AddFormula("Polynomial", $"P(z) = {polynomial.ToLatex("z")}");

        void Check(string description, bool ok)
        {
            conditions.Add(new JuryCondition(description, ok));
            Steps.Add($"{description}: {(ok ? "satisfied" : "violated")}");
        }

        var p1 = polynomial.Evaluate(Rational.One);
        var pm1 = polynomial.Evaluate(Rational.NegativeOne);
        if (n % 2 == 1)
        {
            pm1 = -pm1;
        }

        Check($"P(1) = {p1} > 0", p1.IsPositive);
        Check($"(-1)^{n} P(-1) = {pm1} > 0", pm1.IsPositive);
        var a0 = Rational.Abs(polynomial[0]);
        var an = polynomial.LeadingCoefficient;
        Check($"|a0| = {a0} < a{n} = {an}", a0 < an);

        var cur = polynomial.Coefficients.ToArray();
        table.Add(cur);
        while (cur.Length > 3)
        {
            int m = cur.Length - 1;
            var next = new Rational[m];
            for (int k = 0; k < m; k++)
            {
                next[k] = cur[0] * cur[k] - cur[m] * cur[m - k];
            }

            table.Add(next);
            Check($"|{next[0]}| > |{next[m - 1]}| (row of length {m})", Rational.Abs(next[0]) > Rational.Abs(next[m - 1]));
            cur = next;
        }

        var result = conditions.All(c => c.Satisfied) ? Stability.Stable : Classify(polynomial);
        Steps.Add($"Result: {result}");
        return new JuryResult(result, conditions, table);
    }

    /// <summary>Tests an expression that is a polynomial in <paramref name="z"/> with rational coefficients.</summary>
    /// <exception cref="ArgumentException">Not a polynomial in $z$ with rational coefficients.</exception>
    public static JuryResult Analyze(Expression polynomial, VariableExpression z)
    {
        ArgumentNullException.ThrowIfNull(polynomial);
        ArgumentNullException.ThrowIfNull(z);
        System.Collections.Immutable.ImmutableArray<Rational> c;
        try { c = PolynomialRoots.CoefficientsOf(polynomial, z); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new ArgumentException($"{polynomial} is not a polynomial in {z.Name} with rational coefficients.", nameof(polynomial), e); }
        return Analyze(Polynomial.Of(c.AsSpan()));
    }

    // Strict stability only, without the table: the Schur-Cohn reduction (a_m P(z) - a_0 P*(z)) / z on integer coefficients, divided
    // fraction-free by the leading coefficient of two steps before. The bit size then grows linearly with the degree, not doubling per row.
    internal static bool AllRootsInside(IReadOnlyList<Rational> coefficients)
    {
        var scale = BigInteger.One;
        foreach (var c in coefficients)
        {
            scale *= c.Denominator / BigInteger.GreatestCommonDivisor(scale, c.Denominator);
        }

        var cur = coefficients.Select(c => c.Numerator * (scale / c.Denominator)).ToArray();
        var older = BigInteger.One;
        while (cur.Length > 1)
        {
            int m = cur.Length - 1;
            var lead = cur[m];
            if (BigInteger.Abs(cur[0]) >= BigInteger.Abs(lead))
            {
                return false;
            }

            var next = new BigInteger[m];
            for (int k = 0; k < m; k++)
            {
                next[k] = lead * cur[k + 1] - cur[0] * cur[m - k - 1];
            }

            // dividing by a positive number keeps every comparison; only divide when it is exact
            var divisor = BigInteger.Abs(older);
            if (next.All(v => (v % divisor).IsZero))
            {
                next = [.. next.Select(v => v / divisor)];
            }

            older = lead;
            cur = next;
        }

        return true;
    }

    // Some inequality failed, so P is not stable: decide exactly between marginal and unstable. Every root on the circle satisfies
    // 1/z = conj(z), so it is a common root of P and its reciprocal, with the same multiplicity in the gcd G. The other roots of G come in
    // pairs r, 1/r off the circle, and the cofactor P/G has no root on the circle.
    private static Stability Classify(Polynomial<Rational> p)
    {
        using var quiet = Steps.Suppress();
        var g = PolyMath.Gcd(p, Polynomial.Of(p.Coefficients.Reverse()));
        if (g.IsConstant)
        {
            // no root on the circle and the test failed: some root is outside
            return Stability.Unstable;
        }

        // a repeated root of G is repeated on the circle or belongs to a pair with one root outside
        if (g.SquarefreePart().Degree < g.Degree || !AllOnCircle(g) || !AllRootsInside((p / g).Coefficients))
        {
            return Stability.Unstable;
        }

        return Stability.Marginal;
    }

    // g is squarefree and its roots are closed under z -> 1/z. Without the roots +-1 it is palindromic of even degree 2m, hence
    // g(z) = z^m Q(z + 1/z), and its roots lie on the circle exactly when all m roots of Q are real and inside (-2, 2).
    private static bool AllOnCircle(Polynomial<Rational> g)
    {
        foreach (var unit in new[] { Rational.One, Rational.NegativeOne })
        {
            if (g.Evaluate(unit).IsZero)
            {
                g /= Polynomial.Linear(unit);
            }
        }

        if (g.IsConstant)
        {
            return true;
        }

        int m = g.Degree / 2;

        // z^k + z^-k = D_k(x) with x = z + 1/z, D_0 = 2, D_1 = x, D_k = x D_(k-1) - D_(k-2)
        var q = Polynomial.Of(g[m]);
        Polynomial<Rational> previous = Polynomial.Of(2), current = Polynomial.X;
        for (int k = 1; k <= m; k++)
        {
            q += current.Scale(g[m + k]);
            (previous, current) = (current, Polynomial.X * current - previous);
        }

        return Polynomial.CountRoots(q.SturmSequence(), -2, 2) == m;
    }
}
