using AxiomSharp.Languages;

namespace AxiomSharp.Languages.Tests;

// independent reference implementations for the tests
internal static class Brute
{
    public static IEnumerable<string> Words(string alphabet, int maxLength)
    {
        IEnumerable<string> level = [string.Empty];
        for (var n = 0; n <= maxLength; n++)
        {
            foreach (var w in level)
            {
                yield return w;
            }

            level = [.. level.SelectMany(w => alphabet.Select(c => w + c))];
        }
    }

    // the end positions of the matches of e that start at `from`
    private static HashSet<int> Ends(RegularExpression<char> e, string word, int from)
    {
        switch (e.Kind)
        {
            case RegularKind.EmptyWord:
                return [from];
            case RegularKind.Letter:
                return from < word.Length && word[from] == e.Symbol ? [from + 1] : [];
            case RegularKind.Union:
                return [.. e.Parts.SelectMany(p => Ends(p, word, from))];
            case RegularKind.Concatenation:
                HashSet<int> at = [from];
                foreach (var part in e.Parts)
                {
                    at = [.. at.SelectMany(i => Ends(part, word, i))];
                }

                return at;
            case RegularKind.Star:
                HashSet<int> seen = [from];
                var open = new Stack<int>(seen);
                while (open.TryPop(out var i))
                {
                    foreach (var j in Ends(e.Parts[0], word, i))
                    {
                        if (seen.Add(j))
                        {
                            open.Push(j);
                        }
                    }
                }

                return seen;
            default:
                return [];
        }
    }

    public static bool Matches(RegularExpression<char> e, string word) => Ends(e, word, 0).Contains(word.Length);

    public static RegularExpression<char> Random(Random random, int depth)
    {
        var choice = depth == 0 ? random.Next(3) : random.Next(7);
        return choice switch
        {
            0 or 1 => Regular.Letter(random.Next(2) == 0 ? 'a' : 'b'),
            2 => random.Next(6) == 0 ? Regular.Empty<char>() : Regular.EmptyWord<char>(),
            3 => Random(random, depth - 1) + Random(random, depth - 1),
            4 or 5 => Random(random, depth - 1) * Random(random, depth - 1),
            _ => Random(random, depth - 1).Star(),
        };
    }
}
