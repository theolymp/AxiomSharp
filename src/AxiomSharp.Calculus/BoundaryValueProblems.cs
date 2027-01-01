using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using BigInteger = System.Numerics.BigInteger;

namespace AxiomSharp.Calculus;

/// <summary>Homogeneous boundary condition at one end of an interval.</summary>
public enum BoundaryCondition
{
    /// <summary>Dirichlet: $y = 0$.</summary>
    Dirichlet,
    /// <summary>Neumann: $y' = 0$.</summary>
    Neumann,
}

/// <summary>An eigenvalue $\lambda_n$ with its eigenfunction $y_n$.</summary>
/// <param name="Index">The index $n$.</param>
/// <param name="Eigenvalue">$\lambda_n$ (exact).</param>
/// <param name="Eigenfunction">$y_n(x)$, unnormalised.</param>
public sealed record Eigenpair(int Index, Expression Eigenvalue, Expression Eigenfunction);

/// <summary>A series solution $y = x^{r}\sum_{k\ge0} a_k x^k$ (Frobenius) or $\sum a_k x^k$ (power series).</summary>
/// <param name="Exponent">The exponent $r$ (a root of the indicial equation; $0$ for a power series).</param>
/// <param name="Coefficients">The exact coefficients $a_0 = 1, a_1, \dots$.</param>
/// <param name="Partial">The truncated series as an expression.</param>
public sealed partial record SeriesSolution(Rational Exponent, IReadOnlyList<Rational> Coefficients, Expression Partial);

/// <summary>
/// Linear systems of differential equations, series solutions (Frobenius), Sturm–Liouville eigenvalue problems and separation of
/// variables for the heat, wave and Laplace equations.
/// </summary>
/// <remarks>
/// <para><b>Systems</b> $\mathbf x' = A\mathbf x + \mathbf b(t)$ with a constant rational matrix: $\mathbf x(t) = e^{At}\mathbf x_0 +
/// \int_0^t e^{A(t-s)}\mathbf b(s)\,ds$ (variation of constants), with the exact matrix exponential of LinearAlgebra.</para>
/// <para><b>Frobenius method</b> for $x^2y'' + x\,p(x)\,y' + q(x)\,y = 0$ with polynomials $p = \sum p_k x^k$, $q = \sum q_k x^k$ (rational functions after clearing the denominator)
/// (regular singular point $0$): $y = x^r\sum a_k x^k$ leads to the indicial equation $F(r) = r(r-1) + p_0 r + q_0 = 0$ and
/// the recurrence $a_k F(r + k) = -\sum_{j=1}^{k} a_{k-j}\bigl((r + k - j)\,p_j + q_j\bigr)$. The larger root always gives a
/// solution; the smaller one too unless the roots differ by an integer, where a logarithmic term can be necessary
/// (<see cref="FrobeniusSecondSolution"/>).</para>
/// <para><b>Sturm–Liouville problems</b> $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[0, L]$ with constant $p, r \gt 0$, $q$ and
/// Dirichlet or Neumann conditions: with $k^2 = (\lambda r + q)/p$ the solutions are $\sin kx$, $\cos kx$, and the boundary
/// conditions select $k_n = n\pi/L$ (DD: $\sin$, $n \ge 1$; NN: $\cos$, $n \ge 0$) or $k_n = (2n-1)\pi/(2L)$ (DN: $\sin$; ND:
/// $\cos$), so $\lambda_n = (p\,k_n^2 - q)/r$.</para>
/// <para><b>Separation of variables</b> $u = X(x)\,T(t)$ on $0 \le x \le L$ with $u = 0$ at both ends: the Dirichlet eigenfunctions
/// $\sin(n\pi x/L)$ and the sine coefficients $b_n = \frac2L\int_0^L f(x)\sin\frac{n\pi x}{L}\,dx$ (via <see cref="FourierSeries"/>
/// of the odd extension) give
/// heat $u_t = \alpha^2 u_{xx}$: $u = \sum b_n e^{-\alpha^2 (n\pi/L)^2 t}\sin\frac{n\pi x}{L}$;
/// wave $u_{tt} = c^2 u_{xx}$, $u(x,0) = f$, $u_t(x,0) = g$: $u = \sum \bigl(b_n\cos\frac{cn\pi t}{L} + \frac{L\,\beta_n}{cn\pi}\sin\frac{cn\pi t}{L}\bigr)\sin\frac{n\pi x}{L}$;
/// Laplace $u_{xx} + u_{yy} = 0$ on $[0, a]\times[0, b]$ with $u(x, b) = f(x)$ and $u = 0$ on the other sides:
/// $u = \sum b_n \frac{\sinh(n\pi y/a)}{\sinh(n\pi b/a)}\sin\frac{n\pi x}{a}$.</para>
/// </remarks>
public static partial class BoundaryValueProblems
{
    private static Expression C(Rational r) => Expression.Constant(r);

