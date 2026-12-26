using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>
/// The integer elimination kernels against Gauss-Jordan elimination in rationals written out here: reduced row echelon
/// forms, pivots and determinants are unique, so both have to agree exactly.
/// </summary>
public class ExactEliminationTests
{
    private static (Rational[] Form, List<int> Pivots, Rational Det) Reference(Rational[] source, int rows, int cols, int pivotCols)
    {
        var a = (Rational[])source.Clone();
        var pivots = new List<int>();
        var det = Rational.One;
        for (int c = 0, r = 0; c < pivotCols && r < rows; c++)
        {
            int p = r;
            while (p < rows && a[p * cols + c] == Rational.Zero)
            {
                p++;
            }

            if (p == rows)
            {
                continue;
            }

            if (p != r)
            {
                for (int k = 0; k < cols; k++)
                {
                    (a[r * cols + k], a[p * cols + k]) = (a[p * cols + k], a[r * cols + k]);
                }

                det = -det;
            }

            var pivot = a[r * cols + c];
            det *= pivot;
            for (int k = 0; k < cols; k++)
            {
                a[r * cols + k] /= pivot;
            }

            for (int i = 0; i < rows; i++)
            {
                var factor = a[i * cols + c];
                if (i != r && factor != Rational.Zero)
                {
                    for (int k = 0; k < cols; k++)
                    {
                        a[i * cols + k] -= factor * a[r * cols + k];
                    }
                }
            }

            pivots.Add(c);
            r++;
        }

        return (a, pivots, rows == pivotCols && pivots.Count == rows ? det : Rational.Zero);
    }

    private static BigInteger Signed(Random random, int bits)
    {
        var bytes = new byte[bits / 8 + 1];
        random.NextBytes(bytes);
        var v = (new BigInteger(bytes, isUnsigned: true) % (BigInteger.One << bits)) | (BigInteger.One << (bits - 1));
        return random.Next(2) == 0 ? v : -v;
    }

    // small integers, fractions, large integers, large shared denominators, mixed sizes with many zeros
    private static Func<Rational> Entries(Random random, int kind)
    {
        var shared = BigInteger.Abs(Signed(random, 120));
        return () => kind switch
        {
            0 => new Rational(random.Next(-9, 10)),
            1 => new Rational(random.Next(-99, 100), random.Next(1, 13)),
            2 => new Rational(Signed(random, 100)),
            3 => new Rational(Signed(random, 90), shared),
            _ => random.Next(3) == 0 ? Rational.Zero : new Rational(Signed(random, random.Next(2) == 0 ? 3 : 200), random.Next(1, 30)),
        };
    }

    // a random matrix, made rank deficient, given zero rows or a zero leading column in some rounds
    private static Rational[] Random(Random random, Func<Rational> entry, int rows, int cols, int round)
    {
        var a = new Rational[rows * cols];
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = entry();
        }

        if (round % 4 == 1 && rows > 2)
        {
            for (int k = 0; k < cols; k++)
            {
                a[(rows - 1) * cols + k] = new Rational(3) * a[k] - new Rational(1, 2) * a[cols + k];
            }
        }

        if (round % 4 == 2)
        {
            a.AsSpan(random.Next(rows) * cols, cols).Fill(Rational.Zero);
        }

        if (round % 4 == 3)
        {
            for (int i = 0; i < rows; i++)
            {
                a[i * cols] = Rational.Zero;
                if (cols > 3)
                {
                    a[i * cols + 2] = new Rational(2) * a[i * cols + 1];
                }
            }
        }

