using System;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Geometry;

/// <summary>
/// Base class for conic sections in standard position (see <see cref="GeneralConic"/> for any position and orientation).
/// General equation $Ax^2 + 2Bxy + Cy^2 + 2Dx + 2Ey + F = 0$.
/// </summary>
public abstract class ConicSection
{
    /// <summary>
    /// Area enclosed by the conic (symbolic; $\infty$ is represented by the variable <c>∞</c> for open conics).
    /// </summary>
    public abstract Expression Area();
    /// <summary>
    /// Perimeter or circumference of the conic.
    /// </summary>
    public abstract Expression Perimeter();
    /// <summary>
    /// Tests whether the point $(x, y)$ lies in the region bounded by the conic. Points on the boundary count as contained; the decision is exact (see <see cref="IsOnCurve"/>).
    /// </summary>
    public abstract bool Contains(Expression x, Expression y, EvaluationContext? context = null);

    /// <summary>
    /// True if the point lies on the curve itself (exact test of the implicit equation).
    /// </summary>
    public abstract bool IsOnCurve(Expression x, Expression y, EvaluationContext? context = null);

    /// <summary>
    /// Classifies the general conic $A x^2 + 2B xy + C y^2 + 2D x + 2E y + F = 0$ including degenerate cases.
    /// With $\delta = AC - B^2$ and $\Delta = \det\begin{pmatrix} A &amp; B &amp; D\\ B &amp; C &amp; E\\ D &amp; E &amp; F\end{pmatrix}$:
    /// for $\Delta \ne 0$ an ellipse/circle ($\delta \gt 0$, real points iff $\Delta (A + C) \lt 0$), a parabola ($\delta = 0$) or a
    /// hyperbola ($\delta \lt 0$); for $\Delta = 0$ a single point, two intersecting lines, or (with $\delta = 0$) two parallel,
    /// one double line or the empty set, decided by $D^2 - AF + E^2 - CF$.
    /// </summary>
    public static ConicType Classify(Rational A, Rational B, Rational C, Rational D, Rational E, Rational F)
    {
        var delta = A * C - B * B;
        var det = A * (C * F - E * E) - B * (B * F - D * E) + D * (B * E - C * D);
        if (!det.IsZero)
        {
            if (delta.IsPositive)
            {
                if (!(det * (A + C)).IsNegative)
                {
                    return ConicType.Empty;
                }

                return A == C && B.IsZero ? ConicType.Circle : ConicType.Ellipse;
            }
            return delta.IsZero ? ConicType.Parabola : ConicType.Hyperbola;
        }
        if (delta.IsPositive)
        {
            return ConicType.Point;
        }

        if (delta.IsNegative)
        {
            return ConicType.LinePair;
        }

        var k = D * D - A * F + E * E - C * F;
        if (k.IsPositive)
        {
            return ConicType.ParallelLines;
        }

        return k.IsZero ? ConicType.DoubleLine : ConicType.Empty;
    }

    /// <summary>
    /// Discriminant $\Delta = B^2 - AC$ determines the type: $\Delta \lt 0$ ellipse (circle if $A = C$, $B = 0$), $\Delta = 0$ parabola, $\Delta \gt 0$ hyperbola. Degenerate conics are not detected.
    /// </summary>
    public static ConicType ClassifyFromCoefficients(Rational A, Rational B, Rational C)
    {
        var discriminant = B * B - A * C;

        if (discriminant < Rational.Zero)
        {
            return A == C && B == Rational.Zero ? ConicType.Circle : ConicType.Ellipse;
        }
        else if (discriminant == Rational.Zero)
        {
            return ConicType.Parabola;
        }
        else
        {
            return ConicType.Hyperbola;
        }
    }
}

/// <summary>
/// Type of a conic section as classified by the discriminant $B^2 - AC$.
/// </summary>
public enum ConicType
{
    /// <summary>
    /// Circle: $B^2 - AC \lt 0$ with $A = C$, $B = 0$.
    /// </summary>
    Circle,
    /// <summary>
    /// Ellipse: $B^2 - AC \lt 0$.
    /// </summary>
    Ellipse,
    /// <summary>
    /// Parabola: $B^2 - AC = 0$.
    /// </summary>
    Parabola,
    /// <summary>
    /// Hyperbola: $B^2 - AC \gt 0$.
    /// </summary>
    Hyperbola,
    /// <summary>Degenerate: a single point.</summary>
    Point,
    /// <summary>Degenerate: two intersecting lines.</summary>
    LinePair,
    /// <summary>Degenerate: two parallel lines.</summary>
    ParallelLines,
    /// <summary>Degenerate: one line counted twice.</summary>
    DoubleLine,
    /// <summary>Degenerate: no real points.</summary>
    Empty
}

