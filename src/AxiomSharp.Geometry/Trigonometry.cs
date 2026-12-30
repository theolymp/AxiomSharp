using AxiomSharp.Geometry.Shapes;

using static AxiomSharp.Geometry.Shapes.ShapeHelpers;

namespace AxiomSharp.Geometry;

/// <summary>
/// Trigonometric functions and utilities.
/// Provides angle calculations, trigonometric identities, and geometric relationships.
/// </summary>
public static class Trigonometry
{
    /// <summary>
    /// Convert degrees to radians: radians = degrees * π/180
    /// </summary>
    public static Expression DegreesToRadians(Expression degrees)
        => degrees * Expression.Pi / Num(180);

    /// <summary>
    /// Convert radians to degrees: degrees = radians * 180/π
    /// </summary>
    public static Expression RadiansToDegrees(Expression radians)
        => radians * Num(180) / Expression.Pi;

    /// <summary>
    /// Sine function - returns sin(angle) where angle is in radians
    /// </summary>
    public static Expression Sin(Expression angle) => new FunctionExpression(KnownFunctions.Sin, angle);

    /// <summary>
    /// Cosine function - returns cos(angle) where angle is in radians
    /// </summary>
    public static Expression Cos(Expression angle) => new FunctionExpression(KnownFunctions.Cos, angle);

    /// <summary>
    /// Tangent function - returns tan(angle) where angle is in radians
    /// </summary>
    public static Expression Tan(Expression angle) => new FunctionExpression(KnownFunctions.Tan, angle);

    /// <summary>
    /// Cotangent function - cot(x) = cos(x)/sin(x) = 1/tan(x)
    /// </summary>
    public static Expression Cot(Expression angle) => Cos(angle) / Sin(angle);

    /// <summary>
    /// Secant function - sec(x) = 1/cos(x)
    /// </summary>
    public static Expression Sec(Expression angle) => OneExpr / Cos(angle);

    /// <summary>
    /// Cosecant function - csc(x) = 1/sin(x)
    /// </summary>
    public static Expression Csc(Expression angle) => OneExpr / Sin(angle);

    /// <summary>
    /// Arcsine (inverse sine) function
    /// </summary>
    public static Expression Asin(Expression value) => new FunctionExpression(KnownFunctions.Asin, value);

    /// <summary>
    /// Arccosine (inverse cosine) function
    /// </summary>
    public static Expression Acos(Expression value) => new FunctionExpression(KnownFunctions.Acos, value);

    /// <summary>
    /// Arctangent (inverse tangent) function
    /// </summary>
    public static Expression Atan(Expression value) => new FunctionExpression(KnownFunctions.Atan, value);

    /// <summary>
    /// Two-argument arctangent function - atan2(y, x)
    /// </summary>
    public static Expression Atan2(Expression y, Expression x) => new BinaryFunctionExpression("atan2", y, x);

    /// <summary>
    /// Calculate angle between two vectors using dot product
    /// Formula: θ = arccos((u · v) / (|u| |v|))
    /// </summary>
    public static Expression AngleBetweenVectors(Point vector1, Point vector2)
    {
        if (vector1.Is3D != vector2.Is3D)
        {
            throw new ArgumentException("Vectors must have same dimensionality");
        }

        var dotProduct = DotProduct(vector1, vector2);
        var magnitude1 = VectorMagnitude(vector1);
        var magnitude2 = VectorMagnitude(vector2);

        return Acos(dotProduct / (magnitude1 * magnitude2));
    }

    /// <summary>
    /// Dot product of two vectors: u · v = u₁v₁ + u₂v₂ + u₃v₃
    /// </summary>
    public static Expression DotProduct(Point vector1, Point vector2)
    {
        if (vector1.Is3D != vector2.Is3D)
        {
            throw new ArgumentException("Vectors must have same dimensionality");
        }

        var product = vector1.X * vector2.X + vector1.Y * vector2.Y;

        if (vector1.Is3D && vector2.Is3D)
        {
            product = product + vector1.Z! * vector2.Z!;
        }

        return product;
    }

