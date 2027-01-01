using System.Runtime.InteropServices;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

public static partial class Lqr
{
    /// <summary>
    /// The exact continuous-time solution for a controllable single-input model with up to 8 states, whenever the stable half of the
    /// Hamiltonian polynomial $\det(sI-H) = (-1)^n\varphi(s)\varphi(-s)$ can be written in real square roots. That is the case when each
    /// irreducible factor over $\mathbb{Q}$ is linear, quadratic, $s^4 + c_2 s^2 + c_0$, or has all its roots on one side of the
    /// imaginary axis. The gain is Ackermann's $K = e_n^T W_c^{-1}\varphi(A)$; $P$ solves the linear equations $B^TP = rK$ and
    /// $A^TP + PA = rK^TK - Q$. For the chain of three integrators with $Q = \operatorname{diag}(1, 0, 0)$, $r = 1$:
    /// $H$ has $s^6 - 1$, $\varphi = s^3 + 2s^2 + 2s + 1$ and $K = (1, 2, 2)$.
    /// </summary>
    /// <param name="system">The model $\dot x = Ax + Bu$ with one input.</param>
    /// <param name="q">The state weight $Q$ (symmetric, positive semidefinite, rational).</param>
    /// <param name="r">The input weight, positive.</param>
    /// <returns>The gain, the closed-loop polynomial $\varphi$ and <see cref="ExactLqrResult.RiccatiMatrix"/>.</returns>
    /// <exception cref="ArgumentException">A weight has the wrong size or sign, or there are more than 8 states.</exception>
    /// <exception cref="NotSupportedException">More than one input, or $\varphi$ needs other than square roots; use
    /// <see cref="Continuous(StateSpace, Matrix, Matrix, int)"/>.</exception>
    /// <exception cref="InvalidOperationException">Not controllable, or the Hamiltonian has roots on the imaginary axis (no stabilising solution).</exception>
    public static ExactLqrResult Continuous(StateSpace system, Matrix q, Rational r)
    {
        ArgumentNullException.ThrowIfNull(system); ArgumentNullException.ThrowIfNull(q);
        if (system.Inputs != 1)
        {
            throw new NotSupportedException("The closed form is for one input; see ContinuousRational and the digits overload.");
        }

        var (a, b, qm, _) = CheckExact(system, q, new Matrix(new Expression[,] { { Expression.Constant(r) } }));
        int n = a.GetLength(0);
        using var section = Steps.Section("Exact linear-quadratic regulator from the stable Hamiltonian polynomial");

        // r_i = e_n^T Wc^-1 A^i
        var wc = new Rational[n, n];
        var column = b;
        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < n; i++)
            {
                wc[i, j] = column[i, 0];
            }

