namespace AxiomSharp.Audio;

// header reading for the chunked formats, synchronous and asynchronous with one code path:
// with useAsync false every returned task is already complete
internal sealed class ChunkSource(Stream stream, bool useAsync, CancellationToken token)
{
    private readonly byte[] _buffer = new byte[4096];

    public async ValueTask<ReadOnlyMemory<byte>> Read(int count)
    {
        if (await Fill(_buffer.AsMemory(0, count)).ConfigureAwait(false) < count)
        {
            throw new InvalidDataException("The file ends inside its header.");
        }

        return _buffer.AsMemory(0, count);
    }

    public async ValueTask<int> Fill(Memory<byte> destination) => useAsync
        ? await stream.ReadAtLeastAsync(destination, destination.Length, false, token).ConfigureAwait(false)
        : stream.ReadAtLeast(destination.Span, destination.Length, false);

    // chunk bodies of odd length are followed by one byte; saturates instead of overflowing
    private static long Padded(long size) => size < long.MaxValue ? size + (size & 1) : long.MaxValue;

    // skips a chunk body and its padding byte; the padding may be missing at the end of a file
    public async ValueTask Skip(long size)
    {
        long padded = Padded(size);
        if (stream.CanSeek)
        {
            if (size > stream.Length - stream.Position)
            {
                throw new InvalidDataException("A chunk is longer than the file.");
            }

            stream.Position = Math.Min(stream.Position + padded, stream.Length);
            return;
        }

        while (padded > 0)
        {
            int step = (int)Math.Min(padded, _buffer.Length);
            int read = await Fill(_buffer.AsMemory(0, step)).ConfigureAwait(false);
            padded -= read;
            if (read < step)
            {
                if (padded > (size & 1))
                {
                    throw new InvalidDataException("A chunk is longer than the file.");
                }

                return;
            }
        }
    }
}
