using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    public static partial class ResidueCalculus
    {
        /// <summary>Highest degree of a binomial factor whose roots are written with radicals and cosines.</summary>
        private const int LargestBinomialDegree = 24;

        private static bool IsBinomial(Polynomial<Rational> g)
            => g.Degree is >= 2 and <= LargestBinomialDegree && !g[0].IsZero && Enumerable.Range(1, g.Degree - 1).All(k => g[k].IsZero);

        private static bool HasOnlyLinearAndBinomialFactors(Polynomial<Rational> den)
        {
            using (Steps.Suppress())
            {
                return PolynomialRoots.Factor(den.Coefficients).Factors.All(f => f.Degree == 1 || IsBinomial(f.Factor));
            }
        }

        /// <summary>
        /// Poles and residues of $e^{\lambda z}P/Q$ at the roots of every irreducible factor $g$ of $Q$ (multiplicity $m$). With the
        /// principal part $\sum_l c_l(\theta)(z-\theta)^{-l}$ the residue is $C(\theta)e^{\lambda\theta}$,
        /// $C = \sum_l c_l\lambda^{l-1}/(l-1)!$, a polynomial in the pole $\theta$. The roots of a binomial $g = z^n - c$ are
        /// $\varrho e^{i\varphi_k}$ with $\varrho = \sqrt[n]{|c|}$ and $\varphi_k = 2\pi k/n$ ($c \gt 0$) or $\pi(2k+1)/n$
        /// ($c \lt 0$); roots of other factors are $\operatorname{RootOf}(g, k)$ (only for $\lambda = 0$).
        /// </summary>
        private static List<PoleResidue> AtRootsOf(Polynomial<Rational> num, Polynomial<Rational> den, Rational lambda, Rational twist = default)
        {
            (num, den) = RationalFunctions.Reduce(num, den);
            var result = new List<PoleResidue>();
            foreach (var factor in PolynomialRoots.Factor(den.Coefficients).Factors)
            {
                var (g, m) = (factor.Factor, factor.Multiplicity);
                var principal = SeriesAnalysis.Laurent(num, den, m, g);
                var (combined, turned) = (Polynomial.Of(), Polynomial.Of());
                Rational power = Rational.One, swung = Rational.Zero, factorial = Rational.One;    // power + i swung = λ^(l-1)
                for (int l = 1; l <= m; l++)
                {
                    if (l > 1) { (power, swung) = (power * lambda - swung * twist, power * twist + swung * lambda); factorial *= l - 1; }
                    combined = combined + (power / factorial) * principal[l];
                    turned = turned + (swung / factorial) * principal[l];
                }
                var (residue, imaginary) = (combined.Coefficients, turned.Coefficients);
                if (g.Degree == 1)
                {
                    var at = -g[0] / g[1];
                    Expression value = Expression.Constant(Polynomial.Of([.. residue]).Evaluate(at));
                    Expression side = Expression.Constant(Polynomial.Of([.. imaginary]).Evaluate(at));
                    if (!lambda.IsZero && !at.IsZero)
                    {
                        var e = Expression.Exp(Expression.Constant(lambda * at));
                        (value, side) = ((value * e).Tidy(), (side * e).Tidy());
                    }

                    if (!twist.IsZero && !at.IsZero)
                    {
                        var angle = Expression.Constant(twist * at);
                        var (cos, sin) = (Expression.Cos(angle), Expression.Sin(angle));
                        (value, side) = ((value * cos - side * sin).Tidy(), (value * sin + side * cos).Tidy());
                    }

                    result.Add(new PoleResidue(new ComplexExpression(Expression.Constant(at), Zero), m, new ComplexExpression(value, side)));
                    continue;
                }
                if (IsBinomial(g))
                {
                    result.AddRange(AtBinomialRoots(-g[0] / g[g.Degree], g.Degree, m, residue, imaginary, lambda, twist));
                    continue;
                }
                if (!twist.IsZero)
                {
                    throw new NotSupportedException("A complex exponent needs poles that have a closed form.");
                }

                foreach (var root in RootOfExpression.AllRoots(g.Coefficients))
                {
                    result.Add(new PoleResidue(Part(root, [Rational.Zero, Rational.One]), m, Part(root, residue)));
                }
            }
            Steps.Add($"Residues at the roots of the irreducible factors as polynomials in the pole: {result.Count} poles", rule: "residue");
            return result;

            static ComplexExpression Part(RootOfExpression root, IReadOnlyList<Rational> c) => root.IsReal
                ? new(Polynomial.Of([.. c]).ToExpression(root).Tidy(), Zero)
                : new(new AlgebraicPartExpression(root, c, false), new AlgebraicPartExpression(root, c, true));
        }

        private static IEnumerable<PoleResidue> AtBinomialRoots(Rational c, int n, int m, IReadOnlyList<Rational> residue,
            IReadOnlyList<Rational> imaginary, Rational lambda, Rational twist)
        {
            var size = Rational.Abs(c);
            Expression Radius(int j)
            {
                if (j == 0)
                {
                    return Expression.Constant(Rational.One);
                }

                var exponent = new Rational(j, n);
                var whole = Rational.Floor(exponent);
                var rest = exponent - whole;
                Expression factor = Expression.Constant(Rational.Pow(size, (int)whole.Numerator));
                return rest.IsZero || size.IsOne ? factor.Tidy() : (factor * Expression.Pow(Expression.Constant(size), Expression.Constant(rest))).Tidy();
            }

            Steps.AddFormula("Roots of a binomial factor z^n - c",
                $"z_k = \\sqrt[{n}]{{{Expression.Constant(size).ToLatex()}}}\\,e^{{i\\pi {(c.IsPositive ? "2k" : "(2k+1)")}/{n}}},\\quad k = 0, \\dots, {n - 1}", "roots");
            for (int k = 0; k < n; k++)
            {
                var angle = new Rational(c.IsPositive ? 2 * k : 2 * k + 1, n);     // in units of π
                var location = new ComplexExpression((Radius(1) * CosPi(angle)).Tidy(), (Radius(1) * SinPi(angle)).Tidy());
                Expression re = Zero, im = Zero;
                for (int j = 0; j < residue.Count; j++)
                {
                    if (residue[j].IsZero)
                    {
                        continue;
                    }

                    var scaled = Expression.Constant(residue[j]) * Radius(j);
                    re += scaled * CosPi(j * angle);
                    im += scaled * SinPi(j * angle);
                }
                for (int j = 0; j < imaginary.Count; j++)
                {
                    if (imaginary[j].IsZero)
                    {
                        continue;
                    }

                    var scaled = Expression.Constant(imaginary[j]) * Radius(j);
                    re -= scaled * SinPi(j * angle);
                    im += scaled * CosPi(j * angle);
                }
                (re, im) = (re.Tidy(), im.Tidy());
                if (!twist.IsZero)
                {
                    // e^{(λ + iμ)z} = e^{λx - μy}(cos(λy + μx) + i sin(λy + μx))
                    var (l, u) = (Expression.Constant(lambda), Expression.Constant(twist));
                    var growth = (l * location.Real - u * location.Imaginary).Tidy();
                    var phase = (l * location.Imaginary + u * location.Real).Tidy();
                    var e = growth.IsZero ? Expression.Constant(Rational.One) : Expression.Exp(growth);
                    var (cos, sin) = phase.IsZero ? (Expression.Constant(Rational.One), Zero) : (Expression.Cos(phase), Expression.Sin(phase));
                    (re, im) = ((e * (re * cos - im * sin)).Tidy(), (e * (re * sin + im * cos)).Tidy());
                }
                else if (!lambda.IsZero)
                {
                    // e^{λz} = e^{λ Re z}(cos(λ Im z) + i sin(λ Im z))
                    var l = Expression.Constant(lambda);
                    var growth = location.Real.IsZero ? Expression.Constant(Rational.One) : Expression.Exp((l * location.Real).Tidy());
                    if (location.Imaginary.IsZero)
                    {
                        (re, im) = ((growth * re).Tidy(), (growth * im).Tidy());
                    }
                    else
                    {
                        var turn = (l * location.Imaginary).Tidy();
                        var (cos, sin) = (Expression.Cos(turn), Expression.Sin(turn));
                        (re, im) = ((growth * (re * cos - im * sin)).Tidy(), (growth * (re * sin + im * cos)).Tidy());
                    }
                }
                yield return new PoleResidue(location, m, new ComplexExpression(re, im));
            }
        }

        private static Expression SinPi(Rational turns) => CosPi(new Rational(1, 2) - turns);

        /// <summary>$\cos(\pi r)$ for a rational $r$, with radicals for the denominators 1, 2, 3, 4, 6.</summary>
        private static Expression CosPi(Rational r)
        {
            r -= 2 * Rational.Floor(r / 2);             // 0 ≤ r < 2
            if (r > 1)
            {
                r = 2 - r;
            }

            var negative = r > new Rational(1, 2);
            if (negative)
            {
                r = 1 - r;
            }

            Expression Half(int radicand) => Expression.Sqrt(Expression.Constant(new Rational(radicand))) / Expression.Constant(new Rational(2));
            Expression value = r.IsZero ? Expression.Constant(Rational.One)
                : r == new Rational(1, 2) ? Zero
                : r == new Rational(1, 3) ? Expression.Constant(new Rational(1, 2))
                : r == new Rational(1, 4) ? Half(2)
                : r == new Rational(1, 6) ? Half(3)
                : Expression.Cos(Expression.Constant(r) * Expression.Pi);
            return negative && !value.IsZero ? (-value).Tidy() : value;
        }
    }
}
