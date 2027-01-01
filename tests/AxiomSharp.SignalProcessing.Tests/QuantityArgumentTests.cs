using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.SignalProcessing.Tests;

public class QuantityArgumentTests
{
    [Fact]
    public void Delay_and_distance_take_quantities()
    {
        // 3.43 m / 343 m/s = 0.01 s, and 0.01 s * 343 m/s = 3.43 m; plain numbers stay m, s and m/s
        var delay = RoomAcoustics.Delay(3.43.Meters(), 343);
        var distance = RoomAcoustics.Distance(10.Milliseconds(), 343.MetersPerSecond());

        Assert.Equal(new Rational(1, 100), delay.As(DurationUnit.Second));
        Assert.Equal(new Rational(343, 100), distance.As(LengthUnit.Meter));
    }

    [Fact]
    public void A_room_from_lengths_is_the_room_from_metres()
    {
        var room = new RectangularRoom(5.Meters(), 400.Centimeters(), 3);

        Assert.Equal(60, room.Volume);
        Assert.Equal(new RectangularRoom(5, 4, 3).Modes(100, 343), room.Modes(100.Hertz(), 343.MetersPerSecond()));
        Assert.Equal(new RectangularRoom(5, 4, 3).ModeFrequency(1, 0, 0, 343), room.ModeFrequency(1, 0, 0, 343.MetersPerSecond()));
    }

    [Fact]
    public void A_comb_filter_takes_a_delay_and_frequencies()
    {
        var comb = new CombFilter(1.Milliseconds());

        // tau = 1/1000 s: notches at (2k + 1) * 500 Hz, peaks at k * 1000 Hz, and 8 samples at 8 kHz
        Assert.Equal([500, 1500], comb.NotchFrequencies(2.Kilohertz()));
        Assert.Equal([0, 1000, 2000], comb.PeakFrequencies(2.Kilohertz()));
        Assert.Equal(comb.Magnitude(250), comb.Magnitude(250.Hertz()));
        Assert.Equal(comb.Digital(8000).ToString(), comb.Digital(8.Kilohertz()).ToString());
    }

    [Fact]
    public void Wrong_and_symbolic_quantities_are_named()
    {
        var x = Var.New();

        var wrong = Assert.Throws<ArgumentException>(() => new CombFilter(5.Meters().ToQuantity()));
        var symbolic = Assert.Throws<ArgumentException>(() => RoomAcoustics.Delay(x, 343));

        Assert.StartsWith("5 m is not a duration.", wrong.Message);
        Assert.StartsWith("The length distance needs a rational number of SI units, not x.", symbolic.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombFilter(0.Seconds()));
    }

    [Theory]
    [InlineData("var x = new CombFilter(1.Milliseconds()); var y = x.NotchFrequencies(2.Kilohertz());", null)]
    [InlineData("var x = new CombFilter(5.Meters());", "CS1503")]
    [InlineData("var x = RoomAcoustics.Delay(2.Seconds(), 343);", "CS1503")]
    [InlineData("var x = new RectangularRoom(5.Meters(), 4.Meters(), 3.Seconds());", "CS1503")]
    public void A_quantity_of_the_wrong_kind_does_not_compile(string statements, string? error)
    {
        var code = $$"""
            using AxiomSharp.SignalProcessing;
            using AxiomSharp.Units.Quantities;

            public static class Sample
            {
                public static void Run() { {{statements}} }
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }
}
