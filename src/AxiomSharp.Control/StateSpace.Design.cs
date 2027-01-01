using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>A requested closed-loop pole: a real pole, or a complex-conjugate pair $\mathrm{re} \pm i\,\mathrm{im}$ (with $\mathrm{im} > 0$).</summary>
public readonly record struct DesiredPole(Rational Re, Rational Im)
{
    /// <summary>A real pole.</summary>
    public static implicit operator DesiredPole(Rational re) => new(re, Rational.Zero);

    /// <summary>A real pole.</summary>
    public static implicit operator DesiredPole(int re) => new(re, Rational.Zero);

    /// <summary>The conjugate pair $\mathrm{re} \pm i\,\mathrm{im}$ (counts as two poles).</summary>
    public static DesiredPole Pair(Rational re, Rational im)
        => im > Rational.Zero ? new(re, im) : throw new ArgumentException("The imaginary part of a pair must be positive.", nameof(im));

    internal int Count => Im.IsZero ? 1 : 2;
}

public sealed partial class StateSpace
{
    private const int PlacementLimit = 16;

    private void CheckPlacementSize()
    {
        if (States > PlacementLimit || Inputs > PlacementLimit)
        {
            throw new ArgumentException($"Pole placement takes at most {PlacementLimit} states and {PlacementLimit} inputs.");
        }
    }

    /// <summary>The characteristic polynomial $\prod (s - p_i)$ of the requested poles.</summary>
    /// <exception cref="ArgumentException">The poles do not number <paramref name="n"/>.</exception>
    private static Polynomial<Rational> FromPoles(ReadOnlySpan<DesiredPole> poles, int n)
    {
        var phi = Polynomial.Of(1);
        int count = 0;
        foreach (var p in poles)
        {
            count += p.Count;
            if (count > n)
            {
                break;
            }

            phi *= p.Im.IsZero ? Polynomial.Of(-p.Re, 1) : Polynomial.Of(p.Re * p.Re + p.Im * p.Im, -2 * p.Re, 1);
        }
        if (count != n)
        {
            throw new ArgumentException($"{n} poles are needed, {count} requested (a conjugate pair counts twice).", nameof(poles));
        }

        return phi;
    }

    /// <summary>The rows $r_j = e_n^{T} W_c^{-1} A^j$, $j = 0..n$, of Ackermann's formula (single input).</summary>
    private static Rational[][] AckermannRows(Rational[,] a, Rational[,] b)
    {
        int n = a.GetLength(0);
        var cols = new Rational[n, n];
        var v = b;
        for (int k = 0; k < n; k++)
        {
            for (int i = 0; i < n; i++)
            {
                cols[i, k] = v[i, 0];
            }

            v = RMat.Mul(a, v);
        }
        var inv = RMat.Inverse(cols) ?? throw new InvalidOperationException("The system is not controllable: [B AB ... A^(n-1)B] is singular, so the poles cannot be placed.");
        var rows = new Rational[n + 1][];
        var row = new Rational[1, n];
        for (int j = 0; j < n; j++)
        {
            row[0, j] = inv[n - 1, j];
        }

        for (int k = 0; k <= n; k++)
        {
            rows[k] = new Rational[n];
            for (int j = 0; j < n; j++)
            {
                rows[k][j] = row[0, j];
            }

            row = RMat.Mul(row, a);
        }
        return rows;
    }

