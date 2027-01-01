using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Infinite series analysis
/// Implements convergence tests and series evaluation
/// </summary>
public static class InfiniteSeries
{
    /// <summary>
    /// Represents an infinite series ∑ a_n
    /// </summary>
    public class Series
    {
        private readonly Func<int, Rational> _termFunction;

        /// <summary>Closed formula for the term $a_n$ as an expression in $n$, if known.</summary>
        public Expression? TermFormula { get; }
        /// <summary>Human-readable description of the series.</summary>
        public string Description { get; set; }
        /// <summary>Index of the first term (default 1).</summary>
        public int StartIndex { get; set; } = 1;

        /// <summary>Creates the series $\sum a_n$ from a term function $n \mapsto a_n$.</summary>
        public Series(Func<int, Rational> termFunction, Expression? termFormula = null, string? description = null, int startIndex = 1)
        {
            _termFunction = termFunction ?? throw new ArgumentNullException(nameof(termFunction));
            TermFormula = termFormula;
            Description = description ?? "Generic series";
            StartIndex = startIndex;
        }

        /// <summary>
        /// Get the n-th term a_n
        /// </summary>
        public Rational GetTerm(int n)
        {
            return _termFunction(n);
        }

        /// <summary>
        /// Compute partial sum S_n = ∑(k=StartIndex to n) a_k
        /// </summary>
        public Rational PartialSum(int n)
        {
            var sum = Rational.Zero;
            for (int k = StartIndex; k <= n; k++)
            {
                sum += GetTerm(k);
            }
            return sum;
        }

        /// <summary>
        /// Compute sequence of partial sums
        /// </summary>
        public Rational[] PartialSums(int count)
        {
            var sums = new Rational[count];
            var runningSum = Rational.Zero;

            for (int i = 0; i < count; i++)
            {
                runningSum += GetTerm(StartIndex + i);
                sums[i] = runningSum;
            }

            return sums;
        }
    }

    /// <summary>
    /// Result of convergence test
    /// </summary>
    public class ConvergenceResult
    {
        /// <summary><c>true</c> if the series was judged convergent, <c>false</c> if divergent, <c>null</c> if the test does not decide.</summary>
        public bool? Converges { get; set; }
        /// <summary><c>true</c> if $\sum |a_n|$ converges, <c>null</c> if undecided.</summary>
        public bool? AbsolutelyConverges { get; set; }
        /// <summary>The sum (or its numerical estimate) when the series converges.</summary>
        public Rational? Sum { get; set; }
        /// <summary>Name of the convergence test that produced the verdict.</summary>
        public ConvergenceTest TestMethod { get; set; }

        /// <summary>The test and its outcome as readable text.</summary>
        public string Description { get => _description ?? TestMethod.ToString(); set => _description = value; }

        private string? _description;
        /// <summary>Characteristic value of the test, for example the limit of $|a_{n+1}/a_n|$.</summary>
        public Rational? TestValue { get; set; }
        /// <summary>Number of terms that were evaluated.</summary>
        public int TermsComputed { get; set; }
        /// <summary>Estimate of the truncation error of <c>Sum</c>.</summary>
        public Rational? ErrorEstimate { get; set; }
        /// <summary>Free-text explanation of the result.</summary>
        public string Details { get; set; } = string.Empty;

        /// <inheritdoc/>
        public override string ToString()
        {
            var convergence = AbsolutelyConverges == true ? "Absolutely converges" :
                            Converges switch { true => "Converges", false => "Diverges", null => "Undecided" };

            var sumStr = Sum.HasValue ? $", sum ≈ {Sum}" : "";
            return $"{convergence} ({Description}){sumStr}";
        }
    }

    /// <summary>
    /// Standard series factory
    /// </summary>
    public static class StandardSeries
    {
        /// <summary>
        /// Geometric series: ∑ ar^(n-1) = a + ar + ar² + ...
        /// </summary>
        public static Series Geometric(Rational firstTerm, Rational commonRatio)
        {
            return new Series(
                n => firstTerm * Rational.Power(commonRatio, n - 1),
                firstTerm * Expression.Power(Expression.Constant(commonRatio), Expression.Variable("n") - Expression.Constant(Rational.One)),
                $"Geometric: a = {firstTerm}, r = {commonRatio}"
            );
        }

