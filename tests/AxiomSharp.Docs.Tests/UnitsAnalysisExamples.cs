using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/units.md (unit parsing, dynamic quantities, Buckingham π, temperature differences).</summary>
public class UnitsAnalysisExamples
{
    [Fact]
    public void UnitParsing()
    {
        #region UnitParsing
        PhysicalUnit newton = PhysicalUnit.Parse("kg*m/s^2");      // factor 1, dimension M L T^-2
        PhysicalUnit kmh = PhysicalUnit.Parse("km/h");             // factor 1000/3600 = 5/18
        PhysicalUnit torque = PhysicalUnit.Parse("N·m");           // same as J
        PhysicalUnit molar = PhysicalUnit.Parse("J/(mol K)");      // unit of the gas constant
        PhysicalUnit accel = PhysicalUnit.Parse("m s⁻²");          // superscript exponents
        PhysicalUnit noise = PhysicalUnit.Parse("V/Hz^(1/2)");     // rational exponent: dimension of V times T^(1/2)
        #endregion

        Assert.True(newton.IsEquivalentTo(PhysicalUnit.Newton));
        Assert.Equal(new Rational(5, 18), kmh.Factor);
        Assert.True(torque.IsEquivalentTo(PhysicalUnit.Joule));
        Assert.Equal(-1, molar.Dimensions.AmountOfSubstance);
        Assert.Equal(Dimensions.AccelerationDimension, accel.Dimensions);
        Assert.Equal(new Rational(1, 2), noise.Dimensions.Time - Dimensions.ElectricPotentialDimension.Time);
    }

    [Fact]
    public void DynamicQuantities()
    {
        #region DynamicQuantities
        Quantity v = Quantity.Parse("72 km/h");
        Rational ms = v.In("m/s");                                 // 20, exactly

        Quantity length = new Quantity(1, "m") + new Quantity(50, "cm");  // 3/2 m (unit of the left operand)
        Quantity work = new Quantity(3, "N") * new Quantity(2, "m");      // 6 N·m
        bool isSixJoule = work.IsEquivalentTo(new Quantity(6, "J"));      // true
        Rational kwh = (new Quantity(100, "W") * new Quantity(2, "h")).In("kWh"); // 1/5

        Quantity speed = new Quantity(16, "m^2/s^2").Sqrt();       // 4 m/s (exponents halved)

        bool mismatch = false;
        try { _ = new Quantity(1, "m") + new Quantity(1, "s"); }
        catch (DimensionalAnalysisException) { mismatch = true; }  // L + T is rejected
        #endregion

        Assert.Equal(new Rational(20), ms);
        Assert.Equal(new Rational(3, 2), length.Value);
        Assert.True(isSixJoule);
        Assert.Equal(new Rational(1, 5), kwh);
        Assert.Equal(new Rational(4), speed.Value);
        Assert.Equal("m/s", speed.Unit.Symbol);
        Assert.True(mismatch);
    }

    [Fact]
    public void BuckinghamPiDrag()
    {
        #region BuckinghamPiDrag
        // Drag force F on a sphere: depends on density, speed, diameter and viscosity.
        var density = new Dimensions { Mass = 1, Length = -3 };
        var viscosity = new Dimensions { Mass = 1, Length = -1, Time = -1 };
        BuckinghamPiResult r = DimensionalAnalysis.BuckinghamPi(
            ("rho", density), ("v", Dimensions.SpeedDimension), ("D", Dimensions.LengthDimension),   // repeating variables first
            ("F", Dimensions.ForceDimension), ("mu", viscosity));

        int rank = r.Rank;                                         // 3, so 5 - 3 = 2 groups
        string pi1 = r.Groups[0].ToLatex();                        // \frac{F}{rho\,v^{2}\,D^{2}}  (drag coefficient)
        string pi2 = r.Groups[1].ToLatex();                        // \frac{mu}{rho\,v\,D}         (1 / Reynolds number)
        #endregion

        Assert.Equal(3, rank);
        Assert.Equal(@"\frac{F}{rho\,v^{2}\,D^{2}}", pi1);
        Assert.Equal(@"\frac{mu}{rho\,v\,D}", pi2);
    }

