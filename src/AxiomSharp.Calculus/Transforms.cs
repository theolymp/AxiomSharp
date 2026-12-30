
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Integral transforms: the Laplace transform (<see cref="Laplace"/>), the Fourier transform (<see cref="Fourier"/>) and the
/// Z-transform of sequences (<see cref="ZTransform"/>). Forward transforms are rule based (table entries plus linearity,
/// shifting, scaling and multiplication theorems); inverse transforms of rational functions use exact partial fractions.
/// </summary>
/// <remarks>
/// Generalized functions are written as functions of an expression: <c>heaviside(u)</c> ($1$ for $u \ge 0$, else $0$),
/// <c>delta(u)</c> (Dirac impulse; evaluates to $0$ for $u \ne 0$, for sequences the Kronecker delta) and <c>rect(u)</c>
/// ($1$ for $|u| \lt \frac12$, $\frac12$ for $|u| = \frac12$, else $0$).
/// </remarks>
public static partial class Transforms
{
    /// <summary>Unit step $u(x) = H(x)$: $1$ for $x \ge 0$, $0$ for $x \lt 0$.</summary>
    public static Expression Heaviside(Expression argument) => new FunctionExpression(KnownFunctions.Heaviside, argument);

    /// <summary>Dirac impulse $\delta(x)$ (for sequences: Kronecker delta $\delta[n]$).</summary>
    public static Expression Delta(Expression argument) => new FunctionExpression(KnownFunctions.Delta, argument);

    /// <summary>
    /// The $k$-th derivative $\delta^{(k)}(x)$ of the Dirac impulse, written <c>delta</c> followed by $k$ primes (the name the symbolic
    /// derivative of <c>delta</c> produces); $\int \delta^{(k)}(x - a)\,g(x)\,dx = (-1)^k g^{(k)}(a)$.
    /// </summary>
    public static Expression DeltaDerivative(Expression argument, int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        return new FunctionExpression(KnownFunctions.Delta + new string('\'', order), argument);
    }

    /// <summary>The order $k$ of <c>delta</c> followed by $k$ primes, or <c>null</c> for other names.</summary>
    internal static int? DeltaDerivativeOrder(string name)
        => name.StartsWith("delta", StringComparison.Ordinal) && name.AsSpan(5).TrimStart('\'').IsEmpty ? name.Length - 5 : null;

    /// <summary>Rectangular pulse $\operatorname{rect}(x)$: $1$ for $|x| \lt \frac12$, $0$ for $|x| \gt \frac12$.</summary>
    public static Expression Rect(Expression argument) => new FunctionExpression(KnownFunctions.Rect, argument);

    private static Expression C(Rational v) => Expression.Constant(v);
    private static readonly Expression Zero = Expression.Constant(Rational.Zero);
    private static readonly Expression One = Expression.Constant(Rational.One);

    internal static void RegisterFunctions()
    {
        FunctionRegistry.Register("heaviside", (x, _) => x.IsNegative ? Rational.Zero : Rational.One);
        FunctionRegistry.Register("step", (x, _) => x.IsNegative ? Rational.Zero : Rational.One);
        FunctionRegistry.Register("delta", (x, _) => x.IsZero
            ? throw new ArithmeticException("The Dirac impulse has no value at 0.") : Rational.Zero);
        for (int k = 1; k <= 8; k++)
        {
            FunctionRegistry.Register("delta" + new string('\'', k), (x, _) => x.IsZero
                ? throw new ArithmeticException("A derivative of the Dirac impulse has no value at 0.") : Rational.Zero);
        }

        FunctionRegistry.Register("rect", (x, _) =>
        {
            var a = Rational.Abs(x);
            var half = new Rational(1, 2);
            return a < half ? Rational.One : a == half ? half : Rational.Zero;
        });

        RegisterNumeric<double>();
        RegisterNumeric<float>();
        RegisterNumeric<Half>();
    }

    // floating-point versions for Compile<T>; NaN stays NaN, the impulses have no version
    private static void RegisterNumeric<T>()
        where T : IFloatingPointIeee754<T>
    {
        var half = T.One / (T.One + T.One);
        var step = new NumericKernel<T>(x => T.IsNaN(x) ? x : x < T.Zero ? T.Zero : T.One, null);
        FunctionRegistry.SetNumeric("heaviside", step);
        FunctionRegistry.SetNumeric("step", step);
        FunctionRegistry.SetNumeric("rect", new NumericKernel<T>(
            x => T.IsNaN(x) ? x : T.Abs(x) < half ? T.One : T.Abs(x) == half ? half : T.Zero, null));
    }

