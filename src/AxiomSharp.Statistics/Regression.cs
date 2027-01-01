using System.Text;

namespace AxiomSharp.Statistics;

/// <summary>
/// Result of a least-squares regression $y = \beta_0 + \beta_1 x_1 + \dots + \beta_p x_p + \varepsilon$.
/// </summary>
/// <param name="Coefficients">$\beta_0,\dots,\beta_p$ (intercept first; no intercept column if the fit was made without one). Exact rationals.</param>
/// <param name="Residuals">$e_i=y_i-\hat{y}_i$.</param>
/// <param name="ResidualSumOfSquares">$SS_E=\sum e_i^2$.</param>
/// <param name="TotalSumOfSquares">$SS_T=\sum(y_i-\bar{y})^2$.</param>
/// <param name="RSquared">$R^2=1-SS_E/SS_T$.</param>
/// <param name="AdjustedRSquared">$1-\frac{SS_E/(n-m)}{SS_T/(n-1)}$ with $m$ the number of coefficients.</param>
/// <param name="DegreesOfFreedom">$n-m$.</param>
/// <param name="ResidualVariance">$s^2=SS_E/(n-m)$ (exact).</param>
/// <param name="StandardErrors">$\sqrt{s^2\,[(X^\top X)^{-1}]_{jj}}$ (accurate to <c>context.Digits</c> digits); empty if $n=m$.</param>
/// <param name="TStatistics">$\beta_j/\mathrm{SE}_j$; empty if $n=m$ or if the fit is exact ($SS_E=0$: every standard error is 0 and the quotient is undefined).</param>
/// <param name="PValues">Two-sided p-values of $H_0:\beta_j=0$ from the Student t distribution; empty whenever <paramref name="TStatistics"/> is.</param>
public sealed partial record RegressionResult(
    IReadOnlyList<Rational> Coefficients,
    IReadOnlyList<Rational> Residuals,
    Rational ResidualSumOfSquares,
    Rational TotalSumOfSquares,
    Rational RSquared,
    Rational AdjustedRSquared,
    int DegreesOfFreedom,
    Rational ResidualVariance,
    IReadOnlyList<Rational> StandardErrors,
    IReadOnlyList<Rational> TStatistics,
    IReadOnlyList<Rational> PValues)
{
    /// <summary>Estimated covariance matrix $s^2(X^\top X)^{-1}$ of the coefficients (exact); <c>null</c> if $n=m$.</summary>
    public Rational[,]? CoefficientCovariance { get; init; }

    /// <summary>
    /// Overall $F=\frac{(SS_T-SS_E)/q}{SS_E/(n-m)}$ for the hypothesis that all $q$ slope coefficients vanish ($q=m-1$
    /// with an intercept, else $m$ and the uncentred $SS_T$); exact. <c>null</c> if $q=0$, $n=m$ or $SS_E=0$.
    /// </summary>
    public Rational? FStatistic { get; init; }

    /// <summary>Upper tail probability of <see cref="FStatistic"/>, accurate to <c>context.Digits</c> digits.</summary>
    public Rational? FPValue { get; init; }

    /// <summary>The model value $\hat{y}=\beta_0+\sum_j\beta_jx_j$ for the predictors <paramref name="x"/> (intercept fits only).</summary>
    public Rational Predict(params ReadOnlySpan<Rational> x)
    {
        if (x.Length != Coefficients.Count - (HasIntercept ? 1 : 0))
        {
            throw new ArgumentException($"Expected {Coefficients.Count - (HasIntercept ? 1 : 0)} predictor values");
        }

        var y = HasIntercept ? Coefficients[0] : Rational.Zero;
        for (int j = 0; j < x.Length; j++)
        {
            y += Coefficients[j + (HasIntercept ? 1 : 0)] * x[j];
        }

        return y;
    }

    /// <summary>Whether the first coefficient is the intercept.</summary>
    public bool HasIntercept { get; init; } = true;
}

/// <summary>
/// Linear least-squares regression through the normal equations.
/// </summary>
/// <remarks>
/// For the design matrix $X$ (a column of ones for the intercept followed by the predictors) the least-squares coefficients solve the
/// normal equations $X^\top X\,\beta = X^\top y$. They are solved exactly in rational arithmetic by Gauss-Jordan elimination, so the
/// coefficients, residuals and sums of squares are exact. For a straight line $y=a+bx$ the solution is
/// $b=\frac{S_{xy}}{S_{xx}}$, $a=\bar{y}-b\bar{x}$. Every method reports its calculation through <see cref="Steps"/>.
/// </remarks>
public static class Regression
{
    /// <summary>Straight-line fit $y=a+bx$; <c>Coefficients</c> = $[a, b]$.</summary>
    public static RegressionResult Simple(IEnumerable<Rational> x, IEnumerable<Rational> y, EvaluationContext? context = null)
    {
        var xs = x.ToList();
        var ys = y.ToList();
        if (xs.Count != ys.Count)
        {
            throw new ArgumentException("X and Y must have same count");
        }

        if (xs.Count < 2)
        {
            throw new ArgumentException("Need at least 2 points");
        }

        var design = new Rational[xs.Count, 1];
        for (int i = 0; i < xs.Count; i++)
        {
            design[i, 0] = xs[i];
        }

        return Multiple(design, ys, true, context);
    }

