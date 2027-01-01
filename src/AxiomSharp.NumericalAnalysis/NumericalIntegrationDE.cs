using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

// Double-exponential (tanh-sinh, exp-sinh, sinh-sinh) quadrature.
public static partial class NumericalIntegration
{
    private readonly record struct DeNode(Rational X, Rational Weight, bool Negligible);

    /// <summary>
    /// Tanh-sinh (double-exponential) quadrature on a finite interval
    /// </summary>
    /// <remarks>
    /// The substitution $x=\frac{a+b}{2}+\frac{b-a}{2}\tanh\left(\frac{\pi}{2}\sinh t\right)$ turns $\int_a^b f\,dx$ into $\int_{-\infty}^{\infty}f(x(t))\,x'(t)\,dt$, whose integrand decays double-exponentially, so the trapezoidal sum with step $h=2^{-k}$ converges extremely fast
    /// (also for integrable singularities at the end points, because $f$ is never evaluated at an end point). The step is halved until two successive sums differ by less than the tolerance
    /// (<c>Error</c> is that difference). Evaluation of $\tanh$/$\sinh$ uses <see cref="RationalMath"/> to <paramref name="context"/> accuracy (default 30 digits).
    /// </remarks>
    /// <param name="function">Integrand.</param>
    /// <param name="a">Lower limit.</param>
    /// <param name="b">Upper limit.</param>
    /// <param name="tolerance">Absolute tolerance, default $10^{-10}$.</param>
    /// <param name="maxLevel">Maximum number of step halvings.</param>
    /// <param name="context">Accuracy of the nodes.</param>
    public static IntegrationResult DoubleExponentialQuadrature(Func<Rational, Rational> function, Rational a, Rational b,
        Rational tolerance = default, int maxLevel = 6, EvaluationContext? context = null)
    {
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var halfPi = RationalMath.Pi(digits + 5) / 2;
        var r = (b - a) / 2;
        var mid = (a + b) / 2;
        var eps = new Rational(1, System.Numerics.BigInteger.Pow(10, digits));
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Substitute $x$ so that the integrand decays double-exponentially, then sum with step $h=2^{-k}$",
                @"x = \frac{a+b}{2} + \frac{b-a}{2}\tanh\!\left(\tfrac{\pi}{2}\sinh t\right)", rule: "tanh-sinh quadrature");
        }

        DeNode Map(Rational t)
        {
            var u = halfPi * RationalMath.Sinh(t, digits + 5);
            if (Rational.Abs(u) > digits * 2)
            {
                return new DeNode(mid, Rational.Zero, true);
            }

            var e2u = RationalMath.Exp(new Rational(2) * Rational.Abs(u), digits + 5);
            var dist = new Rational(2) / (Rational.One + e2u);      // 1 - tanh|u|
            if (dist < eps)
            {
                return new DeNode(mid, Rational.Zero, true);
            }

            var cosh = RationalMath.Cosh(u, digits + 5);
            var w = r * halfPi * RationalMath.Cosh(t, digits + 5) / (cosh * cosh);
            var x = t.IsNegative ? a + r * dist : b - r * dist;
            return new DeNode(x, w, false);
        }

        return DoubleExponentialCore(function, Map, tolerance, maxLevel, digits, QuadratureMethod.TanhSinh);
    }

    /// <summary>
    /// Exp-sinh quadrature for $\int_a^\infty f\,dx$ (use <see cref="DoubleExponentialFromInfinity"/> for $\int_{-\infty}^b$)
    /// </summary>
    /// <remarks>
    /// Substitution $x=a+\exp\left(\frac{\pi}{2}\sinh t\right)$; the integrand must decay at least like $x^{-1-\varepsilon}$ (algebraically or exponentially) for the integral to exist.
    /// Otherwise as <see cref="DoubleExponentialQuadrature"/>.
    /// </remarks>
    public static IntegrationResult DoubleExponentialToInfinity(Func<Rational, Rational> function, Rational a,
        Rational tolerance = default, int maxLevel = 6, EvaluationContext? context = null)
    {
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var halfPi = RationalMath.Pi(digits + 5) / 2;
        var eps = new Rational(1, System.Numerics.BigInteger.Pow(10, digits));
        var huge = System.Numerics.BigInteger.Pow(10, digits * 2);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Substitute $x$ so that the integrand decays double-exponentially, then sum with step $h=2^{-k}$",
                @"x = a + \exp\!\left(\tfrac{\pi}{2}\sinh t\right)", rule: "exp-sinh quadrature");
        }

        DeNode Map(Rational t)
        {
            var u = halfPi * RationalMath.Sinh(t, digits + 5);
            if (u > RationalMath.Ln(new Rational(huge), digits + 5))
            {
                return new DeNode(a, Rational.Zero, true);
            }

            var e = RationalMath.Exp(u, digits + 5);
            if (e < eps)
            {
                return new DeNode(a, Rational.Zero, true);
            }

            return new DeNode(a + e, halfPi * RationalMath.Cosh(t, digits + 5) * e, false);
        }

        return DoubleExponentialCore(function, Map, tolerance, maxLevel, digits, QuadratureMethod.ExpSinh);
    }

    /// <summary>Exp-sinh quadrature for $\int_{-\infty}^b f\,dx$ (substitutes $x=b-y$).</summary>
    public static IntegrationResult DoubleExponentialFromInfinity(Func<Rational, Rational> function, Rational b,
        Rational tolerance = default, int maxLevel = 6, EvaluationContext? context = null) =>
        DoubleExponentialToInfinity(y => function(b - y), Rational.Zero, tolerance, maxLevel, context);

    /// <summary>
    /// Sinh-sinh quadrature for $\int_{-\infty}^{\infty} f\,dx$
    /// </summary>
    /// <remarks>
    /// Substitution $x=\sinh\left(\frac{\pi}{2}\sinh t\right)$; $f$ must decay at both ends (for example $e^{-x^2}$, giving $\sqrt\pi$).
    /// Otherwise as <see cref="DoubleExponentialQuadrature"/>.
    /// </remarks>
    public static IntegrationResult DoubleExponentialRealLine(Func<Rational, Rational> function,
        Rational tolerance = default, int maxLevel = 6, EvaluationContext? context = null)
    {
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var halfPi = RationalMath.Pi(digits + 5) / 2;
        var limit = new Rational(System.Numerics.BigInteger.Pow(10, digits));
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Substitute $x$ so that the integrand decays double-exponentially, then sum with step $h=2^{-k}$",
                @"x = \sinh\!\left(\tfrac{\pi}{2}\sinh t\right)", rule: "sinh-sinh quadrature");
        }

        DeNode Map(Rational t)
        {
            var u = halfPi * RationalMath.Sinh(t, digits + 5);
            if (Rational.Abs(u) > 60)
            {
                return new DeNode(Rational.Zero, Rational.Zero, true);   // |x| > 1e25: beyond any decaying integrand
            }

            var x = RationalMath.Sinh(u, digits + 5);
            return new DeNode(x, halfPi * RationalMath.Cosh(t, digits + 5) * RationalMath.Cosh(u, digits + 5), false);
        }

        return DoubleExponentialCore(function, Map, tolerance, maxLevel, digits, QuadratureMethod.SinhSinh);
    }

    private static IntegrationResult DoubleExponentialCore(Func<Rational, Rational> f, Func<Rational, DeNode> map,
        Rational tolerance, int maxLevel, int digits, QuadratureMethod name)
    {
        tolerance = tolerance == default ? new Rational(1, 10_000_000_000) : tolerance;
        var termEps = new Rational(1, System.Numerics.BigInteger.Pow(10, digits));
        int evaluations = 0;
        int bits = (int)Math.Ceiling((digits + 5) * 3.3219280948873622) + 32;
        const int tMax = 8;

        Rational Level(int level)
        {
            var h = new Rational(1, 1L << level);
            int step = level == 0 ? 1 : 2;
            int start = level == 0 ? 0 : 1;
            var sum = Rational.Zero;
            bool plusDone = false, minusDone = false;
            for (int j = start; ; j += step)
            {
                var t = h * j;
                if (t > tMax)
                {
                    break;
                }

                if (!plusDone)
                {
                    var m = map(t);
                    if (m.Negligible)
                    {
                        plusDone = true;
                    }
                    else
                    {
                        var term = NumericHelpers.Limit(m.Weight * f(m.X), bits);
                        evaluations++;
                        sum += term;
                        if (t > 1 && Rational.Abs(term) < termEps)
                        {
                            plusDone = true;
                        }
                    }
                }
                if (j != 0 && !minusDone)
                {
                    var m = map(-t);
                    if (m.Negligible)
                    {
                        minusDone = true;
                    }
                    else
                    {
                        var term = NumericHelpers.Limit(m.Weight * f(m.X), bits);
                        evaluations++;
                        sum += term;
                        if (t > 1 && Rational.Abs(term) < termEps)
                        {
                            minusDone = true;
                        }
                    }
                }
                if (j == 0)
                {
                    minusDone = false;
                }

                if (plusDone && minusDone)
                {
                    break;
                }
            }
            return sum;
        }

        var previous = Level(0);
        var estimate = previous;   // h = 1
        Rational error = Rational.Abs(estimate);
        for (int level = 1; level <= maxLevel; level++)
        {
            var h = new Rational(1, 1L << level);
            var next = estimate / 2 + h * Level(level);
            error = Rational.Abs(next - estimate);
            estimate = next;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Step width h = 2^-{level}"))
                {
                    NumericHelpers.Value("Trapezoid sum", "T_h", estimate);
                    Steps.AddFormula(error < tolerance ? "Stopping criterion met" : "Stopping criterion not met",
                        $"|T_h - T_{{2h}}| = {NumericHelpers.Fmt(error)} {(error < tolerance ? "<" : @"\ge")} {NumericHelpers.Fmt(tolerance)}");
                }
            }

            if (error < tolerance)
            {
                break;
            }
        }
        return new IntegrationResult(estimate, error, evaluations, name);
    }

    /// <summary>Tanh-sinh quadrature for a symbolic integrand.</summary>
    public static IntegrationResult DoubleExponentialQuadrature(Expression function, Expression variable, Rational a, Rational b,
        Rational tolerance = default, int maxLevel = 6, EvaluationContext? context = null) =>
        DoubleExponentialQuadrature(NumericHelpers.Func1(function, variable, context), a, b, tolerance, maxLevel, context);

    /// <summary>Exp-sinh quadrature on $[a,\infty)$ for a symbolic integrand.</summary>
    public static IntegrationResult DoubleExponentialToInfinity(Expression function, Expression variable, Rational a,
        Rational tolerance = default, int maxLevel = 6, EvaluationContext? context = null) =>
        DoubleExponentialToInfinity(NumericHelpers.Func1(function, variable, context), a, tolerance, maxLevel, context);

    /// <summary>Sinh-sinh quadrature on the real line for a symbolic integrand.</summary>
    public static IntegrationResult DoubleExponentialRealLine(Expression function, Expression variable,
        Rational tolerance = default, int maxLevel = 6, EvaluationContext? context = null) =>
        DoubleExponentialRealLine(NumericHelpers.Func1(function, variable, context), tolerance, maxLevel, context);
}
