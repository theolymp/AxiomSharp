namespace AxiomSharp.Calculus;

/// <summary>Method that solved a differential equation or a system of equations.</summary>
public enum DifferentialMethod
{
    /// <summary>No method found a solution.</summary>
    None,

    /// <summary>Separation of variables.</summary>
    SeparationOfVariables,

    /// <summary>Linear first-order equation solved with an integrating factor.</summary>
    IntegratingFactor,

    /// <summary>Bernoulli equation reduced to a linear one by substitution.</summary>
    BernoulliSubstitution,

    /// <summary>Exact equation solved through its potential.</summary>
    ExactEquation,

    /// <summary>Homogeneous equation solved with the substitution u = y/x.</summary>
    HomogeneousSubstitution,

    /// <summary>Linear equation with constant coefficients.</summary>
    LinearConstantCoefficients,

    /// <summary>Cauchy-Euler equation.</summary>
    CauchyEuler,

    /// <summary>Reduction of the order of the equation.</summary>
    ReductionOfOrder,

    /// <summary>Linear system solved through its characteristic equation.</summary>
    LinearSystemCharacteristicEquation,

    /// <summary>Linear system solved with the matrix exponential.</summary>
    LinearSystemMatrixExponential,

    /// <summary>Numerical: explicit Euler method.</summary>
    Euler,

    /// <summary>Numerical: implicit Euler method.</summary>
    ImplicitEuler,

    /// <summary>Numerical: classical Runge-Kutta method of order 4.</summary>
    RungeKutta4,

    /// <summary>Numerical: Runge-Kutta-Fehlberg method with step control.</summary>
    RungeKuttaFehlberg,

    /// <summary>Numerical: Dormand-Prince method with step control.</summary>
    DormandPrince,
}