        /// <summary>
        /// Harmonic series: ∑ 1/n
        /// </summary>
        public static Series Harmonic()
        {
            return new Series(
                n => Rational.One / new Rational(n),
                Rational.One / Expression.Variable("n"),
                "Harmonic series"
            );
        }

        /// <summary>
        /// p-series: ∑ 1/n^p
        /// </summary>
        public static Series PSeries(Rational p)
        {
            return new Series(
                n => Sequences.StandardSequences.PowerTerm(n, p),
                Rational.One / Expression.Power(Expression.Variable("n"), Expression.Constant(p)),
                $"p-series with p = {p}"
            );
        }

        /// <summary>
        /// Alternating harmonic series: ∑ (-1)^(n+1) / n
        /// </summary>
        public static Series AlternatingHarmonic()
        {
            return new Series(
                n => (n % 2 == 1 ? Rational.One : new Rational(-1)) / new Rational(n),
                Expression.Power(Expression.Constant(new Rational(-1)), Expression.Variable("n") + Expression.Constant(Rational.One)) / Expression.Variable("n"),
                "Alternating harmonic series"
            );
        }

        /// <summary>
        /// Factorial series: ∑ n!/n^n (related to Stirling's approximation)
        /// </summary>
        public static Series Factorial()
        {
            return new Series(
                n => ComputeFactorial(n) / Rational.Power(new Rational(n), n),
                null,
                "Factorial series: n!/n^n"
            );
        }

        /// <summary>
        /// Exponential series: ∑ x^n / n! (for specific x)
        /// </summary>
        public static Series Exponential(Rational x)
        {
            return new Series(
                n => Rational.Power(x, n) / ComputeFactorial(n),
                Expression.Power(Expression.Constant(x), Expression.Variable("n")) / Expression.Symbol("n!"),
                $"Exponential series: x = {x}",
                startIndex: 0
            );
        }

        /// <summary>
        /// Logarithmic series: ∑ x^n / n (for ln(1+x))
        /// </summary>
        public static Series Logarithmic(Rational x)
        {
            return new Series(
                n => Rational.Power(x, n) / new Rational(n),
                Expression.Power(Expression.Constant(x), Expression.Variable("n")) / Expression.Variable("n"),
                $"Logarithmic series: x = {x}"
            );
        }

        /// <summary>
        /// Leibniz series for π/4: ∑ (-1)^n / (2n+1)
        /// </summary>
        public static Series LeibnizPi()
        {
            return new Series(
                n => (n % 2 == 0 ? Rational.One : new Rational(-1)) / new Rational(2 * n + 1),
                Expression.Power(Expression.Constant(new Rational(-1)), Expression.Variable("n")) / (new Rational(2) * Expression.Variable("n") + Rational.One),
                "Leibniz series for π/4",
                startIndex: 0
            );
        }

        private static Rational ComputeFactorial(int n)
        {
            if (n < 0)
            {
                throw new ArgumentException("Factorial undefined for negative numbers");
            }

            if (n == 0 || n == 1)
            {
                return Rational.One;
            }

            var result = Rational.One;
            for (int i = 2; i <= n; i++)
            {
                result *= new Rational(i);
            }
            return result;
        }
    }

