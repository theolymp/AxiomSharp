using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class TransferMatrix
{
    /// <summary>
    /// <see cref="TransferFunction.AdditiveDecomposition"/> entry by entry: $G = G_s + G_r$ with all poles of $G_s$ in the open left
    /// half-plane and the integrators and unstable poles in $G_r$.
    /// </summary>
    /// <exception cref="InvalidOperationException">An entry is improper.</exception>
    public (TransferMatrix Stable, TransferMatrix NotStable) AdditiveDecomposition()
    {
        var parts = new (TransferFunction Stable, TransferFunction NotStable)[Rows, Columns];
        using (Steps.Suppress())
        {
            for (int i = 0; i < Rows; i++)
            {
                for (int j = 0; j < Columns; j++)
                {
                    parts[i, j] = this[i, j].AdditiveDecomposition();
                }
            }
        }

        var stable = Build(Rows, Columns, (i, j) => parts[i, j].Stable);
        var rest = Build(Rows, Columns, (i, j) => parts[i, j].NotStable);
        AddSplitSteps(stable, rest);
        return (stable, rest);
    }

    /// <summary>
    /// The Routh approximation with a common denominator: the denominator $d$ of all entries (their least common multiple) is replaced by
    /// its Routh approximation of degree <paramref name="order"/>, and every entry gets the numerator that keeps its first moments at
    /// $s = 0$ and its $G(\infty)$. A stable matrix stays stable. Integrators and unstable poles are split off with
    /// <see cref="AdditiveDecomposition"/>, kept exactly and counted in <paramref name="order"/>.
    /// The McMillan degree of the result can be larger than <paramref name="order"/> (at most <paramref name="order"/> times the smaller
    /// of the numbers of inputs and outputs for the reduced part).
    /// </summary>
    /// <exception cref="InvalidOperationException">An entry is improper, or <paramref name="order"/> does not exceed the degree of the kept part.</exception>
    public TransferMatrix ReduceOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        return Reduce(order, static f => new TransferFunction(Polynomial.Of(Rational.One), f).IsStable);
    }

    // the common-denominator Routh approximation; "stable" decides which factors are kept
    private TransferMatrix Reduce(int order, Func<Polynomial<Rational>, bool> stable)
    {
        var (good, rest) = AdditiveDecompositionBy(stable);
        Polynomial<Rational> d = Common(good), kept = Common(rest);
        if (order >= d.Degree + kept.Degree)
        {
            return this;
        }

        if (order <= kept.Degree)
        {
            throw new InvalidOperationException(
                $"The part that is not stable has a denominator of degree {kept.Degree} and is kept, so the order must be larger than that.");
        }

        AddSplitSteps(good, rest);
        return Approximate(good, d, order - kept.Degree) + rest;
    }

    // entries proper, with denominators that divide the stable d
    internal static TransferMatrix Approximate(TransferMatrix g, Polynomial<Rational> d, int order)
    {
        var denominator = TransferFunction.RouthDenominator(d, order);
        var result = Build(g.Rows, g.Columns, (i, j) =>
        {
            var entry = g[i, j];
            var feedthrough = entry.Numerator.Degree == entry.Order ? entry.Numerator[entry.Order] : Rational.Zero;
            var m = entry.Moments(order).ToArray();
            m[0] -= feedthrough;
            return TransferFunction.Gain(feedthrough) + new TransferFunction(TransferFunction.Leading(denominator, m, order), denominator);
        });
        Steps.AddFormula($"Common denominator of the Routh approximation of order {order}", denominator.ToLatex("s"));
        return result;
    }

    internal (TransferMatrix Stable, TransferMatrix NotStable) AdditiveDecompositionBy(Func<Polynomial<Rational>, bool> stable)
    {
        var parts = new (TransferFunction Stable, TransferFunction NotStable)[Rows, Columns];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                if (!this[i, j].IsProper)
                {
                    throw new InvalidOperationException("The order of an improper transfer matrix cannot be reduced.");
                }

                parts[i, j] = TransferFunction.Split(this[i, j], stable);
            }
        }

        return (Build(Rows, Columns, (i, j) => parts[i, j].Stable), Build(Rows, Columns, (i, j) => parts[i, j].NotStable));
    }

    internal static Polynomial<Rational> Common(TransferMatrix g)
    {
        var lcm = Polynomial.Of(Rational.One);
        for (int i = 0; i < g.Rows; i++)
        {
            for (int j = 0; j < g.Columns; j++)
            {
                var d = g[i, j].Denominator;
                lcm = (lcm / Euclid.Gcd(lcm, d) * d).MakeMonic();
            }
        }

        return lcm;
    }

    private static void AddSplitSteps(TransferMatrix stable, TransferMatrix rest)
    {
        if (Common(rest).Degree > 0)
        {
            Steps.Add($"Stable part: {stable}; part kept exactly: {rest}", rule: "additive decomposition");
        }
    }

    /// <summary>
    /// The transfer matrix of <see cref="StateSpace.MatchMoments(int, Rational)"/> of the minimal realization: a model of McMillan degree
    /// at most <paramref name="order"/> that matches block moments at <paramref name="at"/>.
    /// </summary>
    /// <exception cref="ArgumentException">An entry is improper or the realization needs more than 32 states.</exception>
    public TransferMatrix MatchMoments(int order, Rational at = default) => ToStateSpace().MatchMoments(order, at).ToTransferMatrix();
}
