using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Geometry.Shapes.ShapeHelpers;

namespace AxiomSharp.Geometry.Shapes;

/// <summary>
/// Base class for all geometric shapes.
/// Provides foundation for 2D (Planimetrie) and 3D (Stereometrie) geometric objects.
/// All shapes support symbolic computation and lazy evaluation.
/// </summary>
public abstract record GeometricShape : Expression
{
    /// <summary>
    /// Initialises a shape; only the derived records in this namespace can construct one.
    /// </summary>
    protected GeometricShape() { }

    /// <summary>
    /// Expression used when a generic expression visitor traverses this shape
    /// (the shape's measure, i.e. its area; consistent with <see cref="Expression.Evaluate(IReadOnlyDictionary{string, Rational})"/>).
    /// </summary>
    protected virtual Expression AsExpression() => Area;

    /// <summary>
    /// Gets the area of the shape. Returns Expression for symbolic computation.
    /// </summary>
    public abstract Expression Area { get; }

    /// <summary>
    /// Gets the perimeter/circumference of the shape.
    /// </summary>
    public abstract Expression Perimeter { get; }

    /// <summary>
    /// Gets the centroid (Schwerpunkt) of the shape as a point.
    /// </summary>
    public abstract Point Centroid { get; }

    /// <summary>
    /// Checks if a point lies within or on the boundary of this shape.
    /// </summary>
    public abstract Expression Contains(Point point);

    /// <summary>
    /// Gets the bounding box that contains this shape.
    /// </summary>
    public abstract BoundingBox BoundingBox { get; }
}

/// <summary>
/// Represents a point in 2D or 3D space with Expression coordinates for symbolic computation.
/// </summary>
public record Point : Expression
{
    /// <summary>
    /// X coordinate
    /// </summary>
    public Expression X { get; }

    /// <summary>
    /// Y coordinate  
    /// </summary>
    public Expression Y { get; }

    /// <summary>
    /// Z coordinate (for 3D points, null for 2D)
    /// </summary>
    public Expression? Z { get; }

    /// <summary>
    /// Whether this is a 3D point
    /// </summary>
    public bool Is3D => Z is not null;

    /// <summary>
    /// Creates the plane point $(x, y)$.
    /// </summary>
    public Point(Expression x, Expression y) : this(x, y, null) { }

    /// <summary>
    /// Creates the point $(x, y, z)$; a <see langword="null"/> <paramref name="z"/> gives a plane point.
    /// </summary>
    public Point(Expression x, Expression y, Expression? z)
    {
        X = x ?? throw new ArgumentNullException(nameof(x));
        Y = y ?? throw new ArgumentNullException(nameof(y));
        Z = z;
    }

    /// <summary>Tuple literal: <c>Point p = (1, 2);</c> (coordinates convert implicitly from <c>int</c>, <c>Rational</c>, ...).</summary>
    public static implicit operator Point((Expression X, Expression Y) t) => new(t.X, t.Y);

    /// <summary>Tuple literal: <c>Point p = (1, 2, 3);</c></summary>
    public static implicit operator Point((Expression X, Expression Y, Expression Z) t) => new(t.X, t.Y, t.Z);

    /// <summary>Deconstructs a 2D point: <c>var (x, y) = p;</c></summary>
    public void Deconstruct(out Expression x, out Expression y)
    {
        if (Is3D)
        {
            throw new InvalidOperationException("Deconstruct(2) needs a 2D point");
        }

        x = X; y = Y;
    }

    /// <summary>Deconstructs a 3D point: <c>var (x, y, z) = p;</c></summary>
    public void Deconstruct(out Expression x, out Expression y, out Expression z)
    {
        if (!Is3D)
        {
            throw new InvalidOperationException("Deconstruct(3) needs a 3D point");
        }

        x = X; y = Y; z = Z!;
    }

    /// <summary>
    /// Creates a 2D point from coordinates
    /// </summary>
    public static Point Create2D(double x, double y)
        => new(Num(x), Num(y));

    /// <summary>
    /// Creates a 3D point from coordinates
    /// </summary>
    public static Point Create3D(double x, double y, double z)
        => new(Num(x), Num(y), Num(z));

