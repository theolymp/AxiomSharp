# Topology

`AxiomSharp.Topology` covers five parts of topology and geometry of spaces: **finite topological spaces**, **finite
metric spaces**, **simplicial homology** and cohomology, **triangulated manifolds** (manifold checks, orientability, classification of
surfaces, fundamental group) and **Riemannian metrics** (symbolic curvature, chart transitions, geodesics).

```csharp
using AxiomSharp.Topology;
```

## Finite topological spaces

A topology on a set $X$ is a family $\tau$ of subsets (the *open* sets) with $\emptyset, X\in\tau$ that is closed under
unions and finite intersections. `FiniteTopology<T>` stores every subset as a bit mask of one 64-bit word, so $X$ has at most
62 points, and checks the axioms in the constructor. `Discrete(X)` lists all $2^n$ subsets and therefore accepts at most 20 points. Built from a *subbasis* with `Generate`, $\tau$ consists of all unions of finite intersections of subbasis sets.

For $A\subseteq X$:

$$
A^\circ = \bigcup\{U\in\tau : U\subseteq A\},\qquad \overline A = X\setminus (X\setminus A)^\circ,\qquad \partial A = \overline A\setminus A^\circ .
$$

Further notions: a space is *connected* if its only clopen sets are $\emptyset$ and $X$ (the component of $x$ is the smallest clopen set
containing $x$); *$T_0$*: two distinct points are separated by an open set containing exactly one of them; *$T_1$*: each of two distinct
points has an open set missing the other; *$T_2$* (Hausdorff): they have disjoint open neighbourhoods. A map $f$ is *continuous* iff
$f^{-1}(V)$ is open for every open $V$; a *homeomorphism* is a continuous bijection with continuous inverse.
`Subspace(S)` has the open sets $U\cap S$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#Sierpinski)]

## Finite metric spaces

A metric $d:X\times X\to\mathbb{Q}$ satisfies, for all $x,y,z$,

$$
d(x,y)\ge 0,\qquad d(x,y)=0\iff x=y,\qquad d(x,y)=d(y,x),\qquad d(x,z)\le d(x,y)+d(y,z).
$$

`FiniteMetricSpace<T>.Violations()` lists every failing instance exactly (rational arithmetic, no tolerances); `IsMetric()` is
`Violations().Count == 0`. `OpenBall(c, r)` $=\{x : d(c,x)<r\}$ and `ClosedBall` are provided, and `Topology()` generates the
induced topology from all open balls. Every finite metric space induces the discrete topology (a ball of radius smaller than the
minimal distance is a single point). Ready-made metrics: `Metrics.Manhattan`, `Metrics.Chebyshev` on points of $\mathbb{Q}^2$,
`Metrics.Hamming` on strings and `FiniteMetricSpace<T>.Discrete`. The Euclidean distance is not offered because
$\sqrt{\cdot}$ is generally irrational.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#MetricAxioms)]

## Simplicial homology

A *simplicial complex* $K$ is a set of simplices (vertex sets) closed under taking faces; $f_k$ is the number of $k$-simplices.
The *Euler characteristic* is $\chi = \sum_k(-1)^k f_k$. With vertices ordered, the boundary operator is

$$
\partial_k[v_0,\ldots,v_k] = \sum_{i=0}^{k}(-1)^i\,[v_0,\ldots,\widehat{v_i},\ldots,v_k],\qquad \partial_{k-1}\partial_k = 0 ,
$$

and the homology groups are $H_k = \ker\partial_k/\operatorname{im}\partial_{k+1}$. Over a field their dimensions, the
*Betti numbers*, follow from ranks:

$$
\beta_k = f_k - \operatorname{rank}\partial_k - \operatorname{rank}\partial_{k+1},\qquad \chi=\sum_k(-1)^k\beta_k .
$$

