using AxiomSharp.Physics;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/physics.md (contacts in the simulator). Times and speeds follow from closed forms.</summary>
public class ContactExamples
{
    [Fact]
    public void BouncingBall()
    {
        #region BouncingBall
        var y = Var.New();
        var g = Var.New();
        var floor = new Contact(y, new Rational(1, 2), restSpeed: 0.01);
        var ball = Mechanics.Lagrangian(y, v => v * v / 2 - g * y).WithContact(floor);
        var run = ball.Simulate(0.01, g.Is(10)).Start((y, 1.0)).Run(200);      // 2 s

        var first = run.Impacts[0];                    // at sqrt(2 h / g), speed sqrt(2 g h)
        var rests = run.IsResting(floor);              // all bounces are over after 3 sqrt(0.2) s
        #endregion

        // fall: h = g t^2/2; every flight is half as long as the one before
        double t1 = Math.Sqrt(0.2);
        Assert.Equal(t1, first.Time, 1e-9);
        Assert.Equal(Math.Sqrt(20), first.ApproachSpeed, 1e-9);
        for (int k = 1; k < 5; k++)
        {
            double expected = t1 + 2 * t1 * (1 - Math.Pow(0.5, k));
            Assert.Equal(expected, run.Impacts[k].Time, 1e-8);
        }

        Assert.True(rests);
        Assert.True(run.Impacts[^1].CameToRest);
        Assert.Equal(0, run[y], 1e-9);
        Assert.Equal(0, run[ball.Velocity(y)], 1e-9);
        Assert.Equal(run.InitialEnergy, run.Energy + run.EnergyLostToImpacts, 1e-8);
    }

