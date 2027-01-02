# Units

`AxiomSharp.Units` models **physical quantities** with units: lengths, masses, temperatures, forces,
electrical quantities and so on. Every quantity is an immutable generic struct such as `Length<TNumber>` that
remembers the unit it was created in but stores its value in the SI base unit. Conversions, arithmetic between
quantities (e.g. $v = s/t$, $F = m\,a$, $P = U\,I$) and dimensional analysis follow the SI system.

There are two ways to work with quantities:

* **Typed quantities** (`Length<T>`, `Force<T>`, ...) are generic structs over any `INumber<T>`: `double`, `decimal`,
  or the exact arbitrary-precision `Rational` (a fraction of two `BigInteger`s). Their dimension is fixed by
  the type.
* **Dynamic quantities** (`Quantity`) carry an exact Core `Rational` value and a `PhysicalUnit` that is parsed from text
  (`"kg*m/s^2"`, `"km/h"`) and whose dimension is a run-time value, so any product or quotient is possible and checked.

## Installation / namespaces

```csharp
using AxiomSharp.Units.Quantities;   // Length<T>, Mass<T>, Temperature<T>, ... and their *Unit enums
using AxiomSharp.Units.Core;         // Dimensions, DimensionalAnalysis, Quantity, PhysicalUnit, QuantityConverter
using AxiomSharp.Units.Solving;      // units for variables and in Solver.Solve
```

The package references `AxiomSharp.Core` (exact `Rational`, `Steps`) and `System.Numerics.Tensors` (SIMD batch conversion).

## Concepts

### The SI system and dimensional analysis

The SI has seven base quantities. `Dimensions` stores the seven exponents of a quantity, exact rational numbers
(integers in almost every case; fractions such as $\tfrac12$ arise from roots), of a quantity
$Q$ in the order $\mathrm{L}, \mathrm{M}, \mathrm{T}, \mathrm{I}, \Theta, \mathrm{N}, \mathrm{J}$:

| Base quantity | Dimension | SI unit | `Dimensions` property |
|---|---|---|---|
| Length | $\mathrm{L}$ | metre (m) | `Length` |
| Mass | $\mathrm{M}$ | kilogram (kg) | `Mass` |
| Time | $\mathrm{T}$ | second (s) | `Time` |
| Electric current | $\mathrm{I}$ | ampere (A) | `ElectricCurrent` |
| Thermodynamic temperature | $\Theta$ | kelvin (K) | `Temperature` |
| Amount of substance | $\mathrm{N}$ | mole (mol) | `AmountOfSubstance` |
| Luminous intensity | $\mathrm{J}$ | candela (cd) | `LuminousIntensity` |

Only the exponents of a derived quantity are stored, e.g. for a force

$$
[F] = [m]\,[a] = \mathrm{M}\cdot\mathrm{L}\,\mathrm{T}^{-2} = \mathrm{kg\,m\,s^{-2}} = \mathrm{N}.
$$

Products add exponents, quotients subtract them, and a power multiplies them:

$$
[A\cdot B] = [A] + [B], \qquad [A/B] = [A] - [B], \qquad [A^n] = n\,[A]
$$

(written additively in the exponent vector). Two quantities may be added, subtracted or compared only if
their dimensions are equal; an equation is *dimensionally consistent* if both sides have the same dimension.
`Dimensions` offers `*`, `/`, `Power(n)`, `IsCompatibleWith`, and ready-made constants for the base
dimensions plus area, volume, speed, acceleration, force, energy, power, pressure, electric potential and
electric resistance (all in $\mathrm{M}, \mathrm{L}, \mathrm{T}, \mathrm{I}$ terms):

| Quantity | Dimension | Constant |
|---|---|---|
| Area | $\mathrm{L}^2$ | `AreaDimension` |
| Volume | $\mathrm{L}^3$ | `VolumeDimension` |
| Speed | $\mathrm{L\,T^{-1}}$ | `SpeedDimension` |
| Acceleration | $\mathrm{L\,T^{-2}}$ | `AccelerationDimension` |
| Force | $\mathrm{M\,L\,T^{-2}}$ | `ForceDimension` |
| Pressure | $\mathrm{M\,L^{-1}\,T^{-2}}$ | `PressureDimension` |
| Energy | $\mathrm{M\,L^{2}\,T^{-2}}$ | `EnergyDimension` |
| Power | $\mathrm{M\,L^{2}\,T^{-3}}$ | `PowerDimension` |
| Electric potential | $\mathrm{M\,L^{2}\,T^{-3}\,I^{-1}}$ | `ElectricPotentialDimension` |
| Electric resistance | $\mathrm{M\,L^{2}\,T^{-3}\,I^{-2}}$ | `ElectricResistanceDimension` |
| Electric charge | $\mathrm{T\,I}$ | `ElectricChargeDimension` |
| Volumetric flow rate | $\mathrm{L^{3}\,T^{-1}}$ | `VolumetricFlowRateDimension` |
| Frequency | $\mathrm{T^{-1}}$ | `FrequencyDimension` |
| Momentum | $\mathrm{M\,L\,T^{-1}}$ | `MomentumDimension` |
| Density | $\mathrm{M\,L^{-3}}$ | `DensityDimension` |
| Capacitance | $\mathrm{M^{-1}\,L^{-2}\,T^{4}\,I^{2}}$ | `CapacitanceDimension` |
| Magnetic flux density | $\mathrm{M\,T^{-2}\,I^{-1}}$ | `MagneticFluxDensityDimension` |
| Electric field strength | $\mathrm{M\,L\,T^{-3}\,I^{-1}}$ | `ElectricFieldDimension` |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#DimensionalAnalysis)]

`DimensionalAnalysis` wraps these operations for `IDimensional` quantities (`AreAdditionCompatible`,
`MultiplicationResult`, `DivisionResult`, `PowerResult`, `ValidateEquation`).
Every typed quantity (`Length` to `VolumetricFlowRate`, and `TemperatureInterval`) implements `IDimensional`, and so do
`Quantity` and `PhysicalUnit`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsAnalysisExamples.cs#TypedQuantitiesAreDimensional)]

### Unit expressions

A <xref:AxiomSharp.Units.Core.PhysicalUnit> is a multiplicative unit $u$ with an exact factor $f_u$ to the *coherent* SI
unit of its dimension (the product of base units with factor 1): $1\,u = f_u\cdot\mathrm{SI}$. Units combine like the
quantities they measure,