    /// <summary>Creates a 2D point from exact rational coordinates.</summary>
    public static Point Create2D(Rational x, Rational y)
        => new(Expression.Constant(x), Expression.Constant(y));

    /// <summary>Creates a 3D point from exact rational coordinates.</summary>
    public static Point Create3D(Rational x, Rational y, Rational z)
        => new(Expression.Constant(x), Expression.Constant(y), Expression.Constant(z));

    /// <summary>
    /// Origin point (0,0) or (0,0,0)
    /// </summary>
    public static Point Origin2D => new(ZeroExpr, ZeroExpr);
    /// <summary>
    /// The origin $(0, 0, 0)$ of space.
    /// </summary>
    public static Point Origin3D => new(ZeroExpr, ZeroExpr, ZeroExpr);

    /// <summary>
    /// Distance to another point using Euclidean distance formula
    /// </summary>
    public Expression DistanceTo(Point other)
    {
        if (Is3D != other.Is3D)
        {
            throw new ArgumentException("Cannot calculate distance between 2D and 3D points");
        }

        return new FunctionExpression(KnownFunctions.Sqrt, SquaredDistanceTo(other));
    }

    /// <summary>
    /// Squared Euclidean distance to another point (exact, avoids the square root)
    /// </summary>
    public Expression SquaredDistanceTo(Point other)
    {
        if (Is3D != other.Is3D)
        {
            throw new ArgumentException("Cannot calculate distance between 2D and 3D points");
        }

        var dx = X - other.X;
        var dy = Y - other.Y;

        if (Is3D && other.Is3D)
        {
            var dz = Z! - other.Z!;
            return dx * dx + dy * dy + dz * dz;
        }

        return dx * dx + dy * dy;
    }

    /// <summary>
    /// Manhattan distance (sum of absolute coordinate differences)
    /// </summary>
    public Expression ManhattanDistanceTo(Point other)
    {
        if (Is3D != other.Is3D)
        {
            throw new ArgumentException("Cannot calculate distance between 2D and 3D points");
        }

        var dx = new FunctionExpression(KnownFunctions.Abs, X - other.X);
        var dy = new FunctionExpression(KnownFunctions.Abs, Y - other.Y);

        if (Is3D && other.Is3D)
        {
            var dz = new FunctionExpression(KnownFunctions.Abs, Z! - other.Z!);
            return dx + dy + dz;
        }

        return dx + dy;
    }

    /// <summary>
    /// Midpoint between this point and another
    /// </summary>
    public Point MidpointTo(Point other)
    {
        if (Is3D != other.Is3D)
        {
            throw new ArgumentException("Cannot calculate midpoint between 2D and 3D points");
        }

        var midX = (X + other.X) / Num(2);
        var midY = (Y + other.Y) / Num(2);

        if (Is3D && other.Is3D)
        {
            var midZ = (Z! + other.Z!) / Num(2);
            return new Point(midX, midY, midZ);
        }

        return new Point(midX, midY);
    }

    /// <summary>
    /// Evaluates to the distance $\sqrt{x^2 + y^2 (+ z^2)}$ of the point from the origin.
    /// The square root is taken in <c>double</c> and converted back, so the result is approximate unless the radicand is a perfect square.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // For points, evaluation could return distance from origin
        var dx = X.Evaluate(variables);
        var dy = Y.Evaluate(variables);

        if (Is3D)
        {
            var dz = Z!.Evaluate(variables);
            return RationalMath.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        return RationalMath.Sqrt(dx * dx + dy * dy);
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        var vars = X.GetVariables().Union(Y.GetVariables());
        if (Z != null)
        {
            vars = vars.Union(Z.GetVariables());
        }

        return vars;
    }

    /// <inheritdoc/>
    public override bool IsConstant => X.IsConstant && Y.IsConstant && (Z?.IsConstant ?? true);

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is IGeometryExpressionVisitor<T> geometryVisitor
            ? geometryVisitor.VisitPoint(this)
            : AsExpression().Accept(visitor);