    [Fact]
    public void TemperatureDifferences()
    {
        #region TemperatureDifferences
        var t1 = Temperature<Rational>.FromCelsius(20);
        var t2 = Temperature<Rational>.FromCelsius(30);
        TemperatureInterval<Rational> dt = t2.DifferenceFrom(t1);  // Δ10 °C = Δ10 K
        Rational inFahrenheit = dt.As(TemperatureUnit.Fahrenheit); // 18 (no offset, factor 9/5)

        Temperature<Rational> t3 = t1 + TemperatureInterval<Rational>.FromDegreesFahrenheit(18); // 30 °C
        #endregion

        Assert.Equal(new Rational(10), dt.Value);
        Assert.Equal(new Rational(18), inFahrenheit);
        Assert.Equal(new Rational(30), t3.Value);
        Assert.Equal(TemperatureUnit.Celsius, t3.Unit);
    }

    [Fact]
    public void TypedQuantitiesAreDimensional()
    {
        #region TypedQuantitiesAreDimensional
        IDimensional charge = ElectricCharge<double>.FromCoulombs(1);
        IDimensional flow = VolumetricFlowRate<double>.FromCubicMetersPerSecond(1);
        Dimensions q = charge.GetDimensions();                     // T I
        Dimensions qv = flow.GetDimensions();                      // L^3 T^-1
        bool sameAsParsed = qv == PhysicalUnit.Parse("L/min").Dimensions;   // true: same dimension, other factor
        #endregion

        Assert.Equal(Dimensions.ElectricChargeDimension, q);
        Assert.Equal(Dimensions.VolumetricFlowRateDimension, qv);
        Assert.True(sameAsParsed);
    }

    [Fact]
    public void RationalExponents()
    {
        #region RationalExponents
        Quantity root = new Quantity(4, "m").Sqrt();               // 2 m^(1/2): exponent 1/2
        Dimensions half = root.Dimensions;                         // L^(1/2)
        Quantity back = root * root;                               // 4 m again
        PhysicalUnit u = PhysicalUnit.Parse("km^(2/3)");           // factor 1000^(2/3) = 100
        Quantity cube = new Quantity(4, "m").Pow(3.Over(2)); // 8 m^(3/2)
        #endregion

        Assert.Equal(new Rational(2), root.Value);
        Assert.Equal("L^(1/2)", half.ToString());
        Assert.True(back.IsEquivalentTo(new Quantity(4, "m")));
        Assert.Equal(new Rational(100), u.Factor);
        Assert.Equal(new Rational(2, 3), u.Dimensions.Length);
        Assert.Equal(new Rational(8), cube.Value);
    }

    [Fact]
    public void AnglesAndAffineScales()
    {
        #region AnglesAndAffineScales
        Rational arcmin = new Quantity(90, "°").In("arcmin");      // 5400, exact (same power of pi)
        Rational gon = new Quantity(90, "deg").In("gon");          // 100, exact
        Rational rad = new Quantity(180, "°").In("rad");           // pi to 30 digits
        Expression factor = PhysicalUnit.Parse("°").ConversionFactorExpression(PhysicalUnit.Parse("rad")); // pi/180, exact

        Rational kelvin = new Quantity(20, "°C").In("K");          // 293.15 = 5863/20, exact
        Rational celsius = new Quantity(986.Over(10), "°F").In("°C"); // 37, exact
        bool interval = PhysicalUnit.Parse("J/(kg·°C)").IsEquivalentTo(PhysicalUnit.Parse("J/(kg·K)")); // true
        #endregion

        var tol = new Rational(1, System.Numerics.BigInteger.Pow(10, 25));
        Assert.Equal(new Rational(5400), arcmin);
        Assert.Equal(new Rational(100), gon);
        Assert.True(Rational.Abs(rad - RationalMath.Pi(40)) < tol);
        Assert.True(Rational.Abs(factor.Evaluate(EvaluationContext.Empty) * 180 - RationalMath.Pi(40)) < tol);
        Assert.Equal(new Rational(5863, 20), kelvin);
        Assert.Equal(new Rational(37), celsius);
        Assert.True(interval);
    }
}
