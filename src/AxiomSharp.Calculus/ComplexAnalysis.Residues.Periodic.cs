using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    public static partial class ResidueCalculus
    {
        /// <summary>
        /// $\int_0^{2\pi} R(\cos x, \sin x)\,dx$ for a rational function $R$ without a pole on the circle: with $t = \tan(x/2)$ it is
        /// $\int_{-\infty}^{\infty} R\bigl(\tfrac{1-t^2}{1+t^2}, \tfrac{2t}{1+t^2}\bigr)\tfrac{2\,dt}{1+t^2}$, summed by residues
        /// (<see cref="RealIntegral(Expression, string)"/>). A divergent integral is refused.
        /// </summary>
        public static Expression PeriodicIntegral(Expression f, string x)
        {
            var (g, t) = HalfAngle(f, x);
            return RealIntegral(g, t);
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression PeriodicIntegral(Expression f, VariableExpression x)
            => SymbolIsolation.Run(f, x, (e__, n__) => PeriodicIntegral(e__, n__));

        /// <summary>
        /// The same integral with letters as coefficients, one value per case on the parameters (see
        /// <see cref="RealIntegralCases"/>): $\int_0^{2\pi}\frac{dx}{a + \cos x}$ is $\pm 2\pi/\sqrt{a^2-1}$ for $|a| \gt 1$.
        /// </summary>
        public static ParameterCases<Expression> PeriodicIntegralCases(Expression f, VariableExpression x)
        {
            var (g, t) = HalfAngle(f, x.Name);
            return RealIntegralCases(g, Expression.Variable(t));
        }

        private static (Expression G, string T) HalfAngle(Expression f, string x)
        {
            ArgumentNullException.ThrowIfNull(f);
            var t = x + "_t";
            Expression s = Expression.Variable(t), one = Expression.Constant(Rational.One), two = Expression.Constant(new Rational(2));
            var square = Expression.Pow(s, two);
            var cos = (one - square) / (one + square);
            var sin = two * s / (one + square);

            Expression Walk(Expression e) => !e.DependsOn(x) ? e : e switch
            {
                FunctionExpression { FunctionName: KnownFunctions.Cos, Argument: VariableExpression v } when v.Name == x => cos,
                FunctionExpression { FunctionName: KnownFunctions.Sin, Argument: VariableExpression v } when v.Name == x => sin,
                AddExpression a => Walk(a.Left) + Walk(a.Right),
                SubtractExpression d => Walk(d.Left) - Walk(d.Right),
                MultiplyExpression m => Walk(m.Left) * Walk(m.Right),
                DivideExpression d => Walk(d.Left) / Walk(d.Right),
                NegateExpression n => -Walk(n.Operand),
                PowerExpression { Right: ConstantExpression { Value.IsInteger: true } k } p => Expression.Pow(Walk(p.Left), k),
                _ => throw new NotSupportedException($"f must be a rational function of cos({x}) and sin({x})."),
            };

            var g = Walk(f) * two / (one + square);
            Steps.AddFormula("Half-angle substitution", $"t = \\tan\\frac{{{x}}}{{2}},\\quad \\int_0^{{2\\pi}} = \\int_{{-\\infty}}^{{\\infty}} {g.ToLatex()}\\,dt", "substitution");
            return (PolynomialSystems.Normal(g), t);
        }
    }
}
