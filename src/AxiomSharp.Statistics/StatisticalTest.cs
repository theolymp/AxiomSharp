namespace AxiomSharp.Statistics;

/// <summary>Statistical hypothesis test that produced a result.</summary>
public enum StatisticalTest
{
    /// <summary>One-sample z-test.</summary>
    OneSampleZ,

    /// <summary>One-sample t-test.</summary>
    OneSampleT,

    /// <summary>Two-sample t-test with pooled variance.</summary>
    TwoSampleT,

    /// <summary>Welch's t-test for unequal variances.</summary>
    WelchT,

    /// <summary>Test of one proportion.</summary>
    OneProportionZ,

    /// <summary>Comparison of two proportions.</summary>
    TwoProportionZ,

    /// <summary>Fisher's exact test of a 2x2 table.</summary>
    FisherExact,

    /// <summary>Permutation test for the difference of means.</summary>
    Permutation,

    /// <summary>Exact binomial test.</summary>
    Binomial,

    /// <summary>McNemar's test of paired yes-or-no data.</summary>
    McNemar,

    /// <summary>Friedman test of repeated measurements.</summary>
    Friedman,

    /// <summary>Kendall rank correlation test.</summary>
    KendallCorrelation,

    /// <summary>Chi-squared test.</summary>
    ChiSquared,

    /// <summary>Chi-squared goodness-of-fit test.</summary>
    ChiSquareGoodnessOfFit,

    /// <summary>Chi-squared test of independence.</summary>
    ChiSquareIndependence,

    /// <summary>One-way analysis of variance.</summary>
    OneWayAnova,

    /// <summary>F-test for equality of variances.</summary>
    FVariance,

    /// <summary>Kolmogorov-Smirnov test.</summary>
    KolmogorovSmirnov,

    /// <summary>Mann-Whitney U test.</summary>
    MannWhitneyU,

    /// <summary>Wilcoxon signed-rank test.</summary>
    WilcoxonSignedRank,

    /// <summary>Kruskal-Wallis test.</summary>
    KruskalWallis,

    /// <summary>Test of the Pearson correlation.</summary>
    PearsonCorrelation,

    /// <summary>Spearman rank correlation, t approximation.</summary>
    SpearmanCorrelation,

    /// <summary>Exact Spearman rank correlation test.</summary>
    SpearmanExact,

    /// <summary>Spearman rank correlation, Edgeworth expansion.</summary>
    SpearmanEdgeworth,

    /// <summary>Anderson-Darling normality test.</summary>
    AndersonDarling,

    /// <summary>Shapiro-Wilk normality test.</summary>
    ShapiroWilk,

    /// <summary>Sign test.</summary>
    Sign,

    /// <summary>Augmented Dickey-Fuller unit-root test.</summary>
    AugmentedDickeyFuller,
}

internal static class StatisticalTestText
{
    public static string Describe(this StatisticalTest value) => value switch
    {
        StatisticalTest.OneSampleZ => "One-Sample z-Test",
        StatisticalTest.OneSampleT => "One-Sample t-Test",
        StatisticalTest.TwoSampleT => "Two-Sample t-Test",
        StatisticalTest.WelchT => "Welch's t-Test",
        StatisticalTest.OneProportionZ => "One-Proportion z-Test",
        StatisticalTest.TwoProportionZ => "Two-Proportion z-Test",
        StatisticalTest.FisherExact => "Fisher's exact test",
        StatisticalTest.Permutation => "Permutation test for the difference of means",
        StatisticalTest.Binomial => "Binomial test (exact)",
        StatisticalTest.McNemar => "McNemar test (exact)",
        StatisticalTest.Friedman => "Friedman test (exact)",
        StatisticalTest.KendallCorrelation => "Kendall rank correlation test (exact)",
        StatisticalTest.ChiSquared => "Chi-Squared Test",
        StatisticalTest.ChiSquareGoodnessOfFit => "Chi-Square Goodness of Fit Test",
        StatisticalTest.ChiSquareIndependence => "Chi-Square Test of Independence",
        StatisticalTest.OneWayAnova => "One-Way ANOVA",
        StatisticalTest.FVariance => "F-Test for Equality of Variances",
        StatisticalTest.KolmogorovSmirnov => "Kolmogorov-Smirnov Test",
        StatisticalTest.MannWhitneyU => "Mann-Whitney U Test",
        StatisticalTest.WilcoxonSignedRank => "Wilcoxon Signed-Rank Test",
        StatisticalTest.KruskalWallis => "Kruskal-Wallis Test",
        StatisticalTest.PearsonCorrelation => "Pearson Correlation Test",
        StatisticalTest.SpearmanCorrelation => "Spearman Rank Correlation Test",
        StatisticalTest.SpearmanExact => "Exact Spearman Rank Correlation Test",
        StatisticalTest.SpearmanEdgeworth => "Spearman Rank Correlation Test (Edgeworth expansion)",
        StatisticalTest.AndersonDarling => "Anderson-Darling Normality Test",
        StatisticalTest.ShapiroWilk => "Shapiro-Wilk Normality Test",
        StatisticalTest.Sign => "Sign Test",
        StatisticalTest.AugmentedDickeyFuller => "Augmented Dickey-Fuller Test",
        _ => value.ToString(),
    };
}
