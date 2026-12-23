namespace AxiomSharp.Geometry;

/// <summary>Kinds of quadric surfaces in principal-axis (normal) form.</summary>
public enum QuadricType
{
    /// <summary>$x^2/a^2 + y^2/b^2 + z^2/c^2 = 1$.</summary>
    Ellipsoid,
    /// <summary>Ellipsoid with $a = b = c$.</summary>
    Sphere,
    /// <summary>$x^2/a^2 + y^2/b^2 - z^2/c^2 = 1$ (one sheet; any permutation of the signs with two positive terms).</summary>
    HyperboloidOneSheet,
    /// <summary>$x^2/a^2 - y^2/b^2 - z^2/c^2 = 1$ (two sheets).</summary>
    HyperboloidTwoSheets,
    /// <summary>$x^2/a^2 + y^2/b^2 - z^2/c^2 = 0$.</summary>
    EllipticCone,
    /// <summary>$z = x^2/a^2 + y^2/b^2$.</summary>
    EllipticParaboloid,
    /// <summary>$z = x^2/a^2 - y^2/b^2$.</summary>
    HyperbolicParaboloid,
    /// <summary>$x^2/a^2 + y^2/b^2 = 1$.</summary>
    EllipticCylinder,
    /// <summary>$x^2/a^2 - y^2/b^2 = 1$.</summary>
    HyperbolicCylinder,
    /// <summary>$y = x^2/a^2$ (any axis).</summary>
    ParabolicCylinder,
    /// <summary>Degenerate: no real points.</summary>
    Empty,
    /// <summary>Degenerate: the defining polynomial vanishes identically or has no quadratic part (not a quadric).</summary>
    Degenerate,
    /// <summary>Degenerate: a single point ($x^2/a^2 + y^2/b^2 + z^2/c^2 = 0$).</summary>
    Point,
    /// <summary>Degenerate: a line ($x^2/a^2 + y^2/b^2 = 0$).</summary>
    Line,
    /// <summary>Degenerate: two intersecting planes ($x^2/a^2 - y^2/b^2 = 0$).</summary>
    IntersectingPlanes,
    /// <summary>Degenerate: two parallel planes ($x^2 = a^2$, $a \ne 0$).</summary>
    ParallelPlanes,
    /// <summary>Degenerate: one plane counted twice ($x^2 = 0$).</summary>
    CoincidentPlanes,
}

/// <summary>
/// A quadric surface in principal-axis form $A x^2 + B y^2 + C z^2 + D = 0$ (central quadrics) or
/// $A x^2 + B y^2 = z$ (paraboloids), with rational coefficients; the type follows from the signs of the coefficients.
/// </summary>
public sealed record QuadricSurface(Rational A, Rational B, Rational C, Rational D, bool IsParaboloid = false)
{
    /// <summary>Central quadric $A x^2 + B y^2 + C z^2 + D = 0$.</summary>
    public static QuadricSurface Central(Rational a, Rational b, Rational c, Rational d) => new(a, b, c, d);

    /// <summary>Paraboloid $z = A x^2 + B y^2$.</summary>
    public static QuadricSurface Paraboloid(Rational a, Rational b) => new(a, b, Rational.Zero, Rational.Zero, true);

    /// <summary>Ellipsoid with semi-axes $a, b, c$.</summary>
    public static QuadricSurface Ellipsoid(Rational a, Rational b, Rational c)
        => new(1 / (a * a), 1 / (b * b), 1 / (c * c), Rational.NegativeOne);

    /// <summary>Value of the defining polynomial at a point (zero on the surface).</summary>
    public Rational Evaluate(Rational x, Rational y, Rational z)
        => IsParaboloid ? A * x * x + B * y * y - z : A * x * x + B * y * y + C * z * z + D;

    /// <summary>True if the point lies on the surface (exact).</summary>
    public bool Contains(Rational x, Rational y, Rational z) => Evaluate(x, y, z).IsZero;

    /// <summary>The type of the surface, classified from the signs of the coefficients.</summary>
    public QuadricType Type
    {
        get
        {
            if (IsParaboloid)
            {
                int s = A.IsZero ? 0 : A.IsPositive ? 1 : -1, t = B.IsZero ? 0 : B.IsPositive ? 1 : -1;
                if (s == 0 && t == 0)
                {
                    return QuadricType.Degenerate;
                }

                if (s == 0 || t == 0)
                {
                    return QuadricType.ParabolicCylinder;
                }

                return s == t ? QuadricType.EllipticParaboloid : QuadricType.HyperbolicParaboloid;
            }

            var coef = new[] { A, B, C };
            int nonzero = coef.Count(c => !c.IsZero);
            int pos = coef.Count(c => c.IsPositive);
            int neg = coef.Count(c => c.IsNegative);
            if (nonzero == 0)
            {
                return D.IsZero ? QuadricType.Degenerate : QuadricType.Empty;
            }

            if (D.IsZero)
            {
                // homogeneous: cone, point, line or planes
                if (nonzero == 3)
                {
                    return pos is 1 or 2 ? QuadricType.EllipticCone : QuadricType.Point;
                }

                if (nonzero == 2)
                {
                    return pos == 1 ? QuadricType.IntersectingPlanes : QuadricType.Line;
                }

                return QuadricType.CoincidentPlanes;
            }

            // normalise so that the constant is -1: sum c_i x_i^2 = 1 (divide by -D)
            int sign = D.IsPositive ? -1 : 1;
            int p = sign > 0 ? pos : neg;       // positive terms after normalisation
            int q = sign > 0 ? neg : pos;       // negative terms
            if (nonzero == 3)
            {
                if (q == 0)
                {
                    return A == B && B == C ? QuadricType.Sphere : QuadricType.Ellipsoid;
                }

                if (p == 0)
                {
                    return QuadricType.Empty;
                }

                return p == 2 ? QuadricType.HyperboloidOneSheet : QuadricType.HyperboloidTwoSheets;
            }
            if (nonzero == 2)
            {
                if (q == 0)
                {
                    return QuadricType.EllipticCylinder;
                }

                if (p == 0)
                {
                    return QuadricType.Empty;
                }

                return QuadricType.HyperbolicCylinder;
            }
            // one square: two parallel planes or empty
            return p == 1 ? QuadricType.ParallelPlanes : QuadricType.Empty;
        }
    }

    /// <summary>Volume of an ellipsoid $\tfrac43\pi a b c$ (only for <see cref="QuadricType.Ellipsoid"/> / <see cref="QuadricType.Sphere"/>).</summary>
    public Expression EllipsoidVolume()
    {
        if (Type is not (QuadricType.Ellipsoid or QuadricType.Sphere))
        {
            throw new InvalidOperationException("The surface is not an ellipsoid.");
        }
        // semi-axes a_i = sqrt(-D / coefficient_i)
        Expression Semi(Rational c) => Expression.Sqrt(Expression.Constant(-D / c));
        return Expression.Constant(new Rational(4, 3)) * Expression.Pi * Semi(A) * Semi(B) * Semi(C);
    }
}
