using AxiomSharp.Biology;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Dynamics;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class BiologyExamples
{
    [Fact]
    public void Sequences()
    {
        #region Sequences
        var dna = Dna.Parse("ATGGCCTAA");
        var other = dna.ReverseComplement();                        // TTAGGCCAT
        var protein = dna.Transcribe().Translate();                 // MA
        var result = Alignment.Align(Dna.Parse("GATTACA"), Dna.Parse("GCATGCT"), Scoring.Simple(1, -1, -1));
        var (score, count) = (result.Score, result.Count);          // 0, the number of best alignments
        var distance = Alignment.EditDistance<char>("kitten".ToCharArray(), "sitting".ToCharArray()); // 3
        #endregion

        Assert.Equal(Dna.Parse("TTAGGCCAT"), other);
        Assert.Equal(Protein.Parse("MA"), protein);
        Assert.Equal((Rational.Zero, result.All.Count()), (score, (int)count));
        Assert.Equal(3, distance);
    }

    [Fact]
    public void Heredity()
    {
        #region Heredity
        var a = Gene.Simple("seed shape", "A", "a");
        var b = Gene.Simple("seed colour", "B", "b");
        var r = Expression.Variable("r");
        var parent = Parent.Linked((a.Dominant, b.Dominant), (a.Recessive, b.Recessive), r);
        var cross = Cross.Of(parent, parent);
        var recessive = cross.Phenotype(GenePair.Of(a.Recessive, a.Recessive), GenePair.Of(b.Recessive, b.Recessive)); // (1 - r)^2/4
        var exact = HardyWeinberg.ExactTest(new[,] { { 10, 2 }, { 0, 10 } });

        var family = new Pedigree();
        var (mother, father) = (family.Add("mother"), family.Add("father"));
        var (son, daughter) = (family.Add("son", mother, father), family.Add("daughter", mother, father));
        var f = family.Inbreeding(family.Add("child", daughter, son)); // 1/4
        #endregion

        Assert.Equal(new Rational(81, 400), recessive.Evaluate(("r", new Rational(1, 10))));
        Assert.True(exact < new Rational(1, 1000));
        Assert.Equal(new Rational(1, 4), f);
    }

    [Fact]
    public void Populations()
    {
        #region Populations
        var moran = new Moran(10, 2);
        var fixation = moran.FixationProbability();                  // 512/1023
        var symbolic = new Moran(3, Expression.Variable("r")).FixationProbability();
        var time = new WrightFisher(2, 2).ExpectedAbsorptionTime();  // 9/5
        var rounded = new WrightFisher(200, new Rational(11, 10)).FixationProbability(1, 20);
        var heterozygosity = new WrightFisher(8).Heterozygosity(4, 2); // 1/2, 7/16, 49/128
        #endregion

        Assert.InRange(rounded, new Rational(1, 6), new Rational(1, 5));
        Assert.Equal(Expression.Constant(new Rational(512, 1023)), fixation);
        Assert.Equal(new Rational(1, 3), symbolic.Evaluate(("r", 1)));
        Assert.Equal(Expression.Constant(new Rational(9, 5)), time);
        Assert.Equal([new Rational(1, 2), new Rational(7, 16), new Rational(49, 128)], heterozygosity.ToArray());
    }

    [Fact]
    public void Epidemics()
    {
        #region Epidemics
        var sir = Epidemic.Sir(Rates.Per(3, 4.Days()), Rates.Once(4.Days()));  // beta = 3 in 4 days
        var r0 = sir.Reproduction().Value;                                     // 3
        var herd = sir.Reproduction().HerdImmunityThreshold;                   // 2/3
        var end = sir.FinalSize();                                             // exact, with Lambert W
        var attacked = end.AttackedValue(20);                                  // 0.9405...
        var peak = sir.Peak();                                                 // 1 - (1 + ln 3)/3

        // the same for a model of your own: compartments and flows
        var s = Compartment.New();
        var i = Compartment.Infected();
        var model = new CompartmentModel(
            Flow.Birth(s, 5), Flow.Death(s, 1 * s.Size),
            Flow.Infection(s, i, s.Size * i.Size), Flow.Death(i, 2 * i.Size));
        var own = model.Reproduction().Value;                                  // 5/2
        #endregion

        Assert.Equal((Expression)3, r0);
        Assert.Equal((Expression)new Rational(2, 3), herd);
        Assert.InRange(attacked, new Rational(94, 100), new Rational(941, 1000));
        Assert.Equal(1 - (1 + Math.Log(3)) / 3, peak.Infected.EvaluateDouble(), 1e-12);
        Assert.Equal((Expression)new Rational(5, 2), own);
        Assert.Equal("i", i.Name);
    }

    [Fact]
    public void Growth()
    {
        #region Growth
        var growth = new LogisticGrowth(Rates.Once(2.Hours()), capacity: 1000, initial: 10);
        var half = growth.TimeTo(500).Value;                          // 2 h * ln 99
        var rate = LogisticGrowth.RateFor(1000, 10, 3600, 100).Value; // ln 11 per hour

        var x = Var.New();
        var y = Var.New();
        var model = new PredatorPrey(x, y, preyGrowth: 1, predation: 2, conversion: 3, predatorDeath: 4);
        var invariant = model.Invariant;                              // 3x - 4 ln x + 2y - ln y
        var check = model.Verify().Verdict;                           // Holds
        #endregion

        Assert.Equal(7200 * Math.Log(99), half.EvaluateDouble(), 1e-8);
        Assert.Equal(Math.Log(11) / 3600, rate.EvaluateDouble(), 1e-15);
        Assert.Equal(FlowVerdict.Holds, check);
        Assert.Equal(3 * 2 - 4 * Math.Log(2) + 2 * 3 - Math.Log(3), invariant.EvaluateDouble(("x", 2), ("y", 3)), 1e-12);
    }

    [Fact]
    public void Enzymes()
    {
        #region Enzymes
        var free = EnzymeState.New();
        var complex = EnzymeState.New();
        var blocked = EnzymeState.New();

        var s = Var.New();
        var i = Var.New();
        var substrate = Ligand.Substrate((Si<Concentration>)s);
        var inhibitor = Ligand.Inhibitor((Si<Concentration>)i);
        var product = Ligand.Product();

        var mechanism = new EnzymeMechanism(
            EnzymeStep.Binding(free, complex, substrate, Rates.PerMolarSecond(1_000_000)),
            EnzymeStep.Step(complex, free, 100),
            EnzymeStep.Step(complex, free, 50).Releasing(product),
            EnzymeStep.Binding(free, blocked, inhibitor, Rates.PerMolarSecond(1_000_000)),
            EnzymeStep.Step(blocked, free, 500));
        var state = mechanism.SteadyState(1);              // 1 mol/m^3 of enzyme, three spanning trees
        var v = state.Velocity().Value;                    // 1000 s / (6 i + 20 s + 3)

        var law = new MichaelisMentenLaw((Si<ReactionVelocity>)2, 0.5.MolesPerLiter(), competitive: 250);
        var speed = law.Velocity(500, 250).Value;          // 2/3 mol/(m^3 s)
        var km = law.MichaelisFrom((Si<ReactionVelocity>)speed, 500, 250).Value;  // 500 mol/m^3 again
        var left = law.SubstrateAt(100, 500).Value;        // Lambert W
        var back = law.TimeTo((Si<Concentration>)left, 500).Value;                // 100 s
        #endregion

        Assert.Equal(50.0 * 2 / (0.15 * (1 + 2 * 3) + 2), v.EvaluateDouble(("s", 2), ("i", 3)), 1e-12);
        Assert.Equal(3, state.TreeCount);
        Assert.Equal("1000 * s / (6 * i + 20 * s + 3)", state.Velocity().Value.ToString());
        Assert.Equal((Expression)new Rational(2, 3), speed);
        Assert.Equal((Expression)500, km);
        Assert.Equal(100.0, back.EvaluateDouble(), 1e-9);
    }

    [Fact]
    public void Descent()
    {
        #region Descent
        var human = Taxon.New();
        var chimp = Taxon.New();
        var gorilla = Taxon.New();
        var orang = Taxon.New();

        // made-up distances
        var distances = new DistanceMatrix(
            (human, chimp, 2), (human, gorilla, 6), (chimp, gorilla, 6),
            (human, orang, 10), (chimp, orang, 10), (gorilla, orang, 10));
        var ultrametric = distances.IsUltrametric;                          // true
        var built = distances.Upgma();
        var newick = built.Tree.ToNewick();   // (((human:1,chimp:1):2,gorilla:3):2,orang:5);
        var joined = distances.NeighbourJoining().ReproducesDistances;      // true

        var site = new Dictionary<Taxon, DnaBase> { [human] = DnaBase.A, [chimp] = DnaBase.A, [gorilla] = DnaBase.G, [orang] = DnaBase.G };
        var changes = built.Tree.Fitch(t => site[t]).Changes;               // 1
        var weighted = built.Tree.Sankoff(Enum.GetValues<DnaBase>(), (x, y) => x == y ? 0 : 2, t => site[t]).Cost; // 2

        var model = SubstitutionModel.Kimura(Rates.Per(2, 5.Days()), Rates.Once(10.Days()));
        var p = model.TransitionMatrix(1.Days());                           // exp(Qt), exact
        var d = SubstitutionModel.JukesCantorDistance(new Rational(1, 10)); // -3/4 ln(13/15)
        var status = SubstitutionModel.JukesCantorDistance(new Rational(4, 5)).Status; // Saturated
        #endregion

        Assert.True(ultrametric);
        Assert.Equal("(((human:1,chimp:1):2,gorilla:3):2,orang:5);", newick);
        Assert.True(joined);
        Assert.Equal(1, changes);
        Assert.Equal((Rational)2, weighted);
        Assert.Equal(1.0, Enumerable.Range(0, 4).Sum(j => p[0, j].EvaluateDouble()), 1e-12);
        Assert.Equal(-0.75 * Math.Log(13.0 / 15), d.Value.EvaluateDouble(), 1e-12);
        Assert.Equal(DistanceStatus.Saturated, status);
    }

    [Fact]
    public void MembraneAndSpikes()
    {
        #region Membrane
        var potassium = Ion.Of(1, 400, 20);                                  // charge, inside, outside
        var sodium = Ion.Of(1, 50, 440);
        var ek = MembranePotential.Nernst(potassium, 20.Celsius());          // exact, in volts
        var rest = MembranePotential.Goldman(20.Celsius(), (potassium, 1), (sodium, new Rational(1, 25)));
        var neuron = new LeakyNeuron(10.Megaohms(), 1.Nanofarads(), (-50).Millivolts(), (-65).Millivolts(),
            2.Milliseconds(), (-70).Millivolts());
        var firing = neuron.Drive(3.Nanoamperes());                          // interval with ln, exact
        var silent = neuron.Drive(1.Nanoamperes());                          // below the rheobase of 2 nA
        #endregion

        // 25.26 mV * ln(20/400) and 25.26 mV * ln(37.6/402)
        Assert.Equal(-0.07567, ek.Value.Evaluate().ToDouble(), 1e-5);
        Assert.Equal(-0.05986, rest.Value.Evaluate().ToDouble(), 1e-5);
        Assert.Equal(FiringStatus.Fires, firing.Status);
        // 2 ms + 10 ms * ln((-40 + 65) / (-40 + 50))
        Assert.Equal(0.002 + 0.01 * Math.Log(2.5), firing.Interval!.Value.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(FiringStatus.Silent, silent.Status);
    }

    [Fact]
    public void AxonAndCable()
    {
        #region Axon
        var cell = HodgkinHuxley.SquidAxonSample;                            // measured values, all replaceable
        var run = cell.Simulate(10.MicroamperesPerSquareCentimeter(), 50.Milliseconds());
        var blocked = cell with { SodiumConductance = 0 };                   // as with a sodium blocker
        var window = new FitzHughNagumo(new Rational(7, 10), new Rational(4, 5), new Rational(2, 25)).Hopf();
        var cable = new NerveCable(2.Micrometers(), 20000.OhmSquareCentimeters(), 100.OhmCentimeters(),
            1.MicrofaradsPerSquareCentimeter());
        var far = cable.Attenuation(1.Millimeters());                        // e^(-x/lambda)
        #endregion

        Assert.Equal(4, run.SpikeCount);
        Assert.Equal(0, blocked.Simulate(10.MicroamperesPerSquareCentimeter(), 50.Milliseconds()).SpikeCount);
        Assert.Equal(HopfStatus.TwoPoints, window.Status);
        Assert.Equal(0.331, window.Onset!.Current.Evaluate().ToDouble(), 1e-3);
        // lambda = sqrt(2 Ohm m^2 * 2 um / (2 * 1 Ohm m)) = 1.414 mm
        Assert.Equal(Math.Exp(-1 / Math.Sqrt(2)), far.Evaluate().ToDouble(), 1e-12);
    }
}
