# Circuits

`AxiomSharp.Circuits` analyses linear electrical circuits exactly: element values are numbers or letters, and the results
are rational functions, not samples of them. Gate networks with delays are
simulated and checked for hazards with exact times. It depends on Core, AlgebraicStructures, LinearAlgebra, Control,
Calculus and Logic.

```csharp
using AxiomSharp.Circuits;
```

## Circuits and elements

A `Circuit` is an immutable list of elements with unique names. It is wired from objects: nodes declared by
`Circuit.Nodes`, parts made by `Part.Resistor`, `Part.VoltageSource` and so on, chained with `&`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Numbers)]

| Element | Equation |
|---|---|
| `Resistor`, `Capacitor`, `Inductor` | $v = Ri$, $I = sCV$, $V = sLI$ |
| `VoltageSource`, `CurrentSource` | $v = U$, $i = J$ |
| `VoltageControlledVoltageSource` | $v = \mu (v_{c+} - v_{c-})$ |
| `VoltageControlledCurrentSource` | $i = g (v_{c+} - v_{c-})$ |
| `CurrentControlledVoltageSource` | $v = r i_c$, where $i_c$ is the current of another element |
| `CurrentControlledCurrentSource` | $i = \beta i_c$ |
| `IdealOpAmp` | $v_+ = v_-$, no input current |

**Sign convention.** The voltage of an element is $v(\text{first}) - v(\text{second})$, and its current flows from the
first terminal through the element to the second (passive sign convention). This holds for sources too: a voltage source
that delivers power has a negative current and a negative power. A current source drives $J$ from its first terminal
through itself into its second. The current of an op-amp flows from its output into the amplifier to ground.

Values are rational functions of letters with rational coefficients. The letter `s` is reserved.

### Wiring rules

* **Names.** `var r1 = Part.Resistor(1000);` names the part `r1` (a source generator reads the variable name; a given
  `name:` wins). A part that is not assigned to a variable, or a project without the generator, is numbered `R1`, `R2`,
  ... in the order of placement. Using one part twice in a circuit, or two parts of one name, is an error.
* **Chains.** Series is `&` ("and"), parallel is `|` ("or"), as in switching algebra:
  `vin & r1 & vout & (r2 | c) & Ground`. `*` means the same as `&`. `chain &= link` assigns a longer chain to the
  variable.
* **Direction.** In `x & part & y` the terminal `A` is at `x` and `B` at `y`. `A` is the plus pole of a voltage source, so
  `vin & u & Ground` puts $+U$ on `vin` and `Ground & u & vin` puts $-U$ on it. A current source drives its current from
  `A` through itself to `B`; initial values count in the same direction.
* **Pins.** A pin in a chain is a junction: in `a & op.Plus & c` both neighbours meet at the pin. Parts with more than two
  terminals (`IdealOpAmp`, the windings of `IdealTransformer`, blocks with several ports) are wired by their pins or
  windings. A pin connected nowhere is an error when the circuit is solved, so it can still be connected by `+=`.
* **Parallel parts.** `r | c` is one link. `|` binds weaker than `&` and `*`, so a group inside a chain needs brackets:
  `a & (r | c) & Ground`. Without them the line does not compile.
* **Joined nets.** Chains that meet at a node or pin share the net. The net is ground if it contains ground, else it has
  the first named node in it, else a name made from a pin, such as `r1_b`. Two named nodes may be joined; both names work.
* **Elements by object.** Every query takes a part or a pin where it takes an element name or a node: `Voltage(r1)` is the
  voltage across `r1`, from `A` to `B`. A controlled source takes the controlling part: its voltage, or its current.
  `Part.Coupling(l1, l2, m)` is listed as an entry of its own.
* **Blocks.** `Part.Block(definition, a, b)` uses a circuit as a part. Its elements get the names `block_element`, its
  ground is the outer ground, `block.A`, `block.B`, `block[node]` and `block[op.Plus]` are points of it. `block[r1]` is
  the part `r1` of the definition as placed in this block, for queries (`Voltage(block[r1])`) and its pins; blocks nest, as
  in `outer[inner][r1]`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Blocks)]