/// <summary>
/// Circle $(x-h)^2 + (y-k)^2 = r^2$
/// </summary>
public class Circle2D : ConicSection
{
    /// <summary>
    /// $x$-coordinate $h$ of the centre.
    /// </summary>
    public Expression CenterX { get; }
    /// <summary>
    /// $y$-coordinate $k$ of the centre.
    /// </summary>
    public Expression CenterY { get; }
    /// <summary>
    /// Radius $r$.
    /// </summary>
    public Expression Radius { get; }

    /// <summary>
    /// Creates the circle $(x-h)^2 + (y-k)^2 = r^2$ with centre $(h, k)$ and radius $r$.
    /// </summary>
    public Circle2D(Expression centerX, Expression centerY, Expression radius)
    {
        CenterX = centerX;
        CenterY = centerY;
        Radius = radius;
    }

    /// <summary>
    /// Creates the circle $x^2 + y^2 = r^2$ around the origin.
    /// </summary>
    public Circle2D(Rational radius)
        : this(Expression.Constant(Rational.Zero), Expression.Constant(Rational.Zero), Expression.Constant(radius))
    {
    }

    /// <summary>
    /// Area $A = \pi r^2$ ($\pi$ is the symbolic variable <c>π</c>).
    /// </summary>
    public override Expression Area()
    {
        return PlaneGeometry.Constants.Pi * Radius * Radius;
    }

    /// <summary>
    /// Circumference $U = 2\pi r$.
    /// </summary>
    public override Expression Perimeter()
    {
        var two = Expression.Constant(new Rational(2));
        return two * PlaneGeometry.Constants.Pi * Radius;
    }

    /// <summary>
    /// Check if point is inside circle
    /// </summary>
    /// <remarks>
    /// Boundary points count as contained. Exact for evaluable coordinates; throws <see cref="InvalidOperationException"/> if the position cannot be decided (unbound variables).
    /// </remarks>
    public override bool Contains(Expression x, Expression y, EvaluationContext? context = null)
    {
        var dx = x - CenterX;
        var dy = y - CenterY;
        var s = ExactTests.Sign(dx * dx + dy * dy - Radius * Radius, context) ?? throw new InvalidOperationException("The position of the point cannot be decided: bind all variables in the evaluation context.");
        return s <= 0;
    }

    /// <inheritdoc/>
    public override bool IsOnCurve(Expression x, Expression y, EvaluationContext? context = null)
    {
        var dx = x - CenterX;
        var dy = y - CenterY;
        return ExactTests.IsZero(dx * dx + dy * dy - Radius * Radius, context);
    }

    /// <summary>
    /// Point $(h + r\cos\theta,\; k + r\sin\theta)$ on the circle at angle $\theta$.
    /// </summary>
    public (Expression x, Expression y) GetPoint(Expression theta)
    {
        var x = CenterX + Radius * Expression.Cos(theta);
        var y = CenterY + Radius * Expression.Sin(theta);
        return (x, y);
    }

    /// <summary>
    /// Tangent line at point on circle
    /// </summary>
    public Line2D TangentAt(Expression x, Expression y)
    {
        // Tangent has slope perpendicular to radius
        var dx = x - CenterX;
        var dy = y - CenterY;
        // Tangent direction is (-dy, dx)
        return new Line2D(x, y, -dy, dx);
    }
}

/// <summary>
/// Ellipse $\frac{x^2}{a^2} + \frac{y^2}{b^2} = 1$
/// </summary>
public class Ellipse2D : ConicSection
{
    /// <summary>
    /// Semi-major axis $a$ (not checked to be $\ge b$).
    /// </summary>
    public Expression SemiMajorAxis { get; }  // a
    /// <summary>
    /// Semi-minor axis $b$.
    /// </summary>
    public Expression SemiMinorAxis { get; }  // b
    /// <summary>
    /// $x$-coordinate $h$ of the centre.
    /// </summary>
    public Expression CenterX { get; }
    /// <summary>
    /// $y$-coordinate $k$ of the centre.
    /// </summary>
    public Expression CenterY { get; }

