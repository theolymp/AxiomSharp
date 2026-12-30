using AxiomSharp.Logic;

namespace AxiomSharp.Circuits;

/// <summary>The kind of a hazard.</summary>
public enum HazardKind
{
    /// <summary>The output is 0 before and after the change but can be 1 in between.</summary>
    Static0,

    /// <summary>The output is 1 before and after the change but can be 0 in between.</summary>
    Static1,

    /// <summary>The output changes, but can do so three or more times.</summary>
    Dynamic,
}

/// <summary>A change of one input that can make the output of a gate realisation switch more often than the function does.</summary>
/// <param name="Input">The input that changes.</param>
/// <param name="Others">The values of the other inputs.</param>
/// <param name="Kind">Static or dynamic.</param>
/// <param name="Changes">The largest number of output changes over all delays.</param>
/// <param name="Fix">
/// For a static hazard the term (for <see cref="HazardKind.Static1"/>, to be added with OR) or the clause (for
/// <see cref="HazardKind.Static0"/>, to be added with AND) without <paramref name="Input"/> that removes it; a consensus of the
/// expression. <see langword="null"/> for a dynamic hazard.
/// </param>
public sealed record LogicHazard(string Input, ImmutableSortedDictionary<string, bool> Others, HazardKind Kind, int Changes, BooleanExpression? Fix)
{
    /// <inheritdoc/>
    public override string ToString() =>
        $"{Kind} hazard when {Input} changes with {string.Join(", ", Others.Select(p => $"{p.Key} = {(p.Value ? 1 : 0)}"))}"
        + (Fix is null ? string.Empty : $"; add {Fix}");
}

/// <summary>
/// Hazards of a Boolean expression read as a circuit in which every occurrence of an input has its own delay, when one input
/// changes and the others stay.
/// </summary>
public static class Hazards
{
    private const int MaxVariables = 12, MaxOccurrences = 16;

    extension(BooleanExpression expression)
    {
        /// <summary>
        /// All hazards of single input changes, decided over every order in which the occurrences of the input can switch. A
        /// change from 1 to 0 has the same hazards as the one from 0 to 1.
        /// </summary>
        /// <exception cref="NotSupportedException">More than 12 variables, or one occurs more than 16 times.</exception>
        public ImmutableArray<LogicHazard> FindHazards()
        {
            ArgumentNullException.ThrowIfNull(expression);
            var names = expression.GetVariables().Order(StringComparer.Ordinal).ToArray();
            if (names.Length > MaxVariables)
            {
                throw new NotSupportedException($"Hazards are searched for at most {MaxVariables} variables.");
            }

            var result = ImmutableArray.CreateBuilder<LogicHazard>();
            foreach (var input in names)
            {
                int k = Occurrences(expression, input);
                if (k > MaxOccurrences)
                {
                    throw new NotSupportedException($"{input} occurs {k} times; hazards are searched for at most {MaxOccurrences} occurrences.");
                }

                var others = names.Where(n => n != input).ToArray();
                for (int row = 0; row < 1 << others.Length; row++)
                {
                    var values = others.Select((n, i) => (n, v: (row >> (others.Length - 1 - i) & 1) != 0))
                        .ToDictionary(p => p.n, p => p.v, StringComparer.Ordinal);
                    var output = new bool[1 << k];
                    var changes = new int[1 << k];
                    for (int switched = 0; switched < 1 << k; switched++)
                    {
                        int position = 0;
                        output[switched] = Evaluate(expression, input, switched, ref position, values);
                        for (int i = 0; i < k; i++)
                        {
                            if ((switched >> i & 1) != 0)
                            {
                                int before = switched & ~(1 << i);
                                changes[switched] = Math.Max(changes[switched], changes[before] + (output[before] != output[switched] ? 1 : 0));
                            }
                        }
                    }

                    bool start = output[0], end = output[^1];
                    int most = changes[^1];
                    if (most <= (start == end ? 0 : 1))
                    {
                        continue;
                    }

                    var kind = start != end ? HazardKind.Dynamic : start ? HazardKind.Static1 : HazardKind.Static0;
                    result.Add(new(input, values.ToImmutableSortedDictionary(StringComparer.Ordinal), kind, most,
                        kind == HazardKind.Dynamic ? null : Consensus(expression, names, values, start)));
                }
            }

            return result.ToImmutable();
        }

