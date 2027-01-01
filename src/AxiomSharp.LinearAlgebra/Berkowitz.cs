namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The division-free Berkowitz algorithm for characteristic polynomials and determinants of matrices with arbitrary
/// (symbolic) entries.
/// </summary>
/// <remarks>
/// Write the leading $k\times k$ block as $A_k = \begin{pmatrix} A_{k-1} &amp; S \\ R &amp; a_{kk}\end{pmatrix}$. With the lower-triangular
/// Toeplitz matrix $T_k$ of size $(k+1)\times k$ whose first column is
/// $(1, -a_{kk}, -RS, -RA_{k-1}S, \ldots, -RA_{k-1}^{k-2}S)$, the coefficient vectors satisfy $c_k = T_k c_{k-1}$, $c_0 = (1)$, and
/// $c_n = (1, p_{n-1}, \ldots, p_0)$ gives $\det(\lambda I - A) = \lambda^n + p_{n-1}\lambda^{n-1} + \dots + p_0$. Only additions and
/// multiplications of entries occur ($O(n^4)$ of them), so no pivot has to be tested for zero and the result is valid for all
/// values of the variables; $\det A = (-1)^n p_0$.
/// </remarks>
public static class Berkowitz
{
    /// <summary>The coefficients $p_0, \ldots, p_{n-1}, 1$ of $\det(\lambda I - A)$, ascending, each expanded and simplified.</summary>
    public static ImmutableArray<Expression> CharacteristicCoefficients(Matrix<Expression> a)
    {
        if (!a.IsSquare)
        {
            throw new ArgumentException("The characteristic polynomial needs a square matrix.");
        }

        int n = a.Rows;
        // Numbers only: the same algorithm on rationals gives the same constants without building and simplifying trees.
        if (!Steps.IsRecording && TryConstants(a, out var numbers))
        {
            return [.. Coefficients(numbers, n).Select(Expression.Constant)];
        }

        static Expression N(Expression e) => e.Expand().Simplify();
        var zero = Expression.Constant(Rational.Zero);
        var one = Expression.Constant(Rational.One);
        Expression[] c = [one];
        for (int k = 0; k < n; k++)
        {
            // column of T: 1, -a_kk, -R S, -R A S, ... (R = row k left of the diagonal, S = column k above it)
            var column = new Expression[k + 2];
            column[0] = one;
            column[1] = N(-a[k, k]);
            var v = new Expression[k]; // A_{k-1}^j S
            for (int i = 0; i < k; i++)
            {
                v[i] = a[i, k];
            }

            for (int j = 2; j <= k + 1; j++)
            {
                Expression rs = zero;
                for (int i = 0; i < k; i++)
                {
                    rs += a[k, i] * v[i];
                }

                column[j] = N(-rs);
                if (j == k + 1)
                {
                    break;
                }

                var next = new Expression[k];
                for (int i = 0; i < k; i++)
                {
                    Expression s = zero;
                    for (int l = 0; l < k; l++)
                    {
                        s += a[i, l] * v[l];
                    }

                    next[i] = N(s);
                }
                v = next;
            }
            var nc = new Expression[k + 2];
            for (int i = 0; i < k + 2; i++)
            {
                Expression s = zero;
                for (int j = 0; j <= Math.Min(i, k); j++)
                {
                    s += column[i - j] * c[j];
                }

                nc[i] = N(s);
            }
            c = nc;
        }
        Steps.Add($"Berkowitz algorithm: characteristic polynomial of the {n}x{n} matrix without divisions", rule: "Berkowitz algorithm");
        return [.. c.Reverse()];
    }

    internal static bool TryConstants(Matrix<Expression> a, out Rational[,] numbers)
    {
        numbers = new Rational[a.Rows, a.Rows];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Rows; j++)
            {
                if (a[i, j] is not ConstantExpression constant || constant.GetType() != typeof(ConstantExpression))
                {
                    return false;
                }

                numbers[i, j] = constant.Value;
            }
        }

        return true;
    }

    // The loops of CharacteristicCoefficients on rationals; ascending order.
    private static Rational[] Coefficients(Rational[,] a, int n)
    {
        Rational[] c = [Rational.One];
        for (int k = 0; k < n; k++)
        {
            var column = new Rational[k + 2];
            column[0] = Rational.One;
            column[1] = -a[k, k];
            var v = new Rational[k];
            for (int i = 0; i < k; i++)
            {
                v[i] = a[i, k];
            }

            for (int j = 2; j <= k + 1; j++)
            {
                var rs = Rational.Zero;
                for (int i = 0; i < k; i++)
                {
                    rs += a[k, i] * v[i];
                }

                column[j] = -rs;
                if (j == k + 1)
                {
                    break;
                }

                var next = new Rational[k];
                for (int i = 0; i < k; i++)
                {
                    var s = Rational.Zero;
                    for (int l = 0; l < k; l++)
                    {
                        s += a[i, l] * v[l];
                    }

                    next[i] = s;
                }

                v = next;
            }

            var nc = new Rational[k + 2];
            for (int i = 0; i < k + 2; i++)
            {
                var s = Rational.Zero;
                for (int j = 0; j <= Math.Min(i, k); j++)
                {
                    s += column[i - j] * c[j];
                }

                nc[i] = s;
            }

            c = nc;
        }

        Array.Reverse(c);
        return c;
    }

    /// <summary>$\det A = (-1)^n p_0$ from <see cref="CharacteristicCoefficients"/> (division-free, $O(n^4)$ entry operations).</summary>
    public static Expression Determinant(Matrix<Expression> a)
    {
        var c = CharacteristicCoefficients(a);
        return a.Rows % 2 == 0 ? c[0] : (-c[0]).Simplify();
    }

    /// <summary>$\det(\lambda I - A)$ as an expression in <paramref name="variable"/>.</summary>
    public static Expression CharacteristicPolynomial(Matrix<Expression> a, string variable = "lambda")
        => CharacteristicPolynomial(a, Expression.Variable(variable));

    /// <summary>$\det(tI - A)$ as an expression in the variable <paramref name="variable"/> itself.</summary>
    public static Expression CharacteristicPolynomial(Matrix<Expression> a, VariableExpression variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        var c = CharacteristicCoefficients(a);
        var x = variable;
        Expression sum = Expression.Constant(Rational.Zero);
        for (int i = c.Length - 1; i >= 0; i--)
        {
            if (c[i] is ConstantExpression { Value.IsZero: true })
            {
                continue;
            }

            var power = i == 0 ? Expression.Constant(Rational.One) : i == 1 ? x : Expression.Pow(x, Expression.Constant(new Rational(i)));
            sum += c[i] * power;
        }
        return sum.Simplify();
    }
}
