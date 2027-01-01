namespace AxiomSharp.Core.Solving;

/// <summary>
/// The method that produced a solution of an equation, a system or an optimization problem. <see cref="None"/>, the default,
/// means that no method applied; it never stands for a success. <see cref="EquationSolver.SolutionResult.Description"/>
/// has the readable text.
/// </summary>
public enum SolutionMethod
{
    /// <summary>No method found a solution. This does not show that there is none.</summary>
    None,
    /// <summary>The polynomial is not of a solvable kind: the solver asked for a polynomial equation and the input is none.</summary>
    NotAPolynomial,
    /// <summary>The equation has no function of the unknown that can be inverted.</summary>
    NoInvertibleFunction,
    /// <summary>No equation of the system could be solved for one unknown and substituted into the other.</summary>
    SubstitutionFailed,
    /// <summary>The linear system is singular: no unique solution.</summary>
    SingularSystem,
    /// <summary>Elimination did not determine every unknown.</summary>
    EliminationFailed,
    /// <summary>The equation reduces to $0 = 0$: it holds wherever it is defined.</summary>
    Identity,
    /// <summary>The equation reduces to a non-zero constant equal to zero: there is no solution.</summary>
    Contradiction,
    /// <summary>A linear equation $a x + b = 0$.</summary>
    LinearEquation,
    /// <summary>The quadratic formula.</summary>
    QuadraticFormula,
    /// <summary>The solution of a cubic in radicals or in trigonometric form.</summary>
    CubicFormula,
    /// <summary>The solution of a quartic by Ferrari's method.</summary>
    QuarticFormula,
    /// <summary>Rational roots divided out (rational root theorem, or a factor $x$); a remaining factor of degree at most 2 solved by its formula.</summary>
    RationalRoots,
    /// <summary>Factorisation over $\mathbb{Q}$, each factor of degree at most 4 solved by its formula.</summary>
    Factorisation,
    /// <summary>Factorisation over $\mathbb{Q}$; roots of irreducible factors of degree at least 5 are kept as RootOf.</summary>
    FactorisationWithRootOf,
    /// <summary>Factorisation over $\mathbb{Q}$; some roots are approximations with a guaranteed error bound.</summary>
    FactorisationWithNumericalRoots,
    /// <summary>A trigonometric function of the unknown, solved with its inverse.</summary>
    InverseTrigonometricFunction,
    /// <summary>An exponential function of the unknown, solved with the logarithm.</summary>
    InverseExponentialFunction,
    /// <summary>A logarithm of the unknown, solved with the exponential function.</summary>
    InverseLogarithm,
    /// <summary>A power of the unknown with a constant exponent, solved by the root.</summary>
    InversePower,
    /// <summary>Another invertible function of the unknown.</summary>
    InverseFunction,
    /// <summary>A radical is isolated and raised to its power; extraneous roots are discarded.</summary>
    RadicalEquation,
    /// <summary>The real branches of the Lambert W function.</summary>
    LambertW,
    /// <summary>The substitution $t = \log_b u$.</summary>
    LogarithmSubstitution,
    /// <summary>The logarithm rules turn the equation into one without logarithms.</summary>
    LogarithmIdentities,
    /// <summary>Exponentials of one base on both sides: the exponents are equal.</summary>
    EqualExponentials,
    /// <summary>Logarithms on both sides: the arguments are equal.</summary>
    EqualLogarithms,
    /// <summary>A case distinction for the signs of the absolute values.</summary>
    AbsoluteValueCases,
    /// <summary>The interval Newton method, which finds every real root.</summary>
    IntervalNewton,
    /// <summary>The real roots are isolated but have no closed form, so no value is listed.</summary>
    RootsIsolated,
    /// <summary>Gaussian elimination for a linear system.</summary>
    GaussianElimination,
    /// <summary>Elimination of one unknown after the other.</summary>
    Elimination,
    /// <summary>The secant method; the roots are approximations.</summary>
    SecantMethod,
    /// <summary>A system of equations solved by substituting one unknown into the other equations.</summary>
    Substitution,
    /// <summary>Constraint propagation for integer unknowns.</summary>
    ConstraintPropagation,
    /// <summary>Elimination for linear Diophantine equations.</summary>
    LinearDiophantineEquations,
    /// <summary>Newton's method from several starting points.</summary>
    NewtonIteration,
    /// <summary>No integer solution modulo some number; the description names the modulus.</summary>
    Residues,
    /// <summary>The integer solutions are found among the divisors of a number.</summary>
    Divisors,
    /// <summary>A search of a proven bounded set of integers.</summary>
    BoundedIntegerSearch,
    /// <summary>The solutions of a Pell equation.</summary>
    PellEquation,
    /// <summary>A search among small integers; there may be further solutions.</summary>
    SmallIntegerSearch,
    /// <summary>An equation that is a pair of lines.</summary>
    PairOfLines,
    /// <summary>An equation that is a parabola.</summary>
    Parabola,
    /// <summary>Gröbner bases for polynomial systems.</summary>
    GroebnerBasis,
    /// <summary>The simplex method.</summary>
    SimplexMethod,
    /// <summary>A SAT solver combined with the simplex method.</summary>
    SatWithSimplex,
    /// <summary>Stationary points in the interior and on the boundary.</summary>
    CriticalPointsAndBoundary,
    /// <summary>The problem is reduced by a symmetry.</summary>
    ReductionBySymmetry,
    /// <summary>Stationary points and end points of a function of one variable.</summary>
    StationaryPoints,
    /// <summary>The solution set of conditions in one unknown; the description names the inequality methods.</summary>
    InequalitySolver,
    /// <summary>A method registered by another assembly with <see cref="SystemSolvers"/>; the description has its name.</summary>
    Registered,
}

