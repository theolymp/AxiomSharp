using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Combinatorics;

/// <summary>
/// Combinatorial (discrete) probability with exact <see cref="Rational"/> results: Laplace probability, the rules for
/// complements, unions, conditional probability and independence, total probability, Bayes' theorem and urn models.
/// </summary>
/// <remarks>
/// A probability is a <see cref="Rational"/> in $[0, 1]$; arguments outside this range throw
/// <see cref="ArgumentOutOfRangeException"/>. Every rule reports its formula through <see cref="Steps"/>.
/// For sample spaces given by their outcomes use <see cref="FiniteProbabilitySpace{T}"/>.
/// </remarks>
public static class Probability
{
    // ------------------------------------------------------------------ classical probability and rules

    /// <summary>
    /// Laplace (classical) probability $P(A) = \frac{\lvert A \rvert}{\lvert \Omega \rvert}$ of an event with
    /// <paramref name="favourable"/> outcomes in a sample space of <paramref name="possible"/> equally likely outcomes.
    /// </summary>
    public static Rational Laplace(BigInteger favourable, BigInteger possible)
    {
        if (possible <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(possible), "The sample space must not be empty");
        }

        if (favourable < 0 || favourable > possible)
        {
            throw new ArgumentOutOfRangeException(nameof(favourable), "0 <= |A| <= |Omega| is required");
        }

