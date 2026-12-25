using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>
/// A continuous-time linear state-space model $\dot x = A x + B u$, $y = C x + D u$ with constant (rational) matrices.
/// </summary>
/// <remarks>
/// Controllability and observability are decided by the rank of $[B\ AB\ \dots\ A^{n-1}B]$ and of the stacked matrix
/// $[C;\ CA;\ \dots;\ CA^{n-1}]$; the transfer function of a single-input single-output model is $C(sI-A)^{-1}B + D$,
/// computed exactly with the Faddeev–LeVerrier recursion for $\operatorname{adj}(sI-A)$.
/// </remarks>
public sealed partial class StateSpace
{
    /// <summary>The state matrix $A$ ($n \times n$).</summary>
    public Matrix A { get; }

    /// <summary>The input matrix $B$ ($n \times m$).</summary>
    public Matrix B { get; }

    /// <summary>The output matrix $C$ ($p \times n$).</summary>
    public Matrix C { get; }

    /// <summary>The feed-through matrix $D$ ($p \times m$).</summary>
    public Matrix D { get; }

    /// <summary>Creates the model; the shapes must fit ($A$ square, $B$ with $n$ rows, $C$ with $n$ columns, $D$ of size $p \times m$).</summary>
    public StateSpace(Matrix a, Matrix b, Matrix c, Matrix d)
    {
        ArgumentNullException.ThrowIfNull(a); ArgumentNullException.ThrowIfNull(b); ArgumentNullException.ThrowIfNull(c); ArgumentNullException.ThrowIfNull(d);
        if (!a.IsSquare)
        {
            throw new ArgumentException("A must be square.", nameof(a));
        }

        if (b.Rows != a.Rows)
        {
            throw new ArgumentException("B must have as many rows as A.", nameof(b));
        }

        if (c.Columns != a.Rows)
        {
            throw new ArgumentException("C must have as many columns as A.", nameof(c));
        }

        if (d.Rows != c.Rows || d.Columns != b.Columns)
        {
            throw new ArgumentException("D must be (outputs x inputs).", nameof(d));
        }

        (A, B, C, D) = (a, b, c, d);
    }

    /// <summary>Creates a model without feed-through ($D = 0$).</summary>
    public StateSpace(Matrix a, Matrix b, Matrix c) : this(a, b, c, Matrix.Zero(c.Rows, b.Columns)) { }

    /// <summary>The number of states $n$.</summary>
    public int States => A.Rows;

    /// <summary>The number of inputs $m$.</summary>
    public int Inputs => B.Columns;

    /// <summary>The number of outputs $p$.</summary>
    public int Outputs => C.Rows;

    /// <summary>The controllability matrix $[B\ AB\ A^2B\ \dots\ A^{n-1}B]$ ($n \times nm$).</summary>
    public Matrix ControllabilityMatrix
    {
        get
        {
            var blocks = new List<Matrix>();
            var current = B;
            for (int k = 0; k < States; k++) { blocks.Add(current); current = A * current; }
            return Concatenate(blocks, horizontal: true);
        }
    }

    /// <summary>The observability matrix $[C;\ CA;\ \dots;\ CA^{n-1}]$ ($np \times n$).</summary>
    public Matrix ObservabilityMatrix
    {
        get
        {
            var blocks = new List<Matrix>();
            var current = C;
            for (int k = 0; k < States; k++) { blocks.Add(current); current = current * A; }
            return Concatenate(blocks, horizontal: false);
        }
    }

    /// <summary>The rank of the controllability matrix.</summary>
    public int ControllabilityRank => LinearSystems.Rank(ControllabilityMatrix);

    /// <summary>The rank of the observability matrix.</summary>
    public int ObservabilityRank => LinearSystems.Rank(ObservabilityMatrix);

    /// <summary>Whether the controllability matrix has full rank $n$ (every state can be steered).</summary>
    public bool IsControllable
    {
        get
        {
            int r = ControllabilityRank;
            Steps.Add($"rank [B AB ... A^{States - 1}B] = {r} {(r == States ? "=" : "<")} n = {States}");
            return r == States;
        }
    }

    /// <summary>Whether the observability matrix has full rank $n$ (every state can be reconstructed from the output).</summary>
    public bool IsObservable
    {
        get
        {
            int r = ObservabilityRank;
            Steps.Add($"rank [C; CA; ...; CA^{States - 1}] = {r} {(r == States ? "=" : "<")} n = {States}");
            return r == States;
        }
    }

    /// <summary>The characteristic polynomial $\det(sI - A)$ (monic, over $\mathbb{Q}$).</summary>
    public Polynomial<Rational> CharacteristicPolynomial => Faddeev().Characteristic;

    /// <summary>The poles: the eigenvalues of $A$ (roots of the characteristic polynomial), exact where possible.</summary>
    public ImmutableArray<PolynomialRoot> Poles => PolynomialRoots.Roots(CharacteristicPolynomial.Coefficients);

    /// <summary>Whether all eigenvalues of $A$ lie in the open left half plane (exact, Routh–Hurwitz).</summary>
    public bool IsStable => Routh.Analyze(CharacteristicPolynomial).IsStable;

