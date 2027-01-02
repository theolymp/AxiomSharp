#nullable enable
using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// A member of an indexed family with symbolic indices, $a_i$ or $a_{i,j+1}$: <c>a[i]</c> for a family
/// <c>var a = scope.Indexed("a")</c> and a variable <c>i</c>. It stands for the member $a_k$ once the indices are
/// integers: substituting <c>i = 3</c> (<c>Substitute</c>, <c>Evaluate</c>, simplification) collapses it to the
/// member variable <c>a[3]</c>, the same object as a constant index gives.
/// </summary>
public sealed partial record IndexedExpression : Expression
{
    internal IndexedExpression(SymbolScope.IndexedFamily family, ImmutableArray<Expression> indices)
    {
        Family = family;
        Indices = indices;
    }

    /// <summary>The family the member belongs to.</summary>
    public SymbolScope.IndexedFamily Family { get; }

    /// <summary>The (symbolic) indices.</summary>
    public ImmutableArray<Expression> Indices { get; }

    /// <summary>Evaluates the indices to integers and the member they select.</summary>
    /// <exception cref="ArgumentException">An index does not evaluate to an integer.</exception>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        var values = new Expression[Indices.Length];
        for (int i = 0; i < values.Length; i++)
        {
            var v = Indices[i].Evaluate(variables);
            if (!v.IsInteger)
            {
                throw new ArgumentException($"The index {Indices[i]} of {this} is {v}, not an integer.");
            }

            values[i] = v;
        }
        return Family.Of(values).Evaluate(variables);
    }

    // the member of the family with its bound; exact indices are required as above
    internal override Ball EvaluateBall(in BallState state)
    {
        var values = new Expression[Indices.Length];
        for (int i = 0; i < values.Length; i++)
        {
            var v = Indices[i].Evaluate(state.Variables);
            if (!v.IsInteger)
            {
                return Ball.Exact(Evaluate(state.Variables));
            }

            values[i] = v;
        }

        return BallEvaluator.Child(Family.Of(values), state);
    }

    /// <summary>The variables of the indices.</summary>
    public override ImmutableHashSet<string> GetVariables()
        => Indices.Aggregate(ImmutableHashSet<string>.Empty, (s, e) => s.Union(e.GetVariables()));

    /// <summary>Always <c>false</c>: the member is a variable whatever its indices.</summary>
    public override bool IsConstant => false;

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => Family.Of([.. Indices.Select(e => e.Simplify())]);

    /// <inheritdoc/>
    public override IReadOnlyList<Expression> GetChildren() => Indices;

    /// <summary>The member with the new indices: integer constants give the member variable.</summary>
    public override Expression WithChildren(IReadOnlyList<Expression> children) => Family.Of(children);

    /// <summary>Calls <see cref="IExpressionVisitor{T}.VisitIndexed"/>.</summary>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        return visitor.VisitIndexed(this);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"{Family.Name}[{string.Join(", ", Indices.Select(e => e.ToString(format, formatProvider)))}]";

    /// <inheritdoc/>
    public bool Equals(IndexedExpression? other)
        => other is not null && ReferenceEquals(Family, other.Family) && Indices.SequenceEqual(other.Indices);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(Family);
        foreach (var e in Indices)
        {
            h.Add(e);
        }

        return h.ToHashCode();
    }
}
