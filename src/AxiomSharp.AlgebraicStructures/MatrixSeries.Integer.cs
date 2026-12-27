using System.Numerics;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures;

// integer kernels of the series: a matrix is kept as integers over one common denominator, so that no gcd is taken
// per operation
public static partial class MatrixSeries
{
    /// <summary>$A = M/d$ with an integer matrix $M$ and the least common denominator $d$.</summary>
    private static (BigInteger[,] Numerators, BigInteger Denominator) OverCommonDenominator(Matrix<Rational> a)
    {
        BigInteger common = 1;
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                common *= a[i, j].Denominator / BigInteger.GreatestCommonDivisor(common, a[i, j].Denominator);
            }
        }

        var m = new BigInteger[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                m[i, j] = a[i, j].Numerator * (common / a[i, j].Denominator);
            }
        }

        return (m, common);
    }

    private static BigInteger[,] Product(BigInteger[,] a, BigInteger[,] b)
    {
        int n = a.GetLength(0);
        var product = new BigInteger[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < n; k++)
            {
                if (a[i, k].IsZero)
                {
                    continue;
                }

                for (int j = 0; j < n; j++)
                {
                    product[i, j] += a[i, k] * b[k, j];
                }
            }
        }

        return product;
    }

    /// <summary>Divides every entry by $d \gt 0$, truncating: the error is below one unit per entry.</summary>
    private static BigInteger[,] Quotient(BigInteger[,] a, BigInteger d)
    {
        int rows = a.GetLength(0), columns = a.GetLength(1);
        var result = new BigInteger[rows, columns];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                result[i, j] = a[i, j] / d;
            }
        }

        return result;
    }

    private static void AddTo(BigInteger[,] sum, BigInteger[,] term)
    {
        for (int i = 0; i < sum.GetLength(0); i++)
        {
            for (int j = 0; j < sum.GetLength(1); j++)
            {
                sum[i, j] += term[i, j];
            }
        }
    }

    private static BigInteger LargestRowSum(BigInteger[,] a)
    {
        BigInteger norm = 0;
        for (int i = 0; i < a.GetLength(0); i++)
        {
            BigInteger sum = 0;
            for (int j = 0; j < a.GetLength(1); j++)
            {
                sum += BigInteger.Abs(a[i, j]);
            }

            norm = BigInteger.Max(norm, sum);
        }

        return norm;
    }

    private static Matrix<Rational> FromFixed(BigInteger[,] a, BigInteger denominator)
    {
        var result = new Rational[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < a.GetLength(0); i++)
        {
            for (int j = 0; j < a.GetLength(1); j++)
            {
                result[i, j] = new Rational(a[i, j], denominator);
            }
        }

        return new Matrix<Rational>(result);
    }

    /// <summary>
    /// Fraction-free (Bareiss) Gauss-Jordan elimination of an augmented integer matrix $[M \mid R]$ in place: afterwards the
    /// solution of $M X = R$ is $x_{ij} = a_{i,n+j} / a_{ii}$. Every intermediate integer is a minor of the input, so the
    /// numbers stay small. <c>false</c> if $M$ is singular.
    /// </summary>
    private static bool Eliminate(BigInteger[][] a)
    {
        int n = a.Length;
        BigInteger previous = 1;
        for (int k = 0; k < n; k++)
        {
            int pivot = k;
            while (pivot < n && a[pivot][k].IsZero)
            {
                pivot++;
            }

            if (pivot == n)
            {
                return false;
            }

            (a[k], a[pivot]) = (a[pivot], a[k]);
            for (int i = 0; i < n; i++)
            {
                if (i == k)
                {
                    continue;
                }

                var factor = a[i][k];
                for (int j = 0; j < a[i].Length; j++)
                {
                    a[i][j] = (a[k][k] * a[i][j] - factor * a[k][j]) / previous;
                }
            }

            previous = a[k][k];
        }

        return true;
    }
}
