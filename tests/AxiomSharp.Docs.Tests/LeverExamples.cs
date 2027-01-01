using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/physics.md (lever and statics). Values follow from the balance of forces and torques.</summary>
public class LeverExamples
{
    [Fact]
    public void Seesaw()
    {
        #region Lever
        var lever = new Lever(length: 3.Meters(), pivot: 1.Meters()).Load(0, 60.Newtons());
        var force = lever.BalancingForce(3);                       // 30 N at the other end
        var place = lever.BalancingPosition(40.Newtons());         // 40 N balance at 5/2 m
        var balanced = lever.Load(3, force);
        var reaction = balanced.Reaction.Vertical;                 // the bearing carries 90 N
        var gain = lever.MechanicalAdvantage(3, 0);                // 2

        var f = Var.New();
        var x = Var.New();
        var unknownForce = lever.Load(3, f).Solve(f);              // 30
        var unknownPlace = lever.Load(x, 40.Newtons()).Solve(x);   // 5/2
        #endregion

        // 60 * 1 = F * 2 and 60 * 1 = 40 * (x - 1)
        Assert.Equal(30, force.Evaluate());
        Assert.Equal(new Rational(5, 2), place.Evaluate());
        Assert.True(balanced.IsBalanced);
        Assert.Equal(90, reaction.Evaluate());
        Assert.Equal((Expression)2, gain);
        Assert.Equal((Expression)30, Assert.Single(unknownForce.Solutions));
        Assert.Equal((Expression)new Rational(5, 2), Assert.Single(unknownPlace.Solutions));
    }

    [Fact]
    public void OwnWeightAndAngle()
    {
        #region LeverOwnWeight
        var beam = new Lever(4, pivot: 0).WithOwnWeight(10.Kilograms(), 10);   // a cantilever of 10 kg with g = 10
        var cable = beam.BalancingForce(4);                                    // -50 N: 50 N upwards
        var pulled = beam.Pull(4, 100.Newtons(), 30.Degrees());                // the cable at 30 degrees carries it
        var bearing = pulled.Reaction;                                         // (-50 sqrt(3), 50) N
        #endregion

        // weight 100 N at 2 m = 200 N m = F sin 30° * 4 m
        Assert.Equal(-50, cable.Evaluate());
        Assert.True(pulled.IsBalanced);
        Assert.Equal(-50 * Math.Sqrt(3), bearing.Horizontal.EvaluateDouble(), 1e-9);
        Assert.Equal(50, bearing.Vertical.Evaluate());
    }

    [Fact]
    public void CentreOfPercussion()
    {
        #region CentreOfPercussion
        var bat = new Lever(1, pivot: 0).WithOwnWeight(3.Kilograms());
        var sweet = bat.CentreOfPercussion;                       // 2/3 of the length
        var clean = bat.Strike(sweet, 2);                         // no jolt at the grip
        var tip = bat.Strike(1, 2);                               // the bearing gets +1 kg·m/s
        #endregion

        // I = m L^2/3 = 1, omega = J x / I; R = m omega L/2 - J
        Assert.Equal(new Rational(2, 3), sweet.Evaluate());
        Assert.Equal(0, clean.PivotImpulse.Evaluate());
        Assert.Equal(new Rational(4, 3), clean.AngularVelocity.Evaluate());
        Assert.Equal(1, tip.PivotImpulse.Evaluate());
        Assert.Equal(2, tip.Energy.Evaluate());
    }

    [Fact]
    public void LeverMisuse()
    {
        var lever = new Lever(2, pivot: 1).Load(0, 10.Newtons());
        Assert.Throws<ArgumentOutOfRangeException>(() => lever.Load(3, 1));
        Assert.Throws<ArgumentException>(() => lever.BalancingForce(1));
        Assert.Throws<ArgumentException>(() => lever.BalancingPosition(1.Newtons()));
        Assert.Throws<InvalidOperationException>(() => lever.Reaction);
        Assert.Throws<InvalidOperationException>(() => lever.Strike(2, 1));
        Assert.Throws<InvalidOperationException>(() => lever.WithOwnWeight(1).CentreOfPercussion);
        Assert.Throws<ArgumentException>(() => lever.Solve(Var.New()));
    }
}
