using System.Reflection;
using AxiomSharp.Core.Solving;
using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Docs.Tests;

/// <summary>The typed forms of the formula catalogue (not documentation samples).</summary>
public class PhysicsQuantityTests
{
    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 30));

    private static void Close(Expression expected, Expression actual)
    {
        var x = expected.Evaluate(50);
        var y = actual.Evaluate(50);
        Assert.True(Rational.Abs(x - y) <= Tolerance * (Rational.Abs(x) + Rational.One), $"{expected} != {actual}");
    }

    // PhysicalVariable<TKind> is only known at run time when the catalogue is looped over
    private static object Generic(string method, PhysicalVariable variable, params object[] args)
    {
        try
        {
            return typeof(PhysicsQuantityTests).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(variable.GetType().GetGenericArguments()[0]).Invoke(null, [.. args.Prepend(variable)])!;
        }
        catch (TargetInvocationException e)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException!).Throw();
            throw;
        }
    }

    private static KnownValue KnownOf<TKind>(PhysicalVariable<TKind> variable, Expression value)
        where TKind : ISiKind => variable.Is(value);

    private static Expression SolveOf<TKind>(PhysicalVariable<TKind> variable, PhysicalFormula formula, KnownValue[] known)
        where TKind : ISiKind => formula.Solve(variable, known).Value;

    private static List<Expression> SolveAllOf<TKind>(PhysicalVariable<TKind> variable, PhysicalFormula formula, KnownValue[] known)
        where TKind : ISiKind => [.. formula.SolveAll(variable, known).Select(r => r.Value)];

    private static KnownValue Known(PhysicalVariable variable, Expression value) => variable is DimensionlessVariable plain
        ? plain.Is(value)
        : (KnownValue)Generic(nameof(KnownOf), variable, value);

    private static Expression SolveTyped(PhysicalFormula formula, PhysicalVariable unknown, KnownValue[] known)
        => unknown is DimensionlessVariable plain ? formula.Solve(plain, known) : (Expression)Generic(nameof(SolveOf), unknown, formula, known);

    private static List<Expression> SolveAllTyped(PhysicalFormula formula, PhysicalVariable unknown, KnownValue[] known)
        => unknown is DimensionlessVariable plain ? [.. formula.SolveAll(plain, known)] : (List<Expression>)Generic(nameof(SolveAllOf), unknown, formula, known);

    [Fact]
    public void EveryFormulaGivesTheSameResultTypedAndByString()
    {
        var failures = new List<string>();
        int solved = 0;
        foreach (var formula in PhysicsFormulas.All)
        {
            foreach (var name in formula.Solvable)
            {
                var unknown = formula.Variables.Single(v => v.Name == name);
                var others = formula.Variables.Where(v => v.Name != name).ToList();
                var known = others.Select(v => Known(v, Expression.Constant(PhysicsFormulaTests.Values[v.Name]))).ToArray();
                Binding[] bindings = [.. others.Select(v => new Binding(v.Name, PhysicsFormulaTests.Values[v.Name]))];
                try
                {
                    var byString = formula.Solve(name, bindings);
                    var typed = SolveTyped(formula, unknown, known);
                    Close(byString, typed);
                    var all = SolveAllTyped(formula, unknown, known);
                    Assert.Contains(all, r => Rational.Abs(r.Evaluate(50) - typed.Evaluate(50)) <= Tolerance * (Rational.Abs(typed.Evaluate(50)) + Rational.One));
                    var stringRoots = formula.SolveAll(name, bindings);
                    Assert.Equal(stringRoots.Count, all.Count);
                    solved++;
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    failures.Add($"{formula.Name} for {name}: {e.Message.ReplaceLineEndings(" ")}");
                }
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} of {failures.Count + solved}:\n" + string.Join("\n", failures));
        Assert.Equal(PhysicsFormulas.All.Sum(f => f.Solvable.Count), solved);
    }

    [Theory]
    [InlineData("u.Is(12.Volts())", null)]
    [InlineData("u.Is(12)", null)]
    [InlineData("u.Is(x)", null)]
    [InlineData("PhysicsFormulas.Electricity.Ohm.Solve(u, PhysicsVariables.Resistance.Is(5.Ohms()), PhysicsVariables.Current.Is(3.Amperes()))", null)]
    [InlineData("PhysicsVariables.FrictionCoefficient.Is(x)", null)]
    [InlineData("u.Is(3.Amperes())", "CS1503")]
    [InlineData("PhysicsVariables.Torque.Is(3.Joules())", "CS1503")]
    [InlineData("u.Is(PhysicsFormulas.Electricity.Ohm.Solve(PhysicsVariables.Current))", "CS1503")]
    [InlineData("PhysicsVariables.FrictionCoefficient.Is(PhysicsFormulas.Electricity.Ohm.Solve(u))", "CS0619")]
    [InlineData("PhysicsVariables.FrictionCoefficient.Is(3.Amperes())", "CS1503")]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Core.Expressions;
            using AxiomSharp.Physics;
            using AxiomSharp.Units.Core;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run(VariableExpression x)
                {
                    var u = PhysicsVariables.Voltage;
                    return {{expression}};
                }
            }
            """;
        var loaded = new[] { typeof(PhysicalFormula), typeof(Expression), typeof(Si<>) }.Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }

    [Fact]
    public void ForeignVariablesMissingAndRepeatedValuesAreRefused()
    {
        var ohm = PhysicsFormulas.Electricity.Ohm;
        var u = PhysicsVariables.Voltage;
        var r = PhysicsVariables.Resistance;
        var i = PhysicsVariables.Current;

        // the gas constant has the letter R too: it is not silently taken for the resistance
        var foreign = Assert.Throws<ArgumentException>(() => ohm.Solve(u, PhysicsVariables.GasConstant.Is(5), i.Is(3)));
        Assert.Contains(ohm.Name, foreign.Message);
        Assert.Contains("R (resistance)", foreign.Message);
        Assert.Throws<ArgumentException>(() => ohm.Solve(PhysicsVariables.InducedVoltage, r.Is(5), i.Is(3)));
        Assert.Throws<ArgumentException>(() => ohm.SolveFor(PhysicsVariables.InducedVoltage));
        // an equal copy of a catalogue variable is another object
        Assert.Throws<ArgumentException>(() => ohm.Solve(u, (r with { }).Is(5), i.Is(3)));

        Assert.Contains("I", Assert.Throws<ArgumentException>(() => ohm.Solve(u, r.Is(5))).Message);
        Assert.Throws<ArgumentException>(() => ohm.Solve(u, r.Is(5), r.Is(5), i.Is(3)));
        Assert.Throws<ArgumentException>(() => ohm.Solve(u, u.Is(1), r.Is(5), i.Is(3)));
        Assert.Throws<InvalidOperationException>(() => ohm.Solve(u, default(KnownValue), i.Is(3)));
        Assert.Throws<ArgumentNullException>(() => u.Is(default));
        Assert.Throws<ArgumentNullException>(() => PhysicsVariables.FrictionCoefficient.Is((Expression)null!));
        Assert.Throws<ArgumentException>(() => new PhysicalVariable<Length>("x", "x", "length", "s"));
        Assert.Throws<ArgumentException>(() => new PhysicalVariable<Length>("x", "x", "length", "mm"));
    }

    [Fact]
    public void ValuesWithoutARealSolutionAreRefused()
    {
        var pendulum = PhysicsFormulas.Oscillations.PendulumPeriod;
        var period = PhysicsVariables.Period;
        var length = PhysicsVariables.PendulumLength;

        // a negative length has no real period, a negative period no length
        Assert.Throws<ArgumentException>(() => (object)pendulum.Solve(period, length.Is(-1)));
        Assert.Empty(PhysicsFormulas.WorkEnergy.KineticEnergy.SolveAll(PhysicsVariables.Velocity, PhysicsVariables.Energy.Is(-1), PhysicsVariables.Mass.Is(2)));
        Assert.Throws<ArgumentException>(() => (object)PhysicsFormulas.WorkEnergy.KineticEnergy.Solve(
            PhysicsVariables.Velocity, PhysicsVariables.Energy.Is(-1), PhysicsVariables.Mass.Is(2)));
        // I = U / 0
        Assert.Throws<ArgumentException>(() => PhysicsFormulas.Electricity.Ohm.Solve(
            PhysicsVariables.Current, PhysicsVariables.Voltage.Is(1), PhysicsVariables.Resistance.Is(0)));
    }

    [Fact]
    public void TwoRootsLettersDefaultsAndSteps()
    {
        var motion = PhysicsFormulas.Kinematics.Displacement;
        var t = PhysicsVariables.Time;

        // 5 = -4 t + t^2  =>  t^2 - 4 t - 5 = 0  =>  t = -1 or 5
        var roots = motion.SolveAll(t, PhysicsVariables.Displacement.Is(5.Meters()), PhysicsVariables.InitialVelocity.Is(-4),
            PhysicsVariables.Acceleration.Is(2));
        Assert.Equal([new Rational(-1), new Rational(5)], roots.Select(x => x.Value.Evaluate()));

        // letters as values: U = R I with R = x
        var x = Expression.Variable("x");
        var voltage = PhysicsFormulas.Electricity.Ohm.Solve(PhysicsVariables.Voltage, PhysicsVariables.Resistance.Is(x),
            PhysicsVariables.Current.Is(3.Amperes()));
        Assert.Equal(new Rational(21), voltage.Evaluate(("x", 7)));
        Assert.EndsWith(@"\mathrm{V}", voltage.ToLatex());

        // a letter with the name of another variable of the formula stays a letter
        var i = Expression.Variable("I");
        var u = PhysicsFormulas.Electricity.Ohm.Solve(PhysicsVariables.Voltage, PhysicsVariables.Resistance.Is(i), PhysicsVariables.Current.Is(3));
        Assert.Equal(new Rational(21), u.Evaluate(("I", 7)));

        // g is inserted unless given: W = m g h = 2 * 9.80665 * 3
        var weight = PhysicsFormulas.WorkEnergy.PotentialEnergy;
        Assert.Equal(new Rational(588399, 10000), weight.Solve(PhysicsVariables.Energy, PhysicsVariables.Mass.Is(2), PhysicsVariables.Height.Is(3)).Evaluate());
        Assert.Equal(new Rational(60), weight.Solve(PhysicsVariables.Energy, PhysicsVariables.Mass.Is(2), PhysicsVariables.Height.Is(3),
            PhysicsVariables.Gravity.Is(10)).Evaluate());

        var log = Steps.Capture(() => PhysicsFormulas.Electricity.Ohm.Solve(PhysicsVariables.Voltage,
            PhysicsVariables.Resistance.Is(5.Ohms()), PhysicsVariables.Current.Is(3.Amperes()))).Steps;
        Assert.Equal(["Ohm's law (Electricity)", "Solve for voltage", "Insert the known values (I in A, R in ohm)", "Result in V"],
            log.Select(step => step.Description));
    }

    [Fact]
    public void VectorLawsTakeTypedQuantitiesAndPlainSiNumbers()
    {
        var a = VectorQuantity.Of("m/s^2", 3, 0, 0);
        var v = VectorQuantity.Of("m/s", 3, 4, 0);
        var r = VectorQuantity.Of("m", 3, 4, 0);
        var k = new Quantity(9, "N m^2/C^2");

        // F = m a = 2 kg * 3 m/s^2 = 6 N; 2000 g is the same mass
        Assert.Equal(VectorLaws.Force(new Quantity(2, "kg"), a).ToString(), VectorLaws.Force(2.Kilograms(), a).ToString());
        Assert.Equal(VectorLaws.Force(new Quantity(2, "kg"), a).ToString(), VectorLaws.Force(2, a).ToString());
        Assert.Equal(VectorLaws.Momentum(new Quantity(2, "kg"), v).ToString(), VectorLaws.Momentum(2000.Grams(), v).ToString());
        Assert.Equal(VectorLaws.PointChargeField(new Quantity(2, "C"), r, k).ToString(), VectorLaws.PointChargeField(2, r, 9).ToString());
        Assert.Equal(VectorLaws.FieldOfCharges(r, k, null, (new Quantity(1, "C"), VectorQuantity.Of("m", 0, 0, 0))).ToString(),
            VectorLaws.FieldOfCharges(r, 9, null, (1, VectorQuantity.Of("m", 0, 0, 0))).ToString());

        Assert.Throws<ArgumentException>(() => VectorLaws.Force(Expression.Variable("m"), a));
        Assert.Throws<ArgumentNullException>(() => VectorLaws.Force(default(Si<Mass>), a));
    }
}