    /// <summary>
    /// Convergence tests for infinite series
    /// </summary>
    public static class ConvergenceTests
    {
        /// <summary>
        /// Ratio test (d'Alembert): $q = \lim |a_{n+1}/a_n|$; $q \lt 1$ converges absolutely, $q \gt 1$ diverges, $q = 1$ is inconclusive.
        /// </summary>
        /// <remarks>The limit is estimated from $r_N = |a_{N+1}/a_N|$ by Richardson extrapolation $q \approx 2r_{2N} - r_N$,
        /// which removes the $1/N$ term of ratios such as $n/(n+1)$; values within $10^{-3}$ of 1 count as inconclusive
        /// (the harmonic series is therefore not classified by this test).</remarks>
        public static ConvergenceResult RatioTest(Series series, int testTerms = 100)
        {
            int n = Math.Max(testTerms / 2, series.StartIndex + 1);
            Rational? R(int k)
            {
                var ak = series.GetTerm(k);
                return ak.IsZero ? null : Rational.Abs(series.GetTerm(k + 1) / ak);
            }
            var r1 = R(n);
            var r2 = R(2 * n);
            if (r1 is null || r2 is null)
            {
                return new ConvergenceResult { Converges = null, TestMethod = ConvergenceTest.RatioTest, Description = "Ratio test", Details = "Insufficient non-zero terms" };
            }
            var limit = r1.Value == r2.Value ? r1.Value : 2 * r2.Value - r1.Value;
            bool inconclusive = Rational.Abs(limit - 1) < new Rational(1, 1000);
            Steps.AddValue("Ratio test: estimated limit of |a(n+1)/a(n)|", "q", limit, approximate: r1.Value != r2.Value);
            return new ConvergenceResult
            {
                Converges = inconclusive ? null : limit < Rational.One,
                AbsolutelyConverges = inconclusive ? null : limit < Rational.One,
                TestMethod = ConvergenceTest.RatioTest,
                Description = "Ratio test",
                TestValue = limit,
                TermsComputed = 2 * n + 1,
                Details = inconclusive ? "Test inconclusive (limit = 1)" :
                          limit < Rational.One ? "Series converges absolutely" : "Series diverges"
            };
        }

        /// <summary>
        /// Gauss test: if $\left|\frac{a_n}{a_{n+1}}\right| = 1 + \frac{R}{n} + O\!\left(\frac{1}{n^{2}}\right)$, the series
        /// $\sum |a_n|$ converges for $R \gt 1$ and diverges for $R \le 1$ (Raabe's test is the case $R \ne 1$).
        /// $R$ is estimated as $\lim n\,(|a_n/a_{n+1}| - 1)$ with Richardson extrapolation; it decides $p$-series
        /// $\sum n^{-p}$ ($R = p$), in particular the harmonic series ($R = 1$, divergent).
        /// </summary>
        /// <remarks>Heuristic: series whose ratio has a logarithmic correction (such as $\sum 1/(n\ln^2 n)$, which converges)
        /// do not have the assumed form and may be misclassified.</remarks>
        public static ConvergenceResult GaussTest(Series series, int testTerms = 1000)
        {
            int n = Math.Max(testTerms / 2, series.StartIndex + 1);
            Rational? Raabe(int k)
            {
                var next = series.GetTerm(k + 1);
                return next.IsZero ? null : k * (Rational.Abs(series.GetTerm(k) / next) - 1);
            }
            var r1 = Raabe(n);
            var r2 = Raabe(2 * n);
            if (r1 is null || r2 is null)
            {
                return new ConvergenceResult { Converges = null, TestMethod = ConvergenceTest.GaussTest, Description = "Gauss test", Details = "Insufficient non-zero terms" };
            }

            var R = r1.Value == r2.Value ? r1.Value : 2 * r2.Value - r1.Value;
            bool converges = R > 1 + new Rational(1, 100);
            Steps.AddValue("Gauss test: estimated R in |a(n)/a(n+1)| = 1 + R/n + ...", "R", R, approximate: r1.Value != r2.Value);
            return new ConvergenceResult
            {
                Converges = converges,
                AbsolutelyConverges = converges,
                TestMethod = ConvergenceTest.GaussTest,
                Description = "Gauss test",
                TestValue = R,
                TermsComputed = 2 * n + 1,
                Details = converges ? "R > 1: series converges absolutely" : "R <= 1: series of absolute values diverges"
            };
        }

