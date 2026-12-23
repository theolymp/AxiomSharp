using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Inverse transforms with letters as coefficients, checked against the exact calculation with numbers in place of the letters.</summary>
public class ParameterTransformTests
{
    private static readonly VariableExpression s = Expression.Variable("s"), t = Expression.Variable("t"), z = Expression.Variable("z"), n = Expression.Variable("n"),
        a = Expression.Variable("a"), b = Expression.Variable("b");

    private static Expression P(Expression x, int k) => Expression.Pow(x, k);

    private static void Near(Rational expected, Rational actual, string where)
        => Assert.True(Rational.Abs(expected - actual) < Rational.One / Rational.Pow(10, 20), $"{where}: expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static readonly (Rational A, Rational B)[] Values = [(3, 5), (-2, 7), (2, -3), (new(1, 2), new(-5, 3)), (-1, -4), (5, new(1, 4))];

    // every choice of values belongs to one case, whose value agrees with the transform of the function with numbers
    private static void Check(Expression F, ParameterCases<Expression> cases, Func<Expression, Expression> inverse, VariableExpression variable, params Rational[] at)
    {
        foreach (var (u, v) in Values)
        {
            var f = cases.For(a.Is(u), b.Is(v));
            var expected = inverse(F.Substitute(a, Expression.Constant(u)).Substitute(b, Expression.Constant(v)));
            foreach (var p in at)
            {
                Near(expected.Evaluate(variable.Is(p)), f.Evaluate(variable.Is(p)), $"{F} with a = {u}, b = {v} at {p}: {f}");
            }
        }
    }

    [Fact]
    public void Laplace_agrees_with_numbers()
    {
        foreach (var F in new[]
        {
            1 / (s + a), b / (a * s + 1), 1 / ((s + a) * (s + b)), 1 / P(s + a, 3), (s + b) / (s * s + a), 1 / (s * s + a * a), s / (s * s - a * a), 1 / (s * s + 2 * a * s + b),
            1 / P(s * s + a, 2), (s + 1) / P(s * s + 2 * a * s + b, 3), (a * s + b) / (P(s, 3) + s + 1), 1 / ((s + a) * (P(s, 4) + s + 1)), 1 / ((s * s + a) * (s * s + b)),
            (P(s, 2) + a) / (s * (s * s + b)), Expression.Exp(-2 * s) / (s + a),
        })
        {
            Check(F, Transforms.Laplace.InverseCases(F, s, t), f => Transforms.Laplace.InverseTransform(f, s, t), t, new(1, 2), 3);
        }
    }

    [Fact]
    public void Z_transform_agrees_with_numbers()
    {
        foreach (var F in new[]
        {
            z / (z - a), 1 / (z - a), z / ((z - a) * (z - b)), z / P(z - a, 3), z / (z * z + a), (z + b) / (z * z + a), z / (z * z + 2 * a * z + b), z / P(z * z + a, 2),
            z * (z + 1) / P(z * z + 2 * a * z + b, 3), a * z / (P(z, 4) - z - 1), z * z / ((z - a) * (z * z + 1)), z / (P(z, 5) + a * z + 1),
        })
        {
            Check(F, Transforms.ZTransform.InverseCases(F, z, n), f => Transforms.ZTransform.InverseTransform(f, z, n), n, 1, 2, 7);
        }
    }

    [Fact]
    public void Cases_follow_the_sign_of_the_parameter()
    {
        var cases = Transforms.Laplace.InverseCases(1 / (s * s + a), s, t);
        Assert.Equal(3, cases.Count);
        // a = 0: the double pole at 0 gives t
        Assert.Equal(t, cases.For(a.Is(0)));
        Assert.Equal((Expression.Sin(2 * t) / 2).Tidy(), cases.For(a.Is(4)));
        Assert.Throws<InvalidOperationException>(() => cases.For(b.Is(1)));
        // a = b is a double pole, which the result for a ≠ b does not cover
        var two = Transforms.Laplace.InverseCases(1 / ((s + a) * (s + b)), s, t);
        Assert.Single(two);
        Assert.Throws<InvalidOperationException>(() => two.For(a.Is(1), b.Is(1)));
        // contradicting cases are left out: the signs of a for s² + a and s² + 2a agree
        Assert.Equal(2, Transforms.Laplace.InverseCases(1 / ((s * s + a) * (s * s + 2 * a)), s, t).Count);
    }

    [Fact]
    public void A_domain_decides_the_case()
    {
        Assert.StartsWith("InverseLaplace", Transforms.Laplace.InverseTransform(1 / (s * s + a), s, t).ToString());
        var scope = new SymbolScope();
        var k = scope.Variable("k", Domain.PositiveReals);
        Assert.Equal((Expression.Sin(Expression.Sqrt(k) * t) / Expression.Sqrt(k)).Tidy(), Transforms.Laplace.InverseTransform(1 / (s * s + k), s, t));
        // e^{ks} is not the transform of a function on t > 0
        Assert.StartsWith("InverseLaplace", Transforms.Laplace.InverseTransform(Expression.Exp(k * s) / s, s, t).ToString());
        // no case distinction needed
        Assert.Equal(Expression.Exp(-a * t).Tidy(), Transforms.Laplace.InverseTransform(1 / (s + a), s, t));
        Assert.Equal(Expression.Pow(a, n), Transforms.ZTransform.InverseTransform(z / (z - a), z, n));
        // an unstated sign of a²: the discriminant is negative for every real a ≠ 0
        Assert.Equal((Expression.Sin(a * t) / a).Tidy(), Transforms.Laplace.InverseTransform(1 / (s * s + a * a), s, t));
    }

    [Fact]
    public void Residues_agree_with_numbers()
    {
        foreach (var f in new[]
        {
            1 / (z + a), (z + b) / (z * z + a), (z + 3) / P(z * z + 2 * a * z + b, 2), 1 / P(z * z + a, 3), b * z / ((z - a) * (z * z + 1)), P(z, 3) / P(z + a, 2),
        })
        {
            var cases = ComplexAnalysis.ResidueCalculus.ResidueCases(f, z);
            foreach (var (u, v) in Values)
            {
                var actual = cases.For(a.Is(u), b.Is(v));
                var expected = ComplexAnalysis.ResidueCalculus.Residues(f.Substitute(a, Expression.Constant(u)).Substitute(b, Expression.Constant(v)), z);
                Assert.Equal(expected.Count, actual.Length);
                foreach (var e in expected)
                {
                    var (at, value) = (e.Location.Evaluate(), e.Residue.Evaluate());
                    var same = actual.MinBy(p => (p.Location.Evaluate() - at).NormSquared)!;
                    Near(at.Re, same.Location.Evaluate().Re, $"{f}"); Near(at.Im, same.Location.Evaluate().Im, $"{f}");
                    Near(value.Re, same.Residue.Evaluate().Re, $"{f}, {u}, {v}"); Near(value.Im, same.Residue.Evaluate().Im, $"{f}, {u}, {v}");
                    Assert.Equal(e.Order, same.Order);
                }
            }
        }
    }

    [Fact]
    public void Fixed_points_of_a_moebius_transformation_with_parameters()
    {
        static ComplexExpression C(Expression re, Expression im) => new(re, im);
        var (zero, one) = (Expression.Constant(0), Expression.Constant(1));
        // z = a/z: ±√a, ±i√(-a); a = 0 is excluded by the determinant only, the case with a double point 0 is listed
        var inversion = new SymbolicMobiusTransformation(C(zero, zero), C(a, zero), C(one, zero), C(zero, zero));
        Assert.Throws<NotSupportedException>(() => inversion.FixedPoints());
        var cases = inversion.FixedPointCases();
        Assert.Equal(3, cases.Count);
        Assert.Equal(C(Expression.Constant(2), zero), cases.For(a.Is(4))[0].Point);
        Assert.Equal(C(zero, Expression.Constant(3)), cases.For(a.Is(-9))[0].Point);
        // general complex coefficients: T(z) = z at every point of every case
        var general = new SymbolicMobiusTransformation(C(a, one), C(b, zero), C(one, zero), C(zero, b)).FixedPointCases();
        foreach (var (u, v) in Values.Append((1, 1)))
        {
            foreach (var p in general.For(a.Is(u), b.Is(v)))
            {
                var x = p.Point!.Evaluate();
                var difference = (new ComplexOf<Rational>(u, 1) * x + new ComplexOf<Rational>(v, 0)) - x * (x + new ComplexOf<Rational>(0, v));
                Near(0, difference.Re, $"a = {u}, b = {v}"); Near(0, difference.Im, $"a = {u}, b = {v}");
            }
        }
    }

    [Fact]
    public void Factors_of_higher_degree_with_letters_are_reported()
    {
        // cubics are split by the sign of their discriminant: the cases agree with the transform without letters
        var cases = Transforms.Laplace.InverseCases(1 / (P(s, 3) + a * s + 1), s, t);
        foreach (int value in new[] { -3, 1, -1 })
        {
            var expected = Transforms.Laplace.InverseTransform(1 / (P(s, 3) + value * s + 1), s, t);
            var found = cases.For(a.Is(value));
            foreach (var at in new[] { new Rational(1, 2), new Rational(2) })
            {
                Assert.Equal(expected.Substitute(t, at).Evaluate().ToDouble(), found.Substitute(t, at).Evaluate().ToDouble(), 1e-9);
            }
        }
        // binomials s^n + a split by the sign of a into real quadratics with the n-th root of |a|
        foreach (var (degree, value) in new[] { (5, 2), (5, -3), (6, -3) })
        {
            var binomial = Transforms.Laplace.InverseCases(1 / (P(s, degree) + a), s, t);
            {
                var expected = Transforms.Laplace.InverseTransform(1 / (P(s, degree) + value), s, t);
                var found = binomial.For(a.Is(value));
                foreach (var at in new[] { new Rational(1, 2), new Rational(2) })
                {
                    Assert.Equal(expected.Substitute(t, at).Evaluate().ToDouble(), found.Substitute(t, at).Evaluate().ToDouble(), 1e-8);
                }
            }
        }
        // s^6 + a s^3 + 1 is quadratic in s^3: a = 3 gives two real s^3 = r (Δ = 5), a = 1 three real quadratics (Δ = -3)
        var trinomial = Transforms.Laplace.InverseCases(1 / (P(s, 6) + a * P(s, 3) + 1), s, t);
        foreach (int value in new[] { 3, 1 })
        {
            var expected = Transforms.Laplace.InverseTransform(1 / (P(s, 6) + value * P(s, 3) + 1), s, t);
            Assert.Equal(expected.Substitute(t, 1).Evaluate().ToDouble(), trinomial.For(a.Is(value)).Substitute(t, 1).Evaluate().ToDouble(), 1e-8);
        }
        // other quintics with letters: a sum over the roots of s^5 + a s + 1 while they are simple (discriminant 256a^5 + 3125 ≠ 0)
        var quintic = Transforms.Laplace.InverseCases(1 / (P(s, 5) + a * s + 1), s, t);
        foreach (int value in new[] { 2, -2 })
        {
            var expected = Transforms.Laplace.InverseTransform(1 / (P(s, 5) + value * s + 1), s, t);
            Assert.Equal(expected.Substitute(t, 1).Evaluate().ToDouble(), quintic.For(a.Is(value)).Substitute(t, 1).Evaluate().ToDouble(), 1e-8);
        }
        // squared: the residue of e^{st}/f² at a simple root α of f is the derivative of e^{st}/q² at α, q = f/(s - α)
        var square = Transforms.Laplace.InverseCases(1 / Expression.Pow(P(s, 5) + a * s + 1, 2), s, t);
        var squared = Transforms.Laplace.InverseTransform(1 / Expression.Pow(P(s, 5) + 2 * s + 1, 2), s, t);
        Assert.Equal(squared.Substitute(t, 1).Evaluate().ToDouble(), square.For(a.Is(2)).Substitute(t, 1).Evaluate().ToDouble(), 1e-8);
    }

    // s^4 + a s^2 + 1 has Δ = a² - 4. a = 3 and a = -3: Δ = 5 > 0, s^2 = (-a ± √5)/2 (both negative, both positive);
    // a = 1 and a = 0: Δ < 0, two real quadratics s^2 ± k s + 1 with k = √(2 - a). Each case must agree with the transform without letters.
    [Fact]
    public void Biquadratic_factors_with_letters_split_by_the_discriminant()
    {
        var cases = Transforms.Laplace.InverseCases(1 / (P(s, 4) + a * P(s, 2) + 1), s, t);
        foreach (int value in new[] { 3, -3, 1, 0 })
        {
            var expected = Transforms.Laplace.InverseTransform(1 / (P(s, 4) + value * P(s, 2) + 1), s, t);
            var found = cases.For(a.Is(value));
            foreach (var at in new[] { new Rational(1, 2), new Rational(2) })
            {
                Assert.Equal(expected.Substitute(t, at).Evaluate().ToDouble(), found.Substitute(t, at).Evaluate().ToDouble(), 1e-9);
            }
        }
    }

    [Fact]
    public void General_quartic_factors_with_letters_split_by_Ferrari()
    {
        // s^4 + as + 1 has no s^3 and s^2 terms but a linear one: Ferrari splits it into two quadratics whose coefficients come from the
        // largest root of the resolvent cubic; every case must agree with the transform of the factor with numbers
        var cases = Transforms.Laplace.InverseCases(1 / (P(s, 4) + a * s + 1), s, t);
        foreach (int value in new[] { 1, -2, 3 })
        {
            var expected = Transforms.Laplace.InverseTransform(1 / (P(s, 4) + value * s + 1), s, t);
            var found = cases.For(a.Is(value));
            foreach (var at in new[] { new Rational(1, 2), new Rational(2) })
            {
                Assert.Equal(expected.Substitute(t, at).Evaluate().ToDouble(), found.Substitute(t, at).Evaluate().ToDouble(), 1e-8);
            }
        }
        // with an s^3 term the factor is shifted by s = t - b/4 first
        var shifted = Transforms.Laplace.InverseCases(s / (P(s, 4) + P(s, 3) + a), s, t);
        foreach (int value in new[] { 1, -1 })
        {
            var expected = Transforms.Laplace.InverseTransform(s / (P(s, 4) + P(s, 3) + value), s, t);
            Assert.Equal(expected.Substitute(t, 1).Evaluate().ToDouble(), shifted.For(a.Is(value)).Substitute(t, 1).Evaluate().ToDouble(), 1e-8);
        }
    }
}
