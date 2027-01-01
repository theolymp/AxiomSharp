using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/physics.md (collisions, impulse). Values follow from momentum and energy conservation.</summary>
public class CollisionExamples
{
    [Fact]
    public void CartsOnATrack()
    {
        #region CartCollision
        var a = new MovingBody(2.Kilograms(), 3.MetersPerSecond());
        var b = new MovingBody(1.Kilograms(), 0);
        var hit = Collision.Elastic(a, b);
        var va = hit[a];                                  // 1 m/s
        var vb = hit[b];                                  // 4 m/s
        var centre = hit.CentreOfMassVelocity;            // 2 m/s
        var impulse = hit.Impulse;                        // on b: 4 kg·m/s

        var stuck = Collision.Inelastic(a, b);            // both at 2 m/s
        var lost = stuck.EnergyLost;                      // 3 J of 9 J

        var e = Var.New();
        var some = Collision.Between(a, b, e);            // e stays a letter
        var found = some.Solve(e, b, 3.MetersPerSecond()); // observed: b leaves with 3 m/s, so e = 1/2
        #endregion

        // m1 v1 = 6, total 3: (6 - 1*3)/3 = 1 and (6 + 2*3)/3 = 4
        Assert.Equal(1, va.Evaluate());
        Assert.Equal(4, vb.Evaluate());
        Assert.Equal(2, centre.Evaluate());
        Assert.Equal(4, impulse.Evaluate());
        Assert.Equal(2, stuck[a].Evaluate());
        Assert.Equal(2, stuck[b].Evaluate());
        Assert.Equal(3, lost.Evaluate());
        // b' = (6 + 6 e)/3 = 2 + 2 e = 3
        Assert.Equal((Expression)new Rational(1, 2), Assert.Single(found.Solutions));
        Assert.NotEmpty(some.Conditions);
    }

    [Fact]
    public void UnknownMassAndSpeed()
    {
        #region UnknownMass
        var m = Var.New();
        var u = Var.New();
        var cart = new MovingBody(m, 3);
        var other = new MovingBody(1, 0);
        var mass = Collision.Elastic(cart, other).Solve(m, other, 4);      // m = 2 kg

        var fast = new MovingBody(2, u);
        var speed = Collision.Inelastic(fast, other).Solve(u, other, 2);   // u = 3 m/s
        #endregion

        // other leaves with 2 m*3/(m+1) = 4 => m = 2; inelastic: 2u/3 = 2 => u = 3
        Assert.Equal((Expression)2, Assert.Single(mass.Solutions));
        Assert.Equal((Expression)3, Assert.Single(speed.Solutions));
    }

    [Theory]
    [InlineData(2, 3, 1, 0, 1, 1)]
    [InlineData(1, 5, 4, -2, 1, 2)]
    [InlineData(7, -3, 2, -8, 0, 1)]
    [InlineData(3, 1, 5, 1, 2, 3)]
    public void MomentumIsConservedAndEnergyNeverGained(int m1, int v1, int m2, int v2, int num, int den)
    {
        var a = new MovingBody(m1, v1);
        var b = new MovingBody(m2, v2);
        var hit = Collision.Between(a, b, new Rational(num, den) > Rational.One ? Rational.One : new Rational(num, den));
        Rational x = hit[a].Evaluate(), y = hit[b].Evaluate();

        Assert.Equal(new Rational(m1 * v1 + m2 * v2), m1 * x + m2 * y);
        var lost = new Rational(m1 * v1 * v1 + m2 * v2 * v2, 2) - (m1 * x * x + m2 * y * y) / 2;
        Assert.Equal(lost, hit.EnergyLost.Evaluate());
        Assert.True(lost >= Rational.Zero);
        var e = hit.Restitution.Evaluate();
        Assert.Equal(e * (v1 - v2), y - x);
        if (e == Rational.One)
        {
            Assert.Equal(Rational.Zero, lost);
        }
    }

