#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Domains;

// Extended mathematical domains: domains of functions of several variables, multidimensional
// domains and structured regions (product, ball, box, complex plane, modular domain).

#region Multidimensional domains

/// <summary>
/// Interface of multidimensional domains.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public interface IMultidimensionalDomain<T> where T : IEquatable<T>
{
    /// <summary>
    /// The dimension of the domain.
    /// </summary>
    int Dimension { get; }

    /// <summary>
    /// Tests whether a point (as an array) belongs to the domain.
    /// </summary>
    bool Contains(T[] point);

    /// <summary>
    /// Projects the domain onto a lower dimension.
    /// </summary>
    IMultidimensionalDomain<T> Project(int[] dimensions);

    /// <summary>
    /// Intersection with another domain.
    /// </summary>
    IMultidimensionalDomain<T> Intersect(IMultidimensionalDomain<T> other);
}

/// <summary>
/// Product domain: D1 × D2 × ... × Dn
/// </summary>
public class ProductDomain : Domain, IMultidimensionalDomain<Rational>
{
    private readonly Domain[] _factors;

    /// <summary>The factors $D_1, \dots, D_n$.</summary>
    public IReadOnlyList<Domain> Factors => _factors;

    /// <summary>
    /// Creates the Cartesian product $D_1 \times \dots \times D_n$ of the given factors.
    /// </summary>
    public ProductDomain(params Domain[] factors)
    {
        if (factors.Length == 0)
        {
            throw new ArgumentException("At least one factor required");
        }

        _factors = factors;
    }

    /// <summary>
    /// Number of factors $n$.
    /// </summary>
    public int Dimension => _factors.Length;

    /// <inheritdoc/>
    public override bool Contains(Rational value)
    {
        // one-dimensional values: test the first component
        return _factors.Length == 1 && _factors[0].Contains(value);
    }