    /// <summary>
    /// The transfer function $C(sI - A)^{-1}B + D$ of a single-input single-output model, in lowest terms
    /// (uncontrollable or unobservable modes cancel).
    /// </summary>
    /// <exception cref="NotSupportedException">The model has more than one input or output; use <see cref="ToTransferMatrix"/> then.</exception>
    public TransferFunction ToTransferFunction()
    {
        if (Inputs != 1 || Outputs != 1)
        {
            throw new NotSupportedException("Only single-input single-output models have a scalar transfer function; use ToTransferMatrix() for several inputs or outputs.");
        }

        var (p, adj) = Faddeev();
        var c = ToRational(C);
        var b = ToRational(B);
        var d = ToRational(D)[0, 0];
        int n = States;
        // C adj(sI-A) B = sum_k s^{n-1-k} C N_k B
        var numerator = Polynomial.Of();
        for (int k = 0; k < n; k++)
        {
            Rational v = Rational.Zero;
            var nb = Multiply(adj[k], b);
            for (int i = 0; i < n; i++)
            {
                v += c[0, i] * nb[i, 0];
            }

            numerator += Polynomial.Monomial(v, n - 1 - k);
        }
        numerator += p.Scale(d);
        Steps.AddFormula("G(s) = C adj(sI - A) B / det(sI - A) + D", $"\\frac{{{numerator.ToLatex("s")}}}{{{p.ToLatex("s")}}}");
        return new TransferFunction(numerator, p);
    }

    /// <summary>
    /// The controllable canonical form of a proper transfer function: with $D(s) = s^n + a_{n-1}s^{n-1} + \dots + a_0$ the matrix $A$
    /// is the companion matrix (ones on the superdiagonal, last row $-a_0, \dots, -a_{n-1}$), $B = e_n$, $C = (b_0, \dots, b_{n-1})$ the
    /// coefficients of the strictly proper part of the numerator and $D$ the constant $\lim_{s\to\infty} G(s)$.
    /// </summary>
    /// <exception cref="ArgumentException">The transfer function is improper.</exception>
    /// <exception cref="NotSupportedException">The transfer function is a constant (a model without states).</exception>
    public static StateSpace FromTransferFunction(TransferFunction g)
    {
        ArgumentNullException.ThrowIfNull(g);
        if (!g.IsProper)
        {
            throw new ArgumentException("An improper transfer function has no state-space realization.", nameof(g));
        }

        int n = g.Order;
        if (n == 0)
        {
            throw new NotSupportedException("A static gain has no states.");
        }

        var den = g.Denominator;
        var (q, r) = g.Numerator.DivRem(den);   // q is the constant feed-through, r has degree < n
        var a = new Expression[n, n];
        var bm = new Expression[n, 1];
        var cm = new Expression[1, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = Expression.Constant(i == n - 1 ? -den[j] : (j == i + 1 ? Rational.One : Rational.Zero));
            }

            bm[i, 0] = Expression.Constant(i == n - 1 ? Rational.One : Rational.Zero);
            cm[0, i] = Expression.Constant(r[i]);
        }
        var dm = new Expression[1, 1] { { Expression.Constant(q.IsZero ? Rational.Zero : q[0]) } };
        Steps.Add("Controllable canonical form: companion matrix of the denominator, B = e_n, C = coefficients of the remainder, D = feed-through");
        return new StateSpace(new Matrix(a), new Matrix(bm), new Matrix(cm), new Matrix(dm));
    }

    /// <summary>The controllable canonical form of <paramref name="g"/> (see <see cref="FromTransferFunction"/>).</summary>
    public static implicit operator StateSpace(TransferFunction g) => FromTransferFunction(g);

    // ---- exact helpers ----

    private (Polynomial<Rational> Characteristic, Rational[][,] Adjugate) Faddeev()
    {
        int n = States;
        var a = ToRational(A);
        // N_0 = I, c_n = 1; c_{n-k} = -tr(A N_{k-1}) / k, N_k = A N_{k-1} + c_{n-k} I; adj(sI - A) = sum_k N_{k-1} s^{n-k}
        var coefficients = new Rational[n + 1];
        coefficients[n] = Rational.One;
        var nk = new Rational[n][,];
        var current = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            current[i, i] = Rational.One;
        }

        nk[0] = current;
        for (int k = 1; k <= n; k++)
        {
            var an = Multiply(a, nk[k - 1]);
            Rational trace = Rational.Zero;
            for (int i = 0; i < n; i++)
            {
                trace += an[i, i];
            }

            var c = -trace / new Rational(k);
            coefficients[n - k] = c;
            if (k < n)
            {
                for (int i = 0; i < n; i++)
                {
                    an[i, i] += c;
                }

                nk[k] = an;
            }
        }
        return (Polynomial.Of(coefficients), nk);
    }

    private static Rational[,] ToRational(Matrix m)
    {
        var r = new Rational[m.Rows, m.Columns];
        var empty = new Dictionary<string, Rational>();
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                try { r[i, j] = m[i, j].Evaluate(empty); }
                catch (Exception e) when (e is not OutOfMemoryException) { throw new NotSupportedException($"Entry ({i}, {j}) = {m[i, j]} is not a rational constant; symbolic entries are not supported here.", e); }
            }
        }

        return r;
    }

    private static Rational[,] Multiply(Rational[,] x, Rational[,] y)
    {
        int n = x.GetLength(0), m = y.GetLength(1), k = x.GetLength(1);
        var r = new Rational[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                Rational v = Rational.Zero;
                for (int l = 0; l < k; l++)
                {
                    v += x[i, l] * y[l, j];
                }

                r[i, j] = v;
            }
        }

        return r;
    }

    private static Matrix Concatenate(List<Matrix> blocks, bool horizontal)
    {
        int rows = horizontal ? blocks[0].Rows : blocks.Sum(b => b.Rows);
        int cols = horizontal ? blocks.Sum(b => b.Columns) : blocks[0].Columns;
        var e = new Expression[rows, cols];
        int offset = 0;
        foreach (var b in blocks)
        {
            for (int i = 0; i < b.Rows; i++)
            {
                for (int j = 0; j < b.Columns; j++)
                {
                    e[horizontal ? i : offset + i, horizontal ? offset + j : j] = b[i, j].Tidy();
                }
            }

            offset += horizontal ? b.Columns : b.Rows;
        }
        return new Matrix(e);
    }
}
