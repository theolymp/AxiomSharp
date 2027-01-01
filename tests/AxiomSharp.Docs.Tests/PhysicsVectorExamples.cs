using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/physics.md (vector quantities, quantity-typed solving, further formula areas).</summary>
public class PhysicsVectorExamples
{
    [Fact]
    public void TorqueAndLorentzForce()
    {
        #region TorqueAndLorentzForce
        // A force F = (0, 30, 0) N acts at r = (0.4, 0, 0) m from the pivot.
        var r = VectorQuantity.Of("cm", 40, 0, 0);                 // converted exactly to (2/5, 0, 0) m
        var f = VectorQuantity.Of("N", 0, 30, 0);
        VectorQuantity tau = VectorLaws.Torque(r, f);              // r x F = (0, 0, 12) N·m
        var (tx, ty, tz) = tau;                                    // tuple deconstruction of the SI components: (0, 0, 12)
        VectorQuantity doubled = tau * 2;                          // pure numbers scale from either side: 2 * tau, tau * 2, tau / 2

        // A proton-like charge q = 2 C (round number) moving with v through E and B:
        var force = VectorLaws.LorentzForce(new Quantity(2, "C"),
            VectorQuantity.Of("V/m", 1, 0, 0),                     // E
            VectorQuantity.Of("m/s", 0, 3, 0),                     // v
            VectorQuantity.Of("T", 0, 0, 4));                      // B;  v x B = (12, 0, 0)
        // F = q (E + v x B) = (26, 0, 0) N
        #endregion

        Assert.Equal([Rational.Zero, Rational.Zero, new Rational(12)], tau.Components.ToArray());
        Assert.Equal((Rational.Zero, Rational.Zero, new Rational(12)), (tx, ty, tz));
        Assert.Equal(2 * tau, doubled);
        Assert.Equal("J", tau.Unit.Symbol);
        Assert.Equal(new Rational(26), force[0]);
    }

    [Fact]
    public void CoulombField()
    {
        #region CoulombField
        // The Coulomb constant is measured since 2019, so it is a parameter (here a rounded value).
        var k = new Quantity(8_987_551_792, "N m^2/C^2");         // about 8.987551792e9
        var q = new Quantity(1, "nC");

        // Field at (3, 4, 0) m: |r| = 5 is rational, so the result is exact.
        VectorQuantity e = VectorLaws.PointChargeField(q, VectorQuantity.Of("m", 3, 4, 0), k);
        Quantity magnitude = e.Magnitude();                        // k q / r^2 = 8.987551792 / 25 V/m

        // Momentum and its magnitude: 2 kg * (3, 4, 0) m/s -> |p| = 10 kg·m/s
        Quantity p = VectorLaws.Momentum(new Quantity(2, "kg"), VectorQuantity.Of("m/s", 3, 4, 0)).Magnitude();
        #endregion

        Assert.Equal(new Rational(8_987_551_792, 25) / BigInteger.Pow(10, 9), magnitude.Value);
        Assert.Equal(Dimensions.ElectricFieldDimension, e.Dimensions);
        Assert.Equal(new Rational(10), p.Value);
    }

    [Fact]
    public void SolveWithQuantities()
    {
        #region SolveWithQuantities
        // Values in any unit: they are checked against the variable's dimension and converted to SI exactly.
        PhysicalFormula law = PhysicsFormulas.Kinematics.UniformMotion;   // s = v t
        Quantity s = law.SolveQuantity("s", ("v", Quantity.Parse("72 km/h")), ("t", Quantity.Parse("30 min")));
        // s = 20 m/s * 1800 s = 36000 m
        Rational km = s.In("km");                                         // 36

        // A wrong dimension is rejected before anything is computed:
        bool rejected = false;
        try { law.SolveQuantity("s", ("v", Quantity.Parse("72 km")), ("t", Quantity.Parse("30 min"))); }
        catch (DimensionalAnalysisException) { rejected = true; }
        #endregion

        Assert.Equal(new Rational(36000), s.Value);
        Assert.Equal(new Rational(36), km);
        Assert.True(rejected);
    }