    /// <summary>
    /// Creates the ellipse $\frac{(x-h)^2}{a^2} + \frac{(y-k)^2}{b^2} = 1$ with centre $(h, k)$.
    /// </summary>
    public Ellipse2D(Expression a, Expression b, Expression centerX, Expression centerY)
    {
        // Ensure a >= b
        SemiMajorAxis = a;
        SemiMinorAxis = b;
        CenterX = centerX;
        CenterY = centerY;
    }

    /// <summary>
    /// Creates the ellipse $\frac{x^2}{a^2} + \frac{y^2}{b^2} = 1$ around the origin.
    /// </summary>
    public Ellipse2D(Rational a, Rational b)
        : this(Expression.Constant(a), Expression.Constant(b),
               Expression.Constant(Rational.Zero), Expression.Constant(Rational.Zero))
    {
    }

    /// <summary>
    /// Area $A = \pi a b$.
    /// </summary>
    public override Expression Area()
    {
        return PlaneGeometry.Constants.Pi * SemiMajorAxis * SemiMinorAxis;
    }

    /// <summary>
    /// The exact perimeter $U = 4a\,E(e)$ as an expression, with the longer semi-axis $a$, the eccentricity $e = \sqrt{1 - b^2/a^2}$ and the
    /// complete elliptic integral of the second kind $E(k) = \int_0^{\pi/2}\sqrt{1 - k^2\sin^2\varphi}\,d\varphi$ (function <c>elliptice</c>,
    /// evaluated by the arithmetic-geometric mean, see <see cref="PerimeterValue"/>). For symbolic axes $a$ is assumed to be the
    /// longer one. Ramanujan's closed approximation is <see cref="PerimeterApproximation"/>.
    /// </summary>
    public override Expression Perimeter()
    {
        Expression big = SemiMajorAxis, small = SemiMinorAxis;
        if (big is ConstantExpression ca && small is ConstantExpression cb && ca.Value < cb.Value)
        {
            (big, small) = (small, big);
        }

        var one = Expression.Constant(Rational.One);
        var e = Expression.Sqrt(one - small * small / (big * big));
        return Expression.Constant(new Rational(4)) * big * new FunctionExpression("elliptice", e.Simplify());
    }

    /// <summary>
    /// Ramanujan's approximation $U \approx \pi\bigl(3(a+b) - \sqrt{(3a+b)(a+3b)}\bigr)$ (relative error below $4\cdot10^{-5}$ even
    /// for very flat ellipses, exact for the circle).
    /// </summary>
    public Expression PerimeterApproximation()
    {
        var three = Expression.Constant(new Rational(3));
        var sum = SemiMajorAxis + SemiMinorAxis;
        var term1 = three * SemiMajorAxis + SemiMinorAxis;
        var term2 = SemiMajorAxis + three * SemiMinorAxis;
        var formula = PlaneGeometry.Constants.Pi * (three * sum - Expression.Sqrt(term1 * term2));
        // a number computed by an approximating formula is marked as approximate; with letters the formula itself is returned
        return formula.GetVariables().IsEmpty ? Approximation.Result(formula) : formula;
    }

    /// <summary>
    /// $E(k)$ for $0 \le k \le 1$ through the perimeter of the ellipse with $a = 1$, $b = \sqrt{1 - k^2}$: $E(k) = U/4$ ($E(1) = 1$).
    /// Registered as the function <c>elliptice</c> unless another module registered it already.
    /// </summary>
    internal static Rational EllipticE(Rational k, int accuracy)
    {
        k = Rational.Abs(k);
        if (k > Rational.One)
        {
            throw new ArgumentException("E(k) needs |k| <= 1.");
        }

        if (k == Rational.One)
        {
            return Rational.One;
        }

        var b = RationalMath.Sqrt(1 - k * k, accuracy + 10);
        var ellipse = new Ellipse2D(Expression.Constant(Rational.One), Expression.Constant(b), Expression.Constant(Rational.Zero), Expression.Constant(Rational.Zero));
        return RationalMath.Round(ellipse.PerimeterValue(EvaluationContext.Empty.WithDigits(accuracy + 5)) / 4, accuracy);
    }

    [System.Runtime.CompilerServices.ModuleInitializer]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2255", Justification = "Registers a function used by Perimeter().")]
    internal static void RegisterEllipticE()
    {
        if (!FunctionRegistry.Contains("elliptice"))
        {
            FunctionRegistry.Register("elliptice", (k, c) => EllipticE(k, c.Digits));
        }
    }

