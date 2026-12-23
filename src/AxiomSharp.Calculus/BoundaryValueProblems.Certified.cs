using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// Proven bounds for the first <paramref name="count"/> eigenvalues of $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[a, b]$ with <b>variable</b> coefficients
    /// $p(x), r(x) \gt 0$ and $q(x)$ (default $p = r = 1$, $q = 0$) and Robin conditions. No eigenvalue is missed: the number below any $\lambda$ follows from the
    /// zeros of the solution, which is integrated in interval arithmetic (see <see cref="CertifiedEigenvalues"/>).
    /// </summary>
    /// <remarks>At a singular end, where $p$ vanishes or a coefficient has a pole (Bessel, Legendre), use <see cref="RobinCondition.Bounded"/>: the eigenfunction is then the smaller
    /// solution $t^s(1 + \dots)$. The coefficients must be rational functions there and the exponent $s$ a rational number.</remarks>
    /// <remarks>An infinite end is <c>null</c> (with <see cref="RobinCondition.Bounded"/>): the eigenfunctions are square-integrable there. The coefficients must then be
    /// polynomials and $-q$ must grow beyond the eigenvalues, as for the harmonic oscillator $-y'' + x^2 y = \lambda y$; cuts with $y = 0$ and $y' = 0$ enclose the eigenvalues.</remarks>
    /// <exception cref="NotSupportedException">A coefficient is not smooth, $p$ or $r$ is not proven positive inside, or a singular end has another type.</exception>
    /// <exception cref="ArgumentException">A regular end without a boundary condition.</exception>
    public static IReadOnlyList<EigenvalueEnclosure> SturmLiouvilleCertified(VariableExpression x, Expression? from, Expression? to, RobinCondition left, RobinCondition right,
        int count = 3, Expression? p = null, Expression? q = null, Expression? r = null, double tolerance = 1e-9)
    {
        ArgumentNullException.ThrowIfNull(x);
        var found = SymbolIsolation.Distinct([p ?? C(1), q ?? C(0), r ?? C(1), from ?? C(0), to ?? C(0)], [x], (e, v) => CertifiedEigenvalues.SturmLiouville(e[0], e[1], e[2], v[0].Name,
            from is null ? null : e[3], to is null ? null : e[4],
            Pair(left), Pair(right), count, tolerance));
        foreach (var e in found)
        {
            Steps.Add($"Number of zeros of the solution (Prüfer angle): {e.Lower.ToDouble():G12} ≤ λ_{e.Index} ≤ {e.Upper.ToDouble():G12}", null, "oscillation theorem");
        }

        return found;

        static (Rational, Rational)? Pair(RobinCondition c) => c.IsBounded ? null : (c.ValueCoefficient, c.DerivativeCoefficient);
    }

    /// <summary>
    /// Proven bounds for the first <paramref name="count"/> eigenvalues of $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[a, b]$ with <b>variable</b> coefficients and the periodic
    /// conditions $y(a) = y(b)$, $p(a)y'(a) = p(b)y'(b)$, with multiplicity. The count below $\lambda$ follows from the trace of the monodromy and the zeros of one solution
    /// (see <see cref="CertifiedEigenvalues.Periodic"/>).
    /// </summary>
    /// <exception cref="NotSupportedException">A coefficient is not smooth, or $p$ or $r$ is not proven positive.</exception>
    public static IReadOnlyList<EigenvalueEnclosure> SturmLiouvillePeriodicCertified(VariableExpression x, Expression from, Expression to, int count = 3,
        Expression? p = null, Expression? q = null, Expression? r = null, double tolerance = 1e-9)
    {
        ArgumentNullException.ThrowIfNull(x);
        var found = SymbolIsolation.Distinct([p ?? C(1), q ?? C(0), r ?? C(1), from, to], [x], (e, v) => CertifiedEigenvalues.Periodic(e[0], e[1], e[2], v[0].Name, e[3], e[4], count, tolerance));
        foreach (var e in found)
        {
            Steps.Add($"Trace of the monodromy and zeros of one solution: {e.Lower.ToDouble():G12} ≤ λ_{e.Index} ≤ {e.Upper.ToDouble():G12}", null, "periodic oscillation theorem");
        }

        return found;
    }
}
