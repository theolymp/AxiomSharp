# Signal Processing

`AxiomSharp.SignalProcessing` is the module for discrete-time signals and digital filters. Sequences and filters are exact over $\mathbb{Q}$:
**convolution and correlation**, **moving averages and differences**, the bridge to the **z-transform**, **digital filters** with exact
difference-equation evaluation, impulse and step responses, poles and zeros and the **Jury stability test**, and the exact squared magnitude as a
rational function of $\cos\omega$. Designs that need irrational numbers are floating point and cross-checked by exact properties:
**window functions**, **FIR design** by windowed sinc, **Butterworth**, **Chebyshev** (types I and II) and **elliptic** (Cauer) low-, high-, band-pass and band-stop filters, the **discrete Fourier transform**
(exact for up to 24 points), the **FFT**, the **Hilbert transform**, **multirate** processing (exact, polyphase resampling), **power spectral density**
estimates (periodogram and Welch), **orthogonal wavelets** (Haar and Daubechies-4, multi-level), the **biorthogonal CDF 5/3 wavelet** (exact lifting) and **LMS, NLMS and RLS adaptive filters**.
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
When one fails the roots decide between `Stability.Marginal` (no root outside, simple roots on the circle: bounded but not decaying) and `Stability.Unstable`
(a root outside, or a repeated root on the circle). For $z^2 - \tfrac32 z + \tfrac12 = (z-1)(z-\tfrac12)$ the condition $P(1) > 0$ fails with $P(1) = 0$ and the
root $1$ lies on the circle, so the class is marginal.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Jury)]

### Frequency response

With $\omega$ in radians per sample, $|P(e^{-j\omega})|^2 = r_0 + 2\sum_{k \ge 1} r_k \cos k\omega$ where $r_k = \sum_i p_i p_{i+k}$, and
$\cos k\omega = T_k(\cos\omega)$ with the Chebyshev polynomial $T_k$. `MagnitudeSquared()` therefore returns $|H(e^{j\omega})|^2$ as an exact
rational function of $c = \cos\omega$ (`CosineRational`: `Numerator`, `Denominator`, `Evaluate(c)`, `ToExpression()`).
For the moving average $y[n] = (x[n] + x[n-1])/2$: $r_0 = \tfrac12$, $r_1 = \tfrac14$, so $|H|^2 = \tfrac12 + \tfrac12 c = \tfrac{1 + c}{2}$.
`ResponseAt(omega)` gives the complex $H(e^{j\omega})$ and `FrequencyResponse(points)` samples magnitude and phase on $[0, \pi]$ (floating point).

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
`Butterworth.LowPass(N, t)` builds the filter (order 1 to 8): all zeros at $z = -1$, unit DC gain, poles $p_k = (1 + s_k)/(1 - s_k)$ from the analog poles
$s_k = t\,e^{j\pi(2k+N-1)/(2N)}$ (roots of unity scaled by $t$). The coefficients are algebraic numbers, so they are computed in floating point and rounded to rationals.
For $N = 2$, $t = 1$ the filter is $\dfrac{1 + 2w + w^2}{(2+\sqrt2) + (2-\sqrt2)\,w^2}$ in $w = z^{-1}$. `LowPassAt(N, f)` takes the cutoff in cycles per sample.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Design)]

## Chebyshev filters

`ChebyshevI` has the analog squared magnitude $1/(1 + \varepsilon^2 T_N^2(\Omega/t))$ with $\varepsilon = \sqrt{10^{R_p/10} - 1}$ for a passband ripple of $R_p$ dB
and Chebyshev polynomials $T_N$. Its gain at the cutoff is exactly $10^{-R_p/20}$; the passband oscillates between that level and the DC gain,
which is $1$ for odd orders and $10^{-R_p/20}$ for even orders. `ChebyshevII` has the stopband ripple $\delta = 10^{-A_s/20}$ with
$\varepsilon = \delta/\sqrt{1 - \delta^2}$ and is maximally flat in the passband: its gain at the stopband edge is exactly $\delta$ and its DC gain is $1$.