    /// <summary>
    /// The exact perimeter $U = 4a\,E(e) = 4a\int_0^{\pi/2}\sqrt{1 - e^2\sin^2\varphi}\,d\varphi$ ($e^2 = 1 - b^2/a^2$) to
    /// <c>context.Digits</c> decimals (for tiny ellipses: digits relative to the size), by the arithmetic-geometric mean: with $a_0 = a$, $b_0 = b$, $c_0^2 = a^2 - b^2$ and
    /// $a_{n+1} = \frac{a_n + b_n}2$, $b_{n+1} = \sqrt{a_n b_n}$, $c_{n+1} = \frac{a_n - b_n}2$,
    /// $$ U = \frac{2\pi}{M(a, b)}\Bigl(a^2 - \sum_{n \ge 0} 2^{n-1}c_n^2\Bigr), \qquad M(a, b) = \lim a_n = \lim b_n . $$
    /// The iteration converges quadratically ($c_{n+1} = c_n^2/(4a_{n+1})$), so about $\log_2$ of the number of digits steps suffice.
    /// </summary>
    /// <exception cref="ArgumentException">An axis is not positive.</exception>
    public Rational PerimeterValue(EvaluationContext? context = null)
    {
        var ctx = context ?? EvaluationContext.Empty;
        var a = SemiMajorAxis.Evaluate(ctx);
        var b = SemiMinorAxis.Evaluate(ctx);
        if (!a.IsPositive || !b.IsPositive)
        {
            throw new ArgumentException("The semi-axes must be positive.");
        }

        if (a < b)
        {
            (a, b) = (b, a);
        }

        // decimal places of a tiny ellipse start after the leading zeros of its axis; the terms of the sum are of size a^2
        int zeros = (int)(Math.Max(0L, a.Denominator.GetBitLength() - a.Numerator.GetBitLength() - 1) * 0.30103);
        int work = ctx.Digits + 10 + 2 * zeros;
        var tol = new Rational(1, System.Numerics.BigInteger.Pow(10, work));
        var an = a;
        var bn = b;
        var sum = (a * a - b * b) / 2;                 // 2^(-1) c_0^2
        var weight = Rational.One;                     // 2^(n-1) for n = 1
        for (int n = 1; n < 200; n++)
        {
            var c = (an - bn) / 2;
            (an, bn) = (RationalMath.Round((an + bn) / 2, work), RationalMath.Sqrt(an * bn, work));
            var term = weight * c * c;
            sum += term;
            weight *= 2;
            if (Rational.Abs(term) < tol && Rational.Abs(an - bn) < tol)
            {
                break;
            }
        }
        var perimeter = 2 * RationalMath.Pi(work) / an * (a * a - sum);
        Steps.Add($"Ellipse perimeter by the arithmetic-geometric mean: U = {perimeter.ToDouble():G15}", rule: "AGM");
        return RationalMath.Round(perimeter, ctx.Digits + zeros);
    }

    /// <summary>
    /// Check if point is inside ellipse
    /// </summary>
    /// <remarks>
    /// Boundary points count as contained. Exact for evaluable coordinates; throws <see cref="InvalidOperationException"/> if the position cannot be decided (unbound variables).
    /// </remarks>
    public override bool Contains(Expression x, Expression y, EvaluationContext? context = null)
    {
        var dx = x - CenterX;
        var dy = y - CenterY;
        var term = (dx * dx) / (SemiMajorAxis * SemiMajorAxis) +
                   (dy * dy) / (SemiMinorAxis * SemiMinorAxis) - Expression.Constant(Rational.One);
        var s = ExactTests.Sign(term, context) ?? throw new InvalidOperationException("The position of the point cannot be decided: bind all variables in the evaluation context.");
        return s <= 0;
    }

    /// <inheritdoc/>
    public override bool IsOnCurve(Expression x, Expression y, EvaluationContext? context = null)
    {
        var dx = x - CenterX;
        var dy = y - CenterY;
        return ExactTests.IsZero((dx * dx) / (SemiMajorAxis * SemiMajorAxis) +
                                 (dy * dy) / (SemiMinorAxis * SemiMinorAxis) - Expression.Constant(Rational.One), context);
    }

    /// <summary>
    /// True if the longer axis is horizontal ($a \ge b$); decided by evaluation, symbolic semi-axes are assumed to satisfy $a \ge b$.
    /// </summary>
    public bool IsMajorAxisHorizontal(EvaluationContext? context = null)
        => ExactTests.Sign(SemiMajorAxis - SemiMinorAxis, context) is not -1;