        var p = new Rational(favourable, possible);
        Steps.AddFormula("Laplace probability",
            $@"P(A) = \frac{{|A|}}{{|\Omega|}} = \frac{{{favourable}}}{{{possible}}} = {LatexFormatter.Format(p)}", rule: "Laplace");
        return p;
    }

    /// <summary>Laplace probability of the outcomes satisfying <paramref name="event"/> among equally likely <paramref name="outcomes"/>.</summary>
    public static Rational Laplace<T>(IEnumerable<T> outcomes, Func<T, bool> @event)
    {
        int total = 0, favourable = 0;
        foreach (var o in outcomes)
        {
            total++;
            if (@event(o))
            {
                favourable++;
            }
        }
        return Laplace(favourable, total);
    }

    /// <summary>Complement rule $P(\bar A) = 1 - P(A)$.</summary>
    public static Rational Complement(Rational pA)
    {
        Check(pA, nameof(pA));
        var p = Rational.One - pA;
        Steps.AddFormula("Complement rule", $@"P(\bar A) = 1 - P(A) = {LatexFormatter.Format(p)}", rule: "complement");
        return p;
    }

    /// <summary>
    /// Addition rule $P(A \cup B) = P(A) + P(B) - P(A \cap B)$ (for disjoint events $P(A \cap B) = 0$).
    /// </summary>
    public static Rational Union(Rational pA, Rational pB, Rational pAandB)
    {
        Check(pA, nameof(pA)); Check(pB, nameof(pB)); Check(pAandB, nameof(pAandB));
        if (pAandB > pA || pAandB > pB)
        {
            throw new ArgumentException("P(A and B) cannot exceed P(A) or P(B)", nameof(pAandB));
        }

        var p = pA + pB - pAandB;
        Check(p, "P(A or B)");
        Steps.AddFormula("Addition rule", $@"P(A \cup B) = P(A) + P(B) - P(A \cap B) = {LatexFormatter.Format(p)}", rule: "addition rule");
        return p;
    }

    /// <summary>
    /// Conditional probability $P(A \mid B) = \frac{P(A \cap B)}{P(B)}$, defined for $P(B) &gt; 0$.
    /// </summary>
    public static Rational Conditional(Rational pAandB, Rational pB)
    {
        Check(pAandB, nameof(pAandB)); Check(pB, nameof(pB));
        if (pB.IsZero)
        {
            throw new ArgumentException("P(A | B) is undefined for P(B) = 0", nameof(pB));
        }

        if (pAandB > pB)
        {
            throw new ArgumentException("P(A and B) cannot exceed P(B)", nameof(pAandB));
        }

        var p = pAandB / pB;
        Steps.AddFormula("Conditional probability", $@"P(A \mid B) = \frac{{P(A \cap B)}}{{P(B)}} = {LatexFormatter.Format(p)}", rule: "conditional probability");
        return p;
    }

    /// <summary>Multiplication rule $P(A \cap B) = P(A)\,P(B \mid A)$.</summary>
    public static Rational Intersection(Rational pA, Rational pBgivenA)
    {
        Check(pA, nameof(pA)); Check(pBgivenA, nameof(pBgivenA));
        var p = pA * pBgivenA;
        Steps.AddFormula("Multiplication rule", $@"P(A \cap B) = P(A)\,P(B \mid A) = {LatexFormatter.Format(p)}", rule: "multiplication rule");
        return p;
    }

    /// <summary>
    /// Independence test: $A$ and $B$ are (stochastically) independent iff $P(A \cap B) = P(A)\,P(B)$, decided exactly.
    /// </summary>
    public static bool AreIndependent(Rational pA, Rational pB, Rational pAandB)
    {
        Check(pA, nameof(pA)); Check(pB, nameof(pB)); Check(pAandB, nameof(pAandB));
        var product = pA * pB;
        bool independent = product == pAandB;
        Steps.AddFormula(independent ? "Events are independent" : "Events are dependent",
            $@"P(A)\,P(B) = {LatexFormatter.Format(product)} {(independent ? "=" : @"\ne")} P(A \cap B) = {LatexFormatter.Format(pAandB)}",
            rule: "independence");
        return independent;
    }

    /// <summary>
    /// Probability that at least one of $n$ independent trials with success probability $p$ succeeds:
    /// $1 - (1 - p)^n$.
    /// </summary>
    public static Rational AtLeastOnce(Rational p, int trials)
    {
        Check(p, nameof(p));
        if (trials < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(trials));
        }

        var result = Rational.One - Rational.Pow(Rational.One - p, trials);
        Steps.AddFormula("At least one success (complement of no success)",
            $@"1 - (1 - p)^{{{trials}}} = {LatexFormatter.Format(result)}", rule: "complement");
        return result;
    }

    /// <summary>
    /// Law of total probability $P(A) = \sum_i P(A \mid B_i)\,P(B_i)$ for a partition $B_1, \dots, B_k$ of the
    /// sample space (the <paramref name="priors"/> $P(B_i)$ must sum to $1$).
    /// </summary>
    public static Rational TotalProbability(IReadOnlyList<Rational> priors, IReadOnlyList<Rational> likelihoods)
    {
        CheckPartition(priors, likelihoods);
        var total = Rational.Zero;
        for (int i = 0; i < priors.Count; i++)
        {
            total += priors[i] * likelihoods[i];
        }

        Steps.AddFormula("Law of total probability", $@"P(A) = \sum_i P(A \mid B_i)\,P(B_i) = {LatexFormatter.Format(total)}", rule: "total probability");
        return total;
    }

    /// <summary>
    /// Bayes' theorem for a partition $B_1, \dots, B_k$: the posteriors
    /// $P(B_j \mid A) = \frac{P(A \mid B_j)\,P(B_j)}{\sum_i P(A \mid B_i)\,P(B_i)}$.
    /// </summary>
    /// <exception cref="ArgumentException">$P(A) = 0$: the posteriors are undefined.</exception>
    public static Rational[] Bayes(IReadOnlyList<Rational> priors, IReadOnlyList<Rational> likelihoods)
    {
        var evidence = TotalProbability(priors, likelihoods);
        if (evidence.IsZero)
        {
            throw new ArgumentException("P(A) = 0: the posterior probabilities are undefined", nameof(likelihoods));
        }

        var posteriors = new Rational[priors.Count];
        for (int j = 0; j < posteriors.Length; j++)
        {
            posteriors[j] = priors[j] * likelihoods[j] / evidence;
            Steps.AddFormula($"Bayes' theorem for hypothesis {j + 1}",
                $@"P(B_{{{j + 1}}} \mid A) = \frac{{P(A \mid B_{{{j + 1}}})\,P(B_{{{j + 1}}})}}{{P(A)}} = {LatexFormatter.Format(posteriors[j])}", rule: "Bayes");
        }
        return posteriors;
    }

    /// <summary>
    /// Bayes' theorem for one hypothesis $H$ and its complement:
    /// $P(H \mid A) = \frac{P(A \mid H)\,P(H)}{P(A \mid H)\,P(H) + P(A \mid \bar H)\,(1 - P(H))}$
    /// (e.g. prevalence, sensitivity and false-positive rate of a diagnostic test).
    /// </summary>
    public static Rational Bayes(Rational prior, Rational likelihood, Rational likelihoodIfNot) =>
        Bayes([prior, Rational.One - prior], [likelihood, likelihoodIfNot])[0];

    // ------------------------------------------------------------------ urn models

    /// <summary>
    /// Urn with replacement: an urn holds <paramref name="marked"/> marked balls among <paramref name="total"/>;
    /// the probability that <paramref name="draws"/> draws with replacement give exactly <paramref name="k"/> marked
    /// balls is binomial, $\binom{n}{k} p^k (1 - p)^{n - k}$ with $p = M/N$.
    /// </summary>
    public static Rational UrnWithReplacement(int total, int marked, int draws, int k)
    {
        if (total <= 0 || marked < 0 || marked > total)
        {
            throw new ArgumentOutOfRangeException(nameof(marked), "0 <= M <= N, N > 0");
        }

        return Binomial(draws, new Rational(marked, total), k);
    }

    /// <summary>
    /// Urn without replacement: the probability of exactly <paramref name="k"/> marked balls when
    /// <paramref name="draws"/> balls are taken without replacement from an urn with <paramref name="marked"/> marked
    /// balls among <paramref name="total"/> is hypergeometric,
    /// $\frac{\binom{M}{k}\binom{N - M}{n - k}}{\binom{N}{n}}$ (favourable over possible unordered samples).
    /// </summary>
    public static Rational UrnWithoutReplacement(int total, int marked, int draws, int k)
    {
        if (total <= 0 || marked < 0 || marked > total)
        {
            throw new ArgumentOutOfRangeException(nameof(marked), "0 <= M <= N, N > 0");
        }

        if (draws < 0 || draws > total)
        {
            throw new ArgumentOutOfRangeException(nameof(draws), "0 <= n <= N is required");
        }

        var p = k < 0 || k > draws || k > marked || draws - k > total - marked
            ? Rational.Zero
            : new Rational(Combinatorics.BinomialCoefficient(marked, k) * Combinatorics.BinomialCoefficient(total - marked, draws - k),
                           Combinatorics.BinomialCoefficient(total, draws));
        Steps.AddFormula("Hypergeometric probability (drawing without replacement)",
            $@"P(X = {k}) = \frac{{\binom{{{marked}}}{{{k}}}\binom{{{total - marked}}}{{{draws - k}}}}}{{\binom{{{total}}}{{{draws}}}}} = {LatexFormatter.Format(p)}",
            rule: "hypergeometric");
        return p;
    }

    /// <summary>
    /// Binomial probability $P(X = k) = \binom{n}{k} p^k (1 - p)^{n - k}$ for $n$ independent trials with success
    /// probability $p$ (Bernoulli scheme).
    /// </summary>
    public static Rational Binomial(int trials, Rational p, int k)
    {
        Check(p, nameof(p));
        if (trials < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(trials));
        }

        var result = k < 0 || k > trials
            ? Rational.Zero
            : new Rational(Combinatorics.BinomialCoefficient(trials, k)) * Rational.Pow(p, k) * Rational.Pow(Rational.One - p, trials - k);
        Steps.AddFormula("Binomial probability (independent draws with replacement)",
            $@"P(X = {k}) = \binom{{{trials}}}{{{k}}} p^{{{k}}} (1-p)^{{{trials - k}}} = {LatexFormatter.Format(result)}", rule: "binomial");
        return result;
    }

    /// <summary>
    /// Several colours without replacement (multivariate hypergeometric): from an urn with <paramref name="counts"/>
    /// balls of each colour, the probability of drawing exactly <paramref name="drawn"/> of each colour is
    /// $\frac{\prod_i \binom{N_i}{k_i}}{\binom{N}{n}}$ with $N = \sum N_i$, $n = \sum k_i$.
    /// </summary>
    public static Rational MultivariateHypergeometric(IReadOnlyList<int> counts, IReadOnlyList<int> drawn)
    {
        if (counts.Count != drawn.Count)
        {
            throw new ArgumentException("One drawn count per colour is required", nameof(drawn));
        }

        if (counts.Any(c => c < 0) || drawn.Any(k => k < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(counts), "Counts must not be negative");
        }

        int total = counts.Sum(), n = drawn.Sum();
        if (n > total)
        {
            throw new ArgumentOutOfRangeException(nameof(drawn), "Cannot draw more balls than the urn holds");
        }

        var favourable = BigInteger.One;
        for (int i = 0; i < counts.Count; i++)
        {
            favourable *= drawn[i] > counts[i] ? BigInteger.Zero : Combinatorics.BinomialCoefficient(counts[i], drawn[i]);
        }

        var p = new Rational(favourable, Combinatorics.BinomialCoefficient(total, n));
        Steps.AddFormula("Multivariate hypergeometric probability",
            $@"\frac{{\prod_i \binom{{N_i}}{{k_i}}}}{{\binom{{{total}}}{{{n}}}}} = {LatexFormatter.Format(p)}", rule: "hypergeometric");
        return p;
    }

    /// <summary>
    /// Several colours with replacement (multinomial): with colour probabilities $p_i$ ($\sum p_i = 1$), the probability
    /// that $n = \sum k_i$ independent draws give $k_i$ balls of colour $i$ is
    /// $\frac{n!}{k_1! \cdots k_r!}\, p_1^{k_1} \cdots p_r^{k_r}$.
    /// </summary>
    public static Rational Multinomial(IReadOnlyList<Rational> probabilities, IReadOnlyList<int> counts)
    {
        if (probabilities.Count != counts.Count)
        {
            throw new ArgumentException("One count per probability is required", nameof(counts));
        }

        foreach (var p in probabilities)
        {
            Check(p, nameof(probabilities));
        }

        if (probabilities.Aggregate(Rational.Zero, (s, p) => s + p) != Rational.One)
        {
            throw new ArgumentException("The probabilities must sum to 1", nameof(probabilities));
        }

        if (counts.Any(k => k < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(counts));
        }

        var result = new Rational(Combinatorics.MultinomialCoefficient(counts.Sum(), counts.ToArray()));
        for (int i = 0; i < counts.Count; i++)
        {
            result *= Rational.Pow(probabilities[i], counts[i]);
        }

        Steps.AddFormula("Multinomial probability",
            $@"\frac{{n!}}{{k_1! \cdots k_r!}}\, p_1^{{k_1}} \cdots p_r^{{k_r}} = {LatexFormatter.Format(result)}", rule: "multinomial");
        return result;
    }

    /// <summary>
    /// Birthday problem: the probability that among <paramref name="people"/> persons with independent, uniformly
    /// distributed birthdays on <paramref name="days"/> days at least two share a birthday,
    /// $1 - \frac{d (d-1) \cdots (d - n + 1)}{d^n}$ (the complement of "all different", counted by ordered samples without and with repetition).
    /// </summary>
    public static Rational SharedBirthday(int people, int days = 365)
    {
        if (people < 0 || days <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(people));
        }

        var allDifferent = people > days
            ? Rational.Zero
            : new Rational(Variations.WithoutRepetition(days, people), Variations.WithRepetition(days, people));
        var p = Rational.One - allDifferent;
        Steps.AddFormula("At least two share a birthday",
            $@"1 - \frac{{V_{{{days}}}^{{{people}}}}}{{{days}^{{{people}}}}} = {LatexFormatter.Format(p)}", rule: "complement");
        return p;
    }

    private static void Check(Rational p, string name)
    {
        if (p < Rational.Zero || p > Rational.One)
        {
            throw new ArgumentOutOfRangeException(name, "A probability must lie in [0, 1]");
        }
    }

    private static void CheckPartition(IReadOnlyList<Rational> priors, IReadOnlyList<Rational> likelihoods)
    {
        if (priors.Count == 0 || priors.Count != likelihoods.Count)
        {
            throw new ArgumentException("One likelihood per hypothesis is required", nameof(likelihoods));
        }

        foreach (var p in priors)
        {
            Check(p, nameof(priors));
        }

        foreach (var p in likelihoods)
        {
            Check(p, nameof(likelihoods));
        }

        if (priors.Aggregate(Rational.Zero, (s, p) => s + p) != Rational.One)
        {
            throw new ArgumentException("The prior probabilities of a partition must sum to 1", nameof(priors));
        }
    }
}

