# Geometry

`AxiomSharp.Geometry` collects elementary and analytic geometry in two flavours that live in different namespaces:

* **Rational plane geometry** (`AxiomSharp.Geometry`): triangles, circles, regular polygons, quadrilaterals and
  similarity with exact `Rational` side lengths; conic sections; vectors, lines and planes in
  space; plane trigonometry; and tensor analysis with metric, Christoffel symbols and curvature
  (the closest classical topic is vector analysis).
* **Symbolic shapes** (`AxiomSharp.Geometry.Shapes`): `Point`, `Triangle`, `Circle`, `Rectangle`,
  `RegularPolygon`, `Polygon` and `BoundingBox` as `Expression` records. Coordinates may contain variables;
  areas and containment tests are expressions that stay symbolic until evaluated.

Both namespaces define types called `Triangle`, `Circle`, `Rectangle` and `RegularPolygon`. They are different
types; import only one namespace or alias the other (`using Shapes = AxiomSharp.Geometry.Shapes;`).
Solids, spherical trigonometry and quadric surfaces are available as the static classes `Solids`, `SphericalTrigonometry` and `QuadricSurface`;
conics and quadrics in arbitrary position and orientation are `GeneralConic` and `GeneralQuadric`.

## Installation / namespaces

```csharp
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Geometry;                          // Triangle, Circle (Rational), conics, Vector3D, tensors, ...
using Shapes = AxiomSharp.Geometry.Shapes;          // Shapes.Point, Shapes.Rectangle, Shapes.Polygon, ...
```

## Concepts

### Triangles, circles and polygons with exact sides

<xref:AxiomSharp.Geometry.Triangle> takes three rational sides and enforces the triangle inequality
$a + b > c$ (and permutations). It provides

$$
s = \frac{a+b+c}{2}, \qquad A = \sqrt{s(s-a)(s-b)(s-c)}, \qquad r = \frac{A}{s}, \qquad R = \frac{abc}{4A},
$$

plus `IsRightAngled` (Pythagoras, exact), `IsEquilateral`, `IsIsosceles` and
`GeneratePythagoreanTriple(k, r, s)` $= (2krs,\; k(r^2 - s^2),\; k(r^2 + s^2))$.
The radicand of Heron's formula is exact; the root remains symbolic (`Expression.Sqrt`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#RationalTriangle)]

`PlaneGeometry.Constants.Pi` is the exact symbol $\pi$ (`Expression.Pi`); <xref:AxiomSharp.Geometry.Circle>, `RegularPolygon`,
`Shapes.Circle` and the conic classes keep $\pi$ symbolic, and `Evaluate` returns it to $30$ digits (or the accuracy of the
`EvaluationContext`):

| Quantity | Formula |
|---|---|
| Circle | $U = 2\pi r$, $A = \pi r^2$, arc $b = r\alpha$, sector $\frac{r^2\alpha}{2}$, segment $\frac{r^2}{2}(\alpha - \sin\alpha)$, chord $2r\sin\frac{\alpha}{2}$ |
| Regular $n$-gon, side $a$ | $\varphi = \frac{2\pi}{n}$, interior angle $\frac{(n-2)\pi}{n}$, $R = \frac{a}{2\sin(\pi/n)}$, $r = \frac{a}{2\tan(\pi/n)}$, $A = \frac{nar}{2}$, $U = na$ |
| Rectangle $a \times b$, square | $A = ab$, $U = 2(a+b)$, diagonal $\sqrt{a^2 + b^2}$ ($a\sqrt{2}$) |
| Trapezoid | $A = \frac{a + c}{2}\,h$, midline $m = \frac{a+c}{2}$ |
| Similarity (factor $k$) | perimeter $\cdot k$, area $\cdot k^2$, volume $\cdot k^3$; golden section $\frac{\sqrt{5}-1}{2}\,a$ |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#CirclesAndPi)]

### Symbolic shapes

The types in `Geometry.Shapes` derive from `GeometricShape : Expression` with the members `Area`, `Perimeter`,
`Centroid`, `Contains(point)` and `BoundingBox`, all returning expressions. Coordinates are `Point`s
(short form: tuples, `Point p = (1, 2);` and `var (x, y) = p;`; explicit: `Point.Create2D`, `Point.Create3D`, or the constructor with `Expression`s). The tuple conversion exists for `Point` and `Vector` alike, so avoid overloads that take both. Formulas implemented:

| Shape | Area | Notes |
|---|---|---|
| `Triangle(A, B, C)` | Heron, $\sqrt{s(s-a)(s-b)(s-c)}$ | angles by the law of cosines $\cos\alpha = \frac{b^2 + c^2 - a^2}{2bc}$; centroid $\frac{A+B+C}{3}$; containment by barycentric coordinates (2D and 3D) |
| `Circle(center, r)` | $\pi r^2$ | $\pi$ inserted as the rational approximation of `Math.PI` |
| `Rectangle(bottomLeft, w, h)` | $wh$ | `Diagonal` $\sqrt{w^2 + h^2}$ |
| `RegularPolygon(center, n, s)` | $\tfrac12 n s \rho$ | apothem $\rho = \frac{s}{2\tan(\pi/n)}$, vertices on the circumcircle |
| `Polygon(vertices)` | shoelace $\tfrac12\bigl\lvert\sum_i (x_i y_{i+1} - x_{i+1} y_i)\bigr\rvert$ | vertex centroid, ray-casting containment, convexity by the sign of edge cross products, `IsSimple`, `IsPlanar` |

