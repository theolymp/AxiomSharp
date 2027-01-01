using AxiomSharp.Core.Expressions;
using static AxiomSharp.Geometry.Shapes.ShapeHelpers;

namespace AxiomSharp.Geometry.Shapes;

/// <summary>
/// Circle - fundamental shape in plane geometry
/// Area $A = \pi r^2$, circumference $U = 2\pi r$. $\pi$ is the exact symbol <c>pi</c>, evaluated to the context accuracy.
/// </summary>
public record Circle(Point Center, Expression Radius) : GeometricShape
{
    /// <summary>
    /// Circle area $A = \pi r^2$ (with $\pi$ approximated by a rational number).
    /// </summary>
    public override Expression Area => Expression.Pi * Radius * Radius;

    /// <summary>
    /// Circle circumference $U = 2\pi r$ (with $\pi$ approximated by a rational number).
    /// </summary>
    public override Expression Perimeter => Num(2) * Expression.Pi * Radius;

    /// <summary>
    /// Circle centroid is the center point
    /// </summary>
    public override Point Centroid => Center;

    /// <summary>
    /// Predicate $|PM|^2 \le r^2$ (point inside or on the circle); decide it with <see cref="PredicateExpression.Holds"/>.
    /// </summary>
    public override Expression Contains(Point point)
        => Le(Center.SquaredDistanceTo(point), Radius * Radius);

    /// <summary>
    /// Square $[c_x - r, c_x + r] \times [c_y - r, c_y + r]$ around the centre (a cube in 3D, as the circle is then treated as a sphere).
    /// </summary>
    public override BoundingBox BoundingBox
    {
        get
        {
            var minX = Center.X - Radius;
            var maxX = Center.X + Radius;
            var minY = Center.Y - Radius;
            var maxY = Center.Y + Radius;

            if (Center.Is3D)
            {
                // For 3D, treat as sphere projection
                var minZ = Center.Z! - Radius;
                var maxZ = Center.Z! + Radius;
                return new BoundingBox(new Point(minX, minY, minZ), new Point(maxX, maxY, maxZ));
            }

            return new BoundingBox(new Point(minX, minY), new Point(maxX, maxY));
        }
    }

    /// <summary>
    /// Diameter of the circle
    /// </summary>
    public Expression Diameter => Num(2) * Radius;

    /// <summary>
    /// Check if point is exactly on the circle boundary
    /// </summary>
    public Expression IsOnBoundary(Point point)
        => Eq(Center.SquaredDistanceTo(point), Radius * Radius);

    /// <summary>
    /// Evaluates the shape's measure, i.e. its <see cref="Area"/> (consistent with the expression seen by generic visitors).
    /// Square roots and absolute values in the area evaluate exactly when the result is rational and to the context accuracy otherwise.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => Area.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Center.GetVariables().Union(Radius.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Center.IsConstant && Radius.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is IGeometryExpressionVisitor<T> geometryVisitor
            ? geometryVisitor.VisitCircle(this)
            : AsExpression().Accept(visitor);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new Circle(SimplifyPoint(Center), Radius.Simplify());

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"Circle[Center: {Center}, Radius: {Radius}]";
}

/// <summary>
/// Rectangle (Rechteck) - basic quadrilateral with right angles
/// </summary>
public partial record Rectangle(Point BottomLeft, Expression Width, Expression Height) : GeometricShape
{
    /// <summary>
    /// Rectangle area $A = w \cdot h$.
    /// </summary>
    public override Expression Area => Width * Height;

    /// <summary>
    /// Rectangle perimeter $U = 2(w + h)$.
    /// </summary>
    public override Expression Perimeter => Num(2) * (Width + Height);

    /// <summary>
    /// Rectangle centroid (center)
    /// </summary>
    public override Point Centroid
    {
        get
        {
            var centerX = BottomLeft.X + Width / Num(2);
            var centerY = BottomLeft.Y + Height / Num(2);

            if (BottomLeft.Is3D)
            {
                return new Point(centerX, centerY, BottomLeft.Z);
            }

            return new Point(centerX, centerY);
        }
    }

