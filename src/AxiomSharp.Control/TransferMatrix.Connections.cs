using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

public sealed partial class TransferMatrix : IEquatable<TransferMatrix>
{
    /// <summary>The matrix with the given entries, indexed <c>[output, input]</c>.</summary>
    /// <exception cref="ArgumentException">The matrix is empty or an entry is <c>null</c>.</exception>
    public static TransferMatrix Of(TransferFunction[,] entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Length == 0)
        {
            throw new ArgumentException("A transfer matrix needs at least one output and one input.", nameof(entries));
        }

        foreach (var e in entries)
        {
            if (e is null)
            {
                throw new ArgumentException("No entry may be null.", nameof(entries));
            }
        }

        return new TransferMatrix((TransferFunction[,])entries.Clone());
    }

    /// <summary>The static identity $I_n$ (each input passed to the output of the same index).</summary>
    public static TransferMatrix Identity(int size)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        return Build(size, size, (i, j) => TransferFunction.Gain(i == j ? Rational.One : Rational.Zero));
    }

    /// <summary>
    /// The distinct finite poles of the matrix, each with its multiplicity, from <see cref="SmithMcMillan"/>. They can differ in multiplicity from the poles of the
    /// entries taken together.
    /// </summary>
    public ImmutableArray<PolynomialRoot> Poles => SmithMcMillan().Poles;

    /// <summary>
    /// The distinct finite transmission zeros, each with its multiplicity, from <see cref="SmithMcMillan"/>: points where the rank of $G(s)$ drops below its normal
    /// rank. They need not be zeros of any entry.
    /// </summary>
    public ImmutableArray<PolynomialRoot> TransmissionZeros => SmithMcMillan().Zeros;

    /// <summary>The parallel connection $G + H$ (same inputs, outputs added).</summary>
    /// <exception cref="ArgumentException">The sizes differ.</exception>
    public static TransferMatrix operator +(TransferMatrix g, TransferMatrix h)
    {
        SameSize(g, h);
        return Build(g.Rows, g.Columns, (i, j) => g[i, j] + h[i, j]);
    }

    /// <summary>The difference $G - H$.</summary>
    /// <exception cref="ArgumentException">The sizes differ.</exception>
    public static TransferMatrix operator -(TransferMatrix g, TransferMatrix h)
    {
        SameSize(g, h);
        return Build(g.Rows, g.Columns, (i, j) => g[i, j] - h[i, j]);
    }

    /// <summary>The negative $-G$.</summary>
    public static TransferMatrix operator -(TransferMatrix g)
    {
        ArgumentNullException.ThrowIfNull(g);
        return Build(g.Rows, g.Columns, (i, j) => -g[i, j]);
    }

    /// <summary>
    /// The series connection $G\,H$: the signal passes $H$ first and then $G$, so $H$ must have as many outputs as $G$ has inputs.
    /// The order matters.
    /// </summary>
    /// <exception cref="ArgumentException">The sizes do not fit.</exception>
    public static TransferMatrix operator *(TransferMatrix g, TransferMatrix h)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(h);
        if (g.Columns != h.Rows)
        {
            throw new ArgumentException($"A series connection needs as many outputs of the first system ({h.Rows}) as inputs of the second ({g.Columns}).", nameof(h));
        }

        using (Steps.Suppress())
        {
            return Build(g.Rows, h.Columns, (i, j) =>
            {
                var sum = TransferFunction.Gain(Rational.Zero);
                for (int k = 0; k < g.Columns; k++)
                {
                    sum += g[i, k] * h[k, j];
                }

                return sum;
            });
        }
    }

    /// <summary>The matrix with every entry multiplied by the static gain $k$.</summary>
    public static TransferMatrix operator *(Rational k, TransferMatrix g)
    {
        ArgumentNullException.ThrowIfNull(g);
        return Build(g.Rows, g.Columns, (i, j) => k * g[i, j]);
    }

    /// <summary>The matrix with every entry multiplied by the static gain $k$.</summary>
    public static TransferMatrix operator *(TransferMatrix g, Rational k) => k * g;

    /// <summary>
    /// The closed loop with the forward path $G$ ($p \times m$) and the feedback path <paramref name="h"/> ($m \times p$):
    /// $(I + GH)^{-1}G$ for negative feedback (default), $(I - GH)^{-1}G$ for positive feedback, computed exactly by elimination over $\mathbb{Q}(s)$.
    /// </summary>
    /// <param name="h">The feedback path; omit it for unity feedback, which needs a square $G$.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    /// <exception cref="ArgumentException">The sizes do not fit.</exception>
    /// <exception cref="InvalidOperationException">$\det(I \pm GH)$ is identically zero: the loop has no solution.</exception>
    public TransferMatrix Feedback(TransferMatrix? h = null, bool positive = false)
    {
        if (h is null && Rows != Columns)
        {
            throw new ArgumentException("Unity feedback needs as many outputs as inputs.", nameof(h));
        }

        h ??= Identity(Rows);
        if (h.Rows != Columns || h.Columns != Rows)
        {
            throw new ArgumentException($"The feedback path must be {Columns} by {Rows}.", nameof(h));
        }

        Steps.AddFormula("Closed loop", positive ? @"(I - G H)^{-1} G" : @"(I + G H)^{-1} G");
        using (Steps.Suppress())
        {
            var loop = this * h;
            var left = Identity(Rows) + (positive ? -loop : loop);
            return new TransferMatrix(Solve(left._g, _g));
        }
    }

    /// <inheritdoc />
    public bool Equals(TransferMatrix? other)
    {
        if (other is null || other.Rows != Rows || other.Columns != Columns)
        {
            return false;
        }

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                if (_g[i, j] != other._g[i, j])
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as TransferMatrix);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Rows);
        hash.Add(Columns);
        foreach (var e in _g)
        {
            hash.Add(e);
        }

        return hash.ToHashCode();
    }

    /// <summary>Equality of size and entries.</summary>
    public static bool operator ==(TransferMatrix? a, TransferMatrix? b) => a is null ? b is null : a.Equals(b);

    /// <summary>Negation of <c>==</c>.</summary>
    public static bool operator !=(TransferMatrix? a, TransferMatrix? b) => !(a == b);

    // X with a X = b, by Gauss-Jordan elimination over Q(s); both arrays stay unchanged
    private static TransferFunction[,] Solve(TransferFunction[,] a, TransferFunction[,] b)
    {
        int n = a.GetLength(0), m = b.GetLength(1);
        var l = (TransferFunction[,])a.Clone();
        var r = (TransferFunction[,])b.Clone();
        for (int k = 0; k < n; k++)
        {
            int pivot = k;
            while (pivot < n && l[pivot, k].Numerator.IsZero)
            {
                pivot++;
            }

            if (pivot == n)
            {
                throw new InvalidOperationException("det(I + G H) (or det(I - G H) for positive feedback) is identically zero: the feedback loop is not well posed.");
            }

            for (int j = 0; j < n; j++)
            {
                (l[k, j], l[pivot, j]) = (l[pivot, j], l[k, j]);
            }

            for (int j = 0; j < m; j++)
            {
                (r[k, j], r[pivot, j]) = (r[pivot, j], r[k, j]);
            }

            var p = l[k, k];
            for (int j = k; j < n; j++)
            {
                l[k, j] /= p;
            }

            for (int j = 0; j < m; j++)
            {
                r[k, j] /= p;
            }

            for (int i = 0; i < n; i++)
            {
                var f = l[i, k];
                if (i == k || f.Numerator.IsZero)
                {
                    continue;
                }

                for (int j = k; j < n; j++)
                {
                    l[i, j] -= f * l[k, j];
                }

                for (int j = 0; j < m; j++)
                {
                    r[i, j] -= f * r[k, j];
                }
            }
        }

        return r;
    }

    private static TransferMatrix Build(int rows, int columns, Func<int, int, TransferFunction> entry)
    {
        var e = new TransferFunction[rows, columns];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                e[i, j] = entry(i, j);
            }
        }

        return new TransferMatrix(e);
    }

    private static void SameSize(TransferMatrix g, TransferMatrix h)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(h);
        if (g.Rows != h.Rows || g.Columns != h.Columns)
        {
            throw new ArgumentException($"A parallel connection needs equal sizes, not {g.Rows}x{g.Columns} and {h.Rows}x{h.Columns}.", nameof(h));
        }
    }
}