    [Fact]
    public void SolveWithTypedQuantities()
    {
        #region SolveWithTypedQuantities
        // Typed quantities (and untyped Quantity values) can be mixed; the result type is checked as well.
        PhysicalFormula law = PhysicsFormulas.Kinematics.UniformMotion;   // s = v t
        var v = new Speed<Rational>(72, SpeedUnit.KilometerPerHour);      // 20 m/s
        var t = new Duration<Rational>(30, DurationUnit.Minute);          // 1800 s
        Length<Rational> s = law.SolveQuantity<Length<Rational>>("s", ("v", v), ("t", t));
        Rational km = s.As(LengthUnit.Kilometer);                         // 36

        // Asking for the wrong result type is rejected before anything is computed:
        bool rejected = false;
        try { law.SolveQuantity<Mass<Rational>>("s", ("v", v), ("t", t)); }
        catch (DimensionalAnalysisException) { rejected = true; }
        #endregion

        Assert.Equal(new Rational(36000), s.AsBaseUnit());
        Assert.Equal(new Rational(36), km);
        Assert.True(rejected);
    }

    [Fact]
    public void FurtherFormulaAreas()
    {
        #region FurtherFormulaAreas
        // Rotation: rod (m = 3 kg, l = 2 m) about one end, I = I_S + m d^2 = m l^2/12 + m (l/2)^2
        Rational i = PhysicsFormulas.Rotation.ParallelAxis.Solve("I", ("I_S", 1), ("m", 3), ("d", 1));         // 4 kg m^2

        // Waves: Doppler shift of a 440 Hz source approaching at 20 m/s (c = 340 m/s)
        Rational fr = PhysicsFormulas.Waves.DopplerMovingSource.Solve("f_r", ("f", 440), ("c", 340), ("v_s", 20)); // 935/2 Hz

        // Electrostatics: energy of a 10 uF capacitor at 100 V
        Rational w = PhysicsFormulas.Electrostatics.CapacitorEnergy.Solve("W", ("C", 1.Over(100_000)), ("U", 100)); // 1/20 J

        // Thermodynamics: Carnot efficiency between 300 K and 500 K
        Rational eta = PhysicsFormulas.Thermodynamics.CarnotEfficiency.Solve("eta", ("T_c", 300), ("T_h", 500)); // 2/5

        // Optics: photon energy at 5e14 Hz with the exact Planck constant
        Rational e = PhysicsFormulas.Optics.PhotonEnergy.Solve("E", ("f", (Rational)(BigInteger.Pow(10, 14) * 5))); // 3.313035075e-19 J
        #endregion

        Assert.Equal(new Rational(4), i);
        Assert.Equal(new Rational(935, 2), fr);
        Assert.Equal(new Rational(1, 20), w);
        Assert.Equal(new Rational(2, 5), eta);
        Assert.Equal(new Rational(3_313_035_075, BigInteger.Pow(10, 28)), e);
        Assert.All(PhysicsFormulas.All, f => Assert.True(f.IsDimensionallyConsistent(), f.Name));
    }

    [Fact]
    public void MagnitudeAndAngle()
    {
        var push = VectorQuantity.Of(10.Newtons().ToQuantity(), 30.Degrees());
        // cos 30 deg = sqrt(3)/2 is rounded, sin 30 deg = 1/2 is exact
        Assert.Equal(5 * Math.Sqrt(3), push[0].ToDouble(), 1e-12);
        Assert.Equal(new Rational(5, 1), push[1]);
        Assert.Equal(push.Dimensions, VectorQuantity.Of("N", 0, 0).Dimensions);
        Assert.Equal(VectorQuantity.Of("m", 3, 4), VectorQuantity.Of("m", Expression.Sqrt(9), Expression.Constant(4)));
        Assert.Equal(Math.Sqrt(2), VectorQuantity.Of("m", Expression.Sqrt(2), 0)[0].ToDouble(), 1e-12);
    }
}
