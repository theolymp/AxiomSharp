using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>A complex-valued function $f = u + iv$ of one real variable, given by its real and imaginary part as expressions.</summary>
/// <param name="Real">$u = \operatorname{Re} f$.</param>
/// <param name="Imaginary">$v = \operatorname{Im} f$.</param>
public sealed record ComplexFunction(Expression Real, Expression Imaginary)
{
    /// <summary>A real function ($v = 0$).</summary>
    public static ComplexFunction FromReal(Expression real) => new(real, Expression.Constant(Rational.Zero));

    /// <summary>$e^{ikx} = \cos kx + i\sin kx$.</summary>
    public static ComplexFunction Exponential(int k, Expression variable)
    {
        var arg = Expression.Constant(new Rational(k)) * variable;
        return new(Expression.Cos(arg).Simplify(), Expression.Sin(arg).Simplify());
    }

    /// <summary>$\bar f = u - iv$.</summary>
    public ComplexFunction Conjugate() => new(Real, (-Imaginary).Simplify());

    /// <summary>Sum.</summary>
    public static ComplexFunction operator +(ComplexFunction f, ComplexFunction g) => new((f.Real + g.Real).Simplify(), (f.Imaginary + g.Imaginary).Simplify());

    /// <summary>Difference.</summary>
    public static ComplexFunction operator -(ComplexFunction f, ComplexFunction g) => new((f.Real - g.Real).Simplify(), (f.Imaginary - g.Imaginary).Simplify());

    /// <summary>Scalar multiple $(a + ib)(u + iv) = (au - bv) + i(av + bu)$.</summary>
    public static ComplexFunction operator *(ComplexOf<Rational> c, ComplexFunction f)
    {
        Expression a = Expression.Constant(c.Re), b = Expression.Constant(c.Im);
        return new((a * f.Real - b * f.Imaginary).Simplify(), (a * f.Imaginary + b * f.Real).Simplify());
    }

    /// <summary>The value $f(x)$ at a point.</summary>
    public ComplexOf<Rational> Evaluate(params ReadOnlySpan<Binding> bindings) => new(Real.Evaluate(bindings), Imaginary.Evaluate(bindings));
}

/// <summary>
/// The complex function space $L^2_w(a, b)$ of complex-valued expressions with the Hermitian inner product
/// $\langle f, g\rangle = \int_a^b f(x)\,\overline{g(x)}\,w(x)\,dx$ (linear in $f$, conjugate-linear in $g$, $w \ge 0$ real).
/// </summary>
/// <remarks>
/// With $f = u_1 + iv_1$ and $g = u_2 + iv_2$,
/// $\langle f, g\rangle = \int (u_1u_2 + v_1v_2)\,w + i\int (v_1u_2 - u_1v_2)\,w$, so two real integrals of
/// <see cref="ExpressionInnerProduct"/> give the value (exact when they are rational, otherwise to <c>context.Digits</c>).
/// The exponentials $e^{ikx}$ are orthogonal on $[-\pi, \pi]$ with $\|e^{ikx}\|^2 = 2\pi$; the complex Fourier coefficients are
/// $c_k = \langle f, e_k\rangle/\langle e_k, e_k\rangle$.
/// </remarks>
public sealed class ComplexFunctionHilbertSpace
{
    private readonly ExpressionInnerProduct _real;

    /// <summary>Creates $L^2_w(a, b)$ in <paramref name="variable"/> (bounds may be $\pm\pi$ or $\pm\infty$).</summary>
    public ComplexFunctionHilbertSpace(string variable, Expression lower, Expression upper, Expression? weight = null, EvaluationContext? context = null)
        => _real = new ExpressionInnerProduct(variable, lower, upper, weight, context);

    /// <summary>The real inner product used for the two parts.</summary>
    public ExpressionInnerProduct RealInnerProduct => _real;

    /// <summary>$\langle f, g\rangle = \int_a^b f\,\bar g\,w\,dx$.</summary>
    /// <exception cref="NotSupportedException">An antiderivative was not found.</exception>
    public ComplexOf<Rational> InnerProduct(ComplexFunction f, ComplexFunction g)
    {
        var re = _real.Compute(f.Real, g.Real) + _real.Compute(f.Imaginary, g.Imaginary);
        var im = _real.Compute(f.Imaginary, g.Real) - _real.Compute(f.Real, g.Imaginary);
        var value = new ComplexOf<Rational>(re, im);
        Steps.Add($"<f, g> = int (u1 u2 + v1 v2) w + i int (v1 u2 - u1 v2) w = {value}", rule: "Hermitian inner product");
        return value;
    }

    /// <summary>$\|f\|^2 = \int_a^b |f|^2 w\,dx$ (real).</summary>
    public Rational NormSquared(ComplexFunction f) => _real.Compute(f.Real, f.Real) + _real.Compute(f.Imaginary, f.Imaginary);

    /// <summary>$\langle f, g\rangle = 0$.</summary>
    public bool AreOrthogonal(ComplexFunction f, ComplexFunction g) => InnerProduct(f, g).IsZero;

    /// <summary>$\operatorname{proj}_g f = \frac{\langle f, g\rangle}{\langle g, g\rangle}\,g$.</summary>
    public ComplexFunction Project(ComplexFunction f, ComplexFunction g)
        => (InnerProduct(f, g) / new ComplexOf<Rational>(NormSquared(g))) * g;

    /// <summary>Fourier coefficients $c_k = \langle f, e_k\rangle / \langle e_k, e_k\rangle$ with respect to an orthogonal system.</summary>
    public ImmutableArray<ComplexOf<Rational>> FourierCoefficients(ComplexFunction f, IEnumerable<ComplexFunction> orthogonalSystem)
        => [.. orthogonalSystem.Select(e => InnerProduct(f, e) / new ComplexOf<Rational>(NormSquared(e)))];

    /// <summary>
    /// Gram–Schmidt: $w_k = v_k - \sum_{j &lt; k} \frac{\langle v_k, w_j\rangle}{\langle w_j, w_j\rangle} w_j$ (orthogonal, not normalised);
    /// vectors with $\|w_k\| = 0$ (linearly dependent) are skipped.
    /// </summary>
    public ImmutableArray<ComplexFunction> GramSchmidtOrthogonal(IEnumerable<ComplexFunction> vectors)
    {
        var basis = new List<(ComplexFunction W, Rational Norm)>();
        foreach (var v in vectors)
        {
            var w = v;
            foreach (var (u, nu) in basis)
            {
                w -= (InnerProduct(v, u) / new ComplexOf<Rational>(nu)) * u;
            }

            var n = NormSquared(w);
            if (!n.IsZero)
            {
                basis.Add((w, n));
            }
        }
        return [.. basis.Select(b => b.W)];
    }
}
