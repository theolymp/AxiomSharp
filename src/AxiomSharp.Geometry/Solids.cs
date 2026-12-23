namespace AxiomSharp.Geometry;

/// <summary>Volume and total surface area of a solid, as expressions (with the exact symbol $\pi$ where needed).</summary>
/// <param name="Volume">Volume $V$.</param>
/// <param name="SurfaceArea">Total surface area $S$ (including bases).</param>
public sealed record SolidMeasures(Expression Volume, Expression SurfaceArea)
{
    /// <summary>Evaluates both measures (exact when rational, otherwise to the accuracy of <paramref name="context"/>).</summary>
    public (Rational Volume, Rational SurfaceArea) Evaluate(EvaluationContext? context = null)
    {
        context ??= EvaluationContext.Empty;
        return (Volume.Evaluate(context), SurfaceArea.Evaluate(context));
    }
}

/// <summary>
/// Volumes and surface areas of the elementary solids. All parameters are expressions (use <c>Expression.Constant</c>,
/// integers convert implicitly); results are exact expressions: roots (slant heights) and $\pi$ stay symbolic and evaluate
/// exactly whenever the value is rational.
/// </summary>
public static class Solids
{
    private static Expression N(int n) => Expression.Constant(new Rational(n));

    private static Expression Pi => Expression.Pi;
    private static Expression Sq(Expression e) => e * e;

    /// <summary>Cube with edge $a$: $V = a^3$, $S = 6a^2$ (space diagonal $a\sqrt 3$).</summary>
    public static SolidMeasures Cube(Expression a) => new(a * a * a, N(6) * Sq(a));

    /// <summary>Space diagonal of a cuboid $\sqrt{a^2+b^2+c^2}$.</summary>
    public static Expression CuboidDiagonal(Expression a, Expression b, Expression c) => Expression.Sqrt(Sq(a) + Sq(b) + Sq(c));

    /// <summary>Cuboid with edges $a, b, c$: $V = abc$, $S = 2(ab + bc + ca)$.</summary>
    public static SolidMeasures Cuboid(Expression a, Expression b, Expression c)
        => new(a * b * c, N(2) * (a * b + b * c + c * a));

    /// <summary>
    /// Prism (right or oblique) with base area $G$, base perimeter $P$, height $h$ and lateral area $M$:
    /// $V = G h$, $S = 2G + M$. For a right prism the lateral area is $P \cdot h$ (see <see cref="RightPrism"/>).
    /// </summary>
    public static SolidMeasures Prism(Expression baseArea, Expression height, Expression lateralArea)
        => new(baseArea * height, N(2) * baseArea + lateralArea);

    /// <summary>Right prism: lateral area $M = P h$.</summary>
    public static SolidMeasures RightPrism(Expression baseArea, Expression basePerimeter, Expression height)
        => Prism(baseArea, height, basePerimeter * height);

    /// <summary>Pyramid with base area $G$, height $h$ and lateral area $M$: $V = Gh/3$, $S = G + M$.</summary>
    public static SolidMeasures Pyramid(Expression baseArea, Expression height, Expression lateralArea)
        => new(baseArea * height / N(3), baseArea + lateralArea);

    /// <summary>
    /// Right pyramid on a regular $n$-gon base with side $a$ and height $h$. Base area $G = \tfrac n4 a^2\cot(\pi/n)$,
    /// slant height of a face $s = \sqrt{h^2 + \rho^2}$ with apothem $\rho = \tfrac a2\cot(\pi/n)$, lateral area $\tfrac12 n a s$.
    /// </summary>
    public static SolidMeasures RegularPyramid(int sides, Expression a, Expression height)
    {
        if (sides < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(sides));
        }

