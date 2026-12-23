using System;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Geometry;

/// <summary>
/// 3D Vector operations
/// Implements exact vector arithmetic with rational numbers
/// </summary>
public class Vector3D
{
    /// <summary>
    /// $x$-component.
    /// </summary>
    public Expression X { get; }
    /// <summary>
    /// $y$-component.
    /// </summary>
    public Expression Y { get; }
    /// <summary>
    /// $z$-component.
    /// </summary>
    public Expression Z { get; }

    /// <summary>
    /// Creates the vector $(x, y, z)$ from symbolic components.
    /// </summary>
    public Vector3D(Expression x, Expression y, Expression z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    /// <summary>
    /// Creates the vector $(x, y, z)$ from exact rational components.
    /// </summary>
    public Vector3D(Rational x, Rational y, Rational z)
        : this(Expression.Constant(x), Expression.Constant(y), Expression.Constant(z))
    {
    }

    /// <summary>
    /// Zero vector (0, 0, 0)
    /// </summary>
    public static Vector3D Zero => new(Rational.Zero, Rational.Zero, Rational.Zero);

    /// <summary>
    /// Unit vectors along axes
    /// </summary>
    public static Vector3D UnitX => new(Rational.One, Rational.Zero, Rational.Zero);
    /// <summary>
    /// Unit vector $\mathbf{e}_y = (0, 1, 0)$.
    /// </summary>
    public static Vector3D UnitY => new(Rational.Zero, Rational.One, Rational.Zero);
    /// <summary>
    /// Unit vector $\mathbf{e}_z = (0, 0, 1)$.
    /// </summary>
    public static Vector3D UnitZ => new(Rational.Zero, Rational.Zero, Rational.One);

    /// <summary>
    /// Magnitude $|\mathbf{v}| = \sqrt{x^2 + y^2 + z^2}$; symbolic.
    /// </summary>
    public Expression Magnitude()
    {
        return Expression.Sqrt(X * X + Y * Y + Z * Z);
    }

    /// <summary>
    /// Squared magnitude (avoids square root)
    /// </summary>
    public Expression MagnitudeSquared()
    {
        return X * X + Y * Y + Z * Z;
    }

    /// <summary>
    /// Unit vector in same direction
    /// </summary>
    public Vector3D Normalize()
    {
        var mag = Magnitude();
        return new Vector3D(X / mag, Y / mag, Z / mag);
    }

    /// <summary>
    /// Vector addition
    /// </summary>
    public static Vector3D operator +(Vector3D a, Vector3D b)
    {
        return new Vector3D(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    }

    /// <summary>
    /// Vector subtraction
    /// </summary>
    public static Vector3D operator -(Vector3D a, Vector3D b)
    {
        return new Vector3D(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    }

    /// <summary>
    /// Scalar multiplication
    /// </summary>
    public static Vector3D operator *(Expression scalar, Vector3D v)
    {
        return new Vector3D(scalar * v.X, scalar * v.Y, scalar * v.Z);
    }

    /// <summary>
    /// Scalar multiple $\mathbf{v}\,\lambda$.
    /// </summary>
    public static Vector3D operator *(Vector3D v, Expression scalar)
    {
        return scalar * v;
    }

    /// <summary>
    /// Scalar division
    /// </summary>
    public static Vector3D operator /(Vector3D v, Expression scalar)
    {
        return new Vector3D(v.X / scalar, v.Y / scalar, v.Z / scalar);
    }

    /// <summary>
    /// Negation
    /// </summary>
    public static Vector3D operator -(Vector3D v)
    {
        return new Vector3D(-v.X, -v.Y, -v.Z);
    }

    /// <summary>
    /// Scalar product $\mathbf{a}\cdot\mathbf{b} = a_1 b_1 + a_2 b_2 + a_3 b_3$.
    /// </summary>
    public Expression Dot(Vector3D other)
    {
        return X * other.X + Y * other.Y + Z * other.Z;
    }

    /// <summary>
    /// Vector product $\mathbf{a}\times\mathbf{b} = (a_2 b_3 - a_3 b_2,\; a_3 b_1 - a_1 b_3,\; a_1 b_2 - a_2 b_1)$.
    /// Result is perpendicular to both input vectors
    /// </summary>
    public Vector3D Cross(Vector3D other)
    {
        return new Vector3D(
            Y * other.Z - Z * other.Y,
            Z * other.X - X * other.Z,
            X * other.Y - Y * other.X
        );
    }

    /// <summary>
    /// Scalar triple product $[\mathbf{a},\mathbf{b},\mathbf{c}] = \mathbf{a}\cdot(\mathbf{b}\times\mathbf{c})$.
    /// Gives volume of parallelepiped
    /// </summary>
    public static Expression ScalarTriple(Vector3D a, Vector3D b, Vector3D c)
    {
        return a.Dot(b.Cross(c));
    }

    /// <summary>
    /// Vector triple product $\mathbf{a}\times(\mathbf{b}\times\mathbf{c}) = \mathbf{b}(\mathbf{a}\cdot\mathbf{c}) - \mathbf{c}(\mathbf{a}\cdot\mathbf{b})$ (BAC-CAB rule).
    /// </summary>
    public static Vector3D VectorTriple(Vector3D a, Vector3D b, Vector3D c)
    {
        var ac = a.Dot(c);
        var ab = a.Dot(b);
        return ac * b - ab * c;
    }

    /// <summary>
    /// Angle $\theta = \arccos\frac{\mathbf{a}\cdot\mathbf{b}}{|\mathbf{a}||\mathbf{b}|}$ between two vectors.
    /// </summary>
    public Expression AngleTo(Vector3D other)
    {
        var cosAngle = Dot(other) / (Magnitude() * other.Magnitude());
        return Trigonometry.Acos(cosAngle);
    }

    /// <summary>
    /// Parallel test $\mathbf{a}\times\mathbf{b} = \mathbf{0}$, decided exactly (components are evaluated or tested at sample points).
    /// </summary>
    public bool IsParallelTo(Vector3D other, EvaluationContext? context = null)
    {
        var cross = Cross(other);
        return ExactTests.IsZero(cross.X, context) && ExactTests.IsZero(cross.Y, context) && ExactTests.IsZero(cross.Z, context);
    }

    /// <summary>
    /// Perpendicular test $\mathbf{a}\cdot\mathbf{b} = 0$, decided exactly.
    /// </summary>
    public bool IsPerpendicularTo(Vector3D other, EvaluationContext? context = null)
    {
        return ExactTests.IsZero(Dot(other), context);
    }

    /// <summary>
    /// Project this vector onto another vector
    /// proj_b(a) = ((a·b)/|b|²) * b
    /// </summary>
    public Vector3D ProjectOnto(Vector3D other)
    {
        var scalar = Dot(other) / other.MagnitudeSquared();
        return scalar * other;
    }

    /// <summary>
    /// Reject from another vector (perpendicular component)
    /// </summary>
    public Vector3D RejectFrom(Vector3D other)
    {
        return this - ProjectOnto(other);
    }

    /// <summary>
    /// Reflect across a normal vector
    /// </summary>
    public Vector3D Reflect(Vector3D normal)
    {
        var two = Expression.Constant(new Rational(2));
        return this - (two * Dot(normal) / normal.MagnitudeSquared()) * normal;
    }

    /// <summary>
    /// Rotate around an axis using Rodrigues' formula
    /// </summary>
    public Vector3D RotateAroundAxis(Vector3D axis, Expression angle)
    {
        var k = axis.Normalize();
        var cosTheta = Expression.Cos(angle);
        var sinTheta = Expression.Sin(angle);
        var oneMinusCos = Expression.Constant(Rational.One) - cosTheta;

        return cosTheta * this + sinTheta * k.Cross(this) + oneMinusCos * k.Dot(this) * k;
    }
}

/// <summary>
/// Line in 3D space.
/// </summary>
public class Line3D
{
    /// <summary>
    /// Base point $\mathbf{r}_0$ of the line.
    /// </summary>
    public Vector3D Point { get; }
    /// <summary>
    /// Direction $\mathbf{d}$ as given (not normalised, so rational lines stay rational; see <see cref="UnitDirection"/>).
    /// </summary>
    public Vector3D Direction { get; }

    /// <summary>
    /// Creates the line $\mathbf{r}_0 + t\,\mathbf{d}$; the direction is kept as given.
    /// </summary>
    public Line3D(Vector3D point, Vector3D direction)
    {
        Point = point;
        Direction = direction;
    }

    /// <summary>The direction scaled to length 1 (contains a square root unless the length is rational).</summary>
    public Vector3D UnitDirection => Direction.Normalize();

    /// <summary>
    /// Point $\mathbf{r}_0 + t\,\mathbf{d}$ at parameter $t$.
    /// </summary>
    public Vector3D GetPoint(Expression t)
    {
        return Point + t * Direction;
    }

    /// <summary>True if <paramref name="point"/> lies on the line (exact test: $(p - p_0)\times d = 0$).</summary>
    public bool Contains(Vector3D point, EvaluationContext? context = null)
        => (point - Point).IsParallelTo(Direction, context);

    /// <summary>
    /// Distance $\frac{|\mathbf{d}\times(\mathbf{p} - \mathbf{r}_0)|}{|\mathbf{d}|}$ of a point from the line; $|\mathbf{d}| = 1$ here.
    /// </summary>
    public Expression DistanceTo(Vector3D point)
    {
        var diff = point - Point;
        return Direction.Cross(diff).Magnitude() / Direction.Magnitude();
    }

    /// <summary>
    /// Closest point on line to given point
    /// </summary>
    public Vector3D ClosestPointTo(Vector3D point)
    {
        var diff = point - Point;
        var t = diff.Dot(Direction) / Direction.MagnitudeSquared();
        return GetPoint(t);
    }

    /// <summary>
    /// Distance between two skew lines
    /// </summary>
    public Expression DistanceTo(Line3D other, EvaluationContext? context = null)
    {
        var w = Point - other.Point;
        var cross = Direction.Cross(other.Direction);

        // Lines are parallel
        if (ExactTests.IsZero(cross.MagnitudeSquared(), context))
        {
            return other.DistanceTo(Point);
        }

        // Skew lines: |w·(d₁×d₂)|/|d₁×d₂|
        return Expression.Abs(Vector3D.ScalarTriple(w, Direction, other.Direction)) / cross.Magnitude();
    }
}

/// <summary>
/// Plane in 3D space.
/// </summary>
public class Plane3D
{
    /// <summary>
    /// Point $\mathbf{r}_0$ on the plane.
    /// </summary>
    public Vector3D Point { get; }
    /// <summary>
    /// Normal $\mathbf{n}$ as given (not normalised; see <see cref="UnitNormal"/>).
    /// </summary>
    public Vector3D Normal { get; }

    /// <summary>
    /// Creates the plane $\mathbf{n}\cdot(\mathbf{r} - \mathbf{r}_0) = 0$; the normal is kept as given.
    /// </summary>
    public Plane3D(Vector3D point, Vector3D normal)
    {
        Point = point;
        Normal = normal;
    }

    /// <summary>The normal scaled to length 1 (contains a square root unless the length is rational).</summary>
    public Vector3D UnitNormal => Normal.Normalize();

    /// <summary>
    /// Create plane from three points
    /// </summary>
    public static Plane3D FromThreePoints(Vector3D p1, Vector3D p2, Vector3D p3)
    {
        var v1 = p2 - p1;
        var v2 = p3 - p1;
        var normal = v1.Cross(v2);
        return new Plane3D(p1, normal);
    }

    /// <summary>
    /// Distance $|\mathbf{n}\cdot(\mathbf{p} - \mathbf{r}_0)|$ of a point from the plane, for a unit normal $\mathbf{n}$.
    /// </summary>
    public Expression DistanceTo(Vector3D point)
    {
        return Expression.Abs((point - Point).Dot(Normal)) / Normal.Magnitude();
    }

    /// <summary>
    /// Signed distance (positive on normal side)
    /// </summary>
    public Expression SignedDistanceTo(Vector3D point)
    {
        return (point - Point).Dot(Normal) / Normal.Magnitude();
    }

    /// <summary>
    /// Project point onto plane
    /// </summary>
    public Vector3D ProjectPoint(Vector3D point)
    {
        var s = (point - Point).Dot(Normal) / Normal.MagnitudeSquared();
        return point - s * Normal;
    }

    /// <summary>
    /// Reflect point across plane
    /// </summary>
    public Vector3D ReflectPoint(Vector3D point)
    {
        var s = (point - Point).Dot(Normal) / Normal.MagnitudeSquared();
        var two = Expression.Constant(new Rational(2));
        return point - two * s * Normal;
    }

    /// <summary>
    /// Check if point is on plane
    /// </summary>
    public bool Contains(Vector3D point, EvaluationContext? context = null)
    {
        return ExactTests.IsZero((point - Point).Dot(Normal), context);
    }

    /// <summary>
    /// Intersection with line
    /// </summary>
    public Vector3D? IntersectLine(Line3D line, EvaluationContext? context = null)
    {
        var denominator = line.Direction.Dot(Normal);

        // Line is parallel to plane
        if (ExactTests.IsZero(denominator, context))
        {
            return Contains(line.Point, context) ? line.Point : null;
        }

        // Calculate intersection parameter
        var t = (Point - line.Point).Dot(Normal) / denominator;
        return line.GetPoint(t);
    }

    /// <summary>
    /// Intersection with another plane (returns line)
    /// </summary>
    /// <remarks>
    /// Known limitation: the direction $\mathbf{n}_1 \times \mathbf{n}_2$ is correct, but the base point is merely the base point of this plane, which in general does not lie on both planes.
    /// </remarks>
    public Line3D? IntersectPlane(Plane3D other, EvaluationContext? context = null)
    {
        var n1 = Normal;
        var n2 = other.Normal;
        var direction = n1.Cross(n2);

        // Planes are parallel
        if (ExactTests.IsZero(direction.MagnitudeSquared(), context))
        {
            return null;
        }

        // Base point: the point of the line closest to the origin, p = a n1 + b n2 with n_i . p = n_i . p_i
        // (Gram system with determinant |n1 x n2|^2 != 0; only rational operations).
        var c1 = n1.Dot(Point);
        var c2 = n2.Dot(other.Point);
        var n11 = n1.Dot(n1);
        var n12 = n1.Dot(n2);
        var n22 = n2.Dot(n2);
        var gram = n11 * n22 - n12 * n12;
        var alpha = (c1 * n22 - c2 * n12) / gram;
        var beta = (c2 * n11 - c1 * n12) / gram;
        var point = alpha * n1 + beta * n2;
        return new Line3D(new Vector3D(ExactTests.Fold(point.X, context), ExactTests.Fold(point.Y, context), ExactTests.Fold(point.Z, context)),
                          new Vector3D(ExactTests.Fold(direction.X, context), ExactTests.Fold(direction.Y, context), ExactTests.Fold(direction.Z, context)));
    }
}

/// <summary>
/// Coordinate transformations in space
/// </summary>
public static class CoordinateTransform3D
{
    /// <summary>
    /// Create translation transformation
    /// </summary>
    public static Func<Vector3D, Vector3D> Translation(Vector3D offset)
    {
        return v => v + offset;
    }

    /// <summary>
    /// Create scaling transformation
    /// </summary>
    public static Func<Vector3D, Vector3D> Scaling(Expression sx, Expression sy, Expression sz)
    {
        return v => new Vector3D(sx * v.X, sy * v.Y, sz * v.Z);
    }

    /// <summary>
    /// Create uniform scaling
    /// </summary>
    public static Func<Vector3D, Vector3D> UniformScaling(Expression scale)
    {
        return v => scale * v;
    }

    /// <summary>
    /// Rotation around X-axis
    /// </summary>
    public static Func<Vector3D, Vector3D> RotationX(Expression angle)
    {
        var cos = Expression.Cos(angle);
        var sin = Expression.Sin(angle);

        return v => new Vector3D(
            v.X,
            cos * v.Y - sin * v.Z,
            sin * v.Y + cos * v.Z
        );
    }

    /// <summary>
    /// Rotation around Y-axis
    /// </summary>
    public static Func<Vector3D, Vector3D> RotationY(Expression angle)
    {
        var cos = Expression.Cos(angle);
        var sin = Expression.Sin(angle);

        return v => new Vector3D(
            cos * v.X + sin * v.Z,
            v.Y,
            -sin * v.X + cos * v.Z
        );
    }

    /// <summary>
    /// Rotation around Z-axis
    /// </summary>
    public static Func<Vector3D, Vector3D> RotationZ(Expression angle)
    {
        var cos = Expression.Cos(angle);
        var sin = Expression.Sin(angle);

        return v => new Vector3D(
            cos * v.X - sin * v.Y,
            sin * v.X + cos * v.Y,
            v.Z
        );
    }

    /// <summary>
    /// Reflection through plane with normal n passing through origin
    /// </summary>
    public static Func<Vector3D, Vector3D> Reflection(Vector3D normal)
    {
        var two = Expression.Constant(new Rational(2));
        var nn = normal.MagnitudeSquared();

        return v => v - (two * v.Dot(normal) / nn) * normal;
    }

    /// <summary>Polar coordinates of a plane point: $r = \sqrt{x^2+y^2}$, $\theta = \operatorname{atan2}(y, x)$.</summary>
    public static (Expression r, Expression theta) ToPolar(Expression x, Expression y)
        => (Expression.Sqrt(x * x + y * y), Trigonometry.Atan2(y, x));

    /// <summary>Cartesian coordinates from polar coordinates: $x = r\cos\theta$, $y = r\sin\theta$.</summary>
    public static (Expression x, Expression y) FromPolar(Expression r, Expression theta)
        => (r * Expression.Cos(theta), r * Expression.Sin(theta));

    /// <summary>Rotation by <paramref name="angle"/> about an arbitrary axis through the origin (Rodrigues' formula).</summary>
    public static Func<Vector3D, Vector3D> RotationAboutAxis(Vector3D axis, Expression angle)
        => v => v.RotateAroundAxis(axis, angle);

    /// <summary>Composition: applies <paramref name="first"/>, then <paramref name="second"/>.</summary>
    public static Func<Vector3D, Vector3D> Compose(Func<Vector3D, Vector3D> first, Func<Vector3D, Vector3D> second)
        => v => second(first(v));

    /// <summary>
    /// Convert Cartesian to spherical coordinates
    /// (r, θ, φ) where θ is azimuth, φ is polar angle
    /// </summary>
    public static (Expression r, Expression theta, Expression phi) ToSpherical(Vector3D v)
    {
        var r = v.Magnitude();
        var theta = Trigonometry.Atan2(v.Y, v.X);
        var phi = Trigonometry.Acos(v.Z / r);
        return (r, theta, phi);
    }

    /// <summary>
    /// Convert spherical to Cartesian coordinates
    /// </summary>
    public static Vector3D FromSpherical(Expression r, Expression theta, Expression phi)
    {
        var sinPhi = Expression.Sin(phi);
        return new Vector3D(
            r * sinPhi * Expression.Cos(theta),
            r * sinPhi * Expression.Sin(theta),
            r * Expression.Cos(phi)
        );
    }

    /// <summary>
    /// Convert Cartesian to cylindrical coordinates
    /// </summary>
    public static (Expression rho, Expression theta, Expression z) ToCylindrical(Vector3D v)
    {
        var rho = Expression.Sqrt(v.X * v.X + v.Y * v.Y);
        var theta = Trigonometry.Atan2(v.Y, v.X);
        return (rho, theta, v.Z);
    }

    /// <summary>
    /// Convert cylindrical to Cartesian coordinates
    /// </summary>
    public static Vector3D FromCylindrical(Expression rho, Expression theta, Expression z)
    {
        return new Vector3D(
            rho * Expression.Cos(theta),
            rho * Expression.Sin(theta),
            z
        );
    }
}