    #region Shared helpers

    private static bool IsFunction(Expression e, out string name, out Expression argument)
    {
        if (e is FunctionExpression f && f.GetType() == typeof(FunctionExpression))
        {
            name = f.FunctionName.ToLowerInvariant();
            argument = f.Argument;
            return true;
        }
        name = "";
        argument = Zero;
        return false;
    }

    /// <summary>Writes $u = a\,t + b$ with $a, b$ free of $t$ (symbolic coefficients allowed).</summary>
    internal static bool TryLinear(Expression u, string t, out Expression a, out Expression b)
    {
        a = Zero;
        b = Zero;
        if (Polynomial.TryFrom(u, t, out var p))
        {
            if (p.Degree > 1)
            {
                return false;
            }

            a = C(p[1]);
            b = C(p[0]);
            return true;
        }
        Expression da;
        try { da = Antiderivatives.Quiet(() => u.Differentiate(t)).Tidy(); }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or InvalidOperationException) { return false; }
        if (da.DependsOn(t))
        {
            return false;
        }

        a = da;
        b = u.Substitute(t, Zero).Tidy();
        return true;
    }

    /// <summary>Rational value of a constant expression, if it is one.</summary>
    private static bool IsRational(Expression e, out Rational v)
    {
        if (e.Tidy() is ConstantExpression c) { v = c.Value; return true; }
        v = Rational.Zero;
        return false;
    }

    /// <summary>The factors of a product (quotients by expressions free of <paramref name="t"/> become constant factors).</summary>
    private static List<Expression> Factors(Expression e, string t)
    {
        var list = new List<Expression>();
        void Walk(Expression x)
        {
            switch (x)
            {
                case MultiplyExpression m: Walk(m.Left); Walk(m.Right); break;
                case DivideExpression d when !d.Right.DependsOn(t): Walk(d.Left); list.Add(One / d.Right); break;
                case NegateExpression n: list.Add(C(Rational.NegativeOne)); Walk(n.Operand); break;
                default: list.Add(x); break;
            }
        }
        Walk(e);
        return list;
    }

    private static Expression Product(IEnumerable<Expression> factors)
    {
        Expression? r = null;
        foreach (var f in factors)
        {
            r = r is null ? f : r * f;
        }

        return r ?? One;
    }

    private static Rational Factorial(int n)
    {
        Rational r = Rational.One;
        for (int i = 2; i <= n; i++)
        {
            r *= i;
        }

        return r;
    }

    /// <summary>$\Gamma(\nu)$ for integers and half-integers exactly ($\Gamma(k+\frac12) = \frac{(2k)!}{4^k k!}\sqrt\pi$), otherwise symbolic.</summary>
    private static Expression Gamma(Rational nu)
    {
        if (nu.IsInteger && nu.IsPositive)
        {
            return C(Factorial((int)nu.Numerator - 1));
        }

        if ((nu - new Rational(1, 2)).IsInteger && nu.IsPositive)
        {
            int k = (int)(nu - new Rational(1, 2)).Numerator;
            return C(Factorial(2 * k) / (Rational.Pow(4, k) * Factorial(k))) * Expression.Sqrt(Expression.Pi);
        }
        return new FunctionExpression(KnownFunctions.Gamma, C(nu));
    }

    /// <summary>Product-to-sum and power-reduction identities for two trigonometric factors, or <c>null</c>.</summary>
    private static Expression? ProductToSum(string f, Expression a, string g, Expression b)
    {
        var half = C(new Rational(1, 2));
        return (f, g) switch
        {
            ("sin", "sin") => half * (Expression.Cos(a - b) - Expression.Cos(a + b)),
            ("cos", "cos") => half * (Expression.Cos(a - b) + Expression.Cos(a + b)),
            ("sin", "cos") => half * (Expression.Sin(a + b) + Expression.Sin(a - b)),
            ("cos", "sin") => half * (Expression.Sin(a + b) + Expression.Sin(b - a)),
            _ => null
        };
    }

    /// <summary>$\sinh u = (e^{u} - e^{-u})/2$, $\cosh u = (e^{u} + e^{-u})/2$.</summary>
    private static Expression? HyperbolicAsExp(string name, Expression u) => name switch
    {
        "sinh" => C(new Rational(1, 2)) * (Expression.Exp(u) - Expression.Exp(-u)),
        "cosh" => C(new Rational(1, 2)) * (Expression.Exp(u) + Expression.Exp(-u)),
        _ => null
    };

    /// <summary>A sum of terms $c\,e^{\kappa x}R(x)$ grouped by the exponent coefficient $\kappa$ (shift), or <c>null</c>.</summary>
    internal static List<(Expression Kappa, Expression Part)> SplitByExponential(Expression e, string x)
    {
        static List<(Expression, Expression)> Merge(IEnumerable<(Expression K, Expression P)> items)
        {
            var list = new List<(Expression K, Expression P)>();
            foreach (var (k, p) in items)
            {
                var kt = k.Tidy();
                int idx = list.FindIndex(i => i.K.Equals(kt));
                if (idx < 0)
                {
                    list.Add((kt, p));
                }
                else
                {
                    list[idx] = (kt, list[idx].P + p);
                }
            }
            return list;
        }

        if (!e.DependsOn(x))
        {
            return [(Zero, e)];
        }

        switch (e)
        {
            case AddExpression a: return Merge(SplitByExponential(a.Left, x).Concat(SplitByExponential(a.Right, x)));
            case SubtractExpression s:
                return Merge(SplitByExponential(s.Left, x).Concat(SplitByExponential(s.Right, x).Select(p => (p.Kappa, (Expression)(-p.Part)))));
            case NegateExpression n: return SplitByExponential(n.Operand, x).Select(p => (p.Kappa, (Expression)(-p.Part))).ToList();
            case MultiplyExpression m:
                {
                    var l = SplitByExponential(m.Left, x);
                    var r = SplitByExponential(m.Right, x);
                    return Merge(from a in l from b in r select ((Expression)(a.Kappa + b.Kappa), a.Part * b.Part));
                }
            case DivideExpression d:
                {
                    var r = SplitByExponential(d.Right, x);
                    if (r.Count != 1)
                    {
                        return [(Zero, e)];
                    }

                    var (kr, pr) = r[0];
                    return Merge(SplitByExponential(d.Left, x).Select(p => ((Expression)(p.Kappa - kr), p.Part / pr)));
                }
            case PowerExpression { Right: ConstantExpression { Value: var n } } p when n.IsInteger:
                {
                    var b = SplitByExponential(p.Left, x);
                    if (b.Count != 1)
                    {
                        return [(Zero, e)];
                    }

                    return [((C(n) * b[0].Kappa).Tidy(), Expression.Pow(b[0].Part, C(n)))];
                }
        }
        if (IsFunction(e, out var name, out var arg) && name == "exp" && TryLinear(arg, x, out var ka, out var kb))
        {
            return [(ka, Expression.Exp(kb).Tidy())];
        }

        return [(Zero, e)];
    }

    /// <summary>
    /// Rewrites a sum of terms $e^{\kappa x}R(x)$ with rational functions $R$ as $\sum e^{\kappa x}\,P/Q$ with factored $Q$
    /// when that is shorter than the given expression.
    /// </summary>
    internal static Expression Normalize(Expression e, string x)
    {
        using var quiet = Steps.Suppress();      // the steps of the gcd say nothing about the transform
        var groups = SplitByExponential(e, x);
        Expression? acc = null;
        var X = Expression.Variable(x);
        foreach (var (kappa, part) in groups)
        {
            if (!RationalFunctions.TryParse(part, x, out var num, out var den))
            {
                return e;
            }

            if (num.IsZero)
            {
                continue;
            }

            var r = RationalFunctions.ToExpression(num, den, X);
            var term = kappa.IsZero ? r : Expression.Exp((kappa * X).Tidy()) * r;
            acc = acc is null ? term : acc + term;
        }
        acc ??= Zero;
        return ExpressionTidy.Size(acc) < ExpressionTidy.Size(e) ? acc : e;
    }

    #endregion

    #region Exact inversion of rational functions

    /// <summary>Exact poles of $P/Q$ with their principal parts (all roots of $Q$, conjugate pairs included).</summary>
    internal sealed record PoleData(AlgebraicNumber Pole, int Order, AlgebraicNumber[] Taylor);

    /// <summary>
    /// The poles of the reduced proper rational function $R/Q$ with the Taylor coefficients of $(x - x_0)^m R/Q$, or <c>null</c>
    /// if $Q$ has an irreducible factor whose roots are not supported. Reports the partial fraction decomposition.
    /// </summary>
    internal static List<PoleData>? Poles(Polynomial<Rational> r, Polynomial<Rational> q, string x, string? latexLeft = null)
    {
        var roots = AlgebraicRoots.Of(q);
        if (roots is null)
        {
            Steps.Add("The denominator has an irreducible factor whose roots are not supported (only rational roots, quadratic factors and quartic factors with roots in Q(√d, i))");
            return null;
        }
        var poles = roots.Select(z => new PoleData(z.Value, z.Multiplicity, AlgebraicRoots.PrincipalPart(r, q, z.Value, z.Multiplicity))).ToList();
        if (Steps.IsRecording)
        {
            var X = Expression.Variable(x);
            Steps.AddFormula("Roots of the denominator (poles)",
                string.Join(",\\quad ", poles.Select(p => $"{x} = {p.Pole.ToLatex()}" + (p.Order > 1 ? $"\\ (\\text{{order }} {p.Order})" : ""))), "poles");
            var parts = new List<string>();
            foreach (var p in poles)
            {
                for (int j = p.Order; j >= 1; j--)
                {
                    var A = p.Taylor[p.Order - j];
                    if (A.IsZero)
                    {
                        continue;
                    }

                    string lin;
                    if (p.Pole.IsZero)
                    {
                        lin = x;
                    }
                    else if (p.Pole.IsRational)
                    {
                        lin = (X - C(p.Pole.A)).Tidy().ToLatex();
                    }
                    else
                    {
                        var pl = p.Pole.ToLatex();
                        lin = p.Pole.RealSign != 0 ? $"{x} - \\left({pl}\\right)" : pl.StartsWith('-') ? $"{x} + {pl[1..]}" : $"{x} - {pl}";
                    }
                    var den = j == 1 ? lin : $"\\left({lin}\\right)^{{{j}}}";
                    if (A.IsRational)
                    {
                        var abs = Rational.Abs(A.A);
                        var num = abs.Numerator.ToString();
                        var dd = abs.Denominator.IsOne ? den : $"{abs.Denominator}\\left({lin}\\right)" + (j == 1 ? "" : $"^{{{j}}}");
                        parts.Add((A.A.IsNegative ? "-" : "+") + $"\\frac{{{num}}}{{{dd}}}");
                    }
                    else
                    {
                        parts.Add($"+\\frac{{{A.ToLatex()}}}{{{den}}}");
                    }
                }
            }

            var joined = string.Concat(parts.Select((t, i) => i == 0 ? (t[0] == '+' ? t[1..] : t) : " " + t[0] + " " + t[1..]));
            var left = latexLeft ?? $"\\frac{{{r.ToExpression(X).ToLatex()}}}{{{q.ToExpression(X).ToLatex()}}}";
            Steps.AddFormula("Partial fraction decomposition (coefficients from the Taylor expansion at each pole)",
                $"{left} = {joined}", "partial fractions");
        }
        return poles;
    }

    /// <summary>
    /// $\sum_i c_i\,b_i$ for real surd coefficients $c_i = x_i + y_i\sqrt{d_i}$ and basis expressions $b_i$ (<c>null</c> = 1), written
    /// with subtraction for negative coefficients and $\frac{b}{m}$ for coefficients $\frac1m$.
    /// </summary>
    internal static Expression Combination(IEnumerable<(Rational X, Rational Y, Rational D, Expression? Basis)> terms)
    {
        Expression? acc = null;
        foreach (var (x, y, d, basis) in terms)
        {
            if (x.IsZero && y.IsZero)
            {
                continue;
            }

            var (negative, magnitude) = Term(x, y, d, basis);
            acc = acc is null ? (negative ? -magnitude : magnitude) : negative ? acc - magnitude : acc + magnitude;
        }
        return acc ?? Zero;
    }

    /// <summary>The expression $(x + y\sqrt d)\,b$ (see <see cref="Combination"/>).</summary>
    internal static Expression SurdTimes(Rational x, Rational y, Rational d, Expression? basis)
    {
        if (x.IsZero && y.IsZero)
        {
            return Zero;
        }

        var (negative, magnitude) = Term(x, y, d, basis);
        return negative ? -magnitude : magnitude;
    }

    private static (bool Negative, Expression Magnitude) Term(Rational x, Rational y, Rational d, Expression? basis)
    {
        static Expression Scale(Rational c, Expression? b)
        {
            if (b is null)
            {
                return C(c);
            }

            if (c.IsOne)
            {
                return b;
            }

            if (c.Numerator.IsOne)
            {
                return b / C(new Rational(c.Denominator));
            }

            if (!c.Denominator.IsOne)
            {
                return C(new Rational(c.Numerator)) * b / C(new Rational(c.Denominator));
            }

            return C(c) * b;
        }
        if (y.IsZero)
        {
            return (x.IsNegative, Scale(Rational.Abs(x), basis));
        }

        var root = Expression.Sqrt(C(d));
        if (x.IsZero)
        {
            return (y.IsNegative, Scale(Rational.Abs(y), basis is null ? root : root * basis));
        }

        var coefficient = AlgebraicNumber.SurdExpression(x, y, d);
        return (false, basis is null ? coefficient : coefficient * basis);
    }

    /// <summary>Product of the non-trivial factors.</summary>
    internal static Expression? Basis(params Expression?[] factors)
    {
        Expression? r = null;
        foreach (var f in factors)
        {
            if (f is not null && !f.IsOne)
            {
                r = r is null ? f : r * f;
            }
        }

        return r;
    }

    #endregion
}

