using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Optics;

/// <summary>
/// A Stokes vector $(S_0, S_1, S_2, S_3)$, also of partly polarised light; $S_3 &gt; 0$ is right circular. Values with
/// $S_1^2 + S_2^2 + S_3^2 &gt; S_0^2$ are refused where this can be decided.
/// </summary>
public sealed record StokesVector
{
    /// <summary>A Stokes vector.</summary>
    public StokesVector(Expression s0, Expression s1, Expression s2, Expression s3)
    {
        OpticsMath.NotNegative(s0, nameof(s0));
        ArgumentNullException.ThrowIfNull(s1);
        ArgumentNullException.ThrowIfNull(s2);
        ArgumentNullException.ThrowIfNull(s3);
        var rest = (OpticsMath.Square(s0) - OpticsMath.Square(s1) - OpticsMath.Square(s2) - OpticsMath.Square(s3)).Tidy();
        if (OpticsMath.Sign(rest) is -1)
        {
            throw new ArgumentException("The polarised part is larger than the intensity.", nameof(s0));
        }

        (S0, S1, S2, S3) = (s0, s1, s2, s3);
    }

    /// <summary>The intensity.</summary>
    public Expression S0 { get; }

    /// <summary>Horizontal against vertical.</summary>
    public Expression S1 { get; }

    /// <summary>$+45^\circ$ against $-45^\circ$.</summary>
    public Expression S2 { get; }

    /// <summary>Right against left circular.</summary>
    public Expression S3 { get; }

    /// <summary>Natural light of the intensity $I$.</summary>
    public static StokesVector Unpolarised(Expression intensity) => new(intensity, 0, 0, 0);

    /// <summary>$\sqrt{S_1^2 + S_2^2 + S_3^2}/S_0$.</summary>
    public Expression DegreeOfPolarisation => OpticsMath.IsZero(S0)
        ? throw new InvalidOperationException("Without light there is no degree of polarisation.")
        : (Expression.Sqrt((OpticsMath.Square(S1) + OpticsMath.Square(S2) + OpticsMath.Square(S3)).Tidy()) / S0).Tidy();

    /// <summary>The light behind the element.</summary>
    public StokesVector Through(MuellerMatrix element)
    {
        ArgumentNullException.ThrowIfNull(element);
        Expression Row(int i) =>
            OpticsMath.Clean((element[i, 0] * S0) + (element[i, 1] * S1) + (element[i, 2] * S2) + (element[i, 3] * S3));
        return new(Row(0), Row(1), Row(2), Row(3));
    }
}

/// <summary>A Mueller matrix; <c>a.Then(b)</c> passes $a$ first, so a stack of polarisers is a product.</summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain angle is in radians.</remarks>
public sealed record MuellerMatrix
{
    private readonly ImmutableArray<Expression> _entries;

    private MuellerMatrix(Func<int, int, Expression> entry) =>
        _entries = [.. Enumerable.Range(0, 16).Select(k => OpticsMath.Clean(entry(k / 4, k % 4)))];

    /// <summary>The entry in row and column, counted from zero.</summary>
    public Expression this[int row, int column]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(row);
            ArgumentOutOfRangeException.ThrowIfNegative(column);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(row, 3);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(column, 3);
            return _entries[(4 * row) + column];
        }
    }

    /// <summary>No element.</summary>
    public static MuellerMatrix Identity => new((i, j) => i == j ? 1 : 0);

    /// <summary>
    /// The Mueller matrix of a Jones matrix: $M_{ij} = \tfrac12\operatorname{tr}(\sigma_i J\sigma_j J^\dagger)$ with the
    /// Pauli matrices in the order of the Stokes parameters.
    /// </summary>
    public static MuellerMatrix From(JonesMatrix jones)
    {
        ArgumentNullException.ThrowIfNull(jones);
        var zero = OpticsMath.Real(0);
        var one = OpticsMath.Real(1);
        var minus = OpticsMath.Real(-1);
        var sigma = new[]
        {
            new JonesMatrix(one, zero, zero, one),
            new JonesMatrix(one, zero, zero, minus),
            new JonesMatrix(zero, one, one, zero),
            new JonesMatrix(zero, new ComplexExpression(0, 1), new ComplexExpression(0, -1), zero),
        };
        var adjoint = new JonesMatrix(OpticsMath.Conjugate(jones.M11), OpticsMath.Conjugate(jones.M21),
            OpticsMath.Conjugate(jones.M12), OpticsMath.Conjugate(jones.M22));
        var right = sigma.Select(s => jones * s * adjoint).ToArray();
        return new MuellerMatrix((i, j) =>
        {
            var product = sigma[i] * right[j];
            return (product.M11 + product.M22).Real / 2;
        });
    }

    /// <summary>An ideal linear polariser with the axis at $\theta$.</summary>
    public static MuellerMatrix Polariser(Si<AngleKind> angle) => From(JonesMatrix.Polariser(angle));

    /// <summary>A rotation of the polarisation by $\theta$.</summary>
    public static MuellerMatrix Rotator(Si<AngleKind> angle) => From(JonesMatrix.Rotator(angle));

    /// <summary>A wave plate with the retardance $\delta$ and the fast axis at $\theta$.</summary>
    public static MuellerMatrix Retarder(Si<AngleKind> retardance, Si<AngleKind> axis) => From(JonesMatrix.Retarder(retardance, axis));

    /// <summary>A depolariser that keeps the fraction $p$ of the polarisation; no Jones matrix does this.</summary>
    public static MuellerMatrix Depolariser(Expression kept)
    {
        OpticsMath.NotNegative(kept, nameof(kept));
        if (OpticsMath.Sign((kept - 1).Tidy()) is 1)
        {
            throw new ArgumentOutOfRangeException(nameof(kept), "The kept fraction is at most one.");
        }

        return new((i, j) => i != j ? 0 : i == 0 ? 1 : kept);
    }

    /// <summary>This element followed by <paramref name="next"/>.</summary>
    public MuellerMatrix Then(MuellerMatrix next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return next * this;
    }

    /// <summary>The matrix product; the right element is passed first.</summary>
    public static MuellerMatrix operator *(MuellerMatrix left, MuellerMatrix right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new((i, j) => (left[i, 0] * right[0, j]) + (left[i, 1] * right[1, j]) + (left[i, 2] * right[2, j]) + (left[i, 3] * right[3, j]));
    }

    /// <summary>The same as <c>left * right</c>.</summary>
    public static MuellerMatrix Multiply(MuellerMatrix left, MuellerMatrix right) => left * right;

    /// <summary>The 4 by 4 matrix.</summary>
    public Matrix ToMatrix()
    {
        var entries = new Expression[4, 4];
        for (int k = 0; k < 16; k++)
        {
            entries[k / 4, k % 4] = _entries[k];
        }

        return new Matrix(entries);
    }

    /// <summary>Entry by entry.</summary>
    public bool Equals(MuellerMatrix? other) => other is not null && _entries.SequenceEqual(other._entries);

    /// <inheritdoc/>
    public override int GetHashCode() => _entries.Aggregate(0, HashCode.Combine);
}
