using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BigInteger = System.Numerics.BigInteger;
namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Exact test helpers shared by the module: they decide "is this entry zero?" by evaluating and simplifying,
/// never by comparing expression trees structurally.
/// </summary>
internal static class Exact
{
    /// <summary>Evaluates <paramref name="e"/>; <c>false</c> if a variable is unbound or the expression cannot be evaluated.</summary>
    internal static bool TryValue(Expression e, EvaluationContext? context, out Rational value)
    {
        try
        {
            value = e.Evaluate(context ?? EvaluationContext.Empty);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or KeyNotFoundException or DivideByZeroException)
        {
            value = Rational.Zero;
            return false;
        }
    }

    /// <summary>True if evaluating the tree uses only rational arithmetic (no roots, transcendental functions, unbound variables).</summary>
    internal static bool IsRational(Expression e, EvaluationContext? context)
    {
        switch (e)
        {
            case ConstantExpression:
                return true;
            case VariableExpression v:
                return (context ?? EvaluationContext.Empty).ContainsKey(v.Name);
            case PowerExpression p:
                return p.Exponent is ConstantExpression { Value.IsInteger: true } && IsRational(p.Base, context);
            case FunctionExpression f:
                return f.FunctionName == KnownFunctions.Abs && IsRational(f.Argument, context);
            case NegateExpression n:
                return IsRational(n.Operand, context);
            case BinaryExpression b:
                return IsRational(b.Left, context) && IsRational(b.Right, context);
            default:
                return false;
        }
    }

    /// <summary>
    /// Zero test: exact for rational arithmetic; for expressions with roots or transcendental functions the value is
    /// zero when it vanishes within the evaluation accuracy. With unbound symbols a polynomial is decided by its coefficients,
    /// any other expression by its values at sample points.
    /// </summary>
    internal static bool IsZero(Expression e, EvaluationContext? context = null)
    {
        if (e is ConstantExpression c)
        {
            return c.Value.IsZero;
        }

        context ??= EvaluationContext.Empty;
        if (TryValue(e, context, out var v))
        {
            if (v.IsZero)
            {
                return true;
            }

            if (IsRational(e, context))
            {
                return false;
            }

            var eps = new Rational(1, BigInteger.Pow(10, Math.Max(4, context.Digits / 2)));
            return Rational.Abs(v) < eps;
        }
        // Unbound symbols: polynomial identity testing. The expression is zero if it vanishes at several sample points
        // (exact for rational arithmetic); points where it is undefined are skipped.
        var vars = e.GetVariables().Where(n => !context.ContainsKey(n)).ToList();
        if (vars.Count == 0)
        {
            return false;
        }

        int vanished = 0;
        for (int k = 0; k < Samples.Length; k++)
        {
            var sample = context;
            for (int i = 0; i < vars.Count; i++)
            {
                sample = sample.With(vars[i], Samples[(k * 3 + i * 5) % Samples.Length]);
            }

            if (!TryValue(e, sample, out var sv))
            {
                continue;
            }

            if (sv.IsZero) { vanished++; continue; }
            if (IsRational(e, sample))
            {
                return false;
            }

            var eps = new Rational(1, BigInteger.Pow(10, Math.Max(4, context.Digits / 2)));
            if (Rational.Abs(sv) >= eps)
            {
                return false;
            }

            vanished++;
        }

        // a polynomial in free letters is decided by its coefficients, since it can vanish at every sample point
        return vanished >= 2
            && (vars.Count != e.GetVariables().Count || Decompositions.PolynomialEntries(new Matrix(new[,] { { e } })) is not { } p || p.Entries[0, 0].IsZero);
    }

    private static readonly Rational[] Samples =
        [new(7, 3), new(-11, 5), new(13, 2), new(17), new(-19, 7), new(23, 11), new(29, 4)];

    /// <summary>Constants are folded to a single rational, everything else is simplified.</summary>
    internal static Expression Fold(Expression e, EvaluationContext? context = null)
        => IsRational(e, context) && TryValue(e, context, out var v) ? Expression.Constant(v) : e.Simplify();

    internal static bool IsEqual(Expression a, Expression b, EvaluationContext? context = null)
        => a.Equals(b) || IsZero(a - b, context);

    internal static bool IsOne(Expression e, EvaluationContext? context = null)
        => TryValue(e, context, out var v) && IsRational(e, context) && v.IsOne;

