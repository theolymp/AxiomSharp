#nullable enable

using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Compilation;

/// <summary>
/// A sequence of samples $x_n$ for writing difference equations: <c>x[0]</c> is $x_n$, <c>x[k]</c> is $x_{n-k}$. Each
/// term is a variable of the expression tree; see <see cref="CompiledRecursion.Difference{T}"/>.
/// </summary>
public sealed class SampleSequence
{
    private readonly Dictionary<int, Expression> _terms = [];

    /// <summary>The sequence named <paramref name="name"/>.</summary>
    public SampleSequence(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>The name of the sequence.</summary>
    public string Name { get; }

    /// <summary>The sample <paramref name="delay"/> steps back, $x_{n-\text{delay}}$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The delay is negative or larger than 65536.</exception>
    public Expression this[int delay]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(delay);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(delay, 65536);
            lock (_terms)
            {
                if (!_terms.TryGetValue(delay, out var term))
                {
                    _terms[delay] = term = Expression.Variable(delay == 0 ? $"{Name}[n]" : $"{Name}[n-{delay}]");
                }

                return term;
            }
        }
    }

    /// <summary>The largest delay whose term occurs in <paramref name="variables"/>, or -1.</summary>
    internal int LargestDelay(IReadOnlySet<string> variables)
    {
        int largest = variables.Contains($"{Name}[n]") ? 0 : -1;
        var prefix = $"{Name}[n-";
        foreach (var v in variables)
        {
            if (v.StartsWith(prefix, StringComparison.Ordinal) && v.EndsWith(']')
                && int.TryParse(v.AsSpan(prefix.Length, v.Length - prefix.Length - 1), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var k))
            {
                largest = Math.Max(largest, k);
            }
        }

        return largest;
    }
}
