using System.Buffers.Binary;
using System.IO.Compression;
using AxiomSharp.Visualization;

namespace AxiomSharp.Docs.Tests;

/// <summary>Tests of the managed plotting geometry (ticks, clipping, marching squares, sampling, SVG/PNG writers).</summary>
public class VisualizationPlotTests
{
    private static readonly VariableExpression X = new("x");
    private static readonly VariableExpression Y = new("y");

    [Fact]
    public void NiceTicksSimpleRanges()
    {
        // [0, 10], 6 ticks: raw step 10/5 = 2 = 2 * 10^0
        var t = Ticks.Nice(0, 10, 6);
        Assert.Equal(new Rational(2), t.Step);
        Assert.Equal(6, t.Values.Length);
        // [0, 1], 5 ticks: raw step 0.25 = 2.5 * 10^-1 -> 5 * 10^-1
        var u = Ticks.Nice(0, 1, 5);
        Assert.Equal(new Rational(1, 2), u.Step);
        Assert.Equal(["0.0", "0.5", "1.0"], u.Labels.ToArray());
        // negative labels, and at most maxTicks ticks
        var v = Ticks.Nice(-0.03, 0.02, 6);   // raw 0.01 -> step 1/100
        Assert.Equal(new Rational(1, 100), v.Step);
        Assert.Equal("-0.03", v.Labels[0]);
        Assert.True(v.Values.Length <= 6);
        // NiceRange(0.3, 9.6, 6): raw 1.86 -> step 2, widened to [0, 10]
        Assert.Equal((0.0, 10.0), Ticks.NiceRange(0.3, 9.6, 6));
    }

    [Fact]
    public void ExactRationalOfDouble()
    {
        // the double nearest to 0.1 is 3602879701896397 / 2^55
        Assert.Equal(new Rational(3602879701896397, BigInteger.Pow(2, 55)), PlotGeometry.ExactRational(0.1));
        Assert.Equal(new Rational(-5, 2), PlotGeometry.ExactRational(-2.5));
        Assert.Equal(new Rational(BigInteger.Pow(2, 60)), PlotGeometry.ExactRational(Math.Pow(2, 60)));
    }

    [Fact]
    public void LiangBarskyClipping()
    {
        var unit = new PlotRect(0, 1, 0, 1);
        // P + t (Q - P) with P = (-1, 0.5), Q = (3, 0.5): x = 0 at t = 1/4, x = 1 at t = 1/2
        var s = PlotGeometry.ClipSegment(new(-1, 0.5), new(3, 0.5), unit);
        Assert.Equal((new PlotPoint(0, 0.5), new PlotPoint(1, 0.5)), s);
        Assert.Null(PlotGeometry.ClipSegment(new(2, 2), new(3, 5), unit));
        // a line that leaves and re-enters becomes two pieces
        var line = new Polyline([new(0.5, 0.5), new(1.5, 0.5), new(1.5, 0.25), new(0.5, 0.25)]);
        var pieces = PlotGeometry.Clip(line, unit);
        Assert.Equal(2, pieces.Length);
        Assert.Equal([new PlotPoint(0.5, 0.5), new PlotPoint(1, 0.5)], pieces[0].Points.ToArray());
        Assert.Equal([new PlotPoint(1, 0.25), new PlotPoint(0.5, 0.25)], pieces[1].Points.ToArray());
    }

    [Fact]
    public void MarchingSquaresIsExactForLinearFunctions()
    {
        // f = x + 2y is linear, so its linear interpolation along each edge is exact: every crossing satisfies x + 2y = 1
        var xs = Enumerable.Range(0, 9).Select(i => -2 + 0.5 * i).ToArray();
        var ys = xs;
        var v = new double[9, 9];
        for (int i = 0; i < 9; i++)
        {
            for (int j = 0; j < 9; j++)
            {
                v[i, j] = xs[i] + 2 * ys[j];
            }
        }

        var lines = MarchingSquares.Lines(v, xs, ys, 1);
        var line = Assert.Single(lines);
        Assert.False(line.IsClosed);
        Assert.All(line.Points, p => Assert.True(Math.Abs(p.X + 2 * p.Y - 1) < 1e-12));
        // the line runs from boundary to boundary: from (-2, 1.5) to (2, -0.5) (or reversed)
        var ends = new[] { line.Points[0], line.Points[^1] }.OrderBy(p => p.X).ToArray();
        Assert.Equal(new PlotPoint(-2, 1.5), ends[0]);
        Assert.Equal(new PlotPoint(2, -0.5), ends[1]);
    }