/// <summary>A complex-valued expression $\operatorname{Re} + i\,\operatorname{Im}$ (results of the Fourier transform, complex coefficients).</summary>
/// <param name="Real">Real part.</param>
/// <param name="Imaginary">Imaginary part.</param>
public sealed record ComplexExpression(Expression Real, Expression Imaginary) : IMathFormattable
{
    /// <summary>A real expression.</summary>
    public static ComplexExpression FromReal(Expression real) => new(real, Expression.Constant(Rational.Zero));

    /// <summary>Sum.</summary>
    public static ComplexExpression operator +(ComplexExpression a, ComplexExpression b) => new(a.Real + b.Real, a.Imaginary + b.Imaginary);

    /// <summary>Difference.</summary>
    public static ComplexExpression operator -(ComplexExpression a, ComplexExpression b) => new(a.Real - b.Real, a.Imaginary - b.Imaginary);

    /// <summary>Product $(a + ib)(c + id) = (ac - bd) + i(ad + bc)$.</summary>
    public static ComplexExpression operator *(ComplexExpression a, ComplexExpression b)
        => new(a.Real * b.Real - a.Imaginary * b.Imaginary, a.Real * b.Imaginary + a.Imaginary * b.Real);

    /// <summary>Real multiple.</summary>
    public static ComplexExpression operator *(Expression k, ComplexExpression a) => new(k * a.Real, k * a.Imaginary);

