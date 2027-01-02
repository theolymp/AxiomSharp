# Visualization

`AxiomSharp.Visualization` turns expressions into pictures and text for display: it **renders** an
`Expression` as LaTeX, MathML, SVG, a bitmap or an HTML page (`ExpressionRenderer`), **plots** functions,
parametric curves, contour lines, vector fields and histograms on an in-memory [SkiaSharp](https://github.com/mono/SkiaSharp)
surface (`PlottingEngine`), and generates **self-contained interactive HTML pages** with JavaScript
(`InteractivePlotter`), and draws **2D plots in pure managed code** (`SvgPlot`, `CurveSampler`, `MarchingSquares`,
`Ticks`, `RasterImage`: SVG and PNG without any native library). The module is not a mathematical topic of its own; it visualizes the functions and
curves treated by the other modules (function graphs, parametric curves, level lines, direction fields, histograms).

## Installation / namespaces

```csharp
using AxiomSharp.Visualization;      // PlottingEngine, ExpressionRenderer, InteractivePlotter, SvgPlot, CurveSampler, MarchingSquares, Ticks
using AxiomSharp.Core.Expressions;   // Expression, VariableExpression
using AxiomSharp.Core.NumberSystems; // Rational
```

The package references `AxiomSharp.Core`, `AxiomSharp.Statistics`, `AxiomSharp.AdvancedFunctions` and the
NuGet packages `SkiaSharp` and `System.Drawing.Common`.

> [!IMPORTANT]
> `PlottingEngine`, `InteractivePlotter` and `ExpressionRenderer.RenderToBitmap` need the native library
> `libSkiaSharp`. The `SkiaSharp` package ships it for Windows and macOS only; on Linux add the NuGet package
> `SkiaSharp.NativeAssets.Linux` (or `.NoDependencies`) to the *application* project, otherwise the first call throws
> `DllNotFoundException`. `ToLatex`, `ToMathML`, `ToSVG` and `ToInteractiveHTML` are pure string generators and run anywhere,
> and so does the whole managed plotting part ([Managed 2D plots](#managed-2d-plots-svgplot)).
> The documentation tests reference `SkiaSharp.NativeAssets.Linux.NoDependencies`, so every sample on this page really renders in CI.

## Concepts

### ExpressionRenderer: text formats

`ExpressionRenderer.ToLatex` delegates to `LatexFormatter` of [Core](core.md), the same formatter that produces the formulas in
worked solutions. Fractions become `\frac{p}{q}`, products `\cdot` or juxtaposition, powers `x^{n}`,
square roots `\sqrt{x}`, known functions their operator names (`\sin`, `\ln`), Greek variable names Greek letters and
indices subscripts. Parentheses are added exactly where the precedence of the operators requires them: $-(a+b)$ is
`-\left(a + b\right)`, $a-(b+c)$ is `a - \left(b + c\right)` and $(a+b)c$ keeps the brackets.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VisualizationExamples.cs#LatexParentheses)]

`ToMathML` delegates to `Expression.ToMathMl()` of Core ([LaTeX, Typst and MathML](core.md#latex-typst-and-mathml)): a
`<math>` element built from the same notation tree as `ToLatex`, so parentheses agree, with XML-escaped names; `ToSVG` typesets the expression as a standalone `<svg>` document (variables in italics,
fractions with a bar, raised and smaller exponents, a radical sign for roots, curved parentheses sized to their content; glyph
widths are estimated, so the picture may be slightly wider than necessary); `ToInteractiveHTML` an HTML page that typesets
`$$\displaystyle ...$$` with MathJax and lists the variables of the expression. `RenderToBitmap` draws the
expression with Skia into an `SKBitmap` (font, size, colours and margin are set in `RenderingOptions`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VisualizationExamples.cs#LatexAndMathML)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VisualizationExamples.cs#ExpressionPage)]

### PlottingEngine: coordinate mapping

A `PlottingEngine(width, height)` owns an RGBA surface of $W\times H$ pixels. Every plot method samples
the function and maps a point $(x, y)$ of the domain $[x_{\min}, x_{\max}]\times[y_{\min}, y_{\max}]$ to pixel coordinates inside a
margin of $10\,\%$ on each side:

$$
X = 0.1\,W + \frac{x - x_{\min}}{x_{\max} - x_{\min}}\,(0.8\,W), \qquad
Y = H - 0.1\,H - \frac{y - y_{\min}}{y_{\max} - y_{\min}}\,(0.8\,H).
$$

Methods (each returns a `PlotResult` with `PointCount`, `XRange`, `YRange`, optional `ZRange`,
`FunctionExpression`, `RenderTime`):

| Method | Plots | Sampling |
|---|---|---|
| `PlotFunction` | $y = f(x)$ on $[x_{\min}, x_{\max}]$ | $x_i = x_{\min} + i\,\Delta x$ with $\Delta x = \frac{x_{\max}-x_{\min}}{n-1}$ by `CurveSampler` (split at poles and jumps, see below); the visible $y$ range is `PlotStyle.YMin`..`YMax` (default $[-10, 10]$) or, with `AutoScaleY = true`, the robust automatic range |
| `PlotFunctions` | several $y = f_k(x)$ with a legend; an entry keeps a `LineColor` other than the default, the others get distinct palette colours; the returned $y$ range is the union of all curves | as `PlotFunction` |
| `PlotParametric` | $(x(t), y(t))$, $t \in [t_{\min}, t_{\max}]$ | the axes **are** auto-scaled to the sampled data |
| `PlotPolar` | $r = r(\varphi)$ as $(r\cos\varphi, r\sin\varphi)$ | auto-scaled like `PlotParametric` |
| `PlotContour` | level lines $f(x, y) = c_k$ of $z = f(x,y)$ | grid of `xResolution` $\times$ `yResolution` values, `numContours` levels $c_k = z_{\min} + k\,\frac{z_{\max}-z_{\min}}{m+1}$, $k = 1, \dots, m$, drawn as real lines by marching squares, with colour scale |
| `PlotVectorField` | direction field of $\dot x = f(x,y),\ \dot y = g(x,y)$ | arrows on an `xGrid` $\times$ `yGrid` grid, normalized to length $0.4\min(\Delta x, \Delta y)$ |
| `PlotHistogram` | histogram of `double` data | `bins` equal classes of width $\frac{\max - \min}{\text{bins}}$ |

Function values are computed by `CurveSampler`: compiled to `double` arithmetic with a rounding error bound, and by the
exact evaluator of Core where that bound is not small enough (see
[Compiled and exact evaluation](#compiled-and-exact-evaluation)).
Every plot method takes an optional `EvaluationContext`, which binds parameters
(`a` in $a x^2$) and sets the accuracy of irrational values. A name that is neither plotted variable nor bound in the context
throws `ArgumentException` before anything is drawn. Points where evaluation fails (division by zero, domain errors, overflow)
are skipped, so `PointCount` can be smaller than $n$.
`PlotHistogram` of data whose values are all equal widens the range by $\pm\tfrac12$ so that the bin width is defined; an
empty sequence returns an empty `PlotResult` without drawing.
`SaveToFile` encodes the surface as PNG (default), JPEG or WebP via `SKEncodedImageFormat`; all plots of an
engine are drawn onto the same surface, so use one engine per image.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VisualizationExamples.cs#PlotFunctionToPng)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VisualizationExamples.cs#HistogramAndBitmap)]

#### Vector output: `ExportToSVG`

The engine records every primitive it draws on the raster surface (curve paths, axes, tick marks, text, bars, markers,
arrows) as the corresponding SVG element with the same pixel coordinates, so `ExportToSVG()` (or `SaveSvg(path)`) shows exactly the
plot of the PNG, but scalable and with selectable text. Curves are written as `<path>` elements with the same quadratic smoothing as the
raster drawing. Since the SVG is a record and not a re-render, it contains everything drawn on this engine so far.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VisualizationExamples.cs#SvgExport)]

### Managed 2D plots: SvgPlot

`SvgPlot` builds a plot from series and writes it as a standalone SVG document (`ToSvg`, `SaveSvg`) or rasterizes it
into a managed RGBA image (`ToRaster`, `SavePng`). Nothing in this part needs Skia, so it runs unchanged on Linux.
The plot area is mapped affinely to pixels (left edge $L$, top edge $T$, size $W \times H$; the pixel $y$ axis points down):

$$
X = L + \frac{x - x_{\min}}{x_{\max} - x_{\min}}\,W, \qquad Y = T + \frac{y_{\max} - y}{y_{\max} - y_{\min}}\,H .
$$

The view is the union of the series ranges (or `XRange`/`YRange`); `EqualAspect` widens one axis so that
$\frac{x_{\max}-x_{\min}}{W} = \frac{y_{\max}-y_{\min}}{H}$ (set automatically by `AddPolar`), and `NiceBounds` widens the view to
tick multiples. Every polyline is clipped to the view before it is written (Liang–Barsky: the segment $P + t\,(Q-P)$,
$0 \le t \le 1$, is cut by the four inequalities $x_{\min} \le x \le x_{\max}$, $y_{\min} \le y \le y_{\max}$, each of which
bounds $t$ from one side). The SVG contains a white background, grid lines at the ticks, the axes $x = 0$ and $y = 0$ when they
are visible, the curves (in a clip path), dashed vertical asymptotes, the frame, tick marks with labels, title, axis labels
and a legend (its width is estimated from the glyph count, since the viewer chooses the font that renders the SVG).

#### Nice ticks

For an axis range $[a, b]$ and at most $n$ ticks, the raw step $r = \frac{b - a}{n - 1}$ is written as
$r = f \cdot 10^{e}$ with $1 \le f < 10$; the step $s$ is the smallest of
$1 \cdot 10^{e}$, $2 \cdot 10^{e}$, $5 \cdot 10^{e}$, $10 \cdot 10^{e}$ that is $\ge r$ (the 1-2-5 rule). The ticks are
the multiples $k\,s$ with $\lceil a/s \rceil \le k \le \lfloor b/s \rfloor$; since $s \ge r$ there are at most
$\frac{b-a}{s} + 1 \le n$ of them. `Ticks.Nice` returns the step and the tick values as exact `Rational`s
($s = \tfrac{1}{10}$, not $0.1000000000000000055$) and labels with $\max(0, -e)$ decimals.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PlotGeometryExamples.cs#NiceTicks)]

#### Function graphs with poles and jumps

`CurveSampler.SampleFunction` evaluates $f$ at $n$ equidistant abscissae. Consecutive samples $P_i$, $P_{i+1}$ are compared with the view-normalized
distance

$$
d(P, Q) = \max\left(\frac{|Q_x - P_x|}{w}, \frac{|Q_y - P_y|}{h}\right),
$$

where $w$, $h$ are the width and height of the view. When $d(P_i, P_{i+1}) > J$ (default $J = \tfrac14$) the interval is bisected
and the half with the larger distance is kept:

* if the distance drops below $J/2$, the function is continuous there (only steep), and the curve stays connected;
* if the interval shrinks to the floating-point resolution and the gap remains, there is a break: a **pole** when the gap exceeds
  `PoleRatio` ($1000$) view sizes, a **jump** otherwise.

A pole of even order (such as $1/x^2$, no sign change) is found as a local maximum of the distance from the view that lies more
than two view sizes outside; a ternary search on $[x_{i-1}, x_{i+1}]$ locates it. A sample where $f$ is undefined is probed at
$x_i \pm 10^{-6}\,\Delta x$: equal finite one-sided values make it a **removable** gap (a hole; the curve is not split), very large
values a pole, and otherwise the curve ends there (domain boundary, e.g. $\sqrt{x}$ at $0$). Each branch is extended by the
refined points next to the break, so after clipping it runs to the edge of the view instead of stopping one sample early.

The $y$ range is chosen robustly: with the empirical quantiles $q_l$, $q_h$ of order $0.05$ and $0.95$, it is the full range
$[\min, \max]$ unless $\max - \min > 5\,(q_h - q_l)$; then it is

$$
\left[q_l - \tfrac12 (q_h - q_l),\ q_h + \tfrac12 (q_h - q_l)\right] \cap [\min, \max],
$$

which cuts off the huge values next to a pole. The detected breaks are reported as steps.

The detection only sees samples: a break between two samples is found when they differ by more than $J$ view sizes or one of
them lies far outside the view. Oscillations faster than the sampling (such as $\sin(1/x)$ near $0$) cannot be resolved from
samples, and an undefined region narrower than the sample spacing may be drawn connected; a larger $n$ narrows both.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PlotGeometryExamples.cs#PoleAndJumpDetection)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PlotGeometryExamples.cs#SvgFunctionPlot)]

#### Parametric and polar curves

`SampleParametric` samples $(x(t), y(t))$ with the same break detection (both coordinates enter $d$); `SamplePolar` samples
$r = r(\varphi)$ as the parametric curve $x = r(\varphi)\cos\varphi$, $y = r(\varphi)\sin\varphi$. For curves both view ranges are
automatic.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PlotGeometryExamples.cs#PolarAndParametric)]

#### Contour lines: marching squares

`MarchingSquares.Contours` samples $z = f(x, y)$ on a grid $x_i$, $y_j$ and traces the level set $f(x, y) = c$ cell by cell.
A corner is *high* when its value is $\ge c$. The level line crosses an edge exactly when the edge joins a high and a low corner,
at the linearly interpolated point

$$
P = P_a + t\,(P_b - P_a), \qquad t = \frac{c - f_a}{f_b - f_a} \in [0, 1].
$$

A cell with two crossed edges gets one segment. When the two high corners are diagonally opposite (the two saddle cases) all four
edges are crossed and two pairings are possible; the mean of the four corner values serves as the value at the centre: if it is
high, the high corners are connected through the cell and the segments cut off the two low corners, otherwise they cut off the
two high corners. Cells with an undefined corner are skipped, which leaves a gap of one cell in the line. Segment end points are
identified by the grid edge they lie on, so the segments are joined into polylines (closed ones end at their start) without
comparing floating-point coordinates. A corner whose value equals $c$ is the crossing of both of its edges ($t = 0$ or $t = 1$);
it gets one key for the grid point, so a level line through grid points is joined there, and a piece with both ends at the same
grid point (zero length, for example where $f$ only touches $c$) is dropped.

For a linear $f$ the interpolation is exact. For a smooth $f$ the crossing point $P$ satisfies $|f(P) - c| \le \frac{h^2}{8}\max|f''|$
on an edge of length $h$ (error of linear interpolation); for $f = x^2 + y^2$ and $c = 1$ that is $|r^2 - 1| \le h^2/4$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PlotGeometryExamples.cs#ContourCircle)]

`SvgPlot.AddContours` adds one series per level with colours from blue (low) to red (high).

#### Raster output without native code

`ToRaster` draws the same picture into a `RasterImage`. Grid, axes, frame and ticks are axis-parallel lines drawn by the
digital differential analyser ($\max(|\Delta x|, |\Delta y|)$ equal steps per segment, widened to the stroke width). Curves
are **anti-aliased** (`AntiAlias`, default on): a pixel whose centre has distance $d$ from a segment of width $w$ receives the
coverage

$$
\alpha = \operatorname{clamp}\left(\tfrac{w}{2} + \tfrac12 - d,\ 0,\ 1\right), \qquad
\text{pixel} \leftarrow (1 - \alpha)\,\text{pixel} + \alpha\,\text{colour},
$$

the share of a one-pixel box filter covered by the stroke, so a line through pixel centres is solid and a line halfway
between two rows colours both rows half. **Text** (tick labels, title at double size, axis labels, the $y$ label rotated
upwards, legend; `RasterText`, default on) is drawn with a built-in 5 x 7 pixel bitmap font for the printable ASCII
characters, the Greek alphabet and about 60 symbols (`BitmapFont`, 6 pixels advance per character, integer scaling, no
kerning): ° ± √ ∞ ≤ ≥ ≠ ≈ ≡ ∝ ÷, the superscripts ² ³ ¹ ⁰, the fractions ½ ¼, primes ′ ″, the currency signs € £ ¥, § ‰ …, the
arrows ← → ↑ ↓ ↔ ⇒ ⇔, the operators ∑ ∏ ∫ ∂ ∇, the set symbols ∈ ∉ ⊂ ⊆ ∪ ∩ ∅ and ℕ ℤ ℚ ℝ ℂ, and the logic symbols ∀ ∃ ¬ ∧ ∨. The
minus sign, dashes, the middle dot and the multiplication sign are mapped to ASCII, Greek capitals that look like Latin ones (A, B,
E, ...) to those; a character outside the font (for example a CJK ideograph) appears as `?` in the PNG, while the SVG keeps it. `ToPng` encodes it as PNG: signature, an
`IHDR` chunk (8 bit RGBA), one `IDAT` chunk with the zlib-compressed scanlines (filter type 0, compressed by
`System.IO.Compression.ZLibStream`) and `IEND`, each chunk with its CRC-32.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PlotGeometryExamples.cs#ManagedPng)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PlotGeometryExamples.cs#RasterTextAndAntiAliasing)]

### InteractivePlotter: HTML/JavaScript

`InteractivePlotter` generates a complete HTML document as a string and does no drawing itself:
function values are sampled in C# (500 points in 2D, a $50 \times 50$ grid in 3D) and handed to JavaScript
(Chart.js for 2D, Plotly for 3D); the formula is typeset with MathJax. Undefined values (poles, $\sqrt{x}$ for $x \lt 0$)
are written as `null` and leave a gap in the curve.

| Method | Page |
|---|---|
| `CreateInteractivePlot` | 2D plot $y = f(x)$ with range, resolution and line-width controls, zoom, pan, PNG export and statistics of the samples |
| `CreateInteractive3DPlot` | surface $z = f(x, y)$ with range controls, wireframe and contour lines |
| `CreateParameterExplorer` | $y = f(x; p_1, \dots, p_k)$ with one slider `(min, max, initial)` per parameter, and an animation that sweeps a chosen parameter back and forth between its bounds |
| `CreateFunctionComparison` | several named, coloured functions with check boxes, their intersection points and sampled ranges |

**Evaluation in the browser.** `JavaScriptTranslator.Translate(f)` turns an expression into a JavaScript expression in
IEEE double arithmetic: the operators, powers and the functions of Core's function registry (roots, `abs`, `sign`, `floor`,
`ceil`, `exp`, the logarithms, the trigonometric and hyperbolic functions and their inverses, $\pi$, $e$) map to `Math`
functions; variables are read as `v["x"]` with the name written as a JSON string literal, so no name can break the script.
The impulse functions (`heaviside`/`step`, `rect`, `kronecker`, `delta`) and the special functions of AdvancedFunctions are
evaluated by the page's runtime `AX` in double precision: $\Gamma$ by the Lanczos approximation ($g = 7$, nine coefficients)
with the reflection $\Gamma(x)\Gamma(1-x) = \pi/\sin\pi x$ for $x \lt \tfrac12$, $\ln\Gamma$ likewise, $\psi$ by the
recurrence $\psi(x) = \psi(x+1) - 1/x$ up to $x \ge 12$ and the asymptotic series, $\operatorname{erf}$ by its Maclaurin series
for $\lvert x\rvert \lt 2.5$ and $\operatorname{erfc}$ by its continued fraction beyond, $\zeta(s)$ by the accelerated alternating
series
$$
\zeta(s) = \frac{-1}{d_n\,(1 - 2^{1-s})}\sum_{k=0}^{n-1} \frac{(-1)^k (d_k - d_n)}{(k+1)^s}, \qquad
d_k = n\sum_{i=0}^{k}\frac{(n+i-1)!\,4^i}{(n-i)!\,(2i)!}, \quad n = 32,
$$
for $s \ge \tfrac12$ and the functional equation $\zeta(s) = 2^s\pi^{s-1}\sin\frac{\pi s}{2}\,\Gamma(1-s)\,\zeta(1-s)$ below,
$K(k)$ and $E(k)$ by the arithmetic-geometric mean, and the Bessel functions by their integral representations
$$
J_n(x) = \frac1\pi\int_0^\pi \cos(n\tau - x\sin\tau)\,d\tau, \qquad
I_n(x) = \frac1\pi\int_0^\pi e^{x\cos\tau}\cos n\tau\,d\tau, \qquad
K_n(x) = \int_0^\infty e^{-x\cosh t}\cosh nt\,dt,
$$
$$
Y_n(x) = \frac1\pi\int_0^\pi \sin(x\sin\tau - n\tau)\,d\tau - \frac1\pi\int_0^\infty \bigl(e^{nt} + (-1)^n e^{-nt}\bigr)e^{-x\sinh t}\,dt .
$$
The integrands of $J_n$ and $I_n$ are even and $2\pi$-periodic, so the trapezoidal rule with $\lceil\lvert x\rvert\rceil + n + 32$
nodes converges geometrically; $K_n$ uses the trapezoidal rule with step $\tfrac1{32}$ on the double-exponentially decaying
integrand, and $Y_n$ the composite 8-point Gauss–Legendre rule. A test runs the runtime under Node.js and compares it with Core's
evaluation to $10^{-12}$ relative. A
power $x^{p/q}$ with a constant exponent and odd $q$ is the real root $-\lvert x\rvert^{p/q}$ (odd $p$) or
$\lvert x\rvert^{p/q}$ (even $p$) for $x \lt 0$, as in the exact evaluation (`Math.pow` would give `NaN`). The parameter explorer
needs a translation (it evaluates $f$ for every slider position) and throws `NotSupportedException` for a function without
one (a user function registered only in C#); the 2D and 3D
plots re-sample a translated function in the browser when the range or the resolution changes and otherwise keep the C# samples
and only rescale. In the comparison page an intersection of $f_i$ and $f_j$ is a sign change of $f_i - f_j$ between two samples,
refined by 60 bisection steps; a sign change across a pole, where $\lvert f_i - f_j\rvert$ does not become small, is discarded.

`InteractiveOptions` controls size (`Width`, `Height`), `EnableZoom` and `EnablePan` (the Chart.js zoom plugin),
`ShowGrid`, `ShowAxes` (axes through the origin or at the edges), `EnableExport` (export buttons), `EnableAnimation`
(the explorer's animation controls) and `Theme` (`PlotTheme.Light` or `PlotTheme.Dark`). The pages load their scripts (MathJax 3.2.2,
Chart.js 4.4.1, chartjs-plugin-zoom 2.0.1 with Hammer.js 2.0.8, Plotly 2.35.2, all with pinned versions) from public CDNs, so
viewing them requires internet access. Titles, names and labels are HTML-encoded, numbers are written in the invariant culture,
and colours that are not plain CSS colour tokens are replaced by black.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/VisualizationExamples.cs#InteractiveHtml)]

#### Compiled and exact evaluation

`SamplingOptions.Evaluation` is `CurveEvaluation.Compiled` by default. The expression is compiled to the `double`
operations of `Compile<double>`, and every intermediate value carries a first-order bound of its rounding error,
$\varepsilon_{f(a)} = |f'(a)|\,\varepsilon_a + u\,|f(a)|$ with the unit roundoff $u$. A point whose bound exceeds
$10^{-12}$ relative ($10^{-9}$ for $|y| > 10^3$), or whose domain edge or step cannot be decided, is computed exactly
instead; so cancellation such as $(x+1)^2 - x^2 - 2x$ and values next to a pole are as good as before. Functions without a
compiled form (user functions, also with a floating-point version) are evaluated exactly throughout. A value that certainly
exceeds the range of `double`, such as $e^{1/\tan x}$ next to $x = 0$, is undefined in both ways; the compiled one decides it
without an exact evaluation. Where the bound is too large and an exponential of more than $10^5$ occurs, the compiled way
also gives an undefined value, because the exact number would have tens of thousands of digits.

`CurveEvaluation.Exact` evaluates every sample at the exact rational value $m \cdot 2^{e}$ of the abscissa with the digits
of the `EvaluationContext`. The work per point is bounded: where an exponential, a power, `sinh` or `cosh` would exceed
about $e^{5000}$, or the argument of `gamma` or `factorial` 1000, the curve has a gap (also where such a number would
cancel again, as in $e^{10^4}/e^{10^4}$); $e^{1/\tan x}$ next to 0 is such a place. Other functions are not bounded, user
functions among them. Measured on one machine (.NET 10, 400 points, Release, median of 9):

| $f$ | Exact | Compiled |
|---|---|---|
| $\sin x \, e^{-x^2/10}$ | 16.9 ms, 1 095 kB | 0.32 ms, 73 kB |
| $\sin(x)/x$ | 10.3 ms, 737 kB | 0.35 ms, 70 kB |
| $1/(x^2-2)$ (two poles) | 5.1 ms, 615 kB | 1.6 ms, 219 kB |
| $\tan x$ | 17.3 ms, 1 503 kB | 0.23 ms, 76 kB |
| $\sqrt{1-x^2}$ | 5.7 ms, 1 329 kB | 0.24 ms, 45 kB |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/PlotGeometryExamples.cs#CurveEvaluation)]

## Codes and modulation

`CommunicationPlots` draws the tree of a Huffman code (`Tree`), a trellis with its surviving and chosen paths
(`Trellis`), a constellation with seeded noise (`Scatter`), bit error rate curves (`ErrorRates`) and an eye diagram
(`Eye`). The first two return SVG text, the others an `SvgPlot`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CommunicationExamples.cs#Modulation)]

## Exact vs. approximate

Plotting is purely numerical: samples and pixel positions are `double` (`SvgPlot`) or `float` (Skia).
Tick steps and tick values are exact `Rational`s; polar coordinates use `Math.Cos`/`Math.Sin`. LaTeX, MathML and SVG output is symbolic (rational constants are printed
as fractions). Nothing in this module returns exact values for further computation.

## Limitations and known issues

No open gaps are known. The properties that follow from sampling, from the optional native library and from the viewer
choosing the font are described in the sections above (native Skia under *Installation*, glyph widths under
*ExpressionRenderer* and *SvgPlot*, the resolution of the break detection under *Function graphs with poles and jumps*).

- Code trees are drawn up to 256 leaves, trellises up to 64 states and 100 steps.

## See also

* <xref:AxiomSharp.Visualization.SvgPlot>, <xref:AxiomSharp.Visualization.CurveSampler>, <xref:AxiomSharp.Visualization.MarchingSquares>,
  <xref:AxiomSharp.Visualization.Ticks>, <xref:AxiomSharp.Visualization.RasterImage>, <xref:AxiomSharp.Visualization.PlotGeometry>
* <xref:AxiomSharp.Visualization.PlottingEngine>, <xref:AxiomSharp.Visualization.ExpressionRenderer>,
  <xref:AxiomSharp.Visualization.InteractivePlotter>, <xref:AxiomSharp.Visualization.JavaScriptTranslator>, <xref:AxiomSharp.Visualization.PlottingOptions>,
  <xref:AxiomSharp.Visualization.PlotStyle>, <xref:AxiomSharp.Visualization.PlotResult>,
  <xref:AxiomSharp.Visualization.RenderingOptions>, <xref:AxiomSharp.Visualization.InteractiveOptions>
* Related modules: [Core](core.md) (expressions, `Rational`), [Statistics](statistics.md) (distributions to plot),
  [Calculus](calculus.md) (functions and series to plot).
