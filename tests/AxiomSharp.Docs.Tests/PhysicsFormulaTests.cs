using AxiomSharp.Physics;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Docs.Tests;

/// <summary>Consistency tests of the whole formula catalogue (not documentation samples).</summary>
public class PhysicsFormulaTests
{
    // One test value per variable name, chosen so that every rearrangement (also the square roots) is real.
    internal static readonly Dictionary<string, Rational> Values = new()
    {
        ["s"] = 3,
        ["t"] = 2,
        ["v"] = 7,
        ["v0"] = 1,
        ["a"] = 2,
        ["m"] = 5,
        ["F"] = 11,
        ["E"] = 13,
        ["r"] = 4,
        ["F_AB"] = 3,
        ["F_BA"] = -3,
        ["p"] = 5,
        ["W"] = 17,
        ["P"] = 19,
        ["h"] = 3,
        ["k"] = 6,
        ["x"] = 2,
        ["T"] = 2,
        ["f"] = 2,
        ["V"] = 3,
        ["n"] = 1,
        ["U"] = 12,
        ["I"] = 3,
        ["R"] = 2,
        ["Q"] = 7,
        ["I1"] = 1,
        ["I2"] = 2,
        ["U1"] = 5,
        ["U2"] = 7,
        ["R1"] = 3,
        ["R2"] = 5,
        ["d_o"] = 5,
        ["d_i"] = 7,
        ["mu"] = new Rational(1, 3),
        ["N"] = 9,
        ["theta1"] = new Rational(1, 2),
        ["theta2"] = new Rational(1, 5),
        ["n1"] = 1,
        ["n2"] = 2,
        ["M"] = new Rational(-7, 5),
        ["L"] = 3,
        ["g"] = new Rational(980665, 100000),
        // rotation, waves, electrostatics, magnetism, thermodynamics and optics (I_S < I so that d is real,
        // f_r != f and c != v_s for the Doppler laws, eta != 1, m lambda / d = 1/4 for the grating)
        ["omega"] = 3,
        ["I_S"] = 1,
        ["d"] = 20,
        ["tau"] = 6,
        ["alpha"] = 2,
        ["lambda"] = 1,
        ["c"] = 11,
        ["f_r"] = 3,
        ["v_s"] = 1,
        ["v_o"] = 1,
        ["q1"] = 1,
        ["q2"] = 2,
        ["q"] = 3,
        ["C"] = 2,
        ["C1"] = 3,
        ["C2"] = 5,
        ["eps0"] = 2,
        ["eps_r"] = 3,
        ["A"] = 3,
        ["B"] = 2,
        ["l"] = 2,
        ["Phi"] = 5,
        ["dPhi"] = 3,
        ["dt"] = 2,
        ["mu0"] = 2,
        ["dT"] = 4,
        ["dl"] = 1,
        ["l0"] = 5,
        ["dU"] = 3,
        ["eta"] = new Rational(1, 2),
        ["T_c"] = 300,
        ["T_h"] = 500,
        ["p1"] = 2,
        ["V1"] = 3,
        ["p2"] = 4,
        ["V2"] = 5,
        ["D"] = 4,
        ["theta"] = new Rational(1, 5),
    };

    public static IEnumerable<object[]> Catalogue() => PhysicsFormulas.All.Select(f => new object[] { f.Name });

    private static PhysicalFormula Find(string name) => PhysicsFormulas.All.Single(f => f.Name == name);

    [Fact]
    public void CatalogueHasSeventyFormulas() => Assert.Equal(70, PhysicsFormulas.All.Count);

    [Theory]
    [MemberData(nameof(Catalogue))]
    public void EveryFormulaIsDimensionallyConsistent(string name)
        => Assert.True(Find(name).IsDimensionallyConsistent(), name);

