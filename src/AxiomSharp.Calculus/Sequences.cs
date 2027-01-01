using System.Numerics;
using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Sequence analysis.
/// Implements numerical sequences and their convergence properties
/// </summary>
public static class Sequences
{
    /// <summary>
    /// Represents a numerical sequence
    /// </summary>
    public class NumericSequence
    {
        private readonly Func<int, Rational> _termFunction;

        /// <summary>Closed formula for $a_n$ as an expression in $n$, if known.</summary>
        public Expression? Formula { get; }
        /// <summary>Human-readable description of the sequence.</summary>
        public string Description { get; set; }

        /// <summary>Creates the sequence $(a_n)$ from a term function $n \mapsto a_n$.</summary>
        public NumericSequence(Func<int, Rational> termFunction, Expression? formula = null, string? description = null)
        {
            _termFunction = termFunction ?? throw new ArgumentNullException(nameof(termFunction));
            Formula = formula;
            Description = description ?? "Generic sequence";
        }

        /// <summary>
        /// Get the n-th term of the sequence (1-indexed)
        /// </summary>
        public Rational GetTerm(int n)
        {
            if (n <= 0)
            {
                throw new ArgumentException("Index must be positive");
            }

            return _termFunction(n);
        }

        /// <summary>
        /// Generate first n terms of the sequence
        /// </summary>
        public Rational[] GetTerms(int count)
        {
            if (count <= 0)
            {
                throw new ArgumentException("Count must be positive");
            }

            var terms = new Rational[count];
            for (int i = 0; i < count; i++)
            {
                terms[i] = GetTerm(i + 1);
            }
            return terms;
        }

