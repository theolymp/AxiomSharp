# NumberSystems.Conversion

`AxiomSharp.NumberSystems.Conversion` represents numbers in positional (polyadic) number systems of any base
from 2 to 36 and in binary coded decimal (BCD), converts between them, writes integers as Roman numerals and models
binary and decimal floating-point machine numbers (IEEE 754 formats) with correctly rounded arithmetic.

## Namespaces

```csharp
using AxiomSharp.NumberSystems.Conversion;  // PolyadicNumber, BCDNumber, RomanNumeral, FloatFormat, MachineNumber,
                                            // DecimalFloatFormat, DecimalMachineNumber
using AxiomSharp.Core.NumberSystems;        // Rational (the exact value)
```

| Type | Content |
|---|---|
| <xref:AxiomSharp.NumberSystems.Conversion.PolyadicNumber> | digits in base $B$, optionally with fractional digits and a sign; an `Expression` constant |
| <xref:AxiomSharp.NumberSystems.Conversion.BCDNumber> | decimal digits, each encoded in 4 bits |
| <xref:AxiomSharp.NumberSystems.Conversion.NumberSystemConverter> | conversion helpers and a round-trip check |
| <xref:AxiomSharp.NumberSystems.Conversion.RomanNumeral> | the integers 1 to 3999 as Roman numerals |
| <xref:AxiomSharp.NumberSystems.Conversion.FloatFormat>, <xref:AxiomSharp.NumberSystems.Conversion.MachineNumber> | sign / exponent / fraction bit fields and rounding |
| <xref:AxiomSharp.NumberSystems.Conversion.DecimalFloatFormat>, <xref:AxiomSharp.NumberSystems.Conversion.DecimalMachineNumber> | decimal32/64/128: coefficient and exponent, BID and DPD encodings |

## Positional number systems

### Definition

Let $B \in \mathbb{N}$, $B > 1$, be the base. Every natural number $a$ has a unique polyadic representation

$$
a = a_n B^n + a_{n-1} B^{n-1} + \dots + a_1 B + a_0 = \sum_{k=0}^{n} a_k B^k, \qquad a_k \in \{0, 1, \dots, B-1\},
$$

and a real number with $m$ fractional digits is written in fixed-point form

$$
a = \pm\sum_{k=-m}^{n} a_k B^k .
$$

Common bases are $B = 2$ (dual), $8$ (octal), $10$ and $16$ (hexadecimal, digits $0$-$9$, $A$-$F$). The
`PolyadicNumber` stores `Base`, the `Digits`, the number of fractional digits `FractionalDigits` and the sign
`IsNegative`. **Digits are stored least significant first**, with the fractional digits at the lowest indices:
`Digits[k]` has the weight $B^{k - \text{FractionalDigits}}$. `ToRational()` evaluates exactly the sum above as a
`Rational`; `ToDecimal()` is the same value as `double`.

### Converting from base 10

`FromDecimal` implements the standard conversion rule:

* **Integer part:** repeated division by $B$; the remainders are the digits $a_0, a_1, \dots$ (the first
  remainder is $a_0$); stop when the quotient is 0. This is exact for every integer (`FromInteger` accepts a `BigInteger`).
* **Fractional part:** repeated multiplication by $B$; the integer parts of the products are the digits
  $a_{-1}, a_{-2}, \dots$; stop when the product is an integer or after `maxFractionalDigits` digits (default 10),
  then round the last digit to nearest.

The example $(43.375)_{10} = (101011.011)_2$ reproduces exactly:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberSystemsExamples.cs#PositionalConversion)]

`ToString()` prints the base in brackets followed by the digits (letters `A`... for digits above 9), most
significant digit first, a leading `-` for negative numbers and a `.` before the fractional digits. For bases above
36 the digits are written in decimal and separated by `:`. `PolyadicNumber.Binary`, `Octal` and `Hexadecimal` are shortcuts
for `FromDecimal(value, 2 | 8 | 16)`. A `double` is converted as the exact binary fraction it is.

### Parsing and changing the base

`Parse(text, base)` accepts the digits `0`-`9` and `A`-`Z` (case-insensitive, bases 2 to 36), an optional sign and an
optional decimal point. `ToBase`, `ToBinary`, `ToOctal` and `ToHexadecimal` convert to another base:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberSystemsExamples.cs#ParseAndConvertBases)]