`BettiNumbers()` computes the ranks over $\mathbb{Q}$ with exact fractions; `BettiNumbers(p)` works over $\mathbb{Z}/p$ for a prime $p$.
The two differ exactly when the integral homology has $p$-torsion. Factories: `Simplex(n)` (contractible),
`Sphere(n)` (boundary of the $(n+1)$-simplex), `Torus()` (7 vertices, 14 triangles), `ProjectivePlane()` (6 vertices, 10 triangles),
and `FromFacets`.

| Space | $f$-vector | $\chi$ | $\beta$ over $\mathbb{Q}$ | $\beta$ over $\mathbb{Z}/2$ |
|---|---|---|---|---|
| $S^1$ | $(3,3)$ | $0$ | $(1,1)$ | $(1,1)$ |
| $S^2$ | $(4,6,4)$ | $2$ | $(1,0,1)$ | $(1,0,1)$ |
| torus | $(7,21,14)$ | $0$ | $(1,2,1)$ | $(1,2,1)$ |
| $\mathbb{RP}^2$ | $(6,15,10)$ | $1$ | $(1,0,0)$ | $(1,1,1)$ |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#TorusHomology)]

### Integral homology and torsion

Over $\mathbb{Z}$ the homology groups are finitely generated abelian groups,
$H_k(K;\mathbb{Z}) \cong \mathbb{Z}^{\beta_k} \oplus \mathbb{Z}/d_1 \oplus \dots \oplus \mathbb{Z}/d_r$. They follow from the **Smith normal
form** of the boundary matrices: there are unimodular integer matrices $U, V$ with

$$
U\,\partial_{k+1}\,V = \operatorname{diag}(d_1, \ldots, d_s, 0, \ldots, 0), \qquad d_1 \mid d_2 \mid \dots \mid d_s ,\quad d_i > 0 ,
$$

so $\operatorname{im}\partial_{k+1} \cong d_1\mathbb{Z} \oplus \dots \oplus d_s\mathbb{Z}$ inside the free group $\ker\partial_k$. The invariant factors
$d_i > 1$ are the torsion coefficients of $H_k$, and $s = \operatorname{rank}\partial_{k+1}$. The product $d_1\cdots d_j$ is the gcd of
all $j\times j$ minors. `InvariantFactors` computes them by integer row and column operations (an entry of least absolute value
becomes the pivot, its row and column are cleared by division with remainder, and a pivot that does not divide the rest of the
block is replaced by a smaller remainder); `IntegerHomology()` returns one `HomologyGroup` (free rank and torsion) per
dimension. The universal coefficient theorem explains the table above: $\beta_k(\mathbb{Z}/p)$ exceeds $\beta_k(\mathbb{Q})$ by the
number of torsion coefficients divisible by $p$ in $H_k$ and $H_{k-1}$. Examples: $\mathbb{RP}^2$ has $H_1 = \mathbb{Z}/2$, the Klein
bottle $H_1 = \mathbb{Z} \oplus \mathbb{Z}/2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#IntegerHomology)]

### Cohomology

By the universal coefficient theorem the integral cohomology is determined by the homology,

$$
H^k(K;\mathbb{Z}) \cong \operatorname{Hom}(H_k, \mathbb{Z}) \oplus \operatorname{Ext}(H_{k-1}, \mathbb{Z}) \cong \mathbb{Z}^{\beta_k} \oplus T_{k-1},
$$

with $T_{k-1}$ the torsion of $H_{k-1}$: the torsion moves up one degree. `IntegerCohomology()` returns these groups; for
$\mathbb{RP}^2$ they are $\mathbb{Z}, 0, \mathbb{Z}/2$.

**Cup product.** Over a field $F$ ($\mathbb{Q}$, or $\mathbb{Z}/p$ with `modulus: p`) `CohomologyBasis(k)` returns representative
cocycles of a basis of $H^k(K;F) = \ker\delta^k/\operatorname{im}\delta^{k-1}$, where $(\delta\varphi)(\sigma) = \varphi(\partial\sigma)$
($\delta^k = \partial_{k+1}^{T}$): a basis of the coboundaries is extended to one of the cocycles. With sorted vertices the cup
product of cochains is front face times back face,

