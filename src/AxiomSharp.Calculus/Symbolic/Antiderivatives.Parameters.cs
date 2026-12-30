using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class Antiderivatives
{
    /// <summary>
    /// $\int R(x)\,dx$ for a rational function whose coefficients contain real parameters, one antiderivative per case: $\int\frac{dx}{x^2 + a}$ is $\frac{1}{\sqrt a}\arctan\frac{x}{\sqrt a}$
    /// for $a \gt 0$, $\frac{1}{2\sqrt{-a}}\ln\left|\frac{x - \sqrt{-a}}{x + \sqrt{-a}}\right|$ for $a \lt 0$ and $-\frac1x$ for $a = 0$. The powers of a quadratic factor follow from
    /// $\int\frac{du}{(u^2 + c)^l} = \frac{u}{2c(l-1)(u^2 + c)^{l-1}} + \frac{2l-3}{2c(l-1)}\int\frac{du}{(u^2 + c)^{l-1}}$.
    /// </summary>
    /// <exception cref="NotSupportedException">$R$ is not rational in $x$, or the denominator has a factor with parameters that is not supported.</exception>
    public static ParameterCases<Expression> IntegrateCases(Expression integrand, VariableExpression variable)
    {
        ArgumentNullException.ThrowIfNull(integrand);
        return SymbolIsolation.Distinct([integrand], [variable], static (e, v) => Parametric(e[0], v[0].Name)
            ?? throw new NotSupportedException("The function is not rational with supported factors of the denominator."), static (r, back) => r.Map(back));
    }

    internal static ParameterCases<Expression>? Parametric(Expression f, string x)
    {
        var zero = C(0);
        var v = Expression.Variable(x);
        Expression? Term(ParametricFractions.Term p)
        {
            // A/f^l is the sum of the residues of A(s)/f(s)^l·ln(x - s) at the roots α of f: a pole c/(s - α)^j gives c·ln(x - α) for j = 1 and -c/((j - 1)(x - α)^(j - 1)) above
            if (p.Monic is { } m)
            {
                return Transforms.Laplace.RootTerm(p, m, root => Expression.Ln(v - root));
            }

            if (p.Factor is { } q)
            {
                Expression sum = zero;
                for (int k = 0; k < p.A.Length; k++)
                {
                    if (p.A[k].IsZero)
                    {
                        continue;
                    }

                    if (PartialFractions(Polynomial.X.Pow(k), q.Pow(p.Power), x, v) is not { } part)
                    {
                        return null;
                    }

                    sum += p.A[k] * part;
                }
                return sum.Tidy();
            }
            var u = (v - p.Half).Tidy();
            int l = p.Power;
            if (p.Degree == 1)
            {
                return (l == 1 ? p.A[0] * Expression.Ln(Expression.Abs(u)) : -p.A[0] / (C(l - 1) * Expression.Pow(u, l - 1))).Tidy();
            }

            var c = (-p.Delta).Tidy();
            var square = (u * u + c).Tidy();
            Expression result = zero;
            if (!p.A[1].IsZero)
            {
                result += l == 1 ? p.A[1] / C(2) * Expression.Ln(p.Sign < 0 ? square : Expression.Abs(square)) : -p.A[1] / (C(2 * (l - 1)) * Expression.Pow(square, l - 1));
            }

            if (!p.Centered.IsZero)
            {
                Expression one;
                if (p.Sign == 0)
                {
                    one = C(new Rational(-1, 2 * l - 1)) / Expression.Pow(u, 2 * l - 1);
                }
                else
                {
                    one = p.Sign < 0 ? Expression.Function("arctan", (u / p.Width).Tidy()) / p.Width : Expression.Ln(Expression.Abs((u - p.Width) / (u + p.Width))) / (C(2) * p.Width);
                    for (int j = 2; j <= l; j++)
                    {
                        one = u / (C(2 * (j - 1)) * c * Expression.Pow(square, j - 1)) + C(new Rational(2 * j - 3, 2 * (j - 1))) / c * one;
                    }
                }
                result += p.Centered * one;
            }
            return result.Tidy();
        }
        return ParametricFractions.Translate<Expression>(f, x, (c, k) => (c * Expression.Pow(v, k + 1) / C(k + 1)).Tidy(), Term, (a, b) => a.IsZero ? b : b.IsZero ? a : a + b, zero, (e, g) => g(e));
    }

    // x^n e^(ax + c) cos(bx + d) with letters: e^(ax)(P cos + Q sin) has the antiderivative e^(ax)(A cos + B sin), A = (aP - bQ)/(a² + b²), B = (aQ + bP)/(a² + b²),
    // and integration by parts lowers n
    internal static Expression? DampedOscillation(Expression f, string x)
    {
        Expression constant = C(1);
        FunctionExpression? exp = null, wave = null;
        int n = 0;
        bool Collect(Expression e)
        {
            switch (e)
            {
                case var _ when !e.DependsOn(x): constant *= e; return true;
                case NegateExpression m: constant = -constant; return Collect(m.Operand);
                case MultiplyExpression m: return Collect(m.Left) && Collect(m.Right);
                case DivideExpression d when !d.Right.DependsOn(x): constant /= d.Right; return Collect(d.Left);
                case VariableExpression: n++; return true;
                case PowerExpression { Base: VariableExpression, Exponent: ConstantExpression { Value: { IsInteger: true, IsPositive: true } k } } when k < 20: n += (int)k.Numerator; return true;
                case FunctionExpression { FunctionName: KnownFunctions.Exp } g when exp is null: exp = g; return true;
                case FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } g when wave is null: wave = g; return true;
                default: return false;
            }
        }
        if (!Collect(f) || exp is null || wave is null)
        {
            return null;
        }

        var (a, b) = (exp.Argument.Differentiate(x).Simplify(), wave.Argument.Differentiate(x).Simplify());
        if (a.DependsOn(x) || b.DependsOn(x))
        {
            return null;
        }

        var v = Expression.Variable(x);
        var size = (a * a + b * b).Simplify();
        var (p, q) = wave.FunctionName == KnownFunctions.Cos ? (C(1), C(0)) : (C(0), C(1));
        Expression sum = C(0);
        Rational factor = Rational.One;
        for (int k = 0; k <= n; k++)
        {
            (p, q) = (((a * p - b * q) / size).Tidy(), ((a * q + b * p) / size).Tidy());
            sum += constant * C(factor) * (Expression.Pow(v, n - k) * exp) * (p * Expression.Cos(wave.Argument) + q * Expression.Sin(wave.Argument));
            factor *= -(n - k);
        }
        return sum.Tidy();          // one term per power: each has a limit of its own
    }

    // the only case that the assumptions leave; conditions of the form a ≠ b stay, as in e^(ax)/a
    private static Expression? WithLetters(Expression f, string x)
    {
        if (f.GetVariables().All(n => n == x))
        {
            return null;
        }

        if (DampedOscillation(f, x) is { } wave)
        {
            Record("Integration by parts twice", f, wave, x);
            return wave;
        }
        if (Quiet(() => Parametric(f, x)) is not [var only] || only.Requirements.Any(r => r.Condition is not Condition.Relation { Kind: RelationKind.NotEqual }))
        {
            return null;
        }

        foreach (var r in only.Requirements)
        {
            Steps.Add($"This needs {r.Condition}", rule: "partial fractions");
        }

        Record("Partial fractions with letters", f, only.Value, x);
        return only.Value;
    }
}
