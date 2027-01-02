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

For many points, `GeographicPosition.DistancesTo(latitudes, longitudes, metres)` computes the distances in `double`
(Vincenty's iteration, radians in, metres out) and falls back to the exact geodesic near antipodes, where the iteration
does not converge. It agrees with the exact path to better than a millimetre.

## Great circles and rhumb lines

On a sphere `GreatCircle(from, to)` is exact: `CentralAngle`, `Distance`, `InitialBearing`, `FinalBearing`, `Midpoint` and
`Waypoint(fraction)` are formulas, with letters if wanted. Antipodal points have a distance but no bearing and no midpoint,
coincident points no bearing; asking throws. `Rhumb(from, to, digits)` is the line of constant bearing, on the sphere and the
oblate ellipsoid. The exact formulas grow with every point; for a route in decimals `Waypoint(fraction, digits)` solves the arc
once and reuses it (numbers only, no letters).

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

The transverse Mercator series computes its coefficients for the given ellipsoid, so no tabulated coefficients are used:
the meridian arc from the binomial series in the third flattening $n$, the rest by the trapezoidal rule, all in binary fixed
point. They are kept once computed for an ellipsoid and a precision.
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
relative error for the wave at hand (never negative: both are at least the true value, and a difference below the
precision of the length is 0). Geodesic, atmosphere and water wave calculations record their `Steps`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Waves)]

## Energy balance

`EnergyBalance` is the climate of a planet without any space dimension: it absorbs $\frac{S}{4}(1-\alpha(T))$ and emits
$\varepsilon\sigma T^4$, with $\sigma = \frac{2\pi^5k^4}{15h^3c^2}$ from the defined constants. Solar constant $S$, emissivity
$\varepsilon$ and `Albedo` (constant, or a linear ramp while the ice melts) come from the caller. `Equilibria` lists all
equilibrium temperatures with their `ClimateStability`; `Hysteresis` gives the two folds between which a cold and a warm
climate exist for the same $S$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Balance)]

## Reference systems

A `Datum` is an ellipsoid placed in the earth, with its `PrimeMeridian`. Two datums are equal only if they are the same
object. On a datum there are a `GeographicSystem` (latitude, longitude, height), a `GeocentricSystem` (earth-centred $x$,
$y$, $z$) and a `ProjectedSystem`: a `MapProjection` of the ellipsoid with $x = x_0 + m\,x_{\text{proj}}$,
$y = y_0 + m\,y_{\text{proj}}$ and an `AxisOrder`. A `Position` knows its system, and `To` converts between any two:
undo the grid, undo the projection, go to Cartesian coordinates, apply the datum shifts, and back. `Steps` records this.

`To` returns a `Conversion` with a `ConversionStatus`. Between two datums only the `DatumShift` objects handed to the call
are used; without a path the status is `NoPath` and there is no position: nothing is taken as identical on its own, not even
ETRS89 and WGS 84. Positions of different systems cannot be combined (`DistanceTo` throws and names both).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Systems)]

The converted coordinates are roundings to `digits` decimals of metres (seven more for radians); the next conversion starts
from the unrounded values, so a way there and back does not add up roundings. A test takes 10 000 points, poles and date line
included, to earth-centred coordinates and back and misses by less than $10^{-6}$ m.

## Datum shifts

A `HelmertShift` maps earth-centred coordinates by $X_t = T + (1+s)\,R\,X_s$ with the linearised rotation
$R = I + [r\times]$. Published parameter sets use two conventions with opposite rotation signs, so `RotationConvention`
(`PositionVector` or `CoordinateFrame`) has to be chosen. The way back is $X_s = R^{-1}(X_t - T)/(1+s)$, the true inverse.
`HelmertShift.Translation` is the three-parameter case; `TimeDependentHelmert` has fourteen parameters and gives the shift of
an `Epoch` with `At`, so it cannot be used without one.

Every shift states its accuracy, and may state an `AreaOfUse` and a citation. Accuracies of a chain add up in `Accuracy`; no
digit below the largest power of ten in that sum is shown. Outside an area of use the status is `OutsideAreaOfUse`, the
position is flagged and `Accuracy` is null.

`HelmertFit` estimates three or seven parameters from points known in both datums by least squares (the model is linear in
$T$, $s$ and $w = (1+s)r$, so it is solved exactly) and reports the residuals. `Shift(accuracy)` refuses an accuracy finer
than their root mean square.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#DatumShifts)]

One published parameter set is shipped: `HelmertShift.DhdnToEtrs89`, EPSG transformation 1776 from DHDN to ETRS89
(position-vector convention, stated accuracy 3 m, area of use the onshore territory of the former West Germany). Like any
other shift it has to be passed to `To`; nothing is applied unasked. For other areas or a better accuracy, take the
parameters, their convention and their accuracy from the responsible authority, or use its grid file. The other values in
the sample are made up.