Both use the bilinear transform of Butterworth with the pre-warped edge $t = \tan(\omega/2)$ (a rational number), so `ChebyshevI.LowPass(N, Rp, t)`,
`ChebyshevI.HighPass`, `ChebyshevII.LowPass(N, As, t)` and `ChebyshevII.HighPass` have the same shape as `Butterworth.LowPass`; `...At(N, ..., f)` takes the
frequency in cycles per sample. The high-pass is the low-pass prototype under $s \mapsto t/s$. Orders are 1 to 8; the ripple is at most 10 dB and the
stopband attenuation at most 100 dB. The poles are real algebraic numbers, so the coefficients are rounded to rationals (accuracy about $10^{-14}$).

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
the nome series. Odd orders have unit gain at DC (low-pass) or Nyquist (high-pass), even orders $10^{-R_p/20}$, and the coefficients are rounded to rationals as
for the Chebyshev designs. Orders are 1 to 8 (`EllipticFilter.MaxOrder`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Elliptic)]

**Elliptic band-pass and band-stop** filters are specified by four edges: `EllipticFilter.BandPassAt(Rp, As, fp1, fp2, fs1, fs2)` with
$f_{s1} < f_{p1} < f_{p2} < f_{s2}$ and `BandStopAt(Rp, As, fp1, fp2, fs1, fs2)` with $f_{p1} < f_{s1} < f_{s2} < f_{p2}$. Each stopband edge is mapped to the
prototype frequency $|\Omega^2 - \Omega_0^2|/(B\,\Omega)$ (its reciprocal for the band-stop); the smaller value sets the selectivity, so the passband edges are
exact and at most one stopband edge is tight. `BandPassOrder` and `BandStopOrder` return the prototype order $N$ (1 to 8); the filter has order $2N$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#EllipticBands)]

**Band-pass and band-stop** designs follow the same route: `Butterworth.BandPassAt(N, f1, f2)` and `Butterworth.BandStopAt(N, f1, f2)` (order 1 to 8) and `ChebyshevI.BandPassAt(N, Rp, f1, f2)` and `ChebyshevI.BandStopAt(N, Rp, f1, f2)` take the edges $0 < f_1 < f_2 < 0.5$ in cycles per sample.
`ChebyshevII.BandPassAt(N, As, f1, f2)` and `ChebyshevII.BandStopAt(N, As, f1, f2)` take the stopband edges, where the magnitude equals $10^{-A_s/20}$: the
band-pass is monotonic between them (unit gain at the centre) and equiripple outside; the band-stop is equiripple between them (unit gain at DC and Nyquist).
Their prototype is the Chebyshev II low-pass with its finite zeros, which the band transform maps as the poles are (zeros at infinity become $s=0$ and $s=\infty$ for the
band-pass, $s = \pm j\Omega_0$ for the band-stop). The prototype poles are transformed analogly ($s^2 - Bp\,s + \Omega_0^2 = 0$ for the band-pass, $s^2 - (B/p)\,s + \Omega_0^2 = 0$ for the band-stop, with $\Omega = \tan(\pi f)$, $B = \Omega_2 - \Omega_1$, $\Omega_0^2 = \Omega_1\Omega_2$) and then mapped bilinearly. The result has order $2N$. For Butterworth the $-3$ dB points lie exactly at $f_1$ and $f_2$; the band-pass has unit gain at the centre frequency, the band-stop unit gain at DC and at Nyquist (for Chebyshev I the prototype's DC value sets the gain). The coefficients are rounded to rationals as for the low-pass designs.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#ChebyshevIIBand)]

## Multirate processing

`Multirate` changes the sampling rate of an exact `Sequence`: `Downsample(x, M)` keeps $x[Mk]$, `Upsample(x, L)` inserts zeros, and `Decimate` and `Interpolate`
filter with an anti-alias or anti-image filter first (default: the moving average of the factor, which holds a constant input; interpolation multiplies by $L$).
`Resample(x, L, M, h)` changes the rate by $L/M$ with the FIR taps $h$ in polyphase form: $y[m] = L\sum_j h[j]\,x_{\mathrm{up}}[Mm - j]$, where $x_{\mathrm{up}}$ is the
zero-stuffed input, so only the nonzero products are summed. By default the output keeps the delay of the causal filter; with `compensateDelay: true`
and symmetric taps of odd length $T$ the delay $D = (T-1)/2$ (at the upsampled rate) is removed, $y[m] = L\sum_j h[j]\,x_{up}[Mm + D - j]$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Multirate)]

