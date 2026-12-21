using AxiomSharp.Calculus;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    /// <summary>
    /// The unit step response $y(t) = \mathcal{L}^{-1}\{G(s)/s\}$ for $t \ge 0$, by exact partial fractions
    /// (see <see cref="Transforms.Laplace.InverseTransform(Expression, VariableExpression, VariableExpression)"/>).
    /// For $G = 1/(s+1)$ this is $1 - e^{-t}$.
    /// </summary>
    public Expression StepResponse(VariableExpression t)
        => Response(1 / Expression.Variable("s"), t);

    /// <summary>The unit step response in the variable named <c>t</c>.</summary>
    public Expression StepResponse() => StepResponse(Expression.Variable("t"));

    /// <summary>
    /// The impulse response $g(t) = \mathcal{L}^{-1}\{G(s)\}$ (the derivative of the step response). A proper but not strictly proper $G$
    /// contributes a term with the Dirac delta.
    /// </summary>
    public Expression ImpulseResponse(VariableExpression t)
        => Response(Expression.Constant(Rational.One), t);

    /// <summary>The impulse response in the variable named <c>t</c>.</summary>
    public Expression ImpulseResponse() => ImpulseResponse(Expression.Variable("t"));

    /// <summary>
    /// The response to an input with Laplace transform <paramref name="input"/> (an expression in $s$): $\mathcal{L}^{-1}\{G(s)\,U(s)\}$.
    /// The inverse stays symbolic (<c>InverseLaplace</c>) when the transform is not covered by the inverse-Laplace machinery.
    /// </summary>
    public Expression Response(Expression input, VariableExpression t)
    {
        ArgumentNullException.ThrowIfNull(input);
        var s = Expression.Variable("s");
        using (Steps.Section("Response by the inverse Laplace transform"))
        {
            var y = ToExpression(s) * input;
            Steps.AddFormula("Output transform", $"Y(s) = G(s)\\,U(s) = {y.Tidy().ToLatex()}");
            return Transforms.Laplace.InverseTransform(y, s, t);
        }
    }
}
