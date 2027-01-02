using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/physics.md (potential flow and statistical mechanics).</summary>
public class PotentialFlowExamples
{
    [Fact]
    public void CylinderWithCirculation()
    {
        #region PotentialFlow
        // a cylinder of radius 2 m in a stream of 3 m/s, with clockwise circulation
        var flow = PotentialFlow.Cylinder(3.MetersPerSecond(), 2.Meters(), -12 * Expression.Pi);

        var stagnation = flow.Stagnation();                       // (±√3, −1), exact
        var top = flow.PressureCoefficient(0, 2);                 // 1 − (9/3)² = −8
        var lift = flow.LiftPerLength(new Rational(12, 10));      // ρ U |Γ| = 216π/5 N/m

        // flows add: a source in a uniform stream has one stagnation point, at −m/(2πU)
        var nose = (PotentialFlow.Uniform(1) + PotentialFlow.Source(4 * Expression.Pi)).Stagnation();
        string picture = flow.ToSvg(-5, 5, -4, 4);                // streamlines
        #endregion

        Assert.Equal(StagnationStatus.Solved, stagnation.Status);
        Assert.Equal(2, stagnation.Points.Length);
        Assert.Equal(-8, top.Evaluate(30).ToDouble(), 1e-12);
        Assert.Equal(216 * Math.PI / 5, lift.Value.Evaluate(30).ToDouble(), 1e-10);
        Assert.Equal(-2, nose.Points.Single().X.Value.Evaluate(30).ToDouble(), 1e-12);
        Assert.Contains("polyline", picture);
    }

    [Fact]
    public void Aerofoil()
    {
        #region Aerofoil
        // the circle through b = 1 m, centre moved forward and up, maps to a cambered aerofoil
        var wing = new JoukowskiAerofoil(10.MetersPerSecond(), new Rational(1, 10), 1.Meters(), new Rational(-1, 8), new Rational(1, 10));

        var circulation = wing.Circulation;                       // fixed by a finite speed at the trailing edge
        var lift = wing.LiftPerLength(new Rational(12, 10));
        var edgeSpeed = wing.TrailingEdgeSpeed;
        #endregion

        Assert.True(circulation.Value.Evaluate(30).IsNegative);
        Assert.Equal(-12 * circulation.Value.Evaluate(30).ToDouble(), lift.Value.Evaluate(30).ToDouble(), 1e-9);
        Assert.True(edgeSpeed.Value.Evaluate(30).ToDouble() is > 8 and < 10);
    }

    [Fact]
    public void Statistics()
    {
        #region StatisticalMechanics
        // three levels with degeneracies, energies in units of the quantum
        var ensemble = ThermalEnsemble.Of((Expression.Constant(0), 1), (Expression.Constant(1), 3), (Expression.Constant(2), 5));
        var polynomial = ensemble.PartitionPolynomial(1);         // 1 + 3x + 5x², x = e^(−1 J/kT)

        // a 4x4 Ising lattice with periodic edges: the states are counted, not sampled
        var lattice = IsingLattice.Rectangle(4, 4, LatticeBoundary.Periodic);
        var ground = lattice.States.Where(c => c.BondSum == 32);  // all up and all down
        var z = lattice.PartitionFunction(Expression.Variable("b"), 1);

        // Bose gas: the fraction below the condensation temperature
        var fraction = QuantumGas.CondensedFraction(1, 4);              // in kelvin: 1 − (1/4)^(3/2) = 7/8
        #endregion

        Assert.Equal(new Rational[] { 1, 3, 5 }, polynomial.Coefficients);
        Assert.Equal(2, ground.Aggregate(0, (sum, c) => sum + (int)c.States));
        Assert.NotNull(z);
        Assert.Equal(new Rational(7, 8), fraction.Evaluate(30));
    }
}