        /// <summary>
        /// Check if sequence is bounded above by M
        /// </summary>
        public bool IsBoundedAbove(Rational M, int checkTerms = 1000)
        {
            for (int n = 1; n <= checkTerms; n++)
            {
                if (GetTerm(n) > M)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Check if sequence is bounded below by m
        /// </summary>
        public bool IsBoundedBelow(Rational m, int checkTerms = 1000)
        {
            for (int n = 1; n <= checkTerms; n++)
            {
                if (GetTerm(n) < m)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Check if sequence is monotonically increasing
        /// </summary>
        public bool IsMonotonicallyIncreasing(int checkTerms = 1000)
        {
            for (int n = 1; n < checkTerms; n++)
            {
                if (GetTerm(n + 1) <= GetTerm(n))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Check if sequence is monotonically decreasing
        /// </summary>
        public bool IsMonotonicallyDecreasing(int checkTerms = 1000)
        {
            for (int n = 1; n < checkTerms; n++)
            {
                if (GetTerm(n + 1) >= GetTerm(n))
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Result of limit computation
    /// </summary>
    public class LimitResult
    {
        /// <summary><c>true</c> if the sequence was judged convergent.</summary>
        public bool Converges { get; set; }
        /// <summary>Limit $\lim a_n$ or its numerical estimate, if convergent.</summary>
        public Rational? Limit { get; set; }
        /// <summary>Name of the method that produced the verdict.</summary>
        public SequenceMethod Method { get; set; }

        /// <summary>The method and its outcome as readable text.</summary>
        public string Description { get => _description ?? Method.ToString(); set => _description = value; }

        private string? _description;
        /// <summary>Number of terms evaluated.</summary>
        public int ComputedTerms { get; set; }
        /// <summary>Estimated error of <c>Limit</c>.</summary>
        public Rational? ErrorEstimate { get; set; }

        /// <inheritdoc/>
        public override string ToString()
        {
            if (Converges && Limit.HasValue)
            {
                return $"Converges to {Limit} (method: {Description}, terms: {ComputedTerms})";
            }
            else
            {
                return $"Diverges or limit not found (method: {Description}, terms: {ComputedTerms})";
            }
        }
    }

    /// <summary>
    /// Standard sequences factory
    /// </summary>
    public static class StandardSequences
    {
        /// <summary>
        /// Arithmetic sequence: a_n = a_1 + (n-1)d
        /// </summary>
        public static NumericSequence Arithmetic(Rational firstTerm, Rational commonDifference)
        {
            return new NumericSequence(
                n => firstTerm + new Rational(n - 1) * commonDifference,
                firstTerm + (Expression.Variable("n") - Expression.Constant(Rational.One)) * Expression.Constant(commonDifference),
                $"Arithmetic: a_1 = {firstTerm}, d = {commonDifference}"
            );
        }

        /// <summary>
        /// Geometric sequence: a_n = a_1 * r^(n-1)
        /// </summary>
        public static NumericSequence Geometric(Rational firstTerm, Rational commonRatio)
        {
            return new NumericSequence(
                n => firstTerm * Rational.Power(commonRatio, n - 1),
                firstTerm * Expression.Power(Expression.Constant(commonRatio), Expression.Variable("n") - Expression.Constant(Rational.One)),
                $"Geometric: a_1 = {firstTerm}, r = {commonRatio}"
            );
        }

        /// <summary>
        /// Harmonic sequence: a_n = 1/n
        /// </summary>
        public static NumericSequence Harmonic()
        {
            return new NumericSequence(
                n => Rational.One / new Rational(n),
                Rational.One / Expression.Variable("n"),
                "Harmonic: a_n = 1/n"
            );
        }

        // 1/n^p: exact for integer p, otherwise to 30 decimal places
        internal static Rational PowerTerm(int n, Rational p)
            => p.IsInteger && Rational.Abs(p) <= 10_000 ? Rational.Pow(n, -(int)p.Numerator) : RationalMath.Pow(n, -p, 30);

        /// <summary>
        /// Power sequence: a_n = 1/n^p
        /// </summary>
        public static NumericSequence Power(Rational exponent)
        {
            return new NumericSequence(
                n => PowerTerm(n, exponent),
                Rational.One / Expression.Power(Expression.Variable("n"), Expression.Constant(exponent)),
                $"Power: a_n = 1/n^{exponent}"
            );
        }

        /// <summary>
        /// Factorial sequence: a_n = n!
        /// </summary>
        public static NumericSequence Factorial()
        {
            return new NumericSequence(
                n => ComputeFactorial(n),
                Expression.Symbol("n!"),
                "Factorial: a_n = n!"
            );
        }

        /// <summary>
        /// Fibonacci sequence: a_n = a_(n-1) + a_(n-2), a_1 = 1, a_2 = 1
        /// </summary>
        public static NumericSequence Fibonacci()
        {
            var fibCache = new Dictionary<int, Rational>();
            fibCache[1] = Rational.One;
            fibCache[2] = Rational.One;

            return new NumericSequence(
                n =>
                {
                    if (fibCache.ContainsKey(n))
                    {
                        return fibCache[n];
                    }

                    for (int i = fibCache.Keys.Max() + 1; i <= n; i++)
                    {
                        fibCache[i] = fibCache[i - 1] + fibCache[i - 2];
                    }

                    return fibCache[n];
                },
                null, // No simple formula
                "Fibonacci: a_n = a_(n-1) + a_(n-2)"
            );
        }

        /// <summary>
        /// Sequence (1 + 1/n)^n converging to e
        /// </summary>
        public static NumericSequence EulerSequence()
        {
            return new NumericSequence(
                n => Rational.Power(Rational.One + Rational.One / new Rational(n), n),
                Expression.Power(Rational.One + Rational.One / Expression.Variable("n"), Expression.Variable("n")),
                "Euler: a_n = (1 + 1/n)^n → e"
            );
        }

        /// <summary>
        /// Alternating sequence: a_n = (-1)^n / n
        /// </summary>
        public static NumericSequence Alternating()
        {
            return new NumericSequence(
                n => (n % 2 == 1 ? Rational.One : new Rational(-1)) / new Rational(n),
                Expression.Power(Expression.Constant(new Rational(-1)), Expression.Variable("n")) / Expression.Variable("n"),
                "Alternating: a_n = (-1)^n / n"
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
    /// Limit computation methods
    /// </summary>
    public static class LimitCalculation
    {
        /// <summary>
        /// Limit $\lim_{n\to\infty} a_n$. With a closed <see cref="NumericSequence.Formula"/> (an expression in <c>n</c>) the
        /// limit is computed symbolically by <see cref="Limits.LimitAtInfinity"/> (exact for rational functions of $n$);
        /// otherwise the terms $a_{N}, a_{2N}, a_{4N}, \dots$ ($N = 16$) are extrapolated with Richardson's scheme, which
        /// assumes $a_n = L + c_1/n + c_2/n^{2} + \dots$, until two estimates differ by less than <paramref name="tolerance"/>.
        /// </summary>
        /// <remarks>For the harmonic sequence $1/n$ this gives exactly $0$ (the previous implementation returned the last
        /// computed term). The numerical result is an estimate, not a proof.</remarks>
        public static LimitResult ComputeLimit(NumericSequence sequence, Rational tolerance = default, int maxTerms = 10000)
        {
            if (tolerance == default)
            {
                tolerance = new Rational(1, 1000000);
            }

            if (sequence.Formula is { } formula && formula.GetVariables().Count <= 1)
            {
                var name = formula.GetVariables().FirstOrDefault() ?? "n";
                var symbolic = Limits.LimitAtInfinity(formula, name);
                if (symbolic.Exists && symbolic.IsExact)
                {
                    return new LimitResult
                    {
                        Converges = symbolic.IsFinite,
                        Limit = symbolic.Value,
                        Method = SequenceMethod.SymbolicLimit,
                        Description = "Symbolic limit: " + symbolic.Description,
                        ComputedTerms = 0,
                        ErrorEstimate = Rational.Zero
                    };
                }
            }

            var table = new List<Rational[]>();
            Rational? previous = null;
            int k = 0;
            for (int n = 16; n <= maxTerms; n *= 2, k++)
            {
                var row = new Rational[k + 1];
                row[0] = sequence.GetTerm(n);
                for (int j = 1; j <= k; j++)
                {
                    var pow = new Rational(System.Numerics.BigInteger.One << j);
                    row[j] = RationalMath.Round((pow * row[j - 1] - table[k - 1][j - 1]) / (pow - 1), 40);
                }
                table.Add(row);
                var estimate = row[k];
                using (Steps.Section($"Richardson extrapolation with a({n})"))
                {
                    Steps.AddValue("Estimate", "L", estimate, approximate: true);
                }

                if (previous is { } p && k >= 2 && Rational.Abs(estimate - p) < tolerance)
                {
                    return new LimitResult
                    {
                        Converges = true,
                        Limit = estimate,
                        Method = SequenceMethod.RichardsonExtrapolation,
                        Description = "Richardson extrapolation",
                        ComputedTerms = n,
                        ErrorEstimate = Rational.Abs(estimate - p)
                    };
                }
                previous = estimate;
            }

            return new LimitResult
            {
                Converges = false,
                Method = SequenceMethod.RichardsonExtrapolation,
                Description = "Richardson extrapolation (no convergence detected)",
                ComputedTerms = maxTerms
            };
        }

        /// <summary>
        /// Aitken's Δ² acceleration method for faster convergence
        /// </summary>
        public static LimitResult ComputeLimitAitken(NumericSequence sequence, Rational tolerance = default, int maxTerms = 1000)
        {
            if (tolerance == default)
            {
                tolerance = new Rational(1, 1000000);
            }

            var s = new List<Rational>();
            var accelerated = new List<Rational>();

            for (int n = 1; n <= Math.Min(maxTerms, 100); n++)
            {
                s.Add(sequence.GetTerm(n));

                if (s.Count >= 3)
                {
                    var sn = s[s.Count - 3];
                    var sn1 = s[s.Count - 2];
                    var sn2 = s[s.Count - 1];

                    // Aitken's formula: s'_n = s_{n+2} - (s_{n+2} - s_{n+1})² / (s_{n+2} - 2s_{n+1} + s_n)
                    var denominator = sn2 - new Rational(2) * sn1 + sn;

                    if (Rational.Abs(denominator) > tolerance)
                    {
                        var numeratorDiff = sn2 - sn1;
                        var acceleratedTerm = sn2 - (numeratorDiff * numeratorDiff) / denominator;
                        accelerated.Add(acceleratedTerm);

                        if (accelerated.Count >= 2)
                        {
                            var diff = Rational.Abs(accelerated.Last() - accelerated[accelerated.Count - 2]);
                            if (diff < tolerance)
                            {
                                return new LimitResult
                                {
                                    Converges = true,
                                    Limit = accelerated.Last(),
                                    Method = SequenceMethod.AitkenAcceleration,
                                    Description = "Aitken acceleration",
                                    ComputedTerms = n,
                                    ErrorEstimate = diff
                                };
                            }
                        }
                    }
                }
            }

            return new LimitResult
            {
                Converges = false,
                Method = SequenceMethod.AitkenAcceleration,
                Description = "Aitken acceleration (no convergence)",
                ComputedTerms = Math.Min(maxTerms, 100)
            };
        }

        /// <summary>
        /// Test sequence convergence using ratio test
        /// </summary>
        public static LimitResult TestConvergenceRatio(NumericSequence sequence, int testTerms = 100)
        {
            var ratios = new List<Rational>();

            for (int n = 1; n < testTerms; n++)
            {
                var an = sequence.GetTerm(n);
                var an1 = sequence.GetTerm(n + 1);

                if (an != Rational.Zero)
                {
                    var ratio = Rational.Abs(an1 / an);
                    ratios.Add(ratio);
                }
            }

            if (ratios.Count == 0)
            {
                return new LimitResult
                {
                    Converges = false,
                    Method = SequenceMethod.RatioTest,
                    Description = "Ratio test (insufficient data)"
                };
            }

            // Estimate limit of ratios
            var avgRatio = ratios.Skip(ratios.Count / 2).Average();

            if (avgRatio < Rational.One)
            {
                return new LimitResult
                {
                    Converges = true,
                    Limit = Rational.Zero,
                    Method = SequenceMethod.RatioTest,
                    Description = "Ratio test (converges to 0)",
                    ComputedTerms = testTerms
                };
            }
            else if (avgRatio > Rational.One)
            {
                return new LimitResult
                {
                    Converges = false,
                    Method = SequenceMethod.RatioTest,
                    Description = "Ratio test (diverges)",
                    ComputedTerms = testTerms
                };
            }
            else
            {
                return new LimitResult
                {
                    Converges = false,
                    Method = SequenceMethod.RatioTest,
                    Description = "Ratio test (inconclusive)",
                    ComputedTerms = testTerms
                };
            }
        }

        /// <summary>
        /// Test convergence using root test
        /// </summary>
        public static LimitResult TestConvergenceRoot(NumericSequence sequence, int testTerms = 100)
        {
            var roots = new List<Rational>();

            for (int n = 10; n <= testTerms; n++) // Start from n=10 for stability
            {
                var an = Rational.Abs(sequence.GetTerm(n));
                if (an > Rational.Zero)
                {
                    // Calculate nth root using mathematical approximation
                    // through the logarithm: a_n itself may lie beyond the range of double
                    var ln = BigInteger.Log(an.Numerator) - BigInteger.Log(an.Denominator);
                    var nthRoot = Rational.FromDouble(Math.Exp(ln / n));
                    roots.Add(nthRoot);
                }
            }

            if (roots.Count == 0)
            {
                return new LimitResult
                {
                    Converges = false,
                    Method = SequenceMethod.RootTest,
                    Description = "Root test (insufficient data)"
                };
            }

            var avgRoot = roots.Skip(roots.Count / 2).Average();

            if (avgRoot < Rational.One)
            {
                return new LimitResult
                {
                    Converges = true,
                    Limit = Rational.Zero,
                    Method = SequenceMethod.RootTest,
                    Description = "Root test (converges to 0)",
                    ComputedTerms = testTerms
                };
            }
            else if (avgRoot > Rational.One)
            {
                return new LimitResult
                {
                    Converges = false,
                    Method = SequenceMethod.RootTest,
                    Description = "Root test (diverges)",
                    ComputedTerms = testTerms
                };
            }
            else
            {
                return new LimitResult
                {
                    Converges = false,
                    Method = SequenceMethod.RootTest,
                    Description = "Root test (inconclusive)",
                    ComputedTerms = testTerms
                };
            }
        }

        /// <summary>
        /// Comprehensive limit analysis
        /// </summary>
        public static LimitResult AnalyzeLimit(NumericSequence sequence)
        {
            // Try different methods and return the best result
            var methods = new[]
            {
                () => ComputeLimitAitken(sequence),
                () => ComputeLimit(sequence),
                () => TestConvergenceRatio(sequence),
                () => TestConvergenceRoot(sequence)
            };

            foreach (var method in methods)
            {
                try
                {
                    var result = method();
                    if (result.Converges && result.Limit.HasValue)
                    {
                        return result;
                    }
                }
                catch
                {
                    // Continue with next method
                }
            }

            return new LimitResult
            {
                Converges = false,
                Method = SequenceMethod.None,
                Description = "All methods failed",
                ComputedTerms = 0
            };
        }
    }

    /// <summary>
    /// Sequence transformations and operations
    /// </summary>
    public static class SequenceOperations
    {
        /// <summary>
        /// Add two sequences term-wise
        /// </summary>
        public static NumericSequence Add(NumericSequence seq1, NumericSequence seq2)
        {
            return new NumericSequence(
                n => seq1.GetTerm(n) + seq2.GetTerm(n),
                null,
                $"Sum of ({seq1.Description}) and ({seq2.Description})"
            );
        }

        /// <summary>
        /// Multiply two sequences term-wise
        /// </summary>
        public static NumericSequence Multiply(NumericSequence seq1, NumericSequence seq2)
        {
            return new NumericSequence(
                n => seq1.GetTerm(n) * seq2.GetTerm(n),
                null,
                $"Product of ({seq1.Description}) and ({seq2.Description})"
            );
        }

        /// <summary>
        /// Scale sequence by constant factor
        /// </summary>
        public static NumericSequence Scale(NumericSequence sequence, Rational factor)
        {
            return new NumericSequence(
                n => factor * sequence.GetTerm(n),
                null,
                $"{factor} * ({sequence.Description})"
            );
        }

        /// <summary>
        /// Create sequence of partial sums
        /// </summary>
        public static NumericSequence PartialSums(NumericSequence sequence)
        {
            var sums = new Dictionary<int, Rational>();

            return new NumericSequence(
                n =>
                {
                    if (sums.ContainsKey(n))
                    {
                        return sums[n];
                    }

                    if (n == 1)
                    {
                        sums[1] = sequence.GetTerm(1);
                        return sums[1];
                    }

                    // Compute sum from previous partial sum
                    var prevSum = sums.ContainsKey(n - 1) ? sums[n - 1] : PartialSums(sequence).GetTerm(n - 1);
                    sums[n] = prevSum + sequence.GetTerm(n);
                    return sums[n];
                },
                null,
                $"Partial sums of ({sequence.Description})"
            );
        }

        /// <summary>
        /// Create sequence of differences: b_n = a_(n+1) - a_n
        /// </summary>
        public static NumericSequence Differences(NumericSequence sequence)
        {
            return new NumericSequence(
                n => sequence.GetTerm(n + 1) - sequence.GetTerm(n),
                null,
                $"Differences of ({sequence.Description})"
            );
        }

        /// <summary>
        /// Transform sequence using function
        /// </summary>
        public static NumericSequence Transform(NumericSequence sequence, Func<Rational, Rational> transformation, string? description = null)
        {
            return new NumericSequence(
                n => transformation(sequence.GetTerm(n)),
                null,
                description ?? $"Transformed ({sequence.Description})"
            );
        }
    }
}

/// <summary>
/// Extension method for averaging rational sequences
/// </summary>
public static class RationalAverageExtensions
{
    /// <summary>Arithmetic mean $\bar{x} = \frac{1}{n}\sum x_i$ of exact rational numbers.</summary>
    public static Rational Average(this IEnumerable<Rational> source)
    {
        var items = source.ToArray();
        if (items.Length == 0)
        {
            throw new InvalidOperationException("Cannot compute average of empty sequence");
        }

        var sum = items.Aggregate(Rational.Zero, (acc, val) => acc + val);
        return sum / new Rational(items.Length);
    }
}