The parameters of 1776 come unchanged from the EPSG Geodetic Parameter Dataset, owned by the International Association of
Oil and Gas Producers (IOGP). The dataset is available free of charge and without warranty, and the data themselves may not
be sold; the [terms of use](https://epsg.org/terms-of-use.html) apply. The NuGet package says so in
`THIRD-PARTY-NOTICES.md`.

## Ready-made systems

Only systems fixed by their definition are built in:

| System | Where | EPSG |
|---|---|---|
| WGS 84 geographic, geocentric | `GeographicSystem.Wgs84`, `GeocentricSystem.Wgs84` | 4326, 4978 |
| ETRS89 (GRS 80), DHDN (Bessel) geographic | `GeographicSystem.Etrs89`, `.Dhdn` | 4258, 4314 |
| UTM on any datum | `ProjectedSystem.Utm(datum, zone)` | 32601-32660, 32701-32760, 25828-25838 |
| Gauss-Krueger, 3° zones | `ProjectedSystem.GaussKrueger(n)` | 31466-31469 |
| Web Mercator | `ProjectedSystem.WebMercator` | 3857 |
| Universal Polar Stereographic | `ProjectedSystem.Ups(datum, hemisphere)` | 32661, 32761 |

`CoordinateReferenceSystem.FromEpsg` returns them by number. Gauss-Krueger and UPS list the northing first, as EPSG does: `First`,
`Second` and `FromAxes` follow that order, `At(easting, northing)` does not depend on it. Flattenings: GRS 80
$1/f = 298.257222101$, Bessel 1841 $a = 6377397.155$ m, $1/f = 299.1528128$, the conventional rounded values.

**Web Mercator** applies the formulas of a sphere of radius 6378137 m to latitudes and longitudes of WGS 84. It is therefore
not conformal, and its scale is not that of a Mercator map of the ellipsoid: `ScaleAt` gives $h = \sec\varphi\cdot a/M$
along the meridian and $k = \sec\varphi\cdot a/N$ along the parallel, with the radii of curvature $M$ and $N$. At the equator
$h \approx 1.0067$ while $k = 1$.

**UPS** uses the polar stereographic projection of the ellipsoid with scale 0.994 at the pole; `AzimuthalProjection` accepts an
ellipsoid for this case.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#ReadySystems)]

## Grid files (NTv2)

Authorities publish shifts that vary from place to place as grid files in the NTv2 format (`.gsb`). `Ntv2Grid.Read` reads
one from a stream; it is a `DatumShift` like any other. The file is not part of this module: obtain it from its publisher and
observe the terms of use.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#GridShift)]

- Both byte orders; shifts in seconds of arc; longitudes in the file count positive to the west.
- Of the grids that contain a point the one with the smallest cells is used, with bilinear interpolation. A point outside all
  grids gives `OutsideGrid` and no position, never an unshifted point.
- The way back solves $s + \Delta(s) = t$ by iteration.
- The format does not say in which unit its accuracies are: `GridAccuracyUnit` states it. Where the file has none,
  `accuracyWhereUnstated` is required. A second of arc is counted as 31 m.
- The semi-major axes in the file have to match the two datums. Lengths and counts are checked, nodes are read in blocks and
  limited to 20 million; a damaged or cut-off file raises `InvalidDataException`.

## Notations

`SexagesimalAngle` writes and reads decimal degrees, degrees and minutes, and degrees, minutes and seconds, with hemisphere
letters; rounding carries, so there is never 60". `MgrsSquare` is the square of the Military Grid Reference System that
contains a position, truncated, not rounded: UTM with the exceptions around Norway and Svalbard from 80° S to 84° N, the
polar letters beyond. It has a south-west corner, corners and a centre as grid positions, and is read back with `Parse`.
`GeohashCell` is a geohash with its exact bounds.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Notations)]

## Local frames

A `LocalFrame` at a point gives targets as `EastNorthUp` or `NorthEastDown` coordinates and, with `LookAt`, their azimuth
(clockwise from north), elevation and slant range. `ToGeocentric` is the way back. Targets may be positions of any system on
the datum of the origin; another datum is refused.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#LocalFrame)]

## Rounded results

Distances, bearings, coordinates and scales are roundings to the asked `digits`. They are marked as approximations and print
as decimals after `≈`; value and equality are those of the rounded fraction. Exact values keep their fraction.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#ApproximateText)]

## Layered earth