    /// <summary>Expression seen by generic visitors: the distance from the origin (consistent with <see cref="Expression.Evaluate(IReadOnlyDictionary{string, Rational})"/>).</summary>
    private Expression AsExpression()
        => new FunctionExpression(KnownFunctions.Sqrt, SquaredDistanceTo(Is3D ? Origin3D : Origin2D));

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new Point(X.Simplify(), Y.Simplify(), Z?.Simplify());

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <inheritdoc/>
    public override string ToString()
        => Is3D ? $"({X}, {Y}, {Z})" : $"({X}, {Y})";
}

/// <summary>
/// Represents a bounding box (axis-aligned rectangle/cuboid) containing a shape
/// </summary>
public record BoundingBox : Expression
{
    /// <summary>
    /// Corner with the smallest coordinates.
    /// </summary>
    public Point MinPoint { get; }
    /// <summary>
    /// Corner with the largest coordinates.
    /// </summary>
    public Point MaxPoint { get; }

    /// <summary>
    /// Creates the axis-aligned box spanned by <paramref name="minPoint"/> and <paramref name="maxPoint"/>.
    /// </summary>
    public BoundingBox(Point minPoint, Point maxPoint)
    {
        if (minPoint.Is3D != maxPoint.Is3D)
        {
            throw new ArgumentException("Min and max points must have same dimensionality");
        }

        MinPoint = minPoint;
        MaxPoint = maxPoint;
    }

    /// <summary>
    /// Width of the bounding box
    /// </summary>
    public Expression Width => MaxPoint.X - MinPoint.X;

    /// <summary>
    /// Height of the bounding box
    /// </summary>
    public Expression Height => MaxPoint.Y - MinPoint.Y;

    /// <summary>
    /// Depth of the bounding box (3D only)
    /// </summary>
    public Expression? Depth => MinPoint.Is3D ? MaxPoint.Z! - MinPoint.Z! : null;

    /// <summary>
    /// Center point of the bounding box
    /// </summary>
    public Point Center => MinPoint.MidpointTo(MaxPoint);

    /// <summary>
    /// Checks if this bounding box contains a point
    /// </summary>
    public Expression Contains(Point point)
    {
        if (point.Is3D != MinPoint.Is3D)
        {
            throw new ArgumentException("Point dimensionality must match bounding box");
        }

        var containsX = Ge(point.X, MinPoint.X) & Le(point.X, MaxPoint.X);
        var containsY = Ge(point.Y, MinPoint.Y) & Le(point.Y, MaxPoint.Y);

        if (point.Is3D)
        {
            var containsZ = Ge(point.Z!, MinPoint.Z!) & Le(point.Z!, MaxPoint.Z!);
            return containsX & containsY & containsZ;
        }

        return containsX & containsY;
    }

    /// <summary>
    /// Evaluates to the area $w \cdot h$ (2D) or the volume $w \cdot h \cdot d$ (3D) of the box.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // Return volume/area of bounding box
        var width = Width.Evaluate(variables);
        var height = Height.Evaluate(variables);

        if (MinPoint.Is3D)
        {
            var depth = Depth!.Evaluate(variables);
            return width * height * depth;
        }

