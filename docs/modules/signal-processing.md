# Signal Processing

`AxiomSharp.SignalProcessing` is the module for discrete-time signals and digital filters. Sequences and filters are exact over $\mathbb{Q}$:
**convolution and correlation**, **moving averages and differences**, the bridge to the **z-transform**, **digital filters** with exact
difference-equation evaluation, impulse and step responses, poles and zeros and the **Jury stability test**, and the exact squared magnitude as a
rational function of $\cos\omega$. Designs that need irrational numbers are computed in rational arithmetic to any number of digits (`digits`, default 30):
**window functions**, **FIR design** by windowed sinc, **Butterworth**, **Chebyshev** (types I and II) and **elliptic** (Cauer) low-, high-, band-pass and band-stop filters, the **discrete Fourier transform**
(exact for up to 128 points), the **FFT**, the **Hilbert transform**, **multirate** processing (exact, polyphase resampling), **power spectral density**
estimates (periodogram and Welch), **orthogonal wavelets** (Haar and Daubechies-4, multi-level), **biorthogonal wavelets** (exact lifting, including the CDF 5/3), **wavelet packets** and **LMS, NLMS, RLS, gradient and least-squares lattice adaptive filters**.
Operations report worked steps (`Steps.Capture`).

```csharp
using AxiomSharp.SignalProcessing;
```

## Sequences

`Sequence` is a finite causal sequence $x[0], \dots, x[N-1]$ of exact rationals, zero elsewhere. It is the coefficient list of the polynomial
$X(w) = \sum_k x[k]\,w^k$ in $w = z^{-1}$ (`ToPolynomial`, `Sequence.FromPolynomial`), so the convolution

$$
(x * y)[n] = \sum_k x[k]\,y[n-k]
$$

is the product of the polynomials: `x * y` has length $N + M - 1$. The cross-correlation $r[\ell] = \sum_n x[n+\ell]\,y[n]$ is the convolution with the reversed
$y$ (`Correlate`; index $m$ belongs to the lag $\ell = m - (M-1)$), and `AutoCorrelate` has the energy $\sum x[n]^2$ in the middle.
The length-preserving filters `MovingAverage(W)`, `Difference(order)` and `Cumulate()` assume zero input before $n = 0$; `Cumulate` inverts `Difference`.
`ZTransform()` returns $X(z) = \sum_k x[k]\,z^{-k}$ as an expression.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Sequences)]

`Signal.Convolve`, `Correlate`, `MovingAverage`, `Difference` and `Cumulate` do the same for `double` spans; the convolution is vectorised with
`TensorPrimitives`. Lengths are limited to $2^{20}$ (and the exact convolution to $2^{24}$ products) and exceeding a limit throws.

## Digital filters

A causal linear time-invariant filter is the difference equation

$$
y[n] = \sum_{k=0}^{M} b_k\,x[n-k] - \sum_{k=1}^{N} a_k\,y[n-k],
\qquad
H(z) = \frac{b_0 + b_1 z^{-1} + \dots + b_M z^{-M}}{1 + a_1 z^{-1} + \dots + a_N z^{-N}}.
$$

`DigitalFilter.Of([b0, b1, ...], [1, a1, ...])` takes the coefficients in ascending powers of $z^{-1}$; `Fir`, `MovingAverage(W)` and
`From(expression)` (a rational function of `z`) are shortcuts. The constructor cancels common factors exactly and normalises $a_0 = 1$;
series `f * g` and parallel `f + g` connections work as operators.

* `Apply(x)` filters exactly in direct form II transposed (rational input gives rational output); `Apply` of a `double` span runs the same recursion in floating point.
* `ImpulseResponse(count)` and `StepResponse(count)` give the first samples; `ImpulseResponse(n)` and `StepResponse(n)` with a variable give the closed form
  by the inverse z-transform of the Calculus module (partial fractions of $H(z)$ resp. $H(z)\,z/(z-1)$).
* `Poles` and `Zeros` are the roots of $z^N A(z^{-1})$ and $z^N B(z^{-1})$ with multiplicity, exact where `PolynomialRoots` has an exact form.
* `IsStable` and `Jury()` decide stability exactly (next section). `DcGain` is $H(1)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Filter)]

### The Jury criterion

For $P(z) = a_n z^n + \dots + a_0$ with $a_n > 0$ all roots lie strictly inside the unit circle exactly when

$$
P(1) > 0,\qquad (-1)^n P(-1) > 0,\qquad |a_0| < a_n,
$$

and, for $n \ge 3$, $|b_0| > |b_{n-1}|$ for the row $b_k = a_0 a_k - a_n a_{n-k}$ and the same inequality for each following row built from it by the same rule
(the Jury table, $n - 2$ rows in all). `Jury.Analyze(polynomial)` evaluates these inequalities over $\mathbb{Q}$ and lists each as a `JuryCondition`.
When one fails the class is `Stability.Marginal` (no root outside, simple roots on the circle: bounded but not decaying) or `Stability.Unstable`
(a root outside, or a repeated root on the circle), decided exactly, without numerical roots. A root on the circle satisfies $1/z = \bar z$, so all of them are
roots of $G = \gcd(P, z^n P(1/z))$, with their multiplicity. The class is marginal exactly when $G$ is not constant and squarefree, all its roots lie on the circle
and all roots of $P/G$ lie inside. For the middle condition the roots $\pm1$ are removed, the rest is written as $z^m Q(z + 1/z)$, and a Sturm sequence
must count $m$ roots of $Q$ in $(-2, 2)$. For $z^2 - \tfrac32 z + \tfrac12 = (z-1)(z-\tfrac12)$ the condition $P(1) > 0$ fails with $P(1) = 0$ and the
root $1$ lies on the circle, so the class is marginal.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Jury)]

### Frequency response

With $\omega$ in radians per sample, $|P(e^{-j\omega})|^2 = r_0 + 2\sum_{k \ge 1} r_k \cos k\omega$ where $r_k = \sum_i p_i p_{i+k}$, and
$\cos k\omega = T_k(\cos\omega)$ with the Chebyshev polynomial $T_k$. `MagnitudeSquared()` therefore returns $|H(e^{j\omega})|^2$ as an exact
rational function of $c = \cos\omega$ (`CosineRational`: `Numerator`, `Denominator`, `Evaluate(c)`, `ToExpression()`).
For the moving average $y[n] = (x[n] + x[n-1])/2$: $r_0 = \tfrac12$, $r_1 = \tfrac14$, so $|H|^2 = \tfrac12 + \tfrac12 c = \tfrac{1 + c}{2}$.
`ResponseAt(omega, digits)` gives the complex $H(e^{j\omega})$ with rational parts and `FrequencyResponse(points, digits)` samples magnitude and phase on
$[0, \pi]$; the forms without `digits` are floating point.

### Real-time recursions

`filter.ToRecursion<T>()` compiles the difference equation into a
[`CompiledRecursion<T>`](../articles/compiled-functions.md#recursions) in transposed direct form II,
$y = b_0 x + s_1$, $s_i' = s_{i+1} + b_i x - a_i y$, for sample-by-sample or block processing without allocation. A
`FilterSections` design (Butterworth, Chebyshev, elliptic, equaliser) becomes the cascade of its sections, which is less sensitive
to rounding at higher orders; radicals in its coefficients are rounded once, without a detour through `ToFilter(digits)`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#FilterRecursion)]

## Fixed-point filters

`ToFixedPoint` turns a `DigitalFilter`, or the `FilterSections` of a design, into the exact model of its fixed-point
implementation: a cascade of direct form I sections with rounded coefficients, one exact accumulator and one rounding and
overflow step per section. Word lengths, fraction bits, rounding and overflow are stated, never chosen silently. `ToVerilog`,
`ToVhdl` and `ToTestBench` write the same arithmetic; the bench compares every output bit.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#FixedPoint)]

* `CoefficientError`, `Quantized` and `IsStable` describe what rounding the coefficients did.
* `SectionBounds` and `PeakBound` bound the results for every input of the format. For a section without recursion that follows
  only such sections the bound is attained: $\sum_k b_k x_k$ with the worst sign for each $x_k$. With recursion it is
  $X\sum_n|h_n| + \varepsilon\sum_n|g_n|$, where $h$ belongs to the rounded section, $g$ to $1/A$ and $\varepsilon$ is the largest
  rounding error; the sums are bounded by summing exactly and estimating the tail from a power of the recursion matrix with
  norm at most 1/2. `CannotOverflow` is `true` only with such a proof.
* The hardware takes one sample per clock, `rst` is synchronous and `y` is registered, so the output of a sample is visible after
  the clock edge that takes it. All sections of a cascade are computed in that one cycle, without pipeline registers.

## Windows and FIR design

`WindowFunctions.Create(type, N)` (or `Hann`, `Hamming`, `Blackman`, `Bartlett`, `Rectangular`) gives the symmetric window $w[k] = w[N-1-k]$, for example
$w[k] = \tfrac12 - \tfrac12\cos\frac{2\pi k}{N-1}$ for Hann, so `Hann(5)` is $(0, \tfrac12, 1, \tfrac12, 0)$.
`FirDesign.LowPass(taps, cutoff, window)` multiplies the ideal response $2 f_c\,\operatorname{sinc}(2 f_c (n - M/2))$ ($M = $ taps $- 1$, $f_c$ in cycles per sample) by a window and
scales it to unit DC gain; `HighPass` (odd taps) inverts the spectrum, `BandPass` has unit gain at the centre of the band, and `Gain(h, f)` is $|H(e^{j2\pi f})|$.
`DigitalFilter.FromApproximation(h, [1])` turns the coefficients into an exact filter for further analysis.

## Butterworth filters

The squared magnitude of the analog Butterworth low-pass of order $N$ is $1/(1 + (\Omega/\Omega_c)^{2N})$. The bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$ maps
$\Omega = \tan(\omega/2)$, so with the pre-warped cutoff $t = \tan(\omega_c/2)$ (a rational number) and $\tan^2(\omega/2) = \frac{1 - c}{1 + c}$:

$$
|H(e^{j\omega})|^2 = \frac{t^{2N}(1 + c)^N}{t^{2N}(1 + c)^N + (1 - c)^N}.
$$

`Butterworth.MagnitudeSquared(N, t)` returns exactly this rational function, which equals $\tfrac12$ at $c = \frac{1 - t^2}{1 + t^2}$.
`Butterworth.Factorization(N, t)` gives the same filter exactly, $H(z) = K(1 + z^{-1})^N / \prod_k (1 - p_k z^{-1})$: the poles
$p_k = \dfrac{1 - t^2 + 2jt\sin\theta_k}{1 - 2t\cos\theta_k + t^2}$ with $\theta_k = \pi(2k+N-1)/(2N)$, the gain $K$ and the coefficients of
the denominator are `CyclotomicNumber` values (`ToExpression`, `ToLatex`). For $N = 2$, $t = 1$: $p = \pm j(\sqrt2 - 1)$ and $K = 1 - \sqrt2/2$.

With `highPass: true` the same method gives the high-pass, the analog prototype under $s \mapsto t/s$. It has the same poles, the numerator
$K(1 - z^{-1})^N$ (all zeros at $z = 1$), $K = \prod_k (1 + p_k)/2^N$ for unit gain at Nyquist, and $|H|^2$ equal to one minus the low-pass value.
The result says which type it is (`IsHighPass`), and `Numerator` gives the coefficients of $K(1 \pm z^{-1})^N$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#ButterworthPoles)]

`Butterworth.LowPass(N, t)` builds the filter (order 1 to 8): all zeros at $z = -1$, unit DC gain, poles $p_k = (1 + s_k)/(1 - s_k)$ from the analog poles
$s_k = t\,e^{j\pi(2k+N-1)/(2N)}$ (roots of unity scaled by $t$). The coefficients are algebraic numbers; the denominator $A$ is computed in rational arithmetic to `digits` decimals (default 30),
and the numerator is exactly $b_0(1 + z^{-1})^N$ with $b_0 = A(1)/2^N$.
For $N = 2$, $t = 1$ the filter is $\dfrac{1 + 2w + w^2}{(2+\sqrt2) + (2-\sqrt2)\,w^2}$ in $w = z^{-1}$. `LowPassAt(N, f)` takes the cutoff in cycles per sample.

`Butterworth.HighPass(N, t)` and `HighPassAt(N, f)` build the high-pass with the same overloads: all zeros at $z = 1$ (the numerator is exactly
$K(1 - z^{-1})^N$), unit gain at Nyquist and $|H|^2 = \tfrac12$ at the cutoff. For $N = 2$, $t = 1$ it is the low-pass above with $w$ replaced by $-w$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Design)]

