using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// Fluent calculus members on <see cref="Expression"/>: <c>f.Differentiate(x, 2)</c>, <c>f.Gradient(x, y)</c>,
/// <c>f.Hessian(x, y)</c>, <c>f.Laplacian(x, y)</c>, <c>f.Taylor(x, at: 0, order: 5)</c>, <c>f.Integrate(x, 0, 1)</c>, <c>f.Limit(x, 0)</c>.
/// Each member forwards to the static engine named in its remarks; the first overloads
/// (<c>Differentiate(variable)</c>, <c>Integrate(variable)</c>) are in <see cref="SymbolicDifferentiation"/> and
/// <see cref="SymbolicIntegration"/>. This namespace is the single canonical place for these extensions.
/// </summary>
public static class FluentCalculus
{
    internal static VariableExpression V(Expression e) => e as VariableExpression
        ?? throw new ArgumentException($"Expected a variable, got {e}", nameof(e));

    private static VariableExpression[] V(Expression[] es) => [.. es.Select(e => V(e))];

    extension(Expression f)
    {
        /// <summary>The $n$-th derivative $f^{(n)}$ with respect to <paramref name="variable"/> ($n \ge 0$).</summary>
        /// <example><c>(x * x * x).Differentiate(x, 2)</c> is $6x$.</example>
        public Expression Differentiate(Expression variable, int order)
            => order < 0 ? throw new ArgumentOutOfRangeException(nameof(order), "Order must be non-negative")
             : order == 0 ? f
             : DifferentialCalculus.Differentiate(f, V(variable), order);

        /// <summary>The $n$-th derivative with respect to the variable named <paramref name="variable"/>.</summary>
        public Expression Differentiate(string variable, int order)
            => order < 0 ? throw new ArgumentOutOfRangeException(nameof(order), "Order must be non-negative")
             : HigherDerivatives.NthDerivative(f, variable, order);

        /// <summary>Gradient $\nabla f = (\partial f/\partial x_1, \dots)$ as a <see cref="Vector"/> (see <see cref="VectorCalculus.Gradient"/>).</summary>
        public Vector Gradient(params Expression[] variables) => VectorCalculus.Gradient(f, V(variables));

        /// <summary>Hessian matrix of second partial derivatives (see <see cref="VectorCalculus.Hessian"/>).</summary>
        public Matrix Hessian(params Expression[] variables) => VectorCalculus.Hessian(f, V(variables));

        /// <summary>Laplacian $\nabla^2 f = \sum \partial^2 f/\partial x_i^2$ (see <see cref="VectorCalculus.Laplacian"/>).</summary>
        public Expression Laplacian(params Expression[] variables) => VectorCalculus.Laplacian(f, V(variables));

        /// <summary>Taylor polynomial of degree <paramref name="order"/> about <paramref name="at"/>
        /// (see <see cref="DifferentialCalculus.TaylorSeries"/>).</summary>
        public Expression Taylor(Expression variable, Expression at, int order)
            => DifferentialCalculus.TaylorSeries(f, V(variable), at, order).Tidy();

        /// <summary>
        /// The limit $\lim_{x \to a} f(x)$ (two-sided unless <paramref name="direction"/> says otherwise; see <see cref="Limits.Limit"/>):
        /// <c>(sin(x) / x).Limit(x, 0)</c> is $1$.
        /// </summary>
        public LimitValue Limit(Expression variable, Rational at, LimitDirection direction = LimitDirection.Both)
            => Limits.Limit(f, V(variable), at, direction);

        /// <summary>
        /// The limit $\lim_{x \to a} f(x)$ at a symbolic point such as $\pi$ or $\sqrt 2$: the substitution $x = a + t$ reduces it to
        /// $t \to 0$, so <c>(sin(x) / (x - Pi)).Limit(x, Pi)</c> is $-1$. A rational constant is forwarded unchanged.
        /// </summary>
        public LimitValue Limit(Expression variable, Expression at, LimitDirection direction = LimitDirection.Both)
        {
            if (at is ConstantExpression c)
            {
                return Limits.Limit(f, V(variable), c.Value, direction);
            }

            var taken = f.GetVariables().Concat(at.GetVariables()).ToHashSet();
            var name = "t";
            for (var i = 1; taken.Contains(name); i++)
            {
                name = "t" + i;
            }

            var t = Expression.Variable(name);
            return Limits.Limit(f.Substitute(V(variable), at + t), t, Rational.Zero, direction);
        }

        /// <summary>The limit $\lim_{x \to +\infty} f(x)$ (or $-\infty$ for <paramref name="sign"/> = -1; see <see cref="Limits.LimitAtInfinity"/>).</summary>
        public LimitValue LimitAtInfinity(Expression variable, int sign = 1)
            => Limits.LimitAtInfinity(f, V(variable), sign);

        /// <summary>Definite integral $\int_a^b f\,dx$ (see <see cref="Integration.Integrate"/>).</summary>
        public Expression Integrate(Expression variable, Expression lower, Expression upper)
            => Integration.Integrate(f, V(variable), lower, upper);

        /// <summary>Definite integral with a range literal: <c>f.Integrate(x, 0..2)</c> is $\int_0^2 f\,dx$. Both ends belong to the
        /// interval; they are non-negative integers (other bounds: <c>f.Integrate(x, lower, upper)</c>).</summary>
        /// <exception cref="ArgumentException">The range counts from the end or is open (<c>0..</c>, <c>..^1</c>).</exception>
        public Expression Integrate(Expression variable, Range interval)
            => interval.Start.IsFromEnd || interval.End.IsFromEnd
                ? throw new ArgumentException("The integration interval needs two fixed ends, e.g. 0..2.", nameof(interval))
                : f.Integrate(variable, interval.Start.Value, interval.End.Value);

        /// <summary>Iterated integral, outermost variable first as in the usual notation: <c>f.Integrate((x, 0, 1), (y, 0, x))</c> is
        /// $\int_0^1 \int_0^x f\,dy\,dx$, so inner bounds may use the variables before them. (<see cref="IteratedIntegrals"/> takes the limits
        /// in the opposite order.)</summary>
        public MultipleIntegralResult Integrate(params (Expression Variable, Expression Lower, Expression Upper)[] limits)
            => IteratedIntegrals.Integrate(f, [.. limits.Select(l => new IntegrationLimits(V(l.Variable), l.Lower, l.Upper)).Reverse()]);
    }
}
