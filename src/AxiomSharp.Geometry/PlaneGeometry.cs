using System;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Geometry;

/// <summary>
/// Plane geometry operations.
/// Implements exact geometric calculations using rational arithmetic
/// </summary>
public static class PlaneGeometry
{
    /// <summary>
    /// Geometric constants with symbolic representations
    /// </summary>
    public static class Constants
    {
        /// <summary>
        /// Golden section number $\frac{\sqrt{5} - 1}{2} \approx 0.618$ (the inverse $1/\Phi$ of the golden ratio $\Phi \approx 1.618$).
        /// </summary>
        public static readonly Expression GoldenRatio =
            (Expression.Sqrt(Expression.Constant(new Rational(5))) - 1) / 2;

        /// <summary>
        /// Pi as symbolic constant for exact calculations
        /// </summary>
        public static readonly Expression Pi = Expression.Pi;

        /// <summary>
        /// Conversion factor degrees to radians $\pi/180$.
        /// </summary>
        public static readonly Expression DegToRad = Pi / 180;

        /// <summary>
        /// Conversion factor radians to degrees $180/\pi$.
        /// </summary>
        public static readonly Expression RadToDeg = Expression.Constant(new Rational(180)) / Pi;
    }

    /// <summary>
    /// Angle operations and conversions
    /// </summary>
    public static class Angle
    {
        /// <summary>
        /// Convert degrees to radians
        /// </summary>
        public static Expression ToRadians(Rational degrees)
        {
            return Expression.Constant(degrees) * Constants.DegToRad;
        }

        /// <summary>
        /// Convert radians to degrees
        /// </summary>
        public static Expression ToDegrees(Expression radians)
        {
            return radians * Constants.RadToDeg;
        }

        /// <summary>
        /// Check if angles are complementary (sum to 90°)
        /// </summary>
        public static bool AreComplementary(Rational angle1Deg, Rational angle2Deg)
        {
            return angle1Deg + angle2Deg == new Rational(90);
        }

        /// <summary>
        /// Check if angles are supplementary (sum to 180°)
        /// </summary>
        public static bool AreSupplementary(Rational angle1Deg, Rational angle2Deg)
        {
            return angle1Deg + angle2Deg == new Rational(180);
        }
    }
}

/// <summary>
/// Triangle calculations.
/// </summary>
public class Triangle
{
    /// <summary>
    /// Side $a$.
    /// </summary>
    public Rational A { get; }
    /// <summary>
    /// Side $b$.
    /// </summary>
    public Rational B { get; }
    /// <summary>
    /// Side $c$.
    /// </summary>
    public Rational C { get; }

    /// <summary>
    /// Creates a triangle from its three side lengths.
    /// </summary>
    /// <exception cref="ArgumentException">The triangle inequality is violated.</exception>
    public Triangle(Rational a, Rational b, Rational c)
    {
        // Validate triangle inequality
        if (a + b <= c || a + c <= b || b + c <= a)
        {
            throw new ArgumentException("Invalid triangle: sides must satisfy triangle inequality");
        }

        A = a;
        B = b;
        C = c;
    }

    /// <summary>
    /// Semi-perimeter $s = \frac{a+b+c}{2}$.
    /// </summary>
    public Rational SemiPerimeter => (A + B + C) / 2;

    /// <summary>
    /// Perimeter $U = a + b + c$.
    /// </summary>
    public Rational Perimeter => A + B + C;

    /// <summary>
    /// Area by Heron's formula $A = \sqrt{s(s-a)(s-b)(s-c)}$; the radicand is exact, the root stays symbolic.
    /// Returns symbolic expression for exact calculation
    /// </summary>
    public Expression AreaHeron()
    {
        var s = SemiPerimeter;
        var product = s * (s - A) * (s - B) * (s - C);
        return Expression.Sqrt(Expression.Constant(product));
    }

