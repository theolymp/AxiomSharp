using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Quantities;

/// <summary>Amounts, concentrations and molar quantities: <c>2.Moles()</c>, <c>100.Millimoles()</c>, <c>0.1m.MolesPerLiter()</c>, <c>18.GramsPerMole()</c>. Note that <c>1/10</c> is an integer division in C#.</summary>
public static class ChemistryShortForms
{
    extension(int v)
    {
        /// <summary>An amount of substance in mol.</summary>
        public AmountOfSubstance<double> Moles() => new(v, AmountOfSubstanceUnit.Mole);
        /// <summary>An amount of substance in mmol.</summary>
        public AmountOfSubstance<double> Millimoles() => new(v, AmountOfSubstanceUnit.Millimole);
        /// <summary>An amount of substance in μmol.</summary>
        public AmountOfSubstance<double> Micromoles() => new(v, AmountOfSubstanceUnit.Micromole);
        /// <summary>An amount of substance in kmol.</summary>
        public AmountOfSubstance<double> Kilomoles() => new(v, AmountOfSubstanceUnit.Kilomole);
        /// <summary>An amount concentration in mol/m³.</summary>
        public Concentration<double> MolesPerCubicMeter() => new(v, ConcentrationUnit.MolePerCubicMeter);
        /// <summary>An amount concentration in mol/L.</summary>
        public Concentration<double> MolesPerLiter() => new(v, ConcentrationUnit.MolePerLiter);
        /// <summary>An amount concentration in mmol/L.</summary>
        public Concentration<double> MillimolesPerLiter() => new(v, ConcentrationUnit.MillimolePerLiter);
        /// <summary>An amount concentration in μmol/L.</summary>
        public Concentration<double> MicromolesPerLiter() => new(v, ConcentrationUnit.MicromolePerLiter);
        /// <summary>A molar mass in kg/mol.</summary>
        public MolarMass<double> KilogramsPerMole() => new(v, MolarMassUnit.KilogramPerMole);
        /// <summary>A molar mass in g/mol.</summary>
        public MolarMass<double> GramsPerMole() => new(v, MolarMassUnit.GramPerMole);
        /// <summary>A molar energy in J/mol.</summary>
        public MolarEnergy<double> JoulesPerMole() => new(v, MolarEnergyUnit.JoulePerMole);
        /// <summary>A molar energy in kJ/mol.</summary>
        public MolarEnergy<double> KilojoulesPerMole() => new(v, MolarEnergyUnit.KilojoulePerMole);
        /// <summary>A molar entropy in J/(mol·K).</summary>
        public MolarEntropy<double> JoulesPerMoleKelvin() => new(v, MolarEntropyUnit.JoulePerMoleKelvin);
        /// <summary>A molar entropy in kJ/(mol·K).</summary>
        public MolarEntropy<double> KilojoulesPerMoleKelvin() => new(v, MolarEntropyUnit.KilojoulePerMoleKelvin);
    }

