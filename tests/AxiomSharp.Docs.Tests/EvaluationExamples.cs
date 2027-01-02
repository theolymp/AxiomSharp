using AxiomSharp.Calculus;
using AxiomSharp.Core.Compilation;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/articles/evaluation.md (bindings, contexts, compilation, worked solutions).</summary>
public class EvaluationExamples
{
    [Fact]
    public void BindingsInsteadOfDictionaries()
    {
        #region Bindings
        var (x, y) = Expression.Variables("x", "y");
        var f = x * x + Expression.Constant(3) * y;

        Rational a = f.Evaluate(x.Is(2), y.Is(1.Over(3)));   // symbolic variables: 4 + 1 = 5
        Rational b = f.Evaluate(("x", 2), ("y", 1));                  // name/value tuples:  4 + 3 = 7
        Rational c = f.Evaluate((nameof(x), 1), (nameof(y), 0));       // nameof of the C# variables: 1
        #endregion

        Assert.Equal(new Rational(5), a);
        Assert.Equal(new Rational(7), b);
        Assert.Equal(Rational.One, c);
    }

    [Fact]
    public void NameOfBindings()
    {
        #region NameOf
        var (x, y) = Expression.Variables("x", "y");
        var f = x * x + y;

        // Var.Of(value) takes the binding name from the C# argument expression, like nameof:
        // a C# variable or parameter called x binds the symbolic variable "x".
        Rational v = Evaluate(f, x: 3, y: 1);   // helper below: f.Evaluate(Var.Of(x), Var.Of(y)) = 10
        #endregion

        Assert.Equal(new Rational(10), v);
    }

    #region NameOfHelper
    // Parameters named like the symbolic variables: Var.Of(x) binds "x", Var.Of(y) binds "y".
    private static Rational Evaluate(Expression f, Rational x, Rational y) => f.Evaluate(Var.Of(x), Var.Of(y));
    #endregion

    [Fact]
    public void ContextWithAccuracy()
    {
        #region Context
        var x = Expression.Variable("x");
        var root = Expression.Sqrt(x);

        Rational exact = root.Evaluate(x.Is(9.Over(4)));      // 3/2 – exact, it is rational
        var ctx = EvaluationContext.Of(x.Is(2)).WithDigits(50);
        Rational sqrt2 = root.Evaluate(ctx);                            // √2 to 50 decimal digits
        Rational pi = Expression.Pi.Evaluate(ctx);                      // π to 50 decimal digits
        #endregion

        Assert.Equal(new Rational(3, 2), exact);
        Assert.True(Rational.Abs(sqrt2 * sqrt2 - 2) < new Rational(1, BigInteger.Pow(10, 49)));
        Assert.StartsWith("3.14159265358979323846264338327950288419716939937510",
            (pi.Numerator * BigInteger.Pow(10, 50) / pi.Denominator).ToString().Insert(1, "."));
    }

    [Fact]
    public void GuaranteedAccuracy()
    {
        #region GuaranteedAccuracy
        var x = Var.New();
        var f = Fn.Exp(-x) * Fn.Exp(x - 1);                       // 1/e, through a tiny and a huge factor

        Rational value = f.Evaluate(x.Is(100));                   // 30 digits of 1/e
        double tiny = Fn.Exp(-x).EvaluateDouble(x.Is(100));       // 3.72E-44, not 0
        Rational same = f.Compile(x).Invoke(100);                 // the compiled form keeps the promise
        #endregion

        Assert.True(Rational.Abs(value - RationalMath.Exp(-1, 60)) < new Rational(1, BigInteger.Pow(10, 30)));
        Assert.Equal(Math.Exp(-100), tiny, 1e-58);
        Assert.True(Rational.Abs(same - value) < new Rational(2, BigInteger.Pow(10, 30)));
    }

    [Fact]
    public void GuaranteedSign()
    {
        #region GuaranteedSign
        var x = Var.New();

        bool? positive = (Fn.Exp(-x) > 0).Substitute(x.Name, 1000).Decide();    // true, although exp(-1000) has 434 zeros
        bool holds = (Fn.Exp(-x) > 0).Holds(x.Is(1000));                        // true
        #endregion

        Assert.Equal(true, positive);
        Assert.True(holds);
    }

    [Fact]
    public void CompiledFunctions()
    {
        #region Compile
        var (x, y) = Expression.Variables("x", "y");
        var f = (x * x + y).Compile(x, y);       // positional parameters, no name lookups

        Rational v = f.Invoke(2, 3);             // 7
        Func<Rational, Rational, Rational> g = f.ToFunc2();
        Rational w = g(1.Over(2), 1);   // 5/4
        #endregion

        Assert.Equal(new Rational(7), v);
        Assert.Equal(new Rational(5, 4), w);
    }

