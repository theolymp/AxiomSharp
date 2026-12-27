using TrigTerm = AxiomSharp.Calculus.FourierSeriesResult.TrigTerm;

namespace AxiomSharp.Calculus;

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// Poisson equation $u_{xx} + u_{yy} = q(x, y)$ on $[0, a]\times[0, b]$ with the boundary data of
    /// <see cref="LaplaceRectangle(Expression, Expression, Expression, Expression, Expression, Expression, Expression, Expression, int)"/>: the Laplace solution for the data plus $\sum_{n\ge1}Y_n(y)\sin k_nx$,
    /// $k_n = \frac{n\pi}{a}$, where $Y_n'' - k_n^2Y_n = q_n(y)$, $Y_n(0) = Y_n(b) = 0$ and $q_n$ are the sine coefficients of $q$
    /// in $x$. (The stationary state of $u_t = \alpha^2\Delta u + s$ has $q = -s/\alpha^2$.)
    /// </summary>
    /// <param name="source">The right-hand side $q$: a sum of products $g(x)h(y)$ with $h$ a sum of $c\,y^me^{\alpha y}$,
    /// possibly times one sine or cosine of $\beta y + \delta$.</param>
    /// <param name="bottom">$u(x, 0)$.</param>
    /// <param name="top">$u(x, b)$.</param>
    /// <param name="left">$u(0, y)$.</param>
    /// <param name="right">$u(a, y)$.</param>
    /// <param name="x">The first space variable.</param>
    /// <param name="y">The second space variable.</param>
    /// <param name="a">The width of the rectangle.</param>
    /// <param name="b">The height of the rectangle.</param>
    /// <param name="terms">The number of modes in the partial sum.</param>
    /// <exception cref="NotSupportedException">The source has another form than the one above.</exception>
    public static SeparatedSolution PoissonRectangle(Expression source, Expression bottom, Expression top, Expression left,
        Expression right, Expression x, Expression y, Expression a, Expression b, int terms = 5)
    {
        ArgumentNullException.ThrowIfNull(source);
        var (xn, yn) = (VariableNames.Of(x), VariableNames.Of(y));
        var forcing = new List<((Expression? General, Func<int, Expression> At, Expression Mean) Series, List<TrigTerm> Terms)>();
        foreach (var group in Separate(source, xn, yn).GroupBy(part => PolynomialSystems.Normal(part.X)))
        {
            var factor = PolynomialSystems.Normal(group.Select(part => part.T).Aggregate((u, v) => u + v));
            if (!PolynomialSystems.IsZero(factor) && !PolynomialSystems.IsZero(group.Key))
            {
                forcing.Add((HalfRangeCoefficients(group.Key, xn, a, BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet),
                    TimeTerms(factor, yn)));
            }
        }

        var data = LaplaceRectangle(bottom, top, left, right, x, y, a, b, terms);
        if (forcing.Count == 0)
        {
            return data;
        }

        // the mode n at which e^(alpha y) solves Y'' - k_n^2 Y = 0, with the sign of alpha
        var resonant = new Dictionary<TrigTerm, (Rational M, int Sign)>();
        foreach (var term in forcing.SelectMany(f => f.Terms))
        {
            if (Resonance(term, C(Rational.One), a, mixed: false, wave: true, growth: true) is { } hit)
            {
                resonant[term] = hit;
            }
        }

        Expression Mode(IReadOnlyList<Expression> coefficients, Expression n, Rational? index)
        {
            var k = PolynomialSystems.Normal(n * Expression.Pi / a);
            Expression total = C(Rational.Zero);
            for (int i = 0; i < forcing.Count; i++)
            {
                if (PolynomialSystems.IsZero(coefficients[i]))
                {
                    continue;
                }

                foreach (var term in forcing[i].Terms)
                {
                    int sign = index is { } m && resonant.TryGetValue(term, out var r) && r.M == m ? r.Sign : 0;
                    // P(y) = int_0^y sinh k(y - s) / k h(s) ds, then Y = P(y) - P(b) sinh ky / sinh kb
                    Expression Particular(Expression at)
                        => (Part(term, Duhamel(term, at, k, C(Rational.Zero), sign > 0))
                            - Part(term, Duhamel(term, at, PolynomialSystems.Normal(-k), C(Rational.Zero), sign < 0))) / (2 * k);
                    var sinh = Expression.Function("sinh", PolynomialSystems.Normal(k * y)) / Expression.Function("sinh", PolynomialSystems.Normal(k * b));
                    total += coefficients[i] * (Particular(y) - Particular(b) * sinh);
                }
            }

            return total.Tidy() * Expression.Sin(PolynomialSystems.Normal(k * x));
        }

        Expression? general = null;
        if (resonant.Count == 0 && forcing.All(f => f.Series.General is not null))
        {
            general = Mode([.. forcing.Select(f => f.Series.General!)], FourierSeriesResult.N, null).Tidy();
        }

        Steps.AddFormula("Sine series in x for the source",
            "u = \\sum Y_n(y)\\sin k_n x, \\quad Y_n'' - k_n^2 Y_n = q_n(y),\\ Y_n(0) = Y_n(b) = 0", "eigenfunction expansion");
        var modes = Solution(general, n => Mode([.. forcing.Select(f => f.Series.At(n))], C(n), n), terms);
        var result = new SeparatedSolution(
            modes.GeneralTerm is { } g && data.GeneralTerm is { } h ? (g + h).Tidy() : null,
            (data.PartialSum + modes.PartialSum).Tidy(), terms);
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }

    /// <summary>
    /// Poisson equation $\Delta u = q(r, \theta)$ in the disk $r \lt R$ with $u(R, \theta) = f(\theta)$: a particular solution of
    /// $\Delta w = q$, term by term $w = \frac{r^{p+2}\cos m\theta}{(p+2)^2 - m^2}$ for $q = r^p\cos m\theta$ (and
    /// $w = \frac{r^m\ln r\cos m\theta}{2m}$ for $m = p + 2$), plus the solution of <see cref="LaplaceDisk(Expression, Expression, Expression, Expression, int)"/>
    /// with the data $f - w(R, \theta)$.
    /// </summary>
    /// <param name="source">The right-hand side $q$: a sum of products $g(r)h(\theta)$ with polynomials $g$ and $h$ a
    /// combination of constants and sines and cosines of $m\theta + \delta$ with integers $m$.</param>
    /// <param name="f">The boundary value $u(R, \theta)$ on $[-\pi, \pi]$.</param>
    /// <param name="theta">The angle.</param>
    /// <param name="r">The radius variable.</param>
    /// <param name="radius">The radius $R$ of the disk.</param>
    /// <param name="terms">The number of modes in the partial sum.</param>
    /// <exception cref="NotSupportedException">The source has another form than the one above.</exception>
    public static SeparatedSolution PoissonDisk(Expression source, Expression f, Expression theta, Expression r, Expression radius, int terms = 5)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(f);
        var (rn, th) = (VariableNames.Of(r), VariableNames.Of(theta));
        Expression w = C(Rational.Zero), boundary = C(Rational.Zero);
        foreach (var (radial, angular) in Separate(source, rn, th))
        {
            var coefficients = PolynomialSystems.CoefficientList(radial, rn)
                               ?? throw new NotSupportedException($"The factor {radial} of the source is not a polynomial in {rn}.");
            foreach (var term in TimeTerms(angular, th))
            {
                if (term.M != 0 || !PolynomialSystems.IsZero(term.A)
                    || PolynomialSystems.Normal(term.B) is not ConstantExpression { Value: var frequency } || !frequency.IsInteger)
                {
                    throw new NotSupportedException($"The factor {angular} of the source is not a trigonometric polynomial in {th}.");
                }

                var m = Rational.Abs(frequency);
                var argument = PolynomialSystems.Normal(term.B * theta + term.D);
                var wave = term.Trig switch
                {
                    "sin" => term.C * Expression.Sin(argument),
                    "cos" => term.C * Expression.Cos(argument),
                    _ => term.C,
                };
                for (int p = 0; p < coefficients.Count; p++)
                {
                    if (PolynomialSystems.IsZero(coefficients[p]))
                    {
                        continue;
                    }

                    Rational power = p + 2;
                    var (inside, onCircle) = power == m
                        ? (Expression.Pow(r, C(power)) * Expression.Ln(r) / C(2 * m),
                            Expression.Pow(radius, C(power)) * Expression.Ln(radius) / C(2 * m))
                        : (Expression.Pow(r, C(power)) / C(power * power - m * m),
                            Expression.Pow(radius, C(power)) / C(power * power - m * m));
                    w += coefficients[p] * wave * inside;
                    boundary += coefficients[p] * wave * onCircle;
                }
            }
        }

        w = w.Tidy();
        Steps.AddFormula("Particular solution of the Poisson equation", $"w = {w.ToLatex()}", "undetermined coefficients");
        var data = PolynomialSystems.Normal(f - boundary.Tidy());
        var harmonic = LaplaceDisk(data, theta, r, radius, terms);
        var result = Combine(harmonic, w);
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }
}
