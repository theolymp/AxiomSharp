using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Optics;

/// <summary>
/// A paraxial ray transfer matrix $\begin{pmatrix}A&amp;B\\C&amp;D\end{pmatrix}$ acting on the ray $(y, \theta)$: height above the
/// axis and angle to the axis. Light travels towards $+z$.
/// </summary>
/// <remarks>
/// <para>
/// Sign convention of the module: distances along the axis are positive in the direction of travel; the radius of a
/// refracting surface is positive when its centre lies behind the surface (to the right); the radius of a mirror is
/// positive when the mirror is concave. The focal length of a converging lens or mirror is positive.
/// </para>
/// <para>The angle $\theta$ is the geometric angle (not $n\theta$), hence $\det M = n_1/n_2$ for the indices before and after.</para>
/// </remarks>
/// <param name="A">Height per height.</param>
/// <param name="B">Height per angle.</param>
/// <param name="C">Angle per height; $-1/f'$ for a system.</param>
/// <param name="D">Angle per angle.</param>
public sealed record RayMatrix(Expression A, Expression B, Expression C, Expression D)
{
    /// <summary>The identity.</summary>
    public static RayMatrix Identity { get; } = new(1, 0, 0, 1);

    /// <summary>Free travel over the distance $d$ (negative to go back to a virtual plane).</summary>
    public static RayMatrix Free(Expression distance)
    {
        ArgumentNullException.ThrowIfNull(distance);
        return new(1, distance, 0, 1);
    }

    /// <summary>A thin lens with the focal length $f \ne 0$, the same medium on both sides.</summary>
    public static RayMatrix ThinLens(Expression focalLength) =>
        new(1, 0, (-1 / OpticsMath.NotZero(focalLength, nameof(focalLength))).Tidy(), 1);

    /// <summary>A thin lens with a focal length given as a length; the matrix then works in metres.</summary>
    public static RayMatrix ThinLens(Quantity focalLength) => ThinLens(OpticsMath.Metres(focalLength, nameof(focalLength)));

    /// <summary>A plane interface from the index $n_1$ to $n_2$.</summary>
    public static RayMatrix Interface(Expression n1, Expression n2) =>
        new(1, 0, 0, (OpticsMath.Positive(n1, nameof(n1)) / OpticsMath.Positive(n2, nameof(n2))).Tidy());

    /// <summary>A spherical surface of radius $R \ne 0$ from $n_1$ to $n_2$: $C = -(n_2 - n_1)/(n_2 R)$.</summary>
    public static RayMatrix Surface(Expression n1, Expression n2, Expression radius)
    {
        OpticsMath.Positive(n1, nameof(n1));
        OpticsMath.Positive(n2, nameof(n2));
        OpticsMath.NotZero(radius, nameof(radius));
        return new(1, 0, ((n1 - n2) / (n2 * radius)).Tidy(), (n1 / n2).Tidy());
    }

    /// <summary>Reflection at a spherical mirror of radius $R \ne 0$, positive when concave ($f = R/2$); the axis is unfolded.</summary>
    public static RayMatrix CurvedMirror(Expression radius) =>
        new(1, 0, (-2 / OpticsMath.NotZero(radius, nameof(radius))).Tidy(), 1);

    /// <summary>A plane-parallel slab of index $n$ and thickness $d$ in a medium of index $m$: it acts like the distance $d\,m/n$.</summary>
    public static RayMatrix Slab(Expression n, Expression thickness, Expression? medium = null)
    {
        OpticsMath.Positive(n, nameof(n));
        OpticsMath.NotNegative(thickness, nameof(thickness));
        var m = medium is null ? 1 : OpticsMath.Positive(medium, nameof(medium));
        return Free((thickness * m / n).Tidy());
    }

    /// <summary>
    /// A thick lens of index $n$ and centre thickness $d$ in a medium of index $m$, from vertex to vertex.
    /// A radius that is null stands for a plane face.
    /// </summary>
    public static RayMatrix ThickLens(Expression n, Expression? radius1, Expression? radius2, Expression thickness, Expression? medium = null)
    {
        var m = medium ?? 1;
        OpticsMath.NotNegative(thickness, nameof(thickness));
        var first = radius1 is null ? Interface(m, n) : Surface(m, n, radius1);
        var second = radius2 is null ? Interface(n, m) : Surface(n, m, radius2);
        return first.Then(Free(thickness)).Then(second);
    }

    /// <summary>The element <paramref name="next"/> behind this one: the matrix product $M_{next} M$.</summary>
    public RayMatrix Then(RayMatrix next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return next * this;
    }

    /// <summary>The matrix product; the right factor is passed first by the light.</summary>
    public static RayMatrix operator *(RayMatrix left, RayMatrix right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new(
            (left.A * right.A + left.B * right.C).Tidy(),
            (left.A * right.B + left.B * right.D).Tidy(),
            (left.C * right.A + left.D * right.C).Tidy(),
            (left.C * right.B + left.D * right.D).Tidy());
    }

    /// <summary>$AD - BC = n_1/n_2$.</summary>
    public Expression Determinant => (A * D - B * C).Tidy();

