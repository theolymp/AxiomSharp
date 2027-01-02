# Optics (AxiomSharp.Optics)

Optics as exact mathematics: ray transfer matrices with letters, lenses, resonators and Gaussian beams, Fresnel
coefficients and thin films, dispersion and prisms, diffraction, interference and polarisation. Namespace `AxiomSharp.Optics`.

## Sign convention

One convention is used everywhere.

- Light travels in the direction $+z$, and distances are positive in the direction of travel. The object distance $g$
  is positive in front of an element, the image distance $b$ behind it; $b < 0$ is a virtual image.
- A converging lens or mirror has $f > 0$.
- A refracting surface has $R > 0$ if its centre of curvature lies behind it; a mirror has $R > 0$ if it is concave.
- A ray is $(y, \theta)$ with the height $y$ and the geometric angle $\theta$, so the determinant of a ray matrix is
  $n_1/n_2$.
- Fields vary as $e^{-i\omega t}$; absorption is $\kappa \ge 0$ in $n + i\kappa$. At normal incidence $r_p = -r_s$.

## Units

Every parameter with a dimension takes a quantity first: `500.Nanometers()`, `2.Micrometers()`, `100.Millimeters()`,
`45.Degrees()`. Millimetres, micrometres, nanometres and degrees are exact, and a quantity of another dimension does not
compile (a `Quantity` of another dimension throws). A plain number, letter or expression means the coherent SI unit: metres
and radians. Refractive indices, magnifications and other ratios are plain expressions.

Results with a dimension are `SiResult<TKind>`: the value in metres or radians with its unit, so `ToString` and `ToLatex`
write it (`15 m`, `asin(1/4) rad`). It is an `Expression` wherever one is needed, can be passed to a parameter of the same
kind, has `Evaluate`, `Simplify`, `Substitute` and `ToQuantity`, and `Value` is the bare expression.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OpticsExamples.cs#Quantities)]

## Rays and lenses

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OpticsExamples.cs#Imaging)]

`RayMatrix` has `Free`, `ThinLens`, `Interface`, `Surface`, `CurvedMirror`, `Slab` and `ThickLens`; `a.Then(b)` passes
$a$ first (so does `b * a`). `CardinalPoints` gives the focal lengths, the focal points and the principal and nodal
planes, measured from the entrance and exit planes; `Image` gives the image distance and the lateral magnification
$$b = -\frac{Ag + B}{Cg + D}, \qquad m = \frac{\det M}{Cg + D}.$$
An object in the front focal plane and the cardinal points of an afocal system are refused. With letters the result
carries its `Conditions`, and `IsReal` and `IsUpright` are null when the sign is not known.

## Resonators and Gaussian beams

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OpticsExamples.cs#Beams)]

A resonator of the length $L$ is stable for $0 < g_1 g_2 < 1$ with $g_i = 1 - L/R_i$; a mirror given as null is plane.
`Mode` returns the beam at the first mirror; marginal resonators are refused except the confocal one.

`GaussianBeam` holds the position $z$ behind the waist and the Rayleigh range $z_R$, that is the complex beam
parameter $q = z + i z_R$ in its usual form (its conjugate, which belongs to $e^{-i\omega t}$, obeys the same law),
and passes any ray matrix by $q' = (Aq + B)/(Cq + D)$. `FromWaist` takes the vacuum
wavelength and the index; `WaistRadius`, `Radius` and `Divergence` take the wavelength **in the medium**.

## Interfaces and thin films

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OpticsExamples.cs#Surfaces)]

`FresnelCoefficients.At(n1, n2, angle)` gives the amplitudes and the energies for both polarisations. Beyond the
critical angle the reflectance is one, the phase is returned and there is no transmitted amplitude. With letters the
condition for transmission is listed; `ThinFilm.Conditions` does the same for the angle in every medium. Sines and cosines
of `asin`, `acos` and `atan` angles are taken algebraically, so the critical angle is met exactly.

