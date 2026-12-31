# Colour (AxiomSharp.Color)

Colour spaces, notations, pixel values and colour calculations with exact rational matrices. The package is
`AxiomSharp.Color`, the namespace `AxiomSharp.Colors` (so that it does not hide a type named `Color`, for example
`System.Drawing.Color`).

Every colour type is an immutable value generic over the number type: `Rational` is exact, `double` and `float` are fast.
With rational components, everything that is rational stays exact (matrices, HSL, HSV, HWB, CMYK, YCbCr, chromatic
adaptation, Lab to XYZ, Oklab to linear RGB). Roots, fifth powers and trigonometry are rounded to `digits` decimal places
(1 to 1000, default 30); `digits` has no effect on `double`.

## Colour spaces

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#Spaces)]

| Type | Components | From / to |
|---|---|---|
| `Srgb<T>` | encoded red, green, blue in $[0,1]$ | every type below |
| `LinearRgb<T>` | linear light | `Srgb`, `Xyz` (exact), `Oklab` |
| `Hsl<T>`, `Hsv<T>`, `Hwb<T>` | hue in degrees (`null` for grey), two fractions | `Srgb`, exact |
| `Cmyk<T>` | four fractions, $K = 1 - \max$ | `Srgb`, exact |
| `YCbCr<T>` | $Y' \in [0,1]$, $C_b, C_r \in [-\frac12, \frac12]$; BT.601, BT.709, BT.2020 weights | `Srgb`, exact |
| `Xyz<T>` | $Y = 1$ for white, white D65 or D50 | `LinearRgb`, `Lab` |
| `Lab<T>`, `Lch<T>` | CIE, $L$ from 0 to 100 | `Xyz`, `Srgb` |
| `Oklab<T>`, `Oklch<T>` | $L$ from 0 to 1 | `LinearRgb`, `Srgb` |

The matrix from linear sRGB to XYZ is solved from the chromaticities of the primaries (0.64, 0.33), (0.30, 0.60),
(0.15, 0.06) and the white (0.3127, 0.3290), so its first entry is $506752/1228815$ and white maps to white exactly.
`RgbSpace` does the same for Display P3, BT.2020 or your own primaries. Adaptation between D65 and D50 is Bradford with the
exact matrix.

The transfer curve is $C/12.92$ up to 0.04045 and $((C+0.055)/1.055)^{12/5}$ above. `SrgbTransfer.TryToLinear` answers
only where the value is rational, and `SrgbTransfer.LinearExpression` keeps the power as an expression:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#Transfer)]

Oklab uses the published matrices of its author. Each row of the cone matrix is divided by its sum (one sums to
0.9999999999) and the second matrix is the exact inverse of the published way back, so white is $(1, 0, 0)$ exactly; the
values differ from implementations with the rounded matrices only beyond the eighth decimal.

`DaylightLocus.Chromaticity(kelvin)` is the CIE daylight polynomial from 4000 K to 25000 K, exact for a rational
temperature. `Steps.Capture` records every conversion:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#Steps)]

## Notations

`CssColor` reads and writes CSS-like text: `#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa`, `rgb()`/`rgba()`, `hsl()`/`hsla()`,
`hwb()`, `lab()`, `lch()`, `oklab()`, `oklch()`, the 148 names and `transparent`. Numbers are read as exact rationals. It
implements `ISpanParsable<CssColor>` and `ISpanFormattable`; a `ColorFormatException` names the position of the first wrong
character.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#Notations)]

Writing rounds to six decimals (`"oklch:12"` asks for twelve), `"hex"` rounds to 8 bits. A conversion into an sRGB
notation throws if the colour is out of gamut; nothing is clipped silently.

## Pixel values

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#Pixels)]

- `Quantization` turns a value into a code of 1 to 16 bits and back. Full range is $\lfloor v(2^n-1) + \frac12 \rfloor$,
  limited (video) range $\lfloor (219v+16)2^{n-8} + \frac12 \rfloor$ and $\lfloor (224v+128)2^{n-8} + \frac12 \rfloor$ for colour
  differences. The result carries the value of the code and the exact error. A value outside the nominal range is an error.
- `PixelPacking`: `Rgba32` in the orders RGBA, BGRA, ARGB and ABGR (the first letter is the most significant byte of the
  number, not the first byte in memory), RGB565, RGB555 and 10-10-10-2.
- `PremultipliedAlpha`: with alpha $a$ only $a+1$ channel values survive the way there and back.

## Mixing, compositing and measures

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#Calculation)]

- `ColorMix.Mix` and `Gradient<T>` interpolate in any `MixSpace`; hue spaces take a `HuePath`, a grey end takes the hue of the
  other, and translucent colours are interpolated premultiplied by alpha.
- `Compositing.Composite` has the Porter-Duff operators and `Lighter`, exact for rational values.
- `Contrast` computes the WCAG 2 relative luminance and contrast ratio.
- `ColorDifference`: CIE76, CIE94 (graphic arts and textiles) and CIEDE2000.
- `Gamut.ReduceChroma` lowers the chroma of an OkLCh colour until it fits into sRGB, keeping lightness and hue.

