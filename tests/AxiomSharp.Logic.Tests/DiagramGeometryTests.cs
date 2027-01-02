using System.Globalization;
using System.Xml.Linq;
using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

public class DiagramGeometryTests
{
    private enum Lamp { Red, RedAmber, Green, Amber, Blinking }

    private enum Signal { Tick, Fault }

    private readonly record struct Box(double Left, double Top, double Right, double Bottom)
    {
        public bool Overlaps(Box o) => Left < o.Right && o.Left < Right && Top < o.Bottom && o.Top < Bottom;

        public bool Contains((double X, double Y) p) => p.X > Left && p.X < Right && p.Y > Top && p.Y < Bottom;

        public bool MeetsCircle(double x, double y, double r)
        {
            double dx = x - Math.Clamp(x, Left, Right), dy = y - Math.Clamp(y, Top, Bottom);
            return (dx * dx) + (dy * dy) < r * r;
        }
    }

    private static double Number(XElement e, string name) => double.Parse((string)e.Attribute(name)!, CultureInfo.InvariantCulture);

    private static IEnumerable<XElement> All(XDocument svg, string name) => svg.Descendants().Where(e => e.Name.LocalName == name);

    // points along a path of the commands M, L, Q and C with absolute coordinates
    private static List<(double X, double Y)> Points(string d)
    {
        var points = new List<(double X, double Y)>();
        var at = (X: 0.0, Y: 0.0);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(d, "([MLQC])([^MLQC]*)"))
        {
            var v = m.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            var c = new List<(double X, double Y)> { at };
            for (int i = 0; i < v.Length; i += 2)
            {
                c.Add((v[i], v[i + 1]));
            }

            at = c[^1];
            if (m.Groups[1].Value == "M")
            {
                continue;
            }

            for (int i = 0; i <= 200; i++)
            {
                double t = i / 200.0;
                var w = c.ToArray();
                for (int level = w.Length - 1; level > 0; level--)
                {
                    for (int k = 0; k < level; k++)
                    {
                        w[k] = (w[k].X + (t * (w[k + 1].X - w[k].X)), w[k].Y + (t * (w[k + 1].Y - w[k].Y)));
                    }
                }

                points.Add(w[0]);
            }
        }

