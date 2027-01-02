using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Chemistry.Tests;

public class StructureTests
{
    private static Rational R(int n, int d = 1) => new(n, d);

    private static double D(Expression e) => e.Evaluate(30).ToDouble();

    [Theory]
    [InlineData(3, true)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(7, false)]
    public void HuckelLevelsFollowTheCosineFormulas(int n, bool ring)
    {
        var levels = (ring ? PiSystem.Ring(n) : PiSystem.Chain(n)).Solve().Levels;
        var expected = Enumerable.Range(0, n).Select(k => 2 * Math.Cos(ring ? 2 * Math.PI * k / n : Math.PI * (k + 1) / (n + 1)))
            .OrderByDescending(x => x).ToArray();
        var found = levels.SelectMany(l => Enumerable.Repeat(D(l.X), l.Degeneracy)).ToArray();
        Assert.Equal(n, found.Length);
        for (var i = 0; i < n; i++)
        {
            Assert.Equal(expected[i], found[i], 1e-10);
        }
    }

    [Fact]
    public void LargestSystemsAreSolvedQuickly()
    {
        var atoms = Enumerable.Range(0, PiSystem.MaximumAtoms).Select(_ => PiAtom.Carbon()).ToArray();
        var chain = new PiSystem([.. Enumerable.Range(1, atoms.Length - 1).Select(i => atoms[i - 1] - atoms[i])]);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var solved = chain.Solve();
        var total = solved.TotalX;
        var value = total.Value.Evaluate(30).ToDouble();
        var ring = PiSystem.Ring(40).Solve();
        var ringValue = ring.TotalX.Value.Evaluate(30).ToDouble();
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(8), $"{clock.Elapsed}");

        // chain of n atoms: x_k = 2 cos(k pi / (n + 1)), the sum over the filled half is 1/sin(pi/(2n+2)) - 1, twice
        Assert.Equal(2 * (1 / Math.Sin(Math.PI / 82) - 1), value, 1e-9);
        Assert.True(total.ErrorBound < new Rational(1, 1_000_000_000_000));