## Chebyshev filters

`ChebyshevI` has the analog squared magnitude $1/(1 + \varepsilon^2 T_N^2(\Omega/t))$ with $\varepsilon = \sqrt{10^{R_p/10} - 1}$ for a passband ripple of $R_p$ dB
and Chebyshev polynomials $T_N$. Its gain at the cutoff is exactly $10^{-R_p/20}$; the passband oscillates between that level and the DC gain,
which is $1$ for odd orders and $10^{-R_p/20}$ for even orders. `ChebyshevII` has the stopband ripple $\delta = 10^{-A_s/20}$ with
$\varepsilon = \delta/\sqrt{1 - \delta^2}$ and is maximally flat in the passband: its gain at the stopband edge is exactly $\delta$ and its DC gain is $1$.

Both use the bilinear transform of Butterworth with the pre-warped edge $t = \tan(\omega/2)$ (a rational number), so `ChebyshevI.LowPass(N, Rp, t)`,
`ChebyshevI.HighPass`, `ChebyshevII.LowPass(N, As, t)` and `ChebyshevII.HighPass` have the same shape as `Butterworth.LowPass`; `...At(N, ..., f)` takes the
frequency in cycles per sample. The high-pass is the low-pass prototype under $s \mapsto t/s$. Orders are 1 to 8; the ripple is at most 10 dB and the
stopband attenuation at most 100 dB. The poles are real algebraic numbers, so the coefficients are rationals accurate to `digits` decimals.

The zeros of `ChebyshevI` are known, so its numerator is built from integers: exactly $b_0(1 + z^{-1})^N$ for the low-pass, $b_0(1 - z^{-1})^N$ for the
high-pass and $b_0(1 - z^{-2})^N$ for the band-pass (also with `double` edges). $b_0$ follows from the gain condition on the
rounded denominator; it is exact for odd-order low-pass and high-pass and taken to `digits` otherwise.

All zeros of these designs and of the elliptic ones lie on the unit circle, and the numerator is built from them: each pair $e^{\pm j\omega}$ gives the exact factor
$1 - 2\cos\omega\, z^{-1} + z^{-2}$, a zero at $z = \mp 1$ the factor $1 \pm z^{-1}$. So the numerator is exactly palindromic (antipalindromic for an odd number of zeros at
$z = 1$), the zeros do not leave the circle and multiple zeros keep their multiplicity. Only an irrational $\cos\omega$ is rounded (to `digits` significant digits of its
distance from $\pm 1$). For `ChebyshevII` low-pass and high-pass with a rational $t$, $\cos\omega = (1 - v^2)/(1 + v^2)$ with $v = t/\cos\theta_k$ or $t\cos\theta_k$ is exact where
$\cos^2\theta_k$ is rational: $N = 2$ and $t = 1$ give $b_0(1 + \tfrac23 z^{-1} + z^{-2})$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Chebyshev)]

## Elliptic filters

`EllipticFilter` (Cauer) is equiripple in the passband and in the stopband, so for a given order it has the sharpest transition of the designs here.
The specification is the passband ripple $R_p$ (dB), the stopband attenuation $A_s$ (dB) and the two edges in cycles per sample: `LowPassAt(Rp, As, fp, fs)`
with $f_p < f_s$ and `HighPassAt(Rp, As, fp, fs)` with $f_s < f_p$. `EllipticFilter.Order(...)` returns the order that meets both specifications.