        return a;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Fraction_free_elimination_agrees_with_rational_elimination(int kind)
    {
        var random = new Random(31 + kind);
        var entry = Entries(random, kind);
        int applied = 0;
        for (int round = 0; round < 40; round++)
        {
            int rows = random.Next(1, 9), cols = round % 2 == 0 ? rows : random.Next(1, 9);
            int extra = round % 3 == 0 ? random.Next(1, 4) : 0;
            var a = Random(random, entry, rows, cols + extra, round);
            var expected = Reference(a, rows, cols + extra, cols);
            foreach (bool full in new[] { false, true })
            {
                var actual = (Rational[])a.Clone();
                var pivots = new List<int>();
                if (!FractionFreeElimination.TryRun(actual, rows, cols + extra, cols, full, pivots, out var det))
                {
                    Assert.Equal(a, actual);
                    continue;
                }

                applied++;
                Assert.Equal(expected.Pivots, pivots);
                Assert.Equal(expected.Det, det);
                if (full)
                {
                    // below the pivot rows the right-hand sides keep residuals that depend on the row order
                    int rank = pivots.Count;
                    Assert.Equal(expected.Form.AsSpan(0, rank * (cols + extra)).ToArray(), actual.AsSpan(0, rank * (cols + extra)).ToArray());
                    for (int i = rank; i < rows; i++)
                    {
                        for (int k = 0; k < cols + extra; k++)
                        {
                            Assert.Equal(expected.Form[i * (cols + extra) + k] == Rational.Zero, actual[i * (cols + extra) + k] == Rational.Zero);
                        }
                    }
                }
            }
        }

        Assert.True(applied > 20);
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(2, 12)]
    [InlineData(3, 9)]
    [InlineData(4, 10)]
    public void Matrix_members_agree_with_rational_elimination(int kind, int n)
    {
        var random = new Random(77 + kind);
        var entry = Entries(random, kind);
        for (int round = 0; round < 8; round++)
        {
            var a = Random(random, entry, n, n, round);
            var b = Random(random, entry, n, 1, 0);
            var matrix = Matrix<Rational>.Create(n, n, a);
            var symbolic = matrix.ToSymbolic();
            var (_, pivots, det) = Reference(a, n, n, n);

            Assert.Equal(det, matrix.Det);
            Assert.Equal(pivots.Count, matrix.Rank);
            Assert.Equal(Expression.Constant(det), LinearSystems.Determinant(symbolic));
            Assert.Equal(pivots.Count, LinearSystems.Rank(symbolic));

            var augmented = new Rational[n * (n + 1)];
            for (int i = 0; i < n; i++)
            {
                a.AsSpan(i * n, n).CopyTo(augmented.AsSpan(i * (n + 1)));
                augmented[i * (n + 1) + n] = b[i];
            }

            var (form, _, _) = Reference(augmented, n, n + 1, n);
            bool consistent = Enumerable.Range(pivots.Count, n - pivots.Count).All(i => form[i * (n + 1) + n] == Rational.Zero);
            var solution = matrix.Solve(new Vector<Rational>(b));
            var viaSystems = LinearSystems.Solve(symbolic, new Vector(b.Select(v => (Expression)Expression.Constant(v)).ToArray()));
            Assert.Equal(consistent, solution.IsConsistent);
            Assert.Equal(consistent, viaSystems.Kind != LinearSystemKind.Inconsistent);
            if (consistent)
            {
                for (int i = 0; i < pivots.Count; i++)
                {
                    Assert.Equal(form[i * (n + 1) + n], solution.Particular![pivots[i]]);
                    Assert.Equal(Expression.Constant(form[i * (n + 1) + n]), viaSystems.Particular![pivots[i]]);
                }
            }

            var inverse = matrix.TryInverse();
            Assert.Equal(pivots.Count == n, inverse is not null);
            if (inverse is not null)
            {
                Assert.Equal(Matrix<Rational>.Identity(n), matrix * inverse);
                Assert.Equal(inverse.ToSymbolic(), LinearSystems.Inverse(symbolic));
            }
        }
    }

