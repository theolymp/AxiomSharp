# Antennas (AxiomSharp.Antennas)

Antennas and arrays as exact mathematics: patterns as expressions, resistances and directivities as closed forms in sine and
cosine integrals, values with any number of `digits`. Namespace `AxiomSharp.Antennas`.

Lengths carry their unit together with the wavelength or the frequency; a plain number or expression is a multiple of the
wavelength, so no frequency is needed and letters work. Angles, impedances, voltages, powers and frequencies are
`Si<TKind>` parameters (a typed quantity or a number in the SI unit), results with a dimension are `SiResult<TKind>`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AntennaExamples.cs#Units)]

A length without a wavelength does not compile. A frequency means $\lambda = c/f$ in vacuum, so such an antenna refuses
`InMedium`; give the wavelength in the medium instead. An angular frequency is refused.

The elements lie on the $z$ axis (the loop
has its axis there), $\theta$ is the angle from that axis, and element patterns do not depend on the azimuth.

## Elements

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AntennaExamples.cs#Elements)]

| Factory | Current | Radiation resistance | Directivity |
|---|---|---|---|
| `Hertzian(l)` | uniform on a short element | $2\pi\eta\ell^2/3$ | $3/2$ |
| `ShortDipole(l)` | triangular | $\pi\eta\ell^2/6$ | $3/2$ |
| `SmallLoop(c)` | uniform, circumference $c$ | $\pi\eta c^4/6$ | $3/2$ |
| `Dipole(l)` | sinusoidal | $\eta Q/(2\pi)$ | $2F_{max}^2/Q$ |
| `Monopole(h)` | sinusoidal, over perfect ground | half of the dipole $2h$ | twice the dipole $2h$ |

For the dipole of the length $\ell = l/\lambda$ the current is $I_m\sin k(l/2-|z|)$ and the field has the shape

$$F(\theta) = \frac{\cos(\pi\ell\cos\theta) - \cos\pi\ell}{\sin\theta}.$$

With $a = 2\pi\ell$ and $\operatorname{Cin}x = \int_0^x (1-\cos t)/t\,dt$ the integral $Q = \int_0^\pi F^2\sin\theta\,d\theta$ is

$$Q = \operatorname{Cin}a + \tfrac12\sin a\,(\operatorname{Si}2a - 2\operatorname{Si}a)
  + \tfrac12\cos a\,(2\operatorname{Cin}a - \operatorname{Cin}2a).$$

`RadiationResistance` refers to the current maximum, `InputResistance` to the feed: $R_{in} = R_m/\sin^2\pi\ell$. For the
half-wave dipole $Q = \operatorname{Cin}(2\pi)/2$.

The directivity of a dipole has the closed form for $\ell \le 1$: then $F$ has its maximum broadside, because with
$u = \cos\theta$ the logarithm of $F$ is concave and even in $u$. For longer dipoles `Directivity(digits)` searches for the
largest lobe numerically, and `BeamWidth(digits)` (half power, in radians) is offered for $\ell \le 1$ only.

The impedance of free space is a measured value, $376.730313412\,\Omega$ (`Antenna.VacuumImpedance`); `InMedium` replaces
it, so `InMedium(120 * Fn.Pi)` uses the round value.

The functions $\operatorname{Si}$, $\operatorname{Ci}$ and $\operatorname{Cin}$ are evaluable expressions now
(`RationalSpecialFunctions.SineIntegral`, `CosineIntegral`, `EntireCosineIntegral`).

## Arrays

A `LinearArray` is a set of isotropic sources on the $z$ axis with positions $z_n$ (wavelengths), amplitudes $w_n$ and
phases $p_n$ (turns). With $u = \cos\theta$

$$AF(\theta) = \sum_n w_n e^{2\pi i (z_n u + p_n)}.$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AntennaExamples.cs#Arrays)]

- `Factor(theta)` and `Power(theta)` are expressions; `Polynomial(z)` gives $\sum w_n z^n$, $z = e^{i\psi}$,
  $\psi = 2\pi(d\cos\theta + \delta)$ for the spacing $d$ and the phase step $\delta$.
- `Zeros()` returns the direction cosines of the zeros. Equal amplitudes give $s = k/n$ in $s = d\cos\theta + \delta$
  (turns), Chebyshev amplitudes $s = \arccos(x_k/x_0)/\pi$ with $x_k = \cos((2k-1)\pi/(2M))$. Other rational amplitudes are
  solved through $|AF|^2 = r_0 + 2\sum_k r_k T_k(x)$ with $x = \cos 2\pi s$, where $r_k$ is the autocorrelation of the
  amplitudes.
- `SteeredTo(c)` sets $p_n = -z_n c$. Grating lobes are the further maxima at $\cos\theta = c + m/d$; there are none iff
  $d \lt 1/(1+|c|)$ (`GratingLimit`).
- `Directivity()` is the closed form
  $D = (\sum w_n)^2 / \sum_{m,n} w_m w_n \cos 2\pi(p_m-p_n)\,\operatorname{sinc}(2\pi(z_m-z_n))$
  for amplitudes $\ge 0$ and a steered beam.
