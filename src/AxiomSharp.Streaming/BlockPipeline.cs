using System.Buffers;
using System.IO.Pipelines;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace AxiomSharp.Streaming;

/// <summary>
/// Stored sample bytes through a block processor: decoded from the input format, processed in <typeparamref name="T"/> and
/// encoded in the output format. Where the input is cut into pieces (reads, segments, blocks, also within a sample) does
/// not change the output. The samples are one channel. An instance runs one stream at a time and is not thread-safe.
/// </summary>
/// <typeparam name="T">The floating-point type the processor computes in.</typeparam>
/// <remarks>
/// Every <c>RunAsync</c> starts from <see cref="Reset"/> and flushes the processor once, after the input has ended. An input
/// that ends within a sample throws <see cref="InvalidDataException"/> instead. Exceptions of the source, the processor,
/// the conversion and the destination come out of the returned task.
/// </remarks>
public sealed class BlockPipeline<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly IBlockProcessor<T> _processor;
    private readonly SampleFormat _inputFormat;
    private readonly SampleFormat _outputFormat;
    private readonly Dither? _dither;
    private readonly ArrayPool<byte> _pool;
    private readonly int _inputSize;
    private readonly int _outputSize;
    private readonly T[] _input;
    private readonly byte[] _carry = new byte[8];
    private readonly ArrayBufferWriter<byte> _buffer = new();
    private T[] _output = [];
    private int _carried;
    private int _running;

    /// <summary>A pipeline around <paramref name="processor"/>.</summary>
    /// <param name="processor">The processor; the pipeline resets and flushes it.</param>
    /// <param name="inputFormat">How the input is stored (little-endian).</param>
    /// <param name="outputFormat">How the output is stored (little-endian).</param>
    /// <param name="blockSize">The largest number of samples given to the processor at once.</param>
    /// <param name="dither">Dither for an integer output format.</param>
    /// <param name="pool">The pool of the read buffer and of the output blocks, by default the shared pool.</param>
    public BlockPipeline(IBlockProcessor<T> processor, SampleFormat inputFormat, SampleFormat outputFormat,
        int blockSize = 4096, Dither? dither = null, ArrayPool<byte>? pool = null)
    {
        ArgumentNullException.ThrowIfNull(processor);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blockSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(blockSize, 1 << 24);
        _processor = processor;
        _inputSize = SampleConvert.BytesPerSample(inputFormat);
        _outputSize = SampleConvert.BytesPerSample(outputFormat);
        _inputFormat = inputFormat;
        _outputFormat = outputFormat;
        _input = new T[blockSize];
        _dither = dither;
        _pool = pool ?? ArrayPool<byte>.Shared;
    }

    /// <summary>Starts a new stream: resets the processor and the dither and forgets a partial sample.</summary>
    public void Reset()
    {
        _processor.Reset();
        _dither?.Reset();
        _carried = 0;
    }

    /// <summary>
    /// The span core: consumes all of <paramref name="source"/> and writes what is complete to
    /// <paramref name="destination"/>. A partial sample is kept for the next call. Allocates nothing once the buffers have
    /// reached their size.
    /// </summary>
    public void Write(ReadOnlySpan<byte> source, IBufferWriter<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        while (!source.IsEmpty)
        {
            if (_carried != 0 || source.Length < _inputSize)
            {
                int take = Math.Min(_inputSize - _carried, source.Length);
                source[..take].CopyTo(_carry.AsSpan(_carried));
                source = source[take..];
                _carried += take;
                if (_carried == _inputSize)
                {
                    _carried = 0;
                    Block(_carry.AsSpan(0, _inputSize), destination);
                }
            }
            else
            {
                int bytes = Math.Min(source.Length / _inputSize, _input.Length) * _inputSize;
                Block(source[..bytes], destination);
                source = source[bytes..];
            }
        }
    }

    /// <summary>Ends the stream: writes what the processor still holds back.</summary>
    /// <exception cref="InvalidDataException">The input ended within a sample.</exception>
    public void Complete(IBufferWriter<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (_carried != 0)
        {
            throw new InvalidDataException($"The input ends within a sample: {_carried} of {_inputSize} bytes are left.");
        }

        var output = Output(_processor.FlushCount);
        Emit(_processor.Flush(output), destination);
    }

    /// <summary>
    /// Reads <paramref name="source"/> to its end and writes to <paramref name="destination"/>, which is flushed at the end.
    /// Neither stream is closed.
    /// </summary>
    public async Task RunAsync(Stream source, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        Begin();
        int size = _input.Length * _inputSize;
        var read = _pool.Rent(size);
        try
        {
            int count;
            while ((count = await source.ReadAsync(read.AsMemory(0, size), cancellationToken).ConfigureAwait(false)) > 0)
            {
                Write(read.AsSpan(0, count), _buffer);
                if (_buffer.WrittenCount > 0)
                {
                    await destination.WriteAsync(_buffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
                    _buffer.ResetWrittenCount();
                }
            }

            Complete(_buffer);
            if (_buffer.WrittenCount > 0)
            {
                await destination.WriteAsync(_buffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
                _buffer.ResetWrittenCount();
            }
            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _pool.Return(read);
            End();
        }
    }

    /// <summary>
    /// A stage between two pipes. It flushes after every read, so a slow consumer holds back the producer. The stage
    /// completes both <paramref name="source"/> and <paramref name="destination"/>, with the exception if it fails; it stops
    /// without flushing the processor if the consumer of the destination has completed.
    /// </summary>
    public async Task RunAsync(PipeReader source, PipeWriter destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        Begin();
        Exception? error = null;
        try
        {
            while (true)
            {
                var result = await source.ReadAsync(cancellationToken).ConfigureAwait(false);
                if (result.IsCanceled)
                {
                    throw new OperationCanceledException("The pending read was canceled.");
                }

                foreach (var segment in result.Buffer)
                {
                    Write(segment.Span, destination);
                }

                source.AdvanceTo(result.Buffer.End);
                if (result.IsCompleted)
                {
                    break;
                }

                var flushed = await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
                if (flushed.IsCanceled)
                {
                    throw new OperationCanceledException("The pending flush was canceled.");
                }

                if (flushed.IsCompleted)
                {
                    return;
                }
            }

            Complete(destination);
            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            error = e;
            throw;
        }
        finally
        {
            await source.CompleteAsync(error).ConfigureAwait(false);
            await destination.CompleteAsync(error).ConfigureAwait(false);
            End();
        }
    }

    /// <summary>
    /// A stage between two channels of blocks. It disposes every block it reads; a block it has written belongs to the
    /// reader of <paramref name="destination"/>. It completes the destination when the source is complete, or with the
    /// exception if it fails; then it also disposes the blocks that are waiting in the source.
    /// </summary>
    public async Task RunAsync(ChannelReader<PooledBlock> source, ChannelWriter<PooledBlock> destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        Begin();
        try
        {
            while (await source.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                while (source.TryRead(out var block))
                {
                    PooledBlock? result;
                    using (block)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result = Transform(block);
                    }

                    await SendAsync(destination, result, cancellationToken).ConfigureAwait(false);
                }
            }

            Complete(_buffer);
            await SendAsync(destination, Take(), cancellationToken).ConfigureAwait(false);
            destination.TryComplete();
        }
        catch (Exception e)
        {
            destination.TryComplete(e);
            while (source.TryRead(out var block))
            {
                block.Dispose();
            }

            throw;
        }
        finally
        {
            End();
        }
    }

    /// <summary>
    /// The output blocks for the input blocks of <paramref name="source"/>, one at a time as they are asked for. Every input
    /// block is disposed here; every returned block belongs to the caller.
    /// </summary>
    public async IAsyncEnumerable<PooledBlock> RunAsync(IAsyncEnumerable<PooledBlock> source,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        Begin();
        try
        {
            await foreach (var block in source.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                PooledBlock? result;
                using (block)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    result = Transform(block);
                }

                if (result is not null)
                {
                    yield return result;
                }
            }

            Complete(_buffer);
            if (Take() is { } tail)
            {
                yield return tail;
            }
        }
        finally
        {
            End();
        }
    }

    private void Begin()
    {
        if (Interlocked.Exchange(ref _running, 1) != 0)
        {
            throw new InvalidOperationException("The pipeline is already running a stream.");
        }

        _buffer.ResetWrittenCount();
        Reset();
    }

    private void End() => Volatile.Write(ref _running, 0);

    private void Block(ReadOnlySpan<byte> source, IBufferWriter<byte> destination)
    {
        int count = source.Length / _inputSize;
        var input = _input.AsSpan(0, count);
        SampleConvert.Decode(source, _inputFormat, input);
        var output = Output(_processor.OutputCount(count));
        Emit(_processor.Process(input, output), destination);
    }

    private Span<T> Output(int count)
    {
        if (_output.Length < count)
        {
            _output = new T[Math.Max(count, _input.Length)];
        }

        return _output.AsSpan(0, count);
    }

    private void Emit(int count, IBufferWriter<byte> destination)
    {
        if (count == 0)
        {
            return;
        }

        int bytes = checked(count * _outputSize);
        SampleConvert.Encode<T>(_output.AsSpan(0, count), _outputFormat, destination.GetSpan(bytes)[..bytes], _dither);
        destination.Advance(bytes);
    }

    private PooledBlock? Transform(PooledBlock block)
    {
        Write(block.Memory.Span, _buffer);
        return Take();
    }

    // the collected output as a block of its own
    private PooledBlock? Take()
    {
        if (_buffer.WrittenCount == 0)
        {
            return null;
        }

        var block = PooledBlock.Rent(_buffer.WrittenCount, _pool);
        _buffer.WrittenSpan.CopyTo(block.Memory.Span);
        _buffer.ResetWrittenCount();
        return block;
    }

    private static async ValueTask SendAsync(ChannelWriter<PooledBlock> destination, PooledBlock? block,
        CancellationToken cancellationToken)
    {
        if (block is null)
        {
            return;
        }

        try
        {
            await destination.WriteAsync(block, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            block.Dispose();
            throw;
        }
    }
}