    /// <summary>
    /// Returns <c>true</c> if the point lies in the domain.
    /// </summary>
    public bool Contains(Rational[] point)
    {
        if (point.Length != _factors.Length)
        {
            return false;
        }

        for (int i = 0; i < _factors.Length; i++)
        {
            if (!_factors[i].Contains(point[i]))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Projects the domain onto the given coordinates.
    /// </summary>
    public IMultidimensionalDomain<Rational> Project(int[] dimensions)
    {
        var projectedFactors = dimensions.Select(i => _factors[i]).ToArray();
        return new ProductDomain(projectedFactors);
    }

    /// <summary>
    /// Intersects with another domain; for some combinations the result is only an approximation (see the remarks of the type).
    /// </summary>
    public IMultidimensionalDomain<Rational> Intersect(IMultidimensionalDomain<Rational> other)
    {
        if (other is ProductDomain otherProduct && otherProduct.Dimension == Dimension)
        {
            var intersectedFactors = new Domain[Dimension];
            for (int i = 0; i < Dimension; i++)
            {
                intersectedFactors[i] = Domain.Intersection(_factors[i], otherProduct._factors[i]);
            }
            return new ProductDomain(intersectedFactors);
        }

        throw new ArgumentException("Incompatible domain types for intersection");
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return string.Join(" × ", _factors.Select(f => f.ToString()));
    }
}

/// <summary>
/// Ball: {(x,y,z) : x² + y² + z² ≤ r²}
/// </summary>
public class SphericalDomain : IMultidimensionalDomain<Rational>
{
    private readonly Rational[] _center;
    private readonly Rational _radius;

    /// <summary>The centre $c$.</summary>
    public IReadOnlyList<Rational> Center => _center;

    /// <summary>The radius $r$.</summary>
    public Rational Radius => _radius;

    /// <summary>
    /// Creates the closed ball $\{p : \lVert p - c \rVert \le r\}$ with centre $c$ and radius $r$.
    /// </summary>
    public SphericalDomain(Rational[] center, Rational radius)
    {
        if (radius <= Rational.Zero)
        {
            throw new ArgumentException("Radius must be positive");
        }

        _center = center;
        _radius = radius;
    }

    /// <summary>
    /// Dimension of the ambient space.
    /// </summary>
    public int Dimension => _center.Length;

    /// <summary>
    /// Returns <c>true</c> if the point lies in the domain.
    /// </summary>
    public bool Contains(Rational[] point)
    {
        if (point.Length != Dimension)
        {
            return false;
        }

        var sumSquares = Rational.Zero;
        for (int i = 0; i < Dimension; i++)
        {
            var diff = point[i] - _center[i];
            sumSquares += diff * diff;
        }

        return sumSquares <= _radius * _radius;
    }

    /// <summary>
    /// Projects the domain onto the given coordinates.
    /// </summary>
    public IMultidimensionalDomain<Rational> Project(int[] dimensions)
    {
        var projectedCenter = dimensions.Select(i => _center[i]).ToArray();
        return new SphericalDomain(projectedCenter, _radius);
    }

    /// <summary>
    /// Intersects with another domain; for some combinations the result is only an approximation (see the remarks of the type).
    /// </summary>
    public IMultidimensionalDomain<Rational> Intersect(IMultidimensionalDomain<Rational> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Dimension != Dimension)
        {
            throw new ArgumentException($"Cannot intersect a {Dimension}-dimensional ball with a {other.Dimension}-dimensional domain.");
        }

        if (other is SphericalDomain ball)
        {
            // exact decisions with squared distances: d^2 = |c1 - c2|^2
            var d2 = Rational.Zero;
            for (int i = 0; i < Dimension; i++) { var diff = _center[i] - ball._center[i]; d2 += diff * diff; }
            var sum = _radius + ball._radius;
            if (d2 > sum * sum)
            {
                return PointSetIntersection.Empty(Dimension);                       // d > r1 + r2: disjoint
            }

            var gap = ball._radius - _radius;
            if (gap.Numerator.Sign >= 0 && d2 <= gap * gap)
            {
                return this;                            // d + r1 <= r2: this inside
            }

            gap = -gap;
            if (gap.Numerator.Sign >= 0 && d2 <= gap * gap)
            {
                return ball;                            // d + r2 <= r1
            }

            return new PointSetIntersection(this, ball);                                             // a lens
        }
        if (other is RectangularDomain box)
        {
            var bounds = box.GetBounds();
            // squared distance from the centre to the box (clamp every coordinate)
            var d2 = Rational.Zero;
            bool boxContainsBall = true;
            for (int i = 0; i < Dimension; i++)
            {
                var (lo, hi) = bounds[i];
                var c = _center[i];
                var diff = c < lo ? lo - c : c > hi ? c - hi : Rational.Zero;
                d2 += diff * diff;
                if (c - _radius < lo || c + _radius > hi)
                {
                    boxContainsBall = false;
                }
            }
            if (d2 > _radius * _radius)
            {
                return PointSetIntersection.Empty(Dimension);
            }

            if (boxContainsBall)
            {
                return this;
            }

            return new PointSetIntersection(this, box);
        }
        return new PointSetIntersection(this, other);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var centerStr = string.Join(", ", _center);
        return $"B(({centerStr}), {_radius})";
    }
}

/// <summary>
/// Box: [a1,b1] × [a2,b2] × ... × [an,bn]
/// </summary>
public class RectangularDomain : IMultidimensionalDomain<Rational>
{
    private readonly (Rational min, Rational max)[] _bounds;

    /// <summary>
    /// Creates the box $[a_1,b_1] \times \dots \times [a_n,b_n]$ from per-coordinate bounds.
    /// </summary>
    public RectangularDomain(params (Rational min, Rational max)[] bounds)
    {
        if (bounds.Any(b => b.min > b.max))
        {
            throw new ArgumentException("Invalid bounds: min must be ≤ max");
        }

        _bounds = bounds;
    }

