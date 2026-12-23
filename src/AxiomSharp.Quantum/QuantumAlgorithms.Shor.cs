using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

/// <summary>
/// Result of the quantum order-finding subroutine of Shor's algorithm for $f(x) = a^x \bmod N$.
/// </summary>
/// <param name="Base">The base $a$ (coprime to $N$).</param>
/// <param name="Modulus">The modulus $N$.</param>
/// <param name="CountingQubits">Number $t$ of counting qubits, $Q = 2^t$.</param>
/// <param name="OutcomeProbabilities">Exact probability $P(c)$ of each counting outcome $c = 0, \dots, Q-1$ (real cyclotomic numbers).</param>
/// <param name="RecoveredOrders">For each outcome $c$ the order found by the continued-fraction post-processing, or <c>null</c>.</param>
/// <param name="Order">The order $r$ of $a$ modulo $N$ (recovered from at least one outcome), or <c>null</c> if no outcome yields it.</param>
/// <param name="SuccessProbability">Exact probability that one run of the circuit yields <paramref name="Order"/>.</param>
public sealed record OrderFindingResult(
    int Base, int Modulus, int CountingQubits,
    IReadOnlyList<CyclotomicNumber> OutcomeProbabilities,
    IReadOnlyList<int?> RecoveredOrders,
    int? Order,
    CyclotomicNumber SuccessProbability);

/// <summary>Result of <see cref="QuantumAlgorithms.Shor(int, int?, Random?)"/>.</summary>
/// <param name="N">The number to factor.</param>
/// <param name="Factor1">A non-trivial factor $p$ ($1 &lt; p &lt; N$).</param>
/// <param name="Factor2">The cofactor $N/p$.</param>
/// <param name="Base">The base $a$ whose order gave the factor (<c>null</c> if a classical shortcut applied).</param>
/// <param name="Order">The order $r$ of $a$ modulo $N$, or <c>null</c>.</param>
/// <param name="MeasuredOutcome">The counting outcome $c$ that was post-processed, or <c>null</c>.</param>
/// <param name="OrderFinding">The full order-finding distribution for <paramref name="Base"/>, or <c>null</c>.</param>
/// <param name="Method">How the factor was found (<c>"even"</c>, <c>"perfect power"</c>, <c>"gcd(a, N)"</c>, <c>"order finding"</c>).</param>
public sealed record ShorResult(
    int N, int Factor1, int Factor2, int? Base, int? Order, int? MeasuredOutcome, OrderFindingResult? OrderFinding, string Method);

public static partial class QuantumAlgorithms
{
    /// <summary>
    /// Quantum order finding, simulated exactly: the probability distribution of the counting register of the circuit
    /// $$ (\mathrm{QFT}_Q \otimes I)\;U_f\;(H^{\otimes t} \otimes I)\,|0\rangle|0\rangle, \qquad U_f|x\rangle|y\rangle = |x\rangle|y \oplus a^x \bmod N\rangle , $$
    /// followed by the classical continued-fraction post-processing of every outcome.
    /// </summary>
    /// <remarks>
    /// <para>After $U_f$ the state is $Q^{-1/2}\sum_x |x\rangle|f(x)\rangle$; the QFT $|x\rangle \mapsto Q^{-1/2}\sum_c \zeta_Q^{cx}|c\rangle$
    /// gives the amplitude $\frac1Q\sum_{x:\,f(x)=y}\zeta_Q^{cx}$ of $|c\rangle|y\rangle$. Summing $|\cdot|^2$ over the work register,</para>
    /// $$ P(c) = \frac1{Q^2}\sum_y\Bigl|\sum_{f(x)=y}\zeta_Q^{cx}\Bigr|^2 = \frac1{Q^2}\sum_{d=-(Q-1)}^{Q-1} C(d)\,\zeta_Q^{cd},
    /// \qquad C(d) = \#\{x : 0 \le x,\ x+d &lt; Q,\ f(x) = f(x+d)\}, $$
    /// <para>an exact real element of $\mathbb{Q}(\zeta_Q)$ (rational when $r \mid Q$). The simulation never uses the order $r$ itself,
    /// only the values $f(x)$. Post-processing of an outcome $c$: the convergents $p_k/q_k$ of the continued fraction of $c/Q$
    /// are scanned for the first $q_k &lt; N$ with $a^{q_k} \equiv 1 \pmod N$; the order divides that $q_k$, and dividing out
    /// prime factors while $a^{q/p} \equiv 1$ gives $r$ exactly. With $Q \ge N^2$ every $c$ within $\tfrac12$ of $sQ/r$ with
    /// $\gcd(s, r) = 1$ yields $r$, because then $|c/Q - s/r| &lt; 1/(2r^2)$ and $s/r$ is a convergent.</para>
    /// <para>Each outcome is reported through <see cref="Steps"/> only for the summary; the per-outcome distribution is in the result.</para>
    /// </remarks>
    /// <param name="a">Base $a$, $1 &lt; a &lt; N$, $\gcd(a, N) = 1$.</param>
    /// <param name="n">Modulus $N \ge 3$.</param>
    /// <param name="countingQubits">Number $t$ of counting qubits (default: the smallest $t$ with $2^t \ge N^2$); at most 10.</param>
    /// <exception cref="ArgumentException">$a$ is not coprime to $N$ or out of range, or $t$ is out of range.</exception>
    public static OrderFindingResult OrderFinding(int a, int n, int? countingQubits = null)
    {
        if (n < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "N must be at least 3.");
        }

