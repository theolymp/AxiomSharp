using AxiomSharp.Visualization;

namespace AxiomSharp.Docs.Tests;

/// <summary>Bitmap font text and anti-aliased lines of the managed <see cref="RasterImage"/>.</summary>
public class VisualizationRasterTests
{
    private static readonly Rgba Black = new(0, 0, 0);
    private static readonly Rgba White = new(255, 255, 255);

    private static int CountNonWhite(RasterImage img)
    {
        int n = 0;
        for (int y = 0; y < img.Height; y++)
        {
            for (int x = 0; x < img.Width; x++)
            {
                if (img[x, y] != White)
                {
                    n++;
                }
            }
        }

        return n;
    }

    [Fact]
    public void BitmapFont_GlyphBits()
    {
        // '1' = columns 0x00, 0x42, 0x7F, 0x40, 0x00: the stem is column 2, rows 0..6
        for (int row = 0; row < 7; row++)
        {
            Assert.True(BitmapFont.IsSet('1', 2, row));
        }

        Assert.True(BitmapFont.IsSet('1', 1, 1));                 // 0x42 has bits 1 and 6
        Assert.False(BitmapFont.IsSet('1', 0, 3));
        // '-' is the middle row 3 in all five columns
        for (int col = 0; col < 5; col++) { Assert.True(BitmapFont.IsSet('-', col, 3)); Assert.False(BitmapFont.IsSet('-', col, 2)); }
        Assert.Equal(6 * 3 - 1, BitmapFont.MeasureWidth("abc"));
        Assert.Equal(2 * (6 * 3 - 1), BitmapFont.MeasureWidth("abc", 2));
    }

    [Fact]
    public void BitmapFont_GreekLettersAndSymbols()
    {
        // pi: row 2 is the full bar, the legs are columns 1 and 3 in rows 3..6
        Assert.True(BitmapFont.HasGlyph('π'));
        for (int col = 0; col < 5; col++)
        {
            Assert.True(BitmapFont.IsSet('π', col, 2));
        }

        for (int row = 3; row < 7; row++) { Assert.True(BitmapFont.IsSet('π', 1, row)); Assert.True(BitmapFont.IsSet('π', 3, row)); }
        Assert.False(BitmapFont.IsSet('π', 0, 0));
        // Sigma: top and bottom rows full, the diagonal point (2, 3) in the middle
        for (int col = 0; col < 5; col++) { Assert.True(BitmapFont.IsSet('Σ', col, 0)); Assert.True(BitmapFont.IsSet('Σ', col, 6)); }
        Assert.True(BitmapFont.IsSet('Σ', 2, 3));
        // every Greek letter has its own glyph, distinct from '?'
        foreach (var c in "αβγδεζηθικλμνξοπρστυφχψωΓΔΘΛΞΠΣΦΨΩΑΒΕΗ°±√∞≤≥≠≈²³")
        {
            Assert.True(BitmapFont.HasGlyph(c), c.ToString());
            bool differs = false;
            for (int col = 0; col < 5; col++)
            {
                for (int row = 0; row < 7; row++)
                {
                    differs |= BitmapFont.IsSet('?', col, row) != BitmapFont.IsSet(c, col, row);
                }
            }

            Assert.True(differs, c.ToString());
        }
        // Greek capitals that look like Latin ones use the Latin glyph
        for (int col = 0; col < 5; col++)
        {
            for (int row = 0; row < 7; row++)
            {
                Assert.Equal(BitmapFont.IsSet('A', col, row), BitmapFont.IsSet('Α', col, row));
            }
        }
    }

    [Fact]
    public void BitmapFont_UnknownCharactersAreQuestionMarks()
    {
        // currency signs, arrows, set and logic symbols now have glyphs; a character outside the font (here CJK) is drawn as '?'
        foreach (var c in "€£→←↑↓⇒⇔∑∫∂∇∈∪∩∀∃¬∧∨ℝ")
        {
            Assert.True(BitmapFont.HasGlyph(c));
            Assert.Contains(Enumerable.Range(0, 35), k => BitmapFont.IsSet(c, k % 5, k / 5) != BitmapFont.IsSet('?', k % 5, k / 5));
        }
        // the right arrow has its full middle row set
        Assert.All(Enumerable.Range(0, 5), col => Assert.True(BitmapFont.IsSet('→', col, 3)));
        for (int col = 0; col < 5; col++)
        {
            for (int row = 0; row < 7; row++)
            {
                Assert.Equal(BitmapFont.IsSet('?', col, row), BitmapFont.IsSet('漢', col, row));
            }
        }

        Assert.False(BitmapFont.HasGlyph('漢'));
        // the minus sign U+2212 is drawn like '-'
        Assert.True(BitmapFont.HasGlyph('−'));
        Assert.True(BitmapFont.IsSet('−', 0, 3));
    }

