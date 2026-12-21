using AxiomSharp.Physics;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Docs.Tests;

/// <summary>Tests of the vector laws, quantity-typed solving and the new formula areas of the Physics module.</summary>
public class PhysicsVectorTests
{
    private static Rational R(long n, long d = 1) => new(n, d);
    private static Rational Pow10(int e) => e >= 0 ? new Rational(BigInteger.Pow(10, e), 1) : new Rational(1, BigInteger.Pow(10, -e));
    private static VectorQuantity V(string unit, params long[] c) => VectorQuantity.Of(unit, [.. c.Select(x => (Rational)x)]);

    [Fact]
    public void Scalar_operators_and_deconstruction()
    {
        var v = V("m/s", 3, 4, 0);
        Assert.Equal([R(6), R(8), R(0)], (v * 2).Components.ToArray());
        Assert.Equal([R(3, 2), R(2), R(0)], (v / 2).Components.ToArray());
        Assert.Equal((v * 2).Components.ToArray(), (2 * v).Components.ToArray());
        var (x, y, z) = v;
        Assert.Equal((R(3), R(4), R(0)), (x, y, z));
        var (a, b) = V("km", 1, 2);                      // km converted exactly to metres
        Assert.Equal((R(1000), R(2000)), (a, b));
        Assert.Throws<InvalidOperationException>(() => { var (_, _) = v; });
        Assert.Equal(Dimensions.SpeedDimension, (v / 2).Dimensions);
    }

    [Fact]
    public void Torque_is_r_cross_F()
    {
        // (1,2,3) x (4,5,6) = (2*6 - 3*5, 3*4 - 1*6, 1*5 - 2*4) = (-3, 6, -3)
        var tau = VectorLaws.Torque(V("m", 1, 2, 3), V("N", 4, 5, 6));
        Assert.Equal([R(-3), R(6), R(-3)], tau.Components.ToArray());
        Assert.Equal(Dimensions.EnergyDimension, tau.Dimensions);
        Assert.Equal("J", tau.Unit.Symbol);
    }

    [Fact]
    public void Momentum_and_its_exact_magnitude()
    {
        // 2 kg * (3, 4, 0) m/s = (6, 8, 0) kg m/s, |p| = sqrt(36 + 64) = 10
        var p = VectorLaws.Momentum(new Quantity(2, "kg"), V("m/s", 3, 4, 0));
        Assert.Equal([R(6), R(8), R(0)], p.Components.ToArray());
        Assert.Equal(R(10), p.Magnitude().Value);
        Assert.Equal("kg·m/s", p.Unit.Symbol);
    }

    [Fact]
    public void Force_from_mass_and_acceleration_in_other_units()
    {
        // 500 g * (2, -4, 6) m/s^2 = (1, -2, 3) N
        var f = VectorLaws.Force(new Quantity(500, "g"), V("m/s^2", 2, -4, 6));
        Assert.Equal([R(1), R(-2), R(3)], f.Components.ToArray());
    }

    [Fact]
    public void Lorentz_force()
    {
        // v x B = (0,3,0) x (0,0,4) = (3*4 - 0*0, 0*0 - 0*4, 0*0 - 3*0) = (12, 0, 0); E + v x B = (13, 0, 0); F = 2 C * that
        var s = Steps.Capture(() => VectorLaws.LorentzForce(new Quantity(2, "C"), V("V/m", 1, 0, 0), V("m/s", 0, 3, 0), V("T", 0, 0, 4)));
        Assert.Equal([R(26), R(0), R(0)], s.Value.Components.ToArray());
        Assert.Equal(Dimensions.ForceDimension, s.Value.Dimensions);
        Assert.Contains(s.Steps, x => x.Rule == "Lorentz force");
    }

    [Fact]
    public void Force_on_a_conductor()
    {
        // I l x B = 3 A * ((2,0,0) m x (0,0,1/2) T) = 3 * (0*1/2 - 0, 0 - 2*1/2, 0) = (0, -3, 0) N
        var f = VectorLaws.ForceOnConductor(new Quantity(3, "A"), V("m", 2, 0, 0), VectorQuantity.Of("T", 0, 0, R(1, 2)));
        Assert.Equal([R(0), R(-3), R(0)], f.Components.ToArray());
    }