        /// <summary>
        /// The expression with the terms and clauses of all static hazards added (the same function, without static hazards of
        /// single input changes).
        /// </summary>
        public BooleanExpression RemoveStaticHazards()
        {
            var found = expression.FindHazards();
            var result = expression;
            foreach (var term in found.Where(h => h.Kind == HazardKind.Static1).Select(h => h.Fix!).Distinct())
            {
                result |= term;
            }

            foreach (var clause in found.Where(h => h.Kind == HazardKind.Static0).Select(h => h.Fix!).Distinct())
            {
                result &= clause;
            }

            return result;
        }
    }

    // a largest cube (smallest set of fixed values) on which the function is constantly `value`, holding for both values of the input
    private static BooleanExpression Consensus(BooleanExpression f, string[] names, Dictionary<string, bool> fixedValues, bool value)
    {
        var cube = new SortedDictionary<string, bool>(fixedValues, StringComparer.Ordinal);
        bool Constant()
        {
            var free = names.Where(n => !cube.ContainsKey(n)).ToArray();
            var point = new Dictionary<string, bool>(cube, StringComparer.Ordinal);
            for (int row = 0; row < 1 << free.Length; row++)
            {
                for (int i = 0; i < free.Length; i++)
                {
                    point[free[i]] = (row >> i & 1) != 0;
                }

                if (f.Evaluate(point) != value)
                {
                    return false;
                }
            }

            return true;
        }

        foreach (var name in fixedValues.Keys.Order(StringComparer.Ordinal).ToList())
        {
            bool kept = cube[name];
            cube.Remove(name);
            if (!Constant())
            {
                cube[name] = kept;
            }
        }

        var literals = cube.Select(p => p.Value == value ? BooleanExpression.Variable(p.Key) : !BooleanExpression.Variable(p.Key)).ToList();
        return literals.Count == 0 ? BooleanExpression.Constant(value)
            : literals.Aggregate((a, b) => value ? a & b : a | b);
    }

    private static int Occurrences(BooleanExpression e, string name) => e switch
    {
        BooleanVariable v => v.Name == name ? 1 : 0,
        NotExpression n => Occurrences(n.Operand, name),
        AndExpression a => Occurrences(a.Left, name) + Occurrences(a.Right, name),
        OrExpression o => Occurrences(o.Left, name) + Occurrences(o.Right, name),
        XorExpression x => Occurrences(x.Left, name) + Occurrences(x.Right, name),
        ImpliesExpression i => Occurrences(i.Antecedent, name) + Occurrences(i.Consequent, name),
        IffExpression i => Occurrences(i.Left, name) + Occurrences(i.Right, name),
        _ => 0,
    };

    private static bool Evaluate(BooleanExpression e, string input, int switched, ref int position, Dictionary<string, bool> values)
    {
        switch (e)
        {
            case BooleanVariable v:
                return v.Name == input ? (switched >> position++ & 1) != 0 : values[v.Name];
            case NotExpression n:
                return !Evaluate(n.Operand, input, switched, ref position, values);
            case AndExpression a:
                return Evaluate(a.Left, input, switched, ref position, values) & Evaluate(a.Right, input, switched, ref position, values);
            case OrExpression o:
                return Evaluate(o.Left, input, switched, ref position, values) | Evaluate(o.Right, input, switched, ref position, values);
            case XorExpression x:
                return Evaluate(x.Left, input, switched, ref position, values) ^ Evaluate(x.Right, input, switched, ref position, values);
            case ImpliesExpression i:
                return !Evaluate(i.Antecedent, input, switched, ref position, values) | Evaluate(i.Consequent, input, switched, ref position, values);
            case IffExpression i:
                return Evaluate(i.Left, input, switched, ref position, values) == Evaluate(i.Right, input, switched, ref position, values);
            default:
                return e.Evaluate(values);
        }
    }
}