        /// <summary>
        /// Root test (Cauchy-Hadamard criterion): $q = \lim\sqrt[n]{|a_n|}$, convergent for $q \lt 1$, divergent for $q \gt 1$.
        /// </summary>
        /// <remarks>With $r(N) = |a_{2N}/a_N|^{1/N}$ the estimate $q \approx r(2N)^2/r(N)$ is free of power factors: it is exact for
        /// $a_n = c\,q^{n}n^{-p}$. An estimate within $10^{-6}$ of 1 decides nothing.</remarks>
        public static ConvergenceResult RootTest(Series series, int testTerms = 100)
        {
            int n = Math.Max(Math.Max(series.StartIndex, 1), testTerms / 4);
            var (a1, a2, a4) = (Rational.Abs(series.GetTerm(n)), Rational.Abs(series.GetTerm(2 * n)), Rational.Abs(series.GetTerm(4 * n)));
            if (a1.IsZero || a2.IsZero || a4.IsZero)
            {
                return new ConvergenceResult { Converges = null, TestMethod = ConvergenceTest.RootTest, Description = "Root test", Details = "Insufficient non-zero terms" };
            }

            var q = RationalMath.Root(a4 / a2, n, 30) * RationalMath.Root(a1 / a2, n, 30);    // r(2N)^2 = (a4/a2)^(1/N)
            bool? converges = Rational.Abs(q - Rational.One) < new Rational(1, 1_000_000) ? null : q < Rational.One;
            return new ConvergenceResult
            {
                Converges = converges,
                AbsolutelyConverges = converges,
                TestMethod = ConvergenceTest.RootTest,
                Description = "Root test",
                TestValue = q,
                TermsComputed = 3,
                Details = converges switch { true => "Series converges absolutely", false => "Series diverges", null => "Test inconclusive (limit = 1)" }
            };
        }

        /// <summary>
        /// Comparison test using known convergent/divergent series
        /// </summary>
        public static ConvergenceResult ComparisonTest(Series series, Series comparisonSeries, bool useLimit = false, int testTerms = 100)
        {
            if (useLimit)
            {
                return LimitComparisonTest(series, comparisonSeries, testTerms);
            }

            // Direct comparison: if 0 ≤ a_n ≤ b_n and ∑b_n converges, then ∑a_n converges
            var allTermsValid = true;

            for (int n = Math.Max(series.StartIndex, comparisonSeries.StartIndex); n <= testTerms; n++)
            {
                var an = Rational.Abs(series.GetTerm(n));
                var bn = Rational.Abs(comparisonSeries.GetTerm(n));

                if (an > bn)
                {
                    allTermsValid = false;
                    break;
                }
            }

            var comparison = AnalyzeConvergence(comparisonSeries);
            bool majorant = allTermsValid && comparison.AbsolutelyConverges == true;
            return new ConvergenceResult
            {
                Converges = majorant ? true : null,
                AbsolutelyConverges = majorant ? true : null,
                TestMethod = ConvergenceTest.ComparisonTest,
                Description = "Comparison test",
                Details = !allTermsValid ? "Terms not consistently smaller than comparison series"
                    : majorant ? "Terms bounded by an absolutely convergent series" : "The comparison series is not known to converge absolutely"
            };
        }

        /// <summary>
        /// Limit comparison test
        /// </summary>
        public static ConvergenceResult LimitComparisonTest(Series series, Series comparisonSeries, int testTerms = 100)
        {
            var ratios = new List<Rational>();

            for (int n = Math.Max(series.StartIndex, comparisonSeries.StartIndex); n <= testTerms; n++)
            {
                var an = Rational.Abs(series.GetTerm(n));
                var bn = Rational.Abs(comparisonSeries.GetTerm(n));

                if (bn != Rational.Zero)
                {
                    ratios.Add(an / bn);
                }
            }

            if (ratios.Count == 0)
            {
                return new ConvergenceResult
                {
                    Converges = null,
                    TestMethod = ConvergenceTest.LimitComparisonTest,
                    Description = "Limit comparison test",
                    Details = "Comparison series has zero terms"
                };
            }

            // both behave alike if |a_n|/|b_n| tends to a positive limit: the ratio has to settle
            var (middle, last) = (ratios[ratios.Count / 2], ratios[^1]);
            bool settled = last > Rational.Zero && Rational.Abs(last - middle) <= last / 20;
            var verdict = settled ? AnalyzeConvergence(comparisonSeries).AbsolutelyConverges : null;
            return new ConvergenceResult
            {
                Converges = verdict == true ? true : null,
                AbsolutelyConverges = verdict,
                TestMethod = ConvergenceTest.LimitComparisonTest,
                Description = "Limit comparison test",
                TestValue = last,
                Details = !settled ? "The ratio of the terms does not settle at a positive value"
                    : verdict switch { true => "Both series converge absolutely", false => "Neither series converges absolutely", null => "The comparison series is undecided" }
            };
        }