        if (a <= 1 || a >= n)
        {
            throw new ArgumentOutOfRangeException(nameof(a), "The base must satisfy 1 < a < N.");
        }

        if (BigInteger.GreatestCommonDivisor(a, n) != 1)
        {
            throw new ArgumentException($"gcd({a}, {n}) ≠ 1: the base must be coprime to N.", nameof(a));
        }

        int t = countingQubits ?? DefaultCountingQubits(n);
        if (t is < 1 or > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(countingQubits), "Between 1 and 10 counting qubits are supported.");
        }

        int q = 1 << t;

        using var section = Steps.Section($"Order finding for a = {a} modulo N = {n} with t = {t} counting qubits (Q = {q})");
        Steps.AddFormula("Circuit", @"(\mathrm{QFT}_{" + q + @"}\otimes I)\,U_f\,(H^{\otimes " + t + @"}\otimes I)\,|0\rangle|0\rangle,\quad f(x) = " + a + "^x \\bmod " + n, rule: "order finding");
        if ((long)n * n > q)
        {
            Steps.Add($"Q = {q} < N² = {n * n}: the continued-fraction step is not guaranteed to find the order", rule: "precision");
        }

        // f(x) = a^x mod N on the counting range and the coincidence counts C(d).
        var f = new int[q];
        long v = 1;
        for (int x = 0; x < q; x++) { f[x] = (int)v; v = v * a % n; }
        var coincidences = new long[q];
        for (int d = 0; d < q; d++)
        {
            long count = 0;
            for (int x = 0; x + d < q; x++)
            {
                if (f[x] == f[x + d])
                {
                    count++;
                }
            }

            coincidences[d] = count;
        }

        var probabilities = new CyclotomicNumber[q];
        var weights = new Rational[q];
        var scale = new Rational(BigInteger.One, (BigInteger)q * q);
        for (int c = 0; c < q; c++)
        {
            Array.Fill(weights, Rational.Zero);
            weights[0] = coincidences[0];
            for (int d = 1; d < q; d++)
            {
                if (coincidences[d] == 0)
                {
                    continue;
                }

                int k = (int)((long)c * d % q);
                weights[k] += coincidences[d];
                weights[(q - k) % q] += coincidences[d];
            }
            probabilities[c] = scale * CyclotomicNumber.SumOfRootsOfUnity(weights);
        }

        var recovered = new int?[q];
        int? order = null;
        var success = CyclotomicNumber.Zero;
        for (int c = 0; c < q; c++)
        {
            if (probabilities[c].IsZero)
            {
                continue;
            }

            recovered[c] = RecoverOrder(c, q, a, n);
            if (recovered[c] is { } r)
            {
                order = r;
                success += probabilities[c];
            }
        }
        if (Steps.IsRecording)
        {
            var support = Enumerable.Range(0, q).Where(c => !probabilities[c].IsZero).ToList();
            Steps.Add($"{support.Count} outcome(s) have non-zero probability"
                      + (support.Count <= 16 ? ": c = " + string.Join(", ", support) : ""), rule: "Born rule");
            Steps.Add(order is { } r
                ? $"Continued fractions of c/{q} give the order r = {r} with total probability ≈ {success.Approximate(6).Re.ToDouble():G6}"
                : "No outcome yields the order", rule: "continued fractions");
        }
        return new OrderFindingResult(a, n, t, probabilities, recovered, order, success);
    }

    /// <summary>
    /// The counting register after the QFT, conditioned on the work register outcome $y = a^{x_0} \bmod N$:
    /// $\mathrm{QFT}_Q\,|\varphi_y\rangle$ with the periodic comb $|\varphi_y\rangle = |X_y|^{-1/2}\sum_{x \in X_y}|x\rangle$,
    /// $X_y = \{x &lt; Q : a^x \equiv y\}$. Uses <see cref="QuantumGate.Qft(int)"/>, so it is meant for small $t$; by the
    /// principle of deferred measurement, $P(c) = \sum_y \frac{|X_y|}{Q}\,|\langle c|\mathrm{QFT}_Q|\varphi_y\rangle|^2$.
    /// </summary>
    /// <exception cref="ArgumentException">No $x &lt; Q$ gives <paramref name="workValue"/>.</exception>
    public static QuantumState OrderFindingRegister(int a, int n, int countingQubits, int workValue)
    {
        int q = 1 << countingQubits;
        var comb = Amplitude.Filled(q);
        long v = 1;
        for (int x = 0; x < q; x++) { if (v == workValue) { comb[x] = CyclotomicNumber.One; } v = v * a % n; }
        if (comb.All(z => z.IsZero))
        {
            throw new ArgumentException($"{workValue} is not a power of {a} modulo {n}.", nameof(workValue));
        }

        return QuantumState.FromUnnormalized(comb).Apply(QuantumGate.Qft(countingQubits));
    }

    /// <summary>
    /// Shor's algorithm for a small odd composite $N$, simulated exactly: classical reductions, then quantum order finding for
    /// $a = 2, 3, \dots$ (or the given base) and the classical step $\gcd(a^{r/2} \pm 1, N)$.
    /// </summary>
    /// <remarks>
    /// <para>Classical part: an even $N$ gives the factor 2; a perfect power $N = b^k$ gives $b$ (order finding does not split
    /// prime powers); $\gcd(a, N) &gt; 1$ is already a factor. Otherwise the order $r$ of $a$ is found by
    /// <see cref="OrderFinding(int, int, int?)"/>. If $r$ is even and $a^{r/2} \not\equiv -1 \pmod N$, then
    /// $N \mid (a^{r/2}-1)(a^{r/2}+1)$ but divides neither factor, so $\gcd(a^{r/2} - 1, N)$ is a non-trivial factor.</para>
    /// <para>The measurement: with <paramref name="random"/> an outcome is sampled from the exact distribution (repeated until
    /// it yields the order); without, the outcomes are tried in order of decreasing probability (deterministic, the same as
    /// repeating the experiment until the most likely successful outcome appears). Bases whose order is odd or gives
    /// $a^{r/2} \equiv -1$ are skipped unless a base is prescribed.</para>
    /// </remarks>
    /// <param name="n">The composite $N$ to factor, $4 \le N \le 32$ (so that $Q = 2^t \ge N^2$ fits into 10 counting qubits).</param>
    /// <param name="a">Optional base; the search starts at 2 otherwise.</param>
    /// <param name="random">Optional source for sampling the measurement.</param>
    /// <exception cref="ArgumentException">$N$ is prime, out of range, or the prescribed base does not lead to a factor.</exception>
    public static ShorResult Shor(int n, int? a = null, Random? random = null)
    {
        if (n is < 4 or > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "The exact simulation supports 4 ≤ N ≤ 32.");
        }

        if (IsPrime(n))
        {
            throw new ArgumentException($"{n} is prime.", nameof(n));
        }

        using var section = Steps.Section($"Shor's algorithm for N = {n}");

        if (n % 2 == 0)
        {
            Steps.Add($"N = {n} is even: factor 2", rule: "classical reduction");
            return new ShorResult(n, 2, n / 2, null, null, null, null, "even");
        }
        for (int k = 2; (1 << k) <= n; k++)
        {
            int b = (int)Math.Round(Math.Pow(n, 1.0 / k));
            for (int cand = Math.Max(2, b - 1); cand <= b + 1; cand++)
            {
                if (BigInteger.Pow(cand, k) == n)
                {
                    Steps.Add($"N = {cand}^{k} is a perfect power: factor {cand}", rule: "classical reduction");
                    return new ShorResult(n, cand, n / cand, null, null, null, null, "perfect power");
                }
            }
        }

        IEnumerable<int> bases = a is { } fixedBase ? [fixedBase] : Enumerable.Range(2, n - 3);
        foreach (var basis in bases)
        {
            if (basis <= 1 || basis >= n)
            {
                throw new ArgumentOutOfRangeException(nameof(a), "The base must satisfy 1 < a < N.");
            }

            int g = (int)BigInteger.GreatestCommonDivisor(basis, n);
            if (g > 1)
            {
                Steps.Add($"gcd({basis}, {n}) = {g} is already a factor", rule: "Euclid's algorithm");
                return new ShorResult(n, g, n / g, basis, null, null, null, "gcd(a, N)");
            }
            var of = OrderFinding(basis, n);
            if (of.Order is not { } r)
            {
                continue;
            }

            int outcome = PickOutcome(of, random);
            Steps.Add($"Measured c = {outcome}: continued fraction of {outcome}/{1 << of.CountingQubits} gives r = {r}", rule: "measurement");
            if (r % 2 == 1)
            {
                Steps.Add($"r = {r} is odd: try another base", rule: "Shor's condition");
                continue;
            }
            var half = BigInteger.ModPow(basis, r / 2, n);
            if (half == n - 1)
            {
                Steps.Add($"{basis}^{r / 2} ≡ -1 (mod {n}): try another base", rule: "Shor's condition");
                continue;
            }
            int p = (int)BigInteger.GreatestCommonDivisor(half - 1, n);
            Steps.AddFormula("Factor from the order",
                $@"\gcd({basis}^{{{r / 2}}} - 1, {n}) = \gcd({half - 1}, {n}) = {p},\quad {n} = {p}\cdot{n / p}", rule: "gcd step");
            return new ShorResult(n, p, n / p, basis, r, outcome, of, "order finding");
        }
        throw new ArgumentException(a is null
            ? $"No base splits {n}."
            : $"The base {a} has an odd order or a^(r/2) ≡ -1 (mod {n}); choose another base.", nameof(a));
    }

    private static int DefaultCountingQubits(int n)
    {
        int t = 1;
        while ((1L << t) < (long)n * n)
        {
            t++;
        }

        return t;
    }

    private static int PickOutcome(OrderFindingResult of, Random? random)
    {
        int q = of.OutcomeProbabilities.Count;
        var p = of.OutcomeProbabilities.Select(z => z.Approximate(20).Re).ToArray();
        if (random is not null)
        {
            for (int attempt = 0; attempt < 10_000; attempt++)
            {
                var u = random.NextDouble();
                double cum = 0;
                int c = q - 1;
                for (int i = 0; i < q; i++) { cum += p[i].ToDouble(); if (u < cum) { c = i; break; } }
                if (of.RecoveredOrders[c] is not null)
                {
                    return c;
                }
            }
        }
        return Enumerable.Range(0, q).Where(c => of.RecoveredOrders[c] is not null)
            .OrderByDescending(c => p[c]).ThenBy(c => c).First();
    }

    /// <summary>Continued-fraction post-processing of one outcome: the order of $a$ mod $N$ if a convergent of $c/Q$ reveals it.</summary>
    private static int? RecoverOrder(int c, int q, int a, int n)
    {
        long num = c, den = q;
        long h0 = 0, h1 = 1, k0 = 1, k1 = 0;   // convergents h/k
        while (den != 0)
        {
            long t = num / den;
            (num, den) = (den, num - t * den);
            (h0, h1) = (h1, t * h1 + h0);
            (k0, k1) = (k1, t * k1 + k0);
            if (k1 >= n)
            {
                break;
            }

            if (k1 > 0 && BigInteger.ModPow(a, k1, n).IsOne)
            {
                return Reduce((int)k1, a, n);
            }
        }
        return null;
    }

    private static int Reduce(int q, int a, int n)
    {
        for (int p = 2; p <= q; p++)
        {
            while (q % p == 0 && BigInteger.ModPow(a, q / p, n).IsOne)
            {
                q /= p;
            }
        }

        return q;
    }

    private static bool IsPrime(int n)
    {
        if (n < 2)
        {
            return false;
        }

        for (int d = 2; d * d <= n; d++)
        {
            if (n % d == 0)
            {
                return false;
            }
        }

        return true;
    }
}
