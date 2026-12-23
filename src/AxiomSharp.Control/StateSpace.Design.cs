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
    /// $\varphi(s) = \prod (s - p_i)$, so that $A - BK$ has exactly the requested poles. Exact over $\mathbb{Q}$ (at most 8 states);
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

        RMat.CheckSize(States, nameof(poles));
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
    /// Exact pole placement for any number of inputs by reduction to one input. For a direction $k \in \mathbb{Z}^{m}$ with
    /// $(A, Bk)$ controllable, Ackermann's gain $K$ of the single-input model $(A, Bk)$ gives $F = kK$ ($m \times n$) and
    /// $A - BF = A - (Bk)K$ has exactly the requested poles. The direction is the first vector with entries $0..3$ (in counting order)
    /// that makes $(A, Bk)$ controllable; at most 4095 directions are tried. The closed-loop polynomial $\det(sI - A + BF)$ is verified.
    /// </summary>
    /// <param name="poles">The requested poles; <c>DesiredPole.Pair(re, im)</c> is a conjugate pair (two poles).</param>
    /// <returns>The $m \times n$ gain $F$ for $u = -Fx$.</returns>
    /// <exception cref="InvalidOperationException">The model is not controllable.</exception>
    /// <exception cref="NotSupportedException">More than 8 inputs, or no direction in the search box makes $(A, Bk)$ controllable.</exception>
    public Matrix PlacePoles(ReadOnlySpan<DesiredPole> poles)
    {
        RMat.CheckSize(States, nameof(poles));
        if (Inputs == 1)
        {
            return Ackermann(poles);
        }

        int n = States, m = Inputs;
        if (m > 8)
        {
            throw new NotSupportedException("At most 8 inputs are supported.");
        }

        var phi = FromPoles(poles, n);
        using var section = Steps.Section("Pole placement for several inputs: reduction to a single input");
        if (!IsControllable)
        {
            throw new InvalidOperationException("The system is not controllable, so the poles cannot be placed.");
        }

        var a = RMat.From(A); var b = RMat.From(B);
        int tries = Math.Min(4095, (1 << (2 * m)) - 1);
        for (int t = 1; t <= tries; t++)
        {
            var kv = new Rational[m, 1];
            for (int i = 0; i < m; i++)
            {
                kv[i, 0] = new Rational((t >> (2 * i)) & 3);
            }

            var bk = RMat.Mul(b, kv);
            var single = new StateSpace(A, RMat.ToMatrix(bk), C);
            if (!single.IsControllable)
            {
                continue;
            }

            Steps.Add($"Direction k = [{string.Join(", ", Enumerable.Range(0, m).Select(i => kv[i, 0]))}]: (A, Bk) is controllable");
            var k = single.Ackermann(poles);
            var f = RMat.Mul(kv, RMat.From(k));
            var cl = RMat.CharPoly(RMat.Add(a, RMat.Mul(b, f), subtract: true));
            if (cl != phi)
            {
                throw new InvalidOperationException("The closed-loop poles differ from the requested ones.");
            }

            Steps.Add("Closed-loop characteristic polynomial of A - BF equals phi: verified");
            return RMat.ToMatrix(f);
        }
        throw new NotSupportedException("No direction with entries 0..3 makes (A, Bk) controllable; the poles cannot be placed by this reduction.");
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
    /// (the observer $\dot{\hat x} = A\hat x + Bu + L(y - C\hat x)$). Exact; single output, at most 8 states.
    /// </summary>
    /// <returns>The $n \times 1$ gain $L$.</returns>
    /// <exception cref="NotSupportedException">The model has more than one output.</exception>
    /// <exception cref="InvalidOperationException">The model is not observable.</exception>
    public Matrix PlaceObserver(ReadOnlySpan<DesiredPole> poles)
    {
        var dual = new StateSpace(A.Transpose(), C.Transpose(), B.Transpose());
        using var section = Steps.Section("Observer design by duality: place the poles of (A^T, C^T)");
        try { return dual.PlacePoles(poles).Transpose(); }
        catch (InvalidOperationException e) when (e.Message.Contains("controllable", StringComparison.Ordinal))
        { throw new InvalidOperationException("The system is not observable, so the observer poles cannot be placed.", e); }
    }

    /// <summary>
    /// The zero-order-hold discretisation with sample time $T_s$: $A_d = e^{A T_s}$, $B_d = \int_0^{T_s} e^{A\tau}\,d\tau\,B$
    /// ($= A^{-1}(A_d - I)B$ for invertible $A$), $C_d = C$, $D_d = D$. Both blocks come from one exponential,
    /// $\exp\!\left(\begin{bmatrix} A &amp; B \\ 0 &amp; 0 \end{bmatrix} T_s\right) = \begin{bmatrix} A_d &amp; B_d \\ 0 &amp; I \end{bmatrix}$.
    /// If $A$ is nilpotent the series ends and the result is exact (<see cref="DiscreteStateSpace.IsExact"/>); otherwise the entries
    /// $e^{\lambda T_s}$ are irrational and the matrices are rational approximations (about 15 digits).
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
    /// $\operatorname{adj}(sI - A) = \sum_k N_k s^{n-1-k}$.
    /// </summary>
    public TransferMatrix ToTransferMatrix()
    {
        RMat.CheckSize(States, "A");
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