`Contains` returns a <xref:AxiomSharp.Geometry.Shapes.PredicateExpression>: a comparison or a conjunction of
comparisons that stays symbolic while coordinates contain variables. `predicate.Holds(variables)` decides it, and
`Evaluate` gives $1$ or $0$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#SymbolicShapes)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#PolygonContainment)]

A polygon **in space** is handled in its plane. Newell's normal $n = \sum_i v_i \times v_{i+1}$ (twice the vector area) and the frame
$u = v_1 - v_0$, $w = n \times u$ give plane coordinates $\bigl((v - v_0)\cdot u,\ (v - v_0)\cdot w\bigr)$; this map is an affine
bijection of the plane, so inside and outside are preserved and ray casting applies unchanged. A point is contained iff it also
satisfies $(p - v_0)\cdot n = 0$; `IsPlanar` checks $(v_i - v_0)\cdot n = 0$ for all vertices, and `IsConvex` compares the signs of
$\bigl((v_{i+1} - v_i)\times(v_{i+2} - v_{i+1})\bigr)\cdot n$. `IsSimple` is true iff no two non-adjacent edges meet: segments
$ab$ and $cd$ meet iff $o(a,b,c)\,o(a,b,d) \le 0$, $o(c,d,a)\,o(c,d,b) \le 0$ and their bounding boxes overlap, with the orientation
$o(p,q,r) = (q_x - p_x)(r_y - p_y) - (q_y - p_y)(r_x - p_x)$ (the box condition decides the collinear case).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#PolygonsInSpace)]

### Conic sections

The quadratic part of the conic $Ax^2 + 2Bxy + Cy^2 + 2Dx + 2Ey + F = 0$ is classified by $B^2 - AC$:
ellipse ($<0$; a circle if $A = C$, $B = 0$), parabola ($=0$), hyperbola ($>0$), see
`ConicSection.ClassifyFromCoefficients`. `ConicSection.Classify(A, B, C, D, E, F)` also detects the degenerate cases
with the determinant $\Delta$ of the matrix $\begin{pmatrix} A & B & D\\ B & C & E\\ D & E & F\end{pmatrix}$:
for $\Delta = 0$ the conic is a point, a pair of intersecting lines, two parallel lines, a double line or empty, and for
$\Delta \ne 0$ with $AC - B^2 > 0$ and $\Delta (A + C) \ge 0$ it has no real points.
`Contains(x, y)` is exact: points on the curve belong to it (`IsOnCurve`), for the circle/ellipse the region is the interior,
for the parabola the concave side $2p(y-k) \ge (x-h)^2$ and for the hyperbola the region $\frac{(x-h)^2}{a^2} - \frac{(y-k)^2}{b^2} \ge 1$.
The standard forms and derived quantities:

| Conic | Equation (centre/vertex $(h, k)$ shifts the argument) | Implemented |
|---|---|---|
| `Circle2D` | $(x-h)^2 + (y-k)^2 = r^2$ | $A = \pi r^2$, $U = 2\pi r$, point at angle $\theta$, tangent |
| `Ellipse2D` | $\frac{x^2}{a^2} + \frac{y^2}{b^2} = 1$ | $A = \pi ab$, `Perimeter()` $U = 4a\,E(\varepsilon)$ (exact expression with the complete elliptic integral `elliptice`), `PerimeterApproximation()` $U \approx \pi\bigl(3(a+b) - \sqrt{(3a+b)(a+3b)}\bigr)$ (Ramanujan), `PerimeterValue()` exact to any accuracy (AGM, below), $c = \sqrt{\lvert a^2 - b^2\rvert}$, $\varepsilon = \frac{c}{\max(a,b)}$, foci on the longer axis (also for $b > a$) |
| `Parabola2D` | $(x-h)^2 = 2p\,(y-k)$ (vertical) or $(y-k)^2 = 2p\,(x-h)$ | focus at distance $\frac{p}{2}$ from the vertex, directrix at $-\frac p2$, `FromVertexForm` with $p = \frac{1}{2a}$, points $(t, \frac{t^2}{2p})$; $A$ and $U$ are the variable `∞` |
| `Hyperbola2D` | $\frac{x^2}{a^2} - \frac{y^2}{b^2} = 1$ | $c = \sqrt{a^2 + b^2}$, $\varepsilon = \frac{c}{a}$, foci, asymptote slopes $\pm\frac{b}{a}$, points $(a\cosh t, b\sinh t)$ or $(a\sec t, b\tan t)$ |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#ConicSections)]

The standard classes also provide `TangentAt(x0, y0)` (the tangent $\frac{(x_0-h)(x-h)}{a^2} \pm \frac{(y_0-k)(y-k)}{b^2} = 1$ for
ellipse and hyperbola, $(x_0-h)(x-x_0) = p\,(y-y_0)$ for the vertical parabola), `Directrices()` ($x = h \pm a^2/c$),
`Hyperbola2D.Asymptotes()` ($b(x-h) \mp a(y-k) = 0$) and `Parabola2D.Directrix()` / `Eccentricity()` ($\varepsilon = 1$), all as
<xref:AxiomSharp.Geometry.ImplicitLine2D> $Ax + By + C = 0$.

### General conics in any position

<xref:AxiomSharp.Geometry.GeneralConic> is the conic $ax^2 + bxy + cy^2 + dx + ey + f = 0$ with rational coefficients, rotated
and shifted arbitrarily (`GeneralConic.FromExpression` reads the coefficients from a polynomial expression). In matrix form

