using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>
/// The zero-order-hold pair $A_d$, $B_d$ with symbolic exponentials $e^{\lambda_i T_s}$ (see <see cref="StateSpace.ZeroOrderHoldSymbolic(Rational)"/>).
/// </summary>
/// <param name="Ad">$A_d = e^{AT_s}$.</param>
/// <param name="Bd">$B_d = \int_0^{T_s} e^{A\tau}\,d\tau\,B$.</param>
/// <param name="SampleTime">The sample time $T_s$.</param>
public sealed record SymbolicZeroOrderHold(Matrix Ad, Matrix Bd, Rational SampleTime);

public sealed partial class StateSpace
{
    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public SymbolicZeroOrderHold ZeroOrderHoldSymbolic(DurationValue sampleTime) =>
        ZeroOrderHoldSymbolic(sampleTime.Seconds);

    /// <summary>
    /// The exact zero-order hold.
    /// For $A$ diagonalisable over $\mathbb{Q}$, with $A = V\Lambda V^{-1}$, $A_d = e^{AT_s} = V\,\operatorname{diag}(e^{\lambda_i T_s})\,V^{-1}$ and
    /// $B_d = \int_0^{T_s} e^{A\tau}\,d\tau\,B = V\,\operatorname{diag}\!\big((e^{\lambda_i T_s}-1)/\lambda_i\big)\,V^{-1}B$.
    /// Otherwise (defective $A$, complex or irrational pairs) the entries are read at $t = T_s$ from
    /// $e^{At} = \mathcal{L}^{-1}\{(sI-A)^{-1}\}$ and $\mathcal{L}^{-1}\{(sI-A)^{-1}B/s\}$.
    /// A factor $f$ of degree 3 or more in the denominator of an entry, $f^k \mid D$, contributes the sum of the residues at its roots,
    /// $\sum_{f(\alpha)=0} q(\alpha) e^{\alpha T_s}$ with $q \in \mathbb{Q}[\alpha]/(f)$ (a <see cref="Core.Solving.RootSumExpression"/>).
    /// The entries are symbolic (exponentials, sines, cosines, roots and sums over roots), so they are exact and evaluate to any number of digits.
    /// </summary>
    /// <param name="sampleTime">The sample time, positive.</param>
    /// <exception cref="ArgumentException">The sample time is not positive, or the model has more than 16 states.</exception>
    /// <exception cref="NotSupportedException">The model has no states.</exception>
    public SymbolicZeroOrderHold ZeroOrderHoldSymbolic(Rational sampleTime)
    {
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        int n = States, m = Inputs;
        if (n == 0)
        {
            throw new NotSupportedException("The model has no states.");
        }

        if (n > DMat.Limit)
        {
            throw new ArgumentException($"At most {DMat.Limit} states are supported.");
        }

        var a = RMat.From(A); var b = RMat.From(B);
        using var section = Steps.Section("Exact zero-order hold through the eigen-decomposition");

        var candidates = new List<Rational>();
        foreach (var root in PolynomialRoots.Roots(CharacteristicPolynomial.Coefficients))
        {
            if (root.IsExact && root.Imaginary.IsZero && CharacteristicPolynomial.Evaluate(root.Real).IsZero)
            {
                candidates.Add(root.Real);
            }
        }

        var values = new List<Rational>();
        var vectors = new List<Rational[]>();
        foreach (var lambda in candidates.Distinct())
        {
            foreach (var v in RationalNullSpace(RMat.Add(a, RMat.Scale(RMat.Identity(n), lambda), subtract: true)))
            {
                values.Add(lambda);
                vectors.Add(v);
            }
        }
        if (vectors.Count != n)
        {
            return ZeroOrderHoldByResolvent(sampleTime);
        }

        Steps.Add($"{n} independent rational eigenvectors: A = V diag(lambda) V^-1");

        var vm = new Rational[n, n];
        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < n; i++)
            {
                vm[i, j] = vectors[j][i];
            }
        }

        var vinv = RMat.Inverse(vm) ?? throw new InvalidOperationException("The eigenvectors are dependent.");
        var vinvB = RMat.Mul(vinv, b);

        var expo = new Expression[n];
        var phi = new Expression[n];
        for (int k = 0; k < n; k++)
        {
            expo[k] = Expression.Exp(Expression.Constant(values[k] * sampleTime));
            phi[k] = values[k].IsZero
                ? Expression.Constant(sampleTime)
                : (expo[k] - Expression.Constant(Rational.One)) * Expression.Constant(Rational.One / values[k]);
        }

        var ad = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                Expression sum = Expression.Constant(Rational.Zero);
                for (int k = 0; k < n; k++)
                {
                    sum += Expression.Constant(vm[i, k]) * expo[k] * Expression.Constant(vinv[k, j]);
                }

                ad[i, j] = sum;
            }
        }

        var bd = new Expression[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                Expression sum = Expression.Constant(Rational.Zero);
                for (int k = 0; k < n; k++)
                {
                    sum += Expression.Constant(vm[i, k]) * phi[k] * Expression.Constant(vinvB[k, j]);
                }

                bd[i, j] = sum;
            }
        }

        Steps.Add("Ad = V diag(e^(lambda Ts)) V^-1, Bd = V diag(phi) V^-1 B with phi = (e^(lambda Ts) - 1)/lambda");
        return new SymbolicZeroOrderHold(new Matrix(ad), new Matrix(bd), sampleTime);
    }

    // e^{At} = L^-1{(sI - A)^-1} and int_0^t e^{A tau} dtau B = L^-1{(sI - A)^-1 B / s}, entry by entry.
    // Covers defective matrices and quadratic factors (complex or irrational pairs), which have no rational eigenvector basis.
    private SymbolicZeroOrderHold ZeroOrderHoldByResolvent(Rational sampleTime)
    {
        Steps.Add("No rational eigenvector basis: Ad = L^-1{(sI - A)^-1} and Bd = L^-1{(sI - A)^-1 B / s}, both at t = Ts");
        var identity = Matrix.Identity(States);
        var resolvent = new StateSpace(A, identity, identity).ToTransferMatrix();
        var forced = new StateSpace(A, B, identity).ToTransferMatrix();
        var t = Expression.Variable("t");
        var integrator = new TransferFunction(Polynomial.Of(1), Polynomial.Of(0, 1));

        Expression AtSampleTime(TransferFunction g)
        {
            if (g.Numerator.IsZero)
            {
                return Expression.Constant(Rational.Zero);
            }

            var factors = PolynomialRoots.Factor(g.Denominator.Coefficients).Factors;
            if (factors.All(f => f.Factor.Degree <= 2))
            {
                return Inverse(g);
            }

            // partial fractions: each factor of degree 3 or more by its residues, the others through the inverse Laplace transform
            var leading = g.Denominator.LeadingCoefficient;
            var numerator = g.Numerator * Polynomial.Of(Rational.One / leading);
            var denominator = g.Denominator * Polynomial.Of(Rational.One / leading);
            Expression sum = Expression.Constant(Rational.Zero);
            foreach (var factor in factors)
            {
                var f = factor.Factor.MakeMonic();
                var power = Polynomial.Of(1);
                for (int k = 0; k < factor.Multiplicity; k++)
                {
                    power *= f;
                }

                if (f.Degree > 2)
                {
                    sum += ResidueSum(numerator, denominator, f, factor.Multiplicity, sampleTime);
                    continue;
                }

                var part = numerator * InverseModulo(denominator / power, power) % power;
                if (!part.IsZero)
                {
                    sum += Inverse(new TransferFunction(part, power));
                }
            }

            return sum;
        }

        Expression Inverse(TransferFunction g) => g.ImpulseResponse(t).Substitute(t.Name, Expression.Constant(sampleTime)).Tidy();

        var ad = new Expression[States, States];
        var bd = new Expression[States, Inputs];
        for (int i = 0; i < States; i++)
        {
            for (int j = 0; j < States; j++)
            {
                ad[i, j] = AtSampleTime(resolvent[i, j]);
            }

            for (int j = 0; j < Inputs; j++)
            {
                bd[i, j] = AtSampleTime(forced[i, j] * integrator);
            }
        }

        return new SymbolicZeroOrderHold(new Matrix(ad), new Matrix(bd), sampleTime);
    }

    /// <summary>
    /// The sum over the roots $\alpha$ of $f$ of the residues of $N(s)e^{sT}/D(s)$, where $f^k$ is the full power of $f$ in $D$. With
    /// $D(\alpha+\varepsilon) = \varepsilon^k H(\varepsilon)$ the residue is the coefficient of $\varepsilon^{k-1}$ in
    /// $N(\alpha+\varepsilon)e^{(\alpha+\varepsilon)T}/H(\varepsilon)$, that is $e^{\alpha T}\sum_j T^j c_{k-1-j}(\alpha)/j!$ with the series
    /// coefficients $c_l$ of $N(\alpha+\varepsilon)/H(\varepsilon)$, computed in $\mathbb{Q}[\alpha]/(f)$.
    /// </summary>
    private static Expression ResidueSum(Polynomial<Rational> n, Polynomial<Rational> d, Polynomial<Rational> f, int k, Rational t)
    {
        // the coefficient of e^j in p(alpha + e), reduced modulo f
        Polynomial<Rational> Taylor(Polynomial<Rational> p, int j)
        {
            var c = new Rational[Math.Max(1, p.Degree - j + 1)];
            Rational binomial = 1;
            for (int i = j; i <= p.Degree; i++)
            {
                c[i - j] = binomial * p[i];
                binomial = binomial * (i + 1) / (i + 1 - j);
            }

            return Polynomial.Of(c) % f;
        }

        var h = new Polynomial<Rational>[k];
        for (int j = 0; j < k; j++)
        {
            h[j] = Taylor(d, k + j);
        }

        var inverse = InverseModulo(h[0], f);
        var series = new Polynomial<Rational>[k];
        for (int l = 0; l < k; l++)
        {
            var rest = Taylor(n, l);
            for (int i = 1; i <= l; i++)
            {
                rest -= h[i] * series[l - i] % f;
            }

            series[l] = rest * inverse % f;
        }

        var q = Polynomial.Of(0);
        Rational weight = 1;
        for (int j = 0; j < k; j++)
        {
            q += series[k - 1 - j] * Polynomial.Of(weight);
            weight = weight * t / (j + 1);
        }

        if (q.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        Steps.Add($"Factor of degree {f.Degree}: sum of the residues over its roots");
        return new RootSumExpression(f.Coefficients, alpha =>
        {
            Expression value = Expression.Constant(q[q.Degree]);
            for (int i = q.Degree - 1; i >= 0; i--)
            {
                value = value * alpha + Expression.Constant(q[i]);
            }

            return value * Expression.Exp(alpha * Expression.Constant(t));
        });
    }

    // a^-1 modulo m for coprime polynomials, by the extended Euclidean algorithm
    private static Polynomial<Rational> InverseModulo(Polynomial<Rational> a, Polynomial<Rational> m)
    {
        var (r0, r1) = (m, a % m);
        var (s0, s1) = (Polynomial.Of(0), Polynomial.Of(1));
        while (r1.Degree > 0)
        {
            var (quotient, remainder) = r0.DivRem(r1);
            (r0, r1) = (r1, remainder);
            (s0, s1) = (s1, s0 - quotient * s1);
        }

        return r1.IsZero
            ? throw new InvalidOperationException("The polynomials are not coprime.")
            : s1 * Polynomial.Of(Rational.One / r1[0]) % m;
    }

    /// <summary>A basis of the rational null space of a matrix, by Gauss–Jordan elimination.</summary>
    private static List<Rational[]> RationalNullSpace(Rational[,] matrix)
    {
        int rows = matrix.GetLength(0), cols = matrix.GetLength(1);
        var a = (Rational[,])matrix.Clone();
        var pivotCols = new List<int>();
        int r = 0;
        for (int c = 0; c < cols && r < rows; c++)
        {
            int piv = -1;
            for (int i = r; i < rows; i++)
            {
                if (!a[i, c].IsZero) { piv = i; break; }
            }

            if (piv < 0)
            {
                continue;
            }

            for (int j = 0; j < cols; j++)
            {
                (a[r, j], a[piv, j]) = (a[piv, j], a[r, j]);
            }

            var pivot = a[r, c];
            for (int j = 0; j < cols; j++)
            {
                a[r, j] /= pivot;
            }

            for (int i = 0; i < rows; i++)
            {
                if (i == r || a[i, c].IsZero)
                {
                    continue;
                }

                var f = a[i, c];
                for (int j = 0; j < cols; j++)
                {
                    a[i, j] -= f * a[r, j];
                }
            }
            pivotCols.Add(c);
            r++;
        }
        var basis = new List<Rational[]>();
        for (int free = 0; free < cols; free++)
        {
            if (pivotCols.Contains(free))
            {
                continue;
            }

            var v = new Rational[cols];
            v[free] = Rational.One;
            for (int k = 0; k < pivotCols.Count; k++)
            {
                v[pivotCols[k]] = -a[k, free];
            }

            basis.Add(v);
        }
        return basis;
    }
}