internal static class SolutionMethodText
{
    public static string Describe(this SolutionMethod method) => method switch
    {
        SolutionMethod.None => "No method found a solution",
        SolutionMethod.NotAPolynomial => "Not a polynomial equation",
        SolutionMethod.NoInvertibleFunction => "No invertible function",
        SolutionMethod.SubstitutionFailed => "Substitution failed",
        SolutionMethod.SingularSystem => "Singular system",
        SolutionMethod.EliminationFailed => "Elimination failed",
        SolutionMethod.Identity => "Identity",
        SolutionMethod.Contradiction => "Contradiction",
        SolutionMethod.LinearEquation => "Linear equation",
        SolutionMethod.QuadraticFormula => "Quadratic formula",
        SolutionMethod.CubicFormula => "Cubic formula",
        SolutionMethod.QuarticFormula => "Quartic formula",
        SolutionMethod.RationalRoots => "Rational roots",
        SolutionMethod.Factorisation => "Factorisation over Q",
        SolutionMethod.FactorisationWithRootOf => "Factorisation over Q and RootOf",
        SolutionMethod.FactorisationWithNumericalRoots => "Factorisation over Q and numerical roots",
        SolutionMethod.InverseTrigonometricFunction => "Inverse function (trigonometric)",
        SolutionMethod.InverseExponentialFunction => "Inverse function (exponential)",
        SolutionMethod.InverseLogarithm => "Inverse function (logarithmic)",
        SolutionMethod.InversePower => "Inverse function (power)",
        SolutionMethod.InverseFunction => "Inverse function (function)",
        SolutionMethod.RadicalEquation => "Radical equation",
        SolutionMethod.LambertW => "Lambert W function",
        SolutionMethod.LogarithmSubstitution => "Substitution t = log_b u",
        SolutionMethod.LogarithmIdentities => "Logarithm identities",
        SolutionMethod.EqualExponentials => "Equal exponentials",
        SolutionMethod.EqualLogarithms => "Equal logarithms",
        SolutionMethod.AbsoluteValueCases => "Absolute value cases",
        SolutionMethod.IntervalNewton => "Interval Newton method",
        SolutionMethod.RootsIsolated => "Roots isolated, no closed form",
        SolutionMethod.GaussianElimination => "Gaussian elimination",
        SolutionMethod.Elimination => "Elimination method",
        SolutionMethod.SecantMethod => "Secant method",
        SolutionMethod.Substitution => "Substitution",
        SolutionMethod.ConstraintPropagation => "Constraint propagation",
        SolutionMethod.LinearDiophantineEquations => "Linear Diophantine equations",
        SolutionMethod.NewtonIteration => "Newton's method",
        SolutionMethod.Residues => "Residues",
        SolutionMethod.Divisors => "Divisors",
        SolutionMethod.BoundedIntegerSearch => "Bounded integer search",
        SolutionMethod.PellEquation => "Pell equation",
        SolutionMethod.SmallIntegerSearch => "Search among small integers",
        SolutionMethod.PairOfLines => "Pair of lines",
        SolutionMethod.Parabola => "Parabola",
        SolutionMethod.GroebnerBasis => "Gröbner basis",
        SolutionMethod.SimplexMethod => "Simplex method",
        SolutionMethod.SatWithSimplex => "SAT solver with simplex method",
        SolutionMethod.CriticalPointsAndBoundary => "Critical points and boundary",
        SolutionMethod.ReductionBySymmetry => "Reduction by symmetry",
        SolutionMethod.StationaryPoints => "Stationary points and end points",
        SolutionMethod.InequalitySolver => "Inequality solver",
        SolutionMethod.Registered => "Registered method",
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown solution method."),
    };
}
