# Statistics

`AxiomSharp.Statistics` covers descriptive statistics, probability distributions, classical and
non-parametric hypothesis tests, Bayesian conjugate analysis and basic time-series methods. It
covers the usual statistics and probability topics (descriptive statistics, probability
distributions, estimation and tests, regression, time series). All inputs and outputs are
<xref:AxiomSharp.Core.NumberSystems.Rational> values.

> [!NOTE]
> Quantities that need an irrational number (square roots, $\pi$, $e^x$, Gamma and Beta functions) are computed
> with `RationalMath` and are accurate to `EvaluationContext.Digits` decimal digits (default 30); they are exact whenever
> the true value is rational. Pass an <xref:AxiomSharp.Core.Expressions.EvaluationContext> (`EvaluationContext.Empty.WithDigits(50)`)
> to the methods that take one. Every algorithm reports its calculation through `Steps`.

## Namespaces

```csharp
using AxiomSharp.Core.NumberSystems;   // Rational
using AxiomSharp.Statistics;           // everything in this module
```

| Type | Content |
|---|---|
| <xref:AxiomSharp.Statistics.DescriptiveStatistics> | location, spread, shape, covariance, ranks |
| <xref:AxiomSharp.Statistics.ProbabilityDistribution> and subclasses | PMF/PDF, CDF, mean, variance |
| <xref:AxiomSharp.Statistics.StatisticalTests> | t-tests, ANOVA, chi-squared, Kolmogorov-Smirnov, Mann-Whitney, Pearson and Spearman correlation tests |
| <xref:AxiomSharp.Statistics.AdvancedHypothesisTesting> | Wilcoxon, sign test, Kruskal-Wallis, chi-squared goodness of fit/independence, Shapiro-Wilk, Anderson-Darling |
| <xref:AxiomSharp.Statistics.BayesianInference> | conjugate priors, Bayes factors |
| <xref:AxiomSharp.Statistics.TimeSeriesAnalysis> | decomposition, ACF, AR/MA fits, differencing, Dickey-Fuller test |
| <xref:AxiomSharp.Statistics.Regression> | straight-line, polynomial and multiple least squares through the exact normal equations |
| <xref:AxiomSharp.Statistics.ConfidenceIntervals> | intervals for the mean, a proportion and the variance |
| <xref:AxiomSharp.Statistics.MarkovChain>, <xref:AxiomSharp.Statistics.ContinuousTimeMarkovChain>, <xref:AxiomSharp.Statistics.Queues> | Markov chains in discrete and continuous time, queues |
| <xref:AxiomSharp.Statistics.Anova>, <xref:AxiomSharp.Statistics.MaximumLikelihood>, <xref:AxiomSharp.Statistics.InformationMeasures> | ANOVA tables, estimators, entropy and Huffman codes |
| <xref:AxiomSharp.Statistics.SpecialFunctions> | $\Gamma$, $B$, erf, regularised incomplete Gamma and Beta functions |

## Descriptive statistics

For data $x_1,\dots,x_n$ with order statistics $x_{(1)} \le \dots \le x_{(n)}$:

**Location.**

$$
\bar{x} = \frac{1}{n}\sum_{i=1}^{n} x_i, \qquad
\bar{x}_w = \frac{\sum_i w_i x_i}{\sum_i w_i}, \qquad
\bar{x}_h = \frac{n}{\sum_i 1/x_i}, \qquad
\bar{x}_g = \sqrt[n]{x_1 x_2 \cdots x_n}
$$

The median is $x_{((n+1)/2)}$ for odd $n$ and $\tfrac{1}{2}\left(x_{(n/2)} + x_{(n/2+1)}\right)$ for even $n$; the
mode is every value of maximal frequency.

**Quantiles.** `Quantile(values, p)` interpolates linearly between order statistics. With the zero-based
position $h = p\,(n-1)$, $j = \lfloor h \rfloor$ and $g = h - j$:

$$
Q(p) = x_{(j)} + g\,\bigl(x_{(j+1)} - x_{(j)}\bigr)
$$

(order statistics counted from $0$ here). This is the common "type 7" definition; the nearest-rank
rule found in some textbooks gives different values for the same data. $Q_1 = Q(\tfrac14)$,
$Q_3 = Q(\tfrac34)$, $\mathrm{IQR} = Q_3 - Q_1$.

**Spread.** Sample and population variance, range, mean absolute deviation:

$$
s^2 = \frac{1}{n-1}\sum_{i=1}^{n}(x_i-\bar{x})^2, \qquad
\sigma^2 = \frac{1}{n}\sum_{i=1}^{n}(x_i-\bar{x})^2, \qquad
R = x_{(n)} - x_{(1)}, \qquad
\mathrm{MAD} = \frac{1}{n}\sum_i |x_i - \bar{x}|
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#LocationAndSpread)]

`Mean`, `Median`, `Variance`, `StandardDeviation`, `Quantile`, `FirstQuartile`, `ThirdQuartile`,
`InterquartileRange`, `Skewness`, `Kurtosis`, `Covariance` and `Correlation` also take data of any number type with roots
(`T : INumber<T>, IRootFunctions<T>`: `double`, `float`, `Half`, <xref:AxiomSharp.Core.NumberSystems.Real>) and
compute in that type. Integer data has no roots and binds to the exact `Rational` overloads.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#ApproximateDescriptive)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#QuantilesExact)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#MeansFamily)]

The standard deviation $s=\sqrt{s^2}$, the geometric mean, the skewness and the correlation involve roots; the results are
exact when the radicand is a rational power (for example a perfect square) and accurate to 30 digits otherwise. For radicands
below 1 the digits are counted relative to the size of the root, so data such as $10^{-40}$ keeps its spread.
`Correlation` uses $r=S_{xy}/\sqrt{S_{xx}S_{yy}}$ with $S_{xy}=\sum(x_i-\bar x)(y_i-\bar y)$, so a single root suffices and perfectly
linear data give exactly $\pm1$. With a constant variable $r$ is undefined: all overloads (also `CorrelationAsync`,
`SpearmanCorrelation` and the generic ones) throw `ArgumentException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#RootsInDescriptiveStatistics)]

**Shape** (moment coefficients with central moments $m_k = \frac{1}{n}\sum_i (x_i - \bar{x})^k$):

$$
g_1 = \frac{m_3}{m_2^{3/2}}, \qquad g_2 = \frac{m_4}{m_2^{2}} \;(-3 \text{ for the excess})
$$

Skewness and kurtosis are undefined for constant data ($m_2 = 0$); all overloads throw `ArgumentException`.

**Two variables.** Covariance, Pearson correlation and Spearman's rank correlation:

$$
s_{xy} = \frac{1}{n-1}\sum_{i}(x_i - \bar{x})(y_i - \bar{y}), \qquad
r = \frac{s_{xy}}{s_x s_y}, \qquad
\rho_S = r\bigl(\mathrm{rank}(x), \mathrm{rank}(y)\bigr)
$$

Ranks start at $1$; tied values receive the average of the ranks they occupy.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#CovarianceAndRanks)]

## Probability distributions

All distributions derive from <xref:AxiomSharp.Statistics.ProbabilityDistribution> (`Mean`, `Variance`,
`Probability`, `CumulativeProbability`); the discrete ones add `ProbabilityMass`, the continuous ones
`ProbabilityDensity`.

**Far tails.** Below about $10^{-5}$ the requested digits count relative to the size of the value, so
`NormalDistribution.Standard().SurvivalProbability(20)` (about $2.8\times10^{-89}$) keeps its digits instead of rounding to $0$.
This covers the densities, the tail probabilities and the Beta and regularised incomplete functions; values below
$10^{-2000}$ are returned as $0$.

| Distribution | Class | PMF / PDF | $E[X]$ | $\operatorname{Var}(X)$ | Status |
|---|---|---|---|---|---|
| Bernoulli | `BernoulliDistribution` | $p^x(1-p)^{1-x}$ | $p$ | $p(1-p)$ | exact |
| Binomial | `BinomialDistribution` | $\binom{n}{k}p^k(1-p)^{n-k}$ | $np$ | $np(1-p)$ | exact |
| Geometric | `GeometricDistribution` | $(1-p)^{k-1}p$ | $1/p$ | $(1-p)/p^2$ | exact |
| Poisson | `PoissonDistribution` | $\frac{\lambda^k}{k!}e^{-\lambda}$ | $\lambda$ | $\lambda$ | accurate |
| Uniform | `UniformDistribution` | $\frac{1}{b-a}$ | $\frac{a+b}{2}$ | $\frac{(b-a)^2}{12}$ | exact |
| Exponential | `ExponentialDistribution` | $\lambda e^{-\lambda x}$ | $1/\lambda$ | $1/\lambda^2$ | accurate |
| Normal | `NormalDistribution` | $\frac{1}{\sigma\sqrt{2\pi}}e^{-(x-\mu)^2/(2\sigma^2)}$ | $\mu$ | $\sigma^2$ | accurate |
| Chi-squared | `ChiSquaredDistribution` | $\frac{x^{k/2-1}e^{-x/2}}{2^{k/2}\Gamma(k/2)}$ | $k$ | $2k$ | accurate |
| Student t | `StudentTDistribution` | $\frac{\Gamma(\frac{\nu+1}{2})}{\sqrt{\nu\pi}\,\Gamma(\frac{\nu}{2})}\bigl(1+\frac{x^2}{\nu}\bigr)^{-\frac{\nu+1}{2}}$ | $0$ ($\nu\gt1$) | $\frac{\nu}{\nu-2}$ ($\nu\gt2$) | accurate |
| F | `FDistribution` | $\frac{1}{B(\frac{d_1}{2},\frac{d_2}{2})}\bigl(\frac{d_1}{d_2}\bigr)^{d_1/2}\frac{x^{d_1/2-1}}{(1+\frac{d_1}{d_2}x)^{(d_1+d_2)/2}}$ | $\frac{d_2}{d_2-2}$ | $\frac{2d_2^2(d_1+d_2-2)}{d_1(d_2-2)^2(d_2-4)}$ | accurate |
| Hypergeometric | `HypergeometricDistribution` | $\binom{K}{k}\binom{N-K}{n-k}\big/\binom{N}{n}$ | $\frac{nK}{N}$ | $n\frac{K}{N}\bigl(1-\frac{K}{N}\bigr)\frac{N-n}{N-1}$ | exact |
| Gamma | `GammaDistribution` | $\frac{\beta^\alpha}{\Gamma(\alpha)}x^{\alpha-1}e^{-\beta x}$ | $\alpha/\beta$ | $\alpha/\beta^2$ | accurate |
| Beta | `BetaDistribution` | $\frac{x^{a-1}(1-x)^{b-1}}{B(a,b)}$ | $\frac{a}{a+b}$ | $\frac{ab}{(a+b)^2(a+b+1)}$ | accurate |

The distribution functions are $F(x) = P(X \le x) = \sum_{k \le x}p_k$ (discrete) and
$F(x) = \int_{-\infty}^{x} f(t)\,dt$ (continuous). Moments that do not exist (the mean of $t_1$, the variance of $t_\nu$ for
$\nu \le 2$, the mean of $F$ for $d_2 \le 2$ and its variance for $d_2 \le 4$) throw `InvalidOperationException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#ExactDiscreteDistributions)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#UniformDistribution)]

