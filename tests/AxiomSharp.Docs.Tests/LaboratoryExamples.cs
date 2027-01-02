using AxiomSharp.Biology;
using AxiomSharp.Chemistry;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

public class LaboratoryExamples
{
    private static double D(Expression e) => e.Evaluate(30).ToDouble();

    [Fact]
    public void DecayChains()
    {
        #region DecayChains
        // example half-lives, not data of real nuclides
        var mother = Nuclide.WithHalfLife(30.0.Days());
        var daughter = Nuclide.WithHalfLife(2.0.Days());
        var end = Nuclide.Stable();
        var chain = new DecayChain(mother >> daughter, daughter >> end);

        var run = chain.Starting((mother, 1_000_000));
        var formula = run[daughter];                          // exact, in run.Time (seconds)
        var later = run.Amount(daughter, 10.0.Days());
        var peak = run.Maximum(daughter);                     // Status: Exact
        var kind = chain.Equilibrium(mother, daughter);       // Transient
        var ratio = chain.ActivityRatioLimit(mother, daughter); // 15/14
        var svg = run.ToSvg(60.0.Days());
        #endregion

        Assert.Equal(DecayMaximumStatus.Exact, peak.Status);
        Assert.Equal(DecayEquilibrium.Transient, kind);
        Assert.Equal(new Rational(15, 14), ((ConstantExpression)ratio).Value);
        // N_d = N0 l_p/(l_d - l_p) (e^(-l_p t) - e^(-l_d t))
        var (lp, ld) = (Math.Log(2) / 30, Math.Log(2) / 2);
        Assert.Equal(1e6 * lp / (ld - lp) * (Math.Exp(-10 * lp) - Math.Exp(-10 * ld)), D(later), 1e-3);
        Assert.StartsWith("<svg", svg);
        Assert.NotNull(formula);
    }

    [Fact]
    public void Relativistic()
    {
        #region Relativistic
        var first = LorentzTransformation.Boost(new Rational(3, 5).OfLightSpeed());
        var second = LorentzTransformation.Boost(0, new Rational(4, 5).OfLightSpeed());
        var (boost, beta, rotation, cosine) = (second * first).Decompose(); // cosine: 35/37

        var decay = Relativity.Decay(5.0.Kilograms(), 2.0.Kilograms(), 1.0.Kilograms());
        var trip = new Worldline(
            new SpacetimeEvent(0),
            new SpacetimeEvent(5, new Rational(3 * 299_792_458)),
            new SpacetimeEvent(10));
        var clock = trip.ProperTime;                           // 8 s
        var diagram = trip.ToSvg(new Rational(1, 2).OfLightSpeed());
        #endregion

        Assert.Equal(35.0 / 37, D(cosine), 1e-12);
        Assert.Equal(DecayKinematics.Allowed, decay.Status);
        Assert.Equal(8.0, D(clock.Value), 1e-12);
        Assert.Equal(3, beta.Length);
        Assert.NotNull(boost);
        Assert.NotNull(rotation);
        Assert.StartsWith("<svg", diagram);
    }

    [Fact]
    public void StressAndStrain()
    {
        #region StressAndStrain
        var stress = StressTensor.Plane(40.0.Megapascals(), -40.0.Megapascals(), 30.0.Megapascals());
        var largest = stress.Principal[0];                     // 50 MPa along (3, 1, 0)
        var shear = stress.MaximumShear;                       // 50 MPa
        var verdict = stress.Compare(95.0.Megapascals());      // Tresca yields, von Mises does not
        var circle = stress.ToSvg();

        var steel = new IsotropicMaterial(200_000.0.Megapascals(), new Rational(3, 10)); // example values
        var strain = PlaneStrain.FromRosette(RosetteKind.Rectangular,
            new Rational(1, 1000), new Rational(3, 5000), new Rational(-1, 5000));
        var surface = steel.PlaneStress(strain);
        #endregion

        Assert.Equal(50e6, D(largest.Stress.Value), 1e-3);
        var n = largest.Directions[0];
        Assert.Equal(3.0, D(n[0]) / D(n[1]), 1e-12);
        Assert.Equal(50e6, D(shear.Value), 1e-3);
        Assert.Equal(YieldVerdict.Yields, verdict.Tresca);
        Assert.Equal(YieldVerdict.Elastic, verdict.VonMises);
        // E/(1 - nu^2) (ex + nu ey) = 200000/0.91 * 0.00094 MPa
        Assert.Equal(200_000e6 / 0.91 * 0.00094, D(surface.Sx.Value), 1e-3);
        Assert.StartsWith("<svg", circle);
    }

