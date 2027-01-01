#nullable enable

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.Optimization;

/// <summary>
/// High-performance caching system for expression operations to avoid redundant computations.
/// Uses weak references to prevent memory leaks while maintaining performance benefits.
/// </summary>
public static class ExpressionCache
{
    private static readonly Generations<int, Entry[]> SimplificationCache = new();
    private static readonly Generations<int, Entry[]> ExpandCache = new();
    private static readonly Generations<string, WeakReference<object>> EvaluationCache = new();

    private const int MaxCacheSize = 10000;
    private static long _cacheHits = 0;
    private static long _cacheMisses = 0;

    /// <summary>
    /// Gets or sets whether caching is enabled. Default is true.
    /// </summary>
    public static bool CachingEnabled { get; set; } = true;

    /// <summary>
    /// Gets the current cache hit ratio for performance monitoring.
    /// </summary>
    public static double CacheHitRatio => _cacheHits + _cacheMisses == 0 ? 0 : (double)_cacheHits / (_cacheHits + _cacheMisses);

    /// <summary>
    /// Gets the total number of cache hits.
    /// </summary>
    public static long CacheHits => _cacheHits;

    /// <summary>
    /// Gets the total number of cache misses.
    /// </summary>
    public static long CacheMisses => _cacheMisses;


    /// <summary>One cache slot: the key and its result, both weak. Slots are matched by structural equality, not by hash code alone.</summary>
    private sealed record Entry(WeakReference<Expression> Key, WeakReference<Expression> Value);

    private static Expression Lookup(Generations<int, Entry[]> cache, Expression expression, Func<Expression> computeFunc)
    {
        // equality ignores the mark of an approximate number, so such a term is never cached
        if (Approximation.In(expression))
        {
            return computeFunc();
        }

        var hash = expression.GetHashCode();

        if (cache.TryGetValue(hash, out var bucket))
        {
            foreach (var entry in bucket)
            {
                if (entry.Key.TryGetTarget(out var key) && entry.Value.TryGetTarget(out var cached) && key.Equals(expression))
                {
                    Interlocked.Increment(ref _cacheHits);
                    return cached;
                }
            }
        }

        var result = computeFunc();

        var added = new Entry(new WeakReference<Expression>(expression), new WeakReference<Expression>(result));
        cache.AddOrUpdate(hash, h => [added], (h, old) =>
            [.. old.Where(e => e.Key.TryGetTarget(out var k) && e.Value.TryGetTarget(out _) && !k.Equals(expression)), added]);
        Interlocked.Increment(ref _cacheMisses);
        return result;
    }

    // Lookup without computing (and without counting a miss).
    internal static bool TryGetSimplified(Expression expression, out Expression? result)
    {
        if (CachingEnabled && !Approximation.In(expression) && SimplificationCache.TryGetValue(expression.GetHashCode(), out var bucket))
        {
            foreach (var entry in bucket)
            {
                if (entry.Key.TryGetTarget(out var key) && entry.Value.TryGetTarget(out var cached) && key.Equals(expression))
                {
                    Interlocked.Increment(ref _cacheHits);
                    result = cached;
                    return true;
                }
            }
        }

        result = null;
        return false;
    }

    /// <summary>
    /// Attempts to get a simplified expression from cache, or computes and caches it.
    /// </summary>
    public static Expression GetOrComputeSimplified(Expression expression, Func<Expression> computeFunc)
    {
        if (!CachingEnabled)
        {
            return computeFunc();
        }

        var result = Lookup(SimplificationCache, expression, computeFunc);
        return result;
    }

    /// <summary>
    /// Attempts to get an expanded expression from cache, or computes and caches it.
    /// </summary>
    public static Expression GetOrComputeExpanded(Expression expression, Func<Expression> computeFunc)
    {
        if (!CachingEnabled)
        {
            return computeFunc();
        }

        var result = Lookup(ExpandCache, expression, computeFunc);
        return result;
    }

    /// <summary>
    /// Attempts to get an evaluation result from cache, or computes and caches it.
    /// </summary>
    public static T GetOrComputeEvaluation<T>(Expression expression, IReadOnlyDictionary<string, object> variables, Func<T> computeFunc)
        where T : class
    {
        if (!CachingEnabled)
        {
            return computeFunc();
        }

        // Create a cache key that includes both expression and variable values
        var variablesKey = string.Join(",", variables.Select(kvp => $"{kvp.Key}={kvp.Value}"));
        var key = $"{ExpressionText.PlainKey(expression)}:{variablesKey}";

        if (EvaluationCache.TryGetValue(key, out var weakRef) &&
            weakRef.TryGetTarget(out var cached) && cached is T result)
        {
            Interlocked.Increment(ref _cacheHits);
            return result;
        }

        var computedResult = computeFunc();

        var entry = new WeakReference<object>(computedResult);
        EvaluationCache.AddOrUpdate(key, _ => entry, (_, _) => entry);
        Interlocked.Increment(ref _cacheMisses);
        return computedResult;
    }

    /// <summary>
    /// Clears all cached expressions and resets statistics.
    /// </summary>
    public static void ClearCache()
    {
        SimplificationCache.Clear();
        ExpandCache.Clear();
        EvaluationCache.Clear();
        _cacheHits = 0;
        _cacheMisses = 0;
    }

    /// <summary>
    /// Gets cache statistics for monitoring and debugging.
    /// </summary>
    public static (int SimplificationCount, int ExpandCount, int EvaluationCount, double HitRatio) GetCacheStats()
    {
        return (SimplificationCache.Count, ExpandCache.Count, EvaluationCache.Count, CacheHitRatio);
    }

    // Two tables of bounded size. When the current one is full it becomes the previous one and the former previous one is
    // dropped as a whole, so adding never searches for dead entries: with more living expressions than places such a search
    // would run through the full table on every miss and free nothing.
    private sealed class Generations<TKey, TValue>
        where TKey : notnull
    {
        private volatile ConcurrentDictionary<TKey, TValue> _current = new();
        private volatile ConcurrentDictionary<TKey, TValue> _previous = new();
        private int _added;

        public int Count => _current.Count + _previous.Count;

        // an entry found in the previous table moves on, so what is in use survives the next change
        public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
        {
            if (_current.TryGetValue(key, out value))
            {
                return true;
            }

            if (!_previous.TryGetValue(key, out value))
            {
                return false;
            }

            if (_current.TryAdd(key, value))
            {
                CountAdded();
            }

            return true;
        }

        public void AddOrUpdate(TKey key, Func<TKey, TValue> add, Func<TKey, TValue, TValue> update)
        {
            _current.AddOrUpdate(key, add, update);
            CountAdded();
        }

        public void Clear()
        {
            _current = new();
            _previous = new();
            Volatile.Write(ref _added, 0);
        }

        // exactly one thread sees the limit; a write that still goes to the old table is found there as the previous one
        private void CountAdded()
        {
            if (Interlocked.Increment(ref _added) == MaxCacheSize)
            {
                _previous = _current;
                _current = new();
                Volatile.Write(ref _added, 0);
            }
        }
    }
}
