namespace AxiomSharp.Optics;

/// <summary>
/// A paraxial Gaussian beam at one plane, described by the complex parameter $q = z + i z_R$: $z$ is the distance of the
/// plane behind the waist and $z_R = \pi n w_0^2/\lambda_0$ the Rayleigh range. A system <see cref="RayMatrix"/> maps it by
/// $q' = (Aq + B)/(Cq + D)$.
/// </summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain length is in metres.</remarks>
public sealed partial record GaussianBeam
{
    /// <summary>The beam at the distance <paramref name="position"/> behind its waist.</summary>
    public GaussianBeam(Si<LengthKind> position, Si<LengthKind> rayleighRange)
    {
        Position = new(OpticsMath.Given(position, nameof(position)));
        RayleighRange = new(OpticsMath.Positive(rayleighRange, nameof(rayleighRange)));
    }

    /// <summary>The distance $z$ behind the waist.</summary>
    public SiResult<LengthKind> Position { get; }

    /// <summary>The Rayleigh range $z_R$.</summary>
    public SiResult<LengthKind> RayleighRange { get; }

    /// <summary>What letters have to satisfy.</summary>
    public ImmutableArray<Condition> Conditions { get; init; } = [];

    /// <summary>$q = z + i z_R$.</summary>
    public ComplexExpression Q => new(Position.Value, RayleighRange.Value);

    /// <summary>The beam at its waist of radius $w_0$, vacuum wavelength $\lambda_0$ in a medium of index $n$.</summary>
    public static GaussianBeam FromWaist(Si<LengthKind> waistRadius, Si<LengthKind> wavelength, Expression? index = null)
    {
        var w0 = OpticsMath.Positive(waistRadius, nameof(waistRadius));
        var lambda = OpticsMath.Positive(wavelength, nameof(wavelength));
        var n = index is null ? 1 : OpticsMath.Positive(index, nameof(index));
        return new(0, (Expression)(Fn.Pi * n * OpticsMath.Square(w0) / lambda).Tidy());
    }

    /// <summary>The beam behind a system.</summary>
    public GaussianBeam Through(RayMatrix system)
    {
        ArgumentNullException.ThrowIfNull(system);
        var (a, b, c, d) = system;
        var z = Position.Value;
        var zr = RayleighRange.Value;
        var denominator = (OpticsMath.Square(c * z + d) + OpticsMath.Square(c * zr)).Tidy();
        if (OpticsMath.IsZero(denominator))
        {
            throw new InvalidOperationException("The system matrix is singular for this beam.");
        }

        var position = (((a * z + b) * (c * z + d) + a * c * OpticsMath.Square(zr)) / denominator).Tidy();
        var range = (zr * system.Determinant / denominator).Tidy();
        Steps.Add("Beam parameter behind the system", position, rule: "q' = (Aq + B)/(Cq + D)");
        return new((Expression)position, (Expression)range) { Conditions = Conditions };
    }

    /// <summary>The waist radius $w_0 = \sqrt{\lambda z_R/\pi}$ for the wavelength $\lambda$ in the medium.</summary>
    public SiResult<LengthKind> WaistRadius(Si<LengthKind> wavelength) =>
        new(Expression.Sqrt(OpticsMath.Positive(wavelength, nameof(wavelength)) * RayleighRange.Value / Fn.Pi).Tidy());

    /// <summary>The beam radius $w = w_0\sqrt{1 + (z/z_R)^2}$ at this plane.</summary>
    public SiResult<LengthKind> Radius(Si<LengthKind> wavelength) =>
        new(Expression.Sqrt(OpticsMath.Positive(wavelength, nameof(wavelength)) * RayleighRange.Value
            * (1 + OpticsMath.Square(Position.Value / RayleighRange.Value)) / Fn.Pi).Tidy());

    /// <summary>The radius of curvature of the wavefront, $z + z_R^2/z$, positive for a diverging wave.</summary>
    /// <exception cref="InvalidOperationException">At the waist the front is plane.</exception>
    public SiResult<LengthKind> Curvature() => OpticsMath.IsZero(Position.Value)
        ? throw new InvalidOperationException("At the waist the wavefront is plane: the radius of curvature is infinite.")
        : new((Position.Value + OpticsMath.Square(RayleighRange.Value) / Position.Value).Tidy());

    /// <summary>The far-field half angle $\sqrt{\lambda/(\pi z_R)} = \lambda/(\pi w_0)$.</summary>
    public SiResult<AngleKind> Divergence(Si<LengthKind> wavelength) =>
        new(Expression.Sqrt(OpticsMath.Positive(wavelength, nameof(wavelength)) / (Fn.Pi * RayleighRange.Value)).Tidy());

    /// <summary>The Gouy phase $\arctan(z/z_R)$.</summary>
    public SiResult<AngleKind> GouyPhase() => new(Fn.Atan((Position.Value / RayleighRange.Value).Tidy()).Tidy());
}
