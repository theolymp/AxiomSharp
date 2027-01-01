using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>The solution of a linear-quadratic regulator problem (numeric).</summary>
/// <param name="P">The Riccati solution (symmetric, positive semidefinite).</param>
/// <param name="K">The optimal gain for $u = -Kx$ ($m \times n$).</param>
/// <param name="ClosedLoopPoles">The eigenvalues of $A - BK$.</param>
/// <param name="IsStable">Whether the closed loop is asymptotically stable (left half plane, or inside the unit circle for the discrete problem).</param>
public sealed partial record LqrResult(double[,] P, double[,] K, ImmutableArray<Complex> ClosedLoopPoles, bool IsStable);

/// <summary>An exact LQR solution in closed form (entries may contain square roots).</summary>
/// <param name="P">The scalar Riccati solution, or <c>null</c> for matrix solutions (see <see cref="RiccatiMatrix"/>).</param>
/// <param name="K">The gain $K$ (one row) for $u = -Kx$.</param>
/// <param name="ClosedLoopPolynomial">The monic closed-loop characteristic polynomial, coefficients in descending powers of $s$.</param>
public sealed partial record ExactLqrResult(Expression? P, ImmutableArray<Expression> K, ImmutableArray<Expression> ClosedLoopPolynomial)
{
    /// <summary>The symmetric Riccati solution of <see cref="Lqr.TwoByTwo"/> and <see cref="Lqr.Continuous(StateSpace, Matrix, Rational)"/>; <c>null</c> for the scalar problems, which use <see cref="P"/>.</summary>
    public Matrix? RiccatiMatrix { get; init; }
}

/// <summary>
/// Linear-quadratic regulator design: minimise $\int_0^\infty (x^T Q x + u^T R u)\,dt$ (continuous) or $\sum_k (x_k^T Q x_k + u_k^T R u_k)$ (discrete).
/// </summary>
public static partial class Lqr
{
    /// <summary>The largest number of doubling or Newton iterations.</summary>
    public const int MaxIterations = 10000;

    /// <summary>
    /// The exact scalar solution for $\dot x = a x + b u$ with weights $q \ge 0$, $r > 0$. The algebraic Riccati equation
    /// $2 a p - b^2 p^2 / r + q = 0$ is the quadratic $b^2 p^2 - 2 a r p - q r = 0$ in $p$; its positive root is
    /// $p = \dfrac{a r + \sqrt{a^2 r^2 + b^2 q r}}{b^2}$, the gain is $K = b p / r$ and the closed-loop pole is
    /// $a - b K = a - b^2 p / r = -\sqrt{a^2 + b^2 q / r}$ (always negative for $b \ne 0$, $q > 0$).
    /// For $a = 0$, $b = q = r = 1$: $p = 1$, $K = 1$, pole $-1$; for $a = b = q = r = 1$: $p = 1 + \sqrt 2$, pole $-\sqrt 2$.
    /// </summary>
    /// <exception cref="ArgumentException">$b = 0$, $r \le 0$ or $q &lt; 0$.</exception>
    public static ExactLqrResult Scalar(Rational a, Rational b, Rational q, Rational r)
    {
        if (b.IsZero)
        {
            throw new ArgumentException("The input gain b must not be zero.", nameof(b));
        }

        if (!(r > Rational.Zero))
        {
            throw new ArgumentException("R must be positive.", nameof(r));
        }

        if (q.IsNegative)
        {
            throw new ArgumentException("Q must not be negative.", nameof(q));
        }

        var root = Expression.Sqrt(Expression.Constant(a * a * r * r + b * b * q * r));
        var p = ((Expression.Constant(a * r) + root) / Expression.Constant(b * b)).Tidy();
        var k = (Expression.Constant(b / r) * p).Tidy();
        var pole = (Expression.Constant(a) - Expression.Constant(b) * k).Tidy();
        Steps.AddFormula("Riccati equation", "2ap - \\frac{b^2}{r}p^2 + q = 0");
        return new ExactLqrResult(p, [k], [Expression.Constant(Rational.One), -pole]);
    }