$$
Q(\mathbf x) = \mathbf x^{\mathsf T} A\,\mathbf x + 2\,\mathbf b^{\mathsf T}\mathbf x + f, \qquad
A = \begin{pmatrix} a & b/2\\ b/2 & c \end{pmatrix}, \quad \mathbf b = \tfrac12\begin{pmatrix} d\\ e\end{pmatrix}, \quad
\hat A = \begin{pmatrix} A & \mathbf b\\ \mathbf b^{\mathsf T} & f\end{pmatrix}.
$$

A rotation and translation $\mathbf x = \mathbf x_0 + R\,\mathbf X$ ($R^{\mathsf T}R = I$) changes neither $\operatorname{tr}A$,
$\delta = \det A$ nor $\Delta = \det\hat A$ (`Invariants()`). `Analyze()` reduces the conic to its principal-axis form in four exact steps:

1. **Eigenvalue signs.** $A$ is symmetric, so both roots of $\det(\lambda I - A) = \lambda^2 - (\operatorname{tr}A)\,\lambda + \delta$
   are real and Descartes' rule of signs counts the positive and negative ones exactly. If more are negative than positive the equation
   is multiplied by $-1$ (same curve).
2. **Centre.** If $A\mathbf x_0 = -\mathbf b$ is solvable, then $Q(\mathbf x_0 + \mathbf w) = \mathbf w^{\mathsf T}A\mathbf w + k$ with
   $k = f + \mathbf b^{\mathsf T}\mathbf x_0$ (completing the square); for a singular $A$ the centre closest to the origin is taken.
3. **Vertex** (no centre). Split $\mathbf b = \mathbf b_{\mathrm{ran}} + \mathbf b_{\ker}$ into the parts in the range and in the null space of
   $A$ (orthogonal because $A$ is symmetric), solve $A\mathbf x_0 = -\mathbf b_{\mathrm{ran}}$ with $\mathbf x_0 \perp \ker A$ and set
   $\mathbf x_V = \mathbf x_0 - \frac{k_0}{2\lVert\mathbf b_{\ker}\rVert^2}\,\mathbf b_{\ker}$ with $k_0 = f + \mathbf b^{\mathsf T}\mathbf x_0$; then
   $Q(\mathbf x_V + \mathbf w) = \mathbf w^{\mathsf T}A\mathbf w + 2\,\mathbf b_{\ker}^{\mathsf T}\mathbf w$. Centre and vertex are rational.
4. **Rotation.** Orthonormal eigenvectors $\mathbf u_1, \mathbf u_2$ of $A$ (spectral theorem; computed with the eigen routine of the
   LinearAlgebra module) give the normal form

$$
\lambda_1 X^2 + \lambda_2 Y^2 + k = 0 \quad\text{or}\quad \lambda_1 X^2 = 2\lVert\mathbf b_{\ker}\rVert\, Y \;\;(\mathbf u_2 = -\mathbf b_{\ker}/\lVert\mathbf b_{\ker}\rVert).
$$

| $\operatorname{rank} A$ | centre | $k$ | signs | type |
|---|---|---|---|---|
| 2 | yes | $\ne 0$ | $-\lambda_i/k$: $+,+$ / $+,-$ / $-,-$ | ellipse (circle if $A = \mu I$) / hyperbola / empty |
| 2 | yes | $0$ | $\lambda_i$ equal / opposite | point / two intersecting lines |
| 1 | yes | $\ne 0$ | $-\lambda_1/k$: $+$ / $-$ | two parallel lines / empty |
| 1 | yes | $0$ | | double line |
| 1 | no | | | parabola |

`Classify()` needs only steps 1–3 and agrees with `ConicSection.Classify`. From the normal form ($a \ge b$ for the ellipse, $X$ the
transverse axis of the hyperbola):

* semi-axes $a^2 = \lvert k/\lambda_1\rvert$, $b^2 = \lvert k/\lambda_2\rvert$; linear eccentricity $c = \sqrt{a^2 - b^2}$ (ellipse) or
  $c = \sqrt{a^2 + b^2}$ (hyperbola); eccentricity $\varepsilon = c/a$ ($0$ for the circle, $1$ for the parabola);
* foci $\mathbf x_0 \pm c\,\mathbf u_1$, directrices $\mathbf u_1\cdot(\mathbf x - \mathbf x_0) = \pm a^2/c$;
* parabola $X^2 = 2pY$ with $p = \lVert\mathbf b_{\ker}\rVert/\lambda_1$, focus $\mathbf x_V + \tfrac p2\,\mathbf u_2$, directrix
  $\mathbf u_2\cdot(\mathbf x - \mathbf x_V) = -\tfrac p2$;
* asymptotes of the hyperbola: the quadratic part at the centre $a\,u^2 + b\,uv + c\,v^2 = 0$ ($u = x - x_0$, $v = y - y_0$) factors into
  $v = m\,u$ with $m = \frac{-b \pm \sqrt{b^2 - 4ac}}{2c}$;
* the tangent at a point $(x_0, y_0)$ of the conic is its polar line
  $(2ax_0 + by_0 + d)\,x + (bx_0 + 2cy_0 + e)\,y + dx_0 + ey_0 + 2f = 0$ (`TangentAt`, exact).

All results are exact (`IsExact`). The eigenvalues are $\lambda_{1,2} = \tfrac12\bigl(a + c \mp \sqrt D\bigr)$ with
$D = (a - c)^2 + b^2$; if $D$ is not a square they are irrational (`HasRationalEigenvalues` is `false`; a parabola always has the
rational eigenvalues $0$ and $a + c$). The analysis then computes in the field $\mathbb{Q}(\sqrt D) = \{p + q\sqrt D : p, q \in \mathbb{Q}\}$:
the eigenvector $\mathbf v_1 \in \mathbb{Q}(\sqrt D)^2$ comes from exact elimination (`AxisVectors`), $a^2 = \lvert k/\lambda_1\rvert$,
$b^2$, $c^2$ and $\lVert\mathbf v_1\rVert^2$ are field elements, a sign of $p + q\sqrt D$ is decided by comparing $p^2$ with $q^2D$, and the
foci and directrices are written without the unit vector,

