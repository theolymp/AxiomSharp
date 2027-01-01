using System.Xml.Linq;
using AxiomSharp.Languages;

namespace AxiomSharp.Languages.Tests;

public class DrawingTests
{
    private static FiniteAutomaton<char> Automaton()
    {
        var b = new AutomatonBuilder<char>('a', 'b');
        var (p, q) = (b.Add(name: "p<0>"), b.Add(accepting: true, name: "\"q\""));
        b.Start(p).On(p, q, 'a', 'b').On(q, p, 'a').On(q, q, 'b').Empty(p, q);
        return b.Build();
    }

    [Fact]
    public void DotMergesLabelsAndQuotes()
    {
        var dot = Automaton().ToDot();
        Assert.Contains("n0 -> n1 [label=\"a, b, ε\"]", dot);
        Assert.Contains("n1 [label=\"\\\"q\\\"\", shape=doublecircle]", dot);
        Assert.Contains("s0 -> n0", dot);
    }

    [Fact]
    public void SvgIsWellFormed()
    {
        XNamespace ns = "http://www.w3.org/2000/svg";
        var svg = XDocument.Parse(Automaton().ToSvg()).Root!;

        // two states and the inner ring of the accepting one
        Assert.Equal(3, svg.Elements(ns + "circle").Count());

        // three edges with labels, one start arrow
        Assert.Equal(4, svg.Elements(ns + "path").Count());
        Assert.Equal(["a, b, ε", "a", "b", "p<0>", "\"q\""], svg.Elements(ns + "text").Select(t => t.Value));
        Assert.NotNull(XDocument.Parse(Regular.Parse("a").ToAutomaton().Minimize().Automaton.ToSvg()));
        Assert.NotNull(XDocument.Parse(new AutomatonBuilder<char>().Build().ToSvg()));
    }

    [Fact]
    public void TooManyStatesForACircle()
        => Assert.Throws<StateLimitException>(() => Regular.Parse("a{50}").ToAutomaton().ToSvg());

    // an inline drawing must take the text colour of the page, or it is unreadable on a dark one
    [Fact]
    public void The_drawing_has_no_fixed_colour()
    {
        var svg = Automaton().ToSvg();

        Assert.DoesNotContain("black", svg, StringComparison.Ordinal);
        Assert.Equal("currentColor", XDocument.Parse(svg).Root!.Attribute("fill")?.Value);
    }
}
