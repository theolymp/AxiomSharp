# A mathematical theory of communication (1948)

C. E. Shannon, "A Mathematical Theory of Communication", Bell System Technical Journal 27, 1948, in two parts:
[DOI 10.1002/j.1538-7305.1948.tb01338.x](https://doi.org/10.1002/j.1538-7305.1948.tb01338.x) (pages 379-423) and
[DOI 10.1002/j.1538-7305.1948.tb00917.x](https://doi.org/10.1002/j.1538-7305.1948.tb00917.x) (pages 623-656).

## What the paper solved

The paper asks how much can be sent through a channel that disturbs what it carries, and how compactly a source of
messages can be written down. It measures information by probabilities alone, without regard to meaning. With this
measure it shows that every source has a limit of compression and every channel a largest rate, the capacity, below
which the error can be made as small as desired.

The samples use `AxiomSharp.Statistics`, `AxiomSharp.Calculus`, `AxiomSharp.Core.Expressions`,
`AxiomSharp.Core.NumberSystems` and `System.Globalization`. Logarithms of rational numbers are mostly irrational, so
results are exact expressions. Two helpers print six decimals and define the entropy $H_2$ of a yes-or-no question:

$$
H_2(p) = -p \log_2 p - (1-p) \log_2 (1-p)
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonHelpers)]

## Information and entropy

An event of probability $p$ carries $-\log_2 p$ bits: rare events tell more, and the information of independent events
adds up, because their probabilities multiply. The entropy is the average over all outcomes:

$$
H = -\sum_i p_i \log_2 p_i
$$

Here one outcome is twice as likely as the other:

$$
H\left(\tfrac23, \tfrac13\right) = \log_2 3 - \tfrac23
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonEntropy)]

The base 2 fixes the unit. One bit is the answer to one fair yes-or-no question, and $2^k$ equally likely outcomes
need $k$ of them:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonBits)]

## Properties

For $n$ outcomes the entropy lies between $0$, when one of them is certain, and $\log_2 n$:

$$
0 \le H \le \log_2 n
$$

No term $-p_i \log_2 p_i$ is negative. For the upper bound write the gap as a divergence from the uniform distribution
$u$ and use $\ln t \le t - 1$, with equality only for $t = 1$:

$$
\log_2 n - H = D(p \,\|\, u) = -\sum_{p_i > 0} p_i \log_2 \frac{1/n}{p_i} \ge 0
$$

So $H = \log_2 n$ holds exactly for the uniform distribution.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonBounds)]

**Joint and conditional entropy.** For two quantities, first learn $X$, then what is left to learn about $Y$:

$$
H(X,Y) = H(X) + H(Y \mid X)
$$

$$
H(Y \mid X) = \sum_x p(x)\, H(Y \mid X = x)
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonJoint)]

**Mutual information** is what knowing $X$ saves on $Y$. It is symmetric in the two and zero if they are independent:

$$
I(X;Y) = H(Y) - H(Y \mid X)
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonMutual)]

## Source coding

A code gives each symbol $i$ a word of $\ell_i$ bits. In a prefix code no word begins another, so a stream of bits can
be cut into words without separators. Huffman's construction of 1952 finds the prefix code of least mean length
$L = \sum_i p_i \ell_i$, and that length is within one bit of the entropy:

$$
H \le L \lt H + 1
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonHuffman)]

The lengths of a prefix code satisfy Kraft's inequality, with equality if no word is wasted:

$$
K = \sum_i 2^{-\ell_i} \le 1
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonKraft)]

This gives both bounds. From $\ln t \le t - 1$ follows $H - L \le \log_2 K \le 0$. And the lengths
$\ell_i = \lceil -\log_2 p_i \rceil$ satisfy Kraft's inequality, so a code with them exists and has $L \lt H + 1$.

**Blocks.** A symbol cannot get less than one bit, however predictable it is. Coding $m$ independent symbols together
shares the one spare bit among them:

$$
H \le \frac{L_m}{m} \lt H + \frac1m
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonBlocks)]