The analog prototype has the squared magnitude $1/(1 + \varepsilon^2 R_N^2(\Omega))$ with $\varepsilon = \sqrt{10^{R_p/10} - 1}$, where $R_N(\Omega) = \mathrm{cd}(N u, k)$
for $\Omega = \mathrm{sn}(u, k)$. Its selectivity is $k = \Omega_p/\Omega_s$ (the unit passband edge, stopband edge $1/k$) and its discrimination is
$k_1 = \varepsilon/\sqrt{10^{A_s/10} - 1}$. The order is the smallest $N$ with $N K'(k)/K(k) \ge K'(k_1)/K(k_1)$, where $K$ is the complete elliptic integral
of the first kind and $K' = K(\sqrt{1 - k^2})$ (AGM). The selectivity is then fitted to equality, $N K'(k)/K(k) = K'(k_1)/K(k_1)$, which keeps the passband
edge exact and moves the stopband edge inward, so the attenuation holds from the requested stopband edge on. The poles are
$p_i = j\,\mathrm{cd}((u_i - j v_0)K, k)$ with $u_i = (2i - 1)/N$ and $v_0 = F/(N K(k_1))$, where $F = \operatorname{sc}^{-1}(1/\varepsilon, k_1')$ is the real incomplete
integral of the first kind; the finite zeros are $\pm j/(k\,\mathrm{cd}(u_i K, k))$ for $i \le \lfloor N/2 \rfloor$. Jacobi functions with complex argument come from
the nome series. Odd orders have unit gain at DC (low-pass) or Nyquist (high-pass), even orders $10^{-R_p/20}$, and the coefficients are accurate to `digits` decimals as
for the Chebyshev designs. The finite zeros are irrational in general; their $\cos\omega$ is rounded to `digits` digits, and the numerator is built from the
exact factors of the zeros as described under [Chebyshev filters](#chebyshev-filters). For the design by edges the orders are 1 to 8 (`EllipticFilter.MaxOrder`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Elliptic)]

**Design by order.** `EllipticFilter.LowPassOfOrder(N, Rp, As, fp)` and `HighPassOfOrder(N, Rp, As, fp)` take the order (1 to 12,
`EllipticFilter.MaxChosenOrder`), ripple, attenuation and the passband edge. The stopband edge is not chosen: the degree equation gives
$\tan(\pi f_s) = \tan(\pi f_p)/k$ (low-pass) or $k \tan(\pi f_p)$ (high-pass). `LowPassStopEdge` and `HighPassStopEdge` return it, rounded
away from the passband, so `LowPassAt(Rp, As, fp, fs)` with this $f_s$ gives the same filter. The coefficients have at least `digits` decimals;
poles close to the unit circle get more. For running the filter with `double` samples, `LowPassSections` and `HighPassSections` take the same
arguments and give sections of first and second order.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#EllipticByOrder)]

**Elliptic band-pass and band-stop** filters are specified by four edges: `EllipticFilter.BandPassAt(Rp, As, fp1, fp2, fs1, fs2)` with
$f_{s1} < f_{p1} < f_{p2} < f_{s2}$ and `BandStopAt(Rp, As, fp1, fp2, fs1, fs2)` with $f_{p1} < f_{s1} < f_{s2} < f_{p2}$. Each stopband edge is mapped to the
prototype frequency $|\Omega^2 - \Omega_0^2|/(B\,\Omega)$ (its reciprocal for the band-stop); the smaller value sets the selectivity, so the passband edges are
exact and at most one stopband edge is tight. `BandPassOrder` and `BandStopOrder` return the prototype order $N$ (1 to 8); the filter has order $2N$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#EllipticBands)]

**Band-pass and band-stop** designs follow the same route: `Butterworth.BandPassAt(N, f1, f2)` and `Butterworth.BandStopAt(N, f1, f2)` (order 1 to 8) and `ChebyshevI.BandPassAt(N, Rp, f1, f2)` and `ChebyshevI.BandStopAt(N, Rp, f1, f2)` take the edges $0 < f_1 < f_2 < 0.5$ in cycles per sample.
`ChebyshevII.BandPassAt(N, As, f1, f2)` and `ChebyshevII.BandStopAt(N, As, f1, f2)` take the stopband edges, where the magnitude equals $10^{-A_s/20}$: the
band-pass is monotonic between them (unit gain at the centre) and equiripple outside; the band-stop is equiripple between them (unit gain at DC and Nyquist).
Their prototype is the Chebyshev II low-pass with its finite zeros, which the band transform maps as the poles are (zeros at infinity become $s=0$ and $s=\infty$ for the
band-pass, $s = \pm j\Omega_0$ for the band-stop). The prototype poles are transformed analogly ($s^2 - Bp\,s + \Omega_0^2 = 0$ for the band-pass, $s^2 - (B/p)\,s + \Omega_0^2 = 0$ for the band-stop, with $\Omega = \tan(\pi f)$, $B = \Omega_2 - \Omega_1$, $\Omega_0^2 = \Omega_1\Omega_2$) and then mapped bilinearly. The result has order $2N$. For Butterworth the $-3$ dB points lie exactly at $f_1$ and $f_2$; the band-pass has unit gain at the centre frequency, the band-stop unit gain at DC and at Nyquist (for Chebyshev I the prototype's DC value sets the gain). The coefficients are rounded to rationals as for the low-pass designs. The Butterworth and Chebyshev I band-pass numerators are exactly $b_0(1 - z^{-2})^N$,
their band-stop numerators exactly $b_0(1 - 2\cos\omega_0\, z^{-1} + z^{-2})^N$ with
$\cos\omega_0 = \cos\pi(f_1+f_2)/\cos\pi(f_2-f_1)$, which is exact for $f_1 + f_2 = \tfrac12$ ($\cos\omega_0 = 0$) and where both cosines are rational.
The Chebyshev II band numerators are products of exact zero factors in the same way; their cosines are rounded.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#ChebyshevIIBand)]

### Exact band-pass, band-stop and Chebyshev I coefficients

For pre-warped edges $t_1 = \tan(\omega_1/2) < t_2 = \tan(\omega_2/2)$, rational numbers, `Butterworth.BandFactorization(N, t1, t2)` (with `stop: true` the band-stop)
gives the coefficients as real `CyclotomicNumber` values. With $w = z^{-1}$, $B = t_2 - t_1$, $\Omega_0^2 = t_1 t_2$ and $p_k = e^{j\pi(2k+N-1)/(2N)}$ both types have the denominator
$\prod_k \big((1-w)^2 - Bp_k(1-w^2) + \Omega_0^2(1+w)^2\big)/D_0$, and the numerators $B^N(1-w^2)^N/D_0$ and $\big((1-w)^2 + \Omega_0^2(1+w)^2\big)^N/D_0$, where $D_0$ makes
the constant term of the denominator 1. No square root is needed, because only $\Omega_0^2$ occurs.

The Chebyshev I poles contain $h = \sinh\big(\operatorname{arsinh}(1/\varepsilon)/N\big)$, a radical. `ChebyshevI.Sections(N, Rp, t, highPass)` and
`ChebyshevI.BandSections(N, Rp, t1, t2, stop)` therefore give a gain and real sections with `Expression` coefficients in radicals and in sines and cosines of
$\theta_k = \pi(2k-1)/(2N)$; `ToFilter(digits)` evaluates and multiplies them. A pole pair of the prototype is the factor $s^2 + 2h\sin\theta_k\, s + h^2 + \cos^2\theta_k$,
and an odd order also has $s + h$.

Chebyshev II has the same form of exact result: `ChebyshevII.Sections(N, As, t, highPass)` and `ChebyshevII.BandSections(N, As, t1, t2, stop)`, with
$t$ the pre-warped stopband edge. With $h = \sinh\big(\operatorname{arsinh}(1/\varepsilon)/N\big)$, $1/\varepsilon = \sqrt{10^{A_s/10}-1}$ and $c_k = \cos\theta_k$ a pair of the
prototype is $(c_k^2 s^2 + 1)/\big((h^2 + c_k^2)s^2 + 2h\sin\theta_k\, s + 1\big)$, and an odd order also has $1/(hs+1)$.

`EllipticFilter.Sections(N, Rp, As, t, highPass)` and `EllipticFilter.BandSections(N, Rp, As, t1, t2, stop)` are exact for the orders 1, 2 and 4, with $t$
the pre-warped passband edge. The selectivity $k$ follows from the order: with $d = \sqrt{(10^{R_p/10}-1)/(10^{A_s/10}-1)}$ it is $d$ for $N = 1$, $2\sqrt d/(1+d)$
for $N = 2$, and one more such Landen step for $N = 4$. The stopband starts at the pre-warped edge $t/k$ (low-pass) or $tk$ (high-pass), and the poles and
zeros are nested real square roots. The other orders are available to any number of digits from the frequency edges (`LowPassAt` and its siblings).


[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#ExactIirDesigns)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#ExactStopbandDesigns)]

## Multirate processing

`Multirate` changes the sampling rate of an exact `Sequence`: `Downsample(x, M)` keeps $x[Mk]$, `Upsample(x, L)` inserts zeros, and `Decimate` and `Interpolate`
filter with an anti-alias or anti-image filter first (interpolation multiplies by $L$). The default for factors up to 65 is the moving average of the factor,
which holds a constant input. A longer average is not available as a digital filter and a shorter one would leave gaps, so above 65 the default is
`AntiAliasFilter(M)`: a Hamming-windowed sinc with cutoff $1/(2M)$, $\min(8M+1, 4095)$ rational taps, DC gain exactly 1 and every polyphase branch
summing to exactly $1/M$. It is causal, so without `compensateDelay` the output lags by $4M$ samples of the higher rate; with `compensateDelay: true`
the defaults are unchanged (centred moving average, triangle). The taps can be passed to `Resample` for any factor.
`Resample(x, L, M, h)` changes the rate by $L/M$ with the FIR taps $h$ in polyphase form: $y[m] = L\sum_j h[j]\,x_{\mathrm{up}}[Mm - j]$, where $x_{\mathrm{up}}$ is the
zero-stuffed input. It runs in polyphase form, so each output visits only the taps that meet an input sample and the cost is about $N T/M$ products
for $T$ taps (bounded to $2^{20}$ products with nonzero samples per call). By default the output keeps the delay of the causal filter; with `compensateDelay: true`
and symmetric taps of odd length $T$ the delay $D = (T-1)/2$ (at the upsampled rate) is removed, $y[m] = L\sum_j h[j]\,x_{up}[Mm + D - j]$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Multirate)]

## Spectral estimation

`SpectralEstimation.Periodogram(x, fs, window)` returns the one-sided density $P_k = \frac{2}{f_s U}\lvert\sum_n w_n x_n e^{-2\pi jkn/N}\rvert^2$ for
$0 < k < N/2$ with $U = \sum_n w_n^2$ (the factor 2 folds the negative frequencies). Summed over the bins with the width $f_s/N$, it gives the mean square of $x$ for a rectangular window: a cosine
of period 8 has $P_1 = 4$ at $f_s = 1$, because $|X_1| = 4$. `Welch(x, L, overlap, fs, window)` averages the periodograms of segments of length $L$
(Hann window by default); without overlap, a signal of two identical periods of length $L$ gives the periodogram of one period.

With a `Sequence` both return an `ExactPowerSpectrum` for segments of up to 2048 samples, without complex arithmetic: with the autocorrelation
$r_l = \sum_n y_n y_{n+l}$ of the windowed samples $y_n = w_n x_n$,

$$
\Bigl\lvert\sum_n y_n e^{-2\pi jkn/N}\Bigr\rvert^2 = r_0 + 2\sum_{l=1}^{N-1} r_l \cos\frac{2\pi kl}{N}.
$$

The values are exact for a rectangular or Bartlett window with $N \in \{1,2,3,4,6\}$ and otherwise accurate to `digits` decimals.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Spectrum)]

## Short-time Fourier transform

`ShortTimeFourier(N, H, window, M)` takes a frame of $N$ samples every $H$ samples and transforms it with length $M \ge N$ (zeros
after the frame), $X_m[k] = \sum_{j<N} w[j]\,x[mH+j]\,e^{-2\pi ikj/M}$ for $k = 0, \dots, \lfloor M/2\rfloor$, without a scaling factor. The
signal is continued with zeros, and every frame that overlaps it is taken, so the first frames start before the signal. The
spectrogram scales each frame like the periodogram, $2\lvert X_m[k]\rvert^2/(f_s\sum w^2)$ with bin 0 and the Nyquist bin not doubled;
`Time` is the centre of the frame.

The inverse is the weighted overlap-add $x[n] = \sum_m w[n-mH]\,y_m[n-mH] \,/\, \sum_m w[n-mH]^2$ with $y_m$ the inverse DFT of
frame $m$. It returns every signal if and only if the denominator is nowhere zero, which `IsInvertible` checks: $H \le N$, and for
each residue of $H$ some window value is not zero. For a Hann window, which is zero at both ends, this means $H \le N - 2$. After
a change of the spectrum (`Map`) the same formula gives the least-squares fit.

With a `Sequence` the values are cyclotomic numbers and the inverse of an unchanged spectrum is the signal itself. This needs
$M \le 128$ and a rational window: rectangular, Bartlett, Hann, Hamming or Blackman with $N-1 \in \{1,2,3,4,6\}$, or a `Sequence`
of your own.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Stft)]

