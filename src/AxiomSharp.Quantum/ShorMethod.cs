namespace AxiomSharp.Quantum;

/// <summary>How a factor was found.</summary>
public enum ShorMethod
{
    /// <summary>No factor was found.</summary>
    None,

    /// <summary>Quantum order finding.</summary>
    OrderFinding,

    /// <summary>The number is even.</summary>
    EvenNumber,

    /// <summary>The number is a perfect power.</summary>
    PerfectPower,

    /// <summary>The base shares a divisor with the number.</summary>
    CommonDivisor,
}