    /// <summary>
    /// Linear eccentricity $c = \sqrt{\lvert a^2 - b^2\rvert}$ (also correct when the semi-axis $b$ is the longer one).
    /// </summary>
    public Expression LinearEccentricity()
    {
        return Expression.Sqrt(Expression.Abs(SemiMajorAxis * SemiMajorAxis - SemiMinorAxis * SemiMinorAxis));
    }

    /// <summary>
    /// Numerical eccentricity $\varepsilon = c/\max(a, b) \lt 1$.
    /// </summary>
    public Expression Eccentricity(EvaluationContext? context = null)
    {
        return LinearEccentricity() / (IsMajorAxisHorizontal(context) ? SemiMajorAxis : SemiMinorAxis);
    }

    /// <summary>
    /// Foci on the longer axis: $(h \mp c,\; k)$ if $a \ge b$, otherwise $(h,\; k \mp c)$.
    /// </summary>
    public ((Expression x, Expression y) F1, (Expression x, Expression y) F2) Foci(EvaluationContext? context = null)
    {
        var c = LinearEccentricity();
        return IsMajorAxisHorizontal(context)
            ? ((CenterX - c, CenterY), (CenterX + c, CenterY))
            : ((CenterX, CenterY - c), (CenterX, CenterY + c));
    }

    /// <summary>
    /// Directrices: the lines $x = h \pm a^2/c$ (major axis horizontal) or $y = k \pm b^2/c$; a point lies on the ellipse iff its
    /// distance to a focus is $\varepsilon$ times its distance to the corresponding directrix. None for a circle ($c = 0$).
    /// </summary>
    public ImmutableArray<ImplicitLine2D> Directrices(EvaluationContext? context = null)
    {
        var c = LinearEccentricity();
        if (ExactTests.IsZero(c, context))
        {
            return [];
        }

        bool horizontal = IsMajorAxisHorizontal(context);
        var major = horizontal ? SemiMajorAxis : SemiMinorAxis;
        var centre = horizontal ? CenterX : CenterY;
        var d = major * major / c;
        Expression one = Expression.Constant(Rational.One), zero = Expression.Constant(Rational.Zero);
        return [.. new[] { -d, d }.Select(s => horizontal
            ? new ImplicitLine2D(one, zero, (-(centre + s)).Simplify())
            : new ImplicitLine2D(zero, one, (-(centre + s)).Simplify()))];
    }

    /// <summary>
    /// Tangent at a point $(x_0, y_0)$ of the ellipse: $\frac{(x_0-h)(x-h)}{a^2} + \frac{(y_0-k)(y-k)}{b^2} = 1$.
    /// Throws <see cref="ArgumentException"/> if the point is not on the ellipse.
    /// </summary>
    public ImplicitLine2D TangentAt(Expression x0, Expression y0, EvaluationContext? context = null)
    {
        if (!IsOnCurve(x0, y0, context))
        {
            throw new ArgumentException("The point does not lie on the ellipse.");
        }

        var a = ((x0 - CenterX) / (SemiMajorAxis * SemiMajorAxis)).Simplify();
        var b = ((y0 - CenterY) / (SemiMinorAxis * SemiMinorAxis)).Simplify();
        return new ImplicitLine2D(a, b, (-(a * CenterX) - b * CenterY - Expression.Constant(Rational.One)).Simplify());
    }

    /// <summary>
    /// Get point on ellipse at parameter t
    /// </summary>
    public (Expression x, Expression y) GetPoint(Expression t)
    {
        var x = CenterX + SemiMajorAxis * Expression.Cos(t);
        var y = CenterY + SemiMinorAxis * Expression.Sin(t);
        return (x, y);
    }
}

/// <summary>
/// Parabola with vertex $(h, k)$ and parameter $p$: $(x-h)^2 = 2p\,(y-k)$ if vertical, $(y-k)^2 = 2p\,(x-h)$ if sideways.
/// The focus lies $p/2$ from the vertex, the directrix is the line at distance $p/2$ on the other side.
/// </summary>
public class Parabola2D : ConicSection
{
    /// <summary>
    /// Parameter $p$ (distance focus-directrix); the focus lies $p/2$ from the vertex. A negative $p$ opens downwards / to the left.
    /// </summary>
    public Expression P { get; }  // Parameter
    /// <summary>
    /// $x$-coordinate of the vertex.
    /// </summary>
    public Expression VertexX { get; }
    /// <summary>
    /// $y$-coordinate of the vertex.
    /// </summary>
    public Expression VertexY { get; }
    /// <see langword="true"/> if the parabola opens upwards or downwards, <see langword="false"/> if it opens sideways.
    public bool IsVertical { get; }  // True if opens up/down, false if left/right

