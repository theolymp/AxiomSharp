using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Symbolic integration engine
/// Implements fundamental integration rules and common integral forms
/// </summary>
public static class SymbolicIntegration
{
    /// <summary>
    /// Antiderivative of <paramref name="expr"/> with respect to the variable named <paramref name="variable"/>
    /// (without integration constant), computed by <see cref="Antiderivatives.TryIntegrate"/>: power rule, linearity,
    /// table entries with linear arguments ($\int \sin 2x\,dx = -\tfrac12\cos 2x$), substitution, partial fractions and
    /// integration by parts. If no rule applies the unevaluated marker <c>integral(f, x)</c> is returned.
    /// </summary>
    public static Expression Integrate(this Expression expr, string variable)
        => SymbolIsolation.Run(expr, variable, static (e, name) => Antiderivatives.TryIntegrate(e, name) ?? Expression.Integral(e, name));

    /// <summary>Antiderivative with respect to a variable typed as <see cref="Expression"/> (e.g. from
    /// <c>Expression.Variable("x")</c>); throws <see cref="ArgumentException"/> if it is not a variable.</summary>
    public static Expression Integrate(this Expression expr, Expression variable)
        => expr.Integrate(FluentCalculus.V(variable));

    /// <summary>Antiderivative of <paramref name="expr"/> with respect to the variable <paramref name="variable"/>, see
    /// <see cref="Integrate(Expression, string)"/>.</summary>
    public static Expression Integrate(this Expression expr, VariableExpression variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return SymbolIsolation.Run(expr, variable, static (e, name) => Antiderivatives.TryIntegrate(e, name) ?? Expression.Integral(e, name));
    }
}

/// <summary>
/// Table of standard integrals
/// </summary>
public static class IntegralTable
{
    /// <summary>
    /// Standard power function integrals
    /// </summary>
    public static class PowerIntegrals
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression PowerRule(VariableExpression variable, Rational exponent)
            => PowerRule(variable.Name, exponent);