    /// <summary>Polynomial fit $y=\beta_0+\beta_1x+\dots+\beta_dx^d$ (degree $d \ge 1$); <c>Coefficients</c> = $[\beta_0,\dots,\beta_d]$.</summary>
    public static RegressionResult Polynomial(IEnumerable<Rational> x, IEnumerable<Rational> y, int degree, EvaluationContext? context = null)
    {
        if (degree < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(degree), "Degree must be at least 1");
        }

        var xs = x.ToList();
        var ys = y.ToList();
        if (xs.Count != ys.Count)
        {
            throw new ArgumentException("X and Y must have same count");
        }

        var design = new Rational[xs.Count, degree];
        for (int i = 0; i < xs.Count; i++)
        {
            var power = Rational.One;
            for (int j = 0; j < degree; j++)
            {
                power *= xs[i];
                design[i, j] = power;
            }
        }
        using var _ = Steps.Section($"Polynomial regression of degree {degree}");
        return Multiple(design, ys, true, context);
    }

    /// <summary>
    /// Multiple linear regression. <paramref name="predictors"/> has one row per observation and one column per predictor
    /// (without the column of ones); with <paramref name="intercept"/> the first coefficient is the intercept.
    /// </summary>
    public static RegressionResult Multiple(Rational[,] predictors, IEnumerable<Rational> y, bool intercept = true, EvaluationContext? context = null)
    {
        var ys = y.ToList();
        int n = predictors.GetLength(0);
        int p = predictors.GetLength(1);
        if (ys.Count != n)
        {
            throw new ArgumentException("Number of observations differs from the length of y");
        }

        int m = p + (intercept ? 1 : 0);
        if (m == 0)
        {
            throw new ArgumentException("The model needs at least one coefficient");
        }

        if (n < m)
        {
            throw new ArgumentException($"Need at least {m} observations for {m} coefficients");
        }

        using var _ = Steps.Section("Least-squares regression");

        // Design matrix X (n x m)
        var x = new Rational[n, m];
        for (int i = 0; i < n; i++)
        {
            if (intercept)
            {
                x[i, 0] = Rational.One;
            }

            for (int j = 0; j < p; j++)
            {
                x[i, j + (intercept ? 1 : 0)] = predictors[i, j];
            }
        }

        // Normal equations X'X beta = X'y
        var a = new Rational[m, m];
        var b = new Rational[m];
        for (int j = 0; j < m; j++)
        {
            for (int k = 0; k < m; k++)
            {
                var sum = Rational.Zero;
                for (int i = 0; i < n; i++)
                {
                    sum += x[i, j] * x[i, k];
                }

                a[j, k] = sum;
            }
            var sy = Rational.Zero;
            for (int i = 0; i < n; i++)
            {
                sy += x[i, j] * ys[i];
            }

            b[j] = sy;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Normal equations", $@"X^\top X\,\beta = X^\top y:\quad {MatrixLatex(a)}\beta = {VectorLatex(b)}", "normal equations");
        }

        var inverse = Invert(a);
        var beta = new Rational[m];
        for (int j = 0; j < m; j++)
        {
            var sum = Rational.Zero;
            for (int k = 0; k < m; k++)
            {
                sum += inverse[j, k] * b[k];
            }

            beta[j] = sum;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Solve the normal equations exactly (Gauss-Jordan elimination)", $@"\beta = (X^\top X)^{{-1}}X^\top y = {VectorLatex(beta)}", "Gauss-Jordan elimination");
        }

        // Residuals and sums of squares
        var residuals = new Rational[n];
        var sse = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            var fit = Rational.Zero;
            for (int j = 0; j < m; j++)
            {
                fit += x[i, j] * beta[j];
            }

            residuals[i] = ys[i] - fit;
            sse += residuals[i] * residuals[i];
        }
        var mean = DescriptiveStatistics.MeanCore(ys);
        var sst = Rational.Zero;
        foreach (var yi in ys)
        {
            sst += (yi - mean) * (yi - mean);
        }

        // With an intercept R^2 = 1 - SSE/SST; without one the uncentred total sum of squares is the usual reference.
        var reference = intercept ? sst : ys.Aggregate(Rational.Zero, (acc, v) => acc + v * v);
        var rSquared = reference.IsZero ? Rational.One : Rational.One - sse / reference;
        int df = n - m;
        var s2 = df > 0 ? sse / new Rational(df) : Rational.Zero;
        var adjusted = (df > 0 && !reference.IsZero)
            ? Rational.One - s2 / (reference / new Rational(intercept ? n - 1 : n))
            : rSquared;
        Steps.AddFormula("Sums of squares and coefficient of determination",
            $@"SS_E = {StatSteps.Num(sse)},\quad SS_T = {StatSteps.Num(reference)},\quad R^2 = 1 - \frac{{SS_E}}{{SS_T}} = {StatSteps.Num(rSquared)}", "coefficient of determination");

        // Standard errors, t statistics, p-values
        var se = new List<Rational>();
        var ts = new List<Rational>();
        var ps = new List<Rational>();
        if (df > 0)
        {
            int digits = ProbabilityDistribution.DigitsOf(context);
            var t = new StudentTDistribution(df);
            for (int j = 0; j < m; j++)
            {
                var variance = s2 * inverse[j, j];
                var sej = StatSteps.Sqrt(variance, digits);
                se.Add(sej);
                if (sse.IsZero)
                {
                    continue; // exact fit: beta/0 is undefined, so no statistic is reported
                }

                var tj = beta[j] / sej;
                ts.Add(tj);
                ps.Add(StatSteps.Min(Rational.One, new Rational(2) * t.SurvivalProbability(Rational.Abs(tj), context)));
            }
            Steps.AddFormula("Standard errors", $@"\mathrm{{SE}}_j = \sqrt{{s^2\,[(X^\top X)^{{-1}}]_{{jj}}}},\quad s^2 = \frac{{SS_E}}{{n-m}} = {StatSteps.Num(s2)}", "coefficient standard errors", approximate: true);
        }

        Rational[,]? covariance = null;
        if (df > 0)
        {
            covariance = new Rational[m, m];
            for (int j = 0; j < m; j++)
            {
                for (int k = 0; k < m; k++)
                {
                    covariance[j, k] = s2 * inverse[j, k];
                }
            }
        }

        Rational? f = null, fp = null;
        if (p > 0 && df > 0 && !sse.IsZero)
        {
            var value = (reference - sse) / p / s2;
            f = value;
            fp = new FDistribution(p, df).SurvivalProbability(value, context);
        }

        return new RegressionResult(beta, residuals, sse, reference, rSquared, adjusted, df, s2, se, ts, ps)
        {
            HasIntercept = intercept,
            CoefficientCovariance = covariance,
            FStatistic = f,
            FPValue = fp,
        };
    }

    // Gauss-Jordan inverse with exact pivoting (any non-zero pivot); throws for singular matrices.
    private static Rational[,] Invert(Rational[,] a)
    {
        int n = a.GetLength(0);
        var work = new Rational[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                work[i, j] = a[i, j];
            }

            for (int j = 0; j < n; j++)
            {
                work[i, n + j] = i == j ? Rational.One : Rational.Zero;
            }
        }
        for (int col = 0; col < n; col++)
        {
            int pivot = -1;
            for (int r = col; r < n; r++)
            {
                if (!work[r, col].IsZero) { pivot = r; break; }
            }

            if (pivot < 0)
            {
                throw new ArgumentException("The predictors are linearly dependent (singular normal equations)");
            }

            if (pivot != col)
            {
                for (int j = 0; j < 2 * n; j++)
                {
                    (work[col, j], work[pivot, j]) = (work[pivot, j], work[col, j]);
                }
            }

            var p = work[col, col];
            for (int j = 0; j < 2 * n; j++)
            {
                work[col, j] /= p;
            }

            for (int r = 0; r < n; r++)
            {
                if (r == col || work[r, col].IsZero)
                {
                    continue;
                }

                var f = work[r, col];
                for (int j = 0; j < 2 * n; j++)
                {
                    work[r, j] -= f * work[col, j];
                }
            }
        }
        var inv = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                inv[i, j] = work[i, n + j];
            }
        }

        return inv;
    }

    private static string MatrixLatex(Rational[,] a)
    {
        var sb = new StringBuilder(@"\begin{pmatrix}");
        for (int i = 0; i < a.GetLength(0); i++)
        {
            if (i > 0)
            {
                sb.Append(@" \\ ");
            }

            for (int j = 0; j < a.GetLength(1); j++)
            {
                if (j > 0)
                {
                    sb.Append(" & ");
                }

                sb.Append(StatSteps.Num(a[i, j]));
            }
        }
        return sb.Append(@"\end{pmatrix}").ToString();
    }

    private static string VectorLatex(Rational[] v)
    {
        var sb = new StringBuilder(@"\begin{pmatrix}");
        for (int i = 0; i < v.Length; i++)
        {
            if (i > 0)
            {
                sb.Append(@" \\ ");
            }

            sb.Append(StatSteps.Num(v[i]));
        }
        return sb.Append(@"\end{pmatrix}").ToString();
    }
}
