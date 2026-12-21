using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    /// <summary>The Routh test of the denominator (the system is BIBO stable exactly when no pole is on or right of the imaginary axis).</summary>
    public RouthResult RouthArray() => Control.Routh.Analyze(Denominator);

    /// <summary>Whether all poles lie in the open left half plane (exact, by the Routh–Hurwitz criterion).</summary>
    public bool IsStable => RouthArray().IsStable;

    /// <summary>
    /// The gains $K$ for which the unity negative feedback loop of $K\,G(s)$ is stable: the stability range of $D(s) + K\,N(s)$.
    /// For $G = 1/(s^3 + 3s^2 + 2s)$ this is $0 &lt; K &lt; 6$.
    /// </summary>
    public IntervalSet StableGainRange()
    {
        int n = Math.Max(Numerator.Degree, Denominator.Degree);
        var c = Enumerable.Range(0, n + 1).Select(i => Polynomial.Of(Denominator[i], Numerator[i])).ToArray();
        Steps.AddFormula("Characteristic polynomial of the loop", $"D(s) + K\\,N(s) = {Denominator.ToLatex("s")} + K\\,\\left({Numerator.ToLatex("s")}\\right)");
        return Control.Routh.StabilityRange(c);
    }
}