$$
(\varphi \smile \psi)[v_0, \dots, v_{k+l}] = \varphi[v_0, \dots, v_k]\;\psi[v_k, \dots, v_{k+l}],
\qquad \delta(\varphi\smile\psi) = \delta\varphi\smile\psi + (-1)^k\,\varphi\smile\delta\psi,
$$

so it maps cocycles to cocycles and coboundaries to coboundaries and is well defined on cohomology (`CupProduct` for cochains).
`CupProductTable(k, l)` expresses $e_i \smile f_j$ in the basis of $H^{k+l}$ (coordinates modulo coboundaries); the ring is graded
commutative, $a\smile b = (-1)^{kl}\,b\smile a$, with the constant cochain $1$ as unit. It distinguishes spaces with equal homology:
the torus and $S^1 \vee S^1 \vee S^2$ both have Betti numbers $(1, 2, 1)$, but only on the torus is
$H^1\times H^1\to H^2$ nondegenerate (Poincaré duality); over $\mathbb{Z}/2$, $\mathbb{RP}^2$ has $a\smile a \ne 0$, and the Klein
bottle's form is not alternating while the torus's is.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#CupProduct)]

### Čech cohomology of a cover

The nerve of a cover $U_0, \dots, U_{n-1}$ has the vertex $i$ for $U_i$ and a simplex for every set of members with a common
point; the Čech cohomology of the cover is the cohomology of this complex. `SimplicialComplex.Nerve` builds it from any
family of finite sets. It computes the cohomology of the space only if the cover is good, which is a property of the space
and not of the point sets, so `Nerve` cannot check it.

For a cover of a complex $K$ by subcomplexes `K.CechNerve(cover)` proves it: the members cover $K$ and every non-empty
intersection has the integral homology of a point. By Leray's theorem $H^*(K;\mathbb{Z})$ is then the cohomology of the
nerve, so `IntegerCohomology`, `BettiNumbers` and `CupProductTable` of the result answer for $K$. Otherwise an
`ArgumentException` names the reason. A vertex may lie in at most $16$ members.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#CechNerve)]

### Cubical homology

Pixel and voxel images are unions of unit squares and cubes; <xref:AxiomSharp.Topology.CubicalComplex> takes them as they are, without a triangulation.
An elementary cube is a product of points $[a, a]$ and unit intervals $[a, a+1]$; its boundary is
$\partial Q = \sum_{j=1}^{k} (-1)^{j-1}\left(Q_j^{+} - Q_j^{-}\right)$, where $Q_j^{\pm}$ replaces the $j$-th interval by its upper or lower end.
Faces of codimension 2 cancel in pairs, so $\partial\partial = 0$, and the homology follows from the Smith normal forms as above.
`FromImage` builds the complex from a `bool[,]` or `bool[,,]`, `FromCubes` from intervals; missing faces are added.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#CubicalHomology)]

## Triangulated manifolds

The *link* of a simplex $\sigma$ is $\operatorname{lk}\sigma = \{\tau \in K : \tau\cap\sigma = \emptyset,\ \tau\cup\sigma\in K\}$
(`Link`). A pure $n$-dimensional complex is

* a **pseudomanifold** (`IsPseudomanifold`) if every $(n-1)$-simplex lies in one or two $n$-simplices and any two $n$-simplices are
  connected through $(n-1)$-faces; the $(n-1)$-simplices in only one $n$-simplex generate the *boundary* $\partial K$ (`BoundaryComplex`);