    [Fact]
    public void DrawText_SetsExactlyTheGlyphPixels()
    {
        // '1' has 1 + 7 + 1 + 1 = 10 set pixels (0x42 = 2 bits, 0x7F = 7, 0x40 = 1); at scale 2 each becomes 4 pixels
        var img = new RasterImage(20, 20);
        img.DrawText("1", 2, 2, Black);
        Assert.Equal(10, CountNonWhite(img));
        Assert.Equal(Black, img[2 + 2, 2 + 0]);                    // top of the stem
        var big = new RasterImage(30, 30);
        big.DrawText("1", 2, 2, Black, scale: 2);
        Assert.Equal(40, CountNonWhite(big));

        // vertical: font row r goes to x + r, font column c (along the text) to y - c
        var v = new RasterImage(20, 20);
        v.DrawText("-", 5, 15, Black, vertical: true);
        for (int c = 0; c < 5; c++)
        {
            Assert.Equal(Black, v[5 + 3, 15 - c]);
        }

        Assert.Equal(5, CountNonWhite(v));
    }

    [Fact]
    public void DrawLineSmooth_CoverageOfHorizontalLines()
    {
        // through pixel centres (y = 5): the row is solid (coverage 1/2 + 1/2 - 0 = 1), the neighbours have distance 1 -> 0
        var a = new RasterImage(30, 12);
        a.DrawLineSmooth(2, 5, 25, 5, Black);
        Assert.Equal(Black, a[10, 5]);
        Assert.Equal(White, a[10, 4]);
        Assert.Equal(White, a[10, 6]);
        // halfway between rows (y = 5.5): both rows get coverage 1 - 1/2 = 1/2, i.e. 255 / 2 rounded
        var b = new RasterImage(30, 12);
        b.DrawLineSmooth(2, 5.5, 25, 5.5, Black);
        Assert.InRange(b[10, 5].R, (byte)127, (byte)128);
        Assert.InRange(b[10, 6].R, (byte)127, (byte)128);
        Assert.Equal(White, b[10, 4]);
    }

    [Fact]
    public void DrawLineSmooth_InkIsProportionalToLength()
    {
        // total darkness of a width-1 diagonal line of length L is about L (box-filter coverage integrates to the area)
        var img = new RasterImage(60, 60);
        img.DrawLineSmooth(5, 7, 45, 37, Black);              // length sqrt(40^2 + 30^2) = 50
        double ink = 0;
        for (int y = 0; y < 60; y++)
        {
            for (int x = 0; x < 60; x++)
            {
                ink += (255 - img[x, y].R) / 255.0;
            }
        }

        Assert.InRange(ink, 45, 58);
    }

    [Fact]
    public void DrawLineSmooth_Dashes()
    {
        // dash 4: pixels 0..3 along the line drawn, 4..7 left out, ...
        var img = new RasterImage(40, 5);
        img.DrawLineSmooth(0, 2, 39, 2, Black, 1, dash: 4);
        Assert.Equal(Black, img[1, 2]);
        Assert.Equal(White, img[5, 2]);
        Assert.Equal(Black, img[9, 2]);
    }

    [Fact]
    public void SvgPlotRaster_DrawsTextOnlyWhenEnabled()
    {
        var x = Expression.Variable("x");
        var plot = new SvgPlot(320, 240) { Title = "Parabola" };
        plot.AddFunction(x * x, x, -2, 2);
        var withText = plot.ToRaster();
        plot.RasterText = false;
        var withoutText = plot.ToRaster();
        // the title band (y = 10 ... 23 at scale 2) is empty without text and contains glyph pixels with text
        int Ink(RasterImage img)
        {
            int n = 0;
            for (int yy = 10; yy < 24; yy++)
            {
                for (int xx = 0; xx < img.Width; xx++)
                {
                    if (img[xx, yy] != White)
                    {
                        n++;
                    }
                }
            }

            return n;
        }
        Assert.Equal(0, Ink(withoutText));
        Assert.True(Ink(withText) > 50);
    }
}