        return points;
    }

    private static void LabelsAreClear(string text)
    {
        var svg = XDocument.Parse(text);
        var labels = All(svg, "rect").Where(e => (string?)e.Attribute("class") == "label")
            .Select(e => (Edge: (int)e.Attribute("data-edge")!, White: (string)e.Attribute("fill")! == "#fff",
                Area: new Box(Number(e, "x"), Number(e, "y"), Number(e, "x") + Number(e, "width"), Number(e, "y") + Number(e, "height"))))
            .ToList();
        var circles = All(svg, "circle").Select(e => (X: Number(e, "cx"), Y: Number(e, "cy"), R: Number(e, "r"))).ToList();
        var edges = All(svg, "path").Where(e => (string?)e.Attribute("class") == "edge")
            .Select(e => (Edge: (int)e.Attribute("data-edge")!, Line: Points((string)e.Attribute("d")!))).ToList();
        labels.Should().HaveCount(edges.Count);
        var view = ((string)svg.Root!.Attribute("viewBox")!).Split(' ').Select(t => double.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        foreach (var label in labels)
        {
            labels.Where(o => o.Edge != label.Edge && o.Area.Overlaps(label.Area)).Should().BeEmpty("labels must not cover each other");
            circles.Where(c => label.Area.MeetsCircle(c.X, c.Y, c.R)).Should().BeEmpty("labels must stay off the states");
            if (!label.White)
            {
                edges.Where(e => e.Edge != label.Edge && e.Line.Any(label.Area.Contains)).Should().BeEmpty("a label on a foreign arrow needs a white ground");
            }

            label.Area.Left.Should().BeGreaterThan(view[0]);
            label.Area.Right.Should().BeLessThan(view[0] + view[2]);
            label.Area.Top.Should().BeGreaterThan(view[1]);
            label.Area.Bottom.Should().BeLessThan(view[1] + view[3]);
        }
    }

    [Fact]
    public void LabelsOfATrafficLightAreClear()
    {
        var transitions = new List<(Lamp, Signal, Lamp, int)>();
        foreach (var state in Enum.GetValues<Lamp>())
        {
            var tick = state switch { Lamp.Amber => Lamp.Red, Lamp.Blinking => Lamp.Blinking, _ => state + 1 };
            transitions.Add((state, Signal.Tick, tick, state == Lamp.Blinking ? 2 : 0));
            transitions.Add((state, Signal.Fault, state == Lamp.Blinking ? Lamp.Red : Lamp.Blinking, state == Lamp.Blinking ? 1 : 2));
        }

        var svg = StateMachine.Mealy(Lamp.Red, [.. transitions]).ToSvg();

        LabelsAreClear(svg);
        // five states leave room for every label beside the foreign arrows
        svg.Should().NotContain("fill=\"#fff\"");
    }

    [Fact]
    public void LabelsOfRandomMachinesAreClear()
    {
        var random = new Random(121);
        for (int states = 2; states <= 8; states++)
        {
            for (int round = 0; round < 4; round++)
            {
                int inputs = 1 + (round % 3);
                var table = new List<(int, int, int, int)>();
                for (int s = 0; s < states; s++)
                {
                    for (int i = 0; i < inputs; i++)
                    {
                        table.Add((s, i, random.Next(states), random.Next(2)));
                    }
                }

                var machine = StateMachine.Mealy(0, [.. table]);
                var svg = machine.ToSvg();

                LabelsAreClear(svg);
                machine.ToSvg().Should().Be(svg, "the layout is deterministic");
            }
        }
    }

    private static void ArrowsPassBesideNodes(string text)
    {
        var svg = XDocument.Parse(text);
        var nodes = All(svg, "circle").Concat(All(svg, "rect")).Select(e => (Id: (int)e.Attribute("data-node")!,
            Circle: e.Name.LocalName == "circle", Element: e)).ToList();
        foreach (var path in All(svg, "path").Where(e => e.Attribute("data-from") is not null))
        {
            var line = Points((string)path.Attribute("d")!);
            foreach (var node in nodes.Where(n => n.Id != (int)path.Attribute("data-from")! && n.Id != (int)path.Attribute("data-to")!))
            {
                var e = node.Element;
                bool hit = node.Circle
                    ? line.Any(p => Math.Pow(p.X - Number(e, "cx"), 2) + Math.Pow(p.Y - Number(e, "cy"), 2) < Math.Pow(Number(e, "r") + 2, 2))
                    : line.Any(new Box(Number(e, "x") - 2, Number(e, "y") - 2, Number(e, "x") + Number(e, "width") + 2,
                        Number(e, "y") + Number(e, "height") + 2).Contains);
                hit.Should().BeFalse($"the arrow {path.Attribute("data-from")!.Value} to {path.Attribute("data-to")!.Value} must pass beside node {node.Id}");
            }
        }
    }

    [Fact]
    public void ArrowsOfDecisionDiagramsPassBesideForeignNodes()
    {
        var v = "abcdefg".Select(c => new BooleanVariable(c.ToString())).ToArray();
        ArrowsPassBesideNodes(Bdd.Of((v[0] & v[1]) | (v[2] & v[3]) | (v[4] ^ v[5])).ToSvg());
        ArrowsPassBesideNodes(Bdd.Of((v[0] & v[6]) | (v[1] ^ v[2] ^ v[3]) | !(v[4] | v[5])).ToSvg());

        var random = new Random(121);
        for (int round = 0; round < 40; round++)
        {
            BooleanExpression f = v[random.Next(v.Length)];
            for (int i = 0; i < 9; i++)
            {
                BooleanExpression x = v[random.Next(v.Length)];
                f = random.Next(3) switch { 0 => f & x, 1 => f | !x, _ => f ^ x };
            }

            ArrowsPassBesideNodes(Bdd.Of(f).ToSvg());
        }
    }
}
