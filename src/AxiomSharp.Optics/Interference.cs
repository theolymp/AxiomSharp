namespace AxiomSharp.Optics;

/// <summary>Two-beam interference and fringe visibility.</summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain length is in metres and a plain angle is in radians.</remarks>
public static class Interference
{
    /// <summary>The phase of a path difference, $2\pi\Delta/\lambda$.</summary>
    public static SiResult<AngleKind> PathPhase(Si<LengthKind> pathDifference, Si<LengthKind> wavelength)
    {
        var delta = OpticsMath.Given(pathDifference, nameof(pathDifference));
        return new((2 * Fn.Pi * delta / OpticsMath.Positive(wavelength, nameof(wavelength))).Tidy());
    }

    /// <summary>
    /// $I = I_1 + I_2 + 2\gamma\sqrt{I_1I_2}\cos\varphi$ with the degree of coherence $0 \le \gamma \le 1$ (one if null).
    /// </summary>
    public static Expression TwoBeam(Expression first, Expression second, Si<AngleKind> phase, Expression? coherence = null)
    {
        var shift = OpticsMath.Given(phase, nameof(phase));
        var gamma = Coherence(coherence);
        OpticsMath.NotNegative(first, nameof(first));
        OpticsMath.NotNegative(second, nameof(second));
        return (first + second + (2 * gamma * Expression.Sqrt((first * second).Tidy()) * OpticsMath.CosSin(shift).Cos)).Tidy();
    }

    /// <summary>The visibility $(I_{max} - I_{min})/(I_{max} + I_{min})$ of measured fringes.</summary>
    public static Expression Visibility(Expression maximum, Expression minimum)
    {
        OpticsMath.Positive(maximum, nameof(maximum));
        OpticsMath.NotNegative(minimum, nameof(minimum));
        if (OpticsMath.Sign((maximum - minimum).Tidy()) is -1)
        {
            throw new ArgumentException("The minimum is larger than the maximum.", nameof(minimum));
        }

        return ((maximum - minimum) / (maximum + minimum)).Tidy();
    }

    /// <summary>The visibility of two beams, $2\gamma\sqrt{I_1I_2}/(I_1 + I_2)$.</summary>
    public static Expression BeamVisibility(Expression first, Expression second, Expression? coherence = null)
    {
        OpticsMath.Positive(first, nameof(first));
        OpticsMath.Positive(second, nameof(second));
        return (2 * Coherence(coherence) * Expression.Sqrt((first * second).Tidy()) / (first + second)).Tidy();
    }

    /// <summary>The coherence length $\lambda^2/\Delta\lambda$ (order of magnitude; the factor depends on the line shape).</summary>
    public static SiResult<LengthKind> CoherenceLength(Si<LengthKind> wavelength, Si<LengthKind> width) =>
        new((OpticsMath.Square(OpticsMath.Positive(wavelength, nameof(wavelength))) / OpticsMath.Positive(width, nameof(width))).Tidy());

    private static Expression Coherence(Expression? coherence)
    {
        if (coherence is null)
        {
            return 1;
        }

        OpticsMath.NotNegative(coherence, nameof(coherence));
        return OpticsMath.Sign((coherence - 1).Tidy()) is 1
            ? throw new ArgumentOutOfRangeException(nameof(coherence), "The degree of coherence is at most one.")
            : coherence;
    }
}
