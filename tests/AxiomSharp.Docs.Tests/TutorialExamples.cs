using AxiomSharp.Calculus;
using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.SignalProcessing;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples of the pages in docs/articles/tutorials.</summary>
public class TutorialExamples
{
    [Fact]
    public void OneEquation()
    {
        #region OneEquation
        new SymbolScope().Variable(out var x);

        var roots = Solver.Solve(2 * x * x - 7 * x + 3, x);       // the expression is set to zero
        var text = roots.ToString();

        var positive = Solver.Solve([(x * x, 49)], [x], x > 0);   // left side, right side, then conditions
        var value = positive.Single;                              // 7
        #endregion

        Assert.Equal([1.Over(2), 3], roots.Solutions.Select(s => s.Evaluate()).Order());
        Assert.Contains("x = 3", text);
        Assert.Equal(7, value.Evaluate());
    }

    [Fact]
    public void ExactRoots()
    {
        #region ExactRoots
        new SymbolScope().Variable(out var x);

        var result = Solver.Solve(x * x - 4 * x + 1, x);                                   // 2 ± √3, kept as roots
        var digits = result.Solutions.Select(s => s.Evaluate(30).ToDouble()).Order();      // 0.2679…, 3.7320…
        bool exact = result.IsExact;                                                       // true
        var none = Solver.Solve([(x * x, -1)], [x]);                                       // no real solution
        #endregion

        Assert.Equal([2 - Math.Sqrt(3), 2 + Math.Sqrt(3)], digits.Select(d => Math.Round(d, 12)), (a, b) => Math.Abs(a - b) < 1e-9);
        Assert.True(exact);
        Assert.True(none.HasNoSolution);
    }

    [Fact]
    public void SeveralUnknowns()
    {
        #region SeveralUnknowns
        var scope = new SymbolScope();
        scope.Variables(out var adults, out var children);

        // 9 tickets for 62 in total: 8 for an adult, 5 for a child
        var tickets = Solver.Solve([(adults + children, 9), (8 * adults + 5 * children, 62)], [adults, children]);
        var (a, c) = tickets.Point;                               // 17/3 and 10/3: not whole tickets

        scope.Integer(out var m);
        scope.Integer(out var n);
        var whole = Solver.Solve([(8 * m + 5 * n, 60)], [m, n], m >= 0, n >= 0);   // m = 5, n = 4 and m = 0, n = 12
        #endregion

        Assert.Equal((17.Over(3), 10.Over(3)), (a.Evaluate(), c.Evaluate()));
        Assert.Equal(["m = 0, n = 12", "m = 5, n = 4"], whole.Points.Select(p => p.ToString()).Order());
    }

    [Fact]
    public void Derivatives()
    {
        #region Derivatives
        var x = Expression.Variable("x");
        var height = 20 * x - 5 * x * x;                          // height after x seconds

        var speed = height.Differentiate(x);                      // 20 - 10x
        var atOne = speed.Evaluate(x.Is(1));                      // 10
        var acceleration = height.Differentiate(x, 2);            // -10

        // the top: where the speed vanishes
        var top = Solver.Solve(speed, x).Single;                  // 2
        var best = height.Evaluate(x.Is(top.Evaluate()));         // 20
        #endregion

        Assert.Equal(10, atOne);
        Assert.Equal(-10, acceleration.Evaluate(x.Is(7)));
        Assert.Equal(2, top.Evaluate());
        Assert.Equal(20, best);
    }

    [Fact]
    public void Integrals()
    {
        #region Integrals
        var x = Expression.Variable("x");

        var primitive = (6 * x * x + 1).Integrate(x);             // 2x³ + x, without a constant
        var area = (x * (3 - x)).Integrate(x, 0, 3).Evaluate();   // 9/2
        var half = Expression.Sin(x).Integrate(x, 0, Expression.Pi).Evaluate(20);   // 2
        #endregion

        Assert.Equal(18, primitive.Evaluate(x.Is(2)));
        Assert.Equal(9.Over(2), area);
        Assert.Equal(2.0, half.ToDouble(), 1e-12);
    }

    [Fact]
    public void LimitsAndTaylor()
    {
        #region LimitsAndTaylor
        var x = Expression.Variable("x");

        var limit = (Expression.Sin(3 * x) / x).Limit(x, 0);                  // 3
        var cosine = Expression.Cos(x).Taylor(x, 0, 4);                       // 1 - x²/2 + x⁴/24
        var near = cosine.Evaluate(x.Is(1.Over(2)));                          // 337/384

        // every rule that was applied, as a worked solution
        var worked = Steps.Capture(() => (x * Expression.Exp(x)).Differentiate(x));
        var steps = worked.Steps.ToString();
        #endregion

        Assert.Equal(3, limit.Value!.Value);
        Assert.Equal(337.Over(384), near);
        Assert.Contains("product rule", steps);
    }

