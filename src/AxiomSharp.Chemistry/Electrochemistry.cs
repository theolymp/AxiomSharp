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
    public static SiResult<ElectricPotential> Nernst(Si<ElectricPotential> standard, int electrons, Expression quotient, Si<Temperature> temperature)
    {
        Electrons(electrons);
        ChemistryMath.Positive(quotient, nameof(quotient));
        ChemistryMath.Positive(temperature.Value, nameof(temperature));
        var e = (standard.Value - ChemistryMath.N(PhysicalConstants.GasConstant) * temperature.Value / (electrons * F) * Fn.Ln(quotient)).Tidy();
        Steps.Add("Nernst equation", e, "E = E0 - RT/(zF) ln Q");
        return new(e);
    }

    /// <summary>The cell voltage $E_\text{cathode} - E_\text{anode}$ of two reduction potentials.</summary>
    public static SiResult<ElectricPotential> CellVoltage(Si<ElectricPotential> cathode, Si<ElectricPotential> anode) =>
        new((cathode.Value - anode.Value).Tidy());

    /// <summary>$\Delta G = -zFE$ in J/mol: negative for a cell that runs by itself.</summary>
    public static SiResult<MolarEnergy> Gibbs(Si<ElectricPotential> voltage, int electrons)
    {
        Electrons(electrons);
        return new((-electrons * F * voltage.Value).Tidy());
    }

    /// <summary>$K = e^{zFE^\circ/(RT)}$ from the standard cell voltage.</summary>
    public static Expression EquilibriumConstant(Si<ElectricPotential> standardVoltage, int electrons, Si<Temperature> temperature) =>
        Thermochemistry.EquilibriumConstant(Gibbs(standardVoltage, electrons), temperature);

    /// <summary>Faraday's laws: the mass deposited by a current $I$ during the time $t$, $m = ItM/(zF)$, in kg.</summary>
    /// <param name="species">The substance deposited.</param>
    /// <param name="electrons">The electrons per formula unit, $z$.</param>
    /// <param name="current">The current; a plain number means A.</param>
    /// <param name="time">The duration; a plain number means s.</param>
    /// <param name="weights">Atomic weights of the caller, as for <see cref="ChemicalFormula.MolarMass(ValueTuple{Element, Si{MolarMass}}[])"/>.</param>
    public static SiResult<Mass> Mass(
        ChemicalFormula species, int electrons, Si<ElectricCurrent> current, Si<Duration> time,
        params (Element Element, Si<MolarMass> Weight)[] weights)
    {
        ArgumentNullException.ThrowIfNull(species);
        Electrons(electrons);
        ChemistryMath.NotNegative(current.Value, nameof(current));
        ChemistryMath.NotNegative(time.Value, nameof(time));
        return new((current.Value * time.Value * species.MolarMass(weights).Value / (electrons * F)).Tidy());
    }

    /// <summary>The deposited mass with the elements of the atomic weights named by symbol.</summary>
    public static SiResult<Mass> Mass(
        ChemicalFormula species, int electrons, Si<ElectricCurrent> current, Si<Duration> time,
        (string Element, Si<MolarMass> Weight) first, params (string Element, Si<MolarMass> Weight)[] others) =>
        Mass(species, electrons, current, time, ChemicalFormula.Named(first, others));
}
