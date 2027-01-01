using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>A most probable state path of a hidden Markov model.</summary>
/// <param name="Path">One state path of maximal probability (the one with the smallest states, compared from the end).</param>
/// <param name="Probability">The joint probability of that path and the observations.</param>
/// <param name="PathCount">The number of paths with exactly this probability; more than 1 means a tie.</param>
public sealed partial record ViterbiResult(IReadOnlyList<int> Path, Rational Probability, BigInteger PathCount)
{
    /// <summary>True if no other path is as probable.</summary>
    public bool IsUnique => PathCount.IsOne;
}

/// <summary>
/// A hidden Markov model with finitely many states and observation symbols and exact rational probabilities: initial
/// distribution $\pi$, transition matrix $A$ and emission matrix $B$. Observations are symbol indices.
/// </summary>
/// <remarks>Probabilities are not rescaled, so the numbers grow with the length, which is limited to <see cref="MaxLength"/>.</remarks>
public sealed class HiddenMarkovModel
{
    /// <summary>The longest observation sequence.</summary>
    public const int MaxLength = 1000;

    private readonly Rational[] _initial;
    private readonly Rational[][] _transition;
    private readonly Rational[][] _emission;

    /// <summary>Creates the model; <paramref name="transition"/> is states by states, <paramref name="emission"/> states by symbols.</summary>
    public HiddenMarkovModel(IReadOnlyList<Rational> initial, Rational[,] transition, Rational[,] emission)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(transition);
        ArgumentNullException.ThrowIfNull(emission);
        _initial = ProbabilityVector.Validate(initial, nameof(initial));
        int n = _initial.Length;
        if (transition.GetLength(0) != n || transition.GetLength(1) != n || emission.GetLength(0) != n)
        {
            throw new ArgumentException("The matrices need one row per state.");
        }