    internal static bool IsZeroVector(Vector v, EvaluationContext? context = null)
        => v.Elements.All(e => IsZero(e, context));

    /// <summary>Entries as exact rationals, or <c>false</c> if some entry is symbolic or irrational.</summary>
    internal static bool TryRationals(Matrix m, EvaluationContext? context, out Rational[,] result)
    {
        result = new Rational[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                var e = m[i, j];
                if (!IsRational(e, context) || !TryValue(e, context, out result[i, j]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Entries as exact rationals, or <c>false</c> if some entry is symbolic or irrational.</summary>
    internal static bool TryRationals(Matrix<Expression> m, EvaluationContext? context, out Rational[,] result)
    {
        result = new Rational[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                var e = m[i, j];
                if (!IsRational(e, context) || !TryValue(e, context, out result[i, j]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Square root of a rational as an expression: a constant when it is a perfect square, else <c>sqrt(c)</c>.</summary>
    internal static Expression SqrtOf(Rational value)
    {
        if (value.IsNegative)
        {
            throw new ArgumentException("Square root of a negative number is not real.", nameof(value));
        }

        var r = RationalMath.Sqrt(value);
        return r * r == value ? Expression.Constant(r) : Expression.Sqrt(Expression.Constant(value));
    }

    /// <summary>
    /// Square root of a non-negative real number $x = a + b\sqrt d$ of a quadratic field, denested where possible:
    /// $\sqrt{a + b\sqrt d} = \sqrt{u} + \operatorname{sgn}(b)\sqrt{v}$ with $u, v = (a \pm c)/2$ exactly when
    /// $a^2 - b^2 d = c^2$ is the square of a rational $c \ge 0$ (squaring gives $u + v = a$ and $4uv = b^2 d$, so
    /// $u, v$ are the roots of $z^2 - az + b^2d/4$). Otherwise $\sqrt{a + b\sqrt d}$ cannot be written as $\sqrt u \pm \sqrt v$
    /// with rational $u, v$, and the nested root is returned.
    /// </summary>
    internal static Expression SqrtOf(AlgebraicNumber x)
    {
        if (!x.IsReal)
        {
            throw new ArgumentException("Square root of a non-real number.", nameof(x));
        }

        if (x.IsRational)
        {
            return SqrtOf(x.A);
        }

        if (x.RealSign < 0)
        {
            throw new ArgumentException("Square root of a negative number is not real.", nameof(x));
        }

        Rational a = x.A, b = x.B, d = x.D;
        var c2 = a * a - b * b * d;
        if (!c2.IsNegative)
        {
            var c = RationalMath.Sqrt(c2);
            if (c * c == c2)
            {
                var u = (a + c) / 2;
                var v = (a - c) / 2;     // u >= v >= 0 because a > 0 and c <= a
                var su = SqrtOf(u);
                Expression result = v.IsZero ? su : b.IsNegative ? su - SqrtOf(v) : su + SqrtOf(v);
                var folded = result.Simplify();
                Steps.AddFormula("Denest the square root",
                    $@"\sqrt{{{x.ToLatex()}}} = {LatexFormatter.Format(folded)}", rule: "denesting (a^2 - b^2 d is a square)");
                return folded;
            }
        }
        return Expression.Sqrt(x.ToExpression());
    }

    /// <summary>Square root of an expression, folded to a constant when the radicand is a rational perfect square.</summary>
    internal static Expression SqrtOf(Expression value, EvaluationContext? context = null)
    {
        if (IsRational(value, context) && TryValue(value, context, out var v) && !v.IsNegative)
        {
            return SqrtOf(v);
        }

        return Expression.Sqrt(value.Simplify());
    }

    internal static Matrix ToMatrix(Rational[,] a)
    {
        var e = new Expression[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < e.GetLength(0); i++)
        {
            for (int j = 0; j < e.GetLength(1); j++)
            {
                e[i, j] = Expression.Constant(a[i, j]);
            }
        }

        return new Matrix(e);
    }

    internal static Expression[,] ToArray(Matrix m) => (Expression[,])m.Elements.Clone();

    internal static Expression[,] ToArray(Matrix<Expression> m)
    {
        var a = new Expression[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                a[i, j] = m[i, j];
            }
        }

        return a;
    }

    internal static string MatrixLatex(Matrix m) => MatrixLatex(m.Rows, m.Columns, (i, j) => LatexFormatter.Format(m[i, j]), -1);

    internal static string MatrixLatex(int rows, int cols, Func<int, int, string> cell, int separatorAfter)
    {
        var sb = new StringBuilder();
        if (separatorAfter > 0)
        {
            sb.Append(@"\left(\begin{array}{").Append(new string('c', separatorAfter)).Append('|').Append(new string('c', cols - separatorAfter)).Append('}');
        }
        else
        {
            sb.Append(@"\begin{pmatrix}");
        }

        for (int i = 0; i < rows; i++)
        {
            if (i > 0)
            {
                sb.Append(@" \\ ");
            }

            for (int j = 0; j < cols; j++)
            {
                if (j > 0)
                {
                    sb.Append(" & ");
                }

                sb.Append(cell(i, j));
            }
        }
        sb.Append(separatorAfter > 0 ? @"\end{array}\right)" : @"\end{pmatrix}");
        return sb.ToString();
    }
}

/// <summary>Arithmetic used by the elimination algorithm, so the same code serves exact rationals and symbolic entries.</summary>
internal sealed class Field<T>
{
    public required T Zero { get; init; }
    public required T One { get; init; }
    public required Func<T, bool> IsZero { get; init; }
    public required Func<T, bool> IsOne { get; init; }
    public required Func<T, T, T> Sub { get; init; }
    public required Func<T, T, T> Mul { get; init; }
    public required Func<T, T, T> Div { get; init; }
    public required Func<T, string> Latex { get; init; }
    public Func<T, T, T>? AddOp { get; init; }
    public T Add(T a, T b) => AddOp is { } add ? add(a, b) : Sub(a, Sub(Zero, b));
}

internal static class Fields
{
    public static readonly Field<Rational> Rationals = new()
    {
        Zero = Rational.Zero,
        One = Rational.One,
        IsZero = r => r.IsZero,
        IsOne = r => r.IsOne,
        Sub = (a, b) => a - b,
        Mul = (a, b) => a * b,
        Div = (a, b) => a / b,
        Latex = r => LatexFormatter.Format(r),
    };

    /// <summary>Exact arithmetic in $\mathbb{Q}(\sqrt d, i)$ (eigenvalues that are roots of quadratics or biquadratic quartics).</summary>
    public static readonly Field<AlgebraicNumber> Algebraic = new()
    {
        Zero = AlgebraicNumber.Zero,
        One = AlgebraicNumber.One,
        IsZero = z => z.IsZero,
        IsOne = z => z == AlgebraicNumber.One,
        Sub = (a, b) => a - b,
        Mul = (a, b) => a * b,
        Div = (a, b) => a / b,
        Latex = z => z.ToLatex(),
    };

    /// <summary>Exact arithmetic in a number field $\mathbb{Q}(\theta)$ (roots of an irreducible factor of any degree).</summary>
    public static Field<NumberFieldElement> Of(NumberField k) => new()
    {
        Zero = k.Zero,
        One = k.One,
        IsZero = z => z.IsZero,
        IsOne = z => z == k.One,
        Sub = (a, b) => a - b,
        AddOp = (a, b) => a + b,
        Mul = (a, b) => a * b,
        Div = (a, b) => a / b,
        Latex = z => z.ToString(),
    };

    public static Field<Expression> Expressions(EvaluationContext? context) => new()
    {
        Zero = Expression.Constant(Rational.Zero),
        One = Expression.Constant(Rational.One),
        IsZero = e => Exact.IsZero(e, context),
        IsOne = e => Exact.IsOne(e, context),
        Sub = (a, b) => (a - b).Simplify(),
        Mul = (a, b) => (a * b).Simplify(),
        Div = (a, b) => (a / b).Simplify(),
        Latex = e => LatexFormatter.Format(e),
    };
}

/// <summary>Result of <see cref="LinearSystems.RowReduce(Matrix, bool, EvaluationContext?)"/>.</summary>
/// <param name="Matrix">The row echelon form (or reduced row echelon form).</param>
/// <param name="Rank">Number of pivots.</param>
/// <param name="PivotColumns">Column index of each pivot.</param>
/// <param name="RowSwaps">Number of row exchanges performed.</param>
public sealed partial record RowEchelon(Matrix Matrix, int Rank, ImmutableArray<int> PivotColumns, int RowSwaps);

/// <summary>Kind of solution set of a linear system.</summary>
public enum LinearSystemKind
{
    /// <summary>Exactly one solution.</summary>
    Unique,
    /// <summary>Infinitely many solutions (a particular solution plus the null space).</summary>
    Infinite,
    /// <summary>No solution.</summary>
    Inconsistent,
}

/// <summary>Solution set of $Ax = b$: <see cref="Particular"/> + any combination of <see cref="NullSpace"/>.</summary>
public sealed partial record LinearSystemSolution(LinearSystemKind Kind, Vector? Particular, ImmutableArray<Vector> NullSpace)
{
    /// <summary>The solution of a uniquely solvable system; throws <see cref="InvalidOperationException"/> if there is none or infinitely many.</summary>
    public Vector Unique => Kind == LinearSystemKind.Unique && Particular is not null
        ? Particular
        : throw new InvalidOperationException($"The system has no unique solution ({Kind})");

    /// <summary>$\operatorname{rank} A$.</summary>
    public int Rank { get; init; }

    /// <summary>$\operatorname{rank}(A \mid b)$; the system is solvable iff it equals <see cref="Rank"/> (Rouché–Capelli).</summary>
    public int AugmentedRank { get; init; }

    /// <summary>
    /// The general solution $x = x_p + t_1 v_1 + \dots + t_k v_k$ with the null-space basis $v_j$ and free parameters named
    /// <paramref name="parameters"/> (default <c>t1</c>, <c>t2</c>, ...); <c>null</c> for an inconsistent system.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public Vector? GeneralSolution(params string[] parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return GeneralSolution(parameters.Length >= NullSpace.Length
            ? VariableList.Create([.. parameters.Take(NullSpace.Length).Select(Expression.Variable)])
            : VariableList.Empty);
    }

    /// <summary>
    /// The general solution with the free parameters given as variables: <c>solution.GeneralSolution(s, t)</c>; one variable per
    /// null-space vector (further ones are not used), or none for the default <c>t1</c>, <c>t2</c>, ...
    /// </summary>
    /// <exception cref="ArgumentException">Some, but too few, variables are given.</exception>
    public Vector? GeneralSolution(params VariableList parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Count > 0 && parameters.Count < NullSpace.Length)
        {
            throw new ArgumentException($"The solution has {NullSpace.Length} free parameters, but {parameters} was given.", nameof(parameters));
        }

        if (Particular is null)
        {
            return null;
        }

        var free = parameters.Count > 0 ? parameters : VariableList.FromNames(Enumerable.Range(1, NullSpace.Length).Select(k => $"t{k}"));
        var x = new Expression[Particular.Dimension];
        for (int i = 0; i < x.Length; i++)
        {
            var e = Particular[i];
            for (int k = 0; k < NullSpace.Length; k++)
            {
                if (!Exact.IsZero(NullSpace[k][i]))
                {
                    e = e + NullSpace[k][i] * free[k];
                }
            }

            x[i] = e.Simplify();
        }
        return new Vector(x);
    }
}

/// <summary>
/// Gaussian elimination, rank, determinant, inverse and linear systems with exact arithmetic and step reporting.
/// </summary>
/// <remarks>
/// Entries that are rational numbers (or expressions that evaluate exactly with the given context) are processed
/// with <see cref="Rational"/> arithmetic; symbolic entries are processed as simplified expressions, where a pivot
/// counts as zero when its simplified form is the constant $0$. Every row operation is reported through <see cref="Steps"/>.
/// </remarks>
public static class LinearSystems
{
    private static Rational[,]? ToRationalsOrNull(Matrix<Expression> a, EvaluationContext? context)
        => Exact.TryRationals(a, context, out var r) ? r : null;

    private static int RankOf(Rational[,] r)
    {
        int rows = r.GetLength(0), cols = r.GetLength(1);
        if (FractionFreeElimination.TryFullRank([.. r.Cast<Rational>()], rows, cols, out int full))
        {
            return full;
        }

        return TryFast(r, cols, false, out var pivots, out _)
            ? pivots.Count
            : Eliminate(r, cols, Fields.Rationals, false, false, -1, "matrix").Rank;
    }

    // without steps to report, rational matrices are eliminated in integers; false leaves the array unchanged
    private static bool TryFast(Rational[,] m, int pivotColumns, bool reduced, out List<int> pivots, out Rational det)
    {
        int rows = m.GetLength(0), cols = m.GetLength(1);
        var flat = new Rational[rows * cols];
        var span = MemoryMarshal.CreateSpan(ref Unsafe.As<byte, Rational>(ref MemoryMarshal.GetArrayDataReference((Array)m)), m.Length);
        span.CopyTo(flat);
        pivots = [];
        if (!FractionFreeElimination.TryRun(flat, rows, cols, pivotColumns, reduced, pivots, out det))
        {
            return false;
        }

        flat.CopyTo(span);
        return true;
    }

    internal static (int Rank, List<int> Pivots, int Swaps, T PivotProduct) Eliminate<T>(
        T[,] m, int pivotColumns, Field<T> f, bool normalize, bool backward, int separator, string name, bool quiet = false)
    {
        int rows = m.GetLength(0), cols = m.GetLength(1);
        var pivots = new List<int>();
        int swaps = 0, row = 0;
        bool record = !quiet && Steps.IsRecording;
        string Snapshot() => Exact.MatrixLatex(rows, cols, (i, j) => f.Latex(m[i, j]), separator);
        T pivotProduct = default!;
        bool first = true;

        if (record)
        {
            Steps.AddFormula($"Start: {name}", Snapshot());
        }

        for (int col = 0; col < pivotColumns && row < rows; col++)
        {
            int p = -1;
            for (int r = row; r < rows; r++)
            {
                if (!f.IsZero(m[r, col])) { p = r; break; }
            }

            if (p < 0)
            {
                continue;
            }

            if (p != row)
            {
                for (int j = 0; j < cols; j++)
                {
                    (m[row, j], m[p, j]) = (m[p, j], m[row, j]);
                }

                swaps++;
                if (record)
                {
                    Steps.AddFormula($"The entry in row {row + 1}, column {col + 1} is zero: exchange rows {row + 1} and {p + 1}",
                    Snapshot(), "row exchange");
                }
            }

            pivots.Add(col);
            var pivot = m[row, col];
            if (record)
            {
                Steps.AddFormula($"Pivot in row {row + 1}, column {col + 1}", $"p = {f.Latex(pivot)}", "pivot");
            }

            pivotProduct = first ? pivot : f.Mul(pivotProduct, pivot);
            first = false;

            if (normalize && !f.IsOne(pivot))
            {
                for (int j = col; j < cols; j++)
                {
                    m[row, j] = f.Div(m[row, j], pivot);
                }

                if (record)
                {
                    Steps.AddFormula($"Divide row {row + 1} by {f.Latex(pivot)} so that the pivot becomes 1",
                    Snapshot(), "scale row");
                }
            }

            for (int r = backward ? 0 : row + 1; r < rows; r++)
            {
                if (r == row || f.IsZero(m[r, col]))
                {
                    continue;
                }

                var factor = normalize ? m[r, col] : f.Div(m[r, col], m[row, col]);
                for (int j = col; j < cols; j++)
                {
                    m[r, j] = f.Sub(m[r, j], f.Mul(factor, m[row, j]));
                }

                m[r, col] = f.Zero;
                if (record)
                {
                    Steps.AddFormula($"Row {r + 1} := row {r + 1} - ({f.Latex(factor)}) * row {row + 1}",
                    Snapshot(), "row operation");
                }
            }
            row++;
        }
        return (pivots.Count, pivots, swaps, pivotProduct);
    }

    private static RowEchelon Reduce(Matrix<Expression> a, bool reduced, EvaluationContext? context)
    {
        int rank, swaps;
        List<int> pivots;
        Matrix result;
        var r = ToRationalsOrNull(a, context);
        if (r is not null)
        {
            (rank, pivots, swaps, _) = Eliminate(r, a.Columns, Fields.Rationals, reduced, reduced, -1, "matrix");
            result = Exact.ToMatrix(r);
        }
        else
        {
            var e = Exact.ToArray(a);
            (rank, pivots, swaps, _) = Eliminate(e, a.Columns, Fields.Expressions(context), reduced, reduced, -1, "matrix");
            result = new Matrix(e);
        }
        return new RowEchelon(result, rank, [.. pivots], swaps);
    }

    /// <inheritdoc cref="RowReduce(Matrix{Expression}, bool, EvaluationContext?)"/>
    public static RowEchelon RowReduce(Matrix a, bool reduced = true, EvaluationContext? context = null) => RowReduce((Matrix<Expression>)a, reduced, context);

    /// <summary>
    /// Gaussian elimination. With <paramref name="reduced"/> the result is the reduced row echelon form (pivots scaled to 1,
    /// zeros above and below); otherwise a row echelon form obtained by forward elimination only.
    /// A zero pivot is exchanged with the first row below it that has a non-zero entry in the column.
    /// Every row operation is reported as a step.
    /// </summary>
    public static RowEchelon RowReduce(Matrix<Expression> a, bool reduced = true, EvaluationContext? context = null)
        => Reduce(a, reduced, context);

    /// <inheritdoc cref="Rank(Matrix{Expression}, EvaluationContext?)"/>
    public static int Rank(Matrix a, EvaluationContext? context = null) => Rank((Matrix<Expression>)a, context);

    /// <summary>Rank: the number of pivots of the elimination (exact for rational entries).</summary>
    public static int Rank(Matrix<Expression> a, EvaluationContext? context = null)
    {
        using (Steps.Section("Rank by forward elimination"))
        {
            var rank = !Steps.IsRecording && ToRationalsOrNull(a, context) is { } r ? RankOf(r) : Reduce(a, false, context).Rank;
            Steps.Add($"The echelon form has {rank} non-zero row(s), so the rank is {rank}");
            return rank;
        }
    }

    /// <inheritdoc cref="Determinant(Matrix{Expression}, EvaluationContext?)"/>
    public static Expression Determinant(Matrix a, EvaluationContext? context = null) => Determinant((Matrix<Expression>)a, context);

    /// <summary>
    /// Determinant by forward elimination: $\det A = (-1)^s \prod p_i$ with $s$ row exchanges and pivots $p_i$.
    /// Exact for rational entries; symbolic entries give a simplified expression (a symbolic pivot is assumed non-zero
    /// unless it simplifies to $0$).
    /// </summary>
    public static Expression Determinant(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new InvalidOperationException("Determinant is only defined for square matrices");
        }

        int n = a.Rows;
        var r = ToRationalsOrNull(a, context);
        if (r is not null)
        {
            if (Steps.IsRecording || !TryFast(r, n, false, out _, out var det))
            {
                var (rank, _, swaps, prod) = Eliminate(r, n, Fields.Rationals, false, false, -1, "matrix");
                det = rank < n ? Rational.Zero : (swaps % 2 == 0 ? prod : -prod);
            }

            Steps.AddFormula("Determinant = product of the pivots, with sign $(-1)^s$ for $s$ row exchanges",
                $@"\det A = {LatexFormatter.Format(det)}", "elimination");
            return Expression.Constant(det);
        }
        var e = Exact.ToArray(a);
        var f = Fields.Expressions(context);
        var (rk, _, sw, pr) = Eliminate(e, n, f, false, false, -1, "matrix");
        return rk < n ? f.Zero : (sw % 2 == 0 ? pr : f.Sub(f.Zero, pr));
    }

    /// <inheritdoc cref="Inverse(Matrix{Expression}, EvaluationContext?)"/>
    public static Matrix Inverse(Matrix a, EvaluationContext? context = null) => (Matrix)Inverse((Matrix<Expression>)a, context);

    /// <summary>
    /// Inverse by Gauss-Jordan elimination of $(A \mid I)$. Throws <see cref="InvalidOperationException"/> for a singular matrix.
    /// </summary>
    public static Matrix<Expression> Inverse(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new InvalidOperationException("Inverse is only defined for square matrices");
        }

        int n = a.Rows;
        var r = ToRationalsOrNull(a, context);
        if (r is not null)
        {
            var aug = new Rational[n, 2 * n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++) { aug[i, j] = r[i, j]; aug[i, n + j] = i == j ? Rational.One : Rational.Zero; }
            }

            int rank = !Steps.IsRecording && TryFast(aug, n, true, out var found, out _)
                ? found.Count
                : Eliminate(aug, n, Fields.Rationals, true, true, n, "(A | I)").Rank;
            if (rank < n)
            {
                throw new InvalidOperationException("Matrix is singular (determinant = 0)");
            }

            var inv = new Rational[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    inv[i, j] = aug[i, n + j];
                }
            }

            var result = Exact.ToMatrix(inv);
            Steps.AddFormula("The right half is the inverse", $@"A^{{-1}} = {Exact.MatrixLatex(result)}");
            return result;
        }
        var f = Fields.Expressions(context);
        var eaug = new Expression[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++) { eaug[i, j] = a[i, j]; eaug[i, n + j] = Expression.Constant(i == j ? Rational.One : Rational.Zero); }
        }

