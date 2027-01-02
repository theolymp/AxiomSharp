# FunctionalAnalysis

`AxiomSharp.FunctionalAnalysis` provides an exact toolkit for normed and inner product spaces: vector norms,
Banach and Hilbert spaces over $\mathbb{R}^n$ with `Rational` coordinates, the function spaces $L^2_w(a, b)$ on
polynomials and on symbolic expressions (orthogonal polynomials, best approximation, Fourier coefficients), linear
functionals (including the Riesz representation), linear operators with exact operator norms, adjoints and spectra in
finite dimension, and integral and differential operators on functions.

The finite-dimensional notions appear in linear algebra as vector norms and the scalar product, matrix norms, linear maps
and eigenvalues; the function spaces are the setting of least-squares approximation, orthogonal polynomials and Fourier
series.

Norms that need a square root (Euclidean norm, induced norms, Gram-Schmidt normalisation, spectral norm) return a
`Rational` that is exact when the radicand is a rational square and otherwise accurate to
`RationalMath.DefaultDigits` ($30$) decimals. Everything that is a ratio of inner products (projections, Gram-Schmidt
without normalisation, Fourier coefficients) is exact. See [Limitations and known issues](#limitations-and-known-issues).

## Installation / namespaces

```csharp
using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;      // Rational
using AxiomSharp.Core.Expressions;        // Expression (for IntegralOperator / DifferentialOperator)
using AxiomSharp.FunctionalAnalysis;
```

Vectors of $\mathbb{R}^n$ are `ImmutableArray<Rational>`.

## Concepts

### Norms

A norm on a real vector space $X$ is a map $\|\cdot\|: X \to [0, \infty)$ with

$$
\|x\| = 0 \iff x = 0, \qquad \|\lambda x\| = |\lambda|\,\|x\|, \qquad \|x + y\| \le \|x\| + \|y\| .
$$

<xref:AxiomSharp.FunctionalAnalysis.Norm`1> is the abstract base (`Compute`, plus `VerifyNormAxioms`, which checks the
axioms for given elements exactly; pass a tolerance only for norms with an irrational root: such norms are accurate to
`context.Digits` (default $30$) unless the radicand is a rational square). On $\mathbb{R}^n$ the module offers

| Class | Formula | Exact? |
|---|---|---|
| <xref:AxiomSharp.FunctionalAnalysis.PNorm> with $p = 1$ | $\|x\|_1 = \sum_i \lvert x_i\rvert$ | yes |
| <xref:AxiomSharp.FunctionalAnalysis.MaximumNorm> | $\|x\|_\infty = \max_i \lvert x_i\rvert$ | yes |
| <xref:AxiomSharp.FunctionalAnalysis.EuclideanNorm>, `PNorm` with $p = 2$ | $\|x\|_2 = \sqrt{\sum_i x_i^2}$ | exact if $\sum x_i^2$ is a rational square, else 30 digits |
| `PNorm` with other $p$ | $\|x\|_p = \bigl(\sum_i \lvert x_i\rvert^p\bigr)^{1/p}$ | exact when all powers are rational, else 30 digits |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#ExactNorms)]

### Banach spaces

A Banach space is a complete normed space; in finite dimension completeness is automatic.
<xref:AxiomSharp.FunctionalAnalysis.BanachSpace`1> adds `Add`, `Scale`, the distance
$d(x, y) = \|x - y\|$, `IsCauchySequence`, which tests a *finite* list pairwise against $\varepsilon$
(a finite stand-in for $\forall m, n \ge N: \|x_m - x_n\| < \varepsilon$), and `CauchyIndex`, the smallest $N$ from
which all listed terms are closer than $\varepsilon$ (convergence of an infinite sequence cannot be decided from finitely many
terms, so only the given list is examined). Hilbert spaces compare $\|x_m - x_n\|^2 < \varepsilon^2$, so no
square root is taken and the decision is exact.
<xref:AxiomSharp.FunctionalAnalysis.FiniteRealBanachSpace> is $(\mathbb{R}^n, \|\cdot\|)$ for any of the norms above.
Vectors are `ImmutableArray<Rational>`, whose `==` compares by reference, so compare contents (for example with `ToArray()`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#BanachDistance)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#CauchyIndex)]

### Hilbert spaces and inner products

An inner product satisfies $\langle x, x\rangle \ge 0$ with equality only for $x = 0$, linearity in the first
argument and symmetry. It induces the norm $\|x\| = \sqrt{\langle x, x\rangle}$ and obeys

$$
|\langle x, y\rangle| \le \|x\|\,\|y\| \quad\text{(Cauchy-Schwarz)}, \qquad
\|x + y\|^2 + \|x - y\|^2 = 2\|x\|^2 + 2\|y\|^2 \quad\text{(parallelogram law)} .
$$

<xref:AxiomSharp.FunctionalAnalysis.EuclideanInnerProduct> computes $\langle x, y\rangle = \sum_i x_i y_i$
exactly. <xref:AxiomSharp.FunctionalAnalysis.FiniteRealHilbertSpace> provides the orthogonal projection

$$
\operatorname{proj}_v(u) = \frac{\langle u, v\rangle}{\langle v, v\rangle}\,v
$$

and the Gram-Schmidt process
$u_j = v_j - \sum_{k<j}\operatorname{proj}_{u_k}(v_j)$. `GramSchmidtOrthogonal` returns the exact orthogonal vectors
$u_j$; `GramSchmidt` divides each by its norm (the only step that needs a square root).
`VerifyParallelogramLaw` and `VerifyCauchySchwarz` (in the squared form
$\langle x, y\rangle^2 \le \langle x, x\rangle\langle y, y\rangle$) use inner products only and are exact.
All of this is defined once on <xref:AxiomSharp.FunctionalAnalysis.HilbertSpace`1> and works in every space below.
`HilbertSpace<T>` has real scalars; $\mathbb{C}^n$ (`ComplexHilbertSpace`, `ComplexMatrixOperator`, Gaussian rational entries) and
the complex function spaces have their own classes.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#InnerProductAndProjection)]

### Complex inner product spaces

On a complex vector space the inner product is **Hermitian**: $\langle x, y\rangle = \overline{\langle y, x\rangle}$, linear in the
first and conjugate-linear in the second argument ($\langle x, ay\rangle = \bar a\langle x, y\rangle$), and $\langle x, x\rangle \gt 0$
for $x \ne 0$. <xref:AxiomSharp.FunctionalAnalysis.ComplexHilbertSpace> is $\mathbb{C}^n$ with
$\langle x, y\rangle = \sum_k x_k\overline{y_k}$ for vectors with Gaussian rational entries ($\mathbb{Q}(i)$, exact). Projections
$\operatorname{proj}_v u = \frac{\langle u, v\rangle}{\langle v, v\rangle}v$, Gram–Schmidt, Gram matrices (Hermitian) and Fourier
coefficients $c_k = \langle u, e_k\rangle/\langle e_k, e_k\rangle$ are exact; the orthonormal `GramSchmidt` writes
$w/\|w\|$ with $\|w\| = c\sqrt d$ in $\mathbb{Q}(\sqrt d, i)$, so it is exact as well. Cauchy–Schwarz reads
$|\langle x, y\rangle|^2 \le \langle x, x\rangle\langle y, y\rangle$.

<xref:AxiomSharp.FunctionalAnalysis.ComplexMatrixOperator> is a matrix with Gaussian rational entries. Its **adjoint** $A^*$, defined by
$\langle Ax, y\rangle = \langle x, A^*y\rangle$, is the conjugate transpose $(A^*)_{jk} = \overline{a_{kj}}$. $A$ is **Hermitian** if
$A^* = A$, **skew-Hermitian** if $A^* = -A$, **unitary** if $A^*A = I$ (then $\langle Ax, Ay\rangle = \langle x, y\rangle$) and
**normal** if $AA^* = A^*A$; all four are decided exactly.

**Spectral theorem.** A Hermitian matrix has real eigenvalues, since
$\lambda\langle v, v\rangle = \langle Av, v\rangle = \langle v, Av\rangle = \bar\lambda\langle v, v\rangle$; eigenvectors of different
eigenvalues are orthogonal, and $A = \sum_\lambda \lambda P_\lambda$ with orthogonal projections $P_\lambda = P_\lambda^* = P_\lambda^2$,
$\sum_\lambda P_\lambda = I$. `SpectralDecomposition` computes it exactly:

1. $\chi_A(\lambda) = \det(\lambda I - A)$ by the Faddeev–LeVerrier recursion over $\mathbb{Q}(i)$. It is real and has coefficients in
   $\mathbb{Q}(i)$, hence in $\mathbb{Q}$, and is factored over $\mathbb{Q}$. As $A$ is diagonalisable, its minimal polynomial is
   $m = \prod_f f$ over the distinct irreducible factors.
2. For each factor $f$ let $\theta$ be the class of $x$ in $K = \mathbb{Q}[x]/(f)$. With $q(x) = m(x)/(x - \theta) \in K[x]$ (synthetic
   division) the projection onto the eigenspace of $\theta$ is
   $$ P_\theta = \frac{q(A)}{m'(\theta)} , $$
   because $q(A)$ vanishes on every other eigenspace and acts as $q(\theta) = m'(\theta) \ne 0$ on that of $\theta$. Its entries lie in $K(i)$
   (`ComplexFieldElement`, with $\overline{a + ib} = a - ib$, valid since every embedding of $K$ is real).
3. Gram–Schmidt over $K(i)$ on the columns of $P_\theta$ gives an orthogonal eigenbasis (`FieldEigenvectors`). Each concrete root $\rho$
   of $f$ gets the image under $\theta \mapsto \rho$: exact (`Eigenvectors`, `Projection`) when $\rho \in \mathbb{Q}(\sqrt d)$, otherwise
   evaluated at a certified approximation and rounded; roots of cubics also get their closed form as `Value`.
4. `Reconstruct(k)` returns $\sum_\lambda \lambda^k P_\lambda$ exactly: the conjugate roots of $f$ contribute the field trace
   $\operatorname{Tr}_{K/\mathbb{Q}}(\theta^k P_\theta)$ entrywise, so $k = 0$ gives $I$ and $k = 1$ gives $A$ even for eigenvalues without closed form.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#HermitianSpectralTheorem)]

**Normal matrices.** The spectral theorem holds for every normal matrix: $A$ is unitarily diagonalisable, $A = UDU^*$, with complex
eigenvalues and mutually orthogonal eigenspaces. `NormalSpectralDecomposition` computes it exactly as follows.

1. $\chi_A$ has coefficients in $\mathbb{Q}(i)$. The product $N = \chi_A\,\overline{\chi_A}$ equals its own conjugate, so $N \in \mathbb{Q}[x]$; it is
   factored over $\mathbb{Q}$, and $M = \prod_f f$ over its distinct irreducible factors is square-free with $M(\lambda) = 0$ for every
   eigenvalue. As $A$ is diagonalisable, $M(A) = 0$ (`AnnihilatingPolynomial`).
2. For a factor $f$ with root $\theta$ in $K = \mathbb{Q}[x]/(f)$ and $q(x) = M(x)/(x - \theta)$,
   $$ P_\theta = \frac{q(A)}{M'(\theta)} $$
   has entries $a + ib$ with $a, b \in K$ (`FieldProjection`; $i$ is kept as a separate symbol, and only $M'(\theta) \in K$ is inverted).
3. For each concrete root $\rho$ of $f$ the image $P_\rho$ under $\theta \mapsto \rho$ is the orthogonal projection onto
   $\ker(A - \rho I)$; it is $0$ when $\rho$ is a root of $\overline{\chi_A}$ only. So the eigenvalues are the roots with
   $\operatorname{tr}P_\rho > 0$, and the trace is the multiplicity. Gram–Schmidt on the columns of $P_\rho$ gives orthogonal
   eigenvectors; normalised, they are the columns of $U$. Everything is exact for $\rho \in \mathbb{Q}(\sqrt d, i)$ and otherwise
   evaluated at a certified approximation and rounded.
4. `Reconstruct(k)` $= \sum_\lambda \lambda^k P_\lambda = A^k$ uses the field traces as in the Hermitian case and is always exact.

For the rotation $A = \begin{pmatrix} 0 & -1 \\ 1 & 0 \end{pmatrix}$, $N = (x^2+1)^2$, $M = x^2 + 1$, and the eigenvalue $i$ has
$P_i = \frac12\begin{pmatrix} 1 & i \\ -i & 1\end{pmatrix}$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#NormalSpectralTheorem)]

**Complex function spaces.** <xref:AxiomSharp.FunctionalAnalysis.ComplexFunctionHilbertSpace> is $L^2_w(a, b)$ for complex-valued
functions $f = u + iv$ (`ComplexFunction`, real and imaginary part as expressions) with
$\langle f, g\rangle = \int_a^b f\,\bar g\,w\,dx = \int_a^b (u_1u_2 + v_1v_2)\,w\,dx + i\int_a^b (v_1u_2 - u_1v_2)\,w\,dx$, computed through two
real `ExpressionInnerProduct` integrals. It offers `NormSquared`, `Project`, `GramSchmidtOrthogonal` with complex coefficients and
`FourierCoefficients`. The exponentials $e_k = e^{ikx}$ (`ComplexFunction.Exponential`) are orthogonal on $[-\pi, \pi]$ with
$\|e_k\|^2 = 2\pi$; for $f(x) = x$ the coefficients are $c_k = \frac{1}{2\pi}\int_{-\pi}^{\pi} x\,e^{-ikx}\,dx = \frac{i(-1)^k}{k}$ ($k \ne 0$),
for example $c_1 = -i$, $c_{-1} = i$ and $c_1e^{ix} + c_{-1}e^{-ix} = 2\sin x$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#ComplexFunctionSpace)]

### Best approximation and Fourier coefficients

In every inner product space the orthogonal projection of $u$ onto the span of linearly independent vectors
$v_1, \dots, v_m$ is the **best approximation**: $Pu = \sum_j c_j v_j$ minimises $\|u - v\|$ over the subspace, and the
residual $u - Pu$ is orthogonal to every $v_i$. Orthogonality gives the **normal equations**

$$
\sum_{j=1}^{m} \langle v_j, v_i\rangle\, c_j = \langle u, v_i\rangle, \qquad i = 1, \dots, m ,
$$

whose matrix $G_{ij} = \langle v_i, v_j\rangle$ is the Gram matrix (positive definite exactly for independent vectors).
`ProjectOntoSpan` solves them by exact Gauss elimination and returns the coefficients, $Pu$, the residual and
$\|u - Pu\|^2$; `GramMatrix` returns $G$.

For an orthogonal system $e_1, e_2, \dots$ the Gram matrix is diagonal and the coefficients decouple into the
**Fourier coefficients** $c_k = \langle u, e_k\rangle / \langle e_k, e_k\rangle$ (`FourierCoefficients`). They satisfy
Bessel's inequality, with equality (Parseval's identity) exactly when $u$ lies in the span:

$$
\sum_k c_k^2 \langle e_k, e_k\rangle \le \langle u, u\rangle .
$$

`BesselGap` returns the difference $\langle u, u\rangle - \sum_k c_k^2\langle e_k, e_k\rangle = \|u - Pu\|^2$.

### Function spaces of polynomials and orthogonal polynomials

For a weight $w \ge 0$ on an interval $(a, b)$ (possibly unbounded) the space $L^2_w(a, b)$ has the inner product

$$
\langle p, q\rangle = \int_a^b p(x)\,q(x)\,w(x)\,dx = \sum_{i,j} p_i\, q_j\, \mu_{i+j}, \qquad
\mu_k = \int_a^b x^k w(x)\,dx ,
$$

on polynomials $p = \sum_i p_i x^i$, $q = \sum_j q_j x^j$. <xref:AxiomSharp.FunctionalAnalysis.PolynomialInnerProduct>
stores the moments $\mu_k$ and so evaluates $\langle p, q\rangle$ exactly; `Polynomial<Rational>`
is the exact polynomial type of Core (also convertible from and to `Expression`; `Polynomial<Rational>.FromExpression(f, "x", context)`
reads other variables bound in `context` as constants). The built-in weights are

| Factory | Interval, weight | Moments $\mu_{2m}$ (odd moments $0$ where symmetric) | Orthogonal polynomials |
|---|---|---|---|
| `Legendre()` | $[-1, 1]$, $1$ | $\frac{2}{2m+1}$ | Legendre $P_n$ |
| `Interval(a, b)` | $[a, b]$, $1$ | $\mu_k = \frac{b^{k+1} - a^{k+1}}{k+1}$ | shifted Legendre |
| `ChebyshevFirstKind()` | $[-1, 1]$, $(1-x^2)^{-1/2}$ | $\pi\binom{2m}{m}4^{-m}$ | Chebyshev $T_n$ |
| `ChebyshevSecondKind()` | $[-1, 1]$, $(1-x^2)^{1/2}$ | $\pi\binom{2m}{m}\big/\bigl(4^m(2m+2)\bigr)$ | Chebyshev $U_n$ |
| `Hermite()` | $\mathbb{R}$, $e^{-x^2}$ | $\sqrt{\pi}\,\frac{(2m)!}{4^m m!}$ | Hermite $H_n$ |
| `Laguerre()` | $[0, \infty)$, $e^{-x}$ | $\mu_k = k!$ | Laguerre $L_n$ |
| `Weighted(w, x, a, b)` | $[a, b]$, any $w$ | $\int_a^b x^k w\,dx$ by symbolic integration | — |
| `Discrete(points, weights)` | $\sum_i w_i\,p(x_i)\,q(x_i)$ | $\mu_k = \sum_i w_i x_i^k$ | discrete orthogonal polynomials |

When all moments share a constant factor $\kappa$ ($\pi$ or $\sqrt{\pi}$), only the rational parts $\mu_k/\kappa$ are
used for ratios, so the factor cancels and Gram-Schmidt, projections and coefficients stay exact; `NormSquared`
returns $\|p\|^2$ as the exact expression $r\,\kappa$.

<xref:AxiomSharp.FunctionalAnalysis.PolynomialHilbertSpace> applies the Hilbert-space methods to these inner products:
`OrthogonalPolynomials(n)` is Gram-Schmidt on $1, x, \dots, x^n$, which yields the **monic orthogonal polynomials**
$\pi_k$ (leading coefficient $1$, $\langle \pi_k, q\rangle = 0$ for every $q$ of lower degree); `BestApproximation(f, n)`
is the projection onto the polynomials of degree $\le n$ (for a discrete inner product this is the least-squares
polynomial fit to the values $f(x_i)$); `Expand(f, n)` gives the expansion $f = \sum_k c_k \pi_k$.

<xref:AxiomSharp.FunctionalAnalysis.OrthogonalPolynomials> builds the classical families in their standard
normalisation from the three-term recurrences

$$
\begin{aligned}
(k+1)P_{k+1} &= (2k+1)\,x P_k - k P_{k-1}, & P_0 &= 1,\ P_1 = x, \\
T_{k+1} &= 2x T_k - T_{k-1}, & T_0 &= 1,\ T_1 = x, \\
U_{k+1} &= 2x U_k - U_{k-1}, & U_0 &= 1,\ U_1 = 2x, \\
H_{k+1} &= 2x H_k - 2k H_{k-1}, & H_0 &= 1,\ H_1 = 2x, \\
(k+1)L_{k+1} &= (2k+1-x)L_k - k L_{k-1}, & L_0 &= 1,\ L_1 = 1 - x ;
\end{aligned}
$$

each is a constant multiple of the monic $\pi_n$ of its weight, for example $P_2 = \tfrac32\bigl(x^2 - \tfrac13\bigr)$ with
$\|P_n\|^2 = \frac{2}{2n+1}$, and $T_n(\cos t) = \cos nt$ with $\|T_0\|^2 = \pi$, $\|T_n\|^2 = \frac{\pi}{2}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#LegendreByGramSchmidt)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#WeightedOrthogonalPolynomials)]

The best straight line for $x^2$ on $[0, 1]$ solves
$\begin{pmatrix} 1 & \frac12 \\ \frac12 & \frac13 \end{pmatrix}\begin{pmatrix} c_0 \\ c_1 \end{pmatrix} = \begin{pmatrix} \frac13 \\ \frac14 \end{pmatrix}$,
so $Pu = x - \frac16$ with $\|x^2 - x + \frac16\|^2 = \frac{1}{180}$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#BestApproximation)]

### Function spaces of expressions

<xref:AxiomSharp.FunctionalAnalysis.FunctionHilbertSpace> is $L^2_w(a, b)$ for arbitrary expressions in one variable.
<xref:AxiomSharp.FunctionalAnalysis.ExpressionInnerProduct> integrates $f\,g\,w$ symbolically and returns $F(b) - F(a)$
for an antiderivative $F$; the bounds may be expressions such as $\pm\pi$. Polynomials with rational bounds are
integrated coefficient-wise and exactly; other values are exact when $F(b) - F(a)$ is rational and otherwise accurate to
`context.Digits`. With the orthogonal system $\sin kx$ on $[-\pi, \pi]$ the Fourier coefficients of $f(x) = x$ are
$b_k = \frac{\langle x, \sin kx\rangle}{\langle \sin kx, \sin kx\rangle} = \frac{2\pi(-1)^{k+1}/k}{\pi} = \frac{2(-1)^{k+1}}{k}$.
An antiderivative of $f g w$ must be found symbolically (`NotSupportedException` otherwise); values below $10^{-(d-2)}$ count as
zero (rounding noise of exact zeros such as $\sin k\pi$). **Improper integrals:** a bound may be
`ExpressionInnerProduct.PositiveInfinity` or `NegativeInfinity`; then $F(\pm\infty) = \lim_{x\to\pm\infty}F(x)$ is computed symbolically,
and a divergent integral (no finite limit) raises `ArgumentException`. With the Laguerre weight $e^{-x}$ on $[0, \infty)$,
$\langle x^j, x^k\rangle = (j+k)!$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#FourierCoefficientsInFunctionSpace)]

### Linear functionals

A bounded linear functional $f: X \to \mathbb{R}$ has the operator norm
$\|f\| = \sup\{\lvert f(x)\rvert : \|x\| \le 1\}$.
<xref:AxiomSharp.FunctionalAnalysis.CoordinateFunctional> extracts $x_i$ ($\|e_i^*\| = 1$).
On a Hilbert space every bounded functional has the form $f(x) = \langle x, a\rangle$ with $\|f\| = \|a\|$
(Riesz representation theorem); <xref:AxiomSharp.FunctionalAnalysis.RieszFunctional> builds $f$ from $a$.
The norm used for $\|f\| = \|a\|$ is the one *you pass in*; the class does not derive it from the inner product.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#Functionals)]

### Linear operators

<xref:AxiomSharp.FunctionalAnalysis.LinearOperator`2> models $T: X \to Y$ with
$T(\alpha x + \beta y) = \alpha T x + \beta T y$ and the operator norm
$\|T\| = \sup_{\|x\| \le 1}\|Tx\|$; `Compose` gives $S \circ T$.

* <xref:AxiomSharp.FunctionalAnalysis.MatrixOperator> applies a rational matrix exactly and offers an exact
  `Determinant()` by Gauss elimination and the exact product `S * T` (composition). Its operator norms are
  $\|A\|_1 = \max_j \sum_i |a_{ij}|$ (`OneNorm`, largest absolute column sum) and
  $\|A\|_\infty = \max_i \sum_j |a_{ij}|$ (`InfinityNorm`, largest absolute row sum), both exact, and the
  **spectral norm** `OperatorNorm` $\|A\|_2 = \sqrt{\lambda_{\max}(A^{\mathsf T}A)}$ for the Euclidean norm;
  `SpectralNormSquared` $= \lambda_{\max}(A^{\mathsf T}A)$ is exact when that eigenvalue is rational (eigenvalues from the
  LinearAlgebra module), and the root is exact when it is a rational square. `OperatorNormFor(p)` selects
  $p = 1, 2, \infty$; `FrobeniusNorm` $=\sqrt{\sum a_{ij}^2}$ is an upper bound of $\|A\|_2$.
  `Adjoint()` is the transpose, the matrix with $\langle Ax, y\rangle = \langle x, A^{\mathsf T} y\rangle$; `IsSelfAdjoint`
  ($A = A^{\mathsf T}$) and `IsNormal` ($AA^{\mathsf T} = A^{\mathsf T}A$) are decided exactly.
* <xref:AxiomSharp.FunctionalAnalysis.CompositeOperator`3> multiplies the operator norms, which is an upper bound
  for $\|S \circ T\| \le \|S\|\,\|T\|$.
* <xref:AxiomSharp.FunctionalAnalysis.SelfAdjointOperator`1> checks $\langle Tx, y\rangle = \langle x, Ty\rangle$
  exactly for given elements and computes the Rayleigh quotient $R(x) = \langle Tx, x\rangle / \langle x, x\rangle$.
* <xref:AxiomSharp.FunctionalAnalysis.DifferentialOperator> applies $D^n = d^n/dx^n$ symbolically to an
  `Expression`. It is unbounded for $n\ge1$: `IsBounded` is `false` and `OperatorNorm` throws `NotSupportedException`
  (a norm of $+\infty$ cannot be a `Rational`). `OnPolynomials(d)` restricts $D^n$ to the polynomials of degree $\le d$
  and returns its matrix in the basis $1, x, \dots, x^d$; there it is bounded and nilpotent, with spectrum $\{0\}$.
* <xref:AxiomSharp.FunctionalAnalysis.IntegralOperator> $(Tf)(x) = \int_a^b K(x, y) f(y)\,dy$ integrates symbolically
  in $y$ (kernel in `x`, `y`; $f$ in `y`). `HilbertSchmidtNorm` is
  $\|K\|_{HS} = \bigl(\int_a^b\!\int_a^b K^2\,dy\,dx\bigr)^{1/2} \ge \|T\|$. For a **degenerate (polynomial) kernel**
  $K(x, y) = \sum_{i,j} a_{ij} x^i y^j$ (`IsDegenerate`) the operator has finite rank: with $\Phi c = \sum_i c_i x^i$ and the
  moment matrix $M_{ij} = \int_a^b x^{i+j}\,dx$ one has $T = \Phi A \Phi^*$, and because $XY$ and $YX$ have the same non-zero
  eigenvalues,

  $$
  \sigma(T) \setminus \{0\} = \sigma(AM) \setminus \{0\}, \qquad
  \|T\|^2 = \lambda_{\max}(T^*T) = \lambda_{\max}(A^{\mathsf T} M A M), \qquad
  \|K\|_{HS}^2 = \operatorname{tr}(A^{\mathsf T} M A M) .
  $$

  Then `OperatorNorm` is this exact operator norm (otherwise the Hilbert-Schmidt bound) and `Eigenvalues()` the non-zero
  eigenvalues. For $K = 1 + xy$ on $[0, 1]$, $A = I$ and $M = \begin{pmatrix} 1 & \frac12 \\ \frac12 & \frac13\end{pmatrix}$, so
  $\sigma(T)\setminus\{0\} = \bigl\{\frac{4 \mp \sqrt{13}}{6}\bigr\}$, $\|T\| = \frac{4 + \sqrt{13}}{6} \approx 1.2676$ and
  $\|K\|_{HS} = \sqrt{29/18} \approx 1.2693$.
* **Nyström method** for any continuous kernel: `Nystrom(n)` replaces $T$ by the matrix
  $B_{ij} = \sqrt{w_i}\,K(x_i, x_j)\,\sqrt{w_j}$ with the $n$-point Gauss–Legendre nodes $x_i$ and weights $w_i$ on $[a, b]$. $B$ is similar
  to $\bigl(K(x_i, x_j)\,w_j\bigr)$, the matrix of the quadrature-discretised operator, so its eigenvalues approximate those of $T$ and its
  largest singular value approximates $\|T\|$; the error is that of the quadrature, exponentially small in $n$ for analytic
  kernels. Eigenvalues are computed by cyclic Jacobi rotations for symmetric kernels; for other kernels the singular values come
  from Jacobi on $B^{\mathsf T}B$. Example: $K = \cos(x - y) = \cos x\cos y + \sin x\sin y$ on $[-\pi, \pi]$ has the double eigenvalue $\pi$
  (eigenfunctions $\cos$, $\sin$), and $K = e^{x+y}$ on $[0, 1]$ the single non-zero eigenvalue $\|e^x\|^2 = (e^2 - 1)/2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#MatrixOperators)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#DifferentialOperatorOnExpressions)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#ExactMatrixNorms)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#DegenerateIntegralOperator)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#DifferentialOperatorOnPolynomials)]

### Certified spectra of integral operators

The Nyström values are approximations without an error bound. `IntegralOperator.CertifiedSpectrum(degree)` returns a
<xref:AxiomSharp.FunctionalAnalysis.SpectralEnclosure> with **rigorous** intervals (`RationalInterval`, rational end points).
It replaces $K$ by a polynomial kernel $K_n(x, y) = \sum_{i,j} c_{ij} x^i y^j$ together with a bound
$\varepsilon \ge \|K - K_n\|_{HS} \ge \|T - T_n\|$:

Its `Method` is a <xref:AxiomSharp.FunctionalAnalysis.SpectralMethod>: exact finite rank, $L^2$ projection or Taylor
expansion.

* **polynomial kernel**: $K_n = K$, $\varepsilon = 0$ (method `"exact"`);
* **kernel polynomial on each side of the diagonal**, written with $|c(x - y)|$, for example
  $\min(x, y) = \tfrac12\bigl(x + y - |x - y|\bigr)$ or other Green's functions (method `"L2 projection"`): $K = P$ for $y \lt x$ and
  $K = Q$ for $y \gt x$, so all moments $\langle K, x^k y^l\rangle$ are exact integrals over the two triangles. $K_n$ is the
  $L^2$ projection onto the polynomials of degree $\le n$ in each variable, $C = M^{-1} G M^{-1}$ with
  $G_{kl} = \langle K, x^k y^l\rangle$ (coefficients rounded to short rationals), and the error is exact:

  $$
  \|K - K_n\|_{HS}^2 = \|K\|_{HS}^2 - 2\sum_{k,l} c_{kl} G_{kl} + \operatorname{tr}\bigl(C^{\mathsf T} M C M\bigr) ;
  $$

* **smooth kernel** built from $+, -, \cdot, /$, powers and exp, ln, sqrt, sin, cos, sinh, cosh, tanh, arctan, abs (method
  `"Taylor"`): $K_n$ is the Taylor polynomial of total degree $N$ about $(c, c)$, $c = \frac{a+b}{2}$, $r = \frac{b-a}{2}$, whose
  coefficients are enclosed by interval arithmetic, and the Lagrange remainder gives

  $$
  \sup_{[a,b]^2}|K - K_n| \le \sum_{p+q \le N} \rho_{pq}\, r^{p+q} + \sum_{p+q = N+1} \frac{r^{N+1}}{p!\,q!}\,
  \sup_{[a,b]^2}\bigl|\partial_x^p \partial_y^q K\bigr|, \qquad \varepsilon = (b - a)\sup|K - K_n| ,
  $$

  with $\rho_{pq}$ the radius of the rounded coefficient and the suprema from outward-rounded interval arithmetic on a grid of
  boxes (`boxes` per axis). The intervals are rigorous up to the stated accuracy $10^{-d}$ of the underlying `RationalMath`
  functions, which is added to every enclosure.

The spectrum of $T_n = \Phi C \Phi^*$ is that of $CM$. For a symmetric kernel all eigenvalues of $CM$ are real, so by Descartes'
rule of signs (exact for real-rooted polynomials) the number of eigenvalues above a rational $t$ is the number of sign changes of the
coefficients of $\chi(t + \mu)$, $\chi(\lambda) = \det(\lambda I - CM)$; bisection encloses every eigenvalue of $T_n$ exactly.
Weyl's inequality for compact self-adjoint operators,

$$
|\lambda_k^{\pm}(T) - \lambda_k^{\pm}(T_n)| \le \|T - T_n\| \le \varepsilon ,
$$

($\lambda_k^+$ the $k$-th largest positive eigenvalue, $\lambda_k^-$ the $k$-th most negative, both padded with zeros; it follows from
the min-max characterisation) turns them into enclosures of the eigenvalues of $T$. `Eigenvalues` lists those whose interval
excludes $0$, which proves that such an eigenvalue exists; every other eigenvalue lies in $[-R, R]$ (`RemainingBound`).
For singular values $|s_k(T) - s_k(T_n)| \le \|T - T_n\|$ holds for every compact operator, with
$T_n^* T_n = \Phi (C^{\mathsf T} M C) \Phi^*$, which gives `SingularValues` and the certified `OperatorNorm` $= s_1$ for any kernel.
Symmetry $K(x, y) = K(y, x)$ is proved symbolically (commutativity, even functions); for a kernel that is not proved symmetric only the
singular values and $|\lambda| \le \|T\|$ are certified.

For $\min(x, y)$ on $[0, 1]$ (eigenvalues $1/\bigl((k - \frac12)^2\pi^2\bigr)$) degree $10$ gives $\varepsilon \approx 0.0026$ and six
certified eigenvalues; for $e^{xy}$ the Taylor polynomial of degree $16$ gives $\varepsilon \approx 2\cdot 10^{-8}$ and five.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#CertifiedIntegralSpectrum)]

### Spectra in finite dimension

The spectrum $\sigma(A)$ of an operator is the set of $\lambda \in \mathbb{C}$ for which $A - \lambda I$ has no bounded
inverse. In finite dimension $A - \lambda I$ is invertible exactly when $\det(\lambda I - A) \ne 0$, so the spectrum
consists of the eigenvalues, the roots of the characteristic polynomial $\chi_A(\lambda) = \det(\lambda I - A)$. The
**spectral radius** $\rho(A) = \max_{\lambda \in \sigma(A)} |\lambda|$ is a lower bound of every operator norm,
$\rho(A) \le \|A\|$.

`MatrixOperator.Spectrum()` (and <xref:AxiomSharp.FunctionalAnalysis.FiniteSpectrum> for raw matrices and polynomials)
returns all eigenvalues, **complex ones included**, as
<xref:AxiomSharp.FunctionalAnalysis.SpectralValue> with their algebraic multiplicity:

1. $\chi_A$ is computed exactly (LinearAlgebra module).
2. Rational roots come from the rational root theorem (for $\sum_k a_k \lambda^k$ with integer $a_k$, every rational root
   is $\pm p/q$ with $p \mid a_0$, $q \mid a_n$) and are exact.
3. The rest is split by the squarefree decomposition $\chi = \prod_r f_r^{\,r}$ (from $\gcd(\chi, \chi')$), so every root
   of $f_r$ has multiplicity $r$.
4. A quadratic factor $a\lambda^2 + b\lambda + c$ gives $\lambda = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}$, a complex conjugate pair
   with exact real part $-\frac{b}{2a}$ when $b^2 \lt 4ac$; the closed forms are kept in `ExactReal`/`ExactImaginary`.
5. Higher-degree factors use the Weierstrass (Durand-Kerner) iteration
   $z_k \leftarrow z_k - f(z_k) \big/ \prod_{j \ne k}(z_k - z_j)$ in rational complex arithmetic, until the corrections
   are below $10^{-d}$ ($d$ = `context.Digits`); non-real roots are returned as exact conjugate pairs. The roots of an irreducible
   cubic also get their closed form in `ExactReal`/`ExactImaginary` (Cardano's formula, or the trigonometric form for three real
   roots; see the LinearAlgebra module).

   A real approximation that is in fact rational (the rational root search of step 2 is skipped when $|a_0|$ or $|a_n|$ of the
   integer-scaled polynomial exceeds $10^{14}$) is recognised exactly: a root $p/q$ of the monic factor has $q \mid L$, the lcm of
   its coefficient denominators, and by Legendre's theorem every $p/q$ with $|x - p/q| < \frac1{2q^2}$ is a continued-fraction
   convergent of $x$. The iteration therefore runs with more than $2\log_{10}L + 1$ digits, the convergents with denominator
   $\le L$ are tested exactly, and a recognised root is divided out (the quotient may then be solved in closed form).

`SpectralRadius()` and `ComputeEigenvalues()` (each eigenvalue repeated by multiplicity) build on it. `EigenSystem()` adds the
eigenvectors: a basis of $\ker(A - \lambda I)$ for every eigenvalue and the geometric multiplicity (computed by the LinearAlgebra
module, exactly in $\mathbb{Q}(\sqrt d, i)$ or, for roots of irreducible factors of higher degree, in the number field
$\mathbb{Q}(\theta)$ and then evaluated at the approximate root). Eigenvalues of irreducible factors of degree $\ge 4$ that do not
split over a field $\mathbb{Q}(\sqrt d, i)$ have no closed form here (`ExactReal` is `null`; degree $\ge 5$ has none by radicals in
general); `EigenSystem()`, the Hermitian `SpectralDecomposition` and `NormalSpectralDecomposition` still represent them exactly over
the number field $\mathbb{Q}(\theta)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#ComplexSpectrum)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionSpaceExamples.cs#EigenvectorsAndLargeRationalRoots)]


## Affine arithmetic

Interval arithmetic forgets that the same quantity occurs twice: for $x \in [0, 10]$ it gives $x - x \in [-10, 10]$ and
$x(10 - x) \in [0, 100]$. An `AffineForm` $\hat x = x_0 + \sum_i x_i \varepsilon_i$ keeps one `NoiseSymbol`
$\varepsilon_i \in [-1, 1]$ for each source of uncertainty, and forms that share a symbol are correlated.
`AffineArithmetic.Bound` bounds an expression over a box and returns the interval result, the form and their intersection.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#AffineBounds)]

**Why it is an enclosure.** The claim kept at every step is: there is one choice of all $\varepsilon_i \in [-1, 1]$ for which
every form equals its quantity.

* It holds for a variable: $x = \text{mid} + \text{rad}\,\varepsilon$ has a solution $\varepsilon \in [-1, 1]$.
* Sums, differences and multiples are affine and exact, so nothing is added.
* A product is $x_0 y_0 + x_0(\hat y - y_0) + y_0(\hat x - x_0) + q$ with
  $q = \sum_i x_i y_i \varepsilon_i^2 + \sum_{i<j} (x_i y_j + x_j y_i)\,\varepsilon_i \varepsilon_j$. Each square lies in
  $[0, 1]$ and each product in $[-1, 1]$, which bounds $q$ by $[l, h]$; $q = \tfrac{l+h}2 + \tfrac{h-l}2\,\varepsilon_{new}$
  with $\varepsilon_{new} \in [-1, 1]$.
* A function on $[a, b]$ is $\alpha x + d$ with $d = f(x) - \alpha x$. For exp, ln, sqrt and $1/x$ the slope $\alpha$ is chosen
  so that $f' - \alpha$ has one sign; $d$ is then monotone and lies between $d(a)$ and $d(b)$. For sin and cos the mean value
  theorem gives $d(x) \in d(m) + (f'([a, b]) - \alpha)[-\tfrac w2, \tfrac w2]$ at the midpoint $m$.
* Coefficients rounded to 30 decimals add the sum of the rounding errors to $\varepsilon_{new}$.

**Where it does not help.** For a single operation on independent quantities affine arithmetic can be wider: for
$x, y \in [0, 2]$ the form of $xy$ has the range $[-2, 4]$, the interval product $[0, 4]$. The linear part loses nothing only
for affine expressions; this is why `Bound` intersects both at every step.

## Exact vs. approximate

| Exact (`Rational`) | Approximate (to `context.Digits`, default 30) or symbolic |
|---|---|
| $\|\cdot\|_1$, $\|\cdot\|_\infty$, inner products, projections, Gram matrices, `ProjectOntoSpan`, `FourierCoefficients`, `BesselGap`, `GramSchmidtOrthogonal`, orthogonal polynomials and their recurrences, `BestApproximation`, moments of the built-in weights, matrix-vector and matrix products, `Determinant`, `OneNorm`, `InfinityNorm`, `Adjoint`, `IsSelfAdjoint`, `IsNormal`, characteristic polynomials, rational eigenvalues and quadratic pairs with square discriminant, the `Verify*` checks, `CauchyIndex` in Hilbert spaces; $\|\cdot\|_2$, `GramSchmidt`, spectral and degenerate-kernel norms when the radicands are rational squares | roots: `EuclideanNorm`, `PNorm`, `OperatorNorm`, `SpectralRadius`; irrational and complex eigenvalues of factors of degree $\ge 3$ (Weierstrass iteration) and irrational quadratic roots (closed form kept); `FactorValue` $\pi$, $\sqrt{\pi}$ of the Chebyshev and Hermite weights (ratios stay exact); `ExpressionInnerProduct` values that are not rational (for example with bounds $\pm\pi$); `DifferentialOperator.Apply` and `IntegralOperator.Apply` (symbolic); Nyström values (no error bound); `CertifiedSpectrum` intervals (rational end points, rigorous enclosures) |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#EuclideanNormExample)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#ZeroVectorExample)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/FunctionalAnalysisExamples.cs#OperatorExamples)]

## Limitations and known issues

* **Spectra in infinite dimension** are computed for integral operators; for Sturm–Liouville operators on a bounded interval use
  [`BoundaryValueProblems.SturmLiouvilleCertified`](calculus.md#boundary-values-dalembert-and-the-laplace-equation). Spectra of other operators on function spaces are
  not computed, except through their Green's function when it is given as a kernel that is polynomial on both sides of the diagonal. Certified eigenvalue intervals need a kernel proved symmetric:
  for non-symmetric kernels the perturbation of eigenvalues is not bounded by $\|T - T_n\|$ alone (Bauer–Fike-type bounds need the
  condition of the eigenvectors), so only singular values, the norm and $|\lambda| \le \|T\|$ are certified. `CertifiedSpectrum`
  needs a kernel of one of the three supported kinds (other piecewise kernels, special functions and kernels with singularities on
  the square are rejected), and its bound for non-smooth kernels converges slowly ($\varepsilon \approx 0.0026$ for $\min(x, y)$ at
  degree $10$). `OperatorNorm` of a non-polynomial kernel is still the Hilbert–Schmidt upper bound; `Apply` and
  `HilbertSchmidtNorm` need a symbolically integrable kernel.

* **Affine arithmetic.** Exact rational coefficients; exp, ln, sqrt, sin and cos are linearised with the accuracy of
  `RationalMath`, other functions give a range without correlation. Each nonlinear operation adds a symbol and a product
  takes time quadratic in their number. Neither enclosure splits the box; a divisor whose range contains 0 in the computed
  enclosure is refused even if the true values stay away from 0.

## See also

* API reference: <xref:AxiomSharp.FunctionalAnalysis.Norm`1>, <xref:AxiomSharp.FunctionalAnalysis.BanachSpace`1>,
  <xref:AxiomSharp.FunctionalAnalysis.HilbertSpace`1>, <xref:AxiomSharp.FunctionalAnalysis.LinearOperator`2>,
  <xref:AxiomSharp.FunctionalAnalysis.PolynomialHilbertSpace>, <xref:AxiomSharp.FunctionalAnalysis.FunctionHilbertSpace>,
  <xref:AxiomSharp.FunctionalAnalysis.OrthogonalPolynomials>, <xref:AxiomSharp.FunctionalAnalysis.FiniteSpectrum>
* [LinearAlgebra](linear-algebra.md) for symbolic matrices and decompositions
* [Core](core.md) for `Rational` and `Expression`
* [Calculus](calculus.md) for symbolic differentiation behind `DifferentialOperator`
