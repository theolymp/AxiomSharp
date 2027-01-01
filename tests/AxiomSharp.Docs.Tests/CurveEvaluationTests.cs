using AxiomSharp.Core.Expressions;
using AxiomSharp.Visualization;
using Xunit.Abstractions;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// Compiled sampling of curves against the exact evaluation, which computes every value at the exact rational value of the
/// parameter and is therefore the independent reference.
/// </summary>
public class CurveEvaluationTests(ITestOutputHelper output)
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression A = Expression.Variable("a");
    private static readonly SamplingOptions Exact = new() { Evaluation = CurveEvaluation.Exact };

    private static readonly (string Name, Expression F, double Min, double Max)[] Functions =
    [
        ("1/x", 1 / X, -5, 5), ("1/x^2", 1 / (X * X), -1, 1), ("tan", Fn.Tan(X), -2, 2), ("cot", Fn.Cot(X), -2, 2),
        ("sec", Fn.Sec(X), -3, 3), ("csc", Fn.Csc(X), -3, 3), ("1/(x^2-2)", 1 / (X * X - 2), -3, 3),
        ("1/(x^2-3)", 1 / (X * X - 3), -3, 3), ("x/(x^2-1)", X / (X * X - 1), -3, 3), ("1/(x-1/3)", 1 / (X - new Rational(1, 3)), 0, 1),
        ("1/(x^2-2x+1)", 1 / (X * X - 2 * X + 1), 0, 2), ("1/x^3", 1 / (X * X * X), -1, 1), ("coth", Fn.Coth(X), -2, 2),
        ("csch", Fn.Csch(X), -2, 2), ("1/sin(x^2)", 1 / Fn.Sin(X * X), 1, 4), ("x^-2", Fn.Pow(X, -2), -2, 2),
        ("sin(x)/x", Fn.Sin(X) / X, -10, 10), ("(x^2-1)/(x-1)", (X * X - 1) / (X - 1), 0, 2), ("(1-cos x)/x^2", (1 - Fn.Cos(X)) / (X * X), -1, 1),
        ("(e^x-1)/x", (Fn.Exp(X) - 1) / X, -1, 1), ("x/x", X / X, -1, 1), ("(x^3-8)/(x-2)", (X * X * X - 8) / (X - 2), 0, 4),
        ("x ln x", X * Fn.Ln(X), -1, 2), ("1/(1/x)", 1 / (1 / X), -1, 1),
        ("ln", Fn.Ln(X), -2, 2), ("sqrt", Fn.Sqrt(X), -2, 2), ("sqrt(1-x^2)", Fn.Sqrt(1 - X * X), -2, 2), ("asin", Fn.Asin(X), -2, 2),
        ("acos", Fn.Acos(X), -2, 2), ("ln(x^2-1)", Fn.Ln(X * X - 1), -3, 3), ("sqrt(x^2-2)", Fn.Sqrt(X * X - 2), -3, 3),
        ("x^(1/2)", Fn.Pow(X, Rational.Half), -1, 1), ("x^(1/3)", Fn.Pow(X, new Rational(1, 3)), -8, 8),
        ("x^(2/3)", Fn.Pow(X, new Rational(2, 3)), -8, 8), ("x^x", Fn.Pow(X, X), -2, 3), ("atanh", Fn.Atanh(X), -2, 2),
        ("acosh", Fn.Acosh(X), 0, 3),
        ("floor", Fn.Floor(X), 0.25, 3.25), ("ceil", Fn.Ceiling(X), -2, 2), ("sign", Fn.Sign(X), -1, 1), ("abs(x)/x", Fn.Abs(X) / X, -1, 1),
        ("floor(x^2)", Fn.Floor(X * X), -2, 2), ("x-floor(x)", X - Fn.Floor(X), -2, 2), ("floor(3x)", Fn.Floor(3 * X), -1, 1),
        ("sin(1/x)", Fn.Sin(1 / X), -1, 1), ("x sin(1/x)", X * Fn.Sin(1 / X), -1, 1), ("sin(50x)", Fn.Sin(50 * X), -3, 3),
        ("sin(x^2)", Fn.Sin(X * X), -10, 10), ("sin(1000x)", Fn.Sin(1000 * X), 0, 1),
        ("x^5", Fn.Pow(X, 5), -1000, 1000), ("exp", Fn.Exp(X), -50, 50), ("sqrt(x^2+1)-x", Fn.Sqrt(X * X + 1) - X, 0, 100000),
        ("cosh", Fn.Cosh(X), -30, 30), ("x^2-2", X * X - 2, -2, 2), ("exp(-x^2)", Fn.Exp(-(X * X)), -8, 8), ("exp(x) overflow", Fn.Exp(X), 0, 1000),
        ("exp(x)/exp(x-1)", Fn.Exp(X) / Fn.Exp(X - 1), 700, 720), ("10^x", Fn.Pow(10, X), 300, 320),
        ("3", Expression.Constant(3), -1, 1), ("pi", Expression.Pi, -1, 1), ("sin^2+cos^2-1", Fn.Sin(X) * Fn.Sin(X) + Fn.Cos(X) * Fn.Cos(X) - 1, -3, 3),
        ("(x+1)^2-x^2-2x", (X + 1) * (X + 1) - X * X - 2 * X, -3, 3), ("sin(pi x)", Fn.Sin(Expression.Pi * X), -3, 3),
        ("ln + arctan + tanh", Fn.Ln(2 + Fn.Atan(X)) * Fn.Tanh(X) + Fn.Cbrt(X) + Fn.Sinh(X) / 100, -4, 4),
        ("asinh, sech", Fn.Asinh(X) + Fn.Sech(X) + Fn.Acot(X) + Fn.Log10(X * X + 1) + Fn.Log2(X * X + 2), -4, 4),
    ];

    [Fact]
    public void CompiledAndExactSamplingAgree()
    {
        var failures = new List<string>();
        foreach (var (name, f, min, max) in Functions)
        {
            var exact = CurveSampler.SampleFunction(f, X, min, max, Exact);
            var compiled = CurveSampler.SampleFunction(f, X, min, max);
            if (Difference(exact, compiled) is { } difference)
            {
                failures.Add($"{name}: {difference}");
            }
        }

        foreach (var failure in failures)
        {
            output.WriteLine(failure);
        }

        Assert.True(Functions.Length >= 60, $"{Functions.Length} functions");
        Assert.Empty(failures);
    }

    private static string? Difference(SampledCurve exact, SampledCurve compiled)
    {
        if (exact.DefinedCount != compiled.DefinedCount)
        {
            return $"defined {exact.DefinedCount} / {compiled.DefinedCount}";
        }

        var kinds = string.Join(",", exact.Discontinuities.Select(d => d.Kind));
        var other = string.Join(",", compiled.Discontinuities.Select(d => d.Kind));
        if (kinds != other)
        {
            return $"breaks [{kinds}] / [{other}]";
        }

        for (int i = 0; i < exact.Discontinuities.Length; i++)
        {
            double p = exact.Discontinuities[i].Position, q = compiled.Discontinuities[i].Position;
            if (Math.Abs(p - q) > 1e-9 * Math.Max(1, Math.Abs(p)))
            {
                return $"break at {p:R} / {q:R}";
            }
        }

        if (exact.Unclipped.Length != compiled.Unclipped.Length)
        {
            return $"branches {exact.Unclipped.Length} / {compiled.Unclipped.Length}";
        }

        for (int b = 0; b < exact.Unclipped.Length; b++)
        {
            Polyline u = exact.Unclipped[b], w = compiled.Unclipped[b];
            if (u.Count != w.Count)
            {
                return $"branch {b}: {u.Count} / {w.Count} points";
            }

            for (int i = 0; i < u.Count; i++)
            {
                double y = u.Points[i].Y, z = w.Points[i].Y;
                if (Math.Abs(y - z) > (Math.Abs(y) > 1e3 ? 1e-9 : 1e-12) * Math.Abs(y) + 1e-36)   // the exact evaluator rounds at an absolute place
                {
                    return $"x = {u.Points[i].X:R}: {y:R} / {z:R}";
                }
            }
        }

        return null;
    }

    [Theory]
    [InlineData(CurveEvaluation.Compiled)]
    [InlineData(CurveEvaluation.Exact)]
    public void PolesAreNeverJoined(CurveEvaluation evaluation)
    {
        var options = new SamplingOptions { Evaluation = evaluation };
        foreach (var (f, pole) in new (Expression, double)[] { (1 / X, 0), (1 / (X * X - 2), Math.Sqrt(2)), (Fn.Tan(X), Math.PI / 2) })
        {
            var curve = CurveSampler.SampleFunction(f, X, -2, 2.1, options);

            Assert.Contains(curve.Discontinuities, d => d.Kind == DiscontinuityKind.Pole && Math.Abs(d.Position - pole) < 1e-9);
            // no branch has points on both sides of the pole
            Assert.DoesNotContain(curve.Unclipped, line => line.Points.Any(p => p.X < pole - 1e-9) && line.Points.Any(p => p.X > pole + 1e-9));
        }
    }

    [Fact]
    public void HolesAndDomainEdgesAreKept()
    {
        var hole = CurveSampler.SampleFunction((X * X - 1) / (X - 1), X, 0, 2, new SamplingOptions { Points = 401 });
        Assert.Equal(DiscontinuityKind.Removable, Assert.Single(hole.Discontinuities).Kind);

        var root = CurveSampler.SampleFunction(Fn.Sqrt(X), X, -1, 1, new SamplingOptions { Points = 401 });
        Assert.Equal(201, root.DefinedCount);   // x = 0, 0.005, ..., 1
    }

    [Fact]
    public void FunctionsWithoutCompiledFormAreEvaluatedExactly()
    {
        // a user function has no floating-point version, and an unbound second variable is reported
        var context = EvaluationContext.Empty.WithFunction("square", (x, _) => x * x);
        var curve = CurveSampler.SampleFunction(Expression.Function("square", X), X, 0, 2, new SamplingOptions { Points = 3 }, context);
        Assert.Equal([0.0, 1, 4], Assert.Single(curve.Unclipped).Points.Select(p => p.Y));

        Assert.Throws<ArgumentException>(() => CurveSampler.SampleFunction(A * X, X, 0, 1));
        var bound = CurveSampler.SampleFunction(A * X, X, 0, 1, new SamplingOptions { Points = 2 }, EvaluationContext.Empty.With("a", 3));
        Assert.Equal(new PlotPoint(1, 3), Assert.Single(bound.Unclipped).Points[1]);
    }

    [Fact]
    public void UnknownEvaluationIsRejected()
        => Assert.Throws<ArgumentOutOfRangeException>(() =>
            CurveSampler.SampleFunction(X, X, 0, 1, new SamplingOptions { Evaluation = (CurveEvaluation)7 }));

    /// <summary>
    /// Next to the pole the exponent reaches millions; exp of it exceeds double and is undefined, on the other side it is 0.
    /// The exact evaluation of such a point has millions of digits, so the time limit is the actual test.
    /// </summary>
    [Fact]
    public async Task ExponentialsBeyondDoubleAreDecidedWithoutExactEvaluation()
    {
        Expression[] functions = [Fn.Exp(1 / Fn.Tan(X)), Fn.Exp(1 / X), 1 / (1 + Fn.Exp(1 / X)), Fn.Exp(Fn.Exp(Fn.Exp(X)))];
        var curves = await Task.Run(() => functions.Select(f => CurveSampler.SampleFunction(f, X, -2, 7)).ToList())
            .WaitAsync(TimeSpan.FromSeconds(60));
        Assert.All(curves, c => Assert.True(c.DefinedCount > 0));
    }
}
