using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>The solution of a linear system whose entries are rational functions in letters.</summary>
/// <param name="Solution">The solution $X$ of $AX = B$, every entry a quotient in lowest terms.</param>
/// <param name="Determinant">$\det A$, a quotient in lowest terms; it is not the zero function.</param>
/// <param name="Conditions">
/// The conditions under which the solution holds: $d \ne 0$ for every denominator $d$ (and every divisor) of the input, and
/// $\det \ne 0$ for the numerator of the determinant of the system with cleared denominators. Intermediate pivots are not conditions.
/// </param>
public sealed partial record RationalFunctionSolution(Matrix Solution, Expression Determinant, ImmutableArray<Condition> Conditions);

public static partial class MultivariatePolynomials
{
    private const int DefaultTermLimit = 1000;
    private const int MaxExponent = 64;

    /// <summary>
    /// Solves $AX = B$ for matrices of polynomials by fraction-free Gauss-Jordan elimination (Bareiss): every division is exact, and at
    /// the end $X_{ij} = N_{ij} / \det A$ (Cramer). The system is singular exactly when $\det A$ is the zero polynomial; no value is
    /// sampled, so the zero test is a proof.
    /// </summary>
    /// <param name="matrix">The square matrix $A$.</param>
    /// <param name="rightSide">The right side $B$, with as many rows as $A$ and any number of columns.</param>
    /// <param name="maxTerms">The largest number of terms of one entry during the elimination.</param>
    /// <returns>$\det A$ and the numerators $N = \operatorname{adj}(A) B$; <c>null</c> when $\det A$ is the zero polynomial.</returns>
    /// <exception cref="ArgumentException">$A$ is not square or $B$ has another number of rows.</exception>
    /// <exception cref="NotSupportedException">An entry exceeds <paramref name="maxTerms"/> terms.</exception>
    public static (MultivariatePolynomial<Rational> Determinant, MultivariatePolynomial<Rational>[,] Numerators)? SolveFractionFree(
        MultivariatePolynomial<Rational>[,] matrix, MultivariatePolynomial<Rational>[,] rightSide, int maxTerms = DefaultTermLimit)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        ArgumentNullException.ThrowIfNull(rightSide);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTerms);
        int n = matrix.GetLength(0), m = rightSide.GetLength(1);
        if (n == 0 || matrix.GetLength(1) != n || rightSide.GetLength(0) != n)
        {
            throw new ArgumentException("The matrix must be square and the right side must have as many rows.", nameof(matrix));
        }

        var rows = new MultivariatePolynomial<Rational>[n][];
        for (int i = 0; i < n; i++)
        {
            rows[i] = new MultivariatePolynomial<Rational>[n + m];
            for (int j = 0; j < n; j++)
            {
                rows[i][j] = matrix[i, j];
            }

            for (int j = 0; j < m; j++)
            {
                rows[i][n + j] = rightSide[i, j];
            }
        }

        var previous = matrix[0, 0].Ring.One;
        for (int c = 0; c < n; c++)
        {
            // the pivot with the fewest terms keeps the intermediate polynomials small
            int pivot = -1;
            for (int i = c; i < n; i++)
            {
                if (!rows[i][c].IsZero && (pivot < 0 || rows[i][c].Terms.Count < rows[pivot][c].Terms.Count))
                {
                    pivot = i;
                }
            }

            if (pivot < 0)
            {
                return null;
            }

            if (pivot != c)
            {
                // a swap with one row negated keeps the sign of the determinant and the solution
                (rows[c], rows[pivot]) = (rows[pivot], [.. rows[c].Select(entry => -entry)]);
            }

            for (int i = 0; i < n; i++)
            {
                if (i == c)
                {
                    continue;
                }

                var factor = rows[i][c];
                for (int j = 0; j < n + m; j++)
                {
                    if (rows[i][j].IsZero && (factor.IsZero || rows[c][j].IsZero))
                    {
                        continue;
                    }

                    rows[i][j] = DivideExact((rows[c][c] * rows[i][j]) - (factor * rows[c][j]), previous);
                    if (rows[i][j].Terms.Count > maxTerms)
                    {
                        throw new NotSupportedException(
                            $"The symbolic elimination exceeds {maxTerms} terms in one entry: use fewer letters or insert numbers first.");
                    }
                }
            }

            previous = rows[c][c];
        }

        var numerators = new MultivariatePolynomial<Rational>[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                numerators[i, j] = rows[i][n + j];
            }
        }

        return (previous, numerators);
    }

    /// <summary>The quotient $n/d$ in lowest terms: the gcd cancelled and the leading coefficient of $d$ equal to 1.</summary>
    /// <exception cref="DivideByZeroException">$d$ is the zero polynomial.</exception>
    public static (MultivariatePolynomial<Rational> Numerator, MultivariatePolynomial<Rational> Denominator) Cancel(
        MultivariatePolynomial<Rational> numerator, MultivariatePolynomial<Rational> denominator)
    {
        Same(numerator, denominator);
        if (denominator.IsZero)
        {
            throw new DivideByZeroException("The denominator is the zero polynomial.");
        }

        if (numerator.IsZero)
        {
            return (numerator, numerator.Ring.One);
        }

        if (!numerator.IsConstant && !denominator.IsConstant)
        {
            var g = Gcd(numerator, denominator);
            if (!g.IsConstant)
            {
                numerator = DivideExact(numerator, g);
                denominator = DivideExact(denominator, g);
            }
        }

        var scale = Rational.One / denominator.LeadingCoefficient;
        return (numerator * scale, denominator * scale);
    }

    /// <summary>The expression $n/d$ in lowest terms, see <see cref="Cancel"/>.</summary>
    /// <exception cref="DivideByZeroException">$d$ is the zero polynomial.</exception>
    public static Expression Quotient(MultivariatePolynomial<Rational> numerator, MultivariatePolynomial<Rational> denominator)
    {
        var (n, d) = Cancel(numerator, denominator);
        return d.IsConstant ? n.ToExpression() : n.ToExpression() / d.ToExpression();
    }

    /// <summary>
    /// A rational function of letters with rational coefficients as a quotient of two polynomials of <paramref name="ring"/>. Every
    /// divisor that occurs is added to <paramref name="divisors"/> (it must not vanish), also when it cancels in the result.
    /// </summary>
    /// <param name="ring">A ring that has all letters of the expression as variables.</param>
    /// <param name="expression">Built from numbers, letters, $+ - \cdot /$ and integer powers up to 64 in size.</param>
    /// <param name="divisors">Receives the non-constant divisors.</param>
    /// <exception cref="NotSupportedException">The expression has a root, a function or another node that is not rational.</exception>
    /// <exception cref="DivideByZeroException">A divisor is identically zero.</exception>
    public static (MultivariatePolynomial<Rational> Numerator, MultivariatePolynomial<Rational> Denominator) ToQuotient(
        MultivariatePolynomialRing ring, Expression expression, ICollection<MultivariatePolynomial<Rational>> divisors)
    {
        ArgumentNullException.ThrowIfNull(ring);
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(divisors);
        switch (expression)
        {
            case ConstantExpression c:
                return (ring.One * c.Value, ring.One);
            case VariableExpression v when ring.Variables.Contains(v.Name):
                return (ring.TryFromExpression(v)!, ring.One);
            case NegateExpression negate:
                var (n, d) = ToQuotient(ring, negate.Operand, divisors);
                return (-n, d);
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } power when k.IsInteger && k >= -MaxExponent && k <= MaxExponent:
                var (bn, bd) = ToQuotient(ring, power.Base, divisors);
                int exponent = (int)k.Numerator;
                if (exponent >= 0)
                {
                    return (bn.Power(exponent), bd.Power(exponent));
                }

                Divisor(bn, divisors);
                return (bd.Power(-exponent), bn.Power(-exponent));
            case AddExpression or SubtractExpression or MultiplyExpression or DivideExpression:
                var binary = (BinaryExpression)expression;
                var (ln, ld) = ToQuotient(ring, binary.Left, divisors);
                var (rn, rd) = ToQuotient(ring, binary.Right, divisors);
                if (expression is MultiplyExpression)
                {
                    return Cancel(ln * rn, ld * rd);
                }

                if (expression is DivideExpression)
                {
                    Divisor(rn, divisors);
                    return Cancel(ln * rd, ld * rn);
                }

                if (expression is SubtractExpression)
                {
                    rn = -rn;
                }

                return ld.Equals(rd) ? Cancel(ln + rn, ld) : Cancel((ln * rd) + (rn * ld), ld * rd);
            default:
                throw new NotSupportedException(
                    $"'{expression}' is not a rational function of letters: roots, functions and floating-point values are not supported.");
        }
    }

    private static void Divisor(MultivariatePolynomial<Rational> divisor, ICollection<MultivariatePolynomial<Rational>> divisors)
    {
        if (divisor.IsZero)
        {
            throw new DivideByZeroException("A divisor is identically zero.");
        }

        if (!divisor.IsConstant)
        {
            var monic = divisor.MakeMonic();
            if (!divisors.Contains(monic))
            {
                divisors.Add(monic);
            }
        }
    }

    /// <summary>
    /// Solves $AX = B$ for matrices whose entries are rational functions of letters with rational coefficients. Denominators are cleared
    /// row by row and recorded as conditions; the polynomial system is solved by <see cref="SolveFractionFree"/>. For
    /// $A = (a)$, $B = (1)$ the result is $X = 1/a$ under $a \ne 0$.
    /// </summary>
    /// <param name="matrix">The square matrix $A$.</param>
    /// <param name="rightSide">The right side $B$.</param>
    /// <param name="maxTerms">The largest number of terms of one entry during the elimination.</param>
    /// <exception cref="ArgumentException">Wrong sizes.</exception>
    /// <exception cref="InvalidOperationException">$\det A$ is the zero function: there is no unique solution for any values.</exception>
    /// <exception cref="NotSupportedException">An entry is not a rational function, or the elimination exceeds the term limit.</exception>
    /// <exception cref="DivideByZeroException">A divisor in an entry is identically zero.</exception>
    public static RationalFunctionSolution SolveRationalFunctions(Matrix matrix, Matrix rightSide, int maxTerms = DefaultTermLimit)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        ArgumentNullException.ThrowIfNull(rightSide);
        int n = matrix.Rows, m = rightSide.Columns;
        if (n == 0 || matrix.Columns != n || rightSide.Rows != n)
        {
            throw new ArgumentException("The matrix must be square and the right side must have as many rows.", nameof(matrix));
        }

        var names = new[] { matrix, rightSide }
            .SelectMany(x => Enumerable.Range(0, x.Rows).SelectMany(i => Enumerable.Range(0, x.Columns).SelectMany(j => x[i, j].GetVariables())))
            .Distinct().Order(StringComparer.Ordinal).ToArray();

        // a ring needs a variable; "_" is unused when there are no letters
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, names.Length == 0 ? ["_"] : names);
        var divisors = new List<MultivariatePolynomial<Rational>>();
        var a = new MultivariatePolynomial<Rational>[n, n];
        var b = new MultivariatePolynomial<Rational>[n, m];
        var cleared = ring.One;
        for (int i = 0; i < n; i++)
        {
            var row = Enumerable.Range(0, n + m)
                .Select(j => ToQuotient(ring, j < n ? matrix[i, j] : rightSide[i, j - n], divisors)).ToArray();
            var common = row.Aggregate(ring.One, (l, q) => q.Denominator.IsConstant ? l : Lcm(l, q.Denominator));
            cleared *= common;
            for (int j = 0; j < n + m; j++)
            {
                var entry = row[j].Numerator * DivideExact(common, row[j].Denominator);
                if (j < n)
                {
                    a[i, j] = entry;
                }
                else
                {
                    b[i, j - n] = entry;
                }
            }
        }

        var (determinant, numerators) = SolveFractionFree(a, b, maxTerms)
            ?? throw new InvalidOperationException("The determinant is identically zero: there is no unique solution for any values of the letters.");

        var solution = new Expression[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                solution[i, j] = Quotient(numerators[i, j], determinant);
            }
        }

        var zero = Expression.Constant(Rational.Zero);
        var conditions = divisors.Append(determinant.IsConstant ? determinant.Ring.One : determinant.MakeMonic())
            .Where(p => !p.IsConstant).Distinct()
            .Select(p => (Condition)new Condition.Relation(p.ToExpression(), RelationKind.NotEqual, zero));
        return new RationalFunctionSolution(new Matrix(solution), Quotient(determinant, cleared), [.. conditions]);
    }
}
