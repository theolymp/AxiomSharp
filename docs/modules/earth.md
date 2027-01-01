# Earth

`AxiomSharp.Earth` is geodesy, map projections, the atmosphere, water waves and a zero-dimensional climate balance.
It ships only constants that are fixed by definition: the ellipsoid of the World Geodetic System 1984 ($a = 6378137$ m,
$1/f = 298.257223563$), standard gravity, the standard atmosphere pressure and the exact constants of physics. Everything that
is measured or modelled (radii of other spheres, lapse rates, molar masses, the solar constant, albedos) comes from the caller.
Parameters take quantities (`6371.Kilometers()`, `48.Degrees()`); a plain number is the SI value: metres and radians.

## Ellipsoids and points

An `Ellipsoid` has the semi-major axis $a$ and the flattening $f$; $f = 0$ is a sphere (`Ellipsoid.Sphere(r)`), and
`Ellipsoid.FromAxes(a, b)` takes both axes. $b = a(1-f)$, $e^2 = f(2-f)$, $e'^2 = e^2/(1-e^2)$ and $n = f/(2-f)$ are exact
rationals. `MeridianRadius` $M = a(1-e^2)/(1-e^2\sin^2\varphi)^{3/2}$, `PrimeVerticalRadius` $N = a/\sqrt{1-e^2\sin^2\varphi}$,
`GaussianRadius` $\sqrt{MN}$ and `AuthalicRadius` are exact formulas, `MeridianArc` is rounded to `digits` decimals
(on a sphere $a\varphi$, exact). A `GeodeticPoint` checks that the latitude is not beyond a pole and reduces the longitude to
$(-\pi, \pi]$.

`ToCartesian` gives earth-centred coordinates exactly, with letters if the point has them. `ToGeodetic` is the way back to
`digits` decimals and says whether the answer is unique: on the axis the longitude is arbitrary (`PolarAxis`), and near the
centre of the equatorial plane there are several nearest points (`SeveralNearest`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Ellipsoid)]

## Geodesics

`Geodesic(from, to, digits)` is the shortest path on the ellipsoid: distance and the azimuths at both ends, clockwise from
north. `Destination(from, azimuth, distance, digits)` is the way there. With the reduced latitude $\beta$
($\tan\beta = (1-f)\tan\varphi$) and the arc $\sigma$ on an auxiliary sphere, Clairaut's relation
$\sin\alpha_0 = \sin\alpha\cos\beta$ holds along the path, and

$$ \frac{s}{b} = \int \sqrt{1+k^2\sin^2\sigma}\,d\sigma, \qquad
\lambda = \omega - f\sin\alpha_0 \int \frac{2-f}{1+(1-f)\sqrt{1+k^2\sin^2\sigma}}\,d\sigma, \qquad k = e'\cos\alpha_0, $$

where $\omega$ is the longitude on the auxiliary sphere. Both integrals are summed from their Fourier series, computed to the
requested precision. The longitude difference grows monotonically with the starting azimuth, so a bracketing iteration finds
the path also for nearly antipodal points.

The `Status` says what was found: `Unique`, `Several` (antipodal points and mirrored pairs), `Coincident` (distance zero,
no azimuth) or `NotConverged` (no numbers at all). At a pole an azimuth counts from the meridian of the longitude given for
the point. The values are rounded to `digits` decimals of metres and radians (1 to 100). The tests compare direct and
inverse solution to better than $10^{-24}$ at 30 digits and $10^{-90}$ at 100 digits (radians), and the paths with a
numerical integration of the differential equations of the geodesic.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Geodesic)]

## Great circles and rhumb lines

On a sphere `GreatCircle(from, to)` is exact: `CentralAngle`, `Distance`, `InitialBearing`, `FinalBearing`, `Midpoint` and
`Waypoint(fraction)` are formulas, with letters if wanted. Antipodal points have a distance but no bearing and no midpoint,
coincident points no bearing; asking throws. `Rhumb(from, to, digits)` is the line of constant bearing, on the sphere and the
oblate ellipsoid.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#GreatCircle)]

## Map projections

A projection is an object with a central meridian: `Forward` gives the place of a point, `Inverse` the point shown at a
place, `Distortion` what the map does there. `IsConformal` and `IsEqualArea` say what is kept.

| Type | Keeps | Figure |
|---|---|---|
| `MercatorProjection` | angles | sphere, ellipsoid |
| `TransverseMercatorProjection`, `UtmZone` | angles | sphere, ellipsoid with $f \le 1/100$ |
| `LambertConformalConicProjection` | angles | sphere, ellipsoid |
| `AlbersEqualAreaProjection` | areas | sphere, ellipsoid |
| `AzimuthalProjection` (`EqualArea`, `Equidistant`, `Stereographic`) | areas, distances from the centre, angles | sphere |
| `SinusoidalProjection` | areas | sphere |