    [Fact]
    public void Coulomb_force_is_exact_for_a_rational_distance()
    {
        // k = 9e9 (rounded test value), q1 = q2 = 1 uC, r = (3,4,0) m, |r| = 5:
        // F = k q1 q2 / |r|^3 * r = 9e-3 / 125 * (3, 4, 0) N; |F| = k q1 q2 / r^2 = 9e-3 / 25 = 3.6e-4 N
        var k = new Quantity(9 * Pow10(9), "N m^2/C^2");
        var q = new Quantity(1, "µC");
        var f = VectorLaws.CoulombForce(q, q, V("m", 3, 4, 0), k);
        Assert.Equal([R(27, 125) * Pow10(-3), R(36, 125) * Pow10(-3), R(0)], f.Components.ToArray());
        Assert.Equal(R(36) * Pow10(-5), f.Magnitude().Value);
    }

    [Fact]
    public void Fields_of_symmetric_charges_cancel_in_the_middle()
    {
        // equal charges at (-1,0,0) and (1,0,0): the fields at the origin are opposite and of equal magnitude
        var k = new Quantity(9 * Pow10(9), "N m^2/C^2");
        var q = new Quantity(1, "nC");
        var e = VectorLaws.FieldOfCharges(V("m", 0, 0, 0), k, null, (q, V("m", -1, 0, 0)), (q, V("m", 1, 0, 0)));
        Assert.All(e.Components, c => Assert.Equal(Rational.Zero, c));
        Assert.Equal(Dimensions.ElectricFieldDimension, e.Dimensions);
        // one charge alone: E = k q / r^2 = 9e9 * 1e-9 / 1 = 9 V/m, pointing away from the charge
        var e1 = VectorLaws.PointChargeField(q, V("m", 1, 0, 0), k);
        Assert.Equal(R(9), e1[0]);
        Assert.Equal(R(9), e1.In("V/m")[0]);
    }

    [Fact]
    public void Work_power_and_inelastic_collision()
    {
        // W = (3,4,0) . (2,1,5) = 6 + 4 + 0 = 10 J
        Assert.Equal(R(10), VectorLaws.Work(V("N", 3, 4, 0), V("m", 2, 1, 5)).Value);
        // P = (3,4,0) N . (1,1,1) m/s = 7 W
        Assert.Equal(R(7), VectorLaws.Power(V("N", 3, 4, 0), V("m/s", 1, 1, 1)).Value);
        // (1 kg (4,0,0) + 3 kg (0,4,0)) / 4 kg = (1, 3, 0) m/s
        var v = VectorLaws.InelasticCollision(new Quantity(1, "kg"), V("m/s", 4, 0, 0), new Quantity(3, "kg"), V("m/s", 0, 4, 0));
        Assert.Equal([R(1), R(3), R(0)], v.Components.ToArray());
        Assert.Equal(Dimensions.SpeedDimension, v.Dimensions);
    }

    [Fact]
    public void Resultant_force_and_unit_conversion_of_components()
    {
        // (1,2,0) N + (2,-2,1) N + (0,0,-1) N = (3,0,0) N; 36 km/h = 10 m/s
        var f = VectorLaws.Resultant(V("N", 1, 2, 0), V("N", 2, -2, 1), V("N", 0, 0, -1));
        Assert.Equal([R(3), R(0), R(0)], f.Components.ToArray());
        Assert.Equal([R(10), R(20), R(0)], V("km/h", 36, 72, 0).Components.ToArray());
        Assert.Equal([R(3000), R(0), R(0)], f.In("mN"));
    }

    [Fact]
    public void Wrong_dimensions_are_rejected()
    {
        Assert.Throws<DimensionalAnalysisException>(() => VectorLaws.Torque(V("N", 1, 0, 0), V("m", 0, 1, 0)));
        Assert.Throws<DimensionalAnalysisException>(() => V("m", 1, 0, 0) + V("s", 1, 0, 0));
        Assert.Throws<DimensionalAnalysisException>(() => VectorLaws.Momentum(new Quantity(1, "m"), V("m/s", 1, 0, 0)));
    }