    extension(long v)
    {
        /// <summary>An amount of substance in mol.</summary>
        public AmountOfSubstance<double> Moles() => new((double)v, AmountOfSubstanceUnit.Mole);
        /// <summary>An amount of substance in mmol.</summary>
        public AmountOfSubstance<double> Millimoles() => new((double)v, AmountOfSubstanceUnit.Millimole);
        /// <summary>An amount of substance in μmol.</summary>
        public AmountOfSubstance<double> Micromoles() => new((double)v, AmountOfSubstanceUnit.Micromole);
        /// <summary>An amount of substance in kmol.</summary>
        public AmountOfSubstance<double> Kilomoles() => new((double)v, AmountOfSubstanceUnit.Kilomole);
        /// <summary>An amount concentration in mol/m³.</summary>
        public Concentration<double> MolesPerCubicMeter() => new((double)v, ConcentrationUnit.MolePerCubicMeter);
        /// <summary>An amount concentration in mol/L.</summary>
        public Concentration<double> MolesPerLiter() => new((double)v, ConcentrationUnit.MolePerLiter);
        /// <summary>An amount concentration in mmol/L.</summary>
        public Concentration<double> MillimolesPerLiter() => new((double)v, ConcentrationUnit.MillimolePerLiter);
        /// <summary>An amount concentration in μmol/L.</summary>
        public Concentration<double> MicromolesPerLiter() => new((double)v, ConcentrationUnit.MicromolePerLiter);
        /// <summary>A molar mass in kg/mol.</summary>
        public MolarMass<double> KilogramsPerMole() => new((double)v, MolarMassUnit.KilogramPerMole);
        /// <summary>A molar mass in g/mol.</summary>
        public MolarMass<double> GramsPerMole() => new((double)v, MolarMassUnit.GramPerMole);
        /// <summary>A molar energy in J/mol.</summary>
        public MolarEnergy<double> JoulesPerMole() => new((double)v, MolarEnergyUnit.JoulePerMole);
        /// <summary>A molar energy in kJ/mol.</summary>
        public MolarEnergy<double> KilojoulesPerMole() => new((double)v, MolarEnergyUnit.KilojoulePerMole);
        /// <summary>A molar entropy in J/(mol·K).</summary>
        public MolarEntropy<double> JoulesPerMoleKelvin() => new((double)v, MolarEntropyUnit.JoulePerMoleKelvin);
        /// <summary>A molar entropy in kJ/(mol·K).</summary>
        public MolarEntropy<double> KilojoulesPerMoleKelvin() => new((double)v, MolarEntropyUnit.KilojoulePerMoleKelvin);
    }

    extension(double v)
    {
        /// <summary>An amount of substance in mol.</summary>
        public AmountOfSubstance<double> Moles() => new(v, AmountOfSubstanceUnit.Mole);
        /// <summary>An amount of substance in mmol.</summary>
        public AmountOfSubstance<double> Millimoles() => new(v, AmountOfSubstanceUnit.Millimole);
        /// <summary>An amount of substance in μmol.</summary>
        public AmountOfSubstance<double> Micromoles() => new(v, AmountOfSubstanceUnit.Micromole);
        /// <summary>An amount of substance in kmol.</summary>
        public AmountOfSubstance<double> Kilomoles() => new(v, AmountOfSubstanceUnit.Kilomole);
        /// <summary>An amount concentration in mol/m³.</summary>
        public Concentration<double> MolesPerCubicMeter() => new(v, ConcentrationUnit.MolePerCubicMeter);
        /// <summary>An amount concentration in mol/L.</summary>
        public Concentration<double> MolesPerLiter() => new(v, ConcentrationUnit.MolePerLiter);
        /// <summary>An amount concentration in mmol/L.</summary>
        public Concentration<double> MillimolesPerLiter() => new(v, ConcentrationUnit.MillimolePerLiter);
        /// <summary>An amount concentration in μmol/L.</summary>
        public Concentration<double> MicromolesPerLiter() => new(v, ConcentrationUnit.MicromolePerLiter);
        /// <summary>A molar mass in kg/mol.</summary>
        public MolarMass<double> KilogramsPerMole() => new(v, MolarMassUnit.KilogramPerMole);
        /// <summary>A molar mass in g/mol.</summary>
        public MolarMass<double> GramsPerMole() => new(v, MolarMassUnit.GramPerMole);
        /// <summary>A molar energy in J/mol.</summary>
        public MolarEnergy<double> JoulesPerMole() => new(v, MolarEnergyUnit.JoulePerMole);
        /// <summary>A molar energy in kJ/mol.</summary>
        public MolarEnergy<double> KilojoulesPerMole() => new(v, MolarEnergyUnit.KilojoulePerMole);
        /// <summary>A molar entropy in J/(mol·K).</summary>
        public MolarEntropy<double> JoulesPerMoleKelvin() => new(v, MolarEntropyUnit.JoulePerMoleKelvin);
        /// <summary>A molar entropy in kJ/(mol·K).</summary>
        public MolarEntropy<double> KilojoulesPerMoleKelvin() => new(v, MolarEntropyUnit.KilojoulePerMoleKelvin);
    }

