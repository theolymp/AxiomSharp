using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Optimization;

/// <summary>Solution of a two-person zero-sum game.</summary>
/// <param name="Value">The payoff to the row player under optimal play.</param>
/// <param name="Row">An optimal mixed strategy of the row player (not necessarily the only one).</param>
/// <param name="Column">An optimal mixed strategy of the column player (not necessarily the only one).</param>
public sealed partial record MatrixGameSolution(Rational Value, ImmutableArray<Rational> Row, ImmutableArray<Rational> Column);

/// <summary>A Nash equilibrium of a bimatrix game with the expected payoffs.</summary>
public sealed partial record NashEquilibrium(ImmutableArray<Rational> Row, ImmutableArray<Rational> Column, Rational RowPayoff, Rational ColumnPayoff);

/// <summary>The equilibria of a bimatrix game.</summary>
/// <param name="Equilibria">All extreme equilibria. For a non-degenerate game these are all equilibria.</param>
/// <param name="IsDegenerate">
/// True if some mixed strategy has more pure best responses than it has pure strategies in its support. Then there may be
/// infinitely many equilibria: each one is a convex combination of extreme ones, but not every combination is an equilibrium.
/// </param>
public sealed partial record NashResult(ImmutableArray<NashEquilibrium> Equilibria, bool IsDegenerate);

/// <summary>The strategies (indices into the original matrices) that survive the elimination of dominated ones.</summary>
public sealed partial record DominanceResult(ImmutableArray<int> Rows, ImmutableArray<int> Columns);

/// <summary>
/// Finite games with exact payoffs: matrix games by linear programming, equilibria of bimatrix games, elimination of strictly
/// dominated strategies and the Shapley value. Payoff matrices are indexed [row strategy, column strategy].
/// </summary>
public static class GameTheory
{
    /// <summary>The largest number of strategies of a player in <see cref="NashEquilibria"/>.</summary>
    public const int MaxNashStrategies = 10;

    /// <summary>The largest number of players of <see cref="ShapleyValue(int, Func{IReadOnlyList{int}, Rational})"/>.</summary>
    public const int MaxPlayers = 20;

    /// <summary>Solves the zero-sum game in which the row player receives <paramref name="payoff"/> from the column player.</summary>
    public static MatrixGameSolution SolveMatrixGame(Rational[,] payoff)
    {
        Check(payoff);
        int m = payoff.GetLength(0), n = payoff.GetLength(1);
        var shift = 1 - payoff.Cast<Rational>().Min();
        // column player: maximise the sum of w subject to (A + shift) w <= 1; the duals belong to the row player
        var a = new Expression[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = Expression.Constant(payoff[i, j] + shift);
            }
        }

        var result = LinearProgramming.SolveInequalityForm(Ones(n), new Matrix(a), Ones(m), maximize: true, maxIterations: 100_000);
        if (!result.Optimal)
        {
            throw new InvalidOperationException("The linear program did not finish: " + (result.Status == ProgramStatus.IterationLimit ? "Max iterations reached" : result.Status.ToString()));
        }

        var total = result.ObjectiveValue;
        var duals = result.DualVariables;
        var row = new Rational[m];
        for (int i = 0; i < m; i++)
        {
            row[i] = Rational.Abs(((ConstantExpression)duals[i]).Value) / total;
        }

