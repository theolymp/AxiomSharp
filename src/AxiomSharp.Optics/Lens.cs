namespace AxiomSharp.Optics;

/// <summary>Thin lenses and spherical mirrors with the sign convention of <see cref="RayMatrix"/>.</summary>
public static class Lens
{
    /// <summary>
    /// The lens maker: the focal length of a lens of index $n$ in a medium of index $m$,
    /// $$\frac1f = \left(\frac nm - 1\right)\left(\frac1{R_1} - \frac1{R_2} + \frac{(n - m)\,d}{n R_1 R_2}\right).$$
    /// A radius that is null stands for a plane face; with $d = 0$ it is the thin lens.
    /// </summary>
    /// <exception cref="InvalidOperationException">The power is zero: the lens is afocal.</exception>
    public static Expression FocalLength(Expression n, Expression? radius1, Expression? radius2, Expression? thickness = null, Expression? medium = null)
    {
        var m = medium ?? 1;
        OpticsMath.Positive(n, nameof(n));
        OpticsMath.Positive(m, nameof(medium));
        var d = thickness ?? 0;
        OpticsMath.NotNegative(d, nameof(thickness));
        var c1 = radius1 is null ? 0 : 1 / OpticsMath.NotZero(radius1, nameof(radius1));
        var c2 = radius2 is null ? 0 : 1 / OpticsMath.NotZero(radius2, nameof(radius2));
        var power = ((n / m - 1) * (c1 - c2 + (n - m) * d * c1 * c2 / n)).Tidy();
        if (OpticsMath.IsZero(power))
        {
            throw new InvalidOperationException("The power of this lens is zero: it is afocal.");
        }

        Steps.Add("Refractive power", power, rule: "lens maker");
        return (1 / power).Tidy();
    }

    /// <summary>A thin lens: $1/g + 1/b = 1/f$, $m = -b/g$.</summary>
    public static ImageResult Image(Expression focalLength, Expression objectDistance) =>
        RayMatrix.ThinLens(focalLength).Image(objectDistance);

    /// <summary>A thin lens with lengths: the image distance as a length in the unit of the focal length.</summary>
    public static (Quantity Distance, Expression Magnification) Image(Quantity focalLength, Quantity objectDistance)
    {
        ArgumentNullException.ThrowIfNull(focalLength);
        ArgumentNullException.ThrowIfNull(objectDistance);
        var image = Image(Expression.Constant(focalLength.In(focalLength.Unit)), Expression.Constant(objectDistance.In(focalLength.Unit)));
        return (new(((ConstantExpression)image.Distance).Value, focalLength.Unit), image.Magnification);
    }

    /// <summary>A spherical mirror of radius $R$ (positive: concave), $f = R/2$; the image distance is measured in front of the mirror.</summary>
    public static ImageResult MirrorImage(Expression radius, Expression objectDistance) =>
        RayMatrix.CurvedMirror(radius).Image(objectDistance);

    /// <summary>The focal length of two thin lenses at the distance $d$: $1/f = 1/f_1 + 1/f_2 - d/(f_1 f_2)$.</summary>
    public static Expression Combined(Expression focalLength1, Expression focalLength2, Expression distance)
    {
        var system = RayMatrix.ThinLens(focalLength1).Then(RayMatrix.Free(distance)).Then(RayMatrix.ThinLens(focalLength2));
        return system.CardinalPoints().BackFocalLength;
    }
}