/// <summary>
/// A finite probability space $(\Omega, P)$: finitely many outcomes with exact probabilities summing to $1$. Events are
/// predicates on outcomes; $P(A) = \sum_{\omega \in A} P(\{\omega\})$.
/// </summary>
/// <typeparam name="T">Outcome type (e.g. a tuple for repeated experiments).</typeparam>
public sealed class FiniteProbabilitySpace<T> where T : notnull
{
    private readonly Dictionary<T, Rational> _weights;

    /// <summary>Creates a space from outcome probabilities (non-negative, summing to $1$; equal outcomes are merged).</summary>
    public FiniteProbabilitySpace(IEnumerable<KeyValuePair<T, Rational>> outcomes)
    {
        _weights = new Dictionary<T, Rational>();
        foreach (var (o, p) in outcomes)
        {
            if (p < Rational.Zero)
            {
                throw new ArgumentException("Probabilities must not be negative", nameof(outcomes));
            }

            _weights[o] = _weights.TryGetValue(o, out var q) ? q + p : p;
        }
        if (_weights.Count == 0 || _weights.Values.Aggregate(Rational.Zero, (s, p) => s + p) != Rational.One)
        {
            throw new ArgumentException("The outcome probabilities must sum to 1", nameof(outcomes));
        }
    }

