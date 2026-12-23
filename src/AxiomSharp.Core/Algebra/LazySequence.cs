#nullable enable

using System.Collections;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// An infinite sequence $a_0, a_1, a_2, \dots$ whose terms are computed on demand and memoised. Term $n$ comes from a
/// generator that sees $n$ and all earlier terms, so recursive definitions (each coefficient of a power series from the
/// previous ones) cost one evaluation per term.
/// </summary>
/// <remarks>
/// Reading is thread-safe: terms are computed outside any lock and published once, so two threads may compute the same
/// term but both see the same stored value afterwards (generators must be pure). A term that depends on itself (the
/// generator reads index $\ge n$ of its own sequence) throws instead of recursing forever.
/// </remarks>
/// <typeparam name="T">The term type.</typeparam>
public sealed class LazySequence<T> : IEnumerable<T>
{
    private readonly Func<int, ReadOnlySpan<T>, T> generator;
    private readonly Lock gate = new();
    private T[] buffer = new T[8];
    private int count;

    /// <summary>A sequence whose term $n$ is <paramref name="generator"/>$(n, a_0 \dots a_{n-1})$.</summary>
    public LazySequence(Func<int, ReadOnlySpan<T>, T> generator) => this.generator = generator;

    /// <summary>A sequence whose term $n$ is <paramref name="term"/>$(n)$.</summary>
    public LazySequence(Func<int, T> term) : this((n, _) => term(n)) { }

    /// <summary>How many terms are computed so far.</summary>
    public int ComputedCount => Volatile.Read(ref count);

    /// <summary>The term $a_n$, computing it and all earlier terms if needed.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="n"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The term depends on itself.</exception>
    public T this[int n]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(n);
            return Terms(n + 1)[n];
        }
    }

    /// <summary>The first <paramref name="length"/> terms $a_0 \dots a_{\text{length}-1}$.</summary>
    public ReadOnlySpan<T> Terms(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        Extend(length);
        return Volatile.Read(ref buffer).AsSpan(0, length);
    }

    private void Extend(int length)
    {
        while (true)
        {
            int n = Volatile.Read(ref count);
            if (n >= length)
            {
                return;
            }

            if (!InProgress.Enter(this, n))
            {
                throw new InvalidOperationException($"Term {n} of the sequence depends on itself.");
            }

            T value;
            try { value = generator(n, Volatile.Read(ref buffer).AsSpan(0, n)); }
            finally { InProgress.Exit(); }
            lock (gate)
            {
                if (count != n)
                {
                    continue;   // another thread published term n meanwhile
                }

                if (n == buffer.Length)
                {
                    var grown = new T[2 * n];
                    buffer.AsSpan().CopyTo(grown);
                    Volatile.Write(ref buffer, grown);
                }
                buffer[n] = value;
                Volatile.Write(ref count, n + 1);
            }
        }
    }

    /// <summary>All terms, without end (combine with <c>Take</c>).</summary>
    public IEnumerator<T> GetEnumerator()
    {
        for (int n = 0; ; n++)
        {
            yield return this[n];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

// The (sequence, index) pairs the current thread is computing, to detect terms that depend on themselves.
internal static class InProgress
{
    [ThreadStatic] private static List<(object Sequence, int Index)>? stack;

    public static bool Enter(object sequence, int index)
    {
        stack ??= [];
        foreach (var (s, i) in stack)
        {
            if (ReferenceEquals(s, sequence) && i <= index)
            {
                return false;
            }
        }

        stack.Add((sequence, index));
        return true;
    }

    public static void Exit() => stack!.RemoveAt(stack.Count - 1);
}