        return width * height;
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => MinPoint.GetVariables().Union(MaxPoint.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => MinPoint.IsConstant && MaxPoint.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is IGeometryExpressionVisitor<T> geometryVisitor
            ? geometryVisitor.VisitBoundingBox(this)
            : AsExpression().Accept(visitor);

    /// <summary>Expression seen by generic visitors: area (2D) or volume (3D), consistent with <see cref="Expression.Evaluate(IReadOnlyDictionary{string, Rational})"/>.</summary>
    private Expression AsExpression() => Depth is null ? Width * Height : Width * Height * Depth;

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new BoundingBox(SimplifyPoint(MinPoint), SimplifyPoint(MaxPoint));

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <inheritdoc/>
    public override string ToString()
        => $"BoundingBox[{MinPoint} -> {MaxPoint}]";
}

/// <summary>
/// Visitor interface for geometry expressions
/// </summary>
public interface IGeometryExpressionVisitor<out T>
{
    /// <summary>
    /// Visits a <see cref="Point"/>.
    /// </summary>
    T VisitPoint(Point point);
    /// <summary>
    /// Visits a <see cref="BoundingBox"/>.
    /// </summary>
    T VisitBoundingBox(BoundingBox boundingBox);
    /// <summary>
    /// Visits a <see cref="Triangle"/>.
    /// </summary>
    T VisitTriangle(Triangle triangle);
    /// <summary>
    /// Visits a <see cref="Circle"/>.
    /// </summary>
    T VisitCircle(Circle circle);
    /// <summary>
    /// Visits a <see cref="RegularPolygon"/>.
    /// </summary>
    T VisitRegularPolygon(RegularPolygon polygon);
    /// <summary>
    /// Visits a <see cref="Rectangle"/>.
    /// </summary>
    T VisitRectangle(Rectangle rectangle);
    /// <summary>
    /// Visits a <see cref="Polygon"/>.
    /// </summary>
    T VisitPolygon(Polygon polygon);
}

/// <summary>
/// Triangle - fundamental shape in plane geometry
/// </summary>
public record Triangle(Point A, Point B, Point C) : GeometricShape
{
    /// <summary>
    /// Side lengths a, b, c opposite to vertices A, B, C respectively
    /// </summary>
    public Expression SideA => B.DistanceTo(C);  // Side opposite to vertex A
    /// <summary>
    /// Length $b$ of the side opposite to vertex $B$.
    /// </summary>
    public Expression SideB => A.DistanceTo(C);  // Side opposite to vertex B  
    /// <summary>
    /// Length $c$ of the side opposite to vertex $C$.
    /// </summary>
    public Expression SideC => A.DistanceTo(B);  // Side opposite to vertex C

    /// <summary>
    /// Semi-perimeter $s = \frac{a+b+c}{2}$.
    /// </summary>
    public Expression SemiPerimeter => Perimeter / Num(2);

    /// <summary>
    /// Triangle area by Heron's formula $A = \sqrt{s(s-a)(s-b)(s-c)}$; stays symbolic because of the square root.
    /// where s is the semi-perimeter
    /// </summary>
    public override Expression Area
    {
        get
        {
            var s = SemiPerimeter;
            var a = SideA;
            var b = SideB;
            var c = SideC;

            // Heron's formula: Area = √[s(s-a)(s-b)(s-c)]
            return new FunctionExpression(KnownFunctions.Sqrt, s * (s - a) * (s - b) * (s - c));
        }
    }

    /// <summary>
    /// Triangle perimeter $U = a + b + c$.
    /// </summary>
    public override Expression Perimeter => SideA + SideB + SideC;

    /// <summary>
    /// Centroid $G = \frac{A + B + C}{3}$.
    /// </summary>
    public override Point Centroid
    {
        get
        {
            var third = Num(3);
            var centroidX = (A.X + B.X + C.X) / third;
            var centroidY = (A.Y + B.Y + C.Y) / third;

            if (A.Is3D)
            {
                var centroidZ = (A.Z! + B.Z! + C.Z!) / third;
                return new Point(centroidX, centroidY, centroidZ);
            }

            return new Point(centroidX, centroidY);
        }
    }

    /// <summary>
    /// Check if point is inside triangle using barycentric coordinates
    /// </summary>
    public override Expression Contains(Point point)
    {
        if (point.Is3D != A.Is3D)
        {
            throw new ArgumentException("Point dimensionality must match triangle");
        }

        // Barycentric coordinates (u, v) of P w.r.t. A, with the common positive denominator kept
        // unnormalised so that everything stays exact:  u, v >= 0  and  u + v <= 1.
        // Works in 2D and 3D (3D additionally requires P to lie in the triangle's plane).
        static Expression Dot(Point p, Point q)
            => p.Is3D ? p.X * q.X + p.Y * q.Y + p.Z! * q.Z! : p.X * q.X + p.Y * q.Y;
        static Point Sub(Point p, Point q)
            => p.Is3D ? new Point(p.X - q.X, p.Y - q.Y, p.Z! - q.Z!) : new Point(p.X - q.X, p.Y - q.Y);

        var v0 = Sub(B, A);
        var v1 = Sub(C, A);
        var v2 = Sub(point, A);

        var d00 = Dot(v0, v0);
        var d01 = Dot(v0, v1);
        var d11 = Dot(v1, v1);
        var d20 = Dot(v2, v0);
        var d21 = Dot(v2, v1);

        var denom = d00 * d11 - d01 * d01;
        var un = d11 * d20 - d01 * d21;
        var vn = d00 * d21 - d01 * d20;

        var inside = Ge(un, ZeroExpr) & Ge(vn, ZeroExpr) & Le(un + vn, denom);

        if (A.Is3D)
        {
            // coplanarity: (v0 x v1) . v2 = 0
            var cx = v0.Y * v1.Z! - v0.Z! * v1.Y;
            var cy = v0.Z! * v1.X - v0.X * v1.Z!;
            var cz = v0.X * v1.Y - v0.Y * v1.X;
            inside = inside & Eq(cx * v2.X + cy * v2.Y + cz * v2.Z!, ZeroExpr);
        }

        return inside;
    }