    // the sizes around the threshold of the residues, entries of every size including beyond 256 primes
    [Theory]
    [InlineData(11, 100)]
    [InlineData(12, 4)]
    [InlineData(12, 100)]
    [InlineData(13, 61)]
    [InlineData(16, 300)]
    [InlineData(20, 100)]
    [InlineData(12, 1500)]
    [InlineData(64, 3)]
    public void Elimination_by_residues_agrees_with_rational_elimination(int n, int bits)
    {
        var random = new Random(n + bits);
        for (int round = 0; round < 4; round++)
        {
            const int extra = 3;
            int w = n + extra;
            var shared = BigInteger.Abs(Signed(random, 20));
            var a = new Rational[n * w];
            for (int i = 0; i < a.Length; i++)
            {
                a[i] = new Rational(Signed(random, bits), round == 3 ? shared : 1);
            }

            if (round == 1)
            {
                a.AsSpan(3 * w, w).Fill(Rational.Zero);   // a zero row
            }

            if (round == 2)
            {
                for (int k = 0; k < n; k++)
                {
                    a[2 * w + k] = a[k] - a[w + k];       // singular, with inconsistent right-hand sides
                }
            }

            var (form, expectedPivots, expectedDet) = Reference(a, n, w, n);
            var actual = (Rational[])a.Clone();
            var pivots = new List<int>();
            Assert.True(FractionFreeElimination.TryRun(actual, n, w, n, true, pivots, out var det));
            Assert.Equal(expectedPivots, pivots);
            Assert.Equal(expectedDet, det);
            Assert.Equal(form.AsSpan(0, pivots.Count * w).ToArray(), actual.AsSpan(0, pivots.Count * w).ToArray());

            var square = Matrix<Rational>.FromFunction(n, n, (i, k) => a[i * w + k]);
            Assert.Equal(expectedDet, square.Det);
            Assert.Equal(expectedPivots.Count, square.Rank);
            Assert.Equal(expectedPivots.Count, LinearSystems.Rank(square.ToSymbolic()));
            var wide = Matrix<Rational>.FromFunction(n, w, (i, k) => a[i * w + k]);
            Assert.Equal(Reference(a, n, w, w).Pivots.Count, wide.Rank);
        }
    }

    [Fact]
    public void Residues_solve_only_large_nonsingular_systems()
    {
        var random = new Random(5);
        BigInteger[] Entries(int n) => [.. Enumerable.Range(0, n * n).Select(_ => Signed(random, 200))];
        Assert.Null(ModularElimination.TrySolve(Entries(11), 11, 11));
        Assert.NotNull(ModularElimination.TrySolve(Entries(12), 12, 12));
        var singular = Entries(12);
        singular.AsSpan(12, 12).CopyTo(singular.AsSpan(24));
        Assert.Null(ModularElimination.TrySolve(singular, 12, 12));
        // a determinant divisible by the first prime 2^61 - 1 is left to the fraction-free elimination
        var divisible = new BigInteger[144];
        for (int i = 0; i < 12; i++)
        {
            divisible[i * 13] = i == 0 ? (BigInteger.One << 61) - 1 : Signed(random, 200);
        }

        Assert.Null(ModularElimination.TrySolve(divisible, 12, 12));
        var a = Matrix<Rational>.FromFunction(12, 12, (i, k) => new Rational(divisible[i * 12 + k]));
        Assert.Equal(12, a.Rank);
        Assert.Equal(new Rational(Enumerable.Range(0, 12).Aggregate(BigInteger.One, (p, i) => p * divisible[i * 13])), a.Det);
    }

    // the Hadamard bound is attained up to the sign by a matrix with orthogonal rows
    [Theory]
    [InlineData(60)]
    [InlineData(61)]
    [InlineData(122)]
    public void Determinants_of_maximal_size_are_recovered(int bits)
    {
        const int n = 16;
        var size = BigInteger.One << bits;
        var h = Matrix<BigInteger>.FromFunction(n, n, (i, k) => (BitOperations.PopCount((uint)(i & k)) & 1) == 0 ? size : -size);
        var expected = BigInteger.Pow(n, n / 2) * BigInteger.Pow(size, n);
        Assert.Equal(expected, BigInteger.Abs(h.Determinant()));
        Assert.Equal(new Rational(h.Determinant()), h.ToRational().Det);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(17)]
    public void Integer_determinants_agree_with_rational_elimination(int n)
    {
        var random = new Random(n);
        var entries = Enumerable.Range(0, n * n).Select(_ => Signed(random, 150)).ToArray();
        var det = Reference([.. entries.Select(x => new Rational(x))], n, n, n).Det;
        Assert.Equal(det, new Rational(Matrix<BigInteger>.Create(n, n, entries).Determinant()));
        Assert.Equal(det, new Rational((BigInteger)Matrix<Integer>.Create(n, n, [.. entries.Select(x => (Integer)x)]).Determinant()));
    }
}
