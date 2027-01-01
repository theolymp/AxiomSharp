namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Marks a method whose optional <c>string? name</c> parameter is filled with the name of the variable the result is
/// assigned to: the source generator intercepts <c>var r1 = Part.Resistor(1000);</c> and passes <c>"r1"</c>. A call that
/// passes a name, or whose result is not the initializer of a declaration or the right side of an assignment, is left as
/// written. The name is fixed per call site, so a call in a loop or a helper method yields the same name each time.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CapturesNameAttribute : Attribute
{
}
