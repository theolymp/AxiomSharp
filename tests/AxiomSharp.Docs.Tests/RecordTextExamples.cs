using AxiomSharp.Languages;
using Xunit;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the printed form of results.</summary>
public class RecordTextExamples
{
    [Fact]
    public void ResultsAreReadable()
    {
        var x = Var.New();

        #region RecordText
        string solved = (x * x - 3 * x + 2).Solve(x).ToString();      // [2, 1] (Quadratic formula)

        var words = Regular.Parse("(0|10)*1?").ToAutomaton();         // no "11"
        string rule = words.Recurrence().ToString();                  // a(n) = a(n-1) + a(n-2) for n >= 2; a(0) = 1, a(1) = 2
        string g = words.GeneratingFunction().ToString();             // (1 + x) / (1 - x - x^2)
        string closed = words.ClosedForm()!.ToString();               // a(n) = (...) (...)^n + (...) (...)^n for n >= 0
        #endregion

        Assert.Equal("[2, 1] (Quadratic formula)", solved);
        Assert.Equal("a(n) = a(n-1) + a(n-2) for n >= 2; a(0) = 1, a(1) = 2", rule);
        Assert.Equal("(1 + x) / (1 - x - x^2)", g);
        Assert.StartsWith("a(n) = (", closed, StringComparison.Ordinal);
    }
}
