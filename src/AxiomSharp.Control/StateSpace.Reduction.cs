using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class StateSpace
{
    /// <summary>
    /// Splits the model exactly into the parallel connection of a stable part (all eigenvalues in the open left half-plane) and the rest
    /// (integrators, unstable modes), by the invariant subspaces $\ker p_s(A)$ and $\ker p_r(A)$ of the two factors $p_s p_r$ of the
    /// characteristic polynomial over $\mathbb{Q}$. An irreducible factor with any root outside the open left half-plane belongs to the rest.
    /// The feedthrough $D$ stays with the stable part; without a stable part it is in the rest.
    /// </summary>
    /// <returns>The parts; a part without states is <c>null</c>.</returns>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    public (StateSpace? Stable, StateSpace? NotStable) AdditiveDecomposition() => Decompose(discrete: false);

    internal (StateSpace? Stable, StateSpace? NotStable) Decompose(bool discrete)
    {
        RMat.CheckSize(States, "A", RealizationLimit);
        var a = ToRational(A); var b = ToRational(B); var c = ToRational(C);
        var (good, bad) = TransferFunction.FactorSplit(RMat.CharPoly(a), f =>
        {
            var test = new TransferFunction(Core.Algebra.Polynomial.Of(Rational.One), f);
            return discrete ? new DiscreteTransferFunction(test.Numerator, test.Denominator, Rational.One).IsStable : test.IsStable;
        });
        if (bad.Degree == 0)
        {
            return (this, null);
        }

        if (good.Degree == 0)
        {
            return (null, this);
        }

        List<Rational[]> basis = [.. Kernel(Rows(Evaluate(good, a)), States), .. Kernel(Rows(Evaluate(bad, a)), States)];
        var t = RMat.Transpose(FromRows(basis, States));
        var inverse = RMat.Inverse(t)!;
        Rational[,] at = RMat.Mul(RMat.Mul(inverse, a), t), bt = RMat.Mul(inverse, b), ct = RMat.Mul(c, t);
        int k = good.Degree;
        var stable = Block(at, bt, ct, 0, k, ToRational(D));
        var rest = Block(at, bt, ct, k, States - k, new Rational[Outputs, Inputs]);
        Steps.Add($"Additive decomposition: {k} states in the stable part, {States - k} kept exactly");
        return (stable, rest);
    }

    /// <summary>
    /// A model with <paramref name="order"/> states that matches block moments $C(s_0I - A)^{-k}B$ at <paramref name="at"/> $= s_0$
    /// (two-sided rational Krylov projection, exact): the first $\lfloor r/m \rfloor + \lfloor r/p \rfloor$ block moments for $m$ inputs
    /// and $p$ outputs. $D$ is kept. A model with a pole at <paramref name="at"/> is split with <see cref="AdditiveDecomposition()"/>: the
    /// part that is not stable is kept exactly and counts towards <paramref name="order"/>. The result need not be stable.
    /// </summary>
    /// <returns>A model with at most <paramref name="order"/> states; the minimal realization if that is already small enough.</returns>
    /// <exception cref="InvalidOperationException">No such projection of this order exists, or the order does not exceed the kept part.</exception>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    public StateSpace MatchMoments(int order, Rational at = default) => Match(order, at, discrete: false);

    internal StateSpace Match(int order, Rational at, bool discrete)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        if (order >= States)
        {
            return this;
        }

        var minimal = MinimalRealization();
        if (order >= minimal.States)
        {
            return minimal;
        }

        int n = minimal.States;
        var a = ToRational(minimal.A);
        var resolvent = RMat.Inverse(RMat.Add(RMat.Scale(RMat.Identity(n), at), RMat.Scale(a, -Rational.One)));
        if (resolvent is null)
        {
            var (stable, rest) = minimal.Decompose(discrete);
            if (stable is null || rest is null || order <= rest.States)
            {
                throw new InvalidOperationException($"The model has a pole at {at} in a part that is kept; the order must be larger than that part.");
            }

            var reduced = stable.Match(order - rest.States, at, discrete);
            return reduced + rest;
        }

        var right = FirstIndependent(resolvent, RMat.Mul(resolvent, ToRational(minimal.B)), order);
        var transposed = RMat.Transpose(resolvent);
        var left = FirstIndependent(transposed, RMat.Mul(transposed, RMat.Transpose(ToRational(minimal.C))), order);
        var v = RMat.Transpose(FromRows(right, n));
        var w = FromRows(left, n);
        var inverse = RMat.Inverse(RMat.Mul(w, v))
            ?? throw new InvalidOperationException($"No projection of order {order} exists; try another order.");
        var ar = RMat.Mul(inverse, RMat.Mul(w, RMat.Mul(a, v)));
        if (RMat.Inverse(RMat.Add(RMat.Scale(RMat.Identity(order), at), RMat.Scale(ar, -Rational.One))) is null)
        {
            throw new InvalidOperationException($"The model of order {order} has a pole at {at}; try another order.");
        }

        var result = Of(ar, RMat.Mul(inverse, RMat.Mul(w, ToRational(minimal.B))), RMat.Mul(ToRational(minimal.C), v), ToRational(D));
        Steps.Add($"Moment matching by projection: {order} states");
        return result;
    }

    // the first count independent vectors of the Krylov sequence start, M start, M^2 start, ... column by column
    private static List<Rational[]> FirstIndependent(Rational[,] m, Rational[,] start, int count)
    {
        var span = new Echelon();
        var result = new List<Rational[]>();
        var rows = Rows(m);
        var queue = new Queue<Rational[]>(Rows(RMat.Transpose(start)));
        while (result.Count < count && queue.TryDequeue(out var v))
        {
            if (span.Add(v))
            {
                result.Add(v);
                queue.Enqueue([.. rows.Select(row => Dot(row, v))]);
            }
        }

        // a minimal realization is controllable and observable, so there are enough
        return result.Count == count ? result : throw new InvalidOperationException($"No projection of order {count} exists.");
    }

    private static Rational[,] Evaluate(Core.Algebra.Polynomial<Rational> p, Rational[,] a)
    {
        int n = a.GetLength(0);
        var sum = new Rational[n, n];
        for (int k = p.Degree; k >= 0; k--)
        {
            sum = RMat.Add(RMat.Mul(sum, a), RMat.Scale(RMat.Identity(n), p[k]));
        }

        return sum;
    }

    private static Rational[,] FromRows(List<Rational[]> rows, int columns)
    {
        var m = new Rational[rows.Count, columns];
        for (int i = 0; i < rows.Count; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                m[i, j] = rows[i][j];
            }
        }

        return m;
    }

    private static StateSpace Block(Rational[,] a, Rational[,] b, Rational[,] c, int start, int count, Rational[,] d)
    {
        var ar = new Rational[count, count];
        var br = new Rational[count, b.GetLength(1)];
        var cr = new Rational[c.GetLength(0), count];
        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < count; j++)
            {
                ar[i, j] = a[start + i, start + j];
            }

            for (int j = 0; j < br.GetLength(1); j++)
            {
                br[i, j] = b[start + i, j];
            }

            for (int j = 0; j < cr.GetLength(0); j++)
            {
                cr[j, i] = c[j, start + i];
            }
        }

        return Of(ar, br, cr, d);
    }
}
