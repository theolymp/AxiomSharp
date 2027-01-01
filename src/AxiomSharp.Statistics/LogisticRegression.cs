using System.Numerics;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Optimization;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Statistics;

/// <summary>A fitted logistic model $P(y = 1 \mid x) = 1/(1 + e^{-(\beta_0 + \beta_1 x_1 + \dots)})$. All numbers are rounded.</summary>
/// <param name="Coefficients">$\beta_0$ (intercept) followed by one coefficient per variable.</param>
/// <param name="LogLikelihood">The maximised log-likelihood.</param>
/// <param name="Iterations">The number of Newton steps.</param>
/// <param name="Digits">The precision of the fit: the coefficients of the standardised variables $(x_j - c_j)/s_j$ are correct to this many places.</param>
/// <param name="Centers">The column means $c_j$.</param>
/// <param name="Scales">The largest distances $s_j$ from the column means.</param>
public sealed partial record LogisticFit(ImmutableArray<Rational> Coefficients, Rational LogLikelihood, int Iterations, int Digits,
    ImmutableArray<Rational> Centers, ImmutableArray<Rational> Scales)
{
    /// <summary>
    /// The fitted probability at <paramref name="x"/>, to <paramref name="digits"/> decimal places (default: 20, or as many as the
    /// fit supports). The fit supports at most <see cref="Digits"/> places, and fewer far away from the data.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">More places are asked for than the fit supports.</exception>
    public Rational Probability(IReadOnlyList<Rational> x, int? digits = null)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Count != Coefficients.Length - 1)
        {
            throw new ArgumentException("One value per variable is needed.", nameof(x));
        }

        var eta = Coefficients[0];
        var size = Rational.One;
        for (int j = 0; j < x.Count; j++)
        {
            eta += Coefficients[j + 1] * x[j];
            size += Rational.Abs(x[j] - Centers[j]) / Scales[j];
        }

        // the error of eta grows with size; the coefficients carry three guard places
        int supported = Math.Min(Digits, Digits + 3 - Rational.Ceiling(size).Numerator.ToString(System.Globalization.CultureInfo.InvariantCulture).Length);
        int places = digits ?? Math.Max(1, Math.Min(20, supported));
        ArgumentOutOfRangeException.ThrowIfLessThan(places, 1, nameof(digits));
        if (places > supported)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), places,
                $"The fit supports {Math.Max(0, supported)} places at this point; fit with more digits.");
        }

        return RationalMath.Round(LogisticRegression.Logistic(eta, places + 5), places);
    }
}

/// <summary>
/// Maximum likelihood logistic regression by Newton's method. Whether a finite maximum exists is decided exactly first: it does
/// not if some hyperplane separates the two classes, possibly with points on it (Albert and Anderson).
/// </summary>
public static class LogisticRegression
{
    /// <summary>The largest <c>digits</c>.</summary>
    public const int MaxDigits = 100;

    private const int MaxIterations = 200;

    /// <summary>
    /// True if a hyperplane separates the classes (completely or quasi-completely), so that the likelihood has no finite
    /// maximum. Decided by an exact linear program.
    /// </summary>
    public static bool IsSeparable(Rational[,] x, IReadOnlyList<bool> y)
    {
        var design = Design(x, y);
        // dependent columns do not change the set of values x . beta
        return Separable(Columns(design, IndependentColumns(design)), y);
    }

    /// <summary>Fits the model; each row of <paramref name="x"/> is an observation. An intercept is added.</summary>
    /// <exception cref="ArgumentException">The columns are linearly dependent (with the intercept).</exception>
    /// <exception cref="InvalidOperationException">The data are separable: there is no finite maximum.</exception>
    public static LogisticFit Fit(Rational[,] x, IReadOnlyList<bool> y, int digits = 20)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
        var design = Design(x, y);
        if (IndependentColumns(design).Count < design.GetLength(1))
        {
            throw new ArgumentException("The columns (with the intercept) are linearly dependent.", nameof(x));
        }

        if (Separable(design, y))
        {
            throw new InvalidOperationException("The classes are separable: the likelihood has no finite maximum.");
        }