        /// <summary>
        /// Alternating series test (Leibniz): if the signs alternate and $|a_n|$ decreases monotonically to $0$, the
        /// series converges. Absolute convergence is then decided by <see cref="GaussTest"/> on $|a_n|$.
        /// </summary>
        /// <remarks>Monotonicity is checked on the first <paramref name="testTerms"/> terms; $|a_n| \to 0$ is accepted when
        /// $|a_{4N}|/|a_{2N}| \le 0.9$ (power-law or faster decay), which excludes limits $\ne 0$ such as $1 + 1/n$.</remarks>
        public static ConvergenceResult AlternatingSeriesTest(Series series, int testTerms = 100)
        {
            int start = series.StartIndex;
            bool isAlternating = true, isDecreasing = true;
            var previous = series.GetTerm(start);
            for (int n = start + 1; n <= start + testTerms; n++)
            {
                var term = series.GetTerm(n);
                if (term.IsZero || previous.IsZero || term.Numerator.Sign == previous.Numerator.Sign)
                {
                    isAlternating = false;
                }

                if (Rational.Abs(term) > Rational.Abs(previous))
                {
                    isDecreasing = false;
                }

                previous = term;
            }
            if (!isAlternating)
            {
                return new ConvergenceResult { Converges = null, TestMethod = ConvergenceTest.LeibnizTest, Description = "Alternating series test", Details = "Series is not alternating" };
            }

            bool approachesZero = TermsApproachZero(series, testTerms);
            bool converges = isDecreasing && approachesZero;
            bool? absolute = null;
            if (converges)
            {
                var abs = new Series(k => Rational.Abs(series.GetTerm(k)), null, "absolute values", series.StartIndex);
                absolute = RatioTest(abs, testTerms) is { AbsolutelyConverges: { } q } ? q : GaussTest(abs).Converges;
            }
            Steps.Add(converges ? "Leibniz criterion: alternating, |a(n)| decreasing to 0, so the series converges"
                                : "Leibniz criterion not satisfied");
            return new ConvergenceResult
            {
                Converges = converges,
                AbsolutelyConverges = absolute,
                TestMethod = ConvergenceTest.LeibnizTest,
                Description = "Alternating series test",
                TermsComputed = testTerms,
                Details = converges
                    ? (absolute == true ? "Series converges absolutely" : "Series converges conditionally (alternating, terms decreasing to zero)")
                    : "Series fails alternating series test"
            };
        }

        /// <summary>Heuristic test of $a_n \to 0$: $|a_{4N}| \le 0.9\,|a_{2N}|$ and $|a_{2N}| \le |a_N|$ for $N$ = <paramref name="testTerms"/>.</summary>
        internal static bool TermsApproachZero(Series series, int testTerms)
        {
            int n = Math.Max(testTerms, series.StartIndex + 1);
            var a1 = Rational.Abs(series.GetTerm(n));
            var a2 = Rational.Abs(series.GetTerm(2 * n));
            var a4 = Rational.Abs(series.GetTerm(4 * n));
            if (a4.IsZero)
            {
                return true;
            }

            return a2 <= a1 && a4 <= new Rational(9, 10) * a2;
        }