    [Theory]
    [MemberData(nameof(Catalogue))]
    public void EverySolutionSatisfiesTheLaw(string name)
    {
        var formula = Find(name);
        foreach (var unknown in formula.Solvable)
        {
            var known = formula.Variables
                .Where(v => v.Name != unknown && v.DefaultValue is null)
                .Select(v => new Binding(v.Name, Values[v.Name]))
                .ToArray();
            var value = formula.Solve(unknown, known);

            var ctx = EvaluationContext.Of(known).With(unknown, value);
            foreach (var v in formula.Variables.Where(v => v.DefaultValue is not null && v.Name != unknown))
            {
                ctx = ctx.With(v.Name, v.DefaultValue!.Value);
            }

            var difference = formula.Left.Evaluate(ctx) - formula.Right.Evaluate(ctx);
            Assert.True(Rational.Abs(difference) < new Rational(1, BigInteger.Pow(10, 20)), $"{name}: {unknown}");
        }
    }

    [Fact]
    public void InconsistentDimensionsAreDetected()
    {
        var bad = new PhysicalFormula("bad", "test", Expression.Variable("s"), Expression.Variable("t") + Expression.Variable("v"),
            [new PhysicalVariable("s", "s", "x", "m"),
             new PhysicalVariable("t", "t", "x", "s"),
             new PhysicalVariable("v", "v", "x", "m/s")]);

        Assert.False(bad.IsDimensionallyConsistent());
    }

    [Fact]
    public void MissingValueNamesTheVariable()
    {
        var ex = Assert.Throws<ArgumentException>(() => PhysicsFormulas.Dynamics.NewtonSecondLaw.Solve("a", ("F", 1)));
        Assert.Contains("m", ex.Message);
    }

    [Fact]
    public void UnsolvableVariableIsRejected()
        => Assert.Throws<ArgumentException>(() => PhysicsFormulas.Kinematics.Displacement.SolveFor("t"));