    [Fact]
    public void MarchingSquaresThroughGridPointsHasNoZeroLengthPieces()
    {
        // f = x - y on the integer grid 0..4: the level line f = 0 is the diagonal through the grid points (k, k)
        double[] xs = [0, 1, 2, 3, 4];
        var v = new double[5, 5];
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                v[i, j] = xs[i] - xs[j];
            }
        }

        var segments = MarchingSquares.Segments(v, xs, xs, 0);
        Assert.All(segments, s => Assert.NotEqual(s.Start, s.End));
        // one line from (0, 0) to (4, 4) through the five grid points
        var line = Assert.Single(MarchingSquares.Lines(v, xs, xs, 0));
        Assert.Equal(5, line.Points.Length);
        Assert.All(line.Points, p => Assert.Equal(p.X, p.Y));
        // a single grid point at the level (a peak touching c) gives no segment at all
        var peak = new double[3, 3];
        peak[1, 1] = 1;
        Assert.Empty(MarchingSquares.Segments(peak, [0, 1, 2], [0, 1, 2], 1));
    }

    [Fact]
    public void MarchingSquaresSaddleUsesCentreValue()
    {
        // corners of f = xy on [-1, 1]^2: f(-1,-1) = 1, f(1,-1) = -1, f(1,1) = 1, f(-1,1) = -1, centre mean 0
        double[] xs = [-1, 1], ys = [-1, 1];
        var v = new double[,] { { 1, -1 }, { -1, 1 } };     // v[i, j] = f(xs[i], ys[j])
        // level 1/2: centre 0 is low -> the two high corners are cut off separately.
        // Left edge: t = (0.5 - 1)/(-1 - 1) = 1/4 -> y = -0.5; bottom edge likewise x = -0.5.
        // Right edge: t = (0.5 + 1)/2 = 3/4 -> y = 0.5; top edge x = 0.5.
        var high = MarchingSquares.Segments(v, xs, ys, 0.5);
        Assert.Equal(2, high.Length);
        Assert.Contains(high, s => Same(s, new(-1, -0.5), new(-0.5, -1)));
        Assert.Contains(high, s => Same(s, new(1, 0.5), new(0.5, 1)));
        // level -1/2: centre 0 is high -> the low corners (1,-1) and (-1,1) are cut off
        var low = MarchingSquares.Segments(v, xs, ys, -0.5);
        Assert.Contains(low, s => Same(s, new(0.5, -1), new(1, -0.5)));
        Assert.Contains(low, s => Same(s, new(-1, 0.5), new(-0.5, 1)));

        static bool Same(ContourSegment s, PlotPoint a, PlotPoint b) => (s.Start == a && s.End == b) || (s.Start == b && s.End == a);
    }

    [Fact]
    public void ContoursOfTwoLevelsAndUndefinedCells()
    {
        // x^2 + y^2 = 1 and = 4 on [-3, 3]^2: two closed circles
        var set = MarchingSquares.Contours(X * X + Y * Y, X, Y, -3, 3, -3, 3, 31, 31, [1.0, 4.0]);
        Assert.All(set.Levels, l => Assert.True(Assert.Single(l.Lines).IsClosed));
        Assert.Equal((0.0, 18.0), set.ZRange);       // min at the origin (grid point), max 9 + 9 at the corners
        // ln(x) is undefined for x <= 0: those cells are skipped, the level line ln x = 0 (x = 1) is still found
        var ln = MarchingSquares.Contours(Expression.Log(X) + 0 * Y, X, Y, -1, 3, -1, 1, 21, 5, [0.0]);
        var line = Assert.Single(ln.Levels[0].Lines);
        Assert.All(line.Points, p => Assert.True(Math.Abs(p.X - 1) < 0.1));
    }

    [Fact]
    public void AutoRangeCutsOutliers()
    {
        // 1..100: quantiles v[4] = 5 and v[95] = 96 (q = 0.05), max - min = 99 < 5 * 91 -> full range
        var data = Enumerable.Range(1, 100).Select(i => (double)i).ToList();
        Assert.Equal((1.0, 100.0), CurveSampler.AutoRange(data));
        // plus an outlier 10^6 (101 values): quantiles v[5] = 6, v[95] = 96; 10^6 - 1 > 5 * 90 ->
        // [6 - 45, 96 + 45] intersected with [1, 10^6] = [1, 141]
        data.Add(1e6);
        Assert.Equal((1.0, 141.0), CurveSampler.AutoRange(data));
        Assert.Equal((2.0, 4.0), CurveSampler.AutoRange([3.0, 3.0]));
    }

    [Fact]
    public void HyperbolaPoleWithOppositeSigns()
    {
        var c = CurveSampler.SampleFunction(Expression.Constant(1) / X, X, -5, 5);
        var d = Assert.Single(c.Discontinuities);
        Assert.Equal(DiscontinuityKind.Pole, d.Kind);
        Assert.True(Math.Abs(d.Position) < 1e-9);
        Assert.Equal(2, c.Branches.Length);
        // the view is cut to the bulk of the values instead of +-80 (the largest samples next to 0)
        Assert.True(c.YRange.Max < 10 && c.YRange.Min > -10);
        // the left branch runs down to the lower view edge, the right one starts at the upper edge
        Assert.Equal(c.View.YMin, c.Branches[0].Points[^1].Y, 9);
        Assert.Equal(c.View.YMax, c.Branches[1].Points[0].Y, 9);
    }

    [Fact]
    public void EvenPoleWithoutSignChange()
    {
        // 1/x^2 does not change sign at 0; the pole is found as a far local maximum by ternary search
        var c = CurveSampler.SampleFunction(Expression.Constant(1) / (X * X), X, -1, 1);
        Assert.True(Math.Abs(Assert.Single(c.Poles)) < 1e-6);
        Assert.Equal(2, c.Branches.Length);
    }

    [Fact]
    public void SteepButContinuousIsNotSplit()
    {
        // x / (|x| + 1/1000) rises from about -1 to 1 within a few thousandths, but is continuous (slope 1000 at 0)
        var f = X / (Expression.Abs(X) + Expression.Constant(new Rational(1, 1000)));
        var c = CurveSampler.SampleFunction(f, X, -5, 5);
        Assert.Empty(c.Discontinuities);
        Assert.Single(c.Branches);
    }

    [Fact]
    public void RemovableHoleAndDomainBoundary()
    {
        // (x^2 - 1)/(x - 1) is x + 1 except at x = 1, which is sample 200 of 401 on [0, 2]
        var hole = CurveSampler.SampleFunction((X * X - 1) / (X - 1), X, 0, 2, new SamplingOptions { Points = 401 });
        var d = Assert.Single(hole.Discontinuities);
        Assert.Equal(DiscontinuityKind.Removable, d.Kind);
        Assert.Equal(1.0, d.Position);
        Assert.Single(hole.Branches);
        Assert.Equal(400, hole.DefinedCount);
        // sqrt(x) on [-1, 1]: undefined left of 0, one branch, no break reported (the curve starts at the domain edge)
        var root = CurveSampler.SampleFunction(Expression.Sqrt(X), X, -1, 1);
        Assert.Empty(root.Discontinuities);
        Assert.Single(root.Branches);
    }

    [Fact]
    public void SamplingReportsSteps()
    {
        var (curve, steps) = Steps.Capture(() => CurveSampler.SampleFunction(Expression.Tan(X), X, 0, 3));
        Assert.Single(curve.Poles);
        Assert.Contains(steps, s => s.Description.StartsWith("Pole"));
    }

    [Fact]
    public void PngRoundTrip()
    {
        var img = new RasterImage(7, 3, new Rgba(10, 20, 30));
        img[2, 1] = new Rgba(200, 100, 50, 255);
        var png = img.ToPng();
        // walk the chunks, check each CRC, collect IDAT
        int pos = 8;
        var idat = new MemoryStream();
        var types = new List<string>();
        while (pos < png.Length)
        {
            int len = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(pos));
            var type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            var data = png.AsSpan(pos + 8, len);
            var crc = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(pos + 8 + len));
            Assert.Equal(RasterImage.Crc32(png.AsSpan(pos + 4, 4), data), crc);
            if (type == "IHDR")
            {
                Assert.Equal(7, BinaryPrimitives.ReadInt32BigEndian(data));
                Assert.Equal(3, BinaryPrimitives.ReadInt32BigEndian(data[4..]));
            }
            if (type == "IDAT")
            {
                idat.Write(data);
            }

            types.Add(type);
            pos += 12 + len;
        }
        Assert.Equal(["IHDR", "IDAT", "IEND"], types);
        // CRC-32 check value of the ASCII string "123456789" is CBF43926
        Assert.Equal(0xCBF43926u, RasterImage.Crc32("123456789"u8));
        idat.Position = 0;
        using var z = new ZLibStream(idat, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        z.CopyTo(raw);
        var bytes = raw.ToArray();
        Assert.Equal(3 * (1 + 7 * 4), bytes.Length);       // filter byte + RGBA per pixel, per row
        int o = 1 * (1 + 28) + 1 + 2 * 4;                    // row 1, pixel 2
        Assert.Equal(new byte[] { 200, 100, 50, 255 }, bytes[o..(o + 4)]);
        Assert.Equal(new byte[] { 10, 20, 30, 255 }, bytes[1..5]);
    }

    [Fact]
    public void SkiaEngineUsesNewSamplingAndContours()
    {
        using var engine = new PlottingEngine(400, 300);
        var r = engine.PlotFunction(Expression.Constant(1) / X, X, -5, 5, 400, new PlotStyle { AutoScaleY = true });
        Assert.Equal(2, r.Metadata["Branches"]);
        Assert.True(r.YRange.Max < 10);
        using var contour = new PlottingEngine(300, 300);
        contour.PlotContour(X * X + Y * Y, X, Y, -2, 2, -2, 2, 30, 30, numContours: 4);
        var svg = contour.ExportToSVG();
        Assert.DoesNotContain("<circle", svg);
        Assert.True(svg.Split("<line").Length > 50);
        using var polar = new PlottingEngine(300, 300);
        var pr = polar.PlotPolar(Expression.Constant(2) + 0 * X, X, 0, 2 * Math.PI, 200);
        Assert.Equal(200, pr.PointCount);
        Assert.True(Math.Abs(pr.XRange.Max - 2) < 1e-9);
    }
}
