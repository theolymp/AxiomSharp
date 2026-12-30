// the namespace is the one the type was first published in; SignalProcessing forwards to it
namespace AxiomSharp.SignalProcessing;

/// <summary>The dither added before rounding.</summary>
public enum DitherKind
{
    /// <summary>No dither.</summary>
    None,

    /// <summary>Uniform on $[-q/2, q/2]$.</summary>
    Rectangular,

    /// <summary>Triangular on $[-q, q]$, the sum of two independent rectangular dithers.</summary>
    Triangular,
}