## Test signals

`SignalGenerator` makes sines, linear and exponential sweeps, sawtooth and square waves and seeded white and pink noise as
plain samples, into a span or as an array, for any floating-point type (`double`, `float`, `decimal`, …). The **sample rate
is the number of samples per unit of the independent variable** (second, day, metre); frequencies are cycles per the same
unit and need not exceed any audible limit, only stay at most half the rate. The phase of a sine is given in periods.

Where the values are rational, there is an exact form as `Sequence`: `Sawtooth`, `Square` (ideal jumps), `WhiteNoise`
(multiples of $2^{-52}$), and the phase of a sweep in periods, `LinearSweepPhase`; `ExponentialSweepPhase` gives it as an
`Expression`. Sines and sweeps are computed in `double` and then converted, so a `decimal` sine has no more than double
precision. `JumpShape.PolyBlep` smooths the jumps of saw and square waves. Pink noise is white noise through eight
pole-zero sections, scaled to the peak `amplitude`; its slope of $-3$ dB per octave is an approximation.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalSamplesExamples.cs#SignalGenerator)]

## Block convolution

`FftConvolver<T>` convolves a stream with an impulse response of up to $2^{22}$ taps by partitioned FFT (overlap-save). It is
an `IBlockProcessor<T>`: the output does not depend on the block sizes, the first output sample belongs to the first input
sample, the output lags by one partition and `Flush` returns the rest, $N+L-1$ samples in all. It equals direct convolution
up to rounding.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalSamplesExamples.cs#FftConvolver)]

## Sample rate conversion

`ResampleFilter.Design` computes a Kaiser-windowed low-pass filter from the two rates, the stop band attenuation (20 to
180 dB) and the band edges. With $L/M$ the reduced ratio of the rates, the input is upsampled by $L$, filtered and every
$M$-th value kept; only these values are computed (polyphase). Length and delay are exact numbers. The tests measure
ripple and attenuation of several designs. `Resampler<T>` converts streams; the block sizes do not change the result.
`ResampleFilter.Apply` converts a `Sequence` of rationals exactly, with the double-valued taps taken as exact binary
fractions. `ArbitraryResampler<T>` handles ratios between 1/32 and 32 that need not be fractions of small integers.
`SampleConverter<T>` is the common base of both.

## Biquad cascades

`BiquadCascade<T>` runs second-order sections (`BiquadCoefficients`) on spans without allocating. Unstable coefficients are
rejected, decaying states are set to zero before they become denormal, and `SetCoefficients` can move to new values over a
number of samples. The stable region is convex, so every intermediate set of coefficients is stable.

## Spectra of a function

`Periodogram`, `Welch` and `ShortTimeFourier.Spectrogram` also take a `Func<double, double>` or an `Expression` with its
variable, an interval and a sample rate. The function is sampled at $from + n/rate \lt to$ and analysed like any other
samples (at most $2^{20}$ of them); what lies above half the rate is aliased.

## Signals that are not sound

A vibration measurement:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalSamplesExamples.cs#Vibration)]

Daily temperatures over four years:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalSamplesExamples.cs#DailyTemperature)]

The ripple of a rail, with metres as the unit:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalSamplesExamples.cs#SpatialRipple)]

## Wavelets

`Wavelets` implements the orthogonal transforms of `WaveletFamily.Haar` (the averages and differences with $1/\sqrt2$) and of the Daubechies
families `Daubechies4`, `Daubechies6` and `Daubechies8` (with $N = 2, 3, 4$ vanishing moments and $2N$ taps) with periodic boundaries. One level is
$a[k] = \sum_n h[n]\,x[(2k + n) \bmod N]$ and $d[k] = \sum_n g[n]\,x[(2k+n) \bmod N]$ with $g[n] = (-1)^n h[L - 1 - n]$; `Forward` and `Inverse` are one level,
`Decompose(x, family, levels)` and `Reconstruct` the multi-level pair (the length must be divisible by $2^{\text{levels}}$). The transform preserves energy:
$\sum_k a_k^2 + \sum_k d_k^2 = \sum_n x_n^2$. A Daubechies detail of a polynomial of degree below $N$ vanishes away from the wrap-around.

The filters follow from orthonormality and the $N$ vanishing moments. Read as a polynomial, $h(x) = \sqrt2\,\bigl(\tfrac{1+x}{2}\bigr)^N Q(x)/Q(1)$ with
$|Q|^2 = P(y)$, $P(y) = \sum_{k<N}\binom{N-1+k}{k}y^k$ and $y = (2 - x - 1/x)/4$; the zeros of $Q$ are those outside the unit circle.
This gives radicals: $(1 \pm \sqrt3, 3 \pm \sqrt3)/(4\sqrt2)$ for Daubechies-4, for Daubechies-6 with $s = \sqrt{5 + 2\sqrt{10}}$

$$
h = \frac{\sqrt2}{32}\,\bigl(1+\sqrt{10}+s,\ 5+\sqrt{10}+3s,\ 10-2\sqrt{10}+2s,\ 10-2\sqrt{10}-2s,\ 5+\sqrt{10}-3s,\ 1+\sqrt{10}-s\bigr),
$$

and for Daubechies-8 nested radicals of the real zero of $20y^3 + 10y^2 + 4y + 1$. `ScalingFilter(family)` and `WaveletFilter(family)` return $h$ and $g$
exactly as expressions, `LowPass(family, digits)` and `HighPass(family, digits)` their values. The transforms of a `Sequence` are accurate to `digits` decimals.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Wavelets)]

`BiorthogonalWavelets.Cdf53Forward` and `Cdf53Inverse` give one level of the biorthogonal (5,3) lifting transform (the LeGall wavelet) over the rationals, with periodic boundaries by default or `BoundaryExtension.Symmetric`. It is exact: the inverse reproduces the input, a constant has zero details, and a linear ramp has zero details away from the wrap-around. Its analysis high-pass has two vanishing moments, so a quadratic has a constant detail $-1$ there.

`BiorthogonalFamily` offers further lifting families on a `Sequence` with `BiorthogonalWavelets.Forward`, `Inverse`, `Decompose` and `Reconstruct`, all exact.
Each has $(p, \tilde p)$ vanishing moments (analysis high-pass, synthesis wavelet): `Cdf13` (1,3), `Cdf53` (2,2), `Cdf93` (2,4),
`DeslauriersDubuc42` (4,2), `DeslauriersDubuc44` (4,4) and `Cdf97` (4,4). The two Deslauriers-Dubuc families predict an odd sample by cubic
interpolation of its four even neighbours, with the weights $(-1, 9, 9, -1)/16$. `Cdf97` is the 9/7 wavelet below in a form whose rationals do not grow.

`Cdf97Forward`, `Cdf97Inverse`, `Cdf97Decompose` and `Cdf97Reconstruct` are the CDF 9/7 wavelet (nine-tap analysis low-pass, seven-tap
high-pass, four vanishing moments on both sides). With $s_k = x_{2k}$ and $d_k = x_{2k+1}$ the four lifting steps are
$d_k \mathrel{+}= \alpha(s_k + s_{k+1})$, $s_k \mathrel{+}= \beta(d_{k-1} + d_k)$, $d_k \mathrel{+}= \gamma(s_k + s_{k+1})$ and
$s_k \mathrel{+}= \delta(d_{k-1} + d_k)$, followed by $s_k / K$ and $K d_k$. The constants are algebraic: with the real root $t$ of $2t^3 + 3t^2 - 2t + 2 = 0$,

$$
\alpha = \frac{t-1}{2},\quad \beta = -\frac{1}{4t^2},\quad \gamma = -\frac{t^2}{2t-1},\quad \delta = \frac{(2t-1)(2t^2-t+2)}{16t^3},\quad K = 1 - \frac{1}{2t}.
$$

`Cdf97Lifting()` returns them exactly in radicals and `Cdf97Lifting(digits)` as rationals from $t$ rounded to `digits` + 5 decimals. The transforms take
`digits` as well and run exactly with these rationals: reconstruction with the same `digits` and boundary is exact, constants are their own
approximation, and cubics have exactly zero details away from the ends. The synthesis wavelet's second and third moments vanish to the accuracy of $t$.

With all constants applied exactly, the denominators grow with every level (by more than a hundred digits at the default accuracy).
`BiorthogonalFamily.Cdf97` avoids this, so that the 9/7 wavelet can be used with `Forward`, `Inverse`, `Decompose`, `Reconstruct`, wavelet packets and
best basis. It takes the same constants, rounds the amount added by every lifting step to a dyadic rational accurate to `digits` decimals, and does
the scaling $(s, d) \to (s/K, Kd)$ by four more steps ($d \mathrel{+}= s$, $s \mathrel{+}= (a-1)d$, $d \mathrel{-}= s/a$, $s \mathrel{+}= (a-a^2)d$ with $a = 1/K$).
The inverse recomputes each rounded amount from the unchanged half and subtracts it, so reconstruction is exact, and at any depth a denominator
divides the common denominator of the signal times one fixed power of two. The coefficients agree with those of `Cdf97Forward` to about `digits`
decimals (an absolute error); because of the rounding the transform is only approximately linear and its vanishing moments hold only to that accuracy.
The other families take `digits` too and ignore it.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Cdf97)]

`WaveletPackets` splits the detail bands as well: `Decompose` over $L$ levels gives $2^L$ bands in the order of the filter tree (aa, ad, da, dd for
two levels, not sorted by frequency), and `Reconstruct` inverts it. It takes a `BiorthogonalFamily` (exact) or a `WaveletFamily` (to `digits`).