**Method form.** `Plug` chains its arguments in series after a node, pin, part, parallel group or chain; parallel
parts need no brackets there.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Plug)]

**Names from a file or a netlist.** Where the names are data, the elements are written one by one with their nodes as
strings, `"0"` or `"gnd"` being ground. Every query takes these names, and `+=` extends a circuit with either form.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Strings)]

## DC operating point

`SolveDc` solves a system of its own with capacitors open and inductors shorted. It gives `Voltage`, `Current` and
`Power`; the powers of all elements, controlled sources and op-amp outputs included, add up to exactly zero.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#OperatingPoint)]

The operating point is the state the circuit settles in only if all natural modes are stable.

## Transistors and their operating point

`Part.NMosfet`, `Part.PMosfet`, `Part.Npn` and `Part.Pnp` are parts in the same wiring as the resistors, with pins `Gate`,
`Drain`, `Source` or `Base`, `Collector`, `Emitter`. `OperatingPoint` replaces the transistor by sources, solves every region
and keeps the one whose conditions hold; `Check` tests an assumed region and gives the reason. The square law
$I_D = \frac k2 (V_{GS} - V_t)^2$ (saturation) and $I_D = k((V_{GS} - V_t)V_{DS} - V_{DS}^2/2)$ (triode) is solved exactly:
the current is rational or contains one square root. `Transconductance`, `OutputResistance`, `SmallSignal`, `Gain` (a
transfer function) and `DcGain` (an expression, also with a root) describe small deviations. All parameters are given by the
caller; the library contains no data of real parts.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransistorExamples.cs#Mosfet)]

The bipolar transistor uses a constant base-emitter voltage, a current gain $\beta$ and a saturation voltage;
$g_m = |I_C| e/(kT)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/TransistorExamples.cs#Bipolar)]

## The s-domain

`SolveLaplace` reads the value of an independent source as its Laplace transform and includes the initial values of
capacitors and inductors; a value cannot contain `s`, so steps and signals are given to `SolveTransient`. `TransferFunction(source, node)` or `TransferFunction(source, element)` switches all other
independent sources off and returns the voltage of a node or the current of an element per unit of the source, as a
`TransferFunction` of [Control](control.md) when all values are numbers and as a `ParametricTransferFunction`
(`ParametricTransferFunction(source, ...)`) with letters. `InputImpedance(source)` is $Z(s) = -V/I$ at the terminals of
the source.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Letters)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Numbers)]

## Natural modes and stability

The determinant of the s-domain system, with denominators cleared, is kept uncancelled as `ModePolynomial`. Its roots are
the natural frequencies. A transfer function cancels common factors, so a mode it does not show (for example an $RC$
branch across an ideal voltage source) is still a root of the mode polynomial; internal stability is judged on it, never on
$H(s)$. `StabilityConditions` gives the Hurwitz conditions with letters, and `IsInternallyStable` decides for numbers.
$H(0)$ is the steady-state gain only if all modes are stable.

## AC analysis

`SolveAc(omega, scale)` computes the sinusoidal steady state at the angular frequency `omega`: a frequency such as
`50.Hertz()`, which means $\omega = 100\pi$ rad/s exactly, a number in rad/s or a letter. An untyped `Quantity` in `Hz` or
`1/s` is refused, because it does not say which of the two is meant. A source
value $\hat u$ with `Phase` $\varphi$ stands for $\hat u \cos(\omega t + \varphi)$. The `AmplitudeScale` says whether values are
peak or RMS amplitudes; the complex power is $S = \tfrac12 U \overline I$ for peak and $S = U \overline I$ for RMS values. Results are
`ComplexExpression` with exact real and imaginary part; `Impedance`, `InputImpedance`, `ActivePower`, `ReactivePower`,
`ApparentPower` and `PowerFactor` follow. $\det(j\omega)$ is checked before anything is cancelled: a lossless resonance is an
error that names the frequency. Letters are real, and `Conditions` says so.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#AcPower)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Mains)]

Sources with their own `AngularFrequency` are handled by `SolveAc(scale)`: one solution per frequency, time functions add, and so does
the active power.

## Coupled inductors and transformers

