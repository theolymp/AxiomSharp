using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    public static partial class ResidueCalculus
    {
        /// <summary>
        /// $\int_{-\infty}^{\infty} R(x)\,dx$ for a rational function whose coefficients contain real parameters, one result per case:
        /// $\int_{-\infty}^\infty\frac{dx}{x^2 + a} = \frac{\pi}{\sqrt a}$ for $a \gt 0$. Cases with a pole on the real axis are <b>not</b> listed, because the integral diverges there.
        /// A quadratic factor gives $\int\frac{B(x-h) + C}{((x-h)^2 + \omega^2)^l}dx = \frac{C\,\pi}{4^{l-1}\omega^{2l-1}}\binom{2l-2}{l-1}$.
        /// </summary>
        /// <exception cref="NotSupportedException">$R$ is not rational in $x$, or a factor with parameters has a degree above 2.</exception>
        /// <exception cref="ArgumentException">The integral diverges in all cases.</exception>
        public static ParameterCases<Expression> RealIntegralCases(Expression f, VariableExpression x)
        {
            ArgumentNullException.ThrowIfNull(f);
            return SymbolIsolation.Distinct([f], [x], static (e, v) => Line(e[0], v[0].Name), static (r, back) => r.Map(back));
        }

        // the value (null: a pole on the axis) and the coefficient of 1/x at infinity
        private sealed record LineValue(Expression? Value, Expression Tail);

        private static ParameterCases<Expression> Line(Expression f, string x)
        {
            LineValue Add(LineValue a, LineValue b) => new(a.Value is { } u && b.Value is { } v ? (u + v).Tidy() : null, (a.Tail + b.Tail).Tidy());
            LineValue Term(ParametricFractions.Term p)
            {
                var tail = p.Power == 1 ? p.A[^1] : Zero;
                if (p.Factor is { } q)
                {
                    if (HalfPlaneSums.HasRealRoot(q))
                    {
                        return new(null, tail);
                    }

                    Expression sum = Zero;
                    for (int k = 0; k < p.A.Length; k++)
                    {
                        if (!p.A[k].IsZero)
                        {
                            sum += p.A[k] * HalfPlane(Polynomial.X.Pow(k), q.Pow(p.Power), AlgebraicNumber.Zero, x, upper: true, "").Real;
                        }
                    }

                    return new(sum.Tidy(), tail);
                }
                if (p.Degree == 1 || p.Sign >= 0)
                {
                    return new(null, tail);
                }

                var size = Enumerable.Range(1, p.Power - 1).Aggregate(Rational.One, (c, k) => c * (2 * k - 1) / (2 * k));      // binomial / 4^{l-1}
                return new((Expression.Constant(size) * p.Centered * Expression.Pi / Expression.Pow(p.Width, 2 * p.Power - 1)).Tidy(), tail);
            }
            var cases = ParametricFractions.Translate(f, x, (_, _) => new LineValue(null, Zero), Term, Add, new LineValue(Zero, Zero),
                static (v, g) => new LineValue(v.Value is null ? null : g(v.Value), g(v.Tail)))
                ?? throw new NotSupportedException("f is not a rational function with supported poles.");
            var convergent = cases.Where(c => c.Value.Value is not null && PolynomialSystems.Normal(c.Value.Tail).IsZero).ToList();
            if (convergent.Count == 0)
            {
                throw new ArgumentException("The integral diverges: a pole on the real axis, or the degree of the denominator does not exceed that of the numerator by 2.");
            }

            return new(convergent.Select(c => new ParameterCase<Expression>(c.Value.Value!, c.Requirements)), static (e, g) => g(e));
        }

        // Irreducible factors without simple roots: the residue sum if all roots lie inside the circle, nothing if all lie outside, the residues at the
        // single roots RootOf(g, k) inside if the circle separates them (real and imaginary part), and the rest of the fraction
        private static (Expression Sum, Expression Imaginary, Polynomial<Rational> Num, Polynomial<Rational> Den) WholeFactors(Polynomial<Rational> num, Polynomial<Rational> den, Rational lambda,
            ComplexOf<Rational> center, Rational radius)
        {
            if (den.Degree < 4)
            {
                return (Zero, Zero, num, den);
            }

            (num, den) = RationalFunctions.Reduce(num, den);
            if (Transforms.SplitCubicFactors(num.DivRem(den).Remainder, den, higher: true) is not { } split || !split.Cubics.Any(p => p.IsRootSum))
            {
                return (Zero, Zero, num, den);
            }

            var (sum, restNum, restDen) = (Zero, split.Num, split.Den);
            Expression separated = Zero, separatedIm = Zero;
            foreach (var part in split.Cubics)
            {
                if (!part.IsRootSum)            // back to the fraction
                {
                    var power = part.Factor.Pow(part.Multiplicity);
                    (restNum, restDen) = (restNum * power + part.Numerator * restDen, restDen * power);
                    continue;
                }
                var roots = PolynomialRoots.RootsOfFactor(new(part.Factor, 1, true), EvaluationContext.Empty.WithDigits(40));
                int inside = 0, outside = 0;
                foreach (var z in roots)
                {
                    var square = Dist(new(z.Real, z.Imaginary), center);
                    var e = z.ErrorBound;
                    if (radius > e && square < (radius - e) * (radius - e))
                    {
                        inside++;
                    }
                    else if (square > (radius + e) * (radius + e))
                    {
                        outside++;
                    }
                }
                if (outside == roots.Length)
                {
                    continue;
                }

                if (inside < roots.Length)
                {
                    var (re, im) = Separated(part, lambda, center, radius);
                    (separated, separatedIm) = (separated + re, separatedIm + im);
                    continue;
                }
                // a constant summand adds up to a rational number
                if (lambda.IsZero && RootSumExpression.Sum(part.Factor.Coefficients, part.Residue, Polynomial.Of(1)) is { } total)
                {
                    sum += Expression.Constant(total);
                }
                else
                {
                    sum += part.RootSum((root, l) =>
                {
                    Rational k = Rational.One;
                    for (int j = 1; j < l; j++)
                    {
                        k *= lambda / j;
                    }

                    return Expression.Constant(k) * Expression.Exp(Expression.Constant(lambda) * root);
                });
                }

                Steps.Add($"All roots of an irreducible factor of degree {part.Factor.Degree} lie inside the circle: sum of all its residues", sum, "residue theorem");
            }
            return ((sum + separated).Tidy(), separatedIm.Tidy(), restNum, restDen);
        }

        /// <summary>
        /// The residues of $\frac{N(z)}{g(z)^m}e^{\lambda z}$ at those roots $\theta = \operatorname{RootOf}(g, k)$ inside the circle: with the principal part
        /// $\sum_j c_j(\theta)(z - \theta)^{-j}$ the residue is $C(\theta)e^{\lambda\theta}$, $C = \sum_j c_j\frac{\lambda^{j-1}}{(j-1)!}$, a polynomial in $\theta$.
        /// For $\theta = a + ib$ its parts are $e^{\lambda a}(\Re C\cos\lambda b - \Im C\sin\lambda b)$ and $e^{\lambda a}(\Re C\sin\lambda b + \Im C\cos\lambda b)$.
        /// </summary>
        private static (Expression Re, Expression Im) Separated(Transforms.CubicPart part, Rational lambda, ComplexOf<Rational> center, Rational radius)
        {
            int m = part.Multiplicity;
            var c = SeriesAnalysis.Laurent(part.Numerator, part.Factor.Pow(m), m, part.Factor);
            var C = Polynomial.Of([Rational.Zero]);
            Rational k = Rational.One;
            for (int j = 1; j <= m; j++) { C += c[j].Scale(k); k *= lambda / j; }
            Expression re = Zero, im = Zero;
            var l = Expression.Constant(lambda);
            foreach (var theta in RootOfExpression.AllRoots(part.Factor.Coefficients))
            {
                if (!Inside(theta))
                {
                    continue;
                }

                if (theta.IsReal)
                {
                    re += C.ToExpression(theta) * (lambda.IsZero ? Expression.Constant(Rational.One) : Expression.Exp(l * theta));
                    continue;
                }
                Expression cr = new AlgebraicPartExpression(theta, C.Coefficients, false), ci = new AlgebraicPartExpression(theta, C.Coefficients, true);
                if (lambda.IsZero) { (re, im) = (re + cr, im + ci); continue; }
                Expression a = new AlgebraicPartExpression(theta, [Rational.Zero, Rational.One], false), b = new AlgebraicPartExpression(theta, [Rational.Zero, Rational.One], true);
                var (e, cos, sin) = (Expression.Exp(l * a), Expression.Cos(l * b), Expression.Sin(l * b));
                (re, im) = (re + e * (cr * cos - ci * sin), im + e * (cr * sin + ci * cos));
            }
            Steps.Add($"The circle separates the roots of {part.Factor}: residues at the roots RootOf inside it", re, "residue theorem");
            return (re, im);

            bool Inside(RootOfExpression theta)
            {
                for (int digits = 40; digits <= 320; digits *= 2)
                {
                    var (z, error) = theta.Approximate(digits);
                    var square = Dist(z, center);
                    if (radius > error && square < (radius - error) * (radius - error))
                    {
                        return true;
                    }

                    if (square > (radius + error) * (radius + error))
                    {
                        return false;
                    }
                }
                throw new ArgumentException($"Cannot decide whether a root of {part.Factor} lies inside the circle (it is too close to it).");
            }
        }
    }
}
