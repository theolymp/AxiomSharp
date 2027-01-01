# LinearAlgebra

`AxiomSharp.LinearAlgebra` provides symbolic matrices and vectors whose entries are core `Expression`s, so
every computation is exact (rational entries stay rational) and can carry variables. It covers matrix algebra
(matrices, determinants, inverses, norms, decompositions and linear systems), spectral theory (real and complex
eigenvalues, diagonalisation, quadratic forms, Jordan normal form, the matrix exponential) and the algebra of vectors in
space (scalar, vector and triple products, lines and planes).

`Matrix` and `Vector` are themselves `Expression`s, so they can be used wherever the core module expects one.
Rational matrices are processed with exact `Rational` arithmetic; every elimination step is reported through `Steps`.
See [Limitations and known issues](#limitations-and-known-issues) for the remaining restrictions.

## Installation / namespaces

```csharp
using AxiomSharp.Core.Expressions;      // Expression
using AxiomSharp.Core.NumberSystems;    // Rational
using AxiomSharp.LinearAlgebra;         // Matrix, Vector, MatrixOperations, Decompositions, Spectral, MatrixFunctions, VectorGeometry
using Vector = AxiomSharp.LinearAlgebra.Vector;  // only needed together with `using System.Numerics`
```

Entries are `Expression`s; an `int` or a `Rational` converts implicitly, `Expression.Variable("x")` creates a
symbol. To read a number out of an entry use `entry.Evaluate()`; a matrix is written as text with
`Matrix.Parse("[[1, 2], [3, 4]]")` (integer, fraction and decimal entries, all exact) or as an `Expression[,]` array.

## Concepts

### Matrices

<xref:AxiomSharp.LinearAlgebra.Matrix> is an immutable $m \times n$ array of expressions. It supports

$$
(A + B)_{ij} = a_{ij} + b_{ij}, \qquad (AB)_{ik} = \sum_{j} a_{ij} b_{jk}, \qquad (A^{\mathsf T})_{ij} = a_{ji}, \qquad
\operatorname{tr} A = \sum_i a_{ii}
$$

through operators (`+`, `-`, `*`, scalar `*`, matrix-vector `*`), `Transpose()` (short: `A.T`), `Trace`, `Identity`, `Zero`,
`Diagonal`, the predicates `IsSquare`, `IsDiagonal`, `IsIdentity`, `IsSymmetric`, and `Async` variants of the
expensive operations. The helpers of <xref:AxiomSharp.LinearAlgebra.MatrixOperations> add triangularity tests, matrix
powers by squaring (negative exponents through the inverse), the Kronecker product, the Vandermonde and Hilbert
matrices, the Frobenius norm $\|A\|_F = \sqrt{\sum a_{ij}^2}$ and rotation matrices.

Literals are collection expressions: `Matrix a = [[1, 2], [3, 4]];` (the rows are `Vector` literals, ragged rows throw
`ArgumentException`), `Vector v = [1, 2, 3];` or a tuple `Vector v = (1, 2);` (2 to 6 components). Both types enumerate their elements
(rows of a matrix, components of a vector) and deconstruct (`var (x, y) = v;`, `var (r1, r2) = a;`). Ranges slice a
`Matrix` or `Matrix<T>`: `a[0, ..]` is a row, `a[.., ^1]` the last column (vectors), `a[..2, 1..]` a block. Fluent members:
`A.Det` (= `Determinant`), `A.Inverse`, `A.T`, `A.Pow(n)`, `A.Rref()`, `A.Eigen()` and `A.Solve(b)`
(`LinearSystemSolution`, `.Unique` is the unique solution and throws otherwise); vectors have `u * v` and `u.Dot(v)`,
`u.Cross(v)`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#MatrixArithmetic)]

### Gaussian elimination, rank and linear systems

<xref:AxiomSharp.LinearAlgebra.LinearSystems> reduces a matrix by row operations: a zero pivot is exchanged with a
row below it, pivots are scaled to $1$ (reduced form) and multiples of the pivot row are subtracted,

$$
R_i \leftarrow R_i - m_{ik} R_k, \qquad m_{ik} = \frac{a_{ik}}{a_{kk}} .
$$

The number of pivots is the **rank**. A system $Ax = b$ is solved by reducing $(A \mid b)$: it is inconsistent if a row
reads $0 = c \ne 0$, has a unique solution if every column has a pivot, and otherwise infinitely many solutions
(a particular solution with the free variables set to $0$ plus a basis of the null space). For rational entries all
computations are exact; for symbolic entries a pivot counts as zero if the expression vanishes at several sample
points, i.e. the *generic* rank is computed. Every row operation (exchange, scaling, subtraction) is a step with the
intermediate matrix in LaTeX.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#GaussianEliminationSteps)]

**Rank criterion (Rouché–Capelli).** A system $Ax = b$ with $n$ unknowns is solvable iff
$\operatorname{rank} A = \operatorname{rank}(A \mid b)$. If it is solvable with rank $r$, the solution set is

$$
x = x_p + t_1 v_1 + \dots + t_{n-r} v_{n-r}, \qquad t_k \in \mathbb{R},
$$

with a particular solution $x_p$ and a basis $v_1, \dots, v_{n-r}$ of the null space $\{x : Ax = 0\}$; it is unique iff
$r = n$. This holds for under-determined ($m < n$) and over-determined ($m > n$) systems alike. `LinearSystems.Solve`
returns both ranks (`Rank`, `AugmentedRank`), and `GeneralSolution(t)` writes the solution set with the free parameter in your variable `t`
(`var t = Var.New();`; names as strings are the emergency exit).
The free variables are the columns without pivot; setting one of them to $1$ and the others to $0$ gives a null-space
vector. The rank criterion is reported as a step together with the elimination tableau of every row operation.

**Cramer's rule.** For a square system with $D = \det A \ne 0$ the unique solution is

$$
x_i = \frac{D_i}{D}, \qquad D_i = \det A_i ,
$$

where $A_i$ is $A$ with column $i$ replaced by $b$ (`LinearSystems.Cramer`, also for symbolic entries). It follows from
expanding $\det A_i$ along column $i$: $\det A_i = \sum_k b_k C_{ki}$ with the cofactors $C_{ki}$ of $A$, and
$\sum_k b_k C_{ki} = (\operatorname{adj}(A)\, b)_i = D\,(A^{-1}b)_i$.

**Least squares.** An inconsistent over-determined system has no solution; `LinearSystems.LeastSquares` returns
$x = A^+ b$, which minimises $\|Ax - b\|_2$ (for full column rank the solution of the normal equations
$A^{\mathsf T}Ax = A^{\mathsf T}b$), see the pseudo-inverse below.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#GeneralSolutionAndCramer)]

**Case analysis in a parameter.** For symbolic entries `Rank`, `RowReduce` and `Solve` give the *generic* result: a pivot that
vanishes only for special values of a variable counts as non-zero. `ParametricLinearSystems` finds the special values exactly when
the entries are polynomials in one parameter $t$ with rational coefficients. Fraction-free elimination over $\mathbb{Q}[t]$,

$$
R_i \leftarrow p\,R_i - a_{ik}(t)\,R_k \qquad (p = a_{kk}(t) \text{ the pivot}),
$$

with every row divided by the gcd of its entries, yields pivots $p_1(t), \ldots, p_r(t) \ne 0$, and $r$ is the generic rank (over the
field $\mathbb{Q}(t)$). Wherever no pivot and no removed gcd vanishes the same elimination is valid, so the rank can only drop at their
roots. These polynomials are factored over $\mathbb{Q}$; for each irreducible factor $f$ the rank is computed exactly over
$K = \mathbb{Q}[t]/(f)$ with $t \mapsto \theta$ (conjugate roots give the same rank, so irrational values such as $t = \pm\sqrt2$ are
decided exactly). `RankCases(A, t)` lists the exceptional factors with their rank and finally the generic case (`Condition` is
`null`); `SolveCases(A, b, t)` applies the rank criterion to $A$ and $(A \mid b)$ for every case. Example: for
$A = \begin{pmatrix} t&1&1\\1&t&1\\1&1&t\end{pmatrix}$, $\det A = (t-1)^2(t+2)$, the rank is $1$ for $t = 1$, $2$ for $t = -2$ and $3$
otherwise.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#ParameterCases)]

For **several parameters** the factorisation of pivots is not enough (the exceptional sets are varieties, not finitely many
values); `ParametricLinearAlgebra.RankCases(A, a, b)` and `SolveCases` in the
[AlgebraicStructures](algebraic-structures.md) module decompose the parameter space with
determinantal ideals and Gröbner bases (that module depends on this one). `Rank` and `Solve` of a symbolic matrix give the
generic result.

### Determinant and inverse

The determinant of a symbolic matrix is computed by Laplace (cofactor) expansion along the first row,

$$
\det A = \sum_{j=0}^{n-1} (-1)^{j}\, a_{0j} \det A_{0j}, \qquad
\det\begin{pmatrix} a & b \\ c & d \end{pmatrix} = ad - bc ,
$$

with $A_{0j}$ the matrix without row $0$ and column $j$; every minor is reported as a step section. For larger rational
matrices `LinearSystems.Determinant` uses elimination, $\det A = (-1)^s \prod_i p_i$ with $s$ row exchanges and pivots $p_i$.
The inverse of a rational matrix is found by Gauss-Jordan elimination of $(A \mid I)$; symbolic matrices use the adjugate

$$
A^{-1} = \frac{1}{\det A}\,\operatorname{adj}(A), \qquad \operatorname{adj}(A)_{ij} = (-1)^{i+j} M_{ji}, \quad M_{ji} = \det A_{ji} \ \text{(minor)} .
$$

A singular matrix is rejected with `InvalidOperationException`. The expansion costs $n!$ terms and returns an
unsimplified tree, so call `Simplify()` or `Evaluate` to get a number. From $5\times5$ on `Determinant` switches to the
**Berkowitz algorithm**, which needs no division and therefore no zero test of a symbolic pivot. Write the leading block as
$A_k = \begin{pmatrix} A_{k-1} & S \\ R & a_{kk}\end{pmatrix}$ and let $T_k$ be the lower-triangular Toeplitz matrix of size $(k+1)\times k$ with
first column $(1, -a_{kk}, -RS, -RA_{k-1}S, \ldots, -RA_{k-1}^{k-2}S)$. Then

$$
c_k = T_k\,c_{k-1}, \quad c_0 = (1), \qquad c_n = (1, p_{n-1}, \ldots, p_0), \quad \det(\lambda I - A) = \lambda^n + p_{n-1}\lambda^{n-1} + \dots + p_0 ,
$$

so $\det A = (-1)^n p_0$ after $O(n^4)$ additions and multiplications of entries (each expanded). `Berkowitz.CharacteristicCoefficients`
returns the $p_k$, and `Decompositions.CharacteristicPolynomial` uses it for every symbolic matrix.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#DeterminantAndInverse)]

Because entries are expressions, a determinant can stay symbolic:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#SymbolicMatrix)]

### Vectors and products

<xref:AxiomSharp.LinearAlgebra.Vector> is an $n$-component column of expressions. With
$\mathbf{a}, \mathbf{b}, \mathbf{c} \in \mathbb{R}^3$ the module implements

$$
\mathbf{a}\cdot\mathbf{b} = \sum_i a_i b_i, \qquad
\mathbf{a}\times\mathbf{b} = \begin{pmatrix} a_2 b_3 - a_3 b_2 \\ a_3 b_1 - a_1 b_3 \\ a_1 b_2 - a_2 b_1 \end{pmatrix}, \qquad
[\mathbf{a},\mathbf{b},\mathbf{c}] = \mathbf{a}\cdot(\mathbf{b}\times\mathbf{c}),
$$

the length $|\mathbf{a}| = \sqrt{\mathbf{a}\cdot\mathbf{a}}$ (`Magnitude`, symbolic) and the unit vector
$\mathbf{a}/|\mathbf{a}|$ (`Normalize`). $|[\mathbf{a},\mathbf{b},\mathbf{c}]|$ is the volume of the parallelepiped
spanned by the three vectors, and the vectors are coplanar iff the triple product is zero
(`VectorGeometry.AreCoplanar`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#VectorProducts)]

### Lines and planes in space

<xref:AxiomSharp.LinearAlgebra.VectorGeometry> contains parametric lines $\mathbf{r} = \mathbf{p} + t\,\mathbf{d}$
 and planes $\mathbf{n}\cdot(\mathbf{r} - \mathbf{p}) = 0$ together with the
standard formulas:

$$
d(P, g) = \frac{|(\mathbf{x} - \mathbf{p}) \times \mathbf{d}|}{|\mathbf{d}|}, \qquad
d(P, E) = \frac{|\mathbf{n}\cdot(\mathbf{x} - \mathbf{p})|}{|\mathbf{n}|}, \qquad
d(g_1, g_2) = \frac{|(\mathbf{p}_2 - \mathbf{p}_1)\cdot(\mathbf{d}_1 \times \mathbf{d}_2)|}{|\mathbf{d}_1 \times \mathbf{d}_2|},
$$

$$
\sin\varphi = \frac{|\mathbf{d}\cdot\mathbf{n}|}{|\mathbf{d}|\,|\mathbf{n}|} \ \text{(line/plane)}, \qquad
t_* = \frac{(\mathbf{p}_E - \mathbf{p}_g)\cdot\mathbf{n}}{\mathbf{d}\cdot\mathbf{n}} \ \text{(piercing point)} .
$$

Distances and angles contain $\sqrt{\cdot}$, `abs` and inverse trigonometric functions; they are returned as `Expression`s
that evaluate exactly when the value is rational (for example $|(3,4)|=5$) and otherwise to the context accuracy.
All **predicates** (`IsParallel`, `IsOrthogonal`, `ContainsPoint`, `AreCoplanar`) are decided exactly without square roots:
$\mathbf{a}\parallel\mathbf{b}$ iff all $2\times2$ minors of the two rows vanish, $\mathbf{a}\perp\mathbf{b}$ iff
$\mathbf{a}\cdot\mathbf{b}=0$. The intersection line of two planes has the direction $\mathbf{n}_1\times\mathbf{n}_2$ and
the base point $\mathbf{p} = \alpha\mathbf{n}_1 + \beta\mathbf{n}_2$ closest to the origin, where $\alpha,\beta$ solve
$\mathbf{n}_i\cdot\mathbf{p} = -d_i$ (a $2\times2$ system with determinant $|\mathbf{n}_1\times\mathbf{n}_2|^2$).
Projection and reflection use $\mathbf{n}\cdot\mathbf{n}$ instead of a normalised normal and stay rational.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#LinesAndPlanes)]

### Decompositions

<xref:AxiomSharp.LinearAlgebra.Decompositions> offers

* **LU with row exchanges**, $PA = LU$ (a zero pivot is swapped with a lower row; $L$ is unit lower triangular),
* **QR** by Gram-Schmidt, $A = QR$: the orthogonal vectors $u_j = a_j - \sum_{k<j}\mu_{kj}u_k$ with
  $\mu_{kj} = \langle a_j,u_k\rangle/\langle u_k,u_k\rangle$ are computed exactly; only the normalisation divides by
  $\sqrt{\langle u_j,u_j\rangle}$ (a rational constant when the radicand is a perfect square),
* **Cholesky**, $A = LL^{\mathsf T}$ for symmetric positive definite matrices,
* **singular value decomposition** $A = U\Sigma V^{\mathsf T}$ (see below) and the **pseudo-inverse** $A^+$,
* `A.ComputeRank()` (an `int`; `A.Rank` is the same number as an expression), the spectral `ConditionNumber` $\sigma_{\max}/\sigma_{\min}$ and `PowerIteration` for the dominant eigenvalue.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#LuAndRank)]

**Full QR and polar decomposition.** `QR` is the thin form and needs independent columns. For rational matrices of any rank,
`OrthogonalQR(A)` returns a square orthogonal $Q$ ($Q^{\mathsf T}Q = I$) and an $m\times n$ row echelon $R$ with $A = QR$, the entries
being exact with square roots. `Polar(A)` (at least as many rows as columns) returns $A = UH$ with $U^{\mathsf T}U = I$ and $H$
symmetric positive semidefinite: a closed formula for invertible $2\times 2$ matrices, spectral projectors where the eigenvalues
of $A^{\mathsf T}A$ are rational, else the singular value decomposition. A $2\times 2$ matrix of polynomials in letters, which are
assumed real, gets the same closed formula with $\sigma=\det A/|\det A|$; `Conditions` lists $\det A$, which must not vanish.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#OrthogonalQrAndPolar)]

### Eigenvalues and eigenvectors

A `Matrix` offers `A.Eigenvalues()` (with algebraic multiplicities), `A.CharacteristicPolynomial()` (an expression in `lambda`)
and `A.Eigen()` (multiplicities and eigenspaces); `Decompositions.Eigenvalues(A)` also returns the eigenvectors as columns.
`A.CharacteristicPolynomial(t)` writes the polynomial in your own variable, so it can be compared directly with your expressions;
`Spectral.PrincipalAxes(q, [x, y])` takes the variables of a quadratic form the same way. Variable names as strings are the
emergency exit for input read from a file or typed by a user.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#CharacteristicPolynomialInOwnVariable)]

A number $\lambda \in \mathbb{C}$ is an **eigenvalue** of the $n\times n$ matrix $A$ with **eigenvector** $v \ne 0$ if
$Av = \lambda v$, i.e. $(A - \lambda I)v = 0$ has a non-trivial solution, i.e. $\det(\lambda I - A) = 0$. For a matrix with
rational entries <xref:AxiomSharp.LinearAlgebra.Spectral> computes the **characteristic polynomial**
$\chi(\lambda) = \det(\lambda I - A)$ exactly (division-free Berkowitz algorithm, see
`A.CharacteristicPolynomial()` below) and factors it over $\mathbb{Q}$ (see [Core](core.md#polynomials-of-any-degree)):

$$
\chi(\lambda) = \prod_k f_k(\lambda)^{m_k} .
$$

* A root of a linear or quadratic factor, or of a quartic whose roots lie in a field $\mathbb{Q}(\sqrt d, i)$, is an **exact**
  eigenvalue $\lambda = (a + b\sqrt d) + i\,(c + e\sqrt d)$ (an `AlgebraicNumber`). Its eigenvectors are a basis of the null
  space of $A - \lambda I$, computed by Gauss-Jordan elimination with exact arithmetic in that field (the tableau is
  reported as steps). Complex eigenvalues of a real matrix come in conjugate pairs $\lambda, \bar\lambda$ with conjugate
  eigenvectors.
* Roots of other irreducible factors $f$ (degree $3$, or $\ge 5$, or quartics such as $\lambda^4 - 2$) are rational
  approximations with a guaranteed error bound. Their eigenvectors are still computed **exactly**, in the number field
  $K = \mathbb{Q}(\theta) \cong \mathbb{Q}[x]/(f)$ (`NumberField` in Core): every element is a unique polynomial
  $c_0 + c_1\theta + \dots + c_{d-1}\theta^{d-1}$, products are reduced with $f(\theta) = 0$, and $1/g(\theta)$ comes from the
  extended Euclidean algorithm ($ug + vf = 1$ because $f$ is irreducible). Gauss-Jordan elimination of $A - \theta I$ over $K$
  gives a basis of the eigenspace of the "generic" root $\theta$. The map $g(\theta) \mapsto g(\rho)$ is a field homomorphism
  for every root $\rho$ of $f$, so the images of this basis are a basis of the eigenspace of each conjugate root.
  `EigenvalueInfo.Field` is $K$, `MinimalPolynomial` is $f$ and `FieldEigenvectors` is the exact basis over $K$; `Eigenvectors`
  holds its images evaluated at the approximation of $\rho$, rounded to `context.Digits` decimals.
* For an irreducible **cubic** factor the eigenvalue also has a **closed form** (`IsClosedForm`, see `CubicFormula` in Core).
  With $\lambda = \mu - \frac{a_2}{3}$ the factor $\lambda^3 + a_2\lambda^2 + a_1\lambda + a_0$ becomes $\mu^3 + p\mu + q$, and
  with $\Delta = \frac{q^2}{4} + \frac{p^3}{27}$: for $\Delta \gt 0$ Cardano's formula $\mu_0 = u + v$,
  $\mu_{1,2} = -\frac{u+v}{2} \pm i\frac{\sqrt3}{2}(u - v)$ with $u, v = \sqrt[3]{-q/2 \pm \sqrt\Delta}$; for $\Delta \lt 0$ (three
  real roots) $\mu_k = 2\sqrt{-p/3}\cos\left(\frac13\arccos\left(\frac{3q}{2p}\sqrt{-3/p}\right) - \frac{2\pi k}{3}\right)$.
  `Value` is then this expression (matched to the isolated root), and `ClosedFormEigenvectors` substitutes it into the field
  basis: a component $\sum_k g_k\theta^k$ becomes $\sum_k g_k\rho^k$ with $\rho^k = a_k + ib_k$ expanded through
  $\rho^{k+1} = (a_k\sigma - b_k\omega) + i(a_k\omega + b_k\sigma)$ for $\rho = \sigma + i\omega$.

The **algebraic multiplicity** of $\lambda$ is its multiplicity $m_k$ as a root of $\chi$, the **geometric multiplicity**
$g = \dim\ker(A - \lambda I) = n - \operatorname{rank}(A - \lambda I)$ the number of independent eigenvectors; always
$1 \le g \le m$. For an approximate root of an irreducible factor $f$ the geometric multiplicity is exact as well: it is the
dimension of the null space over $K$ (equivalently, $\ker f(A)$ is a rational subspace that splits into the eigenspaces of the
$\deg f$ conjugate roots, all of the same dimension, so $g = (n - \operatorname{rank} f(A))/\deg f$). Complex values are written with the variable `i` in expressions; the exact
values are available as `EigenvalueInfo.Exact` and `ExactEigenvectors`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#ComplexEigenvalues)]

The discriminant of a symbolic 2x2 matrix is expanded, so the trace cancels where it can: $\begin{pmatrix}a&1\\1&a\end{pmatrix}$
has the eigenvalues $a \mp 1$, and a triangular matrix its diagonal. For a symbolic 2x2 matrix with trace 0 the eigenvalues are written as $\pm\sqrt{-\det A}$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#TracelessEigenvalues)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#CubicEigenvalues)]

`Decompositions.Eigenvalues` returns the same eigenvalues as a vector (each repeated according to its algebraic
multiplicity) with the eigenvectors as matrix columns; a symbolic $2\times2$ matrix is solved in closed form.

**Defective symbolic matrices.** `Eigenvalues(A)` reports for every distinct eigenvalue an `Eigenspace` with the algebraic and
geometric multiplicity, a basis of the eigenvectors that exist and the Jordan chains $p_1, \dots, p_k$ with
$(A - \lambda I)p_1 = 0$ and $(A - \lambda I)p_j = p_{j-1}$. For a defective eigenvalue `IsComplete` is false and, as for rational
matrices, the columns of the matrix are the chains (generalised eigenvectors beyond the first of each chain), so that it stays
invertible. The chains come from the null spaces of $(A - \lambda I)^k$ by division-free elimination; where the zero test cannot decide
with radicals, over $\mathbb{Q}(\text{parameters})[L]/(g)$ with $g$ a factor of the characteristic polynomial that $\lambda$ is a root of.
The result holds for **generic** values of the parameters: special values can merge eigenvalues or lower a rank and change
the multiplicities and blocks. `Conditions` lists expressions (pivots of the eliminations behind the multiple eigenvalues and
differences of distinct eigenvalues) whose non-vanishing guarantees the multiplicities and block sizes; they are sufficient,
not necessary, and the eigenvector of a simple eigenvalue may still vanish identically at other special values.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#SymbolicDefective)]

**Symbolic $3\times 3$ matrices.** `SymbolicCubicEigenvalues(A)` computes the characteristic polynomial
$\lambda^3 - t\lambda^2 + s\lambda - d$ ($t = \operatorname{tr}A$, $s$ the sum of the principal $2\times 2$ minors, $d = \det A$), the
depressed form $\mu^3 + p\mu + q$ with $\lambda = \mu + t/3$,

$$
p = s - \frac{t^2}{3}, \qquad q = -\frac{2t^3}{27} + \frac{ts}{3} - d, \qquad \Delta = \frac{q^2}{4} + \frac{p^3}{27},
$$

and both closed forms as expressions in the variables. Which one is valid depends on the sign of $\Delta$ for the values of the
variables, so both are returned with $\Delta$: **Cardano's form** $\lambda_0 = t/3 + u + v$,
$\lambda_{1,2} = t/3 - \frac{u+v}{2} \pm i\frac{\sqrt3}{2}(u - v)$ with the real cube roots $u, v = \sqrt[3]{-q/2 \pm \sqrt\Delta}$ holds
where $\Delta \ge 0$ (then $uv = -p/3$ automatically); the **trigonometric form**
$\lambda_k = t/3 + 2\sqrt{-p/3}\cos\left(\frac13\arccos\left(\frac{3q}{2p}\sqrt{-3/p}\right) - \frac{2\pi k}{3}\right)$ holds where
$\Delta \le 0$ and $p \lt 0$, the three-real-root case in which Cardano's formula would need cube roots of non-real numbers. A real
symmetric matrix always has $\Delta \le 0$ (real eigenvalues), so `Eigenvalues` uses the trigonometric form for a structurally
symmetric matrix and Cardano's form otherwise. Before that, the characteristic polynomial is tested for a root that is rational in the
parameters (the candidates $t/3$, the diagonal entries and, for rational $p$ and $q$, $t/3$ plus the rational roots of $\mu^3 + p\mu + q$);
such a root $\lambda_0$ splits off the linear factor, $\lambda^3 - t\lambda^2 + s\lambda - d = (\lambda - \lambda_0)(\lambda^2 + b\lambda + c)$ with
$b = \lambda_0 - t$, $c = s + \lambda_0 b$, and the eigenvalues $\lambda_0, \frac{-b \pm \sqrt{b^2 - 4c}}{2}$ (`Factored`, valid for all values of the
variables) are used instead of the cosines: $a, a \pm \sqrt2$ in the example below; the eigenvector of $\lambda$ is the cross product $r_1 \times r_2$ of two rows of
$A - \lambda I$ (another pair of rows if it vanishes identically), which spans the kernel wherever $\operatorname{rank}(A - \lambda I) = 2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#SymbolicCubicEigenvalues)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#EigenvaluesExample)]

**Symbolic matrices of size $4\times 4$ and larger.** `SymbolicEigenvalues(A)` splits the zero pattern of $A$ into strongly connected blocks
(a block-triangular matrix has the eigenvalues of its diagonal blocks; a triangular matrix has its diagonal). Blocks of size $\le 3$
are solved as above. For a larger block it factors the characteristic polynomial (Berkowitz): a root that is rational in the parameters
(a diagonal entry or the trace divided by $n$) is divided off; if the substitution $\lambda = s + \mu$ with $s$ a diagonal entry or the mean
of the roots leaves rational numbers as coefficients, the polynomial in $\mu$ is solved exactly over $\mathbb{Q}$; a quadratic factor is solved
by the quadratic formula, a quartic factor that is biquadratic after the shift to the mean (nested square roots), palindromic, or a product of two quadratics whose $\alpha = \sqrt A$ comes from a root $A$ of the resolvent cubic found among the factors of the linear coefficient, as the last resort any other quartic in Ferrari's form ($A$ is the Cardano or trigonometric root of the resolvent cubic $A^3 + 2pA^2 + (p^2-4r)A - q^2$, accepted only if all four roots satisfy the quartic numerically at sample values of the parameters), an irreducible cubic factor in closed form (trigonometric for a real symmetric block, else Cardano, as for $3\times 3$ matrices). Where the resolvent cubic of a quartic with rational coefficients has a positive rational root $A$, $\alpha = \sqrt A$ is used, so the roots are nested square roots without cube roots. A block of size 3 or 4 with **rational** entries whose eigenvalues are not all in a field $\mathbb{Q}(\sqrt d, i)$ is solved by the same closed forms (not by approximations); `Eigenvalues(A)` of an all-rational matrix still returns the approximations with error bound and the exact field eigenvectors described above. The result is a `SymbolicSpectrum` with the `Eigenvalues` found, the unsolved `Remainder` polynomial in `lambda`
and `IsComplete`. All eigenvalues are valid for all values of the variables; `Eigenvalues(A)` with eigenvectors also works for $n \ge 4$ whenever the spectrum is complete: per distinct eigenvalue it takes a basis of the null space of $A - \lambda I$ (division-free elimination, so entries stay polynomial in the parameters and radicals and zero tests are exact; the vectors are not normalised); where that basis is too small because the exact zero test cannot decide the pivots (eigenvalues from cubic or quartic closed forms with radicals) the eigenvector is a row of the cofactor matrix of $A - LI$ ($L$ a symbol), reduced modulo the factor of the characteristic polynomial that $L$ is a root of (exact polynomial arithmetic over the parameters, no zero test of radicals), with the closed-form eigenvalue substituted only at the end. A **multiple** eigenvalue of such a factor $g$ (for example of two equal diagonal blocks) gets a basis of the null space of $A - LI$ over $\mathbb{Q}(\text{parameters})[L]/(g)$, again by division-free elimination, with pivots that are coprime to $g$ (a defective one gets Jordan chains, see above); an incomplete spectrum throws `NotSupportedException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#SymbolicEigenvaluesLarge)]

**Structured matrices with letters** of size $4\times 4$ and larger are recognised before the characteristic polynomial is factored,
and get eigenvectors as well:

* $sI + uv^{\mathsf T}$ (including $aI + bJ$): $s$ with multiplicity $n-1$ and $s + v^{\mathsf T}u$ (no eigenvectors if $v^{\mathsf T}u = 0$),
* circulant matrices: $\lambda_k = \sum_m c_m\omega^{mk}$ with $\omega = e^{2\pi i/n}$ and eigenvectors $(\omega^{jk})_j$,
* skew-circulant matrices (the entries below the diagonal change sign): the same sum and eigenvectors with the roots of $\omega^n=-1$,
* symmetric arrowhead (bordered diagonal) matrices $\begin{pmatrix}c&b^{\mathsf T}\\b&dI\end{pmatrix}$, head first or last: $d$ with multiplicity $n-2$ and $\tfrac12\bigl(c+d\mp\sqrt{(c-d)^2+4b^{\mathsf T}b}\bigr)$,
* symmetric block circulant matrices with $2\times2$ blocks: the eigenvalues of $H_k=\sum_m C_m\omega^{mk}$, two per root $\omega^k$ (non-symmetric block circulants are not recognised),
* tridiagonal Toeplitz matrices from size 6: $a + 2\sqrt{bc}\cos\frac{k\pi}{n+1}$ (sizes 4 and 5 keep their radical forms),
* Kronecker sums $X\otimes I + I\otimes Y$ and products $X\otimes Y$: all $\mu + \nu$, or $\mu\nu$, of the factors.

The eigenvectors are a basis for generic values of the letters; `Conditions` lists what must not vanish, such as $v^{\mathsf T}u$, $b$ and $c$,
and the differences of distinct eigenvalues.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#StructuredEigenvalues)]

### Diagonalisation

$A$ is **diagonalisable** if $A = PDP^{-1}$ with an invertible $P$ and a diagonal $D$. Then $AP = PD$ says that the columns
of $P$ are eigenvectors and the diagonal of $D$ holds the eigenvalues. Eigenvectors of distinct eigenvalues are linearly
independent, so $A$ is diagonalisable (over $\mathbb{C}$) iff $g = m$ for every eigenvalue; in particular if all $n$
eigenvalues are distinct. A matrix with $g < m$ for some eigenvalue is **defective** (`EigenvalueInfo.IsDefective`), and
`Spectral.Diagonalize` throws `InvalidOperationException`; its normal form is the Jordan form below.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#MultiplicitiesAndDiagonalisation)]

### Symmetric matrices and quadratic forms

For a real symmetric matrix ($A^{\mathsf T} = A$) the **spectral theorem** holds: all eigenvalues are real, eigenvectors of
different eigenvalues are orthogonal ($\lambda\langle u,v\rangle = \langle Au,v\rangle = \langle u,Av\rangle = \mu\langle u,v\rangle$),
and $A$ is **orthogonally diagonalisable**, $Q^{\mathsf T}AQ = D$ with $Q^{\mathsf T}Q = I$. `Spectral.OrthogonalDiagonalize`
orthogonalises the basis of each eigenspace by Gram-Schmidt, $w_k = v_k - \sum_{j<k} \frac{\langle v_k, w_j\rangle}{\langle w_j, w_j\rangle} w_j$,
exactly in the field of the eigenvalue, and normalises $q_k = w_k/\sqrt{\langle w_k, w_k\rangle}$.

**Definiteness.** $A$ is positive definite if $x^{\mathsf T}Ax > 0$ for all $x \ne 0$, positive semidefinite if $\ge 0$ (and
analogously negative), indefinite otherwise; equivalently all eigenvalues are $> 0$, $\ge 0$, ... .
`Spectral.ClassifyDefiniteness` uses

* **Sylvester's criterion:** $A$ is positive definite iff all leading principal minors $D_k = \det(a_{ij})_{i,j\le k}$ are
  positive, negative definite iff $(-1)^k D_k > 0$ for all $k$;
* the **inertia** (numbers of positive, negative and zero eigenvalues) otherwise: since $\chi$ has only real roots,
  Descartes' rule of signs is exact, i.e. the number of positive roots equals the number of sign changes in the
  coefficient sequence of $\chi(\lambda)$, the number of negative roots that of $\chi(-\lambda)$, and the multiplicity of
  $0$ is the number of vanishing low-order coefficients.

**Principal axis transformation.** A quadratic form $q(x) = \sum_{i,j} a_{ij}x_ix_j = x^{\mathsf T}Ax$ has the symmetric
matrix $a_{ii} = q(e_i)$, $a_{ij} = \tfrac12\left(q(e_i + e_j) - q(e_i) - q(e_j)\right)$. With $Q^{\mathsf T}AQ = D$ the
orthogonal substitution $x = Qy$ (a rotation, possibly with a reflection) removes the mixed terms:

$$
q = y^{\mathsf T}Q^{\mathsf T}AQ\,y = \lambda_1 y_1^2 + \dots + \lambda_n y_n^2 .
$$

The columns of $Q$ are the **principal axes**; for a conic $q(x) = 1$ with $\lambda_i > 0$ the semi-axes are $1/\sqrt{\lambda_i}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#SymmetricMatrices)]

### Jordan normal form

Every square matrix is similar to a **Jordan matrix** $J = P^{-1}AP = \operatorname{diag}(J_{k_1}(\lambda_1), \dots)$ with blocks

$$
J_k(\lambda) = \begin{pmatrix} \lambda & 1 & & \\ & \lambda & \ddots & \\ & & \ddots & 1 \\ & & & \lambda \end{pmatrix} \in \mathbb{C}^{k\times k},
$$

unique up to the order of the blocks. For an eigenvalue $\lambda$ with $N = A - \lambda I$ and $r_k = \operatorname{rank} N^k$
the number of blocks of size $\ge k$ is $r_{k-1} - r_k$ ($r_0 = n$); the number of blocks is $g$ and their sizes add up to $m$.
The columns of $P$ belonging to one block form a **Jordan chain** $p_1 = N^{k-1}v, \dots, p_{k-1} = Nv, p_k = v$ with
$v \in \ker N^k \setminus \ker N^{k-1}$, so that $Ap_1 = \lambda p_1$ and $Ap_j = \lambda p_j + p_{j-1}$. `Spectral.Jordan`
builds the chains from the longest down: at level $k$ it takes vectors of $\ker N^k$ that are independent of
$\ker N^{k-1}$ together with the level-$k$ vectors $N^{\ell-k}v$ of the longer chains already chosen. All of this is exact
for eigenvalues in a field $\mathbb{Q}(\sqrt d, i)$; the result satisfies $AP = PJ$ exactly.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#JordanForm)]

**Matrices with parameters.** `Spectral.Jordan` also accepts a symbolic matrix whose eigenvalues all have a closed form (see the
symbolic eigenvalues above): $J$ and $P$ come from the Jordan chains of `Eigenvalues(A)` and satisfy $AP = PJ$ exactly. The block
structure is that of generic parameter values; `JordanDecomposition.Conditions` lists expressions whose non-vanishing guarantees it.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#SymbolicJordan)]

A **multiple root of an irreducible factor** $f$ of higher degree is handled without any numerical clustering: the
multiplicity $m$ is the exponent of $f$ in the exact factorisation of $\chi$ (square-free decomposition), and the ranks
$r_k = \operatorname{rank}(A - \theta I)^k$ as well as the chains are computed exactly over $K = \mathbb{Q}(\theta) = \mathbb{Q}[x]/(f)$.
The block sizes are therefore exact and the same for all $\deg f$ conjugate roots; only the final map $\theta \mapsto \rho$ to
the approximate root (and the rounding of $\rho$ and of the chain vectors to `context.Digits` decimals) is inexact, and
`IsExact` is `false`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#JordanNumberField)]

### Matrix exponential and linear systems of differential equations

The **matrix exponential** $e^{At} = \sum_{k\ge0} \frac{t^k}{k!}A^k$ converges for every square matrix, satisfies
$\frac{d}{dt}e^{At} = Ae^{At}$, $e^{A\cdot 0} = I$, and therefore solves the linear system $x' = Ax$, $x(0) = x_0$ by
$x(t) = e^{At}x_0$. With $A = PJP^{-1}$ it is $e^{At} = Pe^{Jt}P^{-1}$, and for one block $J_k(\lambda) = \lambda I + N$ (the
two terms commute and $N^k = 0$) the series terminates:

$$
e^{J_k(\lambda)t} = e^{\lambda t}\left(I + tN + \frac{t^2}{2!}N^2 + \dots + \frac{t^{k-1}}{(k-1)!}N^{k-1}\right).
$$

`MatrixFunctions.Exp` collects the blocks of each eigenvalue,
$e^{At} = \sum_\lambda e^{\lambda t}\sum_{j<m_\lambda}\frac{t^j}{j!}(A - \lambda I)^j\Pi_\lambda$, where $\Pi_\lambda$ is the
projection onto the generalised eigenspace $\ker(A-\lambda I)^{m_\lambda}$ along $\operatorname{im}(A-\lambda I)^{m_\lambda}$;
every term is exact in the field of $\lambda$. For a root of an irreducible factor of higher degree the matrices
$(A - \theta I)^j\Pi_\theta$ are computed exactly over $\mathbb{Q}(\theta)$ and then evaluated at the approximate root, so the
entries of $e^{At}$ contain the approximate $\lambda$ and coefficients accurate to `context.Digits` decimals. For a real matrix the terms of $\lambda = \alpha + i\beta$ and $\bar\lambda$ are
complex conjugates and add up to the real expression $2t^je^{\alpha t}(\operatorname{Re}c\,\cos\beta t - \operatorname{Im}c\,\sin\beta t)$.
`MatrixFunctions.SolveLinearOde(A, x0, t)` returns $e^{At}x_0$. A linear differential equation of order $n$ becomes such a
system with $x_1 = y, x_2 = y', \dots$:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#MatrixExponential)]

### Other matrix functions: sine, cosine, powers, square root, logarithm

The same construction defines $f(A)$ for every function $f$ that is analytic at the eigenvalues. On a Jordan block
$J_k(\lambda) = \lambda I + N$ the Taylor series of $f$ around $\lambda$ terminates because $N^k = 0$, so

$$
f(A) = \sum_\lambda \sum_{j=0}^{m_\lambda - 1} \frac{f^{(j)}(\lambda)}{j!}\,(A - \lambda I)^j\,\Pi_\lambda .
$$

$f(A)$ is a polynomial in $A$; it commutes with $A$, and identities of $f$ carry over, such as
$\sin^2 A + \cos^2 A = I$, $(A^{1/2})^2 = A$ and $e^{\log A} = A$. `MatrixFunctions` provides

| Method | $f(\lambda)$ | Taylor coefficients $f^{(j)}(\lambda)/j!$ | Condition |
|---|---|---|---|
| `Sin(A, t)`, `Cos(A, t)` | $\sin\lambda t$, $\cos\lambda t$ | $\frac{t^j}{j!}\sin(\lambda t + j\frac\pi2)$, $\frac{t^j}{j!}\cos(\lambda t + j\frac\pi2)$ | none |
| `Power(A, r)` | $\lambda^r$ ($r \in \mathbb{Q}$) | $\binom{r}{j}\lambda^{r-j}$ | real eigenvalues $\ge 0$ |
| `Sqrt(A)` | $\sqrt\lambda$ | $\binom{1/2}{j}\lambda^{1/2-j}$ | as `Power`; a zero eigenvalue only in blocks of size 1 |
| `Log(A)` | $\log\lambda$ | $\frac{(-1)^{j-1}}{j\,\lambda^j}$ for $j \ge 1$ | no eigenvalue in $(-\infty, 0]$ |

Powers and the logarithm are the *principal* branches, whose eigenvalues have argument in $(-\pi, \pi)$: for
$\lambda = \alpha + i\beta$ the code uses $\log\lambda = \tfrac12\log\lvert\lambda\rvert^2 + i\arg\lambda$,
$\lambda^r = \lvert\lambda\rvert^r(\cos r\varphi + i\sin r\varphi)$ with $\varphi = \arg\lambda$, and
$\sqrt\lambda = \sqrt{(\lvert\lambda\rvert + \alpha)/2} + i\operatorname{sgn}\beta\sqrt{(\lvert\lambda\rvert - \alpha)/2}$;
for complex arguments of sine and cosine
$\sin(\alpha + i\beta) = \sin\alpha\cosh\beta + i\cos\alpha\sinh\beta$ and
$\cos(\alpha + i\beta) = \cos\alpha\cosh\beta - i\sin\alpha\sinh\beta$. As for the exponential, the terms of
$\lambda$ and $\bar\lambda$ add up to a real result. A negative real eigenvalue has no real principal root or logarithm,
and the nilpotent block $J_2(0)$ has no square root at all; these cases throw `ArgumentException`. Integer powers and
the derivatives of the logarithm are exact in the field of $\lambda$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MatrixFunctionExamples.cs#MatrixFunctions)]

**Any function.** `MatrixFunctions.Apply(A, derivative)` evaluates the same Jordan-form formula for a user function $f$; the
callback returns $f^{(j)}(\lambda)$ for an eigenvalue $\lambda$ and $j = 0, \ldots, m_\lambda - 1$ (with the Calculus module, by
differentiating an expression). `Apply` requires real eigenvalues; `ApplyComplex` takes the real and imaginary part of
$f^{(j)}(\lambda)$ for $\operatorname{Im}\lambda \ge 0$ and assumes $f(\bar z) = \overline{f(z)}$, so that the result is real. For the Jordan
block $J_2(1)$ and $f = \arctan$: $f(J_2(1)) = \begin{pmatrix} \pi/4 & 1/2 \\ 0 & \pi/4\end{pmatrix}$. The entries of $e^{At}$ and of the other
functions stay sums of terms $c\,t^k e^{\alpha t}\cos\beta t$ (and similar); `Simplify()` does not combine them further.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#UserMatrixFunction)]

### Singular value decomposition and pseudo-inverse

Every real $m\times n$ matrix of rank $r$ has a **singular value decomposition** $A = U\Sigma V^{\mathsf T}$ with orthogonal
$U \in \mathbb{R}^{m\times m}$, $V \in \mathbb{R}^{n\times n}$ and $\Sigma \in \mathbb{R}^{m\times n}$ that is zero except for the
**singular values** $\sigma_1 \ge \dots \ge \sigma_r > 0$ on its diagonal. `Decompositions.SingularValueDecomposition`
computes it for any shape and rank:

1. $A^{\mathsf T}A$ is symmetric and positive semidefinite; its orthogonal diagonalisation gives $V$ with eigenvalues
   $\lambda_1 \ge \dots \ge \lambda_n \ge 0$ and $\sigma_i = \sqrt{\lambda_i}$,
2. $u_i = Av_i/\sigma_i$ for $i \le r$ are orthonormal ($\langle Av_i, Av_j\rangle = v_i^{\mathsf T}A^{\mathsf T}Av_j = \lambda_j\delta_{ij}$),
3. the remaining columns of $U$ are an orthonormal basis of $\ker A^{\mathsf T}$, the orthogonal complement of the image of $A$.

An eigenvalue $\lambda = a + b\sqrt d$ of $A^{\mathsf T}A$ (and the squared length of an eigenvector) leads to a nested
root $\sqrt{a + b\sqrt d}$. It is **denested** whenever possible: squaring $\sqrt{a + b\sqrt d} = \sqrt u + \sqrt v$
gives $u + v = a$ and $4uv = b^2 d$, so $u, v$ are rational exactly when $a^2 - b^2 d = c^2$ is a rational square, and then

$$
\sqrt{a + b\sqrt d} = \sqrt{\frac{a + c}{2}} + \operatorname{sgn}(b)\sqrt{\frac{a - c}{2}}, \qquad
\text{e.g. } \sqrt{3 + 2\sqrt 2} = 1 + \sqrt 2, \quad \sqrt{\tfrac{3 + \sqrt 5}{2}} = \tfrac{1 + \sqrt 5}{2} .
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MatrixFunctionExamples.cs#Denesting)]

The **Moore-Penrose pseudo-inverse** $A^+ = V\Sigma^+U^{\mathsf T}$ ($\Sigma^+$ has $1/\sigma_i$ on the diagonal) is the unique
matrix with $AA^+A = A$, $A^+AA^+ = A^+$ and symmetric $AA^+$, $A^+A$. `Decompositions.PseudoInverse` computes it exactly
from a rank factorisation $A = CF$ ($C$ the $r$ pivot columns of $A$, $F$ the non-zero rows of the reduced echelon form):

$$
A^+ = F^{\mathsf T}(FF^{\mathsf T})^{-1}(C^{\mathsf T}C)^{-1}C^{\mathsf T}, \qquad A^+ = (A^{\mathsf T}A)^{-1}A^{\mathsf T} \ \text{for full column rank}.
$$

$x = A^+b$ minimises $\|Ax - b\|_2$ and, among all minimisers, $\|x\|_2$ (`LinearSystems.LeastSquares`).

Matrices with letters (real parameters) of full row or column rank are taken through $(A^{\mathsf T}A)^{-1}A^{\mathsf T}$ or
$A^{\mathsf T}(AA^{\mathsf T})^{-1}$; the result holds where that determinant is not zero.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#SymbolicLeastSquares)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SpectralExamples.cs#SingularValuesAndPseudoInverse)]

## Generic matrices over any ring or field

<xref:AxiomSharp.LinearAlgebra.Matrix`1> and <xref:AxiomSharp.LinearAlgebra.Vector`1> are the numeric counterpart of
the symbolic `Matrix`/`Vector`: immutable, dense, stored row-major in one array (so `AsSpan()` hands the data to
`TensorPrimitives` and `Tensor<T>` without copying), generic over the **entry type**. Any type with `+ - *`, the two
identities and equality is a ring and works: `int`, `long`, `Integer`, `Rational`, `Rational<T>`, `double`, `float`,
`Complex`, `GF<P7>`, ... The constraints are the fine-grained BCL operator interfaces, not `INumber<T>`.

* **Ring operations are members:** `+ - *` (matrix, scalar and matrix-vector), unary `-`, `Transpose()` (short `A.T`),
  `Trace`, `Pow(n)` for $n \ge 0$, `Identity`, `Zero`, `Diagonal`, `Row/Column`, `Map`, equality, `ToString()` in the
  literal form `[[1, 2], [3, 4]]` and `ToLatex()`. Collection literals work: `Matrix<Rational> m = [[1, 2], [3, 4]];`,
  `Vector<int> v = [1, 2, 3];`; both deconstruct and enumerate.
* **Field operations are extension members** found from the element type, so callers never name a witness:
  `A.Det`, `A.Determinant()`, `A.Inverse()` / `TryInverse()`, `A.Rank`, `A.Rref()`, `A.Solve(b)`, `A.NullSpace()`. Own
  field types (`Rational`, `Rational<T>`, `GF<P>`, `CyclotomicNumber`, `AlgebraicNumber`, anything implementing `IFieldElement<T>`) use exact Gauss-Jordan
  elimination; integer matrices (`int`, `long`, `BigInteger`) have `Det` by Bareiss and `Rank`, `Inverse()`, `TryInverse()` and
  `Solve(b)` exactly over $\mathbb{Q}$ (the results are `Rational`); `Matrix<Expression>` eliminates symbolically through the `ExpressionField` witness, which simplifies every
  entry and treats an entry as zero when it simplifies to $0$ (so $x - x$ is never a pivot; an entry that is zero only by
  an identity the simplifier does not know counts as non-zero); the expression-node `Matrix` converts to it
  implicitly (`Matrix<Expression> g = m;`) and back explicitly (`(Matrix)g`), so code can move over step by step; `double`, `float`, `Half` use the same code with partial pivoting and a rank tolerance
  $n\varepsilon\max|a_{ij}|$ (an *approximate* field, documented as such); `System.Numerics.Complex` (and on .NET 11 the
  generic `Complex<T>`) is approximate in the same way, pivoting on the largest modulus, and additionally has `LU()` and
  `CharacteristicPolynomial()`; integer types (`int`, `long`, `BigInteger`,
  `Integer`) get `Det` by the fraction-free **Bareiss** algorithm (all intermediate divisions are exact, no rationals appear;
  fixed-width types throw `OverflowException` instead of wrapping, `Integer` cannot overflow).
* **Any other field** (`decimal`, number fields, your own witness) uses the explicit forms that take the
  witness: `A.Determinant<FieldOf<decimal>>()`, `Inverse<TField>()`, `TryInverse<TField>()`, `RankOver<TField>()`,
  `RowReduce<TField>()`, `Solve<TField>(b)`, `NullSpace<TField>()`.
* Modules without a matrix type use the core kernel on plain arrays: `FieldMath.Solve(A, b)` solves a square system
  `T[,]`, `T[]` in any type that is its own field (`FieldMath.Solve<T, TField>` with a witness) and returns null if
  $A$ is singular, `FieldMath.Inverse(A)` inverts (null if singular) and `FieldMath.RowReduce(M)` brings a rectangular
  `T[,]` into reduced row echelon form in place and returns the pivot columns; the Lagrange and multivariable solvers,
  the autoregressive fit, the certified spectra and the quadratic-form classification use them.
* `Solve` returns a `LinearSolution<T>`: `IsUnique`, `IsConsistent`, `Solution` (the unique solution, throws
  otherwise), `Particular` and a `NullSpace` basis for under-determined systems; an inconsistent system has no `Particular`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#GenericMatrixRingAndField)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#GenericLinearSystems)]

### Generic LU, QR, characteristic polynomial and eigenvalues

The same extension-member style gives the factorizations of $m \times n$ matrices over a field:

* `A.LU()` is $PA = LU$ with partial pivoting (`LuFactorization<T>`: `P`, `L` unit lower triangular, `U` in echelon form,
  `Sign` of the permutation). The pivot is the entry of largest magnitude for `double`, `float` and `decimal`, the first non-zero entry in an exact
  field (so the result over $\mathbb{Q}$ and $\mathrm{GF}(p)$ is exact); singular and rectangular matrices work (a column
  without pivot is skipped). Explicit witness: `A.LU<TField>()` (`decimal`: `A.LU<FieldOf<decimal>>()`).
* `A.QR()` over $\mathbb{Q}$ or $\mathrm{GF}(p)$ is the *unnormalised* Gram-Schmidt factorization $A = QR$: the columns of $Q$ are
  pairwise orthogonal ($Q^{\mathsf T}Q$ is diagonal), $R$ is unit upper triangular, no square roots occur, a dependent column gives a zero
  column of $Q$ (also over $\mathrm{GF}(p)$ when the dependent column is reduced to zero exactly; the error below is only for an isotropic pivot). For `double`/`float` it is the orthogonal $m \times m$ matrix $Q$ and upper triangular $R$ by Householder reflections.
* `A.CharacteristicPolynomial()` returns $\det(\lambda I - A)$ as a `Polynomial<T>` (see [Core](core.md)) by the division-free
  Berkowitz algorithm, so it is valid over every ring (`CharacteristicPolynomial<TField>()` takes any ring witness, e.g. `RingOf<int>`);
  over $\mathbb{Q}$ it shares the domain of `Polynomial.Of`, so it mixes with other ℚ polynomials.
* `A.Eigen()` for `Matrix<Rational>` finds the rational roots of the characteristic polynomial (rational root theorem) with
  multiplicities and a basis of $\ker(A - \lambda I)$ for each (`RationalEigenSystem`: `Eigenspaces`, `Values`, `IsFullySplit`,
  `IsDiagonalizable` over $\mathbb{Q}$, `Remainder` = the factor without rational roots). The irrational and complex eigenvalues,
  the roots of `Remainder`, come from `NonRationalEigenvalues()` as `EigenvalueInfo` values, the same as from the symbolic
  [`Matrix.Eigen()`](#eigenvalues-and-eigenvectors): for quadratic factors exact radicals $a + b\sqrt d$ (also non-real) with
  `ExactEigenvectors`, so $Av = \lambda v$ holds exactly; for an irreducible factor of degree $\ge 3$ (except quartics that split
  over some $\mathbb{Q}(\sqrt d, i)$) an approximation with `ErrorBound`, the `MinimalPolynomial` and eigenvectors exact over
  $\mathbb{Q}(\theta)$ in `FieldEigenvectors` (cubics also in closed form). `IsDiagonalizableOverComplex()` takes all
  eigenvalues into account.
* `A.SymmetricEigen()` for `double`/`float` returns the ascending eigenvalues and orthonormal eigenvectors of a symmetric matrix by
  cyclic Jacobi rotations (`ArgumentException` for a non-symmetric matrix).
* `A.Eigen()` for `double`, `float` and `Complex` returns the eigenvalues and eigenvectors of any square matrix
  (`NumericalEigenSystem`: `Values`, `Vectors` as columns, `SpectralRadius`). The matrix is reduced to Hessenberg form by Householder
  reflections; then QR steps $H - \sigma I = QR$, $H \mapsto RQ + \sigma I$ with the shift $\sigma$ of Wilkinson make it triangular.
  `A.Schur()` returns the result of this iteration, $A = QTQ^{*}$ with $Q$ unitary and $T$ upper triangular.
* `A.Ldlt()` (rational, `double`, `float`) factors a symmetric matrix as $PAP^{\mathsf T} = LDL^{\mathsf T}$ with $L$ unit lower triangular and $D$
  diagonal, with no square roots, hence exact over $\mathbb{Q}$. $P$ is the identity if no zero pivot occurs over $\mathbb{Q}$, and for positive definite
  matrices over `double`; otherwise rows and columns are exchanged together. If that does not give a pivot, as for
  $\begin{pmatrix}0&1\\1&0\end{pmatrix}$, $D$ gets a $2 \times 2$ block (`OffDiagonal`). `Inertia` counts the positive, negative and zero eigenvalues without
  computing them, because $A$ and $D$ have the same signs (Sylvester). `IsPositiveDefinite` tests $d_i > 0$ (also `A.IsPositiveDefinite` for
  rational matrices). For `Matrix<Rational>`, `A.Cholesky()` returns the exact $L$ with $A = LL^{\mathsf T}$ as a symbolic `Matrix`, with
  $l_{ij} = (L_1)_{ij}\sqrt{d_j}$ from $A = L_1 D L_1^{\mathsf T}$ (`InvalidOperationException` when not positive definite). `A.Cholesky()` for the IEEE 754 types `double`, `float` and `Half` returns $L$ with $A = LL^{\mathsf T}$ and throws `ArgumentException` (not symmetric)
  or `InvalidOperationException` (not positive definite).
* `A.SVD()` for `double`/`float` is the thin decomposition $A = U\Sigma V^{\mathsf T}$ by one-sided Jacobi rotations (descending
  singular values; columns of $U$ for zero singular values are completed orthonormally); `SvdResult` offers `Rank(tolerance)`
  (default $\max(m,n)\,\varepsilon\,\sigma_1$), `ConditionNumber` and `Sigma`; `A.SingularValues()` and `A.ConditionNumber()` are shortcuts.
  For `Matrix<Rational>`, `A.SquaredSingularValues()` is the exact rational eigen-system of $A^{\mathsf T}A$ (the $\sigma_i^2$, no square roots).
  `A.SVD()` is the exact decomposition with square $U$ and $V$ as expressions, where the square roots of rationals and of
  elements of $\mathbb{Q}(\sqrt d)$ stay exact; it is `null` if the eigenvalues have no exact closed form.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#ExactRationalSvd)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#GenericDecompositions)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#GenericCholeskySvd)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GenericAlgebraExamples.cs#NonRationalEigenvalues)]

**Relationship to the symbolic `Matrix`.** The two are separate types and stay so: `Matrix` is an `Expression` node
(entries are formulas with free variables, steps, LaTeX, eigen-systems, the whole exact toolbox of this page), whereas
`Matrix<T>` is a value type for numbers where the entry type is the point (exactness class, speed, characteristic). `Matrix<Expression>` exists too (elimination through `ExpressionField`, which simplifies), but it is not an expression
node, so formulas keep `Matrix`. Both compare structurally (same shape, equal entries; likewise `Vector`). Convert with
`Matrix<Expression> g = m;` / `(Matrix)g`, `Matrix<Rational>.ToSymbolic()` and `Matrix.ToRationalMatrix()` (constant
entries only). `Matrix<Expression>` has every member of `Matrix` that does not belong to the expression tree: `IsDiagonal`/`IsIdentity`/`IsSymmetric`, `GetSubmatrix`, `Parse`, `Eigen`, `LUDecomposition`, `QR`, `Cholesky`, `SingularValueDecomposition`, `PseudoInverse`, `ConditionNumber`, and `Vector.ToGeneric()` / `Vector<Expression>.ToNode()`. `Matrix` is a thin wrapper around a `Matrix<Expression>`: its arithmetic, determinant, inverse, trace, `GetSubmatrix`, parsing, formatting and `Async` variants all delegate to the generic implementation, and the result records (`LUDecomposition`, `QRDecomposition`, `SVDecomposition`, `EigenDecomposition`, `RowEchelon`, ...) keep the `Matrix` property type for API stability. The
Lie-theory classes of [AlgebraicStructures](algebraic-structures.md) work on `Matrix<Rational>` directly (build entry by entry with `Matrix<T>.FromFunction(rows, columns, (i, j) => ...)`).

**Exponential and logarithm of a rational matrix.** <xref:AxiomSharp.AlgebraicStructures.MatrixSeries> in the
[AlgebraicStructures](algebraic-structures.md) module computes $e^A$ and the principal $\log A$ of a `Matrix<Rational>`
without eigenvalues: `MatrixSeries.Exp(a, context)` and `MatrixSeries.Log(a, context)` return the matrix with a proven
entrywise error bound below $10^{-d}$, $d$ = `context.Digits` (exact for nilpotent resp. unipotent arguments):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AlgebraicStructuresTensorExamples.cs#MatrixSeriesDigits)]

The same class has `Sin`, `Cos`, `Sinh`, `Cosh`, the principal `Sqrt` and `Pow(a, p/q)` with the same kind of bound, see
[matrix functions](algebraic-structures.md#lie-theory).

**Performance** (BenchmarkDotNet, net10.0, `--inProcess`, short job, random integer entries, $n \times n$; generic
versus the Expression matrix with the same entries; `benchmarks/AxiomSharp.Benchmarks/MatrixBenchmarks.cs`):

| Operation | n = 4 | n = 8 | n = 16 |
|---|---|---|---|
| product, `Matrix<double>` | 0.15 µs | 1.0 µs | 4.2 µs |
| determinant, Expression `Matrix` (cofactor/Berkowitz) | 4.8 µs | 452 µs | 5.2 s |
| determinant, `Matrix<Rational>` (Gauss) | 3.2 µs | 12.6 µs | 309 µs |
| determinant, `Matrix<double>` (pivoting) | 0.10 µs | 0.25 µs | 1.9 µs |
| determinant, `Matrix<Integer>` (Bareiss) | 0.15 µs | 1.4 µs | 44 µs |

The exact determinant is orders of magnitude faster than the symbolic one from $n = 8$ on, and `double` is another factor
of 30 to 100 faster. The machine was shared, so figures vary by several tens of percent; net11.0 was not measured yet.
The `Matrix<Rational>` row predates the elimination in integers described below.

**Exact product.** The product of two `Matrix<Rational>` writes every row of $A$ and every column of $B$ over one denominator,
accumulates the integer dot product and reduces once per entry: in `Int128` if all scaled entries and denominators fit into
62 bits, otherwise in `BigInteger`. The whole product is computed term by term only if the common denominator of some row or
column has more than $256 + 32w$ bits, $w$ the bits of the largest numerator or denominator in it ($256 + 2w$ if more than
half of the entries of $A$ or of $B$ are zero, where an entry of the product has too few terms to repay the scaling).

For large entries and dimensions the integer product $C = AB$ is computed by residues. Every entry satisfies
$|c_{ij}| \le k \max|a| \max|b|$ ($k$ the inner dimension), so primes $p_1, \dots, p_s$ with $p_1 \cdots p_s$ above twice
this bound determine it: the factors are reduced modulo each $p_t = 2^{61} - c_t$, the $s$ products run in machine words, and
the Chinese remainder theorem recovers $c_{ij}$ as the representative of smallest absolute value. This is used if the
smallest of the three dimensions is at least 16 and $s$ is at most twice that dimension (and neither factor is mostly zero).

Median times for $16 \times 16$ on a heavily loaded machine, this method against the term-by-term loop: integer entries from
$-9$ to $9$ 85 µs against 380 µs, fractions with denominators up to 12 90 µs against 1.9 ms. With large entries (fractions
over one shared denominator of the same size as the numerators):

| Entries | n = 16, 100 bits | n = 16, 300 bits | n = 64, 100 bits | n = 64, 300 bits |
|---|---|---|---|---|
| integers, term by term | 1.9 ms | 1.2 ms | 77 ms | 135 ms |
| integers, this method | 1.4 ms | 0.6 ms | 10 ms | 55 ms |
| fractions, term by term | 20 ms | 41 ms | 1.7 s | 4.2 s |
| fractions, this method | 1.8 ms | 1.6 ms | 16 ms | 113 ms |

The load makes single figures uncertain by a factor of two and more. The product of the Expression `Matrix` is not
comparable: it builds the unevaluated entries $\sum_t a_{it} b_{tj}$ and does no arithmetic until they are simplified or
evaluated. Matrix powers use this product.

**Exact elimination.** Determinant, rank, inverse, linear solves and the reduced row echelon form of rational matrices are
computed in integers. Row $i$ is multiplied once by the least common denominator $L_i$ of its entries, and the forward
elimination is fraction-free: with the pivot $p$ in row $r$, column $c$, and the previous pivot $p'$,

$$a_{ik} \leftarrow \frac{p\,a_{ik} - a_{ic}\,a_{rk}}{p'}$$

divides exactly, because every intermediate entry is a minor of the scaled matrix. The determinant is the signed last pivot
over $\prod_i L_i$; solutions and inverses follow by back substitution in the integers $d\,x$, $d$ the last pivot. The results
are the same rationals as before. Elimination stays in rationals if more than half of the entries are zero, if the common
denominator of a row is far larger than its entries, for matrices of expressions, and while steps are recorded.

Median times on a heavily loaded machine (Release, net10.0, random integer entries), rational elimination against
elimination in integers:

| Operation | n = 16, 100 bits | n = 16, 300 bits | n = 32, 100 bits | n = 32, 300 bits |
|---|---|---|---|---|
| determinant | 11 ms / 2.0 ms | 51 ms / 11 ms | 250 ms / 56 ms | 1.3 s / 0.29 s |
| linear solve | 30 ms / 3.2 ms | 157 ms / 19 ms | 1.1 s / 94 ms | 4.9 s / 0.43 s |
| inverse | 79 ms / 10 ms | 381 ms / 54 ms | 1.8 s / 0.23 s | 15 s / 1.5 s |

With entries from $-9$ to $9$ and $n = 16$ the determinant takes 0.05 ms instead of 0.13 ms and the inverse 0.29 ms instead
of 1.3 ms.

Large matrices go further by residues. The determinant of the scaled matrix is computed modulo enough primes
$p = 2^{61} - c$ for the Hadamard bound $\lvert\det A\rvert \le \prod_i \lVert a_i\rVert$ (rows or columns, whichever is
smaller), each by elimination in machine words, and recovered by the Chinese remainder theorem. The rank needs even less:
if a matrix has the largest possible rank modulo one prime, it has that rank over $\mathbb{Q}$; otherwise it is computed
exactly. This applies from dimension 12 and three primes on; singular matrices are left to the elimination in integers.

| Operation | n = 16, 100 bits | n = 16, 300 bits | n = 32, 100 bits | n = 32, 300 bits | n = 64, 300 bits |
|---|---|---|---|---|---|
| determinant, fraction-free / residues | 3.4 ms / 1.1 ms | 16 ms / 3.1 ms | 79 ms / 6.9 ms | 0.44 s / 23 ms | 17 s / 0.32 s |
| full rank, fraction-free / one prime | | | | | 14 s / 8.5 ms |

The determinants of `Matrix<BigInteger>` and `Matrix<Integer>` use the residues in the same way.

Linear solves and inverses of large non-singular matrices use them too. Every prime eliminates $(A \mid B)$ to reduced
form, which gives $\det A$ and $Y = (\det A)\,A^{-1} B$; by Cramer's rule $Y$ is an integer matrix whose entries are
determinants with one column taken from $B$, so the same bound plus the size of $B$ applies, and $X = Y / \det A$.

| Operation | n = 16, 100 bits | n = 16, 300 bits | n = 32, 100 bits | n = 32, 300 bits | n = 64, 300 bits |
|---|---|---|---|---|---|
| solve, fraction-free / residues | 3.5 ms / 1.2 ms | 36 ms / 9.4 ms | 68 ms / 7.7 ms | 0.85 s / 51 ms | 24 s / 0.8 s |
| inverse, fraction-free / residues | 21 ms / 5.3 ms | 102 ms / 24 ms | 0.30 s / 55 ms | 3.8 s / 0.88 s | 92 s / 11 s |

(Measured on a heavily loaded machine; the ratios are the point.)

## Exact vs. approximate

Rational computations are exact, and so is arithmetic in the fields $\mathbb{Q}(\sqrt d, i)$ used for eigenvalues,
eigenvectors, Jordan chains and the matrix exponential; the pseudo-inverse of a rational matrix is rational. Eigenvalues
of irreducible factors of the characteristic polynomial that have no roots in such a field are represented exactly as the
generator $\theta$ of $\mathbb{Q}[x]/(f)$ (with exact eigenvectors over that field and, for cubics, a closed form); their
numerical value is an approximation with a guaranteed error bound (`EigenvalueInfo.ErrorBound`). Roots (`Magnitude`, QR, Cholesky, SVD) and inverse trigonometric functions stay symbolic
expressions, which `Evaluate` turns into a `Rational` that is exact when the value is rational and accurate to
`EvaluationContext.Digits` decimals otherwise. Zero tests never compare expression trees structurally: they evaluate,
or for unbound symbols compare the coefficients of a polynomial and test any other expression at several sample points, so `x + 0` equals `x` and $2x - 2x$ is zero.

## Limitations and known issues

* **Generic `Matrix<T>`:** field operations need a field witness: for `decimal` and number fields call the
  `...<TField>` forms (`Determinant<FieldOf<decimal>>()`, `RankOver<TField>()`, ...); a negative `Pow` needs `Pow<TField>(n)` for
  $\mathrm{GF}(p)$ and number fields; fixed-width
  integer determinants throw `OverflowException` (use `Integer`); for `double` the rank is decided with the tolerance
  $n\varepsilon\max|a_{ij}|$, so a matrix that differs from a singular one by one machine epsilon counts as singular
  (`ApproximateRankUsesTheDocumentedTolerance`). Of the matrix
  functions, the closed forms of `MatrixFunctions` take the symbolic `Matrix` or `Matrix<Expression>` with rational
  entries; for a `Matrix<Rational>` there are $e^A$, the principal $\log A$, $\sin$, $\cos$, $\sinh$, $\cosh$, the principal square
  root and rational powers, to a chosen number of digits, in [AlgebraicStructures](algebraic-structures.md)
  (`MatrixSeries`; the square root and fractional powers need an invertible matrix, large norms or sizes are slow; a $9 \times 9$ logarithm or third root with small integer entries takes about a second);
  there are none for other element types;
  the product is the $O(n^3)$ scheme (SIMD only for `double`, `float`, `int`, `long`).

* **Generic decompositions:** the exact `QR` is unnormalised and throws `InvalidOperationException` when a non-zero orthogonalised column has
  $q \cdot q = 0$ (`ExactQrNeedsAnOrderedField`, over $\mathrm{GF}(p)$, e.g. the column $(1, 2)^{\mathsf T}$ over $\mathrm{GF}(5)$; dependent columns are fine); `Matrix<Rational>.Eigen()` lists only rational eigenvalues in
  `Eigenspaces` (the others come from `NonRationalEigenvalues()`, approximate for irreducible factors of degree $\ge 3$ except
  quartics that split over some $\mathbb{Q}(\sqrt d, i)$, with eigenvectors exact over $\mathbb{Q}(\theta)$ only if the factor is
  proven irreducible); the numerical `Eigen()` has no error bound, and a multiple eigenvalue with a single eigenvector is accurate to about half
  of the digits only, as for every algorithm in `double`; `SVD()` of a
  `Matrix<Rational>` returns `null` if some eigenvalue of $A^{\mathsf T}A$ has no exact closed form (only
  `SquaredSingularValues`, whose irrational eigenvalues stay in `Remainder`, is left then); the thin SVD by rotations and
  `ConditionNumber()` exist only for
  the IEEE 754 types `double`, `float` and `Half` (`decimal` is not IEEE 754).

* `OrthogonalQR` takes rational matrices only; `Polar` needs at least as many rows as columns and throws
  `NotSupportedException` where the eigenvalues of $A^{\mathsf T}A$ have no exact closed form (except invertible $2\times 2$ matrices).
  With letters only $2\times 2$ polynomial matrices with a determinant that is not identically zero are supported.

* **Literals and conversions:** `Matrix`/`Vector` collection expressions need element type `Expression` (so `int`,
  `Rational`, `Expression`; no `double`), `A.Rank` returns an `Expression` constant (use
  `A.ComputeRank()` for the `int`), and there is no backslash operator (`A.Solve(b)` instead). Tuple conversions to `Vector` cover dimensions 2 to 7 (use a collection expression beyond that).

* **Symbolic eigenvalues** of $4\times 4$ and larger matrices (`SymbolicEigenvalues`) are found only for the structured matrices listed
  under [Eigenvalues and eigenvectors](#eigenvalues-and-eigenvectors), where the matrix is block-triangular
  or the characteristic polynomial splits into linear factors that are rational in the parameters, a factor that is rational after a shift
  $\lambda = s + \mu$, quadratic factors and irreducible cubic factors (the real trigonometric form $t/3 + 2\sqrt{-p/3}\cos(\tfrac13\arccos(\dots) - 2\pi k/3)$ for a real symmetric block, where all roots are real, or where the discriminant is a constant $\le 0$; otherwise Cardano's form, valid only where its discriminant is nonnegative, with a complex pair written with `i`). A symbolic quartic factor is solved by square roots if it is biquadratic (after the shift to the mean), palindromic, splits into two quadratics over the parameters with a resolvent-cubic root $A = \alpha^2$ built from the factors of the linear coefficient, or is palindromic up to a scale after a shift ($\lambda = s+\mu$, $w = \mu + k/\mu$, where $s$ is $0$, the mean, $\pm1$, $\pm2$ or plus or minus a parameter and $k$ has no denominator); every other quartic is solved in Ferrari's form via the resolvent cubic (nested radicals; the root choice is verified numerically at sample values, the formula is an algebraic identity but its radicals follow the branch of the Cardano form, so evaluate with complex arithmetic, keeping real numbers exactly real under integer powers), unless the numeric check fails; then it is returned unsolved as `Remainder`. Where $p, q, r$ are long (more than 60 characters together) the nested radicals are **not simplified**, so these roots and their eigenvectors are very large expressions (tens of thousands of characters for a companion matrix with four letters). Degree $\ge 5$ has no formula in radicals. `Eigenvalues` (with
  eigenvectors) works for symbolic $n \ge 4$ only when the spectrum is complete. An eigenvalue from a cubic or quartic factor, or from a factor found by the shift $\lambda = s + \mu$ to rational coefficients, gets its eigenvector modulo that factor $g$; a cofactor row or a pivot is used only if it is coprime to $g$ over $\mathbb{Q}$ at several sample values of the parameters (so no vector vanishes at a root, even if $g$ is reducible). A column that has nonzero entries but no coprime one (a reducible $g$ whose roots behave differently), or an unlucky sample, gives a `NotSupportedException`, never a zero vector (for a multiple eigenvalue of a $2\times 2$ or $3\times 3$ matrix it instead gives `IsComplete` false and no `Eigenspaces`). Multiplicities, chains and blocks of a parametric matrix are those for generic parameter values; `Conditions` are sufficient, not necessary.
* A factor of the characteristic polynomial that could not be proven irreducible (`FactorPower<Polynomial<Rational>>.IsIrreducible == false`,
  only for very large coefficients) gets a single eigenvector by inverse iteration, and `Jordan` rejects it when it is multiple.

Design notes. A root of an irreducible factor of degree $\ge 4$ that does not split over a field $\mathbb{Q}(\sqrt d, i)$ (for example
$\lambda^4 - 2$ or $\lambda^5 - \lambda - 1$) is represented exactly as $\theta \in \mathbb{Q}[x]/(f)$ with exact `FieldEigenvectors`; `Value`,
`Eigenvectors`, Jordan chains and spectral coefficients are its rounded images (degree $\ge 5$ has no solution by radicals in
general, and the quartic formula is not used). A nested root $\sqrt{a + b\sqrt d}$ of the SVD without rational $u, v$ (for example
$\sqrt{2 + \sqrt 2} = 2\cos\frac\pi8$) is kept nested and evaluates to any accuracy; SVD needs rational matrices; pseudo-inverse and least squares need rational
entries or, with letters, full rank. `Matrix.Evaluate` returns the trace (square) or the sum of all entries and `Vector.Evaluate` the magnitude,
since the `Expression` contract needs a scalar, and `Accept` returns `default` (there is no visitor method for matrices). The 3D
predicates need all variables bound (through the `EvaluationContext`) or identically zero; they never use a tolerance.

The following sample shows the formerly broken operations (3D parallelism, rank, plane intersection, reflection,
Hadamard product):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#ExactPredicates)]

## Typesetting

`Matrix` and `Vector` print themselves as LaTeX (`pmatrix`), Typst (`mat(...)`) and MathML (`<mtable>` inside parentheses) with
`ToLatex()`, `ToTypst()` and `ToMathMl()`; each entry is formatted like any expression, and a vector is a one-column matrix.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LinearAlgebraExamples.cs#MatrixTypesetting)]

## See also

* API reference: <xref:AxiomSharp.LinearAlgebra.Matrix>, <xref:AxiomSharp.LinearAlgebra.Vector>,
  <xref:AxiomSharp.LinearAlgebra.MatrixOperations>, <xref:AxiomSharp.LinearAlgebra.Decompositions>,
  <xref:AxiomSharp.LinearAlgebra.Spectral>, <xref:AxiomSharp.LinearAlgebra.MatrixFunctions>, <xref:AxiomSharp.LinearAlgebra.LinearSystems>,
  <xref:AxiomSharp.LinearAlgebra.VectorGeometry>, <xref:AxiomSharp.LinearAlgebra.Matrix`1>, <xref:AxiomSharp.LinearAlgebra.Vector`1>
* [Geometry](geometry.md) for `Vector3D`, `Line3D`, `Plane3D` and coordinate transformations
* [FunctionalAnalysis](functional-analysis.md) for norms and operators on $\mathbb{R}^n$
* [Core](core.md) for `Expression`, `Rational`, `AlgebraicNumber` and the polynomial factorisation used for eigenvalues