    /// <summary>
    /// Ackermann's pole placement for a single-input model: $K = [0\ \dots\ 0\ 1]\,W_c^{-1}\,\varphi(A)$ with $W_c$ the controllability matrix and
    /// $\varphi(s) = \prod (s - p_i)$, so that $A - BK$ has exactly the requested poles. Exact over $\mathbb{Q}$ (at most 16 states);
    /// the closed-loop characteristic polynomial is verified against $\varphi$.
    /// </summary>
    /// <param name="poles">The requested poles; <c>DesiredPole.Pair(re, im)</c> is a conjugate pair (two poles).</param>
    /// <returns>The $1 \times n$ gain $K$ for the control law $u = -Kx$.</returns>
    /// <exception cref="NotSupportedException">The model has more than one input.</exception>
    /// <exception cref="InvalidOperationException">The model is not controllable.</exception>
    public Matrix Ackermann(ReadOnlySpan<DesiredPole> poles)
    {
        if (Inputs != 1)
        {
            throw new NotSupportedException("Ackermann's formula needs a single input.");
        }

        CheckPlacementSize();
        int n = States;
        var phi = FromPoles(poles, n);
        var a = RMat.From(A); var b = RMat.From(B);
        using var section = Steps.Section("Ackermann pole placement");
        Steps.AddFormula("Desired characteristic polynomial", $"\\varphi(s) = {phi.ToLatex("s")}");
        var rows = AckermannRows(a, b);
        var k = new Rational[1, n];
        for (int i = 0; i < n; i++)
        {
            Rational v = Rational.Zero;
            for (int j = 0; j <= n; j++)
            {
                v += phi[j] * rows[j][i];
            }

            k[0, i] = v;
        }
        Steps.Add("K = e_n^T Wc^-1 phi(A)");
        var cl = RMat.CharPoly(RMat.Add(a, RMat.Mul(b, k), subtract: true));
        if (cl != phi)
        {
            throw new InvalidOperationException("The closed-loop poles differ from the requested ones.");
        }

        Steps.Add("Closed-loop characteristic polynomial of A - BK equals phi: verified");
        return RMat.ToMatrix(k);
    }

    /// <summary>
    /// Exact pole placement for any number of inputs, for every controllable pair $(A, B)$ (Heymann's lemma). With a column $b = Bk_1 \ne 0$ a
    /// basis $x_1 = b$, $x_{i+1} = A x_i + B u_i$ is built, each $u_i$ being zero or a unit vector; if no choice left the span of $x_1..x_i$, that
    /// span would be $A$-invariant and contain the image of $B$, so $(A, B)$ would not be controllable. The feedback $F_0$ with $F_0 x_i = u_i$
    /// ($u_n = 0$) makes $b$ a cyclic vector of $A + BF_0$; with Ackermann's gain $K$ of $(A + BF_0, b)$ the result is $F = k_1 K - F_0$ and
    /// $A - BF = (A + BF_0) - bK$. The closed-loop polynomial $\det(sI - A + BF)$ is verified against $\varphi$. At most 16 states and inputs.
    /// The gain is one of many when there are several inputs, and is not chosen to be small.
    /// </summary>
    /// <param name="poles">The requested poles; <c>DesiredPole.Pair(re, im)</c> is a conjugate pair (two poles).</param>
    /// <returns>The $m \times n$ gain $F$ for $u = -Fx$.</returns>
    /// <exception cref="ArgumentException">The poles do not match the order, or there are more than 16 states or inputs.</exception>
    /// <exception cref="InvalidOperationException">The model is not controllable.</exception>
    public Matrix PlacePoles(ReadOnlySpan<DesiredPole> poles)
    {
        CheckPlacementSize();
        if (Inputs == 1)
        {
            return Ackermann(poles);
        }

        int n = States, m = Inputs;
        var phi = FromPoles(poles, n);
        using var section = Steps.Section("Pole placement for several inputs: preliminary feedback and one input");
        var a = RMat.From(A); var b = RMat.From(B);
        var (x, u, first) = CyclicChain(a, b);
        var inverse = RMat.Inverse(x) ?? throw new InvalidOperationException("The chain is not a basis.");
        var f0 = RMat.Mul(u, inverse);
        var column = new Rational[n, 1];
        for (int i = 0; i < n; i++)
        {
            column[i, 0] = b[i, first];
        }

        var shifted = RMat.Add(a, RMat.Mul(b, f0));
        Steps.Add($"F0 makes column {first + 1} of B a cyclic vector of A + B F0");
        var single = new StateSpace(RMat.ToMatrix(shifted), RMat.ToMatrix(column), C);
        var k = RMat.From(single.Ackermann(poles));
        var f = RMat.Scale(f0, -Rational.One);
        for (int j = 0; j < n; j++)
        {
            f[first, j] += k[0, j];
        }

        if (RMat.CharPoly(RMat.Add(a, RMat.Mul(b, f), subtract: true)) != phi)
        {
            throw new InvalidOperationException("The closed-loop poles differ from the requested ones.");
        }

        Steps.Add("Closed-loop characteristic polynomial of A - BF equals phi: verified");
        return RMat.ToMatrix(f);
    }

