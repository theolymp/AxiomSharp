using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/units.md (physical quantities, SI units, conversion).</summary>
public class UnitsExamples
{
    [Fact]
    public void LengthConversion()
    {
        #region LengthConversion
        var span = 100.Feet();                             // short form of Length<double>.FromFeet(100)
        var explicitSpan = Length<double>.FromFeet(100);   // the factory it forwards to

        double metres = span.Meters;                       // 30.48   (1 ft = 0.3048 m exactly)
        double inches = span.Inches;                       // 1200
        Length<double> asMiles = span.ToUnit(LengthUnit.Mile);
        double km = 1.Miles().As(LengthUnit.Kilometer);   // 1.609344
        #endregion

        Assert.Equal(explicitSpan, span);
        Assert.Equal(30.48, metres, 12);
        Assert.Equal(1200.0, inches, 9);
        Assert.Equal(LengthUnit.Mile, asMiles.Unit);
        Assert.Equal(30.48, asMiles.AsBaseUnit(), 12);      // the stored value is always SI
        Assert.Equal(1.609344, km, 12);
    }

    [Fact]
    public void TemperatureConversion()
    {
        #region TemperatureConversion
        var boiling = 100.Celsius();                       // Temperature<double>.FromCelsius(100)

        double kelvin = boiling.Kelvin;                    // 373.15
        double fahrenheit = boiling.Fahrenheit;            // 212
        double rankine = boiling.Rankine;                  // 671.67

        // The two scales meet at -40:
        double crossing = (-40).Fahrenheit().Celsius;   // -40
        #endregion

        Assert.Equal(373.15, kelvin, 10);
        Assert.Equal(212.0, fahrenheit, 10);
        Assert.Equal(671.67, rankine, 10);
        Assert.Equal(-40.0, crossing, 10);
    }

    [Fact]
    public void QuantityArithmetic()
    {
        #region QuantityArithmetic
        var distance = 150.Kilometers();
        var time = 2.Hours();

        Speed<double> v = distance / time;                 // v = s / t
        double kmh = v.KilometersPerHour;                  // 75
        Speed<double> same = 150.Kilometers() / 2.Hours(); // quantities are created inline, no variables needed

        var m = 10.Kilograms();
        var g = 1.StandardGravity();
        Force<double> weight = m * g;                      // F = m a
        double newtons = weight.Newtons;                   // 98.0665

        Energy<double> work = weight * 2.Meters();         // W = F s
        double joules = work.Joules;                       // 196.133
        #endregion

        Assert.Equal(75.0, kmh, 6);
        Assert.Equal(v, same);
        Assert.Equal(Mass<double>.FromKilograms(10) * Acceleration<double>.FromStandardGravity(1), weight);
        Assert.Equal(98.0665, newtons, 9);
        Assert.Equal(196.133, joules, 9);
    }

    [Fact]
    public void ElectricalCircuit()
    {
        #region ElectricalCircuit
        var u = 230.Volts();
        var r = 2.3.Kiloohms();

        ElectricCurrent<double> i = u / r;                 // Ohm: I = U / R
        Power<double> p = u * i;                           // P = U I
        Energy<double> perDay = p * 24.Hours();

        double milliamps = i.Milliamperes;                 // 100
        double kwh = perDay.As(EnergyUnit.KilowattHour);   // 0.552
        #endregion

        Assert.Equal(100.0, milliamps, 9);
        Assert.Equal(23.0, p.Watts, 9);
        Assert.Equal(0.552, kwh, 9);
    }

    [Fact]
    public void DimensionalAnalysisSample()
    {
        #region DimensionalAnalysis
        // [F] = kg m s^-2, derived by multiplying and dividing base dimensions:
        Dimensions force = Dimensions.MassDimension * Dimensions.LengthDimension
                           / Dimensions.TimeDimension.Power(2);

        bool isForce = force.IsCompatibleWith(Dimensions.ForceDimension);   // true
        string text = force.ToString();                                      // "L M T⁻²"

        // Energy = force * length, power = energy / time:
        Dimensions power = force * Dimensions.LengthDimension / Dimensions.TimeDimension;
        bool isPower = power == Dimensions.PowerDimension;                   // true

        // Quantities that implement IDimensional can be validated directly:
        var check = DimensionalAnalysis.ValidateEquation(
            Length<double>.FromMeters(1), Length<double>.FromFeet(1));
        #endregion

        Assert.True(isForce);
        Assert.Equal("L M T⁻²", text);
        Assert.True(isPower);
        Assert.True(check.IsValid);
    }

    [Fact]
    public void BatchConversion()
    {
        #region BatchConversion
        double[] feet = [1, 10, 100, 1000];
        double[] metres = new double[feet.Length];

        // result[i] = source[i] * factor, computed with System.Numerics.Tensors.TensorPrimitives:
        PerformanceOptimization.ConvertBatch<LengthUnit>(feet, metres, LengthUnit.Foot, LengthUnit.Meter);

        double factor = PerformanceOptimization.GetConversionFactor(LengthUnit.Foot, LengthUnit.Meter); // 0.3048
        double one = 5280.0.ConvertFast(LengthUnit.Foot, LengthUnit.Mile);                        // 1 mile
        #endregion

        Assert.Equal(0.3048, factor, 12);
        Assert.Equal([0.3048, 3.048, 30.48, 304.8], metres.Select(x => Math.Round(x, 9)).ToArray());
        Assert.Equal(1.0, one, 9);
    }

