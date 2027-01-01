using AxiomSharp.Physics;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Docs.Tests;

/// <summary>Moving walls, stacks, non-separable systems and properties with fixed seeds.</summary>
public class ContactTests
{
    [Fact]
    public void AMovingWallGivesEnergy()
    {
        var x = Var.New();
        var t = Var.New();
        // the wall runs right with u = 1/2 and meets a mass of 2 kg coming with v = -1: v' = 2 u - v = 2
        var system = Mechanics.Lagrangian(x, v => v * v, time: t).WithContact(Contact.Elastic(x - t / 2));
        var run = system.Simulate(0.01).Start((x, 1.0), (system.Velocity(x), -1.0)).Run(100);

        var hit = Assert.Single(run.Impacts);
        Assert.Equal(2.0 / 3, hit.Time, 1e-9);
        Assert.Equal(1.5, hit.ApproachSpeed, 1e-9);
        Assert.Equal(6, hit.Impulse, 1e-9);                 // m (v' - v)
        Assert.Equal(-3, hit.EnergyLost, 1e-9);             // the energy rises from 1 to 4
        Assert.Equal(-3, run.EnergyLostToImpacts, 1e-9);
        Assert.Equal(2, run[system.Velocity(x)], 1e-9);
        Assert.Equal(4, run.Energy, 1e-9);
        Assert.Equal(run.InitialEnergy, run.Energy + run.EnergyLostToImpacts, 1e-9);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(-1.0)]
    public void ABodyRestsOnAMovingPlatform(double u)
    {
        var y = Var.New();
        var t = Var.New();
        var speed = Var.New();
        var platform = Contact.Inelastic(y - speed * t);
        var system = Mechanics.Lagrangian(y, v => v * v / 2 - 10 * y, time: t).WithContact(platform);
        var run = system.Simulate(0.001, speed.Is((Rational)(decimal)u)).Start((y, 0.0), (system.Velocity(y), u)).Run(2000);

        Assert.True(run.IsResting(platform));
        Assert.Equal(2 * u, run[y], 1e-9);
        Assert.Equal(u, run[system.Velocity(y)], 1e-9);
        Assert.Empty(run.Impacts);
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 100, 1)]
    [InlineData(100, 1, 7)]
    public void StacksStayPut(int lower, int middle, int upper)
    {
        var y1 = Var.New();
        var y2 = Var.New();
        var y3 = Var.New();
        Contact[] contacts = [new(y1, new Rational(1, 2), 0.05), new(y2 - y1 - 1, new Rational(1, 2), 0.05),
            new(y3 - y2 - 1, new Rational(1, 2), 0.05)];
        var system = Mechanics.Lagrangian([y1, y2, y3], v =>
            (lower * v[y1] * v[y1] + middle * v[y2] * v[y2] + upper * v[y3] * v[y3]) / 2
            - 10 * (lower * y1 + middle * y2 + upper * y3));
        system = contacts.Aggregate(system, (s, c) => s.WithContact(c));

        // touching at rest, and dropped from small heights
        foreach (var lift in new[] { 0.0, 0.1 })
        {
            var run = system.Simulate(0.002).Start((y1, lift), (y2, 1 + 2 * lift), (y3, 2 + 3 * lift)).Run(1500);
            var energy = run.Energy;
            for (int step = 0; step < 2000; step++)
            {
                run.Step();
                Assert.True(run[y1] >= -1e-9 && run[y2] - run[y1] - 1 >= -1e-9 && run[y3] - run[y2] - 1 >= -1e-9, "sinks");
                Assert.True(run[y1] <= 1e-9 && run[y3] <= 2 + 1e-9, "lifts off");
                Assert.True(run.Energy <= energy + 1e-7, "gains energy");
            }

            Assert.All(contacts, c => Assert.True(run.IsResting(c)));
        }
    }

    [Fact]
    public void AStackIsLiftedAndStruck()
    {
        var y1 = Var.New();
        var y2 = Var.New();
        var t = Var.New();
        var floor = Contact.Inelastic(y1);
        var between = Contact.Elastic(y2 - y1 - 1);
        // the upper mass is pulled up with 20 t: it leaves the lower one at t = 1/2
        var pulled = Mechanics.Lagrangian([y1, y2], v => (v[y1] * v[y1] + v[y2] * v[y2]) / 2 - 10 * (y1 + y2) + 20 * t * y2, time: t)
            .WithContact(floor).WithContact(Contact.Inelastic(y2 - y1 - 1));
        var run = pulled.Simulate(0.001).Start((y1, 0.0), (y2, 1.0)).Run(1500);
        Assert.True(run.IsResting(floor));
        Assert.Equal(0, run[y1], 1e-9);
        Assert.Equal(1 + 10.0 / 3, run[y2], 1e-2);

        // a third body falls onto the upper one of a resting stack, with and without bounces that die out
        foreach (var e in new[] { Rational.One, new Rational(1, 2) })
        {
            var y3 = Var.New();
            var onTop = new Contact(y3 - y2 - 1, e, 0.05);
            var stack = Mechanics.Lagrangian([y1, y2, y3],
                    v => (v[y1] * v[y1] + v[y2] * v[y2] + v[y3] * v[y3]) / 2 - 10 * (y1 + y2 + y3))
                .WithContact(new Contact(y1, new Rational(1, 2), 0.05)).WithContact(new Contact(y2 - y1 - 1, new Rational(1, 2), 0.05))
                .WithContact(onTop);
            var hit = stack.Simulate(0.001).Start((y1, 0.0), (y2, 1.0), (y3, 3.0));
            for (int step = 0; step < 4000; step++)
            {
                hit.Step();
                Assert.True(hit[y1] >= -1e-9 && hit[y2] - hit[y1] >= 1 - 1e-9 && hit[y3] - hit[y2] >= 1 - 1e-9, "sinks");
                Assert.True(hit.Energy <= hit.InitialEnergy + 1e-6, "gains energy");
            }

            Assert.Contains(hit.Impacts, i => i.Contact == onTop);
            Assert.All(hit.Impacts, i => Assert.True(i.EnergyLost >= -1e-9));
        }
    }

    [Fact]
    public void AnElasticBallOnAStackRunsIntoZeno()
    {
        var y1 = Var.New();
        var y2 = Var.New();
        var stack = Mechanics.Lagrangian([y1, y2], v => (v[y1] * v[y1] + v[y2] * v[y2]) / 2 - 10 * (y1 + y2))
            .WithContact(new Contact(y1, new Rational(1, 2), 0.05)).WithContact(Contact.Elastic(y2 - y1 - 1));
        var run = stack.Simulate(0.001).Start((y1, 0.0), (y2, 2.0));

        // without a rest speed the bounces never end; the run stops instead of letting the ball sink in
        Assert.Throws<InvalidOperationException>(() => run.Run(3000));
        Assert.True(run[y2] - run[y1] >= 1 - 1e-9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void DoublePendulumAgainstAStop(int e)
    {
        var a = Var.New();
        var b = Var.New();
        var system = Mechanics.Lagrangian([a, b], v =>
                (2 * v[a] * v[a] + v[b] * v[b] + 2 * v[a] * v[b] * Fn.Cos(a - b)) / 2 + 10 * (2 * Fn.Cos(a) + Fn.Cos(b)))
            .WithContact(new Contact(a + new Rational(1, 5), e));
        var run = system.Simulate(1e-6).Start((a, -0.2), (b, 0.3), (system.Velocity(a), -1.0), (system.Velocity(b), 0.5));
        Assert.Equal(SymplecticMethod.ImplicitMidpoint, run.Method);
        run.Step();

        // M = [[2, c], [c, 1]] with c = cos(a - b): va' = -e va, vb' = vb + (1 + e) va c, impulse (1 + e) |va| (2 - c^2)
        double c = Math.Cos(-0.5);
        var hit = Assert.Single(run.Impacts);
        Assert.Equal((1 + e) * (2 - c * c), hit.Impulse, 1e-9);
        Assert.Equal(e * 1.0, run[system.Velocity(a)], 1e-4);
        Assert.Equal(0.5 - (1 + e) * c, run[system.Velocity(b)], 1e-4);

        if (e == 1)
        {
            var longer = system.Simulate(0.001).Start((a, 0.5), (b, 0.8)).Run(4000);
            Assert.NotEmpty(longer.Impacts);
            Assert.All(longer.Impacts, i => Assert.Equal(0, i.EnergyLost, 1e-9));
            Assert.Equal(longer.InitialEnergy, longer.Energy, 1e-3);
        }
    }

    [Fact]
    public void RandomCollisionsOnALine()
    {
        var random = new Random(80);
        for (int k = 0; k < 200; k++)
        {
            int m1 = random.Next(1, 50), m2 = random.Next(1, 50), v1 = random.Next(-40, 41), v2 = random.Next(-40, 41);
            var e = new Rational(random.Next(0, 9), 8);
            var (a, b) = (new MovingBody(m1, v1), new MovingBody(m2, v2));
            var hit = Collision.Between(a, b, e);
            Rational x = hit[a].Evaluate(), y = hit[b].Evaluate();

            Assert.Equal(new Rational(m1 * v1 + m2 * v2), m1 * x + m2 * y);
            var lost = new Rational(m1 * v1 * v1 + m2 * v2 * v2, 2) - (m1 * x * x + m2 * y * y) / 2;
            Assert.True(e == Rational.One ? lost.IsZero : lost >= Rational.Zero);
        }
    }

    [Fact]
    public void RandomSpheresWithFrictionAndSpin()
    {
        var random = new Random(81);
        int Next() => random.Next(-6, 7);
        var rate = Dimensions.Dimensionless / Dimensions.TimeDimension;
        for (int k = 0; k < 40; k++)
        {
            int m1 = random.Next(1, 6), m2 = random.Next(1, 6);
            var line = VectorQuantity.Of("m", random.Next(1, 5), Next(), Next());
            var v1 = VectorQuantity.Of("m/s", Next(), Next(), Next());
            // v2 = v1 - line - a random part: they approach whenever the dot product is positive
            var v2 = VectorQuantity.Of("m/s", Next() - 8, Next(), Next());
            if (Enumerable.Range(0, 3).Aggregate(Rational.Zero, (s, i) => s + (v1[i] - v2[i]) * line[i]) <= Rational.Zero)
            {
                continue;
            }

            var a = ContactBody.Sphere(m1, 1, v1, new VectorQuantity(rate, Next(), Next(), Next()));
            var b = ContactBody.Shell(m2, 2, v2, new VectorQuantity(rate, Next(), Next(), Next()));
            int e = k % 2;
            var mu = new Rational(random.Next(0, 5), 4);
            foreach (var hit in new[] { Collision.Between(a, b, line, e), Collision.Between(a, b, line, e, mu) })
            {
                for (int i = 0; i < 3; i++)
                {
                    Assert.Equal((m1 * v1[i] + m2 * v2[i]).ToDouble(),
                        m1 * hit[a].Velocity[i].EvaluateDouble() + m2 * hit[b].Velocity[i].EvaluateDouble(), 1e-9);
                }

                var lost = hit.EnergyLost.EvaluateDouble();
                Assert.True(lost >= -1e-9, "friction or impact added energy");
                if (e == 1 && hit.Regime == ContactRegime.Frictionless)
                {
                    Assert.Equal(0, lost, 1e-9);
                }
            }
        }
    }

    [Fact]
    public void RandomBoxesKeepOrLoseEnergy()
    {
        var random = new Random(82);
        for (int k = 0; k < 6; k++)
        {
            var x1 = Var.New();
            var x2 = Var.New();
            int m1 = random.Next(1, 8), m2 = random.Next(1, 8), e = k % 2 == 0 ? 8 : random.Next(4, 8);
            var restitution = new Rational(e, 8);
            var box = Mechanics.Lagrangian([x1, x2], v => (m1 * v[x1] * v[x1] + m2 * v[x2] * v[x2]) / 2)
                .WithContact(new Contact(x1, restitution, 0.01)).WithContact(new Contact(x2 - x1 - 1, restitution, 0.01))
                .WithContact(new Contact(10 - x2, restitution, 0.01));
            var run = box.Simulate(0.01).Start((x1, 2.0), (x2, 6.0),
                (box.Velocity(x1), random.Next(1, 6)), (box.Velocity(x2), -random.Next(1, 6))).Run(1500);

            Assert.NotEmpty(run.Impacts);
            Assert.All(run.Impacts, i => Assert.True(i.EnergyLost >= -1e-9));
            Assert.Equal(run.InitialEnergy, run.Energy + run.EnergyLostToImpacts, 1e-7);
            if (e == 8)
            {
                Assert.Equal(run.InitialEnergy, run.Energy, 1e-7);
            }
        }
    }
}
