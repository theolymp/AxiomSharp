using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>A residue class $x \equiv$ <see cref="Residue"/> $\pmod{\text{Modulus}}$ with $0 \le$ Residue $&lt;$ Modulus.</summary>
/// <param name="Residue">The least non-negative representative.</param>
/// <param name="Modulus">The modulus (positive).</param>
public sealed record CongruenceClass(BigInteger Residue, BigInteger Modulus)
{
    /// <summary>True if <paramref name="x"/> belongs to the class.</summary>
    public bool Contains(BigInteger x) => ModularArithmetic.Mod(x - Residue, Modulus).IsZero;

    /// <inheritdoc/>
    public override string ToString() => $"{Residue} (mod {Modulus})";
}

/// <summary>Modular arithmetic for integers of any size (<see cref="BigInteger"/>).</summary>
public static partial class ModularArithmetic
{
    /// <summary>Normalizes <paramref name="a"/> into [0, m) for m &gt; 0.</summary>
    internal static BigInteger Mod(BigInteger a, BigInteger m)
    {
        BigInteger r = a % m;
        return r.Sign < 0 ? r + m : r;
    }

    private static void RequirePositive(BigInteger m, string name)
    {
        if (m.Sign <= 0)
        {
            throw new ArgumentException("Modulus must be positive", name);
        }
    }

    /// <summary>Modular addition $(a + b) \bmod m \in [0, m)$ for integers of any size.</summary>
    public static BigInteger ModAdd(BigInteger a, BigInteger b, BigInteger m)
    {
        RequirePositive(m, nameof(m));
        return Mod(a + b, m);
    }

    /// <summary>Modular subtraction $(a - b) \bmod m \in [0, m)$ for integers of any size.</summary>
    public static BigInteger ModSub(BigInteger a, BigInteger b, BigInteger m)
    {
        RequirePositive(m, nameof(m));
        return Mod(a - b, m);
    }

    /// <summary>Modular multiplication $(a \cdot b) \bmod m \in [0, m)$ for integers of any size.</summary>
    public static BigInteger ModMul(BigInteger a, BigInteger b, BigInteger m)
    {
        RequirePositive(m, nameof(m));
        return Mod(Mod(a, m) * Mod(b, m), m);
    }

    /// <summary>
    /// Legendre symbol $\left(\frac{a}{p}\right)$ for a prime <paramref name="p"/> of any size: $1$ for a nonzero quadratic
    /// residue, $-1$ for a non-residue, $0$ for $p \mid a$.
    /// </summary>
    /// <remarks>
    /// For odd $p$ it equals the Jacobi symbol, computed by quadratic reciprocity without Euler's criterion
    /// $a^{(p-1)/2} \bmod p$; for $p = 2$ the Kronecker value is returned (see <see cref="KroneckerSymbol(BigInteger, BigInteger)"/>).
    /// Primality of <paramref name="p"/> is checked with <see cref="PrimeNumbers.IsPrime(BigInteger)"/>.
    /// </remarks>
    public static int LegendreSymbol(BigInteger a, BigInteger p)
    {
        if (!PrimeNumbers.IsPrime(p))
        {
            throw new ArgumentException("p must be prime", nameof(p));
        }

        return p == 2 ? KroneckerSymbol(a, p) : JacobiSymbol(a, p);
    }

    /// <summary>
    /// Kronecker symbol $\left(\frac{a}{n}\right)$ for integers of any size (same definition as
    /// <see cref="KroneckerSymbol(long, long)"/>: $\left(\frac{a}{2}\right)$ from $a \bmod 8$,
    /// $\left(\frac{a}{-1}\right) = \operatorname{sign}(a)$, $\left(\frac{a}{0}\right) = [a = \pm 1]$, Jacobi symbol for the odd part).
    /// </summary>
    public static int KroneckerSymbol(BigInteger a, BigInteger n)
    {
        if (n.IsZero)
        {
            return BigInteger.Abs(a).IsOne ? 1 : 0;
        }

        int result = 1;
        if (n.Sign < 0)
        {
            if (a.Sign < 0)
            {
                result = -result;
            }

            n = -n;
        }
        int twos = 0;
        while (n.IsEven) { n >>= 1; twos++; }
        if (twos > 0)
        {
            if (a.IsEven)
            {
                return 0;
            }

            int a8 = (int)Mod(a, 8);
            if ((twos & 1) != 0 && (a8 == 3 || a8 == 5))
            {
                result = -result;
            }
        }
        return n.IsOne ? result : result * JacobiSymbol(a, n);
    }