    /// <summary>
    /// Dimension of the box.
    /// </summary>
    public int Dimension => _bounds.Length;

    /// <summary>
    /// Returns the per-coordinate bounds.
    /// </summary>
    public (Rational min, Rational max)[] GetBounds() => _bounds;

    /// <summary>
    /// Returns <c>true</c> if the point lies in the domain.
    /// </summary>
    public bool Contains(Rational[] point)
    {
        if (point.Length != Dimension)
        {
            return false;
        }

        for (int i = 0; i < Dimension; i++)
        {
            if (point[i] < _bounds[i].min || point[i] > _bounds[i].max)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Projects the domain onto the given coordinates.
    /// </summary>
    public IMultidimensionalDomain<Rational> Project(int[] dimensions)
    {
        var projectedBounds = dimensions.Select(i => _bounds[i]).ToArray();
        return new RectangularDomain(projectedBounds);
    }

    /// <summary>
    /// Intersects with another domain exactly; disjoint boxes give the empty set.
    /// </summary>
    public IMultidimensionalDomain<Rational> Intersect(IMultidimensionalDomain<Rational> other)
    {
        if (other is RectangularDomain otherRect && otherRect.Dimension == Dimension)
        {
            var intersectedBounds = new (Rational min, Rational max)[Dimension];
            for (int i = 0; i < Dimension; i++)
            {
                var minMax = _bounds[i].min >= otherRect._bounds[i].min ? _bounds[i].min : otherRect._bounds[i].min;
                var maxMin = _bounds[i].max <= otherRect._bounds[i].max ? _bounds[i].max : otherRect._bounds[i].max;

                if (minMax > maxMin)
                {
                    return PointSetIntersection.Empty(Dimension);
                }

                intersectedBounds[i] = (minMax, maxMin);
            }
            return new RectangularDomain(intersectedBounds);
        }

        if (other.Dimension != Dimension)
        {
            throw new ArgumentException($"Cannot intersect a {Dimension}-dimensional box with a {other.Dimension}-dimensional domain.");
        }

        return other is SphericalDomain ball ? ball.Intersect(this) : new PointSetIntersection(this, other);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var intervals = _bounds.Select(b => $"[{b.min}, {b.max}]");
        return string.Join(" × ", intervals);
    }
}

/// <summary>
/// The exact intersection $D_1 \cap \dots \cap D_k$ of point sets of the same dimension: a point belongs to it iff it belongs
/// to every part. Returned when the intersection has no simpler closed form (e.g. the lens of two balls, a ball cut by a box).
/// </summary>
public sealed class PointSetIntersection : IMultidimensionalDomain<Rational>
{
    private readonly IMultidimensionalDomain<Rational>[] _parts;
    private readonly bool _empty;
    private readonly int _dimension;

    /// <summary>Creates the intersection of the given parts (all of the same dimension).</summary>
    public PointSetIntersection(params IMultidimensionalDomain<Rational>[] parts)
    {
        if (parts.Length == 0)
        {
            throw new ArgumentException("At least one part is required.", nameof(parts));
        }

        if (parts.Any(p => p.Dimension != parts[0].Dimension))
        {
            throw new ArgumentException("All parts must have the same dimension.", nameof(parts));
        }

        _parts = [.. parts.SelectMany(p => p is PointSetIntersection i ? i._parts : [p])];
        _dimension = parts[0].Dimension;
    }

    private PointSetIntersection(int dimension)
    {
        _parts = [];
        _empty = true;
        _dimension = dimension;
    }

    /// <summary>The empty set of the given dimension.</summary>
    public static PointSetIntersection Empty(int dimension) => new(dimension);

    /// <summary>The intersected parts.</summary>
    public IReadOnlyList<IMultidimensionalDomain<Rational>> Parts => _parts;

    /// <summary><c>true</c> if the intersection is known to be empty.</summary>
    public bool IsEmpty => _empty;

    /// <inheritdoc/>
    public int Dimension => _dimension;

    /// <summary>Returns <c>true</c> if the point lies in every part.</summary>
    public bool Contains(Rational[] point) => !_empty && point.Length == _dimension && _parts.All(p => p.Contains(point));

    /// <summary>
    /// Not supported: the projection of an intersection is in general smaller than the intersection of the projections.
    /// </summary>
    public IMultidimensionalDomain<Rational> Project(int[] dimensions) =>
        throw new NotSupportedException("The projection of an intersection has no closed form here; project the parts and intersect if a superset suffices.");

    /// <summary>Adds a further part (exact).</summary>
    public IMultidimensionalDomain<Rational> Intersect(IMultidimensionalDomain<Rational> other) =>
        _empty ? this : new PointSetIntersection([.. _parts, other]);

    /// <inheritdoc/>
    public override string ToString() => _empty ? "∅" : string.Join(" ∩ ", _parts.Select(p => $"({p})"));
}

/// <summary>The exact union $D_1 \cup \dots \cup D_k$ of point sets of the same dimension: a point belongs to it iff it belongs to some part.</summary>
public sealed class PointSetUnion : IMultidimensionalDomain<Rational>
{
    private readonly IMultidimensionalDomain<Rational>[] _parts;

    /// <summary>Creates the union of the given parts (all of the same dimension).</summary>
    public PointSetUnion(params IMultidimensionalDomain<Rational>[] parts)
    {
        if (parts.Length == 0)
        {
            throw new ArgumentException("At least one part is required.", nameof(parts));
        }

        if (parts.Any(p => p.Dimension != parts[0].Dimension))
        {
            throw new ArgumentException("All parts must have the same dimension.", nameof(parts));
        }

        _parts = [.. parts.SelectMany(p => p is PointSetUnion u ? u._parts : [p])];
    }

    /// <summary>The united parts.</summary>
    public IReadOnlyList<IMultidimensionalDomain<Rational>> Parts => _parts;

    /// <inheritdoc/>
    public int Dimension => _parts[0].Dimension;

    /// <summary>Returns <c>true</c> if the point lies in some part.</summary>
    public bool Contains(Rational[] point) => _parts.Any(p => p.Contains(point));

    /// <summary>The union of the projections, which is exactly the projection of the union.</summary>
    public IMultidimensionalDomain<Rational> Project(int[] dimensions) => new PointSetUnion([.. _parts.Select(p => p.Project(dimensions))]);

    /// <summary>The union of the intersections of every part with the other domain (exact).</summary>
    public IMultidimensionalDomain<Rational> Intersect(IMultidimensionalDomain<Rational> other) => new PointSetUnion([.. _parts.Select(p => p.Intersect(other))]);

    /// <inheritdoc/>
    public override string ToString() => string.Join(" ∪ ", _parts.Select(p => $"({p})"));
}

#endregion

#region Function domains

/// <summary>
/// Domain of functions f: X → Y
/// </summary>
/// <typeparam name="TDomain">The type of the arguments.</typeparam>
/// <typeparam name="TCodomain">The type of the values.</typeparam>
public class FunctionDomain<TDomain, TCodomain>
    where TDomain : IEquatable<TDomain>
    where TCodomain : IEquatable<TCodomain>
{
    /// <summary>
    /// The domain of the function.
    /// </summary>
    public IMultidimensionalDomain<TDomain> Domain { get; }
    /// <summary>
    /// The codomain of the function.
    /// </summary>
    public IMultidimensionalDomain<TCodomain> Codomain { get; }

    /// <summary>
    /// Creates a function domain $D \to C$.
    /// </summary>
    public FunctionDomain(IMultidimensionalDomain<TDomain> domain, IMultidimensionalDomain<TCodomain> codomain)
    {
        Domain = domain;
        Codomain = codomain;
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Domain} → {Codomain}";
}

/// <summary>
/// Real-valued functions of several variables.
/// </summary>
public class MultivariableRealFunctionDomain : FunctionDomain<Rational, Rational>
{
    /// <summary>
    /// Creates the domain of a real-valued function $f: D \to \mathbb{R}$.
    /// </summary>
    public MultivariableRealFunctionDomain(IMultidimensionalDomain<Rational> domain)
        : base(domain, new ProductDomain(RealDomain.Instance))
    {
    }
}

#endregion

#region Special mathematical domains

/// <summary>
/// The complex plane ℂ
/// </summary>
public class ComplexDomain : IMultidimensionalDomain<Rational>
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static readonly ComplexDomain Instance = new();

    /// <summary>
    /// Two real coordinates.
    /// </summary>
    public int Dimension => 2; // Re(z), Im(z)

    /// <summary>
    /// Returns <c>true</c> if the point lies in the domain.
    /// </summary>
    public virtual bool Contains(Rational[] point)
    {
        return point.Length == 2; // all complex numbers are allowed
    }

    /// <summary>
    /// Tests whether a complex number belongs to the domain.
    /// </summary>
    public bool Contains(ComplexOf<Rational> z) => true;

    /// <summary>
    /// The unit circle: |z| = 1
    /// </summary>
    public bool OnUnitCircle(ComplexOf<Rational> z) =>
        Math.Abs(z.Magnitude.ToDouble() - 1.0) < 1e-10;

    /// <summary>
    /// The open unit disk: |z| &lt; 1
    /// </summary>
    public bool InUnitDisk(ComplexOf<Rational> z) => z.Magnitude.ToDouble() < 1.0;

    /// <summary>
    /// The right half-plane: Re(z) > 0
    /// </summary>
    public bool InRightHalfPlane(ComplexOf<Rational> z) => z.Re > 0;

    /// <summary>
    /// Projects the domain onto the given coordinates.
    /// </summary>
    public IMultidimensionalDomain<Rational> Project(int[] dimensions)
    {
        if (dimensions.Length == 1)
        {
            return dimensions[0] switch
            {
                0 => new ProductDomain(RealDomain.Instance), // real part
                1 => new ProductDomain(RealDomain.Instance), // imaginary part
                _ => throw new ArgumentException("Invalid dimension for complex domain")
            };
        }

        return this;
    }

    /// <summary>
    /// Intersects with another domain; for some combinations the result is only an approximation (see the remarks of the type).
    /// </summary>
    public IMultidimensionalDomain<Rational> Intersect(IMultidimensionalDomain<Rational> other)
    {
        // the complex plane contains every point of R^2: C ∩ X = X
        ArgumentNullException.ThrowIfNull(other);
        if (other.Dimension != 2)
        {
            throw new ArgumentException("The complex plane is two-dimensional.");
        }

        return other;
    }

    /// <inheritdoc/>
    public override string ToString() => "ℂ";
}

/// <summary>
/// The Riemann sphere ℂ ∪ {∞}
/// </summary>
public class RiemannSphereDomain : ComplexDomain
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static new readonly RiemannSphereDomain Instance = new();

