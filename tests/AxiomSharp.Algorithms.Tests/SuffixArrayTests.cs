using Xunit;

namespace AxiomSharp.Algorithms.Tests;

/// <summary>Suffix arrays against sorting all suffixes, comparing all blocks and searching by brute force.</summary>
public class SuffixArrayTests
{
    // random texts over small alphabets, periodic texts and runs, which make the induced sort recurse
    private static IEnumerable<string> Texts()
    {
        yield return string.Empty;
        yield return "a";
        yield return "aaaaaaaaaaaaaaaaaaaa";
        yield return "banana";
        yield return "mississippi";
        foreach (var period in new[] { "ab", "aab", "abcab", "abaababa" })
        {
            foreach (var length in new[] { 7, 64, 201 })
            {
                yield return string.Concat(Enumerable.Repeat(period, length)).Substring(0, length);
            }
        }

        var random = new Random(122);
        for (int i = 0; i < 400; i++)
        {
            var letters = 1 + (i % 5);
            yield return new string([.. Enumerable.Range(0, random.Next(1, 80)).Select(_ => (char)('a' + random.Next(letters)))]);
        }
    }

    private static int[] Naive(string text)
        => [.. Enumerable.Range(0, text.Length).OrderBy(i => text[i..], StringComparer.Ordinal)];

    private static int Common(ReadOnlySpan<char> a, ReadOnlySpan<char> b) => a.CommonPrefixLength(b);

    [Fact]
    public void OrderPrefixesAndCountsAgreeWithBruteForce()
    {
        foreach (var text in Texts())
        {
            var suffixes = SuffixArray.Of(text);
            var naive = Naive(text);
            Assert.Equal(naive, suffixes.Starts.ToArray());
            var prefixes = naive.Select((start, i) => i == 0 ? 0 : Common(text.AsSpan(naive[i - 1]), text.AsSpan(start))).ToArray();
            Assert.Equal(prefixes, suffixes.CommonPrefixes.ToArray());
            var blocks = new HashSet<string>(StringComparer.Ordinal);
            var longest = 0;
            for (int i = 0; i < text.Length; i++)
            {
                for (int j = i + 1; j <= text.Length; j++)
                {
                    if (!blocks.Add(text[i..j]))
                    {
                        longest = Math.Max(longest, j - i);
                    }
                }
            }

            Assert.Equal(blocks.Count, suffixes.DistinctSubstrings);
            var repeat = suffixes.LongestRepeated();
            Assert.Equal(longest, repeat.Length);
            if (longest > 0)
            {
                Assert.NotEqual(repeat.First, repeat.Second);
                Assert.Equal(text.Substring(repeat.First, longest), text.Substring(repeat.Second, longest));
            }
        }
    }

    [Fact]
    public void OccurrencesAgreeWithBruteForce()
    {
        var random = new Random(7);
        foreach (var text in Texts())
        {
            var suffixes = SuffixArray.Of(text);
            for (int i = 0; i < 10; i++)
            {
                var pattern = new string([.. Enumerable.Range(0, random.Next(0, 5)).Select(_ => (char)('a' + random.Next(4)))]);
                var expected = Enumerable.Range(0, text.Length).Where(s => text.AsSpan(s).StartsWith(pattern)).ToList();
                Assert.Equal(expected, suffixes.Occurrences(pattern).ToArray().Order());
                Assert.Equal(text.Contains(pattern, StringComparison.Ordinal), suffixes.Contains(pattern));
            }
        }
    }

    [Fact]
    public void LongestCommonBlockAgreesWithBruteForce()
    {
        var texts = Texts().ToList();
        for (int i = 0; i + 1 < texts.Count; i += 2)
        {
            var (a, b) = (texts[i], texts[i + 1]);
            var longest = 0;
            for (int s = 0; s < a.Length; s++)
            {
                for (int t = 0; t < b.Length; t++)
                {
                    longest = Math.Max(longest, Common(a.AsSpan(s), b.AsSpan(t)));
                }
            }

            var common = SuffixArray.LongestCommon<char>(a, b);
            Assert.Equal(longest, common.Length);
            Assert.Equal(a.Substring(common.StartInFirst, longest), b.Substring(common.StartInSecond, longest));
        }
    }

    [Fact]
    public void TheTransformIsInverted()
    {
        foreach (var text in Texts())
        {
            var transform = BurrowsWheeler.Transform(text);
            // the rows of the text with an end mark below every letter, sorted directly
            var marked = text + "\u0001";
            var column = Enumerable.Range(0, marked.Length).OrderBy(i => marked[i..], StringComparer.Ordinal)
                .Select(i => marked[(i + marked.Length - 1) % marked.Length]).ToList();
            Assert.Equal(column.IndexOf('\u0001'), transform.EndRow);
            Assert.Equal(column.Where(c => c != '\u0001'), transform.Symbols);
            Assert.Equal(text, new string([.. transform.Invert()]));
        }
    }

    [Fact]
    public void OtherSymbolsAndOrders()
    {
        int[] numbers = [5, -1, 5, -1, 5];
        var suffixes = SuffixArray.Of<int>(numbers);
        Assert.Equal([3, 1, 4, 2, 0], suffixes.Starts.ToArray());
        Assert.Equal([1, 3], suffixes.Occurrences([-1, 5]).ToArray().Order());
        Assert.Equal(numbers, BurrowsWheeler.Transform<int>(numbers).Invert());
        // without regard to case "A" and "a" are one symbol
        var words = SuffixArray.Of<string>(["a", "b", "A", "b"], StringComparer.OrdinalIgnoreCase);
        Assert.Equal(new RepeatedSubstring(0, 2, 2), words.LongestRepeated());
    }

    [Fact]
    public void MisuseIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => SuffixArray.Of((string)null!));
        Assert.Throws<ArgumentNullException>(() => BurrowsWheeler.Transform((SuffixArray<char>)null!));
        Assert.Throws<ArgumentException>(() => new BurrowsWheelerTransform<char>(default, 0).Invert());
        Assert.Throws<ArgumentException>(() => new BurrowsWheelerTransform<char>(['a'], 0).Invert());
        Assert.Throws<ArgumentException>(() => new BurrowsWheelerTransform<char>(['a'], 2).Invert());
        // the mark closes the cycle after one symbol: row 0 holds 'a', which leads to row 1
        Assert.Throws<ArgumentException>(() => new BurrowsWheelerTransform<char>(['a', 'b'], 1).Invert());
    }
}
