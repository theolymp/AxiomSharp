using System.Numerics;

namespace AxiomSharp.Statistics;

// Approximate overloads over every number type with roots (double, float, Half, Real). The Rational overloads
// stay the exact default; integer data (no IRootFunctions) binds to them, so Mean([1, 2]) is the exact 3/2.
public static partial class DescriptiveStatistics
{
    /// <summary>The arithmetic mean $\bar{x}=\frac{1}{n}\sum_{i=1}^{n}x_i$ in <typeparamref name="T"/>.</summary>
    /// <exception cref="ArgumentException">The data set is empty.</exception>
    public static T Mean<T>(IEnumerable<T> values) where T : INumber<T>, IRootFunctions<T> =>
        MeanOf(values as IReadOnlyList<T> ?? [.. values]);

    /// <summary>The median: the middle value of the sorted data, or the mean of the two middle values for even $n$.</summary>
    /// <exception cref="ArgumentException">The data set is empty.</exception>
    public static T Median<T>(IEnumerable<T> values) where T : INumber<T>, IRootFunctions<T>
    {
        T[] sorted = [.. values];
        if (sorted.Length == 0)
        {
            throw new ArgumentException("Cannot compute median of empty dataset");
        }

        Array.Sort(sorted);
        int n = sorted.Length;
        return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / T.CreateChecked(2);
    }

    /// <summary>
    /// The sample variance $s^2=\frac{1}{n-1}\sum_i(x_i-\bar{x})^2$ (<paramref name="sample"/> = true, needs $n \ge 2$)
    /// or the population variance $\sigma^2=\frac{1}{n}\sum_i(x_i-\bar{x})^2$, by the two-pass formula.
    /// </summary>
    /// <exception cref="ArgumentException">Too few values.</exception>
    public static T Variance<T>(IEnumerable<T> values, bool sample = true) where T : INumber<T>, IRootFunctions<T> =>
        VarianceOf(values as IReadOnlyList<T> ?? [.. values], sample);

    /// <summary>The standard deviation $\sqrt{s^2}$ (sample) or $\sqrt{\sigma^2}$ (population) in <typeparamref name="T"/>.</summary>
    /// <exception cref="ArgumentException">Too few values.</exception>
    public static T StandardDeviation<T>(IEnumerable<T> values, bool sample = true) where T : INumber<T>, IRootFunctions<T> =>
        T.Sqrt(VarianceOf(values as IReadOnlyList<T> ?? [.. values], sample));

    /// <summary>
    /// The quantile in <typeparamref name="T"/> by linear interpolation between order statistics ("type 7"):
    /// $h=p(n-1)$, $Q(p)=x_{(\lfloor h\rfloor)}+(h-\lfloor h\rfloor)(x_{(\lfloor h\rfloor+1)}-x_{(\lfloor h\rfloor)})$.
    /// </summary>
    /// <exception cref="ArgumentException">$p\notin[0,1]$ or the data set is empty.</exception>
    public static T Quantile<T>(IEnumerable<T> values, T p) where T : INumber<T>, IRootFunctions<T>
    {
        if (p < T.Zero || p > T.One)
        {
            throw new ArgumentException("Quantile parameter must be between 0 and 1");
        }

        T[] sorted = [.. values];
        if (sorted.Length == 0)
        {
            throw new ArgumentException("Cannot compute quantile of empty dataset");
        }

        Array.Sort(sorted);
        var h = p * T.CreateChecked(sorted.Length - 1);
        int j = int.CreateTruncating(h);   // h >= 0: truncation is the floor
        if (j >= sorted.Length - 1)
        {
            return sorted[^1];
        }

        var g = h - T.CreateChecked(j);
        return sorted[j] + g * (sorted[j + 1] - sorted[j]);
    }

    /// <summary>The first quartile $Q(1/4)$ in <typeparamref name="T"/> (see <see cref="Quantile{T}(IEnumerable{T}, T)"/>).</summary>
    public static T FirstQuartile<T>(IEnumerable<T> values) where T : INumber<T>, IRootFunctions<T> =>
        Quantile(values, T.One / T.CreateChecked(4));

    /// <summary>The third quartile $Q(3/4)$ in <typeparamref name="T"/>.</summary>
    public static T ThirdQuartile<T>(IEnumerable<T> values) where T : INumber<T>, IRootFunctions<T> =>
        Quantile(values, T.CreateChecked(3) / T.CreateChecked(4));

    /// <summary>The interquartile range $Q(3/4)-Q(1/4)$ in <typeparamref name="T"/>.</summary>
    public static T InterquartileRange<T>(IEnumerable<T> values) where T : INumber<T>, IRootFunctions<T>
    {
        var list = values as IReadOnlyList<T> ?? [.. values];
        return ThirdQuartile(list) - FirstQuartile(list);
    }