## Spectral estimation

`SpectralEstimation.Periodogram(x, fs, window)` returns the one-sided density $P_k = \frac{2}{f_s U}\lvert\sum_n w_n x_n e^{-2\pi jkn/N}\rvert^2$ for
$0 < k < N/2$ with $U = \sum_n w_n^2$ (the factor 2 folds the negative frequencies). Summed over the bins with the width $f_s/N$, it gives the mean square of $x$ for a rectangular window: a cosine
of period 8 has $P_1 = 4$ at $f_s = 1$, because $|X_1| = 4$. `Welch(x, L, overlap, fs, window)` averages the periodograms of segments of length $L$
(Hann window by default); without overlap, a signal of two identical periods of length $L$ gives the periodogram of one period.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Spectrum)]

## Wavelets

`Wavelets` implements the orthogonal transforms of `WaveletFamily.Haar` (the averages and differences with $1/\sqrt2$) and `WaveletFamily.Daubechies4`
(low-pass $(1 + \sqrt3,\ 3 + \sqrt3,\ 3 - \sqrt3,\ 1 - \sqrt3)/(4\sqrt2)$) with periodic boundaries. One level is
$a[k] = \sum_n h[n]\,x[(2k + n) \bmod N]$ and $d[k] = \sum_n g[n]\,x[(2k+n) \bmod N]$ with $g[n] = (-1)^n h[L - 1 - n]$; `Forward` and `Inverse` are one level,
`Decompose(x, family, levels)` and `Reconstruct` the multi-level pair (the length must be divisible by $2^{\text{levels}}$). The transform preserves energy:
$\sum_k a_k^2 + \sum_k d_k^2 = \sum_n x_n^2$. Daubechies-4 has two vanishing moments, so its details vanish on constants and linear ramps away from the wrap-around.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Wavelets)]

`BiorthogonalWavelets.Cdf53Forward` and `Cdf53Inverse` give one level of the biorthogonal (5,3) lifting transform (the LeGall wavelet) over the rationals, with periodic boundaries. It is exact: the inverse reproduces the input, a constant has zero details, and a linear ramp has zero details away from the wrap-around. Its analysis high-pass has two vanishing moments, so a quadratic has a constant detail $-1$ there.

## Adaptive filters

`AdaptiveFilter.Lms(x, d, taps, mu)` and `Nlms(x, d, taps, mu, regularization)` train an FIR filter on the input $x$ towards the desired signal $d$:
$y[n] = w^{\mathsf T}u[n]$, $e[n] = d[n] - y[n]$ and $w \leftarrow w + \mu\,e[n]\,u[n]$ (LMS) or $w \leftarrow w + \mu\,e[n]\,u[n]/(\varepsilon + \lVert u[n]\rVert^2)$ (NLMS),
where $u[n]$ is the delay line of $x$. The result holds the final weights and the output and error sequences. With one tap and $u^2 = 1$ the LMS error
contracts by $1 - \mu$ per sample, and NLMS with $\varepsilon = 0$ and $\mu = 1$ reaches the exact weight in one step. The step is not checked against the stability bound $2/(M\sigma_x^2)$ before the run (that bound is sufficient, not necessary); a run that diverges raises `InvalidOperationException` instead of returning infinities. The taps are limited to 512 and
the work (samples times taps) to $2^{24}$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Adaptive)]

`AdaptiveFilter.Rls(x, d, taps, forgetting, delta)` is recursive least squares: the exact least-squares solution of the exponentially weighted problem, updated per sample with the inverse correlation matrix $P$ (starting at $I/\delta$). With forgetting factor $\lambda = 1$ and constant input 1 it gives the running mean $w_n = n/(n+1)$ for desired value 1. The cost per sample is quadratic in the taps (at most 64).