        /// <summary>
        /// ∫ x^n dx = x^(n+1)/(n+1), n ≠ -1
        /// </summary>
        public static Expression PowerRule(string variable, Rational exponent)
        {
            if (exponent.Equals(new Rational(-1)))
            {
                throw new ArgumentException("Use logarithmic integral for x^(-1)");
            }

            var x = Expression.Variable(variable);
            var n = Expression.Constant(exponent);
            var nPlusOne = n + Expression.Constant(Rational.One);

            return Expression.Power(x, nPlusOne) / nPlusOne;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression LogarithmicIntegral(VariableExpression variable)
            => LogarithmicIntegral(variable.Name);

        /// <summary>
        /// ∫ 1/x dx = ln|x|
        /// </summary>
        public static Expression LogarithmicIntegral(string variable)
        {
            return Expression.Ln(Expression.Abs(Expression.Variable(variable)));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression SqrtIntegral(VariableExpression variable)
            => SqrtIntegral(variable.Name);

        /// <summary>
        /// ∫ √x dx = (2/3)x^(3/2)
        /// </summary>
        public static Expression SqrtIntegral(string variable)
        {
            var x = Expression.Variable(variable);
            var twoThirds = Expression.Constant(new Rational(2, 3));
            var threeHalves = Expression.Constant(new Rational(3, 2));

            return twoThirds * Expression.Power(x, threeHalves);
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression InverseSqrtIntegral(VariableExpression variable)
            => InverseSqrtIntegral(variable.Name);

        /// <summary>
        /// ∫ 1/√x dx = 2√x
        /// </summary>
        public static Expression InverseSqrtIntegral(string variable)
        {
            var x = Expression.Variable(variable);
            var two = Expression.Constant(new Rational(2));

            return two * Expression.Sqrt(x);
        }
    }

    /// <summary>
    /// Exponential and logarithmic integrals
    /// </summary>
    public static class ExponentialIntegrals
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression NaturalExp(VariableExpression variable)
            => NaturalExp(variable.Name);

        /// <summary>
        /// ∫ e^x dx = e^x
        /// </summary>
        public static Expression NaturalExp(string variable)
        {
            return Expression.Exp(Expression.Variable(variable));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression GeneralExp(VariableExpression variable, Rational baseValue)
            => GeneralExp(variable.Name, baseValue);

        /// <summary>
        /// ∫ a^x dx = a^x / ln(a), a > 0, a ≠ 1
        /// </summary>
        public static Expression GeneralExp(string variable, Rational baseValue)
        {
            if (baseValue <= Rational.Zero || baseValue.Equals(Rational.One))
            {
                throw new ArgumentException("Base must be positive and not equal to 1");
            }

            var x = Expression.Variable(variable);
            var a = Expression.Constant(baseValue);
            var lnA = Expression.Ln(a);

            return Expression.Power(a, x) / lnA;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression NaturalLog(VariableExpression variable)
            => NaturalLog(variable.Name);

        /// <summary>
        /// ∫ ln(x) dx = x ln(x) - x
        /// </summary>
        public static Expression NaturalLog(string variable)
        {
            var x = Expression.Variable(variable);
            var lnX = Expression.Ln(x);

            return x * lnX - x;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression GeneralLog(VariableExpression variable, Rational baseValue)
            => GeneralLog(variable.Name, baseValue);

        /// <summary>
        /// ∫ log_a(x) dx = x log_a(x) - x/ln(a)
        /// </summary>
        public static Expression GeneralLog(string variable, Rational baseValue)
        {
            var x = Expression.Variable(variable);
            var a = Expression.Constant(baseValue);
            var logAx = Expression.Ln(x) / Expression.Ln(a);
            var lnA = Expression.Ln(a);

            return x * logAx - x / lnA;
        }
    }

    /// <summary>
    /// Trigonometric integrals
    /// </summary>
    public static class TrigonometricIntegrals
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression SinIntegral(VariableExpression variable)
            => SinIntegral(variable.Name);

        /// <summary>
        /// ∫ sin(x) dx = -cos(x)
        /// </summary>
        public static Expression SinIntegral(string variable)
        {
            return -Expression.Cos(Expression.Variable(variable));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression CosIntegral(VariableExpression variable)
            => CosIntegral(variable.Name);

        /// <summary>
        /// ∫ cos(x) dx = sin(x)
        /// </summary>
        public static Expression CosIntegral(string variable)
        {
            return Expression.Sin(Expression.Variable(variable));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression TanIntegral(VariableExpression variable)
            => TanIntegral(variable.Name);

        /// <summary>
        /// ∫ tan(x) dx = -ln|cos(x)|
        /// </summary>
        public static Expression TanIntegral(string variable)
        {
            var x = Expression.Variable(variable);
            return -Expression.Ln(Expression.Abs(Expression.Cos(x)));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression CotIntegral(VariableExpression variable)
            => CotIntegral(variable.Name);

        /// <summary>
        /// ∫ cot(x) dx = ln|sin(x)|
        /// </summary>
        public static Expression CotIntegral(string variable)
        {
            var x = Expression.Variable(variable);
            return Expression.Ln(Expression.Abs(Expression.Sin(x)));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression SecIntegral(VariableExpression variable)
            => SecIntegral(variable.Name);

        /// <summary>
        /// ∫ sec(x) dx = ln|sec(x) + tan(x)|
        /// </summary>
        public static Expression SecIntegral(string variable)
        {
            var x = Expression.Variable(variable);
            var secX = Expression.Constant(Rational.One) / Expression.Cos(x);
            var tanX = Expression.Tan(x);
            return Expression.Ln(Expression.Abs(secX + tanX));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression CscIntegral(VariableExpression variable)
            => CscIntegral(variable.Name);

        /// <summary>
        /// ∫ csc(x) dx = -ln|csc(x) + cot(x)|
        /// </summary>
        public static Expression CscIntegral(string variable)
        {
            var x = Expression.Variable(variable);
            var cscX = Expression.Constant(Rational.One) / Expression.Sin(x);
            var cotX = Expression.Cos(x) / Expression.Sin(x);
            return -Expression.Ln(Expression.Abs(cscX + cotX));
        }
    }

    /// <summary>
    /// Inverse trigonometric integrals
    /// </summary>
    public static class InverseTrigonometricIntegrals
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression ArcsinForm(VariableExpression variable, Rational a)
            => ArcsinForm(variable.Name, a);

        /// <summary>
        /// ∫ 1/√(a²-x²) dx = arcsin(x/a)
        /// </summary>
        public static Expression ArcsinForm(string variable, Rational a)
        {
            var x = Expression.Variable(variable);
            var aExpr = Expression.Constant(a);
            return Expression.Asin(x / aExpr);
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression ArctanForm(VariableExpression variable, Rational a)
            => ArctanForm(variable.Name, a);

        /// <summary>
        /// ∫ 1/(a²+x²) dx = (1/a)arctan(x/a)
        /// </summary>
        public static Expression ArctanForm(string variable, Rational a)
        {
            var x = Expression.Variable(variable);
            var aExpr = Expression.Constant(a);
            return Expression.Atan(x / aExpr) / aExpr;
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression ArcsecForm(VariableExpression variable, Rational a)
            => ArcsecForm(variable.Name, a);

        /// <summary>
        /// ∫ 1/(x√(x²-a²)) dx = (1/a)arcsec(|x|/a)
        /// </summary>
        public static Expression ArcsecForm(string variable, Rational a)
        {
            var x = Expression.Variable(variable);
            var aExpr = Expression.Constant(a);
            var absX = Expression.Abs(x);
            // arcsec(u) = arccos(1/u)
            var arcsecTerm = Expression.Acos(aExpr / absX);
            return arcsecTerm / aExpr;
        }
    }

    /// <summary>
    /// Hyperbolic function integrals
    /// </summary>
    public static class HyperbolicIntegrals
    {
        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression SinhIntegral(VariableExpression variable)
            => SinhIntegral(variable.Name);

        /// <summary>
        /// ∫ sinh(x) dx = cosh(x)
        /// </summary>
        public static Expression SinhIntegral(string variable)
        {
            return Expression.Cosh(Expression.Variable(variable));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression CoshIntegral(VariableExpression variable)
            => CoshIntegral(variable.Name);

        /// <summary>
        /// ∫ cosh(x) dx = sinh(x)
        /// </summary>
        public static Expression CoshIntegral(string variable)
        {
            return Expression.Sinh(Expression.Variable(variable));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression TanhIntegral(VariableExpression variable)
            => TanhIntegral(variable.Name);

        /// <summary>
        /// ∫ tanh(x) dx = ln(cosh(x))
        /// </summary>
        public static Expression TanhIntegral(string variable)
        {
            var x = Expression.Variable(variable);
            return Expression.Ln(Expression.Cosh(x));
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression CothIntegral(VariableExpression variable)
            => CothIntegral(variable.Name);

        /// <summary>
        /// ∫ coth(x) dx = ln|sinh(x)|
        /// </summary>
        public static Expression CothIntegral(string variable)
        {
            var x = Expression.Variable(variable);
            return Expression.Ln(Expression.Abs(Expression.Sinh(x)));
        }
    }
}

/// <summary>
/// Integration methods and algorithms
/// </summary>
public static class IntegrationMethods
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression IntegrationByParts(Expression u, Expression dv, VariableExpression variable)
        => SymbolIsolation.Run([u, dv], variable, static (e, name) => IntegrationByParts(e[0], e[1], name), static (r, restore, _) => restore(r));

    /// <summary>
    /// Integration by parts: ∫ u dv = uv - ∫ v du
    /// </summary>
    public static Expression IntegrationByParts(Expression u, Expression dv, string variable)
    {
        var v = dv.Integrate(variable);
        var du = u.Differentiate(variable);

        return u * v - (v * du).Integrate(variable);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression SubstitutionIntegration(Expression f, Expression g, VariableExpression variable, string newVariable = "u")
        => SymbolIsolation.Run([f, g], variable, (e, name) => SubstitutionIntegration(e[0], e[1], name, newVariable), static (r, restore, _) => restore(r));

    /// <summary>
    /// Integration by substitution with both variables as objects: <paramref name="f"/> is written in <paramref name="newVariable"/>, the
    /// result in <paramref name="variable"/>.
    /// </summary>
    public static Expression SubstitutionIntegration(Expression f, Expression g, VariableExpression variable, VariableExpression newVariable)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(newVariable);
        const string Placeholder = "__new";
        var written = f.ReplaceSymbols(new Dictionary<Symbol, Expression> { [newVariable.Symbol] = new VariableExpression(Placeholder) });
        return SymbolIsolation.Run([written, g], variable, (e, name) => SubstitutionIntegration(e[0], e[1], name, Placeholder),
            static (r, restore, _) => restore(r));
    }

    /// <summary>
    /// Integration by substitution: $\int f(g(x))\,g'(x)\,dx = F(g(x))$ with $F' = f$. <paramref name="f"/> is written in the new variable
    /// (<paramref name="newVariable"/>), the result in <paramref name="variable"/>; without an elementary $F$ it stays an unevaluated integral.
    /// </summary>
    public static Expression SubstitutionIntegration(Expression f, Expression g, string variable, string newVariable = "u")
    {
        if (Antiderivatives.TryIntegrate(f, newVariable) is { } antiderivative)
        {
            return antiderivative.Substitute(newVariable, g).Tidy();
        }

        return Expression.Integral((f.Substitute(newVariable, g) * g.Differentiate(variable)).Tidy(), variable);
    }
}