    /// <summary>
    /// The basis $x_{i+1} = A x_i + B u_i$ (columns of <c>X</c>) from the first nonzero column $x_1$ of $B$, with the inputs $u_i$ (columns of
    /// <c>U</c>, the last one zero) and the index of that column.
    /// </summary>
    private static (Rational[,] X, Rational[,] U, int First) CyclicChain(Rational[,] a, Rational[,] b)
    {
        int n = a.GetLength(0), m = b.GetLength(1);
        var x = new Rational[n, n];
        var u = new Rational[m, n];
        var echelon = new List<(Rational[] Row, int Pivot)>();

        // adds v to the basis unless it already lies in the span
        bool Extend(Rational[] v)
        {
            var r = (Rational[])v.Clone();
            foreach (var (row, pivot) in echelon)
            {
                var factor = r[pivot] / row[pivot];
                if (factor.IsZero)
                {
                    continue;
                }

                for (int i = 0; i < n; i++)
                {
                    r[i] -= factor * row[i];
                }
            }

            int p = Array.FindIndex(r, e => !e.IsZero);
            if (p < 0)
            {
                return false;
            }

            for (int i = 0; i < n; i++)
            {
                x[i, echelon.Count] = v[i];
            }

            echelon.Add((r, p));
            return true;
        }

        int first = -1;
        for (int j = 0; j < m && first < 0; j++)
        {
            if (Extend([.. Enumerable.Range(0, n).Select(i => b[i, j])]))
            {
                first = j;
            }
        }

        while (first >= 0 && echelon.Count < n)
        {
            int last = echelon.Count - 1;
            var image = new Rational[n];
            for (int i = 0; i < n; i++)
            {
                for (int l = 0; l < n; l++)
                {
                    image[i] += a[i, l] * x[l, last];
                }
            }

            bool extended = Extend(image);
            for (int j = 0; j < m && !extended; j++)
            {
                if (Extend([.. Enumerable.Range(0, n).Select(i => image[i] + b[i, j])]))
                {
                    u[j, last] = Rational.One;
                    extended = true;
                }
            }

            if (!extended)
            {
                break;
            }
        }

        return echelon.Count == n
            ? (x, u, first)
            : throw new InvalidOperationException("The system is not controllable, so the poles cannot be placed.");
    }

    /// <summary>The closed loop $A - BK$ under the state feedback $u = -Kx$ ($K$ is $m \times n$); the output matrices are kept.</summary>
    public StateSpace ClosedLoop(Matrix k)
    {
        ArgumentNullException.ThrowIfNull(k);
        if (k.Rows != Inputs || k.Columns != States)
        {
            throw new ArgumentException("K must be (inputs x states).", nameof(k));
        }

        return new StateSpace(A - B * k, B, C, D);
    }

    /// <summary>
    /// The observer gain by duality: $L = (K^{\!T})$ where $K$ places the poles of $(A^T, C^T)$, so that $A - LC$ has the requested poles
    /// (the observer $\dot{\hat x} = A\hat x + Bu + L(y - C\hat x)$). Exact; any number of outputs, at most 16 states and outputs.
    /// </summary>
    /// <returns>The $n \times p$ gain $L$.</returns>
    /// <exception cref="InvalidOperationException">The model is not observable.</exception>
    public Matrix PlaceObserver(ReadOnlySpan<DesiredPole> poles)
    {
        var dual = new StateSpace(A.Transpose(), C.Transpose(), B.Transpose());
        using var section = Steps.Section("Observer design by duality: place the poles of (A^T, C^T)");
        try { return dual.PlacePoles(poles).Transpose(); }
        catch (InvalidOperationException e) when (e.Message.Contains("controllable", StringComparison.Ordinal))
        { throw new InvalidOperationException("The system is not observable, so the observer poles cannot be placed.", e); }
    }

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteStateSpace ZeroOrderHold(DurationValue sampleTime) =>
        ZeroOrderHold(sampleTime.Seconds);

