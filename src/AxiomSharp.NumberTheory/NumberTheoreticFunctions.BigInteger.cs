using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.NumberTheory;

/// <summary>Arithmetic functions for integers of any size (<see cref="BigInteger"/>).</summary>
public static partial class NumberTheoreticFunctions
{
    /// <summary>
    /// Greatest common divisor of integers of any size, $\gcd(a, b) \ge 0$ (also $\gcd(-2^{63}, 0) = 2^{63}$, which does
    /// not fit into the <see cref="long"/> overload). Reports one step per division with remainder.
    /// </summary>
    public static BigInteger GCD(BigInteger a, BigInteger b)
    {
        if (!Steps.IsRecording)
        {
            return BigInteger.GreatestCommonDivisor(a, b);
        }

        BigInteger x = BigInteger.Abs(a), y = BigInteger.Abs(b);
        while (!y.IsZero)
        {
            Steps.AddFormula($"Divide {x} by {y}", $@"{x} = {x / y} \cdot {y} + {x % y}", rule: "Euclidean algorithm");
            (x, y) = (y, x % y);
        }
        Steps.AddFormula("The last non-zero remainder is the gcd", $@"\gcd({a}, {b}) = {x}", rule: "Euclidean algorithm");
        return x;
    }

    /// <summary>Least common multiple $\operatorname{lcm}(a, b) = \lvert a b \rvert / \gcd(a, b)$ (0 if one argument is 0).</summary>
    public static BigInteger LCM(BigInteger a, BigInteger b)
    {
        if (a.IsZero || b.IsZero)
        {
            return BigInteger.Zero;
        }

        return BigInteger.Abs(a / BigInteger.GreatestCommonDivisor(a, b) * b);
    }

    /// <summary>
    /// Euler's totient $\varphi(n) = n \prod_{p \mid n} (1 - 1/p)$ for an integer of any size, from
    /// <see cref="PrimeNumbers.PrimeFactorization(BigInteger)"/>.
    /// </summary>
    public static BigInteger EulerTotient(BigInteger n)
    {
        if (n <= 0)
        {
            throw new ArgumentException("n must be positive", nameof(n));
        }

        BigInteger result = n;
        foreach (var p in PrimeNumbers.PrimeFactorization(n).Keys)
        {
            result = result / p * (p - 1);
        }

        return result;
    }

    /// <summary>
    /// Möbius function for an integer of any size: $\mu(n) = (-1)^k$ if $n$ is the product of $k$ distinct primes,
    /// $\mu(n) = 0$ if the square of a prime divides $n$, and $0$ for $n \le 0$.
    /// </summary>
    public static int MoebiusFunction(BigInteger n)
    {
        if (n.Sign <= 0)
        {
            return 0;
        }

        if (n.IsOne)
        {
            return 1;
        }

        var factors = PrimeNumbers.PrimeFactorization(n);
        int mu = factors.Values.Any(e => e > 1) ? 0 : (factors.Count % 2 == 0 ? 1 : -1);
        Steps.AddFormula("Möbius function from the factorization", $@"\mu({n}) = {mu}", rule: "Möbius function");
        return mu;
    }

    /// <summary>
    /// Number of divisors $\tau(n) = \prod_i (e_i + 1)$ for $n = \prod_i p_i^{e_i}$ of any size ($0$ for $n \le 0$).
    /// </summary>
    public static BigInteger DivisorCount(BigInteger n)
    {
        if (n.Sign <= 0)
        {
            return BigInteger.Zero;
        }

        BigInteger count = BigInteger.One;
        foreach (var e in PrimeNumbers.PrimeFactorization(n).Values)
        {
            count *= e + 1;
        }

        Steps.AddFormula("Product of the exponents plus one", $@"\tau({n}) = {count}", rule: "divisor count");
        return count;
    }

    /// <summary>Sum of divisors $\sigma(n) = \sigma_1(n)$ for an integer of any size ($0$ for $n \le 0$).</summary>
    public static BigInteger DivisorSum(BigInteger n) => DivisorSumPower(n, 1);