    /// <summary>
    /// Tests whether a point belongs to the Riemann sphere (always true).
    /// </summary>
    public override bool Contains(Rational[] point) => true;

    /// <summary>
    /// The point at infinity on the Riemann sphere.
    /// </summary>
    public static ComplexOf<Rational> Infinity => new(double.PositiveInfinity, 0);

    /// <summary>
    /// Stereographic projection: sphere → ℂ ∪ {∞}
    /// </summary>
    public ComplexOf<Rational> StereographicProjection(Rational x, Rational y, Rational z)
    {
        var xd = (double)x.ToDecimal();
        var yd = (double)y.ToDecimal();
        var zd = (double)z.ToDecimal();

        if (Math.Abs(zd - 1.0) < 1e-10) // north pole
        {
            return Infinity;
        }

        var denominator = 1.0 - zd;
        return new ComplexOf<Rational>(xd / denominator, yd / denominator);
    }

    /// <inheritdoc/>
    public override string ToString() => "ℂ̂"; // ℂ ∪ {∞}
}

/// <summary>
/// Fundamental domain of the modular group.
/// </summary>
public class ModularDomain : IMultidimensionalDomain<Rational>
{
    /// <summary>
    /// The shared instance.
    /// </summary>
    public static readonly ModularDomain Instance = new();