$$
f_{u\cdot v} = f_u f_v, \qquad f_{u/v} = \frac{f_u}{f_v}, \qquad f_{u^k} = f_u^{\,k},
$$

with the dimension exponents adding, subtracting and multiplying as above. For example
$f_{\mathrm{km/h}} = \frac{1000}{3600} = \frac{5}{18}$ and
$f_{\mathrm{psi}} = \frac{0.45359237 \cdot 9.80665}{0.0254^2}$ (pound-force per square inch).

`PhysicalUnit.Parse` reads a unit expression:

* factors are separated by `*`, `·`, `⋅` or a space (multiplication) or `/` (division, left to right, so
  `m/s/s` $= \mathrm{m\,s^{-2}}$); parentheses group, e.g. `J/(mol K)`;
* each factor may carry an exponent: an integer `^2`, `^-1`, `^(-2)` or a superscript `²`, `⁻¹`, a decimal `^0.5`,
  `^-1.5`, or a fraction in parentheses `^(1/2)`, `^(-3/2)` (a bare `m^1/2` is rejected, since `/2` would read as a
  division by the number 2);
* a symbol is a unit of the catalogue, optionally with an SI prefix from yocto ($10^{-24}$) to yotta ($10^{24}$)
  (`µ`, `μ` or `u` for micro). An exact symbol wins over a prefixed reading: `Pa` is the pascal, `min` the minute, `cd`
  the candela, while `mm` is the millimetre and `kWh` the kilowatt hour.

The catalogue contains the SI base units (with the gram for prefixes), the derived units with special names
(N, J, W, Pa, C, V, Ω or `ohm`, S, F, T, Wb, H, Hz, rad, sr) and the units in common engineering use whose factor is
defined exactly: L, min, h, d, t, ha, bar, eV, Wh, cal, atm, Torr, in, ft, yd, mi, nmi, kn, lb, oz, lbf, psi, gal, %,
the angle units and the affine temperature scales described below.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsAnalysisExamples.cs#UnitParsing)]

#### Rational exponents

A power $u^{p/q}$ multiplies the dimension exponents by $p/q$ and raises the factor to $f_u^{\,p/q}$. The factor of a unit
must stay rational, so a fractional power is accepted only if $f_u^{1/q}$ is rational: $\mathrm{km}^{2/3}$ has the factor
$1000^{2/3} = 100$ and $\mathrm{Hz}^{-1/2} = \mathrm{s}^{1/2}$ the factor 1, while $\mathrm{km}^{1/2}$ (factor $\sqrt{1000}$)
is rejected. `Quantity.Pow(p/q)` and `Quantity.Root(n)` have no such restriction because they express the result in the
coherent SI unit: $\sqrt{4\,\mathrm{m}} = 2\,\mathrm{m^{1/2}}$, $(4\,\mathrm{m})^{3/2} = 8\,\mathrm{m^{3/2}}$ (exact when the SI value is a
perfect power, otherwise to `Digits` digits). Integer exponents print as before (`L M T⁻²`), fractional ones as `L^(1/2)`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsAnalysisExamples.cs#RationalExponents)]

#### Angles and affine temperature scales

Both are represented exactly by two extra fields of `PhysicalUnit`:

* **Angles.** The factor may contain a power of $\pi$, $1\,u = f_u\,\pi^{k_u}\,\mathrm{SI}$ (`PiPower` $= k_u$). The degree is
  $1^\circ = \tfrac{1}{180}\pi\ \mathrm{rad}$, the arc minute $\tfrac{1}{10800}\pi$, the arc second $\tfrac{1}{648000}\pi$, the gon
  $\tfrac{1}{200}\pi$ and the turn (`rev`) $2\pi$ (symbols `°`/`deg`, `′`/`arcmin`, `″`/`arcsec`, `gon`, `rev`). Powers of $\pi$ add
  in products and quotients like exponents. Between units with the same $k$ the conversion factor
  $\frac{f_u}{f_v}\pi^{k_u - k_v}$ is rational and exact ($90^\circ = 5400' = 100\,\mathrm{gon}$); only a change of $k$ (degree to
  radian) needs $\pi$ and is computed to `Digits` digits, while `ConversionFactorExpression` returns it exactly as the
  expression $\pi/180$.
* **Affine scales.** A unit with an offset $o_u$ (`Offset`) maps a value $x$ to the SI value $(x + o_u)\,f_u$, and a conversion is
  $x_v = (x_u + o_u)\frac{f_u}{f_v} - o_v$. The degree Celsius has $o = 273.15$, $f = 1$; the degree Fahrenheit $o = 459.67$,
  $f = \tfrac59$ (symbols `°C`, `degC`, `℃`, `°F`, `degF`, `℉`), so $98.6\,^\circ\mathrm{F} = 310.15\,\mathrm{K} = 37\,^\circ\mathrm{C}$
  exactly. Inside a product, quotient or power the offset is dropped, because there the symbol denotes a temperature
  difference ($\mathrm{J/(kg\,{}^\circ C)} = \mathrm{J/(kg\,K)}$). Adding, multiplying or raising an absolute affine temperature
  is ambiguous and raises a `DimensionalAnalysisException`; convert to kelvin first or use `Temperature<T>` and
  `TemperatureInterval<T>`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsAnalysisExamples.cs#AnglesAndAffineScales)]

`PhysicalUnit.SI(dimensions)` returns the coherent SI unit of a dimension, using the special name where one exists
(`N`, `J`, `W`, `Pa`, `C`, `V`, `Ω`, `F`, `T`, `Hz`) and a product of base units otherwise (`kg·m/s`).

### Units as objects

The common units are static members of `PhysicalUnit` (`PhysicalUnit.Millimeter`, `KilometerPerHour`, `Kilohertz`,
`DegreeCelsius`, …), so no unit text is needed: a number times a unit is a `Quantity`, and `In` takes the unit object.
`VectorQuantity.Of` and `In` take the same objects. Vector components have no zero point and must be exact in SI, so
°C and °F (and degrees for `Of`) are refused. A `PhysicalVariable<TKind>` needs no unit at all: the kind determines it.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitObjectExamples.cs#UnitObjects)]

### Dynamic quantities and consistent arithmetic

A <xref:AxiomSharp.Units.Core.Quantity> is $q = \{q\}\,[q]$, an exact numerical value $\{q\}$ times a unit $[q]$.
Its SI value is $\{q\}\,f_{[q]}$. The operations follow the rules of dimensional analysis:

