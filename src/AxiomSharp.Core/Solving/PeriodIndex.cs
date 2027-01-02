using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.Solving;

// The name of the integer that numbers the members of a periodic family, x = x0 + 2 pi k. It must not be a letter of the
// problem: k is also a wavenumber or a spring constant, and sin(x - k) = 0 has the members x = k + pi n, not k + pi k.
// The outermost solve chooses the name once; every solve inside it, and every part that reads it, uses the same one.
internal static class PeriodIndex
{
    private static readonly string[] s_names = ["k", "n", "m", "j", "l"];
    private static readonly AsyncLocal<Choice?> s_current = new();

    private sealed record Choice(string Name, HashSet<string> Taken);

    public static string Name => s_current.Value?.Name ?? s_names[0];

    // whether the problem being solved uses the letter itself
    public static bool Taken(string name) => s_current.Value?.Taken.Contains(name) == true;

    public static Scope Enter(IEnumerable<Expression?> expressions, IEnumerable<Condition?>? conditions = null, params ReadOnlySpan<string> names)
    {
        if (s_current.Value is not null)
        {
            return default;
        }

        var symbols = new List<Symbol>();
        foreach (var e in expressions)
        {
            if (e is not null)
            {
                symbols.AddRange(e.GetSymbols());
            }
        }

        foreach (var c in conditions ?? [])
        {
            c?.Collect(symbols);
        }

        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            taken.Add(name);
        }

        // and the letters in the guards of the letters: n with the guard n > k
        var seen = new HashSet<Symbol>();
        for (int i = 0; i < symbols.Count; i++)
        {
            var symbol = symbols[i];
            if (!seen.Add(symbol))
            {
                continue;
            }

            if (symbol.Name is { } name)
            {
                taken.Add(name);
            }

            foreach (var guard in symbol.Guards)
            {
                guard.Condition.Collect(symbols);
            }
        }

        string free = s_names.FirstOrDefault(n => !taken.Contains(n))
            ?? Enumerable.Range(1, int.MaxValue - 1).Select(i => $"k{i}").First(n => !taken.Contains(n));
        s_current.Value = new Choice(free, taken);
        return new Scope(owner: true);
    }

    public readonly struct Scope(bool owner) : IDisposable
    {
        public void Dispose()
        {
            if (owner)
            {
                s_current.Value = null;
            }
        }
    }
}