    /// <summary>
    /// Check if triangle is right-angled using Pythagorean theorem
    /// </summary>
    public bool IsRightAngled()
    {
        var sides = new[] { A, B, C };
        Array.Sort(sides);

        // Check if a² + b² = c² (c is largest side)
        return sides[0] * sides[0] + sides[1] * sides[1] == sides[2] * sides[2];
    }

    /// <summary>
    /// Check if triangle is equilateral (all sides equal)
    /// </summary>
    public bool IsEquilateral()
    {
        return A == B && B == C;
    }

    /// <summary>
    /// Check if triangle is isosceles (two sides equal)
    /// </summary>
    public bool IsIsosceles()
    {
        return A == B || B == C || A == C;
    }

    /// <summary>
    /// Inradius $r = A/s$.
    /// </summary>
    public Expression Inradius()
    {
        return AreaHeron() / Expression.Constant(SemiPerimeter);
    }

    /// <summary>
    /// Circumradius $R = \frac{abc}{4A}$.
    /// </summary>
    public Expression Circumradius()
    {
        var numerator = Expression.Constant(A * B * C);
        var denominator = Expression.Constant(new Rational(4)) * AreaHeron();
        return numerator / denominator;
    }

    /// <summary>
    /// Pythagorean triple $(2krs,\; k(r^2 - s^2),\; k(r^2 + s^2))$ for $r > s$ coprime.
    /// </summary>
    public static (int a, int b, int c) GeneratePythagoreanTriple(int k, int r, int s)
    {
        if (r <= s)
        {
            throw new ArgumentException("r must be greater than s");
        }

        if (Gcd(r, s) != 1)
        {
            throw new ArgumentException("r and s must be coprime");
        }

        int a = 2 * k * r * s;
        int b = k * (r * r - s * s);
        int c = k * (r * r + s * s);

        return (a, b, c);
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0)
        {
            int temp = b;
            b = a % b;
            a = temp;
        }
        return a;
    }
}

/// <summary>
/// Circle calculations.
/// </summary>
public class Circle
{
    /// <summary>
    /// Radius $r$.
    /// </summary>
    public Rational Radius { get; }

    /// <summary>
    /// Creates a circle of radius $r > 0$.
    /// </summary>
    public Circle(Rational radius)
    {
        if (radius <= Rational.Zero)
        {
            throw new ArgumentException("Radius must be positive");
        }

        Radius = radius;
    }

    /// <summary>
    /// Circumference $U = 2\pi r$.
    /// </summary>
    public Expression Circumference()
    {
        return Expression.Constant(new Rational(2)) * PlaneGeometry.Constants.Pi * Expression.Constant(Radius);
    }

    /// <summary>
    /// Area $A = \pi r^2$.
    /// </summary>
    public Expression Area()
    {
        return PlaneGeometry.Constants.Pi * Expression.Constant(Radius * Radius);
    }

    /// <summary>
    /// Arc length $b = r\alpha$ ($\alpha$ in radians).
    /// </summary>
    public Expression ArcLength(Expression angleRadians)
    {
        return Expression.Constant(Radius) * angleRadians;
    }

    /// <summary>
    /// Sector area $A = \frac{r^2\alpha}{2}$ ($\alpha$ in radians).
    /// </summary>
    public Expression SectorArea(Expression angleRadians)
    {
        return Expression.Constant(Radius * Radius) * angleRadians / 2;
    }

    /// <summary>
    /// Segment area $A = \frac{r^2}{2}(\alpha - \sin\alpha)$ ($\alpha$ in radians).
    /// </summary>
    public Expression SegmentArea(Expression angleRadians)
    {
        var r2 = Expression.Constant(Radius * Radius);
        return r2 / 2 * (angleRadians - Expression.Sin(angleRadians));
    }

    /// <summary>
    /// Chord length $s = 2r\sin\frac{\alpha}{2}$ ($\alpha$ in radians).
    /// </summary>
    public Expression ChordLength(Expression angleRadians)
    {
        return Expression.Constant(new Rational(2) * Radius) * Expression.Sin(angleRadians / 2);
    }
}

