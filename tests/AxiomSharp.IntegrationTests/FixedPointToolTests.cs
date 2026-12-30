using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.IntegrationTests;

// the fixed-point filters in Icarus Verilog and GHDL, compared bit for bit with the model
public class FixedPointToolTests
{
    private static readonly Rational[] Input =
        [.. Enumerable.Range(0, 60).Select(n => new Rational(((n * n * 37) + (n * 11) + 5) % 257 - 128, n % 7 == 0 ? 64 : 128))];

    private static IEnumerable<FixedPointFilter> Filters()
    {
        var fir = DigitalFilter.Fir(new Rational(1, 3), new Rational(-3, 4), new Rational(1, 2), new Rational(7, 8));
        var first = DigitalFilter.Of([new Rational(1, 2), new Rational(1, 2)], [Rational.One, new Rational(-9, 10), new Rational(1, 2)]);
        var second = DigitalFilter.Of([Rational.One, new Rational(3, 4)], [Rational.One, new Rational(1, 3)]);
        foreach (var rounding in Enum.GetValues<FixedPointRounding>())
        {
            foreach (var overflow in Enum.GetValues<FixedPointOverflow>())
            {
                yield return fir.ToFixedPoint(new(8, 7), new(10, 8), rounding, overflow);
                yield return FixedPointFilter.Cascade([first, second], new(8, 6), new(12, 9), rounding, overflow);
            }
        }

        // a single fraction bit and none
        yield return second.ToFixedPoint(new(8, 4), new(4, 1), FixedPointRounding.NearestEven, FixedPointOverflow.Saturate);
        yield return DigitalFilter.Fir(1, -2, 1).ToFixedPoint(new(8, 4), new(4, 0), FixedPointRounding.NearestEven, FixedPointOverflow.Wrap);
        // wide words
        yield return first.ToFixedPoint(new(48, 40), new(40, 36), FixedPointRounding.NearestUp, FixedPointOverflow.Saturate);
    }

    [ToolFact("iverilog", "vvp")]
    public void VerilogIsBitExact()
    {
        foreach (var filter in Filters())
        {
            var output = ExternalTools.Run(
                [("design.v", filter.ToVerilog().Code), ("bench.v", filter.ToTestBench(HdlLanguage.Verilog, Input).Code)],
                ("iverilog", "-o sim design.v bench.v"), ("vvp", "sim"));
            Assert.Equal("PASS", output.Trim());
        }
    }

    [ToolFact("ghdl")]
    public void VhdlIsBitExact()
    {
        foreach (var filter in Filters())
        {
            var output = ExternalTools.Run(
                [("design.vhdl", filter.ToVhdl().Code), ("bench.vhdl", filter.ToTestBench(HdlLanguage.Vhdl, Input).Code)],
                ("ghdl", "-a --std=08 design.vhdl bench.vhdl"), ("ghdl", "-e --std=08 filter_tb"), ("ghdl", "-r --std=08 filter_tb"));
            Assert.Contains("PASS", output);
            Assert.DoesNotContain("mismatch", output);
        }
    }
}
