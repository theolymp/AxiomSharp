using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The bands of a wavelet packet transform in natural order: after one level (approximation, detail), after two (aa, ad, da, dd), and so
/// on. All bands have the same length. The order is that of the filter tree, not of increasing frequency.
/// </summary>
public sealed record WaveletPacket(IReadOnlyList<Sequence> Bands);

/// <summary>
/// Wavelet packet transforms with periodic boundaries: unlike a multi-level decomposition, every level splits the detail bands as well as
/// the approximations, giving $2^{\text{levels}}$ bands of length $N/2^{\text{levels}}$. The <see cref="BiorthogonalFamily"/> transforms
/// are exact over the rationals, the <see cref="WaveletFamily"/> transforms accurate to the requested digits.
/// </summary>
public static class WaveletPackets
{
    /// <summary>The exact packet transform over <paramref name="levels"/> levels.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20.</exception>
    /// <exception cref="ArgumentException">The length is not a positive multiple of $2^{\text{levels}}$ up to $2^{20}$.</exception>
    /// <example><code>WaveletPackets.Decompose(x, BiorthogonalFamily.Cdf53, 2).Bands   // aa, ad, da, dd</code></example>
    public static WaveletPacket Decompose(Sequence x, BiorthogonalFamily family, int levels)
    {
        Check(x, levels);
        return Split(x, levels, band => BiorthogonalWavelets.Forward(band, family));
    }

    /// <summary>The exact inverse of <see cref="Decompose(Sequence, BiorthogonalFamily, int)"/>.</summary>
    /// <exception cref="ArgumentException">The number of bands is not a power of two of at least 2, or the bands differ in length.</exception>
    public static Sequence Reconstruct(WaveletPacket packet, BiorthogonalFamily family)
    {
        Check(packet);
        return Merge(packet, (a, d) => BiorthogonalWavelets.Inverse(a, d, family));
    }

    /// <summary>The packet transform of an orthogonal family, each output accurate to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20, or digits out of range.</exception>
    /// <exception cref="ArgumentException">The length is not a positive multiple of $2^{\text{levels}}$ up to $2^{20}$.</exception>
    public static WaveletPacket Decompose(Sequence x, WaveletFamily family, int levels, int digits = RationalMath.DefaultDigits)
    {
        Check(x, levels);
        int work = Wavelets.Work(digits, x, levels);
        return Split(x, levels, band => Wavelets.Analyze(band, family, work));
    }

    /// <summary>The inverse of <see cref="Decompose(Sequence, WaveletFamily, int, int)"/> to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentException">The number of bands is not a power of two of at least 2, or the bands differ in length.</exception>
    public static Sequence Reconstruct(WaveletPacket packet, WaveletFamily family, int digits = RationalMath.DefaultDigits)
    {
        Check(packet);
        int levels = int.Log2(packet.Bands.Count);
        int work = packet.Bands.Max(band => Wavelets.Work(digits, band, levels));
        return Merge(packet, (a, d) => Wavelets.Synthesize(a, d, family, work));
    }

    private static void Check(Sequence x, int levels)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (levels < 1 || levels > Wavelets.MaxLevels)
        {
            throw new ArgumentOutOfRangeException(nameof(levels), levels, $"The number of levels must be between 1 and {Wavelets.MaxLevels}.");
        }

        if (x.Length == 0 || x.Length > Wavelets.MaxLength || x.Length % (1 << levels) != 0)
        {
            throw new ArgumentException($"The length must be a positive multiple of {1 << levels} up to 2^20.", nameof(x));
        }
    }

    private static void Check(WaveletPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        var bands = packet.Bands;
        if (bands.Count < 2 || !int.IsPow2(bands.Count) || bands[0].Length == 0 || bands.Any(b => b.Length != bands[0].Length)
            || (long)bands.Count * bands[0].Length > Wavelets.MaxLength)
        {
            throw new ArgumentException("A packet has a power of two (at least 2) of equally long, nonempty bands, up to 2^20 values.", nameof(packet));
        }
    }

    private static WaveletPacket Split(Sequence x, int levels, Func<Sequence, (Sequence, Sequence)> forward)
    {
        List<Sequence> bands = [x];
        for (int level = 0; level < levels; level++)
        {
            var next = new List<Sequence>(2 * bands.Count);
            foreach (var band in bands)
            {
                var (a, d) = forward(band);
                next.Add(a);
                next.Add(d);
            }

            bands = next;
        }

        return new WaveletPacket(bands);
    }

    private static Sequence Merge(WaveletPacket packet, Func<Sequence, Sequence, Sequence> inverse)
    {
        var bands = packet.Bands;
        while (bands.Count > 1)
        {
            var next = new Sequence[bands.Count / 2];
            for (int i = 0; i < next.Length; i++)
            {
                next[i] = inverse(bands[2 * i], bands[2 * i + 1]);
            }

            bands = next;
        }

        return bands[0];
    }
}
