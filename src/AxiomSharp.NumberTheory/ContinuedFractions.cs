using System.Numerics;
using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// The periodic continued fraction $\sqrt D = [a_0; \overline{a_1, \dots, a_r}]$ of a square root.
/// </summary>
/// <param name="IntegerPart">$a_0 = \lfloor \sqrt D \rfloor$.</param>
/// <param name="Period">The period $a_1, \dots, a_r$ (empty if $D$ is a perfect square); its last term is $2 a_0$.</param>
public sealed record PeriodicContinuedFraction(BigInteger IntegerPart, IReadOnlyList<BigInteger> Period)
{
    /// <summary>The term $a_k$ ($k \ge 0$).</summary>
    public BigInteger Term(int k)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(k);
        if (k == 0)
        {
            return IntegerPart;
        }

        if (Period.Count == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "The expansion of a perfect square ends after a_0.");
        }

        return Period[(k - 1) % Period.Count];
    }

    /// <summary>The first <paramref name="count"/> terms $a_0, a_1, \dots$.</summary>
    public IReadOnlyList<BigInteger> Terms(int count)
    {
        if (Period.Count == 0)
        {
            count = Math.Min(count, 1);
        }

        var terms = new List<BigInteger>(count);
        for (int k = 0; k < count; k++)
        {
            terms.Add(Term(k));
        }

        return terms;
    }

    /// <summary>The first <paramref name="count"/> convergents $p_k / q_k$.</summary>
    public IReadOnlyList<Rational> Convergents(int count) => ContinuedFractions.Convergents(Terms(count));

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder("[").Append(IntegerPart);
        if (Period.Count > 0)
        {
            sb.Append("; (").AppendJoin(", ", Period).Append(")");
        }

        return sb.Append(']').ToString();
    }
}

/// <summary>
/// Simple continued fractions $[a_0; a_1, a_2, \dots] = a_0 + \cfrac{1}{a_1 + \cfrac{1}{a_2 + \cdots}}$:
/// expansion of rationals and of square roots, evaluation and convergents.
/// </summary>
public static class ContinuedFractions
{
    /// <summary>
    /// The finite continued fraction of a rational number by Euclid's algorithm: $a_k = \lfloor x_k \rfloor$,
    /// $x_{k+1} = 1/(x_k - a_k)$. Terms $a_k \ge 1$ for $k \ge 1$, $a_0$ may be negative, and the last term is
    /// $\ge 2$ whenever there are at least two terms (canonical form). One step per division.
    /// </summary>
    public static IReadOnlyList<BigInteger> Expand(Rational value)
    {
        BigInteger p = value.Numerator, q = value.Denominator;
        var terms = new List<BigInteger>();
        while (!q.IsZero)
        {
            BigInteger a = BigInteger.DivRem(p, q, out BigInteger r);
            if (r.Sign < 0) { a -= 1; r += q; }   // floor division for negative numerators
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Divide {p} by {q}", $@"{p} = {a} \cdot {q} + {r}", rule: "Euclidean algorithm");
            }

            terms.Add(a);
            (p, q) = (q, r);
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Continued fraction", $@"{LatexFormatter.Format(value)} = {ToLatex(terms)}", rule: "continued fraction expansion");
        }