Continuous distribution functions are evaluated with the regularised incomplete Gamma function $P(a,x)$ and Beta function $I_x(a,b)$
(power series, continued fractions, `SpecialFunctions`):

$$
F_{\chi^2_k}(x) = P\left(\tfrac k2,\tfrac x2\right), \qquad
F_{t_\nu}(t) = 1-\tfrac12 I_{\nu/(\nu+t^2)}\left(\tfrac\nu2,\tfrac12\right)\ (t \gt 0), \qquad
F_{F_{d_1,d_2}}(x) = I_{\frac{d_1x}{d_1x+d_2}}\left(\tfrac{d_1}2,\tfrac{d_2}2\right), \qquad
\Phi(z) = \tfrac12 + \tfrac12\operatorname{erf}\tfrac{z}{\sqrt2}
$$

Besides `CumulativeProbability` every distribution offers `SurvivalProbability` $=1-F$ (computed without cancellation, used for p-values) and
`Quantile(p)` $=F^{-1}(p)$: a safeguarded Newton iteration $x\leftarrow x-\frac{F(x)-p}{f(x)}$ inside a shrinking bisection bracket for
continuous distributions, the smallest integer $k$ with $F(k)\ge p$ for discrete ones. A continuous quantile has `Digits`
decimal places and, below about $10^{-5}$, as many digits relative to its size: `new BetaDistribution(2, 1).Quantile(p)`
with $p=10^{-80}$ is $10^{-40}$, not $0$. Quantiles below $10^{-2000}$ are $0$. `StandardDeviation` is $\sqrt{\operatorname{Var}(X)}$.
For $d_1 = 1$ ($F$), $k=1$ ($\chi^2$) or shapes below $1$ the density is unbounded at $0$ and `ProbabilityDensity(0)` throws `ArithmeticException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#ContinuousDistributions)]

### More distributions

| Type | Support | Exact | Without a number |
|---|---|---|---|
| <xref:AxiomSharp.Statistics.NegativeBinomialDistribution> $(r,p)$: trials up to the $r$-th success | $k \ge r$ | everything | |
| <xref:AxiomSharp.Statistics.DiscreteUniformDistribution> $(a,b)$ | $a,\dots,b$ | everything | |
| <xref:AxiomSharp.Statistics.MultinomialDistribution> $(n,p_1,\dots,p_m)$ | counts with sum $n$ | mass, mean, covariance, binomial marginals | |
| <xref:AxiomSharp.Statistics.TriangularDistribution> $(a,b,c)$ | $[a,b]$ | density, distribution function, moments | |
| <xref:AxiomSharp.Statistics.WeibullDistribution> (shape, scale) | $x \ge 0$ | digits | |
| <xref:AxiomSharp.Statistics.ParetoDistribution> $(x_m,\alpha)$ | $x \ge x_m$ | probabilities for integral $\alpha$, moments | mean for $\alpha \le 1$, variance for $\alpha \le 2$ |
| <xref:AxiomSharp.Statistics.LogNormalDistribution> $(\mu,\sigma)$ | $x \gt 0$ | digits | |
| <xref:AxiomSharp.Statistics.CauchyDistribution> $(x_0,\gamma)$ | all reals | digits | mean and variance never exist |
| <xref:AxiomSharp.Statistics.LaplaceDistribution> $(\mu,b)$ | all reals | moments | |
| <xref:AxiomSharp.Statistics.LogisticDistribution> $(\mu,s)$ | all reals | mean | |

A moment that does not exist throws `InvalidOperationException`. Quantiles use the closed forms
($\lambda(-\ln(1-p))^{1/k}$, $x_m(1-p)^{-1/\alpha}$, $x_0+\gamma\tan(\pi(p-\tfrac12))$, $\mu+s\ln\frac{p}{1-p}$, ...).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsModelsExamples.cs#MoreDistributions)]

### Moments and generating functions

Every distribution of one variable has `RawMoment(k)` $=E[X^k]$, `CentralMoment(k)`, `Skewness` and `ExcessKurtosis`
as exact expressions; `MomentGeneratingFunction(t)` $=E[e^{tX}]$ and, for discrete distributions,
`ProbabilityGeneratingFunction(s)` $=E[s^X]$ return a `GeneratingFunction` with `Value` and `Domain`, the condition
under which the expectation is finite and the formula applies. A removable singularity is excluded from the domain
(uniform and triangular at $t=0$, where the value is $1$).

- A moment that does not exist throws `InvalidOperationException`: Cauchy (all), Student $t$ for $k\ge\nu$, $F$ for $2k\ge d_2$, Pareto for $k\ge\alpha$.
- No moment generating function near $0$: Cauchy, Student $t$, $F$, Pareto, log-normal (`InvalidOperationException`).
- No closed form implemented: beta and Weibull (`NotSupportedException`).
- Weibull moments are $\lambda^k\,\Gamma(1+k/\text{shape})$; Gamma values at integers and half-integers are resolved, others stay as
  `gamma(...)`, which evaluates once the special functions of the AdvancedFunctions module are registered.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsModelsExamples.cs#DistributionMoments)]

## Markov chains

<xref:AxiomSharp.Statistics.MarkovChain> takes a rational transition matrix $P$ (square, non-negative, rows summing to $1$).
All results are exact.

| Member | Content |
|---|---|
| `TransitionProbabilities(n)`, `DistributionAfter(initial, n)` | $P^n$ and $\pi_0P^n$ |
| `Classes`, `ClassOf`, `IsIrreducible`, `RecurrentStates`, `TransientStates` | communicating classes; closed classes are recurrent; period (`null` without any cycle) |
| `StationaryDistributions` | one $\pi=\pi P$ per recurrent class; all others are their convex combinations |
| `AbsorptionProbabilities()`, `ExpectedAbsorptionTimes()` | $(I-Q)B=R$ and $(I-Q)t=1$ on the transient states |
| `HittingProbabilities(targets)` | minimal non-negative solution of $h_i=\sum_jP_{ij}h_j$, $h=1$ on the targets |
| `ExpectedHittingTimes(targets)` | `null` where the targets are missed with positive probability |
| `MeanReturnTime(i)` | $1/\pi_i$; `null` for a transient state |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsModelsExamples.cs#MarkovChains)]

## Continuous-time chains and queues

<xref:AxiomSharp.Statistics.ContinuousTimeMarkovChain> takes a rational generator $Q$ (jump rates off the diagonal, rows
summing to $0$) and gives one stationary distribution $\pi Q=0$ per recurrent class, expected hitting times and the
embedded jump chain; `BirthDeath(births, deaths)` builds a finite birth-death chain.
<xref:AxiomSharp.Statistics.Queues> gives the steady state of `MM1`, `MMc` and `MM1K` (capacity $K$ includes the customer in
service): utilization, $P_0$, waiting probability (Erlang C for `MMc`), blocking probability, effective arrival rate,
$L$, $L_q$, $W$, $W_q$. An unlimited queue with $\lambda\ge c\mu$ has no steady state and throws
`InvalidOperationException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsModelsExamples.cs#Queues)]

