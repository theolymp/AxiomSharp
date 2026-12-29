using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Optimization;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class GameTheoryExamples
{
    [Fact]
    public void Games()
    {
        #region GameTheory
        var game = GameTheory.SolveMatrixGame(new Rational[,] { { 2, -1 }, { -1, 1 } });   // value 1/5, both play (2/5, 3/5)
        var nash = GameTheory.NashEquilibria(
            new Rational[,] { { 2, 0 }, { 0, 1 } },
            new Rational[,] { { 1, 0 }, { 0, 2 } });                                      // two pure and one mixed equilibrium
        var shares = GameTheory.ShapleyValue(3, s => s.Contains(0) && s.Count > 1 ? 1 : 0); // 2/3, 1/6, 1/6
        #endregion

        Assert.Equal(new Rational(1, 5), game.Value);
        Assert.Equal(new Rational(2, 5), game.Row[0]);
        Assert.Equal(3, nash.Equilibria.Length);
        Assert.Equal(new Rational(2, 3), shares[0]);
    }
}
