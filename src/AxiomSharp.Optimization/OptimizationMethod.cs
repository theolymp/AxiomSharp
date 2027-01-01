namespace AxiomSharp.Optimization;

/// <summary>Method of an optimisation.</summary>
public enum OptimizationMethod
{
    /// <summary>No method recorded.</summary>
    None,

    /// <summary>Gradient descent with a fixed learning rate.</summary>
    GradientDescent,

    /// <summary>Newton's method.</summary>
    Newton,

    /// <summary>Nonlinear conjugate gradient method.</summary>
    ConjugateGradient,

    /// <summary>BFGS quasi-Newton method.</summary>
    Bfgs,

    /// <summary>Limited-memory BFGS method.</summary>
    LimitedMemoryBfgs,

    /// <summary>Steepest descent with line search.</summary>
    SteepestDescent,

    /// <summary>Nelder-Mead simplex method.</summary>
    NelderMead,

    /// <summary>Powell's derivative-free method.</summary>
    Powell,

    /// <summary>Trust-region method.</summary>
    TrustRegion,

    /// <summary>Simulated annealing.</summary>
    SimulatedAnnealing,

    /// <summary>Lagrange multipliers.</summary>
    LagrangeMultipliers,

    /// <summary>Enumeration of the active sets of the KKT conditions.</summary>
    KktActiveSets,

    /// <summary>Penalty method.</summary>
    Penalty,

    /// <summary>Barrier method.</summary>
    Barrier,

    /// <summary>Augmented Lagrangian method.</summary>
    AugmentedLagrangian,

    /// <summary>Sequential quadratic programming.</summary>
    SequentialQuadraticProgramming,
}

internal static class OptimizationMethodText
{
    public static string Describe(this OptimizationMethod method) => method switch
    {
        OptimizationMethod.None => "None",
        OptimizationMethod.GradientDescent => "Gradient Descent",
        OptimizationMethod.Newton => "Newton's Method",
        OptimizationMethod.ConjugateGradient => "Conjugate Gradient",
        OptimizationMethod.Bfgs => "BFGS",
        OptimizationMethod.LimitedMemoryBfgs => "L-BFGS",
        OptimizationMethod.SteepestDescent => "Steepest Descent",
        OptimizationMethod.NelderMead => "Nelder-Mead",
        OptimizationMethod.Powell => "Powell",
        OptimizationMethod.TrustRegion => "Trust Region",
        OptimizationMethod.SimulatedAnnealing => "Simulated Annealing",
        OptimizationMethod.LagrangeMultipliers => "Lagrange Multipliers",
        OptimizationMethod.KktActiveSets => "KKT active sets",
        OptimizationMethod.Penalty => "Penalty Method",
        OptimizationMethod.Barrier => "Barrier Method",
        OptimizationMethod.AugmentedLagrangian => "Augmented Lagrangian",
        OptimizationMethod.SequentialQuadraticProgramming => "SQP",
        _ => method.ToString(),
    };
}