    /// <summary>Multiplication by $i$: $i(a + ib) = -b + ia$.</summary>
    public ComplexExpression TimesI() => new(-Imaginary, Real);

    /// <summary>Substitutes a variable in both parts.</summary>
    public ComplexExpression Substitute(string name, Expression replacement)
        => new(Real.Substitute(name, replacement), Imaginary.Substitute(name, replacement));

    /// <summary>Both parts tidied.</summary>
    public ComplexExpression Tidy() => new(Real.Tidy(), Imaginary.Tidy());

    /// <summary>True when the imaginary part is the constant 0.</summary>
    public bool IsReal => Imaginary.Tidy().IsZero;

    /// <summary>Evaluates both parts.</summary>
    public ComplexOf<Rational> Evaluate(EvaluationContext context) => new(Real.Evaluate(context), Imaginary.Evaluate(context));

    /// <summary>Evaluates both parts with named values.</summary>
    public ComplexOf<Rational> Evaluate(params ReadOnlySpan<Binding> bindings) => Evaluate(EvaluationContext.Of(bindings));

    /// <summary>LaTeX $\operatorname{Re} + i\,\operatorname{Im}$.</summary>
    public string ToLatex()
    {
        var re = Real.Tidy();
        var im = Imaginary.Tidy();
        if (im.IsZero)
        {
            return re.ToLatex();
        }

        var imPart = im.IsOne ? "i" : $"i\\left({im.ToLatex()}\\right)";
        return re.IsZero ? imPart : $"{re.ToLatex()} + {imPart}";
    }

    /// <summary>Plain text $\operatorname{Re} + i\,\operatorname{Im}$ in the notation of <see cref="Expression.ToString()"/>
    /// (use <see cref="ToLatex"/> for LaTeX).</summary>
    public override string ToString()
    {
        var re = Real.Tidy();
        var im = Imaginary.Tidy();
        if (im.IsZero)
        {
            return re.ToString();
        }

        var imPart = im.IsOne ? "i" : $"i*({im})";
        return re.IsZero ? imPart : $"{re} + {imPart}";
    }
}
