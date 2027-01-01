using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Chemistry.Tests;

public class SpeciesTests
{
    [Fact]
    public void SpeciesObjectsGiveTheSameResultsAsNames()
    {
        var mech = new Mechanism(("A -> B", 2), ("B -> C", 1));
        var (a, b, c) = mech;
        var t = Var.New();

        var byObject = mech.Solve(t, (a, 1), (c, 2));
        var byName = mech.Solve(t, ("A", 1), ("C", 2));
        Assert.Equal(byName["B"], byObject[b]);
        Assert.Equal(mech.Rates()["C"], mech.Rates()[c]);
        Assert.Same(a, mech["A"]);
        Assert.Equal(3, mech.Participants.Count);
    }

    [Fact]
    public void FormulaFindsTheSpecies()
    {
        var mech = new Mechanism(("2 H2O2 -> 2 H2O + O2", 1));
        ChemicalFormula water = "H2O";
        Assert.Equal("H2O", mech[water].Name);
    }

    [Fact]
    public void WrongSpeciesAreRefused()
    {
        var mech = new Mechanism(("A -> B", 2));
        var other = new Mechanism(("A -> B", 2));
        var (a, b) = mech;
        var (foreign, _) = other;

        Assert.StartsWith("A is a species of another mechanism.", Assert.Throws<ArgumentException>(() => mech.Solve(1, (foreign, 1))).Message);
        Assert.Throws<ArgumentException>(() => mech.Rates()[foreign]);
        Assert.Throws<ArgumentException>(() => mech.Solve(1, (a, 1), (a, 2)));
        Assert.Throws<ArgumentException>(() => mech["X"]);
        Assert.Throws<InvalidOperationException>(() => { var (p, q, r) = mech; });
        Assert.NotNull(b);
    }
}