    /// <summary>
    /// Two real coordinates.
    /// </summary>
    public int Dimension => 2;

    /// <summary>
    /// The standard fundamental domain: {z ∈ ℂ : |z| ≥ 1, |Re(z)| ≤ 1/2, Im(z) > 0}
    /// </summary>
    public bool Contains(Rational[] point)
    {
        if (point.Length != 2)
        {
            return false;
        }

        var re = point[0];
        var im = point[1];

        if (im <= Rational.Zero)
        {
            return false; // Im(z) > 0
        }

        if (Rational.Abs(re) > new Rational(1, 2))
        {
            return false; // |Re(z)| ≤ 1/2
        }

        var modulus = re * re + im * im;
        return modulus >= Rational.One; // |z| ≥ 1
    }

    /// <summary>
    /// Tests whether a complex number lies in the fundamental domain.
    /// </summary>
    public bool Contains(ComplexOf<Rational> z)
    {
        if (z.Im <= Rational.Zero)
        {
            return false;
        }

        if (Rational.Abs(z.Re) > new Rational(1, 2))
        {
            return false;
        }

        return z.Magnitude >= Rational.One;
    }

    /// <summary>
    /// Projects the domain onto the given coordinates.
    /// </summary>
    public IMultidimensionalDomain<Rational> Project(int[] dimensions) => this;

