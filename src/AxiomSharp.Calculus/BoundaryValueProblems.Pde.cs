namespace AxiomSharp.Calculus;

/// <summary>
/// A boundary condition with a prescribed value at one end of an interval: $u = v$ (Dirichlet) or $u_x = v$ (Neumann), where
/// $v$ does not depend on $x$ (it may depend on the time $t$).
/// </summary>
/// <param name="Kind">Dirichlet ($u$ prescribed) or Neumann ($u_x$ prescribed).</param>
/// <param name="Value">The prescribed value $v$: a constant or a function of the time.</param>
public sealed record EndCondition(BoundaryCondition Kind, Expression Value)
{
    /// <summary>$u = v$ at this end.</summary>
    public static EndCondition Dirichlet(Expression value) => new(BoundaryCondition.Dirichlet, value);

    /// <summary>$u_x = v$ at this end.</summary>
    public static EndCondition Neumann(Expression value) => new(BoundaryCondition.Neumann, value);
}

public static partial class BoundaryValueProblems
{
    // ---- half-range expansions in the eigenfunctions of X'' = -k²X ------------------------------------------

    /// <summary>$k_n = \frac{n\pi}{L}$ (equal conditions) or $\frac{(2n-1)\pi}{2L}$ (mixed conditions).</summary>
    private static Expression EigenFrequency(BoundaryCondition left, BoundaryCondition right, Expression n, Expression length)
        => PolynomialSystems.Normal(left == right ? n * Expression.Pi / length : (2 * n - 1) * Expression.Pi / (2 * length));

    /// <summary>$\sin kx$ if the left end is Dirichlet, otherwise $\cos kx$.</summary>
    private static Expression EigenFunction(BoundaryCondition left, Expression kx)
        => left == BoundaryCondition.Dirichlet ? Expression.Sin(kx) : Expression.Cos(kx);

    /// <summary>
    /// The coefficients $c_n$ ($n \ge 1$) of $f = c_0 + \sum_{n\ge1} c_n X_n(x)$ on $[0, L]$ in the eigenfunctions $X_n$ of
    /// $X'' = -k^2X$ with the given homogeneous conditions, $c_n = \frac{2}{L}\int_0^L f X_n\,dx$, and the constant
    /// $c_0 = \frac1L\int_0^L f\,dx$ (Neumann at both ends only, otherwise $0$). They are the Fourier coefficients of an
    /// extension of $f$: odd (DD), even (NN), or — for mixed ends — the symmetric (DN) or antisymmetric (ND) continuation to
    /// $[0, 2L]$ followed by an odd or even extension to $[-2L, 2L]$, which only has the odd harmonics $2n - 1$.
    /// </summary>
    internal static (Expression? General, Func<int, Expression> At, Expression Mean) HalfRangeCoefficients(
        Expression f, string x, Expression length, BoundaryCondition left, BoundaryCondition right)
    {
        bool dd = left == BoundaryCondition.Dirichlet && right == BoundaryCondition.Dirichlet;
        // polynomial data (also with irrational coefficients): x = L s reduces to the monomials s^j on [0, 1]
        const string s = "s⁣";
        var sv = Expression.Variable(s);
        var scaled = PolynomialSystems.Normal(f.Substitute(x, length * sv));
        if (PolynomialSystems.CoefficientList(scaled, s) is { } coefficients && coefficients.All(c => !c.GetVariables().Contains(s)))
        {
            if (dd)
            {
                var (g, a) = SineCoefficients(f, x, length);
                return (g, a, C(Rational.Zero));
            }
            var parts = new List<(Expression Coefficient, (Expression? General, Func<int, Expression> At, Expression Mean) Series)>();
            for (int j = 0; j < coefficients.Count; j++)
            {
                if (!PolynomialSystems.IsZero(coefficients[j]))
                {
                    parts.Add((coefficients[j], Extension(Expression.Pow(sv, C(j)), s, C(Rational.One), left, right)));
                }
            }

            if (parts.All(p => p.Series.General is not null))
            {
                Expression general = C(Rational.Zero), mean = C(Rational.Zero);
                foreach (var (c, series) in parts)
                {
                    general += c * series.General!;
                    mean += c * series.Mean;
                }
                general = PolynomialSystems.Normal(general);
                return (general, n => PolynomialSystems.Normal(general.Substitute(FourierSeriesResult.N, C(n))), PolynomialSystems.Normal(mean));
            }
        }
        // linearity: expand term by term (the antiderivative engine handles single terms more reliably than sums)
        var terms = SumTerms(PolynomialSystems.Normal(f)).ToList();
        if (terms.Count <= 1)
        {
            if (!dd)
            {
                return Extension(f, x, length, left, right);
            }

            var (g, a) = SineCoefficients(f, x, length);
            return (g, a, C(Rational.Zero));
        }
        var each = terms.Select(term => HalfRangeCoefficients(term, x, length, left, right)).ToList();
        Expression? sum = each.All(e => e.General is not null)
            ? PolynomialSystems.Normal(each.Select(e => e.General!).Aggregate((p, q) => p + q)) : null;
        return (sum, n => PolynomialSystems.Normal(each.Select(e => e.At(n)).Aggregate((p, q) => p + q)),
            PolynomialSystems.Normal(each.Select(e => e.Mean).Aggregate((p, q) => p + q)));
    }

