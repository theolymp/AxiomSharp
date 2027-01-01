using System.Collections.Immutable;
using System.Runtime.InteropServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.NumericalAnalysis.ExactLinearAlgebra;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>
/// Interpolation methods: polynomial, spline, Chebyshev, barycentric and rational interpolation.
/// </summary>
/// <remarks>
/// Interpolating polynomials are returned as symbolic <see cref="Expression"/>s in the variable <c>x</c> (or the
/// variable passed in); evaluate them with <c>Evaluate(x.Is(value))</c>. All coefficients are exact
/// <see cref="Rational"/>s. Every construction reports its steps through <see cref="Steps"/>.
/// </remarks>
public static partial class Interpolation
{
    /// <summary>
    /// Polynomial interpolation result
    /// </summary>
    /// <remarks>
    /// <c>Polynomial</c> is the interpolant in the given variable. <c>Coefficients</c> are the monomial coefficients
    /// $a_0,a_1,\dots$ with $P=\sum a_kx^k$ for Lagrange, Hermite and Chebyshev interpolation, the divided differences
    /// $f[x_0,\dots,x_k]$ for Newton interpolation, and $p_0,\dots,p_m,q_0,\dots,q_n$ for rational interpolation.
    /// </remarks>
    public partial record InterpolationResult(
        Expression Polynomial,
        Rational[] Coefficients,
        InterpolationMethod Method)
    {
        /// <summary>The method as readable text.</summary>
        public string Description { get => _description ?? Method.Describe(); init => _description = value; }

        private readonly string? _description;
    }

    private static Expression C(Rational r) => Expression.Constant(r);

    private static void CheckNodes(Rational[] x, Rational[] y)
    {
        if (x.Length != y.Length)
        {
            throw new ArgumentException("X and Y arrays must have same length");
        }

        for (int i = 0; i < x.Length; i++)
        {
            for (int j = i + 1; j < x.Length; j++)
            {
                if (x[i] == x[j])
                {
                    throw new ArgumentException("The nodes must be distinct", nameof(x));
                }
            }
        }
    }

    private static Expression FromMonomials(Rational[] a, Expression x)
    {
        Expression result = C(a[^1]);
        for (int i = a.Length - 2; i >= 0; i--)
        {
            result = result * x + C(a[i]);
        }

        return result;
    }

    private static string Poly(Rational[] a, string v = "x")
    {
        var terms = new List<string>();
        for (int i = a.Length - 1; i >= 0; i--)
        {
            if (!a[i].IsZero)
            {
                terms.Add($"{NumericHelpers.Fmt(a[i])}{(i == 0 ? "" : i == 1 ? v : $"{v}^{{{i}}}")}");
            }
        }

        return terms.Count == 0 ? "0" : string.Join(" + ", terms);
    }

    // ------------------------------------------------------------------ Lagrange

