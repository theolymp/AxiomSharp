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

`reaction.React(("H2", 4.Grams()), ("O2", 1.Moles()))` takes masses and amounts side by side (a plain number means mol),
finds the limiting reactant and the amounts afterwards; `Mass` gives masses, `Yield` compares with a mass obtained.
`Stoichiometry.Moles` converts a mass to an amount. `Stoichiometry.Empirical` turns mass fractions into a formula within
a tolerance and reports the deviation; `Concentration`, `Dilute`, `StockVolume` and `Mix` handle solutions (volumes
taken as additive). Atomic weights of your own are given per element:
`formula.MolarMass((Element.Of("Tc"), 97.GramsPerMole()))`; `("Tc", 97.GramsPerMole())` is the short form.

## Plain numbers mean SI

Every physical parameter takes a quantity with its unit (`4.Grams()`, `0.1m.MolesPerLiter()`,
`new Quantity(2, "mL")`); a quantity of another dimension is refused. A plain number, or an expression with letters,
means the coherent SI unit. Results are `SiResult<TKind>`: an expression in the SI unit with its unit for printing
(`.Value` is the number). In these places a number meant something else before:

| Place | A number now means | Before |
|---|---|---|
| `MolarMass`, `MassFractions`, weights of `Mass`, `Yield`, `Moles` | kg/mol | g/mol |
| `Molecular(molarMass)` | kg/mol | g/mol |
| `Yield(product, obtained)` | kg | g |
| concentrations in `AqueousSolution`, `Titration`, `Solubility`, `HendersonHasselbalch`, `MassAction` | mol/m³ | mol/L |
| `Titration` and `Diluted` volumes | m³ (only ratios enter the pH) | any common unit |
| results of `MolarMass`, `ReactionRun.Mass`, `Electrochemistry.Mass` | kg/mol, kg | g/mol, g |

Temperatures (K), pressures (Pa), gas volumes (m³), molar energies (J/mol), molar entropies (J/(mol·K)), voltages (V),
times (s) and first-order rate constants (1/s) were SI before and mean the same. Concentrations in `RateLaw`,
`Kinetics` and `Mechanism` are now mol/m³; this changes a number only together with a rate constant of an order other
than 1, which belongs to `(mol/m³)^(1-n)/s`. Give such a constant with its unit, `new RateLaw(new Quantity(2,
"L/(mol*s)"), 2)`, and it is converted and checked. The plain constants of `Arrhenius` and `VanTHoff` keep the unit you give
them.

## Equilibria, acids and solubility

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ChemistryExamples.cs#Equilibria)]

`reaction.Equilibrium(K, ("H2", 1.MolesPerLiter()), ("I2", 1.MolesPerLiter()))` returns the composition that satisfies $K = \prod c_i^{\nu_i}$; only one
root keeps all concentrations non-negative. With numbers it is exact for any degree (`RootOf` where no radicals exist),
with letters up to degree 2. Species marked `(s)` or `(l)` are left out of the quotient. A list of reactions is passed to
the equation solver.

The pH, $K_a$, $K_b$, $K_w$, $K_{sp}$ and $K$ are dimensionless and relative to the standard concentration 1 mol/L, as
usual, not to the SI unit 1 mol/m³: concentrations are converted at this point. 0.1 mol/L of a strong acid has pH 1,
whether it is written `0.1m.MolesPerLiter()` or as the plain number 100 (mol/m³). A letter for a concentration stands
for mol/m³.

`AqueousSolution.Water(Kw).Acid(c, Ka1, Ka2)`, `Base`, `StrongAcid` and `StrongBase` build one charge balance and solve
it for $[H^+]$ without the usual approximations. `Titration` gives the pH at a volume, the volume as an explicit
expression of $[H^+]$ and the equivalence volumes; `HendersonHasselbalch` is the buffer approximation. `Solubility`
treats $K_{sp}$ with and without common ions.

## Rates, energy and cells

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ChemistryExamples.cs#Energy)]

