using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Dynamics;

// The values of states are listed by the names of the states: a hash table would order them differently in every process.
internal static class StateValues
{
    private static readonly IComparer<VariableExpression> ByName
        = Comparer<VariableExpression>.Create((a, b) => string.CompareOrdinal(a.ToString(), b.ToString()));

    public static ImmutableSortedDictionary<VariableExpression, Expression> Ordered(this IEnumerable<KeyValuePair<VariableExpression, Expression>> values)
        => values.ToImmutableSortedDictionary(p => p.Key, p => p.Value, ByName);
}