`Part.Coupling(l1, l2, M)` couples two inductors with $v_1 = L_1 i_1' + M i_2'$ and $v_2 = M i_1' + L_2 i_2'$.
The dot is at the first terminal of each inductor: a positive `M` means that currents entering the dotted ends aid each other.
$M^2 = L_1 L_2$ is allowed; larger values are rejected, and with letters $L_1 L_2 - M^2 \ge 0$ is listed as a condition.
`Part.IdealTransformer(n)`, with the windings `Primary` from $a$ to $b$ and `Secondary` from $c$ to $d$, is $v_{ab} = n v_{cd}$, $i_2 = -n i_1$; the secondary needs its own path to ground.

## Time responses and initial values

`Capacitor { InitialVoltage }` and `Inductor { InitialCurrent }` give the state at $0^-$. `SolveTransient(t)` returns the
response for $t > 0$; a source value without `t` is a step, a value in `t` is transformed with the
[Laplace transform](calculus.md). Where a capacitor loop or an inductor cut set forces a jump, charge and flux are conserved:
`InitialVoltage` and `InitialCurrent` are the values at $0^+$, and `VoltageImpulses` and `CurrentImpulses` list the weights of
$\delta, \delta', \dots$ at $t = 0$. When the form of the answer depends on signs of letters, `VoltageCases` and `CurrentCases`
list the cases.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Transient)]

## State space

`ToStateSpace(voltages, currents)` builds $\dot x = Ax + Bu$, $y = Cx + Du$ from the circuit equations, so modes that no output
shows stay in $A$. States are capacitor voltages and inductor currents (fewer for capacitor loops and inductor cut sets), inputs
are all independent sources. `InputShift` $S$ says that the named physical values are $x + Su$.

## Thevenin, Norton and two-ports

`Thevenin(a, b)` and `Norton(a, b)` (s-domain), `TheveninDc` and `NortonDc` give the equivalent source between two nodes, or
an error saying why it does not exist. `TwoPort((a, b), (c, d))` gives the parameter sets `Z`, `Y`, `H` and `Abcd` with both
currents counted into the two-port, the constructors `FromZ` to `FromAbcd`, `Cascade`, `Series`, `Parallel`, `IsReciprocal`
and `IsSymmetric`. A parameter set that does not exist is an error.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Equivalents)]

## Gate networks with time

A `GateNetwork` is a collection of `Gate`s: an output net, a [Boolean expression](logic.md) of input nets and a
`GateDelay`. A net is a `BooleanVariable`, declared with `GateNetwork.Nets(out var a, out var b)` or `var a = Net.New();`,
so `&`, `|`, `^` and `!` have their logical meaning (circuit nodes keep their own `&`; the two do not mix at compile time).
Everything that takes a net takes this object: `run[y]`, `run.ToSvg(s, y)`, `report.Slack(y)`, stimuli, arrival times,
`WithInput`, registers. Two different nets of one name in a network are an error.

A delay is a duration such as `2.Nanoseconds()`, or a plain number or a sum of multiples of letters (letters stand for
positive numbers), which means seconds. A double quantity is read with 15 significant digits, so the times stay exact;
`Rational` and decimal quantities are exact as they are. Rise and fall can differ, a `DelayRange` has a smallest and a
largest value, `WithInput` gives one input its own delay, and `GateNetwork.From(expression, output, delay)` builds one gate
per operator. Results are in seconds; `ToDuration()` gives a bound as a duration.

`Simulate` takes one `Waveform` per input and runs exactly: all changes of one instant happen together, then the gates with
a changed input are evaluated in their order; gates without delay switch in further rounds at the same instant, and an
endless loop there is an error. With the default **inertial** delay a pulse shorter than the delay of the gate vanishes; with
**transport** delay (`SimulationOptions.Model`) every pulse passes. Feedback is allowed. A run that repeats itself after the
last input change reports its `Period`, proved from a repeated state: a ring of $n$ inverters of delay $t$ (odd $n$) has
the period $2nt$. `ToSvg` writes the timing diagram as SVG
with one lane per net; `ToSvg(y)` draws chosen nets only.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Simulation)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Latch)]

Nets read from a file or typed by a user have only names; every method takes the name too, and nets of the same name are
then the same net:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#GateNames)]