## Regression inference and ANOVA tables

A <xref:AxiomSharp.Statistics.RegressionResult> also carries `CoefficientCovariance` $=s^2(X^\top X)^{-1}$ and the overall
`FStatistic` with `FPValue` (`null` without slopes, without residual degrees of freedom or for an exact fit). Linearly
dependent predictors throw `ArgumentException`. <xref:AxiomSharp.Statistics.Anova> returns tables of source, sum of squares,
degrees of freedom, mean square, $F$ and p-value: `OneWay(groups)`, `TwoWay(table)` with one observation per cell and
`TwoWay(cells)` for a balanced design with interaction. Unbalanced two-way designs are not supported.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsModelsExamples.cs#AnovaTables)]

## Order statistics

For the $k$-th smallest of $n$ independent values: <xref:AxiomSharp.Statistics.UniformOrderStatistic> (density, distribution
function and moments exact), <xref:AxiomSharp.Statistics.ExponentialOrderStatistic> (moments exact by Rényi's representation,
density and distribution function to `context.Digits` digits) and, for finitely many rational values,
`FiniteDistribution.OrderStatistic(k, n)`, which is exact and again a <xref:AxiomSharp.Statistics.FiniteDistribution>.
Samples of more than $1000$ values are not supported.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsModelsExamples.cs#OrderStatistics)]

## Information measures

<xref:AxiomSharp.Statistics.InformationMeasures> returns exact expressions for `Entropy`, `JointEntropy`,
`ConditionalEntropy` $H(Y\mid X)$ ($X$ in the rows), `MutualInformation` and `KullbackLeibler`, to the base $2$ or any other
positive constant $b\ne1$. A zero probability contributes $0$; the divergence reports `IsInfinite` when $q_i=0<p_i$.
Logarithms are collected per prime factor up to $10^5$; a larger cofactor keeps one logarithm of its own.
`HuffmanCode` gives a binary prefix code of minimal expected length.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsModelsExamples.cs#Information)]

## Maximum likelihood

<xref:AxiomSharp.Statistics.MaximumLikelihood> gives the closed-form estimators: Bernoulli, binomial (known $n$), Poisson,
geometric, negative binomial (known $r$), multinomial, discrete and continuous uniform, normal (variance with $1/n$),
exponential, gamma rate (known shape), Weibull scale (known integer shape), Pareto, log-normal and Laplace. Data without an
estimate (outside the support, or all equal where the likelihood is unbounded) throw `ArgumentException`. Cauchy, logistic
and triangular distributions, and the shapes of the gamma, beta and Weibull distributions, have no closed form.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsModelsExamples.cs#MaximumLikelihood)]

## Hypothesis tests

A test decides between $H_0$ and $H_1$ with a statistic $T$ and a significance level $\alpha$ (default
$0.05$); $H_0$ is rejected if the p-value is below $\alpha$. Textbook statistics:

$$
t = \frac{\bar{x} - \mu_0}{s/\sqrt{n}} \;(\mathrm{df}=n-1), \qquad
t = \frac{\bar{x}_1 - \bar{x}_2}{s_p\sqrt{\frac{1}{n_1}+\frac{1}{n_2}}},\;
s_p^2 = \frac{(n_1-1)s_1^2 + (n_2-1)s_2^2}{n_1+n_2-2}
$$

$$
t_{\text{Welch}} = \frac{\bar{x}_1 - \bar{x}_2}{\sqrt{s_1^2/n_1 + s_2^2/n_2}}, \qquad
F = \frac{SS_B/(k-1)}{SS_W/(N-k)}, \qquad
\chi^2 = \sum_{i,j}\frac{(O_{ij}-E_{ij})^2}{E_{ij}},\; E_{ij} = \frac{R_i C_j}{N}
$$

The Kolmogorov-Smirnov statistic is $D_n=\sup_x|F_n(x)-F(x)|$ with asymptotic critical value
$c_\alpha/\sqrt{n}$, $c_\alpha=\sqrt{-\tfrac12\ln(\alpha/2)}$ ($c_{0.05}=1.358$, often rounded to $1.36$), and asymptotic p-value
$p=2\sum_{k\ge1}(-1)^{k-1}e^{-2k^2nD_n^2}$. The Mann-Whitney statistic is
$U = \min(U_1, U_2)$, $U_i = R_i - \frac{n_i(n_i+1)}{2}$, with $E[U] = \frac{n_1 n_2}{2}$ and
$\operatorname{Var}(U) = \frac{n_1 n_2 (n_1+n_2+1)}{12}$.

Wilcoxon signed-rank: $W^{+} = \sum_{d_i \gt 0} \operatorname{rank}(|d_i|)$; Kruskal-Wallis:
$H = \frac{12}{N(N+1)}\sum_j \frac{R_j^2}{n_j} - 3(N+1)$. With ties (mid-ranks) $H$ is divided by
$C = 1 - \frac{\sum (t^3-t)}{N^3-N}$, where the sum runs over the groups of $t$ equal observations; $C=1$ without ties.
The sign test counts the $k$ positive differences $d_i = x_i - m_0 \ne 0$; under $H_0$ the count is $B(n,\tfrac12)$ and the
two-sided p-value $p=\min\bigl(1,\,2\min(P(K\le k),P(K\ge k))\bigr)$ is an exact rational.

**Decision.** The p-value is the tail probability of the exact reference distribution (Student t with $n-1$ degrees of freedom, standard normal,
$\chi^2$, F), the critical value its quantile; $H_0$ is rejected if $p \lt \alpha$. For two-sided $t$ and $z$ tests
$p=2\,P(T \gt |t|)$ and the critical value is the $1-\alpha/2$ quantile; one-sided tests take `Alternative.Greater` or `Alternative.Less`.
`TestResult` carries `TestStatistic`, `PValue`, `RejectNull`, `CriticalValue` and `DegreesOfFreedom`; `IsStatisticExact` and `IsPValueExact` are `true` only where the number is exact (a permutation p-value, a rational statistic), otherwise it may be rounded. Welch's test uses the exact (fractional)
Welch-Satterthwaite degrees of freedom. The Wilcoxon and Mann-Whitney tests of `AdvancedHypothesisTesting` give exact permutation
p-values for at most 20 observations without ties and a tie-corrected normal approximation otherwise.

| Test | Method |
|---|---|
| one-sample, paired, two-sample (pooled, Welch) $t$ | `OneSampleTTest`, `PairedTTest`, `TwoSampleTTest` |
| $z$ with known $\sigma$, one and two proportions | `ZTest`, `ProportionTest`, `TwoProportionTest` |
| equality of two variances | `FTest` |
| ANOVA, $\chi^2$ independence and goodness of fit | `OneWayANOVA`, `ChiSquaredTest`, `ChiSquareIndependenceTest`, `ChiSquareGoodnessOfFit` |
| Kolmogorov-Smirnov, Anderson-Darling normality | `KolmogorovSmirnovTest`, `AndersonDarlingNormalityTest` |
| Mann-Whitney, Wilcoxon, sign test, Kruskal-Wallis | `MannWhitneyUTest`, `WilcoxonSignedRankTest`, `SignTest`, `KruskalWallisTest` |
| Shapiro-Wilk normality | `ShapiroWilkTest`, `ShapiroWilkCoefficients`, `ShapiroWilkExactCoefficients`, `ShapiroWilkMonteCarloPValue` |
| independence in $r \times c$ tables, rank tests with ties (exact) | `ExactTests.Fisher`, `ExactTests.MannWhitney`, `ExactTests.WilcoxonSignedRank`, `ExactTests.KruskalWallis`, `ExactTests.Friedman`, `ExactTests.Permutation`, `ExactTests.Binomial`, `ExactTests.McNemar`, `ExactTests.KolmogorovSmirnov` |
| correlation $\rho = 0$ (Pearson, Spearman, Kendall) | `ExactTests.Kendall`, `PearsonCorrelationTest`, `SpearmanCorrelationTest`, `SpearmanExactTest`, `SpearmanEdgeworthTest` |

**Exact tests for small samples.** `ExactTests` computes conditional (permutation) p-values as exact fractions.

- `Fisher(table)` is Fisher's exact test for an $r \times c$ table: with fixed margins a table has the probability
  $\prod_i r_i!\,\prod_j c_j! \big/ (N!\,\prod_{ij} n_{ij}!)$; the two-sided p-value sums all tables not more probable than the
  observed one. One-sided alternatives need a $2\times2$ table. Limits: 1000 observations, two million tables.
