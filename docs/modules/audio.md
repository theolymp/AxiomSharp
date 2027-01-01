# Audio

`AxiomSharp.Audio` handles sampled audio: buffers with exact sample rates and durations, files, editing, sample rate
conversion, test signals and real-time filters. Sample data are `float` or `double`; rates, durations, filter lengths and
integer samples are exact. It builds on [Streaming](streaming.md) and [SignalProcessing](signal-processing.md).

```csharp
using AxiomSharp.Audio;
```

## Units

Sample rates, frequencies and times can carry their unit. A time is in seconds only when it is a plain number; milliseconds
are said by the unit. The quantity is read once when the object is made (a `double` with 15 significant digits), nothing
happens per sample, and the numbers give exactly the same output.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioExamples.cs#Units)]

- `SamplingRate` takes a number of frames per second or a frequency; `DurationValue` and `HertzValue` take quantities only.
- A frequency in rad/s does not fit a parameter in Hz (it does not compile; an untyped quantity throws).
- Members whose only physical parameter is the sample rate (buffer factories, drive, bit crusher, convolution, panner,
  width), properties such as `Rate` and `DelaySamples`, decibels, ratios and sample counts stay numbers.
  `Resample` also takes the new rate with its unit.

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

`ToneGenerator` puts the samples of [`SignalGenerator`](signal-processing.md#test-signals) into mono buffers: sines, linear
and exponential sweeps, seeded white and pink noise, and sawtooth and square waves whose jumps are smoothed by PolyBLEP.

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

## Sample rate conversion and filters

`Resample` and `Filter` of a buffer run the [resampler](signal-processing.md#sample-rate-conversion) and the
[biquad cascade](signal-processing.md#biquad-cascades) of SignalProcessing over every channel. The same classes work on
streams of blocks.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioToolkitExamples.cs#Resampling)]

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
convolves with an impulse response by partitioned FFT
([`FftConvolver`](signal-processing.md#block-convolution)); its latency is one partition and it equals direct convolution up to
rounding (tests: below $10^{-10}$ for 777 taps). Both are wet only.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#Reverb)]

`RoomReverb` is the one for listening: mono in, stereo out, pre-delay, four all-pass filters and eight damped delay lines.
The decay time is $T$ (`seconds`) at 0 Hz and $T_h$ (`highSeconds`, default $T/3$) at $f_s/2$, and falls in between. With
the line gains $g_i = 10^{-3 d_i/(f_s T)}$ and $g_{h,i} = 10^{-3 d_i/(f_s T_h)}$ the low-pass $g_i(1-p_i)/(1-p_i z^{-1})$
has the pole $p_i = (g_i - g_{h,i})/(g_i + g_{h,i})$; `LineGain`, `HighLineGain` and `LinePole` give them exactly. For
$T_h = T$ each output has, within 1 dB for $T$ from 1 to 10 s, the energy of `FdnReverb`. With $T = 1.6$ s the echo
density (20 ms window, 1 for Gaussian noise) is above 0.8 at 100 ms, `FdnReverb` is below 0.2 there. `Mix(wet)` puts the
dry signal on both sides. Changing `DecayTime` keeps the ratio $T_h/T$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AudioEffectExamples.cs#RoomReverb)]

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

## Live meters

The meters take interleaved blocks or an `AudioBuffer`, allocate nothing while processing and give the same values for any
block sizes. `Reset` starts again.

- `LiveLoudness` is [`LoudnessMeter`](signal-processing.md#loudness) for a running signal: `Momentary`, `ShortTerm`,
  `Integrated`, `Range` and `MaxTruePeak`. After the same samples `Report()` equals `LoudnessMeter.Measure` (tested within
  $10^{-9}$). `MaxTruePeak` is 16 samples behind; `Report()` also counts the peaks of the samples not yet covered, as if the
  signal ended there.
- `LevelMeter` gives per channel the sample peak, true peak, a held peak that falls by `FallRate` dB per second after `Hold`,
  RMS and crest factor over `Window` (0.3 s by default) and the number of clipped samples. `RmsDb` has a full-scale square
  wave at 0 dB, so a full-scale sine reads $-3.01$ dB.
- `StereoMeter` gives the correlation of left and right, the balance $10\log_{10}(\sum R^2/\sum L^2)$ and the RMS of mid
  $(L+R)/2$ and side $(L-R)/2$ over the window. A correlation below 0 warns of cancellation in mono.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LiveMeterExamples.cs#Meters)]

`DynamicsProcessor` and `LookAheadLimiter` implement `IGainReduction`: `GainReduction` is the reduction in dB at the end of
the last block without the make-up gain, `ReadMaxGainReduction()` the largest since its last call. Both can be read from
another thread than the processing one.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/LiveMeterExamples.cs#GainReduction)]

## Limitations and known issues

- The spectra of a buffer are computed in double precision; `ToSequence` and `SpectralEstimation` give rational results for one
  channel, there is no exact mix. Periodogram and Welch take at most $2^{20}$ frames (about 21 s at 48 kHz).
- No playback or recording and no decoders for compressed formats.
- AIFF can be read but not written; WAV metadata chunks are skipped and not written.
- Files have at most 65535 bytes per frame.
- The limits of the resampler and of biquad cascades are listed with [SignalProcessing](signal-processing.md#limitations-and-known-issues).
- Effects compute in double precision; parameters and references are exact, the processing is not.
- Feedback gains are limited to a magnitude of 0.999999.
- Effects handle one or two channels and one sample rate; a chain does not resample, and `SmoothingTime` is set per effect.
- Modulated and fractional delays interpolate linearly, which attenuates high frequencies.
- Oversampling and the crusher's anti-alias filter reduce aliasing, they do not remove it.
- `FdnReverb` has no damping filters (all frequencies decay alike) and its echoes stay sparse; it sounds grainy.
  Convolution costs grow with response length per partition.
- `RoomReverb` has one first-order low-pass per line: only the decay times at 0 Hz and at $f_s/2$ can be chosen, and for short
  $T$ the fall starts at low frequencies. It is mono in, has no modulation and no model of a particular room (no early
  reflections of walls). Its delays are primes at 48 kHz; at other rates they are scaled and rounded down.
- `RoomReverb` is quieter than `FdnReverb` for short times (about 1.1 dB at 0.5 s, 12 dB at 0.1 s), and damping lowers its
  energy (about 2.9 dB at $T = 1.6$ s with the default $T_h$). Its level factor 5/36 is calibrated, not derived.
- Delay and phaser settings are time-varying while they ramp or are swept; no gain bound is proven for that.
- Tails are estimates for feedback effects (60 dB of the echo gain; 50 ms for the phaser).
- The meters are not thread-safe (only the gain reduction can be read from another thread) and count samples that are not
  finite as 0. `LiveLoudness` allocates after its reserved duration (one hour by default); `Integrated` and `Range` go through
  all blocks when read. `LiveLoudness` is no certified meter, like `LoudnessMeter`.
- The gain reduction is 0 in digital silence, and `Reset`, `Flush` and `Render` clear it.
