using System.Runtime.InteropServices;
using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>A reduced lattice basis (rows) with the unimodular matrix $U$ such that reduced $=U\cdot$ input.</summary>
public sealed partial record ReducedLattice(ImmutableArray<ImmutableArray<Rational>> Basis, ImmutableArray<ImmutableArray<BigInteger>> Transform);

/// <summary>A candidate integer relation $\sum c_iv_i\approx0$; <see cref="IsExact"/> if the sum is exactly zero.</summary>
public sealed partial record IntegerRelation(ImmutableArray<BigInteger> Coefficients, Rational Residual)
{
    /// <summary>Whether $\sum c_iv_i=0$ for the given rationals. It says nothing about numbers these rationals only approximate.</summary>
    public bool IsExact => Residual.IsZero;
}

/// <summary>
/// Lenstra–Lenstra–Lovász reduction in exact integer arithmetic: size reduction $|\mu_{ij}|\le\tfrac12$ and the Lovász condition
/// $\|b_i^*\|^2\ge(\delta-\mu_{i,i-1}^2)\|b_{i-1}^*\|^2$.
/// </summary>
/// <remarks>Cost grows with the fifth power of the dimension and the entry size; practical up to some 40 dimensions.</remarks>
public static class LatticeReduction
{
    /// <summary>Reduces linearly independent basis vectors (rows) with $\delta=3/4$ or the given $\tfrac14&lt;\delta\le1$.</summary>
    /// <exception cref="ArgumentException">The rows differ in length or are linearly dependent.</exception>
    public static ReducedLattice Lll(IReadOnlyList<IReadOnlyList<Rational>> basis, Rational? delta = null)
    {
        ArgumentNullException.ThrowIfNull(basis);
        var d = delta ?? new Rational(3, 4);
        if (d <= new Rational(1, 4) || d > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), "delta must lie in (1/4, 1].");
        }

        if (basis.Count == 0)
        {
            return new ReducedLattice([], []);
        }

        var length = basis[0].Count;
        BigInteger scale = 1;
        foreach (var row in basis)
        {
            if (row.Count != length)
            {
                throw new ArgumentException("All basis vectors need the same length.", nameof(basis));
            }

            foreach (var x in row)
            {
                scale = scale / BigInteger.GreatestCommonDivisor(scale, x.Denominator) * x.Denominator;
            }
        }

        var b = basis.Select(row => row.Select(x => x.Numerator * (scale / x.Denominator)).ToArray()).ToArray();
        var u = Reduce(b, null, d.Numerator, d.Denominator);
        return new ReducedLattice(ImmutableCollectionsMarshal.AsImmutableArray(Array.ConvertAll(b, row => ImmutableCollectionsMarshal.AsImmutableArray(Array.ConvertAll(row, x => new Rational(x, scale))))),
            ImmutableCollectionsMarshal.AsImmutableArray(Array.ConvertAll(u, ImmutableCollectionsMarshal.AsImmutableArray)));
    }

    /// <summary>
    /// Small integers $c_i$ with $\sum c_iv_i\approx0$ to $10^{-\text{digits}}$, found by reducing the lattice with rows
    /// $(e_i,\;\mathrm{round}(10^{\text{digits}}v_i))$. The result is a <b>candidate</b> unless <see cref="IntegerRelation.IsExact"/>
    /// holds. Only the rows of the reduced basis are examined: <c>null</c> means that none of them satisfies
    /// $|\sum c_iv_i|\le10^{-\text{digits}}\sum|c_i|$ with $\max|c_i|$ within the bound, and it is no proof that no relation exists.
    /// </summary>
    /// <param name="values">Rational approximations, accurate to more than <paramref name="digits"/> decimals.</param>
    /// <param name="digits">Number of decimals that are used.</param>
    /// <param name="maxCoefficient">Largest coefficient accepted; default $10^{\text{digits}/n}$, above which relations exist by chance.</param>
    public static IntegerRelation? FindIntegerRelation(IReadOnlyList<Rational> values, int digits, BigInteger? maxCoefficient = null)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfZero(values.Count);
        var n = values.Count;
        var bound = maxCoefficient ?? BigInteger.Pow(10, Math.Max(1, digits / n));
        var weight = BigInteger.Pow(10, digits);
        var b = new BigInteger[n][];
        for (var i = 0; i < n; i++)
        {
            b[i] = new BigInteger[n + 1];
            b[i][i] = 1;
            b[i][n] = Rational.Round(values[i] * new Rational(weight)).Numerator;
        }

        Reduce(b, null, 3, 4);
        var tolerance = new Rational(1, weight);
        foreach (var row in b)
        {
            var c = row[..n];
            var size = c.Aggregate(BigInteger.Zero, (s, x) => s + BigInteger.Abs(x));
            var residual = Rational.Zero;
            for (var i = 0; i < n; i++)
            {
                residual += new Rational(c[i]) * values[i];
            }

            var magnitude = residual < Rational.Zero ? -residual : residual;
            if (!size.IsZero && c.All(x => BigInteger.Abs(x) <= bound) && magnitude <= tolerance * new Rational(size))
            {
                return new IntegerRelation(ImmutableCollectionsMarshal.AsImmutableArray(c), residual);
            }
        }

        return null;
    }

    // Integral LLL (de Weger) on the rows of b for the inner product sum w_i x_i y_i; returns the transformation.
    internal static BigInteger[][] Reduce(BigInteger[][] b, BigInteger[]? weights, BigInteger deltaNum, BigInteger deltaDen)
    {
        var n = b.Length;
        var u = new BigInteger[n][];
        for (var i = 0; i < n; i++)
        {
            u[i] = new BigInteger[n];
            u[i][i] = 1;
        }

        BigInteger Dot(BigInteger[] x, BigInteger[] y)
        {
            BigInteger s = 0;
            for (var i = 0; i < x.Length; i++)
            {
                s += weights is null ? x[i] * y[i] : weights[i] * x[i] * y[i];
            }

            return s;
        }

        // d[i] = Gram determinant of the first i vectors, lambda[k][j] = d[j+1] mu[k][j].
        var d = new BigInteger[n + 1];
        var lambda = new BigInteger[n][];
        d[0] = 1;
        for (var k = 0; k < n; k++)
        {
            lambda[k] = new BigInteger[n];
        }

        for (var k = 0; k < n; k++)
        {
            for (var j = 0; j <= k; j++)
            {
                var v = Dot(b[k], b[j]);
                for (var i = 0; i < j; i++)
                {
                    v = (d[i + 1] * v - lambda[k][i] * lambda[j][i]) / d[i];
                }

                if (j < k)
                {
                    lambda[k][j] = v;
                }
                else
                {
                    d[k + 1] = v;
                }
            }

            if (d[k + 1].IsZero)
            {
                throw new ArgumentException("The basis vectors are linearly dependent.", nameof(b));
            }
        }

        void SizeReduce(int k, int l)
        {
            if (2 * BigInteger.Abs(lambda[k][l]) <= d[l + 1])
            {
                return;
            }

            var twice = 2 * lambda[k][l] + d[l + 1];
            var q = BigInteger.DivRem(twice, 2 * d[l + 1], out var rem);
            if (rem.Sign < 0)
            {
                q--;
            }

            for (var i = 0; i < b[k].Length; i++)
            {
                b[k][i] -= q * b[l][i];
            }

            for (var i = 0; i < n; i++)
            {
                u[k][i] -= q * u[l][i];
            }

            lambda[k][l] -= q * d[l + 1];
            for (var i = 0; i < l; i++)
            {
                lambda[k][i] -= q * lambda[l][i];
            }
        }

        var current = 1;
        while (current < n)
        {
            var k = current;
            SizeReduce(k, k - 1);
            var l = lambda[k][k - 1];
            if (deltaDen * (d[k + 1] * d[k - 1] + l * l) < deltaNum * d[k] * d[k])
            {
                (b[k], b[k - 1]) = (b[k - 1], b[k]);
                (u[k], u[k - 1]) = (u[k - 1], u[k]);
                for (var j = 0; j < k - 1; j++)
                {
                    (lambda[k][j], lambda[k - 1][j]) = (lambda[k - 1][j], lambda[k][j]);
                }

                var updated = (d[k - 1] * d[k + 1] + l * l) / d[k];
                for (var i = k + 1; i < n; i++)
                {
                    var t = lambda[i][k];
                    lambda[i][k] = (d[k + 1] * lambda[i][k - 1] - l * t) / d[k];
                    lambda[i][k - 1] = (updated * t + l * lambda[i][k]) / d[k + 1];
                }

                d[k] = updated;
                current = Math.Max(1, k - 1);
                continue;
            }

            for (var j = k - 2; j >= 0; j--)
            {
                SizeReduce(k, j);
            }

            current++;
        }

        return u;
    }
}
