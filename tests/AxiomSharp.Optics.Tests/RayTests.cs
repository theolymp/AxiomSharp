using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;
using static AxiomSharp.Optics.Tests.TestValues;

namespace AxiomSharp.Optics.Tests;

public class RayTests
{
    [Fact]
    public void ThinLensImaging()
    {
        // 1/b = 1/f - 1/g = 1/10 - 1/30 = 1/15, m = -b/g
        var real = Lens.Image(10, 30);
        Close(15, real.Distance);
        Close(-0.5, real.Magnification);
        Assert.True(real.IsReal);
        Assert.False(real.IsUpright);

        // magnifying glass: 1/b = 1/10 - 1/5 = -1/10
        var virtualImage = Lens.Image(10, 5);
        Close(-10, virtualImage.Distance);
        Close(2, virtualImage.Magnification);
        Assert.False(virtualImage.IsReal);
    }

    [Fact]
    public void ThinLensWithLetters()
    {
        var f = Expression.Variable("f");
        var g = Expression.Variable("g");
        var image = Lens.Image(f, g);
        Assert.Single(image.Conditions);
        Assert.Null(image.IsReal);

        // f = 2, g = 5: b = g f/(g - f) = 10/3, m = f/(f - g) = -2/3
        Assert.Equal(10.0 / 3, D(image.Distance, ("f", 2), ("g", 5)), 1e-12);
        Assert.Equal(-2.0 / 3, D(image.Magnification, ("f", 2), ("g", 5)), 1e-12);
    }

    [Fact]
    public void RefusesObjectInTheFocusAndAfocalSystems()
    {
        Assert.Contains("focal plane", Assert.Throws<InvalidOperationException>(() => Lens.Image(10, 10)).Message);

        // telescope: two lenses at the distance f1 + f2
        var telescope = RayMatrix.ThinLens(100).Then(RayMatrix.Free(120)).Then(RayMatrix.ThinLens(20));
        Assert.Contains("afocal", Assert.Throws<InvalidOperationException>(() => telescope.CardinalPoints()).Message);

        // but it images: angular magnification -f1/f2 means lateral magnification -f2/f1
        Close(-0.2, telescope.Image(100).Magnification);
        Assert.Throws<ArgumentOutOfRangeException>(() => RayMatrix.ThinLens(0));
    }

    [Fact]
    public void LensMaker()
    {
        // 1/f = (3/2 - 1)(1/20 + 1/20) = 1/20
        Close(20, Lens.FocalLength(E(3, 2), 20, -20));

        // plane-convex: f = R/(n - 1); the plane face first changes nothing for a thin lens
        Close(40, Lens.FocalLength(E(3, 2), 20, null));
        Close(40, Lens.FocalLength(E(3, 2), null, -20));

        // in water (4/3) the power of a glass lens drops by (n - 1)/(n/m - 1) = 4
        Close(80, Lens.FocalLength(E(3, 2), 20, -20, medium: E(4, 3)));
        Assert.Throws<InvalidOperationException>(() => Lens.FocalLength(E(3, 2), null, null));
    }

    [Fact]
    public void ThickLensCardinalPoints()
    {
        var lens = RayMatrix.ThickLens(E(3, 2), 10, -10, 3);
        var p = lens.CardinalPoints();

        // 1/f = (n-1)(1/R1 - 1/R2 + (n-1)d/(n R1 R2)) = (1/2)(1/5 - 1/100) = 19/200
        Close(200.0 / 19, p.BackFocalLength);
        Close(200.0 / 19, p.FrontFocalLength);
        Close(200.0 / 19, Lens.FocalLength(E(3, 2), 10, -10, 3));

        // principal planes from the vertices: h = -f(n-1)d/(n R2) = 20/19, h' = -f(n-1)d/(n R1) = -20/19
        Close(20.0 / 19, p.FrontPrincipalPlane);
        Close(-20.0 / 19, p.BackPrincipalPlane);

        // same medium on both sides: nodal points are on the principal planes
        Close(20.0 / 19, p.FrontNodalPoint);
        Close(-20.0 / 19, p.BackNodalPoint);
        Close(1, lens.Determinant);
    }

    [Fact]
    public void DifferentMediaOnBothSides()
    {
        // one surface from 1 to 3/2 with R = 10: f = n1 R/(n2 - n1) = 20, f' = n2 R/(n2 - n1) = 30
        var surface = RayMatrix.Surface(1, E(3, 2), 10);
        var p = surface.CardinalPoints();
        Close(20, p.FrontFocalLength);
        Close(30, p.BackFocalLength);
        Close(2.0 / 3, surface.Determinant);

        // the nodal point of a single surface is its centre of curvature
        Close(10, p.FrontNodalPoint);
        Close(10, p.BackNodalPoint);

        // Newton: (g - f)(b - f') = f f'
        var image = surface.Image(60);
        Close(20 * 30, (60 - 20) * (image.Distance - 30));
    }