        var (rk, _, _, _) = Eliminate(eaug, n, f, true, true, n, "(A | I)");
        if (rk < n)
        {
            throw new InvalidOperationException("Matrix is singular (determinant = 0)");
        }

        var einv = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                einv[i, j] = eaug[i, n + j];
            }
        }

        return new Matrix<Expression>(einv);
    }

    /// <inheritdoc cref="Solve(Matrix{Expression}, Vector, EvaluationContext?)"/>
    public static LinearSystemSolution Solve(Matrix a, Vector b, EvaluationContext? context = null) => Solve((Matrix<Expression>)a, b, context);

    /// <summary>
    /// Solves $Ax = b$ by Gauss-Jordan elimination of the augmented matrix and classifies the solution set:
    /// unique, infinite (particular solution with free variables set to $0$ plus a null-space basis) or inconsistent.
    /// </summary>
    public static LinearSystemSolution Solve(Matrix<Expression> a, Vector b, EvaluationContext? context = null)
    {
        if (a.Rows != b.Dimension)
        {
            throw new ArgumentException("Right-hand side has the wrong dimension.", nameof(b));
        }

        int m = a.Rows, n = a.Columns;
        var aug = new Expression[m, n + 1];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                aug[i, j] = a[i, j];
            }

            aug[i, n] = b[i];
        }
        var f = Fields.Expressions(context);
        Expression[,] red;
        List<int> pivots;
        var rat = ToRationalsOrNull(new Matrix<Expression>(aug), context);
        if (rat is not null)
        {
            if (Steps.IsRecording || !TryFast(rat, n, true, out pivots, out _))
            {
                (_, pivots, _, _) = Eliminate(rat, n, Fields.Rationals, true, true, n, "(A | b)");
            }

            red = Exact.ToArray(Exact.ToMatrix(rat));
        }
        else
        {
            red = aug;
            (_, pivots, _, _) = Eliminate(red, n, f, true, true, n, "(A | b)");
        }

        int rank = pivots.Count, augmentedRank = rank, contradiction = -1;
        for (int i = rank; i < m; i++)
        {
            if (!f.IsZero(red[i, n])) { augmentedRank = rank + 1; contradiction = i; break; }
        }

        Steps.AddFormula("Rank criterion (Rouché–Capelli): solvable iff rank A = rank (A | b); unique iff moreover rank = number of unknowns",
            $@"\operatorname{{rank}} A = {rank},\quad \operatorname{{rank}}(A \mid b) = {augmentedRank},\quad n = {n}", "rank criterion");
        if (contradiction >= 0)
        {
            Steps.Add($"Row {contradiction + 1} reads 0 = {red[contradiction, n]}: the system is inconsistent");
            return new LinearSystemSolution(LinearSystemKind.Inconsistent, null, []) { Rank = rank, AugmentedRank = augmentedRank };
        }

        var particular = new Expression[n];
        Array.Fill(particular, f.Zero);
        for (int i = 0; i < pivots.Count; i++)
        {
            particular[pivots[i]] = red[i, n];
        }

        var free = Enumerable.Range(0, n).Where(c => !pivots.Contains(c)).ToList();
        var basis = ImmutableArray.CreateBuilder<Vector>();
        foreach (var fc in free)
        {
            var v = new Expression[n];
            Array.Fill(v, f.Zero);
            v[fc] = Expression.Constant(Rational.One);
            for (int i = 0; i < pivots.Count; i++)
            {
                v[pivots[i]] = f.Sub(f.Zero, red[i, fc]);
            }

            basis.Add(new Vector(v));
        }

        if (free.Count == 0)
        {
            Steps.Add("Every column has a pivot: the solution is unique");
            return new LinearSystemSolution(LinearSystemKind.Unique, new Vector(particular), []) { Rank = rank, AugmentedRank = augmentedRank };
        }
        Steps.Add($"{free.Count} free variable(s): infinitely many solutions (particular solution plus null space)");
        return new LinearSystemSolution(LinearSystemKind.Infinite, new Vector(particular), basis.ToImmutable()) { Rank = rank, AugmentedRank = augmentedRank };
    }

    /// <inheritdoc cref="Cramer(Matrix{Expression}, Vector, EvaluationContext?)"/>
    public static Vector Cramer(Matrix a, Vector b, EvaluationContext? context = null) => Cramer((Matrix<Expression>)a, b, context);

    /// <summary>
    /// Cramer's rule for a square system with $\det A \ne 0$: $x_i = \det A_i / \det A$, where $A_i$ is $A$ with column $i$
    /// replaced by $b$. Works for symbolic entries too (the determinants are expanded).
    /// </summary>
    /// <exception cref="InvalidOperationException">$\det A = 0$ (the rule does not apply; use <see cref="Solve(Matrix, Vector, EvaluationContext?)"/>).</exception>
    public static Vector Cramer(Matrix<Expression> a, Vector b, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new ArgumentException("Cramer's rule needs a square matrix.", nameof(a));
        }

        if (a.Rows != b.Dimension)
        {
            throw new ArgumentException("Right-hand side has the wrong dimension.", nameof(b));
        }

        int n = a.Rows;
        Expression Det(Matrix<Expression> m)
        {
            var r = ToRationalsOrNull(m, context);
            if (r is null)
            {
                return MatrixOperations.Determinant(m).Simplify();
            }

            var (rank, _, swaps, prod) = Eliminate(r, n, Fields.Rationals, false, false, -1, "", true);
            return Expression.Constant(rank < n ? Rational.Zero : swaps % 2 == 0 ? prod : -prod);
        }
        var d = Det(a);
        Steps.AddFormula("Determinant of the coefficient matrix", $@"D = \det A = {LatexFormatter.Format(d)}", "Cramer's rule");
        if (Exact.IsZero(d, context))
        {
            throw new InvalidOperationException("det A = 0: Cramer's rule does not apply (the system has no or infinitely many solutions).");
        }

        var x = new Expression[n];
        for (int i = 0; i < n; i++)
        {
            var e = Exact.ToArray(a);
            for (int k = 0; k < n; k++)
            {
                e[k, i] = b[k];
            }

            var di = Det(new Matrix<Expression>(e));
            x[i] = Exact.Fold(di / d, context);
            Steps.AddFormula($"Replace column {i + 1} by b",
                $@"D_{{{i + 1}}} = {LatexFormatter.Format(di)},\quad x_{{{i + 1}}} = \frac{{D_{{{i + 1}}}}}{{D}} = {LatexFormatter.Format(x[i])}", "Cramer's rule");
        }
        return new Vector(x);
    }

    /// <inheritdoc cref="LeastSquares(Matrix{Expression}, Vector, EvaluationContext?)"/>
    public static Vector LeastSquares(Matrix a, Vector b, EvaluationContext? context = null) => LeastSquares((Matrix<Expression>)a, b, context);

    /// <summary>
    /// Least-squares solution of an (over-determined or inconsistent) system: $x = A^+b$ minimises $\|Ax - b\|_2$ and has the
    /// smallest norm among all minimisers; for full column rank it is the solution of the normal equations
    /// $A^{\mathsf T}Ax = A^{\mathsf T}b$. Exact for rational entries.
    /// </summary>
    public static Vector LeastSquares(Matrix<Expression> a, Vector b, EvaluationContext? context = null)
    {
        if (a.Rows != b.Dimension)
        {
            throw new ArgumentException("Right-hand side has the wrong dimension.", nameof(b));
        }

        var pinv = ExpressionDecompositions.PseudoInverse(a, context);
        var x = pinv * b.ToGeneric();
        var result = new Vector([.. Enumerable.Range(0, x.Dimension).Select(i => Exact.Fold(x[i], context))]);
        Steps.AddFormula("Least-squares solution", $@"x = A^+ b = {Exact.MatrixLatex(result.Dimension, 1, (i, _) => LatexFormatter.Format(result[i]), -1)}", "least squares");
        return result;
    }

    /// <inheritdoc cref="NullSpace(Matrix{Expression}, EvaluationContext?)"/>
    public static ImmutableArray<Vector> NullSpace(Matrix a, EvaluationContext? context = null) => NullSpace((Matrix<Expression>)a, context);

    /// <summary>Basis of the null space $\{x : Ax = 0\}$.</summary>
    public static ImmutableArray<Vector> NullSpace(Matrix<Expression> a, EvaluationContext? context = null)
    {
        var zero = new Vector([.. Enumerable.Repeat<Expression>(Expression.Constant(Rational.Zero), a.Rows)]);
        return Solve(a, zero, context).NullSpace;
    }
}