    /// <summary>
    /// Creates a parabola with vertex $(h, k)$ and parameter $p$ (see <see cref="P"/>); <paramref name="isVertical"/> selects the axis.
    /// </summary>
    public Parabola2D(Expression p, Expression vertexX, Expression vertexY, bool isVertical = true)
    {
        P = p;
        VertexX = vertexX;
        VertexY = vertexY;
        IsVertical = isVertical;
    }

    /// <summary>
    /// Creates a parabola from the vertex form $y = a(x-h)^2 + k$ with $p = 1/(2a)$, i.e. $(x-h)^2 = 2p\,(y-k)$.
    /// </summary>
    public static Parabola2D FromVertexForm(Expression a, Expression h, Expression k)
    {
        // y - k = a (x - h)^2  <=>  (x - h)^2 = 2p (y - k)  with  p = 1 / (2a)
        var two = Expression.Constant(new Rational(2));
        var p = Expression.Constant(Rational.One) / (two * a);
        return new Parabola2D(p, h, k, true);
    }

    /// <summary>
    /// Parabola has infinite area
    /// </summary>
    public override Expression Area()
    {
        return Expression.Variable("∞");
    }

    /// <summary>
    /// Parabola has infinite perimeter
    /// </summary>
    public override Expression Perimeter()
    {
        return Expression.Variable("∞");
    }

    /// <summary>
    /// True if the point lies on the parabola or on its concave side (the side containing the focus):
    /// $2p\,(y-k) \ge (x-h)^2$ (vertical) or $2p\,(x-h) \ge (y-k)^2$ (sideways).
    /// </summary>
    public override bool Contains(Expression x, Expression y, EvaluationContext? context = null)
    {
        var two = Expression.Constant(new Rational(2));
        var dx = x - VertexX;
        var dy = y - VertexY;
        var diff = IsVertical ? two * P * dy - dx * dx : two * P * dx - dy * dy;
        var s = ExactTests.Sign(diff, context) ?? throw new InvalidOperationException("The position of the point cannot be decided: bind all variables in the evaluation context.");
        return s >= 0;
    }

    /// <inheritdoc/>
    public override bool IsOnCurve(Expression x, Expression y, EvaluationContext? context = null)
    {
        var two = Expression.Constant(new Rational(2));
        var dx = x - VertexX;
        var dy = y - VertexY;
        return ExactTests.IsZero(IsVertical ? two * P * dy - dx * dx : two * P * dx - dy * dy, context);
    }

    /// <summary>
    /// Focus of parabola
    /// </summary>
    public (Expression x, Expression y) Focus()
    {
        if (IsVertical)
        {
            return (VertexX, VertexY + P / Expression.Constant(new Rational(2)));
        }
        else
        {
            return (VertexX + P / Expression.Constant(new Rational(2)), VertexY);
        }
    }

    /// <summary>
    /// Directrix line equation
    /// </summary>
    public Expression DirectrixEquation()
    {
        var half = Expression.Constant(new Rational(1, 2));
        if (IsVertical)
        {
            return VertexY - P * half;  // y = k - p/2
        }
        else
        {
            return VertexX - P * half;  // x = h - p/2
        }
    }

    /// <summary>Numerical eccentricity of every parabola: $\varepsilon = 1$ (distance to the focus equals distance to the directrix).</summary>
    public Expression Eccentricity() => Expression.Constant(Rational.One);

    /// <summary>The directrix as a line: $y = k - p/2$ (vertical parabola) or $x = h - p/2$.</summary>
    public ImplicitLine2D Directrix()
    {
        Expression one = Expression.Constant(Rational.One), zero = Expression.Constant(Rational.Zero);
        var value = DirectrixEquation();
        return IsVertical ? new ImplicitLine2D(zero, one, (-value).Simplify()) : new ImplicitLine2D(one, zero, (-value).Simplify());
    }

    /// <summary>
    /// Tangent at a point $(x_0, y_0)$ of the parabola: $(x_0-h)(x-x_0) = p\,(y-y_0)$ (vertical) or $(y_0-k)(y-y_0) = p\,(x-x_0)$.
    /// Throws <see cref="ArgumentException"/> if the point is not on the parabola.
    /// </summary>
    public ImplicitLine2D TangentAt(Expression x0, Expression y0, EvaluationContext? context = null)
    {
        if (!IsOnCurve(x0, y0, context))
        {
            throw new ArgumentException("The point does not lie on the parabola.");
        }

        if (IsVertical)
        {
            var a = (x0 - VertexX).Simplify();
            return new ImplicitLine2D(a, (-P).Simplify(), (-(a * x0) + P * y0).Simplify());
        }
        var b = (y0 - VertexY).Simplify();
        return new ImplicitLine2D((-P).Simplify(), b, (P * x0 - b * y0).Simplify());
    }

