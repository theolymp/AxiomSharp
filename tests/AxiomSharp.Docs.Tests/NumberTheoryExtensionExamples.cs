using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/number-theory.md.</summary>
public class NumberTheoryExtensionExamples
{
    [Fact]
    public void ModularRoots()
    {
        #region ModularRoots
        var cube = ModularArithmetic.ModularRoots(1, 3, 7);        // 1, 2, 4
        var square = ModularArithmetic.ModularRoots(1, 2, 24);     // 1, 5, 7, 11, 13, 17, 19, 23
        #endregion

        Assert.Equal([1, 2, 4], cube);
        Assert.Equal(8, square.Count);
    }

    [Fact]
    public void SumsOfSquaresSample()
    {
        #region SumsOfSquaresSample
        var count = SumsOfSquares.R2(25);              // 12
        var two = SumsOfSquares.TwoSquares(25);        // (4, 3)
        var three = SumsOfSquares.ThreeSquares(7);     // null: 7 has the form 4^a (8b + 7)
        var four = SumsOfSquares.FourSquares(7);       // (2, 1, 1, 1)
        #endregion

        Assert.Equal(12, count);
        Assert.Equal((4, 3), ((int)two!.Value.A, (int)two.Value.B));
        Assert.Null(three);
        Assert.NotNull(four);
    }

    [Fact]
    public void QuadraticForms()
    {
        #region QuadraticForms
        var form = new BinaryQuadraticForm(195, 751, 723);
        var (reduced, matrix) = form.Reduce();                        // equal to form.Apply(matrix), determinant 1
        var group = BinaryQuadraticForm.ClassGroupOf(-84);            // class number 4, Z/2 x Z/2
        var point = new BinaryQuadraticForm(1, 0, 1).Represent(13);   // x^2 + y^2 = 13
        #endregion

        Assert.Equal(reduced, form.Apply(matrix));
        Assert.Equal([2L, 2L], group.Invariants);
        Assert.Equal(13, (int)(point!.Value.X * point.Value.X + point.Value.Y * point.Value.Y));
    }

    [Fact]
    public void Lattices()
    {
        #region Lattices
        var lattice = LatticeReduction.Lll([[201, 37], [1648, 297]]);      // rows (1, 32), (40, 1)
        // 1 + 1/3 - 4/3 = 0 is verified exactly, so IsExact is true
        var relation = LatticeReduction.FindIntegerRelation([1, new Rational(1, 3), new Rational(4, 3)], 12);
        #endregion

        Assert.Equal(1279, (int)Rational.Abs(lattice.Basis[0][0] * lattice.Basis[1][1] - lattice.Basis[0][1] * lattice.Basis[1][0]).Numerator);
        Assert.True(relation!.IsExact);
    }

    [Fact]
    public void DirichletCharacters()
    {
        #region DirichletCharacters
        var group = new DirichletGroup(5);
        var chi = group[1];                     // order 4, primitive
        var value = chi[2];                     // a 4th root of unity
        var tau = chi.GaussSum();               // |tau|^2 = 5 exactly
        #endregion

        Assert.Equal(CyclotomicNumber.One, value * value * value * value);
        Assert.Equal(CyclotomicNumber.Of(5), tau.AbsSquared);
    }

    [Fact]
    public void PAdics()
    {
        #region PAdics
        var root = PAdicNumber.Of(2, 7, 10).Sqrt();                  // sqrt 2 in Q_7
        var roots = PAdicNumber.Roots([1, 0, 1], 5);                 // the two square roots of -1 in Q_5
        var symbol = TernaryForms.HilbertSymbol(2, 5, 5);            // -1
        var solution = TernaryForms.Solve(1, 1, 2);                  // x^2 + y^2 = 2 z^2
        var none = TernaryForms.Solve(1, 1, 3);                      // only the zero solution
        #endregion

        Assert.True((root! * root!).Agrees(PAdicNumber.Of(2, 7, 10)));
        Assert.Equal(2, roots.Count);
        Assert.Equal(-1, symbol);
        Assert.NotNull(solution);
        Assert.Null(none);
    }

    [Fact]
    public void RepresentationSamples()
    {
        #region RepresentationSamples
        var farey = Representations.FareySequence(3);                      // 0, 1/3, 1/2, 2/3, 1
        var path = Representations.SternBrocotPath(new Rational(5, 7));    // "LRRL"
        var egypt = Representations.EgyptianFraction(new Rational(5, 6));  // 1/2 + 1/3
        var fib = Representations.Zeckendorf(100);                         // 89 + 8 + 3
        var largest = Representations.FrobeniusNumber(6, 9, 20);           // 43
        #endregion

        Assert.Equal(5, farey.Count);
        Assert.Equal("LRRL", path);
        Assert.Equal([2, 3], egypt);
        Assert.Equal([89, 8, 3], fib);
        Assert.Equal((BigInteger)43, largest);
    }
}