- `MannWhitney(x, y)` and `WilcoxonSignedRank(x, m0)` use the mid-ranks of the data, so ties are exact too (at most 80
  observations). Two-sided means $P(|S - E[S]| \ge |s - E[S]|)$.
- `ConfidenceIntervals.ProportionClopperPearson(k, n)` inverts the two binomial tails; its coverage is at least the
  confidence level for every $p$. The limits have `digits` correct digits and are rounded outwards ($n \le 2000$).
- `KruskalWallis(groups)` and `Friedman(blocks)` give $p = P(H \ge h)$ and $P(Q \ge q)$ exactly, ties included: the rank sums
  are counted by dynamic programming over all assignments of the pooled mid-ranks to the groups, respectively over all
  orderings within each block. Limits: 80 observations (Kruskal-Wallis), seven treatments (Friedman) and a million
  intermediate states, otherwise an `ArgumentException`.
- `Permutation(x, y)` is the permutation test for the difference of means of rational data: all $\binom{n_1+n_2}{n_1}$
  splits are counted through their sums (80 observations, two million different partial sums).
- `Binomial(k, n, p0)` is the exact binomial test with a rational $p_0$; two-sided sums the outcomes not more probable
  than $k$ (for $p_0 = \frac12$ twice the smaller tail, capped at $1$: the sign test, `AdvancedHypothesisTesting.SignTest`). `McNemar(b, c)` applies it to
  the discordant pairs with $p_0 = \frac12$ ($n \le 10000$).
- `KolmogorovSmirnovTail(n, d)` is the exact $P(D_n \ge d)$ (or $P(D_n^+ \ge d)$) of a continuous null distribution for a
  rational $d$ ($n \le 200$); `KolmogorovSmirnov(x, F)` computes $D_n$ from a rational distribution function $F$, and
  `KolmogorovSmirnov(x, y)` is the two-sample test by counting lattice paths (2000 observations, tied data conditionally).
  For a transcendental $F$ (normal, exponential) there is no exact statistic; use `StatisticalTests.KolmogorovSmirnovTest`.
- `Kendall(x, y)` is the exact test of Kendall's rank correlation with the statistic $S$ (concordant minus discordant
  pairs): without ties $\tau = 2S/(n(n-1))$ and $n \le 200$; ties in both variables are exact too if, for one of the variables, the product of (tie group size $+1$) over its distinct values
  is at most $65536$ and a work limit of $10^7$ steps is kept: few distinct values in one variable work up to $200$ pairs,
  two almost tie-free variables only up to about $n = 15$.
  Spearman's $\rho$ has `SpearmanExactTest` [below](#correlation-tests).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#ExactSmallSampleTests)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#ExactGroupTests)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#ExactCountTests)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#ExactKolmogorovSmirnov)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#ExactKendall)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#OneWayAnova)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#ChiSquaredIndependence)]

**Worked example with steps.** The one-sample $t$-test for $H_0:\mu=10$ with data $10,12,14,11,13$ gives
$\bar x=12$, $s^2=\tfrac52$, $t=\frac{12-10}{\sqrt{(5/2)/5}}=2\sqrt2\approx2.828$ with $4$ degrees of freedom; the critical value is
$t_{0.975;4}=2.776$, so $H_0$ is rejected ($p\approx0.047$). `Steps.Capture` records hypotheses, statistic, critical value, p-value and decision:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#TTestWithSteps)]

> [!NOTE]
> The Anderson-Darling p-value uses a standard piecewise approximation of the null distribution (about three correct digits); the
> Kolmogorov-Smirnov p-value is asymptotic (conservative for small $n$) and assumes a fully specified distribution.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsTestsExamples.cs#SignTest)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsTestsExamples.cs#KruskalWallisTies)]

### Correlation tests

For pairs $(x_i, y_i)$ with $S_{xy}=\sum_i (x_i-\bar x)(y_i-\bar y)$, $S_{xx}$, $S_{yy}$ and $r=\frac{S_{xy}}{\sqrt{S_{xx}S_{yy}}}$, the hypothesis
$H_0:\ \rho=0$ of a bivariate normal population is tested with

$$
t = r\sqrt{\frac{n-2}{1-r^2}}, \qquad t^2 = \frac{(n-2)\,S_{xy}^2}{S_{xx}S_{yy}-S_{xy}^2}, \qquad \mathrm{df} = n-2 .
$$

