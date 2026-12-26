using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class TransferMatrix
{
    /// <summary>
    /// A minimal state-space realization of a proper transfer matrix, exact: one companion block per input with the least common denominator of
    /// its column (or per output with that of its row, whichever needs fewer states), reduced by <see cref="StateSpace.MinimalRealization"/>.
    /// The number of states is the McMillan degree, and <see cref="StateSpace.ToTransferMatrix"/> gives the matrix back.
    /// </summary>
    /// <exception cref="ArgumentException">An entry is improper, or the companion blocks need more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The matrix is constant (a model without states).</exception>
    public StateSpace ToStateSpace()
    {
        foreach (var entry in _g)
        {
            if (!entry.IsProper)
            {
                throw new ArgumentException("An improper transfer function has no state-space realization.");
            }
        }

        var columns = CommonDenominators(byColumn: true);
        var rows = CommonDenominators(byColumn: false);
        bool byColumn = columns.Sum(p => p.Degree) <= rows.Sum(p => p.Degree);
        var denominators = byColumn ? columns : rows;
        int n = denominators.Sum(p => p.Degree);
        if (n == 0)
        {
            throw new NotSupportedException("A static gain has no states.");
        }

        RMat.CheckSize(n, "G", StateSpace.RealizationLimit);
        int other = byColumn ? Rows : Columns;
        var a = new Rational[n, n];
        var b = new Rational[n, denominators.Length];
        var c = new Rational[other, n];
        var d = new Rational[Rows, Columns];
        int offset = 0;
        for (int block = 0; block < denominators.Length; block++)
        {
            var den = denominators[block];
            int size = den.Degree;
            for (int i = 0; i < size; i++)
            {
                if (i + 1 < size)
                {
                    a[offset + i, offset + i + 1] = Rational.One;
                }

                a[offset + size - 1, offset + i] = -den[i];
            }

            if (size > 0)
            {
                b[offset + size - 1, block] = Rational.One;
            }

            for (int k = 0; k < other; k++)
            {
                var g = byColumn ? _g[k, block] : _g[block, k];
                var (gain, rest) = (g.Numerator * (den / g.Denominator)).DivRem(den);
                d[byColumn ? k : block, byColumn ? block : k] = gain.IsZero ? Rational.Zero : gain[0];
                for (int i = 0; i < size; i++)
                {
                    c[k, offset + i] = rest[i];
                }
            }

            offset += size;
        }

        // the realization by rows is the transpose of the one by columns for the transposed matrix
        var model = byColumn
            ? new StateSpace(RMat.ToMatrix(a), RMat.ToMatrix(b), RMat.ToMatrix(c), RMat.ToMatrix(d))
            : new StateSpace(RMat.ToMatrix(RMat.Transpose(a)), RMat.ToMatrix(RMat.Transpose(c)), RMat.ToMatrix(RMat.Transpose(b)), RMat.ToMatrix(d));
        return model.MinimalRealization();
    }

    private Polynomial<Rational>[] CommonDenominators(bool byColumn)
    {
        var result = new Polynomial<Rational>[byColumn ? Columns : Rows];
        for (int i = 0; i < result.Length; i++)
        {
            var common = Polynomial.Of(1);
            for (int k = 0; k < (byColumn ? Rows : Columns); k++)
            {
                var q = (byColumn ? _g[k, i] : _g[i, k]).Denominator;
                common = common / PolyMath.Gcd(common, q) * q;
            }

            result[i] = common.Scale(Rational.One / common[common.Degree]);
        }

        return result;
    }
}