    /// <summary>
    /// The exact solution of the scalar discrete problem $x_{k+1} = a x_k + b u_k$ with cost $\sum (q x_k^2 + r u_k^2)$, $q \ge 0$, $r > 0$, $b \ne 0$.
    /// Multiplying the discrete Riccati equation $p = a^2 p + q - a^2 b^2 p^2/(r + b^2 p)$ by $r + b^2 p$ gives the quadratic
    /// $b^2 p^2 + \bigl(r(1 - a^2) - q b^2\bigr)p - qr = 0$. Its roots have product $-qr/b^2 \le 0$, so the nonnegative root is
    /// $p = \dfrac{-B + \sqrt{B^2 + 4 b^2 q r}}{2 b^2}$ with $B = r(1-a^2) - q b^2$ (the stabilising solution). The gain is
    /// $K = \dfrac{a b p}{r + b^2 p}$ and the closed-loop pole is $a - bK = \dfrac{a r}{r + b^2 p}$.
    /// For $a = b = q = r = 1$: $p = (1+\sqrt5)/2$, $K = 1/p$, pole $(3-\sqrt5)/2$. For $a = 2$, $b = q = r = 1$: $p^2 - 4p - 1 = 0$, $p = 2 + \sqrt5$.
    /// </summary>
    /// <exception cref="ArgumentException">$b = 0$, $r \le 0$ or $q &lt; 0$.</exception>
    public static ExactLqrResult DiscreteScalar(Rational a, Rational b, Rational q, Rational r)
    {
        if (b.IsZero)
        {
            throw new ArgumentException("The input gain b must not be zero.", nameof(b));
        }

        if (!(r > Rational.Zero))
        {
            throw new ArgumentException("R must be positive.", nameof(r));
        }

        if (q.IsNegative)
        {
            throw new ArgumentException("Q must not be negative.", nameof(q));
        }

        var bb = r * (Rational.One - a * a) - q * b * b;
        var root = Expression.Sqrt(Expression.Constant(bb * bb + 4 * b * b * q * r));
        var p = ((Expression.Constant(-bb) + root) / Expression.Constant(2 * b * b)).Tidy();
        var k = (Expression.Constant(a * b) * p / (Expression.Constant(r) + Expression.Constant(b * b) * p)).Tidy();
        var pole = (Expression.Constant(a) - Expression.Constant(b) * k).Tidy();
        Steps.AddFormula("Discrete Riccati equation", "p = a^2 p + q - \\frac{a^2 b^2 p^2}{r + b^2 p}");
        return new ExactLqrResult(p, [k], [Expression.Constant(Rational.One), -pole]);
    }

