#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Classical substitutions for integrals: $\int f(x)\,dx = \int f(\varphi(t))\,\varphi'(t)\,dt$. Every method returns the new integrand
/// $f(\varphi(t))\,\varphi'(t)$ and the substitution, with the square root already simplified.
/// </summary>
/// <remarks>The quadratic $ax^2+bx+c$ is taken from the square root (or half-integer power) in the integrand. If the integrand does not have the
/// form that a substitution needs, an <see cref="ArgumentException"/> says so.</remarks>
public static class TransformationRules
{
    /// <summary>Kind of trigonometric substitution.</summary>
    public enum TrigSubstitutionType
    {
        /// <summary>$x = a\sin\theta$ for $\sqrt{a^2-x^2}$, $|\theta| \le \pi/2$.</summary>
        SineSubstitution,
        /// <summary>$x = a\tan\theta$ for $\sqrt{x^2+a^2}$, $|\theta| \lt \pi/2$.</summary>
        TangentSubstitution,
        /// <summary>$x = a\sec\theta$ for $\sqrt{x^2-a^2}$, $0 \le \theta \lt \pi/2$ (that is $x \ge a$).</summary>
        SecantSubstitution
    }

    /// <summary>Completes the square: $ax^2+bx+c = a\left(x+\frac{b}{2a}\right)^2 + c - \frac{b^2}{4a}$.</summary>
    /// <exception cref="ArgumentException">The expression is not quadratic in the variable.</exception>
    public static Expression CompleteSquare(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run(expr, variable, static (e, name) => CompleteSquare(e, name));

    /// <summary>Form of the overload that takes the variable by name.</summary>
    public static Expression CompleteSquare(Expression expr, string variable)
    {
        if (Quadratic(expr, variable) is not var (a, b, c))
        {
            throw new ArgumentException($"{expr} is not quadratic in {variable}.", nameof(expr));
        }

        var square = Expression.Pow((Expression.Variable(variable) + b / (2 * a)).Tidy(), 2);
        return a * square + (c - b * b / (4 * a)).Tidy();
    }

    /// <summary>Trigonometric substitution for an integrand with $\sqrt{a^2-x^2}$, $\sqrt{x^2+a^2}$ or $\sqrt{x^2-a^2}$.</summary>
    public static (Expression Result, Expression Substitution) TrigonometricSubstitution(Expression expr, VariableExpression variable, TrigSubstitutionType type, string newVariable = "θ")
        => SymbolIsolation.Run([expr], variable, (e, name) => TrigonometricSubstitution(e[0], name, type, newVariable), static (r, restore, _) => (restore(r.Result), restore(r.Substitution)));

    /// <summary>The substitution with the new variable as an object, which the result then contains.</summary>
    public static (Expression Result, Expression Substitution) TrigonometricSubstitution(Expression expr, VariableExpression variable, TrigSubstitutionType type, VariableExpression newVariable)
        => Into(expr, variable, newVariable, (e, name, placeholder) => TrigonometricSubstitution(e, name, type, placeholder));

    /// <summary>Form of the overload that takes the variable by name.</summary>
    public static (Expression Result, Expression Substitution) TrigonometricSubstitution(Expression expr, string variable, TrigSubstitutionType type, string newVariable = "θ")
    {
        var theta = Expression.Variable(newVariable);
        var (a, square, constant) = PureQuadratic(expr, variable);
        Expression sin = Expression.Sin(theta), cos = Expression.Cos(theta), tan = Expression.Tan(theta), sec = Expression.Function("sec", theta);
        return (type, square, constant) switch
        {
            (TrigSubstitutionType.SineSubstitution, -1, 1) => Change(expr, variable, newVariable, a * sin, a * cos, a * cos),
            (TrigSubstitutionType.TangentSubstitution, 1, 1) => Change(expr, variable, newVariable, a * tan, a * sec * sec, a * sec),
            (TrigSubstitutionType.SecantSubstitution, 1, -1) => Change(expr, variable, newVariable, a * sec, a * sec * tan, a * tan),
            _ => throw new ArgumentException($"The square root in {expr} does not have the form for a {type}.", nameof(type)),
        };
    }

    /// <summary>Hyperbolic substitution: $x = a\sinh t$ for $\sqrt{x^2+a^2}$ and $x = a\cosh t$, $t \ge 0$, for $\sqrt{x^2-a^2}$.</summary>
    public static (Expression Result, Expression Substitution) HyperbolicSubstitution(Expression expr, VariableExpression variable, string newVariable = "t")
        => SymbolIsolation.Run([expr], variable, (e, name) => HyperbolicSubstitution(e[0], name, newVariable), static (r, restore, _) => (restore(r.Result), restore(r.Substitution)));

    /// <summary>The substitution with the new variable as an object, which the result then contains.</summary>
    public static (Expression Result, Expression Substitution) HyperbolicSubstitution(Expression expr, VariableExpression variable, VariableExpression newVariable)
        => Into(expr, variable, newVariable, (e, name, placeholder) => HyperbolicSubstitution(e, name, placeholder));

    /// <summary>Form of the overload that takes the variable by name.</summary>
    public static (Expression Result, Expression Substitution) HyperbolicSubstitution(Expression expr, string variable, string newVariable = "t")
    {
        var t = Expression.Variable(newVariable);
        Expression sinh = Expression.Function("sinh", t), cosh = Expression.Function("cosh", t);
        return PureQuadratic(expr, variable) switch
        {
            (var a, 1, 1) => Change(expr, variable, newVariable, a * sinh, a * cosh, a * cosh),
            (var a, 1, -1) => Change(expr, variable, newVariable, a * cosh, a * sinh, a * sinh),
            _ => throw new ArgumentException($"The square root in {expr} is not of the form x^2 + a^2 or x^2 - a^2.", nameof(expr)),
        };
    }

    /// <summary>
    /// Weierstrass substitution $t = \tan\frac x2$ for rational functions of $\sin x$, $\cos x$ and $\tan x$: $\sin x = \frac{2t}{1+t^2}$,
    /// $\cos x = \frac{1-t^2}{1+t^2}$, $dx = \frac{2\,dt}{1+t^2}$. The substitution is returned as $\tan\frac x2$, to go back to $x$.
    /// </summary>
    public static (Expression Result, Expression Substitution) WeierstrassSubstitution(Expression expr, VariableExpression variable, string newVariable = "t")
        => SymbolIsolation.Run([expr], variable, (e, name) => WeierstrassSubstitution(e[0], name, newVariable), static (r, restore, _) => (restore(r.Result), restore(r.Substitution)));

    /// <summary>The substitution with the new variable as an object, which the result then contains.</summary>
    public static (Expression Result, Expression Substitution) WeierstrassSubstitution(Expression expr, VariableExpression variable, VariableExpression newVariable)
        => Into(expr, variable, newVariable, (e, name, placeholder) => WeierstrassSubstitution(e, name, placeholder));

    /// <summary>Form of the overload that takes the variable by name.</summary>
    public static (Expression Result, Expression Substitution) WeierstrassSubstitution(Expression expr, string variable, string newVariable = "t")
    {
        CheckNew(expr, newVariable);
        var (x, t) = (Expression.Variable(variable), Expression.Variable(newVariable));
        Expression denominator = 1 + t * t, sin = 2 * t / denominator, cos = (1 - t * t) / denominator;
        var result = new Replacer(e => e is FunctionExpression f && f.Argument.Equals(x)
            ? f.Name switch
            {
                "sin" => sin,
                "cos" => cos,
                "tan" => sin / cos,
                "cot" => cos / sin,
                "sec" => 1 / cos,
                "csc" => 1 / sin,
                _ => null,
            }
            : null).Apply(expr);
        if (result.DependsOn(variable))
        {
            throw new ArgumentException($"{expr} is not a rational function of sin {variable} and cos {variable}.", nameof(expr));
        }

        return ((result * 2 / denominator).Tidy(), Expression.Tan(x / 2));
    }

    /// <summary>
    /// Euler's substitutions for rational functions of $x$ and $\sqrt{ax^2+bx+c}$:
    /// 1. $\sqrt{\cdot} = t - \sqrt a\,x$ for $a \gt 0$; 2. $\sqrt{\cdot} = xt + \sqrt c$ for $c \gt 0$; 3. $\sqrt{\cdot} = (x-\alpha)\,t$ with a real root
    /// $\alpha$ of the quadratic.
    /// </summary>
    public static (Expression Result, Expression Substitution) EulerSubstitution(Expression expr, VariableExpression variable, int eulerType = 1, string newVariable = "t")
        => SymbolIsolation.Run([expr], variable, (e, name) => EulerSubstitution(e[0], name, eulerType, newVariable), static (r, restore, _) => (restore(r.Result), restore(r.Substitution)));

    /// <summary>The Euler substitution with the new variable as an object, which the result then contains.</summary>
    public static (Expression Result, Expression Substitution) EulerSubstitution(Expression expr, VariableExpression variable, int eulerType, VariableExpression newVariable)
        => Into(expr, variable, newVariable, (e, name, placeholder) => EulerSubstitution(e, name, eulerType, placeholder));

    /// <summary>Form of the overload that takes the variable by name.</summary>
    public static (Expression Result, Expression Substitution) EulerSubstitution(Expression expr, string variable, int eulerType = 1, string newVariable = "t")
    {
        var t = Expression.Variable(newVariable);
        var (a, b, c) = RootQuadratic(expr, variable);
        Expression x, root;
        switch (eulerType)
        {
            case 1 when a.Evaluate() > 0:      // a x^2 + b x + c = t^2 - 2 sqrt(a) t x + a x^2
                var sa = Expression.Sqrt(a).Tidy();
                x = (t * t - c) / (2 * sa * t + b);
                root = t - sa * x;
                break;
            case 2 when c.Evaluate() > 0:      // a x + b = x t^2 + 2 sqrt(c) t
                var sc = Expression.Sqrt(c).Tidy();
                x = (2 * sc * t - b) / (a - t * t);
                root = x * t + sc;
                break;
            case 3 when (b * b - 4 * a * c).Evaluate() > 0:      // a (x - beta) = (x - alpha) t^2
                var d = Expression.Sqrt((b * b - 4 * a * c).Tidy()).Tidy();
                Expression alpha = ((-b - d) / (2 * a)).Tidy(), beta = ((-b + d) / (2 * a)).Tidy();
                x = (a * beta - alpha * t * t) / (a - t * t);
                root = (x - alpha) * t;
                break;
            case 1 or 2 or 3:
                throw new ArgumentException($"Euler's substitution {eulerType} does not apply to the square root in {expr}.", nameof(eulerType));
            default:
                throw new ArgumentOutOfRangeException(nameof(eulerType), eulerType, "Euler's substitutions are numbered 1, 2 and 3.");
        }
        x = x.Tidy();
        return Change(expr, variable, newVariable, x, x.Differentiate(newVariable), root.Tidy());
    }

    // f(phi(t)) phi'(t), where the square root of the quadratic becomes the given expression
    private static (Expression, Expression) Change(Expression f, string x, string t, Expression phi, Expression derivative, Expression root)
    {
        CheckNew(f, t);
        var quadratic = UnderRoot(f, x)!;
        var replaced = new Replacer(e => HalfPower(e) is var (q, n) && q.Equals(quadratic) ? Expression.Pow(root, n) : null).Apply(f);
        return ((replaced.Substitute(x, phi) * derivative).Tidy(), phi.Tidy());
    }

    private static void CheckNew(Expression f, string t)
    {
        if (f.DependsOn(t))
        {
            throw new ArgumentException($"The new variable {t} already occurs in the integrand.", nameof(t));
        }
    }

    // e = q^(n/2) with odd n
    private static (Expression Base, int Numerator)? HalfPower(Expression e) => e switch
    {
        FunctionExpression { Name: "sqrt" } f => (f.Argument, 1),
        PowerExpression { Base: FunctionExpression { Name: "sqrt" } f, Exponent: ConstantExpression { Value: { IsInteger: true } k } } when Rational.Abs(k) < 1000 => (f.Argument, (int)k.Numerator),
        PowerExpression { Base: var q, Exponent: ConstantExpression { Value: var k } } when k.Denominator == 2 && Rational.Abs(k) < 1000 => (q, (int)k.Numerator),
        _ => null,
    };

    private static Expression? UnderRoot(Expression e, string x)
        => HalfPower(e) is var (q, _) && q.DependsOn(x) ? q : e.GetChildren().Select(child => UnderRoot(child, x)).FirstOrDefault(found => found is not null);

    private static (Expression A, Expression B, Expression C) RootQuadratic(Expression f, string x)
        => UnderRoot(f, x) is { } q && Quadratic(q, x) is { } parts ? parts
            : throw new ArgumentException($"{f} contains no square root of a quadratic in {x}.", nameof(f));

    // +-x^2 +- a^2: a and the two signs
    private static (Expression A, int Square, int Constant) PureQuadratic(Expression f, string x)
    {
        var (a, b, c) = RootQuadratic(f, x);
        if (!b.IsZero || a is not ConstantExpression { Value: var s } || (s != 1 && s != -1) || c is not ConstantExpression { Value: var k } || k.IsZero)
        {
            throw new ArgumentException($"The quadratic under the square root in {f} is not of the form ±{x}² ± a².", nameof(f));
        }

        return (Expression.Sqrt(Expression.Constant(Rational.Abs(k))).Tidy(), s > 0 ? 1 : -1, k > 0 ? 1 : -1);
    }

    private static (Expression A, Expression B, Expression C)? Quadratic(Expression q, string x)
    {
        var first = q.Differentiate(x);
        var a = (first.Differentiate(x) / 2).Expand().Tidy();
        if (a.IsZero || a.DependsOn(x))
        {
            return null;
        }

        Expression zero = Expression.Constant(Rational.Zero);
        return (a, first.Substitute(x, zero).Tidy(), q.Substitute(x, zero).Tidy());
    }

    private sealed class Replacer(Func<Expression, Expression?> rule) : ExpressionRewriter
    {
        public Expression Apply(Expression e) => rule(e) ?? e.Accept(this);
        public override Expression VisitAdd(AddExpression e) => Apply(e.Left) + Apply(e.Right);
        public override Expression VisitSubtract(SubtractExpression e) => Apply(e.Left) - Apply(e.Right);
        public override Expression VisitMultiply(MultiplyExpression e) => Apply(e.Left) * Apply(e.Right);
        public override Expression VisitDivide(DivideExpression e) => Apply(e.Left) / Apply(e.Right);
        public override Expression VisitPower(PowerExpression e) => Expression.Pow(Apply(e.Base), Apply(e.Exponent));
        public override Expression VisitNegate(NegateExpression e) => -Apply(e.Operand);
        // a node with several arguments keeps its type and all of them
        public override Expression VisitFunction(FunctionExpression e) => e.GetType() == typeof(FunctionExpression)
            ? new FunctionExpression(e.FunctionName, Apply(e.Argument))
            : e.WithChildren([.. e.GetChildren().Select(Apply)]);
    }

    // the name-based rule writes a placeholder, which is then replaced by the caller's new variable
    private static (Expression Result, Expression Substitution) Into(Expression expr, VariableExpression variable, VariableExpression newVariable,
        Func<Expression, string, string, (Expression Result, Expression Substitution)> rule)
    {
        ArgumentNullException.ThrowIfNull(expr);
        ArgumentNullException.ThrowIfNull(variable);
        ArgumentNullException.ThrowIfNull(newVariable);
        if (variable.Symbol == newVariable.Symbol)
        {
            throw new ArgumentException("The new variable must differ from the variable it replaces.", nameof(newVariable));
        }

        const string Placeholder = "__new";
        var (result, substitution) = SymbolIsolation.Run([expr], variable, (e, name) => rule(e[0], name, Placeholder),
            static (r, restore, _) => (restore(r.Result), restore(r.Substitution)));
        var put = new Dictionary<Symbol, Expression> { [new VariableExpression(Placeholder).Symbol] = newVariable };
        return (result.ReplaceSymbols(put), substitution.ReplaceSymbols(put));
    }
}
