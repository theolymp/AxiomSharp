using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Realtime;

/// <summary>
/// A source and sink of planar blocks with its own pace, as a <see cref="RealtimeRunner{T}"/> uses it. The package contains
/// only <see cref="SimulatedRealtimeDevice{T}"/>; hardware needs an adapter of your own.
/// </summary>
/// <typeparam name="T">The sample type.</typeparam>
/// <remarks>
/// <see cref="Start"/> is called before the first <see cref="Read"/>. <see cref="Read"/> and <see cref="Write"/> are called
/// alternately on the processing thread; they should not allocate. <see cref="Stop"/> is called from another thread.
/// </remarks>
public interface IRealtimeDevice<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>The number of input and of output channels.</summary>
    int ChannelCount { get; }

    /// <summary>Frames per second.</summary>
    Rational SampleRate { get; }

    /// <summary>The largest number of frames of a block.</summary>
    int BlockSize { get; }

    /// <summary>Starts the device.</summary>
    void Start();

    /// <summary>
    /// Waits for the next block and writes it to the start of <paramref name="input"/>, which has room for
    /// <see cref="ChannelCount"/> times <see cref="BlockSize"/> samples: with $N$ frames, channel $k$ is the $N$ samples from
    /// index $kN$ on.
    /// </summary>
    /// <param name="input">The room for the block.</param>
    /// <param name="due">
    /// The timestamp (<see cref="TimeProvider.GetTimestamp"/> of the clock of the driver) at which the block was ready, for
    /// the wake-up lateness; null if the device does not know it.
    /// </param>
    /// <returns>The number $N$ of frames, or 0 if there are no more blocks.</returns>
    int Read(Span<T> input, out long? due);

    /// <summary>The processed block, as many frames as the last <see cref="Read"/> returned.</summary>
    void Write(ReadOnlySpan<T> output);

    /// <summary>Ends the stream; a <see cref="Read"/> that is waiting returns 0, and so do later ones.</summary>
    void Stop();
}