* a **combinatorial manifold** (`IsCombinatorialManifold`) if the link of every vertex is a triangulated $(n-1)$-sphere
  (interior vertex) or $(n-1)$-ball (boundary vertex). For link dimension $d \le 2$ spheres and balls are recognised exactly: a
  $d$-sphere is a connected closed combinatorial $d$-manifold with the homology of $S^d$, a $d$-ball one with trivial reduced homology
  whose boundary is a $(d-1)$-sphere (for curves and surfaces the classification makes this decisive). From $n = 4$ on the
  links have dimension at least $3$ and the answer needs a certificate. A *bistellar move* replaces $A * \partial B$ by
  $\partial A * B$ for a face $A$ and a missing face $B$ and does not change the PL type, so a link that such moves turn into
  the boundary of a simplex is a PL sphere (a link with boundary is coned off first). `false` is returned if a link is not a
  pseudomanifold with the homology of a sphere or ball, `true` if the moves succeed on every link, and otherwise
  `NotSupportedException`: the search is a heuristic with a fixed random sequence and a bounded number of moves, the
  3-sphere recognition by normal-surface theory is not implemented, and for links of dimension $d \ge 5$ recognising $S^d$
  is algorithmically undecidable.

  [!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#FourManifold)]
* a **homology manifold** (`IsHomologyManifold`, any $n$) if the link of every $k$-simplex has the integral homology of $S^{n-k-1}$
  or of a point.

**Orientability.** With sorted vertices, the $n$-simplex $F$ induces on the face that omits the vertex at position $i$ the sign
$(-1)^i$. An orientation chooses $s(F) = \pm1$ for every $n$-simplex so that two $n$-simplices with a common face $\rho$ induce
opposite orientations on it, $s(F_1)\,\varepsilon_{F_1}(\rho) = -s(F_2)\,\varepsilon_{F_2}(\rho)$. `IsOrientable()` propagates the signs
through the shared faces (breadth-first search); a contradiction proves non-orientability. For a closed connected pseudomanifold
this agrees with $H_n(K;\mathbb{Z}) \cong \mathbb{Z}$.

**Classification of surfaces.** A compact connected surface is a sphere with $g$ handles (orientable) or with $k$ crosscaps
(non-orientable) from which $b$ open disks are removed, and

$$
\chi = 2 - 2g - b \quad\text{(orientable)}, \qquad \chi = 2 - k - b \quad\text{(non-orientable)} .
$$

`ClassifySurface()` checks the manifold condition, counts the boundary circles $b = \beta_0(\partial K)$ and returns the type
(`SurfaceClassification` with `Name`: sphere, torus, projective plane, Klein bottle, disk, annulus, Moebius strip, ...). The factory
`KleinBottle()` gives a 9-vertex triangulation.

**Fundamental group.** For a connected complex, choose a spanning tree $T$ of the 1-skeleton. The *edge-path group* has one
generator $g_{ab}$ per edge $[a,b]$ ($a<b$), the relations $g_{ab} = 1$ for tree edges and $g_{ab}\,g_{bc}\,g_{ac}^{-1} = 1$ for every
triangle $[a,b,c]$; it is isomorphic to $\pi_1(K)$ (higher simplices do not matter). `FundamentalGroup()` builds this presentation
and shortens it by *Tietze moves*: free and cyclic reduction, and elimination of a generator $g$ that occurs exactly once in a
relator $u\,g^{\pm1}w$ by substituting $g = (wu)^{\mp1}$ everywhere. The abelianisation $G/[G,G]$ is the cokernel of the exponent-sum
matrix and equals $H_1(K;\mathbb{Z})$ (`GroupPresentation.Abelianization()`). Results: $S^2$ and balls give the trivial group, a
circle $\langle g \mid\ \rangle \cong \mathbb{Z}$, $\mathbb{RP}^2$ one generator with a relator of exponent sum $\pm2$, the torus
two generators with one commutator relator. The presentation is not reduced to a normal form, and `FundamentalGroup` does not try
to recognise the group: whether two finite presentations define isomorphic groups, and even whether a presentation defines the
trivial group, is undecidable in general (Adian–Rabin). Only the abelianisation is canonical.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#Surfaces)]

## Riemannian geometry

The coordinates are variable objects, `new RiemannianMetric([r, theta], g)`, `metric.ChangeCoordinates([u, v], ...)` and
`metric.GeodesicAcceleration([dr, dtheta])`, and every result contains these objects (names as strings only for input read at
run time). A metric $ds^2 = g_{ij}(x)\,dx^i dx^j$ in one chart is a `RiemannianMetric` with symbolic `Expression` components. With the inverse
metric $g^{ij}$ the Levi-Civita connection has the Christoffel symbols

$$
\Gamma^k_{ij} = \tfrac12\,g^{kl}\bigl(\partial_i g_{jl} + \partial_j g_{il} - \partial_l g_{ij}\bigr),
$$

the curvature tensor is

$$
R^\rho{}_{\sigma\mu\nu} = \partial_\mu\Gamma^\rho_{\nu\sigma} - \partial_\nu\Gamma^\rho_{\mu\sigma}
+ \Gamma^\rho_{\mu\lambda}\Gamma^\lambda_{\nu\sigma} - \Gamma^\rho_{\nu\lambda}\Gamma^\lambda_{\mu\sigma},
$$

the Ricci tensor is $R_{\sigma\nu}=R^\rho{}_{\sigma\rho\nu}$ and the scalar curvature $R=g^{ij}R_{ij}$. Methods `Christoffel()`
(indexed `[k, i, j]`), `Riemann()`, `Ricci()` and `ScalarCurvature()` return tidy expressions in the coordinate variables: after the
simplifier each entry is brought to a normal form of rational functions with $\sin^2 u + \cos^2 u = 1$, so a flat metric gives the
constant 0. A 0 is returned only when the numerator cancels exactly; common factors are cancelled, so the formulas are meant where
the metric is non-degenerate.
For the unit 2-sphere, $g=\operatorname{diag}(1,\sin^2\theta)$ gives
$\Gamma^\theta_{\varphi\varphi}=-\sin\theta\cos\theta$, $\Gamma^\varphi_{\theta\varphi}=\cot\theta$ and $R=2$; for the hyperbolic
upper half-plane $g=(dx^2+dy^2)/y^2$ one gets $\Gamma^x_{xy}=-1/y$, $\Gamma^y_{xx}=1/y$, $\Gamma^y_{yy}=-1/y$ and $R=-2$. Factories:
`Euclidean(n)`, `Polar()`, `UnitSphere()`, `HyperbolicPlane()`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#SphereCurvature)]

The symbolic results are exact; evaluating them at a point with trigonometric functions gives approximations to
`context.Digits` digits.

In your own coordinates, with variable objects:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#PolarCurvature)]

**Chart transitions.** If $x = \varphi(y)$ expresses the old coordinates through new ones, the metric in the new chart is the pull-back

$$
\tilde g_{ab}(y) = \sum_{i,j}\frac{\partial\varphi^i}{\partial y^a}\,\frac{\partial\varphi^j}{\partial y^b}\;g_{ij}(\varphi(y)),
$$

computed by `ChangeCoordinates(newNames, phi)` (the Jacobian is differentiated symbolically). Scalar curvature is invariant,
$\tilde R(y) = R(\varphi(y))$, so overlapping charts of an atlas can be checked for compatibility by comparing their metrics.

**Geodesics.** A geodesic satisfies $\ddot x^k + \Gamma^k_{ij}\,\dot x^i\dot x^j = 0$ (`GeodesicAcceleration` returns the right-hand sides).
`IntegrateGeodesic(x0, v0, tEnd, steps)` solves the initial-value problem as the first-order system $(\dot x, \dot v) = (v, -\Gamma(x)[v,v])$
with the classical Runge-Kutta method of order 4 (global error $O(h^4)$) in rational arithmetic, rounding every stage to
`context.Digits` digits. The speed $g(\dot x,\dot x)$ is constant along a geodesic; `GeodesicPath.Speeds` reports it at each step as a
check. `CurveLength` computes $L = \int_a^b\sqrt{g_{ij}(x(t))\,\dot x^i\dot x^j}\,dt$ for a curve given by expressions with the composite
Simpson rule (error $O(h^4)$, exact for constant speed).

**Geodesic distance.** The distance $d(p, q) = \inf_\gamma L(\gamma)$ is attained by a geodesic, so `GeodesicDistance(p, q)` solves the
boundary-value problem $x(0) = p$, $x(1) = q$ by *shooting*: Newton's method on $S(v) = x(1; p, v) - q$ (Jacobian by central
differences, steps damped until $\lVert S\rVert_\infty$ decreases). Start values come from a *relaxation*: the polygon
$x_0 = p, x_1, \dots, x_M = q$ ($M = 16$), initially the coordinate line, is moved by Gauss–Seidel Newton sweeps towards a minimum
of the discrete energy $E = M\sum_k g(m_k)(\Delta_k, \Delta_k)$ ($\Delta_k = x_{k+1} - x_k$, $m_k$ the midpoints), whose gradient
with respect to $x_k$ is $M\bigl[\tfrac12\partial g(m_{k-1})(\Delta_{k-1},\Delta_{k-1}) + 2g(m_{k-1})\Delta_{k-1} + \tfrac12\partial g(m_k)(\Delta_k,\Delta_k) - 2g(m_k)\Delta_k\bigr]$,
and $v \approx M(x_1 - x_0)$; further start values are $v = q - p$ and any `initialVelocities`. If Newton fails, the end point is reached by continuation $q_s = p + s(q-p)$, $s = \tfrac1m, \dots, 1$. As the
speed is constant on a geodesic, the length is $L = \sqrt{g_{ij}(p)\,v^i v^j}$. The problem is solved with $N$ and $2N$ Runge–Kutta
steps, and