/// <summary>
/// Regular polygon calculations.
/// </summary>
public class RegularPolygon
{
    /// <summary>
    /// Number of sides $n \ge 3$.
    /// </summary>
    public int N { get; }  // Number of sides
    /// <summary>
    /// Side length $a$.
    /// </summary>
    public Rational SideLength { get; }

    /// <summary>
    /// Creates a regular $n$-gon with side length $a > 0$.
    /// </summary>
    public RegularPolygon(int n, Rational sideLength)
    {
        if (n < 3)
        {
            throw new ArgumentException("Polygon must have at least 3 sides");
        }

        if (sideLength <= Rational.Zero)
        {
            throw new ArgumentException("Side length must be positive");
        }

        N = n;
        SideLength = sideLength;
    }

    /// <summary>
    /// Central angle $\varphi = \frac{2\pi}{n}$.
    /// </summary>
    public Expression CentralAngle()
    {
        return Expression.Constant(new Rational(2)) * PlaneGeometry.Constants.Pi / Expression.Constant(new Rational(N));
    }

    /// <summary>
    /// Interior angle $\alpha = \frac{(n-2)\pi}{n}$.
    /// </summary>
    public Expression InteriorAngle()
    {
        return Expression.Constant(new Rational(N - 2)) * PlaneGeometry.Constants.Pi / Expression.Constant(new Rational(N));
    }

    /// <summary>
    /// Circumradius $R = \frac{a}{2\sin(\pi/n)}$.
    /// </summary>
    public Expression Circumradius()
    {
        var angle = PlaneGeometry.Constants.Pi / Expression.Constant(new Rational(N));
        return Expression.Constant(SideLength) / (Expression.Constant(new Rational(2)) * Expression.Sin(angle));
    }

    /// <summary>
    /// Inradius $r = \frac{a}{2\tan(\pi/n)}$.
    /// </summary>
    public Expression Inradius()
    {
        var angle = PlaneGeometry.Constants.Pi / Expression.Constant(new Rational(N));
        return Expression.Constant(SideLength) / (Expression.Constant(new Rational(2)) * Expression.Tan(angle));
    }

    /// <summary>
    /// Area $A = \frac{n a r}{2}$ with inradius $r$.
    /// </summary>
    public Expression Area()
    {
        return Expression.Constant(new Rational(N) * SideLength) * Inradius() / 2;
    }

    /// <summary>
    /// Perimeter $U = na$.
    /// </summary>
    public Rational Perimeter()
    {
        return N * SideLength;
    }
}

/// <summary>
/// Quadrilateral calculations.
/// </summary>
public abstract class Quadrilateral
{
    /// <summary>
    /// Area of the quadrilateral.
    /// </summary>
    public abstract Expression Area();
    /// <summary>
    /// Perimeter of the quadrilateral.
    /// </summary>
    public abstract Rational Perimeter();
}

/// <summary>
/// Rectangle with exact rational dimensions
/// </summary>
public class Rectangle : Quadrilateral
{
    /// <summary>
    /// Side length $a$.
    /// </summary>
    public Rational Width { get; }
    /// <summary>
    /// Side length $b$.
    /// </summary>
    public Rational Height { get; }

    /// <summary>
    /// Creates the rectangle $a \times b$ with $a, b > 0$.
    /// </summary>
    public Rectangle(Rational width, Rational height)
    {
        if (width <= Rational.Zero || height <= Rational.Zero)
        {
            throw new ArgumentException("Dimensions must be positive");
        }

        Width = width;
        Height = height;
    }

    /// <summary>
    /// Area $A = ab$.
    /// </summary>
    public override Expression Area()
    {
        return Expression.Constant(Width * Height);
    }

    /// <summary>
    /// Perimeter $P = 2(a + b)$.
    /// </summary>
    public override Rational Perimeter()
    {
        return 2 * (Width + Height);
    }

