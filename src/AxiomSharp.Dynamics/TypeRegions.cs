namespace AxiomSharp.Dynamics;

/// <summary>The values of the letters for which a fixed point has one type.</summary>
public sealed class TypeRegion
{
    internal TypeRegion(FixedPointShape shape, FixedPointStability stability, Condition condition)
        => (Shape, Stability, Condition) = (shape, stability, condition);

    /// <summary>The geometric type there.</summary>
    public FixedPointShape Shape { get; }

    /// <summary>The stability there.</summary>
    public FixedPointStability Stability { get; }

    /// <summary>What the letters must satisfy, in addition to the conditions of the fixed point.</summary>
    public Condition Condition { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{Shape}, {Stability}: {Condition}";
}

public sealed partial class FixedPoint
{
    /// <summary>
    /// The regions of the letters with their types, by conditions on the trace $\tau$, the determinant $\Delta$ and the
    /// discriminant $\tau^2 - 4\Delta$ (two states) or on the derivative (one state). Regions that are proved empty are left out.
    /// </summary>
    /// <remarks>
    /// With three to six states only the region of asymptotic stability is returned, by the Hurwitz determinants; its shape
    /// is <see cref="FixedPointShape.Undecided"/>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The point has no linearisation or more than six states.</exception>
    public ImmutableArray<TypeRegion> Regions() => Regions(CancellationToken.None);

    /// <summary>
    /// The regions, with cancellation. They are conditions on the linearisation, not a search, so there is no partial result.
    /// </summary>
    /// <exception cref="InvalidOperationException">The point has no linearisation or more than six states.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public ImmutableArray<TypeRegion> Regions(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var budget = WorkBudget.Enter(new WorkBudget(null, cancellationToken));
        if (Jacobian is not { } jacobian || _system.Dimension > MaxDimension)
        {
            throw new InvalidOperationException($"The point {this} has no regions: {Reason}.");
        }

        var result = new List<TypeRegion>();
        using (Steps.Suppress())
        {
            int n = _system.Dimension;
            if (n == 1)
            {
                var d = jacobian[0, 0];
                Add(FixedPointShape.Node, FixedPointStability.AsymptoticallyStable, Is(d, RelationKind.Less));
                Add(FixedPointShape.Node, FixedPointStability.Unstable, Is(d, RelationKind.Greater));
                Add(FixedPointShape.Degenerate, FixedPointStability.Undecided, Is(d, RelationKind.Equal));
            }
            else if (n == 2)
            {
                PlaneRegions(Add);
            }
            else
            {
                var entries = new Expression[n, n];
                for (int r = 0; r < n; r++)
                {
                    for (int c = 0; c < n; c++)
                    {
                        entries[r, c] = jacobian[r, c];
                    }
                }

                var minors = Hurwitz.LeadingMinors(CharacteristicPolynomial(entries), Proof.Zero, Expression.Constant(Rational.One),
                    e => e is ConstantExpression { Value.IsZero: true }, (p, q) => p + q, (p, q) => p - q, (p, q) => p * q);
                Add(FixedPointShape.Undecided, FixedPointStability.AsymptoticallyStable,
                    minors.Aggregate(Condition.True, (all, m) => all & Is(Proof.Normal(m), RelationKind.Greater)));
            }
        }

        return [.. result];

        void Add(FixedPointShape shape, FixedPointStability stability, Condition condition)
        {
            if (!condition.Equals(Condition.False))
            {
                result.Add(new TypeRegion(shape, stability, condition));
            }
        }
    }

    private void PlaneRegions(Action<FixedPointShape, FixedPointStability, Condition> add)
    {
        var (t, d, disc) = (Trace!, Determinant!, Discriminant!);
        var positive = Is(d, RelationKind.Greater);
        add(FixedPointShape.Saddle, FixedPointStability.Unstable, Is(d, RelationKind.Less));
        foreach (var (shape, sign) in new[]
        {
            (FixedPointShape.Node, RelationKind.Greater),
            (FixedPointShape.Degenerate, RelationKind.Equal),
            (FixedPointShape.Focus, RelationKind.Less),
        })
        {
            // a negative discriminant implies a positive determinant
            var both = (sign == RelationKind.Less ? Condition.True : positive) & Is(disc, sign);
            if (positive.Equals(Condition.False))
            {
                both = Condition.False;
            }

            add(shape, FixedPointStability.AsymptoticallyStable, both & Is(t, RelationKind.Less));
            add(shape, FixedPointStability.Unstable, both & Is(t, RelationKind.Greater));
        }

        bool affine = _system.IsAffine(_system.Jacobian);
        add(affine ? FixedPointShape.Centre : FixedPointShape.LinearCentre,
            affine ? FixedPointStability.Stable : FixedPointStability.Undecided, positive & Is(t, RelationKind.Equal));
        var zero = Is(d, RelationKind.Equal);
        add(FixedPointShape.Degenerate, FixedPointStability.Unstable, zero & Is(t, RelationKind.Greater));
        add(FixedPointShape.Degenerate, FixedPointStability.Undecided, zero & Is(t, RelationKind.LessOrEqual));
    }

    // the relation "e ? 0", decided where the sign of e is proved
    private static Condition Is(Expression e, RelationKind kind)
    {
        if (Proof.Sign(e) is not { } sign)
        {
            return new Condition.Relation(e, kind, Proof.Zero);
        }

        bool holds = kind switch
        {
            RelationKind.Less => sign < 0,
            RelationKind.LessOrEqual => sign <= 0,
            RelationKind.Greater => sign > 0,
            _ => sign == 0,
        };
        return holds ? Condition.True : Condition.False;
    }
}
