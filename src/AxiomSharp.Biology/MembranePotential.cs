using AxiomSharp.Physics;
using AxiomSharp.Chemistry;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology;

/// <summary>A kind of ion on both sides of a membrane: its charge number and its concentrations.</summary>
public sealed class Ion
{
    private Ion(int valence, Expression inside, Expression outside) => (Valence, Inside, Outside) = (valence, inside, outside);

    /// <summary>The charge number $z$: 1 for potassium and sodium, $-1$ for chloride, 2 for calcium.</summary>
    public int Valence { get; }

    /// <summary>The concentration inside the cell, in mol/m³ (the same number as in mmol/l).</summary>
    public Expression Inside { get; }

    /// <summary>The concentration outside the cell, in mol/m³.</summary>
    public Expression Outside { get; }

    /// <summary>An ion: <c>Ion.Of(1, inside: 0.14m.MolesPerLiter(), outside: 0.005m.MolesPerLiter())</c>.</summary>
    /// <param name="valence">The charge number, not 0.</param>
    /// <param name="inside">The concentration inside; a plain number means mol/m³.</param>
    /// <param name="outside">The concentration outside; a plain number means mol/m³.</param>
    public static Ion Of(int valence, Si<Concentration> inside, Si<Concentration> outside)
    {
        ArgumentOutOfRangeException.ThrowIfZero(valence);
        return new(valence, BiologyMath.Positive(inside.Value, nameof(inside), "The concentration inside"),
            BiologyMath.Positive(outside.Value, nameof(outside), "The concentration outside"));
    }

    /// <inheritdoc/>
    public override string ToString() => $"z = {Valence}: {Inside} inside, {Outside} outside (mol/m^3)";
}

/// <summary>
/// The voltage across a cell membrane, inside minus outside, in volts: for one ion after Nernst, for several permeating ions
/// after Goldman, Hodgkin and Katz.
/// </summary>
public static class MembranePotential
{
    private static Expression Temperature(Si<Temperature> temperature) =>
        BiologyMath.Positive(temperature.Value, nameof(temperature), "The absolute temperature");

    /// <summary>
    /// The reversal potential $E = \frac{RT}{zF}\ln\frac{c_\text{out}}{c_\text{in}}$ at which an ion has no net current. It is
    /// <see cref="Electrochemistry.Nernst"/> with no standard potential.
    /// </summary>
    public static SiResult<ElectricPotential> Nernst(Ion ion, Si<Temperature> temperature)
    {
        ArgumentNullException.ThrowIfNull(ion);
        var quotient = (ion.Inside / ion.Outside).Simplify();
        var volts = Electrochemistry.Nernst(0, Math.Abs(ion.Valence), quotient, Temperature(temperature)).Value;
        return new(ion.Valence > 0 ? volts : (-volts).Simplify());
    }

    /// <summary>
    /// The Goldman-Hodgkin-Katz voltage of monovalent ions,
    /// $V = \frac{RT}{F}\ln\frac{\sum P^+ c^+_\text{out} + \sum P^- c^-_\text{in}}{\sum P^+ c^+_\text{in} + \sum P^- c^-_\text{out}}$:
    /// <c>MembranePotential.Goldman(37.Celsius(), (potassium, 1), (sodium, 0.05m), (chloride, 0.45m))</c>.
    /// </summary>
    /// <param name="temperature">The absolute temperature.</param>
    /// <param name="ions">Every ion with its permeability; only the ratios of the permeabilities matter.</param>
    /// <exception cref="ArgumentException">No ion, no positive permeability, or an ion with another charge than $\pm1$.</exception>
    public static SiResult<ElectricPotential> Goldman(Si<Temperature> temperature,
        params ReadOnlySpan<(Ion Ion, Expression Permeability)> ions)
    {
        var t = Temperature(temperature);
        Expression outward = BiologyMath.N(Rational.Zero);
        Expression inward = BiologyMath.N(Rational.Zero);
        bool any = false;
        foreach (var (ion, permeability) in ions)
        {
            ArgumentNullException.ThrowIfNull(ion, nameof(ions));
            if (Math.Abs(ion.Valence) != 1)
            {
                throw new ArgumentException($"The Goldman-Hodgkin-Katz voltage holds for monovalent ions, not for {ion}.", nameof(ions));
            }

            var p = BiologyMath.NotNegative(permeability, nameof(ions), "A permeability");
            if (BiologyMath.IsZero(p))
            {
                continue;
            }

            any = true;
            outward += p * (ion.Valence > 0 ? ion.Outside : ion.Inside);
            inward += p * (ion.Valence > 0 ? ion.Inside : ion.Outside);
        }

        if (!any)
        {
            throw new ArgumentException("At least one ion with a positive permeability is needed.", nameof(ions));
        }

        var volts = (BiologyMath.N(PhysicalConstants.GasConstant) * t / BiologyMath.N(Electrochemistry.Faraday)
            * Fn.Ln((outward / inward).Simplify())).Simplify();
        Steps.Add("Goldman-Hodgkin-Katz voltage", volts, "V = RT/F ln(sum P c_toward / sum P c_away)");
        return new(volts);
    }
}
