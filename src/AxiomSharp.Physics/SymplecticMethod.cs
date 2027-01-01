namespace AxiomSharp.Physics;

/// <summary>Structure-preserving method of a mechanical simulation.</summary>
public enum SymplecticMethod
{
    /// <summary>Explicit Störmer-Verlet method for separable Hamiltonians.</summary>
    StoermerVerlet,

    /// <summary>Implicit midpoint rule for general Hamiltonians.</summary>
    ImplicitMidpoint,
}