`FindHazards` reads an expression as a circuit in which every occurrence of an input has its own delay and reports, for
every single input change, static hazards (the output should stay but can pulse) and dynamic hazards (the output should
change once but can change three times), over all delays. A static hazard comes with the consensus term or clause that
removes it, and `RemoveStaticHazards` adds them all.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Hazard)]

## Verilog and VHDL

`ToVerilog` and `ToVhdl` write a `BooleanExpression` or a `GateNetwork` as a module or an entity; `ToTestBench` writes a
self-checking test bench whose expected values come from the exact simulation.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Hdl)]

* **Two forms.** By default the text is synthesizable and has no delays. With `HdlOptions.Delays` it is a simulation model:
  `Unit` is one time step of the model, `Precision` the resolution (`timescale` in Verilog). Durations are converted into
  `Unit`. A network with plain numbers only keeps them as counts of `Unit`; durations mixed with plain times are refused.
  `HdlOptions.StopAt` and `WithClockPeriod` take durations. A delay with letters, or one that is
  no multiple of the precision, is an error; nothing is rounded.
* **Delay models.** Inertial delay is a delayed continuous assignment (Verilog) or signal assignment (VHDL). Transport delay is a
  delayed non-blocking assignment (Verilog) or `transport` (VHDL). Verilog cannot express transport delay with different rise and
  fall delays, and neither language can express one gate whose inputs have different delays; both are errors.
* **Values before time 0.** VHDL signals get them from generics `init_...`, so a network with feedback behaves as in
  `Simulate`. Verilog nets start unknown: the test bench lets them settle first, and it refuses networks with feedback.
* **Names.** Characters other than ASCII letters, digits and `_` are replaced, reserved words of Verilog (including
  SystemVerilog and Verilog-AMS) or VHDL get a suffix, colliding names get a number (VHDL ignores case). `ExportedCode.Names`
  holds the mapping, and renamed names are listed in comments.
* **Test benches.** Without delays the settled outputs are compared after each input change. With delays each output is
  compared one tenth of the precision before and after every change and the changes are counted. The run ends with a line
  that starts with `PASS` or `FAIL`. Verilog needs `iverilog -g2001` or newer, VHDL needs VHDL-2008.

Registers are edge triggered on one common clock, with an optional synchronous reset and power-up value 0:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#HdlRegisters)]

## SPICE and Verilog-A

`ToSpice` writes the linear elements of a `Circuit` as a netlist; `TransferFunction.ToVerilogA` writes $H(s)$ as a
`laplace_nd` filter.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Spice)]

* **Values** are written exactly when they have a finite decimal form of at most `SpiceOptions.Digits` significant digits
  (17 unless set, at most 100), and rounded otherwise; the netlist lists the rounded ones. Letters need numbers in
  `SpiceOptions.Values`.
* **Sources.** A value $V$ is written as `DC V AC V`; a source with a phase or a frequency, which only the AC analysis reads, as
  `DC 0 AC V phase` in degrees. The frequency is a comment: it belongs to the analysis line.
* **Replaced elements.** A current controlled source reads the current of a 0 V source in series with its controlling element.
  The ideal transformer is a pair of controlled sources, mutual inductance the factor $k = M/\sqrt{L_1 L_2}$ (at most 1). SPICE
  has no ideal op-amp: it is refused unless `OpAmpGain` gives a finite gain.
* **Names.** SPICE ignores case and needs the type letter in front; `SpiceNetlist.Nodes` and `Elements` hold the written names.
* VHDL-AMS is not written.

## Timing analysis

`AnalyzeTiming` gives, for a network without feedback, the longest path with the largest delays and the shortest with the
smallest, per net the arrival, the required time and the slack, and the critical path. A gate passes an edge only in the
directions its function allows. With letters a result is a `DelayBound`, the maximum or minimum of the candidates that
remain (`For` inserts values); nothing is guessed.

`TrueDelay` finds the longest delay that some input vector can really cause, with a satisfiability search over the prime
implicants of the gates, and names that vector and its path. When it is smaller than the longest path of the structure,
that path is **false**. It is computed in floating mode (nothing is assumed about the state before), which is never smaller
than the delay between any two input vectors.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Paths)]