$$
q_1 \pm q_2 = \Bigl(\{q_1\} \pm \{q_2\}\frac{f_{[q_2]}}{f_{[q_1]}}\Bigr)[q_1] \quad\text{(only if } \dim q_1 = \dim q_2\text{)},
\qquad
q_1 q_2 = \{q_1\}\{q_2\}\,[q_1][q_2],
\qquad
\sqrt[n]{q} = \sqrt[n]{\{q\} f_{[q]}}\;\mathrm{SI}\bigl(\tfrac1n\dim q\bigr).
$$

A sum or a comparison of different dimensions raises a `DimensionalAnalysisException`; a root divides the exponents
exactly, so $\sqrt{\mathrm{m}}$ is $\mathrm{m^{1/2}}$. `ConvertTo` and `In` multiply by the exact factor $f_\text{from}/f_\text{to}$
and record the factors through `Steps`; `Quantity.Parse("72 km/h")` reads exact decimals (`9.81`, `1.5e3`) and
fractions (`1/3`). Equality `==` compares value and unit symbol; `IsEquivalentTo` compares the physical amount.

The symbol of a product, quotient or power is collected into $\prod_i u_i^{e_i}$ over the unit symbols $u_i$: equal symbols
add their exponents, so $\mathrm{m}\cdot\mathrm{m} = \mathrm{m^2}$, $(\mathrm{m/s})\cdot\mathrm{kg} = \mathrm{m\cdot kg/s}$ and
$(\mathrm{km/h})\cdot\mathrm{h} = \mathrm{km}$; the symbols keep the order of their first appearance and the result is written as
numerator over denominator (`1/s`, `m/(s·A)`). Different symbols of the same dimension are deliberately not merged: `N·m` stays
`N·m` (a torque need not be called an energy). `ToSI()` or `ConvertTo` give a canonical unit.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsAnalysisExamples.cs#DynamicQuantities)]

Typed and dynamic quantities convert into each other exactly: every typed quantity implements
`IQuantityConvertible`, whose `ToQuantity()` returns $\{q\}_\mathrm{SI}$ in the coherent SI unit, and the static
`FromQuantity(quantity)` (for example `Duration<Rational>.FromQuantity(new Quantity(1, "h"))`, 3600 s) checks the dimension and
converts the SI value to the number type: exact for `Rational`, and for `decimal` when the value terminates within 28 digits.
`QuantityNumbers.ToRational` and `FromRational` do the number conversion on their own.

### Buckingham π theorem

If a physical law relates $n$ quantities $q_1, \dots, q_n$, write the dimension of each as a column of exponents. The
*dimension matrix* $D \in \mathbb{Z}^{7\times n}$ has rank $r$. A product $\pi = q_1^{a_1}\cdots q_n^{a_n}$ is
dimensionless exactly when

$$
D\,a = 0, \qquad a = (a_1, \dots, a_n)^{\mathsf T},
$$

so the dimensionless products form the null space of $D$, of dimension $n - r$. The Buckingham π theorem states that
the law can be rewritten as a relation $F(\pi_1, \dots, \pi_{n-r}) = 0$ between $n - r$ independent groups.

`DimensionalAnalysis.BuckinghamPi` computes the null space exactly over $\mathbb{Q}$ by Gauss-Jordan elimination. The
pivot columns are the first linearly independent variables (the *repeating variables*); each remaining variable gets
exponent $1$ in its own group, the exponents of the repeating variables follow from $D a = 0$, and the vector is
scaled to coprime integers. List the repeating variables first. For the drag on a sphere (density $\rho$, speed $v$,
diameter $D$, force $F$, viscosity $\mu$, rank 3) this gives the drag coefficient and the reciprocal Reynolds number:

$$
\pi_1 = \frac{F}{\rho\,v^2 D^2}, \qquad \pi_2 = \frac{\mu}{\rho\,v\,D}.
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsAnalysisExamples.cs#BuckinghamPiDrag)]

Within `Steps.Capture` the dimension matrix, its rank and every group are recorded.

### Quantities and conversion

A quantity is created from a value and a unit, either with the constructor
(`new Length<double>(5, LengthUnit.Foot)`) or with a factory (`Length<double>.FromFeet(5)`; factories exist
for the most common units only, the constructor accepts every unit of the enum). The value is converted to the
base unit once, on construction. With the conversion factor $f_{\text{from}\to\text{base}}$ of the table below

$$
x_{\text{base}} = x_{\text{from}}\cdot f_{\text{from}\to\text{base}},
\qquad
x_{\text{to}} = x_{\text{from}}\cdot f_{\text{from}\to\text{to}},
\quad f_{\text{from}\to\text{to}} = \frac{f_{\text{from}\to\text{base}}}{f_{\text{to}\to\text{base}}} .
$$

The shortest form is a method named after the unit on a plain number (`QuantityShortForms`): `5.Feet()`, `2.5.Hours()`,
`230.Volts()`, `150.Kilometers() / 2.Hours()`. An `int`, `long`, `float` or `double` gives a `Quantity<double>` (so the results
mix), a `decimal` a `Quantity<decimal>`, a `Rational` or `BigInteger` an exact `Quantity<Rational>`: `1.Over(3).Meters()`. There is one method for each `FromX` factory, so the same units are covered.
The samples in this module use the short forms; the factory is shown once per sample.

Amounts and molar quantities have their own types (`AmountOfSubstance<T>`, `Concentration<T>`, `MolarMass<T>`,
`MolarEnergy<T>`, `MolarEntropy<T>`; `ChemistryShortForms`): `100.Millimoles()`, `0.1m.MolesPerLiter()`,
`18.GramsPerMole()`, `100.KilojoulesPerMole()`. A concentration times a volume is an amount, an amount divided by a
volume a concentration, a molar mass times an amount a mass. Note that `1/10` is an integer division in C#.

`ToUnit(unit)` returns the same physical quantity in another display unit, `As(unit)` returns just the
number, `AsBaseUnit()` the SI value, and the typed properties (`Meters`, `Feet`, ...) are shorthands for
`As(...)`. Equality and ordering compare SI values, so `1 km == 1000 m`. Every typed quantity is `IFormattable`:
`ToString(format, provider)` and interpolation holes such as `{q:F2}` format the value in its current unit with the standard
numeric format and culture, followed by the unit abbreviation; for `Rational` the format `"G"` keeps the exact
fraction and formats with a precision (`F2`, `N0`, `E3`) or a custom pattern show its decimal value. Unit abbreviations are fixed English/ASCII-Greek strings; the culture only
affects the number.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#LengthConversion)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#ComparisonAcrossUnits)]

