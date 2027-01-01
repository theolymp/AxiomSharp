using System.Text;

namespace AxiomSharp.Biology;

/// <summary>The four bases of DNA.</summary>
public enum DnaBase
{
    /// <summary>Adenine.</summary>
    A,

    /// <summary>Cytosine.</summary>
    C,

    /// <summary>Guanine.</summary>
    G,

    /// <summary>Thymine.</summary>
    T,
}

/// <summary>The four bases of RNA.</summary>
public enum RnaBase
{
    /// <summary>Adenine.</summary>
    A,

    /// <summary>Cytosine.</summary>
    C,

    /// <summary>Guanine.</summary>
    G,

    /// <summary>Uracil.</summary>
    U,
}

/// <summary>The twenty amino acids of the standard genetic code by their one-letter codes, and the stop signal.</summary>
public enum AminoAcid
{
    /// <summary>Alanine.</summary>
    A,

    /// <summary>Cysteine.</summary>
    C,

    /// <summary>Aspartic acid.</summary>
    D,

    /// <summary>Glutamic acid.</summary>
    E,

    /// <summary>Phenylalanine.</summary>
    F,

    /// <summary>Glycine.</summary>
    G,

    /// <summary>Histidine.</summary>
    H,

    /// <summary>Isoleucine.</summary>
    I,

    /// <summary>Lysine.</summary>
    K,

    /// <summary>Leucine.</summary>
    L,

    /// <summary>Methionine.</summary>
    M,

    /// <summary>Asparagine.</summary>
    N,

    /// <summary>Proline.</summary>
    P,

    /// <summary>Glutamine.</summary>
    Q,

    /// <summary>Arginine.</summary>
    R,

    /// <summary>Serine.</summary>
    S,

    /// <summary>Threonine.</summary>
    T,

    /// <summary>Valine.</summary>
    V,

    /// <summary>Tryptophan.</summary>
    W,

    /// <summary>Tyrosine.</summary>
    Y,

    /// <summary>Stop signal, written <c>*</c>.</summary>
    Stop,
}

/// <summary>Where a translation ends.</summary>
public enum TranslationEnd
{
    /// <summary>Before the first stop codon.</summary>
    FirstStop,

    /// <summary>At the end of the sequence, stop codons appear as <see cref="AminoAcid.Stop"/>.</summary>
    WholeSequence,
}

/// <summary>An immutable sequence of letters of an alphabet; equal if the letters are equal.</summary>
public abstract class BioSequence<TLetter> : IReadOnlyList<TLetter>, IEquatable<BioSequence<TLetter>>
    where TLetter : struct, Enum
{
    private protected BioSequence(ImmutableArray<TLetter> letters) => Letters = letters;

    /// <summary>The letters in reading direction.</summary>
    public ImmutableArray<TLetter> Letters { get; }

    /// <summary>Number of letters.</summary>
    public int Count => Letters.Length;

    /// <summary>The letter at a position, counted from $0$.</summary>
    public TLetter this[int index] => Letters[index];

    /// <inheritdoc/>
    public IEnumerator<TLetter> GetEnumerator() => ((IEnumerable<TLetter>)Letters).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public bool Equals(BioSequence<TLetter>? other) => other is not null && GetType() == other.GetType() && Letters.SequenceEqual(other.Letters);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as BioSequence<TLetter>);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        foreach (var letter in Letters)
        {
            hash.Add(letter);
        }

        return hash.ToHashCode();
    }

    /// <summary>The usual one-letter notation.</summary>
    public override string ToString() => string.Concat(Letters.Select(l => l.ToString() == nameof(AminoAcid.Stop) ? "*" : l.ToString()));

    private protected static ImmutableArray<TLetter> Read(string text, Func<char, TLetter?> letter, string alphabet)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = ImmutableArray.CreateBuilder<TLetter>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            result.Add(letter(char.ToUpperInvariant(text[i]))
                ?? throw new FormatException($"'{text[i]}' at position {i + 1} is not a letter of {alphabet}."));
        }

        return result.ToImmutable();
    }
}

/// <summary>A strand of DNA, written from the 5' to the 3' end.</summary>
public sealed class Dna : BioSequence<DnaBase>
{
    /// <summary>The strand with these bases.</summary>
    public Dna(IEnumerable<DnaBase> bases)
        : base([.. bases])
    {
    }