        return terms;
    }

    /// <summary>The value $[a_0; a_1, \dots, a_n]$ of a finite continued fraction (exact).</summary>
    public static Rational Evaluate(IReadOnlyList<BigInteger> terms)
    {
        if (terms.Count == 0)
        {
            throw new ArgumentException("At least one term is required", nameof(terms));
        }

        var (p, q) = LastConvergent(terms);
        return new Rational(p, q);
    }

    /// <summary>
    /// The convergents $p_k / q_k = [a_0; a_1, \dots, a_k]$ from the recurrences $p_k = a_k p_{k-1} + p_{k-2}$,
    /// $q_k = a_k q_{k-1} + q_{k-2}$ with $p_{-1} = 1$, $p_{-2} = 0$, $q_{-1} = 0$, $q_{-2} = 1$.
    /// </summary>
    public static IReadOnlyList<Rational> Convergents(IReadOnlyList<BigInteger> terms)
    {
        var result = new List<Rational>(terms.Count);
        BigInteger p1 = 1, p2 = 0, q1 = 0, q2 = 1;
        for (int k = 0; k < terms.Count; k++)
        {
            BigInteger p = terms[k] * p1 + p2, q = terms[k] * q1 + q2;
            (p2, p1, q2, q1) = (p1, p, q1, q);
            result.Add(new Rational(p, q));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Convergent {k}", $@"\frac{{p_{{{k}}}}}{{q_{{{k}}}}} = \frac{{{p}}}{{{q}}}", rule: "convergent recurrence");
            }
        }
        return result;
    }

    internal static (BigInteger p, BigInteger q) LastConvergent(IReadOnlyList<BigInteger> terms)
    {
        BigInteger p1 = 1, p2 = 0, q1 = 0, q2 = 1;
        foreach (var a in terms)
        {
            BigInteger p = a * p1 + p2, q = a * q1 + q2;
            (p2, p1, q2, q1) = (p1, p, q1, q);
        }
        if (q1.Sign < 0)
        {
            (p1, q1) = (-p1, -q1);
        }

        return (p1, q1);
    }

    /// <summary>
    /// The periodic continued fraction of $\sqrt D$ for $D \ge 0$:
    /// $m_0 = 0$, $d_0 = 1$, $a_0 = \lfloor \sqrt D \rfloor$ and
    /// $m_{k+1} = d_k a_k - m_k$, $d_{k+1} = (D - m_{k+1}^2)/d_k$, $a_{k+1} = \lfloor (a_0 + m_{k+1}) / d_{k+1} \rfloor$,
    /// until $a_k = 2 a_0$, which ends the period. All quantities are integers. One step per term.
    /// </summary>
    public static PeriodicContinuedFraction ExpandSquareRoot(BigInteger d)
    {
        if (d.Sign < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(d), "D must be non-negative");
        }

        BigInteger a0 = RationalMath.IntegerSqrt(d);
        Steps.AddFormula("Integer part", $@"a_0 = \lfloor \sqrt{{{d}}} \rfloor = {a0}", rule: "continued fraction of a square root");
        var period = new List<BigInteger>();
        if (a0 * a0 == d)
        {
            return new PeriodicContinuedFraction(a0, period);
        }

        BigInteger m = 0, den = 1, a = a0;
        do
        {
            m = den * a - m;
            den = (d - m * m) / den;
            a = (a0 + m) / den;
            period.Add(a);
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Term {period.Count}",
                    $@"m = {m},\ d = {den},\ a_{{{period.Count}}} = \left\lfloor \frac{{{a0} + {m}}}{{{den}}} \right\rfloor = {a}",
                    rule: "continued fraction of a square root");
            }
        } while (a != 2 * a0);
        var result = new PeriodicContinuedFraction(a0, period);
        Steps.AddFormula("Period complete", $@"\sqrt{{{d}}} = {result.ToLatexPeriodic()}", rule: "continued fraction of a square root");
        return result;
    }

    /// <summary>LaTeX $[a_0; a_1, \dots, a_n]$ of a finite continued fraction.</summary>
    public static string ToLatex(IReadOnlyList<BigInteger> terms)
    {
        if (terms.Count == 0)
        {
            return "[]";
        }

        var sb = new StringBuilder("[").Append(terms[0]);
        if (terms.Count > 1)
        {
            sb.Append("; ").AppendJoin(", ", terms.Skip(1));
        }

        return sb.Append(']').ToString();
    }

    private static string ToLatexPeriodic(this PeriodicContinuedFraction cf)
        => cf.Period.Count == 0 ? $"[{cf.IntegerPart}]" : $@"[{cf.IntegerPart}; \overline{{{string.Join(", ", cf.Period)}}}]";
}