### Conversion steps

`ToUnit` reports its factor chain through `Steps` (see [evaluation](../articles/evaluation.md)): the factor of the source unit to the
SI base unit, the value in the base unit, and the division by the factor of the target unit. Temperature conversions report the two
affine steps through kelvin. Without `Steps.Capture` the reporting costs nothing.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#ConversionSteps)]

### Temperature: affine conversions

Temperature scales differ by an offset as well as by a factor, so the multiplicative rule above does not apply.
Every scale is converted through kelvin:

$$
T_{\mathrm{K}} = T_{\mathrm{C}} + 273.15, \qquad
T_{\mathrm{K}} = \left(T_{\mathrm{F}} - 32\right)\cdot\frac{5}{9} + 273.15, \qquad
T_{\mathrm{K}} = \frac{5}{9}\,T_{\mathrm{R}}
$$

so that $T_{\mathrm{F}} = \frac{9}{5}\,T_{\mathrm{C}} + 32$. The historical Delisle, Newton,
Reaumur and Romer scales are supported as well (formulas in the table below).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#TemperatureConversion)]

A temperature *difference* has no offset: $\Delta T_\mathrm{K} = \Delta T_{^\circ\mathrm{C}} = \tfrac59\,\Delta T_{^\circ\mathrm{F}}$.
`TemperatureInterval<T>` models it; `t2.DifferenceFrom(t1)` returns $t_2 - t_1$ and `t + interval` / `t - interval` shift a
temperature while keeping its scale.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsAnalysisExamples.cs#TemperatureDifferences)]

Arithmetic between two `Temperature<T>` values works on the **absolute** temperatures (in kelvin) and returns kelvin:
$T_1 + T_2$, $T_1 - T_2$, $cT$, $T/c$ and the ratio $T_1/T_2$. This is the right semantics for means
$\bar T = \tfrac12(T_1 + T_2)$, sums of absolute temperatures and ratios such as $T_c/T_h$, but $20\,^\circ\mathrm{C} + 10\,^\circ\mathrm{C}$ is
$293.15\,\mathrm{K} + 283.15\,\mathrm{K} = 576.3\,\mathrm{K}$, not $30\,^\circ\mathrm{C}$: shifting a temperature needs an interval. There
is no separate type for "a reading on a scale" whose sum would be rejected at compile time; the distinction is made by
`Temperature<T>` (absolute) versus `TemperatureInterval<T>` (difference).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsTemperatureExamples.cs#AbsoluteTemperatureArithmetic)]

### Arithmetic between quantities

Quantities of the same type support `+`, `-`, unary `-`, multiplication/division by a scalar, comparison, and
division by another quantity of the same type (a dimensionless `TNumber`). The following products and quotients
of *different* types are defined as operators and return the physically correct type:

| Expression | Result | Law |
|---|---|---|
| `Length / Duration` | `Speed` | $v = s/t$ |
| `Length / Speed` | `Duration` | $t = s/v$ |
| `Length * Length` | `Area` | $A = a\,b$ |
| `Area * Length`, `Length * Area` | `Volume` | $V = A\,h$ |
| `Volume / Length`, `Volume / Area` | `Area`, `Length` | $A = V/h,\ h = V/A$ |
| `Speed * Duration`, `Duration * Speed` | `Length` | $s = v\,t$ |
| `Speed / Duration`, `Speed / Acceleration` | `Acceleration`, `Duration` | $a = \Delta v/t$ |
| `Mass * Acceleration` | `Force` | $F = m\,a$ |
| `Force / Mass`, `Force / Acceleration` | `Acceleration`, `Mass` | $a = F/m$ |
| `Force * Length`, `Length * Force` | `Energy` | $W = F\,s$ |
| `Energy / Length`, `Energy / Force` | `Force`, `Length` | $F = W/s$ |
| `Force / Area` | `Pressure` | $p = F/A$ |
| `Pressure * Area` | `Force` | $F = p\,A$ |
| `Pressure * Volume`, `Volume * Pressure` | `Energy` | $W = p\,V$ |
| `Power * Duration` | `Energy` | $E = P\,t$ |
| `Energy / Power` | `Duration` | $t = E/P$ |
| `ElectricPotential * ElectricCurrent` | `Power` | $P = U\,I$ |
| `Power / ElectricPotential`, `Power / ElectricCurrent` | `ElectricCurrent`, `ElectricPotential` | $I = P/U,\ U = P/I$ |
| `ElectricCurrent * ElectricResistance` | `ElectricPotential` | $U = R\,I$ (Ohm) |
| `ElectricPotential / ElectricResistance` | `ElectricCurrent` | $I = U/R$ |
| `ElectricPotential / ElectricCurrent` | `ElectricResistance` | $R = U/I$ |
| `ElectricCurrent * Duration` | `ElectricCharge` | $Q = I\,t$ |
| `ElectricCharge / Duration`, `ElectricCharge / ElectricCurrent` | `ElectricCurrent`, `Duration` | $I = Q/t$ |
| `VolumetricFlowRate * Duration` | `Volume` | $V = \dot V\,t$ |
| `Volume / Duration` | `VolumetricFlowRate` | $\dot V = V/t$ |
| `Volume / VolumetricFlowRate` | `Duration` | $t = V/\dot V$ |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#QuantityArithmetic)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#ElectricalCircuit)]

### Converting collections: `QuantityConverter`

<xref:AxiomSharp.Units.Core.QuantityConverter> works on sequences of quantities of one type:
`ConvertAll`, `ToBaseUnits`, `NormalizeUnits` (most frequent unit wins), `AreUnitsConsistent`,
`CreateConversionTable`, `FindBestUnit` (heuristic: prefer a unit that gives a value between $0.1$ and $1000$)
and `ConvertNumericType` (changes `TNumber` through a factory; exact between `Rational`, `BigInteger`, `decimal` and the
integer types, through `double` otherwise). Because C# cannot infer the unit and number
type from the quantity alone, they are passed as explicit type arguments.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#ConversionTable)]

### Unit systems: `UnitSystemConverter`

`ImperialToSI` and `SIToImperial` convert lengths, masses, temperatures (and pressures to Pa) to the customary
target unit of the other system. `Engineering.Mechanical`, `Electrical` and `FluidThermal` list preferred display
units, `ConvertToEngineering` converts to the coherent SI unit and `ToBestDisplayUnit` selects a unit from the
magnitude (supported for length, mass, current, voltage and power).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#UnitSystems)]