    /// <summary>
    /// Lagrange interpolation
    /// </summary>
    /// <remarks>
    /// $P(x)=\sum_{i=0}^{n-1}y_i\prod_{j\ne i}\frac{x-x_j}{x_i-x_j}$ (distinct nodes required). <c>Polynomial</c> is in Lagrange form,
    /// <c>Coefficients</c> holds the monomial coefficients of $P$ in ascending order.
    /// </remarks>
    /// <param name="xValues">The distinct nodes $x_i$.</param>
    /// <param name="yValues">The values $y_i$.</param>
    /// <param name="variable">Variable of the result polynomial (default <c>x</c>).</param>
    public static InterpolationResult LagrangeInterpolation(
        Rational[] xValues,
        Rational[] yValues,
        Expression? variable = null)
    {
        CheckNodes(xValues, yValues);
        int n = xValues.Length;
        var x = variable ?? new VariableExpression("x");
        Expression polynomial = C(Rational.Zero);
        var monomial = AxiomSharp.Core.Algebra.Polynomial.Of();

        for (int i = 0; i < n; i++)
        {
            Expression li = C(Rational.One);
            var basis = AxiomSharp.Core.Algebra.Polynomial.Of(1);
            var denominator = Rational.One;
            for (int j = 0; j < n; j++)
            {
                if (i == j)
                {
                    continue;
                }

                li = li * ((x - C(xValues[j])) / C(xValues[i] - xValues[j]));
                basis *= AxiomSharp.Core.Algebra.Polynomial.Of(-xValues[j], 1);
                denominator *= xValues[i] - xValues[j];
            }
            polynomial = polynomial + C(yValues[i]) * li;
            var scale = yValues[i] / denominator;
            monomial += scale * basis;
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Basis polynomial $\\ell_{{{i}}}$ (equal to $1$ at $x_{{{i}}}$ and $0$ at the other nodes), weight $y_{{{i}}}$",
                    $"y_{{{i}}}\\,\\ell_{{{i}}}(x) = {Poly(Padded(scale * basis, basis.Coefficients.Length))}", rule: "Lagrange form");
            }
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Sum of all terms", $"P(x) = {Poly(Padded(monomial, Math.Max(n, 1)))}");
        }

        return new InterpolationResult(polynomial, Padded(monomial, n)[..n], InterpolationMethod.Lagrange);
    }

    // ------------------------------------------------------------------ Newton

    /// <summary>
    /// Newton's divided differences interpolation
    /// </summary>
    /// <remarks>
    /// Newton form $P(x)=\sum_{k=0}^{n-1}f[x_0,\dots,x_k]\prod_{j=0}^{k-1}(x-x_j)$; <c>Coefficients</c> holds the divided differences $f[x_0,\dots,x_k]$.
    /// </remarks>
    public static InterpolationResult NewtonInterpolation(
        Rational[] xValues,
        Rational[] yValues,
        Expression? variable = null)
    {
        CheckNodes(xValues, yValues);
        int n = xValues.Length;
        var table = Zeros(n, n);
        for (int i = 0; i < n; i++)
        {
            table[i, 0] = yValues[i];
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Divided differences", @"f[x_i,\dots,x_{i+k}] = \frac{f[x_{i+1},\dots,x_{i+k}] - f[x_i,\dots,x_{i+k-1}]}{x_{i+k}-x_i}", rule: "Newton's divided differences");
        }

        for (int j = 1; j < n; j++)
        {
            for (int i = 0; i < n - j; i++)
            {
                table[i, j] = (table[i + 1, j - 1] - table[i, j - 1]) / (xValues[i + j] - xValues[i]);
            }

            if (Steps.IsRecording)
            {
                NumericHelpers.Value($"Divided difference of order {j}", $"f[x_0,\\dots,x_{{{j}}}]", table[0, j]);
            }
        }

        var x = variable ?? new VariableExpression("x");
        Expression polynomial = C(table[0, 0]);
        Expression product = C(Rational.One);
        for (int i = 1; i < n; i++)
        {
            product = product * (x - C(xValues[i - 1]));
            polynomial = polynomial + C(table[0, i]) * product;
        }

        var coefficients = new Rational[n];
        for (int i = 0; i < n; i++)
        {
            coefficients[i] = table[0, i];
        }

        return new InterpolationResult(polynomial, coefficients, InterpolationMethod.Newton);
    }

    // ------------------------------------------------------------------ Hermite

    /// <summary>
    /// Hermite interpolation (with derivatives)
    /// </summary>
    /// <remarks>
    /// The unique polynomial of degree $\le 2n-1$ with $H(x_i)=y_i$ and $H'(x_i)=y_i'$, computed by divided differences on the doubled nodes
    /// $x_0,x_0,x_1,x_1,\dots$ (where $f[x_i,x_i]=y_i'$). <c>Coefficients</c> holds the monomial coefficients.
    /// </remarks>
    public static InterpolationResult HermiteInterpolation(
        Rational[] xValues,
        Rational[] yValues,
        Rational[] derivatives,
        Expression? variable = null)
    {
        if (xValues.Length != yValues.Length || xValues.Length != derivatives.Length)
        {
            throw new ArgumentException("All arrays must have same length");
        }

        CheckNodes(xValues, yValues);
        int n = xValues.Length;
        int m = 2 * n;
        var z = new Rational[m];
        var q = Zeros(m, m);
        for (int i = 0; i < n; i++)
        {
            z[2 * i] = z[2 * i + 1] = xValues[i];
            q[2 * i, 0] = q[2 * i + 1, 0] = yValues[i];
            q[2 * i + 1, 1] = derivatives[i];
            if (i > 0)
            {
                q[2 * i, 1] = (q[2 * i, 0] - q[2 * i - 1, 0]) / (z[2 * i] - z[2 * i - 1]);
            }
        }
        for (int j = 2; j < m; j++)
        {
            for (int i = j; i < m; i++)
            {
                q[i, j] = (q[i, j - 1] - q[i - 1, j - 1]) / (z[i] - z[i - j]);
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Divided differences on the doubled nodes; for equal nodes $f[x_i,x_i]=y_i'$", @"z = (x_0,x_0,x_1,x_1,\dots)", rule: "Hermite interpolation");
        }

        var x = variable ?? new VariableExpression("x");
        Expression polynomial = C(q[0, 0]);
        Expression product = C(Rational.One);
        var basis = AxiomSharp.Core.Algebra.Polynomial.Of(1);
        var monomial = AxiomSharp.Core.Algebra.Polynomial.Of(q[0, 0]);
        for (int i = 1; i < m; i++)
        {
            product = product * (x - C(z[i - 1]));
            basis *= AxiomSharp.Core.Algebra.Polynomial.Of(-z[i - 1], 1);
            polynomial = polynomial + C(q[i, i]) * product;
            monomial += q[i, i] * basis;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Hermite polynomial", $"H(x) = {Poly(Padded(monomial, m))}");
        }

        return new InterpolationResult(polynomial, Padded(monomial, m), InterpolationMethod.Hermite);
    }

    // ------------------------------------------------------------------ splines

    /// <summary>
    /// Cubic spline interpolation
    /// </summary>
    /// <remarks>
    /// On each $[x_i,x_{i+1}]$ the piece $S_i(x)=a_i+b_i(x-x_i)+c_i(x-x_i)^2+d_i(x-x_i)^3$ is a cubic with $S$, $S'$, $S''$ continuous at the interior nodes.
    /// The coefficients $c_i$ solve a tridiagonal system (solved exactly by the Thomas algorithm); the boundary condition is natural ($S''=0$ at both ends) or clamped (prescribed slopes).
    /// </remarks>
    public static partial class CubicSpline
    {
        /// <summary>
        /// One spline piece $S(x)=A+B\,t+C\,t^2+D\,t^3$ with $t=x-x_{\mathrm{start}}$ on $[x_{\mathrm{start}},x_{\mathrm{end}}]$.
        /// </summary>
        public record SplineSegment(
            Rational A, Rational B, Rational C, Rational D,
            Rational XStart, Rational XEnd)
        {
            /// <summary>The piece as polynomial in <paramref name="x"/>: $A+B(x-x_s)+C(x-x_s)^2+D(x-x_s)^3$.</summary>
            public Expression ToExpression(Expression x)
            {
                var t = x - Expression.Constant(XStart);
                return Expression.Constant(A) + Expression.Constant(B) * t + Expression.Constant(C) * t * t + Expression.Constant(D) * t * t * t;
            }
        }

        /// <summary>
        /// Result of a spline construction: the polynomial pieces and the boundary condition
        /// (<c>"Natural"</c>, <c>"Clamped"</c> or <c>"Linear"</c>).
        /// </summary>
        public partial record SplineResult(
            SplineSegment[] Segments,
            SplineBoundary BoundaryCondition);

        private static void Check(Rational[] x, Rational[] y)
        {
            if (x.Length != y.Length)
            {
                throw new ArgumentException("X and Y arrays must have same length");
            }

            if (x.Length < 2)
            {
                throw new ArgumentException("At least two nodes are required");
            }

            for (int i = 1; i < x.Length; i++)
            {
                if (x[i] <= x[i - 1])
                {
                    throw new ArgumentException("The nodes must be strictly increasing", nameof(x));
                }
            }
        }

        private static SplineResult Build(Rational[] x, Rational[] y, Rational? slopeStart, Rational? slopeEnd)
        {
            Check(x, y);
            int n = x.Length - 1;
            var h = new Rational[n];
            var delta = new Rational[n];
            for (int i = 0; i < n; i++)
            {
                h[i] = x[i + 1] - x[i];
                delta[i] = (y[i + 1] - y[i]) / h[i];
            }

            // Tridiagonal system  lower[i] c[i-1] + diag[i] c[i] + upper[i] c[i+1] = rhs[i]
            var lower = Zeros(n + 1);
            var diag = Zeros(n + 1);
            var upper = Zeros(n + 1);
            var rhs = Zeros(n + 1);
            if (slopeStart is { } s0)
            {
                diag[0] = 2 * h[0]; upper[0] = h[0]; rhs[0] = 3 * (delta[0] - s0);
            }
            else
            {
                diag[0] = Rational.One;
            }

            if (slopeEnd is { } s1)
            {
                lower[n] = h[n - 1]; diag[n] = 2 * h[n - 1]; rhs[n] = 3 * (s1 - delta[n - 1]);
            }
            else
            {
                diag[n] = Rational.One;
            }

            for (int i = 1; i < n; i++)
            {
                lower[i] = h[i - 1];
                diag[i] = 2 * (h[i - 1] + h[i]);
                upper[i] = h[i];
                rhs[i] = 3 * (delta[i] - delta[i - 1]);
            }
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Continuity of $S'$ and $S''$ at the interior nodes gives a tridiagonal system for $c_i$",
                    @"h_{i-1}c_{i-1} + 2(h_{i-1}+h_i)c_i + h_i c_{i+1} = 3\left(\frac{y_{i+1}-y_i}{h_i} - \frac{y_i-y_{i-1}}{h_{i-1}}\right)", rule: "cubic spline");
                Steps.Add(slopeStart is null ? "Natural boundary condition: $c_0 = c_n = 0$" : "Clamped boundary condition: prescribed end slopes");
            }

            // Thomas algorithm (forward elimination, back substitution), exact
            var cp = Zeros(n + 1);
            var dp = Zeros(n + 1);
            cp[0] = upper[0] / diag[0];
            dp[0] = rhs[0] / diag[0];
            for (int i = 1; i <= n; i++)
            {
                var denom = diag[i] - lower[i] * cp[i - 1];
                cp[i] = upper[i] / denom;
                dp[i] = (rhs[i] - lower[i] * dp[i - 1]) / denom;
            }
            var c = Zeros(n + 1);
            c[n] = dp[n];
            for (int i = n - 1; i >= 0; i--)
            {
                c[i] = dp[i] - cp[i] * c[i + 1];
            }

            var segments = new SplineSegment[n];
            for (int i = 0; i < n; i++)
            {
                var b = delta[i] - h[i] * (2 * c[i] + c[i + 1]) / 3;
                var d = (c[i + 1] - c[i]) / (3 * h[i]);
                segments[i] = new SplineSegment(y[i], b, c[i], d, x[i], x[i + 1]);
                if (Steps.IsRecording)
                {
                    using (Steps.Section($"Piece {i + 1} on [{NumericHelpers.Fmt(x[i])}, {NumericHelpers.Fmt(x[i + 1])}]"))
                    {
                        Steps.AddFormula("Coefficients", $"a={NumericHelpers.Fmt(y[i])},\\ b={NumericHelpers.Fmt(b)},\\ c={NumericHelpers.Fmt(c[i])},\\ d={NumericHelpers.Fmt(d)}");
                    }
                }
            }
            return new SplineResult(segments, slopeStart is null ? SplineBoundary.Natural : SplineBoundary.Clamped);
        }

        /// <summary>
        /// Natural cubic spline (second derivatives = 0 at endpoints)
        /// </summary>
        /// <remarks>
        /// Solves the tridiagonal system for $c_i$ exactly, $c_0=c_n=0$, $b_i=\frac{y_{i+1}-y_i}{h_i}-\frac{h_i(2c_i+c_{i+1})}{3}$, $d_i=\frac{c_{i+1}-c_i}{3h_i}$.
        /// </remarks>
        public static SplineResult NaturalSpline(Rational[] xValues, Rational[] yValues) =>
            Build(xValues, yValues, null, null);

        /// <summary>
        /// Clamped cubic spline (prescribed first derivatives at both ends)
        /// </summary>
        /// <remarks>
        /// As <see cref="NaturalSpline"/>, but with $S'(x_0)=s_0$ and $S'(x_n)=s_n$; the end equations are
        /// $2h_0c_0+h_0c_1=3\left(\frac{y_1-y_0}{h_0}-s_0\right)$ and $h_{n-1}c_{n-1}+2h_{n-1}c_n=3\left(s_n-\frac{y_n-y_{n-1}}{h_{n-1}}\right)$.
        /// A cubic is reproduced exactly if the slopes are those of that cubic.
        /// </remarks>
        public static SplineResult ClampedSpline(Rational[] xValues, Rational[] yValues, Rational slopeAtStart, Rational slopeAtEnd) =>
            Build(xValues, yValues, slopeAtStart, slopeAtEnd);

        private static SplineSegment Find(SplineResult spline, Rational x)
        {
            var segs = spline.Segments;
            if (x <= segs[0].XStart)
            {
                return segs[0];
            }

            foreach (var s in segs)
            {
                if (x <= s.XEnd)
                {
                    return s;
                }
            }

            return segs[^1];
        }

        /// <summary>
        /// Evaluate spline at given point
        /// </summary>
        /// <remarks>
        /// Inside the data range the cubic piece is evaluated exactly. Outside it the spline is continued by the tangent line at the nearest end node (continuous and with continuous slope).
        /// </remarks>
        public static Rational Evaluate(SplineResult spline, Rational x)
        {
            var first = spline.Segments[0];
            var last = spline.Segments[^1];
            if (x < first.XStart)
            {
                return first.A + first.B * (x - first.XStart);
            }

            if (x > last.XEnd)
            {
                var h = last.XEnd - last.XStart;
                var yEnd = last.A + h * (last.B + h * (last.C + h * last.D));
                return yEnd + EvaluateDerivative(spline, last.XEnd) * (x - last.XEnd);
            }
            var s = Find(spline, x);
            var t = x - s.XStart;
            return s.A + t * (s.B + t * (s.C + t * s.D));
        }

        /// <summary>First or second derivative of the spline at $x$ ($S'$ or $S''$; zero second derivative outside the range).</summary>
        public static Rational EvaluateDerivative(SplineResult spline, Rational x, int order = 1)
        {
            if (order is < 1 or > 2)
            {
                throw new ArgumentOutOfRangeException(nameof(order));
            }

            var first = spline.Segments[0];
            var last = spline.Segments[^1];
            if (order == 2 && (x < first.XStart || x > last.XEnd))
            {
                return Rational.Zero;
            }

            var s = x < first.XStart ? first : x > last.XEnd ? last : Find(spline, x);
            var t = x < first.XStart ? Rational.Zero : x > last.XEnd ? last.XEnd - last.XStart : x - s.XStart;
            return order == 1 ? s.B + t * (2 * s.C + 3 * s.D * t) : 2 * s.C + 6 * s.D * t;
        }

        /// <summary>Exact integral of the spline over $[a,b]$ within its range.</summary>
        public static Rational Integrate(SplineResult spline, Rational a, Rational b)
        {
            if (b < a)
            {
                return -Integrate(spline, b, a);
            }

            var total = Rational.Zero;
            foreach (var s in spline.Segments)
            {
                var lo = a > s.XStart ? a : s.XStart;
                var hi = b < s.XEnd ? b : s.XEnd;
                if (hi <= lo)
                {
                    continue;
                }

                Rational F(Rational x)
                {
                    var t = x - s.XStart;
                    return t * (s.A + t * (s.B / 2 + t * (s.C / 3 + t * s.D / 4)));
                }
                total += F(hi) - F(lo);
            }
            return total;
        }
    }

    /// <summary>
    /// Piecewise linear interpolation through the nodes (a spline of degree 1).
    /// </summary>
    /// <remarks>Evaluate and integrate it with <see cref="CubicSpline.Evaluate"/> and <see cref="CubicSpline.Integrate"/> (outside the range it continues along the end segments).</remarks>
    public static CubicSpline.SplineResult LinearSplineInterpolation(Rational[] xValues, Rational[] yValues)
    {
        if (xValues.Length != yValues.Length)
        {
            throw new ArgumentException("X and Y arrays must have same length");
        }

        if (xValues.Length < 2)
        {
            throw new ArgumentException("At least two nodes are required");
        }

        var segments = new CubicSpline.SplineSegment[xValues.Length - 1];
        for (int i = 0; i < segments.Length; i++)
        {
            if (xValues[i + 1] <= xValues[i])
            {
                throw new ArgumentException("The nodes must be strictly increasing", nameof(xValues));
            }

            segments[i] = new CubicSpline.SplineSegment(yValues[i], (yValues[i + 1] - yValues[i]) / (xValues[i + 1] - xValues[i]),
                Rational.Zero, Rational.Zero, xValues[i], xValues[i + 1]);
        }
        return new CubicSpline.SplineResult(segments, SplineBoundary.Linear);
    }

    // ------------------------------------------------------------------ barycentric

    /// <summary>
    /// Barycentric form of the interpolation polynomial: $P(x)=\dfrac{\sum_j \frac{w_j}{x-x_j}y_j}{\sum_j\frac{w_j}{x-x_j}}$ with $w_j=\prod_{k\ne j}(x_j-x_k)^{-1}$.
    /// </summary>
    public sealed partial record BarycentricInterpolant(ImmutableArray<Rational> Nodes, ImmutableArray<Rational> Values, ImmutableArray<Rational> Weights)
    {
        /// <summary>Evaluates in $O(n)$ operations (returns the data value exactly at a node).</summary>
        public Rational Evaluate(Rational x)
        {
            var num = Rational.Zero;
            var den = Rational.Zero;
            for (int j = 0; j < Nodes.Length; j++)
            {
                var d = x - Nodes[j];
                if (d.IsZero)
                {
                    return Values[j];
                }

                var t = Weights[j] / d;
                num += t * Values[j];
                den += t;
            }
            return num / den;
        }
    }

    /// <summary>Barycentric interpolation: $O(n^2)$ set-up, $O(n)$ evaluation, exact.</summary>
    /// <param name="xValues">The distinct nodes.</param>
    /// <param name="yValues">The values.</param>
    public static BarycentricInterpolant BarycentricInterpolation(Rational[] xValues, Rational[] yValues)
    {
        CheckNodes(xValues, yValues);
        var w = new Rational[xValues.Length];
        for (int j = 0; j < w.Length; j++)
        {
            var p = Rational.One;
            for (int k = 0; k < w.Length; k++)
            {
                if (k != j)
                {
                    p *= xValues[j] - xValues[k];
                }
            }

            w[j] = Rational.One / p;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Barycentric weights", @"w_j = \prod_{k\ne j}\frac{1}{x_j-x_k}", rule: "barycentric formula");
        }

        return new BarycentricInterpolant([.. xValues], [.. yValues], ImmutableCollectionsMarshal.AsImmutableArray(w));
    }

    // ------------------------------------------------------------------ Chebyshev

    /// <summary>
    /// The $n+1$ Chebyshev nodes $x_i=\frac{a+b}{2}+\frac{b-a}{2}\cos\frac{(2i+1)\pi}{2(n+1)}$ on $[a,b]$, $i=0,\dots,n$ (decreasing).
    /// </summary>
    /// <remarks>The cosines are evaluated with <see cref="RationalMath"/> to <paramref name="context"/> accuracy (default 30 digits).</remarks>
    public static Rational[] ChebyshevNodes(Rational a, Rational b, int n, EvaluationContext? context = null)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        int digits = (context ?? EvaluationContext.Empty).Digits;
        int bits = NumericHelpers.Bits(context);
        var pi = RationalMath.Pi(digits + 5);
        var nodes = new Rational[n + 1];
        for (int i = 0; i <= n; i++)
        {
            var angle = pi * new Rational(2 * i + 1, 2 * (n + 1));
            var cos = RationalMath.Cos(angle, digits + 5);
            nodes[i] = NumericHelpers.Limit((b - a) / 2 * cos + (a + b) / 2, bits);
        }
        return nodes;
    }

    /// <summary>
    /// Chebyshev interpolation
    /// </summary>
    /// <remarks>
    /// Interpolates $f$ at the Chebyshev nodes (see <see cref="ChebyshevNodes"/>), which minimise the factor $\max|\prod(x-x_i)|=2\left(\frac{b-a}{4}\right)^{n+1}$ of the error
    /// $f(x)-P(x)=\frac{f^{(n+1)}(\xi)}{(n+1)!}\prod(x-x_i)$ and avoid the Runge phenomenon of equidistant nodes. The nodes are rational approximations (accuracy from <paramref name="context"/>), so the polynomial interpolates the values at these nodes exactly.
    /// </remarks>
    public static InterpolationResult ChebyshevInterpolation(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int n,
        EvaluationContext? context = null)
    {
        var xs = ChebyshevNodes(a, b, n, context);
        var ys = xs.Select(function).ToArray();
        NumericHelpers.Values("Chebyshev nodes", "x", xs);
        var r = LagrangeInterpolation(xs, ys);
        return r with { Method = InterpolationMethod.Chebyshev };
    }

    /// <summary>Chebyshev interpolation of a symbolic function.</summary>
    public static InterpolationResult ChebyshevInterpolation(
        Expression function,
        Expression variable,
        Rational a,
        Rational b,
        int n,
        EvaluationContext? context = null) =>
        ChebyshevInterpolation(NumericHelpers.Func1(function, variable, context), a, b, n, context);

    // ------------------------------------------------------------------ Padé and rational interpolation

    /// <summary>
    /// Coefficients $p_0..p_m$ and $q_0..q_n$ ($q_0=1$) of the $[m/n]$ Padé approximant of a power series.
    /// </summary>
    /// <param name="taylorCoefficients">$c_0,c_1,\dots,c_{m+n}$ of the series $\sum c_kx^k$.</param>
    /// <param name="numeratorDegree">$m$.</param>
    /// <param name="denominatorDegree">$n$.</param>
    /// <exception cref="InvalidOperationException">The Padé system is singular (the approximant of this type does not exist).</exception>
    public static (Rational[] Numerator, Rational[] Denominator) PadeCoefficients(
        Rational[] taylorCoefficients, int numeratorDegree, int denominatorDegree)
    {
        int m = numeratorDegree, n = denominatorDegree;
        if (m < 0 || n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(numeratorDegree));
        }

        if (taylorCoefficients.Length < m + n + 1)
        {
            throw new ArgumentException("Not enough Taylor coefficients");
        }

        Rational Coef(int k) => k < 0 ? Rational.Zero : taylorCoefficients[k];

        // q_0 = 1; for k = m+1..m+n:  sum_{j=1}^{n} q_j c_{k-j} = -c_k
        var q = Zeros(n + 1);
        q[0] = Rational.One;
        if (n > 0)
        {
            var A = Zeros(n, n);
            var rhs = Zeros(n);
            for (int r = 0; r < n; r++)
            {
                int k = m + 1 + r;
                for (int j = 1; j <= n; j++)
                {
                    A[r, j - 1] = Coef(k - j);
                }

                rhs[r] = -Coef(k);
            }
            var sol = Solve(A, rhs) ?? throw new InvalidOperationException("The Padé system is singular: no [m/n] approximant exists for these coefficients.");
            for (int j = 1; j <= n; j++)
            {
                q[j] = sol[j - 1];
            }
        }
        var p = Zeros(m + 1);
        for (int k = 0; k <= m; k++)
        {
            for (int j = 0; j <= Math.Min(k, n); j++)
            {
                p[k] += q[j] * Coef(k - j);
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Denominator from $\\sum_{j=0}^{n} q_j c_{k-j}=0$ for $k=m+1,\\dots,m+n$", $"q(x) = {Poly(q)}", rule: "Padé approximation");
            Steps.AddFormula("Numerator from $p_k=\\sum_{j=0}^{\\min(k,n)} q_j c_{k-j}$", $"p(x) = {Poly(p)}");
        }
        return (p, q);
    }

    /// <summary>
    /// Rational function interpolation (Padé approximation)
    /// </summary>
    /// <remarks>
    /// The $[m/n]$ Padé approximant $\frac{p_m(x)}{q_n(x)}$ whose power series agrees with the given one up to order $m+n$; the denominator coefficients solve a Toeplitz system (see <see cref="PadeCoefficients"/>), solved exactly.
    /// </remarks>
    public static Expression PadeApproximation(
        Rational[] taylorCoefficients,
        int numeratorDegree,
        int denominatorDegree)
    {
        var (p, q) = PadeCoefficients(taylorCoefficients, numeratorDegree, denominatorDegree);
        var x = new VariableExpression("x");
        return FromMonomials(p, x) / FromMonomials(q, x);
    }

    /// <summary>
    /// Rational interpolation through $m+n+1$ points: $R(x)=p(x)/q(x)$ with $\deg p\le m$, $\deg q\le n$ and $R(x_i)=y_i$.
    /// </summary>
    /// <remarks>
    /// The linear conditions $p(x_i)-y_iq(x_i)=0$ are solved exactly (nullspace); this allows poles. <c>Coefficients</c> holds $p_0,\dots,p_m,q_0,\dots,q_n$.
    /// If the solution has $q(x_i)=0$ at a node ("unattainable point"), $R$ does not interpolate that node.
    /// </remarks>
    public static InterpolationResult RationalInterpolation(Rational[] xValues, Rational[] yValues, int numeratorDegree, int denominatorDegree)
    {
        CheckNodes(xValues, yValues);
        int m = numeratorDegree, n = denominatorDegree;
        if (xValues.Length != m + n + 1)
        {
            throw new ArgumentException("Exactly m + n + 1 points are required.");
        }

        var A = Zeros(m + n + 1, m + n + 2);
        for (int i = 0; i < xValues.Length; i++)
        {
            var pow = Rational.One;
            for (int k = 0; k <= Math.Max(m, n); k++)
            {
                if (k <= m)
                {
                    A[i, k] = pow;
                }

                if (k <= n)
                {
                    A[i, m + 1 + k] = -yValues[i] * pow;
                }

                pow *= xValues[i];
            }
        }
        var v = NullVector(A) ?? throw new InvalidOperationException("No rational interpolant exists.");
        var x = new VariableExpression("x");
        var p = v[..(m + 1)];
        var q = v[(m + 1)..];
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Solve the homogeneous system $p(x_i)-y_iq(x_i)=0$", $"p(x) = {Poly(p)},\\quad q(x) = {Poly(q)}", rule: "rational interpolation");
        }
        return new InterpolationResult(FromMonomials(p, x) / FromMonomials(q, x), v, InterpolationMethod.Rational);
    }
}
