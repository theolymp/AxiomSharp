using System.Buffers;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using AxiomSharp.SignalProcessing;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Streaming.Tests;

public class BlockPipelineTests
{
    // y[n] = x[n-1] + x[n] / 2, held back by one sample so that the flush carries a value
    private sealed class Smoother : IBlockProcessor<float>
    {
        private float _previous;
        private bool _has;

        public int Resets { get; private set; }

        public int Flushes { get; private set; }

        public float FailAt { get; init; } = float.NaN;

        public int OutputCount(int inputSamples) => _has ? inputSamples : Math.Max(inputSamples - 1, 0);

        public int Process(ReadOnlySpan<float> input, Span<float> output)
        {
            int n = 0;
            foreach (var x in input)
            {
                if (x == FailAt)
                {
                    throw new ArithmeticException("processor");
                }

                if (_has)
                {
                    output[n++] = (_previous / 2) + (x / 4);
                }

                (_previous, _has) = (x, true);
            }

            return n;
        }

        public int FlushCount => _has ? 1 : 0;

        public int Flush(Span<float> output)
        {
            Flushes++;
            int n = FlushCount;
            if (n != 0)
            {
                output[0] = _previous / 2;
            }

            (_previous, _has) = (0, false);
            return n;
        }

        public void Reset()
        {
            Resets++;
            (_previous, _has) = (0, false);
        }
    }

    private sealed class CountingPool : ArrayPool<byte>
    {
        private readonly HashSet<byte[]> _out = [];

        public int Open => _out.Count;

        public override byte[] Rent(int minimumLength)
        {
            var array = new byte[minimumLength + 3];
            lock (_out)
            {
                _out.Add(array);
            }

            return array;
        }

        public override void Return(byte[] array, bool clearArray = false)
        {
            lock (_out)
            {
                Assert.True(_out.Remove(array), "returned twice");
            }
        }
    }

    // a stream that hands out pieces of changing size, so that samples are cut
    private sealed class Choppy(byte[] data) : MemoryStream(data)
    {
        private int _next;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => base.ReadAsync(buffer[..Math.Min(buffer.Length, 1 + (_next++ % 7))], cancellationToken);
    }

    private static byte[] Input(int samples)
    {
        var x = Enumerable.Range(0, samples).Select(i => (float)Math.Sin(0.1 * i)).ToArray();
        var bytes = new byte[3 * samples];
        SampleConvert.ToInt24<float>(x, bytes);
        return bytes;
    }

    // the reference: everything decoded, processed and encoded in one piece
    private static byte[] Expected(byte[] input, Dither? dither = null)
    {
        var x = new float[input.Length / 3];
        SampleConvert.FromInt24<float>(input, x);
        var y = new Smoother().Run<float>(x);
        var bytes = new byte[2 * y.Length];
        SampleConvert.Encode<float>(y, SampleFormat.Int16, bytes, dither);
        return bytes;
    }

    private static BlockPipeline<float> Pipeline(Smoother? processor = null, int blockSize = 16, CountingPool? pool = null,
        Dither? dither = null)
        => new(processor ?? new Smoother(), SampleFormat.Int24, SampleFormat.Int16, blockSize, dither, pool);

