using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

/// <summary>The points of a complex root boundary as a curve in the parameter plane, one point per frequency $\omega &gt; 0$.</summary>
/// <param name="Frequency">The variable $\omega$.</param>
/// <param name="First">The first parameter as a function of $\omega$.</param>
/// <param name="Second">The second parameter as a function of $\omega$.</param>
/// <param name="Determinant">The determinant of the linear system for the two parameters. It is the common denominator before cancellation, so it can contain factors that the reduced <paramref name="First"/> and <paramref name="Second"/> no longer show; the parametrisation is valid where it is not zero.</param>
/// <param name="Condition">$\omega &gt; 0$ and determinant $\ne 0$.</param>
public sealed record ComplexRootBoundary(VariableExpression Frequency, Expression First, Expression Second, Expression Determinant, Condition Condition);

/// <summary>
/// The boundaries of the stability region of $p(s; k_1, k_2)$ in the parameter plane. A root can leave the left half plane only through $s = 0$,
/// through infinity or through a pair $\pm j\omega$, so stability is constant in every part of the plane cut out by these curves. A part of a
/// boundary curve need not separate stable from unstable points; <see cref="Contains"/> decides any rational point.
/// </summary>
public sealed class StabilityRegion
{
    private readonly MultivariatePolynomial<Rational> _p;
    private readonly int _degree;

    internal StabilityRegion(MultivariatePolynomial<Rational> p, int degree) => (_p, _degree) = (p, degree);

    /// <summary>The real root boundary $a_0(k_1, k_2) = 0$ (a root at $s = 0$), as the expression that vanishes on it.</summary>
    public required Expression RealRootBoundary { get; init; }

    /// <summary>The infinite root boundary $a_n(k_1, k_2) = 0$ (the degree drops), as the expression that vanishes on it.</summary>
    public required Expression InfiniteRootBoundary { get; init; }

    /// <summary>
    /// $\operatorname{Re}p(j\omega)$, which vanishes together with <see cref="ImaginaryPart"/> on the complex root boundary.
    /// </summary>
    public required Expression RealPart { get; init; }

    /// <summary>$\operatorname{Im}p(j\omega)/\omega$.</summary>
    public required Expression ImaginaryPart { get; init; }

    /// <summary>
    /// The complex root boundary solved for the parameters, or <c>null</c> when $p$ is not affine in them or the determinant vanishes for every
    /// $\omega$; then <see cref="RealPart"/> and <see cref="ImaginaryPart"/> describe it implicitly (lines at single frequencies, for example).
    /// </summary>
    public ComplexRootBoundary? ComplexRootBoundary { get; init; }

    /// <summary>
    /// Whether all roots of $p(s; k_1, k_2)$ lie in the open left half plane and the degree is the generic one, decided exactly by the Routh table.
    /// </summary>
    public bool Contains(Rational k1, Rational k2)
    {
        var coefficients = new Rational[_degree + 1];
        foreach (var (monomial, coefficient) in _p.Terms)
        {
            coefficients[monomial[0]] += coefficient * Rational.Pow(k1, monomial[1]) * Rational.Pow(k2, monomial[2]);
        }

        if (coefficients[_degree].IsZero)
        {
            return false;
        }

        return _degree == 0 || Routh.Analyze(Polynomial.Of(coefficients)).IsStable;
    }
}

