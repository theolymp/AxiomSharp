using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>The solution of a Lyapunov equation with letters.</summary>
/// <param name="Solution">The symmetric solution $X$ with entries that are fractions of polynomials in the letters.</param>
/// <param name="Determinant">The determinant of the linear system for the entries of $X$.</param>
/// <param name="Uniqueness">The condition $\det \ne 0$ under which the solution exists and is unique.</param>
public sealed record SymbolicLyapunovResult(Matrix Solution, Expression Determinant, Condition Uniqueness);

/// <summary>A squared $H_2$ norm with letters.</summary>
/// <param name="Value">The squared norm, a fraction of polynomials in the letters.</param>
/// <param name="Stability">
/// The condition for asymptotic stability (Hurwitz for $\det(sI-A)$, or the Jury condition in discrete time). <paramref name="Value"/> is the norm
/// only where it holds.
/// </param>
public sealed record SymbolicH2Result(Expression Value, Condition Stability);

public static partial class Lyapunov
{
    private const int SymbolicLimit = 4;

    /// <summary>
    /// Solves $AX + XA^T + Q = 0$ for matrices whose entries are polynomials in letters, up to 4 states, by fraction-free elimination. For
    /// $A = -k$, $Q = 1$ the result is $X = 1/(2k)$ under $k \ne 0$. A unique solution is not yet a positive definite one; stability needs the
    /// Hurwitz conditions of $\det(sI-A)$.
    /// </summary>
    /// <param name="a">The square system matrix.</param>
    /// <param name="q">A symmetric matrix of the same size.</param>
    /// <exception cref="ArgumentException">Wrong size, $Q$ not symmetric, more than 4 states or an entry that is not a polynomial.</exception>
    /// <exception cref="InvalidOperationException">The determinant vanishes identically: there is no unique solution for any values.</exception>
    /// <exception cref="NotSupportedException">An entry of the elimination exceeds 1000 terms (too many independent letters).</exception>
    public static SymbolicLyapunovResult ContinuousSymbolic(Matrix a, Matrix q) => SolveSymbolic(a, q, discrete: false);

    /// <summary>
    /// Solves $AXA^T - X + Q = 0$ for matrices whose entries are polynomials in letters, up to 4 states. For $A = a$, $Q = 1$ the result is
    /// $X = 1/(1-a^2)$ under $1 - a^2 \ne 0$.
    /// </summary>
    /// <inheritdoc cref="ContinuousSymbolic" path="/param|/exception"/>
    /// <exception cref="NotSupportedException">An entry of the elimination exceeds 1000 terms (too many independent letters).</exception>
    public static SymbolicLyapunovResult DiscreteSymbolic(Matrix a, Matrix q) => SolveSymbolic(a, q, discrete: true);

    private static SymbolicLyapunovResult SolveSymbolic(Matrix a, Matrix q, bool discrete)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(q);
        int n = a.Rows;
        if (a.Columns != n || q.Rows != n || q.Columns != n || n == 0)
        {
            throw new ArgumentException("A and Q must be square matrices of the same size.", nameof(q));
        }

        if (n > SymbolicLimit)
        {
            throw new ArgumentException($"The symbolic solution is for up to {SymbolicLimit} states.", nameof(a));
        }