## Channel capacity

A channel is described by the probabilities of each output for each input. Its capacity is the largest mutual
information over all ways of using the inputs:

$$
C = \max_{p(x)} I(X;Y)
$$

### Binary symmetric channel

Each bit is flipped with probability $p$. Let $r = P(X = 1)$, so that $q = P(Y = 1) = r(1-p) + (1-r)p$. Then

$$
I(r) = H_2(q) - H_2(p)
$$

and we maximise over $r$. The derivative and the second derivative are

$$
I'(r) = (1-2p) \log_2 \frac{1-q}{q}
$$

$$
I''(r) = -\frac{(1-2p)^2}{q (1-q) \ln 2} \lt 0
$$

so $I$ is concave and a zero of $I'$ is the maximum. For $p \ne \tfrac12$ the slope vanishes only for
$\frac{1-q}{q} = 1$, that is $q = \tfrac12$, a linear equation for $r$. The library differentiates $I$ and solves that
equation; the unit test also compares its derivatives with the two formulas above at several points.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonSymmetric)]

At $r = \tfrac12$ the mutual information is $C = 1 - H_2(p)$, the closed form that the library also has:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonSymmetricValue)]

### Binary erasure channel

Each bit is lost with probability $e$, and the receiver sees that it was lost. The loss is independent of the input, so
only the fraction $1 - e$ of the input's entropy arrives:

$$
I(r) = (1-e)\, H_2(r)
$$

$$
I'(r) = (1-e) \log_2 \frac{1-r}{r}, \qquad I''(r) = -\frac{1-e}{r (1-r) \ln 2} \lt 0
$$

Concave again, with zero slope for $\frac{1-r}{r} = 1$, so $C = 1 - e$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonErasure)]

## Redundancy at work

The simplest protection sends every bit three times and lets the majority decide. It fails if two or three copies are
flipped:

$$
P_{\text{error}} = 3p^2(1-p) + p^3 = 3p^2 - 2p^3
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonRepetition)]

The error drops from $1/12$ to about $1/51$, at the price of two extra bits per data bit. The decided bits form a
binary symmetric channel of their own, so at most $1 - H_2(17/864)$ of each arrives, shared among three channel bits:

$$
R = \frac{1 - H_2(P_{\text{error}})}{3} \quad\text{compared with}\quad C = 1 - H_2(p)
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonRate)]

Repetition reaches less than half of the capacity. More copies lower the error further, but the rate goes to zero.
The paper shows that longer and cleverer codes need not pay this price.

## Band-limited channel with noise

For a signal of bandwidth $W$ and mean power $S$ in white Gaussian noise of power $N = N_0 W$ the capacity in bits per
second is

$$
C = W \log_2 \left(1 + \frac{S}{N}\right)
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonBand)]

A wider band helps less and less, since it also collects more noise. With $S/N_0$ fixed,

$$
\lim_{W \to \infty} W \log_2 \left(1 + \frac{S}{N_0 W}\right) = \frac{S}{N_0} \log_2 e
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonWideband)]

The same holds for every positive $S/N_0$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ShannonPaperExamples.cs#ShannonAnyDensity)]

## Limits of this page

* **The channel coding theorem is stated, not proven:** for every rate below $C$ there are codes whose error
  probability is as small as desired, and above $C$ there are none. The page computes capacities, it does not construct
  codes that reach them.
* The formula $W \log_2(1 + S/N)$ is used without its derivation, which needs the sampling theorem and the entropy of
  continuous distributions.
* That Huffman's construction is optimal is not proven here.
* Sources and channels have no memory: symbols are independent, and each use of a channel is disturbed on its own. The
  paper also treats sources with memory.
* The equations for the maxima are solved in the reduced forms $q = \tfrac12$ and $1 - 2r = 0$; the library's solver
  does not reduce the logarithmic equation $I'(r) = 0$ by itself.
* The capacity of a general channel has no closed form. `ChannelCapacity.Bounds` gives proven lower and upper bounds.