        /// <summary>
        /// Comprehensive convergence analysis: the term test ($a_n \not\to 0$ diverges), the Leibniz criterion for
        /// alternating series, the ratio test, and the Gauss test for the borderline case $q = 1$
        /// (so $\sum 1/n$ is reported divergent and $\sum 1/n^{2}$ convergent).
        /// </summary>
        public static ConvergenceResult AnalyzeConvergence(Series series)
        {
            using var _ = Steps.Section("Convergence analysis of " + series.Description);
            if (!TermsApproachZero(series, 100))
            {
                Steps.Add("Term test: a(n) does not tend to 0, so the series diverges");
                return new ConvergenceResult
                {
                    Converges = false,
                    AbsolutelyConverges = false,
                    TestMethod = ConvergenceTest.TermTest,
                    Description = "Term test",
                    Details = "Terms do not tend to zero"
                };
            }
            var alternating = AlternatingSeriesTest(series);
            if (alternating.Converges == true)
            {
                return alternating;
            }

            var ratio = RatioTest(series);
            if (ratio.AbsolutelyConverges.HasValue)
            {
                return ratio;
            }

            var abs = new Series(k => Rational.Abs(series.GetTerm(k)), null, "absolute values", series.StartIndex);
            return GaussTest(abs);
        }
    }

    /// <summary>
    /// Series evaluation and summation
    /// </summary>
    public static class SeriesEvaluation
    {
        /// <summary>
        /// Evaluate series sum with given precision
        /// </summary>
        public static ConvergenceResult EvaluateSum(Series series, Rational tolerance = default, int maxTerms = 10000)
        {
            if (tolerance == default)
            {
                tolerance = new Rational(1, 1000000);
            }

            var partialSums = new List<Rational>();
            var sum = Rational.Zero;

            for (int n = series.StartIndex; n <= maxTerms; n++)
            {
                sum += series.GetTerm(n);
                partialSums.Add(sum);

                // Check for convergence
                if (partialSums.Count >= 10)
                {
                    var recentSums = partialSums.Skip(partialSums.Count - 10).ToArray();
                    var maxChange = Rational.Zero;

                    for (int i = 1; i < recentSums.Length; i++)
                    {
                        var change = Rational.Abs(recentSums[i] - recentSums[i - 1]);
                        maxChange = change > maxChange ? change : maxChange;
                    }

                    if (maxChange < tolerance)
                    {
                        return new ConvergenceResult
                        {
                            Converges = true,
                            Sum = sum,
                            TestMethod = ConvergenceTest.DirectSummation,
                            Description = "Direct summation",
                            TermsComputed = n - series.StartIndex + 1,
                            ErrorEstimate = maxChange
                        };
                    }
                }
            }

            return new ConvergenceResult
            {
                Converges = false,
                Sum = sum,
                TestMethod = ConvergenceTest.DirectSummation,
                Description = "Direct summation (did not converge)",
                TermsComputed = maxTerms - series.StartIndex + 1
            };
        }

        /// <summary>
        /// Evaluate geometric series sum analytically
        /// </summary>
        public static ConvergenceResult EvaluateGeometricSum(Rational firstTerm, Rational commonRatio)
        {
            if (Rational.Abs(commonRatio) >= Rational.One)
            {
                return new ConvergenceResult
                {
                    Converges = false,
                    TestMethod = ConvergenceTest.GeometricSeries,
                    Description = "Geometric series formula",
                    Details = $"|r| = {Rational.Abs(commonRatio)} ≥ 1"
                };
            }

            var sum = firstTerm / (Rational.One - commonRatio);

            return new ConvergenceResult
            {
                Converges = true,
                AbsolutelyConverges = true,
                Sum = sum,
                TestMethod = ConvergenceTest.GeometricSeries,
                Description = "Geometric series formula",
                Details = $"Sum = a/(1-r) = {firstTerm}/(1-{commonRatio}) = {sum}"
            };
        }