    /// <summary>
    /// Check if point is inside rectangle
    /// </summary>
    public override Expression Contains(Point point)
    {
        if (point.Is3D != BottomLeft.Is3D)
        {
            throw new ArgumentException("Point dimensionality must match rectangle");
        }

        var topRight = new Point(BottomLeft.X + Width, BottomLeft.Y + Height, BottomLeft.Z);
        return Ge(point.X, BottomLeft.X) & Le(point.X, topRight.X) &
               Ge(point.Y, BottomLeft.Y) & Le(point.Y, topRight.Y);
    }

    /// <summary>
    /// The rectangle itself as a box, from the bottom-left corner to the opposite corner.
    /// </summary>
    public override BoundingBox BoundingBox
    {
        get
        {
            var topRight = new Point(BottomLeft.X + Width, BottomLeft.Y + Height, BottomLeft.Z);
            return new BoundingBox(BottomLeft, topRight);
        }
    }

    /// <summary>
    /// Rectangle diagonal length using Pythagorean theorem
    /// </summary>
    public Expression Diagonal => new FunctionExpression(KnownFunctions.Sqrt, Width * Width + Height * Height);

    /// <summary>
    /// Check if this is a square (width = height)
    /// </summary>
    public Expression IsSquare => Eq(Width, Height);

