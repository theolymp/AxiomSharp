using AxiomSharp.Colors;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Color.Tests;

public class NotationTests
{
    private static Rational Q(int n, int d) => new(n, d);

    [Theory]
    [InlineData("#639", "#663399")]
    [InlineData("#6398", "#66339988")]
    [InlineData("#663399", "#663399")]
    [InlineData("#66339980", "#66339980")]
    [InlineData("RebeccaPurple", "rebeccapurple")]
    [InlineData("rgb(102 51 153)", "rgb(102 51 153)")]
    [InlineData("rgb(40%, 20%, 60%)", "rgb(102 51 153)")]
    [InlineData("rgba(102, 51, 153, 0.5)", "rgb(102 51 153 / 0.5)")]
    [InlineData("rgb(102 51 153 / 50%)", "rgb(102 51 153 / 0.5)")]
    [InlineData("hsl(270deg 50% 40%)", "hsl(270 50% 40%)")]
    [InlineData("hsl(0.75turn, 50%, 40%)", "hsl(270 50% 40%)")]
    [InlineData("hwb(-90 20 40)", "hwb(270 20% 40%)")]
    [InlineData("lab(50% 100% -100%)", "lab(50 125 -125)")]
    [InlineData("lch(50 100% 300grad)", "lch(50 150 270)")]
    [InlineData("oklab(50% 100% -50%)", "oklab(0.5 0.4 -0.2)")]
    [InlineData(" oklch( 1e-1 0 0 ) ", "oklch(0.1 0 0)")]
    public void ReadsAndWrites(string input, string output) => Assert.Equal(output, CssColor.Parse(input).ToString());

    [Fact]
    public void NumbersAreExact()
    {
        var c = CssColor.Parse("rgb(0.1 25.5 255)");
        Assert.Equal(Q(1, 2550), c.C1);
        Assert.Equal(Q(1, 10), c.C2);
        Assert.Equal((Rational)1, c.C3);
        Assert.Equal(Q(1, 3), CssColor.From(new Srgb<Rational>(0, 0, 0), Q(1, 3)).Alpha);
        Assert.Equal("rgb(0 0 0 / 0.333)", CssColor.From(new Srgb<Rational>(0, 0, 0), Q(1, 3)).ToString("rgb:3"));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("#12", 3)]
    [InlineData("#12g", 3)]
    [InlineData("purpel", 0)]
    [InlineData("rgb(1 2)", 7)]
    [InlineData("rgb(1, 2 3)", 9)]
    [InlineData("rgb(1 2, 3)", 7)]
    [InlineData("rgb(256 0 0)", 4)]
    [InlineData("rgb(1 2 3 / 2)", 12)]
    [InlineData("rgb(1 2 3) x", 11)]
    [InlineData("hsl(1rad 0% 0%)", 4)]
    [InlineData("lab(101 0 0)", 4)]
    [InlineData("oklch(0.5 -0.1 0)", 10)]
    [InlineData("cmyk(0 0 0 0)", 0)]
    [InlineData("rgb(none 0 0)", 4)]
    public void ErrorsNameThePosition(string input, int position)
    {
        var error = Assert.Throws<ColorFormatException>(() => CssColor.Parse(input));
        Assert.Equal(position, error.Position);
        Assert.False(CssColor.TryParse(input, out _));
    }

    [Fact]
    public void ConvertsBetweenNotations()
    {
        var c = CssColor.Parse("#663399");
        Assert.Equal("hsl(270 50% 40%)", c.ToString("hsl"));
        Assert.Equal("hwb(270 20% 40%)", c.ToString("hwb"));
        // through lab and back to the same eight bits
        foreach (var form in new[] { "lab", "lch", "oklab", "oklch" })
        {
            Assert.Equal("#663399", CssColor.Parse(c.ToString(form + ":12")).ToString("hex"));
        }

        Assert.Equal("#ffffff", CssColor.Parse("white").To(CssForm.Lab).ToString("hex"));
        Assert.Throws<InvalidOperationException>(() => CssColor.Parse("oklch(0.7 0.4 150)").ToString("hex"));
        Assert.Throws<FormatException>(() => c.ToString("xyz"));
    }

    [Fact]
    public void SpanInterfaces()
    {
        Span<char> buffer = stackalloc char[32];
        Assert.True(CssColor.Parse("#abc".AsSpan()).TryFormat(buffer, out var n));
        Assert.Equal("#aabbcc", buffer[..n].ToString());
        Assert.False(CssColor.Parse("#abc").TryFormat(buffer[..3], out _));
        Assert.Equal(148 + 0, NamedColors.All.Count);
    }
}