$$
F_{1,2} = \mathbf x_0 \pm \sqrt{\frac{c^2}{\lVert\mathbf v_1\rVert^2}}\;\mathbf v_1, \qquad
\mathbf v_1\cdot(\mathbf x - \mathbf x_0) = \pm\sqrt{\frac{a^4\,\lVert\mathbf v_1\rVert^2}{c^2}} ,
$$

so that only square roots of field elements remain. Such a root is denested,

$$
\sqrt{p + q\sqrt D} = \sqrt{\frac{p + r}{2}} + \operatorname{sgn}(q)\sqrt{\frac{p - r}{2}}, \qquad r^2 = p^2 - q^2 D,
$$

whenever $p^2 - q^2D$ is the square of a rational $r \ge 0$ (squaring the right-hand side gives back $p + q\sqrt D$); otherwise the nested
root stays. For $2x^2 + 2xy + y^2 = 1$, for example, $a = \sqrt{(3 + \sqrt5)/2} = (1 + \sqrt5)/2$ and $c = \sqrt{\sqrt5}$.
`ToStandardForm()` returns the `Circle2D`/`Ellipse2D`/`Hyperbola2D`/`Parabola2D` in the principal frame and `ToOriginal(X, Y)` maps
principal coordinates back.

The **perimeter of an ellipse** is the complete elliptic integral $U = 4a\int_0^{\pi/2}\sqrt{1 - e^2\sin^2\varphi}\,d\varphi$
($e^2 = 1 - b^2/a^2$), which has no closed form. `PerimeterValue(context)` evaluates it to `context.Digits` decimals (digits relative to the size for tiny ellipses) with the
arithmetic-geometric mean: starting from $a_0 = a$, $b_0 = b$, $c_0^2 = a^2 - b^2$,

$$
a_{n+1} = \frac{a_n + b_n}{2},\quad b_{n+1} = \sqrt{a_n b_n},\quad c_{n+1} = \frac{a_n - b_n}{2},\qquad
U = \frac{2\pi}{M(a, b)}\Bigl(a^2 - \sum_{n \ge 0} 2^{n-1} c_n^2\Bigr),
$$

with $M(a, b) = \lim a_n = \lim b_n$. Since $c_{n+1} = c_n^2/(4a_{n+1})$ the number of correct digits doubles in every step.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#EllipsePerimeterAndAmbiguousSines)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ConicQuadricExamples.cs#GeneralConicAnalysis)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ConicQuadricExamples.cs#RotatedParabola)]

### Trigonometry

<xref:AxiomSharp.Geometry.Trigonometry> wraps $\sin, \cos, \tan, \cot, \sec, \csc$ and the inverse functions as
`Expression`s and implements the triangle laws:

$$
c^2 = a^2 + b^2 - 2ab\cos\gamma, \qquad \cos\gamma = \frac{a^2 + b^2 - c^2}{2ab}, \qquad
\frac{a}{\sin\alpha} = \frac{b}{\sin\beta} = \frac{c}{\sin\gamma},
$$

as `LawOfCosines_SolveSide`, `LawOfCosines_SolveAngle`, `LawOfSines_SolveSide` and `LawOfSines_SolveAngle`.
`RightTriangle` provides legs, hypotenuse and $\sin, \cos, \tan$ of both acute angles as ratios;
<xref:AxiomSharp.Geometry.TrigonometricIdentities> returns the *residual* (left minus right) of the identities
$\sin^2 x + \cos^2 x = 1$, $\tan x = \frac{\sin x}{\cos x}$, the addition and double-angle theorems.
Degrees/radians use the rational approximation of $\pi$ here (`DegreesToRadians`), whereas
`PlaneGeometry.Angle` keeps $\pi$ symbolic.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#TrigonometryRelations)]

### Vectors, lines and planes in space

<xref:AxiomSharp.Geometry.Vector3D> has components as `Expression`s and implements

$$
\mathbf{a}\cdot\mathbf{b} = \sum_i a_i b_i, \quad \mathbf{a}\times\mathbf{b}, \quad
[\mathbf{a},\mathbf{b},\mathbf{c}] = \mathbf{a}\cdot(\mathbf{b}\times\mathbf{c}), \quad
\mathbf{a}\times(\mathbf{b}\times\mathbf{c}) = \mathbf{b}(\mathbf{a}\cdot\mathbf{c}) - \mathbf{c}(\mathbf{a}\cdot\mathbf{b}),
$$

the projection $\operatorname{proj}_{\mathbf{b}}\mathbf{a} = \frac{\mathbf{a}\cdot\mathbf{b}}{|\mathbf{b}|^2}\mathbf{b}$ (exact, no
square root), reflection and Rodrigues' rotation
$\mathbf{v}\cos\theta + (\mathbf{k}\times\mathbf{v})\sin\theta + \mathbf{k}(\mathbf{k}\cdot\mathbf{v})(1 - \cos\theta)$.
`Line3D` and `Plane3D` keep the direction/normal as given (`UnitDirection`/`UnitNormal` normalise on request), so rational data
stay rational; distances divide by the length, projections, reflections and the intersection of two planes
(base point $\alpha\mathbf{n}_1+\beta\mathbf{n}_2$ closest to the origin) use only rational operations. `IsParallelTo`,
`IsPerpendicularTo` and `Contains` are decided exactly (components are evaluated, or for unbound symbols tested at several sample points).
A comparable toolkit on top of `Matrix`/`Vector` is in the [LinearAlgebra](linear-algebra.md) module.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#Vectors3D)]

