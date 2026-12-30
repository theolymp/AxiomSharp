namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Vector analytical geometry operations.
/// Provides vector operations in 2D and 3D space, including lines, planes, and distances.
/// </summary>
/// <remarks>
/// Predicates (parallel, orthogonal, contains, coplanar) are decided exactly: components are evaluated (with the optional
/// <see cref="EvaluationContext"/> binding variables) or simplified and compared with $0$; no square roots are needed.
/// Constructions (intersections, projections, reflections) use only rational operations and keep symbolic entries symbolic.
/// Distances and angles contain square roots and inverse trigonometric functions; they are returned as expressions that
/// <c>Evaluate</c> exactly when the result is rational and to the context accuracy otherwise.
/// </remarks>
public static class VectorGeometry
{
    private static Expression One => Expression.Constant(Rational.One);
    private static Expression Two => Expression.Constant(new Rational(2));

    /// <summary>
    /// Create a line in parametric form: P = P0 + t*v
    /// </summary>
    public record ParametricLine(Vector Point, Vector Direction)
    {
        /// <summary>
        /// Get a point on the line for parameter t
        /// </summary>
        public Vector GetPoint(Expression t) => Point + Direction * t;

        /// <summary>
        /// Check if a point lies on the line: $(\mathbf{p}-\mathbf{p}_0)$ is parallel to the direction (exact).
        /// </summary>
        public bool ContainsPoint(Vector point, EvaluationContext? context = null)
            => IsParallel(point - Point, Direction, context);

        /// <summary>
        /// Distance from a point to this line: $|(\mathbf{p}-\mathbf{p}_0)\times\mathbf{v}|/|\mathbf{v}|$ (3D).
        /// </summary>
        public Expression DistanceToPoint(Vector point)
        {
            if (Point.Dimension != 3 || Direction.Dimension != 3 || point.Dimension != 3)
            {
                throw new InvalidOperationException("Distance to line requires 3D vectors");
            }

            var diff = point - Point;
            var cross = diff.CrossProduct(Direction);
            return cross.Magnitude / Direction.Magnitude;
        }
    }

    /// <summary>
    /// Create a plane in point-normal form: n · (P - P0) = 0
    /// </summary>
    public record Plane(Vector Point, Vector Normal)
    {
        /// <summary>
        /// Check if a point lies on the plane: $(\mathbf{p}-\mathbf{p}_0)\cdot\mathbf{n} = 0$ (exact).
        /// </summary>
        public bool ContainsPoint(Vector point, EvaluationContext? context = null)
            => Exact.IsZero((point - Point).DotProduct(Normal), context);

        /// <summary>
        /// Distance from a point to this plane: $|(\mathbf{p}-\mathbf{p}_0)\cdot\mathbf{n}|/|\mathbf{n}|$.
        /// </summary>
        public Expression DistanceToPoint(Vector point)
        {
            var diff = point - Point;
            var dot = diff.DotProduct(Normal);
            return new FunctionExpression(KnownFunctions.Abs, dot) / Normal.Magnitude;
        }

        /// <summary>
        /// Get plane equation in general form: ax + by + cz + d = 0
        /// </summary>
        public (Expression a, Expression b, Expression c, Expression d) GetGeneralForm()
        {
            if (Normal.Dimension != 3)
            {
                throw new InvalidOperationException("General form requires 3D plane");
            }

            var a = Normal[0];
            var b = Normal[1];
            var c = Normal[2];
            var d = -(a * Point[0] + b * Point[1] + c * Point[2]);

            return (a, b, c, d);
        }
    }

