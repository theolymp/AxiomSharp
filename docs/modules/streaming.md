# Streaming

`AxiomSharp.Streaming` holds what block-wise processing of samples needs: conversions between stored sample formats and
floating point samples, and a small interface for stateful block processors. It depends on Core only.

```csharp
using AxiomSharp.Streaming;
```

## Sample formats

`SampleConvert` works on spans that the caller owns and never allocates. A $b$-bit integer $v$ stands for
$v / 2^{b-1}$, so integer formats cover $[-1, 1)$. From floating point the value is $\lfloor x \cdot 2^{b-1} + 1/2 \rfloor$,
limited to the range of the format.

| Format | Stored as | To floating point | From floating point |
|---|---|---|---|
| `UInt8` | unsigned byte, offset 128 | $(v-128)/2^7$ | rounded, saturated to 0 … 255 |
| `Int16` | signed 16 bit | $v/2^{15}$ | rounded, saturated |
| `Int24` | 3 bytes | $v/2^{23}$ | rounded, saturated |
| `Int32` | signed 32 bit | $v/2^{31}$, rounded for `float` | rounded, saturated |
| `Float32`, `Float64` | IEEE 754 | unchanged or rounded to nearest | unchanged, not clipped |

Ties are rounded upwards, infinities saturate, and NaN throws an `ArgumentException` for integer targets (float targets
keep it). Stored bytes are little-endian; `Decode` can also read big-endian ones. `DecodeIntegers` and `EncodeIntegers`
give the stored integers themselves.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StreamingExamples.cs#SampleFormats)]

## Dither

No dither is added unless a `Dither` is passed to `ToUInt8`, `ToInt16`, `ToInt24`, `ToInt32` or `Encode`. It adds noise
of the given `DitherKind` (in least significant bits, rectangular on $[-1/2, 1/2)$, triangular as the sum of two) before
rounding and saturating. The seed fixes the noise on every runtime, and the noise continues across calls, so the block
size does not change the result. One instance serves one channel; `Reset` starts the noise again.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StreamingExamples.cs#Dither)]

## Block processors

An `IBlockProcessor<T>` keeps state between blocks. `OutputCount` says how many samples a block produces, `Process`
writes them, `Flush` writes the tail and `Reset` starts again. `Run` applies a processor to a whole signal.

A running [compiled recursion](../articles/compiled-functions.md#recursions) with one input and one output is a block
processor through `AsBlockProcessor()`:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StreamingExamples.cs#RecursionProcessor)]

## Pipelines

`BlockPipeline<T>` takes stored sample bytes through a block processor: decoded from an input format, processed in `T`,
encoded in an output format (with a `Dither` if wanted). Where the bytes are cut into reads, segments or blocks, also
within a sample, does not change the output.

| Layer | Call | Ownership and end |
|---|---|---|
| Spans | `Write(bytes, IBufferWriter<byte>)`, then `Complete` | the caller's buffers; `Reset` starts a new stream |
| Streams | `RunAsync(Stream, Stream)` | the output is flushed; neither stream is closed |
| Pipes | `RunAsync(PipeReader, PipeWriter)` | flushes after every read (back pressure); completes both pipes, with the exception on failure |
| Channels | `RunAsync(ChannelReader<PooledBlock>, ChannelWriter<PooledBlock>)` | disposes what it reads; written blocks belong to the reader; completes the writer |
| Async sequences | `RunAsync(IAsyncEnumerable<PooledBlock>)` | disposes the input blocks; yielded blocks belong to the caller |

Every `RunAsync` resets the processor first and flushes it once at the end. An input that ends within a sample throws
`InvalidDataException` and nothing is flushed. `PooledBlock` is a pooled byte array with its length; the first `Dispose`
returns it. `Write` allocates nothing once its buffers have reached their size, and streams or pipes that complete
synchronously cost nothing per block; a channel or an async sequence allocates one small `PooledBlock` object per output
block, and waiting asynchronously allocates what the runtime needs for it.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StreamingExamples.cs#Pipeline)]

## Limitations and known issues

- No noise shaping in the conversions; dithered conversions are not vectorised.
- A recursion adapter has one input and one output and holds nothing back.
- A pipeline processes one channel; interleaved channels have to be separated first. A WAV header is not read or skipped.
- If a channel stage fails it disposes the input blocks that are waiting, but it cannot stop their producer, and output
  blocks not yet read stay with the consumer of the destination.
- The integer kernels (24-bit packing, byte offset) are proved; rounding and saturation happen in floating point and are
  covered by tests only.