    /// <summary>
    /// Get point on parabola at parameter t
    /// </summary>
    public (Expression x, Expression y) GetPoint(Expression t)
    {
        if (IsVertical)
        {
            // x = t, y = t^2 / (2p)
            var a = Expression.Constant(Rational.One) / (Expression.Constant(new Rational(2)) * P);
            return (VertexX + t, VertexY + a * t * t);
        }
        else
        {
            // y = t, x = t^2 / (2p)
            var a = Expression.Constant(Rational.One) / (Expression.Constant(new Rational(2)) * P);
            return (VertexX + a * t * t, VertexY + t);
        }
    }
}

/// <summary>
/// Hyperbola $\frac{x^2}{a^2} - \frac{y^2}{b^2} = 1$
/// </summary>
public class Hyperbola2D : ConicSection
{
    /// <summary>
    /// Semi-transverse axis $a$.
    /// </summary>
    public Expression A { get; }  // Semi-major axis
    /// <summary>
    /// Semi-conjugate axis $b$.
    /// </summary>
    public Expression B { get; }  // Semi-minor axis
    /// <summary>
    /// $x$-coordinate $h$ of the centre.
    /// </summary>
    public Expression CenterX { get; }
    /// <summary>
    /// $y$-coordinate $k$ of the centre.
    /// </summary>
    public Expression CenterY { get; }

    /// <summary>
    /// Creates the hyperbola $\frac{(x-h)^2}{a^2} - \frac{(y-k)^2}{b^2} = 1$ with centre $(h, k)$.
    /// </summary>
    public Hyperbola2D(Expression a, Expression b, Expression centerX, Expression centerY)
    {
        A = a;
        B = b;
        CenterX = centerX;
        CenterY = centerY;
    }

    /// <summary>
    /// Creates the hyperbola $\frac{x^2}{a^2} - \frac{y^2}{b^2} = 1$ around the origin.
    /// </summary>
    public Hyperbola2D(Rational a, Rational b)
        : this(Expression.Constant(a), Expression.Constant(b),
               Expression.Constant(Rational.Zero), Expression.Constant(Rational.Zero))
    {
    }

    /// <summary>
    /// Hyperbola has infinite area
    /// </summary>
    public override Expression Area()
    {
        return Expression.Variable("∞");
    }

    /// <summary>
    /// Hyperbola has infinite perimeter
    /// </summary>
    public override Expression Perimeter()
    {
        return Expression.Variable("∞");
    }

    /// <summary>
    /// True if the point lies on a branch or in the region enclosed by it (the side containing a focus):
    /// $\frac{(x-h)^2}{a^2} - \frac{(y-k)^2}{b^2} \ge 1$.
    /// </summary>
    public override bool Contains(Expression x, Expression y, EvaluationContext? context = null)
    {
        var dx = x - CenterX;
        var dy = y - CenterY;
        var term = (dx * dx) / (A * A) - (dy * dy) / (B * B) - Expression.Constant(Rational.One);
        var s = ExactTests.Sign(term, context) ?? throw new InvalidOperationException("The position of the point cannot be decided: bind all variables in the evaluation context.");
        return s >= 0;
    }

    /// <inheritdoc/>
    public override bool IsOnCurve(Expression x, Expression y, EvaluationContext? context = null)
    {
        var dx = x - CenterX;
        var dy = y - CenterY;
        return ExactTests.IsZero((dx * dx) / (A * A) - (dy * dy) / (B * B) - Expression.Constant(Rational.One), context);
    }

    /// <summary>
    /// Linear eccentricity $c = \sqrt{a^2 + b^2}$.
    /// </summary>
    public Expression LinearEccentricity()
    {
        return Expression.Sqrt(A * A + B * B);
    }

    /// <summary>
    /// Numerical eccentricity $\varepsilon = c/a \gt 1$.
    /// </summary>
    public Expression Eccentricity()
    {
        return LinearEccentricity() / A;
    }

    /// <summary>
    /// Foci $F_{1,2} = (h \mp c,\; k)$ (for the standard position $(\mp c, 0)$).
    /// </summary>
    public ((Expression x, Expression y) F1, (Expression x, Expression y) F2) Foci()
    {
        var c = LinearEccentricity();
        return ((CenterX - c, CenterY), (CenterX + c, CenterY));
    }

