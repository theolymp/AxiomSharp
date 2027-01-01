namespace AxiomSharp.Dynamics.Tests;

/// <summary>The values of the states are listed by name, not by the order of a hash table, and long roots are printed short.</summary>
public class TextOrderTests
{
    [Fact]
    public void FixedPointValuesAreListedByName()
    {
        VariableExpression b = Var.New("b"), a = Var.New("a"), d = Var.New("d"), c = Var.New("c");

        // every state has the single equilibrium 1
        var point = new DynamicalSystem((d, 1 - d), (b, 1 - b), (c, 1 - c), (a, 1 - a)).FixedPoints().Points.Single();

        Assert.Equal(["a", "b", "c", "d"], point.Values.Keys.Select(k => k.ToString()));
        Assert.StartsWith("a = 1, b = 1, c = 1, d = 1:", point.ToString(), StringComparison.Ordinal);
    }
}
