namespace AxiomSharp.Statistics;

/// <summary>
/// A finite Markov chain in continuous time with a rational generator matrix $Q$: $Q_{ij}\ge 0$ is the rate of the jump
/// $i\to j$ and every row sums to $0$. Every result is exact.
/// </summary>
public sealed class ContinuousTimeMarkovChain
{
    private readonly Rational[,] _q;

    /// <summary>Creates a chain from its generator.</summary>
    public ContinuousTimeMarkovChain(Rational[,] generator)
    {
        ArgumentNullException.ThrowIfNull(generator);
        int n = generator.GetLength(0);
        if (n == 0 || generator.GetLength(1) != n)
        {
            throw new ArgumentException("The generator must be square and non-empty", nameof(generator));
        }

        for (int i = 0; i < n; i++)
        {
            var sum = Rational.Zero;
            for (int j = 0; j < n; j++)
            {
                if (i != j && generator[i, j].IsNegative)
                {
                    throw new ArgumentException("Jump rates must not be negative", nameof(generator));
                }

                sum += generator[i, j];
            }

            if (!sum.IsZero)
            {
                throw new ArgumentException($"Row {i} of a generator must sum to 0, not {sum}", nameof(generator));
            }
        }

        _q = (Rational[,])generator.Clone();
    }

    /// <summary>
    /// The birth-death chain on $0,\dots,n$ with <paramref name="births"/>[$k$] the rate $k\to k+1$ and
    /// <paramref name="deaths"/>[$k$] the rate $k+1\to k$.
    /// </summary>
    public static ContinuousTimeMarkovChain BirthDeath(IReadOnlyList<Rational> births, IReadOnlyList<Rational> deaths)
    {
        if (births.Count != deaths.Count)
        {
            throw new ArgumentException("One birth and one death rate per step are needed", nameof(deaths));
        }

        int n = births.Count + 1;
        var q = new Rational[n, n];
        for (int k = 0; k + 1 < n; k++)
        {
            q[k, k + 1] = births[k];
            q[k + 1, k] = deaths[k];
            q[k, k] -= births[k];
            q[k + 1, k + 1] -= deaths[k];
        }

        return new ContinuousTimeMarkovChain(q);
    }

    /// <summary>Number of states.</summary>
    public int States => _q.GetLength(0);

    /// <summary>The generator entry $Q_{ij}$.</summary>
    public Rational this[int from, int to] => _q[from, to];

    /// <summary>
    /// The embedded jump chain: $P_{ij}=Q_{ij}/(-Q_{ii})$; a state without outgoing rate is absorbing. Its classes and
    /// hitting probabilities are those of the continuous chain.
    /// </summary>
    public MarkovChain EmbeddedChain
    {
        get
        {
            int n = States;
            var p = new Rational[n, n];
            for (int i = 0; i < n; i++)
            {
                var rate = -_q[i, i];
                for (int j = 0; j < n; j++)
                {
                    p[i, j] = rate.IsZero ? (i == j ? Rational.One : Rational.Zero) : (i == j ? Rational.Zero : _q[i, j] / rate);
                }
            }

            return new MarkovChain(p);
        }
    }

    /// <summary>One stationary distribution $\pi Q=0$ per recurrent class; all others are their convex combinations.</summary>
    public IReadOnlyList<IReadOnlyList<Rational>> StationaryDistributions
        => [.. ChainGraph.Classes(_q).Where(c => c.Closed).Select(c => (IReadOnlyList<Rational>)ChainGraph.Stationary(_q, c.States, States))];

    /// <summary>
    /// Expected time until the first visit of the <paramref name="targets"/> ($0$ on the targets); <c>null</c> where it
    /// is infinite.
    /// </summary>
    public IReadOnlyList<Rational?> ExpectedHittingTimes(params int[] targets)
    {
        var probabilities = EmbeddedChain.HittingProbabilities(targets);
        var unknown = Enumerable.Range(0, States).Where(i => !targets.Contains(i) && probabilities[i].IsOne).ToList();
        var a = new Rational[unknown.Count, unknown.Count];
        var b = new Rational[unknown.Count, 1];
        for (int i = 0; i < unknown.Count; i++)
        {
            for (int j = 0; j < unknown.Count; j++)
            {
                a[i, j] = -_q[unknown[i], unknown[j]];
            }

            b[i, 0] = Rational.One;
        }

        var x = ChainGraph.Solve(a, b);
        var result = new Rational?[States];
        for (int i = 0; i < States; i++)
        {
            result[i] = targets.Contains(i) ? Rational.Zero : null;
        }

        for (int i = 0; i < unknown.Count; i++)
        {
            result[unknown[i]] = x[i, 0];
        }

        return result;
    }
}