    private static async IAsyncEnumerable<PooledBlock> Blocks(byte[] data, int size, CountingPool pool,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        for (int i = 0; i < data.Length; i += size)
        {
            await Task.Yield();
            var block = PooledBlock.Rent(Math.Min(size, data.Length - i), pool);
            data.AsSpan(i, block.Length).CopyTo(block.Memory.Span);
            yield return block;
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(7, 16)]
    [InlineData(3000, 4096)]
    public async Task CutsAndBlockSizesDoNotChangeTheResult(int piece, int blockSize)
    {
        var input = Input(500);
        var expected = Expected(input, new Dither(DitherKind.Triangular, 5));
        var pipeline = Pipeline(blockSize: blockSize, dither: new Dither(DitherKind.Triangular, 5));

        var writer = new ArrayBufferWriter<byte>();
        for (int i = 0; i < input.Length; i += piece)
        {
            pipeline.Write(input.AsSpan(i, Math.Min(piece, input.Length - i)), writer);
        }

        pipeline.Complete(writer);
        Assert.Equal(expected, writer.WrittenSpan.ToArray());

        var output = new MemoryStream();
        await pipeline.RunAsync(new Choppy(input), output);
        Assert.Equal(expected, output.ToArray());
    }

    [Fact]
    public async Task PipesWithSegmentsThatCutSamples()
    {
        var input = Input(2000);
        var source = new Pipe(new PipeOptions(minimumSegmentSize: 16, pauseWriterThreshold: 64, resumeWriterThreshold: 32));
        var target = new Pipe(new PipeOptions(pauseWriterThreshold: 64, resumeWriterThreshold: 32));
        var producer = Task.Run(async () =>
        {
            for (int i = 0; i < input.Length; i += 41)
            {
                await source.Writer.WriteAsync(input.AsMemory(i, Math.Min(41, input.Length - i)));
            }

            await source.Writer.CompleteAsync();
        });
        var stage = Pipeline().RunAsync(source.Reader, target.Writer);
        var output = new MemoryStream();
        await target.Reader.CopyToAsync(output);
        await stage;
        await producer;
        Assert.Equal(Expected(input), output.ToArray());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(1000)]
    public async Task ChannelsAndEnumerablesReturnEveryBlockOnce(int size)
    {
        var input = Input(300);
        var pool = new CountingPool();
        var pipeline = Pipeline(pool: pool);
        var source = Channel.CreateBounded<PooledBlock>(2);
        var target = Channel.CreateBounded<PooledBlock>(2);
        var producer = Task.Run(async () =>
        {
            await foreach (var block in Blocks(input, size, pool))
            {
                await source.Writer.WriteAsync(block);
            }

            source.Writer.Complete();
        });
        var stage = pipeline.RunAsync(source.Reader, target.Writer);
        var output = new MemoryStream();
        await foreach (var block in target.Reader.ReadAllAsync())
        {
            using (block)
            {
                output.Write(block.Memory.Span);
            }
        }

        await stage;
        await producer;
        Assert.Equal(Expected(input), output.ToArray());
        Assert.Equal(0, pool.Open);

        output = new MemoryStream();
        await foreach (var block in pipeline.RunAsync(Blocks(input, size, pool)))
        {
            using (block)
            {
                output.Write(block.Memory.Span);
            }
        }

        Assert.Equal(Expected(input), output.ToArray());
        Assert.Equal(0, pool.Open);
    }

    [Fact]
    public async Task APartialSampleAtTheEndIsAnErrorAndNothingIsFlushed()
    {
        var input = Input(10)[..29];
        var processor = new Smoother();
        var pool = new CountingPool();
        var pipeline = Pipeline(processor, pool: pool);
        await Assert.ThrowsAsync<InvalidDataException>(() => pipeline.RunAsync(new MemoryStream(input), new MemoryStream()));

        var source = new Pipe();
        var target = new Pipe();
        await source.Writer.WriteAsync(input);
        await source.Writer.CompleteAsync();
        await Assert.ThrowsAsync<InvalidDataException>(() => pipeline.RunAsync(source.Reader, target.Writer));
        await Assert.ThrowsAsync<InvalidDataException>(() => target.Reader.CopyToAsync(new MemoryStream()));

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
        {
            await foreach (var block in pipeline.RunAsync(Blocks(input, 8, pool)))
            {
                block.Dispose();
            }
        });
        Assert.Equal(0, processor.Flushes);
        Assert.Equal(0, pool.Open);
    }