    [Fact]
    public void CollisionMisuse()
    {
        var a = new MovingBody(1, 1);
        var b = new MovingBody(1, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => Collision.Between(a, b, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MovingBody(0, 1));
        Assert.Throws<ArgumentException>(() => Collision.Elastic(a, a));
        Assert.Throws<ArgumentException>(() => Collision.Elastic(a, b)[new MovingBody(1, 1)]);
        Assert.Throws<ArgumentException>(() => Collision.Elastic(a, b).Solve(Var.New(), a, 0));
        Assert.Throws<ArgumentException>(() => new MovingBody(new Quantity(1, "s"), 0));
    }

    [Fact]
    public void SmoothDiscs()
    {
        #region SmoothDiscs
        var r = new Quantity(5, "cm");
        var a = ContactBody.Disc(1.Kilograms(), r, VectorQuantity.Of("m/s", 2, 0));
        var b = ContactBody.Disc(1.Kilograms(), r, VectorQuantity.Of("m/s", 0, 0));
        var line = VectorQuantity.Of("cm", 6, 8);          // from the centre of a to the centre of b
        var hit = Collision.Between(a, b, line, 1);
        var va = hit[a].ToVectorQuantity();                // (32/25, -24/25) m/s
        var vb = hit[b].ToVectorQuantity();                // (18/25, 24/25) m/s
        #endregion

        // n = (3/5, 4/5): b takes the normal component 6/5 of (2, 0), a keeps the rest
        Assert.Equal([new Rational(32, 25), new Rational(-24, 25)], va.Components.ToArray());
        Assert.Equal([new Rational(18, 25), new Rational(24, 25)], vb.Components.ToArray());
        Assert.Equal(ContactRegime.Frictionless, hit.Regime);
        Assert.Equal(0, hit.EnergyLost.Evaluate());
    }

    [Fact]
    public void RoughDiscsStickOrSlip()
    {
        #region RoughDiscs
        var r = new Quantity(10, "cm");
        var spinning = ContactBody.Disc(1.Kilograms(), r, VectorQuantity.Of("m/s", 1, 0), 40);   // 40 rad/s
        var resting = ContactBody.Disc(1.Kilograms(), r, VectorQuantity.Of("m/s", 0, 0));
        var line = VectorQuantity.Of("m", 1, 0);
        var grip = Collision.Between(spinning, resting, line, 1, 2);                // stick
        var slide = Collision.Between(spinning, resting, line, 1, new Rational(1, 10)); // slip
        #endregion

        // contact sliding: r w = 4 m/s; J_n = 1; k = 2 (1+2) = 6; sticking needs J_t = 2/3 <= mu J_n
        Assert.Equal(ContactRegime.Stick, grip.Regime);
        Assert.Equal(new Rational(2, 3), grip.TangentialImpulse.Evaluate());
        Assert.Equal(new Rational(-2, 3), grip[spinning].Velocity[1].Evaluate());
        Assert.Equal(new Rational(2, 3), grip[resting].Velocity[1].Evaluate());
        // spin change r J/I = J/(m r/2) = 40/3 for both, in the same sense
        Assert.Equal(new Rational(80, 3), grip[spinning].Spin[0].Evaluate());
        Assert.Equal(new Rational(-40, 3), grip[resting].Spin[0].Evaluate());
        Assert.Equal(ContactRegime.Slip, slide.Regime);
        Assert.Equal(new Rational(1, 10), slide.TangentialImpulse.Evaluate());
        Assert.Equal(new Rational(-1, 10), slide[spinning].Velocity[1].Evaluate());
        Assert.Equal(38, slide[spinning].Spin[0].Evaluate());
        Assert.Equal(-2, slide[resting].Spin[0].Evaluate());
        Assert.True(grip.EnergyLost.Evaluate() > Rational.Zero);
        Assert.True(slide.EnergyLost.Evaluate() > Rational.Zero);
    }

    [Theory]
    [InlineData(3, 4, 1, 1, 7, 1, 2)]
    [InlineData(1, 1, 3, -2, -11, 1, 1)]
    [InlineData(1, 2, 2, 5, 0, 0, 1)]
    [InlineData(2, 1, 4, -3, 30, 3, 4)]
    public void FrictionNeverAddsEnergyAndKeepsMomentum(int dx, int dy, int vx, int vy, int spin, int mu, int muDen)
    {
        var a = ContactBody.Sphere(2, 1, VectorQuantity.Of("m/s", vx + 9, vy + 7), spin);
        var b = ContactBody.Disc(3, 2, VectorQuantity.Of("m/s", -1, 0), -spin / 2);
        var hit = Collision.Between(a, b, VectorQuantity.Of("m", dx, dy), new Rational(1, 2), new Rational(mu, muDen));

        for (int i = 0; i < 2; i++)
        {
            var before = 2 * a.Velocity[i] + 3 * b.Velocity[i];
            var after = 2 * hit[a].Velocity[i].EvaluateDouble() + 3 * hit[b].Velocity[i].EvaluateDouble();
            Assert.Equal(before.ToDouble(), after, 1e-9);
        }

        Assert.True(hit.EnergyLost.EvaluateDouble() >= -1e-12);
        Assert.True(hit.TangentialImpulse.EvaluateDouble() <= new Rational(mu, muDen).ToDouble() * hit.NormalImpulse.EvaluateDouble() + 1e-12);
    }

    [Fact]
    public void SpheresInSpaceAndMisuse()
    {
        var zero = new VectorQuantity(Dimensions.Dimensionless / Dimensions.TimeDimension, 0, 0, 0);
        var a = ContactBody.Sphere(1, 1, VectorQuantity.Of("m/s", 0, 0, 3), zero);
        var b = ContactBody.Shell(1, 1, VectorQuantity.Of("m/s", 0, 0, 0), zero);
        var hit = Collision.Between(a, b, VectorQuantity.Of("m", 0, 0, 2), 0);

        Assert.Equal(new Rational(3, 2), hit[a].Velocity[2].Evaluate());
        Assert.Equal(3, hit[a].Spin.Length);
        Assert.Throws<ArgumentException>(() => Collision.Between(a, b, VectorQuantity.Of("m", 0, 0, -2), 0));
        Assert.Throws<ArgumentException>(() => Collision.Between(a, b, VectorQuantity.Of("m", 0, 0, 2), 0, Var.New()));
        Assert.Throws<ArgumentException>(() => ContactBody.Disc(1, 1, VectorQuantity.Of("N", 1, 0)));
    }

    [Fact]
    public void ImpulseAndAverageForce()
    {
        #region Impulse
        var dp = Impulse.ChangeOfMomentum(150.Grams(), -30, 40);      // a ball turned back: 21/2 kg·m/s
        var force = Impulse.AverageForce(dp, 0.005);                  // 2100 N
        var t = Var.New();
        var pulse = Impulse.Of(600 * t * (1 - t), t, 0, 1);           // F(t) over one second: 100 kg·m/s
        var push = Impulse.Of(new Quantity(12, "N"), 3);              // 36 kg·m/s
        var twist = Impulse.Moment(50.Centimeters(), push);           // 18 kg·m^2/s

        // ballistic pendulum: the bullet sticks, then the block rises
        var bullet = new MovingBody(10.Grams(), 400);
        var block = new MovingBody(1990.Grams(), 0);
        var common = Collision.Inelastic(bullet, block)[block];       // 2 m/s
        var height = common.Value * common.Value / (2 * PhysicalConstants.StandardGravity);
        #endregion

        Assert.Equal(new Rational(21, 2), dp.Evaluate());
        Assert.Equal(2100, force.Evaluate());
        Assert.Equal(100, pulse.Evaluate());
        Assert.Equal(36, push.Evaluate());
        Assert.Equal(18, twist.Evaluate());
        Assert.Equal(2, common.Evaluate());
        Assert.Equal(new Rational(40000, 196133), height.Simplify().Evaluate(EvaluationContext.Empty));
    }
}
