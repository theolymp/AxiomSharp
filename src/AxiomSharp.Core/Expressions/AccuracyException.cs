namespace AxiomSharp.Core.Expressions;

/// <summary>
/// An evaluation did not reach the requested accuracy within the limit of the work: a value cannot be told apart from a pole, a jump
/// or a boundary of a domain, or the errors grow faster than the precision may.
/// </summary>
public sealed class AccuracyException : ArithmeticException
{
    /// <summary>Creates the exception with its cause.</summary>
    public AccuracyException(string message) : base(message) { }
}
