using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    public static partial class Fourier
    {
        /// <summary>
        /// $\mathcal F\{R\}(\omega) = \int_{-\infty}^\infty R(t)e^{-i\omega t}dt$ for a rational function whose coefficients contain real parameters, one result per case:
        /// $\mathcal F\{\frac{1}{t^2 + a}\} = \frac{\pi}{\sqrt a}e^{-\sqrt a|\omega|}$ for $a \gt 0$ and $-\frac{\pi}{\sqrt{-a}}\operatorname{sgn}(\omega)\sin(\sqrt{-a}\,\omega)$ for $a \lt 0$
        /// (Cauchy principal value). A multiple real pole $(t - t_0)^{-m}$ gives the Hadamard finite part
        /// $\frac{(-i\omega)^{m-1}}{(m-1)!}(-i\pi\operatorname{sgn}\omega)e^{-i\omega t_0}$, so $\mathcal F\{1/t^2\} = -\pi|\omega|$. Cases with a repeated pair of real roots of a quadratic
        /// factor are <b>not</b> listed.
        /// </summary>
        /// <exception cref="NotSupportedException">$R$ is no proper rational function of $t$, or a factor with parameters has a degree above 2.</exception>
        public static ParameterCases<ComplexExpression> TransformCases(Expression function, VariableExpression t, VariableExpression omega)
        {
            ArgumentNullException.ThrowIfNull(function);
            return SymbolIsolation.Distinct([function], [t, omega], static (e, v) =>
                Cases(e[0], v[0].Name, v[1]) ?? throw new NotSupportedException("The function is not a proper rational function with supported poles."), static (r, back) => r.Map(back));
        }

        // Value null: the integral diverges in this case
        private sealed record Spectrum(ComplexExpression? Value);

        private static ParameterCases<ComplexExpression>? Cases(Expression f, string t, Expression w)
        {
            Spectrum Pole(Expression residue, Expression at, int order = 1)        // PV of r/(t - t₀): -iπ r sgn(ω) e^{-iωt₀}; order m: finite part, times (-iω)^(m-1)/(m-1)!
            {
                Expression scale = One;
                for (int k = 2; k <= order; k++)
                {
                    scale = scale * w / C(k - 1);
                }

                var unit = ((order - 1) % 4) switch { 0 => new ComplexExpression(One, Zero), 1 => new ComplexExpression(Zero, -One), 2 => new ComplexExpression(-One, Zero), _ => new ComplexExpression(Zero, One) };
                var basic = new ComplexExpression(Zero, -(Expression.Pi * Expression.Function("sign", w) * residue * scale));
                return new((unit * basic * Phase(w, at)).Tidy());
            }
            static Spectrum Add(Spectrum a, Spectrum b) => new(a.Value is { } u && b.Value is { } v ? (u + v).Tidy() : null);
            Spectrum? Term(ParametricFractions.Term p)
            {
                if (p.Factor is { } q)
                {
                    var sum = Real(Zero);
                    for (int k = 0; k < p.A.Length; k++)
                    {
                        if (p.A[k].IsZero)
                        {
                            continue;
                        }

                        if (RationalTransform(Polynomial.X.Pow(k), q.Pow(p.Power), t, w) is not { } part)
                        {
                            return HalfPlaneSums.HasRealRoot(q) && p.Power > 1 ? new(null) : null;
                        }

                        sum = new(sum.Real + p.A[k] * part.Real, sum.Imaginary + p.A[k] * part.Imaginary);
                    }
                    return new(sum.Tidy());
                }
                if (p.Degree == 1)
                {
                    return Pole(p.A[0], p.Half, p.Power);
                }

                if (p.Sign < 0)
                {
                    return new((HalfPlaneSums.Quadratic(p.A[1], p.Centered, p.Power, p.Width, w) * Phase(w, p.Half)).Tidy());
                }

                if (p.Sign == 0 || p.Power > 1)
                {
                    return new(null);
                }

                var (half, side) = (p.A[1] / C(2), p.Centered / (C(2) * p.Width));
                return Add(Pole((half + side).Tidy(), (p.Half + p.Width).Tidy()), Pole((half - side).Tidy(), (p.Half - p.Width).Tidy()));
            }
            var cases = ParametricFractions.Translate(f, t, null, Term, Add, new Spectrum(Real(Zero)),
                static (v, g) => new Spectrum(v.Value is null ? null : new ComplexExpression(g(v.Value.Real), g(v.Value.Imaginary))));
            var convergent = cases?.Where(c => c.Value.Value is not null).ToList();
            return convergent is not { Count: > 0 } ? null : new(convergent.Select(c => new ParameterCase<ComplexExpression>(c.Value.Value!, c.Requirements)),
                static (e, g) => new(g(e.Real), g(e.Imaginary)));
        }
    }
}
