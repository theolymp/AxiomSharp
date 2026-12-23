using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// All integer solutions $x = x_0 + s_x t$, $y = y_0 + s_y t$ ($t \in \mathbb{Z}$) of $a x + b y = c$.
/// </summary>
/// <param name="X0">Particular solution $x_0$ (the least non-negative one if $b \ne 0$).</param>
/// <param name="Y0">Particular solution $y_0$.</param>
/// <param name="StepX">$s_x = b / g$ with $g = \gcd(a, b)$.</param>
/// <param name="StepY">$s_y = -a / g$.</param>
public sealed record LinearDiophantineSolution(BigInteger X0, BigInteger Y0, BigInteger StepX, BigInteger StepY)
{
    /// <summary>The solution for the parameter value <paramref name="t"/>.</summary>
    public (BigInteger X, BigInteger Y) At(BigInteger t) => (X0 + StepX * t, Y0 + StepY * t);

    /// <summary>The general solution as expressions in the integer parameter <paramref name="parameter"/>.</summary>
    public (Expression X, Expression Y) General(Expression parameter)
        => (Expression.Constant(new Rational(X0)) + Expression.Constant(new Rational(StepX)) * parameter,
            Expression.Constant(new Rational(Y0)) + Expression.Constant(new Rational(StepY)) * parameter);
}

/// <summary>A solution $(x, y)$ of a Pell equation $x^2 - D y^2 = \pm 1$.</summary>
/// <param name="X">$x$.</param>
/// <param name="Y">$y$.</param>
public sealed record PellSolution(BigInteger X, BigInteger Y);

/// <summary>
/// Diophantine equations: linear equations $a x + b y = c$ and Pell's equations $x^2 - D y^2 = \pm 1$, exact for
/// integers of any size.
/// </summary>
public static class DiophantineEquations
{
    /// <summary>
    /// Solves $a x + b y = c$ in integers. With $g = \gcd(a, b)$ there is a solution iff $g \mid c$; from Bézout's
    /// identity $a u + b v = g$ the particular solution is $(x_0, y_0) = (u c/g, v c/g)$ and all solutions are
    /// $x = x_0 + \frac{b}{g} t$, $y = y_0 - \frac{a}{g} t$. Returns <c>null</c> if $g \nmid c$.
    /// </summary>
    /// <exception cref="ArgumentException">$a = b = 0$ (then every pair or no pair solves the equation).</exception>
    public static LinearDiophantineSolution? SolveLinear(BigInteger a, BigInteger b, BigInteger c)
    {
        if (a.IsZero && b.IsZero)
        {
            throw new ArgumentException("a and b must not both be zero");
        }

        var (g, u, v) = ModularArithmetic.ExtendedGCD(a, b);
        if (!(c % g).IsZero)
        {
            Steps.AddFormula("No solution: the gcd does not divide c", $@"\gcd({a}, {b}) = {g} \nmid {c}", rule: "linear Diophantine equation");
            return null;
        }
        BigInteger x0 = u * (c / g), y0 = v * (c / g), sx = b / g, sy = -a / g;
        if (!sx.IsZero)
        {
            // shift t so that 0 <= x0 < |s_x|
            BigInteger t = -FloorDiv(x0, BigInteger.Abs(sx)) * sx.Sign;
            x0 += sx * t;
            y0 += sy * t;
        }
        Steps.AddFormula("Particular solution from Bezout's identity", $@"{a} \cdot ({x0}) + {b} \cdot ({y0}) = {c}", rule: "linear Diophantine equation");
        Steps.AddFormula("General solution", $@"x = {x0} + ({sx})\,t,\quad y = {y0} + ({sy})\,t,\quad t \in \mathbb{{Z}}", rule: "linear Diophantine equation");
        return new LinearDiophantineSolution(x0, y0, sx, sy);
    }

    private static BigInteger FloorDiv(BigInteger a, BigInteger b)
    {
        BigInteger q = BigInteger.DivRem(a, b, out BigInteger r);
        return r.Sign != 0 && (r.Sign < 0) != (b.Sign < 0) ? q - 1 : q;
    }