        int n = design.GetLength(0), p = design.GetLength(1), work = digits + 20;
        var tolerance = new Rational(1, BigInteger.Pow(10, digits + 3));
        // Newton's method works on centred columns scaled to [-1, 1], so that the unit of a variable does not matter
        var centers = new Rational[p];
        var scales = new Rational[p];
        scales[0] = Rational.One;
        for (int j = 1; j < p; j++)
        {
            for (int i = 0; i < n; i++)
            {
                centers[j] += design[i, j];
            }

            centers[j] /= n;
            for (int i = 0; i < n; i++)
            {
                design[i, j] -= centers[j];
                var distance = Rational.Abs(design[i, j]);
                scales[j] = distance > scales[j] ? distance : scales[j];
            }

            for (int i = 0; i < n; i++)
            {
                design[i, j] /= scales[j];
            }
        }

        var beta = new Rational[p];
        var likelihood = LogLikelihood(design, y, beta, work);
        for (int iteration = 1; iteration <= MaxIterations; iteration++)
        {
            var system = new Rational[p, p + 1];
            for (int i = 0; i < n; i++)
            {
                var q = Logistic(Eta(design, i, beta), work);
                var weight = RationalMath.Round(q * (1 - q), work);
                var residual = (y[i] ? Rational.One : Rational.Zero) - q;
                for (int j = 0; j < p; j++)
                {
                    system[j, p] += design[i, j] * residual;
                    for (int k = 0; k < p; k++)
                    {
                        system[j, k] += weight * design[i, j] * design[i, k];
                    }
                }
            }

            var step = Solve(system, work);
            var scale = Rational.One;
            Rational[] next;
            Rational value;
            while (true)
            {
                next = [.. beta.Select((b, j) => RationalMath.Round(b + scale * step[j], work))];
                value = LogLikelihood(design, y, next, work);
                // half the step while it overshoots (the slack allows for rounding)
                if (value >= likelihood - tolerance || scale < new Rational(1, 1 << 30))
                {
                    break;
                }

                scale /= 2;
            }

            beta = next;
            likelihood = value;
            if (step.All(s => Rational.Abs(s) <= tolerance))
            {
                var coefficients = new Rational[p];
                for (int j = p - 1; j >= 0; j--)
                {
                    var b = RationalMath.Round(beta[j], digits + 3);
                    coefficients[j] = j == 0 ? coefficients[0] + b : b / scales[j];
                    if (j > 0)
                    {
                        coefficients[0] -= coefficients[j] * centers[j];
                    }
                }

                return new LogisticFit([.. coefficients], RationalMath.Round(likelihood, digits), iteration, digits,
                    [.. centers.Skip(1)], [.. scales.Skip(1)]);
            }
        }