    /// <summary>
    /// Modular exponentiation $b^e \bmod m$ for integers of any size. A negative exponent uses the inverse:
    /// $b^{-e} = (b^{-1})^{e}$.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="m"/> ≤ 0, or $e &lt; 0$ and $\gcd(b, m) \ne 1$.</exception>
    public static BigInteger ModPow(BigInteger baseNum, BigInteger exp, BigInteger m)
    {
        RequirePositive(m, nameof(m));
        if (m.IsOne)
        {
            return BigInteger.Zero;
        }

        BigInteger b = Mod(baseNum, m);
        if (exp.Sign < 0)
        {
            b = ModInverse(b, m) ?? throw new ArgumentException("The base is not invertible modulo m", nameof(baseNum));
            exp = -exp;
            Steps.AddFormula("Negative exponent: use the inverse", $@"{baseNum}^{{-1}} \equiv {b} \pmod{{{m}}}", rule: "modular inverse");
        }

        if (!Steps.IsRecording)
        {
            return BigInteger.ModPow(b, exp, m);
        }

        if (exp.IsZero)
        {
            Steps.AddFormula("Exponent 0", $@"{baseNum}^0 \equiv 1 \pmod{{{m}}}", rule: "square and multiply");
            return BigInteger.One;
        }
        long top = exp.GetBitLength() - 1;
        BigInteger result = BigInteger.One;
        for (long bit = top; bit >= 0; bit--)
        {
            result = result * result % m;
            if (bit != top)
            {
                Steps.AddFormula($"Square (bit {bit})", $@"r \leftarrow r^2 \equiv {result} \pmod{{{m}}}", rule: "square and multiply");
            }

            if (!((exp >> (int)bit) & 1).IsZero)
            {
                result = result * b % m;
                Steps.AddFormula($"Multiply by the base (bit {bit} is 1)", $@"r \leftarrow r \cdot {b} \equiv {result} \pmod{{{m}}}", rule: "square and multiply");
            }
        }
        Steps.AddFormula("Result", $@"{b}^{{{exp}}} \equiv {result} \pmod{{{m}}}", rule: "square and multiply");
        return result;
    }

    /// <summary>
    /// Extended Euclidean algorithm for integers of any size: $(g, x, y)$ with $a x + b y = g = \gcd(a, b) \ge 0$.
    /// </summary>
    /// <remarks>Iterative; negative inputs are allowed ($\gcd(0, 0) = 0$). One step per division with remainder.</remarks>
    public static (BigInteger gcd, BigInteger x, BigInteger y) ExtendedGCD(BigInteger a, BigInteger b)
    {
        BigInteger oldR = a, r = b, oldS = 1, s = 0, oldT = 0, t = 1;
        while (!r.IsZero)
        {
            BigInteger q = BigInteger.DivRem(oldR, r, out BigInteger rem);
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Divide {oldR} by {r}", $@"{oldR} = {q} \cdot {r} + {rem}", rule: "extended Euclidean algorithm");
            }

            (oldR, r) = (r, rem);
            (oldS, s) = (s, oldS - q * s);
            (oldT, t) = (t, oldT - q * t);
        }
        if (oldR.Sign < 0)
        {
            (oldR, oldS, oldT) = (-oldR, -oldS, -oldT);
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Bezout identity", $@"{oldR} = {a} \cdot ({oldS}) + {b} \cdot ({oldT})", rule: "extended Euclidean algorithm");
        }

