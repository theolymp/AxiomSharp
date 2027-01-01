using AxiomSharp.Units.Core;
using Xunit;

namespace AxiomSharp.Antennas.Tests;

public class QuantityWaveTests
{
    private static readonly Quantity Half = new(150, "cm");

    [Fact]
    public void A_quantity_is_read_by_its_unit()
    {
        // 299792458 Hz has a wavelength of 1 m, so 1.5 m are 3/2 wavelengths either way
        var expected = Antenna.Dipole(AxiomSharp.Core.Expressions.Expression.Constant(new AxiomSharp.Core.NumberSystems.Rational(3, 2)));
        Assert.Equal(expected.Size, Antenna.Dipole(Half, new Quantity(1, "m")).Size);
        Assert.Equal(expected.Size, Antenna.Dipole(Half, new Quantity(299792458, "Hz")).Size);
        Assert.Equal(AntennaKind.Monopole, Antenna.Monopole(Half, new Quantity(1, "m")).Kind);
        Assert.Equal(AntennaKind.ShortDipole, Antenna.ShortDipole(Half, new Quantity(1, "MHz")).Kind);
        Assert.Equal(AntennaKind.Hertzian, Antenna.Hertzian(Half, new Quantity(1, "MHz")).Kind);
        Assert.Equal(AntennaKind.SmallLoop, Antenna.SmallLoop(Half, new Quantity(1, "MHz")).Kind);
        Assert.NotNull(LinearArray.Uniform(2, Half, new Quantity(100, "MHz")));
        Assert.NotNull(ParallelWire.Of(Half, new Quantity(1, "mm"), new Quantity(100, "MHz")).At(Half, Half, Half, new Quantity(3, "m")));
    }

    [Fact]
    public void Another_dimension_is_refused()
    {
        var error = Assert.Throws<ArgumentException>(() => Antenna.Dipole(Half, new Quantity(1, "s")));
        Assert.Contains("neither a wavelength nor a frequency", error.Message, StringComparison.Ordinal);
    }
}