    extension(decimal v)
    {
        /// <summary>An amount of substance in mol.</summary>
        public AmountOfSubstance<decimal> Moles() => new(v, AmountOfSubstanceUnit.Mole);
        /// <summary>An amount of substance in mmol.</summary>
        public AmountOfSubstance<decimal> Millimoles() => new(v, AmountOfSubstanceUnit.Millimole);
        /// <summary>An amount of substance in μmol.</summary>
        public AmountOfSubstance<decimal> Micromoles() => new(v, AmountOfSubstanceUnit.Micromole);
        /// <summary>An amount of substance in kmol.</summary>
        public AmountOfSubstance<decimal> Kilomoles() => new(v, AmountOfSubstanceUnit.Kilomole);
        /// <summary>An amount concentration in mol/m³.</summary>
        public Concentration<decimal> MolesPerCubicMeter() => new(v, ConcentrationUnit.MolePerCubicMeter);
        /// <summary>An amount concentration in mol/L.</summary>
        public Concentration<decimal> MolesPerLiter() => new(v, ConcentrationUnit.MolePerLiter);
        /// <summary>An amount concentration in mmol/L.</summary>
        public Concentration<decimal> MillimolesPerLiter() => new(v, ConcentrationUnit.MillimolePerLiter);
        /// <summary>An amount concentration in μmol/L.</summary>
        public Concentration<decimal> MicromolesPerLiter() => new(v, ConcentrationUnit.MicromolePerLiter);
        /// <summary>A molar mass in kg/mol.</summary>
        public MolarMass<decimal> KilogramsPerMole() => new(v, MolarMassUnit.KilogramPerMole);
        /// <summary>A molar mass in g/mol.</summary>
        public MolarMass<decimal> GramsPerMole() => new(v, MolarMassUnit.GramPerMole);
        /// <summary>A molar energy in J/mol.</summary>
        public MolarEnergy<decimal> JoulesPerMole() => new(v, MolarEnergyUnit.JoulePerMole);
        /// <summary>A molar energy in kJ/mol.</summary>
        public MolarEnergy<decimal> KilojoulesPerMole() => new(v, MolarEnergyUnit.KilojoulePerMole);
        /// <summary>A molar entropy in J/(mol·K).</summary>
        public MolarEntropy<decimal> JoulesPerMoleKelvin() => new(v, MolarEntropyUnit.JoulePerMoleKelvin);
        /// <summary>A molar entropy in kJ/(mol·K).</summary>
        public MolarEntropy<decimal> KilojoulesPerMoleKelvin() => new(v, MolarEntropyUnit.KilojoulePerMoleKelvin);
    }

    extension(Rational v)
    {
        /// <summary>An amount of substance in mol.</summary>
        public AmountOfSubstance<Rational> Moles() => new(v, AmountOfSubstanceUnit.Mole);
        /// <summary>An amount of substance in mmol.</summary>
        public AmountOfSubstance<Rational> Millimoles() => new(v, AmountOfSubstanceUnit.Millimole);
        /// <summary>An amount of substance in μmol.</summary>
        public AmountOfSubstance<Rational> Micromoles() => new(v, AmountOfSubstanceUnit.Micromole);
        /// <summary>An amount of substance in kmol.</summary>
        public AmountOfSubstance<Rational> Kilomoles() => new(v, AmountOfSubstanceUnit.Kilomole);
        /// <summary>An amount concentration in mol/m³.</summary>
        public Concentration<Rational> MolesPerCubicMeter() => new(v, ConcentrationUnit.MolePerCubicMeter);
        /// <summary>An amount concentration in mol/L.</summary>
        public Concentration<Rational> MolesPerLiter() => new(v, ConcentrationUnit.MolePerLiter);
        /// <summary>An amount concentration in mmol/L.</summary>
        public Concentration<Rational> MillimolesPerLiter() => new(v, ConcentrationUnit.MillimolePerLiter);
        /// <summary>An amount concentration in μmol/L.</summary>
        public Concentration<Rational> MicromolesPerLiter() => new(v, ConcentrationUnit.MicromolePerLiter);
        /// <summary>A molar mass in kg/mol.</summary>
        public MolarMass<Rational> KilogramsPerMole() => new(v, MolarMassUnit.KilogramPerMole);
        /// <summary>A molar mass in g/mol.</summary>
        public MolarMass<Rational> GramsPerMole() => new(v, MolarMassUnit.GramPerMole);
        /// <summary>A molar energy in J/mol.</summary>
        public MolarEnergy<Rational> JoulesPerMole() => new(v, MolarEnergyUnit.JoulePerMole);
        /// <summary>A molar energy in kJ/mol.</summary>
        public MolarEnergy<Rational> KilojoulesPerMole() => new(v, MolarEnergyUnit.KilojoulePerMole);
        /// <summary>A molar entropy in J/(mol·K).</summary>
        public MolarEntropy<Rational> JoulesPerMoleKelvin() => new(v, MolarEntropyUnit.JoulePerMoleKelvin);
        /// <summary>A molar entropy in kJ/(mol·K).</summary>
        public MolarEntropy<Rational> KilojoulesPerMoleKelvin() => new(v, MolarEntropyUnit.KilojoulePerMoleKelvin);
    }