        /// <summary>
        /// Acceleration techniques for series evaluation
        /// </summary>
        public static class Acceleration
        {
            /// <summary>
            /// Aitken's Δ² method for series acceleration
            /// </summary>
            public static ConvergenceResult AitkenAcceleration(Series series, Rational tolerance = default, int maxTerms = 1000)
            {
                if (tolerance == default)
                {
                    tolerance = new Rational(1, 1000000);
                }

                var partialSums = series.PartialSums(Math.Min(maxTerms, 200));
                var accelerated = new List<Rational>();

                for (int n = 2; n < partialSums.Length; n++)
                {
                    var sn = partialSums[n - 2];
                    var sn1 = partialSums[n - 1];
                    var sn2 = partialSums[n];

                    var denominator = sn2 - new Rational(2) * sn1 + sn;
                    if (Rational.Abs(denominator) > tolerance)
                    {
                        var numeratorDiff = sn2 - sn1;
                        var acceleratedSum = sn2 - (numeratorDiff * numeratorDiff) / denominator;
                        accelerated.Add(acceleratedSum);

                        if (accelerated.Count >= 2)
                        {
                            var change = Rational.Abs(accelerated.Last() - accelerated[accelerated.Count - 2]);
                            if (change < tolerance)
                            {
                                return new ConvergenceResult
                                {
                                    Converges = true,
                                    Sum = accelerated.Last(),
                                    TestMethod = ConvergenceTest.AitkenAcceleration,
                                    Description = "Aitken acceleration",
                                    TermsComputed = n + 1,
                                    ErrorEstimate = change
                                };
                            }
                        }
                    }
                }

                return new ConvergenceResult
                {
                    Converges = false,
                    TestMethod = ConvergenceTest.AitkenAcceleration,
                    Description = "Aitken acceleration (no convergence)",
                    TermsComputed = partialSums.Length
                };
            }

            /// <summary>
            /// Shanks transformation (generalized Aitken)
            /// </summary>
            public static ConvergenceResult ShanksTransformation(Series series, int order = 2, Rational tolerance = default)
            {
                if (tolerance == default)
                {
                    tolerance = new Rational(1, 1000000);
                }

                // Simplified Shanks transformation of order 2 (equivalent to Aitken)
                return AitkenAcceleration(series, tolerance);
            }

            /// <summary>
            /// Euler transformation for alternating series
            /// </summary>
            public static ConvergenceResult EulerTransformation(Series series, Rational tolerance = default)
            {
                if (tolerance == default)
                {
                    tolerance = new Rational(1, 1000000);
                }

                // Simplified Euler transformation
                var partialSums = series.PartialSums(100);

                // Apply binomial transformation
                var transformedSums = new List<Rational>();

                for (int n = 1; n < partialSums.Length; n++)
                {
                    var transformed = Rational.Zero;
                    var powerOf2 = Rational.One;

                    for (int k = 0; k <= Math.Min(n, 20); k++)
                    {
                        var binomial = ComputeBinomial(n, k);
                        var term = binomial * partialSums[k] / powerOf2;
                        transformed += (k % 2 == 0 ? Rational.One : new Rational(-1)) * term;
                        powerOf2 *= new Rational(2);
                    }

                    transformedSums.Add(transformed);
                }

                if (transformedSums.Count >= 2)
                {
                    var finalSum = transformedSums.Last();
                    var error = Rational.Abs(transformedSums.Last() - transformedSums[transformedSums.Count - 2]);

                    return new ConvergenceResult
                    {
                        Converges = error < tolerance,
                        Sum = finalSum,
                        TestMethod = ConvergenceTest.EulerTransformation,
                        Description = "Euler transformation",
                        ErrorEstimate = error
                    };
                }

                return new ConvergenceResult
                {
                    Converges = false,
                    TestMethod = ConvergenceTest.EulerTransformation,
                    Description = "Euler transformation (insufficient data)"
                };
            }

            private static Rational ComputeBinomial(int n, int k)
            {
                if (k > n || k < 0)
                {
                    return Rational.Zero;
                }

                if (k == 0 || k == n)
                {
                    return Rational.One;
                }

                var result = Rational.One;
                for (int i = 0; i < k; i++)
                {
                    result *= new Rational(n - i) / new Rational(i + 1);
                }
                return result;
            }
        }
    }
}
