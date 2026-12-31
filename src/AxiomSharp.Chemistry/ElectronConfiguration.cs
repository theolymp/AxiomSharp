namespace AxiomSharp.Chemistry;

/// <summary>A subshell $n\ell^k$ with its number of electrons.</summary>
public readonly record struct Subshell(int Shell, int Azimuthal, int Electrons)
{
    /// <summary>s, p, d or f.</summary>
    public char Letter => "spdf"[Azimuthal];

    /// <inheritdoc/>
    public override string ToString() => $"{Shell}{Letter}{Electrons}";
}

/// <summary>
/// The ground state configuration of a neutral atom: subshells filled in the order of $(n+\ell, n)$ (Madelung), with the
/// established exceptions of the d and f block. Configurations of the heaviest elements are predictions, not measurements.
/// </summary>
public sealed record ElectronConfiguration
{
    private static readonly int[] NobleGases = [2, 10, 18, 36, 54, 86];

    // moves of electrons from the rule to the observed (or predicted) ground state: (Z, from, to, count)
    private static readonly (int Z, string From, string To, int Count)[] Exceptions =
    [
        (24, "4s", "3d", 1), (29, "4s", "3d", 1), (41, "5s", "4d", 1), (42, "5s", "4d", 1), (44, "5s", "4d", 1),
        (45, "5s", "4d", 1), (46, "5s", "4d", 2), (47, "5s", "4d", 1), (57, "4f", "5d", 1), (58, "4f", "5d", 1),
        (64, "4f", "5d", 1), (78, "6s", "5d", 1), (79, "6s", "5d", 1), (89, "5f", "6d", 1), (90, "5f", "6d", 2),
        (91, "5f", "6d", 1), (92, "5f", "6d", 1), (93, "5f", "6d", 1), (96, "5f", "6d", 1), (103, "6d", "7p", 1),
    ];

    private ElectronConfiguration(ImmutableArray<Subshell> subshells, bool exception, int atomicNumber) =>
        (Subshells, IsException, AtomicNumber) = (subshells, exception, atomicNumber);

    /// <summary>Occupied subshells ordered by shell, then $\ell$.</summary>
    public ImmutableArray<Subshell> Subshells { get; }

    /// <summary>Whether the configuration differs from the plain filling rule.</summary>
    public bool IsException { get; }

    private int AtomicNumber { get; }

    /// <summary>Electrons per shell $n = 1, 2, \dots$</summary>
    public ImmutableArray<int> Shells =>
        [.. Enumerable.Range(1, Subshells.Max(s => s.Shell)).Select(n => Subshells.Where(s => s.Shell == n).Sum(s => s.Electrons))];

    internal static ElectronConfiguration Of(int z)
    {
        var filled = new Dictionary<string, int>();
        var order = from sum in Enumerable.Range(1, 8)
                    from n in Enumerable.Range(1, 7)
                    let l = sum - n
                    where l >= 0 && l < n && l <= 3
                    select (n, l);
        var left = z;
        foreach (var (n, l) in order)
        {
            if (left == 0)
            {
                break;
            }

            var k = Math.Min(left, 4 * l + 2);
            filled[$"{n}{"spdf"[l]}"] = k;
            left -= k;
        }

        var exception = false;
        foreach (var move in Exceptions.Where(e => e.Z == z))
        {
            filled[move.From] = filled.GetValueOrDefault(move.From) - move.Count;
            filled[move.To] = filled.GetValueOrDefault(move.To) + move.Count;
            exception = true;
        }

        return new(
            [.. filled.Where(p => p.Value > 0)
                .Select(p => new Subshell(p.Key[0] - '0', "spdf".IndexOf(p.Key[1]), p.Value))
                .OrderBy(s => s.Shell).ThenBy(s => s.Azimuthal)],
            exception,
            z);
    }

    /// <summary>The short form with the preceding noble gas, for example <c>[Ar] 3d5 4s1</c>.</summary>
    public string Shorthand
    {
        get
        {
            var core = NobleGases.LastOrDefault(g => g < AtomicNumber);
            if (core == 0)
            {
                return ToString();
            }

            var inner = Of(core).Subshells;
            var outer = Subshells.Where(s => !inner.Any(i => i.Shell == s.Shell && i.Azimuthal == s.Azimuthal));
            return $"[{Element.Of(core).Symbol}] {string.Join(" ", outer)}";
        }
    }

    /// <summary>For example $\mathrm{1s^{2}\,2s^{1}}$.</summary>
    public string ToLatex() =>
        $@"\mathrm{{{string.Join(@"\,", Subshells.Select(s => $"{s.Shell}{s.Letter}^{{{s.Electrons}}}"))}}}";

    /// <inheritdoc/>
    public override string ToString() => string.Join(" ", Subshells);

    /// <inheritdoc/>
    public bool Equals(ElectronConfiguration? other) => other is not null && Subshells.SequenceEqual(other.Subshells);

    /// <inheritdoc/>
    public override int GetHashCode() => Subshells.Aggregate(0, HashCode.Combine);
}
