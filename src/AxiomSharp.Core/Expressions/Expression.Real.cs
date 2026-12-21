#nullable enable

using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

public abstract partial record Expression
{
    /// <summary>
    /// Evaluates this <b>closed</b> expression exactly as a <see cref="Real"/>: <c>Expression.Sqrt(8).ToReal()</c> is
    /// $2\sqrt2$, <c>(Expression.Sqrt(2) * Expression.Sqrt(2)).ToReal() == 2</c>. The result can be refined to any
    /// number of digits (<see cref="Real.ToString(int)"/>) and compared exactly where possible.
    /// </summary>
    /// <exception cref="InvalidOperationException">The expression contains a variable.</exception>
    /// <exception cref="NotSupportedException">The expression contains a function with no <see cref="Real"/> form.</exception>
    public Real ToReal() => Real.FromExpression(this);
}