The conversion works on the exact value. A fraction terminates in base $B'$ exactly when its denominator
(in lowest terms) has only prime factors that divide $B'$: $(0.011)_2 = \tfrac38 = (0.375)_{10}$ is exact, whereas
$\tfrac1{10}$ has no finite binary expansion. In that case `ToBase` rounds to as many digits as carry at least the
precision of the source, $\lceil m \ln B / \ln B' \rceil$ for $m$ source digits (the smallest $k$ with $B'^k \ge B^m$, found
in integer arithmetic); pass `maxFractionalDigits` to choose
the length yourself.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberSystemsExamples.cs#ExactConversion)]

`NumberSystemConverter.Convert` is the same as `ToBase`, `ConvertToAllStandardBases(n)` returns the bases 2, 8,
10 and 16 as a dictionary, and `ValidateRoundtrip(n, b1, b2)` checks that $n \to b_1 \to b_2 \to 10$ gives $n$
back.

A `PolyadicNumber` is also an <xref:AxiomSharp.Core.Expressions.Expression> (a constant without variables), so
it can be used inside expression trees; its `Evaluate` returns the exact value as a `Rational`.
Equality (`==`, `Equals`, `GetHashCode`) compares the *representation* (base, sign, digits), so
$(1010)_2 \ne (A)_{16}$ although both have the value 10 (also `Digits` with leading zeros differ); compare `ToRational()`
for equality of values. `ToDecimal()` returns a `double` (rounded beyond $2^{53}$); `ToRational()` is the exact value.

## Binary coded decimal

BCD represents each decimal digit by its 4-bit binary value:
the number $125$ is $0001\ 0010\ 0101$, whereas its dual representation is $1111101$. Only the digits
$0 \dots 9$ are valid, so a 4-bit group above $1001$ is not a BCD digit.

`BCDNumber.FromDecimal(long)` and `ToDecimal()` convert from and to integers; `ToBinary()` returns the bit
pattern as a base-2 `PolyadicNumber` (with the usual least-significant-first `Digits`, so `ToString()` prints
`[2]000100100101` and `ToRational()` is $293$) and `FromBinary` reads the bits of such a number in groups of four,
from the least significant bit (zero-padded), and rejects groups above 9. So `FromBinary(Binary(6))` is the digit $6$
($110_2 = 0110$):

A BCD number also has a sign and a fixed number $f$ of fractional digits: digits $d_0 \dots d_{n-1}$ (most significant
first) have the value $(-1)^s \sum_i d_i\, 10^{\,n-1-i-f}$. `FromDecimal(decimal)` keeps the digits and scale of a `decimal`
($-12.50$: digits $1250$, $f = 2$), `FromRational(r, f)` accepts exactly the rationals whose denominator divides $10^f$, and
`ToRational()` is the exact value. `ToPackedString()` writes the packed decimal format: the digit nibbles followed by a sign
nibble $1100$ (C, $+$) or $1101$ (D, $-$), with a leading $0000$ to fill whole bytes; `FromPacked` reads it back.
`ToBinary()` and `ToDecimal()` are for integers only.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberSystemsExamples.cs#BcdEncoding)]

## Roman numerals

The symbols are $I = 1$, $V = 5$, $X = 10$, $L = 50$, $C = 100$, $D = 500$, $M = 1000$. Symbols are written from the
largest to the smallest and added; a smaller symbol directly before a larger one is subtracted, which is allowed only
for $IV, IX, XL, XC, CD, CM$. $I, X, C, M$ may repeat at most three times, which covers $1 \dots 3999$. Larger numbers
use the bar (vinculum), which multiplies by $1000$: $n = 1000\,t + r$ with $4 \le t \le 3999$ and $0 \le r \le 999$ is written
$\overline{T}\,R$ with the numerals $T$ of $t$ and $R$ of $r$, e.g. $\overline{XIV}CD = 14\,400$, up to $3\,999\,999$ (a double bar for millions is not a settled convention and is not used); the bar is the
combining overline U+0305 after every barred symbol (`RomanNumeral.Bar`). Zero is $N$ (*nulla*). `ToString()` writes the
canonical spelling by the greedy rule "always take the largest symbol that still fits"; `Parse` accepts exactly these
spellings (case-insensitive) and rejects `IIII`, `VX`, `MMMM` or a barred $\overline{III}$ (3000 is $MMM$).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberSystemsExamples.cs#RomanNumerals)]

## Floating-point machine numbers

A binary floating-point format has $1$ sign bit $s$, $k$ exponent bits and $m$ fraction bits ($f$ is the fraction read as an integer).
With the bias $b = 2^{k-1} - 1$ and the stored exponent $e$:

