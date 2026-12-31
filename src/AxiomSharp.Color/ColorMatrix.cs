namespace AxiomSharp.Colors;

/// <summary>An exact 3×3 matrix between two colour coordinate systems.</summary>
public sealed class ColorMatrix : IEquatable<ColorMatrix>
{
    private readonly Rational[] m;
    private object? converted;
    private Entries<float>? single;
    private Entries<double>? twice;

    private ColorMatrix(Rational[] entries) => m = entries;

    /// <summary>Creates a matrix from its nine entries in row order.</summary>
    public static ColorMatrix FromRows(
        Rational a11, Rational a12, Rational a13,
        Rational a21, Rational a22, Rational a23,
        Rational a31, Rational a32, Rational a33)
        => new([a11, a12, a13, a21, a22, a23, a31, a32, a33]);

    /// <summary>The entry in row <paramref name="row"/> and column <paramref name="column"/> (both 0 to 2).</summary>
    public Rational this[int row, int column]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)row, 2u, nameof(row));
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)column, 2u, nameof(column));
            return m[3 * row + column];
        }
    }

    /// <summary>The determinant.</summary>
    public Rational Determinant => m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) + m[2] * (m[3] * m[7] - m[4] * m[6]);

    /// <summary>The exact inverse (adjugate divided by the determinant).</summary>
    /// <exception cref="InvalidOperationException">The matrix is singular.</exception>
    public ColorMatrix Inverse()
    {
        var d = Determinant;
        if (d == 0)
        {
            throw new InvalidOperationException("The colour matrix is singular.");
        }

        return new([
            (m[4] * m[8] - m[5] * m[7]) / d, (m[2] * m[7] - m[1] * m[8]) / d, (m[1] * m[5] - m[2] * m[4]) / d,
            (m[5] * m[6] - m[3] * m[8]) / d, (m[0] * m[8] - m[2] * m[6]) / d, (m[2] * m[3] - m[0] * m[5]) / d,
            (m[3] * m[7] - m[4] * m[6]) / d, (m[1] * m[6] - m[0] * m[7]) / d, (m[0] * m[4] - m[1] * m[3]) / d]);
    }

    /// <summary>The matrix product $AB$.</summary>
    public static ColorMatrix operator *(ColorMatrix a, ColorMatrix b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var r = new Rational[9];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                r[3 * i + j] = a.m[3 * i] * b.m[j] + a.m[3 * i + 1] * b.m[3 + j] + a.m[3 * i + 2] * b.m[6 + j];
            }
        }

        return new(r);
    }

    /// <summary>The product of the matrix and the column vector $(x, y, z)$.</summary>
    public (T X, T Y, T Z) Apply<T>(T x, T y, T z)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(x, y, z);
        return As<T>().Apply(x, y, z);
    }

    // converting rational entries costs: float and double each keep their own copy, other types share one slot
    // (a benign race only repeats the work)
    internal Entries<T> As<T>()
        where T : struct, INumber<T>
    {
        if (typeof(T) == typeof(float))
        {
            return (Entries<T>)(object)(single ??= new Entries<float>(this));
        }

        if (typeof(T) == typeof(double))
        {
            return (Entries<T>)(object)(twice ??= new Entries<double>(this));
        }

        if (converted is not Entries<T> entries)
        {
            converted = entries = new Entries<T>(this);
        }

        return entries;
    }

    /// <inheritdoc/>
    public bool Equals(ColorMatrix? other) => other is not null && m.AsSpan().SequenceEqual(other.m);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ColorMatrix);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[8]);

    /// <inheritdoc/>
    public override string ToString() => $"[[{m[0]}, {m[1]}, {m[2]}], [{m[3]}, {m[4]}, {m[5]}], [{m[6]}, {m[7]}, {m[8]}]]";

    // the entries converted to a number type once
    internal sealed class Entries<T>
        where T : struct, INumber<T>
    {
        private readonly T a, b, c, d, e, f, g, h, i;

        internal Entries(ColorMatrix s)
        {
            a = ColorMath<T>.From(s.m[0]);
            b = ColorMath<T>.From(s.m[1]);
            c = ColorMath<T>.From(s.m[2]);
            d = ColorMath<T>.From(s.m[3]);
            e = ColorMath<T>.From(s.m[4]);
            f = ColorMath<T>.From(s.m[5]);
            g = ColorMath<T>.From(s.m[6]);
            h = ColorMath<T>.From(s.m[7]);
            i = ColorMath<T>.From(s.m[8]);
        }

        internal (T X, T Y, T Z) Apply(T x, T y, T z) => (a * x + b * y + c * z, d * x + e * y + f * z, g * x + h * y + i * z);
    }
}
