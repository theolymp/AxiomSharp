using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.NumericalAnalysis;

public static partial class RootFinding
{
    /// <summary>Result of a complex root search.</summary>
    /// <param name="Root">The approximate root $z^*$.</param>
    /// <param name="FunctionValue">$f(z^*)$.</param>
    /// <param name="Iterations">Number of iterations.</param>
    /// <param name="Converged"><c>true</c> if $|z_{k+1} - z_k|$ fell below the tolerance.</param>
    public sealed record ComplexRootResult(ComplexOf<Rational> Root, ComplexOf<Rational> FunctionValue, int Iterations, bool Converged);

    /// <summary>
    /// Müller's method in complex arithmetic: finds real and complex zeros of $f$ from three starting points.
    /// </summary>
    /// <remarks>
    /// With $h_1 = z_1 - z_0$, $h_2 = z_2 - z_1$, the divided differences $\delta_1 = \frac{f_1 - f_0}{h_1}$, $\delta_2 = \frac{f_2 - f_1}{h_2}$,
    /// $d = \frac{\delta_2 - \delta_1}{h_1 + h_2}$ and $b = \delta_2 + h_2 d$ the parabola through the three points has the zero
    /// $z_3 = z_2 - \frac{2f_2}{b \pm \sqrt{b^2 - 4f_2 d}}$ nearest to $z_2$ (the sign that maximises $|b \pm \sqrt{\cdot}|$). A negative or
    /// complex discriminant is no obstacle: $\sqrt{w} = \sqrt{\frac{|w| + \operatorname{Re} w}{2}} + i\operatorname{sgn}(\operatorname{Im} w)\sqrt{\frac{|w| - \operatorname{Re} w}{2}}$
    /// (principal root, to <c>context.Digits</c> digits), so real starting points can lead to a complex root (for example
    /// $z^2 + 1$ from $0, 1, 2$). Iterates are rounded to <c>Digits</c> + 5 digits; the method stops when $|z_{k+1} - z_k| \lt$ tolerance and
    /// $f(z_{k+1})$ is small or a difference quotient confirms a zero there (a tiny step on a very steep parabola alone does
    /// not count).
    /// </remarks>
    public static ComplexRootResult MullerComplex(
        Func<ComplexOf<Rational>, ComplexOf<Rational>> function, ComplexOf<Rational> z0, ComplexOf<Rational> z1, ComplexOf<Rational> z2,
        Rational tolerance = default, int maxIterations = 100, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(function);
        tolerance = NumericHelpers.Tol(tolerance);
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var tol2 = tolerance * tolerance;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Parabola through the last three iterates, zero nearest to $z_k$ (complex arithmetic)",
                @"z_{k+1} = z_k - \frac{2 f(z_k)}{b \pm \sqrt{b^2 - 4 f(z_k)\, d}}", rule: "Müller's method");
        }

        var f0 = function(z0);
        var f1 = function(z1);
        var f2 = function(z2);
        for (int k = 1; k <= maxIterations; k++)
        {
            if (f2.IsZero)
            {
                return new ComplexRootResult(z2, f2, k - 1, true);
            }

            var h1 = z1 - z0;
            var h2 = z2 - z1;
            if (h1.IsZero || h2.IsZero || (h1 + h2).IsZero)
            {
                return new ComplexRootResult(z2, f2, k - 1, false);
            }

            var d1 = (f1 - f0) / h1;
            var d2 = (f2 - f1) / h2;
            var d = (d2 - d1) / (h1 + h2);
            var b = d2 + h2 * d;
            var root = PrincipalSqrt(b * b - 4 * f2 * d, digits + 5);
            var plus = b + root;
            var minus = b - root;
            var denominator = Norm2(plus) >= Norm2(minus) ? plus : minus;
            if (denominator.IsZero)
            {
                return new ComplexRootResult(z2, f2, k - 1, false);
            }

            var z3 = Round(z2 - 2 * f2 / denominator, digits + 5);
            var f3 = function(z3);
            var step2 = Norm2(z3 - z2);
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Iteration {k}"))
                {
                    Steps.AddFormula("Iterate", $@"z_{{{k}}} = {NumericHelpers.Decimal(z3.Re, 12)} {(z3.Im.IsNegative ? "-" : "+")} {NumericHelpers.Decimal(Rational.Abs(z3.Im), 12)}\,i", approximate: true);
                }
            }

            if (step2 < tol2 && IsRootAfterSmallStep(function, z3, f3, tolerance))
            {
                return new ComplexRootResult(z3, f3, k, true);
            }

            (z0, f0, z1, f1, z2, f2) = (z1, f1, z2, f2, z3, f3);
        }
        return new ComplexRootResult(z2, f2, maxIterations, false);
    }

    /// <summary>
    /// Müller's method for an expression in <paramref name="variable"/>, evaluated in complex arithmetic: polynomials with rational
    /// coefficients by Horner's scheme, other expressions with principal branches ($\ln(-1) = i\pi$, $\sqrt{-4} = 2i$) from
    /// $+, -, \cdot, /$, powers, $\exp$, the logarithms, $\sqrt{\;}$, the trigonometric and hyperbolic functions with their
    /// reciprocals and inverses, $\psi$ and its derivatives; see <see cref="MullerComplex(Func{ComplexOf{Rational}, ComplexOf{Rational}}, ComplexOf{Rational}, ComplexOf{Rational}, ComplexOf{Rational}, Rational, int, EvaluationContext?)"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">An iterate is non-real and the expression applies another function to a non-real number.</exception>
    public static ComplexRootResult MullerComplex(Expression function, Expression variable, ComplexOf<Rational> z0, ComplexOf<Rational> z1, ComplexOf<Rational> z2,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100)
    {
        ArgumentNullException.ThrowIfNull(function);
        var name = variable is VariableExpression v ? v.Name : throw new ArgumentException("The variable must be a variable expression.", nameof(variable));
        if (!global::AxiomSharp.Core.Algebra.Polynomial.TryFrom(function, name, out var p))
        {
            var ctx = context ?? EvaluationContext.Empty;
            return MullerComplex(RootSumExpression.ComplexFunction(function, name, ctx, ctx.Digits + 15), z0, z1, z2, tolerance, maxIterations, context);
        }

        ComplexOf<Rational> Horner(ComplexOf<Rational> z)
        {
            var r = ComplexOf<Rational>.Zero;
            for (int i = p.Degree; i >= 0; i--)
            {
                r = r * z + new ComplexOf<Rational>(p[i]);
            }

            return r;
        }
        return MullerComplex(Horner, z0, z1, z2, tolerance, maxIterations, context);
    }

    // see the real counterpart: |f| <= h, or |f|^2 h <= |f(z + h) - f(z)|^2
    private static bool IsRootAfterSmallStep(Func<ComplexOf<Rational>, ComplexOf<Rational>> function, ComplexOf<Rational> z,
        ComplexOf<Rational> fz, Rational tolerance)
    {
        var size = Norm2(fz);
        if (size <= tolerance * tolerance)
        {
            return true;
        }

        var difference = function(z + new ComplexOf<Rational>(tolerance)) - fz;
        return size * tolerance <= Norm2(difference);
    }

    private static Rational Norm2(ComplexOf<Rational> z) => z.Re * z.Re + z.Im * z.Im;

    private static ComplexOf<Rational> Round(ComplexOf<Rational> z, int digits) => new(RationalMath.Round(z.Re, digits), RationalMath.Round(z.Im, digits));

    /// <summary>Principal square root $\sqrt{\frac{|w|+u}{2}} + i\operatorname{sgn}(v)\sqrt{\frac{|w|-u}{2}}$ of $w = u + iv$.</summary>
    private static ComplexOf<Rational> PrincipalSqrt(ComplexOf<Rational> w, int digits)
    {
        if (w.IsZero)
        {
            return ComplexOf<Rational>.Zero;
        }

        var modulus = RationalMath.Sqrt(Norm2(w), digits + 5);
        var re = RationalMath.Sqrt(RationalMath.Round((modulus + w.Re) / 2, digits + 5), digits);
        var im = RationalMath.Sqrt(RationalMath.Round((modulus - w.Re) / 2, digits + 5), digits);
        if (w.Re >= 0 && w.Im.IsZero)
        {
            return new ComplexOf<Rational>(re);
        }

        if (w.Im.IsZero)
        {
            return new ComplexOf<Rational>(Rational.Zero, im);           // negative real: i√|u|
        }

        return new ComplexOf<Rational>(re, w.Im.IsNegative ? -im : im);
    }
}
