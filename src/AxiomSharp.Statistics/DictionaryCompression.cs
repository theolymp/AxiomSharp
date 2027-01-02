namespace AxiomSharp.Statistics;

/// <summary>A token of <see cref="Lz77"/>: copy <paramref name="Length"/> symbols starting <paramref name="Distance"/> back, then append <paramref name="Next"/>.</summary>
/// <param name="Distance">How far back the copy starts; $0$ if nothing is copied.</param>
/// <param name="Length">The number of copied symbols. It may exceed the distance: the copy then repeats itself.</param>
/// <param name="Next">The following symbol (meaningful only if <paramref name="HasNext"/>).</param>
/// <param name="HasNext">False only for a last token that ends with its copy.</param>
public readonly record struct Lz77Token<T>(int Distance, int Length, T? Next, bool HasNext)
{
    /// <inheritdoc/>
    public override string ToString() => HasNext ? $"({Distance}, {Length}, {Next})" : $"({Distance}, {Length}, end)";
}

/// <summary>A token of <see cref="Lz78"/>: the phrase number <paramref name="Index"/> followed by <paramref name="Next"/>.</summary>
/// <param name="Index">The number of an earlier phrase; $0$ is the empty phrase.</param>
/// <param name="Next">The appended symbol (meaningful only if <paramref name="HasNext"/>).</param>
/// <param name="HasNext">False only for a last token that is an old phrase.</param>
public readonly record struct Lz78Token<T>(int Index, T? Next, bool HasNext)
{
    /// <inheritdoc/>
    public override string ToString() => HasNext ? $"({Index}, {Next})" : $"({Index}, end)";
}

/// <summary>
/// Compression by references into a sliding window: at every position the longest earlier match inside the window is
/// taken (the nearest one among equally long ones) together with the symbol that follows it.
/// </summary>
public static class Lz77
{
    /// <summary>The tokens of the data.</summary>
    /// <param name="data">The data.</param>
    /// <param name="window">The largest distance of a copy.</param>
    /// <param name="maxLength">The largest length of a copy.</param>
    public static ImmutableArray<Lz77Token<T>> Compress<T>(ReadOnlySpan<T> data, int window = 4096, int maxLength = 258) where T : IEquatable<T>
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(window);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        var tokens = ImmutableArray.CreateBuilder<Lz77Token<T>>();
        int position = 0;
        while (position < data.Length)
        {
            int best = 0, distance = 0;
            for (int d = 1; d <= Math.Min(window, position) && best < maxLength; d++)
            {
                int length = 0;
                while (length < maxLength && position + length < data.Length && data[position + length].Equals(data[position - d + length]))
                {
                    length++;
                }

                if (length > best)
                {
                    (best, distance) = (length, d);
                }
            }

            bool hasNext = position + best < data.Length;
            var token = new Lz77Token<T>(distance, best, hasNext ? data[position + best] : default, hasNext);
            tokens.Add(token);
            if (Steps.IsRecording)
            {
                Steps.Add($"Position {position}: longest match in the window has length {best} at distance {distance}; token {token}", Expression.Constant(best), rule: "LZ77");
            }

            position += best + 1;
        }

        return tokens.ToImmutable();
    }

    /// <summary>The tokens of a text.</summary>
    public static ImmutableArray<Lz77Token<char>> Compress(string text, int window = 4096, int maxLength = 258) =>
        Compress(text.AsSpan(), window, maxLength);

    /// <summary>The data of the tokens.</summary>
    /// <exception cref="ArgumentException">A token points before the start of the data.</exception>
    public static ImmutableArray<T> Decompress<T>(ReadOnlySpan<Lz77Token<T>> tokens)
    {
        var data = new List<T>();
        foreach (var token in tokens)
        {
            if (token.Length < 0 || token.Length > 0 && (token.Distance <= 0 || token.Distance > data.Count))
            {
                throw new ArgumentException($"The token {token} points outside the data decoded so far.", nameof(tokens));
            }

            for (int i = 0; i < token.Length; i++)
            {
                data.Add(data[^token.Distance]);
            }

            if (token.HasNext)
            {
                data.Add(token.Next!);
            }
        }

        return [.. data];
    }
}

/// <summary>
/// Compression by a growing list of phrases: every token names the longest known phrase and one more symbol, and the two
/// together become the next phrase.
/// </summary>
public static class Lz78
{
    /// <summary>The tokens of the data.</summary>
    public static ImmutableArray<Lz78Token<T>> Compress<T>(ReadOnlySpan<T> data) where T : notnull
    {
        var children = new Dictionary<(int Phrase, T Symbol), int>();
        var tokens = ImmutableArray.CreateBuilder<Lz78Token<T>>();
        int phrase = 0;
        foreach (var symbol in data)
        {
            if (children.TryGetValue((phrase, symbol), out var longer))
            {
                phrase = longer;
                continue;
            }

            children[(phrase, symbol)] = children.Count + 1;
            tokens.Add(new Lz78Token<T>(phrase, symbol, true));
            if (Steps.IsRecording)
            {
                Steps.Add($"Token ({phrase}, {symbol}) creates phrase {children.Count}", Expression.Constant(children.Count), rule: "LZ78");
            }

            phrase = 0;
        }

        if (phrase != 0)
        {
            tokens.Add(new Lz78Token<T>(phrase, default, false));
        }

        return tokens.ToImmutable();
    }