        var cot = Expression.Cos(Pi / N(sides)) / Expression.Sin(Pi / N(sides));
        var apothem = a * cot / N(2);
        var baseArea = N(sides) * a * apothem / N(2);
        var slant = Expression.Sqrt(Sq(height) + Sq(apothem));
        return Pyramid(baseArea, height, N(sides) * a * slant / N(2));
    }

    /// <summary>Square-based right pyramid with base edge $a$ and height $h$: $V = a^2 h/3$, $S = a^2 + 2a\sqrt{h^2 + a^2/4}$.</summary>
    public static SolidMeasures SquarePyramid(Expression a, Expression height)
        => Pyramid(Sq(a), height, N(2) * a * Expression.Sqrt(Sq(height) + Sq(a) / N(4)));

    /// <summary>
    /// Frustum of a pyramid with parallel base areas $G_1, G_2$ and height $h$: $V = \tfrac h3 (G_1 + \sqrt{G_1 G_2} + G_2)$;
    /// the lateral area $M$ must be given ($S = G_1 + G_2 + M$).
    /// </summary>
    public static SolidMeasures PyramidFrustum(Expression area1, Expression area2, Expression height, Expression lateralArea)
        => new(height / N(3) * (area1 + Expression.Sqrt(area1 * area2) + area2), area1 + area2 + lateralArea);

    /// <summary>Right circular cylinder: $V = \pi r^2 h$, $S = 2\pi r (r + h)$.</summary>
    public static SolidMeasures Cylinder(Expression r, Expression h) => new(Pi * Sq(r) * h, N(2) * Pi * r * (r + h));

    /// <summary>Slant height of a right circular cone $\sqrt{r^2 + h^2}$.</summary>
    public static Expression ConeSlantHeight(Expression r, Expression h) => Expression.Sqrt(Sq(r) + Sq(h));

    /// <summary>Right circular cone: $V = \tfrac13\pi r^2 h$, $S = \pi r (r + s)$ with $s = \sqrt{r^2 + h^2}$.</summary>
    public static SolidMeasures Cone(Expression r, Expression h)
        => new(Pi * Sq(r) * h / N(3), Pi * r * (r + ConeSlantHeight(r, h)));

    /// <summary>
    /// Frustum of a cone with radii $r_1, r_2$ and height $h$: $V = \tfrac{\pi h}{3}(r_1^2 + r_1 r_2 + r_2^2)$,
    /// $S = \pi\bigl(r_1^2 + r_2^2 + (r_1 + r_2) s\bigr)$ with $s = \sqrt{h^2 + (r_1 - r_2)^2}$.
    /// </summary>
    public static SolidMeasures ConeFrustum(Expression r1, Expression r2, Expression h)
    {
        var s = Expression.Sqrt(Sq(h) + Sq(r1 - r2));
        return new(Pi * h / N(3) * (Sq(r1) + r1 * r2 + Sq(r2)), Pi * (Sq(r1) + Sq(r2) + (r1 + r2) * s));
    }

    /// <summary>Sphere: $V = \tfrac43\pi r^3$, $S = 4\pi r^2$.</summary>
    public static SolidMeasures Sphere(Expression r) => new(N(4) * Pi * r * r * r / N(3), N(4) * Pi * Sq(r));

    /// <summary>
    /// Spherical cap (segment of one base) of height $h$ cut from a sphere of radius $r$: $V = \tfrac{\pi h^2}{3}(3r - h)$;
    /// the surface is the curved cap $2\pi r h$ plus the circular base of radius $a = \sqrt{h(2r - h)}$, i.e. $S = \pi(2rh + a^2) = \pi h (4r - h)$.
    /// </summary>
    public static SolidMeasures SphericalCap(Expression r, Expression h)
        => new(Pi * Sq(h) * (N(3) * r - h) / N(3), Pi * h * (N(4) * r - h));

    /// <summary>
    /// Spherical segment between two parallel planes with section radii $r_1, r_2$ and distance $h$:
    /// $V = \tfrac{\pi h}{6}(3r_1^2 + 3r_2^2 + h^2)$; surface = zone $2\pi R h$ ($R$ the sphere radius) plus both discs.
    /// </summary>
    public static SolidMeasures SphericalSegment(Expression sphereRadius, Expression r1, Expression r2, Expression h)
        => new(Pi * h / N(6) * (N(3) * Sq(r1) + N(3) * Sq(r2) + Sq(h)), N(2) * Pi * sphereRadius * h + Pi * (Sq(r1) + Sq(r2)));

    /// <summary>
    /// Spherical sector (cone plus cap) of a sphere of radius $r$ and cap height $h$: $V = \tfrac23\pi r^2 h$;
    /// surface = cap $2\pi r h$ plus the cone mantle $\pi a r$ with $a = \sqrt{h(2r - h)}$.
    /// </summary>
    public static SolidMeasures SphericalSector(Expression r, Expression h)
    {
        var a = Expression.Sqrt(h * (N(2) * r - h));
        return new(N(2) * Pi * Sq(r) * h / N(3), N(2) * Pi * r * h + Pi * a * r);
    }

    /// <summary>Torus with centre-circle radius $R$ and tube radius $r$: $V = 2\pi^2 R r^2$, $S = 4\pi^2 R r$.</summary>
    public static SolidMeasures Torus(Expression bigR, Expression r)
        => new(N(2) * Pi * Pi * bigR * Sq(r), N(4) * Pi * Pi * bigR * r);
}