`ThinFilm` multiplies the characteristic matrices of the layers, the first one next to the ambient medium. Quarter and
half waves stay numbers, so long mirrors are exact; other phases give expressions for up to eight such layers, beyond
that use `Reflectance(digits)` and `Transmittance(digits)`. A layer given by its phase has no thickness: a stack of them
changes wavelength with `Detuned`, which moves all layers, and refuses `AtWavelength`.

For plots, `Reflectance(wavelengths, result)` and `Transmittance(wavelengths, result)` fill a span in `double` arithmetic
for many wavelengths (metres as plain numbers, or lengths with units); the exact path stays the reference.

## Dispersion and prisms

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OpticsExamples.cs#Glass)]

The coefficients are yours; the library ships no material data. `Sellmeier` refuses a wavelength at a resonance and one
where $n^2 \le 0$. `Prism` has the deviation, the minimum deviation and the index from a measured minimum deviation.

## Diffraction and gratings

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OpticsExamples.cs#Slits)]

`Diffraction` gives relative intensities: `SingleSlit`, `DoubleSlit`, `Slits` for $N$ slits, `CircularAperture`
(Airy pattern with $J_1$) and `Edge` for the straight edge. Exact maxima and dark fringes are recognised as such.
`BesselZero` returns zeros of $J_1$ and `FirstDarkRingSine` the Rayleigh limit $1.22\lambda/D$, both with `digits`;
`FresnelIntegral.C` and `.S` are summed from their series. `Grating` uses
$d(\sin\theta_m - \sin\theta_i) = m\lambda$ and gives orders, angles, resolving power, dispersion and the free spectral
range.

## Interference and polarisation

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/OpticsExamples.cs#Polarisation)]

`Interference` has two-beam interference with a degree of coherence and the visibility; `FabryPerot` the Airy
transmission, finesse, half width and peak spacing. `JonesVector` and `JonesMatrix` describe fully polarised light,
`StokesVector` and `MuellerMatrix` also partly polarised light; `MuellerMatrix.From` converts a Jones matrix by
$M_{ij} = \tfrac12\operatorname{tr}(\sigma_i J \sigma_j J^\dagger)$. Angles are measured from the $x$ axis, right
circular light is $(1, -i)/\sqrt2$ and has $S_3 > 0$. Wave plates take the retardance and the fast axis.

## Limitations and known issues

- Angles from the normal beyond $\pi/2$ and overlapping slits are refused; so are values whose sign cannot be decided.
- `Diffraction.Edge` without `digits` is a symbolic expression in `FresnelC` and `FresnelS`, which cannot be evaluated;
  use the overload with `digits`.
- Ray matrices are paraxial and rotationally symmetric: no aberrations, no astigmatism, no tilted elements.
- Absorbing media are supported at normal incidence only; evanescent waves inside a film stack are refused.
- Films are isotropic and coherent; thick incoherent substrates are not averaged.
- Diffraction is scalar: Fraunhofer for slits and openings, Fresnel only for the straight edge; no Fresnel diffraction of
  slits or openings, no vector theory.
- The Fresnel integrals are computed for $|x| \le 15$, zeros of $J_1$ up to number 100.
- `FabryPerot` leaves out mirror phases and absorption.
- `Dispersion` coefficients and the wavelength of `Index(wavelength)` and `AbbeNumber` belong to your unit, not to metres;
  `Index(wavelength, unit)` converts a quantity.
- `Grating.FromLinesPerMillimetre` takes a plain number of lines per millimetre.
- A ray matrix holds plain expressions: lengths in metres when they come from quantities. Plain numbers in another unit
  still compute if all lengths share it, but results are labelled metres; do not mix them with quantities.
- `ToQuantity` needs a rational number or a rational multiple of $\pi$ for an angle; otherwise use `Evaluate`.
- Expressions do not cancel $\pi/\pi$, so some exact results look longer than necessary.
