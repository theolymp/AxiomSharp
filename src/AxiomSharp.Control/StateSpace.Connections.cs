using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

public sealed partial class StateSpace
{
    /// <summary>The parallel connection $G + H$: the same input, added outputs, state $(x_G, x_H)$.</summary>
    /// <exception cref="ArgumentException">The models have different numbers of inputs or outputs.</exception>
    public static StateSpace operator +(StateSpace g, StateSpace h)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(h);
        if (g.Inputs != h.Inputs || g.Outputs != h.Outputs)
        {
            throw new ArgumentException("Parallel models need the same number of inputs and of outputs.");
        }

        var (a, b, c) = g.Blank(h, g.Inputs, g.Outputs);
        Put(a, ToRational(g.A), 0, 0);
        Put(a, ToRational(h.A), g.States, g.States);
        Put(b, ToRational(g.B), 0, 0);
        Put(b, ToRational(h.B), g.States, 0);
        Put(c, ToRational(g.C), 0, 0);
        Put(c, ToRational(h.C), 0, g.States);
        return Of(a, b, c, RMat.Add(ToRational(g.D), ToRational(h.D)));
    }

    /// <summary>The difference $G - H$ of two parallel models.</summary>
    /// <exception cref="ArgumentException">The models have different numbers of inputs or outputs.</exception>
    public static StateSpace operator -(StateSpace g, StateSpace h) => g + -h;

    /// <summary>The model with the negated output.</summary>
    public static StateSpace operator -(StateSpace g) => -Rational.One * g;

    /// <summary>The model with the output scaled by <paramref name="k"/>.</summary>
    public static StateSpace operator *(Rational k, StateSpace g)
    {
        ArgumentNullException.ThrowIfNull(g);
        return new(g.A, g.B, RMat.ToMatrix(RMat.Scale(ToRational(g.C), k)), RMat.ToMatrix(RMat.Scale(ToRational(g.D), k)));
    }

    /// <summary>The model with the output scaled by <paramref name="k"/>.</summary>
    public static StateSpace operator *(StateSpace g, Rational k) => k * g;

    /// <summary>The series connection $GH$ in which $H$ acts first, state $(x_G, x_H)$. Modes that cancel stay in the model.</summary>
    /// <exception cref="ArgumentException">$H$ has not as many outputs as $G$ has inputs.</exception>
    public static StateSpace operator *(StateSpace g, StateSpace h)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(h);
        if (g.Inputs != h.Outputs)
        {
            throw new ArgumentException($"The first block has {h.Outputs} outputs, the second {g.Inputs} inputs.");
        }

        var (bg, ch, dg, dh) = (ToRational(g.B), ToRational(h.C), ToRational(g.D), ToRational(h.D));
        var (a, b, c) = g.Blank(h, h.Inputs, g.Outputs);
        Put(a, ToRational(g.A), 0, 0);
        Put(a, RMat.Mul(bg, ch), 0, g.States);
        Put(a, ToRational(h.A), g.States, g.States);
        Put(b, RMat.Mul(bg, dh), 0, 0);
        Put(b, ToRational(h.B), g.States, 0);
        Put(c, ToRational(g.C), 0, 0);
        Put(c, RMat.Mul(dg, ch), 0, g.States);
        return Of(a, b, c, RMat.Mul(dg, dh));
    }

    /// <summary>The closed loop under the static output feedback $u = r - Ky$ ($u = r + Ky$ for positive feedback), with $K$ of size inputs by outputs.</summary>
    /// <param name="k">The feedback gain.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    /// <exception cref="ArgumentException">The gain does not fit.</exception>
    /// <exception cref="InvalidOperationException">$I + DK$ ($I - DK$) is singular: the loop has no solution.</exception>
    public StateSpace Feedback(Matrix k, bool positive = false)
    {
        ArgumentNullException.ThrowIfNull(k);
        if (k.Rows != Inputs || k.Columns != Outputs)
        {
            throw new ArgumentException($"The feedback gain must be {Inputs} by {Outputs}.", nameof(k));
        }

        return Close(new Rational[0, 0], new Rational[0, Outputs], new Rational[Inputs, 0], RMat.From(k), positive);
    }

    /// <summary>
    /// The closed loop with the feedback path $H$, $u = r - y_H$ ($r + y_H$ for positive feedback), where $H$ is driven by the output $y$. The state is
    /// $(x, x_H)$, the input $r$, the output $y$. Unlike the transfer function of the loop the model keeps modes that cancel, so <see cref="IsStable"/> sees
    /// them. Without <paramref name="h"/> it is unity feedback, which needs as many outputs as inputs.
    /// </summary>
    /// <param name="h">The feedback path (outputs of this model as inputs, inputs of this model as outputs).</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    /// <exception cref="ArgumentException">The sizes do not fit.</exception>
    /// <exception cref="InvalidOperationException">$I + DD_H$ ($I - DD_H$) is singular: the loop has no solution.</exception>
    public StateSpace Feedback(StateSpace? h = null, bool positive = false)
    {
        if (h is null)
        {
            return Inputs == Outputs
                ? Close(new Rational[0, 0], new Rational[0, Outputs], new Rational[Inputs, 0], RMat.Identity(Inputs), positive)
                : throw new ArgumentException("Unity feedback needs as many outputs as inputs.", nameof(h));
        }

        if (h.Inputs != Outputs || h.Outputs != Inputs)
        {
            throw new ArgumentException($"The feedback path needs {Outputs} inputs and {Inputs} outputs.", nameof(h));
        }

        return Close(RMat.From(h.A), RMat.From(h.B), RMat.From(h.C), RMat.From(h.D), positive);
    }

    private static StateSpace Of(Rational[,] a, Rational[,] b, Rational[,] c, Rational[,] d) =>
        new(RMat.ToMatrix(a), RMat.ToMatrix(b), RMat.ToMatrix(c), RMat.ToMatrix(d));

    private (Rational[,] A, Rational[,] B, Rational[,] C) Blank(StateSpace other, int inputs, int outputs)
    {
        int n = States + other.States;
        return (new Rational[n, n], new Rational[n, inputs], new Rational[outputs, n]);
    }

    internal StateSpace Close(Rational[,] a2, Rational[,] b2, Rational[,] c2, Rational[,] d2, bool positive)
    {
        var a1 = RMat.From(A); var b1 = RMat.From(B); var c1 = RMat.From(C); var d1 = RMat.From(D);
        var sign = positive ? Rational.One : -Rational.One;
        var loop = RMat.Add(RMat.Identity(Outputs), RMat.Scale(RMat.Mul(d1, d2), sign), subtract: true);
        var e = RMat.Inverse(loop) ?? throw new InvalidOperationException("The algebraic loop through the feed-through matrices has no solution.");

        // y = Y1 x + Y2 x2 + Yr r and u = U1 x + U2 x2 + Ur r
        var sc2 = RMat.Scale(c2, sign);
        var sd2 = RMat.Scale(d2, sign);
        var y1 = RMat.Mul(e, c1);
        var y2 = RMat.Mul(e, RMat.Mul(d1, sc2));
        var yr = RMat.Mul(e, d1);
        var u1 = RMat.Mul(sd2, y1);
        var u2 = RMat.Add(sc2, RMat.Mul(sd2, y2));
        var ur = RMat.Add(RMat.Identity(Inputs), RMat.Mul(sd2, yr));

        int n1 = States, n2 = a2.GetLength(0);
        var a = new Rational[n1 + n2, n1 + n2];
        var b = new Rational[n1 + n2, Inputs];
        var c = new Rational[Outputs, n1 + n2];
        Put(a, RMat.Add(a1, RMat.Mul(b1, u1)), 0, 0);
        Put(a, RMat.Mul(b1, u2), 0, n1);
        Put(a, RMat.Mul(b2, y1), n1, 0);
        Put(a, RMat.Add(a2, RMat.Mul(b2, y2)), n1, n1);
        Put(b, RMat.Mul(b1, ur), 0, 0);
        Put(b, RMat.Mul(b2, yr), n1, 0);
        Put(c, y1, 0, 0);
        Put(c, y2, 0, n1);
        Steps.Add("Closed loop: the algebraic loop y = C x + D u, u = r -/+ y_H solved for y, state (x, x_H)");
        return Of(a, b, c, yr);
    }

    private static void Put(Rational[,] target, Rational[,] block, int row, int column)
    {
        for (int i = 0; i < block.GetLength(0); i++)
        {
            for (int j = 0; j < block.GetLength(1); j++)
            {
                target[row + i, column + j] = block[i, j];
            }
        }
    }
}