    /// <summary>The summands of a (nested) sum, with subtractions and negations moved into the terms.</summary>
    private static IEnumerable<Expression> SumTerms(Expression e) => e switch
    {
        AddExpression a => SumTerms(a.Left).Concat(SumTerms(a.Right)),
        SubtractExpression s => SumTerms(s.Left).Concat(SumTerms(s.Right).Select(t => (-t).Tidy())),
        NegateExpression n => SumTerms(n.Operand).Select(t => (-t).Tidy()),
        _ => [e],
    };

    private static (Expression? General, Func<int, Expression> At, Expression Mean) Extension(
        Expression f, string x, Expression length, BoundaryCondition left, BoundaryCondition right)
    {
        var xv = Expression.Variable(x);
        Expression At(Expression argument) => f.Substitute(x, argument).Tidy();
        bool cosine = left == BoundaryCondition.Neumann;
        bool quarter = left != right;
        var l2 = PolynomialSystems.Normal(2 * length);
        var zero = C(Rational.Zero);
        List<FourierPiece> pieces = !quarter
            ? [new(-length, zero, cosine ? At(-xv) : (-At(-xv)).Tidy()), new(zero, length, f)]
            : cosine
                // antisymmetric about L on [0, 2L], then even
                ? [new(-l2, -length, (-At(l2 + xv)).Tidy()), new(-length, zero, At(-xv)), new(zero, length, f), new(length, l2, (-At(l2 - xv)).Tidy())]
                // symmetric about L on [0, 2L], then odd
                : [new(-l2, -length, (-At(l2 + xv)).Tidy()), new(-length, zero, (-At(-xv)).Tidy()), new(zero, length, f), new(length, l2, At(l2 - xv))];
        var series = Antiderivatives.Quiet(() => FourierSeries.Compute(pieces, x, quarter ? l2 : length));
        var index = quarter ? 2 * FourierSeriesResult.N - 1 : FourierSeriesResult.N;
        var closed = cosine ? series.UniformAn : series.UniformBn;
        var general = closed is null ? null : PolynomialSystems.Normal(closed.Substitute(FourierSeriesResult.N, index));
        Expression Coefficient(int n)
        {
            int m = quarter ? 2 * n - 1 : n;
            return Antiderivatives.Quiet(() => cosine ? series.A(m) : series.B(m));
        }
        var mean = !quarter && cosine ? PolynomialSystems.Normal(series.A0 / 2) : zero;
        return (general, Coefficient, mean);
    }

    private static Expression ConstantValue(EndCondition end, string x, string t, string name)
    {
        ArgumentNullException.ThrowIfNull(end);
        if (end.Value.DependsOn(x) || end.Value.DependsOn(t))
        {
            throw new NotSupportedException($"The {name} boundary value must not depend on {x}.");
        }

        return end.Value;
    }