`AnalyzeClock` takes the registers around the network (`Register` with `Setup`, `Hold`, `ClockToOutput` and
`ClockArrival`, the difference of the last being the skew) and gives per register pair the smallest period
$T \ge s_i + t_{cq} + t_{max} + t_{su} - s_j$ and the hold slack $s_i + t_{cq,min} + t_{min} - s_j - t_h$, the overall smallest
period, the highest frequency and the hold violations.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Clock)]

## Where delay comes from

For a node with one time constant, `TimeToReach(node, level)` of a transient solution is the exact time
$t = \tau \ln(1/r)$, with the fraction $r$ of the swing still missing: an RC low-pass reaches half the step after
$RC \ln 2$. `RiseTime(node)` is the time from 10 % to 90 %, $\tau \ln 9$.

An `RcTree` (sections with parent, resistance and capacitance) gives the **Elmore delay**
$T_i = \sum_k R_{ik} C_k$ with letters, where $R_{ik}$ is the resistance common to the paths to $i$ and $k$. It is the first
moment of the impulse response and an **estimate** only. `HalfTime` and `CrossingTime` compute, for numbers, the time at
which the step response really reaches a fraction, to the requested number of significant digits, as a rational
approximation; `ToCircuit` gives the same tree as a circuit.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Threshold)]

## Transmission lines

A `TransmissionLine` is ideal and lossless, given by its impedance $Z_0$ and the delay of one pass, or by `FromPerLength`
($Z_0 = \sqrt{L'/C'}$, $t_d = l\sqrt{L'C'}$). `Drive(voltage, sourceResistance, load)` is the response to a voltage step:
the load is `LineEnd.Open`, `Shorted`, `Matched` or a resistance, the reflection factors are $\Gamma = (R - Z_0)/(R + Z_0)$,
`Table(n)` is the bounce (lattice) table, and `SourceVoltage(t)` and `LoadVoltage(t)` are the exact staircases at both
ends. `FinalVoltage` is the DC divider value, `null` when nothing damps the waves. A series termination is a source
resistance of $Z_0$ (`SeriesTermination`), a parallel termination a load that equals $Z_0$ (`ParallelTermination`).
For numbers `ToSvg` writes both staircases as SVG, one voltage lane per end with a common scale; `ToSvg(bounces)`
chooses how many arrivals are drawn.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#Line)]