        _transition = Rows(transition, nameof(transition));
        _emission = Rows(emission, nameof(emission));
    }

    /// <summary>The number of hidden states.</summary>
    public int States => _initial.Length;

    /// <summary>The number of observation symbols.</summary>
    public int Symbols => _emission[0].Length;

    /// <summary>The initial distribution $\pi$.</summary>
    public IReadOnlyList<Rational> Initial => [.. _initial];

    /// <summary>The transition matrix $A$.</summary>
    public Rational[,] Transition => Matrix(_transition);

    /// <summary>The emission matrix $B$.</summary>
    public Rational[,] Emission => Matrix(_emission);

    /// <summary>The forward probabilities $\alpha_t(i) = P(o_1 \dots o_t, s_t = i)$, indexed <c>[t][i]</c>.</summary>
    public Rational[][] Forward(IReadOnlyList<int> observations)
    {
        Check(observations);
        var alpha = new Rational[observations.Count][];
        for (int t = 0; t < observations.Count; t++)
        {
            alpha[t] = new Rational[States];
            for (int i = 0; i < States; i++)
            {
                var reach = t == 0 ? _initial[i] : Rational.Zero;
                for (int h = 0; t > 0 && h < States; h++)
                {
                    reach += alpha[t - 1][h] * _transition[h][i];
                }

                alpha[t][i] = reach * _emission[i][observations[t]];
            }
        }

        return alpha;
    }

    /// <summary>The backward probabilities $\beta_t(i) = P(o_{t+1} \dots o_T \mid s_t = i)$, indexed <c>[t][i]</c>.</summary>
    public Rational[][] Backward(IReadOnlyList<int> observations)
    {
        Check(observations);
        var beta = new Rational[observations.Count][];
        beta[^1] = [.. Enumerable.Repeat(Rational.One, States)];
        for (int t = observations.Count - 2; t >= 0; t--)
        {
            beta[t] = new Rational[States];
            for (int i = 0; i < States; i++)
            {
                for (int j = 0; j < States; j++)
                {
                    beta[t][i] += _transition[i][j] * _emission[j][observations[t + 1]] * beta[t + 1][j];
                }
            }
        }

        return beta;
    }

    /// <summary>The probability $P(o_1 \dots o_T)$ of the observations.</summary>
    public Rational Likelihood(IReadOnlyList<int> observations) => Sum(Forward(observations)[^1]);

    /// <summary>The smoothed probabilities $\gamma_t(i) = P(s_t = i \mid o_1 \dots o_T)$, indexed <c>[t][i]</c>.</summary>
    /// <exception cref="InvalidOperationException">The observations have probability 0.</exception>
    public Rational[][] Smooth(IReadOnlyList<int> observations)
    {
        var alpha = Forward(observations);
        var beta = Backward(observations);
        var total = Possible(Sum(alpha[^1]));
        return [.. alpha.Select((row, t) => row.Select((a, i) => a * beta[t][i] / total).ToArray())];
    }

    /// <summary>The most probable state path (Viterbi), with the number of equally probable paths.</summary>
    /// <exception cref="InvalidOperationException">The observations have probability 0.</exception>
    public ViterbiResult Viterbi(IReadOnlyList<int> observations)
    {
        Check(observations);
        int length = observations.Count;
        var best = Enumerable.Range(0, States).Select(i => _initial[i] * _emission[i][observations[0]]).ToArray();
        var count = Enumerable.Repeat(BigInteger.One, States).ToArray();
        var from = new int[length][];
        for (int t = 1; t < length; t++)
        {
            from[t] = new int[States];
            var next = new Rational[States];
            var ways = new BigInteger[States];
            for (int i = 0; i < States; i++)
            {
                for (int h = 0; h < States; h++)
                {
                    var value = best[h] * _transition[h][i] * _emission[i][observations[t]];
                    if (value > next[i])
                    {
                        (next[i], ways[i], from[t][i]) = (value, count[h], h);
                    }
                    else if (value == next[i] && !value.IsZero)
                    {
                        ways[i] += count[h];
                    }
                }
            }

            (best, count) = (next, ways);
        }

        var max = best.Max();
        Possible(max);
        int state = Array.FindIndex(best, v => v == max);
        BigInteger paths = 0;
        for (int i = 0; i < States; i++)
        {
            if (best[i] == max)
            {
                paths += count[i];
            }
        }

        var path = new int[length];
        for (int t = length - 1; t >= 0; t--)
        {
            path[t] = state;
            if (t > 0)
            {
                state = from[t][state];
            }
        }

        return new ViterbiResult(path, max, paths);
    }

    /// <summary>
    /// One Baum-Welch (expectation-maximisation) step on a single observation sequence: the new probabilities are the expected
    /// relative frequencies under the current model. It never decreases the likelihood. A state that is never expected to be
    /// visited (or, for transitions, left) keeps its old row.
    /// </summary>
    /// <exception cref="InvalidOperationException">The observations have probability 0.</exception>
    public HiddenMarkovModel BaumWelchStep(IReadOnlyList<int> observations)
    {
        var alpha = Forward(observations);
        var beta = Backward(observations);
        var total = Possible(Sum(alpha[^1]));
        int length = observations.Count;
        var transition = new Rational[States, States];
        var emission = new Rational[States, Symbols];
        var initial = new Rational[States];
        for (int i = 0; i < States; i++)
        {
            initial[i] = alpha[0][i] * beta[0][i] / total;
            var expected = new Rational[States];
            var emitted = new Rational[Symbols];
            for (int t = 0; t < length; t++)
            {
                emitted[observations[t]] += alpha[t][i] * beta[t][i];
                for (int j = 0; t < length - 1 && j < States; j++)
                {
                    expected[j] += alpha[t][i] * _transition[i][j] * _emission[j][observations[t + 1]] * beta[t + 1][j];
                }
            }

            var left = Sum(expected);
            var visits = Sum(emitted);
            for (int j = 0; j < States; j++)
            {
                transition[i, j] = left.IsZero ? _transition[i][j] : expected[j] / left;
            }

            for (int k = 0; k < Symbols; k++)
            {
                emission[i, k] = visits.IsZero ? _emission[i][k] : emitted[k] / visits;
            }
        }

        return new HiddenMarkovModel(initial, transition, emission);
    }

    private static Rational Sum(Rational[] values) => values.Aggregate(Rational.Zero, (a, b) => a + b);

    private static Rational Possible(Rational probability)
        => probability.IsZero ? throw new InvalidOperationException("The observations have probability 0 in this model.") : probability;

    private void Check(IReadOnlyList<int> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        if (observations.Count is 0 or > MaxLength || observations.Any(o => o < 0 || o >= Symbols))
        {
            throw new ArgumentException($"1 to {MaxLength} symbols from 0 to {Symbols - 1} are required.", nameof(observations));
        }
    }

    private static Rational[][] Rows(Rational[,] matrix, string name)
        => [.. Enumerable.Range(0, matrix.GetLength(0)).Select(i =>
            ProbabilityVector.Validate(Enumerable.Range(0, matrix.GetLength(1)).Select(j => matrix[i, j]), name))];

    private static Rational[,] Matrix(Rational[][] rows)
    {
        var m = new Rational[rows.Length, rows[0].Length];
        for (int i = 0; i < rows.Length; i++)
        {
            for (int j = 0; j < rows[0].Length; j++)
            {
                m[i, j] = rows[i][j];
            }
        }

        return m;
    }
}