    extension(BigInteger v)
    {
        /// <summary>An amount of substance in mol.</summary>
        public AmountOfSubstance<Rational> Moles() => new((Rational)v, AmountOfSubstanceUnit.Mole);
        /// <summary>An amount of substance in mmol.</summary>
        public AmountOfSubstance<Rational> Millimoles() => new((Rational)v, AmountOfSubstanceUnit.Millimole);
        /// <summary>An amount of substance in μmol.</summary>
        public AmountOfSubstance<Rational> Micromoles() => new((Rational)v, AmountOfSubstanceUnit.Micromole);
        /// <summary>An amount of substance in kmol.</summary>
        public AmountOfSubstance<Rational> Kilomoles() => new((Rational)v, AmountOfSubstanceUnit.Kilomole);
        /// <summary>An amount concentration in mol/m³.</summary>
        public Concentration<Rational> MolesPerCubicMeter() => new((Rational)v, ConcentrationUnit.MolePerCubicMeter);
        /// <summary>An amount concentration in mol/L.</summary>
        public Concentration<Rational> MolesPerLiter() => new((Rational)v, ConcentrationUnit.MolePerLiter);
        /// <summary>An amount concentration in mmol/L.</summary>
        public Concentration<Rational> MillimolesPerLiter() => new((Rational)v, ConcentrationUnit.MillimolePerLiter);
        /// <summary>An amount concentration in μmol/L.</summary>
        public Concentration<Rational> MicromolesPerLiter() => new((Rational)v, ConcentrationUnit.MicromolePerLiter);
        /// <summary>A molar mass in kg/mol.</summary>
        public MolarMass<Rational> KilogramsPerMole() => new((Rational)v, MolarMassUnit.KilogramPerMole);
        /// <summary>A molar mass in g/mol.</summary>
        public MolarMass<Rational> GramsPerMole() => new((Rational)v, MolarMassUnit.GramPerMole);
        /// <summary>A molar energy in J/mol.</summary>
        public MolarEnergy<Rational> JoulesPerMole() => new((Rational)v, MolarEnergyUnit.JoulePerMole);
        /// <summary>A molar energy in kJ/mol.</summary>
        public MolarEnergy<Rational> KilojoulesPerMole() => new((Rational)v, MolarEnergyUnit.KilojoulePerMole);
        /// <summary>A molar entropy in J/(mol·K).</summary>
        public MolarEntropy<Rational> JoulesPerMoleKelvin() => new((Rational)v, MolarEntropyUnit.JoulePerMoleKelvin);
        /// <summary>A molar entropy in kJ/(mol·K).</summary>
        public MolarEntropy<Rational> KilojoulesPerMoleKelvin() => new((Rational)v, MolarEntropyUnit.KilojoulePerMoleKelvin);
    }
}
