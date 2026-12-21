using System.Collections.Generic;
using System.Linq;

namespace AxiomSharp.Core.Extensions;

/// <summary>
/// Extension methods for IEnumerable
/// </summary>
public static class EnumerableExtensions
{
    /// <summary>
    /// Determines whether two sequences contain the same distinct elements
    /// </summary>
    public static bool SetEquals<T>(this IEnumerable<T> first, IEnumerable<T> second)
    {
        var firstSet = new HashSet<T>(first);
        var secondSet = new HashSet<T>(second);
        return firstSet.SetEquals(secondSet);
    }

    /// <summary>
    /// Determines whether two sequences contain the same distinct elements using a comparer
    /// </summary>
    public static bool SetEquals<T>(this IEnumerable<T> first, IEnumerable<T> second, IEqualityComparer<T> comparer)
    {
        var firstSet = new HashSet<T>(first, comparer);
        var secondSet = new HashSet<T>(second, comparer);
        return firstSet.SetEquals(secondSet);
    }
}