    /// <summary>
    /// Vector magnitude (length): |v| = √(x² + y² + z²)
    /// </summary>
    public static Expression VectorMagnitude(Point vector)
    {
        var magnitudeSquared = vector.X * vector.X + vector.Y * vector.Y;

        if (vector.Is3D)
        {
            magnitudeSquared = magnitudeSquared + vector.Z! * vector.Z!;
        }

        return new FunctionExpression(KnownFunctions.Sqrt, magnitudeSquared);
    }

    /// <summary>
    /// Cross product of two 3D vectors: u × v
    /// Returns: (u₂v₃ - u₃v₂, u₃v₁ - u₁v₃, u₁v₂ - u₂v₁)
    /// </summary>
    public static Point CrossProduct(Point vector1, Point vector2)
    {
        if (!vector1.Is3D || !vector2.Is3D)
        {
            throw new ArgumentException("Cross product requires 3D vectors");
        }

        var x = vector1.Y * vector2.Z! - vector1.Z! * vector2.Y;
        var y = vector1.Z! * vector2.X - vector1.X * vector2.Z!;
        var z = vector1.X * vector2.Y - vector1.Y * vector2.X;

        return new Point(x, y, z);
    }

    /// <summary>
    /// Law of Cosines: c² = a² + b² - 2ab·cos(C)
    /// Solves for side c given sides a, b and angle C
    /// </summary>
    public static Expression LawOfCosines_SolveSide(Expression sideA, Expression sideB, Expression angleC)
    {
        var a2 = sideA * sideA;
        var b2 = sideB * sideB;
        var cosC = Cos(angleC);
        var c2 = a2 + b2 - Num(2) * sideA * sideB * cosC;

        return new FunctionExpression(KnownFunctions.Sqrt, c2);
    }

    /// <summary>
    /// Law of Cosines: cos(C) = (a² + b² - c²) / (2ab)
    /// Solves for angle C given three sides a, b, c
    /// </summary>
    public static Expression LawOfCosines_SolveAngle(Expression sideA, Expression sideB, Expression sideC)
    {
        var a2 = sideA * sideA;
        var b2 = sideB * sideB;
        var c2 = sideC * sideC;
        var cosC = (a2 + b2 - c2) / (Num(2) * sideA * sideB);

        return Acos(cosC);
    }

    /// <summary>
    /// Law of Sines: a/sin(A) = b/sin(B) = c/sin(C)
    /// Solves for side a given angle A and the ratio from another side/angle pair
    /// </summary>
    public static Expression LawOfSines_SolveSide(Expression angleA, Expression knownSide, Expression knownAngle)
        => knownSide * Sin(angleA) / Sin(knownAngle);

    /// <summary>
    /// Law of Sines: sin(A) = a·sin(B)/b
    /// Solves for angle A given sides a, b and angle B
    /// </summary>
    public static Expression LawOfSines_SolveAngle(Expression sideA, Expression sideB, Expression angleB)
        => Asin(sideA * Sin(angleB) / sideB);
}

/// <summary>
/// Right triangle with special trigonometric relationships
/// </summary>
public record RightTriangle : GeometricShape
{
    /// <summary>
    /// The right angle vertex (90°)
    /// </summary>
    public Point RightAngleVertex { get; }

    /// <summary>
    /// First vertex adjacent to right angle
    /// </summary>
    public Point AdjacentVertex1 { get; }

    /// <summary>
    /// Second vertex adjacent to right angle  
    /// </summary>
    public Point AdjacentVertex2 { get; }

    /// <summary>
    /// Creates a right triangle with the right angle at <paramref name="rightAngleVertex"/>. The right angle is not verified; see <see cref="PythagoreanVerification"/>.
    /// </summary>
    public RightTriangle(Point rightAngleVertex, Point adjacentVertex1, Point adjacentVertex2)
    {
        RightAngleVertex = rightAngleVertex;
        AdjacentVertex1 = adjacentVertex1;
        AdjacentVertex2 = adjacentVertex2;
    }

    /// <summary>
    /// Hypotenuse (longest side opposite to right angle)
    /// </summary>
    public Expression Hypotenuse => AdjacentVertex1.DistanceTo(AdjacentVertex2);

