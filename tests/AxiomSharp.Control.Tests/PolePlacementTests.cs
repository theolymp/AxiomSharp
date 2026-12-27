using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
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

    private static Rational NormSquared(Matrix f)
    {
        var sum = Rational.Zero;
        for (int i = 0; i < f.Rows; i++)
        {
            for (int j = 0; j < f.Columns; j++)
            {
                var v = f[i, j].Evaluate(new Dictionary<string, Rational>());
                sum += v * v;
            }
        }

        return sum;
    }

    [Theory]
    // For A = a I and B = I the closed loop is a I - F, so F has the eigenvalues a - p. Schur's inequality bounds the squared Frobenius norm
    // of F from below by the sum of their squared moduli, attained by a normal F.
    [InlineData("[[0,0],[0,0]]", -1, -2, 5)]     // eigenvalues 1, 2
    [InlineData("[[0,0],[0,0]]", -1, -1, 2)]     // eigenvalues 1, 1: the semisimple F = I
    [InlineData("[[1,0],[0,1]]", 1, -1, 4)]      // eigenvalues 0, 2: a requested pole is an open-loop eigenvalue
    public void SmallNormReachesTheSchurBound(string a, int first, int second, int bound)
    {
        var plant = new StateSpace(M(a), M("[[1,0],[0,1]]"), M("[[1,0]]"));
        var f = plant.PlacePoles([first, second], PlacementGain.SmallNorm);
        Assert.Equal(Polynomial.Of(-first, 1) * Polynomial.Of(-second, 1), plant.ClosedLoop(f).CharacteristicPolynomial);
        var norm = NormSquared(f);
        Assert.InRange(norm.ToDouble(), bound - 1e-9, bound * 1.01);
    }

    [Fact]
    public void SmallNormWithAComplexPair()
    {
        // F has the eigenvalues 1 -+ i, so the bound is 2 + 2 = 4
        var plant = new StateSpace(M("[[0,0],[0,0]]"), M("[[1,0],[0,1]]"), M("[[1,0]]"));
        var f = plant.PlacePoles([DesiredPole.Pair(-1, 1)], PlacementGain.SmallNorm);
        Assert.Equal(Polynomial.Of(2, 2, 1), plant.ClosedLoop(f).CharacteristicPolynomial);
        Assert.InRange(NormSquared(f).ToDouble(), 4 - 1e-9, 4.04);
    }

    [Fact]
    public void SmallNormIsNeverLargerThanTheDirectGain()
    {
        var plant = new StateSpace(M("[[0,1,0,0],[0,0,1,0],[1,2,3,1],[0,0,1,1]]"), M("[[0,0],[1,0],[0,0],[0,1]]"), M("[[1,0,0,0]]"));
        DesiredPole[] poles = [-1, -2, DesiredPole.Pair(-3, 1)];
        var direct = plant.PlacePoles(poles);
        var small = plant.PlacePoles(poles, PlacementGain.SmallNorm);
        // (s + 1)(s + 2)(s^2 + 6s + 10)
        var phi = Polynomial.Of(2, 3, 1) * Polynomial.Of(10, 6, 1);
        Assert.Equal(phi, plant.ClosedLoop(small).CharacteristicPolynomial);
        Assert.True(NormSquared(small) < NormSquared(direct));
        Assert.Equal(direct.ToString(), plant.PlacePoles(poles, PlacementGain.Direct).ToString());
    }

    [Fact]
    public void SmallNormForTheObserverByDuality()
    {
        var plant = new StateSpace(M("[[0,0],[0,0]]"), M("[[1],[1]]"), M("[[1,0],[0,1]]"));
        var l = plant.PlaceObserver([-1, -2], PlacementGain.SmallNorm);
        var closed = new StateSpace(plant.A - l * plant.C, plant.B, plant.C);
        Assert.Equal(Polynomial.Of(2, 3, 1), closed.CharacteristicPolynomial);
        Assert.InRange(NormSquared(l).ToDouble(), 5 - 1e-9, 5.05);
    }
}
