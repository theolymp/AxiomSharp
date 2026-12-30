# Audio

`AxiomSharp.Audio` handles sampled audio: buffers with exact sample rates and durations, files, editing, sample rate
conversion, test signals and real-time filters. Sample data are `float` or `double`; rates, durations, filter lengths and
integer samples are exact. It builds on [Streaming](streaming.md) and [SignalProcessing](signal-processing.md).

```csharp
using AxiomSharp.Audio;
```

## Buffers

`AudioBuffer<T>` stores one array per channel. The sample rate is a `Rational`, so `Duration` is exact. `Slice` returns a
view without copying, `buffer[channel]` a read-only span.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioToolkitExamples.cs#Buffers)]

## Spectra

`Periodogram`, `Welch` and `Spectrogram` take the samples and the rate from the buffer, so the frequencies are in hertz. Without a
`channel` they use the mix, the average of the channels (for a mid/side buffer the mid channel); the scaling is that of
[spectral estimation](signal-processing.md#spectral-estimation) and the
[short-time Fourier transform](signal-processing.md#short-time-fourier-transform). `Memory(channel)` gives one channel that can
be stored, without a copy.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioToolkitExamples.cs#Spectra)]

## Generators

`ToneGenerator` makes sines, linear and exponential sweeps, seeded white and pink noise, and sawtooth and square waves
whose jumps are smoothed by PolyBLEP (less aliasing, not none). Pink noise is white noise through eight pole-zero
sections; its slope of $-3$ dB per octave is an approximation.

## Editing

Every operation returns a new buffer (or a view): `Slice`, `Remove`, `Concat`, `Insert`, `Reverse`, `Gain`, `Mix`,
`MapChannels`, `ToMono`, `ToStereo`, `ToMidSide`, `FadeIn`, `FadeOut`, `Crossfade` (linear or equal power),
`NormalizePeak`, `NormalizeLoudness` (the meter of SignalProcessing), `RemoveDc`, `FindSilence` and `TrimSilence`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioToolkitExamples.cs#Editing)]

## Files

`Wav.Read` and `Wav.Write` handle whole files; `WavReader` and `WavWriter` work block by block, also asynchronously and
on streams that cannot seek. Supported are PCM with 8, 16, 24 and 32 bits, float with 32 and 64 bits,
`WAVE_FORMAT_EXTENSIBLE` and RF64. `AiffReader` reads AIFF and the uncompressed AIFC forms. Unknown chunks are skipped.
A file written into a pipe, with the data size left open, is read to the end of the stream; `Frames` is then `null` if the
stream cannot seek. Every length in a header is checked, memory grows with the data actually read, and damaged input raises
`InvalidDataException`. Other decoders can be connected by implementing `IAudioReader`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioToolkitExamples.cs#Files)]

## Exact integer samples

`Wav.ReadPcm` keeps the stored integers. A sample is the `Rational` $v / 2^{b-1}$, so exact methods of SignalProcessing
apply without any rounding.

## Sample rate conversion

`ResampleFilter.Design` computes a Kaiser-windowed low-pass filter from the two rates, the stop band attenuation (20 to
180 dB) and the band edges. With $L/M$ the reduced ratio of the rates, the input is upsampled by $L$, filtered and every
$M$-th value kept; only these values are computed (polyphase). Length and delay are exact numbers. The tests measure
ripple and attenuation of several designs. `Resampler<T>` converts streams; the block sizes do not change the result.
`ResampleFilter.Apply` converts a `Sequence` of rationals exactly, with the double-valued taps taken as exact binary
fractions. `ArbitraryResampler<T>` handles ratios between 1/32 and 32 that need not be fractions of small integers.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioToolkitExamples.cs#Resampling)]

## Real-time filters

`BiquadCascade<T>` runs second-order sections on spans without allocating. Unstable coefficients are rejected, decaying
states are set to zero before they become denormal, and `SetCoefficients` can move to new values over a number of
samples. The stable region is convex, so every intermediate set of coefficients is stable.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioToolkitExamples.cs#Biquads)]

## Effects

Every effect is an `AudioEffect<T>` (`float` or `double`): a block processor over interleaved frames of one or two channels
that keeps its state across blocks, allocates nothing while processing and gives the same output for any block size.
Parameters are rationals; changes while running are ramped over `SmoothingTime` (10 ms). The effects live in this package
because they are sample processing; the exact filter and curve theory stays in SignalProcessing.

### Chains, delay and echo

`a.Then(b)` is a series, `Effects.Parallel(a, b)` a sum, `a.Mix(wet)` a dry/wet mix, `Effects.Stereo(l, r)` two mono effects
on two channels; a chain is itself an effect, and mono block processors such as `BiquadCascade<T>` fit with `Then`. `Latency`
and `Tail` are in frames and add up; `Render` returns the output aligned with the input and longer by the tail. `DelayEffect`
(fractional delay with feedback) has an exact impulse response and transfer function; `PingPongDelay` changes sides.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#Chains)]

### Modulation

`Tremolo`, `RingModulator`, `AutoPan`, `Phaser` (swept all-pass chain) and `ModulatedDelay` with the settings
`ModulatedDelays.Vibrato`, `Chorus` and `Flanger`. A triangle oscillator takes rational values at rational phases, so
`Tremolo.Gain(n)` and `ModulatedDelay.DelayAt(n)` give exact references. The all-pass coefficient at a fixed frequency is
$a = (t-1)/(t+1)$ with $t = \tan(\pi f/f_s)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#Modulation)]

### Stereo

`Panner` uses $\cos\theta$, $\sin\theta$ with $\theta = (p+1)\pi/4$ (constant power); `StereoWidth` scales the side signal
$(L-R)/2$ by $w$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#Stereo)]

### Drive

`Drive.HardClip`, `SoftClip` ($x - x^3/3$) and `Polynomial`, optionally oversampled 2, 4 or 8 times (latency 32 frames).
`Harmonics` gives the exact distortion of a sine from the analysis of [distortion](signal-processing.md).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#Drive)]

### Reverb

`FdnReverb` is a feedback delay network with a Householder matrix and the line gains $g_i = 10^{-3 d_i/(f_s T_{60})}$: every
path loses 60 dB in $T_{60}$, and since the matrix is orthogonal and all $g_i \lt 1$ the loop is stable. `ConvolutionReverb`
convolves with an impulse response by partitioned FFT; its latency is one partition and it equals direct convolution up to
rounding (tests: below $10^{-10}$ for 777 taps). Both are wet only.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#Reverb)]

### Dynamics

`DynamicsProcessor` runs a `DynamicsCurve` (compressor, limiter, expander, gate) block by block, with stereo link.
`LookAheadLimiter` delays the signal by the look-ahead $L$ and applies the average over $L$ values of the held minimum gain;
all of them include the sample that leaves, so no output exceeds the ceiling (up to rounding).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#StreamingDynamics)]

### Bitcrusher

`Bitcrusher` holds samples at a reduced rate (on purpose without anti-alias filter unless asked for) and quantises to $b$
bits, also fractional ones (step $2^{1-b}$), with optional dither and the error feedback of `NoiseShaper`. For whole bits it
follows the exact `Quantizer` and `NoiseShaper`; `ErrorPower` is the model $q^2/12$, $q^2/6$, $q^2/4$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#Crusher)]

## Limitations and known issues

- The spectra of a buffer are computed in double precision; `ToSequence` and `SpectralEstimation` give rational results for one
  channel, there is no exact mix. Periodogram and Welch take at most $2^{20}$ frames (about 21 s at 48 kHz).
- No playback or recording and no decoders for compressed formats.
- AIFF can be read but not written; WAV metadata chunks are skipped and not written.
- Files have at most 65535 bytes per frame.
- Resampling filters have at most $2^{22}+1$ taps and factors up to 65536; exact conversion of sequences has a work limit.
- A coefficient ramp is stable at every step, but a fast time-varying filter has no guaranteed gain bound.
- Filter designs from SignalProcessing of order above two must be split into second-order sections by the caller.
- Effects compute in double precision; parameters and references are exact, the processing is not.
- Feedback gains are limited to a magnitude of 0.999999.
- Effects handle one or two channels and one sample rate; a chain does not resample, and `SmoothingTime` is set per effect.
- Modulated and fractional delays interpolate linearly, which attenuates high frequencies.
- Oversampling and the crusher's anti-alias filter reduce aliasing, they do not remove it.
- The network reverb has no damping filters: all frequencies decay alike. Convolution costs grow with response length per partition.
- Delay and phaser settings are time-varying while they ramp or are swept; no gain bound is proven for that.
- Tails are estimates for feedback effects (60 dB of the echo gain; 50 ms for the phaser).
