# RSA (1978)

R. L. Rivest, A. Shamir and L. Adleman, "A Method for Obtaining Digital Signatures and Public-Key Cryptosystems",
Communications of the ACM 21(2), 1978, [DOI 10.1145/359340.359342](https://doi.org/10.1145/359340.359342).

## What the paper solved

Before public-key cryptography, sender and receiver had to share a secret key before they could talk privately.
Diffie and Hellman had proposed in 1976 that the key for encrypting could be published while the key for decrypting
stays secret. The paper gave a concrete function of this kind, built on modular powers of integers, whose secret part is
the factorisation of a large number. The same function also yields digital signatures.

The samples use `AxiomSharp.NumberTheory`, `System.Numerics.BigInteger` and `System.Text.Encoding`.

## The key

Choose two different primes $p$ and $q$ and multiply them. Euler's totient $\varphi(n)$ counts the numbers from $1$ to
$n$ that are coprime to $n$:

$$
n = pq, \qquad \varphi(n) = (p-1)(q-1)
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaPrimes)]

Choose the public exponent $e$ coprime to $\varphi(n)$. The private exponent $d$ is its inverse:

$$
\gcd(e, \varphi(n)) = 1, \qquad e d \equiv 1 \pmod{\varphi(n)}
$$

We pick $e$ first and derive $d$, as is usual today; the two exponents play symmetric roles.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaExponents)]

The inverse comes from the extended Euclidean algorithm, which finds $x, y$ with

$$
e x + \varphi(n)\, y = \gcd(e, \varphi(n)) = 1 \quad\Longrightarrow\quad d \equiv x \pmod{\varphi(n)}
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaEuclid)]

The public key is $(n, e)$, the private key is $d$.

The least common multiple $\lambda(n) = \operatorname{lcm}(p-1, q-1)$ can replace $\varphi(n)$. The proof below only
needs $e d - 1$ to be a multiple of both $p - 1$ and $q - 1$, and $\lambda(n)$ is the smallest such number. It gives a
shorter $d$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaLambda)]

## Encrypting and decrypting

A message is a number $0 \le m < n$. A short text becomes one by reading its bytes as the digits of a number in base
256:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaText)]

Encryption raises to the public exponent, decryption to the private one:

$$
c = m^e \bmod n, \qquad m = c^d \bmod n
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaEncrypt)]

## Why it works

Write $ed = 1 + k(p-1)$. If $p$ does not divide $m$, Fermat's little theorem $m^{p-1} \equiv 1 \pmod p$ (Euler's theorem
for a prime modulus) gives

$$
m^{ed} = m \cdot \left(m^{p-1}\right)^{k} \equiv m \pmod p
$$

If $p$ divides $m$, both sides are $0$ modulo $p$. So $m^{ed} \equiv m \pmod p$ holds for every $m$, and likewise modulo
$q$. The Chinese remainder theorem says that two different primes together determine a residue modulo $pq$, hence

$$
\left(m^e\right)^d \equiv m \pmod n \quad \text{for all } m
$$

For a small key all residues can be tried, including those that share a factor with $n$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaAllResidues)]

## Signatures

The same two operations with the roles swapped: only the owner of $d$ can produce $s$, everyone can check it with the
public key.

$$
s = m^d \bmod n, \qquad s^e \bmod n \stackrel{?}{=} m
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaSign)]

## Speed

Repeated squaring walks through the binary digits of the exponent $k$: one squaring per digit after the first, and one
more multiplication for each further digit $1$.

$$
\text{multiplications} = (\text{bits}(k) - 1) + (\text{ones}(k) - 1)
$$

A small public exponent such as $17 = 10001_2$ makes encryption cheap:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaCount)]

The owner of the key knows $p$ and $q$ and can decrypt modulo each prime separately, with exponents and numbers of about
half the length, then combine the two results by the Chinese remainder theorem:

$$
m_p = c^{d \bmod (p-1)} \bmod p, \qquad m_q = c^{d \bmod (q-1)} \bmod q
$$

$$
m \equiv m_p \pmod p, \qquad m \equiv m_q \pmod q
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaCrt)]

The two halves need $12 + 18$ multiplications here, about as many as the single power, but each works with numbers half as
long, which is cheaper.

## Attacks

**Factoring.** Whoever factors $n$ obtains $\varphi(n)$ and then $d$ exactly as the owner did. For a small $n$ this is
immediate:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaFactor)]

**Small exponent, short message.** If $m^e < n$, no reduction happens and $c = m^e$ is an ordinary power. Its integer
root is the message:

$$
m^3 < n \quad\Longrightarrow\quad m = \sqrt[3]{c}
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaCubeRoot)]

**The same message to three receivers** (Håstad's broadcast attack). With $e = 3$ and pairwise coprime moduli, the
Chinese remainder theorem turns the three ciphertexts into $m^3$ modulo $n_1 n_2 n_3$. Since $m$ is smaller than each
modulus, $m^3 < n_1 n_2 n_3$, so this is $m^3$ itself:

$$
x \equiv c_i \pmod{n_i}, \ i = 1, 2, 3 \quad\Longrightarrow\quad x = m^3, \quad m = \sqrt[3]{x}
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaBroadcast)]

No modulus was factored.

## A real size

The library's integers have no size limit, so the same lines work with a modulus of 2048 bits. To make the result
reproducible, the primes here are derived from fixed strings. That is good for a test and useless as a secret:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaGenerate)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaRealSize)]

## Limits

This is **textbook RSA**, the bare mathematics:

* It is deterministic: equal messages give equal ciphertexts, and guesses can be checked with the public key.
* It has no padding: ciphertexts and signatures can be combined, since $m_1^e m_2^e = (m_1 m_2)^e$.
* AxiomSharp is not constant time: running times depend on the secret numbers.

**Never use these lines to protect data.** Use
[`System.Security.Cryptography.RSA`](https://learn.microsoft.com/dotnet/api/system.security.cryptography.rsa) with OAEP
for encryption and PSS for signatures.

The two agree on the mathematics. Here .NET signs with the key from above, and the modular power of this page recovers
the padded block that .NET built (PKCS#1 v1.5, whose layout is fixed and therefore easy to check):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/RsaPaperExamples.cs#RsaDotNet)]