    /// <summary>
    /// Intersects with another domain; for some combinations the result is only an approximation (see the remarks of the type).
    /// </summary>
    public IMultidimensionalDomain<Rational> Intersect(IMultidimensionalDomain<Rational> other) =>
        other is ComplexDomain ? this : new PointSetIntersection(this, other);

    /// <inheritdoc/>
    public override string ToString() => "𝔉"; // fundamental domain
}

#endregion

#region Analysis and construction of domains

/// <summary>
/// Further tools for the analysis of domains.
/// </summary>
public static class AdvancedDomainAnalysis
{
    /// <summary>The smallest box that contains all points.</summary>
    /// <exception cref="ArgumentException">There is no point, or the points have different dimensions.</exception>
    public static RectangularDomain BoundingBox(IEnumerable<Rational[]> points)
    {
        var list = points.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("Need at least one point", nameof(points));
        }

        if (list.Any(p => p.Length != list[0].Length))
        {
            throw new ArgumentException("All points must have the same dimension.", nameof(points));
        }

        return new RectangularDomain([.. Enumerable.Range(0, list[0].Length).Select(i => (list.Min(p => p[i]), list.Max(p => p[i])))]);
    }

    /// <summary>
    /// The Hausdorff distance of two boxes $A$ and $B$, exactly: the larger one of the two distances from the farthest point of one
    /// box to the other box. For $A$ to $B$ it is $\sqrt{\sum_i \max(0,\ b_i^{-} - a_i^{-},\ a_i^{+} - b_i^{+})^2}$.
    /// </summary>
    public static Expression HausdorffDistance(RectangularDomain domain1, RectangularDomain domain2)
    {
        if (domain1.Dimension != domain2.Dimension)
        {
            throw new ArgumentException("Domains must have same dimension");
        }

        var (a, b) = (domain1.GetBounds(), domain2.GetBounds());
        var (ab, ba) = (Squared(a, b), Squared(b, a));
        return Expression.Sqrt(Expression.Constant(ab > ba ? ab : ba)).Simplify();

        static Rational Squared((Rational min, Rational max)[] from, (Rational min, Rational max)[] to)
        {
            var sum = Rational.Zero;
            for (int i = 0; i < from.Length; i++)
            {
                var (below, above) = (to[i].min - from[i].min, from[i].max - to[i].max);
                var d = below > above ? below : above;
                if (d > Rational.Zero)
                {
                    sum += d * d;
                }
            }
            return sum;
        }
    }

