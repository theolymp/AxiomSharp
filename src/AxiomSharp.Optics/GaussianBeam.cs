namespace AxiomSharp.Optics;

/// <summary>
/// A paraxial Gaussian beam at one plane, described by the complex parameter $q = z + i z_R$: $z$ is the distance of the
/// plane behind the waist and $z_R = \pi n w_0^2/\lambda_0$ the Rayleigh range. A system <see cref="RayMatrix"/> maps it by
/// $q' = (Aq + B)/(Cq + D)$.
/// </summary>
public sealed record GaussianBeam
{
    /// <summary>The beam at the distance <paramref name="position"/> behind its waist.</summary>
    public GaussianBeam(Expression position, Expression rayleighRange)
    {
        ArgumentNullException.ThrowIfNull(position);
        Position = position;
        RayleighRange = OpticsMath.Positive(rayleighRange, nameof(rayleighRange));
    }

    /// <summary>The distance $z$ behind the waist.</summary>
    public Expression Position { get; }

    /// <summary>The Rayleigh range $z_R$.</summary>
    public Expression RayleighRange { get; }

    /// <summary>What letters have to satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; init; } = [];

    /// <summary>$q = z + i z_R$.</summary>
    public ComplexExpression Q => new(Position, RayleighRange);

    /// <summary>The beam at its waist of radius $w_0$, vacuum wavelength $\lambda_0$ in a medium of index $n$.</summary>
    public static GaussianBeam FromWaist(Expression waistRadius, Expression wavelength, Expression? index = null)
    {
        OpticsMath.Positive(waistRadius, nameof(waistRadius));
        OpticsMath.Positive(wavelength, nameof(wavelength));
        var n = index is null ? 1 : OpticsMath.Positive(index, nameof(index));
        return new(0, (Fn.Pi * n * OpticsMath.Square(waistRadius) / wavelength).Tidy());
    }

    /// <summary><see cref="FromWaist(Expression, Expression, Expression)"/> with lengths; all lengths of the beam are then in metres.</summary>
    public static GaussianBeam FromWaist(Quantity waistRadius, Quantity wavelength, Expression? index = null) =>
        FromWaist(OpticsMath.Metres(waistRadius, nameof(waistRadius)), OpticsMath.Metres(wavelength, nameof(wavelength)), index);

    /// <summary>The beam behind a system.</summary>
    public GaussianBeam Through(RayMatrix system)
    {
        ArgumentNullException.ThrowIfNull(system);
        var (a, b, c, d) = system;
        var z = Position;
        var zr = RayleighRange;
        var denominator = (OpticsMath.Square(c * z + d) + OpticsMath.Square(c * zr)).Tidy();
        if (OpticsMath.IsZero(denominator))
        {
            throw new InvalidOperationException("The system matrix is singular for this beam.");
        }

        var position = (((a * z + b) * (c * z + d) + a * c * OpticsMath.Square(zr)) / denominator).Tidy();
        var range = (zr * system.Determinant / denominator).Tidy();
        Steps.Add("Beam parameter behind the system", position, rule: "q' = (Aq + B)/(Cq + D)");
        return new(position, range) { Conditions = Conditions };
    }

    /// <summary>The waist radius $w_0 = \sqrt{\lambda z_R/\pi}$ for the wavelength $\lambda$ in the medium.</summary>
    public Expression WaistRadius(Expression wavelength) =>
        Expression.Sqrt(OpticsMath.Positive(wavelength, nameof(wavelength)) * RayleighRange / Fn.Pi).Tidy();

    /// <summary>The beam radius $w = w_0\sqrt{1 + (z/z_R)^2}$ at this plane.</summary>
    public Expression Radius(Expression wavelength) =>
        Expression.Sqrt(OpticsMath.Positive(wavelength, nameof(wavelength)) * RayleighRange
            * (1 + OpticsMath.Square(Position / RayleighRange)) / Fn.Pi).Tidy();

    /// <summary>The radius of curvature of the wavefront, $z + z_R^2/z$, positive for a diverging wave.</summary>
    /// <exception cref="InvalidOperationException">At the waist the front is plane.</exception>
    public Expression Curvature() => OpticsMath.IsZero(Position)
        ? throw new InvalidOperationException("At the waist the wavefront is plane: the radius of curvature is infinite.")
        : (Position + OpticsMath.Square(RayleighRange) / Position).Tidy();

    /// <summary>The far-field half angle $\sqrt{\lambda/(\pi z_R)} = \lambda/(\pi w_0)$.</summary>
    public Expression Divergence(Expression wavelength) =>
        Expression.Sqrt(OpticsMath.Positive(wavelength, nameof(wavelength)) / (Fn.Pi * RayleighRange)).Tidy();

    /// <summary>The Gouy phase $\arctan(z/z_R)$.</summary>
    public Expression GouyPhase() => Fn.Atan((Position / RayleighRange).Tidy()).Tidy();
}