## Whole images

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#Blocks)]

`ColorBlocks` converts spans into spans of the caller without allocating: sRGB bytes to linear light by table and back,
channel reordering (reversing all four bytes is vectorised), premultiplying RGBA bytes and sRGB to Oklab and back in
`float`. Each element has the value of the scalar method.

## ICC profiles

`IccProfile.Read` reads ICC profiles of versions 2 and 4 from bytes or a stream: header, tag table (tags may share a data
block) and the types `XYZ`, `curv`, `para`, `sf32`, `text`, `desc` and `mluc`. Numbers of the format are exact rationals.
Tags of other types are kept as raw bytes (`IccRawData`), and a damaged Unicode name in a `desc` tag is left out. Input is checked before anything is allocated; a damaged file
gives an `IccFormatException` with the tag and the byte offset. `Write` produces the same bytes for the same profile, with
a profile ID (MD5) from version 4 on; `IccProfile.Read(p.Write())` equals `p`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#IccWriteAndRead)]

`IccDevice` is the colour part of a matrix or gray profile: curves, matrix and media white. It comes from a profile
(`profile.ToDevice()`), from a colour space and a curve (`IccDevice.From`, `IccDevice.Gray`) or ready made (`Srgb`,
`DisplayP3`, `AdobeRgb`), and `To` connects two of them. With linear light $L = (f_R(r), f_G(g), f_B(b))$ the connection
space is $XYZ = M L$, and the conversion is $L' = M_2^{-1}(k M_1 L + o)$ followed by the inverse curves. $M_1$, $M_2$ are
exact. Curves stay exact where the result is rational (tables are interpolated linearly, whole exponents); other powers are
computed to `digits`. `ToRgbSpace`, `ToXyz` and `ToSrgb` lead back to the types of the module, adapted to D65 by default.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#IccConvert)]

The relative colorimetric intent maps the media white of the source onto that of the destination; the absolute intent keeps
the measured colours, $XYZ_{abs} = XYZ \cdot W_{media} / W_{D50}$. Matrix profiles have only one transform, so perceptual and
saturation behave like relative colorimetric. Black point compensation is an option:
$XYZ' = k\,XYZ + (1 - k) W$ with $k = (1 - Y_{dst}) / (1 - Y_{src})$, where the black points are the neutral colours of the
luminance of device black, at most that of $L^* = 50$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/ColorExamples.cs#IccIntents)]

An inverse curve takes the smallest input that reaches the value; values below the curve give 0, above it 1. Decreasing and
constant curves have no inverse and are refused.

Spans of `byte`, `ushort`, `float` and `double` are converted in `double` with tables prepared once per transform. Measured
against the exact conversion between sRGB, Display P3 and Adobe RGB: `byte` and `ushort` give the rounded exact values,
`float` differs by less than $10^{-6}$ and `double` by less than $10^{-12}$. A value within about $10^{-15}$ of a rounding
boundary may still round the other way.

## Limitations and known issues

- HSL, HSV, HWB and CMYK need an sRGB colour inside $[0,1]$; use `Clip` or chroma reduction first.
- CMYK is the textbook formula. No ink profiles or printing are involved.
- ICC: only matrix and gray profiles can be converted. Profiles with lookup tables (`A2B0`, `B2A0`, `mft1`, `mft2`, `mAB`,
  `mBA`; printers, CMYK), device links, abstract and named colour profiles are read and their tags listed, but
  `ToDevice` refuses them with the reason (`IccDevice.Refusal`). A profile that has tables and a matrix is refused too.
- ICC: a profile holds numbers with 16 fractional bits, so a written profile differs slightly from its `RgbSpace`, and a
  version 2 profile stores parametric curves as tables of 1024 entries. `Write` refuses numbers that the format cannot hold.
- ICC: the parametric sRGB curve takes its power branch at the knee itself and differs there from `SrgbTransfer` by $2.3 \cdot 10^{-9}$.
- ICC: other engines may apply black point compensation to perceptual and saturation conversions of version 4 profiles on
  their own; here it is applied only when asked for.
- ICC: exponents of curves are limited to 64, files to 64 MiB and 1024 tags.
- Integer component types are rejected.
- Of the block conversions only the byte reversal and the table lookups are tuned; there is no SIMD path for Oklab, no
  multi-threading and no planar or subsampled video frames.
- Chroma reduction bisects: the result is on a gamut boundary, not necessarily the outermost one along that hue.
- Notations are stricter than CSS: values outside their range are errors instead of being clamped, and `none`, `calc()`,
  `color()`, relative colours and hue in radians are not read.
- Only the daylight locus is offered for colour temperature; the Planck locus needs the tabulated colour matching functions.
- Lab values carry their white (D65 or D50); other whites are only available through `ColorMatrix`.
- `RgbSpace` gives the matrices; the typed `Srgb<T>` and `LinearRgb<T>` always mean sRGB primaries.