    /// <summary>Reads the notation with the letters A, C, G, T.</summary>
    /// <exception cref="FormatException">Another letter, with its position.</exception>
    public static Dna Parse(string text) => new(Read(text, c => c switch { 'A' => DnaBase.A, 'C' => DnaBase.C, 'G' => DnaBase.G, 'T' => DnaBase.T, _ => null }, "DNA"));

    /// <summary>Each base replaced by its partner (A and T, C and G), in the same order.</summary>
    public Dna Complement() => new(Letters.Select(b => (DnaBase)(3 - (int)b)));

    /// <summary>The other strand of the double helix, read from its own 5' end.</summary>
    public Dna ReverseComplement() => new(Letters.Reverse().Select(b => (DnaBase)(3 - (int)b)));

    /// <summary>The messenger RNA with the letters of this coding strand, uracil for thymine.</summary>
    public Rna Transcribe() => new(Letters.Select(b => (RnaBase)(int)b));

    /// <summary>The translations of the six reading frames: three of this strand, then three of the other one.</summary>
    public ImmutableArray<Protein> ReadingFrames()
    {
        var forward = Transcribe();
        var backward = ReverseComplement().Transcribe();
        return
        [
            .. Enumerable.Range(0, 3).Select(f => forward.Translate(f, TranslationEnd.WholeSequence)),
            .. Enumerable.Range(0, 3).Select(f => backward.Translate(f, TranslationEnd.WholeSequence)),
        ];
    }
}

/// <summary>A strand of RNA, written from the 5' to the 3' end.</summary>
public sealed class Rna : BioSequence<RnaBase>
{
    /// <summary>The strand with these bases.</summary>
    public Rna(IEnumerable<RnaBase> bases)
        : base([.. bases])
    {
    }

    /// <summary>Reads the notation with the letters A, C, G, U.</summary>
    /// <exception cref="FormatException">Another letter, with its position.</exception>
    public static Rna Parse(string text) => new(Read(text, c => c switch { 'A' => RnaBase.A, 'C' => RnaBase.C, 'G' => RnaBase.G, 'U' => RnaBase.U, _ => null }, "RNA"));

    /// <summary>The coding DNA strand with these letters, thymine for uracil.</summary>
    public Dna ReverseTranscribe() => new(Letters.Select(b => (DnaBase)(int)b));

    /// <summary>
    /// Translation with the standard genetic code, codon by codon from the offset <paramref name="frame"/>; an incomplete last codon
    /// is left out. No start codon is searched.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="frame"/> is not 0, 1 or 2.</exception>
    public Protein Translate(int frame = 0, TranslationEnd end = TranslationEnd.FirstStop)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frame, 2);
        var result = new List<AminoAcid>();
        for (var i = frame; i + 2 < Count; i += 3)
        {
            var acid = GeneticCode.Translate(this[i], this[i + 1], this[i + 2]);
            if (acid == AminoAcid.Stop && end == TranslationEnd.FirstStop)
            {
                break;
            }

            result.Add(acid);
        }

        return new Protein(result);
    }
}

/// <summary>A chain of amino acids from the amino end.</summary>
public sealed class Protein : BioSequence<AminoAcid>
{
    /// <summary>The chain with these amino acids.</summary>
    public Protein(IEnumerable<AminoAcid> acids)
        : base([.. acids])
    {
    }

    /// <summary>Reads the one-letter codes, <c>*</c> for a stop.</summary>
    /// <exception cref="FormatException">Another letter, with its position.</exception>
    public static Protein Parse(string text) => new(Read(text, Letter, "proteins"));

    private static AminoAcid? Letter(char c) => c == '*'
        ? AminoAcid.Stop
        : "ACDEFGHIKLMNPQRSTVWY".IndexOf(c) is var i and >= 0 ? (AminoAcid)i : null;
}

/// <summary>The standard genetic code (translation table 1).</summary>
public static class GeneticCode
{
    // codons in the order U, C, A, G of the first, then the second, then the third base
    private const string Table = "FFLLSSSSYY**CC*WLLLLPPPPHHQQRRRRIIIMTTTTNNKKSSRRVVVVAAAADDEEGGGG";

    /// <summary>The amino acid, or the stop signal, of a codon.</summary>
    public static AminoAcid Translate(RnaBase first, RnaBase second, RnaBase third)
    {
        var letter = Table[(16 * Order(first)) + (4 * Order(second)) + Order(third)];
        return letter == '*' ? AminoAcid.Stop : Protein.Parse(letter.ToString())[0];
    }

    private static int Order(RnaBase b) => b switch
    {
        RnaBase.U => 0,
        RnaBase.C => 1,
        RnaBase.A => 2,
        _ => 3,
    };
}