    [Fact]
    public void CombinationOfTwoLenses()
    {
        // 1/f = 1/f1 + 1/f2 - d/(f1 f2) = 1/10 + 1/20 - 5/200 = 1/8
        Close(8, Lens.Combined(10, 20, 5));

        var d = Expression.Variable("d");
        Assert.Equal(8.0, D(Lens.Combined(10, 20, d), ("d", 5)), 1e-12);
    }

    [Fact]
    public void Mirror()
    {
        // concave R = 20, f = 10: the numbers of the lens
        Close(15, Lens.MirrorImage(20, 30).Distance);

        // convex: virtual, reduced, upright
        var convex = Lens.MirrorImage(-20, 30);
        Close(-7.5, convex.Distance);
        Close(0.25, convex.Magnification);
    }

    [Fact]
    public void ResonatorStabilityAndMode()
    {
        Assert.Equal(ResonatorStability.Stable, new Resonator(1, 2, 2).Stability());
        Assert.Equal(ResonatorStability.Marginal, new Resonator(1).Stability());
        Assert.Equal(ResonatorStability.Unstable, new Resonator(3, 1, 1).Stability());
        Assert.Throws<InvalidOperationException>(() => new Resonator(3, 1, 1).Mode());
        Assert.Throws<InvalidOperationException>(() => new Resonator(1).Mode());

        // symmetric with g = 1/2: waist in the middle, z_R^2 = L^2 (1+g)/(4(1-g)) = 3/4
        var cavity = new Resonator(1, 2, 2);
        var mode = cavity.Mode();
        Close(-0.5, mode.Position);
        Close(Math.Sqrt(3) / 2, mode.RayleighRange);

        // self-consistency: the mode returns after one round trip
        var after = mode.Through(cavity.RoundTrip());
        Close(-0.5, after.Position);
        Close(Math.Sqrt(3) / 2, after.RayleighRange);

        // unequal mirrors, again by the round trip
        var other = new Resonator(1, 3, 2);
        var unequal = other.Mode();
        var again = unequal.Through(other.RoundTrip());
        Close(D(unequal.Position), again.Position);
        Close(D(unequal.RayleighRange), again.RayleighRange);

        // confocal: z_R = L/2
        var confocal = new Resonator(2, 2, 2).Mode();
        Close(1, confocal.RayleighRange);
        Close(-1, confocal.Position);
    }

    [Fact]
    public void ResonatorWithLetters()
    {
        var r = new Resonator(Expression.Variable("L"), Expression.Variable("R"), Expression.Variable("R"));
        Assert.Equal(2, r.Conditions.Length);
        Assert.Throws<InvalidOperationException>(() => r.Stability());

        // z_R^2 = L (2R - L)/4 for equal mirrors: L = 1, R = 2 gives 3/4
        var mode = r.Mode();
        Assert.Equal(Math.Sqrt(3) / 2, D(mode.RayleighRange, ("L", 1), ("R", 2)), 1e-12);
        Assert.NotEmpty(mode.Conditions);
    }

    [Fact]
    public void GaussianBeam()
    {
        // w0 = 1, lambda = pi: z_R = 1
        var beam = Optics.GaussianBeam.FromWaist(1, Fn.Pi);
        Close(1, beam.RayleighRange);
        Close(Math.Sqrt(2), beam.Through(RayMatrix.Free(1)).Radius(Fn.Pi));
        Close(2, beam.Through(RayMatrix.Free(1)).Curvature());
        Close(1, beam.Divergence(Fn.Pi));
        Close(Math.PI / 4, beam.Through(RayMatrix.Free(1)).GouyPhase());
        Assert.Throws<InvalidOperationException>(() => beam.Curvature());

        // lens f = 1 at the waist: q' = i/(1 - i) = -1/2 + i/2
        var focused = beam.Through(RayMatrix.ThinLens(1));
        Close(-0.5, focused.Position);
        Close(0.5, focused.RayleighRange);

        // flat interface into n = 3/2: the Rayleigh range grows by 3/2, the radius stays
        var inside = beam.Through(RayMatrix.Interface(1, E(3, 2)));
        Close(1.5, inside.RayleighRange);
        Close(1, inside.WaistRadius((Fn.Pi * 2 / 3).Tidy()));
    }

    [Fact]
    public void Lengths()
    {
        var (distance, magnification) = Lens.Image(new Quantity(100, "mm"), new Quantity(R(3, 10), "m"));
        Assert.Equal(150.0, distance.In("mm").ToDouble(), 1e-12);
        Close(-0.5, magnification);

        // z_R = pi w0^2/lambda with w0 = 1 mm and lambda = 500 nm
        var beam = Optics.GaussianBeam.FromWaist(new Quantity(1, "mm"), new Quantity(500, "nm"));
        Close(Math.PI * 2, beam.RayleighRange);
    }
}