        return new MatrixGameSolution(1 / total - shift, [.. row], [.. result.Point.Select(w => w / total)]);
    }

    /// <summary>
    /// Removes pure strategies that are strictly dominated by a pure or mixed strategy, repeatedly, until none is left. The order
    /// does not matter and no Nash equilibrium is lost.
    /// </summary>
    public static DominanceResult EliminateDominated(Rational[,] rowPayoff, Rational[,] columnPayoff)
    {
        Check(rowPayoff, columnPayoff);
        var rows = Enumerable.Range(0, rowPayoff.GetLength(0)).ToList();
        var columns = Enumerable.Range(0, rowPayoff.GetLength(1)).ToList();
        while (Remove(rows, columns, (own, other) => rowPayoff[own, other])
            || Remove(columns, rows, (own, other) => columnPayoff[other, own]))
        {
        }

        return new DominanceResult([.. rows], [.. columns]);

        static bool Remove(List<int> own, List<int> other, Func<int, int, Rational> payoff)
        {
            if (own.Count < 2)
            {
                return false;
            }

            foreach (int candidate in own)
            {
                // strictly dominated by a mixture of the others iff this game of the differences has a positive value
                var rest = own.Where(s => s != candidate).ToArray();
                var difference = new Rational[rest.Length, other.Count];
                for (int i = 0; i < rest.Length; i++)
                {
                    for (int j = 0; j < other.Count; j++)
                    {
                        difference[i, j] = payoff(rest[i], other[j]) - payoff(candidate, other[j]);
                    }
                }

                if (SolveMatrixGame(difference).Value.IsPositive)
                {
                    own.Remove(candidate);
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// All extreme Nash equilibria of the bimatrix game, found by enumerating the vertices of both best response polytopes (that
    /// is, all supports) and keeping the pairs in which every strategy is unused or a best response.
    /// </summary>
    public static NashResult NashEquilibria(Rational[,] rowPayoff, Rational[,] columnPayoff)
    {
        Check(rowPayoff, columnPayoff);
        int m = rowPayoff.GetLength(0), n = rowPayoff.GetLength(1);
        if (m > MaxNashStrategies || n > MaxNashStrategies)
        {
            throw new ArgumentException($"At most {MaxNashStrategies} strategies per player.", nameof(rowPayoff));
        }

        // positive payoffs keep the polytopes bounded and do not change the equilibria
        var rowShift = 1 - rowPayoff.Cast<Rational>().Min();
        var columnShift = 1 - columnPayoff.Cast<Rational>().Min();
        bool degenerate = false;
        // labels 0..m-1 are the rows, m..m+n-1 the columns
        var p = Vertices(m, n, (j, i) => columnPayoff[i, j] + columnShift, 0, m);
        var q = Vertices(n, m, (i, j) => rowPayoff[i, j] + rowShift, m, 0);
        int all = (1 << (m + n)) - 1;
        var found = ImmutableArray.CreateBuilder<NashEquilibrium>();
        foreach (var (x, xLabels) in p)
        {
            foreach (var (y, yLabels) in q)
            {
                if ((xLabels | yLabels) != all)
                {
                    continue;
                }

                Rational xSum = x.Aggregate(Rational.Zero, (s, v) => s + v), ySum = y.Aggregate(Rational.Zero, (s, v) => s + v);
                ImmutableArray<Rational> row = [.. x.Select(v => v / xSum)], column = [.. y.Select(v => v / ySum)];
                found.Add(new NashEquilibrium(row, column, Expected(rowPayoff, row, column), Expected(columnPayoff, row, column)));
            }
        }

        return new NashResult(found.ToImmutable(), degenerate);

        // nonzero vertices of { z >= 0 : sum_k cost(c, k) z_k <= 1 for c < constraints } with their tight labels
        List<(Rational[] Point, int Labels)> Vertices(int size, int constraints, Func<int, int, Rational> cost, int ownLabel, int otherLabel)
        {
            var vertices = new List<(Rational[], int)>();
            var seen = new HashSet<string>();
            for (int chosen = 0; chosen < 1 << (size + constraints); chosen++)
            {
                // exactly size tight conditions: bits below size are z_k = 0, the others are tight constraints
                if (System.Numerics.BitOperations.PopCount((uint)chosen) != size || chosen == (1 << size) - 1)
                {
                    continue;
                }

                var support = Enumerable.Range(0, size).Where(k => (chosen & (1 << k)) == 0).ToArray();
                var tight = Enumerable.Range(0, constraints).Where(c => (chosen & (1 << (size + c))) != 0).ToArray();
                var system = new Rational[tight.Length, support.Length + 1];
                for (int r = 0; r < tight.Length; r++)
                {
                    for (int k = 0; k < support.Length; k++)
                    {
                        system[r, k] = cost(tight[r], support[k]);
                    }

                    system[r, support.Length] = Rational.One;
                }

                if (Solve(system) is not { } solution || solution.Any(v => v.IsNegative))
                {
                    continue;
                }

                var z = new Rational[size];
                for (int k = 0; k < support.Length; k++)
                {
                    z[support[k]] = solution[k];
                }

                int labels = 0;
                bool feasible = true;
                for (int k = 0; k < size; k++)
                {
                    if (z[k].IsZero)
                    {
                        labels |= 1 << (ownLabel + k);
                    }
                }

                for (int c = 0; c < constraints && feasible; c++)
                {
                    var value = Rational.Zero;
                    for (int k = 0; k < size; k++)
                    {
                        value += cost(c, k) * z[k];
                    }

                    feasible = value <= 1;
                    if (value == 1)
                    {
                        labels |= 1 << (otherLabel + c);
                    }
                }

                if (feasible && z.Any(v => !v.IsZero) && seen.Add(string.Join(";", z)))
                {
                    degenerate |= System.Numerics.BitOperations.PopCount((uint)labels) > size;
                    vertices.Add((z, labels));
                }
            }

            return vertices;
        }
    }

    /// <summary>
    /// The Shapley value $\varphi_i = \sum_{S \not\ni i} \frac{|S|!\,(n-|S|-1)!}{n!} \bigl(v(S \cup \{i\}) - v(S)\bigr)$ of the
    /// cooperative game with $v(\emptyset) = 0$. Players are numbered from 0; coalitions are passed in increasing order.
    /// </summary>
    public static ImmutableArray<Rational> ShapleyValue(int players, Func<IReadOnlyList<int>, Rational> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(players, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(players, MaxPlayers);
        var v = new Rational[1 << players];
        for (int s = 0; s < v.Length; s++)
        {
            v[s] = value(Array.AsReadOnly(Enumerable.Range(0, players).Where(i => (s & (1 << i)) != 0).ToArray()));
        }

        if (!v[0].IsZero)
        {
            throw new ArgumentException("The empty coalition must have the value 0.", nameof(value));
        }

        // weight of a coalition of size k: k! (n-k-1)! / n! = 1 / (n binomial(n-1, k))
        var weights = new Rational[players];
        long binomial = 1;
        for (int k = 0; k < players; k++)
        {
            weights[k] = new Rational(1, players * binomial);
            binomial = binomial * (players - 1 - k) / (k + 1);
        }

        var result = new Rational[players];
        for (int i = 0; i < players; i++)
        {
            for (int s = 0; s < v.Length; s++)
            {
                if ((s & (1 << i)) == 0)
                {
                    result[i] += weights[System.Numerics.BitOperations.PopCount((uint)s)] * (v[s | (1 << i)] - v[s]);
                }
            }
        }

        return [.. result];
    }

    // unique solution of the augmented square system, or null if it is singular
    private static Rational[]? Solve(Rational[,] a)
    {
        int size = a.GetLength(0);
        if (a.GetLength(1) != size + 1)
        {
            return null;
        }

        for (int c = 0; c < size; c++)
        {
            int pivot = c;
            while (pivot < size && a[pivot, c].IsZero)
            {
                pivot++;
            }

            if (pivot == size)
            {
                return null;
            }

            for (int k = c; k <= size; k++)
            {
                (a[c, k], a[pivot, k]) = (a[pivot, k], a[c, k]);
            }

            for (int r = 0; r < size; r++)
            {
                if (r == c || a[r, c].IsZero)
                {
                    continue;
                }

                var factor = a[r, c] / a[c, c];
                for (int k = c; k <= size; k++)
                {
                    a[r, k] -= factor * a[c, k];
                }
            }
        }

        var solution = new Rational[size];
        for (int i = 0; i < size; i++)
        {
            solution[i] = a[i, size] / a[i, i];
        }

        return solution;
    }

    private static Rational Expected(Rational[,] payoff, ImmutableArray<Rational> row, ImmutableArray<Rational> column)
    {
        var sum = Rational.Zero;
        for (int i = 0; i < row.Length; i++)
        {
            for (int j = 0; j < column.Length; j++)
            {
                sum += row[i] * payoff[i, j] * column[j];
            }
        }

        return sum;
    }

    private static Vector Ones(int length) => new([.. Enumerable.Repeat((Expression)Expression.Constant(Rational.One), length)]);

    private static void Check(Rational[,] payoff)
    {
        ArgumentNullException.ThrowIfNull(payoff);
        if (payoff.Length == 0)
        {
            throw new ArgumentException("Each player needs a strategy.", nameof(payoff));
        }
    }

    private static void Check(Rational[,] rowPayoff, Rational[,] columnPayoff)
    {
        Check(rowPayoff);
        Check(columnPayoff);
        if (rowPayoff.GetLength(0) != columnPayoff.GetLength(0) || rowPayoff.GetLength(1) != columnPayoff.GetLength(1))
        {
            throw new ArgumentException("Both payoff matrices must have the same size.", nameof(columnPayoff));
        }
    }
}
