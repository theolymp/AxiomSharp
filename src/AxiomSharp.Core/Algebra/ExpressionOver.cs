using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// An expression over a coefficient domain $R$ (Axiom's <c>Expression(R)</c>): a typed view of an <see cref="Expression"/>
/// tree whose constants lie in $R$ (<see cref="ScalarExpression{R}"/> leaves; rational constants of ℚ stay
/// <see cref="ConstantExpression"/>). Operators build the tree and fold constants with the domain's arithmetic, so in
/// $\mathrm{GF}(7)$ <c>3 + 5</c> is <c>1</c> and <c>7 * x</c> is <c>0</c>.
/// </summary>
/// <typeparam name="R">The coefficient type.</typeparam>
/// <param name="Tree">The untyped expression tree.</param>
/// <param name="Domain">The coefficient domain.</param>
public readonly record struct Expression<R>(Expression Tree, ICoefficientRing<R> Domain) : IMathFormattable
{
    /// <summary>The constant $c$ of the domain.</summary>
    public static Expression<R> Constant(ICoefficientRing<R> domain, R c) => new(Leaf(domain, c), domain);

    /// <summary>The variable with the given name.</summary>
    public static Expression<R> Variable(ICoefficientRing<R> domain, string name) => new(Expression.Variable(name), domain);

    /// <summary>The constant value if the expression is a constant of the domain.</summary>
    public bool TryGetConstant(out R value) => TryConstant(Tree, Domain, out value);

    /// <summary>The integer $n$ in the domain ($n \cdot 1$).</summary>
    public static R Embed(ICoefficientRing<R> domain, BigInteger n)
    {
        R result = domain.Zero, power = domain.One;
        var k = BigInteger.Abs(n);
        while (!k.IsZero)
        {
            if (!k.IsEven)
            {
                result = domain.Add(result, power);
            }

            k >>= 1;
            if (!k.IsZero)
            {
                power = domain.Add(power, power);
            }
        }
        return n.Sign < 0 ? domain.Negate(result) : result;
    }

    /// <summary>Sum.</summary>
    public static Expression<R> operator +(Expression<R> a, Expression<R> b)
    {
        var d = Same(a, b);
        if (a.TryGetConstant(out var x))
        {
            if (b.TryGetConstant(out var y))
            {
                return Constant(d, d.Add(x, y));
            }

            if (d.IsZero(x))
            {
                return b;
            }
        }
        if (b.TryGetConstant(out var z) && d.IsZero(z))
        {
            return a;
        }

        return new(new AddExpression(a.Tree, b.Tree), d);
    }

    /// <summary>Difference.</summary>
    public static Expression<R> operator -(Expression<R> a, Expression<R> b)
    {
        var d = Same(a, b);
        if (a.TryGetConstant(out var x) && b.TryGetConstant(out var y))
        {
            return Constant(d, d.Subtract(x, y));
        }

        if (b.TryGetConstant(out var z) && d.IsZero(z))
        {
            return a;
        }

        return new(new SubtractExpression(a.Tree, b.Tree), d);
    }

    /// <summary>Negation.</summary>
    public static Expression<R> operator -(Expression<R> a) =>
        a.TryGetConstant(out var x) ? Constant(a.Domain, a.Domain.Negate(x)) : new(new NegateExpression(a.Tree), a.Domain);

    /// <summary>Product.</summary>
    public static Expression<R> operator *(Expression<R> a, Expression<R> b)
    {
        var d = Same(a, b);
        if (a.TryGetConstant(out var x))
        {
            if (b.TryGetConstant(out var y))
            {
                return Constant(d, d.Multiply(x, y));
            }

            if (d.IsZero(x))
            {
                return a;
            }

            if (d.AreEqual(x, d.One))
            {
                return b;
            }
        }
        if (b.TryGetConstant(out var z))
        {
            if (d.IsZero(z))
            {
                return b;
            }

            if (d.AreEqual(z, d.One))
            {
                return a;
            }
        }
        return new(new MultiplyExpression(a.Tree, b.Tree), d);
    }

    /// <summary>Quotient; a constant divisor is inverted in the domain, otherwise the division stays in the tree.</summary>
    /// <exception cref="DivideByZeroException">The divisor is the constant 0.</exception>
    public static Expression<R> operator /(Expression<R> a, Expression<R> b)
    {
        var d = Same(a, b);
        if (b.TryGetConstant(out var y))
        {
            if (d.IsZero(y))
            {
                throw new DivideByZeroException();
            }

            if (d.TryInverse(y, out var inverse))
            {
                return a * Constant(d, inverse);
            }
        }
        return new(new DivideExpression(a.Tree, b.Tree), d);
    }

    /// <summary>Sum with a constant.</summary>
    public static Expression<R> operator +(Expression<R> a, R c) => a + Constant(a.Domain, c);
    /// <summary>Sum with a constant.</summary>
    public static Expression<R> operator +(R c, Expression<R> a) => Constant(a.Domain, c) + a;
    /// <summary>Difference with a constant.</summary>
    public static Expression<R> operator -(Expression<R> a, R c) => a - Constant(a.Domain, c);
    /// <summary>Difference with a constant.</summary>
    public static Expression<R> operator -(R c, Expression<R> a) => Constant(a.Domain, c) - a;
    /// <summary>Scalar multiple.</summary>
    public static Expression<R> operator *(Expression<R> a, R c) => a * Constant(a.Domain, c);
    /// <summary>Scalar multiple.</summary>
    public static Expression<R> operator *(R c, Expression<R> a) => Constant(a.Domain, c) * a;
    /// <summary>Quotient by a constant.</summary>
    public static Expression<R> operator /(Expression<R> a, R c) => a / Constant(a.Domain, c);

    /// <summary>Sum with an integer $n \cdot 1$.</summary>
    public static Expression<R> operator +(Expression<R> a, int n) => a + Embed(a.Domain, n);
    /// <summary>Sum with an integer $n \cdot 1$.</summary>
    public static Expression<R> operator +(int n, Expression<R> a) => Embed(a.Domain, n) + a;
    /// <summary>Difference with an integer.</summary>
    public static Expression<R> operator -(Expression<R> a, int n) => a - Embed(a.Domain, n);
    /// <summary>Difference with an integer.</summary>
    public static Expression<R> operator -(int n, Expression<R> a) => Embed(a.Domain, n) - a;
    /// <summary>Integer multiple.</summary>
    public static Expression<R> operator *(Expression<R> a, int n) => a * Embed(a.Domain, n);
    /// <summary>Integer multiple.</summary>
    public static Expression<R> operator *(int n, Expression<R> a) => Embed(a.Domain, n) * a;

    /// <summary>$a^k$ for $k \ge 0$ (constants are powered in the domain).</summary>
    public Expression<R> Pow(int k)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(k);
        if (k == 0)
        {
            return Constant(Domain, Domain.One);
        }

        if (k == 1)
        {
            return this;
        }

        if (TryGetConstant(out var x))
        {
            R result = Domain.One;
            for (int i = 0; i < k; i++)
            {
                result = Domain.Multiply(result, x);
            }

            return Constant(Domain, result);
        }
        return new(new PowerExpression(Tree, Expression.Constant(k)), Domain);
    }

    /// <summary>
    /// Folds every constant subexpression with the domain's arithmetic (rebuilding the tree through the operators), e.g.
    /// <c>(x + 3) * (2 + 5)</c> is <c>0</c> in $\mathrm{GF}(7)$. Functions keep their (folded) arguments. Like terms are collected by
    /// <see cref="Expression.Simplify"/> on the <see cref="Tree"/>, not here.
    /// </summary>
    public Expression<R> Simplify() => Rebuild(Tree, Domain, static _ => null);

    /// <summary>Replaces a variable by an expression over the same domain and folds the result.</summary>
    public Expression<R> Substitute(string variable, Expression<R> value)
    {
        var d = Same(this, value);
        return Rebuild(Tree, d, name => name == variable ? value : null);
    }

    /// <summary>The value in $R$ at a point given by (name, value) pairs, e.g. <c>e.Evaluate(("x", 3))</c>.</summary>
    /// <exception cref="ArgumentException">A variable has no value, or a function cannot be evaluated in $R$.</exception>
    public R Evaluate(params ReadOnlySpan<(string Name, R Value)> point)
    {
        var values = new Dictionary<string, Expression<R>>(StringComparer.Ordinal);
        foreach (var (name, value) in point)
        {
            values[name] = Constant(Domain, value);
        }

        var result = Rebuild(Tree, Domain, name => values.TryGetValue(name, out var v) ? v : null);
        return result.TryGetConstant(out var r) ? r
            : throw new ArgumentException($"{result} does not reduce to a constant of {Domain} (missing values or functions).", nameof(point));
    }

    private static Expression<R> Rebuild(Expression t, ICoefficientRing<R> d, Func<string, Expression<R>?> substitute)
    {
        Expression<R> Go(Expression e) => Rebuild(e, d, substitute);
        switch (t)
        {
            case VariableExpression v: return substitute(v.Name) ?? new(v, d);
            case AddExpression a: return Go(a.Left) + Go(a.Right);
            case SubtractExpression s: return Go(s.Left) - Go(s.Right);
            case MultiplyExpression m: return Go(m.Left) * Go(m.Right);
            case DivideExpression q: return Go(q.Left) / Go(q.Right);
            case NegateExpression n: return -Go(n.Operand);
            case PowerExpression p when p.Exponent is ConstantExpression { Value: { IsInteger: true } k } && k >= 0 && k <= int.MaxValue:
                return Go(p.Base).Pow((int)k.Numerator);
        }
        if (TryConstant(t, d, out var c))
        {
            return Constant(d, c);
        }

        if (t is FunctionExpression f && f.GetType() == typeof(FunctionExpression))
        {
            var argument = Go(f.Argument);
            if (d is IFunctionDomain<R> functions && argument.TryGetConstant(out var a) && functions.TryApply(f.FunctionName, a, out var value))
            {
                return Constant(d, value);
            }

            return new(new FunctionExpression(f.FunctionName, argument.Tree), d);
        }
        var children = t.GetChildren();
        return children.Count == 0 ? new(t, d) : new(t.WithChildren([.. children.Select(x => Go(x).Tree)]), d);
    }

    /// <summary>The expression as a polynomial of <paramref name="ring"/> (same domain; sums, products, negation, division by
    /// invertible constants and non-negative integer powers in the ring's variables).</summary>
    /// <exception cref="ArgumentException">The expression is not a polynomial in these variables.</exception>
    public MultivariatePolynomial<R> ToPolynomial(MultivariatePolynomialRing<R> ring)
    {
        if (!Polynomial<R>.SameDomain(ring.Domain, Domain))
        {
            throw new ArgumentException("The ring has another coefficient domain.", nameof(ring));
        }

        return ToPolynomial(Tree, ring) ?? throw new ArgumentException($"{this} is not a polynomial in {string.Join(", ", ring.Variables)}.", nameof(ring));
    }

    /// <summary>The expression as a univariate polynomial in <paramref name="variable"/>.</summary>
    /// <exception cref="ArgumentException">The expression is not a polynomial in this variable.</exception>
    public Polynomial<R> ToPolynomial(string variable) => ToPolynomial(new MultivariatePolynomialRing<R>(Domain, variable)).ToUnivariate(0);

    private static MultivariatePolynomial<R>? ToPolynomial(Expression t, MultivariatePolynomialRing<R> ring)
    {
        var d = ring.Domain;
        switch (t)
        {
            case VariableExpression v when ring.Variables.Contains(v.Name): return ring.Variable(v.Name);
            case AddExpression a when ToPolynomial(a.Left, ring) is { } l && ToPolynomial(a.Right, ring) is { } r: return l + r;
            case SubtractExpression s when ToPolynomial(s.Left, ring) is { } l && ToPolynomial(s.Right, ring) is { } r: return l - r;
            case MultiplyExpression m when ToPolynomial(m.Left, ring) is { } l && ToPolynomial(m.Right, ring) is { } r: return l * r;
            case NegateExpression n when ToPolynomial(n.Operand, ring) is { } o: return -o;
            case DivideExpression q when TryConstant(q.Right, d, out var c) && d.TryInverse(c, out var inverse)
                                         && ToPolynomial(q.Left, ring) is { } l:
                return l * inverse;
            case PowerExpression p when p.Exponent is ConstantExpression { Value: { IsInteger: true } k } && k >= 0 && k <= 10_000
                                        && ToPolynomial(p.Base, ring) is { } b:
                return b.Power((int)k.Numerator);
        }
        return TryConstant(t, d, out var value) ? ring.Constant(value) : null;
    }

    /// <summary>
    /// The derivative $\partial/\partial x$ by the sum, product, quotient and power rules (constants of $R$ have derivative 0,
    /// the integer factor $k$ of $x^k \mapsto k x^{k-1}$ is $k \cdot 1$ in $R$, so $(x^7)' = 0$ in $\mathrm{GF}(7)$), folded.
    /// </summary>
    /// <exception cref="NotSupportedException">A function occurs (no derivative rules over $R$ yet).</exception>
    public Expression<R> Differentiate(string variable) => Derive(Tree, Domain, variable);

    private static Expression<R> Derive(Expression t, ICoefficientRing<R> d, string x)
    {
        Expression<R> D(Expression e) => Derive(e, d, x);
        Expression<R> V(Expression e) => new(e, d);
        switch (t)
        {
            case VariableExpression v: return Constant(d, v.Name == x ? d.One : d.Zero);
            case AddExpression a: return D(a.Left) + D(a.Right);
            case SubtractExpression s: return D(s.Left) - D(s.Right);
            case NegateExpression n: return -D(n.Operand);
            case MultiplyExpression m: return D(m.Left) * V(m.Right) + V(m.Left) * D(m.Right);
            case DivideExpression q: return (D(q.Left) * V(q.Right) - V(q.Left) * D(q.Right)) / V(q.Right).Pow(2);
            case PowerExpression p when p.Exponent is ConstantExpression { Value: { IsInteger: true } k } && k >= 1 && k <= int.MaxValue:
                int n2 = (int)k.Numerator;
                return V(p.Base).Pow(n2 - 1) * n2 * D(p.Base);
        }
        if (t.GetVariables().Count == 0 || TryConstant(t, d, out _))
        {
            return Constant(d, d.Zero);
        }

        if (t is FunctionExpression f && f.GetType() == typeof(FunctionExpression))
        {
            var u = V(f.Argument);
            Expression<R>? outer = f.FunctionName switch
            {
                "sin" => V(Expression.Cos(f.Argument)),
                "cos" => -V(Expression.Sin(f.Argument)),
                "exp" => V(t),
                "log" or "ln" => Constant(d, d.One) / u,
                _ => null,
            };
            if (outer is { } o)
            {
                return o * D(f.Argument);
            }
        }
        throw new NotSupportedException($"No derivative rule over {d} for {t}.");
    }

    /// <summary>The variables that occur.</summary>
    public IReadOnlyCollection<string> Variables => Tree.GetVariables();

    /// <summary>Plain text, e.g. <c>(x + 5)</c>.</summary>
    public override string ToString() => Tree.ToString();

    /// <summary>LaTeX form.</summary>
    public string ToLatex() => Tree.ToLatex();

    /// <summary>An expression over ℚ viewed as <c>Expression&lt;Rational&gt;</c>.</summary>
    public static Expression<R> Over(ICoefficientRing<R> domain, Expression tree)
        => Approximation.In(tree)
            ? throw new ArgumentException("The expression has approximate numbers (≈); an exact coefficient ring cannot take them.", nameof(tree))
            : new(tree, domain);

    private static Expression Leaf(ICoefficientRing<R> domain, R c) =>
        c is Rational r ? Expression.Constant(r) : new ScalarExpression<R>(c, domain);

    private static bool TryConstant(Expression tree, ICoefficientRing<R> domain, out R value)
    {
        switch (tree)
        {
            case ScalarExpression<R> s when Polynomial<R>.SameDomain(s.Domain, domain):
                value = s.Value;
                return true;
            case ConstantExpression { Value: var q } when q is R r:
                value = r;
                return true;
            case ConstantExpression { Value: { IsInteger: true } n }:
                value = Embed(domain, n.Numerator);
                return true;
        }
        value = default!;
        return false;
    }

    private static ICoefficientRing<R> Same(Expression<R> a, Expression<R> b) =>
        Polynomial<R>.SameDomain(a.Domain, b.Domain) ? a.Domain
            : throw new ArgumentException($"The expressions are over different domains ({a.Domain} and {b.Domain}).");
}

