namespace AxiomSharp.Dynamics;

// start values given by state object
internal static class Starts
{
    public static void Read<T>(ImmutableArray<VariableExpression> states, ReadOnlySpan<(VariableExpression State, T Value)> start,
        T[] into, string owner)
    {
        var given = new bool[states.Length];
        foreach (var (state, value) in start)
        {
            ArgumentNullException.ThrowIfNull(state, nameof(start));
            int i = IndexOf(states, state);
            if (i < 0 || given[i])
            {
                throw new ArgumentException($"{state} is not a state of the {owner} or is given twice.", nameof(start));
            }

            (into[i], given[i]) = (value, true);
        }

        if (given.Contains(false))
        {
            throw new ArgumentException($"A start needs a value for each of the {states.Length} states.", nameof(start));
        }
    }

    public static int IndexOf(ImmutableArray<VariableExpression> states, VariableExpression state)
    {
        for (int i = 0; i < states.Length; i++)
        {
            if (states[i].Symbol == state.Symbol)
            {
                return i;
            }
        }

        return -1;
    }
}