    [Fact]
    public void ConversionTable()
    {
        #region ConversionTable
        var pressure = Pressure<double>.FromBars(2.5);

        var table = QuantityConverter.CreateConversionTable<Pressure<double>, PressureUnit, double>(
            pressure, PressureUnit.Pascal, PressureUnit.Kilopascal, PressureUnit.Atmosphere);
        // Pa: 250000, kPa: 250, atm: 2.4673...

        var mixed = new[]
        {
            Mass<double>.FromGrams(500), Mass<double>.FromKilograms(2), Mass<double>.FromGrams(250)
        };
        var uniform = QuantityConverter.NormalizeUnits<Mass<double>, MassUnit, double>(mixed).ToList();
        // all in grams (the most frequent unit): 500, 2000, 250
        #endregion

        Assert.Equal(250000.0, table[PressureUnit.Pascal], 6);
        Assert.Equal(250.0, table[PressureUnit.Kilopascal], 9);
        Assert.Equal(2.5 * 100000 / 101325, table[PressureUnit.Atmosphere], 9);
        Assert.All(uniform, q => Assert.Equal(MassUnit.Gram, q.Unit));
        Assert.Equal(2000.0, uniform[1].Grams, 9);
    }

    [Fact]
    public void ExactRationalQuantities()
    {
        #region ExactRationalQuantities
        // The quantity types are generic over INumber<T>; Rational (an exact fraction)
        // keeps results exact; every unit factor is stored as an exact fraction.
        var inch = Length<Rational>.FromInches(1);

        Rational metres = inch.Meters;               // 127/5000, i.e. exactly 0.0254
        Rational twoInches = (inch + inch).Meters;   // 127/2500
        #endregion

        Assert.Equal(new Rational(127, 5000), metres);
        Assert.Equal(new Rational(127, 2500), twoInches);
        Assert.Equal("127/5000", metres.ToString());
    }

    [Fact]
    public void UnitSystems()
    {
        #region UnitSystems
        var roadLength = Length<double>.FromMiles(26.2);
        Length<double> si = UnitSystemConverter.ImperialToSI.ConvertLength(roadLength);
        // miles are converted to kilometres: 26.2 mi = 42.1648... km

        // Choose a readable display unit from the magnitude:
        var tiny = Length<double>.FromMeters(0.0004);
        var shown = UnitSystemConverter.ToBestDisplayUnit<Length<double>, LengthUnit, double>(tiny);
        // 0.4 mm
        #endregion

        Assert.Equal(LengthUnit.Kilometer, si.Unit);
        Assert.Equal(26.2 * 1.609344, si.Value, 9);
        Assert.Equal(LengthUnit.Millimeter, shown.Unit);
        Assert.Equal(0.4, shown.Value, 9);
    }

    [Fact]
    public void ComparisonAcrossUnits()
    {
        #region ComparisonAcrossUnits
        var a = Length<double>.FromKilometers(1);
        var b = Length<double>.FromMeters(1000);
        var c = Length<double>.FromMiles(1);

        bool same = a == b;          // equality compares the SI values, not the units
        bool longer = c > a;         // 1609.344 m > 1000 m
        double ratio = c / a;        // dimensionless: 1.609344
        string text = c.ToString();  // "1 mi"

        // every typed quantity is IFormattable: number format and culture apply to the value
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string km = c.ToUnit(LengthUnit.Kilometer).ToString("F3", inv);           // "1.609 km"
        string de = string.Create(new System.Globalization.CultureInfo("de-DE"), $"{c:F2}");   // "1,00 mi"
        #endregion

        Assert.True(same);
        Assert.True(longer);
        Assert.Equal(1.609344, ratio, 12);
        Assert.Equal("1 mi", text);
        Assert.Equal("1.609 km", km);
        Assert.Equal("1,00 mi", de);
    }

    [Fact]
    public void ExactLongFactors()
    {
        #region ExactLongFactors
        // Factors such as 1 lb = 0.45359237 kg and 1 ns = 10^-9 s are exact fractions, not rounded decimals:
        Rational lb = Mass<Rational>.FromPounds(1).Kilograms;   // 45359237/100000000
        Rational ns = new Duration<Rational>(1, DurationUnit.Nanosecond).AsBaseUnit();

        // The international inch gives an exact round trip: 1 in = 127/5000 m, hence 5000 in = 127 m.
        Rational inchesBack = Length<Rational>.FromMeters(127).Inches;   // 5000

        // the elementary charge is exact as well: 1 eV = 1602176634/10^28 J
        Rational eV = new Energy<Rational>(1, EnergyUnit.ElectronVolt).Joules;
        #endregion

        Assert.Equal(new Rational(45359237, 100000000), lb);
        Assert.Equal(new Rational(1, 1000000000), ns);
        Assert.Equal(new Rational(5000), inchesBack);
        Assert.Equal(new Rational(1602176634, System.Numerics.BigInteger.Pow(10, 28)), eV);
    }