            column = RMat.Mul(a, column);
        }

        var inverse = RMat.Inverse(wc) ?? throw new InvalidOperationException("The system is not controllable.");
        var phi = StablePolynomial(Hamiltonian(a, b, qm, new Rational[,] { { r } }))
            ?? throw new NotSupportedException("The stable Hamiltonian polynomial needs more than square roots; use the digits overload.");

        var row = new Rational[1, n];
        for (int j = 0; j < n; j++)
        {
            row[0, j] = inverse[n - 1, j];
        }

        var k = new Expression[n];
        Array.Fill(k, Expression.Constant(Rational.Zero));
        for (int i = 0; i <= n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (!row[0, j].IsZero)
                {
                    k[j] += phi[i] * Expression.Constant(row[0, j]);
                }
            }

            row = RMat.Mul(row, a);
        }

        k = [.. k.Select(v => v.Tidy())];
        Steps.AddFormula("Gain by Ackermann's formula", @"K = e_n^T W_c^{-1}\varphi(A)");
        return new ExactLqrResult(null, ImmutableCollectionsMarshal.AsImmutableArray(k), [.. phi.Reverse()])
        {
            RiccatiMatrix = SolveRiccatiEntries(a, b, qm, r, k),
        };
    }

    /// <summary>
    /// The continuous-time solution with rational $P$ and $K$, for any number of inputs and up to 8 states, or <c>null</c> when the stable
    /// half $\varphi$ of the Hamiltonian polynomial has irrational coefficients. For a rational $\varphi$ the stable subspace is the kernel
    /// of $\varphi(H)$, so $\varphi(H)\begin{bmatrix} I \\ P \end{bmatrix} = 0$ is a rational linear system. The result satisfies the
    /// Riccati equation exactly and the Routh test of $A - BK$; both are checked.
    /// </summary>
    /// <param name="system">The model $\dot x = Ax + Bu$.</param>
    /// <param name="q">The state weight $Q$ (symmetric, positive semidefinite, rational).</param>
    /// <param name="r">The input weight $R$ (symmetric, positive definite, rational).</param>
    /// <exception cref="ArgumentException">A weight has the wrong size or sign, or there are more than 8 states.</exception>
    /// <exception cref="InvalidOperationException">No stabilising solution exists.</exception>
    public static RationalLqrResult? ContinuousRational(StateSpace system, Matrix q, Matrix r)
    {
        ArgumentNullException.ThrowIfNull(system); ArgumentNullException.ThrowIfNull(q); ArgumentNullException.ThrowIfNull(r);
        var (a, b, qm, rm) = CheckExact(system, q, r);
        int n = a.GetLength(0);
        var h = Hamiltonian(a, b, qm, rm);
        var phi = StablePolynomial(h);
        if (phi is null || phi.Any(c => c is not ConstantExpression))
        {
            return null;
        }

        Rational[,] value = null!;
        var identity = RMat.Identity(2 * n);
        for (int i = n; i >= 0; i--)
        {
            var term = RMat.Scale(identity, ((ConstantExpression)phi[i]).Value);
            value = i == n ? term : RMat.Add(RMat.Mul(value, h), term);
        }

        // [M2; M4] P = -[M1; M3], by Gauss-Jordan on the augmented matrix
        var augmented = new Rational[2 * n, 2 * n];
        for (int i = 0; i < 2 * n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                augmented[i, j] = value[i, j + n];
                augmented[i, j + n] = -value[i, j];
            }
        }

        for (int c = 0; c < n; c++)
        {
            int pivot = c;
            while (pivot < 2 * n && augmented[pivot, c].IsZero)
            {
                pivot++;
            }

            if (pivot == 2 * n)
            {
                throw new InvalidOperationException("The stable subspace has no basis of the form [I; P]: no stabilising Riccati solution.");
            }

            for (int j = 0; j < 2 * n; j++)
            {
                (augmented[c, j], augmented[pivot, j]) = (augmented[pivot, j], augmented[c, j]);
            }

            var scale = Rational.One / augmented[c, c];
            for (int j = 0; j < 2 * n; j++)
            {
                augmented[c, j] *= scale;
            }

            for (int i = 0; i < 2 * n; i++)
            {
                var factor = augmented[i, c];
                if (i == c || factor.IsZero)
                {
                    continue;
                }

                for (int j = 0; j < 2 * n; j++)
                {
                    augmented[i, j] -= factor * augmented[c, j];
                }
            }
        }

        var p = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                p[i, j] = augmented[i, j + n];
            }
        }

        var bt = RMat.Transpose(b);
        var inverseR = RMat.Inverse(rm) ?? throw new ArgumentException("R must be invertible.", nameof(r));
        var k = RMat.Mul(RMat.Mul(inverseR, bt), p);
        var residual = RMat.Add(RMat.Add(RMat.Mul(RMat.Transpose(a), p), RMat.Mul(p, a)),
            RMat.Add(qm, RMat.Mul(RMat.Mul(p, b), k), subtract: true));
        bool symmetric = RMat.Add(p, RMat.Transpose(p), subtract: true).Cast<Rational>().All(x => x.IsZero);
        if (!symmetric || residual.Cast<Rational>().Any(x => !x.IsZero)
            || !Routh.Analyze(RMat.CharPoly(RMat.Add(a, RMat.Mul(b, k), subtract: true))).IsStable)
        {
            throw new InvalidOperationException("There is no stabilising Riccati solution.");
        }

        Steps.Add("phi(H) [I; P] = 0 with the rational stable Hamiltonian polynomial phi; K = R^-1 B^T P");
        return new RationalLqrResult(RMat.ToMatrix(p), RMat.ToMatrix(k));
    }

    private static (Rational[,] A, Rational[,] B, Rational[,] Q, Rational[,] R) CheckExact(StateSpace system, Matrix q, Matrix r)
    {
        int n = system.States, m = system.Inputs;
        if (n < 1 || n > RMat.Limit)
        {
            throw new ArgumentException($"Between 1 and {RMat.Limit} states are supported.", nameof(system));
        }

        if (q.Rows != n || q.Columns != n || r.Rows != m || r.Columns != m)
        {
            throw new ArgumentException("Q must be n x n and R m x m.", nameof(q));
        }

        var qm = RMat.From(q);
        var rm = RMat.From(r);

        // a symmetric matrix is positive (semi)definite exactly if det(sI + M) has positive (nonnegative) coefficients
        static bool Definite(Rational[,] x, bool strict)
        {
            bool symmetric = RMat.Add(x, RMat.Transpose(x), subtract: true).Cast<Rational>().All(v => v.IsZero);
            var p = RMat.CharPoly(RMat.Scale(x, -1));
            return symmetric && Enumerable.Range(0, p.Degree).All(i => strict ? p[i].IsPositive : !p[i].IsNegative);
        }

        if (!Definite(qm, strict: false))
        {
            throw new ArgumentException("Q must be symmetric and positive semidefinite.", nameof(q));
        }

        if (!Definite(rm, strict: true))
        {
            throw new ArgumentException("R must be symmetric and positive definite.", nameof(r));
        }

        return (RMat.From(system.A), RMat.From(system.B), qm, rm);
    }

    private static Rational[,] Hamiltonian(Rational[,] a, Rational[,] b, Rational[,] q, Rational[,] r)
    {
        int n = a.GetLength(0);
        var g = RMat.Mul(RMat.Mul(b, RMat.Inverse(r) ?? throw new ArgumentException("R must be invertible.", nameof(r))), RMat.Transpose(b));
        var h = new Rational[2 * n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                h[i, j] = a[i, j]; h[i, j + n] = -g[i, j]; h[i + n, j] = -q[i, j]; h[i + n, j + n] = -a[j, i];
            }
        }

        return h;
    }

    // the monic polynomial (ascending coefficients) with the roots of det(sI - H) in the open left half plane, or null without a radical form
    private static Expression[]? StablePolynomial(Rational[,] h)
    {
        var characteristic = RMat.CharPoly(h);
        var factors = PolynomialRoots.Factor(characteristic.Coefficients).Factors
            .Select(f => (Factor: f.Factor.MakeMonic(), f.Multiplicity)).ToList();
        var parts = new List<Expression[]>();
        var done = new HashSet<string>();
        foreach (var (factor, multiplicity) in factors)
        {
            int degree = factor.Degree;
            if (degree == 0)
            {
                continue;
            }

            if (factor[0].IsZero)
            {
                throw new InvalidOperationException("The Hamiltonian has the root 0: there is no stabilising solution.");
            }

            var mirror = Polynomial.Of([.. Enumerable.Range(0, degree + 1).Select(i => (degree - i) % 2 == 0 ? factor[i] : -factor[i])]);
            if (factor.Equals(mirror))
            {
                // an even factor: each copy gives one half of its roots
                var half = EvenHalf(factor);
                if (half is null)
                {
                    return null;
                }

                for (int i = 0; i < multiplicity; i++)
                {
                    parts.Add(half);
                }

                continue;
            }

            if (done.Contains(mirror.ToString()!))
            {
                continue;
            }

            done.Add(factor.ToString()!);
            // the factor and its mirror image together contribute one stable polynomial of the same degree
            Expression[]? stable;
            if (Routh.Analyze(factor).IsStable)
            {
                stable = Constants(factor);
            }
            else if (Routh.Analyze(mirror).IsStable)
            {
                stable = Constants(mirror);
            }
            else if (degree == 2 && factor[0].IsNegative)
            {
                // real roots of opposite signs: the two negative ones of f(s) f(-s) give s^2 + sqrt(D) s - f(0)
                var discriminant = factor[1] * factor[1] - 4 * factor[0];
                stable = [Expression.Constant(-factor[0]), Expression.Sqrt(Expression.Constant(discriminant)).Tidy(), Expression.Constant(Rational.One)];
            }
            else
            {
                return null;
            }

            for (int i = 0; i < multiplicity; i++)
            {
                parts.Add(stable);
            }
        }

        Expression[] product = [Expression.Constant(Rational.One)];
        foreach (var part in parts)
        {
            var next = new Expression[product.Length + part.Length - 1];
            Array.Fill(next, Expression.Constant(Rational.Zero));
            for (int i = 0; i < product.Length; i++)
            {
                for (int j = 0; j < part.Length; j++)
                {
                    next[i + j] += product[i] * part[j];
                }
            }

            product = [.. next.Select(c => c.Tidy())];
        }

        return product;

        static Expression[] Constants(Polynomial<Rational> p) => [.. Enumerable.Range(0, p.Degree + 1).Select(i => (Expression)Expression.Constant(p[i]))];
    }

    // the stable half of an irreducible even polynomial: s^2 - a, or s^4 + c2 s^2 + c0
    private static Expression[]? EvenHalf(Polynomial<Rational> factor)
    {
        const string onAxis = "The Hamiltonian has roots on the imaginary axis: there is no stabilising solution.";
        var one = Expression.Constant(Rational.One);
        if (factor.Degree == 2)
        {
            var a = -factor[0];
            return a.IsPositive
                ? [Expression.Sqrt(Expression.Constant(a)).Tidy(), one]
                : throw new InvalidOperationException(onAxis);
        }

        if (factor.Degree != 4)
        {
            return null;
        }

        // (s^2 + alpha s + beta)(s^2 - alpha s + beta) = s^4 + (2 beta - alpha^2) s^2 + beta^2
        Rational c0 = factor[0], c2 = factor[2];
        if (!c0.IsPositive || (!c2.IsNegative && c2 * c2 >= 4 * c0))
        {
            throw new InvalidOperationException(onAxis);
        }

        var beta = Expression.Sqrt(Expression.Constant(c0)).Tidy();
        return [beta, Expression.Sqrt(2 * beta - Expression.Constant(c2)).Tidy(), one];
    }
}