Since $r^2$ is rational, $t^2$ is exact and only one square root is taken. Spearman's test applies the same statistic to the (mid-)ranks;
without ties $\rho_S = 1-\frac{6\sum d_i^2}{n(n^2-1)}$ with the rank differences $d_i$, and the $t$ distribution is a large-sample
approximation there. $\lvert r\rvert = 1$ (infinite $t$) and constant data are rejected with an `ArgumentException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsTestsExamples.cs#CorrelationTests)]

*Exact Spearman test.* For small samples `SpearmanExactTest` ($3 \le n \le 16$, ties allowed) uses the permutation distribution
instead of the $t$ approximation. Under independence each of the $n!$ assignments $\pi$ of the $y$-ranks $b_j$ to the $x$-ranks
$a_i$ is equally likely. The rank sums and $S_{aa}$, $S_{bb}$ do not depend on $\pi$, so $\rho_S$ is an increasing function of

$$
T_\pi = \sum_{i=1}^{n} a_i\, b_{\pi(i)}, \qquad E\,T = n\,\bar a\,\bar b .
$$

The number of permutations with each value of $T$ is counted by dynamic programming over the set of $y$-ranks already used
($2^n$ states). Writing $a_i = a_{\min} + g_a\alpha_i$ and $b_j = b_{\min} + g_b\beta_j$ with the gcds $g_a$, $g_b$ of the
score differences reduces $T$ to the small integer $\sum\alpha_i\beta_{\pi(i)}$. Every state (a set of $k$ used ranks)
holds one count array that covers only the partial sums attainable with that set. The subsets are processed by size, so
only two layers are kept in memory: $n = 16$ (about $2 \cdot 10^{13}$ permutations) takes a fraction of a second. The p-value is the exact fraction $p = \#\{\pi : T_\pi \text{ at least as extreme as } t\}/n!$ with
"extreme" meaning $T_\pi \ge t$ ($H_1:\rho \gt 0$), $T_\pi \le t$ ($H_1:\rho \lt 0$) or $|T_\pi - E\,T| \ge |t - E\,T|$ (two-sided).
`CriticalValue` is the least extreme attainable $\rho_S$ (two-sided: $|\rho_S|$) that still gives $p \lt \alpha$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#SpearmanExact)]

*Edgeworth expansion for larger samples.* `SpearmanEdgeworthTest` (any $n \ge 4$, ties allowed) approximates the same
permutation distribution from its exact first four moments. With the centred mid-ranks $c_i = a_i - \bar a$,
$d_j = b_j - \bar b$ and the power sums $C_r = \sum_i c_i^r$, $D_r = \sum_j d_j^r$, the statistic
$S = \sum_i c_i d_{\pi(i)} = \rho_S\sqrt{C_2 D_2}$ satisfies

$$
E S = 0, \qquad E S^2 = \frac{C_2 D_2}{n-1}, \qquad E S^3 = \frac{n\, C_3 D_3}{(n-1)(n-2)},
$$

$$
E S^4 = \frac{n(n+1)\, C_4 D_4 - 3(n-1)\left(C_4 D_2^2 + C_2^2 D_4\right) + \frac{3(n^2 - 3n + 3)}{n}\, C_2^2 D_2^2}{(n-1)(n-2)(n-3)} .
$$

These moments follow from averaging products $d_{\pi(i_1)} \cdots d_{\pi(i_k)}$ over all permutations, and they were
checked against complete enumeration for $5 \le n \le 9$. With $\sigma^2 = E S^2$, the skewness
$\gamma_1 = E S^3/\sigma^3$ (zero without ties) and the excess $\gamma_2 = E S^4/\sigma^4 - 3$, the distribution function
of $z = S/\sigma$ is

$$
F(z) \approx \Phi(z) - \varphi(z)\left[\frac{\gamma_1}{6}(z^2 - 1) + \frac{\gamma_2}{24}(z^3 - 3z) + \frac{\gamma_1^2}{72}(z^5 - 10z^3 + 15z)\right] .
$$

Tail probabilities use a continuity correction of half the lattice step $h$ of $S$ ($h = 1$ without ties):
$P(S \ge s) \approx 1 - F\bigl((s - h/2)/\sigma\bigr)$ and $P(S \le s) \approx F\bigl((s + h/2)/\sigma\bigr)$. The two-sided
p-value is $P(S \ge |s|) + P(S \le -|s|)$. At $n = 14$ to $16$ the error is about $10^{-3}$, much smaller than that of the $t$
approximation, and it decreases like $n^{-2}$. The critical value is found by bisection.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#SpearmanEdgeworth)]

### Shapiro-Wilk test of normality

For the ordered sample $x_{(1)} \le \dots \le x_{(n)}$ the statistic is

$$
W = \frac{\left(\sum_{i=1}^{n} a_i\, x_{(i)}\right)^2}{\sum_{i=1}^{n} (x_i - \bar x)^2}, \qquad 0 \lt W \le 1,
$$

the squared correlation between the data and weights $a_i$ derived from the expected order statistics of a standard normal sample.
Values near $1$ support normality, small values reject it. The weights are antisymmetric ($a_{n+1-i}=-a_i$) with $\sum a_i^2 = 1$.

*Coefficients.* With the approximate normal scores $m_i = \Phi^{-1}\!\left(\frac{i-3/8}{n+1/4}\right)$, $M=\sum_i m_i^2$ and
$u = 1/\sqrt n$, the two outer weights are corrected by polynomials in $u$,

$$
a_n = \frac{m_n}{\sqrt M} + 0.221157u - 0.147981u^2 - 2.071190u^3 + 4.434685u^4 - 2.706056u^5,
$$

$$
a_{n-1} = \frac{m_{n-1}}{\sqrt M} + 0.042981u - 0.293762u^2 - 1.752461u^3 + 5.682633u^4 - 3.582633u^5 \quad (n \gt 5),
$$

and the inner ones are $a_i = m_i/\sqrt{\varepsilon}$ with
$\varepsilon = \frac{M - 2m_n^2 - 2m_{n-1}^2}{1 - 2a_n^2 - 2a_{n-1}^2}$ (for $n = 4, 5$ only $a_n$ is corrected:
$\varepsilon = \frac{M - 2m_n^2}{1 - 2a_n^2}$), which restores $\sum a_i^2 = 1$. For $n = 3$ the weights are exactly
$a_3 = -a_1 = \sqrt{1/2}$, $a_2 = 0$, so $W = \frac{(x_{(3)}-x_{(1)})^2}{2\sum (x_i-\bar x)^2}$ is rational.

*Original weights.* `ShapiroWilkExactCoefficients(n)` ($3 \le n \le 50$) computes the weights of the original definition,

$$
a = \frac{V^{-1} m}{\lVert V^{-1} m \rVert},
$$

from the expected values $m_i = E X_{(i)}$ and the covariance matrix $V_{ij} = \operatorname{Cov}(X_{(i)}, X_{(j)})$ of the order
statistics of $n$ standard normal variables. Both come from the densities of one and of two order statistics:

$$
m_i = \frac{n!}{(i-1)!\,(n-i)!}\int_{-\infty}^{\infty} x\,\Phi(x)^{i-1}\bigl(1 - \Phi(x)\bigr)^{n-i}\varphi(x)\,dx ,
$$

$$
E X_{(i)} X_{(j)} = \frac{n!}{(i-1)!\,(j-i-1)!\,(n-j)!}\iint_{x \lt y} x\,y\,\Phi(x)^{i-1}\bigl(\Phi(y) - \Phi(x)\bigr)^{j-i-1}\bigl(1 - \Phi(y)\bigr)^{n-j}\varphi(x)\,\varphi(y)\,dx\,dy
\quad (i \lt j) .
$$

The integrals are evaluated in double precision with composite 8-point Gauss–Legendre rules on panels of width $1/4$ over
$[-9, 9]$. The triangle $x \lt y$ becomes a strip through $y = x + s$, $s \gt 0$, and $\Phi(y) - \Phi(x)$ is formed from upper
tails when $x \ge 0$, so it does not cancel. The system $Vz = m$ is solved by Cholesky decomposition. The weights are accurate to
about $10^{-11}$: the rows of $V$ sum to $1$, as they must because $\sum_j X_{(j)} = \sum_j X_j$. The approximate weights above
agree with them to about three decimals. `ShapiroWilkTest(data, exactCoefficients: true)` uses these weights. The p-value then
still comes from the normalising transformation below.

*p-value.* For $n = 3$ the null distribution is known exactly: $p = \frac{6}{\pi}\left(\arcsin\sqrt W - \frac{\pi}{3}\right)$
on $\tfrac34 \le W \le 1$. For $n \ge 4$ a transformation $y$ of $1 - W$ is approximately normal $N(\mu,\sigma^2)$:

| Range | Transformed statistic $y$ | $\mu$ | $\ln\sigma$ |
|---|---|---|---|
| $4 \le n \le 11$ | $-\ln\bigl(\gamma - \ln(1-W)\bigr)$, $\gamma = -2.273 + 0.459n$ | $0.5440 - 0.39978n + 0.025054n^2 - 0.0006714n^3$ | $1.3822 - 0.77857n + 0.062767n^2 - 0.0020322n^3$ |
| $12 \le n \le 5000$ | $\ln(1-W)$ | $-1.5861 - 0.31082\ell - 0.083751\ell^2 + 0.0038915\ell^3$ | $-0.4803 - 0.082676\ell + 0.0030302\ell^2$ |

with $\ell = \ln n$, and $p = 1 - \Phi\left(\frac{y-\mu}{\sigma}\right)$ (a small $W$ gives a large $y$ and a small $p$). The critical
value $W_\alpha$ solves $p(W_\alpha) = \alpha$, i.e. $y = \mu + \sigma z_{1-\alpha}$ mapped back to $W$. The approximation is
accurate to about three decimals of $p$; the arithmetic is carried out with `min(Digits, 20)` digits.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsTestsExamples.cs#ShapiroWilk)]

*Simulated null distribution.* For $n \ge 4$ the null distribution of $W$ has no closed form: it is an integral over the
$(n-2)$-dimensional sphere of standardised samples. Because $W$ is unchanged by $x \mapsto \alpha + \beta x$ ($\beta \ne 0$),
it is the distribution of $W^\ast$ for $n$ independent standard normal variables, whatever the mean and variance of the
population. `ShapiroWilkMonteCarloPValue(w, n, samples)` draws $N$ such samples (Box–Muller transform of a seeded
xoshiro256** generator, so the result is reproducible), computes $W^\ast$ with the same weights as the test, and returns

$$
\hat p = \frac{\#\{W^\ast \le w\}}{N}, \qquad \operatorname{se}(\hat p) = \sqrt{\frac{\hat p(1 - \hat p)}{N}},
$$

together with the empirical $\alpha$-quantile as critical value. The count is binomial, so $\hat p$ is unbiased. $N = 10^6$
gives a standard error of about $2 \cdot 10^{-4}$ at $p = 0.05$, which is better than the normalising transformation for small
$n$. For $n = 3$ the simulation reproduces the exact distribution above. `ShapiroWilkTest(data, monteCarloSamples: N)` uses
the simulation for its p-value and critical value, also together with `exactCoefficients: true`. The simulation is
floating-point by nature (`double`) and costs $N\,n\log n$ operations.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsTestsExamples.cs#ShapiroWilkMonteCarlo)]

## Confidence intervals

`ConfidenceIntervals` provides $\bar x\pm t_{1-\alpha/2;n-1}\,s/\sqrt n$ (`Mean`), $\bar x\pm z_{1-\alpha/2}\,\sigma/\sqrt n$ (`MeanKnownSigma`),
the Wilson score and Wald intervals for a proportion (`ProportionWilson`, `ProportionWald`) and
$\bigl[\frac{(n-1)s^2}{\chi^2_{1-\alpha/2}},\frac{(n-1)s^2}{\chi^2_{\alpha/2}}\bigr]$ for the variance (`Variance`); the default level is $0.95$.

## Regression

`Regression.Simple`, `Regression.Polynomial` and `Regression.Multiple` fit $y=\beta_0+\beta_1x_1+\dots+\beta_px_p$ by least squares. With the design
matrix $X$ (a column of ones followed by the predictors) the coefficients solve the normal equations

$$
X^{\top}X\,\beta = X^{\top}y, \qquad \beta=(X^{\top}X)^{-1}X^{\top}y
$$

which is solved *exactly* by Gauss-Jordan elimination, so coefficients, residuals, $SS_E=\sum e_i^2$, $SS_T=\sum(y_i-\bar y)^2$ and
$R^2=1-SS_E/SS_T$ are exact rationals. For a straight line $b=S_{xy}/S_{xx}$ and $a=\bar y-b\bar x$. The standard errors
$\sqrt{s^2[(X^{\top}X)^{-1}]_{jj}}$ with $s^2=SS_E/(n-m)$, the $t$ statistics and two-sided p-values of $H_0:\beta_j=0$ are provided
for $n\gt m$ (square roots to 30 digits). If the model fits the data exactly ($SS_E=0$), all standard errors are 0 and $t$, $F$ and their
p-values are undefined: `TStatistics` and `PValues` are empty and `FStatistic` is `null`. Linearly dependent predictors raise `ArgumentException`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#LinearRegressionWithSteps)]

## Bayesian inference

For a prior $\pi(\theta)$ and likelihood $L(\theta \mid D)$, Bayes' theorem gives the posterior

$$
\pi(\theta \mid D) = \frac{L(\theta \mid D)\,\pi(\theta)}{\int L(\vartheta \mid D)\,\pi(\vartheta)\,d\vartheta}
\;\propto\; L(\theta \mid D)\,\pi(\theta)
$$

<xref:AxiomSharp.Statistics.BayesianInference> implements three conjugate pairs; all posterior parameters,
means and variances are exact:

| Prior | Likelihood | Posterior | Posterior mean |
|---|---|---|---|
| $\mathrm{Beta}(\alpha,\beta)$ | $k$ successes in $n$ Bernoulli trials | $\mathrm{Beta}(\alpha+k,\ \beta+n-k)$ | $\frac{\alpha+k}{\alpha+\beta+n}$ |
| $\mathrm{Gamma}(\alpha,\beta)$ | Poisson, $x_1,\dots,x_n$ | $\mathrm{Gamma}(\alpha+\sum x_i,\ \beta+n)$ | $\frac{\alpha+\sum x_i}{\beta+n}$ |
| $N(\mu_0,\sigma_0^2)$ | $N(\mu,\sigma^2)$, $\sigma^2$ known | $N(\mu_n,\sigma_n^2)$ | $\sigma_n^2\bigl(\frac{\mu_0}{\sigma_0^2}+\frac{n\bar{x}}{\sigma^2}\bigr)$ |

with $\sigma_n^2 = \bigl(\frac{1}{\sigma_0^2} + \frac{n}{\sigma^2}\bigr)^{-1}$ in the normal case and
$\operatorname{Var}\bigl(\mathrm{Beta}(a,b)\bigr) = \frac{ab}{(a+b)^2(a+b+1)}$.
Models are compared with Bayes factors and posterior model probabilities:

$$
BF_{12} = \frac{P(D \mid M_1)}{P(D \mid M_2)}, \qquad
P(M_i \mid D) = \frac{BF_i\,P(M_i)}{\sum_j BF_j\,P(M_j)}
$$

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#BayesianBetaBinomial)]

> [!NOTE]
> The equal-tailed credible interval is formed from the exact posterior quantiles (Beta, Gamma or normal distribution), accurate to
> `context.Digits` digits. `FixedBayesianInference` is a redundant variant without the normal-normal model; prefer `BayesianInference`.

## Time series

With the autocovariance and autocorrelation function

$$
\gamma(k) = \frac{1}{n}\sum_{t=1}^{n-k}(x_t - \bar{x})(x_{t+k} - \bar{x}), \qquad \rho(k) = \frac{\gamma(k)}{\gamma(0)},
$$

`CalculateAutocorrelation` returns exact values of $\rho(0..m)$. `DifferenceSeries` applies
$\nabla x_t = x_t - x_{t-1}$ repeatedly, `FitARModel` solves the Yule-Walker equations
$R\varphi = \rho$ with $R_{ij} = \rho(|i-j|)$, and `AdditiveDecomposition` splits a series into trend (centered
moving average), seasonal component and residual: $Y_t = T_t + S_t + R_t$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExamples.cs#TimeSeries)]

`FitARModel` solves the Yule-Walker system exactly for every order. `FitMAModel` uses the method of moments for order 1
($\rho(1)=\frac{\theta}{1+\theta^2}$) and the innovations algorithm on the sample autocovariances for orders $\ge2$.
`AugmentedDickeyFullerTest` regresses $\Delta y_t=\alpha+\gamma y_{t-1}+\sum_i\delta_i\Delta y_{t-i}+\varepsilon_t$ (constant, no trend) with
`Regression` and reports $\tau=\hat\gamma/\mathrm{SE}(\hat\gamma)$; critical values ($-3.43,-2.86,-2.57$ asymptotically for $1\%,5\%,10\%$,
with $1/N$ corrections) and the p-value come from the MacKinnon response-surface approximation, accurate to about two decimals.
`MultiplicativeDecomposition` goes through $\ln$ and $\exp$ of `RationalMath`.

**ARIMA estimation.** `FitARIMAModel(x, p, d, q)` fits $\varphi(L)(w_t-\mu) = \theta(L)\varepsilon_t$ to $w_t = \nabla^d x_t$
with $\varphi(L) = 1 - \sum_{i=1}^{p}\varphi_i L^i$, $\theta(L) = 1 + \sum_{j=1}^{q}\theta_j L^j$ and the mean $\mu$ of $w$
(a drift for $d \ge 1$) by conditional least squares. With $z_t = w_t - \mu$ the residuals are

$$
e_t = z_t - \sum_{i=1}^{p}\varphi_i z_{t-i} - \sum_{j=1}^{q}\theta_j e_{t-j}, \qquad t = p,\dots,N-1, \qquad e_t = 0 \ (t \lt p),
$$

and the estimate minimises $S = \sum_t e_t^2$; $\hat\sigma^2 = S/(N-p)$.

* $q = 0$: $S$ is quadratic in $\varphi$, and the normal equations $\sum_k\bigl(\sum_t z_{t-i}z_{t-k}\bigr)\varphi_k = \sum_t z_t z_{t-i}$
  are solved exactly.
* $q \gt 0$: start values from the Hannan-Rissanen procedure (a long autoregression gives residuals $\hat e_t$, then $z_t$ is regressed
  on $z_{t-i}$ and $\hat e_{t-j}$), followed by Levenberg-Marquardt steps
  $(J^{\mathsf T}J + \lambda\operatorname{diag}J^{\mathsf T}J)\,\delta = -J^{\mathsf T}e$ with the recursively computed derivatives
  $\partial e_t/\partial\varphi_i = -z_{t-i} - \sum_j\theta_j\,\partial e_{t-j}/\partial\varphi_i$,
  $\partial e_t/\partial\theta_j = -e_{t-j} - \sum_k\theta_k\,\partial e_{t-k}/\partial\theta_j$, in rationals rounded to `Digits`.
  `Converged` is `false` if the iteration limit is reached.

*Exact maximum likelihood.* `FitARIMAModel(x, p, d, q, method: ARIMAEstimationMethod.ExactMaximumLikelihood)` maximises the
exact Gaussian likelihood of $z_0, \dots, z_{N-1}$. Conditional least squares, by contrast, ignores the density of the first
observations. The innovations algorithm turns the covariance matrix $\Gamma_N$ of a stationary ARMA process into one-step
predictions $\hat z_t$ with errors $e_t = z_t - \hat z_t$ and relative error variances $r_t$ (unit innovation variance). Then
$\det\Gamma_N = \sigma^{2N}\prod_t r_t$ and $z^{\mathsf T}\Gamma_N^{-1}z = \sigma^{-2}\sum_t e_t^2/r_t$. Set
$m = \max(p, q)$ and let $\gamma$ be the autocovariances of the process, obtained from the $\psi$-weights. The algorithm works
with $W_t = z_t$ for $t \le m$ and $W_t = \varphi(L)z_t$ for $t \gt m$, whose covariances $\kappa(i, j)$ are

$$
\kappa(i, j) = \begin{cases}
\gamma(i - j) & \max(i, j) \le m, \\
\gamma(i - j) - \sum_{r=1}^{p}\varphi_r\,\gamma\bigl(r - \lvert i - j\rvert\bigr) & \min(i, j) \le m \lt \max(i, j) \le 2m, \\
\sum_{r=0}^{q}\theta_r\theta_{r + \lvert i - j\rvert} & \min(i, j) \gt m, \\
0 & \text{otherwise},
\end{cases}
$$

with $\theta_0 = 1$. The recursion is

$$
\vartheta_{n, n-k} = \frac{1}{r_k}\Bigl(\kappa(n+1, k+1) - \sum_{j=0}^{k-1}\vartheta_{k, k-j}\,\vartheta_{n, n-j}\,r_j\Bigr),
\qquad r_n = \kappa(n+1, n+1) - \sum_{j=0}^{n-1}\vartheta_{n, n-j}^2\, r_j .
$$

The predictions are $\hat z_{n} = \sum_{j}\vartheta_{n,j}\,e_{n-j}$ for $n \lt m$ and
$\hat z_{n} = \sum_{i=1}^{p}\varphi_i z_{n-i} + \sum_{j=1}^{q}\vartheta_{n,j}\,e_{n-j}$ for $n \ge m$. Only
$\vartheta_{n,j}$ with $j \le q$ are nonzero for $n \ge m$, so one evaluation costs $O(Nq^2)$. Profiling out
$\hat\sigma^2 = S/N$ with $S = \sum_t e_t^2/r_t$ leaves

$$
\ell(\varphi, \theta) = \ln\frac{S}{N} + \frac{1}{N}\sum_t \ln r_t ,
$$

which is minimised by Levenberg-Marquardt steps on the scaled errors
$u_t = \frac{e_t}{\sqrt{r_t}}\bigl(\prod_s r_s\bigr)^{1/(2N)}$, since $\sum_t u_t^2 = N e^{\ell}$. The derivatives are forward
differences. The start is the least-squares estimate. If that estimate lies outside the admissible region, it is pulled inside
by $\varphi_i \mapsto c^i\varphi_i$ with $c = 0.9$, which moves every root of $\varphi(z)$ outwards by the factor $1/c$; the same
is done for $\theta$. Steps that would leave the stationary and invertible region are rejected, so the estimate always
satisfies `IsStationary` and `IsInvertible`. `SumOfSquares` is $S$ and `Variance` is $S/N$.

The mean $\mu$ is estimated jointly with the coefficients. The prediction errors are linear in the data, so with $e(w)$ the errors
of the uncentred series and $e(\mathbf 1)$ those of the constant series $1, 1, \dots$ (same coefficients $\vartheta_{n,j}$),
$e(w - \mu\mathbf 1) = e(w) - \mu\,e(\mathbf 1)$ and

$$
S(\mu) = \sum_t \frac{\bigl(e_t(w) - \mu\,e_t(\mathbf 1)\bigr)^2}{r_t}
\quad\text{is least for}\quad
\hat\mu = \frac{\sum_t e_t(w)\,e_t(\mathbf 1)/r_t}{\sum_t e_t(\mathbf 1)^2/r_t} = \frac{\mathbf 1^{\mathsf T}\Gamma_N^{-1}w}{\mathbf 1^{\mathsf T}\Gamma_N^{-1}\mathbf 1},
$$

the generalised least-squares mean. Since $r_t$ does not depend on $\mu$, $\hat\mu$ is profiled out in every evaluation of
$\ell$, and the result is the joint maximiser over $(\varphi, \theta, \mu)$; `Intercept` is $\hat\mu$ (for $d \ge 1$ the
drift of the differenced series). Conditional least squares keeps the sample mean and does not restrict the coefficients to the
stationary and invertible region; use the exact likelihood where that matters.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#ArimaMaximumLikelihood)]

`ForecastARIMA(model, x, h)` sets future innovations to $0$, $\hat z_{N+h} = \sum_i\varphi_i\hat z_{N+h-i} + \sum_{j\ge h}\theta_j e_{N+h-j}$,
adds $\mu$ and undoes the differencing by summing from the last observed value of each difference level.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#ArimaFitAndForecast)]

**Prediction intervals.** With $\varphi^*(L) = \varphi(L)(1-L)^d = 1 - \sum_{i=1}^{p+d}\varphi^*_i L^i$ the model is
$x_t = \text{const} + \sum_{j\ge0}\psi_j\varepsilon_{t-j}$ with the weights (`PsiWeights`)

$$
\psi_0 = 1, \qquad \psi_j = \theta_j + \sum_{i=1}^{\min(j,\,p+d)}\varphi^*_i\,\psi_{j-i}, \qquad \theta_j = 0 \text{ for } j \gt q,
$$

so the $h$-step forecast error $\sum_{j=0}^{h-1}\psi_j\varepsilon_{N+h-j}$ has the variance $\hat\sigma^2\sum_{j=0}^{h-1}\psi_j^2$.
`ForecastARIMAIntervals(model, x, h, confidence)` returns for every horizon the forecast, this variance (exact), its square root
and the normal interval $\hat x_{N+h} \pm z_{1-\alpha/2}\sqrt{\cdot}$ (default $95\,\%$). The interval treats the estimated
coefficients as known (the usual plug-in interval: the estimation error of $\hat\varphi, \hat\theta$ is of order $N^{-1/2}$
and not included); for $d \ge 1$ the $\psi_j$ do not decay and the width grows like $\sqrt h$ or faster.

**Stationarity and invertibility.** The AR part is stationary iff $1 - \sum_i\varphi_i z^i$ has no root with
$\lvert z\rvert \le 1$, the MA part invertible iff the same holds for $1 + \sum_j\theta_j z^j$. `IsStationaryAR` decides this
exactly with the Schur–Cohn step-down recursion: starting from $a^{(p)}_i = \varphi_i$, the reflection coefficient
$\kappa_k = a^{(k)}_k$ is removed by

$$
a^{(k-1)}_i = \frac{a^{(k)}_i + \kappa_k a^{(k)}_{k-i}}{1 - \kappa_k^2}, \qquad i = 1,\dots,k-1,
$$

and the polynomial is stable iff $\lvert\kappa_k\rvert \lt 1$ for $k = p, \dots, 1$ (for $p = 2$ this is the triangle
$\varphi_1 + \varphi_2 \lt 1$, $\varphi_2 - \varphi_1 \lt 1$, $\lvert\varphi_2\rvert \lt 1$). `IsInvertibleMA` applies it to
$-\theta_j$; a fitted `ARIMAModel` has the properties `IsStationary` and `IsInvertible`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsExactExamples.cs#ArimaIntervals)]

## Channel capacity and arithmetic coding

`ChannelCapacity` gives exact expressions for the binary symmetric ($1 - H(p)$), binary erasure ($1 - \varepsilon$) and Z-channel
($\log_2(1 + (1-p)p^{p/(1-p)})$) and for weakly symmetric channels ($\log|Y| - H(\text{row})$). For any other channel matrix
`Bounds` returns a proven lower and upper bound at most $10^{-digits}$ apart, from
$\sum_x r_x D(W(\cdot|x)\|q) \le C \le \max_x D(W(\cdot|x)\|q)$. `ArithmeticCoding` encodes a message as an exact rational
interval and the shortest bit string inside it, and decodes it again.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InformationCodingExamples.cs#ChannelCapacity)]

## Hidden Markov models

`HiddenMarkovModel` works with exact rational probabilities: `Forward`, `Backward`, `Likelihood`, `Smooth`
($P(s_t = i \mid o_1 \dots o_T)$), `Viterbi` (with the number of equally probable paths, so ties are visible) and one
`BaumWelchStep`, which never decreases the likelihood.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InformationCodingExamples.cs#HiddenMarkov)]

## Bootstrap and power analysis

`Bootstrap.ExactMean` and `ExactMedian` give the exact distribution of the statistic over all resamples of a small sample;
`Resample` simulates any statistic with a seed. `PowerAnalysis` computes power and sample size of the z-test and the t-test
(noncentral t distribution) to `digits`, the exact power of the binomial test, and the sample size for comparing two
proportions in the usual normal approximation (named as such).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InformationCodingExamples.cs#BootstrapPower)]

## Principal components and logistic regression

`PrincipalComponents.Of` decomposes the exact sample covariance matrix: eigenvalues are exact where a closed form exists and
approximations to `digits` otherwise (`IsExact` says which). Such a rounded `Variance` is marked: it prints after `≈`,
`ConstantExpression.IsApproximate` is `true`, and the [mark stays](core.md) through further algebra; `VarianceValue` is the
plain rounded `Rational`. `LogisticRegression.Fit` runs Newton's method to `digits`. A
finite maximum of the likelihood does not exist if a hyperplane separates the classes (also with points on it); this is decided
by an exact linear program before the iteration, and `Fit` throws instead of diverging. A fit keeps its precision:
`Probability` gives at most `digits` places of the fit, fewer far away from the data, and throws if more are asked for.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/InformationCodingExamples.cs#PcaLogistic)]

## Measured values and uncertainty

A `Measured` is a best value with its standard uncertainty and, where the uncertainty was estimated from data, its degrees of
freedom. It comes from repeated readings (`FromReadings`: the mean and the variance of the mean), from a tolerance with a stated
distribution (`Within` with `ToleranceShape.Rectangular`, `Triangular` or `Normal` and its coverage factor) or from a value and
its uncertainty (`Of`). Quantities are the main form; plain numbers have no unit. Exact input stays exact: variances are
rationals, uncertainties are their square roots as expressions.

`formula.Propagate(x.Is(measured), y.Is(quantity), Correlation.Between(...))` applies

$$u^2(f)=\sum_{i,j}c_i\,c_j\,\mathrm{cov}(x_i,x_j),\qquad c_i=\frac{\partial f}{\partial x_i}$$

with exact partial derivatives and returns the value, the result as a new `Measured` and a budget line for every input
(sensitivity, contribution, share). For a physical formula pass its right-hand side. A measurement is an object: used twice it
counts once, so `x - x` has uncertainty 0, and results stay correlated with their inputs. The effective degrees of freedom follow
from the formula of Welch and Satterthwaite, the expanded uncertainty from `CoverageFactor` and `Expanded`.

Where every first derivative vanishes although the formula depends on its inputs ($x^2$ at 0), `Status` is
`FirstDerivativesVanish` instead of a silent 0; `SecondOrder` adds the terms of the next order and `MonteCarlo(samples, seed)`
checks any result by simulation (reproducible, floating point).

`ToString` writes `1.234(5)` or `1.234 +/- 0.005` (`UncertaintyNotation`) with two significant digits of the uncertainty unless
asked otherwise; only the text is rounded.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsMeasurementExamples.cs#MeasuredValues)]

## Curve fitting

`CurveFit.Of(model, x, [a, k.Starting(1)], data)` fits an expression in `x` with parameter variables to `FitData`, optionally
weighted with the uncertainties of the data. Parameters may carry start values and bounds (`Within`, `AtLeast`, `AtMost`), and
their units follow from the data and are checked before anything is computed.

A model that is linear in its parameters is recognised from its derivatives and solved by the normal equations in exact
arithmetic; exact data give exact parameters and the minimum is global:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsMeasurementExamples.cs#LinearCurveFit)]

Other models are solved by the method of Levenberg and Marquardt with the compiled symbolic Jacobian. The results are rounded,
and a converged fit is a local minimum. Start values are found from a straight line through transformed data for $a\,e^{kx}$,
$a\,x^{b}$ and $a\,x/(b+x)$; other nonlinear models need them.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/StatisticsMeasurementExamples.cs#NonlinearCurveFit)]

The result gives the parameters as `Measured` values with covariance and correlation (they feed `Propagate` directly), residuals,
$\chi^2$ with its probability, $R^2$, AIC and BIC, `Predict`, `PredictObservation` and the confidence `Band`. `Status` says
whether it converged, ended at a bound, cannot determine some parameters (`Unidentifiable` names them), made no progress, or has
no degree of freedom left (`ExactlyDetermined`).

## Source coding

A `DiscreteSource<T>` holds symbols with exact probabilities. Its entropy $H=-\sum_i p_i\log_2 p_i$ is an exact
expression (`Entropy()`) and a number with as many digits as asked for (`EntropyValue(digits)`).

- `Huffman(radix)` builds an optimal prefix code over $r$ digits with its tree and merges; `Canonical()` gives the words
  of the same lengths in counting order. $r$-ary codes add unused leaves so that every merge takes $r$ nodes.
- `ShannonFanoElias()` takes the word from the middle of each symbol's interval; `Arithmetic(message)` narrows $[0,1)$
  with exact fractions and returns the shortest binary word whose dyadic interval lies inside.
- `CodeWordLists.KraftSum`, `IsPrefixFree` and `UniquelyDecodable` decide unique decodability for any list of words. An
  ambiguous list comes with a shortest text that can be read in two ways, and with both readings.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CommunicationExamples.cs#SourceCoding)]

## Dictionary compression

`Lz77`, `Lz78` and `Lzw` work on any symbols (text, bytes) and return typed tokens; every compressor records worked
steps and has its inverse.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CommunicationExamples.cs#DictionaryCompression)]

## Modulation and link budget

A `Constellation` is a set of points of the complex plane; the index of a point is its bit label. `Bpsk`, `Qpsk`,
`PhaseShift(M)` (Gray labelled on the unit circle), `SquareQam(M)` (levels $\pm1,\pm3,\dots$) and own points have exact
coordinates, mean energy and minimum distance; `Labelling` checks the Gray property.

Error rates assume equally likely symbols, additive white Gaussian noise and nearest point detection. The result says
what it is (`ErrorRateKind`): exact for two and four phases and square constellations, where

$$P_s=1-(1-p)^2,\qquad p=\Bigl(1-\frac1{\sqrt M}\Bigr)\operatorname{erfc}\sqrt{\frac{3\gamma_s}{2(M-1)}},$$

an upper bound or approximation for more phases and for own points. `Formula` is the expression in $\operatorname{erfc}$,
`Value` its value to the asked number of significant digits. A `SignalToNoise` is given per bit or per symbol, linear or in
decibels. `ChannelCapacity.Gaussian` is $\tfrac12\log_2(1+\mathrm{SNR})$ bits per real use, or $B\log_2(1+S/N)$ for a
band. `LinkBudget.Of` takes power, bandwidth, noise temperature and gains (quantities with units, plain numbers mean SI)
and uses the exact Boltzmann constant for $N=kTB$.

`RaisedCosine` is the pulse without interference between symbols at the instants $kT$; `EyeDiagram.Of` superposes the
traces of a symbol sequence.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/CommunicationExamples.cs#Modulation)]

## Exact vs. approximate

* **Exact (`Rational`):** means, variances, covariance, quantiles of data, ranks, binomial/geometric/hypergeometric/uniform probabilities,
  ANOVA/chi-squared/Kruskal-Wallis (tie-corrected)/Mann-Whitney statistics, $t^2$ of the correlation tests, the Shapiro-Wilk $W$ for $n=3$,
  regression coefficients and sums of squares, conjugate posteriors, ACF, exact Wilcoxon, Mann-Whitney, Spearman ($n \le 16$) and sign-test p-values,
  conditional least-squares ARIMA$(p,d,0)$ estimates.
* **Accurate to `Digits` (default 30):** everything that needs a root, $e^x$, $\ln$, $\pi$, Gamma/Beta: standard deviation (exact if rational),
  densities, distribution functions and quantiles, p-values, critical values, credible and confidence intervals.
* **Approximations by construction:** asymptotic p-values (Kolmogorov-Smirnov, chi-squared, normal approximations, Spearman's $t$ and
  Edgeworth p-values), the Shapiro-Wilk coefficients (approximate ones; the original weights to about $10^{-11}$ by quadrature) and p-value ($n \ge 4$:
  normalising transformation, or a Monte-Carlo estimate with its standard error),
  maximum-likelihood ARIMA estimates (to the iteration tolerance), the Anderson-Darling and Dickey-Fuller p-values/critical values.

`TestName` of a test result is a <xref:AxiomSharp.Statistics.StatisticalTest>, and `Description` holds the readable name
including the variant. Priors and likelihoods of conjugate analyses are a <xref:AxiomSharp.Statistics.ConjugateFamily> with
`PriorDescription` and `LikelihoodDescription`; decompositions name a <xref:AxiomSharp.Statistics.DecompositionModel>.

## Limitations and known issues

- Curve fitting has one independent variable and no uncertainties of `x`; correlations between data points are not used.
- A nonlinear fit runs in double precision (about 12 correct digits at best, fewer for ill-conditioned data) and finds a local
  minimum; parameters whose sizes differ by more than the range of `double` cannot be fitted.
- A parameter on a bound has no uncertainty.
- Propagation takes derivatives of expressions; a physical formula is passed as its right-hand side. Second-order terms and
  sampling of correlated inputs assume normal distributions.
- Degrees of freedom are undefined when correlated inputs have estimated uncertainties.

- Values below $10^{-2000}$ are returned as $0$.
- Markov chains are finite and solved by exact elimination; the cost grows quickly with the number of states.
- Order statistics exist for uniform, exponential and finite samples of at most $1000$ values.
- Two-way ANOVA needs a balanced design.

* **Channel capacity bounds** are found by an iteration that may fail to converge for nearly degenerate channels (an exception);
  `digits` is at most 100.

* **Hidden Markov models** have no rescaling: exact numbers grow with the sequence (at most 1000 symbols), and Baum-Welch
  takes a single sequence.

* **Power analysis**: the t-test needs a noncentrality of at most 20, the exact binomial test at most 2000 observations; its
  power is not monotone in $n$, and the reported size is the first that reaches the target. A t-test size beyond that
  noncentrality is returned only if it is the first such size and a lower bound of the power reaches the target.

* **Principal components** are computed from the covariance matrix (not from the correlation matrix); directions are not
  normalised, and those of a repeated variance are not made orthogonal. Explained shares are to `digits` places, variances to
  `digits` places (beyond the leading one of a total variance below 1).
* **Logistic regression**: two classes, no penalty; coefficients are rounded values. The exact separability test grows quickly
  with the number of observations.

- Arithmetic coding keeps exact fractions that grow with the message; it is meant for short messages and for teaching,
  not for files. The compressors return tokens, not a packed bit format.
- The dictionaries of `Lz78` and `Lzw` grow without limit.
- Error rates of phase shift keying with more than four phases and of own points are bounds or approximations, as their
  `Kind` says. Fading, synchronisation errors and non-Gaussian noise are not modelled. `Opening`, the samples of the eye
  diagram and `Detect(double, double)` are binary floating point.

## See also

* <xref:AxiomSharp.Statistics.DescriptiveStatistics>, <xref:AxiomSharp.Statistics.StatisticalTests>,
  <xref:AxiomSharp.Statistics.AdvancedHypothesisTesting>, <xref:AxiomSharp.Statistics.BayesianInference>,
  <xref:AxiomSharp.Statistics.TimeSeriesAnalysis>, <xref:AxiomSharp.Statistics.ProbabilityDistribution>
* [Core](core.md): the exact `Rational` type
* [Combinatorics](combinatorics.md): binomial coefficients and counting behind the discrete distributions
* [NumericalAnalysis](numerical-analysis.md): quadrature, e.g. to integrate densities numerically
