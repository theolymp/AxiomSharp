using AxiomSharp.Core.Algebra;
using Poly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.LinearAlgebra;

public static partial class Decompositions
{
    // Eigenvalues (with multiplicity) of a matrix of a known shape; Vectors[k] belongs to Values[k], null if no basis is known.
    // The vectors are a basis where none of the Conditions vanishes.
    private sealed record StructuredSpectrum(List<Expression> Values, List<Expression[]>? Vectors)
    {
        public IReadOnlyList<Expression> Conditions { get; init; } = [];
    }

    // Recognises symbolic matrices of size >= 4 whose spectrum is given by a theorem, for every size; null for any other matrix.
    private static StructuredSpectrum? Structured(Matrix<Expression> a, EvaluationContext? context, bool vectors)
    {
        if (a.Rows < 4 || !a.IsSquare || Exact.TryRationals(a, context, out _))
        {
            return null;
        }

        var ring = PolynomialEntries(a);
        return (ring is { } r ? RankOneUpdate(a.Rows, r.Ring, r.Entries, vectors) : null)
            ?? Circulant(a, context, vectors)
            ?? TridiagonalToeplitz(a, context, vectors)
            ?? (ring is { } k ? Kronecker(k.Ring, k.Entries, context, vectors) : null);
    }

    private static EigenDecomposition StructuredDecomposition(StructuredSpectrum spectrum, List<Expression[]> vectors, EvaluationContext? context)
    {
        var values = spectrum.Values;
        int n = values.Count;
        var columns = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < n; k++)
            {
                columns[i, k] = vectors[k][i];
            }
        }

        // equal values can be written differently, as sums of cosines
        var groups = new List<List<int>>();
        for (int k = 0; k < n; k++)
        {
            var group = groups.Find(g => values[g[0]].Equals(values[k]) || Exact.IsZero((values[g[0]] - values[k]).Simplify(), context));
            if (group is null)
            {
                groups.Add([k]);
            }
            else
            {
                group.Add(k);
            }
        }

        var conditions = new List<Expression>();
        void Add(Expression e)
        {
            var c = Norm(e);
            if (c.GetVariables().Any(v => v != "i") && !conditions.Any(x => x.Equals(c) || IsZeroDeep(x + c)))
            {
                conditions.Add(c);
            }
        }

        foreach (var c in spectrum.Conditions)
        {
            Add(c);
        }

        for (int d = 0; d < groups.Count; d++)
        {
            for (int e = d + 1; e < groups.Count; e++)
            {
                Add(values[groups[d][0]] - values[groups[e][0]]);
            }
        }

        var spaces = groups.Select(g =>
        {
            ImmutableArray<Vector> basis = [.. g.Select(k => new Vector(vectors[k]))];
            return new Eigenspace(values[g[0]], basis.Length, basis.Length, basis, [.. basis.Select(v => ImmutableArray.Create(v))]);
        });
        return new EigenDecomposition(new Vector([.. values]), new Matrix(columns)) { Eigenspaces = [.. spaces], Conditions = [.. conditions] };
    }

    private static (MultivariatePolynomialRing<Rational> Ring, Poly[,] Entries)? PolynomialEntries(Matrix<Expression> a)
    {
        var symbols = new SortedSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                symbols.UnionWith(a[i, j].GetVariables());
            }
        }

        // the imaginary unit is not an indeterminate
        if (symbols.Contains("i"))
        {
            return null;
        }

        var ring = new MultivariatePolynomialRing([.. symbols]);
        var entries = new Poly[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                if (MultivariateGcd.FromExpression(ring, a[i, j]) is not { } p)
                {
                    return null;
                }

                entries[i, j] = p;
            }
        }

        return (ring, entries);
    }

    // A = s I + u v^T: s (n - 1 times) and s + v^T u.
    private static StructuredSpectrum? RankOneUpdate(int n, MultivariatePolynomialRing<Rational> ring, Poly[,] a, bool vectors)
    {
        var zero = ring.Zero;
        var (row, column) = (-1, -1);
        for (int k = 0; k < n && row < 0; k++)
        {
            for (int j = 0; j < n; j++)
            {
                if (k != j && !a[k, j].IsZero)
                {
                    (row, column) = (k, j);
                    break;
                }
            }
        }

        if (row < 0)
        {
            return null;
        }

        // a third index i gives (a_ii - s) a_kj = a_ij a_ki
        int third = Enumerable.Range(0, n).First(i => i != row && i != column);
        if (MultivariateGcd.DivideExact(a[third, third] * a[row, column] - a[third, column] * a[row, third], a[row, column]) is not { } s)
        {
            return null;
        }

        var b = new Poly[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                b[i, j] = i == j ? a[i, j] - s : a[i, j];
            }
        }

        // rank one: every 2x2 minor through the non-zero entry vanishes
        var pivot = b[row, column];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (!(b[i, j] * pivot - b[i, column] * b[row, j]).IsZero)
                {
                    return null;
                }
            }
        }

        var trace = Enumerable.Range(0, n).Aggregate(zero, (sum, i) => sum + b[i, i]);
        var values = Enumerable.Repeat(s.ToExpression(), n - 1).Append((s + trace).ToExpression()).ToList();
        Steps.Add($"A = s I + u v^T with s = {s.ToExpression()}: eigenvalues s ({n - 1} times) and s + v^T u", rule: "rank-one update");
        if (!vectors || trace.IsZero)
        {
            return new(values, null);
        }

        var basis = new List<Expression[]>();
        for (int j = 0; j < n; j++)
        {
            if (j != column)
            {
                // v^T x = 0, with the row of the pivot as v^T
                var x = Enumerable.Repeat((Expression)Expression.Constant(Rational.Zero), n).ToArray();
                x[j] = pivot.ToExpression();
                x[column] = (-b[row, j]).ToExpression();
                basis.Add(x);
            }
        }

        basis.Add([.. Enumerable.Range(0, n).Select(i => b[i, column].ToExpression())]);
        return new(values, basis) { Conditions = [pivot.ToExpression(), trace.ToExpression()] };
    }

    // cos(2 pi m / n) and sin(2 pi m / n) with the angle reduced to [0, pi]
    private static Expression CosTurn(int m, int n)
    {
        m %= n;
        return Expression.Cos(Expression.Constant(new Rational(2 * Math.Min(m, n - m), n)) * Expression.Pi).Simplify();
    }

    private static Expression SinTurn(int m, int n)
    {
        m %= n;
        var sine = Expression.Sin(Expression.Constant(new Rational(2 * Math.Min(m, n - m), n)) * Expression.Pi).Simplify();
        return 2 * m > n ? (-sine).Simplify() : sine;
    }

    // a_ij = c_{(j - i) mod n}: lambda_k = sum_m c_m w^{mk} with w = e^{2 pi i / n} and eigenvector (w^{jk})_j
    private static StructuredSpectrum? Circulant(Matrix<Expression> a, EvaluationContext? context, bool vectors)
    {
        int n = a.Rows;
        for (int i = 1; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (!Exact.IsEqual(a[i, j], a[0, (j - i + n) % n], context))
                {
                    return null;
                }
            }
        }

        var unit = Expression.Variable("i");
        var values = new List<Expression>();
        var basis = new List<Expression[]>();
        for (int k = 0; k < n; k++)
        {
            Expression real = a[0, 0], imaginary = Expression.Constant(Rational.Zero);
            for (int m = 1; 2 * m <= n; m++)
            {
                if (2 * m == n)
                {
                    real += a[0, m] * Expression.Constant(k % 2 == 0 ? Rational.One : -Rational.One);
                    continue;
                }

                real += (a[0, m] + a[0, n - m]).Simplify() * CosTurn(m * k, n);
                imaginary += (a[0, m] - a[0, n - m]).Simplify() * SinTurn(m * k, n);
            }

            imaginary = imaginary.Simplify();
            values.Add(Exact.IsZero(imaginary, context) ? real.Simplify() : (real + imaginary * unit).Simplify());
            if (vectors)
            {
                basis.Add([.. Enumerable.Range(0, n).Select(j => (CosTurn(j * k, n) + SinTurn(j * k, n) * unit).Simplify())]);
            }
        }

        Steps.Add($"Circulant matrix of size {n}: eigenvalues sum_m c_m w^(mk) with w = exp(2 pi i / {n}), eigenvectors (w^(jk))", rule: "circulant");
        return new(values, vectors ? basis : null);
    }

    // diagonal a, super-diagonal b, sub-diagonal c: lambda_k = a + 2 sqrt(bc) cos(k pi / (n + 1))
    private static StructuredSpectrum? TridiagonalToeplitz(Matrix<Expression> a, EvaluationContext? context, bool vectors)
    {
        int n = a.Rows;
        if (n < 6)
        {
            // sizes 4 and 5 have radical forms from the factoriser, whose eigenvectors are provable by exact elimination
            return null;
        }

        Expression diagonal = a[0, 0], up = a[0, 1], down = a[1, 0];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                bool fits = (j - i) switch
                {
                    0 => Exact.IsEqual(a[i, j], diagonal, context),
                    1 => Exact.IsEqual(a[i, j], up, context),
                    -1 => Exact.IsEqual(a[i, j], down, context),
                    _ => Exact.IsZero(a[i, j], context),
                };
                if (!fits)
                {
                    return null;
                }
            }
        }

        if (Exact.IsZero(up, context) || Exact.IsZero(down, context))
        {
            return null;
        }

        // the set of values does not depend on the branch of the root, since k and n + 1 - k give opposite cosines
        var product = (up * down).Expand().Simplify();
        var root = Exact.IsEqual(up, down, context) ? up
            : product is ConstantExpression { Value.IsNegative: true } negative
                ? Expression.Sqrt(Expression.Constant(-negative.Value)).Simplify() * Expression.Variable("i")
                : Expression.Sqrt(product);
        var ratio = (root / up).Simplify();
        var values = new List<Expression>();
        var basis = new List<Expression[]>();
        for (int k = 1; k <= n; k++)
        {
            values.Add((diagonal + Expression.Constant(new Rational(2)) * root * CosTurn(k, 2 * (n + 1))).Simplify());
            if (vectors)
            {
                basis.Add([.. Enumerable.Range(0, n).Select(j =>
                    ((j == 0 ? Expression.Constant(Rational.One) : Expression.Pow(ratio, Expression.Constant(new Rational(j)))) * SinTurn((j + 1) * k, 2 * (n + 1))).Simplify())]);
            }
        }

        Steps.Add($"Tridiagonal Toeplitz matrix of size {n}: eigenvalues a + 2 sqrt(bc) cos(k pi / {n + 1})", rule: "tridiagonal Toeplitz");
        return new(values, vectors ? basis : null) { Conditions = [up, down] };
    }

    // A = X (x) I + I (x) Y or A = X (x) Y with factors of size at least 2
    private static StructuredSpectrum? Kronecker(MultivariatePolynomialRing<Rational> ring, Poly[,] a, EvaluationContext? context, bool vectors)
    {
        int size = a.GetLength(0);
        for (int m = 2; m <= size / 2; m++)
        {
            if (size % m != 0)
            {
                continue;
            }

            int k = size / m;
            if (KroneckerSum(ring, a, m, k) is { } sum && Combine(sum.X, sum.Y, (u, v) => u + v, context, vectors) is { } added)
            {
                Steps.Add($"A = X (x) I + I (x) Y with factors of size {m} and {k}: the eigenvalues are the sums", rule: "Kronecker sum");
                return added;
            }

            if (KroneckerFactors(ring, a, m, k) is { } product && Combine(product.X, product.Y, (u, v) => u * v, context, vectors) is { } multiplied)
            {
                Steps.Add($"A = X (x) Y with factors of size {m} and {k}: the eigenvalues are the products", rule: "Kronecker product");
                return multiplied;
            }
        }

        return null;
    }

    private static (Matrix X, Matrix Y)? KroneckerSum(MultivariatePolynomialRing<Rational> ring, Poly[,] a, int m, int k)
    {
        // Y is the first diagonal block; X takes the off-diagonal blocks and the shifts of the other diagonal blocks
        var x = new Poly[m, m];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < m; j++)
            {
                x[i, j] = i == j ? a[i * k, i * k] - a[0, 0] : a[i * k, j * k];
            }
        }

        for (int r = 0; r < m * k; r++)
        {
            for (int c = 0; c < m * k; c++)
            {
                var expected = (r % k == c % k ? x[r / k, c / k] : ring.Zero) + (r / k == c / k ? a[r % k, c % k] : ring.Zero);
                if (!(a[r, c] - expected).IsZero)
                {
                    return null;
                }
            }
        }

        return (Factor(m, (i, j) => x[i, j]), Factor(k, (i, j) => a[i, j]));
    }

    private static (Matrix X, Matrix Y)? KroneckerFactors(MultivariatePolynomialRing<Rational> ring, Poly[,] a, int m, int k)
    {
        // the content of a block is its factor x_ij (up to a constant), a block divided by its content is Y
        var (p, q) = (-1, -1);
        var content = ring.Zero;
        for (int i = 0; i < m && p < 0; i++)
        {
            for (int j = 0; j < m && p < 0; j++)
            {
                for (int r = 0; r < k; r++)
                {
                    for (int c = 0; c < k; c++)
                    {
                        if (!a[i * k + r, j * k + c].IsZero)
                        {
                            if (MultivariateGcd.Gcd(content, a[i * k + r, j * k + c]) is not { } g)
                            {
                                return null;
                            }

                            (content, p, q) = (g, i, j);
                        }
                    }
                }
            }
        }

        if (p < 0)
        {
            return null;
        }

        var y = new Poly[k, k];
        var (row, column) = (-1, -1);
        for (int r = 0; r < k; r++)
        {
            for (int c = 0; c < k; c++)
            {
                if (MultivariateGcd.DivideExact(a[p * k + r, q * k + c], content) is not { } quotient)
                {
                    return null;
                }

                y[r, c] = quotient;
                if (row < 0 && !quotient.IsZero)
                {
                    (row, column) = (r, c);
                }
            }
        }

        var x = new Poly[m, m];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < m; j++)
            {
                if (MultivariateGcd.DivideExact(a[i * k + row, j * k + column], y[row, column]) is not { } factor)
                {
                    return null;
                }

                x[i, j] = factor;
                for (int r = 0; r < k; r++)
                {
                    for (int c = 0; c < k; c++)
                    {
                        if (!(a[i * k + r, j * k + c] - factor * y[r, c]).IsZero)
                        {
                            return null;
                        }
                    }
                }
            }
        }

        return (Factor(m, (i, j) => x[i, j]), Factor(k, (i, j) => y[i, j]));
    }

    private static Matrix Factor(int n, Func<int, int, Poly> entry)
    {
        var e = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                e[i, j] = entry(i, j).ToExpression();
            }
        }

        return new Matrix(e);
    }

    // the pairs of eigenvalues of the factors, with v (x) w as eigenvectors where both factors have a basis
    private static StructuredSpectrum? Combine(Matrix x, Matrix y, Func<Expression, Expression, Expression> join,
        EvaluationContext? context, bool vectors)
    {
        var left = FactorSpectrum(x, context, vectors);
        var right = left is null ? null : FactorSpectrum(y, context, vectors);
        if (left is null || right is null)
        {
            return null;
        }

        var values = new List<Expression>();
        var basis = left.Vectors is null || right.Vectors is null ? null : new List<Expression[]>();
        for (int i = 0; i < left.Values.Count; i++)
        {
            for (int j = 0; j < right.Values.Count; j++)
            {
                values.Add(join(left.Values[i], right.Values[j]).Simplify());
                basis?.Add([.. left.Vectors![i].SelectMany(v => right.Vectors![j].Select(w => (v * w).Simplify()))]);
            }
        }

        return new(values, basis) { Conditions = [.. left.Conditions, .. right.Conditions] };
    }

    private static StructuredSpectrum? FactorSpectrum(Matrix m, EvaluationContext? context, bool vectors)
    {
        // the eigenvalues of a rational factor can be rounded values
        if (Exact.TryRationals(m, context, out var rationals) && !Spectral.Eigen(Exact.ToMatrix(rationals), context).IsExact)
        {
            return null;
        }

        if (vectors)
        {
            try
            {
                var d = Eigenvalues(m, context: context);
                if (d.IsComplete)
                {
                    int n = m.Rows;
                    return new([.. d.Eigenvalues.Elements],
                        [.. Enumerable.Range(0, n).Select(k => Enumerable.Range(0, n).Select(i => d.Eigenvectors[i, k]).ToArray())])
                    { Conditions = d.Conditions };
                }
            }
            catch (NotSupportedException)
            {
                // no eigenvectors: the values alone may still have closed forms
            }
        }

        var s = SymbolicEigenvalues(m, context);
        return s.IsComplete ? new([.. s.Eigenvalues], null) : null;
    }
}
