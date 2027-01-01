using System.Numerics;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Statistics;

/// <summary>A communicating class of a finite Markov chain.</summary>
/// <param name="States">The states (indices, ascending) that reach each other.</param>
/// <param name="IsRecurrent">Whether the class is closed: its states are recurrent, otherwise transient.</param>
/// <param name="Period">The period of the states; <c>null</c> for a state that can never return (no cycle).</param>
public sealed partial record MarkovClass(IReadOnlyList<int> States, bool IsRecurrent, int? Period);

/// <summary>Where a chain started in a transient state ends up.</summary>
/// <param name="TransientStates">The transient states (rows of <see cref="Probabilities"/>).</param>
/// <param name="RecurrentClasses">The closed classes (columns of <see cref="Probabilities"/>).</param>
/// <param name="Probabilities">Probability of being absorbed by class $j$ from the $i$-th transient state.</param>
public sealed partial record AbsorptionResult(IReadOnlyList<int> TransientStates, IReadOnlyList<IReadOnlyList<int>> RecurrentClasses, Rational[,] Probabilities);

// the directed graph of a chain and the exact linear systems on it
internal static class ChainGraph
{
    public static bool[][] Reachability(Rational[,] m)
    {
        int n = m.GetLength(0);
        var reach = new bool[n][];
        for (int s = 0; s < n; s++)
        {
            reach[s] = new bool[n];
            reach[s][s] = true;
            var queue = new Queue<int>([s]);
            while (queue.Count > 0)
            {
                int u = queue.Dequeue();
                for (int v = 0; v < n; v++)
                {
                    if (u != v && !m[u, v].IsZero && !reach[s][v])
                    {
                        reach[s][v] = true;
                        queue.Enqueue(v);
                    }
                }
            }
        }

        return reach;
    }

    public static List<(List<int> States, bool Closed)> Classes(Rational[,] m)
    {
        int n = m.GetLength(0);
        var reach = Reachability(m);
        var done = new bool[n];
        var result = new List<(List<int>, bool)>();
        for (int s = 0; s < n; s++)
        {
            if (done[s])
            {
                continue;
            }

            var states = Enumerable.Range(0, n).Where(v => reach[s][v] && reach[v][s]).ToList();
            foreach (var v in states)
            {
                done[v] = true;
            }

            bool closed = states.TrueForAll(u => Enumerable.Range(0, n).All(v => m[u, v].IsZero || states.Contains(v)));
            result.Add((states, closed));
        }

        return result;
    }

    // solves a non-singular system A x = b (several right-hand sides) exactly
    public static Rational[,] Solve(Rational[,] a, Rational[,] b)
    {
        int n = b.GetLength(0), m = b.GetLength(1);
        var result = new Rational[n, m];
        if (n == 0 || m == 0)
        {
            return result;
        }

        var inverse = new Matrix<Rational>(a).Inverse();
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                var sum = Rational.Zero;
                for (int k = 0; k < n; k++)
                {
                    sum += inverse[i, k] * b[k, j];
                }

                result[i, j] = sum;
            }
        }

        return result;
    }

    // pi * B = 0 with sum pi = 1 on a closed class, B = P - I or the generator
    public static Rational[] Stationary(Rational[,] balance, IReadOnlyList<int> states, int n)
    {
        int m = states.Count;
        var a = new Rational[m, m];
        var b = new Rational[m, 1];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < m; j++)
            {
                // the last balance equation is redundant and replaced by the normalisation
                a[i, j] = i == m - 1 ? Rational.One : balance[states[j], states[i]];
            }

            b[i, 0] = i == m - 1 ? Rational.One : Rational.Zero;
        }

        var x = Solve(a, b);
        var result = new Rational[n];
        for (int i = 0; i < m; i++)
        {
            result[states[i]] = x[i, 0];
        }

        return result;
    }
}

/// <summary>
/// A finite Markov chain in discrete time with a rational transition matrix $P$ ($P_{ij}$ is the probability of the step
/// $i\to j$). Every result is exact.
/// </summary>
public sealed class MarkovChain
{
    private readonly Rational[,] _p;
    private IReadOnlyList<MarkovClass>? _classes;

    /// <summary>Creates a chain. The matrix must be square, non-negative and every row must sum to $1$.</summary>
    public MarkovChain(Rational[,] transition)
    {
        ArgumentNullException.ThrowIfNull(transition);
        int n = transition.GetLength(0);
        if (n == 0 || transition.GetLength(1) != n)
        {
            throw new ArgumentException("The transition matrix must be square and non-empty", nameof(transition));
        }

        for (int i = 0; i < n; i++)
        {
            ProbabilityVector.Validate(Enumerable.Range(0, n).Select(j => transition[i, j]), nameof(transition));
        }

        _p = (Rational[,])transition.Clone();
    }

