using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>Periodic sets joined or cut with intervals.</summary>
public class PeriodicMixtureTests
{
    // sin x > v, cos x < v, tan x >= v or sin x = 0 with a half-line or an interval, compared with the signs sampled in
    // double precision at points k/97 (never a multiple of pi or an end of the answer, except x = 0 for sin x = 0)
    [Fact]
    public void AnswersAgreeWithSampledSigns()
    {
        var x = Var.New();
        var random = new Random(1134);
        for (int i = 0; i < 40; i++)
        {
            var v = new Rational(random.Next(-3, 4), 4);
            var (periodic, holds) = random.Next(4) switch
            {
                0 => (Fn.Sin(x) > v, (Func<double, bool>)(t => Math.Sin(t) > v.ToDouble())),
                1 => (Fn.Cos(x) < v, t => Math.Cos(t) < v.ToDouble()),
                2 => (Fn.Tan(x) >= v, t => Math.Tan(t) >= v.ToDouble()),
                _ => (Fn.Sin(x).EqualTo(0), t => t == 0),
            };
            int low = random.Next(-9, 5), high = low + random.Next(1, 9);
            bool bounded = random.Next(3) == 0, union = random.Next(2) == 0;
            var other = bounded ? (x > low) & (x < high) : x > low;
            var result = union ? (periodic | other).Solve(x) : (periodic & other).Solve(x);

            for (int j = 0; j < 12; j++)
            {
                var at = new Rational(random.Next(-2000, 2000), 97);
                double t = at.ToDouble();
                bool inside = t > low && (!bounded || t < high);
                Assert.True((union ? holds(t) || inside : holds(t) && inside) == result.Contains(at), $"{periodic} {union} {low}..{high} at {at}: {result}");
            }
        }
    }

    [Fact]
    public void TheMixtureIsReadAsWritten()
    {
        var x = Var.New();
        var result = (Fn.Sin(x).EqualTo(0) | (x > 3)).Solve(x);
        Assert.Equal("({k * pi}, k ∈ ℤ) ∪ (3, ∞)", result.ToString());
        Assert.True(result.Mixture!.IsUnion);
        Assert.Throws<InvalidOperationException>(() => result.Solution);

        // within bounds the zeros are finitely many
        var bounded = (Fn.Sin(x).EqualTo(0) & (x > 3) & (x < 10)).Solve(x);
        Assert.Null(bounded.Mixture);
        Assert.Equal("{pi} ∪ {2 * pi} ∪ {3 * pi}", bounded.Solution.ToString());
    }

    [Fact]
    public void WhatNeitherRepeatsNorIsFiniteIsRefused()
    {
        var x = Var.New();
        Assert.Throws<NotSupportedException>(() => (Fn.Sin(x * x).EqualTo(0) | (x > 3)).Solve(x));
    }
}
