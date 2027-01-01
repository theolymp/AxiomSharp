namespace AxiomSharp.Chemistry;

// Ka, Kb, Kw, Ksp, K and the pH are defined relative to the standard concentration 1 mol/L, not to 1 mol/m^3.
// The equilibrium code therefore computes with numbers relative to 1 mol/L; this is the only place where concentrations
// pass between that and the SI unit of the parameters and results.
internal static class StandardState
{
    // mol/m^3 in 1 mol/L
    private const int MolPerLiter = 1000;

    public static Expression Relative(Si<Concentration> concentration, string name, bool positive = false)
    {
        var relative = (concentration.Value / MolPerLiter).Tidy();
        return positive ? ChemistryMath.Positive(relative, name) : ChemistryMath.NotNegative(relative, name);
    }

    public static SiResult<Concentration> Concentration(Expression relative) => new((relative * MolPerLiter).Tidy());
}