`LayeredEarth.Of` takes flat layers with thickness, P speed and S speed over a half space. `Direct`, `Reflected` and
`HeadWave` give travel times with their ray parameter, `CrossoverDistance` the distance beyond which the head wave arrives
first. Direct wave, head wave and the reflection from the first interface are exact; a reflection through several layers
is solved numerically to the requested digits. A speed that does not grow with depth means that there is no head wave, and
that is an answer (`ArrivalStatus.NoCriticalRefraction`). `TwoLayerFit.Of` goes back from picks to thickness and speeds,
exactly for exact data and by least squares otherwise.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Layers)]

## Earthquakes

`Epicentre` gives the distance from the delay between S and P wave and locates a source in the plane from distances or
from arrival times with the origin time, exactly where the data are consistent and by least squares with residuals
otherwise. Stations on one line cannot tell a place from its mirror image: both are returned
(`EpicentreStatus.Ambiguous`), also when noisy data are fitted by least squares. `ElasticMedium` converts between moduli, density and speeds. `SeismicSource` computes the
seismic moment $M_0 = \mu A D$ and the moment magnitude $M_w = \tfrac23(\log_{10}M_0 - 9.1)$ (IASPEI standard; Kanamori
1977, Hanks and Kanamori 1979), and the energy ratio $10^{1.5(M_1 - M_2)}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EarthExamples.cs#Epicentre)]

## Limitations and known issues

- The energy balance has no latitude, season or heat storage; where two equilibria touch, the stability is `Undecided`.
- Atmosphere layers assume constant gravity and dry air of one molar mass.
- Water waves are linear: no breaking, surface tension, currents or sloping bottom; `FromPeriod` refuses extreme ratios of
  period and depth.
- The transverse Mercator series on an ellipsoid covers $|\eta'| \le 1$, about 50° of longitude from the central meridian at
  the equator; points farther away are refused (`PointsOutsideAreRefused`).
- The sinusoidal and azimuthal projections are for spheres only, except the polar stereographic one.
- The distortion is not computed at a pole, except for azimuthal projections.
- There is no registry of coordinate systems beyond the ready-made ones, and no vertical datums: heights are ellipsoidal.
- A datum shift changes a height of zero like any other: the shifted height of a point given without one means nothing.
- Geodesics need a sphere or an oblate ellipsoid with $f \le 1/10$; rhumb lines and the way back from Cartesian coordinates
  need an oblate ellipsoid or a sphere (`MisuseIsRefused`).
- Geodesics, rhumb lines and `ToGeodetic` need numbers, no letters.
- Near a point where many paths meet, the azimuth is less sharply determined than the distance.
- Heights are ignored by geodesics, great circles and rhumb lines: they are on the surface.
- No areas of polygons on the ellipsoid.
- One published datum shift comes with the module (DHDN to ETRS89, 3 m). Its area of use is a bounding box, which also takes
  in neighbouring land and the former East Germany in part, where the parameters are not stated to hold.
- The rotation matrix of `HelmertShift` is the linearised one of the published conventions; it is meant for rotations of
  seconds of arc.
- `HelmertFit` weighs all points and coordinates equally and estimates no rates; `Accuracy` is the caller's statement, not a
  confidence bound.
- A datum shift works on ellipsoidal heights; a grid of vertical corrections is not applied.
- The ready-made systems do not check their areas of use: UTM, Gauss-Krueger, UPS and Web Mercator compute wherever the
  projection is defined, also far from the zone or beyond 84° or 85°.
- Web Mercator is the spherical formulas on ellipsoidal coordinates by definition; do not measure lengths or angles on it.
- Grid files: NTv2 only, shifts in seconds of arc, no grids of heights or velocities. The reading is tested with files built by
  the tests, not with every published file.
- MGRS: only the current lettering (WGS 84 and GRS 80 datums), no older lettering of other ellipsoids and no grid zone
  designation without a square. `Corners` are the corners of the grid square; near a zone border part of it lies in the
  next zone.
- Geohash has no neighbour search.
- Local frames are geometric: no refraction, no terrain, no visibility, and heights above the ellipsoid, not above sea level.
- `LayeredEarth` has flat, uniform layers: no dipping interfaces, velocity gradients, converted waves or attenuation.
- `FirstArrival` needs numbers; `TwoLayerFit` knows two layers only and wants the picks already sorted into direct and head wave.
- `Epicentre` works in a plane with one speed and a source at the surface: no depth, no travel-time tables. Without an
  exact solution the least squares search starts from many places (rings around the stations and the closed solutions of
  groups of three) and keeps the lowest minimum found; this is not a proof that no lower one exists. If the sum keeps
  falling towards infinity the result is `EpicentreStatus.NoSolution`.
