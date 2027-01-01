namespace AxiomSharp.Statistics;

/// <summary>One line of an analysis-of-variance table.</summary>
/// <param name="Source">Name of the source of variation.</param>
/// <param name="SumOfSquares">Sum of squares (exact).</param>
/// <param name="DegreesOfFreedom">Degrees of freedom.</param>
/// <param name="MeanSquare">Sum of squares over degrees of freedom; <c>null</c> in the total line.</param>
/// <param name="F">Mean square over the residual mean square (exact); <c>null</c> in the residual and total lines and if the residual sum of squares is $0$.</param>
/// <param name="PValue">$P(F_{\nu,\nu_E}\ge F)$, accurate to <c>context.Digits</c> digits; <c>null</c> where <paramref name="F"/> is.</param>
public sealed record AnovaRow(string Source, Rational SumOfSquares, int DegreesOfFreedom, Rational? MeanSquare, Rational? F, Rational? PValue);

/// <summary>An analysis-of-variance table: the effects, then "Residual" and "Total".</summary>
public sealed partial record AnovaTable(IReadOnlyList<AnovaRow> Rows)
{
    /// <summary>The row with the given source name.</summary>
    public AnovaRow this[string source] => Rows.First(r => r.Source == source);
}

/// <summary>Analysis-of-variance tables with exact sums of squares.</summary>
public static class Anova
{
    private static Rational Sum(IEnumerable<Rational> values) => values.Aggregate(Rational.Zero, (s, v) => s + v);

    private static Rational Square(Rational x) => x * x;

    private static AnovaTable Table(List<(string Source, Rational Ss, int Df)> effects, Rational sse, int dfError, Rational sst, int dfTotal, EvaluationContext? context)
    {
        var rows = new List<AnovaRow>();
        var mse = sse / dfError;
        foreach (var (source, ss, df) in effects)
        {
            var ms = ss / df;
            Rational? f = mse.IsZero ? null : ms / mse;
            Rational? p = f is { } value ? new FDistribution(df, dfError).SurvivalProbability(value, context) : null;
            rows.Add(new AnovaRow(source, ss, df, ms, f, p));
        }

        rows.Add(new AnovaRow("Residual", sse, dfError, mse, null, null));
        rows.Add(new AnovaRow("Total", sst, dfTotal, null, null, null));
        return new AnovaTable(rows);
    }

    /// <summary>One-way analysis of variance with the sources "Groups", "Residual" and "Total".</summary>
    public static AnovaTable OneWay(IReadOnlyList<IReadOnlyList<Rational>> groups, EvaluationContext? context = null)
    {
        if (groups.Count < 2 || groups.Any(g => g.Count == 0))
        {
            throw new ArgumentException("At least two non-empty groups are needed", nameof(groups));
        }

        int n = groups.Sum(g => g.Count), k = groups.Count;
        if (n == k)
        {
            throw new ArgumentException("At least one group needs a second observation", nameof(groups));
        }

        var mean = Sum(groups.SelectMany(g => g)) / n;
        var between = Sum(groups.Select(g => g.Count * Square(Sum(g) / g.Count - mean)));
        var total = Sum(groups.SelectMany(g => g).Select(v => Square(v - mean)));
        return Table([("Groups", between, k - 1)], total - between, n - k, total, n - 1, context);
    }

    /// <summary>
    /// Two-way analysis of variance with one observation per cell (additive model); <paramref name="table"/>[$i,j$] is the
    /// observation at level $i$ of the first and level $j$ of the second factor. Sources "Rows", "Columns", "Residual", "Total".
    /// </summary>
    public static AnovaTable TwoWay(Rational[,] table, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        var cells = new IReadOnlyList<Rational>[table.GetLength(0), table.GetLength(1)];
        for (int i = 0; i < cells.GetLength(0); i++)
        {
            for (int j = 0; j < cells.GetLength(1); j++)
            {
                cells[i, j] = [table[i, j]];
            }
        }

        return TwoWay(cells, context);
    }

    /// <summary>
    /// Two-way analysis of variance of a balanced design: every cell holds the same number of observations. With two or
    /// more per cell the table also has the source "Interaction".
    /// </summary>
    public static AnovaTable TwoWay(IReadOnlyList<Rational>[,] cells, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(cells);
        int a = cells.GetLength(0), b = cells.GetLength(1);
        if (a < 2 || b < 2)
        {
            throw new ArgumentException("Each factor needs at least two levels", nameof(cells));
        }

        int r = cells[0, 0].Count;
        if (r == 0 || cells.Cast<IReadOnlyList<Rational>>().Any(c => c.Count != r))
        {
            throw new ArgumentException("Every cell needs the same positive number of observations", nameof(cells));
        }

        var all = cells.Cast<IReadOnlyList<Rational>>().SelectMany(c => c).ToList();
        var mean = Sum(all) / all.Count;
        var rows = Enumerable.Range(0, a).Select(i => Sum(Enumerable.Range(0, b).SelectMany(j => cells[i, j])) / (b * r)).ToArray();
        var columns = Enumerable.Range(0, b).Select(j => Sum(Enumerable.Range(0, a).SelectMany(i => cells[i, j])) / (a * r)).ToArray();
        var ssRows = b * r * Sum(rows.Select(m => Square(m - mean)));
        var ssColumns = a * r * Sum(columns.Select(m => Square(m - mean)));
        var total = Sum(all.Select(v => Square(v - mean)));
        var effects = new List<(string, Rational, int)> { ("Rows", ssRows, a - 1), ("Columns", ssColumns, b - 1) };
        if (r == 1)
        {
            return Table(effects, total - ssRows - ssColumns, (a - 1) * (b - 1), total, a * b - 1, context);
        }

        var within = Sum(cells.Cast<IReadOnlyList<Rational>>().SelectMany(c =>
        {
            var m = Sum(c) / r;
            return c.Select(v => Square(v - m));
        }));
        effects.Add(("Interaction", total - ssRows - ssColumns - within, (a - 1) * (b - 1)));
        return Table(effects, within, a * b * (r - 1), total, a * b * r - 1, context);
    }
}