    // ---- systems ---------------------------------------------------------------------------------------

    /// <summary>The solution of $\mathbf x' = A\mathbf x$, $\mathbf x(0) = \mathbf x_0$ ($\mathbf x_0$ may contain constants $C_i$ for the general solution).</summary>
    public static Vector SolveSystem(Matrix a, Vector x0, Expression t)
    {
        ArgumentNullException.ThrowIfNull(a);
        Steps.AddFormula("Linear system", $"\\mathbf x' = A\\mathbf x, \\quad \\mathbf x = e^{{At}}\\mathbf x_0", "matrix exponential");
        var x = MatrixFunctions.SolveLinearOde(a, x0, t);
        return new Vector([.. Enumerable.Range(0, x.Dimension).Select(i => PolynomialSystems.Normal(x[i]))]);
    }

    /// <summary>The solution of $\mathbf x' = A\mathbf x + \mathbf b(t)$, $\mathbf x(0) = \mathbf x_0$ by variation of constants.</summary>
    public static Vector SolveSystem(Matrix a, Vector x0, Vector b, Expression t)
    {
        ArgumentNullException.ThrowIfNull(b);
        var tv = VariableNames.Of(t);
        var homogeneous = SolveSystem(a, x0, t);
        const string s = "s⁣";
        var sv = Expression.Variable(s);
        // e^{A(t-s)} b(s)
        var e = MatrixFunctions.Exp(a, t - sv);
        var result = new Expression[a.Rows];
        for (int i = 0; i < a.Rows; i++)
        {
            Expression integrand = C(Rational.Zero);
            for (int j = 0; j < a.Columns; j++)
            {
                integrand += e[i, j] * b[j].Substitute(tv, sv);
            }

            integrand = PolynomialSystems.Normal(integrand);
            var F = Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(integrand, s))
                    ?? throw new NotSupportedException($"No antiderivative found for the particular solution: {integrand}.");
            var particular = F.Substitute(s, t) - F.Substitute(s, C(Rational.Zero));
            result[i] = PolynomialSystems.Normal(homogeneous[i] + particular);
        }
        Steps.AddFormula("Variation of constants", "\\mathbf x(t) = e^{At}\\mathbf x_0 + \\int_0^t e^{A(t-s)}\\mathbf b(s)\\,ds", "variation of constants");
        return new Vector(result);
    }

    // ---- series solutions --------------------------------------------------------------------------------

    /// <summary>
    /// Frobenius series solutions of $x^2y'' + x\,p(x)\,y' + q(x)\,y = 0$ at the regular singular point $0$ (see
    /// <see cref="BoundaryValueProblems"/>), with <paramref name="terms"/> coefficients each. When the roots differ by an integer,
    /// the smaller root is returned only if its series needs no logarithm; otherwise use <see cref="FrobeniusSecondSolution"/>.
    /// Irrational or complex roots $a \pm \omega$ give two solutions from <see cref="FrobeniusRadical"/> (for complex roots the
    /// real solutions $x^a(\dots\cos(\beta\ln x) + \dots\sin(\beta\ln x))$); their <see cref="SeriesSolution.Exponent"/> is $a$ and
    /// <see cref="SeriesSolution.Coefficients"/> are the parts $u_k$ and $v_k$ of $c_k = u_k + v_k\omega$.
    /// Rational $p$, $q$ are allowed: the equation is multiplied by their common denominator, and the series converge at least up
    /// to the nearest (complex) pole of $p$ and $q$. Other coefficients analytic at $0$ with a rational Taylor series
    /// (built from $\exp$, $\sin$, $\cos$, $\ln(1 + x)$, roots, quotients, ...) are expanded to the order needed, and the
    /// series converge at least up to their nearest singularity.
    /// </summary>
    /// <exception cref="NotSupportedException">$p$ or $q$ has no rational Taylor series at $0$ that can be expanded.</exception>
    public static IReadOnlyList<SeriesSolution> Frobenius(Expression p, Expression q, Expression x, int terms = 8)
    {
        var eq = FrobeniusEquation.Read(p, q, x);
        // F(r) = r² + (p0 - 1) r + q0
        var indicial = eq.Indicial;
        Steps.AddFormula("Indicial equation", $"r(r-1) + {LatexFormatter.Format(eq.P(0))} r + {LatexFormatter.Format(eq.Q(0))} = 0", "Frobenius method");
        var (roots, rest) = indicial.RationalRootsWithMultiplicity();
        if (rest.Degree > 0)
        {
            var radical = FrobeniusRadical(p, q, x, terms);
            return [new SeriesSolution(radical.RealPart, radical.RationalParts, radical.First),
                new SeriesSolution(radical.RealPart, radical.RadicalParts, radical.Second)];
        }
        var rs = roots.Select(r => r.Root).Distinct().OrderByDescending(r => r).ToList();
        var result = new List<SeriesSolution>();
        foreach (var r in rs)
        {
            if (result.Count > 0 && (rs[0] - r).IsInteger)
            {
                var second = SecondSolution(eq, rs[0], r, (int)(rs[0] - r).Numerator, Math.Max(terms, (int)(rs[0] - r).Numerator + 1), x);
                if (second.LogCoefficient.IsZero)
                {
                    result.Add(new SeriesSolution(r, second.Coefficients, second.Partial));
                }
                else
                {
                    Steps.Add($"The roots differ by an integer and r = {r} needs a logarithmic term (c = {second.LogCoefficient}); see FrobeniusSecondSolution", null, "Frobenius method");
                }

                break;
            }
            var a = new List<Rational> { Rational.One };
            bool ok = true;
            for (int k = 1; k < terms; k++)
            {
                var sum = Rational.Zero;
                for (int j = 1; j <= k; j++)
                {
                    sum += a[k - j] * eq.F(j, r + k - j);
                }

                var f = indicial.Evaluate(r + k);
                if (f.IsZero) { ok = false; break; }
                a.Add(-sum / f);
            }
            if (!ok)
            {
                continue;
            }

            Expression series = C(Rational.Zero);
            for (int k = 0; k < a.Count; k++)
            {
                if (!a[k].IsZero)
                {
                    series += C(a[k]) * Expression.Pow(x, C(r + k));
                }
            }

            series = series.Tidy();
            Steps.AddFormula($"Series solution for r = {LatexFormatter.Format(r)}", $"y = {series.ToLatex()} + \\dots", "recurrence");
            result.Add(new SeriesSolution(r, a, series));
        }
        return result;
    }

    /// <summary>
    /// The two power series solutions $y_1 = 1 + \dots$ (even) and $y_2 = x + \dots$ (odd) of Legendre's equation
    /// $(1 - x^2)y'' - 2xy' + \ell(\ell+1)y = 0$ from $a_{k+2} = \frac{k(k+1) - \ell(\ell+1)}{(k+1)(k+2)}a_k$; for an integer
    /// $\ell \ge 0$ one of them terminates and is a multiple of the Legendre polynomial $P_\ell$.
    /// </summary>
    public static (SeriesSolution Even, SeriesSolution Odd) LegendreSeries(Rational l, Expression x, int terms = 12)
    {
        SeriesSolution Make(int start)
        {
            var c = new Rational[terms];
            Array.Fill(c, Rational.Zero);
            c[start] = Rational.One;
            for (int k = start; k + 2 < terms; k += 2)
            {
                c[k + 2] = (k * (k + 1) - l * (l + 1)) / ((k + 1) * (k + 2)) * c[k];
            }

            Expression s = C(Rational.Zero);
            for (int k = 0; k < terms; k++)
            {
                if (!c[k].IsZero)
                {
                    s += C(c[k]) * Expression.Pow(x, C(k));
                }
            }

            return new SeriesSolution(0, c, s.Tidy());
        }
        Steps.AddFormula("Legendre recurrence", "a_{k+2} = \\frac{k(k+1) - \\ell(\\ell+1)}{(k+1)(k+2)}\\,a_k", "power series");
        return (Make(0), Make(1));
    }

    /// <summary>
    /// The Frobenius solution of Bessel's equation $x^2y'' + xy' + (x^2 - \nu^2)y = 0$ for $r = \nu \ge 0$, normalised to
    /// $J_\nu(x) = \sum_{k\ge0}\frac{(-1)^k}{k!\,\Gamma(k + \nu + 1)}\left(\frac x2\right)^{2k+\nu}$ for integer $\nu$.
    /// </summary>
    public static SeriesSolution BesselSeries(int nu, Expression x, int terms = 12)
    {
        if (nu < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nu));
        }

        var s = Frobenius(Expression.Constant(Rational.One), x * x - nu * nu, x, terms)[0];
        // a_0 = 1 ↦ 1/(2^ν ν!)
        var scale = new Rational(1, BigInteger.Pow(2, nu) * Enumerable.Range(1, nu).Aggregate(BigInteger.One, (acc, k) => acc * k));
        var coeffs = s.Coefficients.Select(c => c * scale).ToList();
        Expression series = C(Rational.Zero);
        for (int k = 0; k < coeffs.Count; k++)
        {
            if (!coeffs[k].IsZero)
            {
                series += C(coeffs[k]) * Expression.Pow(x, C(nu + k));
            }
        }

        return new SeriesSolution(nu, coeffs, series.Tidy());
    }

    // ---- Sturm–Liouville ---------------------------------------------------------------------------------

    /// <summary>
    /// The first <paramref name="count"/> eigenpairs of $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[0, L]$ with constant $p, r \gt 0$
    /// and $q$ and the given boundary conditions (see <see cref="BoundaryValueProblems"/>).
    /// </summary>
    public static IReadOnlyList<Eigenpair> SturmLiouville(Expression x, Expression length, BoundaryCondition left, BoundaryCondition right,
        int count = 5, Expression? p = null, Expression? q = null, Expression? r = null)
    {
        p ??= C(Rational.One);
        q ??= C(Rational.Zero);
        r ??= C(Rational.One);
        if (new[] { p, q, r }.Any(e => e.GetVariables().Contains(VariableNames.Of(x))))
        {
            throw new NotSupportedException("Only constant coefficients p, q, r are supported.");
        }

        var list = new List<Eigenpair>();
        bool half = left != right;
        bool sine = left == BoundaryCondition.Dirichlet;
        int first = !half && !sine ? 0 : 1;
        Steps.AddFormula("Eigenvalue problem", $"-({p.ToLatex()}\\,y')' - {q.ToLatex()}\\,y = \\lambda\\,{r.ToLatex()}\\,y, \\quad y \\text{{ on }} [0, {length.ToLatex()}]", "Sturm–Liouville");
        for (int n = first; list.Count < count; n++)
        {
            var k = half ? C(new Rational(2 * n - 1, 2)) * Expression.Pi / length : C(n) * Expression.Pi / length;
            var lambda = PolynomialSystems.Normal((p * k * k - q) / r);
            var kx = PolynomialSystems.Normal(k * x);
            var y = sine ? Expression.Sin(kx) : n == 0 ? C(Rational.One) : Expression.Cos(kx);
            list.Add(new Eigenpair(n, lambda, y));
        }
        Steps.AddFormula("Eigenvalues", string.Join(", ", list.Select(e => $"\\lambda_{{{e.Index}}} = {e.Eigenvalue.ToLatex()}")), "boundary conditions");
        return list;
    }

    /// <summary>
    /// The first <paramref name="count"/> eigenpairs of $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[0, L]$ (constant $p, r \gt 0$, $q$) with
    /// the **periodic** conditions $y(0) = y(L)$, $y'(0) = y'(L)$: $y = A\cos kx + B\sin kx$ satisfies them exactly when
    /// $\cos kL = 1$, i.e. $k = 2\pi n/L$, so $\lambda_n = \bigl(p\,(2\pi n/L)^2 - q\bigr)/r$ with $y_0 = 1$ and, for $n \ge 1$, the
    /// double eigenvalue with the two eigenfunctions $\cos\frac{2\pi n x}{L}$ and $\sin\frac{2\pi n x}{L}$ (listed one after the
    /// other with the same index).
    /// </summary>
    public static IReadOnlyList<Eigenpair> SturmLiouvillePeriodic(Expression x, Expression length, int count = 5,
        Expression? p = null, Expression? q = null, Expression? r = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        p ??= C(Rational.One);
        q ??= C(Rational.Zero);
        r ??= C(Rational.One);
        if (new[] { p, q, r }.Any(e => e.GetVariables().Contains(VariableNames.Of(x))))
        {
            throw new NotSupportedException("Only constant coefficients p, q, r are supported.");
        }

        Steps.AddFormula("Periodic eigenvalue problem",
            $"-({p.ToLatex()}\\,y')' - {q.ToLatex()}\\,y = \\lambda\\,{r.ToLatex()}\\,y,\\quad y(0) = y({length.ToLatex()}),\\ y'(0) = y'({length.ToLatex()})", "Sturm–Liouville");
        Steps.AddFormula("Periodicity of A cos kx + B sin kx", "\\cos kL = 1 \\Rightarrow k = \\frac{2\\pi n}{L}", "boundary conditions");
        var list = new List<Eigenpair>();
        for (int n = 0; list.Count < count; n++)
        {
            var k = C(2 * n) * Expression.Pi / length;
            var lambda = PolynomialSystems.Normal((p * k * k - q) / r);
            if (n == 0) { list.Add(new Eigenpair(0, lambda, C(Rational.One))); continue; }
            var kx = PolynomialSystems.Normal(k * x);
            list.Add(new Eigenpair(n, lambda, Expression.Cos(kx)));
            if (list.Count < count)
            {
                list.Add(new Eigenpair(n, lambda, Expression.Sin(kx)));
            }
        }
        Steps.AddFormula("Eigenvalues", string.Join(", ", list.Select(e => $"\\lambda_{{{e.Index}}} = {e.Eigenvalue.ToLatex()}").Distinct()), "boundary conditions");
        return list;
    }

    // ---- separation of variables ---------------------------------------------------------------------------

    /// <summary>
    /// Sine coefficients $b_n = \frac2L\int_0^L f(x)\sin\frac{n\pi x}{L}\,dx$: in closed form in $n$ (variable
    /// <see cref="FourierSeriesResult.N"/>) when $f$ is a polynomial (also with irrational coefficients such as $\pi$; the
    /// substitution $x = Ls$ reduces to $\int_0^1 s^j\sin n\pi s\,ds$), otherwise <c>null</c> and the first coefficients are
    /// computed one by one.
    /// </summary>
    internal static (Expression? General, Func<int, Expression> At) SineCoefficients(Expression f, string x, Expression length)
    {
        const string s = "s⁣";
        var sv = Expression.Variable(s);
        var g = PolynomialSystems.Normal(f.Substitute(x, length * sv));
        if (PolynomialSystems.CoefficientList(g, s) is { } coefficients && coefficients.All(c => !c.GetVariables().Contains(s)))
        {
            Expression total = C(Rational.Zero);
            for (int j = 0; j < coefficients.Count; j++)
            {
                if (PolynomialSystems.IsZero(coefficients[j]))
                {
                    continue;
                }
                // odd extension of s^j on [-1, 1]
                Expression piece = Expression.Pow(sv, C(j));
                var series = Antiderivatives.Quiet(() => FourierSeries.Compute(
                    [new FourierPiece(C(Rational.NegativeOne), C(Rational.Zero), (-piece.Substitute(s, -sv)).Tidy()), new FourierPiece(C(Rational.Zero), C(Rational.One), piece)],
                    s, C(Rational.One)));
                if (series.UniformBn is null) { total = null!; break; }
                total += coefficients[j] * series.UniformBn;
            }
            if (total is not null)
            {
                var general = PolynomialSystems.Normal(total);
                return (general, n => PolynomialSystems.Normal(general.Substitute(FourierSeriesResult.N, C(n))));
            }
        }
        var xv = Expression.Variable(x);
        var odd = Antiderivatives.Quiet(() => FourierSeries.Compute(
            [new FourierPiece(-length, C(Rational.Zero), (-f.Substitute(x, -xv)).Tidy()), new FourierPiece(C(Rational.Zero), length, f)], x, length));
        if (odd.UniformBn is { } bn)
        {
            return (bn, n => odd.B(n));
        }

        return (null, n => Antiderivatives.Quiet(() => odd.B(n)));
    }

    /// <summary>
    /// The first <paramref name="terms"/> modes $\sum_{n=1}^{N}$ of a separated solution, from the general term if there is one,
    /// otherwise from coefficients computed for each $n$.
    /// </summary>
    private static SeparatedSolution Solution(Expression? general, Func<int, Expression> mode, int terms)
    {
        Expression sum = C(Rational.Zero);
        for (int k = 1; k <= terms; k++)
        {
            var term = general is null ? mode(k) : general.Substitute(FourierSeriesResult.N, C(k));
            term = PolynomialSystems.Normal(term);
            if (!PolynomialSystems.IsZero(term))
            {
                sum += term;
            }
        }
        return new SeparatedSolution(general, sum.Tidy(), terms);
    }

    private static Expression Frequency(Expression length) => PolynomialSystems.Normal(FourierSeriesResult.N * Expression.Pi / length);

    private static Expression FrequencyAt(int n, Expression length) => PolynomialSystems.Normal(C(n) * Expression.Pi / length);

    /// <summary>
    /// Heat equation $u_t = \alpha^2 u_{xx}$ on $[0, L]$ with $u(0, t) = u(L, t) = 0$ and $u(x, 0) = f(x)$:
    /// $u = \sum_{n\ge1} b_n e^{-\alpha^2 (n\pi/L)^2 t}\sin\frac{n\pi x}{L}$.
    /// </summary>
    public static SeparatedSolution HeatEquation(Expression f, Expression x, Expression t, Expression alpha, Expression length, int terms = 5)
    {
        var (bn, at) = SineCoefficients(f, VariableNames.Of(x), length);
        Expression Mode(Expression b, Expression k) => b * Expression.Exp(-(alpha * alpha * k * k * t)) * Expression.Sin(PolynomialSystems.Normal(k * x));
        var general = bn is null ? null : Mode(bn, Frequency(length)).Tidy();
        Steps.AddFormula("Separation u = X(x) T(t)", "X'' = -k^2 X,\\ X(0) = X(L) = 0 \\Rightarrow k_n = \\frac{n\\pi}{L}, \\quad T' = -\\alpha^2 k_n^2 T", "separation of variables");
        if (bn is not null)
        {
            Steps.AddFormula("Sine coefficients of the initial value", $"b_n = {bn.ToLatex()}", "Fourier sine series");
        }

        var result = Solution(general, n => Mode(at(n), FrequencyAt(n, length)), terms);
        Steps.AddFormula("Solution", $"u = {(general is null ? result.PartialSum.ToLatex() + " + \\dots" : $"\\sum_{{n\\ge1}} {general.ToLatex()}")}", "superposition");
        return result;
    }

    /// <summary>
    /// Wave equation $u_{tt} = c^2 u_{xx}$ on $[0, L]$ with fixed ends, $u(x, 0) = f$ and $u_t(x, 0) = g$:
    /// $u = \sum_{n\ge1}\bigl(b_n\cos c k_n t + \frac{\beta_n}{c k_n}\sin c k_n t\bigr)\sin k_n x$, $k_n = \frac{n\pi}{L}$
    /// ($b_n$, $\beta_n$ the sine coefficients of $f$ and $g$).
    /// </summary>
    public static SeparatedSolution WaveEquation(Expression f, Expression g, Expression x, Expression t, Expression c, Expression length, int terms = 5)
    {
        var xn = VariableNames.Of(x);
        static bool Zero(Expression e) => e is ConstantExpression { Value.IsZero: true };
        (Expression? General, Func<int, Expression> At) none = (C(Rational.Zero), _ => C(Rational.Zero));
        var (bf, af) = Zero(f) ? none : SineCoefficients(f, xn, length);
        var (bg, ag) = Zero(g) ? none : SineCoefficients(g, xn, length);
        Expression Mode(Expression b, Expression beta, Expression k) =>
            (b * Expression.Cos(PolynomialSystems.Normal(c * k * t)) + PolynomialSystems.Normal(beta / (c * k)) * Expression.Sin(PolynomialSystems.Normal(c * k * t)))
            * Expression.Sin(PolynomialSystems.Normal(k * x));
        var general = bf is null || bg is null ? null : Mode(bf, bg, Frequency(length)).Tidy();
        Steps.AddFormula("Separation u = X(x) T(t)", "X'' = -k^2 X,\\ X(0) = X(L) = 0 \\Rightarrow k_n = \\frac{n\\pi}{L}, \\quad T'' = -c^2 k_n^2 T", "separation of variables");
        var result = Solution(general, n => Mode(af(n), ag(n), FrequencyAt(n, length)), terms);
        Steps.AddFormula("Solution", $"u = {(general is null ? result.PartialSum.ToLatex() + " + \\dots" : $"\\sum_{{n\\ge1}} {general.ToLatex()}")}", "superposition");
        return result;
    }

    /// <summary>
    /// Laplace equation $u_{xx} + u_{yy} = 0$ on $[0, a]\times[0, b]$ with $u(x, b) = f(x)$ and $u = 0$ on the other three sides:
    /// $u = \sum_{n\ge1} b_n\frac{\sinh k_n y}{\sinh k_n b}\sin k_n x$, $k_n = \frac{n\pi}{a}$.
    /// </summary>
    public static SeparatedSolution LaplaceRectangle(Expression f, Expression x, Expression y, Expression a, Expression b, int terms = 5)
    {
        var (bn, at) = SineCoefficients(f, VariableNames.Of(x), a);
        Expression Mode(Expression coefficient, Expression k) =>
            coefficient * Expression.Function("sinh", PolynomialSystems.Normal(k * y)) / Expression.Function("sinh", PolynomialSystems.Normal(k * b))
            * Expression.Sin(PolynomialSystems.Normal(k * x));
        var general = bn is null ? null : Mode(bn, Frequency(a)).Tidy();
        Steps.AddFormula("Separation u = X(x) Y(y)", "X'' = -k^2 X,\\ X(0) = X(a) = 0, \\quad Y'' = k^2 Y,\\ Y(0) = 0 \\Rightarrow Y = \\sinh k_n y", "separation of variables");
        var result = Solution(general, n => Mode(at(n), FrequencyAt(n, a)), terms);
        Steps.AddFormula("Solution", $"u = {(general is null ? result.PartialSum.ToLatex() + " + \\dots" : $"\\sum_{{n\\ge1}} {general.ToLatex()}")}", "superposition");
        return result;
    }
}

/// <summary>A solution of a linear PDE by separation of variables, $u = w + \sum_{n\ge1} u_n$.</summary>
/// <param name="GeneralTerm">The mode $u_n$ in the variable $n$ (= <see cref="FourierSeriesResult.N"/>), or <c>null</c> when the
/// coefficients have no closed form in $n$.</param>
/// <param name="PartialSum">$w + \sum_{n=1}^{N} u_n$ (exact when only finitely many modes are non-zero).</param>
/// <param name="Terms">$N$.</param>
/// <param name="Particular">The part $w$ outside the mode sum: the steady-state (or particular) solution that carries
/// inhomogeneous boundary values, plus the mode $n = 0$ of Neumann problems and of the disk; <c>null</c> when $w = 0$.</param>
public sealed record SeparatedSolution(Expression? GeneralTerm, Expression PartialSum, int Terms, Expression? Particular = null);
