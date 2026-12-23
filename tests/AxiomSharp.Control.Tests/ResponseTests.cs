using AxiomSharp.Calculus;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class ResponseTests
{
    private static readonly VariableExpression S = Expression.Variable("s");
    private static readonly VariableExpression T = Expression.Variable("t");

    private static double At(Expression e, double t) => e.Evaluate(T.Is(Rational.FromDouble(t))).ToDouble();

    [Fact]
    public void StepResponseOfAFirstOrderLag()
    {
        // L^{-1}{1/(s(s+1))} = 1 - e^{-t}
        var y = TransferFunction.From(1 / (S + 1)).StepResponse(T);
        foreach (var t in new[] { 0.0, 0.5, 1.0, 3.0 })
        {
            Assert.InRange(At(y, t) - (1 - Math.Exp(-t)), -1e-12, 1e-12);
        }
    }

    [Fact]
    public void StepResponseOfASecondOrderSystem()
    {
        // 1/(s(s+1)(s+2)) = 1/2 /s - 1/(s+1) + 1/2 /(s+2): y = 1/2 - e^{-t} + e^{-2t}/2
        var y = TransferFunction.From(1 / ((S + 1) * (S + 2))).StepResponse(T);
        foreach (var t in new[] { 0.0, 0.5, 1.0, 3.0 })
        {
            Assert.InRange(At(y, t) - (0.5 - Math.Exp(-t) + 0.5 * Math.Exp(-2 * t)), -1e-12, 1e-12);
        }
    }

    [Fact]
    public void UnderdampedStepResponse()
    {
        // 5/(s(s^2+2s+5)): poles -1 +- 2i; y = 1 - e^{-t}(cos 2t + sin(2t)/2)
        var y = TransferFunction.From(5 / (S * S + 2 * S + 5)).StepResponse(T);
        foreach (var t in new[] { 0.0, 0.5, 1.0, 2.5 })
        {
            Assert.InRange(At(y, t) - (1 - Math.Exp(-t) * (Math.Cos(2 * t) + Math.Sin(2 * t) / 2)), -1e-12, 1e-12);
        }
    }

    [Fact]
    public void ImpulseResponseIsTheDerivativeOfTheStepResponse()
    {
        var g = TransferFunction.From(1 / ((S + 1) * (S + 2)));
        var step = g.StepResponse(T);
        var impulse = g.ImpulseResponse(T);   // e^{-t} - e^{-2t}
        var derivative = DifferentialCalculus.Differentiate(step, T);
        foreach (var t in new[] { 0.0, 0.7, 2.0 })
        {
            Assert.InRange(At(impulse, t) - (Math.Exp(-t) - Math.Exp(-2 * t)), -1e-12, 1e-12);
            Assert.InRange(At(derivative, t) - At(impulse, t), -1e-12, 1e-12);
        }
    }

    [Fact]
    public void LaplaceTransformOfTheStepResponseGivesBackGOverS()
    {
        var g = TransferFunction.From((S + 3) / (S * S + 3 * S + 2));
        var step = g.StepResponse(T);
        var back = Transforms.Laplace.Transform(step, T, S);
        // compare as numbers at s = 3: G(3)/3 = (6/20)/3 = 1/10
        Assert.Equal(new Rational(1, 10), back.Evaluate(S.Is(3)));
    }

    [Fact]
    public void ResponseToAnotherInput()
    {
        // input u = e^{-2t}, U = 1/(s+2); G = 1/(s+1): y = e^{-t} - e^{-2t}
        var y = TransferFunction.From(1 / (S + 1)).Response(1 / (S + 2), T);
        Assert.InRange(At(y, 1.0) - (Math.Exp(-1) - Math.Exp(-2)), -1e-12, 1e-12);
    }
}