### Batch conversion and performance helpers

For large arrays of `double` values `PerformanceOptimization.ConvertBatch` multiplies each element with the
cached factor $f_{\text{from}\to\text{to}}$:

$$
y_i = x_i\cdot f_{\text{from}\to\text{to}}, \qquad i = 0,\dots,n-1 .
$$

The loop is `System.Numerics.Tensors.TensorPrimitives.Multiply`, which picks the widest SIMD instruction set
available (AVX-512/AVX2/NEON) and may be called in place (`source == destination`). Spans of different length
throw `ArgumentException`. The factor is derived from the typed quantity (`new Length<double>(1, from).As(to)`), so it
is identical to `ToUnit` and exists for every multiplicative unit enum; temperature scales are affine and throw
`NotSupportedException`. Related helpers:
`GetConversionFactor`, `ConvertFast`, `ConvertLengthFast`/`ConvertMassFast`/`ConvertDurationFast`,
`ConvertLengthsBatch`/`ConvertMassesBatch`, a pooled-array API (`RentTemporaryArray`/`ReturnTemporaryArray`),
the allocation-free struct `FastLength` and `OperatorCaching` (cached typed arithmetic and span-based batch
operators for arrays of quantities).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#BatchConversion)]

### Exact arithmetic with `Rational`

Because the quantity types are generic, `Length<Rational>` computes with fractions instead of floating
point numbers:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#ExactRationalQuantities)]

### Generic quantities `Quantity<T>`

`Quantity<T>` pairs a value of any number type (`double`, `Rational`, `decimal`, `Real`, ...) or a symbolic
`Expression` with a `PhysicalUnit` that is checked at run time. It implements the BCL operator interfaces (`IAdditionOperators`, `IMultiplyOperators`,
`IDivisionOperators`, `IAdditiveIdentity`, ...), so generic algorithms written for numbers also run on quantities.
`default` is a zero without a unit that adds to any dimension, so sums can start from `AdditiveIdentity`. Sums are in the
unit of the left operand, products and quotients multiply the units, and `To(unit)` converts; mismatched dimensions throw
`DimensionalAnalysisException`. `ToQuantity()` and `Quantity<T>.From(quantity)` bridge to the exact `Quantity`; `Quantity<T>.From(length)` and
`As<Length<double>>()` bridge to the typed quantities (through the coherent SI unit). A number converts implicitly to a
dimensionless quantity, and `(double)q` (or `q.Retract()`, `q.TryRetract(out v)`) returns the value of a dimensionless quantity (in the unit 1) or throws.
Comparisons need a comparable `T`, so `Quantity<Expression>` supports arithmetic and conversion but not `<`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#GenericQuantity)]

### Units in equations

