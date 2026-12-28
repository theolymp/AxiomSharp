# Number theory

`AxiomSharp.NumberTheory` provides primality testing, factorization, prime generation, modular arithmetic
(inverses, congruences, Chinese remainder theorem, quadratic residues, primitive roots, discrete logarithms), the
classical arithmetic functions, continued fractions and Diophantine equations. The fast routines work on 64-bit
integers (`long`); the central ones also have `BigInteger` overloads without any size limit (see
[Integers of any size](#integers-of-any-size)).
The notation follows standard number theory texts.

The implementation was recently modernized for speed and for correctness on the full 64-bit range:

* products modulo $m$ use **128-bit intermediates** (`Math.BigMul`, `UInt128`) with a pure 64-bit fast path for
  $m < 2^{32}$, and **Montgomery reduction** for large odd moduli in `ModPow` and Miller–Rabin;
* primality is decided by a **deterministic Miller–Rabin test** that is exact for every `long`;
* factorization uses trial division, Miller–Rabin, **Pollard–Brent rho** and, beyond 64 bits, Lenstra's
  **elliptic-curve method** and the **self-initialising quadratic sieve**;
* above $3.317 \cdot 10^{24}$ primes can be **proven** by the $n - 1$ method (Pocklington, Brillhart–Lehmer–Selfridge)
  or by the $n + 1$ method (Morrison, with Lucas sequences), with a certificate that can be checked independently;
* the prime sieve is **odd-only** (half the memory), and `PrimePi` uses a segmented sieve.

## Namespaces

```csharp
using AxiomSharp.NumberTheory;
```

| Type | Content |
|---|---|
| <xref:AxiomSharp.NumberTheory.PrimeNumbers> | primality, factorization, sieves, prime counting, Mersenne/Fermat numbers, Goldbach |
| <xref:AxiomSharp.NumberTheory.ModularArithmetic> | $+,-,\cdot,{}^e$ modulo $m$, inverse, congruences, CRT, Legendre/Jacobi symbols, square roots, primitive roots, discrete logarithm |
| <xref:AxiomSharp.NumberTheory.NumberTheoreticFunctions> | $\varphi$, $\mu$, $\tau$, $\sigma_k$, $J_k$, $\lambda$, partitions, gcd/lcm, perfect and amicable numbers |
| <xref:AxiomSharp.NumberTheory.ContinuedFractions> | continued fractions of rationals and of $\sqrt D$, convergents |
| <xref:AxiomSharp.NumberTheory.NumberTheoryExtensions> | short forms `n.IsPrime`, `a.Gcd(b)`, `a.Mod(m)`, `a.ModPow(e, m)`, ... for `int`, `long`, `BigInteger` |
| <xref:AxiomSharp.NumberTheory.DiophantineEquations> | $a x + b y = c$, Pell's equations $x^2 - D y^2 = \pm 1$ |

## Primality and factorization

Every function below also exists as a short form on the integer itself (`NumberTheoryExtensions`, for `int`, `long`
and `BigInteger`): `n.IsPrime`, `n.NextPrime`, `n.Factorize()`, `n.Totient`, `n.DivisorCount`, `n.Divisors()`,
`a.Gcd(b)`, `a.Lcm(b)`, `a.Mod(m)` (a residue in $[0, m)$ even for negative `a`, unlike `%`), `a.ModPow(e, m)` and
`a.ModInverse(m)`. The samples use the short forms; the static calls they forward to are shown once in the first
and in the arithmetic-function sample. Literals of type `int` need the `int` overloads, which exist for this reason.

`PrimeNumbers.IsPrime(n)` first divides by all primes up to $317$; every composite below
$331^2 = 109\,561$ has such a factor, so smaller inputs are decided immediately. Larger inputs go through the
Miller–Rabin test. Write $n - 1 = 2^{r} d$ with $d$ odd. A base $a$ is a *witness of compositeness* unless

$$
a^{d} \equiv 1 \pmod n \qquad\text{or}\qquad a^{2^{i} d} \equiv -1 \pmod n \quad \text{for some } 0 \le i < r .
$$

A composite number passes the test only for few bases (*strong pseudoprimes*). Testing the fixed bases
$\{2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37\}$ is **provably sufficient for all $n < 3.186 \cdot 10^{23}$**,
which exceeds $2^{64}$, so the result is deterministic and exact, and there is no error probability. Below
$4\,759\,123\,141$ the three bases $\{2, 7, 61\}$ are already exact and are used instead.
`MillerRabin(n, k)` runs the same fixed-base test; the parameter `k` is accepted for compatibility and ignored.

`PrimeFactorization(n)` returns a dictionary prime $\to$ exponent in ascending key order. `PrimeNumbers.Factor(n)` (for `long` and
`BigInteger`) returns the same factors as the shared factorisation type
<xref:AxiomSharp.Core.Algebra.Factored`2> with the sign of $n$ as unit, as for polynomials. After trial division
by the small primes the cofactor is split recursively: a prime is recognised by Miller–Rabin, a composite is
split by **Pollard's rho** method. It iterates $x \mapsto x^2 + c \pmod n$ and looks for a collision modulo an
unknown prime factor $p$ by $\gcd(\lvert x - y \rvert, n)$; Brent's cycle detection with batched gcds needs
about $O(p^{1/2}) \le O(n^{1/4})$ multiplications for the smallest prime factor $p$, so a 64-bit semiprime is factored
in milliseconds. The start value and the constants $c = 1, 2, 3, \dots$ are fixed, hence the result is deterministic.
`PollardRho(n)` itself returns `n` for a prime and for $n \le 1$, so on its own it must be combined with a primality
test, as `PrimeFactorization` does.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExamples.cs#PrimalityAndFactorization)]

## Generating and counting primes

* `SieveOfEratosthenes(n)` returns all primes $\le n$. The odd-only sieve stores one flag per odd number
  ($\approx n/2$ bytes) and runs in $O(n \log\log n)$; it supports $n$ up to about $4.29 \cdot 10^9$ and throws
  `ArgumentOutOfRangeException` beyond the maximum array length.
* `PrimePi(n)` $= \pi(n)$ counts primes with a segmented sieve in $O(n \log\log n)$ time and $O(\sqrt{n})$ memory.
* `NthPrime(n)` sieves up to Rosser's bound $p_n < n(\ln n + \ln\ln n)$ for $n \ge 6$.
* `NextPrime`, `PreviousPrime`, `TwinPrimes` (pairs $(p, p+2)$) and `GoldbachDecomposition` (an even $n > 2$ as
  $p + q$ with primes $p \le q$) build on `IsPrime`.
* *Mersenne numbers* $M_p = 2^p - 1$: `LucasLehmerTest(p)` decides primality of $M_p$ for a prime exponent $p$ with
  $s_0 = 4$, $s_{k+1} = s_k^2 - 2 \pmod{M_p}$; $M_p$ is prime iff $s_{p-2} \equiv 0$. `IsMersennePrime(n)` takes the
  *value* $n = 2^p - 1$ (not the exponent). `IsFermatNumber(n)` tests $n = 2^{2^k} + 1$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExamples.cs#PrimeGeneration)]

## Divisibility and congruences

* `GCD`, `LCM`: Euclid's algorithm; $\operatorname{lcm}(a,b) = \lvert a / \gcd(a,b) \cdot b \rvert$.
* `ExtendedGCD(a, b)` returns $(g, x, y)$ with $a x + b y = g = \gcd(a,b)$ (Bézout), iteratively.
* `ModInverse(a, m)` is the $x$ with $a x \equiv 1 \pmod m$, which exists iff $\gcd(a,m) = 1$ (otherwise `null`).
* `SolveLinearCongruence(a, b, m)` solves $a x \equiv b \pmod m$. With $g = \gcd(a, m)$ there is a solution iff
  $g \mid b$, and then exactly $g$ solutions modulo $m$:

$$
x \equiv x_0 + k\,\frac{m}{g} \pmod m, \qquad k = 0, 1, \dots, g - 1 .
$$

* **Chinese remainder theorem.** For pairwise coprime moduli $m_1,\dots,m_n$ the system $x \equiv a_i \pmod{m_i}$
  has the unique solution modulo $M = m_1 \cdots m_n$

$$
x \equiv \sum_{i=1}^{n} a_i\, M_i\, y_i \pmod M, \qquad M_i = \frac{M}{m_i}, \quad y_i \equiv M_i^{-1} \pmod{m_i} .
$$

  `ChineseRemainderTheorem(remainders, moduli)` returns the representative in $[0, M)$. For moduli that are not pairwise
  coprime it merges the congruences as `SolveCongruences` does (below) and returns the representative in
  $[0, \operatorname{lcm}(m_1, \dots, m_n))$, or `null` if the system is inconsistent.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExamples.cs#GcdAndCongruences)]

`GCD`, `ExtendedGCD`, `ModPow` and `ChineseRemainderTheorem` report their work through `Steps`: one step per
division with remainder $a = qb + r$, the final Bézout identity, one step per squaring and multiplication of the
square-and-multiply method (bits of the exponent from the most significant one), and for the CRT the partial moduli
$M_i$, the inverses $y_i$ and the summands $a_i M_i y_i$ of every congruence.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExamples.cs#NumberTheorySteps)]

## Powers, orders and the theorems of Fermat and Euler

`ModPow(b, e, m)` computes $b^e \bmod m$ by square-and-multiply (Montgomery multiplication for large odd $m$)
and `ModAdd`, `ModSub`, `ModMul` are overflow-free for every positive `long` modulus; negative operands are
normalized into $[0, m)$.

* **Fermat's little theorem:** $a^{p-1} \equiv 1 \pmod p$ for a prime $p \nmid a$.
* **Euler's theorem:** $a^{\varphi(n)} \equiv 1 \pmod n$ for $\gcd(a, n) = 1$.
* The *multiplicative order* $\operatorname{ord}_n(a)$ is the least $k \ge 1$ with $a^k \equiv 1 \pmod n$; it divides
  $\varphi(n)$ (and $\lambda(n)$). `MultiplicativeOrder` starts at $\varphi(n)$ and removes prime factors.
* A *primitive root* modulo $n$ has order $\varphi(n)$. They exist exactly for $n = 1, 2, 4, p^k, 2p^k$
  ($p$ an odd prime). `PrimitiveRoot(n)` returns the smallest one, or `null`.
* `DiscreteLog(g, h, p)` solves $g^x \equiv h \pmod p$ and returns the least solution $x \ge 0$. For $p \le 2^{32}$ it uses the
  baby-step giant-step method: with $m = \lceil \sqrt{p-1}\, \rceil$ write $x = i m + j$ and match
  $h\,(g^{-m})^{i} \equiv g^{j}$ (time and memory $O(\sqrt{p})$). Larger primes go through the Pohlig–Hellman reduction
  described for the `BigInteger` overload below, whose cost is governed by the largest prime factor of the order of $g$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExamples.cs#FermatAndEuler)]

## Quadratic residues

An integer $a$ is a *quadratic residue* modulo an odd prime $p$ if $x^2 \equiv a \pmod p$ has a solution.
The Legendre symbol is given by Euler's criterion:

$$
\left(\frac{a}{p}\right) \equiv a^{(p-1)/2} \pmod p, \qquad
\left(\frac{a}{p}\right) \in \{1, -1, 0\}\ \text{(residue, non-residue, } p \mid a\text{)}.
$$

The Jacobi symbol extends it to odd $n = p_1^{e_1} \cdots p_k^{e_k}$ by
$\left(\frac{a}{n}\right) = \prod_i \left(\frac{a}{p_i}\right)^{e_i}$ and is computed without factoring from

$$
\left(\frac{2}{n}\right) = (-1)^{(n^2 - 1)/8}, \qquad
\left(\frac{m}{n}\right)\left(\frac{n}{m}\right) = (-1)^{\frac{m-1}{2}\cdot\frac{n-1}{2}}\quad (m, n \text{ odd, coprime}),
$$

together with $\left(\frac{a}{n}\right) = \left(\frac{a \bmod n}{n}\right)$. For composite $n$ a Jacobi symbol of $+1$
does *not* imply that $a$ is a residue. `KroneckerSymbol(a, n)` extends the Jacobi symbol to every integer $n$ through
$\left(\frac{a}{2}\right) = 0$ for even $a$, $+1$ for $a \equiv \pm 1 \pmod 8$ and $-1$ for $a \equiv \pm 3 \pmod 8$ (and
$\left(\frac{a}{-1}\right) = \operatorname{sign}(a)$); `LegendreSymbol(a, 2)` returns this value. `ModSqrt(a, p)` finds a root of $x^2 \equiv a \pmod p$ with the
Tonelli–Shanks algorithm (a direct formula $a^{(p+1)/4}$ for $p \equiv 3 \pmod 4$); the other root is $p - x$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExamples.cs#QuadraticResidues)]

## Arithmetic functions

For $n = p_1^{e_1} \cdots p_k^{e_k}$ (all computed from `PrimeFactorization`):

$$
\varphi(n) = n \prod_{p \mid n}\left(1 - \frac{1}{p}\right), \qquad
\tau(n) = \prod_i (e_i + 1), \qquad
\sigma_k(n) = \sum_{d \mid n} d^k = \prod_i \frac{p_i^{k(e_i+1)} - 1}{p_i^{k} - 1}, \qquad
J_k(n) = n^k \prod_{p \mid n}\left(1 - p^{-k}\right),
$$

$$
\mu(n) = \begin{cases} 1 & n = 1\\ (-1)^k & n = p_1 \cdots p_k \text{ with distinct primes}\\ 0 & \text{if some } p^2 \mid n \end{cases}
\qquad
\sum_{d \mid n} \varphi(d) = n, \qquad \sum_{d \mid n} \mu(d) = \begin{cases} 1 & n = 1\\ 0 & n > 1. \end{cases}
$$

$\varphi$, $\tau$, $\sigma_k$, $J_k$ and $\mu$ are multiplicative. Further functions: the Liouville function
$\lambda_L(n) = (-1)^{\Omega(n)}$ (`LiouvilleFunction`, $\Omega$ counts prime factors with multiplicity), the von
Mangoldt function $\Lambda(n) = \ln p$ for $n = p^k$ and $0$ otherwise, and Carmichael's function
$\lambda(n)$, the exponent of the group $(\mathbb{Z}/n\mathbb{Z})^{\times}$: $\lambda(p^e) = p^{e-1}(p-1)$ for odd $p$, $\lambda(2^e) = 2^{e-2}$
for $e \ge 3$, and $\lambda(n) = \operatorname{lcm}_i \lambda(p_i^{e_i})$. A number is *perfect*, *abundant* or *deficient*
if $\sigma(n) = 2n$, $\sigma(n) > 2n$ or $\sigma(n) < 2n$; $a \ne b$ are *amicable* if $\sigma(a) - a = b$ and
$\sigma(b) - b = a$. The partition function $p(n)$ is computed with Euler's pentagonal number theorem

$$
p(n) = \sum_{k \ge 1} (-1)^{k+1}\Bigl[p\bigl(n - \tfrac{k(3k-1)}{2}\bigr) + p\bigl(n - \tfrac{k(3k+1)}{2}\bigr)\Bigr], \qquad p(0) = 1 .
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExamples.cs#ArithmeticFunctions)]

Ramanujan's function $\tau_R(n)$ (not the divisor count above) is defined by the coefficients of the series
$$
q \prod_{m \ge 1} (1 - q^m)^{24} = \sum_{n \ge 1} \tau_R(n)\, q^n = q - 24 q^2 + 252 q^3 - 1472 q^4 + \cdots .
$$
`RamanujanTau(n)` (`RamanujanTauBig` for big integers) expands the product exactly: by Jacobi's identity
$\prod (1 - q^m)^3 = \sum_{k \ge 0} (-1)^k (2k+1)\, q^{k(k+1)/2}$ it is the eighth power of a sparse series, formed by three
truncated squarings. The table costs $O(n^2)$ big-integer operations and is cached. Since
$\lvert\tau_R(n)\rvert$ exceeds $2^{63}$ from about $n \approx 1500$ on, `RamanujanTau` throws `OverflowException` there; use
`RamanujanTauBig`. The values satisfy $\tau_R(mn) = \tau_R(m)\tau_R(n)$ for coprime $m, n$, the Hecke relation
$\tau_R(p^{k+1}) = \tau_R(p)\tau_R(p^k) - p^{11}\tau_R(p^{k-1})$ and the congruence $\tau_R(n) \equiv \sigma_{11}(n) \pmod{691}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExamples.cs#RamanujanTau)]

## Integers of any size

`IsPrime`, `PrimeFactorization`, `PollardRho`, `NextPrime`, `GCD`, `LCM`, `EulerTotient`, `ExtendedGCD`, `ModInverse`,
`ModPow`, `ModAdd`, `ModSub`, `ModMul`, `SolveLinearCongruence`, `JacobiSymbol`, `LegendreSymbol`, `KroneckerSymbol`,
`DiscreteLog` and the perfect/abundant/deficient tests have `BigInteger` overloads; values that fit into a
`long` are passed on to the 64-bit code.

**Primality.** After trial division by the primes up to $317$ the Miller–Rabin test with the 13 bases
$2, 3, \dots, 41$ is exact for all $n < 3.317 \cdot 10^{24}$ (this bound is itself the smallest number that passes all 13
bases). Beyond it `IsPrime` uses the **Baillie–PSW test** (`BailliePSW`): a strong probable-prime test to base $2$ and a
*strong Lucas test*. For the latter choose the first $D$ in $5, -7, 9, -11, \dots$ with Jacobi symbol
$\left(\frac{D}{n}\right) = -1$ and $P = 1$, $Q = (1 - D)/4$. The Lucas sequences

$$
U_0 = 0,\ U_1 = 1,\ V_0 = 2,\ V_1 = P, \qquad
U_{k+1} = P U_k - Q U_{k-1}, \quad V_{k+1} = P V_k - Q V_{k-1}
$$

satisfy $U_{n+1} \equiv 0 \pmod n$ for every prime $n \nmid 2QD$. They are computed by doubling,
$U_{2k} = U_k V_k$, $V_{2k} = V_k^2 - 2Q^k$, together with $U_{2k+1} = (P U_{2k} + V_{2k})/2$ and
$V_{2k+1} = (D U_{2k} + P V_{2k})/2$. Writing $n + 1 = 2^s d$ with $d$ odd, $n$ passes if

$$
U_d \equiv 0 \pmod n \qquad\text{or}\qquad V_{2^r d} \equiv 0 \pmod n \quad\text{for some } 0 \le r < s .
$$

The pseudoprimes of the base-2 test and of the Lucas test appear to be essentially disjoint: no composite number passing
both is known, and there is none below $2^{64}$. It is not proven, however, so above $3.317 \cdot 10^{24}$ the answer
"prime" means "probable prime"; "composite" is always certain. `IsStrongProbablePrime(n, a)` and
`IsStrongLucasProbablePrime(n)` expose the two parts.

**Primality proofs.** `ProvePrime(n)` turns "probable prime" into a proof whenever $n - 1$ or $n + 1$ can be factored far
enough, and returns a `PrimalityCertificate` (or `null` for a composite $n$ or when both resist). The $n - 1$ method is
tried first. Write $n - 1 = F R$ with a
completely factored part $F = \prod q_i^{e_i}$, where $q_i^{e_i}$ is the full power of $q_i$ in $n - 1$. If for every
$q_i$ there is a base $a_i$ with

$$
a_i^{\,n-1} \equiv 1 \pmod n, \qquad \gcd\bigl(a_i^{(n-1)/q_i} - 1,\ n\bigr) = 1,
$$

then for each prime $p \mid n$ the order of $a_i$ modulo $p$ divides $n - 1$ but not $(n - 1)/q_i$. Hence $q_i^{e_i}$
divides the order and thus $p - 1$, so every prime factor satisfies $p \equiv 1 \pmod F$.

* **Pocklington:** if $(F + 1)^2 > n$, a composite $n$ would have a prime factor $p \le \sqrt n < F + 1$, a
  contradiction, so $n$ is prime.
* **Brillhart–Lehmer–Selfridge:** if only $F^3 \ge n$, then $n$ has at most two prime factors. Write
  $n = c_2 F^2 + c_1 F + 1$ with $0 \le c_1 < F$. A composite $n = (aF + 1)(bF + 1)$ has $c_2 = ab$ and $c_1 = a + b$
  (the bound $F^3 \ge n$ excludes a carry), so $c_1^2 - 4c_2 = (a - b)^2$ is a square. Hence $n$ is prime iff
  $c_1^2 - 4c_2$ is not a perfect square.
* **Morrison ($n + 1$):** write $n + 1 = F R$ with completely factored $F$ and suppose $F - 1 > \sqrt n$. Choose the first
  $P$, $Q$ with $1 \le P \le 50$, $Q \le 200$ among the first four with $\left(\frac{Q}{n}\right) = -1$, $D = P^2 - 4Q$, $\left(\frac{D}{n}\right) = -1$,
  $U_{n+1} \equiv 0 \pmod n$ and $\gcd(U_{(n+1)/q}, n) = 1$ for every prime $q \mid F$, where $U_k$ is the Lucas
  sequence with parameters $P$, $Q$. For a prime $p \mid n$, the roots $a, b$ of $x^2 - Px + Q$ modulo $p$ give
  $g = a/b$ with $g^{n+1} = 1$ and $g^{(n+1)/q} \ne 1$, so $F$ divides the order of $g$. That order divides
  $p - \left(\frac{D}{p}\right)$ (split: $g \in \mathbb F_p^{*}$; inert: $g$ lies in the norm-one group of order $p + 1$).
  Thus every prime factor satisfies $p \ge F - 1 > \sqrt n$, which is impossible for a composite $n$. The certificate
  stores $P$ and $Q$ (`PrimalityCertificate.Lucas`) and the witnesses $U_{(n+1)/q} \bmod n$, and `Verify()` recomputes them.

The factored part comes from trial division up to $10^5$, Pollard's rho, the elliptic-curve method and, for cofactors
up to 60 digits, the quadratic sieve. Prime factors of $F$ above $3.317 \cdot 10^{24}$ get their own certificate
(recursively), smaller ones are covered by the exact 13-base Miller–Rabin test. The witnesses are tried in the order
$a = 2, 3, 4, \dots$, so the certificate is deterministic. `Verify()` re-checks every condition and every nested
certificate; it needs only modular powers, Lucas sequences and gcds, no factorization. The $n - 1$ methods need
$F \ge n^{1/3}$, the Morrison method needs $F > \sqrt n + 1$ for $n + 1$. The Morrison branch is reached through
`ProvePrime` when $n - 1$ resists; the combined Brillhart–Lehmer–Selfridge bound on $n - 1$ and $n + 1$ is not implemented. A prime for
which neither $n - 1$ nor $n + 1$ factors far enough falls through to the elliptic-curve proof described next.

**Elliptic-curve certificates.** A `PrimalityCertificate` with method `EllipticCurve` holds one `EllipticCurveStep`
(`Curve`): coefficients $A, B$ of $y^2 = x^3 + Ax + B$ modulo $N$, a point $P = (X, Y)$, a number $M$ and a prime
$Q \mid M$, together with the certificate of $Q$ (so a proof is a chain $N \to Q \to Q' \to \cdots$ that ends at a prime
below $3.317 \cdot 10^{24}$ or at any other certificate). `Verify()` accepts a link if $\gcd(N, 6) = 1$, the curve is
nonsingular ($\gcd(4A^3 + 27B^2, N) = 1$), $P$ lies on it, $Q < N$, $Q > (\lceil N^{1/4} \rceil + 1)^2$, the point
$P' = (M/Q) P$ is not the point at infinity and $Q P' = \infty$, all computed with exact modular arithmetic. Every inversion
modulo $N$ either succeeds or exposes a factor of $N$ (or two points with equal abscissa that are neither equal nor
opposite), and then the verifier answers `false`. The proof of correctness: if $N$ were composite, let $p \le \sqrt N$ be a prime
factor. The computations hold modulo $p$ as well, the curve is nonsingular there, and $P'$ has order exactly $Q$ in
$E(\mathbb F_p)$ because $Q$ is prime and $P' \ne \infty$. By Hasse's bound $Q \le p + 1 + 2\sqrt p = (\sqrt p + 1)^2 \le (N^{1/4} + 1)^2$,
contradicting the size condition. The verifier trusts nothing from whoever built the certificate.

**Generating elliptic-curve proofs.** After the $n \mp 1$ methods, `ProvePrime` searches for a chain by complex multiplication
(Atkin–Morain). For discriminants $D$ of class number at most 28 (about 1600 of them up to $|D| \le 90000$, tried in order of class
number) with $\left(\frac Dn\right) = 1$ it solves $4n = t^2 + |D| v^2$ (Cornacchia), forms the candidate orders $n + 1 \mp t$
(for $D = -3$ and $D = -4$ all six and four twists), removes the primes below $2^{14}$ and keeps orders whose cofactor $q$ is a probable
prime above $(n^{1/4} + 1)^2$. It then takes a root modulo $n$ of the Hilbert class polynomial $H_D$ (computed numerically with
a fixed-point $q$-expansion and rounded, rejected if the rounding margin is not safe), builds the curve for that $j$-invariant,
chooses the twist by testing points, and recurses on $q$. A wrong polynomial or a wrong twist can only cost time, because
`Verify()` decides. The search is deterministic (fixed order of discriminants, curve families and twists) and bounded (600 curve
attempts in total); when it finds nothing, `ProvePrime` returns `null` instead of looping. A returned certificate is always
verified before it is handed out.

Measured on a loaded development machine (CPU time of the elliptic-curve search alone, several primes each):
30 digits 1 to 2 links, about 0.01 s; 50 digits 3 to 4 links, 0.03 to 0.07 s; 70 digits 5 to 7 links, 0.1 to 0.2 s; 100 digits 11 to 18
links, 0.6 to 2.1 s; 150 digits 21 to 26 links, 4 to 8 s; 200 digits 32 to 44 links, 17 to 35 s, with one of six primes tried
finding no proof. Verification takes a fraction of that (0.1 to 0.6 s at 100 digits). `ProvePrime` tries $n \mp 1$ with a small fixed effort first (trial division, Pollard rho with a step budget), then the elliptic-curve search, and only then $n \mp 1$ with the full factoring effort (elliptic-curve method, quadratic sieve), which for hard
primes took 20 to 50 s at 70 to 100 digits before the reordering.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#BigPrimalityProof)]

**Factorization.** `PrimeFactorization(BigInteger)` divides out the small primes and splits the cofactor recursively
until every part is prime or fits into a `long`. Perfect squares are split directly. Next come $2^{17}$ iterations of
Brent's variant of Pollard's rho method, which find every prime factor up to about $10^{10}$, so
$2^{67} - 1 = 193\,707\,721 \cdot 761\,838\,257\,287$ is quick. A cofactor of up to 45 digits then goes to the
**self-initialising quadratic sieve** (`QuadraticSieveFactor`, below). Up to 95 digits a short run of Lenstra's
**elliptic-curve method** (`EllipticCurveFactor`) for factors up to 15 digits (from 60 digits: 20 digits) comes first,
because it finds small factors much faster than the sieve. Larger cofactors use ECM alone. Every split is reported as
a step.

For a prime $p \mid n$, the points of an elliptic curve modulo $p$ form a finite abelian group $E(\mathbb F_p)$. Its order
lies in Hasse's interval $p + 1 - 2\sqrt p \le \#E(\mathbb F_p) \le p + 1 + 2\sqrt p$ and changes from curve to curve.
Computing modulo $n$ cannot tell the primes apart. But if $\#E(\mathbb F_p)$ is $B_1$-smooth, the multiple $kQ$ of a point
$Q$ with

$$
k = \prod_{\ell \le B_1,\ \ell \text{ prime}} \ell^{\lfloor \log_\ell B_1 \rfloor}
$$

is the neutral element modulo $p$, and $p$ divides $\gcd(Z_{kQ}, n)$. Usually this does not happen modulo the other prime
factors at the same time, so the gcd is a proper divisor. The curves are Montgomery curves $B y^2 = x^3 + A x^2 + x$ in
Suyama's parametrisation. For $\sigma = 6, 7, 8, \dots$ put $u = \sigma^2 - 5$ and $v = 4\sigma$. The start point is
$(X : Z) = (u^3 : v^3)$ and

$$
\frac{A + 2}{4} = \frac{(v - u)^3 (3u + v)}{16 u^3 v} \bmod n .
$$

This makes the group order divisible by 12, which raises the chance that it is smooth. Only $X$ and $Z$ are needed.
Doubling and the "differential" addition (which needs $P - Q$) are

$$
2P:\ \begin{cases} X = (X+Z)^2 (X-Z)^2 \\ Z = 4XZ\left((X-Z)^2 + \frac{A+2}{4}\, 4XZ\right) \end{cases}
\qquad
P + Q:\ \begin{cases} X = Z_{P-Q}\,(U + V)^2 \\ Z = X_{P-Q}\,(U - V)^2 \end{cases}
$$

Here $4XZ = (X+Z)^2 - (X-Z)^2$, $U = (X_P - Z_P)(X_Q + Z_Q)$ and $V = (X_P + Z_P)(X_Q - Z_Q)$. A Montgomery ladder
then computes $mQ$ for each prime power in $k$.

*Stage 2* also catches a group order that is $B_1$-smooth apart from a single prime $q \in (B_1, B_2]$, with
$B_2 = 100 B_1$. Take the baby steps $S_\delta = 2\delta Q$ for $1 \le \delta \le D$ and the giant steps $R = rQ$, where $r$
is odd and grows by $2D$ via $R_{r+2D} = R_r + S_D$ (difference $R_{r-2D}$). Every prime $q = r + 2\delta$ in the window
contributes the factor $X_R Z_{S_\delta} - X_{S_\delta} Z_R$. This factor vanishes modulo $p$ exactly when
$x(rQ) = x(2\delta Q)$, that is, when $(r \pm 2\delta) Q = O$. One gcd of the product with $n$ finishes the curve.

`PrimeFactorization` runs ECM in levels $(B_1, \text{curves}) = (2000, 25), (11\,000, 90), (50\,000, 300),
(250\,000, 700), \dots$, tuned to prime factors of 15, 20, 25, 30 digits. The expected effort for a prime factor $p$
grows like $\exp\bigl(\sqrt{2 \ln p \ln\ln p}\bigr)$. A 37-digit product of an 18-digit and a 20-digit prime takes about a
second, and factors of 20 to 25 digits take seconds to minutes. The sequence of $\sigma$ is fixed, so the result and the
reported steps are deterministic.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#BigEllipticCurves)]

**Quadratic sieve.** The sieve looks for many congruences $Y^2 \equiv (-1)^{e_0} p_1^{e_1} \cdots p_m^{e_m} \pmod n$
whose right-hand side splits over a *factor base* of small primes. Once there are more congruences than primes, a
subset has exponent vectors that add up to even numbers. Multiplying them gives $X^2 \equiv Y^2 \pmod n$, and
$\gcd(X - Y, n)$ is a proper factor with probability about $1/2$ for each such subset.

The congruences come from polynomials $Q(x) = (Ax + B)^2 - kn = A\,g(x)$ with $g(x) = Ax^2 + 2Bx + C$ and
$C = (B^2 - kn)/A$, for $x \in [-M, M]$. Then $(Ax + B)^2 \equiv A\,g(x) \pmod n$. The small square-free multiplier
$k$ is chosen by the Knuth–Schroeppel function so that many small primes $p$ have $\left(\frac{kn}{p}\right) = 1$; only
those can divide $Q(x)$ and form the factor base. Choosing $A = q_1 \cdots q_s \approx \sqrt{2kn}/M$ as a product of
factor-base primes keeps $\lvert g(x) \rvert \lesssim M\sqrt{kn/2}$ small. With $t_l^2 \equiv kn \pmod{q_l}$ put

$$
B_l = \frac{A}{q_l}\,\Bigl(t_l \bigl(\tfrac{A}{q_l}\bigr)^{-1} \bmod q_l\Bigr), \qquad B = \pm B_1 \pm B_2 \pm \dots \pm B_s .
$$

Every sign choice satisfies $B^2 \equiv kn \pmod A$, so one $A$ gives $2^{s-1}$ polynomials (*self-initialisation*).
They are visited in Gray-code order. Each step flips one sign, $B \leftarrow B \pm 2B_l$, and the two sieve roots
$x \equiv A^{-1}(\pm t_p - B) \pmod p$ of every factor-base prime move by $\mp 2 B_l A^{-1} \bmod p$.

Sieving adds $\log_2 p$ at all $x$ in the two root classes of every prime $p \ge 40$. Positions whose sum comes close
to $\log_2 \lvert g(x) \rvert$ are trial-divided. If the remaining cofactor $L$ lies below a multiple of the largest
factor-base prime, it is smaller than $p_{\max}^2$ and therefore prime: a *partial relation*. Two partials with the same
$L$ multiply to a full relation in which $L^2$ is a square (*large-prime variation*). Gaussian elimination over
$\mathrm{GF}(2)$ on bit-packed exponent vectors finds the dependencies.

The running time grows like $\exp\bigl(\sqrt{\ln n \ln\ln n}\bigr)$ and does not depend on the size of the factors. A
50-digit product of two 25-digit primes takes well under a second, 60 digits about ten seconds and 70 digits about two
minutes.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#BigQuadraticSieve)]

**Congruences.** `SolveCongruences(remainders, moduli)` solves $x \equiv a_i \pmod{m_i}$ also for moduli that are
**not** pairwise coprime. It merges the congruences one at a time: with $g = \gcd(m, n)$ the pair
$x \equiv a \pmod m$, $x \equiv b \pmod n$ is solvable iff $g \mid b - a$, and then

$$
x = a + m k, \qquad k \equiv \frac{b - a}{g}\left(\frac{m}{g}\right)^{-1} \pmod{\frac{n}{g}}, \qquad
x \text{ unique modulo } \operatorname{lcm}(m, n) .
$$

The result is a `CongruenceClass(Residue, Modulus)`, or `null` for an inconsistent system. In the same way
`SolveLinearCongruence(BigInteger a, b, m)` returns the single class $x \equiv x_0 \pmod{m/g}$. `ModPow` accepts negative
exponents through $b^{-e} = (b^{-1})^e$.

**Discrete logarithms (Pohlig–Hellman).** `DiscreteLog(g, h, n, order)` works for any modulus $n$ coprime to $g$. Let $M$ be
the optional `order` (a multiple of $\operatorname{ord}_n(g)$, such as $p - 1$) or else $\varphi(n)$. The exact order
$m = \operatorname{ord}_n(g)$ follows from the factorization of $M$ by removing prime factors $q$ while $g^{m/q} \equiv 1$. For
each prime power $q^e \parallel m$ the element $\gamma = g^{m/q}$ has order $q$, and the residue
$x \bmod q^e = d_0 + d_1 q + \dots + d_{e-1}q^{e-1}$ is found one digit at a time:

$$
d_k = \log_\gamma\Bigl(\bigl(h\, g^{-(d_0 + d_1 q + \dots + d_{k-1}q^{k-1})}\bigr)^{m/q^{k+1}}\Bigr), \qquad 0 \le d_k \lt q,
$$

each by baby-step giant-step in the subgroup of order $q$ ($\lceil\sqrt q\,\rceil$ table entries). The Chinese remainder
theorem combines the residues to the unique $x \in [0, m)$ (hence the least solution), and a final check $g^x \equiv h$
returns `null` when $h \notin \langle g\rangle$. The work is about $\sum_i e_i\sqrt{q_i}$ group operations plus the
factorizations, so an order with only small prime factors is solved quickly whatever the size of $n$. If $g^M \not\equiv 1$,
`order` is used as an upper bound of the order and the whole problem is solved by baby-step giant-step; bounds up to $2^{32}$
also take that direct route.

**Index calculus for large prime factors.** Baby-step giant-step needs $\lceil\sqrt q\,\rceil$ table entries and is limited to
$2^{26}$ of them ($q \lesssim 4.5\cdot 10^{15}$). For a prime factor $2^{40} \lt q \lt 2^{63}$ of the order with $q^2 \nmid p - 1$
and a prime modulus $p \lt 2^{124}$, the digit is found by index calculus instead. Since $q \parallel p - 1$, the map

$$
L : \mathbb{F}_p^* \to \mathbb{Z}/q, \qquad a^{(p-1)/q} = \zeta^{L(a)}, \qquad L(ab) = L(a) + L(b), \quad L(g) = 1,
$$

is a homomorphism ($\zeta = g^{(p-1)/q} \ne 1$ because $q \mid \operatorname{ord}_p(g)$). The factor base is the set of primes
$\ell_1, \dots, \ell_F \le B = \exp\bigl(\tfrac12\sqrt{\ln p\,\ln\ln p}\bigr)$. For $a = g^k \ell$ ($\ell$ a factor-base prime
whose column is still open) the extended Euclidean algorithm on $(p, a)$, stopped at the first remainder $u \le \sqrt p$, gives
$a v \equiv u$ with $|u|, |v| \le \sqrt p$. If both are $B$-smooth, $u = \pm\prod \ell_i^{e_i}$, $|v| = \prod \ell_i^{f_i}$, then

$$
k + L(\ell) \equiv \sum_{i=1}^{F} (e_i - f_i)\, L(\ell_i) \pmod q
$$

($L(-1) = 0$ since $(p-1)/q$ is even). The relations are reduced to row echelon form modulo $q$ as they arrive; once all $F$
columns have a pivot, back substitution gives every $L(\ell_i)$. One more smooth element $t g^j$ yields
$L(t) = \sum (e_i - f_i) L(\ell_i) - j$, and the digit of the subgroup problem is $d = L(t)/L(\gamma)$ with
$L(\gamma) = m/q \bmod q$. Splitting $a$ into two numbers of size $\sqrt p$ makes smoothness much more likely than for $a$ itself;
the cost depends on $p$, not on $q$, and is a fraction of a second for $p \approx 10^{21}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#IndexCalculus)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#BigPrimality)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#BigCongruences)]

**Arithmetic functions, square roots and primitive roots.** The multiplicative functions $\mu$, $\tau$, $\sigma_k$,
$J_k$ and Carmichael's $\lambda$ have `BigInteger` overloads that evaluate the product formulas over the factorization
$n = \prod p_i^{e_i}$ without overflow, for example $\sigma_k(n) = \prod_i \frac{p_i^{k(e_i+1)} - 1}{p_i^k - 1}$ and
$\lambda(n) = \operatorname{lcm}_i \lambda(p_i^{e_i})$. `ModSqrt(a, p)` solves $x^2 \equiv a \pmod p$ for a prime of any
size with the Tonelli–Shanks algorithm: write $p - 1 = q\,2^s$ with odd $q$, pick a non-residue $z$ and start with
$c = z^q$, $t = a^q$, $r = a^{(q+1)/2}$, so that $r^2 = at$. While $t \ne 1$ let $i$ be the least exponent with
$t^{2^i} = 1$ and set

$$
b = c^{2^{s-i-1}}, \qquad r \leftarrow rb, \qquad c \leftarrow b^2, \qquad t \leftarrow tb^2, \qquad s \leftarrow i .
$$

The relation $r^2 = at$ is preserved and the order of $t$ drops in every round, so after at most $s$ rounds $t = 1$ and
$r^2 = a$. `MultiplicativeOrder(a, n)` starts from $\lambda(n)$ and removes prime factors $q$ while $a^{k/q} \equiv 1$;
`PrimitiveRoot(n)` tests $g = 2, 3, \dots$ with the criterion $g^{\varphi(n)/q} \not\equiv 1$ for every prime $q \mid \varphi(n)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#BigArithmeticFunctions)]

## Continued fractions

A *simple continued fraction* is

$$
[a_0; a_1, a_2, \dots] = a_0 + \cfrac{1}{a_1 + \cfrac{1}{a_2 + \cdots}}, \qquad a_0 \in \mathbb{Z},\ a_k \ge 1 \ (k \ge 1).
$$

`ContinuedFractions.Expand(r)` expands a rational number with Euclid's algorithm, $a_k = \lfloor x_k \rfloor$,
$x_{k+1} = 1 / (x_k - a_k)$; it terminates, and the last term is $\ge 2$ if there are at least two. `Evaluate` computes
the value back. `Convergents` returns the convergents $p_k / q_k = [a_0; \dots, a_k]$ from

$$
p_k = a_k p_{k-1} + p_{k-2}, \qquad q_k = a_k q_{k-1} + q_{k-2}, \qquad p_{-1} = 1,\ p_{-2} = 0,\ q_{-1} = 0,\ q_{-2} = 1,
$$

with $p_k q_{k-1} - p_{k-1} q_k = (-1)^{k-1}$, so every convergent is in lowest terms; the convergents are best
approximations, $\left\lvert x - p_k/q_k \right\rvert < 1/q_k^2$.

The continued fraction of $\sqrt D$ for a non-square $D$ is periodic, $\sqrt D = [a_0; \overline{a_1, \dots, a_r}]$, and
its period ends with $a_r = 2 a_0$. `ExpandSquareRoot(D)` computes it with integers only:

$$
m_0 = 0,\ d_0 = 1,\ a_0 = \lfloor \sqrt D \rfloor, \qquad
m_{k+1} = d_k a_k - m_k, \quad d_{k+1} = \frac{D - m_{k+1}^2}{d_k}, \quad a_{k+1} = \left\lfloor \frac{a_0 + m_{k+1}}{d_{k+1}} \right\rfloor .
$$

The result is a `PeriodicContinuedFraction(IntegerPart, Period)` with `Term(k)`, `Terms(n)` and `Convergents(n)`; for a
perfect square the period is empty.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#ContinuedFractions)]

## Diophantine equations

**Linear equations.** $a x + b y = c$ with $(a, b) \ne (0, 0)$ has integer solutions iff $g = \gcd(a, b)$ divides $c$.
If $a u + b v = g$ (extended Euclidean algorithm), all solutions are

$$
x = u\,\frac{c}{g} + \frac{b}{g}\,t, \qquad y = v\,\frac{c}{g} - \frac{a}{g}\,t, \qquad t \in \mathbb{Z} .
$$

`DiophantineEquations.SolveLinear(a, b, c)` returns them as a `LinearDiophantineSolution(X0, Y0, StepX, StepY)` with
$0 \le x_0 < \lvert b/g \rvert$ (or `null`); `At(t)` gives one solution and `General(t)` the two expressions in a
parameter variable.

**Pell's equation.** For a positive non-square $D$ the equation $x^2 - D y^2 = 1$ has infinitely many solutions. With the
period length $r$ of $\sqrt D$ and its convergents $p_k/q_k$,

$$
p_{r-1}^2 - D\,q_{r-1}^2 = (-1)^{r},
$$

so the fundamental (least positive) solution is $(p_{r-1}, q_{r-1})$ for even $r$ and $(p_{2r-1}, q_{2r-1})$ for odd
$r$ (`SolvePell`). The *negative* equation $x^2 - D y^2 = -1$ is solvable iff $r$ is odd, with fundamental solution
$(p_{r-1}, q_{r-1})$ (`SolveNegativePell`, otherwise `null`). All positive solutions are powers of the fundamental
solution $(x_1, y_1)$:

$$
x_k + y_k \sqrt D = \left(x_1 + y_1 \sqrt D\right)^k, \qquad
x_{k+1} = x_1 x_k + D\, y_1 y_k, \quad y_{k+1} = x_1 y_k + y_1 x_k ,
$$

all $k \ge 1$ for $x^2 - D y^2 = 1$ and the odd powers of the $-1$ solution for $-1$; `PellSolutions(D, negative)` lists
them lazily. The fundamental solution can be huge even for small $D$: for $D = 61$ it is
$(1\,766\,319\,049,\ 226\,153\,980)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryBigExamples.cs#Diophantine)]

## Roots modulo n

`ModularArithmetic.ModularRoots(a, k, m)` returns every $x\in[0,m)$ with $x^k\equiv a \pmod m$, using the factorization of $m$ and the Chinese remainder theorem.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExtensionExamples.cs#ModularRoots)]

## Sums of squares

`SumsOfSquares.R2`, `R4` and `R8` count the representations (signs and order included); `TwoSquares`, `ThreeSquares` and `FourSquares` return one representation, or `null` if none exists.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExtensionExamples.cs#SumsOfSquaresSample)]

## Binary quadratic forms

`BinaryQuadraticForm(a, b, c)` is $ax^2+bxy+cy^2$: reduction (definite, indefinite and square discriminant) with the transforming matrix, `EquivalenceTo`, Dirichlet composition, `ReducedForms`, `ClassGroupOf` (negative discriminants) and `Represent`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExtensionExamples.cs#QuadraticForms)]

## Lattice reduction

`LatticeReduction.Lll` reduces linearly independent rational rows exactly and returns the unimodular matrix. `FindIntegerRelation` searches small integers $c_i$ with $\sum c_iv_i\approx0$; unless `IsExact` is true the result is only a candidate.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExtensionExamples.cs#Lattices)]

## Dirichlet characters

`DirichletGroup(n)` lists the characters modulo $n$; values and Gauss sums are exact cyclotomic numbers, with `Conductor`, `IsPrimitive`, products and conjugates.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExtensionExamples.cs#DirichletCharacters)]

## p-adic numbers and Hilbert symbols

`PAdicNumber` is a $p$-adic number of finite precision (field operations, valuation, `Sqrt`, all `Roots` of a polynomial by Hensel lifting). `TernaryForms.HilbertSymbol` gives the local symbols and `Solve` a non-zero rational solution of $ax^2+by^2=cz^2$, or `null` if only zero solves it.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExtensionExamples.cs#PAdics)]

## Fraction and number representations

`Representations` covers Farey sequences, Stern–Brocot paths, greedy Egyptian fractions, Zeckendorf representations and the Frobenius number of any number of coins.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberTheoryExtensionExamples.cs#RepresentationSamples)]

## Exact vs. approximate

Everything is exact integer arithmetic. The `long` functions whose result can exceed the `long` range ($\sigma$,
$\sigma_k$, $J_k$, `PartitionFunction`, `LCM`, `ChineseRemainderTheorem`, `NextPrime`) use checked arithmetic and throw
`OverflowException` rather than return a wrong value; use the `BigInteger` overloads where they exist. Above
$3.317 \cdot 10^{24}$ a "prime" answer of `IsPrime(BigInteger)` comes from the Baillie–PSW test (see above); `ProvePrime`
turns it into a proof when $n - 1$ factors far enough. The only floating-point result is
`VonMangoldtFunction` ($\ln p$ as `double`).

The sieves, `PrimePi`, `NthPrime` and the amicable-pair search take `long` arguments, since their size is bounded by memory
or running time anyway: `SieveOfEratosthenes`, `TwinPrimes` and `NthPrime` allocate $\approx n/2$ bytes and are limited by
the maximum array length ($n \lesssim 4.29 \cdot 10^9$), `PrimePi` (segmented) is not, and `FindAmicablePairs(n)` uses a
$4n$-byte divisor-sum table for $n \le 5 \cdot 10^7$ and factorizes each candidate beyond. `GCD(long.MinValue, 0)` throws
`OverflowException` in the `long` overload, because the result $2^{63}$ is not a `long`; the `BigInteger` overload returns it.

`VonMangoldtFunction(n, digits)` returns $\Lambda(n)$ as a rational number with the requested decimal places.

## Limitations and known issues

* `FareySequence` is limited to order 5000, `EgyptianFraction` to $0\le x\le 4$ (greedy, not shortest), `FrobeniusNumber` to a smallest coin of at most $10^6$.
* A `PAdicNumber` is known only to its precision; a value that is zero to that precision is not proved to be zero. `Roots` needs $p\le 10^5$ and throws `NotSupportedException` when separating very close roots needs more than $2\cdot10^7$ residue steps. `TernaryForms.Solve` factors the coefficients.
* Dirichlet groups are built for moduli up to $10^6$; Gauss sums are limited to level $10^4$.
* LLL needs linearly independent rows. `FindIntegerRelation` gives no proof that no relation exists when it returns `null`, and a relation with `IsExact == false` is a numerical candidate.
* Class groups are listed for $|D|\le 10^8$; reduction cycles of indefinite forms are limited to $10^6$ forms; composition needs positive definite forms for $D<0$ and is not defined for $D=0$.
* The counts `R2`, `R4`, `R8` factor $n$. For large $n$, `ThreeSquares` and `FourSquares` search for summands of a prime shape and throw `NotSupportedException` after 200000 attempts.
* `ModularRoots` factors the modulus; it throws `NotSupportedException` when more than `maxSolutions` (default 10000) roots exist, or when $p\mid k$ for a prime $p>10^6$ dividing the modulus.
* **Primality proofs are practical up to about 150 digits.** Above $3.317 \cdot 10^{24}$, `ProvePrime` uses a factored part of
  $n - 1$ or $n + 1$ and otherwise the elliptic-curve search, which reliably finds chains up to roughly 150 digits and sometimes
  fails at 200 digits (the table of class numbers up to 28 yields no order with a probable-prime cofactor, or the 600-curve
  budget runs out). Then only the Baillie–PSW answer remains: no counterexample is known, but none is ruled out (test:
  `IsPrime_StrongPseudoprimesToManyBases_AreRejected`). The full-effort $n \mp 1$ attempts run last; the curve
  arithmetic is affine with one inversion per operation.
* **Factoring beyond 70 digits.** The quadratic sieve takes about two minutes at 70 digits, and every further 10 digits
  multiply the time by more than ten (days at 95 digits). Larger cofactors fall back to ECM, which needs about $\exp\bigl(\sqrt{2\ln p\ln\ln p}\bigr)$ group operations for
  the second-largest prime factor $p$. There is no number field sieve. Every `BigInteger` function that needs a
  factorization (`DiscreteLog`, $\varphi$, $\lambda$, orders) inherits this.
* **`DiscreteLog` beyond index calculus.** A prime factor $q \gtrsim 4.5\cdot 10^{15}$ of the order is solved by index
  calculus only for a prime modulus $p \lt 2^{124}$ with $q \lt 2^{63}$ and $q^2 \nmid p - 1$; its running time
  grows like $\exp\bigl(c\sqrt{\ln p\ln\ln p}\bigr)$, so it is practical up to about 25 digits of $p$. Other cases
  (composite moduli with such a factor, $q \ge 2^{63}$) throw
  `ArgumentOutOfRangeException`; there is no number field sieve.

## See also

* API reference: <xref:AxiomSharp.NumberTheory.PrimeNumbers>, <xref:AxiomSharp.NumberTheory.ModularArithmetic>,
  <xref:AxiomSharp.NumberTheory.NumberTheoreticFunctions>
* [Combinatorics](combinatorics.md): partitions, Fibonacci and Catalan numbers.
* [Core](core.md): exact `Rational` arithmetic for results that are not integers.