- `Binomial` has all zeros at $\psi = \pi$. `Chebyshev(n, d, R)` gives $AF = T_M(x_0\cos(\psi/2))$, $M = n-1$, for the side
  lobe ratio $R$, $x_0 = \tfrac12((R+\sqrt{R^2-1})^{1/M} + (R-\sqrt{R^2-1})^{1/M})$; the amplitudes are polynomials in $x_0$,
  so `ChebyshevAt` with a rational $x_0$ gives rational amplitudes.
- `Pattern(element, theta)` and `Directivity(element, digits)` multiply with an element lying along the array axis.
- A `PlanarArray` is the product of an array along $x$ and one along $y$.

## Radio link and matching

`RadioLink(frequency, distance)` is free-space transmission in the far field,
$P_r/P_t = G_t G_r (\lambda/(4\pi r))^2 q$ with $\lambda = c/f$. Gains are plain ratios, $q$ (`Factor`) collects mismatch and
polarisation. `EffectiveArea(G, f)` is $\lambda^2 G/(4\pi)$ in square metres, `Decibels` is for display only. The load of
a feed line is handled by the [transmission lines of Circuits](circuits.md#transmission-lines).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AntennaExamples.cs#Link)]

`PolarisationFactor(ex, ey, hx, hy)` is $|h\cdot E|^2/(|h|^2|E|^2)$: $E$ is the field of the arriving wave, $h$ the field the
receiving antenna would radiate towards the source, both in the same transverse coordinates. The match is perfect for
$h \propto \bar E$.

## Numerical wire model

`NumericalWireModel` is the one **numerical** class of the module: the method of moments for thin, straight, perfectly
conducting wires parallel to the $z$ axis, for input impedance, currents, gain and Yagi antennas. All lengths are in
wavelengths; results are double precision values of a discretised model, not exact and without a proven error bound.

- Kernel: reduced (the current on the axis, observed at the radius; between wires the distance of the axes).
- Basis and test functions: piecewise sinusoids $\sin k(h-|z-z_i|)/\sin kh$ (Galerkin), whose field is known in closed
  form; the integrals use Gauss-Legendre quadrature in $t$ with $z - z_0 = \rho\sinh t$.
- Source: a gap voltage at the centre node of every wire with a `Voltage`.
- Convergence: the resistance settles quickly, the reactance more slowly and depends on the gap, which is one segment wide
  in this model. Compare 10, 20 and 40 segments (`ConvergenceAndEnergyBalance`); `RadiatedFraction()` is the energy balance.
- Two segments on a half-wave dipole give $R = \eta\,\mathrm{Cin}(2\pi)/(4\pi) \approx 73.08$ and
  $X = \eta\,\mathrm{Si}(2\pi)/(4\pi) \approx 42.5$ ohms for a vanishing radius (`TwoSegmentsGiveTheInducedEmfValue`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AntennaExamples.cs#Numerical)]

Where a factory takes a wavelength or a frequency, a plain number needs the parameter's type, but a `Quantity` is read by
its unit: `Antenna.Dipole(new Quantity(150, "cm"), new Quantity(100, "MHz"))`.

## Limitations and known issues

- The elements are filament models with an assumed current: no wire radius, no reactance, no losses
  (`HalfWaveDipole`).
- The sinusoidal current has no feed current for a dipole of a whole number of wavelengths; `InputResistance` throws
  (`LongerDipoleMaximumAndErrors`).
- `Directivity(digits)` beyond one wavelength is a numerical search up to $\ell = 10$; `BeamWidth` stops at $\ell = 1$
  (`LongerDipoleMaximumAndErrors`).
- Values with digits need numbers (not letters) as size and impedance, sizes from $10^{-30}$ to 37 wavelengths and at most
  500 digits (`LongerDipoleMaximumAndErrors`).
- Dolph-Chebyshev amplitudes give the narrowest main lobe only for spacings of at least half a wavelength; the side lobe
  ratio holds as long as no grating lobe is visible (`ChebyshevFromParameterAndRatio`).
- `Zeros` needs equal spacing, a constant phase step and, apart from equal and Chebyshev amplitudes, rational
  amplitudes. Roots of irreducible factors of degree above 4 are rounded and marked `IsExact = false`
  (`GeneralAmplitudesZerosFromAutocorrelation`).
- Without a steered beam and non-negative amplitudes the maximum is found by a numerical search (`GratingLobesAndPhases`).
- Elements in an array lie along its axis; side-by-side elements and mutual coupling are not part of the array factor
  (`ElementPatternMultiplication`). `Directivity(element, digits)` stops at 30 digits.
- `RadioLink` assumes free space and the far field: no ground reflection, no atmosphere; this is not checked
  (`FriisAndEffectiveArea`). The lines are lossless with a real characteristic impedance (`ReflectionAndStandingWaves`).
- `NumericalWireModel` takes radii in $(0, 0.01]$ and segments of $0.001$ to $0.25$ wavelengths and at least two radii,
  axes at least four radii apart, an even number of segments and at most 600 unknowns (`Limits`). No bent or tilted wires,
  no ground, no loading, no losses. No convergence is claimed as the segments approach the radius.