## Fourier transforms

The discrete Fourier transform is $X[k] = \sum_{n=0}^{N-1} x[n]\,e^{-2\pi j kn/N}$. `Dft.Exact(x)` computes it for $N \le 24$ with the roots of unity as exact
cyclotomic numbers (`Dft.InverseExact` inverts it); for $x = (1, 2, 3, 4)$ the result is $(10, -2+2j, -2, -2-2j)$, for $(1, 0, 0, 0)$ all ones, for $(1, 1, 1, 1)$ it is $(4, 0, 0, 0)$.
`Dft.Transform` is the direct floating-point sum (up to 8192 samples), and `Fft.Transform` / `Fft.Inverse` the FFT: iterative radix-2 for lengths that are powers of two up to $2^{20}$, Bluestein's chirp method for any other length up to $2^{18}$ (`Fft.MaxArbitraryLength`).
`Hilbert.AnalyticSignal` zeroes the negative frequencies of the spectrum and doubles the positive ones; its imaginary part is the Hilbert transform
(`Hilbert.Transform`, $\cos \mapsto \sin$) and its magnitude the envelope (`Hilbert.Envelope`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Dft)]

## Exact vs. approximate

Sequences, filters, responses, the Jury test, the squared magnitude and `Dft.Exact` are exact. Window functions, FIR and Butterworth design, `Signal`, the FFT and the
Hilbert transform are floating point (`double`); the Butterworth coefficients are rounded to rationals. Where a design is irrational, the exact rational function of $\cos\omega$
or the exact DFT is the reference the tests compare with.

## Limitations and known issues

* **Not in this slice:** the exact (algebraic) coefficients of the Chebyshev and band designs, and wavelet families beyond
  Haar, Daubechies-4 and CDF 5/3 (no other biorthogonal or packet transforms). Adaptive filters have no lattice or frequency-domain forms.
* The multirate resampler is exact but quadratic in the output length times the taps (bounded to $2^{20}$ products per call); the spectral estimators accept any segment length up to $2^{20}$ (non-power-of-two lengths up to $2^{18}$, see the FFT).
* `Decimate` and `Interpolate` default to a moving average, which is a weak anti-alias filter for factors above 65 (the moving-average limit); pass an explicit `DigitalFilter` there.
* Causal filters delay the output; `Multirate.Resample`, `Decimate` and `Interpolate` compensate it (`compensateDelay`) only for symmetric FIR taps of odd length; IIR anti-alias filters keep their phase.
* `Dft.Exact` is limited to $N \le 24$ (about $N^2$ products of cyclotomic numbers of degree $\varphi(\operatorname{lcm}(N,4))$; test `ExactDftAgreesWithTheNumericOne`). The floating-point FFT of other lengths uses Bluestein's method with floating-point rounding (test `FftOfAnyLengthMatchesTheDirectSum`); lengths above $2^{18}$ that are not powers of two are rejected (test `FftChecksTheLength`).
* `Jury.Analyze` decides marginal versus unstable by the roots of the polynomial; a root within the numeric error bound of the unit circle that has no exact form counts as on the circle.
* Butterworth poles are not given in exact algebraic form (the filter has rounded rational coefficients); the exact property is `Butterworth.MagnitudeSquared`.
* Sequences are causal and start at $n = 0$; filters are causal ($a_0 \ne 0$). Exact IIR output grows in digit count with the length, so `ImpulseResponse(count)` is limited to 65536 samples.

## See also

<xref:AxiomSharp.SignalProcessing.Sequence>, <xref:AxiomSharp.SignalProcessing.DigitalFilter>, <xref:AxiomSharp.SignalProcessing.Jury>, <xref:AxiomSharp.SignalProcessing.FirDesign>,
<xref:AxiomSharp.SignalProcessing.Butterworth>, <xref:AxiomSharp.SignalProcessing.Dft>, <xref:AxiomSharp.SignalProcessing.Fft>.
Related modules: [Control](control.md) (continuous-time transfer functions), [Calculus](calculus.md) (z-transforms), [Core](core.md) (polynomials and roots).
