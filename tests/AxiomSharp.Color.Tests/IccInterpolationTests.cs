using System.Collections.Immutable;
using AxiomSharp.Colors;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Color.Tests;

public class IccInterpolationTests
{
    private static Rational Q(long n, long d = 1) => new(n, d);

    // a table of 0 and 1 (as codes) with one output, from the corners of a 2-grid, first input slowest
    private static IccColorTable Corners(int inputs, Func<int[], bool> one)
    {
        var values = new ushort[1 << inputs];
        for (var i = 0; i < values.Length; i++)
        {
            var bits = Enumerable.Range(0, inputs).Select(d => (i >> (inputs - 1 - d)) & 1).ToArray();
            values[i] = one(bits) ? (ushort)65535 : (ushort)0;
        }

        return new([.. Enumerable.Repeat(2, inputs)], 1, [.. values]);
    }

    private static T At<T>(IccColorTable table, IccInterpolation method, params T[] input)
        where T : struct, System.Numerics.INumber<T>
    {
        var output = new T[table.Outputs];
        table.Interpolate<T>(input, output, method);
        return output[0];
    }

    [Fact]
    public void ProductOfTheInputsSeparatesTheMethods()
    {
        // one only at (1,1,1): multilinear gives x y z, tetrahedral the smallest input
        var table = Corners(3, b => b.All(v => v == 1));
        foreach (var (x, y, z) in new[] { (Q(1, 2), Q(1, 3), Q(1, 5)), (Q(1, 5), Q(1, 2), Q(1, 3)), (Q(1, 3), Q(1, 5), Q(1, 2)) })
        {
            Assert.Equal(Q(1, 30), At(table, IccInterpolation.Multilinear, x, y, z));
            Assert.Equal(Q(1, 5), At(table, IccInterpolation.Tetrahedral, x, y, z));
            Assert.Equal(Q(1, 5), At(table, IccInterpolation.Automatic, x, y, z));
        }
    }

    [Fact]
    public void EveryTetrahedronIsChosenByTheOrderOfTheFractions()
    {
        // one where x = 1: the result is x in all six tetrahedra, and the same for y and z
        double[] values = [0.1, 0.4, 0.8];
        for (var axis = 0; axis < 3; axis++)
        {
            var a = axis;
            var table = Corners(3, b => b[a] == 1);
            foreach (var p in new[] { (0, 1, 2), (0, 2, 1), (1, 0, 2), (1, 2, 0), (2, 0, 1), (2, 1, 0) })
            {
                double[] input = [values[p.Item1], values[p.Item2], values[p.Item3]];
                Assert.Equal(input[axis], At(table, IccInterpolation.Tetrahedral, input), 1e-15);
                Assert.Equal(input[axis], At(table, IccInterpolation.Multilinear, input), 1e-15);
            }
        }
    }

    [Fact]
    public void FourInputsAreTetrahedralAlongTheFourth()
    {
        // one only at (1,1,1,1): the smallest of the first three times K
        var table = Corners(4, b => b.All(v => v == 1));
        Assert.Equal(Q(1, 5) * Q(3, 4), At(table, IccInterpolation.Tetrahedral, Q(1, 2), Q(1, 3), Q(1, 5), Q(3, 4)));
        Assert.Equal(Q(3, 120), At(table, IccInterpolation.Multilinear, Q(1, 2), Q(1, 3), Q(1, 5), Q(3, 4)));
        Assert.Equal(Q(1, 5), At(table, IccInterpolation.Automatic, Q(1, 2), Q(1, 3), Q(1, 5), Q(1)));
    }

