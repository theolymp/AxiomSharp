using TrigTerm = AxiomSharp.Calculus.FourierSeriesResult.TrigTerm;

namespace AxiomSharp.Calculus;

public static partial class BoundaryValueProblems
{
    private static bool IsTimeDependent(Expression source, EndCondition left, EndCondition right, string t)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return source.DependsOn(t) || left.Value.DependsOn(t) || right.Value.DependsOn(t);
    }

    /// <summary>
    /// Heat (<paramref name="g"/> <c>null</c>) or wave equation with time-dependent source or end values: lifting function
    /// plus Duhamel's integral in every mode.
    /// </summary>
    private static SeparatedSolution TimeDependent(Expression f, Expression? g, Expression x, Expression t, Expression speed,
        Expression length, EndCondition left, EndCondition right, Expression source, int terms)
    {
        ArgumentNullException.ThrowIfNull(f);
        var (xn, tn) = (VariableNames.Of(x), VariableNames.Of(t));
        if (left.Value.DependsOn(xn) || right.Value.DependsOn(xn))
        {
            throw new NotSupportedException($"A boundary value must not depend on {xn}.");
        }

        bool wave = g is not null;
        var (a, b) = (left.Value, right.Value);
        Expression zero = C(Rational.Zero), one = C(Rational.One);
        // w = A(t) p(x) + B(t) q(x) carries the end values; (w_xx)/A and (w_xx)/B are the last two entries
        var (p, q, pxx, qxx) = (left.Kind, right.Kind) switch
        {
            (BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet) => (one - x / length, x / length, zero, zero),
            (BoundaryCondition.Dirichlet, BoundaryCondition.Neumann) => (one, x, zero, zero),
            (BoundaryCondition.Neumann, BoundaryCondition.Dirichlet) => (x - length, one, zero, zero),
            _ => (x - x * x / (2 * length), x * x / (2 * length), -(one / length), one / length),
        };
        var w = PolynomialSystems.Normal(a * p + b * q);
        Expression Dt(Expression e) => e.DependsOn(tn) ? e.Differentiate(tn).Tidy() : zero;
        var (ad, bd) = (Dt(a), Dt(b));
        if (wave)
        {
            (ad, bd) = (Dt(ad), Dt(bd));
        }

        // F = q - w_t (or w_tt) + speed^2 w_xx as products of a function of x and a function of t
        var parts = Separate(source, xn, tn);
        parts.Add((p, PolynomialSystems.Normal(-ad)));
        parts.Add((q, PolynomialSystems.Normal(-bd)));
        parts.Add((one, PolynomialSystems.Normal(speed * speed * (pxx * a + qxx * b))));
        var forcing = new List<(Expression Space, List<TrigTerm> Time)>();
        foreach (var group in parts.GroupBy(part => PolynomialSystems.Normal(part.X)))
        {
            var time = PolynomialSystems.Normal(group.Select(part => part.T).Aggregate((u, v) => u + v));
            if (!PolynomialSystems.IsZero(time) && !PolynomialSystems.IsZero(group.Key))
            {
                forcing.Add((group.Key, TimeTerms(time, tn)));
            }
        }

        var v0 = PolynomialSystems.Normal(f - w.Substitute(tn, zero));
        var v1 = wave ? PolynomialSystems.Normal(g! - Dt(w).Substitute(tn, zero)) : zero;
        Steps.AddFormula($"Split u = w + v ({Letter(left.Kind)}{Letter(right.Kind)} conditions)",
            $"w = {w.ToLatex()}, \\quad v({xn}, 0) = {v0.ToLatex()}", "lifting function");

        (Expression? General, Func<int, Expression> At, Expression Mean) Expand(Expression h)
            => PolynomialSystems.IsZero(h) ? (zero, _ => zero, zero) : HalfRangeCoefficients(h, xn, length, left.Kind, right.Kind);
        var initial = Expand(v0);
        var velocity = Expand(v1);
        var sources = forcing.Select(s => (Series: Expand(s.Space), s.Time)).ToList();

        bool mixed = left.Kind != right.Kind;
        var resonant = new Dictionary<TrigTerm, (Rational M, int Sign)>();
        var indices = new SortedSet<int>();
        foreach (var term in sources.SelectMany(s => s.Time))
        {
            if (Resonance(term, speed, length, mixed, wave) is { } hit)
            {
                resonant[term] = hit;
                var index = mixed ? hit.M + new Rational(1, 2) : hit.M;
                indices.Add((int)index.Numerator);
            }
        }

        Expression Amplitude(Expression c, Expression d, IReadOnlyList<Expression> coefficients, Expression k, Rational? index)
        {
            Expression total;
            if (!wave)
            {
                var lambda = PolynomialSystems.Normal(speed * speed * k * k);
                total = c * Expression.Exp((-(lambda * t)).Tidy());
                for (int i = 0; i < sources.Count; i++)
                {
                    if (PolynomialSystems.IsZero(coefficients[i]))
                    {
                        continue;
                    }

                    foreach (var term in sources[i].Time)
                    {
                        bool hit = index is { } m && resonant.TryGetValue(term, out var r) && r.M == m;
                        total += coefficients[i] * Part(term, Duhamel(term, t, PolynomialSystems.Normal(-lambda), zero, hit));
                    }
                }

                return total.Tidy();
            }

            var omega = PolynomialSystems.Normal(speed * k);
            total = c * Expression.Cos(PolynomialSystems.Normal(omega * t))
                    + PolynomialSystems.Normal(d / omega) * Expression.Sin(PolynomialSystems.Normal(omega * t));
            for (int i = 0; i < sources.Count; i++)
            {
                if (PolynomialSystems.IsZero(coefficients[i]))
                {
                    continue;
                }

                foreach (var term in sources[i].Time)
                {
                    int sign = index is { } m && resonant.TryGetValue(term, out var r) && r.M == m ? r.Sign : 0;
                    total += coefficients[i] * Part(term, OscillatorKernel(term, t, omega, sign));
                }
            }

            return total.Tidy();
        }

        Expression Mode(Expression c, Expression d, IReadOnlyList<Expression> coefficients, Expression n, Rational? index)
        {
            var k = EigenFrequency(left.Kind, right.Kind, n, length);
            return Amplitude(c, d, coefficients, k, index) * EigenFunction(left.Kind, PolynomialSystems.Normal(k * x));
        }

        Expression? general = null;
        if (indices.Count == 0 && initial.General is not null && velocity.General is not null && sources.All(s => s.Series.General is not null))
        {
            general = Mode(initial.General, velocity.General, [.. sources.Select(s => s.Series.General!)], FourierSeriesResult.N, null).Tidy();
        }

        Steps.AddFormula("Duhamel's principle in every mode",
            wave
                ? "T_n'' + c^2k_n^2T_n = F_n(t), \\quad F = q - w_{tt} + c^2 w_{xx}"
                : "T_n' + \\alpha^2k_n^2T_n = F_n(t), \\quad F = q - w_t + \\alpha^2 w_{xx}",
            "variation of constants");
        var modes = Solution(general,
            n => Mode(initial.At(n), velocity.At(n), [.. sources.Select(s => s.Series.At(n))], C(n),
                mixed ? new Rational(2 * n - 1, 2) : n), terms);

        // the mode n = 0 of insulated ends: T_0' = F_0 (heat) or T_0'' = F_0 (wave)
        var mean = initial.Mean + velocity.Mean * t;
        foreach (var (series, time) in sources)
        {
            if (PolynomialSystems.IsZero(series.Mean))
            {
                continue;
            }

            foreach (var term in time)
            {
                Expression Integral(TrigTerm u) => Part(u, Duhamel(u, t, zero, zero, IsPolynomialTerm(u)));
                mean += series.Mean * (wave ? t * Integral(term) - Integral(term with { M = term.M + 1 }) : Integral(term));
            }
        }

        var result = Combine(modes, PolynomialSystems.Normal(w + mean));
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }

    /// <summary>
    /// Duhamel's integral of $T'' + \omega^2T$ for a forcing term; <paramref name="sign"/> is that of the frequency $\pm\omega$
    /// of a resonant term, $0$ otherwise. $\sin\omega(t-s)/\omega = (e^{i\omega(t-s)} - e^{-i\omega(t-s)})/(2i\omega)$.
    /// </summary>
    private static (Expression Re, Expression Im) OscillatorKernel(TrigTerm term, Expression t, Expression omega, int sign)
    {
        Expression zero = C(Rational.Zero);
        var plus = Duhamel(term, t, zero, omega, sign > 0);
        var minus = Duhamel(term, t, zero, PolynomialSystems.Normal(-omega), sign < 0);
        return ((plus.Im - minus.Im) / (2 * omega), (minus.Re - plus.Re) / (2 * omega));
    }

    private static bool IsPolynomialTerm(TrigTerm term)
        => PolynomialSystems.IsZero(term.A) && PolynomialSystems.IsZero(term.B);

    /// <summary>Real part (cosine or no trigonometric factor) or imaginary part (sine), times the constant of the term.</summary>
    private static Expression Part(TrigTerm term, (Expression Re, Expression Im) value)
        => term.C * (term.Trig == "sin" ? value.Im : value.Re);

    /// <summary>
    /// $e^{id}\int_0^t e^{\kappa(t-s)}s^me^{\mu s}ds$ with $\mu = a + ib$ and $\kappa = \kappa_r + i\kappa_i$: for
    /// $\nu = \mu - \kappa \ne 0$ it is
    /// $e^{id}\Bigl(e^{\mu t}\sum_{j=0}^{m}(-1)^j\frac{m!}{(m-j)!}\frac{t^{m-j}}{\nu^{j+1}} - (-1)^m\frac{m!}{\nu^{m+1}}e^{\kappa t}\Bigr)$,
    /// for $\nu = 0$ (<paramref name="resonant"/>) it is $e^{id}e^{\kappa t}\frac{t^{m+1}}{m+1}$.
    /// </summary>
    private static (Expression Re, Expression Im) Duhamel(TrigTerm term, Expression t, Expression kappaRe, Expression kappaIm, bool resonant)
    {
        Expression zero = C(Rational.Zero), one = C(Rational.One);
        Expression Power(Expression e, int k) => k == 0 ? one : k == 1 ? e : Expression.Pow(e, C(k));
        Expression Exp(Expression rate) => PolynomialSystems.IsZero(rate) ? one : Expression.Exp(PolynomialSystems.Normal(rate * t));
        (Expression, Expression) Turn(Expression frequency, Expression shift)
        {
            var argument = PolynomialSystems.Normal(frequency * t + shift);
            return PolynomialSystems.IsZero(argument) ? (one, zero) : (Expression.Cos(argument), Expression.Sin(argument));
        }
        static (Expression, Expression) Times((Expression Re, Expression Im) u, (Expression Re, Expression Im) v)
            => ((u.Re * v.Re - u.Im * v.Im).Tidy(), (u.Re * v.Im + u.Im * v.Re).Tidy());

        int m = term.M;
        if (resonant)
        {
            var grow = Exp(kappaRe) * Power(t, m + 1) / C(m + 1);
            var (cos, sin) = Turn(kappaIm, term.D);
            return ((grow * cos).Tidy(), (grow * sin).Tidy());
        }

        var nr = PolynomialSystems.Normal(term.A - kappaRe);
        var ni = PolynomialSystems.Normal(term.B - kappaIm);
        var square = PolynomialSystems.Normal(nr * nr + ni * ni);
        (Expression Re, Expression Im) Inverse(int power)   // 1/nu^power
        {
            var (u, v) = FourierSeriesResult.ConjugatePower(nr, ni, power);
            var denominator = Power(square, power);
            return (PolynomialSystems.Normal(u) / denominator, PolynomialSystems.Normal(v) / denominator);
        }

        Expression re = zero, im = zero;
        for (int j = 0; j <= m; j++)
        {
            var factor = C((j % 2 == 0 ? 1 : -1) * FourierSeriesResult.Falling(m, j)) * Power(t, m - j);
            var (u, v) = Inverse(j + 1);
            re += factor * u;
            im += factor * v;
        }

        var particular = Times(Turn(term.B, term.D), (re.Tidy(), im.Tidy()));
        var last = Inverse(m + 1);
        var weight = C((m % 2 == 0 ? 1 : -1) * FourierSeriesResult.Falling(m, m));
        var shifted = Times(Turn(zero, term.D), ((weight * last.Re).Tidy(), (weight * last.Im).Tidy()));
        var homogeneous = Times(Turn(kappaIm, zero), shifted);
        var (grows, decays) = (Exp(term.A), Exp(kappaRe));
        return ((grows * particular.Item1 - decays * homogeneous.Item1).Tidy(), (grows * particular.Item2 - decays * homogeneous.Item2).Tidy());
    }

    /// <summary>
    /// Whether the forcing term hits an eigenfrequency: $a = -\alpha^2k^2$, $b = 0$ (heat) or $a = 0$, $b = \pm ck$ (wave) with
    /// $k = m\pi/L$, $m = n$ or $(2n-1)/2$. Returns $m$ and the sign of $b$. With <paramref name="growth"/> (for
    /// $Y'' - k^2Y$) the condition is $b = 0$, $a = \pm k$, and the sign is that of $a$.
    /// </summary>
    private static (Rational M, int Sign)? Resonance(TrigTerm term, Expression speed, Expression length, bool mixed, bool wave,
        bool growth = false)
    {
        var (rate, other) = wave != growth ? (term.B, term.A) : (term.A, term.B);
        if (!PolynomialSystems.IsZero(other))
        {
            return FourierSeriesResult.IsSurelyNonzero(other)
                ? null
                : throw new NotSupportedException($"Cannot decide whether the rate {other} of the forcing is zero.");
        }

        var ratio = PolynomialSystems.Normal(wave
            ? rate * length / (speed * Expression.Pi)
            : -rate * length * length / (speed * speed * Expression.Pi * Expression.Pi));
        // m as an integer (equal ends) or half an odd integer (mixed ends)
        bool Fits(Rational m) => mixed ? (2 * m).IsInteger && !(2 * m).Numerator.IsEven : m.IsInteger && !m.IsZero;
        if (ratio is ConstantExpression { Value: var r })
        {
            if (wave)
            {
                var abs = Rational.Abs(r);
                return Fits(abs) && abs < 100_000 ? (abs, r.IsNegative ? -1 : 1) : null;
            }

            if (r.IsNegative || r.IsZero)
            {
                return null;
            }

            var root = RationalMath.Sqrt(r, 30);
            return root * root == r && Fits(root) && root < 100_000 ? (root, 1) : null;
        }

        if (!ratio.GetVariables().IsEmpty)
        {
            return null;   // letters: generic values
        }

        if (LimitAlgebra.Approximate(ratio) is not { } value)
        {
            throw new NotSupportedException($"Cannot decide whether the forcing rate {rate} is an eigenfrequency.");
        }

        if (!wave && value.IsNegative)
        {
            return null;
        }

        var near = wave ? Rational.Abs(value) : RationalMath.Sqrt(value, 30);
        var candidate = mixed ? Rational.Floor(near) + new Rational(1, 2) : Rational.Floor(near + new Rational(1, 2));
        return Fits(candidate) && Rational.Abs(near - candidate) < new Rational(1, 1_000_000_000)
            ? throw new NotSupportedException($"Cannot decide whether the forcing rate {rate} is an eigenfrequency.")
            : null;
    }

    /// <summary>A function of one variable $t$ as a sum of $c\,t^me^{at}$, possibly times one sine or cosine of $bt + d$.</summary>
    private static List<TrigTerm> TimeTerms(Expression function, string t)
    {
        var result = new List<TrigTerm>();
        foreach (var summand in FourierSeriesResult.Summands(function.TrigReduce().Tidy()))
        {
            if (!FourierSeriesResult.TryParseTrigTerm(summand, t, out var term))
            {
                throw new NotSupportedException($"The factor {summand} depending on {t} is not a term c {t}^m e^(a{t}) sin or cos (b{t} + d).");
            }

            result.Add(term);
        }

        return result;
    }

    /// <summary>Writes $q$ as a sum of products $h(x)\,g(t)$.</summary>
    private static List<(Expression X, Expression T)> Separate(Expression e, string x, string t)
    {
        Expression one = C(Rational.One);
        if (!e.DependsOn(t))
        {
            return [(e, one)];
        }

        if (!e.DependsOn(x))
        {
            return [(one, e)];
        }

        List<(Expression X, Expression T)> Product(List<(Expression X, Expression T)> u, List<(Expression X, Expression T)> v)
            => u.Count * v.Count > 200
                ? throw new NotSupportedException($"The source {e} has too many terms.")
                : [.. from i in u from j in v select ((i.X * j.X).Tidy(), (i.T * j.T).Tidy())];
        switch (e)
        {
            case AddExpression add:
                return [.. Separate(add.Left, x, t), .. Separate(add.Right, x, t)];
            case SubtractExpression sub:
                return [.. Separate(sub.Left, x, t), .. Separate(sub.Right, x, t).Select(s => (s.X, (-s.T).Tidy()))];
            case NegateExpression neg:
                return [.. Separate(neg.Operand, x, t).Select(s => (s.X, (-s.T).Tidy()))];
            case MultiplyExpression mul:
                return Product(Separate(mul.Left, x, t), Separate(mul.Right, x, t));
            case DivideExpression div when Separate(div.Right, x, t) is [var (dx, dt)]:
                return [.. Separate(div.Left, x, t).Select(s => ((s.X / dx).Tidy(), (s.T / dt).Tidy()))];
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } power when k.IsInteger && k > 0 && k <= 6:
                var factor = Separate(power.Base, x, t);
                var total = factor;
                for (int i = 1; i < (int)k.Numerator; i++)
                {
                    total = Product(total, factor);
                }

                return total;
            case FunctionExpression { FunctionName: KnownFunctions.Exp or KnownFunctions.Sin or KnownFunctions.Cos } function when function.GetType() == typeof(FunctionExpression):
                Expression space = C(Rational.Zero), time = C(Rational.Zero);
                foreach (var summand in FourierSeriesResult.Summands(PolynomialSystems.Normal(function.Argument)))
                {
                    if (!summand.DependsOn(t))
                    {
                        space += summand;
                    }
                    else if (!summand.DependsOn(x))
                    {
                        time += summand;
                    }
                    else
                    {
                        throw new NotSupportedException($"The source term {e} is not a product of a function of {x} and a function of {t}.");
                    }
                }

                (space, time) = (space.Tidy(), time.Tidy());
                return function.FunctionName switch
                {
                    "exp" => [(Expression.Exp(space), Expression.Exp(time))],
                    "sin" => [(Expression.Sin(space), Expression.Cos(time)), (Expression.Cos(space), Expression.Sin(time))],
                    _ => [(Expression.Cos(space), Expression.Cos(time)), (Expression.Sin(space), (-Expression.Sin(time)).Tidy())],
                };
            default:
                throw new NotSupportedException($"The source term {e} is not a product of a function of {x} and a function of {t}.");
        }
    }
}
