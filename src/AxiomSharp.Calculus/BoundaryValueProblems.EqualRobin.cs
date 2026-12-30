using AxiomSharp.Core.Solving;

using TrigTerm = AxiomSharp.Calculus.FourierSeriesResult.TrigTerm;

namespace AxiomSharp.Calculus;

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// $u_t = \alpha^2u_{xx} + q(x,t)$ on $[0, L]$ with $u(x,0) = f(x)$ and time-dependent values of Robin conditions
    /// $\alpha_0u(0,t) + \beta_0u_x(0,t) = a(t)$, $\alpha_1u(L,t) + \beta_1u_x(L,t) = b(t)$ whose eigenvalues have a closed form:
    /// Dirichlet or Neumann ends, or Robin ends with the same ratio, $\alpha_0/\beta_0 = \alpha_1/\beta_1 = -h$.
    /// </summary>
    /// <remarks>
    /// For equal ratios the conditions are $u_x - hu = a/\beta_0$ and $b/\beta_1$. The line $w = c_0(t) + c_1(t)x$ with
    /// $c_1 = (A - B)/(hL)$, $c_0 = (c_1 - A)/h$ carries these values $A, B$, and $v = u - w$ is expanded in the orthogonal
    /// eigenfunctions $X_n = k_n\cos k_nx + h\sin k_nx$ ($k_n = n\pi/L$, $\lambda_n = k_n^2$, $n \ge 1$) and $X_0 = e^{hx}$
    /// ($\lambda_0 = -h^2$): $T_n' + \alpha^2\lambda_nT_n = \langle q - w_t, X_n\rangle/\|X_n\|^2$, solved by Duhamel's formula.
    /// The mode $n = 0$ and $w$ are returned in <see cref="SeparatedSolution.Particular"/>.
    /// </remarks>
    /// <param name="f">The initial value $u(x, 0)$.</param>
    /// <param name="x">The space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="alpha">The factor $\alpha$ of the equation.</param>
    /// <param name="length">The interval length $L \gt 0$.</param>
    /// <param name="left">The condition at $x = 0$; its own value is replaced by <paramref name="endValues"/>.</param>
    /// <param name="right">The condition at $x = L$.</param>
    /// <param name="endValues">$a(t)$ and $b(t)$: constants or sums of $c\,t^me^{at}\sin(bt + d)$ and cosines.</param>
    /// <param name="source">The source $q(x, t)$, continuous on $[0, L]$ (not checked).</param>
    /// <param name="terms">The number of series terms.</param>
    /// <exception cref="NotSupportedException">Other Robin ends, or a time factor outside that form.</exception>
    public static SeparatedSolution HeatEquation(Expression f, Expression x, Expression t, Expression alpha, Rational length,
        RobinCondition left, RobinCondition right, (Expression Left, Expression Right) endValues, Expression? source = null, int terms = 5)
        => EqualRatioEnds(f, null, x, t, alpha, length, left, right, endValues, source, terms);

    /// <summary>
    /// $u_{tt} = c^2u_{xx} + q(x,t)$ on $[0, L]$ with $u(x,0) = f(x)$, $u_t(x,0) = g(x)$ and time-dependent values of Robin
    /// conditions $\alpha_0u(0,t) + \beta_0u_x(0,t) = a(t)$, $\alpha_1u(L,t) + \beta_1u_x(L,t) = b(t)$: Dirichlet or Neumann
    /// ends, or Robin ends with the same ratio, $\alpha_0/\beta_0 = \alpha_1/\beta_1 = -h$.
    /// </summary>
    /// <remarks>
    /// The lifting line $w$ and the eigenfunctions are those of
    /// <see cref="HeatEquation(Expression, Expression, Expression, Expression, Rational, RobinCondition, RobinCondition, ValueTuple{Expression, Expression}, Expression?, int)"/>;
    /// the coefficients solve $T_n'' + c^2\lambda_nT_n = F_n$ with $F = q - w_{tt}$. For $n \ge 1$ they use
    /// $\cos ck_nt$ and $\sin ck_nt$; the mode $X_0 = e^{hx}$ with $\lambda_0 = -h^2$ grows and decays:
    /// $T_0 = c_0\cosh cht + \frac{d_0}{ch}\sinh cht + \int_0^t\frac{\sinh ch(t-s)}{ch}F_0(s)\,ds$. A forcing with the rate
    /// $\pm ck_n$ (oscillating) or $\pm ch$ (exponential) gives terms growing with a factor $t$; with letters in the rates the
    /// formulas hold for generic values. The mode $n = 0$ and $w$ are returned in <see cref="SeparatedSolution.Particular"/>.
    /// </remarks>
    /// <param name="f">The initial value $u(x, 0)$.</param>
    /// <param name="g">The initial velocity $u_t(x, 0)$.</param>
    /// <param name="x">The space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="c">The wave speed $c \ne 0$.</param>
    /// <param name="length">The interval length $L \gt 0$.</param>
    /// <param name="left">The condition at $x = 0$; its own value is replaced by <paramref name="endValues"/>.</param>
    /// <param name="right">The condition at $x = L$.</param>
    /// <param name="endValues">$a(t)$ and $b(t)$: constants or sums of $c\,t^me^{at}\sin(bt + d)$ and cosines.</param>
    /// <param name="source">The source $q(x, t)$, continuous on $[0, L]$ (not checked).</param>
    /// <param name="terms">The number of series terms.</param>
    /// <exception cref="NotSupportedException">Other Robin ends, or a time factor outside that form.</exception>
    public static SeparatedSolution WaveEquation(Expression f, Expression g, Expression x, Expression t, Expression c, Rational length,
        RobinCondition left, RobinCondition right, (Expression Left, Expression Right) endValues, Expression? source = null, int terms = 5)
    {
        ArgumentNullException.ThrowIfNull(g);
        return EqualRatioEnds(f, g, x, t, c, length, left, right, endValues, source, terms);
    }

    /// <summary>Heat (<paramref name="g"/> <c>null</c>) or wave equation with time-dependent values at ends with the same ratio.</summary>
    private static SeparatedSolution EqualRatioEnds(Expression f, Expression? g, Expression x, Expression t, Expression speed,
        Rational length, RobinCondition left, RobinCondition right, (Expression Left, Expression Right) endValues, Expression? source,
        int terms)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(terms);
        if (!length.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        var (xn, tn) = (VariableNames.Of(x), VariableNames.Of(t));
        source ??= C(Rational.Zero);
        bool wave = g is not null;
        if (wave && PolynomialSystems.IsZero(speed))
        {
            throw new ArgumentException("The wave speed must not be zero.", nameof(speed));
        }

        var (l, r) = endValues;
        if (l.DependsOn(xn) || r.DependsOn(xn))
        {
            throw new NotSupportedException($"A boundary value must not depend on {xn}.");
        }

        bool dirichlet0 = left.DerivativeCoefficient.IsZero, dirichlet1 = right.DerivativeCoefficient.IsZero;
        if (left.IsBounded || right.IsBounded)
        {
            throw new NotSupportedException("A bounded end has no boundary value.");
        }

        Expression A = (l / C(dirichlet0 ? left.ValueCoefficient : left.DerivativeCoefficient)).Tidy();
        Expression B = (r / C(dirichlet1 ? right.ValueCoefficient : right.DerivativeCoefficient)).Tidy();
        if ((dirichlet0 || left.ValueCoefficient.IsZero) && (dirichlet1 || right.ValueCoefficient.IsZero))
        {
            EndCondition End(bool dirichlet, Expression value) => new(dirichlet ? BoundaryCondition.Dirichlet : BoundaryCondition.Neumann, value);
            return TimeDependent(f, g, x, t, speed, C(length), End(dirichlet0, A), End(dirichlet1, B), source, terms);
        }

        if (dirichlet0 || dirichlet1 || left.ValueCoefficient / left.DerivativeCoefficient != right.ValueCoefficient / right.DerivativeCoefficient)
        {
            throw new NotSupportedException(
                "With time-dependent data the eigenvalues have a closed form only for Dirichlet or Neumann ends and for Robin ends with the same ratio; for the heat equation pass digits for enclosed eigenvalues.");
        }

        var h = -left.ValueCoefficient / left.DerivativeCoefficient;
        Expression zero = C(Rational.Zero), L = C(length), H = C(h);
        var c1 = ((A - B) / (H * L)).Tidy();
        var c0 = ((c1 - A) / H).Tidy();
        Expression Dt(Expression e) => e.DependsOn(tn) ? e.Differentiate(tn).Tidy() : zero;
        Expression Rate(Expression e) => wave ? Dt(Dt(e)) : Dt(e);
        var forcing = (source - Rate(c0) - Rate(c1) * x).Tidy();
        var velocity = wave ? (g! - (Dt(c0) + Dt(c1) * x).Substitute(tn, zero)).Tidy() : zero;
        var initial = (f - (c0 + c1 * x).Substitute(tn, zero)).Tidy();
        var parts = PolynomialSystems.IsZero(forcing) ? [] : Separate(forcing, xn, tn)
            .Select(p => (Space: p.X, Time: TimeTerms(p.T, tn))).ToList();
        var square = speed * speed;

        // k is the frequency of an oscillating mode; null marks e^{hx} with the eigenvalue -h^2
        Expression Mode(Expression shape, Expression norm, Expression? k, Rational? index)
        {
            var lambda = k is null ? C(-(h * h)) : PolynomialSystems.Normal(k * k);
            Expression Project(Expression u) => (Moment((u * shape).Tidy(), xn, L) / norm).Tidy();
            var c = Project(initial);
            var d = wave ? Project(velocity) : zero;
            var kappa = PolynomialSystems.Normal(-(square * lambda));                    // heat
            var rate = !wave ? zero : PolynomialSystems.Normal(k is null ? speed * H : speed * k); // wave: cosh or cos of rate t
            Expression total = zero;
            if (!wave)
            {
                total = PolynomialSystems.IsZero(c) ? zero : c * (PolynomialSystems.IsZero(kappa) ? C(Rational.One) : Expression.Exp((kappa * t).Tidy()));
            }
            else
            {
                var argument = (rate * t).Tidy();
                if (!PolynomialSystems.IsZero(c))
                {
                    total += c * (k is null ? Expression.Cosh(argument) : Expression.Cos(argument));
                }

                if (!PolynomialSystems.IsZero(d))
                {
                    total += PolynomialSystems.Normal(d / rate) * (k is null ? Expression.Sinh(argument) : Expression.Sin(argument));
                }
            }

            foreach (var (space, time) in parts)
            {
                var coefficient = Project(space);
                if (PolynomialSystems.IsZero(coefficient))
                {
                    continue;
                }

                foreach (var term in time)
                {
                    (Expression Re, Expression Im) kernel;
                    if (!wave)
                    {
                        bool resonant = PolynomialSystems.IsZero(term.B) && PolynomialSystems.IsZero(term.A - kappa);
                        kernel = Duhamel(term, t, kappa, zero, resonant);
                    }
                    else if (k is null)
                    {
                        // sinh r(t - s) / r = (e^{r(t-s)} - e^{-r(t-s)}) / (2r)
                        var minusRate = PolynomialSystems.Normal(-rate);
                        var plus = Duhamel(term, t, rate, zero, IsExponentialResonance(term, rate));
                        var minus = Duhamel(term, t, minusRate, zero, IsExponentialResonance(term, minusRate));
                        kernel = ((plus.Re - minus.Re) / (2 * rate), (plus.Im - minus.Im) / (2 * rate));
                    }
                    else
                    {
                        int sign = Resonance(term, speed, L, mixed: false, wave: true) is { } r && r.M == index ? r.Sign : 0;
                        kernel = OscillatorKernel(term, t, rate, sign);
                    }

                    total += coefficient * Part(term, kernel);
                }
            }

            return (total * shape).Tidy();
        }

        Steps.AddFormula("Eigenfunctions of u_x - h u = 0 at both ends",
            $"X_n = k_n\\cos k_nx + ({h})\\sin k_nx,\\quad k_n = \\frac{{n\\pi}}{{{L.ToLatex()}}},\\quad X_0 = e^{{({h})x}}", "Robin ends with equal ratio");
        var particular = (c0 + c1 * x + Mode(Expression.Exp((H * x).Tidy()),
            (Expression.Exp((C(2 * h) * L).Tidy()) - C(Rational.One)) / C(2 * h), null, null)).Tidy();
        var sum = particular;
        for (int n = 1; n <= terms; n++)
        {
            var k = (C(n) * Expression.Pi / L).Tidy();
            var shape = k * Expression.Cos((k * x).Tidy()) + H * Expression.Sin((k * x).Tidy());
            sum += Mode(shape, (k * k + C(h * h)) * L / C(new Rational(2)), k, n);
        }

        return new SeparatedSolution(null, sum.Tidy(), terms, particular);
    }

    /// <summary>Whether the forcing $e^{at}$ has the rate of the homogeneous solution $e^{rt}$ of $T'' - r^2T$.</summary>
    private static bool IsExponentialResonance(TrigTerm term, Expression rate)
    {
        if (!PolynomialSystems.IsZero(term.B))
        {
            return false;
        }

        var difference = PolynomialSystems.Normal(term.A - rate);
        return PolynomialSystems.IsZero(difference)
            || (difference.GetVariables().IsEmpty && !FourierSeriesResult.IsSurelyNonzero(difference)
                ? throw new NotSupportedException($"Cannot decide whether the forcing rate {term.A} equals {rate}.")
                : false);
    }

    /// <summary>
    /// $\int_0^b g\,ds$: a sum of terms $c\,s^me^{as}\cos(ks+d)$ (and sines) is integrated by the complex closed form of each term,
    /// also for frequencies such as $\pi/\ln 2$; anything else goes to <see cref="Integration"/>.
    /// </summary>
    private static Expression Moment(Expression g, string variable, Expression upper)
    {
        Expression zero = C(Rational.Zero), sum = zero;
        foreach (var summand in FourierSeriesResult.Summands(FlattenExponentials(PolynomialSystems.Normal(g)).TrigReduce().Tidy()))
        {
            if (!FourierSeriesResult.TryParseTrigTerm(summand, variable, out var term))
            {
                return Integration.Integrate(g, Expression.Variable(variable), zero, upper).Tidy();
            }

            bool resonant = PolynomialSystems.IsZero(term.A) && PolynomialSystems.IsZero(term.B);
            sum += Part(term, Duhamel(term, upper, zero, zero, resonant));
        }

        return sum.Tidy();
    }

    /// <summary>$(e^u)^n = e^{nu}$, so that powers of exponentials are seen as exponential factors.</summary>
    private static Expression FlattenExponentials(Expression e) => e switch
    {
        PowerExpression { Left: FunctionExpression { FunctionName: KnownFunctions.Exp } f, Right: ConstantExpression n } => Expression.Exp((n * f.Argument).Tidy()),
        AddExpression a => FlattenExponentials(a.Left) + FlattenExponentials(a.Right),
        SubtractExpression d => FlattenExponentials(d.Left) - FlattenExponentials(d.Right),
        MultiplyExpression m => FlattenExponentials(m.Left) * FlattenExponentials(m.Right),
        DivideExpression d => FlattenExponentials(d.Left) / FlattenExponentials(d.Right),
        NegateExpression n => -FlattenExponentials(n.Operand),
        _ => e,
    };
}
