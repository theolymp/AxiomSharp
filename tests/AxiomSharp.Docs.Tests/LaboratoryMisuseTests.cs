using AxiomSharp.Chemistry;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Physics;

namespace AxiomSharp.Docs.Tests;

public class LaboratoryMisuseTests
{
    [Fact]
    public void DrawingsNameTheirCurvesAndAxes()
    {
        var parent = Nuclide.WithHalfLife(5.0.Hours());
        var decay = new DecayChain(parent >> Nuclide.Stable()).Starting((parent, 1_000_000)).ToSvg(20.0.Hours());
        Assert.Contains(">nuclide 2<", decay, StringComparison.Ordinal);
        Assert.Contains(">t in h<", decay, StringComparison.Ordinal);
        Assert.Contains(">amount in 1e6<", decay, StringComparison.Ordinal);

        var uniaxial = StressTensor.Plane(200.0.Megapascals(), 0, 0).ToSvg();
        Assert.Contains(">s2 = s3 = 0<", uniaxial, StringComparison.Ordinal);
        Assert.Contains(">s1 = 200<", uniaxial, StringComparison.Ordinal);
        Assert.Contains(">sigma in MPa<", uniaxial, StringComparison.Ordinal);
        Assert.Contains(">tau in MPa<", uniaxial, StringComparison.Ordinal);
        var pressure = StressTensor.Spatial(5000, 5000, 5000, 0, 0, 0).ToSvg();
        Assert.Contains(">s1 = s2 = s3 = 5<", pressure, StringComparison.Ordinal);
        Assert.Contains("r=\"5\" fill=\"#1f77b4\"", pressure, StringComparison.Ordinal);

        var metal = Scatterer.Of(29);
        var crystal = new Crystal(CrystalLattice.Cubic(0.4.Nanometers()), metal.At(0, 0, 0));
        Assert.Contains(">2\u03b8 in degrees<", crystal.DiffractionSvg(0.154.Nanometers()), StringComparison.Ordinal);
    }

    [Fact]
    public void TextsDescribeTheObjectsAndLeaveOutMissingValues()
    {
        var parent = Nuclide.WithHalfLife(new Rational(2).Seconds());
        var end = Nuclide.Stable();
        var run = new DecayChain(parent >> end).Starting((parent, 8));
        Assert.Equal("parent -> end; at t = 0: parent = 8", run.ToString());
        Assert.Equal("no maximum", run.Maximum(end).ToString());
        var group = PointGroup.Generate(SymmetryOperation.Inversion);
        Assert.Equal("group of order 2, 2 classes: 1 x Identity of order 1, 1 x Inversion of order 2", group.ToString());
        Assert.DoesNotContain("AxiomSharp.", StressTensor.Plane(1, 2, 3).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("AxiomSharp.", new IsotropicMaterial(100, new Rational(1, 4)).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("AxiomSharp.", LorentzTransformation.Identity.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WrongInputsAreRejectedWithTheReason()
    {
        var parent = Nuclide.WithDecayConstant(new Rational(1));
        var end = Nuclide.Stable();

        Assert.Contains("more than 1", Assert.Throws<ArgumentException>(
            () => new DecayChain(parent.To(end, new Rational(2, 3)), parent.To(Nuclide.Stable(), new Rational(2, 3)))).Message);
        Assert.Contains("cannot decay", Assert.Throws<ArgumentException>(() => new DecayChain(end >> parent)).Message);
        Assert.Contains("cycle", Assert.Throws<ArgumentException>(
            () => { var other = Nuclide.WithDecayConstant(new Rational(2)); _ = new DecayChain(parent >> other, other >> parent); }).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => Nuclide.WithDecayConstant(new Rational(0)));
        Assert.Throws<InvalidOperationException>(() => end.HalfLife);
        Assert.ThrowsAny<ArgumentException>(() => LorentzTransformation.Boost(new Rational(299_792_458)));
        Assert.Contains("bonded to itself", Assert.Throws<ArgumentException>(
            () => { var c = PiAtom.Carbon(); _ = new PiSystem(c - c); }).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => PiSystem.Ring(6).Solve(-7));
        Assert.Throws<ArgumentOutOfRangeException>(() => PiSystem.Chain(PiSystem.MaximumAtoms + 1));
    }
}