`RateLaw(k, order)` gives concentration, half-life and times; `Kinetics` the closed forms of consecutive and reversible
reactions, Arrhenius and the activation energy. `Mechanism(("A -> B", k1), ("B -> C", k2))` writes the differential
equations and solves first-order mechanisms exactly. Species are objects taken from the mechanism:
`var (a, b, c) = mech;` in the order of first appearance, or by the formula as written, `mech["B"]`. Then
`mech.Solve(t, (a, 1))` sets initial values, `at[b]` and `mech.Rates()[a]` read the results, and `a.Concentration` is the
variable of $[A]$. A species of another mechanism is refused. The name-based forms remain.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ChemistryExamples.cs#MechanismSpecies)]

The constants of a `Mechanism` and the prefactor of `Kinetics.Arrhenius` may be quantities. Their unit is checked against
the order; `Arrhenius` then takes the order and returns a `RateLaw`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ChemistryExamples.cs#RateConstantsWithUnits)]

`Thermochemistry` combines reactions by Hess's law and converts
between $\Delta G$, $K$ and temperature (`EnergyOfReaction` and `EntropyOfReaction` for molar values of the
species; `OfReaction` for any other quantity per mole as an expression); `IdealGas` and `Electrochemistry` (Nernst, cell voltage, Faraday) complete the
module. All data (enthalpies, entropies, potentials) come from the caller.

## Hueckel molecular orbitals

A `PiSystem` is a graph of `PiAtom` objects; `c1 - c2` is a bond. Levels $E=\alpha+x\beta$ are exact where the
characteristic polynomial splits into quadratics, otherwise certified intervals (`OrbitalLevel.ErrorBound`). Occupation
follows Hund's rule, `AtomCharge` and `BondOrder` say by `IsExact` whether they are exact, and `HuckelRule` applies the
$4n+2$ rule to single rings.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LaboratoryExamples.cs#Huckel)]

## Isotope patterns

An `IsotopeSample` is the caller's list of isotopes of an element with masses and abundances (nothing is shipped);
`IsotopePattern.Of` gives the exact distribution of a molecule and its mean molar mass.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LaboratoryExamples.cs#Isotopes)]

## Point groups

`SymmetryOperation` is an exact orthogonal matrix. `PointGroup.Generate` closes a set of generators and gives the conjugacy
classes; `PointGroup.Of` searches the group of a finite set of labelled points.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LaboratoryExamples.cs#Symmetry)]

## Crystals

`CrystalLattice` is a metric tensor: plane spacings, angles between planes and between directions, zone axes and the
reciprocal metric (without $2\pi$). A `Crystal` adds a basis; structure factors are exact cyclotomic numbers, so
extinctions are decided, and Bragg's law and a powder pattern follow.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LaboratoryExamples.cs#Crystals)]

## Limitations and known issues

- Hueckel: up to 40 atoms, no overlap integrals; densities are rounded (30 digits, not certified) when a level is not a
  quadratic surd; delocalisation energy only for neutral hydrocarbons with a Kekule structure.
- Isotope patterns: at most 20000 different lines.
- Point groups: rotation axes of order 1, 2, 3, 4, 6 are built in (others only by `FromRows` in one quadratic field), no
  Schoenflies names, no translations or space groups, no infinite groups; points have coordinates in $\mathbb{Q}(\sqrt d)$.
- Crystals: rational cell lengths and cosines; constant real scattering factors; the powder pattern has no Lorentz,
  polarisation or temperature factors.

- Atomic weights are rounded measured values (about five digits), used as exact decimals; the mass of electrons in ions
  is neglected.
- Activities are taken as concentrations: no activity coefficients, no temperature dependence of the constants,
  additive volumes. Solids and liquids are assumed to stay present.
- `MassAction` takes concentrations. For a constant in partial pressures relative to 1 bar give the number of bar as
  mol/L; there is no overload with pressures.
- Solubility ignores side reactions such as complex formation or protonation of the anion.
- There is no solver for stiff nonlinear mechanisms; their equations are returned.
- `var (…) = mech;` covers mechanisms of two to four species; larger ones use `mech["X"]` or `mech.Participants`.
- Enthalpy and entropy are taken as independent of temperature; gases are ideal.
- Rate constants are checked only when given as a `Quantity`; a plain number means the coherent SI unit of its order.
  The constants of one `Mechanism` are all quantities or all plain.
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
