using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    public static partial class ResidueCalculus
    {
        /// <summary>
        /// The poles and residues of $R(z)\,e^{\lambda z + c}$ with a rational $R$ whose coefficients, like $\lambda$ and $c$, contain real parameters, one list per case. For a quadratic factor
        /// $(z - h)^2 - \delta$ with the fractions $\frac{B_l(z - h) + C_l}{((z-h)^2 - \delta)^l}$ the residues at $h \pm w$, $w = \sqrt\delta$, are
        /// $\frac{B_1}{2} \pm \sum_l C_l\,\frac{(-1)^{l-1}}{(2w)^{2l-1}}\binom{2l-2}{l-1}$. The order of a pole belongs to general values: it is lower where the numerator vanishes, too.
        /// The variable <c>i</c> is the imaginary unit; all other letters are real. With <c>i</c> the poles have to be roots of real factors of degree 1 or 2, such as $ia$ and $1 \pm i$.
        /// With the exponential factor the principal part $\sum_j a_{-j}(z - z_0)^{-j}$ gives $\operatorname{Res}_{z_0} = e^{\lambda z_0 + c}\sum_j a_{-j}\frac{\lambda^{j-1}}{(j-1)!}$.
        /// </summary>
        /// <exception cref="NotSupportedException">$f$ has another form, or a factor with parameters has a degree above 3 (with a letter in $\lambda$: any factor of degree above 2).</exception>
        public static ParameterCases<ImmutableArray<PoleResidue>> ResidueCases(Expression f, VariableExpression z)
        {
            ArgumentNullException.ThrowIfNull(f);
            return SymbolIsolation.Distinct([f], [z], static (e, v) => Cases(e[0], v[0].Name), static (r, back) => r.Map(back));
        }

        private sealed record PoleList(ImmutableArray<PoleResidue> Poles);

        private static ParameterCases<ImmutableArray<PoleResidue>> Cases(Expression f, string z)
        {
            static ComplexExpression Real(Expression e) => ComplexExpression.FromReal(e.Tidy());
            static Rational Binomial(int l) => Enumerable.Range(1, l - 1).Aggregate(Rational.One, (c, k) => c * (l - 1 + k) / k);   // (2l-2 choose l-1)

            PoleList Add(PoleList a, PoleList b)
            {
                var all = a.Poles.ToBuilder();
                foreach (var p in b.Poles)
                {
                    int i = all.ToList().FindIndex(o => o.Location.Equals(p.Location));
                    if (i < 0)
                    {
                        all.Add(p);
                    }
                    else
                    {
                        all[i] = all[i] with { Residue = (all[i].Residue + p.Residue).Tidy() };
                    }
                }
                return new(all.ToImmutable());
            }

            var (rational, lambda, shift) = SplitExponential(f, z);
            if (f.DependsOn("i"))
            {
                return new(ComplexResidues.Run(rational, lambda, shift, z), static (poles, g) => [.. poles.Select(p => p with { Location = Both(p.Location, g), Residue = Both(p.Residue, g) })]);
            }

            PoleList Exponential(ParametricFractions.Term p)
            {
                // the terms of (2w + t)^{-l} (B (w + t) + C) around t = 0 for both signs of w
                var (half, width, sign, b, c) = (p.Half, p.Width, p.Sign, p.A.Length > 1 ? p.A[1] : Zero, p.Degree == 2 ? p.Centered : p.A[0]);
                if (p.Factor is { } q)
                {
                    if (q.Degree > 2)
                    {
                        throw new NotSupportedException("Residues with a letter in the exponent need denominators with factors of degree 1 or 2.");
                    }

                    half = Expression.Constant(q.Degree == 1 ? -q[0] : -q[1] / 2);
                    if (q.Degree == 2)
                    {
                        var delta = q[1] * q[1] / 4 - q[0];
                        (width, sign, c) = (Expression.Sqrt(Expression.Constant(Rational.Abs(delta))), delta.IsNegative ? -1 : 1, (p.A[0] + b * half).Tidy());
                    }
                }
                ComplexExpression Pole(ComplexExpression at, Func<int, ComplexExpression> principal, int order)
                {
                    var sum = Real(Zero);
                    Expression power = Expression.Constant(Rational.One);
                    for (int j = 1; j <= order; j++)
                    {
                        if (j > 1)
                        {
                            power = (power * lambda / Expression.Constant(j - 1)).Tidy();
                        }

                        sum = sum + principal(j) * Real(power);
                    }
                    var size = Expression.Exp((lambda * at.Real + shift).Tidy());
                    var angle = (lambda * at.Imaginary).Tidy();
                    return (sum * new ComplexExpression(size * Expression.Cos(angle), size * Expression.Sin(angle))).Tidy();
                }
                int l = p.Power;
                if (p.Degree == 1)
                {
                    return new([new(Real(half), p.Multiplicity, Pole(Real(half), j => Real(j == l ? p.A[0] : Zero), l))]);
                }

                if (sign == 0)
                {
                    return new([new(Real(half), 2 * p.Multiplicity, Pole(Real(half), j => Real(j == 2 * l ? c : j == 2 * l - 1 ? b : Zero), 2 * l))]);
                }

                var poles = new List<PoleResidue>();
                foreach (int side in new[] { 1, -1 })
                {
                    var w = sign > 0 ? Real(side * width) : new ComplexExpression(Zero, (side * width).Tidy());
                    var inverse = sign > 0 ? Real(1 / (2 * side * width)) : new ComplexExpression(Zero, (-1 / (2 * side * width)).Tidy());
                    ComplexExpression Binomials(int i)              // (-l choose i)(2w)^{-l-i}
                    {
                        if (i < 0)
                        {
                            return Real(Zero);
                        }

                        var r = Rational.One;
                        for (int k = 0; k < i; k++)
                        {
                            r *= new Rational(-l - k, k + 1);
                        }

                        var t = Real(Expression.Constant(r));
                        for (int k = 0; k < l + i; k++)
                        {
                            t = (t * inverse).Tidy();
                        }

                        return t;
                    }
                    var at = (Real(half) + w).Tidy();
                    poles.Add(new(at, p.Multiplicity, Pole(at, j => (Binomials(l - j) * (w * Real(b) + Real(c)) + Binomials(l - j - 1) * Real(b)).Tidy(), l)));
                }
                return new([.. poles]);
            }

            PoleList Term(ParametricFractions.Term p)
            {
                if (!lambda.IsZero)
                {
                    return Exponential(p);
                }

                var zero = Expression.Constant(Rational.Zero);
                if (p.Factor is { } q)
                {
                    var sum = new PoleList([]);
                    for (int k = 0; k < p.A.Length; k++)
                    {
                        if (p.A[k].IsZero)
                        {
                            continue;
                        }

                        var x = Expression.Variable(z);
                        var part = Residues(Polynomial.X.Pow(k).ToExpression(x) / q.Pow(p.Power).ToExpression(x), z);
                        sum = Add(sum, new([.. part.Select(r => new PoleResidue(r.Location, p.Multiplicity, (p.A[k] * r.Residue).Tidy()))]));
                    }
                    return sum;
                }
                if (p.Degree == 1)
                {
                    return new([new(Real(p.Half), p.Multiplicity, Real(p.Power == 1 ? p.A[0] : zero))]);
                }

                var first = p.Power == 1 ? p.A[1] : zero;
                if (p.Sign == 0)
                {
                    return new([new(Real(p.Half), 2 * p.Multiplicity, Real(first))]);
                }
                // 1/(2w)^{2l-1} for w = iω is -i (-1)^{l-1}/(2ω)^{2l-1}
                var size = Expression.Constant(Binomial(p.Power)) * p.Centered / Expression.Pow(2 * p.Width, 2 * p.Power - 1);
                if (p.Sign > 0 && p.Power % 2 == 0)
                {
                    size = -size;
                }

                return new([.. new[] { 1, -1 }.Select(side => p.Sign > 0
                    ? new PoleResidue(Real(p.Half + side * p.Width), p.Multiplicity, Real(first / 2 + side * size))
                    : new PoleResidue(new ComplexExpression(p.Half, side * p.Width).Tidy(), p.Multiplicity, new ComplexExpression(first / 2, -side * size).Tidy()))]);
            }

            var cases = ParametricFractions.Translate(rational, z, (_, _) => new PoleList([]), Term, Add, new PoleList([]),
                static (v, g) => new PoleList([.. v.Poles.Select(p => p with { Location = Both(p.Location, g), Residue = Both(p.Residue, g) })]))
                ?? throw new NotSupportedException("f is not a rational function with supported poles.");
            return new(cases.Select(c => new ParameterCase<ImmutableArray<PoleResidue>>(c.Value.Poles, c.Requirements)),
                static (poles, g) => [.. poles.Select(p => p with { Location = Both(p.Location, g), Residue = Both(p.Residue, g) })]);
        }

        // f = R(z) e^{λz + c}
        private static (Expression Rational, Expression Lambda, Expression Shift) SplitExponential(Expression f, string z)
        {
            var (rest, exponent) = (Expression.Constant(Rational.One) as Expression, Zero);
            void Walk(Expression e, bool over)
            {
                switch (e)
                {
                    case MultiplyExpression m: Walk(m.Left, over); Walk(m.Right, over); break;
                    case DivideExpression d: Walk(d.Left, over); Walk(d.Right, !over); break;
                    case NegateExpression n: rest = -rest; Walk(n.Operand, over); break;
                    case FunctionExpression { FunctionName: KnownFunctions.Exp } g when g.DependsOn(z): exponent = over ? exponent - g.Argument : exponent + g.Argument; break;
                    default: rest = over ? rest / e : rest * e; break;
                }
            }
            Walk(f, false);
            if (exponent.IsZero)
            {
                return (f, Zero, Zero);
            }

            var lambda = exponent.Differentiate(z).Simplify();
            if (lambda.DependsOn(z))
            {
                throw new NotSupportedException("The exponent must be linear in the variable.");
            }

            return (rest.Tidy(), lambda, exponent.Substitute(z, Zero).Simplify());
        }

        private static ComplexExpression Both(ComplexExpression e, Func<Expression, Expression> f) => new(f(e.Real), f(e.Imaginary));
    }
}