The biorthogonal transforms (`Forward`, `Inverse`, `Decompose`, `Reconstruct`, `BestBasis` and the CDF 9/7 methods) take a `BoundaryExtension`: `Periodic` (the default,
$x_{n+N} = x_n$) or `Symmetric`, which mirrors the signal about its end samples, $x_{-n} = x_n$ and $x_{N-1+n} = x_{N-1-n}$, so that the two ends
are not joined. The mirror keeps even positions even and odd positions odd, so each lifting step still reads only the other half of the samples,
and reconstruction is exact with the same extension. The transform stays non-expansive: $N$ samples give $N/2 + N/2$ coefficients. Each level of
a tree extends its own band in the same way.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Packets)]

`WaveletPackets.BestBasis(x, family, levels, cost)` chooses the cheapest basis of the packet tree (Coifman-Wickerhauser): from the leaves upwards a band
is split when the best bases of its halves cost less than the band, and kept on a tie. A `WaveletCost` is additive over the values, so this gives
the minimum over all bases. `Nonzero`, `Above(threshold)`, `Magnitude` ($\ell^1$) and `Of(v => ...)` are exact; `Entropy(digits)` is
$-\sum v^2 \ln v^2$ with each term to `digits` decimals, and a split must then beat the band by more than the rounding error. The result lists the chosen
bands with their `Path` (`a`, `d`), and `Reconstruct` restores the signal. With a `BiorthogonalFamily` everything is exact; the costs are taken of the
coefficients as they are, and since the lifting transforms do not preserve energy, `Entropy` and `Magnitude` are not normalised between levels.

With a `WaveletFamily` (Haar, Daubechies-4, -6 or -8) the costs use the orthonormal normalisation of `Decompose` (low-pass coefficients summing to $\sqrt2$),
so every basis has the energy of the signal. The selection does not depend on rounding: without the factors $1/\sqrt2$ the tree is exact, and a
coefficient at depth $L$ is $r\,2^{-L/2}$ with $r \in \mathbb{Q}$ (Haar), $r \in \mathbb{Q}(\sqrt3)$ (Daubechies-4), $r \in \mathbb{Q}(s)$ (Daubechies-6) or $r$ in a field of degree 24 (Daubechies-8: the cubic field of the real zero $y$ with three square roots over it). `Nonzero`, `Above` and `Magnitude`
are compared exactly (in the field of $r$ with $\sqrt2$ adjoined), `Entropy` to its own digits. The coefficients of the chosen bands, the returned cost and
`Reconstruct` are accurate to `digits` decimals (default 30). `WaveletCost.Of` is not accepted here, because its function takes rational values only.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#BestBasis)]

## Adaptive filters

`AdaptiveFilter.Lms(x, d, taps, mu)` and `Nlms(x, d, taps, mu, regularization)` train an FIR filter on the input $x$ towards the desired signal $d$:
$y[n] = w^{\mathsf T}u[n]$, $e[n] = d[n] - y[n]$ and $w \leftarrow w + \mu\,e[n]\,u[n]$ (LMS) or $w \leftarrow w + \mu\,e[n]\,u[n]/(\varepsilon + \lVert u[n]\rVert^2)$ (NLMS),
where $u[n]$ is the delay line of $x$. The result holds the final weights and the output and error sequences. With one tap and $u^2 = 1$ the LMS error
contracts by $1 - \mu$ per sample, and NLMS with $\varepsilon = 0$ and $\mu = 1$ reaches the exact weight in one step. The step is not checked against the stability bound $2/(M\sigma_x^2)$ before the run (that bound is sufficient, not necessary); a run that diverges raises `InvalidOperationException` instead of returning infinities. The taps are limited to 512 and
the work (samples times taps) to $2^{24}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Adaptive)]