        var ring = Ring(a, q);
        var am = Polynomials(ring, a, nameof(a));
        var qm = Polynomials(ring, q, nameof(q));
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (!(qm[i, j] - qm[j, i]).IsZero)
                {
                    throw new ArgumentException("Q must be symmetric.", nameof(q));
                }
            }
        }

        var (numerators, determinant) = Solve(ring, am, qm, discrete);
        var x = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                x[i, j] = Fraction(numerators[i, j], determinant);
            }
        }

        var det = determinant.ToExpression();
        Condition unique = determinant.IsConstant ? Condition.True : new Condition.Relation(det, RelationKind.NotEqual, Expression.Constant(Rational.Zero));
        return new SymbolicLyapunovResult(new Matrix(x), det, unique);
    }

    internal static MultivariatePolynomialRing Ring(params Matrix[] matrices)
    {
        var names = matrices
            .SelectMany(m => Enumerable.Range(0, m.Rows).SelectMany(i => Enumerable.Range(0, m.Columns).SelectMany(j => m[i, j].GetVariables())))
            .Distinct().Order(StringComparer.Ordinal).ToArray();

        // a ring needs a variable; "_" is unused when there are no letters
        return new MultivariatePolynomialRing(MonomialOrder.Lex, names.Length == 0 ? ["_"] : names);
    }

    internal static MultivariatePolynomial<Rational>[,] Polynomials(MultivariatePolynomialRing ring, Matrix m, string name)
    {
        var result = new MultivariatePolynomial<Rational>[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                result[i, j] = ring.TryFromExpression(m[i, j])
                    ?? throw new ArgumentException($"Entry ({i}, {j}) = {m[i, j]} is not a polynomial.", name);
            }
        }

        return result;
    }

    internal static Expression Fraction(MultivariatePolynomial<Rational> numerator, MultivariatePolynomial<Rational> denominator)
    {
        if (numerator.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        var g = MultivariatePolynomials.Gcd(numerator, denominator);
        if (!g.IsConstant)
        {
            numerator = MultivariatePolynomials.DivideExact(numerator, g);
            denominator = MultivariatePolynomials.DivideExact(denominator, g);
        }

        var lead = denominator.LeadingCoefficient;
        numerator *= Rational.One / lead;
        denominator *= Rational.One / lead;
        return denominator.IsConstant ? numerator.ToExpression() : numerator.ToExpression() / denominator.ToExpression();
    }

    // the numerators of X (Cramer) and the common determinant
    internal static (MultivariatePolynomial<Rational>[,] Numerators, MultivariatePolynomial<Rational> Determinant) Solve(
        MultivariatePolynomialRing ring, MultivariatePolynomial<Rational>[,] a, MultivariatePolynomial<Rational>[,] q, bool discrete)
    {
        int n = a.GetLength(0), size = n * (n + 1) / 2;
        static int Index(int i, int j) => i >= j ? (i * (i + 1) / 2) + j : (j * (j + 1) / 2) + i;
        var zero = ring.One - ring.One;
        var rows = new MultivariatePolynomial<Rational>[size][];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                var row = rows[Index(i, j)] = new MultivariatePolynomial<Rational>[size + 1];
                Array.Fill(row, zero);
                if (discrete)
                {
                    for (int k = 0; k < n; k++)
                    {
                        for (int l = 0; l < n; l++)
                        {
                            row[Index(k, l)] += a[i, k] * a[j, l];
                        }
                    }

                    row[Index(i, j)] -= ring.One;
                }
                else
                {
                    for (int k = 0; k < n; k++)
                    {
                        row[Index(k, j)] += a[i, k];
                        row[Index(i, k)] += a[j, k];
                    }
                }

                row[size] = zero - q[i, j];
            }
        }

        var previous = Eliminate(ring, rows)
            ?? throw new InvalidOperationException("The equation has no unique solution for any values of the letters.");

        var numerators = new MultivariatePolynomial<Rational>[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                numerators[i, j] = rows[Index(i, j)][size];
            }
        }

        return (numerators, previous);
    }

    // larger entries take minutes: exact division of multivariate polynomials dominates
    private const int MaxEliminationTerms = 1000;

    // fraction-free Gauss-Jordan (Bareiss) on augmented rows: every division is exact, the diagonal and the result end as the
    // returned determinant and the last column as its numerators; null when the determinant vanishes identically
    internal static MultivariatePolynomial<Rational>? Eliminate(MultivariatePolynomialRing ring, MultivariatePolynomial<Rational>[][] rows)
    {
        int size = rows.Length;
        var previous = ring.One;
        for (int c = 0; c < size; c++)
        {
            int pivot = Array.FindIndex(rows, c, row => !row[c].IsZero);
            if (pivot < 0)
            {
                return null;
            }

            if (pivot != c)
            {
                // a swap with one row negated keeps the sign of the determinant and the solution
                (rows[c], rows[pivot]) = (rows[pivot], [.. rows[c].Select(entry => -entry)]);
            }

            for (int i = 0; i < size; i++)
            {
                if (i == c)
                {
                    continue;
                }

                var factor = rows[i][c];
                for (int j = 0; j <= size; j++)
                {
                    rows[i][j] = MultivariatePolynomials.DivideExact((rows[c][c] * rows[i][j]) - (factor * rows[c][j]), previous);
                    if (rows[i][j].Terms.Count > MaxEliminationTerms)
                    {
                        throw new NotSupportedException(
                            $"The symbolic elimination exceeds {MaxEliminationTerms} terms in one entry: use fewer letters or insert numbers first.");
                    }
                }
            }

            previous = rows[c][c];
        }

        return previous;
    }

    // det(sI - A) by Faddeev-LeVerrier, coefficients ascending
    internal static MultivariatePolynomial<Rational>[] CharacteristicPolynomial(
        MultivariatePolynomialRing ring, MultivariatePolynomial<Rational>[,] a)
    {
        int n = a.GetLength(0);
        var zero = ring.One - ring.One;
        var c = new MultivariatePolynomial<Rational>[n + 1];
        c[n] = ring.One;
        var m = new MultivariatePolynomial<Rational>[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = i == j ? ring.One : zero;
            }
        }

        for (int k = 1; k <= n; k++)
        {
            var am = new MultivariatePolynomial<Rational>[n, n];
            var trace = zero;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    var sum = zero;
                    for (int l = 0; l < n; l++)
                    {
                        sum += a[i, l] * m[l, j];
                    }

                    am[i, j] = sum;
                }

                trace += am[i, i];
            }

            c[n - k] = trace * new Rational(-1, k);
            for (int i = 0; i < n; i++)
            {
                am[i, i] += c[n - k];
            }

            m = am;
        }

        return c;
    }
}
