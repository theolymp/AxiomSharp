using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Earth.Tests;

public class EarthStepsTests
{
    private static void Records(string rule, Action calculation)
    {
        var solution = Steps.Capture(() =>
        {
            calculation();
            return 0;
        });

        Assert.Contains(solution.Steps, step => step.Rule == rule);
    }

    [Fact]
    public void Geodesics_atmosphere_and_water_waves_record_their_steps()
    {
        var air = new AtmosphereLayer(100_000, 300, new Rational(1, 100), new Rational(29, 1000));
        var start = GeographicSystem.Wgs84.At(0.Degrees(), 0.Degrees()).Point;

        Records("geodesic direct problem", () => Ellipsoid.Wgs84.Destination(start, 90.Degrees(), 1000.Meters(), 10));
        Records("lapse rate", () => air.TemperatureAt(1000.Meters()));
        Records("lapse rate", () => air.HeightForTemperature(280));
        Records("polytropic layer", () => air.HeightForPressure(90_000));
        Records("limit", () => WaterWave.DeepFromPeriod(8.Seconds()).DeepWaterLimit(10));
        Records("dispersion relation", () => WaterWave.DepthFor(8.Seconds(), 50.Meters()));
    }
}
