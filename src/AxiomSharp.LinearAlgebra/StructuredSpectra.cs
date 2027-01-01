using AxiomSharp.Core.Algebra;
using Poly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.LinearAlgebra;

public static partial class Decompositions
{
    // Eigenvalues (with multiplicity) of a matrix of a known shape; Vectors[k] belongs to Values[k], null if no basis is known.
    // The vectors are a basis where none of the Conditions vanishes.
    internal sealed record StructuredSpectrum(List<Expression> Values, List<Expression[]>? Vectors)
    {
        public IReadOnlyList<Expression> Conditions { get; init; } = [];
    }

    // Recognises symbolic matrices of size >= 4 whose spectrum is given by a theorem, for every size; null for any other matrix.
    internal static StructuredSpectrum? Structured(Matrix<Expression> a, EvaluationContext? context, bool vectors)
    {
        if (a.Rows < 4 || !a.IsSquare || Exact.TryRationals(a, context, out _))
        {
            return null;
        }

        var ring = PolynomialEntries(a);
        return (ring is { } r ? RankOneUpdate(a.Rows, r.Ring, r.Entries, vectors) : null)
            ?? Circulant(a, context, vectors, skew: false)
            ?? Circulant(a, context, vectors, skew: true)
            ?? TridiagonalToeplitz(a, context, vectors)
            ?? (ring is { } h ? Arrowhead(a.Rows, h.Ring, h.Entries, vectors) : null)
            ?? (ring is { } k ? Kronecker(k.Ring, k.Entries, context, vectors) : null)
            ?? SymmetricBlockCirculant(a, context, vectors);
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

    // Proved equality for recognising a structure: Exact.IsEqual tests irrational constants with a tolerance
    // and non-polynomial expressions at sample points.
    private static bool Same(Expression a, Expression b)
    {
        if (a.Equals(b))
        {
            return true;
        }

        var difference = (a - b).Simplify();
        return difference is ConstantExpression c ? c.Value.IsZero
            : PolynomialEntries(new Matrix(new[,] { { difference } })) is { } p && p.Entries[0, 0].IsZero;
    }

    internal static (MultivariatePolynomialRing<Rational> Ring, Poly[,] Entries)? PolynomialEntries(Matrix<Expression> a)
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

        SymbolIsolation.RequireDistinctNames(Enumerable.Range(0, a.Rows).SelectMany(i => Enumerable.Range(0, a.Columns).Select(j => a[i, j])));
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

    // a_ij = c_{j-i} for j >= i and c_{n+j-i} (negated if skew) below the diagonal: lambda_k = sum_m c_m z^m with eigenvector (z^j)_j,
    // where z runs through the n-th roots of 1, or of -1 if skew
    private static StructuredSpectrum? Circulant(Matrix<Expression> a, EvaluationContext? context, bool vectors, bool skew)
    {
        int n = a.Rows;
        for (int i = 1; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var expected = j >= i ? a[0, j - i] : skew ? (-a[0, n + j - i]).Simplify() : a[0, n + j - i];
                if (!Same(a[i, j], expected))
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
            // z = exp(2 pi i step / size)
            var (step, size) = skew ? (2 * k + 1, 2 * n) : (k, n);
            Expression real = a[0, 0], imaginary = Expression.Constant(Rational.Zero);
            for (int m = 1; 2 * m <= n; m++)
            {
                if (2 * m == n)
                {
                    // z^(n/2) is (-1)^k, or i (-1)^k if skew
                    var term = a[0, m] * Expression.Constant(k % 2 == 0 ? Rational.One : -Rational.One);
                    if (skew)
                    {
                        imaginary += term;
                    }
                    else
                    {
                        real += term;
                    }

                    continue;
                }

                // z^(n-m) is the conjugate of z^m, negated if skew
                var sum = (a[0, m] + a[0, n - m]).Simplify();
                var difference = (a[0, m] - a[0, n - m]).Simplify();
                real += (skew ? difference : sum) * CosTurn(m * step, size);
                imaginary += (skew ? sum : difference) * SinTurn(m * step, size);
            }

            imaginary = imaginary.Simplify();
            values.Add(Exact.IsZero(imaginary, context) ? real.Simplify() : (real + imaginary * unit).Simplify());
            if (vectors)
            {
                basis.Add([.. Enumerable.Range(0, n).Select(j => (CosTurn(j * step, size) + SinTurn(j * step, size) * unit).Simplify())]);
            }
        }

        var name = skew ? "skew-circulant" : "circulant";
        Steps.Add($"{(skew ? "Skew-circulant" : "Circulant")} matrix of size {n}: eigenvalues sum_m c_m w^m and eigenvectors (w^j) over the {n} solutions of w^{n} = {(skew ? -1 : 1)}", rule: name);
        return new(values, vectors ? basis : null);
    }

    // A = [[c, b^T], [b, d I]], with the head first or last: d (n - 2 times) and (c + d -+ sqrt((c - d)^2 + 4 b^T b)) / 2
    private static StructuredSpectrum? Arrowhead(int n, MultivariatePolynomialRing<Rational> ring, Poly[,] a, bool vectors)
    {
        foreach (int head in new[] { 0, n - 1 })
        {
            int[] tail = [.. Enumerable.Range(0, n).Where(i => i != head)];
            var d = a[tail[0], tail[0]];
            if (!tail.All(i => (a[i, i] - d).IsZero && (a[head, i] - a[i, head]).IsZero && tail.All(j => i == j || a[i, j].IsZero)))
            {
                continue;
            }

            var square = tail.Aggregate(ring.Zero, (t, i) => t + a[head, i] * a[head, i]);
            var border = tail.Where(i => !a[head, i].IsZero).ToArray();
            if (square.IsZero || border.Length == 0)
            {
                return null;
            }

            var c = a[head, head];
            var discriminant = (c - d) * (c - d) + 4 * ring.One * square;
            var trace = (c + d).ToExpression();
            var root = Expression.Sqrt(discriminant.ToExpression());
            var half = Expression.Constant(new Rational(1, 2));
            Expression[] pair = [((trace - root) * half).Simplify(), ((trace + root) * half).Simplify()];
            var value = d.ToExpression();
            var values = new List<Expression>(Enumerable.Repeat(value, n - 2)) { pair[0], pair[1] };
            Steps.Add($"Arrowhead matrix with equal diagonal entries d: d ({n - 2} times) and the roots of (x - c)(x - d) = b^T b",
                rule: "arrowhead");
            if (!vectors)
            {
                return new(values, null);
            }

            // the pivot is a constant entry of the border if there is one
            int p = border.FirstOrDefault(i => a[head, i].TotalDegree == 0, border[0]);
            var zero = Expression.Constant(Rational.Zero);
            var basis = new List<Expression[]>();
            foreach (int j in tail.Where(j => j != p))
            {
                basis.Add([.. Enumerable.Range(0, n).Select(i => i == j ? a[head, p].ToExpression() : i == p ? (-a[head, j]).ToExpression() : zero)]);
            }

            foreach (var lambda in pair)
            {
                basis.Add([.. Enumerable.Range(0, n).Select(i => i == head ? (lambda - value).Simplify() : a[head, i].ToExpression())]);
            }

            return new(values, basis) { Conditions = [a[head, p].ToExpression(), square.ToExpression()] };
        }

        return null;
    }

    // A = circ(C_0, ..., C_{n-1}) with 2x2 blocks and A = A^T: the eigenvalues of the matrices H_k = sum_m C_m w^(mk),
    // with eigenvectors (w^(jk) v)_j for H_k v = lambda v. H_k = [[p, x + i y], [x - i y, r]], which needs no assumption on the letters.
    private static StructuredSpectrum? SymmetricBlockCirculant(Matrix<Expression> a, EvaluationContext? context, bool vectors)
    {
        if (a.Rows % 2 != 0 || Enumerable.Range(0, a.Rows).Any(i => Enumerable.Range(0, a.Rows).Any(j => a[i, j].GetVariables().Contains("i"))))
        {
            return null;
        }

        int size = a.Rows, n = size / 2;
        for (int i = 0; i < size; i++)
        {
            for (int j = 0; j < size; j++)
            {
                if (!Same(a[i, j], a[j, i]) || !Same(a[i, j], a[i % 2, 2 * ((j / 2 - i / 2 + n) % n) + j % 2]))
                {
                    return null;
                }
            }
        }

        var unit = Expression.Variable("i");
        var half = Expression.Constant(new Rational(1, 2));
        var values = new Expression[size];
        var basis = new Expression[size][];
        var checks = new List<(Expression P, Expression R, Expression Square, int K)>();
        var conditions = new List<Expression>();
        for (int k = 0; 2 * k <= n; k++)
        {
            Expression p = Expression.Constant(Rational.Zero), r = p, x = p, y = p;
            for (int m = 0; m < n; m++)
            {
                var cosine = CosTurn(m * k, n);
                p += a[0, 2 * m] * cosine;
                r += a[1, 2 * m + 1] * cosine;
                x += a[0, 2 * m + 1] * cosine;
                y += a[0, 2 * m + 1] * SinTurn(m * k, n);
            }

            (p, r, x, y) = (p.Simplify(), r.Simplify(), x.Simplify(), y.Simplify());
            var square = (x * x + y * y).Simplify();
            var diagonal = Exact.IsZero(x, context) && Exact.IsZero(y, context);
            Expression[] pair;
            if (diagonal)
            {
                pair = [p, r];
            }
            else
            {
                var root = Expression.Sqrt(((p - r) * (p - r) + Expression.Constant(new Rational(4)) * square).Simplify());
                pair = [((p + r - root) * half).Simplify(), ((p + r + root) * half).Simplify()];
                conditions.Add(square);
            }

            checks.Add((p, r, diagonal ? Expression.Constant(Rational.Zero) : square, k));
            foreach (int copy in k == 0 || 2 * k == n ? new[] { k } : [k, n - k])
            {
                for (int t = 0; t < 2; t++)
                {
                    values[2 * copy + t] = pair[t];
                    if (!vectors)
                    {
                        continue;
                    }

                    // H_(n-k) has -y in place of y; v holds the real and imaginary parts
                    Expression zero = Expression.Constant(Rational.Zero), one = Expression.Constant(Rational.One);
                    (Expression Re, Expression Im)[] v = diagonal
                        ? [(t == 0 ? one : zero, zero), (t == 0 ? zero : one, zero)]
                        : [(x, copy == k ? y : (-y).Simplify()), ((pair[t] - p).Simplify(), zero)];
                    basis[2 * copy + t] = [.. Enumerable.Range(0, size).Select(j =>
                    {
                        var (cos, sin) = (CosTurn(j / 2 * copy, n), SinTurn(j / 2 * copy, n));
                        var (re, im) = v[j % 2];
                        var real = (cos * re - sin * im).Simplify();
                        var imaginary = (cos * im + sin * re).Simplify();
                        return Exact.IsZero(imaginary, context) ? real : (real + imaginary * unit).Simplify();
                    })];
                }
            }
        }

        Steps.Add($"Symmetric block circulant matrix with 2x2 blocks: the eigenvalues of H_k = sum_m C_m w^(mk), w = exp(2 pi i / {n})",
            rule: "block circulant");

        // equal values or a vanishing off-diagonal entry that the exact test does not see would give a wrong basis
        return new([.. values], vectors && SeparatedAsTested(a, checks, values, context) ? [.. basis] : null) { Conditions = conditions };
    }

    // At one rational point of the letters: no vanishing |q|^2 and no equal values beyond those that the exact test finds.
    private static bool SeparatedAsTested(Matrix<Expression> a, List<(Expression P, Expression R, Expression Square, int K)> blocks,
        Expression[] values, EvaluationContext? context)
    {
        var letters = Enumerable.Range(0, a.Rows).SelectMany(i => Enumerable.Range(0, a.Rows).SelectMany(j => a[i, j].GetVariables()))
            .Distinct().Order(StringComparer.Ordinal).ToArray();
        var point = EvaluationContext.From(letters.Select((v, i) => (v, (Rational)new Rational(101 + 37 * i * i + 13 * i, 97))).ToDictionary(p => p.v, p => p.Item2))
            .WithDigits(50);
        var small = Rational.Pow(10, -30);
        var numbers = new List<(Rational Value, Expression Exact)>();
        foreach (var (p, r, square, k) in blocks)
        {
            Rational x = p.Evaluate(point), y = r.Evaluate(point), q = square.Evaluate(point);
            if (!square.Equals(Expression.Constant(Rational.Zero)) && Rational.Abs(q) < small)
            {
                return false;
            }

            var root = Expression.Sqrt(Expression.Constant(Rational.Abs((x - y) * (x - y) + 4 * q))).Evaluate(point);
            var diagonal = square.Equals(Expression.Constant(Rational.Zero));
            numbers.Add((diagonal ? x : (x + y - root) / 2, values[2 * k]));
            numbers.Add((diagonal ? y : (x + y + root) / 2, values[2 * k + 1]));
        }

        return numbers.All(u => numbers.All(v => Rational.Abs(u.Value - v.Value) >= small
            || u.Exact.Equals(v.Exact) || Exact.IsZero((u.Exact - v.Exact).Simplify(), context)));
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
                    0 => Same(a[i, j], diagonal),
                    1 => Same(a[i, j], up),
                    -1 => Same(a[i, j], down),
                    _ => Same(a[i, j], Expression.Constant(Rational.Zero)),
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
        var root = Same(up, down) ? up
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