    /// <summary>
    /// First leg (side adjacent to right angle)
    /// </summary>
    public Expression Leg1 => RightAngleVertex.DistanceTo(AdjacentVertex1);

    /// <summary>
    /// Second leg (side adjacent to right angle)
    /// </summary>
    public Expression Leg2 => RightAngleVertex.DistanceTo(AdjacentVertex2);

    /// <summary>
    /// Angle at AdjacentVertex1
    /// </summary>
    public Expression Angle1 => Trigonometry.Asin(Leg2 / Hypotenuse);

    /// <summary>
    /// Angle at AdjacentVertex2
    /// </summary>
    public Expression Angle2 => Trigonometry.Asin(Leg1 / Hypotenuse);

    /// <summary>
    /// Right triangle area: A = (1/2) * leg1 * leg2
    /// </summary>
    public override Expression Area => (Leg1 * Leg2) / Num(2);

    /// <summary>
    /// Right triangle perimeter: P = leg1 + leg2 + hypotenuse
    /// </summary>
    public override Expression Perimeter => Leg1 + Leg2 + Hypotenuse;

    /// <summary>
    /// Centroid of right triangle
    /// </summary>
    public override Point Centroid
    {
        get
        {
            var third = Num(3);
            var x = (RightAngleVertex.X + AdjacentVertex1.X + AdjacentVertex2.X) / third;
            var y = (RightAngleVertex.Y + AdjacentVertex1.Y + AdjacentVertex2.Y) / third;

            if (RightAngleVertex.Is3D)
            {
                var z = (RightAngleVertex.Z! + AdjacentVertex1.Z! + AdjacentVertex2.Z!) / third;
                return new Point(x, y, z);
            }

            return new Point(x, y);
        }
    }

    /// <summary>
    /// Check if point is inside the triangle (exact barycentric test)
    /// </summary>
    public override Expression Contains(Point point)
        => new Shapes.Triangle(RightAngleVertex, AdjacentVertex1, AdjacentVertex2).Contains(point);

    /// <summary>
    /// Box from the symbolic <c>min</c>/<c>max</c> of the three vertices.
    /// </summary>
    public override BoundingBox BoundingBox
    {
        get
        {
            var vertices = new[] { RightAngleVertex, AdjacentVertex1, AdjacentVertex2 };
            var minX = Min(Min(vertices[0].X, vertices[1].X), vertices[2].X);
            var maxX = Max(Max(vertices[0].X, vertices[1].X), vertices[2].X);
            var minY = Min(Min(vertices[0].Y, vertices[1].Y), vertices[2].Y);
            var maxY = Max(Max(vertices[0].Y, vertices[1].Y), vertices[2].Y);

            if (RightAngleVertex.Is3D)
            {
                var minZ = Min(Min(vertices[0].Z!, vertices[1].Z!), vertices[2].Z!);
                var maxZ = Max(Max(vertices[0].Z!, vertices[1].Z!), vertices[2].Z!);
                return new BoundingBox(new Point(minX, minY, minZ), new Point(maxX, maxY, maxZ));
            }

            return new BoundingBox(new Point(minX, minY), new Point(maxX, maxY));
        }
    }

    /// <summary>
    /// Verify Pythagorean theorem: a² + b² = c²
    /// </summary>
    public Expression PythagoreanVerification
    {
        get
        {
            var leg1Squared = Leg1 * Leg1;
            var leg2Squared = Leg2 * Leg2;
            var hypotenuseSquared = Hypotenuse * Hypotenuse;

            // Should equal zero if Pythagorean theorem holds
            return leg1Squared + leg2Squared - hypotenuseSquared;
        }
    }

    /// <summary>
    /// Sine of angle at AdjacentVertex1: sin = opposite/hypotenuse
    /// </summary>
    public Expression Sin1 => Leg2 / Hypotenuse;

    /// <summary>
    /// Cosine of angle at AdjacentVertex1: cos = adjacent/hypotenuse
    /// </summary>
    public Expression Cos1 => Leg1 / Hypotenuse;

    /// <summary>
    /// Tangent of angle at AdjacentVertex1: tan = opposite/adjacent
    /// </summary>
    public Expression Tan1 => Leg2 / Leg1;