On a sphere Mercator, the sinusoidal and the azimuthal projections give exact formulas, also with letters
(`ProjectedPoint.IsExact`); the others, and every inverse, are rounded to `digits` decimals. A point the map cannot show (a
pole in Mercator, the antipode in an azimuthal map, the gap of a cone) throws with the reason.

The distortion comes from the derivative of the projection: the scales along meridian and parallel, the areal factor, the
axes $a \ge b$ of Tissot's ellipse with the direction of $a$, and the largest angular deformation
$2\arcsin\frac{a-b}{a+b}$. The tests compare it with difference quotients of `Forward`.

The transverse Mercator series computes its coefficients for the given ellipsoid, so no tabulated coefficients are used.
`UtmZone.Containing` picks the zone, with the exceptions off Norway and around Svalbard, and `UtmZone.Band` the band.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Projections)]

## Atmosphere

An `AtmosphereLayer` is an ideal gas at rest, $dp/dh = -\rho g$, with constant gravity and the temperature
$T = T_b - L(h-h_b)$. Then $p = p_b (T/T_b)^{gM/(RL)}$, and for the isothermal layer $L = 0$,
$p = p_b e^{-gM(h-h_b)/(RT_b)}$; the density is $pM/(RT)$. Pressure, temperature and density at a height and the height for
each of them are exact formulas, also with letters. `Above` stacks the next layer. Base values, lapse rate and molar mass
come from the caller.

`Atmosphere` has the dry adiabatic lapse rate $gM/c_p$, the potential temperature $\theta = T(p_0/p)^{R/c_p}$, the Coriolis
parameter $2\Omega\sin\varphi$ and the geostrophic wind, refused at the equator. `MagnusCoefficients` give dew point and
relative humidity from coefficients of the caller.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Atmosphere)]

## Water waves

A `WaterWave` is a small-amplitude wave on water of constant depth, $\omega^2 = gk\tanh kh$. From length and depth the
period is exact (`FromLength`); from period and depth the length is found to `digits` decimals (`FromPeriod`);
`DepthFor` gives the depth from period and length. `PhaseSpeed` is $L/T$, `GroupSpeed`
$\frac{c}{2}(1 + 2kh/\sinh 2kh)$. `DeepWaterLimit` and `ShallowWaterLimit` give the simple formulas together with their
relative error for the wave at hand.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Waves)]

## Energy balance

`EnergyBalance` is the climate of a planet without any space dimension: it absorbs $\frac{S}{4}(1-\alpha(T))$ and emits
$\varepsilon\sigma T^4$, with $\sigma = \frac{2\pi^5k^4}{15h^3c^2}$ from the defined constants. Solar constant $S$, emissivity
$\varepsilon$ and `Albedo` (constant, or a linear ramp while the ice melts) come from the caller. `Equilibria` lists all
equilibrium temperatures with their `ClimateStability`; `Hysteresis` gives the two folds between which a cold and a warm
climate exist for the same $S$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Balance)]

## Rounded results

Distances, bearings, coordinates and scales are roundings to the asked `digits`. They are marked as approximations and print
as decimals after `≈`; value and equality are those of the rounded fraction. Exact values keep their fraction.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#ApproximateText)]

## Limitations and known issues

- The energy balance has no latitude, season or heat storage; where two equilibria touch, the stability is `Undecided`.
- Atmosphere layers assume constant gravity and dry air of one molar mass.
- Water waves are linear: no breaking, surface tension, currents or sloping bottom; `FromPeriod` refuses extreme ratios of
  period and depth.
- The transverse Mercator series on an ellipsoid covers $|\eta'| \le 1$, about 50° of longitude from the central meridian at
  the equator; points farther away are refused (`PointsOutsideAreRefused`).
- The azimuthal and sinusoidal projections are for spheres only; stereographic polar maps of an ellipsoid are not there.
- The distortion is not computed at a pole, except for azimuthal projections.
- No datum shifts between reference frames and no registry of named coordinate systems.
- Geodesics need a sphere or an oblate ellipsoid with $f \le 1/10$; rhumb lines and the way back from Cartesian coordinates
  need an oblate ellipsoid or a sphere (`MisuseIsRefused`).
- Geodesics, rhumb lines and `ToGeodetic` need numbers, no letters.
- Near a point where many paths meet, the azimuth is less sharply determined than the distance.
- Heights are ignored by geodesics, great circles and rhumb lines: they are on the surface.
- No areas of polygons on the ellipsoid.