    [Fact]
    public void HuckelAndIsotopes()
    {
        #region Huckel
        var benzene = PiSystem.Ring(6).Solve();
        var rule = benzene.Rule;                               // Aromatic
        var stabilisation = benzene.DelocalisationX;           // 2 (times beta)

        var c = PiAtom.Carbon();
        var oxygen = PiAtom.Hetero(1, 1);                      // h is an example value
        var carbonyl = new PiSystem(c - oxygen).Solve();
        var charge = carbonyl.AtomCharge(c);                   // positive, exact
        var scheme = carbonyl.ToSvg();
        #endregion

        #region Isotopes
        // example values of a sample, not measured data
        var chlorine = new IsotopeSample(Element.Of("Cl"),
            new Isotope(35, 35.0.GramsPerMole(), new Rational(3, 4)),
            new Isotope(37, 37.0.GramsPerMole(), new Rational(1, 4)));
        var pattern = IsotopePattern.Of("Cl2", chlorine);
        var lines = pattern.NominalPeaks;                      // 70, 72, 74 with 9/16, 6/16, 1/16
        #endregion

        Assert.Equal(HuckelRule.Aromatic, rule);
        Assert.Equal(new Rational(2), ((ConstantExpression)stabilisation!.Value).Value);
        Assert.True(charge.IsExact);
        Assert.True(D(charge.Value) > 0);
        Assert.StartsWith("<svg", scheme);
        Assert.Equal([new Rational(9, 16), new Rational(3, 8), new Rational(1, 16)], lines.Select(l => l.Probability));
    }

    [Fact]
    public void SymmetryAndCrystals()
    {
        #region Symmetry
        var fourfold = SymmetryOperation.Rotation(0, 0, 1, 4);
        var twofold = SymmetryOperation.Rotation(1, 0, 0, 2);
        var mirror = SymmetryOperation.Reflection(0, 0, 1);
        var group = PointGroup.Generate(fourfold, twofold, mirror);
        var order = group.Order;                               // 16 (D4h)
        var classes = group.ConjugacyClasses.Length;           // 10

        var tetrahedron = PointGroup.Of(
            new LabelledPoint(1, 1, 1), new LabelledPoint(1, -1, -1),
            new LabelledPoint(-1, 1, -1), new LabelledPoint(-1, -1, 1)); // 24 operations
        #endregion

        #region Crystals
        var cell = CrystalLattice.Cubic(0.4.Nanometers());
        var spacing = cell.PlaneSpacing(new MillerIndex(1, 1, 1));
        var zone = CrystalLattice.ZoneAxis(new(1, 1, 0), new(0, 1, 1)); // [1 -1 1]

        var metal = Scatterer.Of(29);                          // an example factor
        var half = new Rational(1, 2);
        var faceCentred = new Crystal(cell,
            metal.At(0, 0, 0), metal.At(half, half, 0), metal.At(half, 0, half), metal.At(0, half, half));
        var missing = faceCentred.Bragg(new(1, 0, 0), 0.154.Nanometers()); // Extinct
        var present = faceCentred.Bragg(new(1, 1, 1), 0.154.Nanometers()); // Allowed
        var powder = faceCentred.DiffractionSvg(0.154.Nanometers());
        #endregion

        Assert.Equal(16, order);
        Assert.Equal(10, classes);
        Assert.Equal(24, tetrahedron.Order);
        Assert.Equal(0.4e-9 / Math.Sqrt(3), D(spacing.Value), 1e-20);
        Assert.Equal(new DirectionIndex(1, -1, 1), zone);
        Assert.Equal(ReflectionStatus.Extinct, missing.Status);
        Assert.Equal(ReflectionStatus.Allowed, present.Status);
        Assert.StartsWith("<svg", powder);
    }

    [Fact]
    public void PedigreesAndSexLinkage()
    {
        #region Pedigrees
        var vision = Gene.Simple("vision", "B", "b");
        var carrier = GenePair.Of(vision.Dominant, vision.Recessive);
        var cross = XLinkedCross.Of(carrier, vision.Dominant);
        var affected = GenePair.Of(vision.Recessive, vision.Recessive).Trait;
        var sons = cross.Phenotype(Sex.Male, affected);        // 1/4 of all children

        var family = new Pedigree();
        var mother = family.Add("mother");
        var father = family.Add("father");
        var sick = family.Add("first", mother, father);
        var next = family.Add("second", mother, father);

        var healthy = carrier.Trait;
        var analysis = new PedigreeAnalysis(Linkage.Autosomal,
                (vision.Dominant, new Rational(99, 100)), (vision.Recessive, new Rational(1, 100)))
            .Observe(mother, healthy).Observe(father, healthy).Observe(sick, affected).Observe(next, healthy);
        var risk = analysis.Probability(next, carrier);        // 2/3

        var pair = Gene.Simple("seed", "Y", "y");
        var f2 = Cross.Of(Parent.Of(GenePair.Of(pair.Dominant, pair.Recessive)), Parent.Of(GenePair.Of(pair.Dominant, pair.Recessive)));
        var test = f2.ChiSquare(
            ([GenePair.Of(pair.Dominant, pair.Dominant)], 80),
            ([GenePair.Of(pair.Recessive, pair.Recessive)], 20)); // statistic 4/3
        var square = Cross.PunnettSvg(Parent.Of(carrier), Parent.Of(carrier));
        #endregion

        Assert.Equal(new Rational(1, 4), ((ConstantExpression)sons).Value);
        Assert.Equal(new Rational(2, 3), risk);
        Assert.Equal(new Rational(4, 3), ((ConstantExpression)test.TestStatistic).Value);
        Assert.StartsWith("<svg", square);
    }
}
