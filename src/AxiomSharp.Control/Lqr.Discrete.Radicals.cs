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
    private const int MaxDiscreteStates = 4;

    /// <summary>
    /// The exact discrete-time solution for a controllable single-input model $x_{k+1} = Ax_k + bu_k$ with up to 4 states. The closed-loop
    /// polynomial $\varphi$ is the spectral factor of
    /// $F(z) = r\,a(z)a(z^{-1}) + v(z^{-1})^TQ\,v(z) = \rho\,\varphi(z)\varphi(z^{-1})$ with $a(z) = \det(zI-A)$, $v(z) = \operatorname{adj}(zI-A)b$
    /// and $\rho = r + b^TPb$. Since $F$ is reciprocal, it is a polynomial $G$ in $x = z + z^{-1}$; each root $x$ gives the root of
    /// $z^2 - xz + 1$ inside the unit circle. $K$ follows from Ackermann's formula and $P$ from the linear equations
    /// $P - A^TPA = Q - \rho K^TK$, $b^TPA = \rho K$, $b^TPb = \rho - r$. The solution is in square roots when the irreducible factors of
    /// $G$ over $\mathbb{Q}$ are linear or quadratic; a factor of higher degree with only real roots uses
    /// <see cref="RootOfExpression"/>. For $a = b = q = r = 1$: $P = (1+\sqrt5)/2$.
    /// </summary>
    /// <param name="system">The model; its matrices are read as the discrete $A$, $b$.</param>
    /// <param name="q">The state weight $Q$ (symmetric, positive semidefinite, rational).</param>
    /// <param name="r">The input weight, positive.</param>
    /// <returns>The gain of $u_k = -Kx_k$, the closed-loop polynomial and <see cref="ExactLqrResult.RiccatiMatrix"/>.</returns>
    /// <exception cref="ArgumentException">A weight has the wrong size or sign, or there are more than 4 states.</exception>
    /// <exception cref="NotSupportedException">More than one input, or a factor of degree 3 or more with complex roots; use
    /// <see cref="Discrete(StateSpace, Matrix, Matrix, int)"/>.</exception>
    /// <exception cref="InvalidOperationException">Not controllable, or a root on the unit circle (no stabilising solution).</exception>
    public static ExactLqrResult Discrete(StateSpace system, Matrix q, Rational r)
    {
        var (p, k, phi, _) = SolveDiscreteClosedForm(system, q, r);
        return new ExactLqrResult(null, ImmutableCollectionsMarshal.AsImmutableArray(k), ImmutableCollectionsMarshal.AsImmutableArray(phi)) { RiccatiMatrix = new Matrix(p) };
    }

    // P, K, phi (descending) and rho = r + b^T P b
    internal static (Expression[,] P, Expression[] K, Expression[] Phi, Expression Rho) SolveDiscreteClosedForm(StateSpace system, Matrix q, Rational r)
    {
        ArgumentNullException.ThrowIfNull(system); ArgumentNullException.ThrowIfNull(q);
        if (system.Inputs != 1)
        {
            throw new NotSupportedException("The closed form is for one input; use the digits overload.");
        }

        if (system.States > MaxDiscreteStates)
        {
            throw new ArgumentException($"The discrete closed form is for up to {MaxDiscreteStates} states; use the digits overload.", nameof(system));
        }

        var (a, b, qm, _) = CheckExact(system, q, new Matrix(new Expression[,] { { Expression.Constant(r) } }));
        int n = a.GetLength(0);
        using var section = Steps.Section("Exact discrete linear-quadratic regulator by spectral factorisation");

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

        // a(z) = sum alpha_k z^k and v(z) = adj(zI - A) b = sum v_k z^k
        var alpha = RMat.CharPoly(a);
        var v = new Rational[n][,];
        v[n - 1] = b;
        for (int i = n - 1; i > 0; i--)
        {
            v[i - 1] = RMat.Add(RMat.Mul(a, v[i]), RMat.Scale(b, alpha[i]));
        }

        var f = new Rational[n + 1];
        for (int d = 0; d <= n; d++)
        {
            for (int i = 0; i + d <= n; i++)
            {
                f[d] += r * alpha[i] * alpha[i + d];
            }

            for (int i = 0; i + d < n; i++)
            {
                f[d] += RMat.Mul(RMat.Mul(RMat.Transpose(v[i]), qm), v[i + d])[0, 0];
            }
        }

        // F(z) = f_0 + sum f_d (z^d + z^-d) = G(x) with x = z + 1/z
        var g = Polynomial.Of([f[0]]);
        var x = Polynomial.Of([Rational.Zero, Rational.One]);
        var previous = Polynomial.Of([new Rational(2)]);
        var current = x;
        for (int d = 1; d <= n; d++)
        {
            g += current * Polynomial.Of([f[d]]);
            (previous, current) = (current, (x * current) - previous);
        }

        var stable = SpectralFactor(g, n);
        var phi = stable; // ascending, monic
        var atOne = Expression.Constant(Rational.Zero) as Expression;
        foreach (var c in phi)
        {
            atOne += c;
        }

        var fAtOne = f[0];
        for (int d = 1; d <= n; d++)
        {
            fAtOne += 2 * f[d];
        }

        atOne = atOne.Tidy();
        var rho = (Expression.Constant(fAtOne) / (atOne * atOne)).Tidy();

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

        k = [.. k.Select(e => e.Tidy())];
        Steps.AddFormula("Gain by Ackermann's formula", @"K = e_n^T W_c^{-1}\varphi(A)");
        var p = SolveDiscreteRiccatiEntries(a, b, qm, r, k, rho);
        return (p, k, [.. phi.Reverse()], rho);
    }

    // the monic polynomial (ascending) with the n roots of F inside the unit circle
    private static Expression[] SpectralFactor(Polynomial<Rational> g, int n)
    {
        const string onCircle = "The optimal closed loop would have a pole on the unit circle: there is no stabilising solution.";
        var parts = new List<Expression[]>();
        var one = Expression.Constant(Rational.One);
        var zero = Expression.Constant(Rational.Zero);
        int m = g.Degree;
        for (int i = m; i < n; i++)
        {
            parts.Add([zero, one]); // a root at z = 0, its mirror image at infinity
        }

        // the root inside the unit circle of z^2 - x z + 1 for a real x with |x| > 2
        Expression[] Real(Expression root, int sign)
        {
            var sqrt = Expression.Sqrt(root * root - Expression.Constant(new Rational(4))).Tidy();
            var z = ((sign > 0 ? root - sqrt : root + sqrt) / Expression.Constant(new Rational(2))).Tidy();
            return [(-z).Tidy(), one];
        }

        if (m > 0)
        {
            foreach (var (raw, multiplicity) in PolynomialRoots.Factor(g.Coefficients).Factors.Select(t => (t.Factor, t.Multiplicity)))
            {
                var factor = raw.MakeMonic();
                if (factor.Degree == 0)
                {
                    continue;
                }

                var local = new List<Expression[]>();
                if (factor.Degree == 1)
                {
                    var root = -factor[0];
                    if (Rational.Abs(root) <= 2)
                    {
                        throw new InvalidOperationException(onCircle);
                    }

                    local.Add(Real(Expression.Constant(root), root.IsPositive ? 1 : -1));
                }
                else if (factor.Degree == 2 && factor[1] * factor[1] > 4 * factor[0])
                {
                    var half = Expression.Constant(-factor[1] / 2);
                    var root = Expression.Sqrt(Expression.Constant((factor[1] * factor[1] / 4) - factor[0])).Tidy();
                    foreach (var (value, surd) in new[]
                    {
                        ((half + root).Tidy(), NumberSystemsReal(-factor[1] / 2, (factor[1] * factor[1] / 4) - factor[0], 1)),
                        ((half - root).Tidy(), NumberSystemsReal(-factor[1] / 2, (factor[1] * factor[1] / 4) - factor[0], -1)),
                    })
                    {
                        if (Core.NumberSystems.Real.Abs(surd) <= 2)
                        {
                            throw new InvalidOperationException(onCircle);
                        }

                        local.Add(Real(value, surd.Sign));
                    }
                }
                else if (factor.Degree == 2)
                {
                    local.Add(ComplexPair(-factor[1] / 2, factor[0] - (factor[1] * factor[1] / 4)));
                }
                else
                {
                    foreach (var root in RootOfExpression.AllRoots([.. factor.Coefficients]))
                    {
                        if (!root.IsReal)
                        {
                            throw new NotSupportedException(
                                "The spectral factor needs complex roots of a polynomial of degree 3 or more; use the digits overload.");
                        }

                        var value = Core.NumberSystems.Real.FromExpression(root);
                        if (Core.NumberSystems.Real.Abs(value) <= 2)
                        {
                            throw new InvalidOperationException(onCircle);
                        }

                        local.Add(Real(root, value.Sign));
                    }
                }

                for (int i = 0; i < multiplicity; i++)
                {
                    parts.AddRange(local);
                }
            }
        }

        Expression[] product = [one];
        foreach (var part in parts)
        {
            var next = new Expression[product.Length + part.Length - 1];
            Array.Fill(next, zero);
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

        static Real NumberSystemsReal(Rational mid, Rational square, int sign) =>
            Core.NumberSystems.Real.Of(mid) + (sign * Core.NumberSystems.Real.Surd(square));
    }

    // x = u +- iv (v^2 = v2 > 0): the two roots z inside the circle are conjugate, rho e^{+-i theta}. With c = rho + 1/rho:
    // u^2/c^2 + v^2/(c^2 - 4) = 1, so c^2 is the larger root t of t^2 - (4 + u^2 + v^2) t + 4 u^2 = 0.
    private static Expression[] ComplexPair(Rational u, Rational v2)
    {
        var sum = 4 + (u * u) + v2;
        var t = ((Expression.Constant(sum) + Expression.Sqrt(Expression.Constant((sum * sum) - (16 * u * u)))) / Expression.Constant(new Rational(2))).Tidy();
        var c = Expression.Sqrt(t).Tidy();
        var radius = ((c - Expression.Sqrt(t - Expression.Constant(new Rational(4)))) / Expression.Constant(new Rational(2))).Tidy();
        var middle = (Expression.Constant(-2 * u) * radius / c).Tidy();
        return [(radius * radius).Tidy(), middle, Expression.Constant(Rational.One)];
    }

    // P - A^T P A = Q - rho K^T K, b^T P A = rho K, b^T P b = rho - r: a linear system with rational matrix whose right side is a
    // rational combination of 1, rho, rho K_j and rho K_i K_j. For a controllable pair its solution is unique.
    private static Expression[,] SolveDiscreteRiccatiEntries(Rational[,] a, Rational[,] b, Rational[,] q, Rational r, Expression[] k, Expression rho)
    {
        int n = a.GetLength(0);
        static int Index(int i, int j) => i >= j ? (i * (i + 1) / 2) + j : (j * (j + 1) / 2) + i;
        int size = n * (n + 1) / 2;
        var atoms = new List<Expression> { Expression.Constant(Rational.One), rho };
        var linear = new int[n];
        var product = new int[size];
        for (int i = 0; i < n; i++)
        {
            linear[i] = atoms.Count;
            atoms.Add(rho * k[i]);
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                product[Index(i, j)] = atoms.Count;
                atoms.Add(rho * k[i] * k[j]);
            }
        }

        var rows = new List<Rational[]>();
        Rational[] NewRow()
        {
            var row = new Rational[size + atoms.Count];
            rows.Add(row);
            return row;
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                var row = NewRow();
                row[Index(i, j)] += Rational.One;
                for (int s = 0; s < n; s++)
                {
                    for (int t = 0; t < n; t++)
                    {
                        row[Index(s, t)] -= a[s, i] * a[t, j];
                    }
                }

                row[size] = q[i, j];
                row[size + product[Index(i, j)]] = Rational.NegativeOne;
            }
        }

        for (int j = 0; j < n; j++)
        {
            var row = NewRow();
            for (int s = 0; s < n; s++)
            {
                for (int t = 0; t < n; t++)
                {
                    row[Index(s, t)] += b[s, 0] * a[t, j];
                }
            }

            row[size + linear[j]] = Rational.One;
        }

        var last = NewRow();
        for (int s = 0; s < n; s++)
        {
            for (int t = 0; t < n; t++)
            {
                last[Index(s, t)] += b[s, 0] * b[t, 0];
            }
        }

        last[size] = -r;
        last[size + 1] = Rational.One;

        for (int c = 0; c < size; c++)
        {
            int pivot = rows.FindIndex(c, row => !row[c].IsZero);
            if (pivot < 0)
            {
                throw new InvalidOperationException("The Riccati equations have no unique solution.");
            }

            (rows[c], rows[pivot]) = (rows[pivot], rows[c]);
            var scale = Rational.One / rows[c][c];
            for (int j = 0; j < rows[c].Length; j++)
            {
                rows[c][j] *= scale;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                var factor = rows[i][c];
                if (i == c || factor.IsZero)
                {
                    continue;
                }

                for (int j = c; j < rows[i].Length; j++)
                {
                    rows[i][j] -= factor * rows[c][j];
                }
            }
        }

        var p = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var row = rows[Index(i, j)];
                Expression sum = Expression.Constant(Rational.Zero);
                for (int t = 0; t < atoms.Count; t++)
                {
                    if (!row[size + t].IsZero)
                    {
                        sum += Expression.Constant(row[size + t]) * atoms[t];
                    }
                }

                p[i, j] = sum.Tidy();
            }
        }

        return p;
    }
}