/// <summary>
/// A coefficient domain that can evaluate named functions (<c>sin</c>, <c>exp</c>, …) at its elements; implement it next to
/// <see cref="ICoefficientRing{T}"/> so that <see cref="Expression{R}.Simplify"/> and <see cref="Expression{R}.Evaluate"/>
/// fold function calls with constant arguments.
/// </summary>
/// <typeparam name="R">The coefficient type.</typeparam>
public interface IFunctionDomain<R>
{
    /// <summary>The value of the function <paramref name="name"/> at <paramref name="argument"/>, if the domain knows it.</summary>
    bool TryApply(string name, R argument, out R value);
}

/// <summary>Entry points for <see cref="Expression{R}"/>: <c>f7.Variable("x")</c>, <c>f7.Constant(3)</c>.</summary>
public static class ExpressionOverExtensions
{
    extension<R>(ICoefficientRing<R> domain)
    {
        /// <summary>The variable with the given name as an expression over this domain.</summary>
        public Expression<R> Variable(string name) => Expression<R>.Variable(domain, name);

        /// <summary>The constant $c$ as an expression over this domain.</summary>
        public Expression<R> Constant(R c) => Expression<R>.Constant(domain, c);
    }

    extension<R>(Polynomial<R> p)
    {
        /// <summary>The polynomial as an expression over its domain, $\sum c_k x^k$ (highest power first).</summary>
        public Expression<R> ToExpressionOver(string variable = "x")
        {
            var d = p.Domain;
            var x = Expression<R>.Variable(d, variable);
            var result = Expression<R>.Constant(d, d.Zero);
            for (int k = p.Coefficients.Length - 1; k >= 0; k--)
            {
                if (!d.IsZero(p.Coefficients[k]))
                {
                    result += Expression<R>.Constant(d, p.Coefficients[k]) * x.Pow(k);
                }
            }

            return result;
        }
    }

    extension<R>(MultivariatePolynomial<R> f)
    {
        /// <summary>The polynomial as an expression over its domain, leading term first.</summary>
        public Expression<R> ToExpressionOver()
        {
            var d = f.Ring.Domain;
            var result = Expression<R>.Constant(d, d.Zero);
            foreach (var (m, c) in f.Terms)
            {
                var term = Expression<R>.Constant(d, c);
                for (int i = 0; i < m.Count; i++)
                {
                    if (m[i] > 0)
                    {
                        term *= Expression<R>.Variable(d, f.Ring.Variables[i]).Pow(m[i]);
                    }
                }

                result += term;
            }
            return result;
        }
    }
}