    /// <summary>
    /// Axis-aligned box through the three vertices, built from symbolic <c>min</c>/<c>max</c> of the coordinates.
    /// </summary>
    public override BoundingBox BoundingBox
    {
        get
        {
            // Find min/max coordinates
            var minX = Min(Min(A.X, B.X), C.X);
            var maxX = Max(Max(A.X, B.X), C.X);
            var minY = Min(Min(A.Y, B.Y), C.Y);
            var maxY = Max(Max(A.Y, B.Y), C.Y);

            if (A.Is3D)
            {
                var minZ = Min(Min(A.Z!, B.Z!), C.Z!);
                var maxZ = Max(Max(A.Z!, B.Z!), C.Z!);
                return new BoundingBox(new Point(minX, minY, minZ), new Point(maxX, maxY, maxZ));
            }

            return new BoundingBox(new Point(minX, minY), new Point(maxX, maxY));
        }
    }

    /// <summary>
    /// Angle at vertex A (in radians)
    /// </summary>
    public Expression AngleA => AngleByLawOfCosines(SideB, SideC, SideA);

    /// <summary>
    /// Angle at vertex B (in radians)
    /// </summary>
    public Expression AngleB => AngleByLawOfCosines(SideA, SideC, SideB);

    /// <summary>
    /// Angle at vertex C (in radians)
    /// </summary>
    public Expression AngleC => AngleByLawOfCosines(SideA, SideB, SideC);

    /// <summary>
    /// Angle by the law of cosines $\cos\alpha = \frac{b^2 + c^2 - a^2}{2bc}$.
    /// where 'a' is the side opposite to the angle, 'b' and 'c' are the adjacent sides
    /// </summary>
    private static Expression AngleByLawOfCosines(Expression adjacentSide1, Expression adjacentSide2, Expression oppositeSide)
    {
        // cos(angle) = (b² + c² - a²) / (2bc)
        var b2 = adjacentSide1 * adjacentSide1;
        var c2 = adjacentSide2 * adjacentSide2;
        var a2 = oppositeSide * oppositeSide;
        var cosValue = (b2 + c2 - a2) / (Num(2) * adjacentSide1 * adjacentSide2);

        return new FunctionExpression(KnownFunctions.Acos, cosValue);
    }

    /// <summary>
    /// Checks if this is a right triangle (has a 90° angle)
    /// </summary>
    public Expression IsRightTriangle
    {
        get
        {
            // Converse of Pythagoras on the squared side lengths (exact, no angle approximation)
            var a2 = B.SquaredDistanceTo(C);
            var b2 = A.SquaredDistanceTo(C);
            var c2 = A.SquaredDistanceTo(B);
            return Eq(a2 + b2, c2) | Eq(a2 + c2, b2) | Eq(b2 + c2, a2);
        }
    }

    /// <summary>
    /// Evaluates the shape's measure, i.e. its <see cref="Area"/> (consistent with the expression seen by generic visitors).
    /// Square roots and absolute values in the area evaluate exactly when the result is rational and to the context accuracy otherwise.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => Area.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => A.GetVariables().Union(B.GetVariables()).Union(C.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => A.IsConstant && B.IsConstant && C.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is IGeometryExpressionVisitor<T> geometryVisitor
            ? geometryVisitor.VisitTriangle(this)
            : AsExpression().Accept(visitor);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new Triangle(SimplifyPoint(A), SimplifyPoint(B), SimplifyPoint(C));

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"Triangle[{A}, {B}, {C}]";
}