$$
\text{normal } (0 < e < 2^k - 1):\ (-1)^s \left(1 + \frac{f}{2^m}\right) 2^{e - b}, \qquad
\text{subnormal } (e = 0):\ (-1)^s \frac{f}{2^m}\, 2^{1 - b},
$$

and $e = 2^k - 1$ encodes $\pm\infty$ ($f = 0$) and NaN ($f \ne 0$). `FloatFormat` describes a format
(`Half` $=(5,10)$, `Single` $=(8,23)$, `Double` $=(11,52)$, `BFloat16` $=(8,7)$) and offers `Bias`, `Epsilon`
$= 2^{-m}$ (the gap between $1$ and the next number) and `UnitRoundoff` $= 2^{-m-1}$.

`MachineNumber.Round(x, format)` rounds an exact `Rational` to the nearest representable number, ties to even; the
relative error is at most the unit roundoff, values beyond the largest finite number become $\pm\infty$ and tiny values pass
through the subnormal numbers to zero. `Round(x, format, mode)` takes one of the IEEE 754 rounding directions
`RoundingMode.NearestEven`, `NearestAway`, `TowardZero`, `TowardPositive` and `TowardNegative`: with $x^-$ and $x^+$ the
neighbouring representable numbers ($x^- \le x \le x^+$), the directed modes return $x^+$, $x^-$ or the one of smaller
magnitude, and overflow gives $\pm\infty$ only where the mode rounds away from zero (otherwise $\pm$`MaxValue`).

The operators `+ - * /` and `Add`, `Subtract`, `Multiply`, `Divide`, `Sqrt` and `FusedMultiplyAdd` (each with an optional
rounding mode) compute the exact result and round once, which is what IEEE 754 requires of these operations; for
$\sqrt a$ with $a = N/4^k$ the integer root $S = \lfloor\sqrt N\rfloor$ decides: $\sqrt a$ is either the binary fraction $S/2^k$
($S^2 = N$) or irrational and then rounds like $(2S+1)/2^{k+1}$, once $2^{-k}$ is finer than the spacing of the representable
numbers and their midpoints. `FusedMultiplyAdd(a, b, c)` $= \operatorname{round}(ab + c)$ keeps the low part of the product
that a separate multiplication would lose. The special operands follow the standard:

$$
x \pm \text{NaN} = \text{NaN}, \quad \infty - \infty = 0 \cdot \infty = \tfrac{0}{0} = \tfrac{\infty}{\infty} = \text{NaN}, \quad
\tfrac{x}{0} = \pm\infty \ (x \ne 0), \quad \tfrac{x}{\infty} = \pm 0, \quad \sqrt{-x} = \text{NaN} \ (x > 0), \quad \sqrt{-0} = -0 .
$$

Products and quotients have the exclusive or of the operand signs (also for zeros and infinities). An exact zero sum is
$+0$, or $-0$ when rounding toward $-\infty$, and $(-0) + (-0) = -0$; a non-zero result that underflows to zero keeps its
sign. The sum of two zeros of the same sign keeps that sign ($x + x = x$, also when rounding toward $-\infty$). Unary `-` and
`Abs` only change the sign bit. `ToRational()` gives the exact stored value, `ToBitString()` the three
bit fields.

Three further IEEE 754 operations round to integers. With $[t]$ the integer nearest to $t$ (ties to even),

$$
\operatorname{remainder}(a, b) = a - b\,n, \qquad n = \left[\tfrac{a}{b}\right], \qquad |\operatorname{remainder}(a, b)| \le \tfrac{|b|}{2},
$$

so $\operatorname{remainder}(7.5, 2) = 7.5 - 2 \cdot 4 = -0.5$ and $\operatorname{remainder}(5, 2) = 5 - 2 \cdot 2 = 1$. The result
is a multiple of the spacing of the smaller operand and at most $|b|/2$ in magnitude, hence always representable: `Remainder`
is exact and takes no rounding mode. A zero remainder has the sign of $a$; it is NaN for infinite $a$ or $b = 0$, and $a$ for an
infinite $b$. `RoundToIntegral(a, mode)` rounds to an integer in the same format (in the given direction, a zero result keeps the
sign of $a$, so $-0.3 \to -0$), and `ConvertToInteger(a, mode)` returns that integer as a `BigInteger`, or `null` for NaN and
infinities (the invalid-operation case of the standard).

