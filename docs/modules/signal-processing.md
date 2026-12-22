# Signal Processing

`AxiomSharp.SignalProcessing` is the module for discrete-time signals and digital filters. Sequences and filters are exact over $\mathbb{Q}$:
**convolution and correlation**, **moving averages and differences**, the bridge to the **z-transform**, **digital filters** with exact
difference-equation evaluation, impulse and step responses, poles and zeros and the **Jury stability test**, and the exact squared magnitude as a
rational function of $\cos\omega$. Designs that need irrational numbers are floating point and cross-checked by exact properties:
**window functions**, **FIR design** by windowed sinc, **Butterworth** low-pass filters, the **discrete Fourier transform** (exact for up to eight points),
the **FFT** and the **Hilbert transform**. Operations report worked steps (`Steps.Capture`).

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

## Fourier transforms

The discrete Fourier transform is $X[k] = \sum_{n=0}^{N-1} x[n]\,e^{-2\pi j kn/N}$. `Dft.Exact(x)` computes it for $N \le 8$ with the roots of unity as exact
cyclotomic numbers (`Dft.InverseExact` inverts it); for $x = (1, 2, 3, 4)$ the result is $(10, -2+2j, -2, -2-2j)$, for $(1, 0, 0, 0)$ all ones, for $(1, 1, 1, 1)$ it is $(4, 0, 0, 0)$.
`Dft.Transform` is the direct floating-point sum (up to 8192 samples), and `Fft.Transform` / `Fft.Inverse` the iterative radix-2 FFT for lengths that are powers of two up to $2^{20}$.
`Hilbert.AnalyticSignal` zeroes the negative frequencies of the spectrum and doubles the positive ones; its imaginary part is the Hilbert transform
(`Hilbert.Transform`, $\cos \mapsto \sin$) and its magnitude the envelope (`Hilbert.Envelope`).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/SignalProcessingExamples.cs#Dft)]

## Exact vs. approximate

Sequences, filters, responses, the Jury test, the squared magnitude and `Dft.Exact` are exact. Window functions, FIR and Butterworth design, `Signal`, the FFT and the
Hilbert transform are floating point (`double`); the Butterworth coefficients are rounded to rationals. Where a design is irrational, the exact rational function of $\cos\omega$
or the exact DFT is the reference the tests compare with.

## Limitations and known issues

* **Not in this slice:** IIR design beyond Butterworth low-pass (Chebyshev, elliptic, high-pass and band-pass transformations), multirate processing, adaptive filters, spectral estimation
  and wavelets are not available.
* `Dft.Exact` is limited to $N \le 8$; the FFT needs a power-of-two length (test `FftChecksTheLength`), and so does the Hilbert transform.
* `Jury.Analyze` decides marginal versus unstable by the roots of the polynomial; a root within the numeric error bound of the unit circle that has no exact form counts as on the circle.
* Butterworth poles are not given in exact algebraic form (the filter has rounded rational coefficients); the exact property is `Butterworth.MagnitudeSquared`.
* Sequences are causal and start at $n = 0$; filters are causal ($a_0 \ne 0$). Exact IIR output grows in digit count with the length, so `ImpulseResponse(count)` is limited to 65536 samples.

## See also

<xref:AxiomSharp.SignalProcessing.Sequence>, <xref:AxiomSharp.SignalProcessing.DigitalFilter>, <xref:AxiomSharp.SignalProcessing.Jury>, <xref:AxiomSharp.SignalProcessing.FirDesign>,
<xref:AxiomSharp.SignalProcessing.Butterworth>, <xref:AxiomSharp.SignalProcessing.Dft>, <xref:AxiomSharp.SignalProcessing.Fft>.
Related modules: [Control](control.md) (continuous-time transfer functions), [Calculus](calculus.md) (z-transforms), [Core](core.md) (polynomials and roots).