$$
\varepsilon \approx \frac{\lvert L_{2N} - L_N\rvert}{15}
$$

(Richardson, global error $O(h^4)$) is reported as `ErrorEstimate`, an asymptotic estimate rather than a rigorous bound. The
result is the shortest of the geodesics found. It is the distance when that geodesic minimises, as for a simply connected
chart of non-positive curvature (the hyperbolic plane: geodesics are unique) or points of the sphere that are not antipodal.
Past the cut locus several geodesics join $p$ and $q$; their start velocities can be given to compare them. At a conjugate point
the Jacobian is singular and an `ArithmeticException` is thrown.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#GeodesicDistance)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TopologyExamples.cs#Geodesics)]

## Limitations and known issues

* Curvature entries are reduced with rational arithmetic and the identity $\sin^2 u + \cos^2 u = 1$. An entry that vanishes only by
  another identity (of exponentials, logarithms or hyperbolic functions, for instance) may stay unreduced; it is then not reported as 0.
* **Combinatorial manifolds of dimension $n \ge 4$:** `IsCombinatorialManifold` proves sphere links by bistellar moves
  only; if a link has the homology of a sphere but the moves fail, it throws `NotSupportedException` (there is no decision
  procedure for the 3-sphere here), while `IsHomologyManifold` works in every dimension.
* Čech cohomology is computed for finite covers through their nerve, with constant coefficients; there is no sheaf
  cohomology. De Rham cohomology and singular homology are not available (simplicial and cubical homology, integral
  cohomology and the cup product are).

## See also

<xref:AxiomSharp.Topology.FiniteTopology`1>, <xref:AxiomSharp.Topology.FiniteMetricSpace`1>, <xref:AxiomSharp.Topology.Metrics>,
<xref:AxiomSharp.Topology.SimplicialComplex>, <xref:AxiomSharp.Topology.RiemannianMetric>.
Related modules: [Geometry](geometry.md) (numeric tensors), [Calculus](calculus.md) (symbolic differentiation), [GraphTheory](graph-theory.md).