    /// <summary>
    /// The particular solution $w$ with $w_t = \alpha^2 w_{xx}$ (or $w_{tt} = c^2 w_{xx}$) that carries the boundary values:
    /// $w'' = 0$ for DD, DN, ND, and for Neumann values $A \ne B$ at both ends the non-stationary
    /// $w = Ax + \frac{(B - A)x^2}{2L} + \alpha^2\frac{B - A}{L}t$ (heat) or $+\,c^2\frac{B - A}{2L}t^2$ (wave).
    /// </summary>
    private static Expression SteadyState(EndCondition left, EndCondition right, Expression a, Expression b, Expression x, Expression t,
        Expression speed, Expression length, bool wave)
    {
        return PolynomialSystems.Normal((left.Kind, right.Kind) switch
        {
            (BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet) => a + (b - a) * x / length,
            (BoundaryCondition.Dirichlet, BoundaryCondition.Neumann) => a + b * x,
            (BoundaryCondition.Neumann, BoundaryCondition.Dirichlet) => b + a * (x - length),
            _ => a * x + (b - a) * x * x / (2 * length)
                 + (wave ? speed * speed * (b - a) * t * t / (2 * length) : speed * speed * (b - a) * t / length),
        });
    }

    /// <summary>
    /// The particular solution $p = Q + w$ (with $Q'' = -q/\text{speed}^2$ and $w$ from <see cref="SteadyState"/> for the end
    /// values reduced by those of $Q$) and the remaining initial value $f - p(x, 0)$.
    /// </summary>
    private static (Expression Particular, Expression Initial) Shift(Expression f, Expression source, EndCondition left,
        EndCondition right, Expression a, Expression b, Expression x, Expression t, Expression speed, Expression length, bool wave)
    {
        ArgumentNullException.ThrowIfNull(source);
        var (xn, tn) = (VariableNames.Of(x), VariableNames.Of(t));
        if (source.DependsOn(tn))
        {
            throw new NotSupportedException($"The source must not depend on {tn}.");
        }

        Expression q = C(Rational.Zero), first = C(Rational.Zero);
        if (!PolynomialSystems.IsZero(source))
        {
            Expression Antiderivative(Expression e) => PolynomialSystems.Normal(
                Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(e, xn))
                ?? throw new NotSupportedException($"No antiderivative found for {e} (source {source})."));
            first = Antiderivative(PolynomialSystems.Normal(-source / (speed * speed)));
            q = Antiderivative(first);
            Steps.AddFormula("Source term", $"Q = {q.ToLatex()}, \\quad Q'' = -\\frac{{{source.ToLatex()}}}{{({speed.ToLatex()})^2}}",
                "two integrations");
        }
        Expression At(EndCondition end, Expression value, Expression point) => PolynomialSystems.Normal(
            value - (end.Kind == BoundaryCondition.Dirichlet ? q : first).Substitute(xn, point));
        var w = SteadyState(left, right, At(left, a, C(Rational.Zero)), At(right, b, length), x, t, speed, length, wave);
        var particular = PolynomialSystems.Normal(q + w);
        return (particular, PolynomialSystems.Normal(f - particular.Substitute(tn, C(Rational.Zero))));
    }

    private static string Letter(BoundaryCondition c) => c == BoundaryCondition.Dirichlet ? "D" : "N";

    /// <summary>
    /// Heat equation $u_t = \alpha^2 u_{xx}$ on $[0, L]$ with $u(x, 0) = f(x)$ and Dirichlet ($u = A$) or Neumann ($u_x = A$)
    /// conditions with constant, possibly non-zero values at both ends. The solution is split into $u = w + v$: $w$ carries the
    /// boundary values (the steady state $w = A + (B - A)x/L$, $A + Bx$ or $B + A(x - L)$; for Neumann ends
    /// $w = Ax + \frac{(B - A)x^2}{2L} + \alpha^2\frac{B - A}{L}t$), and the transient
    /// $v = c_0 + \sum_{n\ge1} c_n e^{-\alpha^2k_n^2t}X_n(x)$ solves the homogeneous problem with $v(x, 0) = f - w(x, 0)$
    /// (eigenfunctions $X_n = \sin k_nx$ for a Dirichlet left end, otherwise $\cos k_nx$, see
    /// <see cref="SturmLiouville(Expression, Expression, BoundaryCondition, BoundaryCondition, int, Expression?, Expression?, Expression?)"/>).
    /// </summary>
    /// <remarks>$L$ must be rational or a rational multiple of $\pi$; $f$ a polynomial or a function the antiderivative engine
    /// integrates against $\sin$ and $\cos$ (then $L$ must be a rational multiple of $\pi$).</remarks>
    public static SeparatedSolution HeatEquation(Expression f, Expression x, Expression t, Expression alpha, Expression length,
        EndCondition left, EndCondition right, int terms = 5)
        => Heat(f, x, t, alpha, length, left, right, C(Rational.Zero), terms);

    /// <summary>
    /// Heat equation with a time-independent source, $u_t = \alpha^2 u_{xx} + q(x)$, otherwise as
    /// <see cref="HeatEquation(Expression, Expression, Expression, Expression, Expression, EndCondition, EndCondition, int)"/>.
    /// With $Q'' = -q/\alpha^2$ the difference $u - Q$ solves the problem without source and with the end values $A - Q(0)$,
    /// $B - Q(L)$ (Dirichlet) or $A - Q'(0)$, $B - Q'(L)$ (Neumann).
    /// </summary>
    /// <remarks>
    /// If the source or an end value depends on $t$, the end values are carried by a lifting function $w(x, t)$ (linear or
    /// quadratic in $x$) and $v = u - w$ is expanded in the eigenfunctions, $v = \sum T_n(t)X_n(x)$, with
    /// $T_n = c_ne^{-\alpha^2k_n^2t} + \int_0^t e^{-\alpha^2k_n^2(t-s)}F_n(s)\,ds$, $F = q - w_t + \alpha^2w_{xx}$. Then $q$
    /// must be a sum of products $g(t)h(x)$ and $g$, $A$, $B$ sums of $c\,t^me^{at}$, possibly times one sine or cosine of
    /// $bt + d$.
    /// </remarks>
    /// <param name="source">The source $q(x, t)$, continuous on $[0, L]$ (not checked).</param>
    /// <param name="f">The initial value $u(x, 0)$.</param>
    /// <param name="x">The space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="alpha">The constant $\alpha$ (diffusivity $\alpha^2$).</param>
    /// <param name="length">The interval length $L$.</param>
    /// <param name="left">The condition at $x = 0$.</param>
    /// <param name="right">The condition at $x = L$.</param>
    /// <param name="terms">The number of series terms.</param>
    /// <exception cref="NotSupportedException">No second antiderivative of a time-independent source is found, or the time
    /// dependence has another form than the one above.</exception>
    public static SeparatedSolution HeatEquation(Expression f, Expression x, Expression t, Expression alpha, Expression length,
        EndCondition left, EndCondition right, Expression source, int terms = 5)
        => Heat(f, x, t, alpha, length, left, right, source, terms);

    private static SeparatedSolution Heat(Expression f, Expression x, Expression t, Expression alpha, Expression length,
        EndCondition left, EndCondition right, Expression source, int terms)
    {
        ArgumentNullException.ThrowIfNull(f);
        var (xn, tn) = (VariableNames.Of(x), VariableNames.Of(t));
        if (IsTimeDependent(source, left, right, tn))
        {
            return TimeDependent(f, null, x, t, alpha, length, left, right, source, terms);
        }

        var a = ConstantValue(left, xn, tn, "left");
        var b = ConstantValue(right, xn, tn, "right");
        var (w, v0) = Shift(f, source, left, right, a, b, x, t, alpha, length, wave: false);
        Steps.AddFormula($"Split u = w + v ({Letter(left.Kind)}{Letter(right.Kind)} conditions)",
            $"w = {w.ToLatex()}, \\quad v_t = \\alpha^2 v_{{xx}}, \\quad v({xn}, 0) = {v0.ToLatex()}", "steady state");
        var (cn, at, c0) = PolynomialSystems.IsZero(v0)
            ? (C(Rational.Zero), _ => C(Rational.Zero), C(Rational.Zero))
            : HalfRangeCoefficients(v0, xn, length, left.Kind, right.Kind);
        Expression Mode(Expression c, Expression k) =>
            c * Expression.Exp(-(alpha * alpha * k * k * t)) * EigenFunction(left.Kind, PolynomialSystems.Normal(k * x));
        var general = cn is null ? null : Mode(cn, EigenFrequency(left.Kind, right.Kind, FourierSeriesResult.N, length)).Tidy();
        Steps.AddFormula("Separation v = X(x) T(t)",
            $"X'' = -k^2 X,\\ k_n = {EigenFrequency(left.Kind, right.Kind, FourierSeriesResult.N, length).ToLatex()}, \\quad T' = -\\alpha^2 k_n^2 T",
            "separation of variables");
        if (cn is not null)
        {
            Steps.AddFormula("Coefficients of the initial value", $"c_n = {cn.ToLatex()}", "half-range expansion");
        }

        var modes = Solution(general, n => Mode(at(n), EigenFrequency(left.Kind, right.Kind, C(n), length)), terms);
        var particular = PolynomialSystems.Normal(w + c0);
        var result = Combine(modes, particular);
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }

    /// <summary>
    /// Wave equation $u_{tt} = c^2 u_{xx}$ on $[0, L]$ with $u(x, 0) = f$, $u_t(x, 0) = g$ and Dirichlet or Neumann conditions
    /// with constant values at both ends. As for <see cref="HeatEquation(Expression, Expression, Expression, Expression, Expression, EndCondition, EndCondition, int)"/>
    /// $u = w + v$ with the particular solution $w$ ($w'' = 0$, or $w = Ax + \frac{(B - A)x^2}{2L} + c^2\frac{B - A}{2L}t^2$ for
    /// Neumann ends) and $v = c_0 + d_0t + \sum_{n\ge1}\bigl(c_n\cos ck_nt + \frac{d_n}{ck_n}\sin ck_nt\bigr)X_n(x)$, where $c_n$,
    /// $d_n$ are the coefficients of $f - w(x, 0)$ and $g$ ($c_0$, $d_0$ only for Neumann ends).
    /// </summary>
    public static SeparatedSolution WaveEquation(Expression f, Expression g, Expression x, Expression t, Expression c, Expression length,
        EndCondition left, EndCondition right, int terms = 5)
        => Wave(f, g, x, t, c, length, left, right, C(Rational.Zero), terms);

    /// <summary>
    /// Wave equation with a time-independent source (a constant load such as gravity), $u_{tt} = c^2 u_{xx} + q(x)$, otherwise as
    /// <see cref="WaveEquation(Expression, Expression, Expression, Expression, Expression, Expression, EndCondition, EndCondition, int)"/>.
    /// With $Q'' = -q/c^2$ the difference $u - Q$ solves the problem without source and with the end values $A - Q(0)$,
    /// $B - Q(L)$ (Dirichlet) or $A - Q'(0)$, $B - Q'(L)$ (Neumann).
    /// </summary>
    /// <remarks>
    /// If the source or an end value depends on $t$, $v = u - w$ with a lifting function $w$ and
    /// $v = \sum T_n(t)X_n(x)$, $T_n = c_n\cos ck_nt + \frac{d_n}{ck_n}\sin ck_nt + \int_0^t\frac{\sin ck_n(t-s)}{ck_n}F_n(s)\,ds$,
    /// $F = q - w_{tt} + c^2w_{xx}$; the forms of $q$, $A$, $B$ are those of the heat equation. A forcing at an eigenfrequency
    /// gives terms growing with $t$.
    /// </remarks>
    /// <param name="source">The source $q(x, t)$, continuous on $[0, L]$ (not checked).</param>
    /// <param name="f">The initial value $u(x, 0)$.</param>
    /// <param name="g">The initial velocity $u_t(x, 0)$.</param>
    /// <param name="x">The space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="c">The wave speed $c$.</param>
    /// <param name="length">The interval length $L$.</param>
    /// <param name="left">The condition at $x = 0$.</param>
    /// <param name="right">The condition at $x = L$.</param>
    /// <param name="terms">The number of series terms.</param>
    /// <exception cref="NotSupportedException">No second antiderivative of a time-independent source is found, or the time
    /// dependence has another form than the one above.</exception>
    public static SeparatedSolution WaveEquation(Expression f, Expression g, Expression x, Expression t, Expression c, Expression length,
        EndCondition left, EndCondition right, Expression source, int terms = 5)
        => Wave(f, g, x, t, c, length, left, right, source, terms);

    private static SeparatedSolution Wave(Expression f, Expression g, Expression x, Expression t, Expression c, Expression length,
        EndCondition left, EndCondition right, Expression source, int terms)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(g);
        var (xn, tn) = (VariableNames.Of(x), VariableNames.Of(t));
        if (IsTimeDependent(source, left, right, tn))
        {
            return TimeDependent(f, g, x, t, c, length, left, right, source, terms);
        }

        var a = ConstantValue(left, xn, tn, "left");
        var b = ConstantValue(right, xn, tn, "right");
        var (w, f0) = Shift(f, source, left, right, a, b, x, t, c, length, wave: true);
        Steps.AddFormula($"Split u = w + v ({Letter(left.Kind)}{Letter(right.Kind)} conditions)",
            $"w = {w.ToLatex()}, \\quad v({xn}, 0) = {f0.ToLatex()}, \\quad v_t({xn}, 0) = {g.ToLatex()}", "steady state");
        static bool Zero(Expression e) => e is ConstantExpression { Value.IsZero: true };
        (Expression? General, Func<int, Expression> At, Expression Mean) none = (C(Rational.Zero), _ => C(Rational.Zero), C(Rational.Zero));
        var (cf, af, mf) = Zero(f0) ? none : HalfRangeCoefficients(f0, xn, length, left.Kind, right.Kind);
        var (cg, ag, mg) = Zero(g) ? none : HalfRangeCoefficients(g, xn, length, left.Kind, right.Kind);
        Expression Mode(Expression p, Expression q, Expression k) =>
            (p * Expression.Cos(PolynomialSystems.Normal(c * k * t)) + PolynomialSystems.Normal(q / (c * k)) * Expression.Sin(PolynomialSystems.Normal(c * k * t)))
            * EigenFunction(left.Kind, PolynomialSystems.Normal(k * x));
        var general = cf is null || cg is null ? null : Mode(cf, cg, EigenFrequency(left.Kind, right.Kind, FourierSeriesResult.N, length)).Tidy();
        Steps.AddFormula("Separation v = X(x) T(t)",
            $"X'' = -k^2 X,\\ k_n = {EigenFrequency(left.Kind, right.Kind, FourierSeriesResult.N, length).ToLatex()}, \\quad T'' = -c^2 k_n^2 T",
            "separation of variables");
        var modes = Solution(general, n => Mode(af(n), ag(n), EigenFrequency(left.Kind, right.Kind, C(n), length)), terms);
        var result = Combine(modes, PolynomialSystems.Normal(w + mf + mg * t));
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }

    private static SeparatedSolution Combine(SeparatedSolution modes, Expression particular)
    {
        if (PolynomialSystems.IsZero(particular))
        {
            return modes;
        }

        var sum = PolynomialSystems.IsZero(modes.PartialSum) ? particular : (particular + modes.PartialSum).Tidy();
        return modes with { PartialSum = sum, Particular = particular };
    }

    /// <summary>
    /// d'Alembert's solution of the wave equation $u_{tt} = c^2u_{xx}$ on the whole line with $u(x, 0) = f(x)$ and
    /// $u_t(x, 0) = g(x)$:
    /// $u(x, t) = \frac{f(x - ct) + f(x + ct)}{2} + \frac{1}{2c}\int_{x - ct}^{x + ct} g(s)\,ds$.
    /// </summary>
    /// <exception cref="NotSupportedException">No antiderivative of $g$ is found.</exception>
    public static Expression DAlembert(Expression f, Expression g, Expression x, Expression t, Expression c)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(g);
        var xn = VariableNames.Of(x);
        VariableNames.Of(t);
        var minus = (x - c * t).Tidy();
        var plus = (x + c * t).Tidy();
        Steps.AddFormula("d'Alembert's formula",
            "u(x, t) = \\frac{f(x - ct) + f(x + ct)}{2} + \\frac{1}{2c}\\int_{x - ct}^{x + ct} g(s)\\,ds", "travelling waves");
        Expression u = (f.Substitute(xn, minus) + f.Substitute(xn, plus)) / 2;
        if (g is not ConstantExpression { Value.IsZero: true })
        {
            var G = Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(g, xn))
                    ?? throw new NotSupportedException($"No antiderivative found for the initial velocity {g}.");
            Steps.AddFormula("Antiderivative of the initial velocity", $"G({xn}) = {G.ToLatex()}", "integration");
            u += (G.Substitute(xn, plus) - G.Substitute(xn, minus)) / (2 * c);
        }
        u = u.Tidy();
        Steps.AddFormula("Solution", $"u = {u.ToLatex()}", "d'Alembert");
        return u;
    }

    /// <summary>
    /// Laplace equation $u_{xx} + u_{yy} = 0$ on $[0, a]\times[0, b]$ with arbitrary data on all four sides,
    /// $u(x, 0) = f_1(x)$, $u(x, b) = f_2(x)$, $u(0, y) = g_1(y)$, $u(a, y) = g_2(y)$, as the superposition of four problems with
    /// data on one side: with $k_n = \frac{n\pi}{a}$, $m_n = \frac{n\pi}{b}$ and the sine coefficients $\beta^{(\cdot)}_n$ of the data,
    /// $u = \sum_{n\ge1}\Bigl(\beta^{(1)}_n\frac{\sinh k_n(b - y)}{\sinh k_nb} + \beta^{(2)}_n\frac{\sinh k_ny}{\sinh k_nb}\Bigr)\sin k_nx
    /// + \Bigl(\beta^{(3)}_n\frac{\sinh m_n(a - x)}{\sinh m_na} + \beta^{(4)}_n\frac{\sinh m_nx}{\sinh m_na}\Bigr)\sin m_ny$.
    /// </summary>
    public static SeparatedSolution LaplaceRectangle(Expression bottom, Expression top, Expression left, Expression right,
        Expression x, Expression y, Expression a, Expression b, int terms = 5)
    {
        var (xn, yn) = (VariableNames.Of(x), VariableNames.Of(y));
        static bool Zero(Expression e) => e is ConstantExpression { Value.IsZero: true };
        Expression Sinh(Expression e) => Expression.Function("sinh", PolynomialSystems.Normal(e));
        var sides = new List<(Expression? General, Func<int, Expression> At, Func<Expression, Expression, Expression> Mode, Func<Expression, Expression> K)>();
        Expression Kx(Expression n) => PolynomialSystems.Normal(n * Expression.Pi / a);
        Expression Ky(Expression n) => PolynomialSystems.Normal(n * Expression.Pi / b);
        void Side(Expression data, string variable, Expression length, Func<Expression, Expression, Expression> mode, Func<Expression, Expression> k)
        {
            if (Zero(data))
            {
                return;
            }

            var (general, at, _) = HalfRangeCoefficients(data, variable, length, BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet);
            sides.Add((general, at, mode, k));
        }
        Side(bottom, xn, a, (c, k) => c * Sinh(k * (b - y)) / Sinh(k * b) * Expression.Sin(PolynomialSystems.Normal(k * x)), Kx);
        Side(top, xn, a, (c, k) => c * Sinh(k * y) / Sinh(k * b) * Expression.Sin(PolynomialSystems.Normal(k * x)), Kx);
        Side(left, yn, b, (c, k) => c * Sinh(k * (a - x)) / Sinh(k * a) * Expression.Sin(PolynomialSystems.Normal(k * y)), Ky);
        Side(right, yn, b, (c, k) => c * Sinh(k * x) / Sinh(k * a) * Expression.Sin(PolynomialSystems.Normal(k * y)), Ky);
        Steps.AddFormula("Superposition of four problems with data on one side",
            "u = u_{\\text{bottom}} + u_{\\text{top}} + u_{\\text{left}} + u_{\\text{right}}, \\quad Y'' = k^2 Y \\Rightarrow \\sinh", "separation of variables");
        Expression? general = null;
        if (sides.Count > 0 && sides.All(s => s.General is not null))
        {
            general = sides.Select(s => s.Mode(s.General!, s.K(FourierSeriesResult.N))).Aggregate((p, q) => p + q).Tidy();
        }

        var result = Solution(general,
            n => sides.Count == 0 ? C(Rational.Zero) : sides.Select(s => s.Mode(s.At(n), s.K(C(n)))).Aggregate((p, q) => p + q), terms);
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }

    /// <summary>
    /// Laplace equation $\Delta u = u_{rr} + \frac1r u_r + \frac1{r^2}u_{\theta\theta} = 0$ in the disk $r \lt R$ with
    /// $u(R, \theta) = f(\theta)$ ($f$ given on $[-\pi, \pi]$ and continued $2\pi$-periodically):
    /// $u = \frac{a_0}{2} + \sum_{n\ge1}\left(\frac rR\right)^n(a_n\cos n\theta + b_n\sin n\theta)$ with the Fourier
    /// coefficients $a_n$, $b_n$ of $f$. The constant $\frac{a_0}{2}$ (the mean of $f$ and the value at the centre) is
    /// <see cref="SeparatedSolution.Particular"/>.
    /// </summary>
    public static SeparatedSolution LaplaceDisk(Expression f, Expression theta, Expression r, Expression radius, int terms = 5)
    {
        ArgumentNullException.ThrowIfNull(f);
        return LaplaceDisk([new FourierPiece(-Expression.Pi, Expression.Pi, f)], theta, r, radius, terms);
    }

    /// <summary>
    /// Laplace equation in the disk $r \lt R$ with piecewise boundary data $u(R, \theta)$; the pieces must cover $[-\pi, \pi]$
    /// (see <see cref="LaplaceDisk(Expression, Expression, Expression, Expression, int)"/>).
    /// </summary>
    public static SeparatedSolution LaplaceDisk(IReadOnlyList<FourierPiece> pieces, Expression theta, Expression r, Expression radius, int terms = 5)
    {
        var th = VariableNames.Of(theta);
        VariableNames.Of(r);
        ArgumentNullException.ThrowIfNull(pieces);
        // a single piece is expanded term by term (linearity)
        var parts = pieces.Count == 1
            ? SumTerms(PolynomialSystems.Normal(pieces[0].Function)).Select(term => (IReadOnlyList<FourierPiece>)[pieces[0] with { Function = term }]).ToList()
            : [pieces];
        var all = parts.Select(p => Antiderivatives.Quiet(() => FourierSeries.Compute(p, th, Expression.Pi))).ToList();
        Expression Sum(Func<FourierSeriesResult, Expression> part) => PolynomialSystems.Normal(all.Select(part).Aggregate((p, q) => p + q));
        var an = all.All(s => s.UniformAn is not null) ? Sum(s => s.UniformAn!) : null;
        var bn = all.All(s => s.UniformBn is not null) ? Sum(s => s.UniformBn!) : null;
        Steps.AddFormula("Separation u = R(r)\\,\\Theta(\\theta)",
            "\\Theta'' = -n^2\\Theta,\\ \\Theta\\ 2\\pi\\text{-periodic}, \\quad r^2R'' + rR' - n^2R = 0 \\Rightarrow R = r^n \\ (\\text{bounded at } 0)",
            "separation of variables");
        var ratio = PolynomialSystems.Normal(r / radius);
        Expression Mode(Expression a, Expression b, Expression n) =>
            Expression.Pow(ratio, n) * (a * Expression.Cos(PolynomialSystems.Normal(n * theta)) + b * Expression.Sin(PolynomialSystems.Normal(n * theta)));
        var general = an is null || bn is null ? null : Mode(an, bn, FourierSeriesResult.N).Tidy();
        if (general is not null)
        {
            Steps.AddFormula("Fourier coefficients of the boundary data", $"a_n = {an!.ToLatex()},\\quad b_n = {bn!.ToLatex()}", "Fourier series");
        }

        var modes = Solution(general, n => Mode(Antiderivatives.Quiet(() => Sum(s => s.A(n))), Antiderivatives.Quiet(() => Sum(s => s.B(n))), C(n)), terms);
        var mean = PolynomialSystems.Normal(Sum(s => s.A0) / 2);
        var result = Combine(modes, mean);
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }
}