    [Fact]
    public void NodesEdgesAndOutsideValues()
    {
        // 3 grid points, one input: 0, 100, 65535
        var line = new IccColorTable([3], 1, [0, 100, 65535]);
        Assert.Equal(Q(100, 65535), At(line, IccInterpolation.Automatic, Q(1, 2)));
        Assert.Equal(Q(50, 65535), At(line, IccInterpolation.Automatic, Q(1, 4)));
        Assert.Equal(Q(65635, 131070), At(line, IccInterpolation.Automatic, Q(3, 4)));
        Assert.Equal(Q(1), At(line, IccInterpolation.Automatic, Q(1)));
        Assert.Equal(Q(1), At(line, IccInterpolation.Automatic, Q(7)));
        Assert.Equal(Q(0), At(line, IccInterpolation.Automatic, Q(-7)));
        Assert.Equal(50 / 65535.0, At(line, IccInterpolation.Multilinear, 0.25), 1e-15);
        Assert.True(Math.Abs(At(line, IccInterpolation.Multilinear, 0.25m) - (50m / 65535)) < 1e-20m);

        // 2 x 3 grid with two outputs, first input slowest
        var table = new IccColorTable([2, 3], 2, [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]);
        var output = new Rational[2];
        table.Interpolate<Rational>([Q(1), Q(1, 2)], output);
        Assert.Equal([Q(8, 65535), Q(9, 65535)], output);
        table.Interpolate<Rational>([Q(1, 2), Q(3, 4)], output);
        // columns 1 and 2 give codes 2,4 and 8,10 for the first output
        Assert.Equal([Q(6, 65535), Q(7, 65535)], output);
    }

    [Fact]
    public void FifteenInputsAndWrongCalls()
    {
        var wide = Corners(15, b => b[14] == 1);
        var input = new double[15];
        input[14] = 0.25;
        Assert.Equal(0.25, At(wide, IccInterpolation.Automatic, input), 1e-15);
        Assert.Throws<NotSupportedException>(() => At(wide, IccInterpolation.Tetrahedral, input));
        Assert.Throws<ArgumentException>(() => At(wide, IccInterpolation.Automatic, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => At(wide, (IccInterpolation)9, input));
        Assert.Throws<ArgumentOutOfRangeException>(() => At(wide, IccInterpolation.Automatic, [.. Enumerable.Repeat(double.NaN, 15)]));
        Assert.Throws<NotSupportedException>(() => At(Corners(1, _ => true), IccInterpolation.Automatic, 1));
    }

    [Fact]
    public void TheStagesOfATagRunInTheirOrder()
    {
        var half = new IccTableCurve(0, 32768);
        var table = new IccColorTable([2], 1, [0, 65535]);
        var lut = new IccLut16Data([half], table, [half]);
        var output = new Rational[1];
        lut.Evaluate<Rational>([Q(1)], output);
        // the value is 32768/65535 after the first curve, unchanged by the table, then scaled by the same factor
        Assert.Equal(Q(32768, 65535) * Q(32768, 65535), output[0]);

        // mBA: B curves, matrix with offset, M curves; the matrix halves and adds 1/4, the clip comes before the M curves
        var square = new IccGammaCurve(2);
        var id = IccCurve.Identity;
        var matrix = new IccTableMatrix(ColorMatrix.FromRows(Q(1, 2), 0, 0, 0, 2, 0, 0, 0, 1), (Q(1, 4), 0, -1));
        var staged = new IccLutBToAData([id, id, square], matrix: matrix, mCurves: [square, id, id]);
        var three = new Rational[3];
        staged.Evaluate<Rational>([Q(1, 2), Q(3, 4), Q(1, 2)], three);
        Assert.Equal([Q(1, 4), Q(1), Q(0)], three);
        var doubles = new double[3];
        staged.Evaluate<double>([0.5, 0.75, 0.5], doubles);
        Assert.Equal(0.25, doubles[0], 1e-15);
        Assert.Equal(1.0, doubles[1], 1e-15);

        // mAB runs the other way round: M curves first, then the matrix, then the B curves
        var back = new IccLutAToBData([id, id, square], matrix: matrix, mCurves: [square, id, id]);
        back.Evaluate<Rational>([Q(1, 2), Q(1, 4), Q(1)], three);
        Assert.Equal([Q(3, 8), Q(1, 2), Q(0)], three);
    }
}