public static partial class Routh
{
    /// <summary>
    /// The stability region of a characteristic polynomial in two parameters: its boundary curves and an exact membership test. For
    /// $s^3 + 2s^2 + k_1 s + k_2$ the boundaries are $k_2 = 0$ and $(k_1, k_2) = (\omega^2, 2\omega^2)$, that is the line $k_2 = 2k_1$.
    /// </summary>
    /// <exception cref="ArgumentException">Not a polynomial with rational coefficients in $s$ and the two parameters.</exception>
    public static StabilityRegion StabilityRegion(Expression characteristic, VariableExpression s, VariableExpression k1, VariableExpression k2)
    {
        ArgumentNullException.ThrowIfNull(characteristic);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(k1);
        ArgumentNullException.ThrowIfNull(k2);
        if (s.Name == k1.Name || s.Name == k2.Name || k1.Name == k2.Name)
        {
            throw new ArgumentException("The variable and the two parameters must be variables with different names.", nameof(k2));
        }

        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, VariableList.Of(s, k1, k2));
        var p = ring.TryFromExpression(characteristic)
            ?? throw new ArgumentException("A polynomial with rational coefficients in s and the two parameters is needed.", nameof(characteristic));
        int n = p.DegreeIn(0);
        if (n < 0)
        {
            throw new ArgumentException("The polynomial is zero.", nameof(characteristic));
        }

        var omega = "omega";
        while (omega == s.Name || omega == k1.Name || omega == k2.Name)
        {
            omega += "_";
        }

        // a_m = c_m0 + c_m1 k1 + c_m2 k2 where p is affine; Re and Im/omega of p(j omega) collect the even and odd coefficients
        var w = Expression.Variable(omega);
        var parts = new Expression[2, 4]; // [even or odd, constant / k1 / k2 / rest]
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                parts[i, j] = Expression.Constant(Rational.Zero);
            }
        }

        Expression low = Expression.Constant(Rational.Zero), high = Expression.Constant(Rational.Zero);
        foreach (var (monomial, coefficient) in p.Terms)
        {
            int m = monomial[0], e1 = monomial[1], e2 = monomial[2];
            var value = Expression.Constant(coefficient) * Power(k1, e1) * Power(k2, e2);
            if (m == 0)
            {
                low += value;
            }

            if (m == n)
            {
                high += value;
            }

            int column = (e1, e2) switch { (0, 0) => 0, (1, 0) => 1, (0, 1) => 2, _ => 3 };
            var signed = Expression.Constant((m / 2) % 2 == 0 ? coefficient : -coefficient) * Power(w, m - (m % 2));
            parts[m % 2, column] += column == 3 ? signed * Power(k1, e1) * Power(k2, e2) : signed;
        }

        var equations = new Expression[2];
        for (int i = 0; i < 2; i++)
        {
            equations[i] = (parts[i, 0] + (parts[i, 1] * k1) + (parts[i, 2] * k2) + parts[i, 3]).Tidy();
        }

        ComplexRootBoundary? boundary = null;
        bool affine = p.Terms.All(t => t.Monomial[1] + t.Monomial[2] <= 1);
        if (affine)
        {
            var det = ((parts[0, 1] * parts[1, 2]) - (parts[0, 2] * parts[1, 1])).Tidy();
            var wring = new MultivariatePolynomialRing(MonomialOrder.Lex, [omega]);
            if (wring.TryFromExpression(det) is { IsZero: false } d)
            {
                var first = wring.TryFromExpression((parts[0, 2] * parts[1, 0]) - (parts[0, 0] * parts[1, 2]))!;
                var second = wring.TryFromExpression((parts[0, 0] * parts[1, 1]) - (parts[0, 1] * parts[1, 0]))!;
                var zero = Expression.Constant(Rational.Zero);
                Condition condition = new Condition.Relation(w, RelationKind.Greater, zero);
                if (!d.IsConstant)
                {
                    condition &= new Condition.Relation(d.ToExpression(), RelationKind.NotEqual, zero);
                }

                boundary = new ComplexRootBoundary(w, Lyapunov.Fraction(first, d), Lyapunov.Fraction(second, d), d.ToExpression(), condition);
            }
        }

        return new StabilityRegion(p, n)
        {
            RealRootBoundary = low.Tidy(),
            InfiniteRootBoundary = high.Tidy(),
            RealPart = equations[0],
            ImaginaryPart = equations[1],
            ComplexRootBoundary = boundary,
        };

        static Expression Power(Expression x, int e) =>
            e == 0 ? Expression.Constant(Rational.One) : Expression.Pow(x, Expression.Constant(new Rational(e)));
    }
}
