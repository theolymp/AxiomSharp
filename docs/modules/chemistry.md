# Chemistry (AxiomSharp.Chemistry)

The mathematics of school and first-year chemistry, exact by default. Namespace `AxiomSharp.Chemistry`. The module
calculates; it does not describe substances, hazards or laboratory work.

## Elements and formulas

`Element.Of("Fe")` gives number, name, period, group, block, ground state configuration and standard atomic weight;
`Element.All` and `Element.PeriodicTable()` give all 118. `ChemicalFormula` parses `Ca(OH)2`, `CuSO4*5H2O`,
`[Fe(CN)6]^4-`, `SO4^2-`, `NH4+` and `e-` with an optional state such as `(aq)`, computes molar masses and mass
fractions and prints LaTeX, Typst and MathML.

### Atomic weights

Names and standard atomic weights are those printed in NIST Special Publication 966, *Periodic Table: Atomic
Properties of the Elements* (June 2024). The intervals of hydrogen, lithium, boron, carbon, nitrogen, oxygen,
magnesium, silicon, sulfur, chlorine, bromine and thallium are those of NIST *Atomic Weights and Isotopic
Compositions* (IUPAC report of 2013). Republished courtesy of the National Institute of Standards and Technology.
Elements without a standard atomic weight have `AtomicWeight == null` and the mass number of the longest-lived
isotope; a molar mass then needs the weight from the caller.

## Reactions

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ChemistryExamples.cs#Balancing)]

`Reaction.Parse("MnO4- + Fe^2+ + H+ -> Mn^2+ + Fe^3+ + H2O").Balanced()` balances by the exact null space of the matrix
of atom numbers and charges. `Balance()` says when there are several independent reactions and why a balancing is
impossible. `Oxidation.Numbers` applies rules and leaves a number open where they do not decide; `HalfReaction.Balance`
writes half-equations in acid or base, `HalfReaction.Combine` joins them.

## Amounts and masses

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ChemistryExamples.cs#Amounts)]

`reaction.React(("H2", 5), ("O2", 2))` finds the limiting reactant and the amounts afterwards (amounts in mol, or
quantities such as `new Quantity(4, "g")`); the result gives masses and yields. `Stoichiometry.Empirical` turns mass
fractions into a formula within a tolerance and reports the deviation; `Concentration`, `Dilute`, `StockVolume` and
`Mix` handle solutions (volumes taken as additive).

## Equilibria, acids and solubility

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ChemistryExamples.cs#Equilibria)]

`reaction.Equilibrium(K, ("H2", 1), ("I2", 1))` returns the composition that satisfies $K = \prod c_i^{\nu_i}$; only one
root keeps all concentrations non-negative. With numbers it is exact for any degree (`RootOf` where no radicals exist),
with letters up to degree 2. Species marked `(s)` or `(l)` are left out of the quotient. A list of reactions is passed to
the equation solver.

`AqueousSolution.Water(Kw).Acid(c, Ka1, Ka2)`, `Base`, `StrongAcid` and `StrongBase` build one charge balance and solve
it for $[H^+]$ without the usual approximations. `Titration` gives the pH at a volume, the volume as an explicit
expression of $[H^+]$ and the equivalence volumes; `HendersonHasselbalch` is the buffer approximation. `Solubility`
treats $K_{sp}$ with and without common ions.

## Rates, energy and cells

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ChemistryExamples.cs#Energy)]

`RateLaw(k, order)` gives concentration, half-life and times; `Kinetics` the closed forms of consecutive and reversible
reactions, Arrhenius and the activation energy. `Mechanism(("A -> B", k1), ("B -> C", k2))` writes the differential
equations and solves first-order mechanisms exactly. `Thermochemistry` combines reactions by Hess's law and converts
between $\Delta G$, $K$ and temperature; `IdealGas` and `Electrochemistry` (Nernst, cell voltage, Faraday) complete the
module. All data (enthalpies, entropies, potentials) come from the caller, in SI units.

## Limitations and known issues

- Atomic weights are rounded measured values (about five digits), used as exact decimals; the mass of electrons in ions
  is neglected.
- Activities are taken as concentrations: no activity coefficients, no temperature dependence of the constants,
  additive volumes. Solids and liquids are assumed to stay present.
- Solubility ignores side reactions such as complex formation or protonation of the anion.
- There is no solver for stiff nonlinear mechanisms; their equations are returned.
- Enthalpy and entropy are taken as independent of temperature; gases are ideal.
- Formulas do not describe structure: isomers are equal.
- Several independent reactions are returned as a basis of the null space; a combination with all coefficients
  positive is not searched for.
- Oxidation numbers are averages per element from a short list of rules. Peroxo compounds beyond H2O2, compounds of
  metals only and cases where a rule leaves the range of an element stay undecided (`?`); a change between atoms of one
  element within one species is not seen, and formulas naming ammonium next to nitrate or nitrite give no changes.
- A half-equation is refused if conservation does not fix it, for example between O3 and O2.
- Equivalence volumes are given for at most one weak solute. With letters, signs are only decided where every letter
  being positive suffices.
- Mechanisms with letters as constants assume that the constants differ.
- A constant so large that the two roots of a root search coincide at the working precision is refused.