    /// <summary>
    /// Divisor function $\sigma_k(n) = \sum_{d \mid n} d^k = \prod_i \frac{p_i^{k(e_i + 1)} - 1}{p_i^k - 1}$
    /// ($\tau(n)$ for $k = 0$) for an integer of any size; never overflows. $0$ for $n \le 0$.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="k"/> is negative.</exception>
    public static BigInteger DivisorSumPower(BigInteger n, int k)
    {
        if (k < 0)
        {
            throw new ArgumentException("Exponent must be non-negative", nameof(k));
        }

        if (n.Sign <= 0)
        {
            return BigInteger.Zero;
        }

        if (k == 0)
        {
            return DivisorCount(n);
        }

        BigInteger sum = BigInteger.One;
        foreach (var (p, e) in PrimeNumbers.PrimeFactorization(n))
        {
            BigInteger pk = BigInteger.Pow(p, k);
            BigInteger factor = (BigInteger.Pow(pk, e + 1) - 1) / (pk - 1);
            Steps.AddFormula($"Factor of the prime power {p}^{e}",
                $@"1 + {p}^{{{k}}} + \dots + {p}^{{{k * e}}} = {factor}", rule: "multiplicativity of the divisor function");
            sum *= factor;
        }
        Steps.AddFormula("Product of the factors", $@"\sigma_{{{k}}}({n}) = {sum}", rule: "multiplicativity of the divisor function");
        return sum;
    }

    /// <summary>
    /// Jordan's totient $J_k(n) = n^k \prod_{p \mid n} (1 - p^{-k}) = \prod_i p_i^{k(e_i - 1)} (p_i^k - 1)$ for an
    /// integer of any size ($J_1 = \varphi$); $0$ for $n \le 0$.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="k"/> is negative.</exception>
    public static BigInteger JordanTotient(BigInteger n, int k)
    {
        if (k < 0)
        {
            throw new ArgumentException("Exponent must be non-negative", nameof(k));
        }

        if (n.Sign <= 0)
        {
            return BigInteger.Zero;
        }

        BigInteger result = BigInteger.One;
        foreach (var (p, e) in PrimeNumbers.PrimeFactorization(n))
        {
            BigInteger pk = BigInteger.Pow(p, k);
            result *= BigInteger.Pow(pk, e - 1) * (pk - 1);
        }
        Steps.AddFormula("Product over the prime powers", $@"J_{{{k}}}({n}) = {result}", rule: "Jordan's totient");
        return result;
    }

    /// <summary>
    /// Carmichael's function $\lambda(n)$ for an integer of any size: the exponent of the unit group
    /// $(\mathbb{Z}/n\mathbb{Z})^\times$, i.e. the least $m \ge 1$ with $a^m \equiv 1 \pmod n$ for all $a$ coprime to $n$.
    /// </summary>
    /// <remarks>
    /// $\lambda$ is the lcm of its values on the prime powers of $n$: $\lambda(p^e) = p^{e-1}(p - 1)$ for odd $p$,
    /// $\lambda(2) = 1$, $\lambda(4) = 2$ and $\lambda(2^e) = 2^{e-2}$ for $e \ge 3$. Returns $0$ for $n \le 0$.
    /// </remarks>
    public static BigInteger CarmichaelLambda(BigInteger n)
    {
        if (n.Sign <= 0)
        {
            return BigInteger.Zero;
        }

        BigInteger lambda = BigInteger.One;
        foreach (var (p, e) in PrimeNumbers.PrimeFactorization(n))
        {
            BigInteger component = p == 2 && e >= 3 ? BigInteger.Pow(2, e - 2) : BigInteger.Pow(p, e - 1) * (p - 1);
            Steps.AddFormula($"Value on the prime power {p}^{e}", $@"\lambda({p}^{{{e}}}) = {component}", rule: "Carmichael function");
            lambda = LCM(lambda, component);
        }
        Steps.AddFormula("Least common multiple", $@"\lambda({n}) = {lambda}", rule: "Carmichael function");
        return lambda;
    }

    /// <summary>Whether $\sigma(n) = 2n$ for an integer of any size (via <see cref="DivisorSum(BigInteger)"/>).</summary>
    public static bool IsPerfectNumber(BigInteger n) => n > 1 && DivisorSum(n) == 2 * n;

    /// <summary>Whether $\sigma(n) \gt 2n$ for an integer of any size.</summary>
    public static bool IsAbundantNumber(BigInteger n) => n > 1 && DivisorSum(n) > 2 * n;

    /// <summary>Whether $\sigma(n) \lt 2n$ for an integer of any size; $1$ is deficient, $n \le 0$ is not.</summary>
    public static bool IsDeficientNumber(BigInteger n) => n.IsOne || (n > 1 && DivisorSum(n) < 2 * n);
}