    [Fact]
    public void SolveAll_PolynomialUnknowns()
    {
        var displacement = PhysicsFormulas.Kinematics.Displacement;
        // s = v0 t + a t^2/2 with s = 8, v0 = 2, a = 2: t^2 + 2t - 8 = (t - 2)(t + 4) = 0
        Assert.Equal([new Rational(-4), new Rational(2)], displacement.SolveAll("t", ("s", 8), ("v0", 2), ("a", 2)));
        // two roots: Solve refuses to choose
        Assert.Throws<ArgumentException>(() => displacement.Solve("t", ("s", 8), ("v0", 2), ("a", 2)));
        // a = 0 leaves the linear law s = v0 t: one root, so Solve returns it
        Assert.Equal(new Rational(2), displacement.Solve("t", ("s", 10), ("v0", 5), ("a", 0)));
        // t^2 + 2t - 2 = 0 (s = 2, v0 = 2, a = 2): t = -1 -+ sqrt 3, irrational, to Digits digits
        var irrational = displacement.SolveAll("t", ("s", 2), ("v0", 2), ("a", 2));
        double sqrt3 = Math.Sqrt(3);
        Assert.Equal(2, irrational.Count);
        Assert.True(Math.Abs(irrational[0].ToDouble() - (-1 - sqrt3)) < 1e-14);
        Assert.True(Math.Abs(irrational[1].ToDouble() - (-1 + sqrt3)) < 1e-14);
        // the root satisfies the quadratic to the working accuracy (30 digits by default)
        var t = irrational[1];
        Assert.True(Rational.Abs(t * t + 2 * t - 2) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)));
        // no solution: s = 5 with v0 = a = 0, and no real solution: t^2 + 2t + 8 = 0 (s = -8)
        Assert.Throws<ArgumentException>(() => displacement.SolveAll("t", ("s", 5), ("v0", 0), ("a", 0)));
        Assert.Empty(displacement.SolveAll("t", ("s", -8), ("v0", 2), ("a", 2)));

        // v^2 = v0^2 + 2 a s = 9 + 16: both signs; Solve keeps the listed non-negative root
        var both = PhysicsFormulas.Kinematics.VelocitySquared.SolveAll("v", ("v0", 3), ("a", 2), ("s", 4));
        Assert.Equal([new Rational(-5), new Rational(5)], both);
        Assert.Equal(new Rational(5), PhysicsFormulas.Kinematics.VelocitySquared.Solve("v", ("v0", 3), ("a", 2), ("s", 4)));

        // r in a = v^2 / r is not polynomial: the listed rearrangement r = v^2/a is used
        Assert.Equal([new Rational(8)], PhysicsFormulas.Kinematics.CentripetalAcceleration.SolveAll("r", ("a", 2), ("v", 4)));
    }

    [Fact]
    public void SolveAll_UnknownInDenominator()
    {
        // Coulomb F = k q1 q2 / r^2 with F = 9, k = 4, q1 = 1, q2 = 9: r^2 = 36/9 = 4, r = -2 or 2
        Assert.Equal([new Rational(-2), new Rational(2)],
            PhysicsFormulas.Electrostatics.Coulomb.SolveAll("r", ("F", 9), ("k", 4), ("q1", 1), ("q2", 9)));
        // thin lens 1/f = 1/d_o + 1/d_i with f = 1/10, d_i = 1/5: 1/d_o = 10 - 5, d_o = 1/5
        Assert.Equal([new Rational(1, 5)],
            PhysicsFormulas.Optics.ThinLens.SolveAll("d_o", ("f", new Rational(1, 10)), ("d_i", new Rational(1, 5))));
        // f = d_i leaves 1/d_o = 0: no solution
        Assert.Throws<ArgumentException>(() => PhysicsFormulas.Optics.ThinLens.SolveAll("d_o", ("f", 1), ("d_i", 1)));

        // y = (x^2 - 1)/(x - 1) with y = 2: N = x^2 - 1 - 2(x - 1) = (x - 1)^2 has the root 1, a pole: discarded
        var x = Expression.Variable("x");
        var law = new PhysicalFormula("test", "test", Expression.Variable("y"), (x * x - 1) / (x - 1),
            [new PhysicalVariable("x", "x", "x", ""), new PhysicalVariable("y", "y", "y", "")]);
        Assert.Empty(law.SolveAll("x", ("y", 2)));
        Assert.Equal([new Rational(2)], law.SolveAll("x", ("y", 3)));
    }

    [Fact]
    public void ConstantsAreExactDefinitions()
    {
        Assert.Equal(new Rational(299_792_458), PhysicalConstants.SpeedOfLight);
        Assert.Equal(new Rational(1_602_176_634, BigInteger.Pow(10, 28)), PhysicalConstants.ElementaryCharge);
        // R = N_A k_B = 8.31446261815324 J/(mol K)
        Assert.Equal(new Rational(831_446_261_815_324, BigInteger.Pow(10, 14)), PhysicalConstants.GasConstant);
        // h * c = 6.62607015e-34 * 299792458
        Assert.Equal(new Rational(662_607_015 * (BigInteger)299_792_458, BigInteger.Pow(10, 42)),
            PhysicalConstants.Planck * PhysicalConstants.SpeedOfLight);
    }

    [Fact]
    public void WeightUsesStandardGravityByDefault()
        => Assert.Equal(new Rational(980665, 100000) * 10, PhysicsFormulas.Dynamics.Weight.Solve("F", ("m", 10)));

    [Fact]
    public void SnellRefractionApproximatesToContextDigits()
    {
        // theta1 = 1/2 rad, theta2 = 1/5 rad: n2 = n1 sin(theta1) / sin(theta2) with n1 = 1
        var n2 = PhysicsFormulas.Optics.Snell.Solve("n2", ("n1", 1), ("theta1", new Rational(1, 2)), ("theta2", new Rational(1, 5)));
        double expected = Math.Sin(0.5) / Math.Sin(0.2);
        Assert.InRange(n2.ToDouble(), expected - 1e-12, expected + 1e-12);
    }

    [Fact]
    public void StepsMarkIrrationalResultsAsApproximate()
    {
        var s = Steps.Capture(() => PhysicsFormulas.Oscillations.SpringPeriod.Solve("T", ("m", 1), ("k", 4)));
        Assert.True(s.Steps[^1].IsApproximate);
        var exact = Steps.Capture(() => PhysicsFormulas.Dynamics.NewtonSecondLaw.Solve("a", ("F", 6), ("m", 3)));
        Assert.False(exact.Steps[^1].IsApproximate);
    }
}