### Solids

<xref:AxiomSharp.Geometry.Solids> returns <xref:AxiomSharp.Geometry.SolidMeasures> (volume $V$ and total surface $S$) as expressions:

| Solid | $V$ | $S$ |
|---|---|---|
| Cube $a$ / cuboid $a,b,c$ | $a^3$ / $abc$ | $6a^2$ / $2(ab+bc+ca)$ |
| Prism, base area $G$, height $h$ | $Gh$ | $2G + M$ ($M = Ph$ for a right prism) |
| Pyramid; regular $n$-gon base, side $a$ | $\frac{Gh}{3}$ | $G + M$, $M = \frac12 n a s$, $s = \sqrt{h^2 + \rho^2}$, $\rho = \frac a2\cot\frac\pi n$ |
| Pyramid frustum | $\frac h3(G_1 + \sqrt{G_1G_2} + G_2)$ | $G_1 + G_2 + M$ |
| Cylinder | $\pi r^2 h$ | $2\pi r(r + h)$ |
| Cone, slant height $s = \sqrt{r^2+h^2}$ | $\frac13\pi r^2 h$ | $\pi r(r + s)$ |
| Cone frustum $r_1, r_2$ | $\frac{\pi h}{3}(r_1^2 + r_1r_2 + r_2^2)$ | $\pi\bigl(r_1^2 + r_2^2 + (r_1+r_2)s\bigr)$, $s = \sqrt{h^2 + (r_1-r_2)^2}$ |
| Sphere | $\frac43\pi r^3$ | $4\pi r^2$ |
| Spherical cap, height $h$ | $\frac{\pi h^2}{3}(3r - h)$ | $\pi h(4r - h)$ (cap plus base disc) |
| Spherical segment (two discs $r_1, r_2$, distance $h$) | $\frac{\pi h}{6}(3r_1^2 + 3r_2^2 + h^2)$ | $2\pi R h + \pi(r_1^2 + r_2^2)$ |
| Spherical sector | $\frac23\pi r^2 h$ | $2\pi r h + \pi r\sqrt{h(2r-h)}$ |
| Torus $R, r$ | $2\pi^2 R r^2$ | $4\pi^2 R r$ |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#SolidsExample)]

### Spherical trigonometry

For a spherical triangle on the unit sphere with sides $a,b,c$ (central angles) and opposite angles $A,B,C$,
<xref:AxiomSharp.Geometry.SphericalTrigonometry> implements the cosine laws, the law of sines, the spherical excess
and the area

$$
\cos a = \cos b\cos c + \sin b\sin c\cos A, \qquad
\cos A = -\cos B\cos C + \sin B\sin C\cos a, \qquad
\frac{\sin A}{\sin a} = \frac{\sin B}{\sin b}, \qquad
E = A + B + C - \pi, \quad F = R^2 E ,
$$

and the great-circle distance $R\arccos\bigl(\sin\varphi_1\sin\varphi_2 + \cos\varphi_1\cos\varphi_2\cos(\lambda_1-\lambda_2)\bigr)$.
`AngleFromLawOfSines` returns the principal solution $B_1 = \arcsin\frac{\sin A\sin b}{\sin a} \le \frac\pi2$. In the ambiguous case
$B_2 = \pi - B_1$ can also belong to a triangle; `AnglesFromLawOfSines` returns exactly the candidates for which $B - A$ has the
sign of $b - a$ and $A + B - \pi$ the sign of $a + b - \pi$. These conditions are equivalent to Napier's analogies

$$
\tan\frac c2 = \tan\frac{a-b}2\,\frac{\sin\frac{A+B}2}{\sin\frac{A-B}2} = \tan\frac{a+b}2\,\frac{\cos\frac{A+B}2}{\cos\frac{A-B}2}
$$