`AdaptiveFilter.BlockLms(x, d, taps, blockSize, mu)` is block LMS: the weights are fixed over $L$ samples and then updated once with the summed
gradient, $w \leftarrow w + \mu\sum_{n\in\text{block}} e[n]\,u[n]$. Each block needs one convolution of the weights with the last $M-1+L$
input samples and one correlation of that segment with the errors (overlap-save). The `double` overload computes both with FFTs, the
frequency-domain form of the algorithm with a constrained gradient; with `Sequence` inputs the same two convolutions are formed directly, so
the result is exact and equals the sample-by-sample definition. With `digits` the weights are rounded after each block, signals up to
$2^{20}/M$ samples are accepted and weights, outputs and errors are within $10^{-\text{digits}}$ of the exact values: a weight error grows per
block by at most $\max(1, \mu\,\mathrm{tr}R_k - 1)$, $R_k=\sum u[n]u[n]^{\mathsf T}$, and the working precision is chosen from that bound.
If $\mu\,\mathrm{tr}R_k > 2$ the bound grows geometrically and a long signal is rejected with `ArgumentException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#BlockAdaptive)]

`AdaptiveFilter.Rls(x, d, taps, forgetting, delta)` is recursive least squares: the exact least-squares solution of the exponentially weighted problem, updated per sample with the inverse correlation matrix $P$ (starting at $I/\delta$). With forgetting factor $\lambda = 1$ and constant input 1 it gives the running mean $w_n = n/(n+1)$ for desired value 1. The cost per sample is quadratic in the taps (at most 64).

`AdaptiveFilter.LeastSquaresLattice(x, d, taps, forgetting)` solves the same weighted least-squares problem in lattice form, exactly and with work linear
in the taps (at most 64). Stage $m$ updates the forward and backward prediction errors, $f_m = f_{m-1} - \kappa^f_m\,b_{m-1}[n-1]$ and
$b_m = b_{m-1}[n-1] - \kappa^b_m\,f_{m-1}$, and the desired signal is projected onto the backward errors one order at a time. The errors are
$e[n] = d[n] - w_{n-1}^{\mathsf T}u[n]$. There is no regularisation $\delta$: quotients with a zero energy count as zero, so while the data do not determine
all weights the higher orders contribute nothing. The result holds the reflection and regression coefficients; the last regression coefficient is the
last direct-form weight.

`AdaptiveFilter.GradientLattice(x, d, taps, mu, digits)` is the gradient adaptive lattice. Each stage has one reflection coefficient,
$f_m = f_{m-1} - k_m\,b_{m-1}[n-1]$ and $b_m = b_{m-1}[n-1] - k_m\,f_{m-1}$, with $k_m \leftarrow k_m + \mu\,(f_m b_{m-1}[n-1] + b_m f_{m-1})$, and the output
$y = \sum_m g_m b_m$ adapts by $g_m \leftarrow g_m + \mu\,e\,b_m$. With one tap it is LMS. The step is not normalised by the signal power. Exact values grow
like a power of the sample index, so without `digits` only short runs are possible (a coefficient beyond 65536 bits raises `InvalidOperationException`);
with `digits` the coefficients $k_m$, $g_m$ are rounded after every update and everything else stays exact.

Both lattice filters also take `double` spans and then return a `LatticeResult`. The `double` least-squares lattice counts a prediction-error energy
below $10^{-12}$ times the input energy as zero.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Lattice)]

## Fourier transforms

The discrete Fourier transform is $X[k] = \sum_{n=0}^{N-1} x[n]\,e^{-2\pi j kn/N}$. `Dft.Exact(x)` computes it for $N \le 128$ with the roots of unity as exact
cyclotomic numbers (`Dft.Inverse` of those numbers inverts it, again exactly; a collection expression of integers selects the floating-point inverse); for $x = (1, 2, 3, 4)$ the result is $(10, -2+2j, -2, -2-2j)$, for $(1, 0, 0, 0)$ all ones, for $(1, 1, 1, 1)$ it is $(4, 0, 0, 0)$.
`Dft.Transform(Sequence, digits)` gives real and imaginary parts to `digits` decimals for up to 2048 samples,
`Dft.Transform` of `double` or `Complex` spans is the direct floating-point sum (up to 8192 samples), and `Fft.Transform` / `Fft.Inverse` the FFT: iterative radix-2 for lengths that are powers of two up to $2^{20}$, Bluestein's chirp method for any other length up to $2^{18}$ (`Fft.MaxArbitraryLength`). Real samples of even length cost one transform of half the length.
`Hilbert.AnalyticSignal` zeroes the negative frequencies of the spectrum and doubles the positive ones; its imaginary part is the Hilbert transform
(`Hilbert.Transform`, $\cos \mapsto \sin$) and its magnitude the envelope (`Hilbert.Envelope`). With a `Sequence` (length 2 to 2048) the same
three are computed to `digits` decimals as the circular convolution with $h[d] = \frac{2}{N}\sum_{0<k<N/2} \sin\frac{2\pi kd}{N}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Dft)]

## Levels in decibels

`Levels` keeps the two kinds of quantities apart: `Power(r)` is $10\log_{10} r$ (power, intensity, mean square),
`Field(r)` is $20\log_{10} r$ (voltage, pressure, amplitude). The result is a `Level`, an exact expression (a rational
constant when the ratio is a power of ten); a ratio of 0 is $-\infty$ (`IsNegativeInfinity`, `Value == null`), never a number.
`Evaluate(digits)`, or the overloads with `digits`, give numbers.

| Level | Reference (read as exact) |
|---|---|
| `Dbu` | $\sqrt{0.6}$ V RMS |
| `Dbv` | 1 V RMS |
| `Dbm` | 1 mW; from a voltage with the load you give |
| `SoundPressureLevel` | $20\,\mu$Pa |
| `Dbfs` | sample value 1 = full scale, convention required |

For RMS levels in dBFS there are two conventions, and the argument has no default: `DbfsConvention.SineIsZero` (AES17:
a full-scale sine is 0 dBFS, a full-scale square wave $+3.01$) and `DbfsConvention.SquareIsZero` (a full-scale sine is
$-3.01$ dBFS). dBFS and dBu are related only by an alignment level of your equipment, given as `LevelAlignment`.

`SumUncorrelated` adds powers, $10\log_{10}\sum 10^{L_i/10}$; `SumCoherent` adds the field quantities of sources in
phase, $20\log_{10}\sum 10^{L_i/20}$; `Equivalent` is the time average $L_{eq}$; `AtDistance` is the free-field law
($-6.02$ dB per doubled distance for a point source, $-3.01$ dB for a line source). `NepersFromDecibels` uses
$L_{Np} = L_{dB}\ln 10/20$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Decibels)]

## RMS, peak and crest factor

A `Sequence` has `Mean`, `MeanSquare`, `Peak` (exact rationals), `Rms()` and `CrestFactor()` (exact, the square root stays
symbolic) and overloads with `digits`. `Rms.OfPeriodic(f, t, period)` is $\sqrt{\frac1T\int_0^T f(t)^2\,dt}$ and returns
`null` when the integral has no closed form.

Parseval links the time and frequency domains. For the two-sided DFT, `Rms.MeanSquareOfDft(X)` is
$\frac1{N^2}\sum_k\lvert X_k\rvert^2$. The spectra of `SpectralEstimation` are one-sided densities that already contain
the factor 2 and the window power $\sum w_n^2$, so `BandMeanSquare(low, high)` $= \sum P_k\,\Delta f$ over the bins in the
band, and over all bins it is the mean square (for a window, the $w_n^2$-weighted one). `Rms.Of`, `Rms.Peak` and
`Rms.CrestFactor` on `ReadOnlySpan<double>` are the entry points for measured data.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#RmsMeasures)]

For a running signal, `SlidingMeter` gives peak, mean square, RMS and crest factor of the last $N$ samples, and
`SlidingCorrelation` the correlation $\sum xy/\sqrt{\sum x^2\sum y^2}$ of two signals over such a window (`null` if one is
silent; no mean is subtracted). Processing allocates nothing, the block sizes do not change the result, and a measure is
computed from the window when it is read. `SlidingCorrelation.Of` is the exact value for two sequences.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SlidingMeterExamples.cs#SlidingMeasures)]

## Frequency and time weighting

`Weighting` provides A and C (IEC 61672-1), the historical B (IEC 60651) and D (IEC 537) and the flat Z. The squared
magnitude is a rational function of $f^2$, so `PowerGain(w, f)` is an exact rational relative to 1 kHz, and every curve is
exactly 0 dB at 1 kHz (instead of the rounded offsets such as $+2.00$ dB). The pole frequencies are the published decimals,
read as exact rationals: $f_1=20.598997$, $f_2=107.65265$, $f_3=737.86223$, $f_4=12194.217$ and for B $f_5=158.48932$ Hz.
These are definitions of the curves, not a statement of conformity of a measuring instrument.

`Gain(w, f)` is a `Level`; `AnalogTransfer(w, s)` is $H(s)$; `Weighted(spectrum)` multiplies each bin by the power gain and
`TotalLevel(spectrum, w, reference)` sums them, for dB(A) of a pressure signal in pascals with the reference
$(2\cdot10^{-5})^2$. `Digital(w, sampleRate)` is the bilinear transform of $H(s)$ and `Apply(w, samples, sampleRate)` the same
filter as a cascade of sections for measured data. The bilinear transform pulls the gain below the analog curve near the
Nyquist frequency: for A at 48 kHz about 0.04 dB at 4 kHz, 1.2 dB at 10 kHz and 6.4 dB at 16 kHz.

Time weighting (`TimeWeighting.Fast` 125 ms, `Slow` 1 s) averages the squared signal with the pole
$\alpha=e^{-1/(f_s\tau)}$: `ExponentialAveraging.Filter` (a `DigitalFilter`) and `ExponentialAveraging.MeanSquares` for samples.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Weighting)]

## Octave and third-octave bands

`OctaveBand` is a base-10 band (IEC 61260-1): third-octave mid frequencies $1000\cdot10^{x/10}$ Hz with edges
$f_m\cdot10^{\mp1/20}$, octaves $1000\cdot10^{3k/10}$ Hz with edges $f_m\cdot10^{\mp3/20}$. `Mid`, `Lower` and `Upper` are exact
expressions, `Nominal` is the label (31.5, 40, ..., 1250, ...), and `Containing` and `Contains` decide exactly. A power
spectrum gives `Bands(bands, reference)` (mean square and `Level` per band; the measured form is `BandMeanSquares`), and
`Total(reference)` adds the bands.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#OctaveBands)]

## Loudness

The loudness after ITU-R BS.1770 is $L_K=-0.691+10\log_{10}\sum_i G_i z_i$ with the mean square $z_i$ of the K-weighted
channel $i$; the weights are 1 for the front channels, 1.41 for the surround channels and 0 for the LFE channel
(`ChannelWeights`). LUFS and LU are separate types: `Loudness` is an absolute value, `LoudnessUnits` a difference or gain
(`a - b`, `loudness + 3`, `GainTo(-23)`, `SampleFactor()`). `Loudness.EbuR128Target` is $-23$ LUFS; streaming targets such as
$-14$ LUFS are choices of the platform that you pass yourself.

`KWeighting` holds the two filters (published 48 kHz coefficients read as exact decimals; other rates derived by the bilinear
transform from prototype parameters used by open-source meters, which are not part of the standard; the high-pass keeps its numerator, so low
rates read slightly higher: 0.09 dB at 16 kHz and 0.21 dB at 8 kHz), the exact response and the
exact loudness of short sequences. `LoudnessGating` computes exactly from block powers: integrated loudness (400 ms blocks,
75 % overlap, absolute gate $-70$ LUFS, relative gate $-10$ LU) and the loudness range of EBU Tech 3342 (3 s windows, gates
$-70$ LUFS and $-20$ LU, 10th to 95th percentile). `LoudnessMeter` is the floating-point entry point for audio: momentary,
short-term and integrated loudness ($-\infty$ for signals shorter than one 400 ms block), range and true peak (4-fold oversampling with its own windowed sinc, in dBTP). This
implements these definitions; it is not a certified meter and was not checked against the compliance test signals.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Loudness)]

## Intervals, notes and perceptual scales

`PitchScales.Cents` and `Octaves` give $1200\log_2(f_2/f_1)$ and $\log_2(f_2/f_1)$, `MidiFrequency(n, tuning)` the equal-tempered
$f_{A4}\cdot2^{(n-69)/12}$ (440 Hz by default), `MidiFrequency(n, tuning, digits)` as a decimal number. `Mel` uses $m=2595\log_{10}(1+f/700)$, one of several mel formulas in use, and
`Bark` uses Traunmüller's $z=26.81f/(1960+f)-0.53$ without its corrections at the ends of the range.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#PitchScales)]

## Parametric equaliser

`EqualizerBand` is one second-order band: `Peaking`, `LowShelf`, `HighShelf`, `LowPass`, `HighPass`, `BandPass`, `Notch` and
`AllPass`. Frequency, gain in dB and $Q$ are expressions, so numbers stay exact; `QFromOctaves(N)` gives
$Q = 2^{N/2}/(2^N-1)$ for a bandwidth of $N$ octaves (for the peaking band measured at half the gain in dB).

The analog prototypes use $p = s/(2\pi f_0)$ and $A = 10^{G/40}$; the peaking band is

$$
H(p) = \frac{p^2 + p\,A/Q + 1}{p^2 + p/(AQ) + 1}.
$$

`AnalogTransfer(s)` returns $H(s)$ with $\pi$ symbolic and accepts letters for the parameters (`Requirements` lists their
conditions). `Digital(fs)` returns the exact biquad as `FilterSections`, `Digital(fs, digits)` a `DigitalFilter` with rounded
coefficients (at least `digits` decimals, more where small values such as a low-pass at 20 Hz need it, so that the
rounded filter is stable), both by the bilinear transform with $K = \tan(\pi f_0/f_s)$. The bilinear map sends $z = e^{2\pi j f_0/f_s}$ to
$p = j$, so the digital response at $f_0$ has exactly the analog magnitude `CentreGain`; `Equalizer.ProveCentreGain(shape)`
checks the identity behind it in exact arithmetic. `Equalizer.Digital(bands, fs, digits)` is the cascade.
For a symbolic frequency the `Requirements` of the digital sections include $f < f_s/2$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#Equalizer)]

## Crossovers

`CrossoverNetwork.LinkwitzRiley(order, f0)` (orders 2, 4, 8) and `CrossoverNetwork.Butterworth(order, f0)` (orders 1, 3, 5, 7) give a
low-pass and a high-pass with a common denominator, $H_{low} = 1/D(p)$ and $H_{high} = p^n/D(p)$, $p = s/(2\pi f_0)$. A
Linkwitz-Riley way is a squared Butterworth filter, $-6.02$ dB at $f_0$; a Butterworth way is $-3.01$ dB.

The sum is all-pass, $|H_{low} + H_{high}| = 1$, with the right polarity: order 2 needs an inverted high-pass
(`HighPassInverted`), orders 4 and 8 do not, and odd Butterworth orders work with both. `IsSumAllPass` proves
$N(p)N(-p) = D(p)D(-p)$ in exact cyclotomic arithmetic. `LowPass(s)`, `HighPass(s)` and `Sum(s)` are the analog functions,
`Digital(fs)` and `Digital(fs, digits)` the digital pair; the digital high-pass already contains the inversion, so the two
outputs are simply added. The rounding and the `Requirements` of the digital forms are as for the equaliser.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#Crossover)]

## Dynamics curves

`DynamicsCurve.Compressor`, `Limiter`, `Expander` and `Gate` are static curves in dB with threshold $T$, ratio $R$, knee
width $W$ and make-up gain. `Output(level)` and `Gain(level)` are exact rationals, `Segments(x)` gives the pieces as
expressions. Above the knee a compressor gives $T + (x-T)/R$, inside the knee $x + (1/R-1)(x-T+W/2)^2/(2W)$; an expander
acts below the threshold (each segment holds on $[\text{From}, \text{To})$, empty ones are omitted), and `WithRange` limits its attenuation (a soft-knee gate is an expander with a large ratio and a
range).

`Dynamics.SmoothingCoefficient(tau, fs)` is $\alpha = e^{-1/(\tau f_s)}$ for attack and release, as an expression or to
`digits`. `Apply(samples, fs, attack, release)` runs a peak envelope and the curve over samples: a `Sequence` to `digits`, or
measured `double` samples in floating point. Sample rate and times may carry units
(`Apply(samples, 48.Kilohertz(), 5.Milliseconds(), 100.Milliseconds())`); plain numbers are hertz and seconds.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#Dynamics)]

## Distortion and noise

`ToneAnalysis` holds the mean squares of the fundamental $S$, the harmonics $D$ and the noise $N$ and gives exact expressions.

| Member | Definition |
|---|---|
| `ThdRelativeToFundamental` | $\sqrt{D/S}$ |
| `ThdRelativeToTotal` | $\sqrt{D/(S+D)}$ |
| `ThdPlusNoiseRelativeToFundamental`, `...ToTotal` | $\sqrt{(D+N)/S}$, $\sqrt{(D+N)/(S+D+N)}$ |
| `SnrDecibels`, `SinadDecibels` | $10\log_{10}(S/N)$, $10\log_{10}(S/(N+D))$ |
| `EffectiveNumberOfBits` | $\tfrac12\log_2\big(\tfrac23 S/(N+D)\big)$, for a full-scale sine |
| `EffectiveNumberOfBitsAtFullScale(A)` | $\tfrac12\log_2\big(\tfrac23\,\tfrac{A^2}{2}/(N+D)\big)$, full-scale sine of peak amplitude $A$ |

A ratio that would be infinite is `null`. `Distortion` builds it from amplitudes, mean squares, a measured power spectrum
(exact or `double`), a polynomial waveshaper (exact rational harmonics) or a symmetrically clipped sine, whose
fundamental is $\frac2\pi\big(\arcsin c + c\sqrt{1-c^2}\big)$ for the clipping level $c$.

For a tone below full scale use `EffectiveNumberOfBitsAtFullScale`; the property then underestimates the converter.

`Intermodulation.Smpte` relates the sidebands $f_2 \mp n f_1$ to the high tone, `DifferenceFrequency` the component at
$f_2 - f_1$ to the sum of the two tone amplitudes. The forms that read a spectrum throw when a product band overlaps the
band of a tone.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#Distortion)]

## Quantisation and dither

`Quantizer.MidTread(q)`, `MidRise(q)` and `OfBits(n)` (two's complement, full scale $[-1,1)$, clipping) round exact samples,
ties upwards. `NoisePower` is $q^2/12$ and `Quantizer.SineSnr(n)` the level $10\log_{10}(\tfrac32 4^n) \approx 6.02n + 1.76$ dB of a
full-scale sine under the usual model: an error uniform on a step, independent of the signal, and no clipping. At few
bits it is far from the true value: `OfBits(1)` gives 2.49 dB for a full-scale sine, the model 7.78 dB.

| Dither | Density | Variance | `TotalErrorPower` | `ErrorPower` for a constant input, fraction $f$ of a step |
|---|---|---|---|---|
| none | | $0$ | $q^2/12$ | $q^2\min(f,1-f)^2$ |
| rectangular | $1/q$ on $\lvert v\rvert\le q/2$ | $q^2/12$ | $q^2/6$ | $q^2 f(1-f)$ |
| triangular | $(1-\lvert v\rvert/q)/q$ on $\lvert v\rvert<q$ | $q^2/6$ | $q^2/4$ | $q^2/4$ |

`NoiseShaper(h1, h2, ...)` feeds the error back, $v_n = x_n - \sum h_k e_{n-k}$, so that $y - x = (1-\sum h_k z^{-k})\,e$
(`NoiseTransfer`); `NoisePowerGain` is $1+\sum h_k^2$. `Apply` takes dither values from the caller.
`DitherKind` is defined in the [Streaming](streaming.md#dither) assembly, under its namespace `AxiomSharp.SignalProcessing`,
which this module forwards to; its sample conversions generate seeded dither noise.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#Quantization)]

## Room acoustics

`RoomAcoustics` works in SI units with `Rational` data and an explicit speed of sound $c$; irrational results are expressions.

| Member | Value |
|---|---|
| `Sabine` | $T = \frac{24\ln10}{c}\,\frac{V}{A}$ with $A = \sum S_i\alpha_i$ |
| `Eyring` | $T = \frac{24\ln10}{c}\,\frac{V}{-S\ln(1-A/S)}$ |
| `RoomConstant` | $R = AS/(S-A)$ |
| `CriticalDistance` | $\sqrt{QA/(16\pi)}$ |
| `OverlapFrequency` | $\sqrt{c^3T/(4V\ln10)}$, three modes within one half-power bandwidth |
| `FreeFieldPressureLevel`, `RoomPressureLevel` | $L_W + 10\log_{10}\frac{Q}{4\pi r^2}$, $L_W + 10\log_{10}\big(\frac{Q}{4\pi r^2}+\frac4R\big)$ |
| `Delay`, `Distance` | $d/c$, $ct$ |

`RectangularRoom.Modes(fMax, c)` lists all modes $\frac c2\sqrt{\sum (n_i/L_i)^2}$ sorted by frequency, with kind (axial,
tangential, oblique) and degeneracy, decided exactly; `EstimatedModeCount` is the smooth estimate
$\frac{4\pi Vf^3}{3c^3}+\frac{\pi Sf^2}{4c^2}+\frac{Lf}{8c}$ with the total edge length $L$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#Rooms)]

## Comb filter and alignment

`CombFilter(tau, g)` is $y(t) = x(t) + g\,x(t-\tau)$ with $\lvert H(f)\rvert^2 = 1+g^2+2g\cos2\pi f\tau$. `NotchFrequencies`
and `PeakFrequencies` list exact frequencies, $(2k+1)/(2\tau)$ and $k/\tau$ for $g>0$, swapped for $g<0$; `Digital(fs)` gives
the FIR filter when $\tau f_s$ is a whole number. `SpeakerAlignment.Align` delays each loudspeaker by $(d_{\max}-d)/c$ and
reports the delay in samples, the nearest whole number and the remaining error.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#Comb)]

Rooms, delays, speeds and frequencies can be given as quantities (`RectangularRoom`, `Modes`, `ModeFrequency`,
`RoomAcoustics.Delay` and `Distance`, `CombFilter` and its frequencies). A plain number is in m, s, m/s or Hz; the quantity
has to be a rational number of SI units.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#RoomUnits)]

## Exact vs. approximate

Sequences, filters, responses, the Jury test, the squared magnitude and `Dft.Exact` are exact. Designs and transforms that need irrational numbers have a
primary path in rational arithmetic with a requested accuracy; `double` overloads remain as convenience.

| Operation | Rational path | `double` path |
|---|---|---|
| Convolution, correlation, moving average, differences | `Signal.Convolve(Sequence, Sequence)` and the other `Sequence` overloads (exact) | span overloads |
| Windows | `WindowFunctions.Exact(type, length, digits)`: exact where the cosines are rational, e.g. Hann of length 5 is $(0, \frac12, 1, \frac12, 0)$ | `WindowFunctions.Create` |
| FIR design | `FirDesign.LowPass`, `HighPass`, `BandPass` with `Rational` cutoffs and `Gain(Sequence, frequency)`; DC gain exactly 1 (low-pass) or 0 (high-pass) | `double` cutoffs |
| Butterworth, Chebyshev I and II, elliptic | `Rational` edges and specifications with `digits` (1 to 500) | `double` edges: designed in rational arithmetic, rounded at the end; exactly known zeros stay exact |
| Haar and Daubechies wavelets | `Wavelets.ScalingFilter` (exact radicals); `Forward`, `Inverse`, `Decompose`, `Reconstruct` on `Sequence` (to `digits`) | `double` spans |
| CDF 9/7 wavelet | `BiorthogonalWavelets.Cdf97Lifting` (exact radicals); `Cdf97Forward`, `Cdf97Decompose` on `Sequence` (constants to `digits`, exactly invertible); `BiorthogonalFamily.Cdf97` (bounded denominators, packets and best basis) | none |
| LMS, NLMS, RLS, gradient and least-squares lattice | `AdaptiveFilter` on `Sequence` (exact rationals) | `double` spans |
| Frequency response | `ResponseAt(omega, digits)`, `FrequencyResponse(points, digits)` | without `digits` |
| DFT and Hilbert transform | `Dft.Exact` (up to 128), `Dft.Transform` and `Hilbert` on `Sequence` (up to 2048) | `double` spans, `Fft` |
| Periodogram and Welch | `SpectralEstimation` on `Sequence` | `double` spans |
| Short-time Fourier transform | `ShortTimeFourier.Transform` on `Sequence` ($M \le 128$, rational window) | `double` spans |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#RationalPaths)]

The irrational values come from `RationalMath` (roots, exponentials, trigonometric functions). The elliptic design uses the arithmetic-geometric mean
for $K'/K$, theta series for $\mathrm{cd}$ and for the selectivity, and Bulirsch's algorithm for the incomplete integral. A `double` argument of a
Butterworth, Chebyshev or elliptic design is a number like any other: an edge is read by `Rational.FromDouble` (the short decimal such as $0.1 = \tfrac1{10}$ where there is one) and decibels by their shortest decimal form.
The rounding to `double` at the end spares the factors of the zeros that are known exactly: they are multiplied exactly with the rounded rest (the gain and
the other factors), so the coefficients are not all `double` values. These are the zeros at $z = \pm 1$ and a band-stop centre with rational $\cos\omega_0$, for example
$f_1 = 0.1$, $f_2 = 0.4$ with $\cos\omega_0 = 0$.
The `LowPassAt(order, double)` family of Butterworth and Chebyshev pre-warps with `Math.Tan`; pass a `Rational` cutoff for a pre-warp to `digits`.

Floating point only: the FFT, for long signals.

## Limitations and known issues

* `SignalGenerator` sines, sweeps and pink noise are computed in `double`, whatever the sample type. Saw and square waves with `JumpShape.PolyBlep` still alias, only less.
* `BiquadCascade<T>`: a coefficient ramp is stable at every step, but a fast time-varying filter has no guaranteed gain bound; decaying states below $10^{-30}$ are set to zero (an absolute bound, so scale very small signals). Designs of order above two must be split into sections by the caller.
* Resampling filters have at most $2^{22}+1$ taps and factors up to 65536; exact conversion of sequences has a work limit.
* `FftConvolver<T>` rounds the response to `double` and computes in `double`; non-finite input samples are taken as zero.

* **Short-time Fourier transform:** the exact path takes $M \le 128$ and at most $2^{14}$ values (frames times bins), and its cost
  grows with $M^2$ per frame and more in the inverse; the floating-point path takes signals up to $2^{20}$ samples and $2^{24}$ values.
  The built-in windows are symmetric (no periodic variant; pass your own as a `Sequence`). Frames at the edges contain zeros, so the
  spectrogram shows less power there. Where the sum of the squared windows is small, the floating-point inverse amplifies rounding.
  There is no block-wise (streaming) form.
* **Fixed-point filters** are direct form I with one accumulator; other structures, noise shaping, block floating point and
  pipelining are not offered. A recursive filter with rounding can keep oscillating after the input stops (zero-input limit
  cycle); the model shows it for a given input, but there is no search or proof of absence. Bounds are not given for unstable
  sections or poles very close to the unit circle. Irrational design coefficients are read with 40 digits.

* **Not in this slice:** algebraic coefficients of the IIR filter objects (they are rationals accurate to `digits`). Exact forms exist beside them for a rational $t$ only: the poles of the Butterworth low-pass and high-pass (`Butterworth.Factorization`), the coefficients of the Butterworth band designs (`BandFactorization`) and the Chebyshev I, Chebyshev II and elliptic sections (`Sections`, `BandSections`, without a pole list), the elliptic ones for the orders 1, 2 and 4 only (test `ExactStopbandSectionsCheckTheirArguments`). The band forms take the pre-warped edges, not frequencies, and orthogonal wavelet families beyond
  Daubechies-8 (from five vanishing moments on, $P$ has degree four or more). `Cdf97Forward` and `Cdf97Decompose` keep the constants exact in every step, so their rationals grow with the level
  (test `Cdf97FamilyDenominatorsStayBoundedAndAgreeWithCdf97Forward`); `BiorthogonalFamily.Cdf97` rounds instead. The frequency-domain form exists for block LMS only (no per-bin step normalisation, no unconstrained variant). The exact gradient lattice needs `digits` beyond short runs,
  because its rationals grow from sample to sample.
* The multirate resampler is exact and limited to $2^{20}$ products of taps and nonzero samples per call (test `ResamplerBoundCountsOnlyTheProductsWithSamples`); the spectral estimators accept any segment length up to $2^{20}$ (non-power-of-two lengths up to $2^{18}$, see the FFT).
* The elliptic design by order throws where the transition band cannot be resolved at `digits` (attenuation very close to the ripple) and,
  for `double` arguments, where `double` coefficients cannot keep the poles inside the unit circle. `ResponseAt` computes in floating point
  and is not reliable for high orders with narrow bands.
* The frequencies of the unit-circle zeros of band-stop, Chebyshev II and elliptic numerators are approximate where their cosines are irrational
  In the designs with `Rational` edges and `digits` only the frequencies are approximate: every zero pair is a factor $1 - 2c\,z^{-1} + z^{-2}$ with a
  rational $|c| < 1$, and the numerator is their exact product, so the zeros lie exactly on the circle with their multiplicities (an $N$-fold
  band-stop centre is one factor to the power $N$). The `double` edge overloads keep exact only the zeros at $z = \pm 1$ and a rational
  band-stop centre; the product of all other factors is rounded to `double` coefficient by coefficient, so those zeros, and multiple zeros in particular
  (an irrational band-stop centre), are only approximate and not exactly on the circle.
* Wavelet packet bands are in natural order. Symmetric boundaries are offered for the biorthogonal families only; Haar and Daubechies are periodic. The symmetric extension is the whole-sample one for every family, also for the non-symmetric `Cdf13`, and lengths must still be divisible by $2^{\text{levels}}$. For Haar and Daubechies best-basis selection takes no custom cost (`WaveletCost.Of` throws), and the chosen coefficients are rounded to `digits` because they are irrational. Daubechies-8 decides in a field of degree 24, on integer coefficient vectors; it is the slowest family, and the digits of its tree grow with the level.
* For factors up to 65, and for `compensateDelay: true`, `Decimate` and `Interpolate` default to a moving average (or triangle), a weak anti-alias
  filter (first side lobe about $-13$ dB); pass `AntiAliasFilter(M)` to `Resample` for more suppression. Above $M = 511$ the 4095 taps of
  `AntiAliasFilter` widen its transition band.
* Causal filters delay the output; `Multirate.Resample`, `Decimate` and `Interpolate` compensate it (`compensateDelay`) only for symmetric FIR taps of odd length; IIR anti-alias filters keep their phase.
* `Dft.Exact` is limited to $N \le 128$ (about $N^2$ products of cyclotomic numbers of degree $\varphi(\operatorname{lcm}(N,4))$; near the limit a prime length takes about a second forward and ten seconds back; test `ExactDftAgreesWithTheNumericOne`). The floating-point FFT of other lengths uses Bluestein's method with floating-point rounding (test `FftOfAnyLengthMatchesTheDirectSum`); lengths above $2^{18}$ that are not powers of two are rejected (test `FftChecksTheLength`).
* A filter with 30-digit coefficients is much more expensive to analyse exactly (poles, zeros and the Jury table of `Jury()`) than one rounded to `double`: the table entries double in size
  with every row, so it is practical only up to about order 10. `IsStable` uses the fraction-free form and is fast (test `EllipticAndBandDesignsKeepTheirDigits`).
* The exact adaptive filters are limited to 1024 samples and $2^{14}$ weight updates (the number of digits grows with every sample; test `AdaptiveFiltersAreExact`).
* Sequences are causal and start at $n = 0$; filters are causal ($a_0 \ne 0$). Exact IIR output grows in digit count with the length, so `ImpulseResponse(count)` is limited to 65536 samples.
- Levels are limited to ±10000 dB. The distance law assumes a free field without air absorption or reflections.
- `Rms.OfPeriodic` takes the period as given and does not check it; the integral must have a closed form.
- A band is made of whole spectral bins, so a tone near a band edge is assigned by its bin frequencies, and window leakage counts where it falls.
- The digital weighting filters have no correction of the bilinear frequency warping; at 48 kHz they are low at high frequencies.
- Band values from a spectrum sum whole bins; this is not a band filter bank, and low bands need long signals.
- Exact K-weighting is limited to 512 samples (the recursion grows the rationals); longer audio goes through `LoudnessMeter` (`double`).
- The true peak is an estimate by 4-fold oversampling; peaks between those points can be slightly higher. `LoudnessMeter`
  works on whole arrays; for a running signal there is `LiveLoudness` in [Audio](audio.md#live-meters).
- `SlidingMeter` and `SlidingCorrelation` are not thread-safe, count samples that are not finite as 0 and go through the whole
  window (at most $2^{24}$ samples) on every read.
- Equaliser bands are second order. The bandwidth in octaves is the analog definition; towards half the sample rate the bilinear
  transform narrows the digital bandwidth (the gain at $f_0$ stays exact).
- Crossovers are two-way, with a common frequency; Linkwitz-Riley of order 2, 4 and 8, Butterworth of the odd orders up to 7.
- Dynamics processing offers the static curves and one peak envelope with attack and release; there is no RMS detector, side
  chain, hold or look-ahead. The level of the envelope is referred to full scale 1.
- Distortion from a spectrum sums the bins within the given half width; noise inside a signal band is counted with the signal.
  Closed forms of clipped sines cover symmetric hard clipping only, and no noise-weighting is applied.
- `Quantizer` and `NoiseShaper` offer no random number source: dither values come from the caller. The total error powers assume an input
  position that is uniform within a step and no clipping; stability of a noise shaper with a clipping quantiser is not checked.
- Room acoustics is statistical theory and the modes of a rectangular room with rigid walls: no air absorption, no damping of
  modes, no image sources, no frequency-dependent absorption in one call, and no `Units` quantities.
- The comb filter is one delayed copy without feedback. `Digital` needs a whole number of samples up to 64; there is no
  fractional-delay filter, and speaker alignment considers travel time only.
* A recursion from `ToRecursion<T>()` computes in `T`: only the coefficients are exact. Direct form II of a high-order filter with clustered poles is sensitive to their rounding; prefer `FilterSections`.

## See also

<xref:AxiomSharp.SignalProcessing.Sequence>, <xref:AxiomSharp.SignalProcessing.DigitalFilter>, <xref:AxiomSharp.SignalProcessing.Jury>, <xref:AxiomSharp.SignalProcessing.FirDesign>,
<xref:AxiomSharp.SignalProcessing.Butterworth>, <xref:AxiomSharp.SignalProcessing.ButterworthFactorization>, <xref:AxiomSharp.SignalProcessing.WaveletPackets>, <xref:AxiomSharp.SignalProcessing.WaveletCost>, <xref:AxiomSharp.SignalProcessing.Dft>, <xref:AxiomSharp.SignalProcessing.Fft>.
Related modules: [Control](control.md) (continuous-time transfer functions), [Calculus](calculus.md) (z-transforms), [Core](core.md) (polynomials and roots).
