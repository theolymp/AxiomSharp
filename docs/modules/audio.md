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

## Limitations and known issues

- No playback or recording and no decoders for compressed formats.
- AIFF can be read but not written; WAV metadata chunks are skipped and not written.
- Files have at most 65535 bytes per frame.
- Resampling filters have at most $2^{22}+1$ taps and factors up to 65536; exact conversion of sequences has a work limit.
- A coefficient ramp is stable at every step, but a fast time-varying filter has no guaranteed gain bound.
- Filter designs from SignalProcessing of order above two must be split into second-order sections by the caller.
