using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Streaming;

/// <summary>
/// A reproducible source of dither noise for the conversions of <see cref="SampleConvert"/> into integer formats. The value
/// $d$ is added to the scaled sample before rounding, $\lfloor x \cdot 2^{b-1} + d + 1/2 \rfloor$, and the result saturates.
/// $d$ is in least significant bits: uniform on $[-1/2, 1/2)$ (<see cref="DitherKind.Rectangular"/>) or the sum of two such
/// values (<see cref="DitherKind.Triangular"/>). A seed gives the same noise on every runtime. The noise continues from
/// call to call, so the block size does not change the result. Not thread-safe: use one instance per channel.
/// </summary>
/// <example><code>
/// var dither = new Dither(DitherKind.Triangular, seed: 1);
/// SampleConvert.ToInt16&lt;float&gt;(block, pcm, dither);
/// </code></example>
public sealed class Dither
{
    private readonly ulong _seed;
    private ulong _state;

    /// <summary>A source of dither of the given kind.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
    public Dither(DitherKind kind, ulong seed)
    {
        if (kind is < DitherKind.None or > DitherKind.Triangular)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown dither.");
        }

        Kind = kind;
        _seed = _state = seed;
    }

    /// <summary>The distribution of the noise.</summary>
    public DitherKind Kind { get; }

    /// <summary>Starts the noise again from the seed.</summary>
    public void Reset() => _state = _seed;

    internal double Next() => Kind switch
    {
        DitherKind.Rectangular => Uniform(),
        DitherKind.Triangular => Uniform() + Uniform(),
        _ => 0,
    };

    // SplitMix64, the upper 53 bits mapped to [-1/2, 1/2)
    private double Uniform()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return ((z >> 11) * (1.0 / (1UL << 53))) - 0.5;
    }
}