For sinusoidal signals the same line takes a complex load $Z = R + jX$ with $R \ge 0$: `Reflection(load)`,
`AcceptedPowerFraction(load)` $= 1-|\Gamma|^2$, `StandingWaveRatio(load)` and `InputImpedance(load, wavelengths)`
$= Z_0 (Zc + jZ_0 s)/(Z_0 c + jZs)$ with $c = \cos 2\pi\ell$, $s = \sin 2\pi\ell$. A sample is on the
[antennas page](antennas.md#radio-link-and-matching).

## Three-phase systems

All phasors are RMS values. `ThreePhaseSource.Star` and `.Delta` take one voltage (balanced, phase 1 at angle zero) or
three; `ThreePhaseLoad.Star` and `.Delta` take one or three impedances, where `ComplexImpedance.Open` is a missing one.
`Feed` returns phase and line quantities, the neutral current, the shift of the star point and the powers.
$\sqrt 3$ stays a root and letters stay letters; `Conditions` lists what has to be nonzero.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#ThreePhaseStar)]

`TwoWattmeters` gives the active power of any three-wire load and, for a balanced one, the reactive power. `Compensate`
sizes the three capacitors for a wanted inductive power factor. `ToStar` and `ToDelta` convert loads, and
`SymmetricalComponents.Of` splits three phasors into zero, positive and negative sequence with
$a = -\tfrac12 + j\tfrac{\sqrt3}{2}$.

### Faults

`SequenceNetwork` describes a bus by the prefault voltage and $Z_1, Z_2, Z_0$; `Fault` connects the sequence networks
as the `FaultKind` demands and returns the currents and voltages of the sequences and phases.

### Clarke and Park

`Clarke.Transform` needs a `ClarkeScaling`: amplitude invariant (factor $2/3$) or power invariant (factor
$\sqrt{2/3}$, orthogonal). `Park` turns the result by an angle; both have an exact `Inverse`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#BusFaults)]

## Per unit and load flow

`PerUnitBase.ThreePhase(S, lineVoltage)` or `.SinglePhase` is the base; impedance, power, current and voltage values
carry it. `On(otherBase)` converts exactly, $z' = z\,(U_b/U_b')^2 (S_b'/S_b)$; adding values of different bases throws.
`PerUnitTransformer` gives the series impedance on the bases of both grids and the off-nominal ratio that remains.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MachinesExamples.cs#PerUnit)]

A grid is made of `GridBus` objects (`Slack`, `Generator` for PV, `Load` for PQ, `Junction`) joined by `GridLine`s with
their series impedance. Voltages are line voltages and powers three-phase totals when the impedances are per phase.
`LoadFlow.Solve` runs Newton's method and reports `Converged`, `NotConverged` or `Singular` with the residual; the
values are rounded and marked as such, and **other solutions may exist**.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MachinesExamples.cs#LoadFlow)]

One source, one line and one load have a closed form: $u=|V|^2$ solves $u^2 + (2(RP+XQ) - E^2)u + |Z|^2|S|^2 = 0$.
`TwoBus` returns both voltages, the single one at the limit or none; `MaximumLoad` is the limit
$S_{max} = E^2 / (2(|Z| + R\cos\varphi + X\sin\varphi))$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MachinesExamples.cs#TwoBus)]

## Machines

`DcMotor.PermanentMagnet` or `.SeparatelyExcited` ($k = M_{af} I_f$) solves the steady state exactly, in each direction
(`At`, `AtSpeed`, `VoltageFor`). `StartUp` solves $U = Ri + L i' + k\omega$,
$J\omega' = ki - T - T_f\,\mathrm{sgn}\,\omega$ from standstill in phases (`DcStart.Phases`). While $ki$ does not exceed friction
and load, the rotor stands and $i = \frac UR\left(1 - e^{-Rt/L}\right)$; the breakaway at the current $I_b$ is exact,
$t_b = -\frac LR \ln\left(1 - \frac{R I_b}{U}\right)$, and the linear system is solved from there. A torque that the motor never
exceeds leaves the status `StaysAtRest` with the current $U/R$.

A load is `LoadKind.Resisting` (the default: it opposes motion and never drives) or `LoadKind.Driving` (a hoist: it keeps its
direction also at standstill and can turn the machine backwards, where friction reverses). The instants of such reversals are
rounded. `ToStateSpace` stays linear: it hands the model of the forward turning rotor to the simulators of control and knows
neither the standing rotor nor the reversal of friction.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MachinesExamples.cs#DcMotor)]

`InductionMachine` is the single-phase equivalent circuit of a three-phase machine. Torque over slip, the breakdown
point $s_b = \pm R_2'/\sqrt{R_{th}^2 + (X_{th}+X_2')^2}$ and the slips for a torque are exact; the intersections with
a `LoadLine` (constant, linear or fan) are rounded and labelled stable or unstable. `MachineMode` names motor, generator
and brake operation.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MachinesExamples.cs#Induction)]

## Switched converters

`SwitchedConverter.Buck`, `.Boost` and `.BuckBoost` have ideal switches, ideal parts, a resistive load and a fixed duty
cycle. `Analyze` uses the small-ripple approximation: ratios, the boundary between continuous and discontinuous
conduction as the exact condition $2Lf/R = 1-D$ (buck), $D(1-D)^2$ (boost) or $(1-D)^2$ (buck-boost), and ripples.
`DutyFor`, `InductanceFor` and `CapacitanceFor` solve it backwards. `SteadyState` solves the piecewise linear circuit
without that approximation: the state that repeats after one period, exact in continuous conduction, rounded in
discontinuous conduction. The output voltage of the buck-boost is counted as a magnitude (it is inverted).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MachinesExamples.cs#Converter)]

`PulseWidthModulation` gives mean, RMS value and the exact complex Fourier coefficients of a two-level voltage.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MachinesExamples.cs#Pwm)]

## Scattering parameters

