namespace AxiomSharp.Optics;

/// <summary>Stability of a <see cref="Resonator"/>.</summary>
public enum ResonatorStability
{
    /// <summary>$0 &lt; g_1 g_2 &lt; 1$.</summary>
    Stable,

    /// <summary>$g_1 g_2 = 0$ or $1$: on the border.</summary>
    Marginal,

    /// <summary>Rays leave the resonator.</summary>
    Unstable,
}

/// <summary>
/// Two mirrors at the distance $L$ with the radii $R_1$, $R_2$ (positive: concave; null: plane) and
/// $g_i = 1 - L/R_i$.
/// </summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain length is in metres.</remarks>
public sealed partial record Resonator
{
    /// <summary>The resonator of length <paramref name="length"/>.</summary>
    public Resonator(Si<LengthKind> length, Si<LengthKind>? radius1 = null, Si<LengthKind>? radius2 = null)
    {
        Length = new(OpticsMath.Positive(length, nameof(length)));
        Radius1 = radius1?.ValueOrNull is { } first ? new(OpticsMath.NotZero(first, nameof(radius1))) : null;
        Radius2 = radius2?.ValueOrNull is { } second ? new(OpticsMath.NotZero(second, nameof(radius2))) : null;
    }

    /// <summary>The mirror distance.</summary>
    public SiResult<LengthKind> Length { get; }

    /// <summary>Radius of the first mirror, null for a plane one.</summary>
    public SiResult<LengthKind>? Radius1 { get; }

    /// <summary>Radius of the second mirror, null for a plane one.</summary>
    public SiResult<LengthKind>? Radius2 { get; }

    /// <summary>$g_1 = 1 - L/R_1$.</summary>
    public Expression G1 => Parameter(Radius1);

    /// <summary>$g_2 = 1 - L/R_2$.</summary>
    public Expression G2 => Parameter(Radius2);

    private Expression Parameter(SiResult<LengthKind>? radius) => radius is null ? 1 : (1 - Length.Value / radius.Value).Tidy();

    /// <summary>$0 &lt; g_1 g_2 &lt; 1$, the condition for a confined beam.</summary>
    public ImmutableArray<Condition> Conditions => [(G1 * G2).Tidy() > 0, (G1 * G2).Tidy() < 1];

    /// <summary>Stable, marginal or unstable.</summary>
    /// <exception cref="InvalidOperationException">There are letters: see <see cref="Conditions"/>.</exception>
    public ResonatorStability Stability()
    {
        var product = (G1 * G2).Tidy();
        var low = OpticsMath.Sign(product);
        var high = OpticsMath.Sign((product - 1).Tidy());
        if (low is null || high is null)
        {
            throw new InvalidOperationException("The stability is not decided for letters; the resonator is stable for 0 < g1 g2 < 1 (Conditions).");
        }

        return low == 0 || high == 0 ? ResonatorStability.Marginal
            : low > 0 && high < 0 ? ResonatorStability.Stable
            : ResonatorStability.Unstable;
    }

    /// <summary>One round trip starting at the first mirror, just after reflection there.</summary>
    public RayMatrix RoundTrip()
    {
        var second = Radius2 is null ? RayMatrix.Identity : RayMatrix.CurvedMirror(Radius2);
        var first = Radius1 is null ? RayMatrix.Identity : RayMatrix.CurvedMirror(Radius1);
        return RayMatrix.Free(Length).Then(second).Then(RayMatrix.Free(Length)).Then(first);
    }

    /// <summary>
    /// The fundamental Gaussian mode, as the beam at the first mirror travelling towards the second:
    /// with $N = g_1 + g_2 - 2 g_1 g_2$ the waist is at the distance $L g_2 (1 - g_1)/N$ from mirror 1 and
    /// $z_R^2 = L^2 g_1 g_2 (1 - g_1 g_2)/N^2$; for the confocal case $g_1 = g_2 = 0$ both are $L/2$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The resonator is not stable.</exception>
    public GaussianBeam Mode()
    {
        var g1 = G1;
        var g2 = G2;
        if (OpticsMath.IsZero(g1) && OpticsMath.IsZero(g2))
        {
            var half = (Length.Value / 2).Tidy();
            return new((Expression)(-half).Tidy(), (Expression)half);
        }

        bool numbers = (g1 * g2).Tidy().GetVariables().Count == 0;
        if (numbers && Stability() != ResonatorStability.Stable)
        {
            throw new InvalidOperationException("Only a stable resonator (0 < g1 g2 < 1, or the confocal one) has a Gaussian mode.");
        }

        var n = (g1 + g2 - 2 * g1 * g2).Tidy();
        var waist = (Length.Value * g2 * (1 - g1) / n).Tidy();
        var range = (Length.Value * Expression.Sqrt(g1 * g2 * (1 - g1 * g2)) / Expression.Abs(n)).Tidy();
        return new((Expression)(-waist).Tidy(), (Expression)range) { Conditions = numbers ? [] : Conditions };
    }
}
