using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class PolePlacementTests
{
    private static Matrix M(string s) => Matrix.Parse(s);

    [Fact]
    public void PlacesPolesWhenNoSingleDirectionIsControllable()
    {
        // A = I, B = I is controllable, but (I, Bk) is never controllable for any k: A Bk = Bk.
        var plant = new StateSpace(M("[[1,0],[0,1]]"), M("[[1,0],[0,1]]"), M("[[1,0]]"));
        var f = plant.PlacePoles([-1, -2]);
        // det(sI - A + BF) = (s + 1)(s + 2) = s^2 + 3s + 2
        Assert.Equal(Polynomial.Of(2, 3, 1), plant.ClosedLoop(f).CharacteristicPolynomial);
    }

    [Fact]
    public void PlacesTwelveStatesWithTwoInputs()
    {
        // two independent chains of six integrators: two Jordan blocks at 0, so no single input reaches all states
        const int n = 12;
        var a = string.Join(",", Enumerable.Range(0, n).Select(i =>
            "[" + string.Join(",", Enumerable.Range(0, n).Select(j => j == i + 1 && i != 5 ? "1" : "0")) + "]"));
        var b = string.Join(",", Enumerable.Range(0, n).Select(i => $"[{(i == 5 ? 1 : 0)},{(i == 11 ? 1 : 0)}]"));
        var c = "[" + string.Join(",", Enumerable.Range(0, n).Select(j => j == 0 ? "1" : "0")) + "]";
        var plant = new StateSpace(M($"[{a}]"), M($"[{b}]"), M($"[{c}]"));
        var poles = Enumerable.Range(1, n).Select(k => (DesiredPole)(-k)).ToArray();
        var f = plant.PlacePoles(poles);
        var phi = Polynomial.Of(1);
        for (int k = 1; k <= n; k++)
        {
            phi *= Polynomial.Of(k, 1);
        }

        Assert.Equal(phi, plant.ClosedLoop(f).CharacteristicPolynomial);
    }
}