    /// <summary>
    /// Slopes $\pm b/a$ of the asymptotes $y = \pm\frac{b}{a}x$.
    /// </summary>
    public (Expression positive, Expression negative) AsymptoteSlopes()
    {
        var slope = B / A;
        return (slope, -slope);
    }

    /// <summary>Asymptotes $b(x-h) \mp a(y-k) = 0$ as lines.</summary>
    public ImmutableArray<ImplicitLine2D> Asymptotes()
        => [new ImplicitLine2D(B, (-A).Simplify(), (-(B * CenterX) + A * CenterY).Simplify()),
            new ImplicitLine2D(B, A, (-(B * CenterX) - A * CenterY).Simplify())];

    /// <summary>Directrices $x = h \pm a^2/c$.</summary>
    public ImmutableArray<ImplicitLine2D> Directrices()
    {
        var d = A * A / LinearEccentricity();
        Expression one = Expression.Constant(Rational.One), zero = Expression.Constant(Rational.Zero);
        return [new ImplicitLine2D(one, zero, (-(CenterX - d)).Simplify()), new ImplicitLine2D(one, zero, (-(CenterX + d)).Simplify())];
    }

    /// <summary>
    /// Tangent at a point $(x_0, y_0)$ of the hyperbola: $\frac{(x_0-h)(x-h)}{a^2} - \frac{(y_0-k)(y-k)}{b^2} = 1$.
    /// Throws <see cref="ArgumentException"/> if the point is not on the hyperbola.
    /// </summary>
    public ImplicitLine2D TangentAt(Expression x0, Expression y0, EvaluationContext? context = null)
    {
        if (!IsOnCurve(x0, y0, context))
        {
            throw new ArgumentException("The point does not lie on the hyperbola.");
        }

        var a = ((x0 - CenterX) / (A * A)).Simplify();
        var b = (-(y0 - CenterY) / (B * B)).Simplify();
        return new ImplicitLine2D(a, b, (-(a * CenterX) - b * CenterY - Expression.Constant(Rational.One)).Simplify());
    }

    /// <summary>
    /// Get point on hyperbola using hyperbolic functions
    /// </summary>
    public (Expression x, Expression y) GetPointHyperbolic(Expression t)
    {
        var x = CenterX + A * Expression.Function("cosh", t);
        var y = CenterY + B * Expression.Function("sinh", t);
        return (x, y);
    }

    /// <summary>
    /// Get point on hyperbola using trigonometric parameterization
    /// </summary>
    public (Expression x, Expression y) GetPointTrigonometric(Expression t)
    {
        var x = CenterX + A * (Expression.Constant(Rational.One) / Expression.Cos(t));
        var y = CenterY + B * Expression.Tan(t);
        return (x, y);
    }
}

/// <summary>
/// 2D Line for use with conic sections
/// </summary>
public class Line2D
{
    /// <summary>
    /// $x$-coordinate of the base point.
    /// </summary>
    public Expression X0 { get; }
    /// <summary>
    /// $y$-coordinate of the base point.
    /// </summary>
    public Expression Y0 { get; }
    /// <summary>
    /// $x$-component of the unit direction.
    /// </summary>
    public Expression DirectionX { get; }
    /// <summary>
    /// $y$-component of the unit direction.
    /// </summary>
    public Expression DirectionY { get; }

    /// <summary>
    /// Creates the line $(x_0, y_0) + t\,\mathbf{d}$; the direction $(d_x, d_y)$ is normalised to unit length with a symbolic square root.
    /// </summary>
    public Line2D(Expression x0, Expression y0, Expression dx, Expression dy)
    {
        X0 = x0;
        Y0 = y0;

        // Normalize direction
        var magnitude = Expression.Sqrt(dx * dx + dy * dy);
        DirectionX = dx / magnitude;
        DirectionY = dy / magnitude;
    }

    /// <summary>
    /// Get point on line at parameter t
    /// </summary>
    public (Expression x, Expression y) GetPoint(Expression t)
    {
        return (X0 + t * DirectionX, Y0 + t * DirectionY);
    }

    /// <summary>
    /// Converts to the slope-intercept form $y = mx + n$.
    /// </summary>
    public (Expression slope, Expression intercept) ToSlopeIntercept()
    {
        var slope = DirectionY / DirectionX;
        var intercept = Y0 - slope * X0;
        return (slope, intercept);
    }
}
