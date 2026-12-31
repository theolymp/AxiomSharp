namespace AxiomSharp.Chemistry;

/// <summary>
/// Cells and electrolysis in SI units. Potentials of half cells are reduction potentials given by the caller.
/// </summary>
public static class Electrochemistry
{
    /// <summary>The Faraday constant $F = e N_A$ in C/mol.</summary>
    public static Rational Faraday { get; } = PhysicalConstants.ElementaryCharge * PhysicalConstants.Avogadro;

    private static Expression F => ChemistryMath.N(Faraday);

    private static void Electrons(int electrons) => ArgumentOutOfRangeException.ThrowIfLessThan(electrons, 1);

    /// <summary>
    /// Nernst: $E = E^\circ - \frac{RT}{zF}\ln Q$, where $Q$ is the quotient of the reaction in the direction for which
    /// $E^\circ$ is given (for a half cell: the reduction, oxidised form in the denominator).
    /// </summary>
    public static Expression Nernst(Expression standard, int electrons, Expression quotient, Expression temperature)
    {
        ArgumentNullException.ThrowIfNull(standard);
        Electrons(electrons);
        ChemistryMath.Positive(quotient, nameof(quotient));
        ChemistryMath.Positive(temperature, nameof(temperature));
        var e = (standard - ChemistryMath.N(PhysicalConstants.GasConstant) * temperature / (electrons * F) * Fn.Ln(quotient)).Tidy();
        Steps.Add("Nernst equation", e, "E = E0 - RT/(zF) ln Q");
        return e;
    }

    /// <summary>The cell voltage $E_\text{cathode} - E_\text{anode}$ of two reduction potentials.</summary>
    public static Expression CellVoltage(Expression cathode, Expression anode)
    {
        ArgumentNullException.ThrowIfNull(cathode);
        ArgumentNullException.ThrowIfNull(anode);
        return (cathode - anode).Tidy();
    }

    /// <summary>$\Delta G = -zFE$ in J/mol: negative for a cell that runs by itself.</summary>
    public static Expression Gibbs(Expression voltage, int electrons)
    {
        ArgumentNullException.ThrowIfNull(voltage);
        Electrons(electrons);
        return (-electrons * F * voltage).Tidy();
    }

    /// <summary>$K = e^{zFE^\circ/(RT)}$ from the standard cell voltage.</summary>
    public static Expression EquilibriumConstant(Expression standardVoltage, int electrons, Expression temperature) =>
        Thermochemistry.EquilibriumConstant(Gibbs(standardVoltage, electrons), temperature);

    /// <summary>Faraday's laws: the mass in grams deposited by a current $I$ during $t$ seconds, $m = ItM/(zF)$.</summary>
    public static Expression Mass(
        ChemicalFormula species, int electrons, Expression current, Expression seconds,
        params (string Element, Rational Weight)[] weights)
    {
        ArgumentNullException.ThrowIfNull(species);
        Electrons(electrons);
        ChemistryMath.NotNegative(current, nameof(current));
        ChemistryMath.NotNegative(seconds, nameof(seconds));
        return (current * seconds * ChemistryMath.N(species.MolarMass(weights).Value) / (electrons * F)).Tidy();
    }
}