        return (oldR, oldS, oldT);
    }

    /// <summary>The inverse $a^{-1} \bmod m$ in $[0, m)$, or <c>null</c> if $\gcd(a, m) \ne 1$.</summary>
    public static BigInteger? ModInverse(BigInteger a, BigInteger m)
    {
        RequirePositive(m, nameof(m));
        if (m.IsOne)
        {
            return BigInteger.Zero;
        }

        var (g, x, _) = ExtendedGCD(Mod(a, m), m);
        return g.IsOne ? Mod(x, m) : null;
    }

    /// <summary>
    /// Solves $a x \equiv b \pmod m$ for integers of any size. With $g = \gcd(a, m)$ a solution exists iff $g \mid b$;
    /// the solutions then form the single class $x \equiv x_0 \pmod{m/g}$, which is returned (otherwise <c>null</c>).
    /// </summary>
    public static CongruenceClass? SolveLinearCongruence(BigInteger a, BigInteger b, BigInteger m)
    {
        RequirePositive(m, nameof(m));
        a = Mod(a, m);
        b = Mod(b, m);
        var (g, x, _) = QuietExtendedGcd(a, m);
        if (!(b % g).IsZero)
        {
            Steps.AddFormula("No solution: the gcd does not divide the right-hand side", $@"\gcd({a}, {m}) = {g} \nmid {b}", rule: "linear congruence");
            return null;
        }
        BigInteger step = m / g;
        var result = new CongruenceClass(Mod(x * (b / g), step), step);
        Steps.AddFormula("Solution class", $@"x \equiv {result.Residue} \pmod{{{step}}}", rule: "linear congruence");
        return result;
    }

    /// <summary>
    /// Solves the system $x \equiv a_i \pmod{m_i}$ for arbitrary (not necessarily coprime) positive moduli.
    /// </summary>
    /// <remarks>
    /// The congruences are merged one at a time: $x \equiv a \pmod m$ and $x \equiv b \pmod n$ with $g = \gcd(m, n)$ are
    /// consistent iff $g \mid b - a$, and then $x = a + m k$ with
    /// $k \equiv \frac{b-a}{g}\bigl(\frac{m}{g}\bigr)^{-1} \pmod{\frac{n}{g}}$, unique modulo $\operatorname{lcm}(m, n)$.
    /// Returns the solution class modulo $\operatorname{lcm}(m_1, \dots, m_k)$, or <c>null</c> if the system is
    /// inconsistent. Every merge is reported as a step.
    /// </remarks>
    public static CongruenceClass? SolveCongruences(IReadOnlyList<BigInteger> remainders, IReadOnlyList<BigInteger> moduli)
    {
        if (remainders.Count != moduli.Count)
        {
            throw new ArgumentException("Arrays must have same length");
        }

        foreach (var m in moduli)
        {
            RequirePositive(m, nameof(moduli));
        }

        var acc = new CongruenceClass(BigInteger.Zero, BigInteger.One);
        for (int i = 0; i < moduli.Count; i++)
        {
            BigInteger a = acc.Residue, m = acc.Modulus, n = moduli[i], b = Mod(remainders[i], n);
            var (g, p, _) = QuietExtendedGcd(m, n);          // p m ≡ g (mod n)
            BigInteger diff = b - a;
            if (!(diff % g).IsZero)
            {
                Steps.AddFormula($"Congruence {i + 1} contradicts the previous ones",
                    $@"\gcd({m}, {n}) = {g} \nmid {b} - {a}", rule: "Chinese remainder theorem");
                return null;
            }
            BigInteger ng = n / g;
            BigInteger k = Mod(diff / g * p, ng);
            BigInteger lcm = m * ng;
            acc = new CongruenceClass(Mod(a + m * k, lcm), lcm);
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Merge x = {b} (mod {n})",
                    $@"x = {a} + {m} \cdot {k} \equiv {acc.Residue} \pmod{{{lcm}}}", rule: "Chinese remainder theorem");
            }
        }
        return acc;
    }

    /// <summary>
    /// Jacobi symbol $\left(\frac{a}{n}\right)$ for an odd positive <paramref name="n"/> of any size (quadratic
    /// reciprocity, no factorization).
    /// </summary>
    public static int JacobiSymbol(BigInteger a, BigInteger n)
    {
        if (n.Sign <= 0 || n.IsEven)
        {
            throw new ArgumentException("n must be odd and positive", nameof(n));
        }

        a = Mod(a, n);
        int result = 1;
        while (!a.IsZero)
        {
            while (a.IsEven)
            {
                a >>= 1;
                int r8 = (int)(n % 8);
                if (r8 == 3 || r8 == 5)
                {
                    result = -result;
                }
            }
            (a, n) = (n, a);
            if ((int)(a % 4) == 3 && (int)(n % 4) == 3)
            {
                result = -result;
            }

            a %= n;
        }
        return n.IsOne ? result : 0;
    }

    /// <summary>
    /// Discrete logarithm for integers of any size: the least $x \ge 0$ with $g^x \equiv h \pmod n$, or <c>null</c>.
    /// </summary>
    /// <param name="g">Base, coprime to <paramref name="n"/>.</param>
    /// <param name="h">Target value.</param>
    /// <param name="n">Modulus &gt; 1 (prime or composite).</param>
    /// <param name="order">
    /// A multiple of the order of <paramref name="g"/> (for example $p - 1$ or a known group order), or an upper bound of
    /// the order. Default: the group order $\varphi(n)$ ($n - 1$ for a prime), from the factorization of $n$.
    /// </param>
    /// <remarks>
    /// <para><b>Pohlig–Hellman.</b> If $M$ (the given <paramref name="order"/> or $\varphi(n)$) satisfies $g^M \equiv 1$,
    /// the exact order $m = \operatorname{ord}_n(g)$ is obtained from the factorization of $M$, and for every prime power
    /// $q^e \parallel m$ the residue $x \bmod q^e = d_0 + d_1 q + \dots + d_{e-1} q^{e-1}$ is found digit by digit in the
    /// subgroup of order $q$ generated by $\gamma = g^{m/q}$:
    /// $$d_k = \log_\gamma \left( \left(h\, g^{-(d_0 + d_1 q + \dots + d_{k-1} q^{k-1})}\right)^{m/q^{k+1}} \right).$$
    /// The residues are combined by the Chinese remainder theorem to the unique $x \in [0, m)$, which is therefore the
    /// least solution; a final check $g^x \equiv h$ detects $h \notin \langle g \rangle$. The cost is
    /// $O\left(\sum_i e_i (\log n + \sqrt{q_i})\right)$ multiplications plus the factorizations, so smooth orders are
    /// solved quickly whatever the size of $n$.</para>
    /// <para><b>Baby-step giant-step</b> solves each prime-order subproblem, and the whole problem when the bound is
    /// small ($\le 2^{32}$) or only an upper bound $N$ of the order is known: with $s = \lceil \sqrt{N}\,\rceil$ store
    /// $g^j$ for $0 \le j &lt; s$ and look for $h\,(g^{-s})^i$ in the table, $x = i s + j$. The table is limited to
    /// $2^{26}$ entries.</para>
    /// <para><b>Index calculus</b> replaces baby-step giant-step for a prime factor $2^{40} &lt; q &lt; 2^{63}$ of the order when
    /// $n = p$ is a prime below $2^{124}$ and $q^2 \nmid p - 1$. The map $L$ with $a^{(p-1)/q} = \zeta^{L(a)}$ is a
    /// homomorphism $\mathbb{F}_p^* \to \mathbb{Z}/q$, normalised by $L(g) = 1$. With the factor base of all primes
    /// $\ell_i \le B = \exp\bigl(\tfrac12\sqrt{\ln p \ln\ln p}\bigr)$, an element $a = g^k \ell$ is written as
    /// $a \equiv u/v$ with $|u|, |v| \le \sqrt p$ (extended Euclid stopped half-way); if $u$ and $v$ are $B$-smooth this gives
    /// the linear relation $k + L(\ell) = \sum_i (e_i - f_i) L(\ell_i)$ modulo $q$. Once the relations have full rank they are
    /// solved by Gaussian elimination modulo $q$; one smooth $t g^j$ then gives $L(t)$, and the digit is
    /// $d = L(t) / L(\gamma)$. The cost depends on $p$, not on $q$. A prime factor above $\approx 4.5 \cdot 10^{15}$ that index
    /// calculus cannot take (composite $n$, $q \ge 2^{63}$, $q^2 \mid p - 1$, $p \ge 2^{124}$) throws
    /// <see cref="ArgumentOutOfRangeException"/>.</para>
    /// <para><b>Order bounds.</b> A large <paramref name="order"/> that is not a multiple of the order of $g$ (so
    /// $g^{M} \not\equiv 1$) is treated as a bound: the logarithm is computed against $\varphi(n)$, which is always a
    /// multiple of the order by Euler's theorem, and the least solution is returned only if it does not exceed the
    /// bound, otherwise <c>null</c>.</para>
    /// </remarks>
    public static BigInteger? DiscreteLog(BigInteger g, BigInteger h, BigInteger n, BigInteger? order = null)
    {
        if (n <= 1)
        {
            throw new ArgumentException("Modulus must be greater than 1", nameof(n));
        }

        g = Mod(g, n);
        h = Mod(h, n);
        if (!BigInteger.GreatestCommonDivisor(g, n).IsOne)
        {
            throw new ArgumentException("g must be coprime to n", nameof(g));
        }

        if (order is { Sign: <= 0 })
        {
            throw new ArgumentOutOfRangeException(nameof(order), "The order bound must be positive");
        }

        if (h.IsOne)
        {
            return BigInteger.Zero;
        }

        const long Small = 1L << 32;
        BigInteger multiple = order ?? (n - 1 <= Small || PrimeNumbers.IsPrime(n) ? n - 1 : NumberTheoreticFunctions.EulerTotient(n));
        // Small problems: a direct baby-step giant-step search is cheaper than factorizing; a bound that is not a
        // multiple of the order is only usable as a bound.
        if (multiple > Small && !BigInteger.ModPow(g, multiple, n).IsOne)
        {
            // A large bound that is no multiple of the order: solve against the group order phi(n) (a multiple of the
            // order by Euler's theorem) and keep the least solution only if it lies within the bound.
            BigInteger bound = multiple;
            var viaGroupOrder = DiscreteLog(g, h, n, n - 1 <= Small || PrimeNumbers.IsPrime(n) ? n - 1 : NumberTheoreticFunctions.EulerTotient(n));
            return viaGroupOrder is { } found && found <= bound ? found : null;
        }
        if (multiple <= Small || !BigInteger.ModPow(g, multiple, n).IsOne)
        {
            var direct = BabyStepGiantStep(g, h, n, multiple);
            // the search runs up to the square of the step count, which can exceed the bound
            if (direct > multiple)
            {
                direct = null;
            }

            Steps.AddFormula(direct is null ? "Baby-step giant-step: h is not a power of g" : "Baby-step giant-step",
                direct is null ? $@"{h} \notin \langle {g} \rangle" : $@"{g}^{{{direct}}} \equiv {h} \pmod{{{n}}}", rule: "baby-step giant-step");
            return direct;
        }

        var factors = PrimeNumbers.PrimeFactorization(multiple);
        BigInteger m = multiple;
        foreach (var q in factors.Keys)
        {
            while ((m % q).IsZero && BigInteger.ModPow(g, m / q, n).IsOne)
            {
                m /= q;
            }
        }

        Steps.AddFormula("Order of g", $@"\operatorname{{ord}}_{{{n}}}({g}) = {m}", rule: "Pohlig-Hellman");

        BigInteger x = BigInteger.Zero, modulus = BigInteger.One;
        BigInteger gInv = ModInverse(g, n)!.Value;
        foreach (var q in factors.Keys.Order())
        {
            int e = 0;
            for (BigInteger t = m; (t % q).IsZero; t /= q)
            {
                e++;
            }

            if (e == 0)
            {
                continue;
            }

            BigInteger gamma = BigInteger.ModPow(g, m / q, n);   // an element of order q
            IndexCalculus? table = null;
            if (UseIndexCalculus(n, q))
            {
                table = new IndexCalculus(g, n, q);
                Steps.AddFormula($"Index calculus for the prime factor {q}",
                    $@"{table.FactorBaseSize} \text{{ factor-base primes}},\ {table.Relations} \text{{ relations solved modulo }} {q}", rule: "index calculus");
            }
            BigInteger residue = BigInteger.Zero, qk = BigInteger.One;
            for (int k = 0; k < e; k++)
            {
                BigInteger target = BigInteger.ModPow(h * BigInteger.ModPow(gInv, residue, n) % n, m / (qk * q), n);
                var d = table is not null ? IndexCalculusDigit(table, target, m, q) : BabyStepGiantStep(gamma, target, n, q);
                if (d is null)
                {
                    Steps.AddFormula("No digit: h is not a power of g", $@"{h} \notin \langle {g} \rangle", rule: "Pohlig-Hellman");
                    return null;
                }
                residue += d.Value * qk;
                qk *= q;
            }
            Steps.AddFormula($"Residue modulo {q}^{e}", $@"x \equiv {residue} \pmod{{{qk}}}", rule: "Pohlig-Hellman");
            // x ≡ x (mod modulus) and x ≡ residue (mod qk) with coprime moduli
            BigInteger u = ModInverse(modulus % qk, qk)!.Value;
            x += modulus * Mod((residue - x) * u, qk);
            modulus *= qk;
        }

        if (BigInteger.ModPow(g, x, n) != h)
        {
            Steps.AddFormula("Check fails: h is not a power of g", $@"{g}^{{{x}}} \not\equiv {h} \pmod{{{n}}}", rule: "Pohlig-Hellman");
            return null;
        }
        Steps.AddFormula("Combine the residues (Chinese remainder theorem)", $@"x = {x}", rule: "Pohlig-Hellman");
        return x;
    }

    /// <summary>Least $x \in [0, N]$ with $g^x \equiv h \pmod n$ by baby-step giant-step, or <c>null</c>.</summary>
    private static BigInteger? BabyStepGiantStep(BigInteger g, BigInteger h, BigInteger n, BigInteger bound)
    {
        BigInteger s = RationalMath.IntegerSqrt(bound);
        if (s * s < bound)
        {
            s++;
        }

        if (s > 1 << 26)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Baby-step table would exceed 2^26 entries");
        }

        int size = (int)s;

        var table = new Dictionary<BigInteger, int>(size);
        BigInteger value = BigInteger.One;
        for (int j = 0; j < size; j++)
        {
            if (value == h)
            {
                return j;
            }

            table.TryAdd(value, j);
            value = value * g % n;
        }

        BigInteger gamma = BigInteger.ModPow(ModInverse(g, n)!.Value, s, n); // g^{-s}
        value = h;
        for (int i = 0; i <= size; i++)
        {
            if (table.TryGetValue(value, out int j))
            {
                return i * s + j;
            }

            value = value * gamma % n;
        }
        return null;
    }

    /// <summary>
    /// Square root modulo a prime $p$ of any size: some $x$ with $x^2 \equiv a \pmod p$, or <c>null</c> when $a$ is a
    /// quadratic non-residue. The other root is $p - x$.
    /// </summary>
    /// <remarks>
    /// Euler's criterion $a^{(p-1)/2} \equiv 1$ decides solvability. For $p \equiv 3 \pmod 4$ the root is
    /// $a^{(p+1)/4}$. Otherwise the Tonelli–Shanks algorithm writes $p - 1 = q\,2^s$ with $q$ odd, takes a non-residue
    /// $z$, starts with $c = z^q$, $t = a^q$, $r = a^{(q+1)/2}$ (so that $r^2 = a t$) and, while $t \ne 1$, finds the least
    /// $i$ with $t^{2^i} = 1$, sets $b = c^{2^{s-i-1}}$ and updates $r \leftarrow r b$, $c \leftarrow b^2$,
    /// $t \leftarrow t b^2$, $s \leftarrow i$. Every round keeps $r^2 = a t$ and lowers the order of $t$, so at most $s$
    /// rounds are needed.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="p"/> is not prime.</exception>
    public static BigInteger? ModSqrt(BigInteger a, BigInteger p)
    {
        if (!PrimeNumbers.IsPrime(p))
        {
            throw new ArgumentException("p must be prime", nameof(p));
        }

        a = Mod(a, p);
        if (a.IsZero)
        {
            return BigInteger.Zero;
        }

        if (p == 2)
        {
            return a;
        }

        if (!BigInteger.ModPow(a, (p - 1) / 2, p).IsOne)
        {
            Steps.AddFormula("Euler's criterion: non-residue", $@"{a}^{{(p-1)/2}} \equiv -1 \pmod{{{p}}}", rule: "Euler's criterion");
            return null;
        }
        if ((int)(p % 4) == 3)
        {
            BigInteger root = BigInteger.ModPow(a, (p + 1) / 4, p);
            Steps.AddFormula("p = 3 (mod 4): direct formula", $@"x = {a}^{{(p+1)/4}} \equiv {root} \pmod{{{p}}}", rule: "square root modulo p");
            return root;
        }

        BigInteger q = p - 1;
        int s = 0;
        while (q.IsEven) { q >>= 1; s++; }
        BigInteger z = 2;
        while (BigInteger.ModPow(z, (p - 1) / 2, p).IsOne)
        {
            z++;
        }

        Steps.AddFormula("Decompose p - 1 and pick a non-residue", $@"p - 1 = {q} \cdot 2^{{{s}}}, \quad z = {z}", rule: "Tonelli-Shanks");

        int m = s;
        BigInteger c = BigInteger.ModPow(z, q, p);
        BigInteger t = BigInteger.ModPow(a, q, p);
        BigInteger r = BigInteger.ModPow(a, (q + 1) / 2, p);
        while (!t.IsOne)
        {
            int i = 0;
            BigInteger t2 = t;
            while (!t2.IsOne) { t2 = t2 * t2 % p; i++; }
            BigInteger b = BigInteger.ModPow(c, BigInteger.One << (m - i - 1), p);
            m = i;
            c = b * b % p;
            t = t * c % p;
            r = r * b % p;
            Steps.AddFormula($"Lower the order of t to 2^{i}", $@"b = {b},\ r = {r},\ t = {t}", rule: "Tonelli-Shanks");
        }
        Steps.AddFormula("Square root", $@"{r}^2 \equiv {a} \pmod{{{p}}}", rule: "Tonelli-Shanks");
        return r;
    }

    /// <summary>
    /// Multiplicative order of $a$ modulo $n$ for integers of any size: the least $k \ge 1$ with $a^k \equiv 1 \pmod n$,
    /// or <c>null</c> if $\gcd(a, n) \ne 1$ or $n \le 0$.
    /// </summary>
    /// <remarks>
    /// The order divides Carmichael's $\lambda(n)$; starting from $k = \lambda(n)$ every prime factor $q$ is removed as
    /// long as $a^{k/q} \equiv 1$.
    /// </remarks>
    public static BigInteger? MultiplicativeOrder(BigInteger a, BigInteger n)
    {
        if (n.Sign <= 0 || !BigInteger.GreatestCommonDivisor(a, n).IsOne)
        {
            return null;
        }

        if (n.IsOne)
        {
            return BigInteger.One;
        }

        a = Mod(a, n);
        BigInteger order = NumberTheoreticFunctions.CarmichaelLambda(n);
        foreach (var q in PrimeNumbers.PrimeFactorization(order).Keys)
        {
            while ((order % q).IsZero && BigInteger.ModPow(a, order / q, n).IsOne)
            {
                order /= q;
                Steps.AddFormula($"Remove the prime factor {q}", $@"{a}^{{{order}}} \equiv 1 \pmod{{{n}}}", rule: "multiplicative order");
            }
        }
        Steps.AddFormula("Multiplicative order", $@"\operatorname{{ord}}_{{{n}}}({a}) = {order}", rule: "multiplicative order");
        return order;
    }

    /// <summary>
    /// The least primitive root modulo $n$ for an integer of any size, or <c>null</c> if none exists. Primitive roots
    /// exist exactly for $n = 2, 4, p^k, 2p^k$ ($p$ an odd prime).
    /// </summary>
    /// <remarks>
    /// $g$ is a primitive root iff $\gcd(g, n) = 1$ and $g^{\varphi(n)/q} \not\equiv 1 \pmod n$ for every prime
    /// $q \mid \varphi(n)$. The candidates $g = 2, 3, \dots$ are tested in turn; the least primitive root is small in
    /// practice, so the cost is dominated by the factorization of $\varphi(n)$.
    /// </remarks>
    public static BigInteger? PrimitiveRoot(BigInteger n)
    {
        if (n <= 1)
        {
            return null;
        }

        if (n == 2)
        {
            return BigInteger.One;
        }

        if (n == 4)
        {
            return new BigInteger(3);
        }

        BigInteger odd = (int)(n % 4) == 2 ? n >> 1 : n;
        if (odd.IsEven)
        {
            return null;
        }

        var oddFactors = PrimeNumbers.PrimeFactorization(odd);
        if (oddFactors.Count != 1)
        {
            return null;
        }

        var (p, e) = oddFactors.First();
        BigInteger phi = BigInteger.Pow(p, e - 1) * (p - 1);
        var phiFactors = PrimeNumbers.PrimeFactorization(phi);
        Steps.AddFormula("Prime factors of the group order",
            $@"\varphi({n}) = {phi} = " + string.Join(@" \cdot ", phiFactors.Select(kv => kv.Value == 1 ? $"{kv.Key}" : $"{kv.Key}^{{{kv.Value}}}")),
            rule: "primitive root test");
        for (BigInteger g = 2; g < n; g++)
        {
            if (!BigInteger.GreatestCommonDivisor(g, n).IsOne)
            {
                continue;
            }

            BigInteger failing = BigInteger.Zero;
            foreach (var q in phiFactors.Keys)
            {
                if (BigInteger.ModPow(g, phi / q, n).IsOne) { failing = q; break; }
            }

            if (!failing.IsZero)
            {
                Steps.AddFormula($"{g} is not a primitive root", $@"{g}^{{{phi}/{failing}}} \equiv 1 \pmod{{{n}}}", rule: "primitive root test");
                continue;
            }
            Steps.AddFormula($"{g} is a primitive root",
                $@"{g}^{{{phi}/q}} \not\equiv 1 \pmod{{{n}}} \text{{ for every prime }} q \mid {phi}", rule: "primitive root test");
            return g;
        }
        return null;
    }

    private static (BigInteger gcd, BigInteger x, BigInteger y) QuietExtendedGcd(BigInteger a, BigInteger b)
    {
        BigInteger oldR = a, r = b, oldS = 1, s = 0, oldT = 0, t = 1;
        while (!r.IsZero)
        {
            BigInteger q = BigInteger.DivRem(oldR, r, out BigInteger rem);
            (oldR, r) = (r, rem);
            (oldS, s) = (s, oldS - q * s);
            (oldT, t) = (t, oldT - q * t);
        }
        return oldR.Sign < 0 ? (-oldR, -oldS, -oldT) : (oldR, oldS, oldT);
    }
}
