#nullable enable

using System.Collections;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// An ordered list of variables (symbols): the canonical type of every "with respect to these variables" parameter.
/// </summary>
/// <remarks>
/// <para>Short forms – all of these are accepted wherever a <see cref="VariableList"/> is expected:</para>
/// <code>
/// Gradient(f, x);               // one variable converts implicitly
/// Gradient(f, x, y);            // params
/// Gradient(f, [x, y]);          // collection expression
/// SolveSystem(eqs, "x");        // by name (the shared symbol of that name)
/// SolveSystem(eqs, ["x", "y"]); // names; string[] converts as well
/// </code>
/// Variables are held as symbols, so two variables with the same name stay distinct. Duplicates are rejected.
/// </remarks>
[CollectionBuilder(typeof(VariableList), nameof(Create))]
public sealed class VariableList : IReadOnlyList<VariableExpression>
{
    private readonly ImmutableArray<VariableExpression> _items;

    private VariableList(ImmutableArray<VariableExpression> items)
    {
        for (int i = 0; i < items.Length; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (items[i].Symbol == items[j].Symbol)
                {
                    throw new ArgumentException($"The variable '{items[i].Name}' occurs twice in the list.");
                }
            }
        }

        _items = items;
    }

    /// <summary>The empty list.</summary>
    public static VariableList Empty { get; } = new([]);

    /// <summary>Collection-expression builder: <c>VariableList l = [x, y];</c></summary>
    public static VariableList Create(ReadOnlySpan<VariableExpression> variables) => new([.. variables]);

    /// <summary>The list of the given variables.</summary>
    public static VariableList Of(params ReadOnlySpan<VariableExpression> variables) => Create(variables);

    /// <summary>The list of the shared symbols with these names (by-name convenience).</summary>
    public static VariableList FromNames(IEnumerable<string> names)
        => new([.. names.Select(n => new VariableExpression(n))]);

    /// <inheritdoc/>
    public VariableExpression this[int index] => _items[index];

    /// <inheritdoc/>
    public int Count => _items.Length;

    /// <summary>The symbols in order.</summary>
    public IEnumerable<Symbol> Symbols => _items.Select(v => v.Symbol);

    /// <summary>The names in order (display metadata; for algorithms that still work by name).</summary>
    public string[] Names => [.. _items.Select(v => v.Name)];

    /// <summary>Position of the variable (by symbol), or -1.</summary>
    public int IndexOf(VariableExpression variable)
    {
        for (int i = 0; i < _items.Length; i++)
        {
            if (_items[i].Symbol == variable.Symbol)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The variables as an array.</summary>
    public VariableExpression[] ToArray() => [.. _items];

    /// <inheritdoc/>
    public IEnumerator<VariableExpression> GetEnumerator() => ((IEnumerable<VariableExpression>)_items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>A single variable.</summary>
    public static implicit operator VariableList(VariableExpression variable) => new([variable]);

    /// <summary>A single variable by name (the shared symbol of that name).</summary>
    public static implicit operator VariableList(string name) => new([new VariableExpression(name)]);

    /// <summary>Variables by name.</summary>
    public static implicit operator VariableList(string[] names) => FromNames(names);

    /// <summary>An array of variables.</summary>
    public static implicit operator VariableList(VariableExpression[] variables) => new([.. variables]);

    /// <summary>A pair, e.g. <c>(x, y)</c>.</summary>
    public static implicit operator VariableList((VariableExpression, VariableExpression) t) => new([t.Item1, t.Item2]);

    /// <summary>A triple, e.g. <c>(x, y, z)</c>.</summary>
    public static implicit operator VariableList((VariableExpression, VariableExpression, VariableExpression) t) => new([t.Item1, t.Item2, t.Item3]);

    /// <summary>Deconstruction of a two-element list.</summary>
    public void Deconstruct(out VariableExpression a, out VariableExpression b) { Check(2); a = _items[0]; b = _items[1]; }

    /// <summary>Deconstruction of a three-element list.</summary>
    public void Deconstruct(out VariableExpression a, out VariableExpression b, out VariableExpression c) { Check(3); a = _items[0]; b = _items[1]; c = _items[2]; }

    private void Check(int n)
    {
        if (_items.Length != n)
        {
            throw new InvalidOperationException($"Cannot deconstruct {_items.Length} variables into {n}.");
        }
    }

    /// <summary>The variables of <c>var (x, y) = Expression.Variables(...)</c>.</summary>
    public static implicit operator VariableList(VariableSet set) => new([.. set]);

    /// <inheritdoc/>
    public override string ToString() => "[" + string.Join(", ", _items.Select(v => v.Name)) + "]";
}