    /// <summary>
    /// Check if two vectors are parallel (one is a multiple of the other, the zero vector is parallel to every vector):
    /// all $2\times 2$ minors of the matrix with rows $\mathbf{v}_1,\mathbf{v}_2$ vanish. In 3D this is $\mathbf{v}_1\times\mathbf{v}_2=\mathbf{0}$.
    /// </summary>
    public static bool IsParallel(Vector v1, Vector v2, EvaluationContext? context = null)
    {
        if (v1.Dimension != v2.Dimension)
        {
            return false;
        }

        for (int i = 0; i < v1.Dimension; i++)
        {
            for (int j = i + 1; j < v1.Dimension; j++)
            {
                if (!Exact.IsZero(v1[i] * v2[j] - v1[j] * v2[i], context))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Check if two vectors are orthogonal: $\mathbf{v}_1\cdot\mathbf{v}_2 = 0$ (exact).
    /// </summary>
    public static bool IsOrthogonal(Vector v1, Vector v2, EvaluationContext? context = null)
        => Exact.IsZero(v1.DotProduct(v2), context);

    /// <summary>
    /// Angle between two lines (angle of the direction vectors)
    /// </summary>
    public static Expression AngleBetweenLines(ParametricLine line1, ParametricLine line2)
    {
        return AngleBetweenVectors(line1.Direction, line2.Direction);
    }

    /// <summary>
    /// Angle between two planes (angle between normals)
    /// </summary>
    public static Expression AngleBetweenPlanes(Plane plane1, Plane plane2)
    {
        return AngleBetweenVectors(plane1.Normal, plane2.Normal);
    }

    /// <summary>
    /// Angle between a line and a plane: $\arcsin\bigl(|\mathbf{v}\cdot\mathbf{n}|/(|\mathbf{v}||\mathbf{n}|)\bigr)$.
    /// </summary>
    public static Expression AngleBetweenLineAndPlane(ParametricLine line, Plane plane)
    {
        var dot = line.Direction.DotProduct(plane.Normal);
        var sinAngle = new FunctionExpression(KnownFunctions.Abs, dot) /
                       (line.Direction.Magnitude * plane.Normal.Magnitude);
        return new FunctionExpression(KnownFunctions.Asin, sinAngle);
    }

    /// <summary>
    /// Angle between two vectors: $\arccos\bigl(\mathbf{v}_1\cdot\mathbf{v}_2/(|\mathbf{v}_1||\mathbf{v}_2|)\bigr)$.
    /// </summary>
    public static Expression AngleBetweenVectors(Vector v1, Vector v2)
    {
        var dot = v1.DotProduct(v2);
        var cosAngle = dot / (v1.Magnitude * v2.Magnitude);
        return new FunctionExpression(KnownFunctions.Acos, cosAngle);
    }

    /// <summary>
    /// Intersection point of a line and a plane; <c>null</c> if the line is parallel to the plane (exact test).
    /// </summary>
    public static Vector? IntersectionLineAndPlane(ParametricLine line, Plane plane, EvaluationContext? context = null)
    {
        var dot = line.Direction.DotProduct(plane.Normal);

        // Lines parallel to plane if dot product is zero
        if (Exact.IsZero(dot, context))
        {
            return null;
        }

        // Solve for parameter t: n · (P0 + t*v - Q0) = 0
        var diff = plane.Point - line.Point;
        var t = diff.DotProduct(plane.Normal) / dot;

        return line.GetPoint(t);
    }

    /// <summary>
    /// Intersection line of two planes (3D); <c>null</c> if the planes are parallel.
    /// The direction is $\mathbf{n}_1\times\mathbf{n}_2$; the base point is the point of the line closest to the origin,
    /// $\mathbf{p} = \alpha\mathbf{n}_1 + \beta\mathbf{n}_2$ with $\alpha,\beta$ from
    /// $\mathbf{n}_i\cdot\mathbf{p} = -d_i$ (Gram system, determinant $|\mathbf{n}_1\times\mathbf{n}_2|^2 \neq 0$).
    /// </summary>
    public static ParametricLine? IntersectionOfPlanes(Plane plane1, Plane plane2, EvaluationContext? context = null)
    {
        if (plane1.Normal.Dimension != 3 || plane2.Normal.Dimension != 3)
        {
            throw new InvalidOperationException("Plane intersection requires 3D planes");
        }

        var n1 = plane1.Normal;
        var n2 = plane2.Normal;
        var direction = n1.CrossProduct(n2);
        if (Exact.IsZeroVector(direction, context))
        {
            return null; // Planes are parallel (or equal)
        }

        var (_, _, _, d1) = plane1.GetGeneralForm();
        var (_, _, _, d2) = plane2.GetGeneralForm();
        d1 = Exact.Fold(d1, context);
        d2 = Exact.Fold(d2, context);
        var n11 = Exact.Fold(n1.DotProduct(n1), context);
        var n12 = Exact.Fold(n1.DotProduct(n2), context);
        var n22 = Exact.Fold(n2.DotProduct(n2), context);
        var gram = Exact.Fold(n11 * n22 - n12 * n12, context);
        var alpha = Exact.Fold((-d1 * n22 + d2 * n12) / gram, context);
        var beta = Exact.Fold((-d2 * n11 + d1 * n12) / gram, context);
        var point = new Vector([.. Enumerable.Range(0, 3).Select(i => Exact.Fold(n1[i] * alpha + n2[i] * beta, context))]);
        return new ParametricLine(point, new Vector([.. direction.Elements.Select(c => Exact.Fold(c, context))]));
    }

    /// <summary>
    /// Distance between two parallel lines.
    /// </summary>
    public static Expression DistanceBetweenParallelLines(ParametricLine line1, ParametricLine line2, EvaluationContext? context = null)
    {
        if (!IsParallel(line1.Direction, line2.Direction, context))
        {
            throw new InvalidOperationException("Lines are not parallel");
        }

        return line1.DistanceToPoint(line2.Point);
    }

    /// <summary>
    /// Distance between two skew lines: $|(\mathbf{q}_2-\mathbf{q}_1)\cdot(\mathbf{v}_1\times\mathbf{v}_2)|/|\mathbf{v}_1\times\mathbf{v}_2|$.
    /// </summary>
    public static Expression DistanceBetweenSkewLines(ParametricLine line1, ParametricLine line2)
    {
        if (line1.Direction.Dimension != 3 || line2.Direction.Dimension != 3)
        {
            throw new InvalidOperationException("Skew lines require 3D space");
        }

        var cross = line1.Direction.CrossProduct(line2.Direction);
        var diff = line2.Point - line1.Point;
        var dot = diff.DotProduct(cross);

        return new FunctionExpression(KnownFunctions.Abs, dot) / cross.Magnitude;
    }

    /// <summary>
    /// Project vector a onto vector b: $\frac{\mathbf{a}\cdot\mathbf{b}}{\mathbf{b}\cdot\mathbf{b}}\mathbf{b}$.
    /// </summary>
    public static Vector ProjectVectorOntoVector(Vector a, Vector b)
    {
        var scalar = a.DotProduct(b) / b.DotProduct(b);
        return b * scalar;
    }

    /// <summary>
    /// Project a point onto a line (foot of the perpendicular).
    /// </summary>
    public static Vector ProjectPointOntoLine(Vector point, ParametricLine line)
    {
        var diff = point - line.Point;
        var t = diff.DotProduct(line.Direction) / line.Direction.DotProduct(line.Direction);
        return line.GetPoint(t);
    }

    /// <summary>
    /// Project a point onto a plane: $\mathbf{p} - \frac{(\mathbf{p}-\mathbf{p}_0)\cdot\mathbf{n}}{\mathbf{n}\cdot\mathbf{n}}\mathbf{n}$.
    /// </summary>
    public static Vector ProjectPointOntoPlane(Vector point, Plane plane)
    {
        var s = (point - plane.Point).DotProduct(plane.Normal) / plane.Normal.DotProduct(plane.Normal);
        return point - plane.Normal * s;
    }

    /// <summary>
    /// Reflect a vector across a plane through the origin with the given normal:
    /// $\mathbf{v} - 2\frac{\mathbf{v}\cdot\mathbf{n}}{\mathbf{n}\cdot\mathbf{n}}\mathbf{n}$.
    /// </summary>
    public static Vector ReflectVectorAcrossPlane(Vector vector, Vector planeNormal)
    {
        var s = Two * vector.DotProduct(planeNormal) / planeNormal.DotProduct(planeNormal);
        return vector - planeNormal * s;
    }

    /// <summary>
    /// Triple scalar product: a · (b × c)
    /// </summary>
    public static Expression TripleScalarProduct(Vector a, Vector b, Vector c)
    {
        if (a.Dimension != 3 || b.Dimension != 3 || c.Dimension != 3)
        {
            throw new InvalidOperationException("Triple scalar product requires 3D vectors");
        }

        var cross = b.CrossProduct(c);
        return a.DotProduct(cross);
    }

    /// <summary>
    /// Check if three vectors are coplanar (triple scalar product is zero, exact).
    /// </summary>
    public static bool AreCoplanar(Vector a, Vector b, Vector c, EvaluationContext? context = null)
        => Exact.IsZero(TripleScalarProduct(a, b, c), context);
}