    /// <summary>The same entries as a matrix of the linear algebra module.</summary>
    public Matrix ToMatrix() => new(new[,] { { A, B }, { C, D } });

    /// <summary>The ray $(y, \theta)$ behind the system.</summary>
    public (Expression Height, Expression Angle) Trace(Expression height, Expression angle)
    {
        ArgumentNullException.ThrowIfNull(height);
        ArgumentNullException.ThrowIfNull(angle);
        return ((A * height + B * angle).Tidy(), (C * height + D * angle).Tidy());
    }

    /// <summary>Focal lengths, focal, principal and nodal points of the system.</summary>
    /// <exception cref="InvalidOperationException">$C = 0$: the system is afocal.</exception>
    public CardinalPoints CardinalPoints()
    {
        if (OpticsMath.IsZero(C))
        {
            throw new InvalidOperationException("The system is afocal (C = 0): it has no focal points.");
        }

        var det = Determinant;
        var back = (-1 / C).Tidy();
        var points = new CardinalPoints(
            FrontFocalLength: (-det / C).Tidy(),
            BackFocalLength: back,
            FrontFocalDistance: (-D / C).Tidy(),
            BackFocalDistance: (-A / C).Tidy(),
            FrontPrincipalPlane: ((D - det) / C).Tidy(),
            BackPrincipalPlane: ((1 - A) / C).Tidy(),
            FrontNodalPoint: ((D - 1) / C).Tidy(),
            BackNodalPoint: ((det - A) / C).Tidy())
        {
            Conditions = C.Tidy() is ConstantExpression ? [] : [C.NotEqualTo(0)],
        };
        Steps.Add("Focal length behind the system", points.BackFocalLength, rule: "f' = -1/C");
        return points;
    }

    /// <summary>
    /// The image of an object at the distance $g$ in front of the input plane: the distance $b$ behind the output plane
    /// makes the total matrix independent of the angle, $b = -(Ag + B)/(Cg + D)$, and the magnification is $A + bC$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$Cg + D = 0$: the object is in the front focal plane, the image is at infinity.</exception>
    public ImageResult Image(Expression objectDistance)
    {
        ArgumentNullException.ThrowIfNull(objectDistance);
        var denominator = (C * objectDistance + D).Tidy();
        if (OpticsMath.IsZero(denominator))
        {
            throw new InvalidOperationException("The object is in the front focal plane: the rays leave parallel, there is no image at a finite distance.");
        }

        var distance = (-(A * objectDistance + B) / denominator).Tidy();
        var magnification = (Determinant / denominator).Tidy();
        Steps.Add("Image distance", distance, rule: "total B = 0");
        return new(distance, magnification)
        {
            Conditions = denominator is ConstantExpression ? [] : [denominator.NotEqualTo(0)],
        };
    }

    /// <summary><see cref="Image(Expression)"/> for a length; the matrix must work in metres.</summary>
    public ImageResult Image(Quantity objectDistance) => Image(OpticsMath.Metres(objectDistance, nameof(objectDistance)));

    /// <inheritdoc/>
    public override string ToString() => $"[[{A}, {B}], [{C}, {D}]]";
}

/// <summary>
/// The cardinal points of a system. Focal lengths are measured from the principal planes; positions of planes and points are
/// measured along the axis, positive to the right, the front ones from the input plane and the back ones from the output plane.
/// </summary>
/// <param name="FrontFocalLength">$f = n_1/(-n_2 C)$.</param>
/// <param name="BackFocalLength">$f' = -1/C$.</param>
/// <param name="FrontFocalDistance">Front focal point, counted to the left of the input plane: $-D/C$.</param>
/// <param name="BackFocalDistance">Back focal point, to the right of the output plane: $-A/C$.</param>
/// <param name="FrontPrincipalPlane">$(D - \det M)/C$.</param>
/// <param name="BackPrincipalPlane">$(1 - A)/C$.</param>
/// <param name="FrontNodalPoint">$(D - 1)/C$.</param>
/// <param name="BackNodalPoint">$(\det M - A)/C$.</param>
public sealed record CardinalPoints(
    Expression FrontFocalLength,
    Expression BackFocalLength,
    Expression FrontFocalDistance,
    Expression BackFocalDistance,
    Expression FrontPrincipalPlane,
    Expression BackPrincipalPlane,
    Expression FrontNodalPoint,
    Expression BackNodalPoint)
{
    /// <summary>What letters have to satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; init; } = [];
}

/// <summary>An image: distance behind the output plane (negative: virtual) and lateral magnification (negative: inverted).</summary>
/// <param name="Distance">The image distance $b$.</param>
/// <param name="Magnification">The magnification $m$.</param>
public sealed record ImageResult(Expression Distance, Expression Magnification)
{
    /// <summary>What letters have to satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; init; } = [];

    /// <summary>True when the image can be caught on a screen ($b &gt; 0$); null with letters.</summary>
    public bool? IsReal => OpticsMath.Sign(Distance) is { } s ? s > 0 : null;

    /// <summary>True when the image is upright ($m &gt; 0$); null with letters.</summary>
    public bool? IsUpright => OpticsMath.Sign(Magnification) is { } s ? s > 0 : null;
}