    [Fact]
    public void ConversionSteps()
    {
        #region ConversionSteps
        // Inside Steps.Capture every ToUnit call reports its factor chain:
        var result = Steps.Capture(() =>
            Length<Rational>.FromInches(10).ToUnit(LengthUnit.Centimeter));

        Rational cm = result.Value.Value;        // 127/5 = 25.4
        int count = result.Steps.Count;                // 3: source factor, value in metres, target factor
        string last = result.Steps[2].Formula!;        // 1 cm = 1/100 m, 127/500 m / (1/100) = 127/5 cm
        #endregion

        Assert.Equal(new Rational(127, 5), cm);
        Assert.Equal(3, count);
        Assert.Contains(@"\frac{127}{5}", last);
    }

    [Fact]
    public void GenericQuantity()
    {
        #region GenericQuantity
        // Quantity<T> takes any number type and checks the unit at run time; it implements the BCL operator interfaces,
        // so a generic sum written for numbers also adds quantities and keeps the unit
        static TSum Total<TSum>(IEnumerable<TSum> items) where TSum : IAdditionOperators<TSum, TSum, TSum>, IAdditiveIdentity<TSum, TSum>
            => items.Aggregate(TSum.AdditiveIdentity, (s, x) => s + x);

        var km = PhysicalUnit.Parse("km");
        var m = PhysicalUnit.Parse("m");
        Quantity<double>[] legs = [new(1.5, km), new(250.0, m), new(0.75, km)];
        var distance = Total(legs);                          // 2.5 km (unit of the first summand)
        var speed = distance / new Quantity<double>(0.5, PhysicalUnit.Parse("h"));   // 5 km/h
        double metresPerSecond = speed.To(PhysicalUnit.Parse("m/s")).Value;          // 1.3888…

        // exact with Rational: 1 in + 1 cm = 2.54 cm + 1 cm = 3.54 cm
        var exact = new Quantity<Rational>(1, PhysicalUnit.Parse("in")) + new Quantity<Rational>(1, PhysicalUnit.Parse("cm"));

        // bridge to the typed quantities: in and out through the coherent SI unit
        var typed = distance.As<Length<double>>();                                    // 2500 m
        var back = Quantity<double>.From(Length<double>.FromKilometers(3)) + distance;  // 5500 m

        // symbolic values: Newton's second law with units, F = m a
        var mass = Expression.Variable("m");
        var force = new Quantity<Expression>(mass, PhysicalUnit.Kilogram) * new Quantity<Expression>(981.Over(100), PhysicalUnit.Parse("m/s^2"));
        bool isNewton = force.Dimensions == PhysicalUnit.Newton.Dimensions;           // true: kg m/s^2
        // dimensionless retraction: 250 m / 1 km = 1/4
        double ratio = (double)(new Quantity<double>(250, m) / new Quantity<double>(1, km));
        #endregion

        Assert.Equal(2.5, distance.Value, 12);
        Assert.Equal("km", distance.Unit!.Symbol);
        Assert.Equal(5.0, speed.Value, 12);
        Assert.Equal(25.0 / 18, metresPerSecond, 12);
        Assert.Equal(new Rational(177, 50), exact.To(PhysicalUnit.Parse("cm")).Value);
        Assert.Throws<DimensionalAnalysisException>(() => distance + speed);
        Assert.Equal(2500.0, typed.As(LengthUnit.Meter), 9);
        Assert.Equal(5500.0, back.To(m).Value, 9);
        Assert.Throws<DimensionalAnalysisException>(() => speed.As<Length<double>>());
        Assert.True(isNewton);
        Assert.Equal(0.25, ratio, 12);
        Assert.Throws<DimensionalAnalysisException>(() => (double)distance);
        Assert.Equal(new Rational(981, 100) * 2, force.Value.Evaluate(new Dictionary<string, Rational> { ["m"] = 2 }));
    }

    [Fact]
    public void AstronomicalUnits()
    {
        #region AstronomicalUnits
        var year = 1.JulianYears();                               // 365.25 d
        var light = Rational.One.LightYears().Meters;             // 9460730472580800 m
        var inAu = 1.Parsecs().ConvertTo("au");                   // 648000/pi au, about 206265 au
        var hubble = new Quantity(70, "km/s/Mpc").ConvertTo("Hz"); // about 2.27e-18 Hz
        #endregion

        Assert.Equal(31_557_600.0, year.Seconds);
        Assert.Equal(new Rational(9_460_730_472_580_800), light);
        Assert.Equal(206264.806247, inAu.Value.ToDouble(), 1e-6);
        Assert.Equal(2.2685455e-18, hubble.Value.ToDouble(), 1e-24);
    }
}