    /// <summary>
    /// The fundamental (least positive) solution of Pell's equation $x^2 - D y^2 = 1$ for a positive non-square $D$.
    /// </summary>
    /// <remarks>
    /// With $\sqrt D = [a_0; \overline{a_1, \dots, a_r}]$ and convergents $p_k/q_k$,
    /// $p_{r-1}^2 - D q_{r-1}^2 = (-1)^r$. The fundamental solution is $(p_{r-1}, q_{r-1})$ for even $r$ and
    /// $(p_{2r-1}, q_{2r-1})$ for odd $r$.
    /// </remarks>
    public static PellSolution SolvePell(BigInteger d)
    {
        var cf = ExpandPellRoot(d);
        int r = cf.Period.Count;
        int index = r % 2 == 0 ? r - 1 : 2 * r - 1;
        var (p, q) = ContinuedFractions.LastConvergent(cf.Terms(index + 1));
        Steps.AddFormula($"Convergent {index} (period length {r} is {(r % 2 == 0 ? "even" : "odd")})",
            $@"{p}^2 - {d} \cdot {q}^2 = 1", rule: "Pell equation");
        return new PellSolution(p, q);
    }

    /// <summary>
    /// The fundamental solution of the negative Pell equation $x^2 - D y^2 = -1$, or <c>null</c> if it has none. A
    /// solution exists iff the period length $r$ of $\sqrt D$ is odd; it is then $(p_{r-1}, q_{r-1})$.
    /// </summary>
    public static PellSolution? SolveNegativePell(BigInteger d)
    {
        var cf = ExpandPellRoot(d);
        int r = cf.Period.Count;
        if (r % 2 == 0)
        {
            Steps.AddFormula("Even period length: no solution", $@"r = {r}", rule: "Pell equation");
            return null;
        }
        var (p, q) = ContinuedFractions.LastConvergent(cf.Terms(r));
        Steps.AddFormula($"Convergent {r - 1} (odd period length {r})", $@"{p}^2 - {d} \cdot {q}^2 = -1", rule: "Pell equation");
        return new PellSolution(p, q);
    }

    /// <summary>
    /// The positive solutions of $x^2 - D y^2 = 1$ (or $= -1$ with <paramref name="negative"/>) in increasing order,
    /// as an infinite lazy sequence. With the fundamental solution $(x_1, y_1)$ of the chosen equation every solution is
    /// $x_k + y_k \sqrt D = (x_1 + y_1 \sqrt D)^k$ with $k \ge 1$ (all $k$ for $+1$ when the $+1$ fundamental solution
    /// is used; odd $k$ of the $-1$ fundamental solution for $-1$), computed by
    /// $x_{k+1} = x_1 x_k + D y_1 y_k$, $y_{k+1} = x_1 y_k + y_1 x_k$.
    /// </summary>
    public static IEnumerable<PellSolution> PellSolutions(BigInteger d, bool negative = false)
    {
        PellSolution first;
        BigInteger mx, my; // multiplier: the +1 fundamental solution
        if (negative)
        {
            first = SolveNegativePell(d) ?? throw new ArgumentException("x^2 - D y^2 = -1 has no solution for this D", nameof(d));
            mx = first.X * first.X + d * first.Y * first.Y;   // (x1 + y1 sqrt D)^2
            my = 2 * first.X * first.Y;
        }
        else
        {
            first = SolvePell(d);
            (mx, my) = (first.X, first.Y);
        }
        return Enumerate(first, mx, my, d);
    }

    private static IEnumerable<PellSolution> Enumerate(PellSolution first, BigInteger mx, BigInteger my, BigInteger d)
    {
        BigInteger x = first.X, y = first.Y;
        while (true)
        {
            yield return new PellSolution(x, y);
            (x, y) = (mx * x + d * my * y, mx * y + my * x);
        }
    }

    private static PeriodicContinuedFraction ExpandPellRoot(BigInteger d)
    {
        if (d.Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(d), "D must be positive");
        }

        var cf = ContinuedFractions.ExpandSquareRoot(d);
        if (cf.Period.Count == 0)
        {
            throw new ArgumentException("D must not be a perfect square", nameof(d));
        }

        return cf;
    }
}