    /// <summary>
    /// Diagonal $e = \sqrt{a^2 + b^2}$.
    /// </summary>
    public Expression Diagonal()
    {
        var sum = Width * Width + Height * Height;
        return Expression.Sqrt(Expression.Constant(sum));
    }
}

/// <summary>
/// Square as special case of rectangle
/// </summary>
public class Square : Rectangle
{
    /// <summary>
    /// Creates a square with side $a$.
    /// </summary>
    public Square(Rational side) : base(side, side)
    {
    }

    /// <summary>
    /// Side length $a$.
    /// </summary>
    public Rational Side => Width;

    /// <summary>
    /// Diagonal $e = a\sqrt{2}$.
    /// </summary>
    public new Expression Diagonal()
    {
        return Expression.Constant(Side) * Expression.Sqrt(Expression.Constant(new Rational(2)));
    }

    /// <summary>
    /// Inradius $r = a/2$.
    /// </summary>
    public Rational Inradius()
    {
        return Side / 2;
    }

    /// <summary>
    /// Circumradius $R = \frac{a\sqrt{2}}{2}$.
    /// </summary>
    public Expression Circumradius()
    {
        return Diagonal() / 2;
    }
}

/// <summary>
/// Trapezoid with parallel sides a and c
/// </summary>
public class Trapezoid : Quadrilateral
{
    /// <summary>
    /// Bottom side $a$ (parallel to $c$).
    /// </summary>
    public Rational A { get; }  // Bottom side
    /// <summary>
    /// Left leg $b$.
    /// </summary>
    public Rational B { get; }  // Left side
    /// <summary>
    /// Top side $c$ (parallel to $a$).
    /// </summary>
    public Rational C { get; }  // Top side (parallel to A)
    /// <summary>
    /// Right leg $d$.
    /// </summary>
    public Rational D { get; }  // Right side
    /// <summary>
    /// Height $h$ between the parallel sides.
    /// </summary>
    public Rational Height { get; }

    /// <summary>
    /// Creates a trapezoid with parallel sides $a$, $c$, legs $b$, $d$ and height $h$. The data are not checked for consistency.
    /// </summary>
    public Trapezoid(Rational a, Rational b, Rational c, Rational d, Rational height)
    {
        A = a;
        B = b;
        C = c;
        D = d;
        Height = height;
    }

    /// <summary>
    /// Area $A = \frac{a + c}{2}\,h = m h$ with midline $m$.
    /// </summary>
    public override Expression Area()
    {
        return Expression.Constant((A + C) * Height / 2);
    }

    /// <summary>
    /// Perimeter $P = a + b + c + d$.
    /// </summary>
    public override Rational Perimeter()
    {
        return A + B + C + D;
    }

    /// <summary>
    /// Midline $m = \frac{a + c}{2}$.
    /// </summary>
    public Rational Midline()
    {
        return (A + C) / 2;
    }
}

/// <summary>
/// Similarity and proportion calculations
/// </summary>
public static class Similarity
{
    /// <summary>
    /// Calculate ratio of perimeters for similar figures
    /// </summary>
    public static Rational PerimeterRatio(Rational scaleFactor)
    {
        return scaleFactor;
    }

    /// <summary>
    /// Calculate ratio of areas for similar figures
    /// </summary>
    public static Rational AreaRatio(Rational scaleFactor)
    {
        return scaleFactor * scaleFactor;
    }

    /// <summary>
    /// Calculate ratio of volumes for similar solids
    /// </summary>
    public static Rational VolumeRatio(Rational scaleFactor)
    {
        return scaleFactor * scaleFactor * scaleFactor;
    }

    /// <summary>
    /// Golden section $x = \frac{\sqrt{5} - 1}{2}\,a$.
    /// </summary>
    public static Expression GoldenSection(Rational totalLength)
    {
        return PlaneGeometry.Constants.GoldenRatio * Expression.Constant(totalLength);
    }
}