    [Fact]
    public void StepwiseEvaluation()
    {
        #region CompileDouble
        var t = Expression.Variable("t");
        var k = Expression.Variable("k");
        Expression decay = Fn.Exp(-(k * t));

        var fast = decay.Compile<double>(t, k);     // constants rounded once, then double arithmetic
        double sample = fast.Invoke(0.5, 2);        // no allocation
        Func<double, double, double> call = fast.ToFunc2();
        #endregion

        Assert.Equal(Math.Exp(-1), sample);
        Assert.Equal(sample, call(0.5, 2));

        #region CompileDecimal
        var net = Expression.Variable("net");
        var rate = Expression.Variable("rate");
        var gross = (net * (1 + rate / 100)).Compile<decimal>(net, rate);
        decimal total = gross.Invoke(19.99m, 19);   // exactly 23.7881
        #endregion

        Assert.Equal(23.7881m, total);

        #region CompileBlock
        var time = new double[512];
        for (int i = 0; i < time.Length; i++)
        {
            time[i] = i / 48_000.0;
        }

        var block = new double[512];
        fast.InvokeBlock(time, [200], block);       // t varies, k = 200 for the whole block
        #endregion

        Assert.Equal(Math.Exp(-200 * time[511]), block[511], 1e-12);

        #region CompileUserFunction
        var softClip = new FunctionExpression("softclip", t);
        var context = EvaluationContext.Empty
            .WithFunction("softclip", v => v / (1 + Rational.Abs(v)))
            .WithNumericFunction<float>("softclip", v => v / (1 + MathF.Abs(v)));

        var clip = softClip.Compile<float>(context, t);
        #endregion

        Assert.Equal(0.5f, clip.Invoke(1));

        #region CompileFast
        var poly = 2 * t * t * t - 3 * t * t + t / 2 + 1;
        var quick = poly.Compile<double>(NumericCompileOptions.Fast, t);
        #endregion

        Assert.Equal(6, quick.Invoke(2), 1e-12);

        #region CompileCancellation
        var difference = (Expression.Pow(10, 16) + t) - Expression.Pow(10, 16);
        var rounded = difference.Compile<double>(t).Invoke(1);   // 0: 10^16 + 1 has no double
        var correct = difference.Compile(t).Invoke(1);           // 1
        #endregion

        Assert.Equal(0, rounded);
        Assert.Equal(Rational.One, correct);

        #region CompileGradient
        var u = Expression.Variable("u");
        var valueAndGradient = (t * t * u).CompileWithGradient<double>(t, u);
        var values = new double[3];
        valueAndGradient.InvokeInto([2, 3], values);             // 12, 12, 4
        #endregion

        Assert.Equal([12, 12, 4], values);

        #region Stepwise
        var x = Expression.Variable("x");
        var f = (x + Expression.Constant(1)) * (x - Expression.Constant(3));

        Solution<Rational> s = f.EvaluateStepwise(x.Is(5));
        // 1. Expression:            (x + 1) · (x − 3)
        // 2. Substitute x = 5:      (5 + 1) · (5 − 3)
        // 3. Compute 5 + 1 = 6:     6 · (5 − 3)
        // 4. Compute 5 − 3 = 2:     6 · 2
        // 5. Compute 6 · 2 = 12:    12
        string latex = s.Steps.ToLatex();        // aligned LaTeX block, one line per step
        #endregion

        Assert.Equal(new Rational(12), s.Value);
        Assert.Equal(5, s.Steps.Count);
        Assert.Equal("6 \\cdot \\left(5 - 3\\right)", s.Steps[2].Formula);
        Assert.Contains("\\begin{aligned}", latex);
    }

    [Fact]
    public void RampedParameter()
    {
        var x = Expression.Variable("x");
        var s = Expression.Variable("s");
        var g = Expression.Variable("g");
        #region RecursionRamp
        var gain = CompiledRecursion.Create<double>([x], [(s, x)], [g * x], [(g, 0)]).Start();
        gain.Ramp(g, 1.0, 4);                               // fade in over four samples, from any thread
        double[] block = [1, 1, 1, 1, 1];
        gain.Process(block, block);                         // 0.25, 0.5, 0.75, 1, 1
        #endregion

        Assert.Equal([0.25, 0.5, 0.75, 1, 1], block);
    }

    [Fact]
    public void CompiledRecursions()
    {
        #region Recursion
        var x = Expression.Variable("x");
        var s = Expression.Variable("s");
        var a = Expression.Variable("a");
        var next = s + (a * (x - s));                       // one-pole low-pass
        var program = CompiledRecursion.Create<double>([x], [(s, next)], [next], [(a, 0.5)]);
        var filter = program.Start();                       // own state, ready for real time
        double first = filter.Next(1);                      // 0.5
        filter.Set(a, 0.25);                                // from any thread
        double second = filter.Next(1);                     // 0.625
        double[] block = [1, 1, 1];
        filter.Process(block, block);                       // in place
        #endregion

        Assert.Equal(0.5, first);
        Assert.Equal(0.625, second);
        Assert.Equal([0.71875, 0.7890625, 0.841796875], block);
    }