    /// <summary>Number of states.</summary>
    public int States => _p.GetLength(0);

    /// <summary>The one-step probability $P_{ij}$.</summary>
    public Rational this[int from, int to] => _p[from, to];

    private void CheckState(int state)
    {
        if (state < 0 || state >= States)
        {
            throw new ArgumentOutOfRangeException(nameof(state), $"States are 0 .. {States - 1}.");
        }
    }

    /// <summary>The $n$-step transition matrix $P^n$ (repeated squaring).</summary>
    public Rational[,] TransitionProbabilities(int steps)
    {
        if (steps < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(steps), "The number of steps must not be negative.");
        }

        int n = States;
        var identity = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            identity[i, i] = Rational.One;
        }

        var result = new Matrix<Rational>(identity);
        var square = new Matrix<Rational>(_p);
        for (int k = steps; k > 0; k >>= 1)
        {
            if ((k & 1) != 0)
            {
                result *= square;
            }

            if (k > 1)
            {
                square *= square;
            }
        }

        var a = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = result[i, j];
            }
        }

        return a;
    }

    /// <summary>The distribution after <paramref name="steps"/> steps from the distribution <paramref name="initial"/>.</summary>
    public IReadOnlyList<Rational> DistributionAfter(IReadOnlyList<Rational> initial, int steps)
    {
        if (initial.Count != States)
        {
            throw new ArgumentException($"Expected {States} initial probabilities", nameof(initial));
        }

        ProbabilityVector.Validate(initial, nameof(initial));
        var p = TransitionProbabilities(steps);
        return [.. Enumerable.Range(0, States).Select(j => Enumerable.Range(0, States).Aggregate(Rational.Zero, (sum, i) => sum + initial[i] * p[i, j]))];
    }

    /// <summary>The communicating classes, ordered by their smallest state.</summary>
    public IReadOnlyList<MarkovClass> Classes
        => _classes ??= [.. ChainGraph.Classes(_p).Select(c => new MarkovClass(c.States, c.Closed, PeriodOf(c.States)))];

    // gcd of level(u) + 1 - level(v) over the edges of the class, levels from a breadth-first search
    private int? PeriodOf(List<int> states)
    {
        var level = new Dictionary<int, int> { [states[0]] = 0 };
        var queue = new Queue<int>([states[0]]);
        int period = 0;
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            foreach (var v in states)
            {
                if (_p[u, v].IsZero)
                {
                    continue;
                }

                if (level.TryGetValue(v, out var l))
                {
                    period = (int)BigInteger.GreatestCommonDivisor(period, level[u] + 1 - l);
                }
                else
                {
                    level[v] = level[u] + 1;
                    queue.Enqueue(v);
                }
            }
        }

        return period == 0 ? null : period;
    }

    /// <summary>The class of a state.</summary>
    public MarkovClass ClassOf(int state)
    {
        CheckState(state);
        return Classes.First(c => c.States.Contains(state));
    }

    /// <summary>The recurrent states.</summary>
    public IReadOnlyList<int> RecurrentStates => [.. Classes.Where(c => c.IsRecurrent).SelectMany(c => c.States).Order()];

    /// <summary>The transient states.</summary>
    public IReadOnlyList<int> TransientStates => [.. Classes.Where(c => !c.IsRecurrent).SelectMany(c => c.States).Order()];

    /// <summary>Whether all states communicate.</summary>
    public bool IsIrreducible => Classes.Count == 1;

    /// <summary>
    /// One stationary distribution per recurrent class (supported on that class). Every stationary distribution
    /// $\pi=\pi P$ is a convex combination of them; it is unique if and only if there is one recurrent class.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<Rational>> StationaryDistributions
    {
        get
        {
            int n = States;
            var balance = (Rational[,])_p.Clone();
            for (int i = 0; i < n; i++)
            {
                balance[i, i] -= Rational.One;
            }

            return [.. Classes.Where(c => c.IsRecurrent).Select(c => (IReadOnlyList<Rational>)ChainGraph.Stationary(balance, c.States, n))];
        }
    }

    // I - Q restricted to the given states
    private Rational[,] Fundamental(IReadOnlyList<int> states)
    {
        var a = new Rational[states.Count, states.Count];
        for (int i = 0; i < states.Count; i++)
        {
            for (int j = 0; j < states.Count; j++)
            {
                a[i, j] = (i == j ? Rational.One : Rational.Zero) - _p[states[i], states[j]];
            }
        }

        return a;
    }

    /// <summary>For every transient state the probability of ending in each recurrent class, from $(I-Q)B=R$.</summary>
    public AbsorptionResult AbsorptionProbabilities()
    {
        var transient = TransientStates;
        var closed = Classes.Where(c => c.IsRecurrent).Select(c => c.States).ToList();
        var r = new Rational[transient.Count, closed.Count];
        for (int i = 0; i < transient.Count; i++)
        {
            for (int j = 0; j < closed.Count; j++)
            {
                foreach (var state in closed[j])
                {
                    r[i, j] += _p[transient[i], state];
                }
            }
        }

        return new AbsorptionResult(transient, closed, ChainGraph.Solve(Fundamental(transient), r));
    }

    /// <summary>
    /// Expected number of steps until the chain first is in a recurrent state, for every start state ($0$ for recurrent
    /// states), from $(I-Q)t=1$.
    /// </summary>
    public IReadOnlyList<Rational> ExpectedAbsorptionTimes()
    {
        var recurrent = RecurrentStates;
        return [.. ExpectedHittingTimes([.. recurrent]).Select(t => t!.Value)];
    }

    private bool[] Targets(int[] targets)
    {
        if (targets.Length == 0)
        {
            throw new ArgumentException("At least one target state is needed", nameof(targets));
        }

        var mark = new bool[States];
        foreach (var t in targets)
        {
            CheckState(t);
            mark[t] = true;
        }

        return mark;
    }

    /// <summary>
    /// Probability of ever being in one of the <paramref name="targets"/> (at time $\ge 0$), for every start state: the
    /// minimal non-negative solution of $h_i=\sum_j P_{ij}h_j$ with $h=1$ on the targets.
    /// </summary>
    public IReadOnlyList<Rational> HittingProbabilities(params int[] targets)
    {
        var target = Targets(targets);
        int n = States;
        // states that reach the target set
        var can = (bool[])target.Clone();
        for (bool changed = true; changed;)
        {
            changed = false;
            for (int i = 0; i < n; i++)
            {
                if (!can[i] && Enumerable.Range(0, n).Any(j => !_p[i, j].IsZero && can[j]))
                {
                    can[i] = changed = true;
                }
            }
        }

        var unknown = Enumerable.Range(0, n).Where(i => can[i] && !target[i]).ToList();
        var b = new Rational[unknown.Count, 1];
        for (int i = 0; i < unknown.Count; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (target[j])
                {
                    b[i, 0] += _p[unknown[i], j];
                }
            }
        }

        var x = ChainGraph.Solve(Fundamental(unknown), b);
        var result = new Rational[n];
        for (int i = 0; i < n; i++)
        {
            result[i] = target[i] ? Rational.One : Rational.Zero;
        }

        for (int i = 0; i < unknown.Count; i++)
        {
            result[unknown[i]] = x[i, 0];
        }

        return result;
    }

    /// <summary>
    /// Expected number of steps until the first visit of the <paramref name="targets"/> ($0$ on the targets);
    /// <c>null</c> where it is infinite, because the targets are missed with positive probability.
    /// </summary>
    public IReadOnlyList<Rational?> ExpectedHittingTimes(params int[] targets)
    {
        var target = Targets(targets);
        var h = HittingProbabilities(targets);
        var unknown = Enumerable.Range(0, States).Where(i => !target[i] && h[i].IsOne).ToList();
        var ones = new Rational[unknown.Count, 1];
        for (int i = 0; i < unknown.Count; i++)
        {
            ones[i, 0] = Rational.One;
        }

        var x = ChainGraph.Solve(Fundamental(unknown), ones);
        var result = new Rational?[States];
        for (int i = 0; i < States; i++)
        {
            result[i] = target[i] ? Rational.Zero : null;
        }

        for (int i = 0; i < unknown.Count; i++)
        {
            result[unknown[i]] = x[i, 0];
        }

        return result;
    }

    /// <summary>Expected return time $1/\pi_i$ of a recurrent state; <c>null</c> for a transient state (infinite).</summary>
    public Rational? MeanReturnTime(int state)
    {
        CheckState(state);
        var c = ClassOf(state);
        if (!c.IsRecurrent)
        {
            return null;
        }

        var pi = StationaryDistributions[Classes.Where(k => k.IsRecurrent).ToList().IndexOf(c)];
        return Rational.One / pi[state];
    }
}