    /// <summary>The Laplace space: every listed outcome has probability $1/\lvert\Omega\rvert$ (duplicates count with multiplicity).</summary>
    public static FiniteProbabilitySpace<T> Uniform(IEnumerable<T> outcomes)
    {
        var list = outcomes.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("The sample space must not be empty", nameof(outcomes));
        }

        var w = new Rational(1, list.Count);
        return new FiniteProbabilitySpace<T>(list.Select(o => new KeyValuePair<T, Rational>(o, w)));
    }

    /// <summary>The outcomes with positive or zero probability.</summary>
    public IReadOnlyDictionary<T, Rational> Outcomes => _weights;

    /// <summary>Probability $P(A)$ of the event <paramref name="event"/>.</summary>
    public Rational P(Func<T, bool> @event)
    {
        var p = _weights.Where(kv => @event(kv.Key)).Aggregate(Rational.Zero, (s, kv) => s + kv.Value);
        Steps.AddFormula("Probability of the event", $@"P(A) = \sum_{{\omega \in A}} P(\{{\omega\}}) = {LatexFormatter.Format(p)}", rule: "additivity");
        return p;
    }

    /// <summary>Conditional probability $P(A \mid B) = P(A \cap B) / P(B)$; throws if $P(B) = 0$.</summary>
    public Rational P(Func<T, bool> @event, Func<T, bool> given)
    {
        var pB = Sum(given);
        if (pB.IsZero)
        {
            throw new ArgumentException("P(A | B) is undefined for P(B) = 0", nameof(given));
        }

        var p = Sum(o => @event(o) && given(o)) / pB;
        Steps.AddFormula("Conditional probability", $@"P(A \mid B) = \frac{{P(A \cap B)}}{{P(B)}} = {LatexFormatter.Format(p)}", rule: "conditional probability");
        return p;
    }

    /// <summary>Whether $P(A \cap B) = P(A)\,P(B)$ (decided exactly).</summary>
    public bool AreIndependent(Func<T, bool> a, Func<T, bool> b) =>
        Probability.AreIndependent(Sum(a), Sum(b), Sum(o => a(o) && b(o)));

    /// <summary>
    /// Mutual independence of events $A_1, \dots, A_k$: $P\bigl(\bigcap_{i \in I} A_i\bigr) = \prod_{i \in I} P(A_i)$
    /// for every index set $I$ with $\lvert I \rvert \ge 2$ ($2^k - k - 1$ conditions; pairwise independence is weaker).
    /// </summary>
    public bool AreMutuallyIndependent(params Func<T, bool>[] events)
    {
        int k = events.Length;
        if (k > 20)
        {
            throw new ArgumentException("At most 20 events are supported", nameof(events));
        }

        var single = events.Select(Sum).ToArray();
        for (int mask = 1; mask < 1 << k; mask++)
        {
            if (BitOperations.PopCount((uint)mask) < 2)
            {
                continue;
            }

            var product = Rational.One;
            for (int i = 0; i < k; i++)
            {
                if ((mask & (1 << i)) != 0)
                {
                    product *= single[i];
                }
            }

            var joint = Sum(o => Enumerable.Range(0, k).All(i => (mask & (1 << i)) == 0 || events[i](o)));
            if (joint != product)
            {
                var indices = string.Join(", ", Enumerable.Range(0, k).Where(i => (mask & (1 << i)) != 0).Select(i => i + 1));
                Steps.AddFormula($"Not mutually independent: condition for events {indices} fails",
                    $@"P\Bigl(\bigcap A_i\Bigr) = {LatexFormatter.Format(joint)} \ne \prod P(A_i) = {LatexFormatter.Format(product)}", rule: "independence");
                return false;
            }
        }
        Steps.Add($"All {(1 << k) - k - 1} product conditions hold: mutually independent", rule: "independence");
        return true;
    }

    /// <summary>Expected value $E[X] = \sum_\omega X(\omega)\,P(\{\omega\})$ of a random variable on the space.</summary>
    public Rational Expectation(Func<T, Rational> randomVariable)
    {
        var e = _weights.Aggregate(Rational.Zero, (s, kv) => s + randomVariable(kv.Key) * kv.Value);
        Steps.AddFormula("Expected value", $@"E[X] = \sum_\omega X(\omega)\,P(\{{\omega\}}) = {LatexFormatter.Format(e)}", rule: "expectation");
        return e;
    }

    /// <summary>Variance $\operatorname{Var}(X) = E[X^2] - (E[X])^2$.</summary>
    public Rational Variance(Func<T, Rational> randomVariable)
    {
        var mean = _weights.Aggregate(Rational.Zero, (s, kv) => s + randomVariable(kv.Key) * kv.Value);
        var second = _weights.Aggregate(Rational.Zero, (s, kv) => { var x = randomVariable(kv.Key); return s + x * x * kv.Value; });
        var v = second - mean * mean;
        Steps.AddFormula("Variance", $@"\operatorname{{Var}}(X) = E[X^2] - (E[X])^2 = {LatexFormatter.Format(v)}", rule: "variance");
        return v;
    }

    /// <summary>
    /// Distribution of a random variable: $P(X = x)$ for every value $x$ taken with positive probability.
    /// </summary>
    public Dictionary<TValue, Rational> Distribution<TValue>(Func<T, TValue> randomVariable) where TValue : notnull
    {
        var d = new Dictionary<TValue, Rational>();
        foreach (var (o, p) in _weights)
        {
            if (p.IsZero)
            {
                continue;
            }

            var x = randomVariable(o);
            d[x] = d.TryGetValue(x, out var q) ? q + p : p;
        }
        return d;
    }

    /// <summary>
    /// Product space of two independent experiments: outcome $(\omega_1, \omega_2)$ has probability
    /// $P_1(\{\omega_1\})\,P_2(\{\omega_2\})$.
    /// </summary>
    public FiniteProbabilitySpace<(T, TOther)> Product<TOther>(FiniteProbabilitySpace<TOther> other) where TOther : notnull =>
        new(_weights.SelectMany(a => other._weights,
            (a, b) => new KeyValuePair<(T, TOther), Rational>((a.Key, b.Key), a.Value * b.Value)));

    private Rational Sum(Func<T, bool> @event) =>
        _weights.Where(kv => @event(kv.Key)).Aggregate(Rational.Zero, (s, kv) => s + kv.Value);
}