    [Fact]
    public void CompiledDifferenceEquations()
    {
        #region RecursionDifference
        var y = new SampleSequence("y");
        var fibonacci = CompiledRecursion.Difference<double>(y, y[1] + y[2], [], initial: [(y[1], 1)]).Start();
        double[] first = [fibonacci.Next(), fibonacci.Next(), fibonacci.Next()]; // 1, 2, 3

        var x = new SampleSequence("x");
        var a = Expression.Variable("a");
        var feedback = CompiledRecursion.Difference<double>(y, x[0] + a * Fn.Tanh(y[1]), [x],
            [(a, 0.5)]).Start();                            // tanh in the feedback
        double out1 = feedback.Next(1);                     // 1
        double out2 = feedback.Next(0);                     // tanh(1) / 2
        #endregion

        Assert.Equal([1.0, 2, 3], first);
        Assert.Equal(1.0, out1);
        Assert.Equal(Math.Tanh(1) / 2, out2, 1e-15);
    }

    [Fact]
    public void CompiledToCSharp()
    {
        #region CompileToCSharp
        var x = Expression.Variable("x");
        var u = Expression.Variable("u");
        var s = Expression.Variable("s");
        var a = Expression.Variable("a");

        // a static class Polynomial with double Evaluate(double x)
        string function = (x * x + x / 3).Compile<double>(x).ToCSharp("Polynomial", "Generated");

        // a sealed partial class LowPass with Next, Process, Reset and the property a
        string recursion = CompiledRecursion.Create<float>([u], [(s, s + (a * (u - s)))], [s + (a * (u - s))], [(a, 0.25)])
            .ToCSharp("LowPass", "Generated");
        #endregion

        Assert.Contains("public static double Evaluate(double x)", function);
        Assert.DoesNotContain("AxiomSharp.", function);
        Assert.Contains("public float a { get; set; } = 0.25f;", recursion);
        Assert.Contains("public float Next(float u)", recursion);
    }

    [Fact]
    public void CompiledPrepare()
    {
        #region CompilePrepare
        var x = Expression.Variable("x");
        var f = (x * x + 1).Compile<double>(x).Prepare(); // build the compiled form now
        double value = f.Invoke(3);                        // 10, no allocation, no compilation
        #endregion

        Assert.Equal(10.0, value);
    }

    [Fact]
    public void CapturingSteps()
    {
        #region Capture
        var x = Expression.Variable("x");
        var f = Expression.Sqrt(x * x + Expression.Constant(9));

        // Any computation can be wrapped; algorithms report their steps while a capture is active.
        Solution<Rational> s = Steps.Capture(() => f.EvaluateStepwise(x.Is(4)).Value);
        #endregion

        Assert.Equal(new Rational(5), s.Value);       // √25 = 5, exact
        Assert.Contains(s.Steps, step => step.Formula == "\\sqrt{25}");
    }

    [Fact]
    public void SubstituteAndLatex()
    {
        #region Substitute
        var (x, t) = Expression.Variables("x", "t");
        var f = Expression.Pow(x, Expression.Constant(2)) / Expression.Constant(2);

        Expression g = f.Substitute(x, t + Expression.Constant(1));   // (t + 1)² / 2
        string latex = g.ToLatex();
        #endregion

        Assert.Equal("\\frac{\\left(t + 1\\right)^{2}}{2}", latex);
        Assert.Equal(new Rational(2), g.Evaluate(t.Is(1)));
    }

    [Fact]
    public void FunctionsAreExactWherePossible()
    {
        var x = Expression.Variable("x");
        Assert.Equal(new Rational(3), Expression.Abs(x).Evaluate(x.Is(-3)));
        Assert.Equal(new Rational(4), Expression.Pow(x, Expression.Constant(new Rational(2, 3))).Evaluate(x.Is(8)));
        Assert.Equal(Rational.Zero, Expression.Function("ln", x).Evaluate(x.Is(1)));
        Assert.Equal(new Rational(3), Expression.Function("log10", x).Evaluate(x.Is(1000)));
        Assert.Equal(new Rational(-2), Expression.Function("cbrt", x).Evaluate(x.Is(-8)));
        var custom = EvaluationContext.Of(x.Is(3)).WithFunction("double", v => 2 * v);
        Assert.Equal(new Rational(6), Expression.Function("double", x).Evaluate(custom));
    }

    [Fact]
    public void VarOfRejectsNonIdentifiers()
    {
        Assert.Throws<ArgumentException>(() => Var.Of(2 + 3));
        Rational speed = 4;
        Assert.Equal("speed", Var.Of(speed).Name);
    }
}
