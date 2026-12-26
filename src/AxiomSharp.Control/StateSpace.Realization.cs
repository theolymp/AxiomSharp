using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>
/// The Kalman decomposition of a state-space model: $x = T\hat x$ with $\hat x$ split into four groups in this order: controllable and
/// observable, controllable and unobservable, uncontrollable and observable, uncontrollable and unobservable.
/// </summary>
/// <param name="T">The invertible matrix whose columns are the new basis.</param>
/// <param name="System">The model in the new coordinates, $(T^{-1}AT, T^{-1}B, CT, D)$.</param>
/// <param name="ControllableObservable">The number of controllable and observable states, the order of a minimal realization.</param>
/// <param name="ControllableUnobservable">The number of controllable states that do not reach the output.</param>
/// <param name="UncontrollableObservable">The number of observable states that the input does not reach.</param>
/// <param name="UncontrollableUnobservable">The number of states with neither property.</param>
public sealed record KalmanDecomposition(
    Matrix T, StateSpace System, int ControllableObservable, int ControllableUnobservable, int UncontrollableObservable, int UncontrollableUnobservable);

public sealed partial class StateSpace
{
    /// <summary>The largest number of states for realizations and transfer matrices.</summary>
    internal const int RealizationLimit = 32;

    /// <summary>
    /// Splits the states by controllability and observability (Kalman decomposition), exact for rational matrices. The controllable subspace
    /// $\mathcal R$ is spanned by the columns of $(B, AB, A^2B, \dots)$, the unobservable subspace $\mathcal N$ is the kernel of the rows
    /// $C, CA, CA^2, \dots$; the basis extends $\mathcal R\cap\mathcal N$ first to $\mathcal R$, then to $\mathcal R+\mathcal N$ and to the whole space.
    /// </summary>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    public KalmanDecomposition KalmanDecomposition()
    {
        RMat.CheckSize(States, "A", RealizationLimit);
        int n = States;
        var a = ToRational(A); var b = ToRational(B); var c = ToRational(C);
        var reachable = Krylov(a, Rows(RMat.Transpose(b)));
        var observed = Krylov(RMat.Transpose(a), Rows(c));

        // the intersection: combinations of the reachable basis that every observed row maps to zero
        var both = Kernel([.. observed.Select(w => reachable.Select(r => Dot(w, r)).ToArray())], reachable.Count)
            .Select(k => Combine(k, reachable, n)).ToList();
        var hidden = Kernel(observed, n);

        var span = new Echelon();
        foreach (var v in both)
        {
            span.Add(v);
        }

        var visible = reachable.Where(span.Add).ToList();
        var neither = hidden.Where(span.Add).ToList();
        var outside = Rows(RMat.Identity(n)).Where(span.Add).ToList();

        List<Rational[]> basis = [.. visible, .. both, .. outside, .. neither];
        var t = new Rational[n, n];
        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < n; i++)
            {
                t[i, j] = basis[j][i];
            }
        }

        var inverse = RMat.Inverse(t)!;
        var system = new StateSpace(
            RMat.ToMatrix(RMat.Mul(RMat.Mul(inverse, a), t)), RMat.ToMatrix(RMat.Mul(inverse, b)), RMat.ToMatrix(RMat.Mul(c, t)), D);
        Steps.Add($"Kalman decomposition: {visible.Count} controllable and observable, {both.Count} controllable and unobservable, "
            + $"{outside.Count} uncontrollable and observable, {neither.Count} neither");
        return new(RMat.ToMatrix(t), system, visible.Count, both.Count, outside.Count, neither.Count);
    }

    /// <summary>
    /// A minimal realization: the controllable and observable part of <see cref="KalmanDecomposition()"/>. It has the same transfer matrix with the
    /// fewest states; the modes that are left out can still be unstable, see <see cref="Poles"/> of the full model.
    /// A model that is already minimal is returned unchanged.
    /// </summary>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The transfer matrix is constant (a model without states).</exception>
    public StateSpace MinimalRealization()
    {
        var parts = KalmanDecomposition();
        int k = parts.ControllableObservable;
        if (k == States)
        {
            return this;
        }

        if (k == 0)
        {
            throw new NotSupportedException("A static gain has no states.");
        }

        var (a, b, c) = (ToRational(parts.System.A), ToRational(parts.System.B), ToRational(parts.System.C));
        return new StateSpace(RMat.ToMatrix(Corner(a, k, k)), RMat.ToMatrix(Corner(b, k, Inputs)), RMat.ToMatrix(Corner(c, Outputs, k)), D);
    }

    private static Rational[,] Corner(Rational[,] m, int rows, int columns)
    {
        var r = new Rational[rows, columns];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                r[i, j] = m[i, j];
            }
        }

        return r;
    }

    private static List<Rational[]> Rows(Rational[,] m) =>
        [.. Enumerable.Range(0, m.GetLength(0)).Select(i => Enumerable.Range(0, m.GetLength(1)).Select(j => m[i, j]).ToArray())];

    private static Rational Dot(Rational[] x, Rational[] y)
    {
        var sum = Rational.Zero;
        for (int i = 0; i < x.Length; i++)
        {
            if (!x[i].IsZero && !y[i].IsZero)
            {
                sum += x[i] * y[i];
            }
        }

        return sum;
    }

    private static Rational[] Combine(Rational[] weights, List<Rational[]> vectors, int n) =>
        [.. Enumerable.Range(0, n).Select(i => Dot(weights, [.. vectors.Select(v => v[i])]))];

    // The reduced basis of the smallest subspace that contains the start vectors and is mapped into itself by a.
    private static List<Rational[]> Krylov(Rational[,] a, List<Rational[]> start)
    {
        var rows = Rows(a);
        var span = new Echelon();
        var queue = new Queue<Rational[]>(start);
        while (queue.TryDequeue(out var v))
        {
            // the reduced vector spans the same new direction and keeps the entries small
            if (span.Reduce(v) is { } r)
            {
                span.Insert(r);
                queue.Enqueue([.. rows.Select(row => Dot(row, r))]);
            }
        }

        return span.Basis;
    }

    // A basis of the vectors x of length n with row * x = 0 for every row.
    private static List<Rational[]> Kernel(List<Rational[]> rows, int n)
    {
        var span = new Echelon();
        foreach (var row in rows)
        {
            span.Add(row);
        }

        var result = new List<Rational[]>();
        for (int free = 0; free < n; free++)
        {
            if (span.HasPivot(free))
            {
                continue;
            }

            var x = new Rational[n];
            x[free] = Rational.One;
            foreach (var (pivot, row) in span.Pivots)
            {
                x[pivot] = -row[free];
            }

            result.Add(x);
        }

        return result;
    }

    // A subspace as the rows of its reduced echelon form, keyed by pivot column.
    private sealed class Echelon
    {
        private readonly SortedDictionary<int, Rational[]> _rows = [];

        public IEnumerable<KeyValuePair<int, Rational[]>> Pivots => _rows;

        public List<Rational[]> Basis => [.. _rows.Values];

        public bool HasPivot(int column) => _rows.ContainsKey(column);

        // The part of v outside the subspace with leading entry 1, or null when v lies in it.
        public Rational[]? Reduce(Rational[] v)
        {
            var r = (Rational[])v.Clone();
            foreach (var (pivot, row) in _rows)
            {
                Eliminate(r, row, pivot);
            }

            int lead = Array.FindIndex(r, x => !x.IsZero);
            if (lead < 0)
            {
                return null;
            }

            var scale = Rational.One / r[lead];
            for (int i = lead; i < r.Length; i++)
            {
                r[i] *= scale;
            }

            return r;
        }

        // Takes a vector from Reduce.
        public void Insert(Rational[] r)
        {
            int lead = Array.FindIndex(r, x => !x.IsZero);
            foreach (var row in _rows.Values)
            {
                Eliminate(row, r, lead);
            }

            _rows.Add(lead, (Rational[])r.Clone());
        }

        public bool Add(Rational[] v)
        {
            if (Reduce(v) is not { } r)
            {
                return false;
            }

            Insert(r);
            return true;
        }

        private static void Eliminate(Rational[] target, Rational[] row, int pivot)
        {
            var f = target[pivot];
            if (f.IsZero)
            {
                return;
            }

            for (int i = pivot; i < target.Length; i++)
            {
                if (!row[i].IsZero)
                {
                    target[i] -= f * row[i];
                }
            }
        }
    }
}