        throw new InvalidOperationException($"Newton's method did not converge in {MaxIterations} steps.");
    }

    internal static Rational Logistic(Rational eta, int digits)
    {
        // beyond this the result is 0 or 1 to the requested places
        if (Rational.Abs(eta) > 3 * digits)
        {
            return eta.IsPositive ? Rational.One : Rational.Zero;
        }

        var p = Rational.One / (1 + RationalMath.Exp(-Rational.Abs(eta), digits));
        return RationalMath.Round(eta.IsNegative ? 1 - p : p, digits);
    }

    private static Rational Eta(Rational[,] design, int row, Rational[] beta)
    {
        var eta = Rational.Zero;
        for (int j = 0; j < beta.Length; j++)
        {
            eta += design[row, j] * beta[j];
        }

        return eta;
    }

    private static Rational LogLikelihood(Rational[,] design, IReadOnlyList<bool> y, Rational[] beta, int digits)
    {
        var sum = Rational.Zero;
        for (int i = 0; i < y.Count; i++)
        {
            var margin = Eta(design, i, beta);
            if (!y[i])
            {
                margin = -margin;
            }

            var size = RationalMath.Round(Rational.Abs(margin), digits);
            var term = size > 3 * digits ? Rational.Zero : RationalMath.Ln(1 + RationalMath.Exp(-size, digits), digits);
            sum -= margin.IsNegative ? term + size : term;
        }

        return RationalMath.Round(sum, digits);
    }

    // Gauss-Jordan elimination on the augmented matrix; the entries are rounded to keep them short
    private static Rational[] Solve(Rational[,] a, int digits)
    {
        int p = a.GetLength(0);
        for (int c = 0; c < p; c++)
        {
            int pivot = c;
            for (int r = c + 1; r < p; r++)
            {
                if (Rational.Abs(a[r, c]) > Rational.Abs(a[pivot, c]))
                {
                    pivot = r;
                }
            }

            if (a[pivot, c].IsZero)
            {
                throw new InvalidOperationException("The Hessian is numerically singular; ask for more digits.");
            }

            for (int k = c; k <= p; k++)
            {
                (a[c, k], a[pivot, k]) = (a[pivot, k], a[c, k]);
            }

            for (int r = 0; r < p; r++)
            {
                if (r == c || a[r, c].IsZero)
                {
                    continue;
                }

                var factor = a[r, c] / a[c, c];
                for (int k = c; k <= p; k++)
                {
                    a[r, k] = RationalMath.Round(a[r, k] - factor * a[c, k], 2 * digits);
                }
            }
        }

        return [.. Enumerable.Range(0, p).Select(i => RationalMath.Round(a[i, p] / a[i, i], digits))];
    }

    // the data with a leading column of ones; checks the sizes
    private static Rational[,] Design(Rational[,] x, IReadOnlyList<bool> y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        int n = x.GetLength(0), p = x.GetLength(1) + 1;
        if (n != y.Count || n == 0)
        {
            throw new ArgumentException("One outcome per observation is needed.", nameof(y));
        }

        var design = new Rational[n, p];
        for (int i = 0; i < n; i++)
        {
            design[i, 0] = Rational.One;
            for (int j = 1; j < p; j++)
            {
                design[i, j] = x[i, j - 1];
            }
        }

        return design;
    }

    // the columns that are not linear combinations of earlier ones
    private static List<int> IndependentColumns(Rational[,] design)
    {
        int n = design.GetLength(0), p = design.GetLength(1);
        var echelon = (Rational[,])design.Clone();
        var independent = new List<int>();
        for (int column = 0; column < p && independent.Count < n; column++)
        {
            int rank = independent.Count, pivot = rank;
            while (pivot < n && echelon[pivot, column].IsZero)
            {
                pivot++;
            }

            if (pivot == n)
            {
                continue;
            }

            for (int k = column; k < p; k++)
            {
                (echelon[rank, k], echelon[pivot, k]) = (echelon[pivot, k], echelon[rank, k]);
            }

            for (int r = rank + 1; r < n; r++)
            {
                var factor = echelon[r, column] / echelon[rank, column];
                for (int k = column; k < p; k++)
                {
                    echelon[r, k] -= factor * echelon[rank, k];
                }
            }

            independent.Add(column);
        }

        return independent;
    }

    private static Rational[,] Columns(Rational[,] matrix, List<int> columns)
    {
        var result = new Rational[matrix.GetLength(0), columns.Count];
        for (int i = 0; i < result.GetLength(0); i++)
        {
            for (int j = 0; j < columns.Count; j++)
            {
                result[i, j] = matrix[i, columns[j]];
            }
        }

        return result;
    }

    // separable iff some beta has s_i x_i . beta >= 0 for all i and > 0 for one (full column rank):
    // maximise the sum of s_i x_i . (u - v) with 0 <= u, v <= 1
    private static bool Separable(Rational[,] design, IReadOnlyList<bool> y)
    {
        int n = design.GetLength(0), p = design.GetLength(1);
        var a = new Expression[n + 2 * p, 2 * p];
        var b = new Expression[n + 2 * p];
        var c = new Rational[2 * p];
        for (int i = 0; i < n + 2 * p; i++)
        {
            b[i] = Expression.Constant(i < n ? Rational.Zero : Rational.One);
            for (int j = 0; j < 2 * p; j++)
            {
                var entry = Rational.Zero;
                if (i < n)
                {
                    var signed = y[i] ? design[i, j % p] : -design[i, j % p];
                    entry = j < p ? -signed : signed;
                    c[j] -= entry;
                }
                else if (i - n == j)
                {
                    entry = Rational.One;
                }

                a[i, j] = Expression.Constant(entry);
            }
        }

        var result = LinearProgramming.SolveInequalityForm(new Vector([.. c.Select(v => (Expression)Expression.Constant(v))]), new Matrix(a),
            new Vector(b), maximize: true, maxIterations: 100_000);
        return result.Optimal
            ? result.ObjectiveValue.IsPositive
            : throw new InvalidOperationException("The separability test did not finish: " + result.Status);
    }
}