    /// <summary>The moment skewness $g_1=\frac{m_3}{m_2^{3/2}}$ with $m_k=\frac1n\sum_i(x_i-\bar x)^k$ in <typeparamref name="T"/>.</summary>
    /// <exception cref="ArgumentException">The data set is empty or constant.</exception>
    public static T Skewness<T>(IEnumerable<T> values) where T : INumber<T>, IRootFunctions<T>
    {
        var (m2, m3, _) = Moments(values as IReadOnlyList<T> ?? [.. values]);
        return m3 / (m2 * T.Sqrt(m2));
    }

    /// <summary>The moment kurtosis $g_2=\frac{m_4}{m_2^2}$ in <typeparamref name="T"/>, minus $3$ for the excess (default).</summary>
    /// <exception cref="ArgumentException">The data set is empty or constant.</exception>
    public static T Kurtosis<T>(IEnumerable<T> values, bool excess = true) where T : INumber<T>, IRootFunctions<T>
    {
        var (m2, _, m4) = Moments(values as IReadOnlyList<T> ?? [.. values]);
        var k = m4 / (m2 * m2);
        return excess ? k - T.CreateChecked(3) : k;
    }

    /// <summary>
    /// The covariance $\frac{1}{n-1}\sum_i(x_i-\bar x)(y_i-\bar y)$ (sample) or with $\frac1n$ (population) in <typeparamref name="T"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The lengths differ or there are too few pairs.</exception>
    public static T Covariance<T>(IEnumerable<T> x, IEnumerable<T> y, bool sample = true) where T : INumber<T>, IRootFunctions<T>
    {
        var (xs, ys) = PairsOf(x, y, sample ? 2 : 1);
        T mx = MeanOf(xs), my = MeanOf(ys), sum = T.Zero;
        for (int i = 0; i < xs.Count; i++)
        {
            sum += (xs[i] - mx) * (ys[i] - my);
        }

        return sum / T.CreateChecked(sample ? xs.Count - 1 : xs.Count);
    }

    /// <summary>The Pearson correlation $r=\frac{s_{xy}}{s_x s_y}$ in <typeparamref name="T"/>.</summary>
    /// <exception cref="ArgumentException">The lengths differ, there are fewer than two pairs or a sample is constant.</exception>
    public static T Correlation<T>(IEnumerable<T> x, IEnumerable<T> y) where T : INumber<T>, IRootFunctions<T>
    {
        var (xs, ys) = PairsOf(x, y, 2);
        T mx = MeanOf(xs), my = MeanOf(ys), sxy = T.Zero, sxx = T.Zero, syy = T.Zero;
        for (int i = 0; i < xs.Count; i++)
        {
            T dx = xs[i] - mx, dy = ys[i] - my;
            sxy += dx * dy; sxx += dx * dx; syy += dy * dy;
        }
        if (T.IsZero(sxx) || T.IsZero(syy))
        {
            throw new ArgumentException("Correlation is undefined for a constant sample");
        }

        return sxy / T.Sqrt(sxx * syy);
    }

    private static (IReadOnlyList<T> X, IReadOnlyList<T> Y) PairsOf<T>(IEnumerable<T> x, IEnumerable<T> y, int min)
    {
        IReadOnlyList<T> xs = x as IReadOnlyList<T> ?? [.. x], ys = y as IReadOnlyList<T> ?? [.. y];
        if (xs.Count != ys.Count)
        {
            throw new ArgumentException("Datasets must have the same length");
        }

        if (xs.Count < min)
        {
            throw new ArgumentException($"Need at least {min} pairs");
        }

        return (xs, ys);
    }

    private static (T M2, T M3, T M4) Moments<T>(IReadOnlyList<T> list) where T : INumber<T>
    {
        var mean = MeanOf(list);
        T m2 = T.Zero, m3 = T.Zero, m4 = T.Zero;
        foreach (var x in list)
        {
            T d = x - mean, d2 = d * d;
            m2 += d2; m3 += d2 * d; m4 += d2 * d2;
        }
        if (T.IsZero(m2))
        {
            throw new ArgumentException("The moments are undefined for a constant sample");
        }

        var n = T.CreateChecked(list.Count);
        return (m2 / n, m3 / n, m4 / n);
    }

    private static T MeanOf<T>(IReadOnlyList<T> list) where T : INumber<T>
    {
        if (list.Count == 0)
        {
            throw new ArgumentException("Cannot compute mean of empty dataset");
        }

        var sum = T.Zero;
        bool constant = true;
        foreach (var x in list)
        {
            sum += x;
            constant &= x == list[0];
        }

        // the rounded mean of equal values can differ from them, which would give constant data a spread
        return constant ? list[0] : sum / T.CreateChecked(list.Count);
    }

    private static T VarianceOf<T>(IReadOnlyList<T> list, bool sample) where T : INumber<T>
    {
        if (list.Count == 0)
        {
            throw new ArgumentException("Cannot compute variance of empty dataset");
        }

        if (sample && list.Count == 1)
        {
            throw new ArgumentException("Cannot compute sample variance of single value");
        }

        var mean = MeanOf(list);
        var sum = T.Zero;
        foreach (var x in list)
        {
            sum += (x - mean) * (x - mean);
        }

        return sum / T.CreateChecked(sample ? list.Count - 1 : list.Count);
    }
}