The model has one quiet NaN per format: there are no NaN payloads, no signalling NaN and no exception flags (an invalid
operation simply yields NaN, or `null` for `ConvertToInteger`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberSystemsExamples.cs#MachineNumbers)]

## Decimal floating-point formats

### Values, precision and exponent range

A decimal format of $k$ bits ($k$ a multiple of 32) stores a sign $s$, an integer coefficient $c$ and a quantum exponent $q$:

$$
x = (-1)^s \cdot c \cdot 10^{q}, \qquad 0 \le c \le 10^{p} - 1, \qquad q_{\min} \le q \le q_{\max},
$$

with the precision $p = 9k/32 - 2$ digits, $w = k/16 + 4$ exponent continuation bits, $e_{\max} = 3 \cdot 2^{w-1}$,
$e_{\min} = 1 - e_{\max}$, $q_{\min} = e_{\min} - p + 1$, $q_{\max} = e_{\max} - p + 1$, and the stored exponent $E = q + b$ with
the bias $b = e_{\max} + p - 2$:

| Format | $k$ | $p$ | $e_{\max}$ | $b$ | $q_{\min}$ | $q_{\max}$ | largest number |
|---|---|---|---|---|---|---|---|
| `Decimal32` | 32 | 7 | 96 | 101 | $-101$ | 90 | $9.999999 \cdot 10^{96}$ |
| `Decimal64` | 64 | 16 | 384 | 398 | $-398$ | 369 | $(10^{16}-1) \cdot 10^{369}$ |
| `Decimal128` | 128 | 34 | 6144 | 6176 | $-6176$ | 6111 | $(10^{34}-1) \cdot 10^{6111}$ |

A number is normal when $|x| \ge 10^{e_{\min}}$ and subnormal below (then $c$ has fewer than $p$ digits; the smallest positive
number is $10^{q_{\min}}$). `DecimalFloatFormat` describes a format (`Decimal32`, `Decimal64`, `Decimal128` or `new(k)` up to
$k = 256$) with `Precision`, `Emax`, `Bias`, `MinQuantum`, `MaxQuantum`, `Epsilon` $= 10^{1-p}$ and `UnitRoundoff`
$= \tfrac12 10^{1-p}$. .NET's `System.Decimal` is not one of these formats: it has a 96-bit binary coefficient, a scale of
$0 \dots 28$ and no infinities or NaN.

Unlike a binary format, a value has several representations, its *cohort*: $1.2 = 12 \cdot 10^{-1} = 120 \cdot 10^{-2}$.
`DecimalMachineNumber` keeps `Coefficient` and `Exponent` separately; `ToString()` shows the representation
(`1.20` has three digits; $q > 0$ and tiny values are written as `1.2E+3`), equality compares the representation and
`ToRational()` the exact value. `Parse` reads decimal strings and keeps their exponent whenever the value is representable with it.

### Rounding and the preferred exponent

`DecimalMachineNumber.Round(x, format, mode)` rounds an exact `Rational`. With $e = \lfloor \log_{10} |x| \rfloor$ the exponent
$q = \max(e - p + 1,\ q_{\min})$ allows at most $p$ digits, and $c = |x| / 10^{q}$ is rounded to an integer in one of the five
rounding directions (`NearestEven`, `NearestAway`, `TowardZero`, `TowardPositive`, `TowardNegative`, as for the binary
formats); a carry to $c = 10^{p}$ becomes $10^{p-1}$ with $q + 1$. Overflow ($q > q_{\max}$) gives $\pm\infty$ or
$\pm$`MaxValue` depending on the direction, and tiny values pass through the subnormal numbers to a signed zero. An **exact**
result is moved within its cohort to the exponent closest to the *preferred exponent* of the operation:

$$
q(a \pm b) = \min(q_a, q_b), \quad q(a b) = q_a + q_b, \quad q(a / b) = q_a - q_b, \quad
q(\sqrt a) = \lfloor q_a / 2 \rfloor, \quad q(a b + c) = \min(q_a + q_b,\ q_c),
$$

so $1.0 + 1.00 = 2.00$, $1.20 \cdot 3.0 = 3.600$ and $1.00 / 4 = 0.25$; an inexact result always has $p$ digits ($1/3 = 0.3333333$
in decimal32). `+ - * /`, `Add`, `Subtract`, `Multiply`, `Divide`, `FusedMultiplyAdd` and `Sqrt` compute the exact result and round
once; special operands, signed zeros and invalid operations follow the binary rules above (with $x / \infty = \pm 0 \cdot 10^{q_{\min}}$).
`Sqrt` writes $a = N / 100^{k}$ with $S = \lfloor \sqrt N \rfloor$: $\sqrt a$ is $S/10^k$ ($S^2 = N$) or irrational, and once
$10^{-k}$ divides the half spacing $\tfrac12 10^{q}$ at every possible result exponent $q$, $(2S+1)/(2 \cdot 10^{k})$ rounds like
$\sqrt a$. `Quantize(a, b)` rounds $a$ to the exponent of $b$ ($2.17 \to 2.2$ for $b = 0.1$; NaN if more than $p$ digits would be
needed), and `Remainder`, `RoundToIntegral` (exponent $\max(q, 0)$) and `ConvertToInteger` are the decimal counterparts of the
binary operations.

NaNs carry a payload below $10^{p-1}$ and are quiet or signalling: an operation returns a signalling NaN operand as a quiet NaN
with the same payload, otherwise the first quiet NaN operand; an invalid operation returns the quiet NaN without payload.
As for the binary formats, exceptions are not signalled by flags.

### Conversions between binary and decimal

`FromMachineNumber(m, format, mode)` (and `FromDouble`) rounds the exact binary value $m$ to the decimal format,
`ToMachineNumber(binaryFormat, mode)` (and `ToDouble`) rounds the exact decimal value to the binary format, and `ToFormat` changes
between decimal formats. Each is a single correct rounding of the exact `Rational`; signed zeros, infinities and NaN are kept.
The double nearest to $0.1$ is $0.1000000000000000055511151231257827\ldots$, so it becomes $1000000000000000 \cdot 10^{-16}$ in
decimal64 and $1000000000000000055511151231257827 \cdot 10^{-34}$ in decimal128, which converts back to the same double.

### Encodings

The $k$ bits are the sign, a combination field of $w + 5$ bits and a trailing significand of $t = 15k/16 - 10$ bits.
Infinity has a combination field starting with $11110$, NaN with $11111$ (the next bit set for a signalling NaN, the payload in
the trailing significand). For finite numbers IEEE 754 defines two encodings of $c$, both available as $k$-bit integers:

* **BID** (binary integer decimal, `ToBid` / `FromBid`): if $c < 2^{t+3}$ the sign is followed by the $w+2$ bits of $E$ and the
  $t+3$ bits of $c$; otherwise by $11$, the bits of $E$ and the low $t+1$ bits of $c = 100_2 \cdot 2^{t+1} + \text{low}$. A coefficient
  above $10^{p}-1$ is *non-canonical* and decodes as $0$ (decimal128 never needs the second form).
* **DPD** (densely packed decimal, `ToDpd` / `FromDpd`): the 5-bit combination field holds the two leading bits $E_1 E_0$ of $E$ and
  the leading digit $d_0$, as $E_1 E_0\, d_0$ (three bits) for $d_0 \le 7$ and as $1\,1\,E_1 E_0\, d_0 \bmod 2$ for $d_0 \in \{8, 9\}$;
  then follow the remaining $w$ bits of $E$ and the other $p - 1$ digits in groups of three, each packed into a 10-bit declet
  (`EncodeDeclet`, `DecodeDeclet`; the 24 non-canonical declets decode to valid digits).

For $1 = 1 \cdot 10^{0}$ ($E = b$) this gives the BID patterns `0x32800001`, `0x31C0000000000001` and
`0x30400000000000000000000000000001`, and `0x22500001` in DPD for decimal32.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/NumberSystemsExamples.cs#DecimalMachineNumbers)]

## Exact vs. approximate

| Exact | Approximate / lossy |
|---|---|
| `FromDecimal(long, base)`, `FromInteger`, `Parse`, `ToRational()`, `Evaluate()` | `ToDecimal()` returns a `double` |
| `ToBase` for integers and for fractions that terminate in the target base | `ToBase` and `FromDecimal(double, ...)` for fractions that do not terminate: rounded to nearest |
| `BCDNumber` conversions (integer arithmetic on `long`) | |
| `RomanNumeral`, `MachineNumber.ToRational()`, `DecimalMachineNumber.ToRational()`, BID/DPD encodings | `MachineNumber.Round`, `DecimalMachineNumber.Round` and the conversions between formats (round to the format, by definition) |

## Limitations and known issues

No open limitations: binary and decimal machine numbers cover the IEEE 754 formats, encodings, rounding directions and the
correctly rounded operations described above; exception flags are deliberately not modelled.

## See also

* <xref:AxiomSharp.NumberSystems.Conversion.PolyadicNumber>, <xref:AxiomSharp.NumberSystems.Conversion.BCDNumber>
* [Core](core.md) - `Rational`, `Expression` and the decimal fixed-point types
* [Logic](logic.md) and [Sets](sets.md) - the rest of the logic, sets and number systems area