    /// <summary>
    /// The zero-order-hold discretisation with sample time $T_s$: $A_d = e^{A T_s}$, $B_d = \int_0^{T_s} e^{A\tau}\,d\tau\,B$
    /// ($= A^{-1}(A_d - I)B$ for invertible $A$), $C_d = C$, $D_d = D$. Both blocks come from one exponential,
    /// $\exp\!\left(\begin{bmatrix} A &amp; B \\ 0 &amp; 0 \end{bmatrix} T_s\right) = \begin{bmatrix} A_d &amp; B_d \\ 0 &amp; I \end{bmatrix}$.
    /// If $A$ is nilpotent the series ends and the result is exact (<see cref="DiscreteStateSpace.IsExact"/>). No other rational $A$ has a
    /// rational $e^{AT_s}$: an eigenvalue $\lambda \ne 0$ is algebraic, so $e^{\lambda T_s}$ is transcendental (see
    /// <see cref="ZeroOrderHoldSymbolic(Rational)"/> for the closed form); the entries are then irrational and the matrices are rational approximations (about 15 digits; use
    /// <see cref="ZeroOrderHold(Rational, int)"/> for more).
    /// </summary>
    /// <exception cref="ArgumentException">The sample time is not positive or there are more than 16 states.</exception>
    public DiscreteStateSpace ZeroOrderHold(Rational sampleTime)
    {
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        int n = States, m = Inputs;
        if (n > DMat.Limit)
        {
            throw new ArgumentException($"At most {DMat.Limit} states are supported.");
        }

        using var section = Steps.Section("Zero-order-hold discretisation");
        Steps.Add("exp([[A B],[0 0]] Ts) = [[Ad Bd],[0 I]]");
        bool nilpotent = n <= RMat.Limit && IsNilpotent(RMat.From(A));
        var ad = new Rational[n, n];
        var bd = new Rational[n, m];
        if (nilpotent)
        {
            var big = new Rational[n + m, n + m];
            var a = RMat.From(A); var b = RMat.From(B);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    big[i, j] = a[i, j] * sampleTime;
                }

                for (int j = 0; j < m; j++)
                {
                    big[i, n + j] = b[i, j] * sampleTime;
                }
            }
            var term = RMat.Identity(n + m);
            var sum = RMat.Identity(n + m);
            for (int k = 1; k <= n + 1; k++)
            {
                term = RMat.Scale(RMat.Mul(term, big), Rational.One / new Rational(k));
                sum = RMat.Add(sum, term);
            }
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    ad[i, j] = sum[i, j];
                }

                for (int j = 0; j < m; j++)
                {
                    bd[i, j] = sum[i, n + j];
                }
            }
            Steps.Add("A is nilpotent: the series ends, the result is exact");
        }
        else
        {
            var big = new double[n + m, n + m];
            var a = DMat.From(A); var b = DMat.From(B);
            double t = sampleTime.ToDouble();
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    big[i, j] = a[i, j] * t;
                }

                for (int j = 0; j < m; j++)
                {
                    big[i, n + j] = b[i, j] * t;
                }
            }
            var e = DMat.Expm(big);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    ad[i, j] = Rational.FromDouble(e[i, j]);
                }

                for (int j = 0; j < m; j++)
                {
                    bd[i, j] = Rational.FromDouble(e[i, n + j]);
                }
            }
            Steps.Add("A is not nilpotent: e^(A Ts) is irrational, rational approximation of the matrix exponential");
        }
        return new DiscreteStateSpace(RMat.ToMatrix(ad), RMat.ToMatrix(bd), C, D, sampleTime, nilpotent);
    }

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteStateSpace ZeroOrderHold(DurationValue sampleTime, int digits) =>
        ZeroOrderHold(sampleTime.Seconds, digits);

    /// <summary>
    /// The zero-order-hold discretisation with every entry of $A_d$ and $B_d$ correct to <paramref name="digits"/> decimal places. Both blocks
    /// come from $\exp\!\left(\begin{bmatrix} A &amp; B \\ 0 &amp; 0 \end{bmatrix} T_s\right)$, so $A$ need not be invertible. The exponential is
    /// <see cref="MatrixSeries.Exp"/>: a power series in exact rationals with a proven remainder bound, so there is no cancellation. Its number
    /// of terms grows with the row sum norm $s$ of the block matrix (at least $2s$). For a nilpotent $A$ the result is exact.
    /// </summary>
    /// <param name="sampleTime">The sample time, positive.</param>
    /// <param name="digits">The decimal places, at least 1.</param>
    /// <exception cref="ArgumentException">The sample time is not positive or there are more than 16 states.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="digits"/> is not positive.</exception>
    public DiscreteStateSpace ZeroOrderHold(Rational sampleTime, int digits)
    {
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        int n = States, m = Inputs;
        if (n > DMat.Limit)
        {
            throw new ArgumentException($"At most {DMat.Limit} states are supported.");
        }

        using var section = Steps.Section("Zero-order-hold discretisation");
        Steps.Add("exp([[A B],[0 0]] Ts) = [[Ad Bd],[0 I]]");
        var a = RMat.From(A); var b = RMat.From(B);
        var big = new Rational[n + m, n + m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n + m; j++)
            {
                big[i, j] = (j < n ? a[i, j] : b[i, j - n]) * sampleTime;
            }
        }

        // two guard places: the series error and the rounding together stay below 10^-digits
        var exp = MatrixSeries.Exp(new AxiomSharp.LinearAlgebra.Matrix<Rational>(big), EvaluationContext.Empty.WithDigits(digits + 2));
        var ad = new Rational[n, n];
        var bd = new Rational[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n + m; j++)
            {
                var v = exp.IsExact ? exp.Value[i, j] : RationalMath.Round(exp.Value[i, j], digits + 2);
                if (j < n)
                {
                    ad[i, j] = v;
                }
                else
                {
                    bd[i, j - n] = v;
                }
            }
        }

        return new DiscreteStateSpace(RMat.ToMatrix(ad), RMat.ToMatrix(bd), C, D, sampleTime, exp.IsExact);
    }

    private static bool IsNilpotent(Rational[,] a)
    {
        var p = a;
        for (int k = 1; k < a.GetLength(0); k++)
        {
            p = RMat.Mul(p, a);
        }

        foreach (var v in p)
        {
            if (!v.IsZero)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteStateSpace Tustin(DurationValue sampleTime) =>
        Tustin(sampleTime.Seconds);

    /// <summary>
    /// The Tustin (bilinear) discretisation $s = \frac{2}{T_s}\frac{z-1}{z+1}$, exact over $\mathbb{Q}$. With $h = T_s/2$ and $Q = (I - hA)^{-1}$:
    /// $A_d = Q(I + hA)$, $B_d = T_s Q^2 B$, $C_d = C$, $D_d = D + h\,C Q B$; its transfer function is the Tustin image of $C(sI-A)^{-1}B + D$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$2/T_s$ is an eigenvalue of $A$ ($I - hA$ is singular).</exception>
    public DiscreteStateSpace Tustin(Rational sampleTime)
    {
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        RMat.CheckSize(States, nameof(sampleTime));
        int n = States;
        var a = RMat.From(A); var b = RMat.From(B); var c = RMat.From(C); var d = RMat.From(D);
        var h = sampleTime / new Rational(2);
        var q = RMat.Inverse(RMat.Add(RMat.Identity(n), RMat.Scale(a, h), subtract: true))
            ?? throw new InvalidOperationException("I - (Ts/2) A is singular: 2/Ts is an eigenvalue of A.");
        var ad = RMat.Mul(q, RMat.Add(RMat.Identity(n), RMat.Scale(a, h)));
        var qb = RMat.Mul(q, b);
        var bd = RMat.Scale(RMat.Mul(q, qb), sampleTime);
        var dd = RMat.Add(d, RMat.Scale(RMat.Mul(c, qb), h));
        Steps.Add("Tustin: Ad = Q (I + hA), Bd = Ts Q^2 B, Cd = C, Dd = D + h C Q B with Q = (I - hA)^-1, h = Ts/2");
        return new DiscreteStateSpace(RMat.ToMatrix(ad), RMat.ToMatrix(bd), C, RMat.ToMatrix(dd), sampleTime);
    }

    /// <summary>
    /// The transfer matrix $G(s) = C(sI-A)^{-1}B + D$ ($p \times m$), each entry in lowest terms, from the exact Faddeev–LeVerrier recursion
    /// $\operatorname{adj}(sI - A) = \sum_k N_k s^{n-1-k}$; at most 32 states.
    /// </summary>
    public TransferMatrix ToTransferMatrix()
    {
        RMat.CheckSize(States, "A", RealizationLimit);
        var (p, adj) = Faddeev();
        var c = ToRational(C); var b = ToRational(B); var d = ToRational(D);
        int n = States;
        var entries = new TransferFunction[Outputs, Inputs];
        for (int i = 0; i < Outputs; i++)
        {
            for (int j = 0; j < Inputs; j++)
            {
                var numerator = Polynomial.Of();
                for (int k = 0; k < n; k++)
                {
                    Rational v = Rational.Zero;
                    var nb = Multiply(adj[k], b);
                    for (int l = 0; l < n; l++)
                    {
                        v += c[i, l] * nb[l, j];
                    }

                    numerator += Polynomial.Monomial(v, n - 1 - k);
                }
                entries[i, j] = new TransferFunction(numerator + p.Scale(d[i, j]), p);
            }
        }

        return new TransferMatrix(entries);
    }
}