    /// <summary>Whether a domain is bounded; <c>null</c> if its type does not tell.</summary>
    public static bool? IsBounded(IMultidimensionalDomain<Rational> domain) => domain switch
    {
        RectangularDomain or SphericalDomain => true,
        ComplexDomain => false,
        PointSetIntersection { IsEmpty: true } => true,
        PointSetIntersection i when i.Parts.Any(p => IsBounded(p) == true) => true,
        PointSetUnion u => u.Parts.Any(p => IsBounded(p) == false) ? false : u.Parts.All(p => IsBounded(p) == true) ? true : null,
        _ => null,
    };

    /// <summary>
    /// Whether a domain is connected; <c>null</c> if its type does not tell. Boxes, balls and their intersections are convex, so they are connected.
    /// </summary>
    public static bool? IsConnected(IMultidimensionalDomain<Rational> domain) => IsConvex(domain) ? true : null;

    private static bool IsConvex(IMultidimensionalDomain<Rational> domain)
        => domain is RectangularDomain or SphericalDomain or ComplexDomain || domain is PointSetIntersection i && i.Parts.All(IsConvex);

    /// <summary>
    /// The exact volume of a box, $\prod (b_i - a_i)$, or of a ball, $\dfrac{\pi^{n/2}}{\Gamma(n/2 + 1)}\, r^n$ (for $n = 2$ the area $\pi r^2$);
    /// <c>null</c> for other domains.
    /// </summary>
    public static Expression? ComputeMeasure(IMultidimensionalDomain<Rational> domain) => domain switch
    {
        RectangularDomain box => Expression.Constant(box.GetBounds().Aggregate(Rational.One, (v, b) => v * (b.max - b.min))),
        SphericalDomain ball => BallVolume(ball.Dimension, ball.Radius),
        PointSetIntersection { IsEmpty: true } => Expression.Constant(0),
        _ => null,
    };

    // V_n = 2 pi r^2 / n * V_(n-2) with V_0 = 1, V_1 = 2 r
    private static Expression BallVolume(int n, Rational r)
    {
        var factor = n % 2 == 0 ? Rational.One : 2 * r;
        for (int k = n % 2 == 0 ? 2 : 3; k <= n; k += 2)
        {
            factor *= 2 * r * r / k;
        }

        int half = n / 2;       // rounded down
        return (Expression.Constant(factor) * Expression.Pow(Expression.Pi, half)).Simplify();
    }
}

/// <summary>
/// Builder for composed domains.
/// </summary>
public class DomainBuilder
{
    private readonly List<IMultidimensionalDomain<Rational>> _components = new();

    /// <summary>
    /// Adds a box.
    /// </summary>
    public DomainBuilder AddRectangular(params (Rational min, Rational max)[] bounds)
    {
        _components.Add(new RectangularDomain(bounds));
        return this;
    }

    /// <summary>
    /// Adds a ball.
    /// </summary>
    public DomainBuilder AddSpherical(Rational[] center, Rational radius)
    {
        _components.Add(new SphericalDomain(center, radius));
        return this;
    }

    /// <summary>
    /// Forms the union of all components.
    /// </summary>
    public IMultidimensionalDomain<Rational> BuildUnion() => _components.Count switch
    {
        0 => throw new InvalidOperationException("No components added"),
        1 => _components[0],
        _ => new PointSetUnion([.. _components]),
    };

    /// <summary>
    /// Forms the intersection of all components.
    /// </summary>
    public IMultidimensionalDomain<Rational> BuildIntersection()
    {
        if (_components.Count == 0)
        {
            throw new InvalidOperationException("No components added");
        }

        var result = _components.First();
        foreach (var component in _components.Skip(1))
        {
            result = result.Intersect(component);
        }
        return result;
    }
}

#endregion