`Circuit.Scattering` computes $S$ of any number of ports at one frequency from the circuit itself; `ScatteringParameters`
also converts from and to $Z$, $Y$ and the chain matrix $ABCD$. Every port has a real, positive reference resistance.
A matrix that does not exist is an answer: the factories return null, the conversions a `PortMatrix` with
`PortMatrixStatus.DoesNotExist`. `Cascade` joins two-ports, `InputReflection` gives $\Gamma$, standing wave ratio and
return loss, and `IsReciprocal`, `IsLossless`, `IsPassive` are decided exactly (`PropertyVerdict`). `Stability` gives
$\Delta$, $K$, both stability circles and the maximum available gain.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#ScatteringOfAPad)]

### Matching and the Smith chart

`Matching.LSections` lists all L-sections with two reactances, `QuarterWave` and `SingleStub` the line solutions; stub
positions and lengths are in wavelengths. An impossible match carries the reason. The reflection of each solution is
computed again from its element values, and `ToCircuit` returns the circuit for a check by node analysis. `SmithChart`
draws its own grid and takes impedances, frequency sweeps, matching paths and stability circles.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CircuitsExamples.cs#MatchingAnAntenna)]

## Synthesis of state machines

`machine.Synthesize(encoding, flipFlop)` turns a [state machine](logic.md#state-machines) into a `GateNetwork` and one register
per state bit, checked for every state and input against the machine. `Simulate` clocks the network, `ToVerilog` and `ToVhdl`
export it with clock and synchronous reset.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SynthesisAndFaultExamples.cs#Synthesis)]

## Stuck-at faults

For a combinational gate network, `TestPatternFor` finds by SAT an input pattern that shows a net stuck at 0 or 1 at an
output, or proves that the fault is redundant. `TestSet` gives a small set of patterns for all testable faults with its
`Coverage`, `Detects` and `FaultCoverage` check patterns by simulation. (The faults of three-phase systems are a different
subject.)

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SynthesisAndFaultExamples.cs#StuckAtFaults)]

## Method, conditions and errors

The equations are those of modified nodal analysis: a current balance at every node and one equation for every element that
fixes a voltage (and for current-controlled current sources). They are solved by
[fraction-free elimination](algebraic-structures.md#linear-systems-with-letters). Every result lists its `Conditions`:
resistances and denominators that must not vanish, and the determinant $\ne 0$. With
[derivation steps](core.md) captured, the node equations and the solution are recorded.

Errors name what is wrong:

* a floating node (no path of elements to ground);
* a loop of voltage sources, and at DC of voltage sources and inductors;
* a cut set of current sources, and at DC of current sources and capacitors;
* otherwise, with controlled sources or op-amps, a determinant that is identically zero: no unique solution. The DC system
  can be singular although the s-domain system is regular (an integrator).

## Limitations and known issues

- Load flow: series impedances only (no shunt capacitance, no transformers inside the grid, no reactive power limits of
  generators), one slack bus, dense matrices with rational arithmetic, meant for some tens of buses. A failed iteration
  does not prove that no solution exists, and a solution found need not be the only one.
- Machines: linear magnetics and constant parameters; no iron losses, and no friction except the constant friction
  torque of the DC motor (static equal to sliding friction). The start takes a constant voltage, not negative, and a constant
  load; the linear model of `ToStateSpace` holds for forward rotation only. A fan load holds for forward rotation only.
- Converters: ideal switches without losses or dead time, one inductor and capacitor, resistive load, open loop.
  `Analyze` and the three designs use the small-ripple approximation. The designs cover continuous conduction for the
  inductance and capacitance.
  `DutyFor` takes exact voltages, also radicals; the duty cycle of a radical is not always simplified to its shortest form.
- Three-phase systems are one source, one load and one neutral; there is no network of several buses and no line
  impedance between source and load (add it to the load). Faults are at one bus with given sequence impedances.
- Scattering parameters are for one frequency and real reference resistances; `IsPassive` uses principal minors and is
  meant for few ports (at most 8). Letters or non-algebraic values can make a verdict `Undecided`.
- Matching takes numbers only and lumped L-sections, one quarter-wave line or one stub; no broadband design.
- The Smith chart is drawn in floating point.

- Every parameter with one physical dimension takes a quantity (`Part.Capacitor(10.Microfarads())`) or a plain number in the
  coherent SI unit. A typed quantity of another kind does not compile; an untyped `Quantity` is refused at run time. HDL
  delays and waveform times take `TimeValue`, gains and ratios are expressions.
- AC analysis takes a frequency that is rational in the letters or a rational multiple of $\pi$; other irrational
  frequencies are refused.
* **Wiring.** A captured name is fixed per call site: a part made in a loop or a helper method needs an explicit `name:`.
  A block has no parameters: a different value needs another definition.
  Letters in results are matched by name: a result made with `var r = Var.New()` holds a letter named `r`, not that very
  variable.
* **Times and values of gate networks and RC trees.** Plain numbers are seconds, ohms and farads, except in the HDL export
  of a network without durations, where a plain time counts in `HdlOptions.Unit`. Results are plain seconds (`ToDuration()`
  converts a delay bound). Capacitances are a `Quantity` whose dimension is checked when the value is converted, not by the
  compiler. `RcTree` matches nodes by name. `HdlOptions.Outputs`, `Clock` and `Reset` are names.
* **Stability with op-amps is not checked.** The ideal op-amp equation $v_+ = v_-$ is the same with the inputs swapped, so
  the model cannot see the sign of the feedback. `IsInternallyStable` refuses such circuits; `StabilityConditions` speaks
  about the equations only.
* **AC.** Only the steady state of sinusoidal sources of one frequency per solution; reactive quantities across different
  frequencies are not summed. Letters are taken as real.
* **State space** needs numbers as element values. An output or a state that depends on the derivative of a source has no
  state space model and is an error.
* **Initial values** are voltages and currents at $0^-$; they enter `SolveLaplace`, `SolveTransient` and `Thevenin`/`Norton`
  in the s-domain, not DC, AC or two-ports.
* **Two-ports** have their independent sources switched off; series and parallel connection assume the port condition and do
  not check it.
* **No nonlinear or time-varying elements**, no switches: a switching event is described by initial values.
* **No power in the s-domain**, since the transform of $v(t) i(t)$ is not the product of the transforms.
* **Size.** The symbolic elimination grows quickly with the number of letters and stops when an entry exceeds 5000 terms.
* **Gate level only.** No transistor models, no signal slopes, no unknown or high-impedance values, no metastability.
* **Hazards** are those of one input changing at a time, for at most 12 variables and 16 occurrences of one variable.
* **Delays with letters** can be simulated only as long as the order of the event times is the same for all positive values.
* **Timing analysis** needs a network without feedback. `TrueDelay` needs numbers as delays, uses the largest ones and does
  not see correlations between inputs from outside; multicycle paths and constraints at the primary inputs and outputs of a
  clocked network are not handled.
* **Thresholds** in closed form exist for one time constant only. Crossing times of RC trees are for trees driven by a step,
  numbers only, with time constants that differ by at most a factor of about 2000.
* **Lines** are ideal and lossless with resistive ends and a single step: no losses, no crosstalk, no capacitive loads, no
  branches, no arbitrary source waveform.
* **No units.** Values are numbers or letters in one consistent system of units.
* **Verilog and VHDL export** writes gate level logic and registers with one clock. Setup and hold times are not checked in
  the generated text and clock skew cannot be expressed; a test bench with registers checks the function only. The `0` power-up
  value of registers is honoured by simulators and most FPGA flows, not by ASIC synthesis: use `Reset` there.
* **SPICE and Verilog-A.** The netlist describes the linear circuit only: no device models, and the analyses are lines that
  you give. Initial values are written as `ic=`, which SPICE uses with `uic` only. The netlists are compared with the exact DC
  and AC solutions in ngspice where it is installed; the Verilog-A text is not checked by any tool.
- Synthesised designs use D registers that start at 0; T and JK flip-flops are built from gates around them.
- Stuck-at faults: single faults on nets (not on single fan-out branches), combinational circuits only; the test set is
  small but not necessarily the smallest.
- Transistors: exactly one per circuit, all element values rational numbers; DC with piecewise models only (no body effect, no
  reverse operation, no capacitances of the device, no temperature dependence of the model). `SolveDc`, AC, transient and SPICE
  export do not take a circuit with a transistor. With a square root in $g_m$, `Gain` is not available; use `DcGain`.