    [Fact]
    public async Task ErrorsOfSourceProcessorAndConsumerArriveAtBothEnds()
    {
        var pool = new CountingPool();

        // the source fails
        var source = Channel.CreateUnbounded<PooledBlock>();
        var target = Channel.CreateUnbounded<PooledBlock>();
        source.Writer.Complete(new IOException("source"));
        await Assert.ThrowsAsync<IOException>(() => Pipeline(pool: pool).RunAsync(source.Reader, target.Writer));
        await Assert.ThrowsAsync<IOException>(() => target.Reader.Completion);

        // the processor fails: queued blocks go back to the pool
        var failing = Pipeline(new Smoother { FailAt = 0 }, pool: pool);
        source = Channel.CreateUnbounded<PooledBlock>();
        target = Channel.CreateUnbounded<PooledBlock>();
        await foreach (var block in Blocks(Input(50), 30, pool))
        {
            source.Writer.TryWrite(block);
        }

        await Assert.ThrowsAsync<ArithmeticException>(() => failing.RunAsync(source.Reader, target.Writer));
        await Assert.ThrowsAsync<ArithmeticException>(() => target.Reader.Completion);
        Assert.Equal(0, pool.Open);

        var pipe = new Pipe();
        var result = new Pipe();
        await pipe.Writer.WriteAsync(Input(50));
        await Assert.ThrowsAsync<ArithmeticException>(() => failing.RunAsync(pipe.Reader, result.Writer));
        await Assert.ThrowsAsync<ArithmeticException>(async () => await result.Reader.ReadAsync());

        // the consumer is gone
        source = Channel.CreateUnbounded<PooledBlock>();
        target = Channel.CreateUnbounded<PooledBlock>();
        target.Writer.Complete();
        await foreach (var block in Blocks(Input(50), 30, pool))
        {
            source.Writer.TryWrite(block);
        }

        await Assert.ThrowsAsync<ChannelClosedException>(() => Pipeline(pool: pool).RunAsync(source.Reader, target.Writer));
        Assert.Equal(0, pool.Open);

        var processor = new Smoother();
        pipe = new Pipe();
        result = new Pipe();
        await result.Reader.CompleteAsync();
        await pipe.Writer.WriteAsync(Input(50));
        await Pipeline(processor).RunAsync(pipe.Reader, result.Writer);
        Assert.Equal(0, processor.Flushes);
    }

    [Fact]
    public async Task CancellationStopsEveryLayer()
    {
        var pool = new CountingPool();
        var pipeline = Pipeline(pool: pool);
        using var cancel = new CancellationTokenSource();

        var pipe = new Pipe();
        var result = new Pipe();
        var waiting = pipeline.RunAsync(pipe.Reader, result.Writer, cancel.Token);
        var source = Channel.CreateUnbounded<PooledBlock>();
        var target = Channel.CreateUnbounded<PooledBlock>();
        var second = Pipeline(pool: pool).RunAsync(source.Reader, target.Writer, cancel.Token);
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => target.Reader.Completion);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pipeline.RunAsync(new MemoryStream(Input(5)), new MemoryStream(), cancel.Token));

        using var later = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var block in pipeline.RunAsync(Blocks(Input(100), 30, pool), later.Token))
            {
                block.Dispose();
                await later.CancelAsync();
            }
        });
        Assert.Equal(0, pool.Open);
    }

    [Fact]
    public async Task ASecondRunAtTheSameTimeIsRejected()
    {
        var pipeline = Pipeline();
        var pipe = new Pipe();
        var first = pipeline.RunAsync(pipe.Reader, new Pipe().Writer);
        await Assert.ThrowsAsync<InvalidOperationException>(() => pipeline.RunAsync(new MemoryStream(), new MemoryStream()));
        await pipe.Writer.CompleteAsync();
        await first;
    }

    [Fact]
    public void ADisposedBlockReturnsOnce()
    {
        var pool = new CountingPool();
        var block = PooledBlock.Rent(5, pool);
        Assert.Equal(5, block.Memory.Length);
        block.Dispose();
        block.Dispose();
        Assert.Equal(0, pool.Open);
        Assert.Throws<ObjectDisposedException>(() => block.Memory);
    }

    [Fact]
    public async Task NothingIsAllocatedPerBlockInTheSteadyState()
    {
        var input = Input(64);
        var pipeline = Pipeline(dither: new Dither(DitherKind.Triangular, 1));
        var writer = new ArrayBufferWriter<byte>(4096);
        pipeline.Write(input, writer);
        writer.ResetWrittenCount();
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                pipeline.Write(input, writer);
                writer.ResetWrittenCount();
            }
        }));

        // streams that complete synchronously: a run costs the same for 10 and for 1000 blocks
        var output = new MemoryStream(new byte[100_000]);
        async Task<long> Cost(int blocks)
        {
            var source = new MemoryStream(Input(16 * blocks));
            var run = Task.CompletedTask;
            long bytes = Allocated.Bytes(() =>
            {
                source.Position = output.Position = 0;
                run = pipeline.RunAsync(source, output);
            });
            await run;
            return bytes;
        }

        await Cost(10);
        Assert.Equal(await Cost(10), await Cost(1000));
    }
}