    /// <summary>
    /// The exact solution for a controllable single-input $2 \times 2$ model with rational $Q$ (symmetric) and $r > 0$, in closed form.
    /// The characteristic polynomial of the Hamiltonian $H = \begin{bmatrix} A &amp; -BR^{-1}B^T \\ -Q &amp; -A^T \end{bmatrix}$ is even,
    /// $s^4 + c_2 s^2 + c_0$, and equals $\varphi(s)\varphi(-s)$ for the stable closed-loop polynomial $\varphi(s) = s^2 + \alpha s + \beta$,
    /// where $\varphi(s)\varphi(-s) = s^4 + (2\beta - \alpha^2)s^2 + \beta^2$. Hence $\beta = \sqrt{c_0}$ and $\alpha = \sqrt{2\beta - c_2}$;
    /// the gain follows from Ackermann's formula $K = e_2^T W_c^{-1}(A^2 + \alpha A + \beta I)$.
    /// The Riccati solution $P$ (<see cref="ExactLqrResult.RiccatiMatrix"/>) solves the linear equations $B^T P = r K$ and
    /// $A^T P + P A = r K^T K - Q$ (the Riccati equation with $P B r^{-1} B^T P = r K^T K$). For the double integrator with $Q = I$, $r = 1$:
    /// $P = \begin{bmatrix} \sqrt3 &amp; 1 \\ 1 &amp; \sqrt3 \end{bmatrix}$.
    /// </summary>
    /// <exception cref="NotSupportedException">The model is not a single-input $2 \times 2$ system.</exception>
    /// <exception cref="InvalidOperationException">Not controllable, or no stabilising solution (Hamiltonian roots on the imaginary axis).</exception>
    public static ExactLqrResult TwoByTwo(StateSpace system, Matrix q, Rational r)
    {
        ArgumentNullException.ThrowIfNull(system); ArgumentNullException.ThrowIfNull(q);
        if (system.States != 2 || system.Inputs != 1)
        {
            throw new NotSupportedException("Only single-input systems with two states have the closed form.");
        }

        if (q.Rows != 2 || q.Columns != 2)
        {
            throw new ArgumentException("Q must be 2 x 2.", nameof(q));
        }

        if (!(r > Rational.Zero))
        {
            throw new ArgumentException("R must be positive.", nameof(r));
        }

        var a = RMat.From(system.A); var b = RMat.From(system.B); var qm = RMat.From(q);
        if (qm[0, 1] != qm[1, 0])
        {
            throw new ArgumentException("Q must be symmetric.", nameof(q));
        }

        var g = RMat.Scale(RMat.Mul(b, RMat.Transpose(b)), Rational.One / r);
        var h = new Rational[4, 4];
        var at = RMat.Transpose(a);
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                h[i, j] = a[i, j]; h[i, j + 2] = -g[i, j]; h[i + 2, j] = -qm[i, j]; h[i + 2, j + 2] = -at[i, j];
            }
        }

        var ch = RMat.CharPoly(h);
        Rational c2 = ch[2], c0 = ch[0];
        if (!ch[1].IsZero || !ch[3].IsZero)
        {
            throw new InvalidOperationException("The Hamiltonian polynomial is not even.");
        }

        if (!(c0 > Rational.Zero))
        {
            throw new InvalidOperationException("The Hamiltonian has roots on the imaginary axis: there is no stabilising solution (the pair is not detectable).");
        }

        var beta = Expression.Sqrt(Expression.Constant(c0)).Tidy();
        var alpha2 = (2 * beta - Expression.Constant(c2)).Tidy();
        var alpha = Expression.Sqrt(alpha2).Tidy();
        Steps.AddFormula("Hamiltonian polynomial", $"s^4 + ({c2})s^2 + ({c0}) = \\varphi(s)\\varphi(-s)");
        // K = r_2 + alpha r_1 + beta r_0 with r_j = e_2^T Wc^-1 A^j
        var wc = new Rational[2, 2];
        var ab = RMat.Mul(a, b);
        wc[0, 0] = b[0, 0]; wc[1, 0] = b[1, 0]; wc[0, 1] = ab[0, 0]; wc[1, 1] = ab[1, 0];
        var inv = RMat.Inverse(wc) ?? throw new InvalidOperationException("The system is not controllable.");
        var r0 = new Rational[1, 2] { { inv[1, 0], inv[1, 1] } };
        var r1 = RMat.Mul(r0, a);
        var r2 = RMat.Mul(r1, a);
        var k = new Expression[2];
        for (int i = 0; i < 2; i++)
        {
            k[i] = (Expression.Constant(r2[0, i]) + alpha * Expression.Constant(r1[0, i]) + beta * Expression.Constant(r0[0, i])).Tidy();
        }

        return new ExactLqrResult(null, ImmutableCollectionsMarshal.AsImmutableArray(k), [Expression.Constant(Rational.One), alpha, beta])
        {
            RiccatiMatrix = SolveRiccatiEntries(a, b, qm, r, k),
        };
    }

    /// <summary>
    /// $P$ from the gain: the entries $p_{ij}$, $i \le j$, satisfy $B^T P = r K$ ($n$ equations) and $A^T P + P A = r K^T K - Q$,
    /// all linear with rational coefficients. Exact elimination picks independent ones.
    /// </summary>
    private static Matrix SolveRiccatiEntries(Rational[,] a, Rational[,] b, Rational[,] q, Rational r, Expression[] k)
    {
        int n = a.GetLength(0), unknowns = n * (n + 1) / 2, equations = n + unknowns;
        int Index(int i, int j) => i <= j ? i * n - i * (i - 1) / 2 + j - i : Index(j, i);
        var coefficients = new Rational[equations][];
        var right = new Expression[equations];
        for (int e = 0; e < equations; e++)
        {
            coefficients[e] = new Rational[unknowns];
            Array.Fill(coefficients[e], Rational.Zero);
        }

        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < n; i++)
            {
                coefficients[j][Index(i, j)] += b[i, 0];
            }

            right[j] = Expression.Constant(r) * k[j];
        }

        int row = n;
        for (int i = 0; i < n; i++)
        {
            for (int j = i; j < n; j++, row++)
            {
                for (int l = 0; l < n; l++)
                {
                    coefficients[row][Index(l, j)] += a[l, i];
                    coefficients[row][Index(i, l)] += a[l, j];
                }

                right[row] = Expression.Constant(r) * k[i] * k[j] - Expression.Constant(q[i, j]);
            }
        }

        // Gauss-Jordan over Q; row operations act on the symbolic right-hand sides too
        for (int column = 0; column < unknowns; column++)
        {
            int pivot = column;
            while (pivot < equations && coefficients[pivot][column].IsZero)
            {
                pivot++;
            }

            if (pivot == equations)
            {
                throw new InvalidOperationException("The Riccati solution is not determined by the gain.");
            }

            (coefficients[column], coefficients[pivot]) = (coefficients[pivot], coefficients[column]);
            (right[column], right[pivot]) = (right[pivot], right[column]);
            var scale = Rational.One / coefficients[column][column];
            coefficients[column] = [.. coefficients[column].Select(c => c * scale)];
            right[column] = (Expression.Constant(scale) * right[column]).Tidy();
            for (int other = 0; other < equations; other++)
            {
                var factor = coefficients[other][column];
                if (other == column || factor.IsZero)
                {
                    continue;
                }

                coefficients[other] = [.. coefficients[other].Select((c, j) => c - factor * coefficients[column][j])];
                right[other] = (right[other] - Expression.Constant(factor) * right[column]).Tidy();
            }
        }

        var p = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                p[i, j] = right[Index(i, j)];
            }
        }

        return new Matrix(p);
    }

    /// <summary>
    /// The continuous algebraic Riccati equation $A^T P + P A - P B R^{-1} B^T P + Q = 0$ and the gain $K = R^{-1}B^T P$ (numeric, at most 16 states).
    /// The stable invariant subspace of the Hamiltonian $H$ is found with the matrix sign function (Newton iteration with determinant-free
    /// norm scaling), $P$ solves $P M_1 = M_2$ for $S - I = [M_1; M_2]$, $S = \operatorname{sign}(H)$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The iteration does not converge (no stabilising solution, e.g. an uncontrollable unstable mode).</exception>
    public static LqrResult Continuous(StateSpace system, Matrix q, Matrix r)
    {
        var (a, b, qm, rm, n) = Prepare(system, q, r);
        var rinv = DMat.Inv(rm);
        var g = DMat.Mul(DMat.Mul(b, rinv), DMat.T(b));
        var z = new double[2 * n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                z[i, j] = a[i, j]; z[i, j + n] = -g[i, j]; z[i + n, j] = -qm[i, j]; z[i + n, j + n] = -a[j, i];
            }
        }

        bool converged = false;
        for (int iter = 0; iter < 200 && !converged; iter++)
        {
            double[,] zi;
            try { zi = DMat.Inv(z); }
            catch (InvalidOperationException e) { throw new InvalidOperationException("The Hamiltonian is singular: no stabilising Riccati solution.", e); }
            double c = Math.Sqrt(DMat.Norm(zi) / DMat.Norm(z));
            var next = DMat.Scale(DMat.Add(DMat.Scale(z, c), DMat.Scale(zi, 1 / c)), 0.5);
            if (!DMat.IsFinite(next))
            {
                throw new InvalidOperationException("The sign iteration diverged: no stabilising Riccati solution.");
            }

            converged = DMat.Norm(DMat.Add(next, z, -1)) <= 1e-13 * DMat.Norm(next);
            z = next;
        }
        if (!converged)
        {
            throw new InvalidOperationException("The sign iteration did not converge: the Hamiltonian has eigenvalues on the imaginary axis (no stabilising solution).");
        }

        var m = DMat.Add(z, DMat.Identity(2 * n), -1);
        var m1 = new double[n, 2 * n];
        var m2 = new double[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < 2 * n; j++) { m1[i, j] = m[i, j]; m2[i, j] = m[i + n, j]; }
        }

        var m1t = DMat.T(m1);
        var p = DMat.Mul(DMat.Mul(m2, m1t), DMat.Inv(DMat.Mul(m1, m1t)));
        p = DMat.Scale(DMat.Add(p, DMat.T(p)), 0.5);
        var k = DMat.Mul(DMat.Mul(rinv, DMat.T(b)), p);
        var poles = DMat.Eigenvalues(DMat.Add(a, DMat.Mul(b, k), -1));
        Steps.Add("Matrix sign function of the Hamiltonian gives the stable invariant subspace; K = R^-1 B^T P");
        return new LqrResult(p, k, ImmutableCollectionsMarshal.AsImmutableArray(poles), poles.All(l => l.Real < -1e-9));
    }

    /// <summary>
    /// Continuous-time LQR to about <paramref name="digits"/> decimal places: the matrix sign function of the Hamiltonian by Newton's
    /// iteration in rational arithmetic with norm scaling, $P$ from the stable subspace and $K = R^{-1}B^TP$. Every operation is rounded to
    /// $2\,\text{digits} + 20$ places. The result is checked before it is returned: the residual of
    /// $A^TP + PA - PBR^{-1}B^TP + Q = 0$ must be small and the characteristic polynomial of $A - BK$ must pass the Routh test.
    /// </summary>
    /// <param name="system">The model $\dot x = Ax + Bu$ (at most 16 states).</param>
    /// <param name="q">The state weight $Q$ (symmetric, positive semidefinite).</param>
    /// <param name="r">The input weight $R$ (symmetric, positive definite).</param>
    /// <param name="digits">The requested decimal places.</param>
    /// <remarks>The cost grows with the $2n \times 2n$ inversions and with the digits; ill-conditioned models may need more
    /// <paramref name="digits"/> than the accuracy wanted.</remarks>
    /// <exception cref="InvalidOperationException">No stabilising solution, or the requested accuracy was not reached.</exception>
    public static RationalLqrResult Continuous(StateSpace system, Matrix q, Matrix r, int digits)
    {
        ArgumentNullException.ThrowIfNull(system); ArgumentNullException.ThrowIfNull(q); ArgumentNullException.ThrowIfNull(r);
        if (system.States > DMat.Limit || q.Rows != system.States || q.Columns != system.States
            || r.Rows != system.Inputs || r.Columns != system.Inputs)
        {
            throw new ArgumentException("Q must be n x n and R m x m for a system within the state limit.");
        }

        var (p, k) = ExactRiccati.SolveContinuous(RMat.From(system.A), RMat.From(system.B), RMat.From(q), RMat.From(r), digits);
        Steps.Add("Matrix sign function of the Hamiltonian gives the stable invariant subspace; K = R^-1 B^T P");
        return new RationalLqrResult(RMat.ToMatrix(ExactRiccati.Round(p, digits)), RMat.ToMatrix(ExactRiccati.Round(k, digits)));
    }

    /// <summary>
    /// The discrete algebraic Riccati equation $P = A^T P A - A^T P B (R + B^T P B)^{-1} B^T P A + Q$ by the structure-preserving doubling
    /// algorithm ($A_0 = A$, $G_0 = B R^{-1} B^T$, $H_0 = Q$; $W = I + G_k H_k$, $A_{k+1} = A_k W^{-1} A_k$,
    /// $G_{k+1} = G_k + A_k W^{-1} G_k A_k^T$, $H_{k+1} = H_k + A_k^T H_k W^{-1} A_k$; $H_k \to P$ quadratically), and the gain
    /// $K = (R + B^T P B)^{-1} B^T P A$ of $u_k = -K x_k$.
    /// For $a = b = q = r = 1$: $p^2 - p - 1 = 0$, $p = (1+\sqrt5)/2$.
    /// </summary>
    /// <param name="system">The model; its matrices are read as the discrete $A, B$.</param>
    /// <param name="q">The state weight $Q$ (symmetric, positive semidefinite).</param>
    /// <param name="r">The input weight $R$ (symmetric, positive definite).</param>
    /// <param name="tolerance">Relative convergence tolerance on $H_k$.</param>
    /// <param name="maxIterations">The cap on doublings (default 200; about 30 are needed).</param>
    /// <exception cref="InvalidOperationException">The iteration does not converge within the cap (e.g. an unstabilisable pair).</exception>
    public static LqrResult Discrete(StateSpace system, Matrix q, Matrix r, double tolerance = 1e-12, int maxIterations = 200)
    {
        var (a, b, qm, rm, n) = Prepare(system, q, r);
        if (!(tolerance > 0) || maxIterations < 1 || maxIterations > MaxIterations)
        {
            throw new ArgumentOutOfRangeException(nameof(maxIterations), $"Between 1 and {MaxIterations}; tolerance must be positive.");
        }

        var p = SolveDare(a, b, qm, rm, tolerance, maxIterations);
        var bt = DMat.T(b);
        var k = DMat.Mul(DMat.Inv(DMat.Add(rm, DMat.Mul(DMat.Mul(bt, p), b))), DMat.Mul(DMat.Mul(bt, p), a));
        var poles = DMat.Eigenvalues(DMat.Add(a, DMat.Mul(b, k), -1));
        Steps.Add("Doubling algorithm for the discrete Riccati equation; K = (R + B^T P B)^-1 B^T P A");
        return new LqrResult(p, k, ImmutableCollectionsMarshal.AsImmutableArray(poles), poles.All(l => l.Magnitude < 1 - 1e-9));
    }

    /// <summary>
    /// Discrete-time LQR to about <paramref name="digits"/> decimal places: the doubling iteration in rational arithmetic,
    /// then $K = (R + B^{T}PB)^{-1}B^{T}PA$ with the rounded $P$. Before returning, the Riccati residual is checked and the closed loop
    /// $A - BK$ with the returned $K$ passes Jury's test.
    /// </summary>
    /// <exception cref="InvalidOperationException">No stabilising solution, or the requested accuracy was not reached.</exception>
    public static RationalLqrResult Discrete(StateSpace system, Matrix q, Matrix r, int digits)
    {
        ArgumentNullException.ThrowIfNull(system); ArgumentNullException.ThrowIfNull(q); ArgumentNullException.ThrowIfNull(r);
        if (system.States > DMat.Limit || q.Rows != system.States || q.Columns != system.States
            || r.Rows != system.Inputs || r.Columns != system.Inputs)
        {
            throw new ArgumentException("Q must be n x n and R m x m for a system within the state limit.");
        }

        var (a, b, rm) = (RMat.From(system.A), RMat.From(system.B), RMat.From(r));
        var p = ExactRiccati.Solve(a, b, RMat.From(q), rm, digits + 5);
        var bt = RMat.Transpose(b);
        var inverse = RMat.Inverse(RMat.Add(rm, RMat.Mul(RMat.Mul(bt, p), b)))
            ?? throw new InvalidOperationException("R + B^T P B is singular.");
        var k = RMat.Mul(inverse, RMat.Mul(RMat.Mul(bt, p), a));

        // verify what is returned: P = A^T P (A - B K) + Q, and the returned gain stabilises
        var qm = RMat.From(q);
        var residual = RMat.Add(p, RMat.Add(qm, RMat.Mul(RMat.Mul(RMat.Transpose(a), p), RMat.Add(a, RMat.Mul(b, k), subtract: true))), subtract: true);
        var norm = (Rational[,] x) => x.Cast<Rational>().Aggregate(Rational.Zero, (sum, v) => sum + Rational.Abs(v));
        var bound = Rational.Pow(new Rational(1, 10), digits + 1) * (1 + norm(qm) + (1 + norm(a) * norm(a)) * (1 + norm(p)));
        if (norm(residual) > bound)
        {
            throw new InvalidOperationException("The Riccati residual is too large: ask for more digits, or there is no stabilising solution.");
        }

        var rounded = ExactRiccati.Round(k, digits);
        var closed = RMat.ToMatrix(RMat.Add(a, RMat.Mul(b, rounded), subtract: true));
        if (!new DiscreteStateSpace(closed, system.B, system.C, system.D, Rational.One, true).IsStable)
        {
            throw new InvalidOperationException("The closed loop is not stable: there is no stabilising Riccati solution, or more digits are needed.");
        }

        return new RationalLqrResult(RMat.ToMatrix(ExactRiccati.Round(p, digits)), RMat.ToMatrix(rounded));
    }

    internal static double[,] SolveDare(double[,] a, double[,] b, double[,] q, double[,] r, double tolerance, int maxIterations)
    {
        var g = DMat.Mul(DMat.Mul(b, DMat.Inv(r)), DMat.T(b));
        var ak = a; var gk = g; var hk = q;
        int n = a.GetLength(0);
        for (int iter = 0; iter < maxIterations; iter++)
        {
            double[,] w;
            try { w = DMat.Inv(DMat.Add(DMat.Identity(n), DMat.Mul(gk, hk))); }
            catch (InvalidOperationException e) { throw new InvalidOperationException("The doubling iteration broke down: no stabilising Riccati solution.", e); }
            var akw = DMat.Mul(ak, w);
            var hNext = DMat.Add(hk, DMat.Mul(DMat.Mul(DMat.T(ak), hk), DMat.Mul(w, ak)));
            var gNext = DMat.Add(gk, DMat.Mul(DMat.Mul(akw, gk), DMat.T(ak)));
            var aNext = DMat.Mul(akw, ak);
            if (!DMat.IsFinite(hNext) || !DMat.IsFinite(aNext) || !DMat.IsFinite(gNext) || !double.IsFinite(DMat.Norm(hNext)) || !double.IsFinite(DMat.Norm(aNext)))
            {
                throw new InvalidOperationException("The doubling iteration diverged: no stabilising Riccati solution.");
            }

            bool done = DMat.Norm(DMat.Add(hNext, hk, -1)) <= tolerance * Math.Max(1, DMat.Norm(hNext));
            (ak, gk, hk) = (aNext, gNext, hNext);
            if (done)
            {
                return DMat.Scale(DMat.Add(hk, DMat.T(hk)), 0.5);
            }
        }
        throw new InvalidOperationException($"The Riccati iteration did not converge in {maxIterations} steps.");
    }

    private static (double[,] A, double[,] B, double[,] Q, double[,] R, int N) Prepare(StateSpace system, Matrix q, Matrix r)
    {
        ArgumentNullException.ThrowIfNull(system); ArgumentNullException.ThrowIfNull(q); ArgumentNullException.ThrowIfNull(r);
        int n = system.States, m = system.Inputs;
        if (n > DMat.Limit)
        {
            throw new ArgumentException($"At most {DMat.Limit} states are supported.", nameof(system));
        }

        if (q.Rows != n || q.Columns != n)
        {
            throw new ArgumentException("Q must be n x n.", nameof(q));
        }

        if (r.Rows != m || r.Columns != m)
        {
            throw new ArgumentException("R must be m x m.", nameof(r));
        }

        return (DMat.From(system.A), DMat.From(system.B), DMat.From(q), DMat.From(r), n);
    }
}
