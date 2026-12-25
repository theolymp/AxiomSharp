namespace AxiomSharp.Statistics;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Descriptive statistics implementation.
/// Provides measures of central tendency, dispersion, and shape.
/// </summary>
/// <remarks>
/// All results are <see cref="Rational"/> values: exact for means, variances, covariances, quantiles and ranks, and exact whenever a
/// square or $n$-th root is rational (otherwise accurate to <c>context.Digits</c> decimal digits, default 30) for standard deviation,
/// geometric mean, skewness, correlation and z-scores. Every public method reports its calculation through <see cref="Steps"/>.
/// </remarks>
public static partial class DescriptiveStatistics
{
    /// <summary>
    /// Arithmetic mean (Arithmetisches Mittel)
    /// </summary>
    /// <remarks>
    /// Formula $\bar{x}=\frac{1}{n}\sum_{i=1}^{n}x_i$. Throws <see cref="ArgumentException"/> for an empty data set.
    /// </remarks>
    public static Rational Mean(IEnumerable<Rational> values)
    {
        var list = values.ToList();
        var mean = MeanCore(list);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Arithmetic mean",
                $@"\bar{{x}} = \frac{{1}}{{n}}\sum_{{i=1}}^{{n}} x_i = \frac{{{StatSteps.Num(list.Aggregate(Rational.Zero, (a, x) => a + x))}}}{{{list.Count}}} = {StatSteps.Num(mean)}",
                "arithmetic mean");
        }

        return mean;
    }

    internal static Rational MeanCore(IReadOnlyList<Rational> list)
    {
        if (list.Count == 0)
        {
            throw new ArgumentException("Cannot compute mean of empty dataset");
        }

        var sum = Rational.Zero;
        foreach (var x in list)
        {
            sum += x;
        }

        return sum / new Rational(list.Count);
    }

    /// <summary>
    /// Weighted mean (Gewichtetes Mittel)
    /// </summary>
    /// <remarks>
    /// Formula $\bar{x}_w=\frac{\sum_i w_i x_i}{\sum_i w_i}$; the weights must not sum to zero.
    /// </remarks>
    public static Rational WeightedMean(IEnumerable<Rational> values, IEnumerable<Rational> weights)
    {
        var valueList = values.ToList();
        var weightList = weights.ToList();

        if (valueList.Count != weightList.Count)
        {
            throw new ArgumentException("Values and weights must have same count");
        }

        if (valueList.Count == 0)
        {
            throw new ArgumentException("Cannot compute weighted mean of empty dataset");
        }

        var weightedSum = valueList.Zip(weightList, (v, w) => v * w)
            .Aggregate(Rational.Zero, (acc, x) => acc + x);
        var totalWeight = weightList.Aggregate(Rational.Zero, (acc, w) => acc + w);

        if (totalWeight.IsZero)
        {
            throw new ArgumentException("Total weight cannot be zero");
        }

        var result = weightedSum / totalWeight;
        Steps.AddFormula("Weighted mean",
            $@"\bar{{x}}_w = \frac{{\sum w_i x_i}}{{\sum w_i}} = \frac{{{StatSteps.Num(weightedSum)}}}{{{StatSteps.Num(totalWeight)}}} = {StatSteps.Num(result)}",
            "weighted mean");
        return result;
    }

    /// <summary>
    /// Geometric mean (Geometrisches Mittel)
    /// </summary>
    /// <remarks>
    /// $\bar{x}_g=\sqrt[n]{x_1 x_2 \cdots x_n}$ for positive data: exact if the product is a perfect $n$-th power of a rational number,
    /// otherwise accurate to <c>context.Digits</c> digits.
    /// </remarks>
    public static Rational GeometricMean(IEnumerable<Rational> values, EvaluationContext? context = null)
    {
        var list = values.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("Cannot compute geometric mean of empty dataset");
        }

        if (list.Any(x => x <= Rational.Zero))
        {
            throw new ArgumentException("Geometric mean requires all positive values");
        }

        var product = list.Aggregate(Rational.One, (acc, x) => acc * x);
        var result = StatSteps.Root(product, list.Count, (context ?? EvaluationContext.Empty).Digits);
        Steps.AddFormula("Geometric mean",
            $@"\bar{{x}}_g = \sqrt[{list.Count}]{{\prod x_i}} = \sqrt[{list.Count}]{{{StatSteps.Num(product)}}} = {StatSteps.Num(result)}",
            "geometric mean", approximate: Rational.Pow(result, list.Count) != product);
        return result;
    }

    /// <summary>
    /// Harmonic mean (Harmonisches Mittel)
    /// </summary>
    /// <remarks>
    /// Formula $\bar{x}_h=\frac{n}{\sum_i 1/x_i}$; undefined if a value is zero.
    /// </remarks>
    public static Rational HarmonicMean(IEnumerable<Rational> values)
    {
        var list = values.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("Cannot compute harmonic mean of empty dataset");
        }

        if (list.Any(x => x.IsZero))
        {
            throw new ArgumentException("Harmonic mean undefined for zero values");
        }

        var reciprocalSum = list.Select(x => Rational.One / x)
            .Aggregate(Rational.Zero, (acc, x) => acc + x);

        var harmonic = new Rational(list.Count) / reciprocalSum;
        Steps.AddFormula("Harmonic mean",
            $@"\bar{{x}}_h = \frac{{n}}{{\sum 1/x_i}} = \frac{{{list.Count}}}{{{StatSteps.Num(reciprocalSum)}}} = {StatSteps.Num(harmonic)}",
            "harmonic mean");
        return harmonic;
    }

    private static List<Rational> SortedCopy(IEnumerable<Rational> values)
    {
        var list = new List<Rational>(values);
        list.Sort(); // equal rationals are indistinguishable, so the instability of the sort does not matter
        return list;
    }

    /// <summary>
    /// Median (Median/Zentralwert)
    /// </summary>
    /// <remarks>
    /// For sorted data: $x_{(m+1)}$ if $n=2m+1$, and $\frac{1}{2}\left(x_{(m)}+x_{(m+1)}\right)$ if $n=2m$.
    /// </remarks>
    public static Rational Median(IEnumerable<Rational> values)
    {
        var sorted = SortedCopy(values);
        if (sorted.Count == 0)
        {
            throw new ArgumentException("Cannot compute median of empty dataset");
        }

        int n = sorted.Count;
        if (n % 2 == 1)
        {
            // Odd count: return middle element
            Steps.AddFormula("Median of an odd number of values", $@"\tilde{{x}} = x_{{({n / 2 + 1})}} = {StatSteps.Num(sorted[n / 2])}", "median");
            return sorted[n / 2];
        }
        else
        {
            // Even count: return average of two middle elements
            var median = (sorted[n / 2 - 1] + sorted[n / 2]) / new Rational(2);
            Steps.AddFormula("Median of an even number of values",
                $@"\tilde{{x}} = \frac{{x_{{({n / 2})}} + x_{{({n / 2 + 1})}}}}{{2}} = {StatSteps.Num(median)}", "median");
            return median;
        }
    }

    /// <summary>
    /// Mode (the most frequent value)
    /// </summary>
    /// <remarks>
    /// Returns every value of maximal frequency (several for multimodal data, an empty list for empty input).
    /// </remarks>
    public static IReadOnlyList<Rational> Mode(IEnumerable<Rational> values)
    {
        var frequencies = values.GroupBy(x => x)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToList();

        if (frequencies.Count == 0)
        {
            return Array.Empty<Rational>();
        }

        var maxCount = frequencies.Max(f => f.Count);
        return frequencies.Where(f => f.Count == maxCount)
            .Select(f => f.Value)
            .ToList();
    }

    /// <summary>
    /// Quantiles (Quantile)
    /// </summary>
    /// <remarks>
    /// Linear interpolation between order statistics (the "type 7" definition used e.g. by R and NumPy): with $h=p\,(n-1)$, $j=\lfloor h\rfloor$ and $g=h-j$ the result is $x_{(j)}+g\,(x_{(j+1)}-x_{(j)})$ with zero-based order statistics. Other textbook definitions (e.g. the nearest-rank rule) give different values.
    /// </remarks>
    public static Rational Quantile(IEnumerable<Rational> values, Rational p)
    {
        if (p < Rational.Zero || p > Rational.One)
        {
            throw new ArgumentException("Quantile parameter must be between 0 and 1");
        }

        var sorted = SortedCopy(values);
        if (sorted.Count == 0)
        {
            throw new ArgumentException("Cannot compute quantile of empty dataset");
        }

        if (sorted.Count == 1)
        {
            return sorted[0];
        }

        // Linear interpolation method
        var index = p * new Rational(sorted.Count - 1);
        var lower = (int)Rational.Floor(index).Numerator;
        var upper = index.IsInteger ? lower : lower + 1;

        if (lower == upper)
        {
            Steps.AddFormula("Quantile at an exact position", $@"Q({StatSteps.Num(p)}) = x_{{({lower})}} = {StatSteps.Num(sorted[lower])} \quad(\text{{position }} h = {StatSteps.Num(index)})", "quantile (type 7)");
            return sorted[lower];
        }

        var weight = index - new Rational(lower);
        var q = sorted[lower] * (Rational.One - weight) + sorted[upper] * weight;
        Steps.AddFormula("Quantile by linear interpolation",
            $@"Q({StatSteps.Num(p)}) = x_{{({lower})}} + g\,(x_{{({upper})}} - x_{{({lower})}}) = {StatSteps.Num(sorted[lower])} + {StatSteps.Num(weight)}\cdot({StatSteps.Num(sorted[upper])} - {StatSteps.Num(sorted[lower])}) = {StatSteps.Num(q)}",
            "quantile (type 7)");
        return q;
    }

    /// <summary>
    /// First quartile (Q1)
    /// </summary>
    /// <remarks>
    /// The quantile for $p=1/4$ with the interpolation rule of <see cref="Quantile"/>.
    /// </remarks>
    public static Rational FirstQuartile(IEnumerable<Rational> values)
        => Quantile(values, new Rational(1, 4));

    /// <summary>
    /// Third quartile (Q3)
    /// </summary>
    /// <remarks>
    /// The quantile for $p=3/4$ with the interpolation rule of <see cref="Quantile"/>.
    /// </remarks>
    public static Rational ThirdQuartile(IEnumerable<Rational> values)
        => Quantile(values, new Rational(3, 4));

    /// <summary>
    /// Interquartile range (IQR)
    /// </summary>
    /// <remarks>
    /// $\mathrm{IQR}=Q_3-Q_1$.
    /// </remarks>
    public static Rational InterquartileRange(IEnumerable<Rational> values)
    {
        var list = values.ToList();
        return ThirdQuartile(list) - FirstQuartile(list);
    }

    /// <summary>
    /// Variance
    /// </summary>
    /// <remarks>
    /// Sample variance $s^2=\frac{1}{n-1}\sum_i(x_i-\bar{x})^2$ (<c>sample = true</c>, needs $n \ge 2$) or population variance $\sigma^2=\frac{1}{n}\sum_i(x_i-\bar{x})^2$.
    /// </remarks>
    public static Rational Variance(IEnumerable<Rational> values, bool sample = true)
    {
        var list = values.ToList();
        var (variance, mean, sum) = VarianceCore(list, sample);
        if (Steps.IsRecording)
        {
            Steps.AddValue("Mean", @"\bar{x}", mean);
            Steps.AddFormula(sample ? "Sample variance" : "Population variance",
                $@"{(sample ? "s^2" : "\\sigma^2")} = \frac{{1}}{{{(sample ? "n-1" : "n")}}}\sum (x_i-\bar{{x}})^2 = \frac{{{StatSteps.Num(sum)}}}{{{(sample ? list.Count - 1 : list.Count)}}} = {StatSteps.Num(variance)}",
                "variance");
        }
        return variance;
    }

    internal static (Rational Variance, Rational Mean, Rational SumOfSquares) VarianceCore(IReadOnlyList<Rational> list, bool sample)
    {
        if (list.Count == 0)
        {
            throw new ArgumentException("Cannot compute variance of empty dataset");
        }

        if (sample && list.Count == 1)
        {
            throw new ArgumentException("Cannot compute sample variance of single value");
        }

        var mean = MeanCore(list);
        var sum = Rational.Zero;
        foreach (var x in list)
        {
            sum += (x - mean) * (x - mean);
        }

        var divisor = sample ? new Rational(list.Count - 1) : new Rational(list.Count);
        return (sum / divisor, mean, sum);
    }

    /// <summary>
    /// Asynchronously computes the variance of a dataset
    /// </summary>
    /// <param name="values">Dataset values</param>
    /// <param name="sample">Whether to use sample variance (N-1) or population variance (N)</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the variance computation</returns>
    public static async Task<Rational> VarianceAsync(IEnumerable<Rational> values, bool sample = true, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var list = values.ToList();
            if (list.Count == 0)
            {
                throw new ArgumentException("Cannot compute variance of empty dataset");
            }

            if (sample && list.Count == 1)
            {
                throw new ArgumentException("Cannot compute sample variance of single value");
            }

            cancellationToken.ThrowIfCancellationRequested();

            var mean = Mean(list);

            // Process in chunks for better cancellation responsiveness on large datasets
            const int chunkSize = 1000;
            Rational sum = Rational.Zero;

            for (int i = 0; i < list.Count; i += chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int chunkEnd = Math.Min(i + chunkSize, list.Count);
                var chunkSum = Rational.Zero;

                for (int j = i; j < chunkEnd; j++)
                {
                    var diff = list[j] - mean;
                    chunkSum += diff * diff;
                }

                sum += chunkSum;
            }

            var divisor = sample ? new Rational(list.Count - 1) : new Rational(list.Count);
            return sum / divisor;
        }, cancellationToken);
    }

    /// <summary>
    /// Standard deviation (Standardabweichung)
    /// </summary>
    /// <remarks>
    /// $s=\sqrt{s^2}$ (sample, divisor $n-1$) or $\sigma=\sqrt{\sigma^2}$ (population, divisor $n$). Exact if the variance is the square of a
    /// rational number, otherwise accurate to <c>context.Digits</c> digits.
    /// </remarks>
    public static Rational StandardDeviation(IEnumerable<Rational> values, bool sample = true, EvaluationContext? context = null)
    {
        var (variance, _, _) = VarianceCore(values.ToList(), sample);
        var sd = StatSteps.Sqrt(variance, (context ?? EvaluationContext.Empty).Digits);
        if (Steps.IsRecording)
        {
            Steps.AddFormula(sample ? "Sample standard deviation" : "Population standard deviation",
                $@"{(sample ? "s" : "\\sigma")} = \sqrt{{{StatSteps.Num(variance)}}} = {StatSteps.Num(sd)}", "standard deviation",
                approximate: sd * sd != variance);
        }

        return sd;
    }

    /// <summary>
    /// Asynchronously computes the standard deviation of a dataset
    /// </summary>
    /// <remarks>
    /// Same as <see cref="StandardDeviation"/> (30 digits).
    /// </remarks>
    /// <param name="values">Dataset values</param>
    /// <param name="sample">Whether to use sample standard deviation (N-1) or population standard deviation (N)</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the standard deviation computation</returns>
    public static async Task<Rational> StandardDeviationAsync(IEnumerable<Rational> values, bool sample = true, CancellationToken cancellationToken = default)
    {
        var variance = await VarianceAsync(values, sample, cancellationToken);
        return StatSteps.Sqrt(variance);
    }

    /// <summary>
    /// Coefficient of variation (Variationskoeffizient)
    /// </summary>
    /// <remarks>
    /// $v=s/|\bar{x}|$ with the sample standard deviation $s$.
    /// </remarks>
    public static Rational CoefficientOfVariation(IEnumerable<Rational> values, EvaluationContext? context = null)
    {
        var list = values.ToList();
        var mean = Mean(list);

        if (mean.IsZero)
        {
            throw new ArgumentException("Coefficient of variation undefined for zero mean");
        }

        var stdDev = StandardDeviation(list, true, context);
        var v = stdDev / Rational.Abs(mean);
        Steps.AddFormula("Coefficient of variation", $@"v = \frac{{s}}{{|\bar{{x}}|}} = \frac{{{StatSteps.Num(stdDev)}}}{{{StatSteps.Num(Rational.Abs(mean))}}} = {StatSteps.Num(v)}", "coefficient of variation");
        return v;
    }

    /// <summary>
    /// Range (Spannweite)
    /// </summary>
    /// <remarks>
    /// $R=x_{\max}-x_{\min}$.
    /// </remarks>
    public static Rational Range(IEnumerable<Rational> values)
    {
        var list = values.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("Cannot compute range of empty dataset");
        }

        return list.Max() - list.Min();
    }

    /// <summary>
    /// Mean absolute deviation
    /// </summary>
    /// <remarks>
    /// $\mathrm{MAD}=\frac{1}{n}\sum_i|x_i-\bar{x}|$ (deviation about the mean).
    /// </remarks>
    public static Rational MeanAbsoluteDeviation(IEnumerable<Rational> values)
    {
        var list = values.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("Cannot compute MAD of empty dataset");
        }

        var mean = Mean(list);
        var absoluteDeviations = list.Select(x => Rational.Abs(x - mean));
        return Mean(absoluteDeviations);
    }

    /// <summary>
    /// Skewness (Schiefe)
    /// </summary>
    /// <remarks>
    /// Moment skewness $g_1=\frac{m_3}{m_2^{3/2}}$ with central moments $m_k=\frac{1}{n}\sum_i(x_i-\bar{x})^k$ (exact if $m_2$ is a rational square).
    /// </remarks>
    /// <exception cref="ArgumentException">Fewer than three values, or constant data.</exception>
    public static Rational Skewness(IEnumerable<Rational> values, EvaluationContext? context = null)
    {
        var list = values.ToList();
        if (list.Count < 3)
        {
            throw new ArgumentException("Need at least 3 values for skewness");
        }

        var mean = Mean(list);
        var n = new Rational(list.Count);

        // Third moment
        var cubedDifferences = list.Select(x =>
        {
            var diff = x - mean;
            return diff * diff * diff;
        });
        var thirdMoment = cubedDifferences.Aggregate(Rational.Zero, (acc, x) => acc + x) / n;

        // m2^(3/2) = sigma^3
        var variance = VarianceCore(list, false).Variance;
        var stdDevCubed = variance * StatSteps.Sqrt(variance, (context ?? EvaluationContext.Empty).Digits);

        if (stdDevCubed.IsZero)
        {
            throw new ArgumentException("Skewness is undefined for constant data");
        }

        var g1 = thirdMoment / stdDevCubed;
        Steps.AddFormula("Skewness", $@"g_1 = \frac{{m_3}}{{m_2^{{3/2}}}} = \frac{{{StatSteps.Num(thirdMoment)}}}{{{StatSteps.Num(stdDevCubed)}}} = {StatSteps.Num(g1)}", "moment skewness");
        return g1;
    }

    /// <summary>
    /// Asynchronously computes the skewness of a dataset
    /// </summary>
    /// <remarks>
    /// Same as <see cref="Skewness"/> (30 digits).
    /// </remarks>
    /// <param name="values">Dataset values</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the skewness computation</returns>
    public static async Task<Rational> SkewnessAsync(IEnumerable<Rational> values, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var list = values.ToList();
            if (list.Count < 3)
            {
                throw new ArgumentException("Need at least 3 values for skewness");
            }

            cancellationToken.ThrowIfCancellationRequested();

            var mean = Mean(list);
            var n = new Rational(list.Count);

            // Third moment - process in chunks
            const int chunkSize = 1000;
            Rational thirdMomentSum = Rational.Zero;

            for (int i = 0; i < list.Count; i += chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int chunkEnd = Math.Min(i + chunkSize, list.Count);
                var chunkSum = Rational.Zero;

                for (int j = i; j < chunkEnd; j++)
                {
                    var diff = list[j] - mean;
                    chunkSum += diff * diff * diff;
                }

                thirdMomentSum += chunkSum;
            }

            var thirdMoment = thirdMomentSum / n;

            // sigma^3 = m2^(3/2)
            var variance = VarianceCore(list, false).Variance;
            var stdDevCubed = variance * StatSteps.Sqrt(variance);

            if (stdDevCubed.IsZero)
            {
                throw new ArgumentException("Skewness is undefined for constant data");
            }

            return thirdMoment / stdDevCubed;
        }, cancellationToken);
    }

    /// <summary>
    /// Kurtosis (tailedness)
    /// </summary>
    /// <remarks>
    /// Moment kurtosis $g_2=\frac{m_4}{m_2^2}$ (minus $3$ for the excess). Computed exactly with population moments; no small-sample bias correction.
    /// </remarks>
    /// <exception cref="ArgumentException">Fewer than four values, or constant data.</exception>
    public static Rational Kurtosis(IEnumerable<Rational> values, bool excess = true)
    {
        var list = values.ToList();
        if (list.Count < 4)
        {
            throw new ArgumentException("Need at least 4 values for kurtosis");
        }

        var mean = Mean(list);
        var n = new Rational(list.Count);

        // Fourth moment
        var fourthPowers = list.Select(x =>
        {
            var diff = x - mean;
            var squared = diff * diff;
            return squared * squared;
        });
        var fourthMoment = fourthPowers.Aggregate(Rational.Zero, (acc, x) => acc + x) / n;

        // Variance squared
        var variance = Variance(list, false);
        var varianceSquared = variance * variance;

        if (varianceSquared.IsZero)
        {
            throw new ArgumentException("Kurtosis is undefined for constant data");
        }

        var kurtosis = fourthMoment / varianceSquared;

        // Excess kurtosis subtracts 3 (normal distribution kurtosis)
        if (excess)
        {
            kurtosis = kurtosis - new Rational(3);
        }

        Steps.AddFormula(excess ? "Excess kurtosis" : "Kurtosis", $@"g_2 = \frac{{m_4}}{{m_2^2}}{(excess ? " - 3" : "")} = {StatSteps.Num(kurtosis)}", "moment kurtosis");
        return kurtosis;
    }

    /// <summary>
    /// Asynchronously computes the kurtosis of a dataset
    /// </summary>
    /// <param name="values">Dataset values</param>
    /// <param name="excess">Whether to return excess kurtosis (subtract 3)</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the kurtosis computation</returns>
    public static async Task<Rational> KurtosisAsync(IEnumerable<Rational> values, bool excess = true, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var list = values.ToList();
            if (list.Count < 4)
            {
                throw new ArgumentException("Need at least 4 values for kurtosis");
            }

            cancellationToken.ThrowIfCancellationRequested();

            var mean = Mean(list);
            var n = new Rational(list.Count);

            // Fourth moment - process in chunks
            const int chunkSize = 1000;
            Rational fourthMomentSum = Rational.Zero;

            for (int i = 0; i < list.Count; i += chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int chunkEnd = Math.Min(i + chunkSize, list.Count);
                var chunkSum = Rational.Zero;

                for (int j = i; j < chunkEnd; j++)
                {
                    var diff = list[j] - mean;
                    var squared = diff * diff;
                    chunkSum += squared * squared;
                }

                fourthMomentSum += chunkSum;
            }

            var fourthMoment = fourthMomentSum / n;

            // Variance squared
            var variance = Variance(list, false);
            var varianceSquared = variance * variance;

            if (varianceSquared.IsZero)
            {
                throw new ArgumentException("Kurtosis is undefined for constant data");
            }

            var kurtosis = fourthMoment / varianceSquared;

            // Excess kurtosis subtracts 3 (normal distribution kurtosis)
            if (excess)
            {
                kurtosis = kurtosis - new Rational(3);
            }

            return kurtosis;
        }, cancellationToken);
    }

    /// <summary>
    /// Covariance (Kovarianz)
    /// </summary>
    /// <remarks>
    /// $s_{xy}=\frac{1}{n-1}\sum_i(x_i-\bar{x})(y_i-\bar{y})$ (sample) or with divisor $n$ (population).
    /// </remarks>
    public static Rational Covariance(IEnumerable<Rational> x, IEnumerable<Rational> y, bool sample = true)
    {
        var xList = x.ToList();
        var yList = y.ToList();

        if (xList.Count != yList.Count)
        {
            throw new ArgumentException("X and Y must have same count");
        }

        if (xList.Count == 0)
        {
            throw new ArgumentException("Cannot compute covariance of empty datasets");
        }

        if (sample && xList.Count == 1)
        {
            throw new ArgumentException("Cannot compute sample covariance of single pair");
        }

        var xMean = Mean(xList);
        var yMean = Mean(yList);

        var products = xList.Zip(yList, (xi, yi) => (xi - xMean) * (yi - yMean));
        var sum = products.Aggregate(Rational.Zero, (acc, p) => acc + p);

        var divisor = sample ? new Rational(xList.Count - 1) : new Rational(xList.Count);
        var cov = sum / divisor;
        Steps.AddFormula(sample ? "Sample covariance" : "Population covariance",
            $@"s_{{xy}} = \frac{{1}}{{{(sample ? "n-1" : "n")}}}\sum (x_i-\bar{{x}})(y_i-\bar{{y}}) = \frac{{{StatSteps.Num(sum)}}}{{{StatSteps.Num(divisor)}}} = {StatSteps.Num(cov)}", "covariance");
        return cov;
    }

    /// <summary>
    /// Asynchronously computes the covariance between two datasets
    /// </summary>
    /// <param name="x">First dataset</param>
    /// <param name="y">Second dataset</param>
    /// <param name="sample">Whether to use sample covariance (N-1) or population covariance (N)</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the covariance computation</returns>
    public static async Task<Rational> CovarianceAsync(IEnumerable<Rational> x, IEnumerable<Rational> y, bool sample = true, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            var xList = x.ToList();
            var yList = y.ToList();

            if (xList.Count != yList.Count)
            {
                throw new ArgumentException("X and Y must have same count");
            }

            if (xList.Count == 0)
            {
                throw new ArgumentException("Cannot compute covariance of empty datasets");
            }

            if (sample && xList.Count == 1)
            {
                throw new ArgumentException("Cannot compute sample covariance of single pair");
            }

            cancellationToken.ThrowIfCancellationRequested();

            var xMean = Mean(xList);
            var yMean = Mean(yList);

            // Process in chunks for better cancellation responsiveness on large datasets
            const int chunkSize = 1000;
            Rational sum = Rational.Zero;

            for (int i = 0; i < xList.Count; i += chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int chunkEnd = Math.Min(i + chunkSize, xList.Count);
                var chunkSum = Rational.Zero;

                for (int j = i; j < chunkEnd; j++)
                {
                    chunkSum += (xList[j] - xMean) * (yList[j] - yMean);
                }

                sum += chunkSum;
            }

            var divisor = sample ? new Rational(xList.Count - 1) : new Rational(xList.Count);
            return sum / divisor;
        }, cancellationToken);
    }

    /// <summary>
    /// Correlation coefficient (Korrelationskoeffizient)
    /// </summary>
    /// <remarks>
    /// Pearson's $r=\frac{s_{xy}}{s_x s_y}=\frac{S_{xy}}{\sqrt{S_{xx}S_{yy}}}$ with $S_{xy}=\sum_i(x_i-\bar{x})(y_i-\bar{y})$;
    /// only one square root is needed, so $r$ is exact whenever $S_{xx}S_{yy}$ is a rational square (e.g. perfectly linear data give $\pm1$).
    /// A constant variable has $S_{xx}=0$, so $r$ is undefined and the method throws (also for a single pair).
    /// </remarks>
    /// <exception cref="ArgumentException">The counts differ, the data are empty or a variable is constant.</exception>
    public static Rational Correlation(IEnumerable<Rational> x, IEnumerable<Rational> y, EvaluationContext? context = null)
    {
        var xList = x.ToList();
        var yList = y.ToList();
        if (xList.Count != yList.Count)
        {
            throw new ArgumentException("X and Y must have same count");
        }

        if (xList.Count == 0)
        {
            throw new ArgumentException("Cannot compute correlation of empty datasets");
        }

        var xMean = MeanCore(xList);
        var yMean = MeanCore(yList);
        Rational sxy = Rational.Zero, sxx = Rational.Zero, syy = Rational.Zero;
        for (int i = 0; i < xList.Count; i++)
        {
            var dx = xList[i] - xMean;
            var dy = yList[i] - yMean;
            sxy += dx * dy;
            sxx += dx * dx;
            syy += dy * dy;
        }

        var denominatorSquared = sxx * syy;
        if (denominatorSquared.IsZero)
        {
            throw new ArgumentException("Correlation is undefined for a constant sample");
        }

        var root = StatSteps.Sqrt(denominatorSquared, (context ?? EvaluationContext.Empty).Digits);
        var r = sxy / root;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Pearson correlation",
                $@"r = \frac{{S_{{xy}}}}{{\sqrt{{S_{{xx}}S_{{yy}}}}}} = \frac{{{StatSteps.Num(sxy)}}}{{\sqrt{{{StatSteps.Num(sxx)}\cdot {StatSteps.Num(syy)}}}}} = {StatSteps.Num(r)}",
                "Pearson correlation", approximate: root * root != denominatorSquared);
        }

        return r;
    }

    /// <summary>
    /// Asynchronously computes the correlation coefficient between two datasets
    /// </summary>
    /// <remarks>
    /// Same as <see cref="Correlation(IEnumerable{Rational}, IEnumerable{Rational}, EvaluationContext)"/> (30 digits).
    /// </remarks>
    /// <exception cref="ArgumentException">As for the synchronous method (the task is faulted).</exception>
    /// <param name="x">First dataset</param>
    /// <param name="y">Second dataset</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the correlation computation</returns>
    public static Task<Rational> CorrelationAsync(IEnumerable<Rational> x, IEnumerable<Rational> y, CancellationToken cancellationToken = default)
    {
        var xList = x.ToList();
        var yList = y.ToList();
        return Task.Run(() => Correlation(xList, yList), cancellationToken);
    }

    /// <summary>
    /// Rank correlation (Spearman's rho)
    /// </summary>
    /// <remarks>
    /// Pearson correlation of the ranks, $\rho_S=r(\mathrm{rank}\,x,\mathrm{rank}\,y)$ (mid-ranks for ties, see <see cref="ComputeRanks"/>).
    /// </remarks>
    /// <exception cref="ArgumentException">The counts differ, the data are empty or a variable is constant (undefined).</exception>
    public static Rational SpearmanCorrelation(IEnumerable<Rational> x, IEnumerable<Rational> y, EvaluationContext? context = null)
    {
        var xRanks = ComputeRanks(x);
        var yRanks = ComputeRanks(y);
        Steps.Add("Replace the observations by their ranks (ties get the mean rank)");
        return Correlation(xRanks, yRanks, context);
    }

    /// <summary>
    /// Compute ranks for Spearman correlation
    /// </summary>
    /// <remarks>
    /// Ranks start at $1$; tied values get the average of the ranks they occupy (mid-ranks).
    /// </remarks>
    public static List<Rational> ComputeRanks(IEnumerable<Rational> values)
    {
        var indexed = values.Select((v, i) => new { Value = v, Index = i }).ToList();
        var sorted = indexed.OrderBy(x => x.Value).ToList();

        var ranks = new Rational[indexed.Count];

        int i = 0;
        while (i < sorted.Count)
        {
            int j = i;
            // Find all ties
            while (j < sorted.Count && sorted[j].Value == sorted[i].Value)
            {
                j++;
            }

            // Assign average rank to all ties
            var avgRank = new Rational(i + j + 1) / new Rational(2);
            for (int k = i; k < j; k++)
            {
                ranks[sorted[k].Index] = avgRank;
            }

            i = j;
        }

        return ranks.ToList();
    }

    /// <summary>
    /// Z-score standardization
    /// </summary>
    /// <remarks>
    /// $z_i=\frac{x_i-\bar{x}}{s}$ with the sample standard deviation $s$.
    /// </remarks>
    public static IReadOnlyList<Rational> ZScores(IEnumerable<Rational> values, EvaluationContext? context = null)
    {
        var list = values.ToList();
        var mean = MeanCore(list);
        var stdDev = StatSteps.Sqrt(VarianceCore(list, true).Variance, (context ?? EvaluationContext.Empty).Digits);

        if (stdDev.IsZero)
        {
            throw new ArgumentException("Cannot compute z-scores for zero variance");
        }

        return list.Select(x => (x - mean) / stdDev).ToList();
    }

    /// <summary>
    /// Percentile rank
    /// </summary>
    /// <remarks>
    /// $PR(v)=100\cdot\frac{c_{\lt}+\frac{1}{2}c_{=}}{n}$ with $c_{\lt}$ values below and $c_{=}$ values equal to $v$.
    /// </remarks>
    public static Rational PercentileRank(IEnumerable<Rational> values, Rational value)
    {
        var sorted = SortedCopy(values);
        if (sorted.Count == 0)
        {
            return Rational.Zero;
        }

        var countBelow = sorted.Count(x => x < value);
        var countEqual = sorted.Count(x => x == value);

        var rank = new Rational(countBelow) + new Rational(countEqual) / new Rational(2);
        return rank / new Rational(sorted.Count) * new Rational(100);
    }
}