    /// <summary>
    /// All four corner points of the rectangle
    /// </summary>
    public IReadOnlyList<Point> Corners
    {
        get
        {
            var topRight = new Point(BottomLeft.X + Width, BottomLeft.Y + Height, BottomLeft.Z);
            var topLeft = new Point(BottomLeft.X, BottomLeft.Y + Height, BottomLeft.Z);
            var bottomRight = new Point(BottomLeft.X + Width, BottomLeft.Y, BottomLeft.Z);

            return new[] { BottomLeft, bottomRight, topRight, topLeft };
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
        => BottomLeft.GetVariables().Union(Width.GetVariables()).Union(Height.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => BottomLeft.IsConstant && Width.IsConstant && Height.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is IGeometryExpressionVisitor<T> geometryVisitor
            ? geometryVisitor.VisitRectangle(this)
            : AsExpression().Accept(visitor);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new Rectangle(SimplifyPoint(BottomLeft), Width.Simplify(), Height.Simplify());

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"Rectangle[{BottomLeft}, {ExpressionText.Factor(Width)}×{ExpressionText.Factor(Height)}]";
}

/// <summary>
/// Regular Polygon - n-sided polygon with equal sides and angles
/// </summary>
public partial record RegularPolygon(Point Center, int NumberOfSides, Expression SideLength) : GeometricShape
{
    /// <summary>
    /// Interior angle $\alpha = \frac{(n-2)\pi}{n}$.
    /// </summary>
    public Expression InteriorAngle => Num(NumberOfSides - 2) * Expression.Pi / Num(NumberOfSides);

    /// <summary>
    /// Central angle $\varphi = \frac{2\pi}{n}$.
    /// </summary>
    public Expression CentralAngle => Num(2) * Expression.Pi / Num(NumberOfSides);

    /// <summary>
    /// Apothem $\rho = \frac{s}{2\tan(\pi/n)}$, the distance from the centre to the middle of a side.
    /// where s is side length, n is number of sides
    /// </summary>
    public Expression Apothem
    {
        get
        {
            var piOverN = Expression.Pi / Num(NumberOfSides);
            return SideLength / (Num(2) * new FunctionExpression(KnownFunctions.Tan, piOverN));
        }
    }

    /// <summary>
    /// Circumradius $R = \frac{s}{2\sin(\pi/n)}$.
    /// </summary>
    public Expression Circumradius
    {
        get
        {
            var piOverN = Expression.Pi / Num(NumberOfSides);
            return SideLength / (Num(2) * new FunctionExpression(KnownFunctions.Sin, piOverN));
        }
    }

    /// <summary>
    /// Area $A = \tfrac12\, n\, s\, \rho$ with side $s$ and apothem $\rho$.
    /// where n = number of sides, s = side length, a = apothem
    /// </summary>
    public override Expression Area
    {
        get
        {
            var half = Num(0.5);
            var n = Num(NumberOfSides);
            return half * n * SideLength * Apothem;
        }
    }

    /// <summary>
    /// Perimeter $U = n s$.
    /// </summary>
    public override Expression Perimeter => Num(NumberOfSides) * SideLength;

    /// <summary>
    /// Centroid is the center point for regular polygons
    /// </summary>
    public override Point Centroid => Center;

    /// <summary>
    /// Generate all vertex points of the regular polygon
    /// </summary>
    public IReadOnlyList<Point> Vertices
    {
        get
        {
            var vertices = new List<Point>();
            var angleStep = Num(2) * Expression.Pi / Num(NumberOfSides);
            var circumRadius = Circumradius;

            for (int i = 0; i < NumberOfSides; i++)
            {
                var angle = Num(i) * angleStep;
                var x = Center.X + circumRadius * new FunctionExpression(KnownFunctions.Cos, angle);
                var y = Center.Y + circumRadius * new FunctionExpression(KnownFunctions.Sin, angle);

                if (Center.Is3D)
                {
                    vertices.Add(new Point(x, y, Center.Z));
                }
                else
                {
                    vertices.Add(new Point(x, y));
                }
            }

            return vertices.AsReadOnly();
        }
    }

    /// <summary>
    /// Check if point is inside the polygon (ray casting on the vertices)
    /// </summary>
    public override Expression Contains(Point point)
    {
        // Exact test against the actual polygon outline (ray casting on the vertices)
        return new Polygon(Vertices).Contains(point);
    }

    /// <summary>
    /// Box of the circumscribed vertex polygon (symbolic <c>min</c>/<c>max</c> of the vertex coordinates).
    /// </summary>
    public override BoundingBox BoundingBox
    {
        get
        {
            var radius = Circumradius;
            var minX = Center.X - radius;
            var maxX = Center.X + radius;
            var minY = Center.Y - radius;
            var maxY = Center.Y + radius;

            if (Center.Is3D)
            {
                return new BoundingBox(
                    new Point(minX, minY, Center.Z),
                    new Point(maxX, maxY, Center.Z)
                );
            }

            return new BoundingBox(new Point(minX, minY), new Point(maxX, maxY));
        }
    }

    /// <summary>
    /// Check if this polygon is a triangle
    /// </summary>
    public bool IsTriangle => NumberOfSides == 3;

    /// <summary>
    /// Check if this polygon is a square
    /// </summary>
    public bool IsSquare => NumberOfSides == 4;

    /// <summary>
    /// Check if this polygon is a pentagon
    /// </summary>
    public bool IsPentagon => NumberOfSides == 5;

    /// <summary>
    /// Check if this polygon is a hexagon
    /// </summary>
    public bool IsHexagon => NumberOfSides == 6;

    /// <summary>
    /// Evaluates the shape's measure, i.e. its <see cref="Area"/> (consistent with the expression seen by generic visitors).
    /// Square roots and absolute values in the area evaluate exactly when the result is rational and to the context accuracy otherwise.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => Area.Evaluate(variables);

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Center.GetVariables().Union(SideLength.GetVariables());

    /// <inheritdoc/>
    public override bool IsConstant => Center.IsConstant && SideLength.IsConstant;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is IGeometryExpressionVisitor<T> geometryVisitor
            ? geometryVisitor.VisitRegularPolygon(this)
            : AsExpression().Accept(visitor);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new RegularPolygon(SimplifyPoint(Center), NumberOfSides, SideLength.Simplify());

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"{NumberOfSides}-gon[Center: {Center}, Side: {SideLength}]";
}

/// <summary>
/// General Polygon - defined by a list of vertices
/// </summary>
public partial record Polygon(IReadOnlyList<Point> Vertices) : GeometricShape
{
    /// <summary>
    /// Number of sides/vertices
    /// </summary>
    public int NumberOfSides => Vertices.Count;

    /// <summary>
    /// Polygon area using shoelace formula for 2D polygons
    /// </summary>
    public override Expression Area
    {
        get
        {
            if (Vertices.Count < 3)
            {
                return ZeroExpr;
            }

            // Shoelace formula: A = (1/2)|Σ(x_i * y_{i+1} - x_{i+1} * y_i)|
            Expression sum = ZeroExpr;

            for (int i = 0; i < Vertices.Count; i++)
            {
                int next = (i + 1) % Vertices.Count;
                var term = Vertices[i].X * Vertices[next].Y - Vertices[next].X * Vertices[i].Y;
                sum = sum + term;
            }

            return new FunctionExpression(KnownFunctions.Abs, sum) / Num(2);
        }
    }

    /// <summary>
    /// Polygon perimeter - sum of all side lengths
    /// </summary>
    public override Expression Perimeter
    {
        get
        {
            if (Vertices.Count < 2)
            {
                return ZeroExpr;
            }

            Expression perimeter = ZeroExpr;

            for (int i = 0; i < Vertices.Count; i++)
            {
                int next = (i + 1) % Vertices.Count;
                perimeter = perimeter + Vertices[i].DistanceTo(Vertices[next]);
            }

            return perimeter;
        }
    }

    /// <summary>
    /// Polygon centroid (geometric center)
    /// </summary>
    public override Point Centroid
    {
        get
        {
            if (Vertices.Count == 0)
            {
                return Point.Origin2D;
            }

            var n = Num(Vertices.Count);
            Expression sumX = ZeroExpr;
            Expression sumY = ZeroExpr;
            Expression? sumZ = null;

            foreach (var vertex in Vertices)
            {
                sumX = sumX + vertex.X;
                sumY = sumY + vertex.Y;
                if (vertex.Is3D)
                {
                    sumZ = (sumZ ?? ZeroExpr) + vertex.Z!;
                }
            }

            var centroidX = sumX / n;
            var centroidY = sumY / n;

            if (sumZ != null)
            {
                var centroidZ = sumZ / n;
                return new Point(centroidX, centroidY, centroidZ);
            }

            return new Point(centroidX, centroidY);
        }
    }

    /// <summary>
    /// Point-in-polygon test by ray casting: the point is inside iff the horizontal ray from it towards $+x$ crosses the
    /// boundary an odd number of times (half-open rule $y_a \le y &lt; y_b$, so a vertex is counted once). A polygon in space must
    /// be planar; it and the point are mapped into the plane coordinates of <see cref="PlaneCoordinates"/> (an affine bijection of
    /// the plane, which preserves inside and outside), and the point must also satisfy $(p - v_0)\cdot n = 0$.
    /// </summary>
    public override Expression Contains(Point point)
    {
        if (point.Is3D || Vertices.Any(v => v.Is3D))
        {
            var (u, w, n) = PlaneFrame();
            var v0 = Vertices[0];
            var outline = Vertices.Select(v => Project(v, v0, u, w)).ToList();
            var d = Sub(point, v0);
            var inPlane = Eq(Dot(d, n), ZeroExpr);
            return ValidInSpace() & inPlane & (PredicateExpression)ContainsPlanar(outline, Project(point, v0, u, w));
        }
        return ContainsPlanar(Vertices, point);
    }

    /// <summary>
    /// The conditions under which the plane frame of a polygon in space is valid: Newell's normal $n \ne 0$ ($n\cdot n &gt; 0$), the first edge
    /// $u = v_1 - v_0 \ne 0$ and all vertices in one plane (<see cref="IsPlanar"/>). A degenerate or non-planar outline is no polygon of a
    /// plane, so <see cref="Contains"/>, <see cref="IsConvex"/> and <see cref="IsSimple"/> are false for it.
    /// </summary>
    private PredicateExpression ValidInSpace()
    {
        var (u, _, n) = PlaneFrame();
        return new Comparison(ZeroExpr, Relation.Less, Dot(n, n)) & new Comparison(ZeroExpr, Relation.Less, Dot(u, u)) & IsPlanar;
    }

    private static PredicateExpression ContainsPlanar(IReadOnlyList<Point> vertices, Point point)
    {
        // Ray casting: count the edges crossed by the horizontal ray from the point towards +x.
        // Half-open rule (y_a <= y < y_b or y_b <= y < y_a) so that vertices are counted once.
        var crossings = new List<PredicateExpression>();
        for (int i = 0; i < vertices.Count; i++)
        {
            var a = vertices[i];
            var b = vertices[(i + 1) % vertices.Count];

            var spansY = (Le(a.Y, point.Y) & new Comparison(point.Y, Relation.Less, b.Y))
                       | (Le(b.Y, point.Y) & new Comparison(point.Y, Relation.Less, a.Y));
            var xAtY = (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X;
            crossings.Add(spansY & new Comparison(point.X, Relation.Less, xAtY));
        }

        return new OddParity(crossings);
    }

    /// <summary>Three-component coordinates of a point ($z = 0$ for a planar point).</summary>
    private static Expression[] Coords(Point p) => [p.X, p.Y, p.Z ?? ZeroExpr];

    private static Expression[] Sub(Point p, Point q)
    {
        var a = Coords(p);
        var b = Coords(q);
        return [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
    }

    private static Expression Dot(Expression[] a, Expression[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

    private static Expression[] Cross(Expression[] a, Expression[] b) =>
        [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

    /// <summary>
    /// The frame of the polygon's plane: Newell's normal $n = \sum_i v_i \times v_{i+1}$ (twice the vector area, non-zero for a
    /// non-degenerate polygon), $u = v_1 - v_0$ and $w = n \times u$ (orthogonal to $u$ in the plane).
    /// </summary>
    private (Expression[] U, Expression[] W, Expression[] N) PlaneFrame()
    {
        Expression[] n = [ZeroExpr, ZeroExpr, ZeroExpr];
        for (int i = 0; i < Vertices.Count; i++)
        {
            var c = Cross(Coords(Vertices[i]), Coords(Vertices[(i + 1) % Vertices.Count]));
            n = [n[0] + c[0], n[1] + c[1], n[2] + c[2]];
        }
        var u = Sub(Vertices[1], Vertices[0]);
        return (u, Cross(n, u), n);
    }

    private static Point Project(Point p, Point origin, Expression[] u, Expression[] w)
    {
        var d = Sub(p, origin);
        return new Point(Dot(d, u).Simplify(), Dot(d, w).Simplify());
    }

    /// <summary>
    /// The vertices in plane coordinates $\bigl((v - v_0)\cdot u,\ (v - v_0)\cdot w\bigr)$ with the frame $u = v_1 - v_0$, $w = n \times u$
    /// and Newell's normal $n$; for a 2D polygon the vertices themselves.
    /// </summary>
    public IReadOnlyList<Point> PlaneCoordinates()
    {
        if (!Vertices.Any(v => v.Is3D) || Vertices.Count < 3)
        {
            return Vertices;
        }

        var (u, w, _) = PlaneFrame();
        return Vertices.Select(v => Project(v, Vertices[0], u, w)).ToList();
    }

    /// <summary>
    /// True if all vertices lie in one plane: $(v_i - v_0)\cdot n = 0$ with Newell's normal $n$ (always true in 2D).
    /// </summary>
    public PredicateExpression IsPlanar
    {
        get
        {
            if (!Vertices.Any(v => v.Is3D) || Vertices.Count < 4)
            {
                return True;
            }

            var (_, _, n) = PlaneFrame();
            PredicateExpression all = True;
            foreach (var v in Vertices.Skip(1))
            {
                all = all & Eq(Dot(Sub(v, Vertices[0]), n), ZeroExpr);
            }

            return all;
        }
    }

    /// <summary>
    /// True if the polygon is simple: no two non-adjacent edges meet. Segments $ab$ and $cd$ meet iff
    /// $o(a,b,c)\,o(a,b,d) \le 0$, $o(c,d,a)\,o(c,d,b) \le 0$ and their bounding boxes overlap, with the orientation
    /// $o(p,q,r) = (q_x - p_x)(r_y - p_y) - (q_y - p_y)(r_x - p_x)$ (the box condition decides the collinear case). A polygon in space
    /// is tested in its plane coordinates.
    /// </summary>
    public PredicateExpression IsSimple
    {
        get
        {
            var v = PlaneCoordinates();
            int n = v.Count;
            PredicateExpression all = Vertices.Count >= 3 && Vertices.Any(p => p.Is3D) ? ValidInSpace() : True;
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1)
                    {
                        continue;          // adjacent through the closing edge
                    }

                    all = all & Disjoint(v[i], v[(i + 1) % n], v[j], v[(j + 1) % n]);
                }
            }

            return all;
        }
    }

    private static Expression Orientation(Point p, Point q, Point r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);

    private static PredicateExpression Disjoint(Point a, Point b, Point c, Point d)
    {
        static PredicateExpression Lt(Expression x, Expression y) => new Comparison(x, Relation.Less, y);
        static PredicateExpression Before(Expression a1, Expression a2, Expression c1, Expression c2) =>
            Lt(a1, c1) & Lt(a1, c2) & Lt(a2, c1) & Lt(a2, c2);
        var separatedByAb = Lt(ZeroExpr, Orientation(a, b, c) * Orientation(a, b, d));
        var separatedByCd = Lt(ZeroExpr, Orientation(c, d, a) * Orientation(c, d, b));
        var boxes = Before(a.X, b.X, c.X, d.X) | Before(c.X, d.X, a.X, b.X) | Before(a.Y, b.Y, c.Y, d.Y) | Before(c.Y, d.Y, a.Y, b.Y);
        return separatedByAb | separatedByCd | boxes;
    }

    /// <summary>
    /// Box from the symbolic <c>min</c>/<c>max</c> of the vertex coordinates.
    /// </summary>
    public override BoundingBox BoundingBox
    {
        get
        {
            if (Vertices.Count == 0)
            {
                return new BoundingBox(Point.Origin2D, Point.Origin2D);
            }

            var first = Vertices[0];
            Expression minX = first.X, maxX = first.X;
            Expression minY = first.Y, maxY = first.Y;
            Expression? minZ = first.Z, maxZ = first.Z;

            foreach (var vertex in Vertices.Skip(1))
            {
                minX = Min(minX, vertex.X);
                maxX = Max(maxX, vertex.X);
                minY = Min(minY, vertex.Y);
                maxY = Max(maxY, vertex.Y);

                if (vertex.Is3D && minZ != null && maxZ != null)
                {
                    minZ = Min(minZ, vertex.Z!);
                    maxZ = Max(maxZ, vertex.Z!);
                }
            }

            if (first.Is3D && minZ != null && maxZ != null)
            {
                return new BoundingBox(new Point(minX, minY, minZ), new Point(maxX, maxY, maxZ));
            }

            return new BoundingBox(new Point(minX, minY), new Point(maxX, maxY));
        }
    }

    /// <summary>
    /// Get all side lengths of the polygon
    /// </summary>
    public IReadOnlyList<Expression> SideLengths
    {
        get
        {
            var sides = new List<Expression>();
            for (int i = 0; i < Vertices.Count; i++)
            {
                int next = (i + 1) % Vertices.Count;
                sides.Add(Vertices[i].DistanceTo(Vertices[next]));
            }
            return sides.AsReadOnly();
        }
    }

    /// <summary>
    /// True if the polygon is convex: the turns $(q - p)\times(r - q)$ of all consecutive edge pairs have the same sign (in space:
    /// the same sign of their component along Newell's normal, and the outline must be planar and non-degenerate).
    /// </summary>
    public Expression IsConvex
    {
        get
        {
            if (Vertices.Count < 3)
            {
                return True;
            }

            if (Vertices.Any(v => v.Is3D))
            {
                var (_, _, normal) = PlaneFrame();
                PredicateExpression nonNeg = True, nonPos = True;
                for (int i = 0; i < Vertices.Count; i++)
                {
                    var e1 = Sub(Vertices[(i + 1) % Vertices.Count], Vertices[i]);
                    var e2 = Sub(Vertices[(i + 2) % Vertices.Count], Vertices[(i + 1) % Vertices.Count]);
                    var turn = Dot(Cross(e1, e2), normal);
                    nonNeg = nonNeg & Ge(turn, ZeroExpr);
                    nonPos = nonPos & Le(turn, ZeroExpr);
                }
                return ValidInSpace() & (nonNeg | nonPos);
            }

            // Convex iff the cross products of all consecutive edge pairs have the same sign
            PredicateExpression nonNegative = True;
            PredicateExpression nonPositive = True;
            for (int i = 0; i < Vertices.Count; i++)
            {
                var p = Vertices[i];
                var q = Vertices[(i + 1) % Vertices.Count];
                var r = Vertices[(i + 2) % Vertices.Count];
                var cross = (q.X - p.X) * (r.Y - q.Y) - (q.Y - p.Y) * (r.X - q.X);
                nonNegative = nonNegative & Ge(cross, ZeroExpr);
                nonPositive = nonPositive & Le(cross, ZeroExpr);
            }
            return nonNegative | nonPositive;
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
        => Vertices.Aggregate(ImmutableHashSet<string>.Empty, (acc, v) => acc.Union(v.GetVariables()));

    /// <inheritdoc/>
    public override bool IsConstant => Vertices.All(v => v.IsConstant);

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => visitor is IGeometryExpressionVisitor<T> geometryVisitor
            ? geometryVisitor.VisitPolygon(this)
            : AsExpression().Accept(visitor);

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new Polygon(Vertices.Select(SimplifyPoint).ToList());

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <inheritdoc/>
    public override string ToString() => $"Polygon[{Vertices.Count} vertices]";
}