        // ring of 40 = 4m: total 4 cot(pi / 40) * 1
        Assert.Equal(4 / Math.Tan(Math.PI / 40), ringValue, 1e-9);
    }

    [Fact]
    public void BenzeneButadieneAndCyclobutadiene()
    {
        var benzene = PiSystem.Ring(6).Solve();
        Assert.Equal(HuckelRule.Aromatic, benzene.Rule);
        Assert.Equal(R(2), ((ConstantExpression)benzene.DelocalisationX!.Value).Value);
        var (a, b) = (benzene.System.Atoms[0], benzene.System.Atoms[1]);
        Assert.Equal(R(2, 3), ((ConstantExpression)benzene.BondOrder(a, b).Value).Value);
        Assert.True(benzene.BondOrder(a, b).IsExact);
        Assert.Equal(0, D(benzene.AtomCharge(a).Value), 1e-12);

        var butadiene = PiSystem.Chain(4).Solve();
        var atoms = butadiene.System.Atoms;
        Assert.Equal(2 / Math.Sqrt(5), D(butadiene.BondOrder(atoms[0], atoms[1]).Value), 1e-10);
        Assert.Equal(1 / Math.Sqrt(5), D(butadiene.BondOrder(atoms[1], atoms[2]).Value), 1e-10);
        Assert.Equal(2 * Math.Sqrt(5) - 4, D(butadiene.DelocalisationX!.Value), 1e-10);
        Assert.Equal(HuckelRule.NotApplicable, butadiene.Rule);

        var square = PiSystem.Ring(4).Solve();
        Assert.Equal(HuckelRule.Antiaromatic, square.Rule);
        Assert.Equal(2, square.Unpaired);
        var five = PiSystem.Ring(5).Solve(-1);
        Assert.Equal(HuckelRule.Aromatic, five.Rule);
        Assert.Equal(-0.2, D(five.AtomCharge(five.System.Atoms[2]).Value), 1e-10);

        // certified intervals for an irreducible cubic, rounded densities that still add up to the electrons
        var seven = PiSystem.Ring(7).Solve(1);
        Assert.Contains(seven.Levels, l => !l.IsExact);
        Assert.Equal(1.0, seven.System.Atoms.Sum(x => D(seven.AtomCharge(x).Value)), 1e-20 + 1e-9);
        Assert.Contains("<svg", seven.ToSvg());
    }

    [Fact]
    public void HeteroAtomsAndMisuse()
    {
        var c = PiAtom.Carbon();
        var o = PiAtom.Hetero(1, 1);
        var carbonyl = new PiSystem(c - o).Solve();
        // x^2 - x - 1 = 0
        Assert.Equal((1 + Math.Sqrt(5)) / 2, D(carbonyl.Levels[0].X), 1e-12);
        Assert.True(D(carbonyl.AtomCharge(c).Value) > 0);
        Assert.Null(carbonyl.DelocalisationX);
        Assert.Throws<ArgumentException>(() => new PiSystem(c - c));
        Assert.Throws<ArgumentException>(() => new PiSystem(c - o, o - c));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PiSystem(c - o).Solve(3));
        Assert.Throws<ArgumentException>(() => carbonyl.AtomCharge(PiAtom.Carbon()));
    }

    [Fact]
    public void IsotopePatternAgreesWithEnumeration()
    {
        // example values, not measured data
        var chlorine = new IsotopeSample(Element.Of("Cl"), new Isotope(35, 35.0.GramsPerMole(), R(3, 4)), new Isotope(37, 37.0.GramsPerMole(), R(1, 4)));
        var carbon = new IsotopeSample(Element.Of("C"), new Isotope(12, 12.0.GramsPerMole(), R(9, 10)), new Isotope(13, 13.0.GramsPerMole(), R(1, 10)));
        var pattern = IsotopePattern.Of("CCl2", carbon, chlorine);
        Assert.Equal(new[] { 82, 83, 84, 85, 86, 87 }, pattern.NominalPeaks.Select(p => p.MassNumber));
        Assert.Equal(R(9, 10) * R(9, 16), pattern.NominalPeaks[0].Probability);
        Assert.Equal(R(1), pattern.Peaks.Aggregate(R(0), (s, p) => s + p.Probability));
        var mean = pattern.Peaks.Aggregate(R(0), (s, p) => s + p.Probability * ((ConstantExpression)p.Mass.Value).Value);
        Assert.Equal(mean, ((ConstantExpression)pattern.MeanMass.Value).Value);
        Assert.Throws<ArgumentException>(() => IsotopePattern.Of("CCl2", chlorine));
        Assert.Throws<ArgumentException>(() => new IsotopeSample(Element.Of("C"), new Isotope(12, 12, R(1, 2))));
    }

    private static void CheckClosed(PointGroup group)
    {
        var set = group.Elements.ToHashSet();
        Assert.All(group.Elements, a => Assert.All(group.Elements, b => Assert.Contains(a * b, set)));
        Assert.Equal(group.Order, group.ConjugacyClasses.Sum(c => c.Length));
        Assert.All(group.ConjugacyClasses, c => Assert.Equal(0, group.Order % c.Length));
    }

    [Fact]
    public void GroupOrdersAndClasses()
    {
        var c4 = SymmetryOperation.Rotation(0, 0, 1, 4);
        var c2 = SymmetryOperation.Rotation(1, 0, 0, 2);
        var mirror = SymmetryOperation.Reflection(0, 0, 1);
        var d4h = PointGroup.Generate(c4, c2, mirror);
        Assert.Equal(16, d4h.Order);
        Assert.Equal(10, d4h.ConjugacyClasses.Length);
        CheckClosed(d4h);
        var d6 = PointGroup.Generate(SymmetryOperation.Rotation(0, 0, 1, 6), c2);
        Assert.Equal(12, d6.Order);
        CheckClosed(d6);
        var octahedral = PointGroup.Generate(c4, SymmetryOperation.Rotation(1, 1, 1, 3), SymmetryOperation.Inversion);
        Assert.Equal(48, octahedral.Order);
        Assert.Equal(10, octahedral.ConjugacyClasses.Length);
        Assert.Equal(SymmetryKind.Rotoreflection, SymmetryOperation.ImproperRotation(0, 0, 1, 4).Kind);
        Assert.Equal(4, SymmetryOperation.ImproperRotation(0, 0, 1, 4).Order);
        Assert.Throws<ArgumentException>(() => SymmetryOperation.FromRows(1, 0, 0, 0, 1, 0, 0, 0, 2));
    }

    [Fact]
    public void GroupsOfPointSets()
    {
        LabelledPoint P(int x, int y, int z, string label = "a") => new(x, y, z, label);
        var octahedron = PointGroup.Of(P(1, 0, 0), P(-1, 0, 0), P(0, 1, 0), P(0, -1, 0), P(0, 0, 1), P(0, 0, -1));
        Assert.Equal(48, octahedron.Order);
        CheckClosed(octahedron);
        var tetrahedron = PointGroup.Of(P(1, 1, 1), P(1, -1, -1), P(-1, 1, -1), P(-1, -1, 1));
        Assert.Equal(24, tetrahedron.Order);
        // planar square: D4h; with two kinds alternating: D2h
        Assert.Equal(16, PointGroup.Of(P(1, 0, 0), P(0, 1, 0), P(-1, 0, 0), P(0, -1, 0)).Order);
        Assert.Equal(8, PointGroup.Of(P(1, 0, 0), P(0, 1, 0, "b"), P(-1, 0, 0), P(0, -1, 0, "b")).Order);
        Assert.Throws<ArgumentException>(() => PointGroup.Of(P(1, 0, 0), P(-1, 0, 0)));
    }

    [Fact]
    public void LatticeGeometry()
    {
        var cubic = CrystalLattice.Cubic(new Rational(3, 10_000_000_000));
        var d = D(cubic.PlaneSpacing(new(1, 1, 0)).Value);
        Assert.Equal(3e-10 / Math.Sqrt(2), d, 1e-20);
        Assert.Equal(R(1, 1), ((ConstantExpression)cubic.AngleBetween(new MillerIndex(1, 0, 0), new MillerIndex(2, 0, 0)).Cosine).Value);
        Assert.Equal(Math.PI / 4, D(cubic.AngleBetween(new MillerIndex(1, 0, 0), new MillerIndex(1, 1, 0)).Angle.Value), 1e-12);
        var zone = CrystalLattice.ZoneAxis(new(1, 1, 0), new(0, 1, 1));
        Assert.Equal(new DirectionIndex(1, -1, 1), zone);
        var hexagonal = CrystalLattice.Hexagonal(R(1), R(2));
        // 1/d^2 = 4(h^2+hk+k^2)/(3a^2) + l^2/c^2
        Assert.Equal(1 / Math.Sqrt(4.0 * 7 / 3 + 9 / 4.0), D(hexagonal.PlaneSpacing(new(2, 1, 3)).Value), 1e-12);
        Assert.Equal(Math.PI * 2 / 3, D(hexagonal.AngleBetween(new DirectionIndex(1, 0, 0), new DirectionIndex(0, 1, 0)).Angle.Value), 1e-12);
        Assert.Throws<ArgumentException>(() => CrystalLattice.Triclinic(1, 1, 1, R(9, 10), R(9, 10), R(-9, 10)));
        Assert.Throws<ArgumentException>(() => cubic.PlaneSpacing(default));
    }

    [Fact]
    public void StructureFactorsAgreeWithDirectSummation()
    {
        var a = Scatterer.Of(11);
        var b = Scatterer.Of(17);
        var h = R(1, 2);
        var salt = new Crystal(CrystalLattice.Cubic(R(5)), a.At(0, 0, 0), a.At(h, h, 0), a.At(h, 0, h), a.At(0, h, h),
            b.At(h, 0, 0), b.At(0, h, 0), b.At(0, 0, h), b.At(h, h, h), a.At(R(1, 3), R(1, 5), 0));
        foreach (var plane in new MillerIndex[] { new(1, 0, 0), new(1, 1, 1), new(2, 0, 0), new(3, -1, 2) })
        {
            var direct = salt.Basis.Aggregate(Complex.Zero, (s, atom) => s + atom.Kind.Factor.ToDouble()
                * Complex.FromPolarCoordinates(1, 2 * Math.PI * (plane.H * atom.X + plane.K * atom.Y + plane.L * atom.Z).ToDouble()));
            var exact = salt.StructureFactor(plane).ToComplex();
            Assert.Equal(direct.Real, exact.Real, 1e-9);
            Assert.Equal(direct.Imaginary, exact.Imaginary, 1e-9);
        }

        var body = new Crystal(CrystalLattice.Cubic(R(3)), a.At(0, 0, 0), a.At(h, h, h));
        Assert.Equal(ReflectionStatus.Extinct, body.Bragg(new(1, 0, 0), R(1)).Status);
        Assert.Equal(ReflectionStatus.Allowed, body.Bragg(new(1, 1, 0), R(1)).Status);
        Assert.Equal(ReflectionStatus.OutOfRange, body.Bragg(new(1, 1, 0), R(5)).Status);
        var pattern = body.PowderPattern(R(1), 3);
        Assert.Equal(new MillerIndex(1, 1, 0), pattern[0].Plane);
        Assert.Equal(12, pattern[0].Multiplicity);
        Assert.All(pattern, l => Assert.Equal(0, (l.Plane.H + l.Plane.K + l.Plane.L) % 2));
        Assert.Contains("<svg", body.DiffractionSvg(R(1), 3));
    }
}