    /// <summary>The tokens of a text.</summary>
    public static ImmutableArray<Lz78Token<char>> Compress(string text) => Compress(text.AsSpan());

    /// <summary>The data of the tokens.</summary>
    /// <exception cref="ArgumentException">A token names a phrase that does not exist yet.</exception>
    public static ImmutableArray<T> Decompress<T>(ReadOnlySpan<Lz78Token<T>> tokens)
    {
        // each phrase is its parent and one symbol
        var phrases = new List<(int Parent, T Symbol)> { (0, default!) };
        var data = new List<T>();
        var word = new Stack<T>();
        foreach (var token in tokens)
        {
            if ((uint)token.Index >= (uint)phrases.Count)
            {
                throw new ArgumentException($"The token {token} names a phrase that does not exist yet.", nameof(tokens));
            }

            for (int i = token.Index; i != 0; i = phrases[i].Parent)
            {
                word.Push(phrases[i].Symbol);
            }

            while (word.Count > 0)
            {
                data.Add(word.Pop());
            }

            if (token.HasNext)
            {
                data.Add(token.Next!);
                phrases.Add((token.Index, token.Next!));
            }
        }

        return [.. data];
    }
}

/// <summary>
/// The variant of <see cref="Lz78"/> whose list starts with all symbols of the alphabet, so that a token is only a phrase
/// number. The number of a symbol of the alphabet is its position there.
/// </summary>
public static class Lzw
{
    /// <summary>The phrase numbers of the data over an alphabet.</summary>
    /// <exception cref="ArgumentException">The alphabet repeats a symbol or misses one of the data.</exception>
    public static ImmutableArray<int> Compress<T>(ReadOnlySpan<T> data, ReadOnlySpan<T> alphabet) where T : notnull
    {
        var first = new Dictionary<T, int>(alphabet.Length);
        foreach (var symbol in alphabet)
        {
            if (!first.TryAdd(symbol, first.Count))
            {
                throw new ArgumentException($"The symbol {symbol} occurs twice in the alphabet.", nameof(alphabet));
            }
        }

        var children = new Dictionary<(int Phrase, T Symbol), int>();
        var codes = ImmutableArray.CreateBuilder<int>();
        int phrase = -1;
        foreach (var symbol in data)
        {
            if (!first.TryGetValue(symbol, out var single))
            {
                throw new ArgumentException($"The symbol {symbol} is not in the alphabet.", nameof(data));
            }

            if (phrase < 0)
            {
                phrase = single;
            }
            else if (children.TryGetValue((phrase, symbol), out var longer))
            {
                phrase = longer;
            }
            else
            {
                children[(phrase, symbol)] = first.Count + children.Count;
                codes.Add(phrase);
                if (Steps.IsRecording)
                {
                    Steps.Add($"Write {phrase} and add phrase {first.Count + children.Count - 1}, that phrase followed by {symbol}", Expression.Constant(phrase), rule: "LZW");
                }

                phrase = single;
            }
        }

        if (phrase >= 0)
        {
            codes.Add(phrase);
        }

        return codes.ToImmutable();
    }

    /// <summary>The phrase numbers of bytes; the alphabet is all 256 byte values.</summary>
    public static ImmutableArray<int> Compress(ReadOnlySpan<byte> data) => Compress(data, Bytes());

    /// <summary>The phrase numbers of a text over an alphabet such as <c>"abc"</c>.</summary>
    public static ImmutableArray<int> Compress(string text, string alphabet) => Compress(text.AsSpan(), alphabet.AsSpan());

    /// <summary>The bytes of phrase numbers over all 256 byte values.</summary>
    public static ImmutableArray<byte> Decompress(ReadOnlySpan<int> codes) => Decompress<byte>(codes, Bytes());

    /// <summary>The data of phrase numbers over an alphabet.</summary>
    /// <exception cref="ArgumentException">A number does not name a phrase.</exception>
    public static ImmutableArray<T> Decompress<T>(ReadOnlySpan<int> codes, ReadOnlySpan<T> alphabet)
    {
        var phrases = new List<T[]>(alphabet.Length);
        foreach (var symbol in alphabet)
        {
            phrases.Add([symbol]);
        }

        var data = new List<T>();
        T[]? previous = null;
        foreach (var code in codes)
        {
            T[] phrase;
            if ((uint)code < (uint)phrases.Count)
            {
                phrase = phrases[code];
            }
            else if (code == phrases.Count && previous is not null)
            {
                // the phrase that is just being built: the previous one and its own first symbol
                phrase = [.. previous, previous[0]];
            }
            else
            {
                throw new ArgumentException($"{code} does not name a phrase.", nameof(codes));
            }

            data.AddRange(phrase);
            if (previous is not null)
            {
                phrases.Add([.. previous, phrase[0]]);
            }

            previous = phrase;
        }

        return [.. data];
    }

    private static byte[] Bytes()
    {
        var bytes = new byte[256];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)i;
        }

        return bytes;
    }
}