    [Fact]
    public void Matrices()
    {
        #region Matrices
        Matrix a = [[4, 1], [2, 3]];
        Vector b = [9, 7];

        var x = a.Solve(b).Unique;               // (2, 1)
        var back = a * x;                        // (9, 7)
        var det = a.Det;                         // 10
        var inverse = a.Inverse;                 // (1/10) [[3, -1], [-2, 4]]
        var unit = a * inverse;                  // the identity
        #endregion

        var (x1, x2) = x;
        Assert.Equal((2, 1), (x1.Evaluate(), x2.Evaluate()));
        Assert.Equal(["9", "7"], back.Elements.Select(e => e.Evaluate().ToString()));
        Assert.Equal(10, det.Evaluate());
        Assert.Equal(3.Over(10), inverse[0, 0].Evaluate());
        Assert.Equal([1, 0, 0, 1], [unit[0, 0].Evaluate(), unit[0, 1].Evaluate(), unit[1, 0].Evaluate(), unit[1, 1].Evaluate()]);
    }

    [Fact]
    public void SingularSystemsAndEigenvalues()
    {
        #region Eigenvalues
        Matrix singular = [[1, 2], [2, 4]];
        var rank = singular.Rank;                                     // 1
        var impossible = singular.Solve([1, 3]).Kind;                 // Inconsistent
        var many = singular.Solve([1, 2]).Kind;                       // Infinite

        Matrix a = [[4, 1], [2, 3]];
        var eigen = Decompositions.Eigenvalues(a).Eigenvalues;         // 2 and 5
        var p = Decompositions.CharacteristicPolynomial(a);           // λ² - 7λ + 10
        #endregion

        Assert.Equal(1, rank.Evaluate());
        Assert.Equal(LinearSystemKind.Inconsistent, impossible);
        Assert.Equal(LinearSystemKind.Infinite, many);
        Assert.Equal([2, 5], eigen.Select(e => e.Evaluate()).Order());
        Assert.Equal(-2, p.Evaluate(Expression.Variable("lambda").Is(3)));
    }

    [Fact]
    public void Loop()
    {
        #region Loop
        var s = Expression.Variable("s");
        var t = Expression.Variable("t");

        var plant = TransferFunction.From(4 / (s * (s + 4)));
        var closed = plant.Feedback();                    // 4 / (s² + 4s + 4)
        bool stable = closed.IsStable;                    // true
        var poles = closed.Poles;                         // -2, twice
        var y = closed.StepResponse(t);                   // 1 - (1 + 2t) e^(-2t)
        var final = closed.DcGain;                        // 1
        #endregion

        Assert.Equal(TransferFunction.Of([4], [1, 4, 4]), closed);
        Assert.True(stable);
        Assert.All(poles, pole => Assert.Equal(-2, pole.Real));
        Assert.Equal(1 - 3 * Math.Exp(-2), y.Evaluate(t.Is(1)).ToDouble(), 1e-12);
        Assert.Equal(1, final);
    }

    [Fact]
    public void Signals()
    {
        #region Signals
        var x = Sequence.Of(3, 6, 9, 6, 3);
        var smooth = x * Sequence.Of(1.Over(3), 1.Over(3), 1.Over(3));   // convolution: 1, 3, 6, 7, 6, 3, 1

        var filter = DigitalFilter.Of([1.Over(4)], [1, -3.Over(4)]);     // y[n] = x[n]/4 + 3 y[n-1]/4
        bool stable = filter.IsStable;                                   // true: the pole is 3/4
        var step = filter.Apply(Sequence.Of(1, 1, 1));                   // 1/4, 7/16, 37/64

        var spectrum = Dft.Exact([1, 0, -1, 0]);                         // 0, 2, 0, 2
        #endregion

        Assert.Equal(Sequence.Of(1, 3, 6, 7, 6, 3, 1), smooth);
        Assert.True(stable);
        Assert.Equal(Sequence.Of(1.Over(4), 7.Over(16), 37.Over(64)), step);
        Assert.Equal(CyclotomicNumber.Gaussian(2, 0), spectrum[1]);
        Assert.Equal(CyclotomicNumber.Gaussian(0, 0), spectrum[2]);
    }
}
