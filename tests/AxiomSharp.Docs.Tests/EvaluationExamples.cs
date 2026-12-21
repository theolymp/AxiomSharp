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