    [Fact]
    public void ZenoWithoutRestSpeedAndMisuse()
    {
        var y = Var.New();
        var free = Mechanics.Lagrangian(y, v => v * v / 2 - 10 * y);
        var run = free.WithContact(new Contact(y, new Rational(1, 2))).Simulate(0.01).Start((y, 1.0));

        var zeno = Assert.Throws<InvalidOperationException>(() => run.Run(200));
        Assert.Contains("Zeno", zeno.Message);
        Assert.Throws<ArgumentException>(() => run.Start((y, -1.0)));
        Assert.Throws<ArgumentException>(() => run.IsResting(Contact.Elastic(y)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Contact(y, 2));
        Assert.Throws<NotSupportedException>(() => free.WithConstraint(y).WithContact(Contact.Elastic(y)).Simulate(0.01));
    }

    [Fact]
    public void LyingBodyRestsAndLiftsOff()
    {
        var y = Var.New();
        var t = Var.New();
        var floor = Contact.Inelastic(y);
        // the force 20 t lifts a mass of 1 kg against g = 10 from t = 1/2 on: y = 10 (t - 1/2)^3 / 3
        var system = Mechanics.Lagrangian(y, v => v * v / 2 - 10 * y + 20 * t * y, time: t).WithContact(floor);
        var run = system.Simulate(0.001).Start((y, 0.0));
        Assert.True(run.IsResting(floor));

        run.Run(400);
        Assert.Equal(0, run[y], 1e-12);
        Assert.True(run.IsResting(floor));
        run.Run(1100);
        Assert.False(run.IsResting(floor));
        Assert.Equal(10.0 / 3, run[y], 1e-2);
        Assert.Empty(run.Impacts);
    }

    [Fact]
    public void BallsBetweenWalls()
    {
        #region BallsBetweenWalls
        var x1 = Var.New();
        var x2 = Var.New();
        var box = Mechanics.Lagrangian([x1, x2], v => (2 * v[x1] * v[x1] + v[x2] * v[x2]) / 2)
            .WithContact(Contact.Elastic(x1))                 // left wall
            .WithContact(Contact.Elastic(x2 - x1 - 1))        // the two balls, diameters 1
            .WithContact(Contact.Elastic(10 - x2));           // right wall
        var run = box.Simulate(0.01).Start((x1, 2.0), (x2, 6.0), (box.Velocity(x1), 3.0)).Run(150);

        var hit = run.Impacts[0];                             // at t = 1: the balls meet
        var v1 = run[box.Velocity(x1)];                       // 1 m/s, as Collision.Elastic says
        var v2 = run[box.Velocity(x2)];                       // 4 m/s
        #endregion

        Assert.Equal(1, hit.Time, 1e-9);
        Assert.Equal(1, v1, 1e-9);
        Assert.Equal(4, v2, 1e-9);
        var law = Collision.Elastic(new MovingBody(2, 3), new MovingBody(1, 0));
        Assert.Equal((double)4, hit.Impulse, 1e-9);
        Assert.Equal(law.Impulse.Evaluate(), new Rational(4));
        run.Run(2000);
        Assert.True(run.Impacts.Count > 5);
        Assert.Equal(run.InitialEnergy, run.Energy, 1e-8);
        Assert.True(run.EnergyDrift < 1e-8);
    }

    [Fact]
    public void NewtonsCradle()
    {
        #region NewtonsCradle
        var a = Var.New();
        var b = Var.New();
        var c = Var.New();
        var cradle = Mechanics.Lagrangian([a, b, c], v => (v[a] * v[a] + v[b] * v[b] + v[c] * v[c]) / 2)
            .WithContact(Contact.Elastic(b - a - 1))
            .WithContact(Contact.Elastic(c - b - 1));
        var run = cradle.Simulate(0.01)
            .Start((a, -1.0), (b, 1.0), (c, 2.0), (cradle.Velocity(a), 2.0))
            .Run(100);                                    // a arrives at t = 1/2
        var last = run[cradle.Velocity(c)];               // 2: the momentum leaves at the far end
        #endregion

        Assert.Equal(2, last, 1e-12);
        Assert.Equal(0, run[cradle.Velocity(a)], 1e-12);
        Assert.Equal(0, run[cradle.Velocity(b)], 1e-12);
        Assert.Equal(2, run.Impacts.Count);
        Assert.All(run.Impacts, i => Assert.Equal(0.5, i.Time, 1e-9));
        Assert.Equal(2, run.MomentumOf(a) + run.MomentumOf(b) + run.MomentumOf(c), 1e-12);
    }

    [Fact]
    public void PendulumCradle()
    {
        var a = Var.New();
        var b = Var.New();
        var two = Mechanics.Lagrangian([a, b], v => (v[a] * v[a] + v[b] * v[b]) / 2 + 10 * (Fn.Cos(a) + Fn.Cos(b)))
            .WithContact(Contact.Elastic(b - a));
        var run = two.Simulate(0.001).Start((a, -0.3), (b, 0.0)).Run(1000);

        // after the first hit b swings and a stays almost at rest
        Assert.NotEmpty(run.Impacts);
        Assert.Equal(0, run[a], 1e-3);
        Assert.True(Math.Abs(run[b]) > 0.05);
        Assert.Equal(run.InitialEnergy, run.Energy, 1e-4);
    }

    [Fact]
    public void PendulumAgainstAStop()
    {
        var a = Var.New();
        var stop = new Contact(a + new Rational(1, 5), new Rational(4, 5), restSpeed: 0.02);
        var pendulum = Mechanics.Lagrangian(a, v => v * v / 2 + 10 * Fn.Cos(a)).WithContact(stop);
        var run = pendulum.Simulate(0.002).Start((a, 0.5)).Run(3000);

        Assert.True(run.Impacts.Count > 3);
        for (int i = 0; i < run.Impacts.Count; i++)
        {
            Assert.True(run.Impacts[i].EnergyLost >= -1e-12);
        }

        Assert.True(run[a] >= -0.2 - 1e-9);
        Assert.Equal(run.InitialEnergy, run.Energy + run.EnergyLostToImpacts, 1e-3);
    }

    [Fact]
    public void ImplicitMidpointWithAWall()
    {
        var r = Var.New();
        var phi = Var.New();
        // free motion in polar coordinates inside a circle of radius 2: speed and angular momentum survive every bounce
        var disc = Mechanics.Lagrangian([r, phi], v => (v[r] * v[r] + r * r * v[phi] * v[phi]) / 2)
            .WithContact(Contact.Elastic(2 - r));
        var run = disc.Simulate(0.001).Start((r, 1.0), (phi, 0.0), (disc.Velocity(r), 1.0), (disc.Velocity(phi), 1.0)).Run(5000);

        Assert.True(run.Impacts.Count >= 1);
        Assert.Equal(1, run.InitialEnergy, 1e-12);
        Assert.Equal(1, run.Energy, 1e-4);
        Assert.Equal(1, run.MomentumOf(phi), 1e-6);
        Assert.True(run[r] <= 2 + 1e-9);
    }

    [Fact]
    public void AContactFarAwayChangesNothing()
    {
        var y = Var.New();
        var free = Mechanics.Lagrangian(y, v => v * v / 2 - y * y);
        var plain = free.Simulate(0.01).Start((y, 1.0)).Run(500);
        var walled = free.WithContact(Contact.Elastic(y + 100)).Simulate(0.01).Start((y, 1.0)).Run(500);

        Assert.Equal(plain[y], walled[y]);
        Assert.Equal(plain.Energy, walled.Energy);
        Assert.Equal(plain.EnergyDrift, walled.EnergyDrift);
    }
}