    /// <summary>
    /// Sine of angle at AdjacentVertex2: sin = opposite/hypotenuse
    /// </summary>
    public Expression Sin2 => Leg1 / Hypotenuse;

    /// <summary>
    /// Cosine of angle at AdjacentVertex2: cos = adjacent/hypotenuse
    /// </summary>
    public Expression Cos2 => Leg2 / Hypotenuse;

    /// <summary>
    /// Tangent of angle at AdjacentVertex2: tan = opposite/adjacent
    /// </summary>
    public Expression Tan2 => Leg1 / Leg2;

    /// <summary>
    /// Evaluates the area $\tfrac12 \ell_1 \ell_2$; the legs contain square roots; the result is exact when rational and accurate to the context digits otherwise.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => Area.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => RightAngleVertex.GetVariables()
            .Union(AdjacentVertex1.GetVariables())
            .Union(AdjacentVertex2.GetVariables())
            ;

    /// <inheritdoc/>
    public override bool IsConstant =>
        RightAngleVertex.IsConstant && AdjacentVertex1.IsConstant && AdjacentVertex2.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is IGeometryExpressionVisitor<T> geometryVisitor
            ? geometryVisitor.VisitTriangle(new Shapes.Triangle(RightAngleVertex, AdjacentVertex1, AdjacentVertex2))
            : AsExpression().Accept(visitor);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new RightTriangle(SimplifyPoint(RightAngleVertex), SimplifyPoint(AdjacentVertex1), SimplifyPoint(AdjacentVertex2));

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"RightTriangle[Right: {RightAngleVertex}, Adj1: {AdjacentVertex1}, Adj2: {AdjacentVertex2}]";
}

/// <summary>
/// Trigonometric identity verification and manipulation utilities
/// </summary>
public static class TrigonometricIdentities
{
    /// <summary>
    /// Pythagorean identity: sin²(θ) + cos²(θ) = 1
    /// </summary>
    public static Expression PythagoreanIdentity(Expression angle)
    {
        var sin = Trigonometry.Sin(angle);
        var cos = Trigonometry.Cos(angle);
        return sin * sin + cos * cos - OneExpr;
    }

    /// <summary>
    /// Tangent identity: tan(θ) = sin(θ)/cos(θ)
    /// </summary>
    public static Expression TangentIdentity(Expression angle)
    {
        var tan = Trigonometry.Tan(angle);
        var sinOverCos = Trigonometry.Sin(angle) / Trigonometry.Cos(angle);
        return tan - sinOverCos;
    }

    /// <summary>
    /// Sum formula for sine: sin(A + B) = sin(A)cos(B) + cos(A)sin(B)
    /// </summary>
    public static Expression SineSum(Expression angleA, Expression angleB)
    {
        var sinA = Trigonometry.Sin(angleA);
        var cosA = Trigonometry.Cos(angleA);
        var sinB = Trigonometry.Sin(angleB);
        var cosB = Trigonometry.Cos(angleB);

        return sinA * cosB + cosA * sinB;
    }

    /// <summary>
    /// Sum formula for cosine: cos(A + B) = cos(A)cos(B) - sin(A)sin(B)
    /// </summary>
    public static Expression CosineSum(Expression angleA, Expression angleB)
    {
        var sinA = Trigonometry.Sin(angleA);
        var cosA = Trigonometry.Cos(angleA);
        var sinB = Trigonometry.Sin(angleB);
        var cosB = Trigonometry.Cos(angleB);

        return cosA * cosB - sinA * sinB;
    }

    /// <summary>
    /// Double angle formula for sine: sin(2θ) = 2sin(θ)cos(θ)
    /// </summary>
    public static Expression SineDoubleAngle(Expression angle)
    {
        var sin = Trigonometry.Sin(angle);
        var cos = Trigonometry.Cos(angle);
        return Num(2) * sin * cos;
    }

    /// <summary>
    /// Double angle formula for cosine: cos(2θ) = cos²(θ) - sin²(θ)
    /// </summary>
    public static Expression CosineDoubleAngle(Expression angle)
    {
        var sin = Trigonometry.Sin(angle);
        var cos = Trigonometry.Cos(angle);
        return cos * cos - sin * sin;
    }
}