Variables and values with units work in the common solver: `Solver.Solve(v * t - s, t, v.Is(72.KilometersPerHour()), s.Is(36.Kilometers()))`
gives $t = 1800\ \mathrm{s}$, and equations whose units do not fit together are an error. `scope.Variable(out var t, PhysicalUnit.Parse("min"), Domain.Integers)`
declares a whole number of minutes. Next to a temperature in °C or °F a bare number, including $0$, is an error: state the unit
(see [Solving with units](../articles/solving.md#solving-with-units)). Derivatives, integrals and differential equations take units as well. See [Solving with units](../articles/solving.md#solving-with-units).

## Supported quantities and units

All values are stored in the base unit of the first row. The column *Value in base unit* is the factor
$f_{\text{unit}\to\text{base}}$. The typed quantities share one unit kernel with `PhysicalUnit` and `Quantity<T>`:
every enum member maps to its catalog unit (`LengthUnit.Mile.ToPhysicalUnit()` is `mi`), and the conversion uses that
unit's exact factor, so typed and run-time conversions cannot drift apart. `Unit` enum members that have no
`From...` factory are still usable via the constructor and `As(...)`.

#### Length (`Length<TNumber>`, `LengthUnit`)

Dimension $\mathrm{L}$, base unit m.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Meter` | m | base unit |
| `Kilometer` | km | $10^{3}$ m |
| `Centimeter` | cm | $10^{-2}$ m |
| `Millimeter` | mm | $10^{-3}$ m |
| `Foot` | ft | 0.3048 m |
| `Inch` | in | 0.0254 m |
| `Yard` | yd | 0.9144 m |
| `Mile` | mi | 1609.344 m |
| `NauticalMile` | nmi | 1852 m |

#### Mass (`Mass<TNumber>`, `MassUnit`)

Dimension $\mathrm{M}$, base unit kg.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Kilogram` | kg | base unit |
| `Gram` | g | $10^{-3}$ kg |
| `Milligram` | mg | $10^{-6}$ kg |
| `Tonne` | t | $10^{3}$ kg |
| `Pound` | lb | 0.45359237 kg |
| `Ounce` | oz | $\frac{1}{16}$ lb = 0.028349523125 kg |
| `Stone` | st | 6.35029318 kg |
| `Slug` | slug | $\mathrm{lbf\,s^2/ft}$ = 14.5939029372... kg (exact fraction) |

#### Duration (`Duration<TNumber>`, `DurationUnit`)

Dimension $\mathrm{T}$, base unit s.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Second` | s | base unit |
| `Millisecond` | ms | $10^{-3}$ s |
| `Microsecond` | μs | $10^{-6}$ s |
| `Nanosecond` | ns | $10^{-9}$ s |
| `Minute` | min | 60 s |
| `Hour` | h | 3600 s |
| `Day` | d | 86400 s |
| `Week` | w | 604800 s |

#### Electric Current (`ElectricCurrent<TNumber>`, `ElectricCurrentUnit`)

Dimension $\mathrm{I}$, base unit A.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Ampere` | A | base unit |
| `Milliampere` | mA | $10^{-3}$ A |
| `Microampere` | μA | $10^{-6}$ A |
| `Kiloampere` | kA | $10^{3}$ A |
| `Nanoampere` | nA | $10^{-9}$ A |
| `Picoampere` | pA | $10^{-12}$ A |

#### Temperature (`Temperature<TNumber>`, `TemperatureUnit`)

Dimension $\mathrm{\Theta}$, base unit K.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Kelvin` | K | SI base unit (K) |
| `Celsius` | °C | $T_{\mathrm{K}} = T_{\mathrm{C}} + 273.15$ |
| `Fahrenheit` | °F | $T_{\mathrm{K}} = (T_{\mathrm{F}} - 32)\cdot\frac{5}{9} + 273.15$ |
| `Rankine` | °R | $T_{\mathrm{K}} = \frac{5}{9}\,T_{\mathrm{R}}$ |
| `Delisle` | °De | $T_{\mathrm{K}} = 373.15 - \frac{2}{3}\,T_{\mathrm{De}}$ |
| `Newton` | °N | $T_{\mathrm{K}} = \frac{100}{33}\,T_{\mathrm{N}} + 273.15$ |
| `Reaumur` | °Ré | $T_{\mathrm{K}} = \frac{5}{4}\,T_{\mathrm{Re}} + 273.15$ |
| `Romer` | °Rø | $T_{\mathrm{K}} = (T_{\mathrm{Ro}} - 7.5)\cdot\frac{40}{21} + 273.15$ |

#### Area (`Area<TNumber>`, `AreaUnit`)

Dimension $\mathrm{L^2}$, base unit m².

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `SquareMeter` | m² | base unit |
| `SquareKilometer` | km² | $10^{6}$ m² |
| `SquareCentimeter` | cm² | $10^{-4}$ m² |
| `SquareMillimeter` | mm² | $10^{-6}$ m² |
| `SquareFoot` | ft² | $0.3048^2 = 0.09290304$ m² |
| `SquareInch` | in² | 0.00064516 m² |
| `Hectare` | ha | $10^{4}$ m² |
| `Acre` | ac | 4046.8564224 m² (43560 ft²) |

#### Volume (`Volume<TNumber>`, `VolumeUnit`)

Dimension $\mathrm{L^3}$, base unit m³.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `CubicMeter` | m³ | base unit |
| `CubicDecimeter` | dm³ | $10^{-3}$ m³ |
| `CubicCentimeter` | cm³ | $10^{-6}$ m³ |
| `CubicMillimeter` | mm³ | $10^{-9}$ m³ |
| `Liter` | L | $10^{-3}$ m³ |
| `Milliliter` | mL | $10^{-6}$ m³ |
| `CubicInch` | in³ | 0.000016387064 m³ |
| `CubicFoot` | ft³ | 0.028316846592 m³ |
| `Gallon` | gal | 0.003785411784 m³ |
| `Quart` | qt | 0.000946352946 m³ |
| `Pint` | pt | 0.000473176473 m³ |

#### Speed (`Speed<TNumber>`, `SpeedUnit`)

Dimension $\mathrm{L\,T^{-1}}$, base unit m/s.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `MeterPerSecond` | m/s | base unit |
| `KilometerPerHour` | km/h | $\frac{5}{18}$ m/s |
| `MilePerHour` | mph | 0.44704 m/s |
| `FootPerSecond` | ft/s | 0.3048 m/s |
| `CentimeterPerSecond` | cm/s | $10^{-2}$ m/s |
| `Knot` | kn | $\frac{1852}{3600} = \frac{463}{900}$ m/s |

#### Acceleration (`Acceleration<TNumber>`, `AccelerationUnit`)

Dimension $\mathrm{L\,T^{-2}}$, base unit m/s².

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `MeterPerSecondSquared` | m/s² | base unit |
| `FootPerSecondSquared` | ft/s² | 0.3048 m/s² |
| `StandardGravity` | g | 9.80665 m/s² |

#### Force (`Force<TNumber>`, `ForceUnit`)

Dimension $\mathrm{M\,L\,T^{-2}}$, base unit N.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Newton` | N | base unit |
| `Kilonewton` | kN | $10^{3}$ N |
| `Dyne` | dyn | $10^{-5}$ N |
| `KilogramForce` | kgf | 9.80665 N |
| `PoundForce` | lbf | 4.4482216152605 N ($\mathrm{lb}\cdot g_n$) |
| `Poundal` | pdl | 0.138254954376 N ($\mathrm{lb\,ft/s^2}$) |
| `TonneForce` | tf | 9806.65 N |

#### Pressure (`Pressure<TNumber>`, `PressureUnit`)

Dimension $\mathrm{M\,L^{-1}\,T^{-2}}$, base unit Pa.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Pascal` | Pa | base unit |
| `Kilopascal` | kPa | $10^{3}$ Pa |
| `Megapascal` | MPa | $10^{6}$ Pa |
| `Bar` | bar | $10^{5}$ Pa |
| `Millibar` | mbar | $10^{2}$ Pa |
| `Atmosphere` | atm | 101325 Pa |
| `TorrMillimeterHg` | Torr | $\frac{101325}{760}$ Pa = 133.3223684... Pa |
| `PoundsPerSquareInch` | psi | 6894.757293168... Pa ($\mathrm{lbf/in^2}$, exact fraction) |

#### Energy (`Energy<TNumber>`, `EnergyUnit`)

Dimension $\mathrm{M\,L^{2}\,T^{-2}}$, base unit J.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Joule` | J | base unit |
| `Kilojoule` | kJ | $10^{3}$ J |
| `Megajoule` | MJ | $10^{6}$ J |
| `Calorie` | cal | 4.184 J |
| `Kilocalorie` | kcal | 4184 J |
| `WattHour` | Wh | 3600 J |
| `KilowattHour` | kWh | 3600000 J |
| `ElectronVolt` | eV | $1.602176634\times10^{-19}$ J |
| `BritishThermalUnit` | BTU | 1055.05585262 J (international table Btu) |
| `Erg` | erg | $10^{-7}$ J |

#### Power (`Power<TNumber>`, `PowerUnit`)

Dimension $\mathrm{M\,L^{2}\,T^{-3}}$, base unit W.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Watt` | W | base unit |
| `Milliwatt` | mW | $10^{-3}$ W |
| `Kilowatt` | kW | $10^{3}$ W |
| `Megawatt` | MW | $10^{6}$ W |
| `Gigawatt` | GW | $10^{9}$ W |
| `Microwatt` | μW | $10^{-6}$ W |
| `Horsepower` | hp | 745.69987158227022 W (550 ft lbf/s, exact) |

#### Electric Charge (`ElectricCharge<TNumber>`, `ElectricChargeUnit`)

Dimension $\mathrm{I\,T}$, base unit C.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Coulomb` | C | base unit |
| `Millicoulomb` | mC | $10^{-3}$ C |
| `Microcoulomb` | μC | $10^{-6}$ C |
| `Nanocoulomb` | nC | $10^{-9}$ C |
| `AmpereHour` | Ah | 3600 C |
| `MilliampereHour` | mAh | 3.6 C |
| `ElectronCharge` | e | $1.602176634\times10^{-19}$ C |

#### Electric Potential (`ElectricPotential<TNumber>`, `ElectricPotentialUnit`)

Dimension $\mathrm{M\,L^{2}\,T^{-3}\,I^{-1}}$, base unit V.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Volt` | V | base unit |
| `Millivolt` | mV | $10^{-3}$ V |
| `Kilovolt` | kV | $10^{3}$ V |
| `Microvolt` | μV | $10^{-6}$ V |
| `Megavolt` | MV | $10^{6}$ V |
| `Gigavolt` | GV | $10^{9}$ V |

#### Electric Resistance (`ElectricResistance<TNumber>`, `ElectricResistanceUnit`)

Dimension $\mathrm{M\,L^{2}\,T^{-3}\,I^{-2}}$, base unit Ω.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `Ohm` | Ω | base unit |
| `Milliohm` | mΩ | $10^{-3}$ Ω |
| `Kiloohm` | kΩ | $10^{3}$ Ω |
| `Megaohm` | MΩ | $10^{6}$ Ω |
| `Microohm` | μΩ | $10^{-6}$ Ω |
| `Gigaohm` | GΩ | $10^{9}$ Ω |

#### Volumetric Flow Rate (`VolumetricFlowRate<TNumber>`, `VolumetricFlowRateUnit`)

Dimension $\mathrm{L^{3}\,T^{-1}}$, base unit m³/s.

| Enum member | Symbol | Value in base unit |
|---|---|---|
| `CubicMeterPerSecond` | m³/s | base unit |
| `CubicMeterPerMinute` | m³/min | $\frac{1}{60}$ m³/s |
| `CubicMeterPerHour` | m³/h | $\frac{1}{3600}$ m³/s |
| `LiterPerSecond` | L/s | $10^{-3}$ m³/s |
| `LiterPerMinute` | L/min | $10^{-3}/60$ m³/s |
| `LiterPerHour` | L/h | $10^{-3}/3600$ m³/s |
| `CubicFootPerSecond` | ft³/s | 0.028316846592 m³/s |
| `CubicFootPerMinute` | CFM | 0.028316846592/60 m³/s |
| `GallonPerMinute` | GPM | 0.003785411784/60 m³/s |
| `GallonPerHour` | GPH | 0.003785411784/3600 m³/s |


### Factories and properties

| Type | `From...` factories | Typed properties |
|---|---|---|
| `Length` | Meters, Kilometers, Centimeters, Millimeters, Feet, Inches, Miles, AstronomicalUnits, LightYears | Meters, Kilometers, Centimeters, Millimeters, Feet, Inches, Miles, AstronomicalUnits, LightYears |
| `Mass` | Kilograms, Grams, Pounds, Tonnes | Kilograms, Grams, Pounds, Tonnes |
| `Duration` | Seconds, Milliseconds, Minutes, Hours, Days, JulianYears | Seconds, Milliseconds, Minutes, Hours, Days, JulianYears |
| `ElectricCurrent` | Amperes, Milliamperes, Microamperes | Amperes, Milliamperes, Microamperes |
| `Temperature` | Kelvin, Celsius, Fahrenheit, Rankine | Kelvin, Celsius, Fahrenheit, Rankine |
| `Area` | SquareMeters, SquareFeet, Hectares | SquareMeters, SquareFeet, Hectares |
| `Volume` | CubicMeters, Liters, Milliliters, CubicCentimeters | CubicMeters, Liters, Milliliters, CubicCentimeters |
| `Speed` | MetersPerSecond, KilometersPerHour, MilesPerHour | MetersPerSecond, KilometersPerHour, MilesPerHour, FootPerSecond, CentimetersPerSecond, Knots |
| `Acceleration` | MetersPerSecondSquared, StandardGravity | MetersPerSecondSquared, StandardGravity |
| `Force` | Newtons, Kilonewtons, PoundsForce | Newtons, Kilonewtons |
| `Pressure` | Pascals, Kilopascals, Bars, Atmospheres | Pascals, Kilopascals, Bars |
| `Energy` | Joules, Kilojoules, KilowattHours | Joules, Kilojoules, KilowattHours |
| `Power` | Watts, Kilowatts, Horsepower | Watts, Kilowatts, Horsepower |
| `ElectricCharge` | Coulombs, AmpereHours, MilliampereHours | Coulombs, MilliampereHours |
| `ElectricPotential` | Volts, Millivolts, Kilovolts | Volts, Millivolts, Kilovolts |
| `ElectricResistance` | Ohms, Kiloohms, Megaohms | Ohms, Kiloohms, Megaohms |
| `VolumetricFlowRate` | CubicMetersPerSecond, LitersPerMinute, GallonsPerMinute | CubicMetersPerSecond, LitersPerMinute |

(The properties listed are those the code defines; any other unit is reachable with `As(Unit.X)`.)

`Capacitance` (farads), `Inductance` (henries), `Frequency` (hertz), `AngularFrequency` (radians per second) and `Angle`
have the same form. A `Frequency` converts to an angular frequency with the exact factor $2\pi$, and an `Angle` in degrees
stays exact: `45.Degrees()` is $\pi/4$.

Frequencies have the short forms `Hertz()`, `Kilohertz()`, `Megahertz()`, `Gigahertz()`, `Terahertz()` and `Millihertz()`.

Small scales also have short forms on numbers: `Microseconds()`, `Nanoseconds()` and `Picoseconds()` give a
`Duration`; `Farads()` to `Picofarads()` give a `Capacitance`, `Henries()` to `Nanohenries()` an `Inductance`.

### Astronomical units

The catalogue has the units that are fixed by definition: the astronomical unit `au` (149597870700 m), the Julian year `yr`
(365.25 days), the light year `ly` (the way of light in one Julian year) and the parsec `pc` ($648000/\pi$ astronomical
units). `au` and `yr`, `ly` have the short forms `AstronomicalUnits()`, `JulianYears()` and `LightYears()`; `Parsecs()` gives a
`Quantity`, because a factor with $\pi$ is not a value of `LengthUnit`. The power of $\pi$ of the parsec is not mistaken for an
angle: `km/s/Mpc` is a frequency, not an angular velocity, and `au/pc` is a number, not an angle.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#AstronomicalUnits)]

## Exact quantities from whole numbers, and the units of a dimension

The short forms on `int` and `double` give quantities in `double`. `.Exact` makes a whole or decimal number an exact
`Rational` first. `PhysicalUnit.Known` lists the units of a dimension and marks those whose factor to SI contains $\pi$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/KnownUnitExamples.cs#ExactFromIntegers)]

## Parameters in SI

A method parameter of type `Si<TKind>` takes a typed quantity, an untyped `Quantity` of the right dimension, or a plain
number or expression that means the coherent SI unit. Where the dimension does not identify the quantity, the unit has to:
torque is not an energy, `Hz` is not an angular frequency, a scale temperature in °C is not a temperature difference.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#SiValues)]

## Exact vs. approximate

* **`double`** (the usual choice): every factor is a `double` literal; a single conversion has a relative error
  of a few $10^{-16}$, and chains of conversions accumulate it. Factors that are *defined exactly* in SI or
  by international agreement are stored with all their digits: $1\,\mathrm{in} = 0.0254\,\mathrm{m}$,
  $1\,\mathrm{ft} = 0.3048\,\mathrm{m}$, $1\,\mathrm{yd} = 0.9144\,\mathrm{m}$,
  $1\,\mathrm{mi} = 1609.344\,\mathrm{m}$, $1\,\mathrm{nmi} = 1852\,\mathrm{m}$,
  $1\,\mathrm{lb} = 0.45359237\,\mathrm{kg}$, $1\,\mathrm{atm} = 101325\,\mathrm{Pa}$,
  $1\,\mathrm{bar} = 10^5\,\mathrm{Pa}$, $1\,\mathrm{cal} = 4.184\,\mathrm{J}$ (thermochemical),
  $g_n = 9.80665\,\mathrm{m\,s^{-2}}$, the elementary charge and the volume units (US gallon, quart, pint,
  cubic inch/foot). $1\,\mathrm{hp} = 745.69987158227022\,\mathrm{W}$ is the mechanical horsepower
  ($550\,\mathrm{ft\,lbf/s}$), i.e. $\approx 745.7\,\mathrm{W}$.
  Every factor is stored as a fraction $n/d$ (see `Exact.Of`), so `double` gets the correctly rounded quotient, `decimal` and
  `Rational` the exact value; the elementary charge (`ElectronCharge`, `ElectronVolt`) is $\frac{1602176634}{10^{28}}$.
* **`decimal`** divides the two integers of the fraction, so its factors are exact up to the 28 digits of `decimal`.
* **`Rational`** is exact in `+`, `-`, `*`, `/` and comparison, with no overflow. The unit factors are exact fractions
  ($1\,\mathrm{in} = \frac{127}{5000}$ m, $1\,\mathrm{lb} = \frac{45359237}{10^{8}}$ kg, $1\,\mathrm{ns} = 10^{-9}$ s), so
  conversions have no rounding error. `QuantityConverter` turns a `double` into a `Rational` by
  `Rational.FromShortestDecimal`, the decimal that round-trips ($0.1 \mapsto \frac1{10}$, $10^{-9}\mapsto\frac1{10^9}$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/UnitsExamples.cs#ExactLongFactors)]

* Temperature conversions divide by 9 and 5 and are therefore exact only with `Rational`/`decimal`-like types;
  with `double`, $100\,^\circ\mathrm{C} \to 212\,^\circ\mathrm{F}$ holds to about $10^{-13}$.

## Limitations and known issues

- `UnitSolver` values are accurate relative to their size. A value below $10^{-1000}$ in SI units that is not told apart from 0
  with more than 2000 digits counts as 0; so an identity that the library does not recognize still gives $0$. Conversions between units that change the power of $\pi$ are
  still rounded to a fixed number of digits.
- A `Quantity` marked `IsApproximate` prints decimals after `≈`. The mark survives unit conversion, sums, products and
  powers, into a typed quantity (`Si<TKind>`) and into a formula solved with it; formulas that read `Value` and build a new
  quantity do not carry it.
The conversion factors are exact (see above), dimension exponents are exact rationals, and angle units and affine
temperature scales are part of the catalogue. Design facts: a unit factor other than a power of $\pi$
must be rational (so $\mathrm{km}^{1/2}$ is rejected as a unit, while `Quantity.Root` handles it in SI units), and only
conversions that change the power of $\pi$ are rounded to `Digits` digits.
Not every catalogue unit has a static member on `PhysicalUnit` (prefixed and compound forms are unbounded); combine
members with `*`, `/` and `Pow`.

The parsec (and any unit built from it) has no typed `Length<T>` form and converts through `Quantity`; a conversion that changes
the power of $\pi$ is rounded as described above. There is no `TimeSpan`-like calendar: `yr` is always the Julian year. The
astronomical unit does not fit into `int`, so an `int`-typed length in `au` or `ly` converts only with a wider number type.

`Quantity<T>` converts to and from `Rational` for the built-in number types (`double`, `float`, `decimal`, `Half`, the integer
types, `Int128`, `UInt128`, `BigInteger`, `Rational`, `Rational<int|long|BigInteger>`, `Real`). Other `INumber<T>` implementations
convert integer values only (through reflection, so not under NativeAOT) and throw `NotSupportedException` otherwise.

## See also

* <xref:AxiomSharp.Units.Core.Dimensions>, <xref:AxiomSharp.Units.Core.DimensionalAnalysis>,
  <xref:AxiomSharp.Units.Core.PhysicalUnit>, <xref:AxiomSharp.Units.Core.Quantity>, <xref:AxiomSharp.Units.Core.PiGroup>,
  <xref:AxiomSharp.Units.Quantities.TemperatureInterval`1>,
  <xref:AxiomSharp.Units.Core.QuantityConverter>, <xref:AxiomSharp.Units.Core.UnitSystemConverter>,
  <xref:AxiomSharp.Units.Core.PerformanceOptimization>,
  <xref:AxiomSharp.Units.Core.OperatorCaching>, <xref:AxiomSharp.Units.Core.FastLength>
* <xref:AxiomSharp.Units.Quantities.Length`1>, <xref:AxiomSharp.Units.Quantities.Temperature`1>,
  <xref:AxiomSharp.Units.Quantities.Force`1>, <xref:AxiomSharp.Units.Quantities.Energy`1>
* Related modules: [Physics](physics.md) (formulas that use these quantities), [Core](core.md) (exact `Rational`).
