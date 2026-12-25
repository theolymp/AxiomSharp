#nullable enable

namespace AxiomSharp.Logic;

/// <summary>A fixed list of propositional variables that can be deconstructed: <c>var (a, b, c) = BooleanExpression.Variables("a", "b", "c");</c></summary>
public sealed class BooleanVariableSet(IReadOnlyList<BooleanExpression> variables) : IReadOnlyList<BooleanExpression>
{
    /// <inheritdoc/>
    public BooleanExpression this[int index] => variables[index];

    /// <inheritdoc/>
    public int Count => variables.Count;

    /// <inheritdoc/>
    public IEnumerator<BooleanExpression> GetEnumerator() => variables.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

#pragma warning disable CS1591
    public void Deconstruct(out BooleanExpression a, out BooleanExpression b) { Check(2); a = variables[0]; b = variables[1]; }
    public void Deconstruct(out BooleanExpression a, out BooleanExpression b, out BooleanExpression c) { Check(3); a = variables[0]; b = variables[1]; c = variables[2]; }
    public void Deconstruct(out BooleanExpression a, out BooleanExpression b, out BooleanExpression c, out BooleanExpression d) { Check(4); a = variables[0]; b = variables[1]; c = variables[2]; d = variables[3]; }
    public void Deconstruct(out BooleanExpression a, out BooleanExpression b, out BooleanExpression c, out BooleanExpression d, out BooleanExpression e) { Check(5); a = variables[0]; b = variables[1]; c = variables[2]; d = variables[3]; e = variables[4]; }
#pragma warning restore CS1591

    private void Check(int n)
    {
        if (variables.Count != n)
        {
            throw new InvalidOperationException($"Cannot deconstruct {variables.Count} variables into {n}.");
        }
    }
}