    [Fact]
    public void LinearAlgebra_vector_round_trip()
    {
        var v = V("m", 1, 2, 3);
        var back = new VectorQuantity(v.ToVector(), Dimensions.LengthDimension);
        Assert.Equal(v, back);
        Assert.Throws<ArgumentException>(() => new VectorQuantity(new AxiomSharp.LinearAlgebra.Vector(Expression.Variable("x")), Dimensions.LengthDimension));
    }

    [Fact]
    public void SolveQuantity_converts_inputs_and_checks_dimensions()
    {
        // s = v t = 20 m/s * 1800 s = 36000 m = 36 km
        var s = PhysicsFormulas.Kinematics.UniformMotion.SolveQuantity("s", ("v", Quantity.Parse("72 km/h")), ("t", Quantity.Parse("30 min")));
        Assert.Equal(R(36000), s.Value);
        Assert.Equal("m", s.Unit.Symbol);
        Assert.Equal(R(36), s.In("km"));
        Assert.Throws<DimensionalAnalysisException>(() =>
            PhysicsFormulas.Kinematics.UniformMotion.SolveQuantity("s", ("v", Quantity.Parse("72 km")), ("t", Quantity.Parse("30 min"))));
    }

    [Fact]
    public void Coulomb_scalar_law()
    {
        // F = k q1 q2 / r^2 = 9e9 * 1e-6 * 1e-6 / 0.09 = 0.1 N
        var f = PhysicsFormulas.Electrostatics.Coulomb.Solve("F", ("k", 9 * Pow10(9)), ("q1", Pow10(-6)), ("q2", Pow10(-6)), ("r", R(3, 10)));
        Assert.Equal(R(1, 10), f);
    }

    [Fact]
    public void Thermodynamics_examples()
    {
        // Carnot: 1 - 300/500 = 2/5
        Assert.Equal(R(2, 5), PhysicsFormulas.Thermodynamics.CarnotEfficiency.Solve("eta", ("T_c", 300), ("T_h", 500)));
        // Q = m c dT = 2 kg * 4186 J/(kg K) * 10 K = 83720 J
        Assert.Equal(R(83720), PhysicsFormulas.Thermodynamics.SensibleHeat.Solve("Q", ("m", 2), ("c", 4186), ("dT", 10)));
        // Boyle: p2 = p1 V1 / V2 = 100000 * 2 / 5 = 40000 Pa
        Assert.Equal(R(40000), PhysicsFormulas.Thermodynamics.Isothermal.Solve("p2", ("p1", 100000), ("V1", 2), ("V2", 5)));
    }

    [Fact]
    public void Doppler_and_photon_energy()
    {
        // f_r = 440 * 340 / (340 - 20) = 149600 / 320 = 467.5 Hz
        Assert.Equal(R(935, 2), PhysicsFormulas.Waves.DopplerMovingSource.Solve("f_r", ("f", 440), ("c", 340), ("v_s", 20)));
        // E = h f = 6.62607015e-34 * 5e14 = 3.313035075e-19 J (h exact)
        Assert.Equal(R(3313035075) * Pow10(-28), PhysicsFormulas.Optics.PhotonEnergy.Solve("E", ("f", 5 * Pow10(14))));
    }

    [Fact]
    public void Parallel_axis_reproduces_the_rod_about_its_end()
    {
        // rod, m = 3 kg, length 2 m: I_S = m l^2 / 12 = 1, axis at the end d = 1 m => I = 1 + 3 = 4 = m l^2 / 3
        Assert.Equal(R(4), PhysicsFormulas.Rotation.ParallelAxis.Solve("I", ("I_S", 1), ("m", 3), ("d", 1)));
        // rotational energy E = I omega^2 / 2 = 4 * 9 / 2 = 18 J
        Assert.Equal(R(18), PhysicsFormulas.Rotation.RotationalEnergy.Solve("E", ("I", 4), ("omega", 3)));
    }

    [Fact]
    public void Grating_angle_matches_arcsine()
    {
        // sin(theta) = m lambda / d = 1 * 5e-7 / 2e-6 = 1/4; theta = asin(1/4) = 0.25268025514207865 (double reference)
        var theta = PhysicsFormulas.Optics.Grating.Solve("theta", ("m", 1), ("lambda", 5 * Pow10(-7)), ("d", 2 * Pow10(-6)));
        Assert.True(Math.Abs(theta.ToDouble() - Math.Asin(0.25)) < 1e-12);
    }
}