giving a third side $c \in (0, \pi)$ (and similarly a third angle $C \in (0, \pi)$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#SphericalTrigonometryExample)]

### Quadric surfaces

<xref:AxiomSharp.Geometry.QuadricSurface> describes a quadric in principal-axis form with rational coefficients,
$Ax^2 + By^2 + Cz^2 + D = 0$ or the paraboloid $z = Ax^2 + By^2$, and classifies it by the signs of the coefficients
(after dividing by $-D$): ellipsoid / sphere (three positive terms), hyperboloid of one sheet (two positive, one negative),
hyperboloid of two sheets (one positive, two negative), elliptic cone ($D = 0$), elliptic and hyperbolic cylinders (one coefficient zero),
elliptic / hyperbolic paraboloid and the parabolic cylinder, or empty / degenerate. `Contains` tests a point exactly, and the
ellipsoid has the volume $\frac43\pi abc$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#QuadricsExample)]

### General quadrics in any position

<xref:AxiomSharp.Geometry.GeneralQuadric> is
$a_{xx}x^2 + a_{yy}y^2 + a_{zz}z^2 + a_{xy}xy + a_{xz}xz + a_{yz}yz + b_xx + b_yy + b_zz + c = 0$, i.e.
$Q(\mathbf x) = \mathbf x^{\mathsf T}A\mathbf x + 2\mathbf b^{\mathsf T}\mathbf x + c$ with

$$
A = \begin{pmatrix} a_{xx} & a_{xy}/2 & a_{xz}/2\\ a_{xy}/2 & a_{yy} & a_{yz}/2\\ a_{xz}/2 & a_{yz}/2 & a_{zz}\end{pmatrix}, \qquad
\mathbf b = \tfrac12\begin{pmatrix} b_x\\ b_y\\ b_z\end{pmatrix}, \qquad
\hat A = \begin{pmatrix} A & \mathbf b\\ \mathbf b^{\mathsf T} & c\end{pmatrix}.
$$

The invariants under rotations and translations are $I_1 = \operatorname{tr}A$, $I_2$ (the sum of the principal $2\times2$ minors of $A$),
$I_3 = \det A$ and $I_4 = \det\hat A$; the characteristic polynomial is $\det(\lambda I - A) = \lambda^3 - I_1\lambda^2 + I_2\lambda - I_3$, so
Descartes' rule applied to $1, -I_1, I_2, -I_3$ gives the exact numbers of positive, negative and zero eigenvalues. The reduction is the same
as for conics (centre from $A\mathbf x_0 = -\mathbf b$, otherwise vertex from $\mathbf b_{\ker}$, then rotation onto orthonormal
eigenvectors with $\det R = 1$) and ends in

$$
\lambda_1X^2 + \lambda_2Y^2 + \lambda_3Z^2 + k = 0 \quad\text{or}\quad \lambda_1X^2 + \lambda_2Y^2 = 2pZ,\; p = \lVert\mathbf b_{\ker}\rVert .
$$

For a centre with $I_3 \ne 0$ one has $k = I_4/I_3$. The type follows from the rank of $A$, the existence of a centre and the signs of
$\alpha_i = -\lambda_i/k$ (the form $\sum\alpha_iX_i^2 = 1$):

| $\operatorname{rank} A$ | $k \ne 0$: number of $\alpha_i > 0$ | $k = 0$ | no centre |
|---|---|---|---|
| 3 | 3 ellipsoid (sphere if $A = \mu I$), 2 hyperboloid of one sheet, 1 of two sheets, 0 empty | point ($\lambda_i$ of one sign) or elliptic cone | – |
| 2 | 2 elliptic cylinder, 1 hyperbolic cylinder, 0 empty | line or two intersecting planes | elliptic ($\lambda_1\lambda_2 > 0$) or hyperbolic paraboloid |
| 1 | 1 two parallel planes, 0 empty | double plane | parabolic cylinder |

`Classify()` decides this exactly without computing eigenvalues; `Analyze()` additionally returns centre or vertex, the axes
(`AxisVectors` exact, `AxisDirections` their rational values or approximations, `Axes` normalised, `Rotation()`), `NormalForm` in
$X, Y, Z$, the semi-axes $\sqrt{\lvert k/\lambda_i\rvert}$ (paraboloids: $\sqrt{2p/\lvert\lambda_i\rvert}$, i.e.
$Z = \pm X^2/a^2 \pm Y^2/b^2$), `ToPrincipalAxisForm()` as a `QuadricSurface` and `ToOriginal(X, Y, Z)`.

The whole transformation is exact. The characteristic cubic is factored over $\mathbb{Q}$. A rational root with a quadratic cofactor
puts the other two eigenvalues into $\mathbb{Q}(\sqrt d)$, handled as for conics. An irreducible cubic $\chi$ (three real roots, the
*casus irreducibilis*) is handled in the number field $K = \mathbb{Q}[x]/(\chi) = \mathbb{Q}(\theta)$: the eigenvector
$\mathbf v(\theta) \in K^3$ of $A - \theta I$, $\lVert\mathbf v\rVert^2$ and $k/\theta$ are computed by exact arithmetic modulo $\chi$,
and since $\theta \mapsto \lambda_j$ is a field homomorphism for each root, the same polynomials evaluated at the closed form

$$
\lambda_j = \frac{I_1}{3} + 2\sqrt{-\frac{p}{3}}\,\cos\!\left(\frac13\arccos\!\left(\frac{3q}{2p}\sqrt{-\frac{3}{p}}\right) - \frac{2\pi j}{3}\right),
\qquad j = 0, 1, 2,
$$

give eigenvector, unit axis and semi-axis of every eigenvalue ($y^3 + py + q$ is $\chi$ shifted by $\lambda = y + I_1/3$). Signs of
elements of $\mathbb{Q}(\sqrt d)$ are decided exactly, those of a non-zero element of $\mathbb{Q}(\theta)$ from its value at the
approximated root. `HasRationalEigenvalues` tells whether the normal form has rational coefficients; `ToPrincipalAxisForm()` needs them
(a `QuadricSurface` has rational coefficients) and returns `null` otherwise, while `NormalForm` and `Eigenvalues` are always exact. `TangentPlane(p)` is the polar plane
$(A\mathbf p + \mathbf b)\cdot\mathbf x + \mathbf b\cdot\mathbf p + c = 0$ of a surface point (singular points such as the apex of a cone throw).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ConicQuadricExamples.cs#GeneralQuadricAnalysis)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ConicQuadricExamples.cs#SaddleAndTangentPlane)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ConicQuadricExamples.cs#IrrationalPrincipalAxes)]

### Coordinate transformations

`CoordinateTransform3D` returns functions `Vector3D -> Vector3D` for translation, scaling, rotations about the axes
(matrices $R_x, R_y, R_z$), about an arbitrary axis (Rodrigues), reflection in a plane through the origin, and their
`Compose`d product. Conversions: polar $(r,\theta)$, cylindrical $(\rho,\theta,z)$ and spherical $(r,\theta,\varphi)$ with
$x = r\sin\varphi\cos\theta$, $y = r\sin\varphi\sin\theta$, $z = r\cos\varphi$ ($\theta$ azimuth by `atan2`, $\varphi$ polar angle from the
$z$ axis).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#CoordinateTransformsExample)]

### Tensor analysis

`Tensor` stores the $n^{p+q}$ rational components of a tensor of type $(p, q)$ in $n$ dimensions (any rank, one flat array;
`Scalar` is the value of a rank-0 tensor, `Components` a $4$-index copy for rank $\le 4$),
`MetricTensor` the metric $g_{\mu\nu}$ with `SetEuclidean`, `SetMinkowski` (signature $-+++$), exact `Determinant`
(Gauss-Jordan) and `Inverse`. The connection and curvature follow the textbook definitions

$$
\Gamma^{i}_{jk} = \tfrac12\, g^{il}\,(\partial_j g_{lk} + \partial_k g_{jl} - \partial_l g_{jk}), \qquad
R^{\rho}{}_{\sigma\mu\nu} = \partial_\mu \Gamma^{\rho}_{\nu\sigma} - \partial_\nu \Gamma^{\rho}_{\mu\sigma}
+ \Gamma^{\rho}_{\mu\lambda}\Gamma^{\lambda}_{\nu\sigma} - \Gamma^{\rho}_{\nu\lambda}\Gamma^{\lambda}_{\mu\sigma},
$$

$$
R_{\mu\nu} = R^{\rho}{}_{\mu\rho\nu}, \qquad R = g^{\mu\nu}R_{\mu\nu}, \qquad
G_{\mu\nu} = R_{\mu\nu} - \tfrac12 R\, g_{\mu\nu}, \qquad
\nabla_\mu V^\nu = \partial_\mu V^\nu + \Gamma^\nu_{\mu\lambda}V^\lambda ,
$$

in `ChristoffelSymbols`, `RiemannTensor`, `EinsteinEquations` and `CovariantDerivative`. Partial derivatives are
supplied by the caller as functions of the indices (the module does not differentiate a symbolic metric):
`ChristoffelSymbols.ComputeFromMetric(g, dg)` takes $\partial_a g_{bc}$ as `dg(a, b, c)`, and
`RiemannTensor.ComputeFromChristoffel(gamma, dGamma)` takes $\partial_\mu\Gamma^\rho_{\nu\sigma}$ as `dGamma(mu, rho, nu, sigma)`; the
overload without derivative is correct for constant coefficients only. `Contract(upper, lower)`, `TensorProduct` (upper indices of
left and right factor first, then the lower ones), `RaiseIndex` and `LowerIndex` work for any rank. For a metric given by
symbolic expressions, the Topology module's `RiemannianMetric` differentiates it and returns the curvature as expressions.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#MetricAndCurvature)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#HigherRankTensor)]

### Convex hulls

`ConvexHull.Of` takes points with rational coordinates and returns the extreme points counter-clockwise from the smallest one;
points inside edges and repeated points are dropped, no point gives an empty list, one point itself and collinear points the two
ends (monotone chain, $O(n \log n)$). `ConvexHull.OfSpace` returns a `SpatialHull` with the `Dimension` ($-1$ to $3$), the vertex
indices and the facets as polygons of indices, counter-clockwise from outside; coplanar triangles are merged ($O(nf)$ for $f$
facets). As everywhere in this group of functions, every decision is the sign of a rational determinant.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComputationalGeometryExamples.cs#ConvexHulls)]

### Simple polygons

`PolygonGeometry` works on vertex lists of either orientation: `SignedArea`, `Orientation`, `IsSimple` (also detects edges folding
back onto each other), `Centroid`, `SecondMoments` (about the origin or the centroid), `Locate` (inside, boundary, outside),
`LatticePoints` (Pick's theorem, integer vertices) and `Triangulate` (ear clipping, $O(n^2)$). Area, location and second moments
are $O(n)$ apart from the simplicity check, which is $O(n^2)$ in the worst case. Functions that need a simple polygon throw
`ArgumentException` otherwise; `Locate` does not check and applies the even-odd rule.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComputationalGeometryExamples.cs#SimplePolygons)]

### Boolean operations of polygons

`PolygonBoolean.Union`, `Intersection` and `Difference` of two simple polygons return a list of `PolygonRegion`s (outer boundary
counter-clockwise, holes clockwise). Shared edges, touching vertices and identical polygons are handled by the same exact rule.
The operations are regularised: an intersection consisting of an edge or a point is empty. Loops are simple and may touch each
other in single points, where a vertex of one coincides with a vertex of the other or lies inside one of its edges (the square
$[0,4]^2$ minus the triangle $(2,0), (3,2), (1,2)$); collinear vertices are removed. $O(nm)$ for the intersection points plus $O((c + h)(n + m + k))$ for $c$
non-crossing contacts, $h$ holes and $k$ intersection points. Only two simple polygons can be combined: a result with holes or
several regions cannot be fed back in as one operand.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComputationalGeometryExamples.cs#PolygonBooleans)]

### Circle geometry

A `PlaneCircle` stores its centre and squared radius. `CircleGeometry.Invert` maps points, circles and lines (the result is a
`CircleOrLine`), `PlaneCircle.Power` and `Locate` give the power of a point, `RadicalAxis` and `RadicalCenter` return `null` for
concentric circles or collinear centres, and `Apollonius(a, b, k)` is the circle $|pa|^2 = k\,|pb|^2$ (the bisector for $k = 1$).
All are $O(1)$. The circles of Apollonius' tangency problem (touching three given circles) are not provided: their radii are in
general irrational.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComputationalGeometryExamples.cs#CircleGeometrySample)]

### Delaunay triangulation and Voronoi diagram

`Delaunay.Triangulate` returns counter-clockwise index triples with empty circumcircles; for four or more cocircular points one
of the possible triangulations, for collinear input no triangle (`IsCollinear`). `Delaunay.Voronoi` returns vertices (each once),
edges (segments, rays with `Start` and `Direction`, lines through `Through` for collinear sites) and one cell per distinct site,
with `StartRay` and `EndRay` for unbounded cells. Points are inserted in lexicographic order and repaired by edge flips:
$O(n \log n)$ plus the flips, which are $O(n^2)$ in the worst case (points on a convex curve).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComputationalGeometryExamples.cs#DelaunayVoronoi)]

### Extremal and proximity queries

`Proximity` returns squared distances: `SmallestEnclosingCircle` (Welzl, expected $O(n)$), `Diameter` and `SquaredWidth`
(rotating calipers, $O(n \log n)$), `ClosestPair` ($O(n \log^2 n)$), `MinkowskiSum` of the convex hulls of two point sets
(edge merging) and `SquaredHausdorffDistance` of two finite point sets ($O(nm)$ worst case). The Hausdorff distance is between the
given points, not between the areas they span.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComputationalGeometryExamples.cs#ProximitySample)]

### Bézier and B-spline curves

`BezierCurve` has rational control points: `Evaluate` (de Casteljau), `Split`, `Elevate`, `Derivative`, `ToPolynomials` and
`FromPolynomials` (all at most $O(n^2)$ or $O(n^3)$ rational operations), `ImplicitEquation` (resultant; the equation of the whole
algebraic curve, a power of the minimal one for a repeated parametrisation; if one coordinate is constant, $x(t) = c$, it returns the line
$x - c = 0$ and not the power) and `Intersect` with a line for $t \in [0, 1]$.
A parameter is exact where the root is rational or expressible by square roots as `PolynomialRoots` finds them; otherwise only an
isolating interval is returned. `BSplineCurve` offers `Evaluate` (de Boor), `InsertKnot` (Boehm) and `ToBezierPieces` for
rational knots; weights (NURBS) are not supported.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ComputationalGeometryExamples.cs#Curves)]

## Exact vs. approximate

Square roots, $\pi$ and trigonometric functions stay symbolic expressions. `Evaluate` returns an exact `Rational` whenever the
value is rational (Heron's formula for the $3$-$4$-$5$ triangle gives $6$, a cone with $r=3$, $h=4$ has slant height $5$) and
an approximation accurate to $30$ digits (the `EvaluationContext` digits) otherwise. Predicates (`IsParallelTo`, `Contains`,
`IsOnCurve`, quadric membership) are decided exactly; no tolerance is involved. `Point.Evaluate` (distance from the origin) and
`TensorCalculus.VectorNorm` use `RationalMath.Sqrt`.

`Ellipse2D.PerimeterApproximation()` with numbers as semi-axes is a value of an approximating formula and is marked: it
prints after `≈` and `ConstantExpression.IsApproximate` is `true` (with letters the formula itself is returned). A `Rational`
from `Evaluate` carries no mark, so the 30-digit approximations above are not marked there.

### Conventions

A polygon in space is a polygon of a plane only if Newell's normal $n \ne 0$, the first edge $v_1 - v_0 \ne 0$ and all
vertices lie in one plane; otherwise `Contains`, `IsConvex` and `IsSimple` are false (test
`DegenerateSpacePolygons_AreNotConvexSimpleOrContaining`). `Parabola2D` and `Hyperbola2D` return the symbol `∞` for `Area` and
`Perimeter` (the curves are unbounded). Rotated conics are handled by `GeneralConic` in their principal frame (`ToStandardForm`); the
standard classes stay axis-parallel. Conic and quadric coefficients are rational; `FromExpression` reads them from values at
lattice points and checks the degree at three further points. `Circle2D.Contains(x, y)` and friends throw
`InvalidOperationException` when the position cannot be decided; bind the variables with an `EvaluationContext`. Tensors have
rational components, and `RiemannTensor` takes the derivative of the connection from the caller. Solids are formulas (`Solids`).

The sample shows the formerly broken operations (parallel test, Heron and shoelace evaluation, conic `Contains`, tensor
contraction and metric inverse):

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GeometryExamples.cs#GeometryExactness)]

`Point.Create2D` and `Create3D` accept `Rational` coordinates and keep them exact.

## Limitations and known issues

Conics and quadrics have no open limitations: they are analysed exactly for every rational equation (including irrational eigenvalues), and the
conventions above describe the remaining by-design behaviour.

Apollonius' tangency problem (circles touching three given circles) is not implemented.

## See also

* API reference: <xref:AxiomSharp.Geometry.PlaneGeometry>, <xref:AxiomSharp.Geometry.Shapes.GeometricShape>,
  <xref:AxiomSharp.Geometry.ConicSection>, <xref:AxiomSharp.Geometry.GeneralConic>, <xref:AxiomSharp.Geometry.GeneralQuadric>,
  <xref:AxiomSharp.Geometry.Trigonometry>,
  <xref:AxiomSharp.Geometry.Vector3D>, <xref:AxiomSharp.Geometry.Tensor>
* [LinearAlgebra](linear-algebra.md) for matrices, `VectorGeometry` and decompositions
* [Calculus](calculus.md) for vector analysis
* [Core](core.md) for `Expression` and `Rational`
