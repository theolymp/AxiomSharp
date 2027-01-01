using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Complex functions $f = u(x, y) + i\,v(x, y)$ of $z = x + iy$: Cauchy–Riemann equations and holomorphy, Möbius and other
/// conformal maps, Laurent series and singularities, branches of logarithm and powers, residues
/// (<see cref="ResidueCalculus"/>), harmonic functions and special functions of a complex argument.
/// </summary>
/// <remarks>
/// Results are exact (symbolic or <see cref="Rational"/>) wherever the mathematics allows it; members that are inherently
/// approximate (quadrature along paths, special functions at irrational values) work in rational arithmetic to
/// <see cref="EvaluationContext.Digits"/> decimal digits and say so in their documentation.
/// </remarks>
public static partial class ComplexAnalysis
{
    /// <summary>
    /// A complex function $f(x + iy) = u(x, y) + i\,v(x, y)$ given by its real part $u$ and imaginary part $v$ as real
    /// expressions in the variables <see cref="X"/> and <see cref="Y"/> (default <c>x</c>, <c>y</c>).
    /// </summary>
    /// <param name="RealPart">$u(x, y)$.</param>
    /// <param name="ImaginaryPart">$v(x, y)$.</param>
    public record ComplexFunction(Expression RealPart, Expression ImaginaryPart)
    {
        /// <summary>Name of the variable of the real part of $z$ (default <c>x</c>).</summary>
        public string X { get; init; } = "x";

        /// <summary>Name of the variable of the imaginary part of $z$ (default <c>y</c>).</summary>
        public string Y { get; init; } = "y";

        /// <summary>
        /// Splits $f(z)$ into real and imaginary part with all three variables as objects: <c>FromExpression(z * z, z, x, y)</c>.
        /// </summary>
        /// <exception cref="ArgumentException">Two of the variables have the same name; the function binds them by name.</exception>
        /// <exception cref="NotSupportedException">For other functions of $z$.</exception>
        public static ComplexFunction FromExpression(Expression f, VariableExpression z, VariableExpression x, VariableExpression y)
        {
            ArgumentNullException.ThrowIfNull(z);
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);
            if (x.Symbol == y.Symbol || x.Name == y.Name)
            {
                throw new ArgumentException("The real and imaginary part variables must have different names.", nameof(y));
            }

            var (re, im) = SymbolIsolation.Run([f], z, (e, name) =>
            {
                var parts = ComplexParts.Split(e[0], name, x, y);
                return (parts.Real.Tidy(), parts.Imaginary.Tidy());
            }, static (r, restore, _) => (restore(r.Item1), restore(r.Item2)));
            return new ComplexFunction(re, im) { X = x.Name, Y = y.Name };
        }

        /// <summary>
        /// Splits an expression $f(z)$ into $u + iv$ with $z = x + iy$ (exact, symbolic). Supported are constants, real
        /// parameters, the variable <c>i</c> as imaginary unit, $+, -, \cdot, /$, integer powers, $e^{w}$, $\sin$, $\cos$,
        /// $\tan$, $\sinh$, $\cosh$, $\ln$ (principal branch, $\arg$ written as $\arctan(v/u)$, valid for $\operatorname{Re} w \gt 0$
        /// and up to a constant $\pm\pi$ elsewhere), $\sqrt{w}$ and the non-holomorphic $\bar z$ (<c>conj</c>),
        /// $\operatorname{Re}$, $\operatorname{Im}$ (<c>re</c>, <c>im</c>) and $|z|$ (<c>abs</c>).
        /// </summary>
        /// <example>$z^2 = (x^2 - y^2) + i\,2xy$, $e^{z} = e^{x}\cos y + i\,e^{x}\sin y$.</example>
        /// <exception cref="NotSupportedException">For other functions of $z$.</exception>
        public static ComplexFunction FromExpression(Expression f, string z, string x = "x", string y = "y")
        {
            ArgumentNullException.ThrowIfNull(f);
            var parts = ComplexParts.Split(f, z, Expression.Variable(x), Expression.Variable(y));
            var result = new ComplexFunction(parts.Real.Tidy(), parts.Imaginary.Tidy()) { X = x, Y = y };
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Real and imaginary part with {z} = {x} + i{y}",
                    $"u = {result.RealPart.ToLatex()}, \\quad v = {result.ImaginaryPart.ToLatex()}", "z = x + iy");
            }

            return result;
        }

        /// <summary>
        /// Evaluates the function at $z$. The real and imaginary part of $z$ are bound to <see cref="X"/>/<see cref="Y"/>
        /// and, for compatibility, to <c>Re_z</c>/<c>Im_z</c>.
        /// </summary>
        public ComplexOf<Rational> Evaluate(ComplexOf<Rational> z, IReadOnlyDictionary<string, Rational> variables = null!)
            => Evaluate(z, variables is null ? EvaluationContext.Empty : EvaluationContext.From(variables));

        /// <summary>Evaluates the function at $z$ with the values and accuracy of <paramref name="context"/>.</summary>
        public ComplexOf<Rational> Evaluate(ComplexOf<Rational> z, EvaluationContext context)
        {
            var ctx = (context ?? EvaluationContext.Empty)
                .With(X, z.Re).With(Y, z.Im).With("Re_z", z.Re).With("Im_z", z.Im);
            return new ComplexOf<Rational>(RealPart.Evaluate(ctx), ImaginaryPart.Evaluate(ctx));
        }

        /// <summary>
        /// The Cauchy–Riemann equations $u_x = v_y$, $u_y = -v_x$, decided symbolically (see <see cref="CauchyRiemannResult"/>).
        /// </summary>
        public CauchyRiemannResult CauchyRiemann()
        {
            var ux = RealPart.Differentiate(X).Tidy();
            var uy = RealPart.Differentiate(Y).Tidy();
            var vx = ImaginaryPart.Differentiate(X).Tidy();
            var vy = ImaginaryPart.Differentiate(Y).Tidy();
            var r1 = ComplexParts.Normal(ux - vy);
            var r2 = ComplexParts.Normal(uy + vx);
            var (z1, e1) = ComplexParts.ZeroTest(r1);
            var (z2, e2) = ComplexParts.ZeroTest(r2);
            bool holds = z1 && z2;
            // a "no" is always rigorous: a residual was a non-zero constant or non-zero at a sample point
            bool exact = !holds || (e1 && e2);
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Cauchy–Riemann equations", "u_x = v_y, \\qquad u_y = -v_x", "Cauchy–Riemann");
                Steps.AddFormula("Partial derivatives",
                    $"u_x = {ux.ToLatex()},\\ u_y = {uy.ToLatex()},\\ v_x = {vx.ToLatex()},\\ v_y = {vy.ToLatex()}");
                Steps.AddFormula("Residuals", $"u_x - v_y = {r1.ToLatex()}, \\qquad u_y + v_x = {r2.ToLatex()}");
                Steps.Add(holds ? "Both residuals vanish identically: the equations hold everywhere u and v are defined"
                    : "A residual does not vanish identically: f is not holomorphic on any open set where it is non-zero");
            }
            return new CauchyRiemannResult(ux, uy, vx, vy, r1, r2, holds, exact);
        }

        /// <summary>
        /// True if $u + iv$ satisfies the Cauchy–Riemann equations identically (symbolic zero test of $u_x - v_y$ and
        /// $u_y + v_x$). Then $f$ is holomorphic wherever $u$, $v$ and their partial derivatives are defined and continuous.
        /// </summary>
        public bool IsAnalytic(VariableExpression x, VariableExpression y)
            => (this with { X = x.Name, Y = y.Name }).CauchyRiemann().Holds;

        /// <summary>
        /// True if $f$ is complex differentiable at the single point <paramref name="point"/>: the partial derivatives are
        /// defined there and satisfy the Cauchy–Riemann equations at that point (values within $10^{5-d}$ of zero,
        /// $d$ = <see cref="EvaluationContext.Digits"/>). For example $|z|^2$ is complex differentiable at $0$ only.
        /// </summary>
        public bool IsComplexDifferentiableAt(ComplexOf<Rational> point, EvaluationContext? context = null)
        {
            var cr = CauchyRiemann();
            var ctx = (context ?? EvaluationContext.Empty).With(X, point.Re).With(Y, point.Im);
            var tol = new Rational(1, BigInteger.Pow(10, Math.Max(5, ctx.Digits - 5)));
            try
            {
                return Rational.Abs(cr.RealResidual.Evaluate(ctx)) < tol && Rational.Abs(cr.ImaginaryResidual.Evaluate(ctx)) < tol;
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException)
            {
                return false;
            }
        }

        /// <summary>
        /// True if $f$ is holomorphic at <paramref name="point"/>, i.e. complex differentiable on a neighbourhood: the
        /// Cauchy–Riemann equations hold identically and $u$, $v$ and their first partial derivatives are defined at the
        /// point (a singularity of the expressions, such as a zero of a denominator, makes the answer <c>false</c>).
        /// </summary>
        public bool IsHolomorphicAt(ComplexOf<Rational> point, EvaluationContext? context = null)
        {
            var cr = CauchyRiemann();
            if (!cr.Holds)
            {
                return false;
            }

            var ctx = (context ?? EvaluationContext.Empty).With(X, point.Re).With(Y, point.Im);
            try
            {
                foreach (var e in new[] { RealPart, ImaginaryPart, cr.Ux, cr.Uy, cr.Vx, cr.Vy })
                {
                    _ = e.Evaluate(ctx);
                }

                return true;
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException)
            {
                return false;
            }
        }

        /// <summary>Complex derivative $f'(z) = u_x + i\,v_x$ (valid where $f$ is holomorphic).</summary>
        public ComplexFunction Derivative(VariableExpression x, VariableExpression y)
            => new ComplexFunction(RealPart.Differentiate(x).Tidy(), ImaginaryPart.Differentiate(x).Tidy()) { X = x.Name, Y = y.Name };

        /// <summary>Complex derivative $f'(z) = u_x + i\,v_x$ in the variables <see cref="X"/>, <see cref="Y"/>.</summary>
        public ComplexFunction Derivative()
            => new ComplexFunction(RealPart.Differentiate(X).Tidy(), ImaginaryPart.Differentiate(X).Tidy()) { X = X, Y = Y };
    }

    /// <summary>Outcome of the Cauchy–Riemann test of $u + iv$.</summary>
    /// <param name="Ux">$\partial u/\partial x$.</param>
    /// <param name="Uy">$\partial u/\partial y$.</param>
    /// <param name="Vx">$\partial v/\partial x$.</param>
    /// <param name="Vy">$\partial v/\partial y$.</param>
    /// <param name="RealResidual">$u_x - v_y$ in normal form.</param>
    /// <param name="ImaginaryResidual">$u_y + v_x$ in normal form.</param>
    /// <param name="Holds">True if both residuals vanish identically.</param>
    /// <param name="IsExact">True if the verdict is rigorous: a residual reduced to the constant $0$ (rational/trigonometric
    /// normal form) or was certainly non-zero at a sample point. False only for a "holds" verdict that rests on evaluation
    /// at sample points.</param>
    public sealed record CauchyRiemannResult(
        Expression Ux, Expression Uy, Expression Vx, Expression Vy,
        Expression RealResidual, Expression ImaginaryResidual, bool Holds, bool IsExact);

    /// <summary>
    /// Conformal mappings. Möbius transformations with exact coefficients are modelled by
    /// <see cref="MobiusTransformation"/>; the maps below take and return <see cref="Complex"/> values (exact rational
    /// arithmetic for Möbius, Joukowsky and Cayley maps; $e^{z}$, $\ln z$, $z^{n}$, $\sqrt z$ to 30 digits).
    /// </summary>
    public static class ConformalMappings
    {
        /// <summary>Möbius transformation $w = \frac{az + b}{cz + d}$, $ad - bc \ne 0$ (exact).</summary>
        public static ComplexOf<Rational> MobiusTransform(ComplexOf<Rational> z, ComplexOf<Rational> a, ComplexOf<Rational> b, ComplexOf<Rational> c, ComplexOf<Rational> d)
        {
            var determinant = a * d - b * c;
            if (determinant.IsZero)
            {
                throw new ArgumentException("Invalid Möbius transformation (determinant is zero)");
            }

            if ((c * z + d).IsZero)
            {
                throw new DivideByZeroException("Möbius transformation undefined at this point");
            }

            return new MobiusTransformation(a, b, c, d).Apply(z)!.Value;
        }

        /// <summary>Exponential map $w = e^{z}$: horizontal strips to sectors, vertical lines to circles (30 digits).</summary>
        public static ComplexOf<Rational> ExponentialMapping(ComplexOf<Rational> z) => ComplexOf<Rational>.Exp(z);

        /// <summary>Principal logarithm $w = \operatorname{Log} z$: sectors to horizontal strips (30 digits); see <see cref="Branches"/> for exact values.</summary>
        public static ComplexOf<Rational> LogarithmicMapping(ComplexOf<Rational> z) => ComplexOf<Rational>.Log(z);

        /// <summary>Power map $w = z^{n}$ (principal branch): sectors to sectors with the angle multiplied by $n$; exact for integer $n$.</summary>
        public static ComplexOf<Rational> PowerMapping(ComplexOf<Rational> z, Rational n)
        {
            if (n.IsInteger && BigInteger.Abs(n.Numerator) <= 1 << 16)
            {
                int k = (int)n.Numerator;
                if (k < 0 && z.IsZero)
                {
                    throw new DivideByZeroException("0 has no negative power.");
                }

                var p = ComplexOf<Rational>.One;
                var b = k < 0 ? z.Reciprocal() : z;
                for (int e = Math.Abs(k); e > 0; e >>= 1, b *= b)
                {
                    if ((e & 1) == 1)
                    {
                        p *= b;
                    }
                }

                return p;
            }
            return ComplexOf<Rational>.Pow(z, new ComplexOf<Rational>(n));
        }

        /// <summary>Principal square root $w = \sqrt z$: the plane slit along $(-\infty, 0]$ to the right half-plane.</summary>
        public static ComplexOf<Rational> SquareRootMapping(ComplexOf<Rational> z) => Branches.SqrtExact(z) ?? ComplexOf<Rational>.Sqrt(z);

        /// <summary>Joukowsky transformation $w = \frac12\left(z + \frac1z\right)$ (airfoil profiles), exact.</summary>
        public static ComplexOf<Rational> JoukowskyTransform(ComplexOf<Rational> z)
        {
            if (z.IsZero)
            {
                throw new DivideByZeroException("Joukowsky transformation undefined at z = 0");
            }

            return (z + z.Reciprocal()) / 2;
        }

        /// <summary>Cayley transformation $w = \frac{z - i}{z + i}$: upper half-plane to unit disk, exact.</summary>
        public static ComplexOf<Rational> CayleyTransform(ComplexOf<Rational> z)
        {
            var i = ComplexOf<Rational>.I;
            var denominator = z + i;
            if (denominator.IsZero)
            {
                throw new DivideByZeroException("Cayley transformation undefined at z = -i");
            }

            return (z - i) / denominator;
        }

        /// <summary>Inverse Cayley transformation $z = i\,\frac{1 + w}{1 - w}$: unit disk to upper half-plane, exact.</summary>
        public static ComplexOf<Rational> InverseCayleyTransform(ComplexOf<Rational> w)
        {
            var i = ComplexOf<Rational>.I;
            var denominator = ComplexOf<Rational>.One - w;
            if (denominator.IsZero)
            {
                throw new DivideByZeroException("Inverse Cayley transformation undefined at w = 1");
            }

            return i * (ComplexOf<Rational>.One + w) / denominator;
        }
    }

    /// <summary>Power and Laurent series with given coefficients, Taylor coefficients and radii of convergence.</summary>
    public static class ComplexSeries
    {
        /// <summary>Partial sum $\sum_{n=0}^{N-1} a_n (z - z_0)^n$ (exact).</summary>
        public static ComplexOf<Rational> EvaluatePowerSeries(ComplexOf<Rational>[] coefficients, ComplexOf<Rational> z, ComplexOf<Rational> center, int terms)
        {
            var result = ComplexOf<Rational>.Zero;
            var power = ComplexOf<Rational>.One;
            var zMinusCenter = z - center;
            for (int n = 0; n < Math.Min(coefficients.Length, terms); n++)
            {
                result += coefficients[n] * power;
                power *= zMinusCenter;
            }
            return result;
        }

        /// <summary>
        /// Estimate of the radius of convergence $R = \lim |a_n/a_{n+1}|$ from finitely many coefficients (the last available
        /// ratio; $-1$ for fewer than two coefficients). This is a heuristic; for rational functions use the exact
        /// <see cref="RadiusOfConvergence(Expression, string, ComplexOf{Rational})"/>.
        /// </summary>
        public static Rational RadiusOfConvergence(ComplexOf<Rational>[] coefficients)
        {
            if (coefficients.Length < 2)
            {
                return new Rational(-1);
            }

            var ratios = new List<Rational>();
            for (int i = 0; i < coefficients.Length - 1; i++)
            {
                if (!coefficients[i + 1].IsZero)
                {
                    ratios.Add((coefficients[i] / coefficients[i + 1]).Magnitude);
                }
            }

            return ratios.LastOrDefault();
        }

        /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
        public static Expression? RadiusOfConvergence(Expression f, VariableExpression z, ComplexOf<Rational> center)
            => SymbolIsolation.Distinct(f, z, (e, name) => RadiusOfConvergence(e, name, center));

        /// <summary>
        /// Exact radius of convergence of the Taylor series of $f$ at $z_0$: the distance from $z_0$ to the nearest pole, as an
        /// expression (for example $\sqrt 2$ or $2\pi$), or <c>null</c> for an entire function ($R = \infty$). $f$ is a rational
        /// function or a quotient as in <see cref="ResidueCalculus.Residues(Expression, string, ComplexOf{Rational}, Rational)"/>;
        /// removable singularities do not count. Off the real axis, a numerator with unknown zeros (such as $e^z+z$) is differentiated
        /// and evaluated at the denominator zero to decide whether it cancels.
        /// </summary>
        /// <exception cref="NotSupportedException">If the singularities cannot be located, or a numerator value can be neither
        /// simplified to zero nor told apart from it.</exception>
        /// <exception cref="ArgumentException">If $z_0$ is a pole.</exception>
        public static Expression? RadiusOfConvergence(Expression f, string z, ComplexOf<Rational> center)
        {
            List<LaurentAnalysis.PoleInfo> poles;
            try
            {
                poles = LaurentAnalysis.PoleDistances(f, z, center);
            }
            catch (NotSupportedException)
            {
                var radius = ElementaryQuotient.Parse(f, z).Radius(center);
                Steps.Add(radius is null ? "The function is entire: R = ∞"
                    : "The radius of convergence is the distance to the nearest singularity", radius);
                return radius;
            }

            if (poles.Any(p => p.AtCenter))
            {
                throw new ArgumentException("The centre is a pole of the function.");
            }

            var nearest = poles.OrderBy(p => p.Approximation).FirstOrDefault();
            Steps.Add(nearest is null ? "The function has no poles: R = ∞"
                : "The radius of convergence is the distance to the nearest pole", nearest?.Distance);
            return nearest?.Distance;
        }

        /// <summary>
        /// Laurent sum $\sum_{n=1}^{N} b_n (z - z_0)^{-n} + \sum_{n \ge 0} a_n (z - z_0)^n$ with given coefficients
        /// (<paramref name="negativeCoeffs"/>[k] belongs to $(z - z_0)^{-(k+1)}$), exact.
        /// </summary>
        public static ComplexOf<Rational> EvaluateLaurentSeries(ComplexOf<Rational>[] negativeCoeffs, ComplexOf<Rational>[] positiveCoeffs, ComplexOf<Rational> z, ComplexOf<Rational> center)
        {
            var result = ComplexOf<Rational>.Zero;
            var zMinusCenter = z - center;
            var power = ComplexOf<Rational>.One;
            for (int n = 0; n < negativeCoeffs.Length; n++)
            {
                power /= zMinusCenter;
                result += negativeCoeffs[n] * power;
            }
            power = ComplexOf<Rational>.One;
            for (int n = 0; n < positiveCoeffs.Length; n++)
            {
                result += positiveCoeffs[n] * power;
                power *= zMinusCenter;
            }
            return result;
        }

        /// <summary>
        /// Taylor coefficients $a_n = f^{(n)}(z_0)/n!$, $n = 0, \dots,$ <paramref name="order"/>, of a holomorphic $f = u + iv$.
        /// Because $f' = u_x + i v_x$, the $n$-th derivative is $\partial_x^n u + i\,\partial_x^n v$ (symbolic), evaluated at
        /// $z_0$ (exact where the values are rational, otherwise to the context's digits).
        /// </summary>
        /// <exception cref="ArgumentException">If $f$ does not satisfy the Cauchy–Riemann equations.</exception>
        public static ComplexOf<Rational>[] TaylorCoefficients(ComplexFunction f, ComplexOf<Rational> center, int order, VariableExpression x, VariableExpression y,
            EvaluationContext? context = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(order);
            var g = f with { X = x.Name, Y = y.Name };
            if (!g.CauchyRiemann().Holds)
            {
                throw new ArgumentException("The function is not holomorphic (Cauchy–Riemann equations fail).");
            }

            var ctx = context ?? EvaluationContext.Empty;
            var coefficients = new ComplexOf<Rational>[order + 1];
            Expression u = g.RealPart, v = g.ImaginaryPart;
            BigInteger factorial = 1;
            for (int n = 0; n <= order; n++)
            {
                if (n > 0) { u = u.Differentiate(x).Tidy(); v = v.Differentiate(x).Tidy(); factorial *= n; }
                var value = g with { RealPart = u, ImaginaryPart = v };
                coefficients[n] = value.Evaluate(center, ctx) / new ComplexOf<Rational>(new Rational(factorial));
                Steps.AddFormula($"Coefficient a_{n}", $"a_{{{n}}} = \\frac{{f^{{({n})}}(z_0)}}{{{n}!}} = {coefficients[n].ToString()}", "Taylor coefficient");
            }
            return coefficients;
        }
    }

    /// <summary>Complex line integrals along paths (numerical quadrature in rational arithmetic).</summary>
    public static class ComplexIntegration
    {
        /// <summary>
        /// $\int_C f(z)\,dz = \int_a^b f(\gamma(t))\,\gamma'(t)\,dt$ by the composite Simpson rule with
        /// <paramref name="subdivisions"/> panels, $\frac h6\bigl(g(t_i) + 4g(t_i + \tfrac h2) + g(t_{i+1})\bigr)$ on each panel
        /// (error $O(h^4)$ for a smooth integrand $g = (f\circ\gamma)\,\gamma'$; exact when $g$ is a cubic polynomial in $t$).
        /// For rational $f$ on closed circles use <see cref="ResidueCalculus.ContourIntegral"/> (exact).
        /// </summary>
        public static ComplexOf<Rational> LineIntegral(
            ComplexFunction f,
            Func<Rational, ComplexOf<Rational>> curve,
            Func<Rational, ComplexOf<Rational>> curveDerivative,
            Rational a,
            Rational b,
            int subdivisions = 1000)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(subdivisions, 1);
            var h = (b - a) / new Rational(subdivisions);
            ComplexOf<Rational> G(Rational t) => f.Evaluate(curve(t)) * curveDerivative(t);
            var ends = ComplexOf<Rational>.Zero;
            var mids = ComplexOf<Rational>.Zero;
            for (int i = 0; i <= subdivisions; i++)
            {
                var t = a + new Rational(i) * h;
                var g = G(t);
                ends += i == 0 || i == subdivisions ? g : 2 * g;
                if (i < subdivisions)
                {
                    mids += G(t + h / 2);
                }
            }
            return new ComplexOf<Rational>(h / 6) * (ends + 4 * mids);
        }

        /// <summary>
        /// $\oint_{|z - z_0| = r} f(z)\,dz$ (counter-clockwise) by the trapezoidal rule on $N$ equally spaced points,
        /// $\frac{2\pi i}{N}\sum_{j} f(z_j)(z_j - z_0)$. For an $f$ holomorphic on a neighbourhood of the circle the error
        /// decreases geometrically in $N$; $\pi$, $\cos$ and $\sin$ are computed to the context's digits. Use
        /// <see cref="ResidueCalculus.ContourIntegral"/> for an exact value when $f$ is rational.
        /// </summary>
        public static ComplexOf<Rational> CircularContourIntegral(ComplexFunction f, ComplexOf<Rational> center, Rational radius, int subdivisions = 1000,
            EvaluationContext? context = null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(subdivisions, 3);
            var ctx = context ?? EvaluationContext.Empty;
            int digits = ctx.Digits + 5;
            var pi = RationalMath.Pi(digits);
            var (s, c) = RationalMath.SinCos(2 * pi / subdivisions, digits);
            var step = new ComplexOf<Rational>(c, s);
            var root = ComplexOf<Rational>.One;
            var sum = ComplexOf<Rational>.Zero;
            for (int j = 0; j < subdivisions; j++)
            {
                var offset = new ComplexOf<Rational>(radius) * root;
                sum += f.Evaluate(center + offset, ctx) * offset;
                root = Round(root * step, digits);
                sum = Round(sum, digits);
            }
            return Round(new ComplexOf<Rational>(Rational.Zero, 2 * pi / subdivisions) * sum, ctx.Digits);
        }
    }

    /// <summary>Harmonic functions: real and imaginary parts of holomorphic functions.</summary>
    public static class HarmonicFunctions
    {
        /// <summary>True if $\Delta u = u_{xx} + u_{yy}$ vanishes identically (symbolic zero test).</summary>
        public static bool IsHarmonic(Expression u, VariableExpression x, VariableExpression y)
        {
            var laplacian = (u.Differentiate(x).Differentiate(x) + u.Differentiate(y).Differentiate(y)).Tidy();
            var (zero, _) = ComplexParts.ZeroTest(ComplexParts.Normal(laplacian));
            Steps.AddFormula("Laplacian", $"\\Delta u = {ComplexParts.Normal(laplacian).ToLatex()}", "Laplace equation");
            return zero;
        }

        /// <summary>
        /// A harmonic conjugate $v$ of a harmonic $u$ (so that $u + iv$ is holomorphic), unique up to an additive constant
        /// (chosen so that $v$ has no constant term): $v = \int u_x\,dy + \varphi(x)$ with
        /// $\varphi'(x) = -u_y - \partial_x \int u_x\,dy$ from the Cauchy–Riemann equations.
        /// </summary>
        /// <exception cref="ArgumentException">If $u$ is not harmonic.</exception>
        /// <exception cref="NotSupportedException">If an antiderivative is not found.</exception>
        public static Expression FindHarmonicConjugate(Expression u, VariableExpression x, VariableExpression y)
        {
            if (!IsHarmonic(u, x, y))
            {
                throw new ArgumentException("The function is not harmonic.");
            }

            var ux = u.Differentiate(x).Tidy();
            var uy = u.Differentiate(y).Tidy();
            var v0 = Antiderivatives.TryIntegrate(ux, y)
                ?? throw new NotSupportedException("No antiderivative of u_x with respect to y was found.");
            var phiPrime = ComplexParts.Normal(-uy - v0.Differentiate(x));
            if (phiPrime.GetVariables().Contains(y.Name))
            {
                throw new NotSupportedException("The remainder φ'(x) still depends on y; the normal form could not cancel it.");
            }

            var phi = phiPrime.IsZero ? Expression.Constant(Rational.Zero)
                : Antiderivatives.TryIntegrate(phiPrime, x) ?? throw new NotSupportedException("No antiderivative of φ'(x) was found.");
            var v = ComplexParts.Normal(v0 + phi);
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Cauchy–Riemann", "v_y = u_x, \\qquad v_x = -u_y");
                Steps.AddFormula("Integrate v_y = u_x in y", $"v = {v0.ToLatex()} + \\varphi(x)");
                Steps.AddFormula("From v_x = -u_y", $"\\varphi'(x) = {phiPrime.ToLatex()}");
                Steps.AddFormula("Harmonic conjugate", $"v = {v.ToLatex()}");
            }
            return v;
        }

        /// <summary>Not implemented in symbolic form; this overload used to return the boundary function unchanged.</summary>
        [Obsolete("Use PoissonIntegral(boundary, phi, r, theta) for values, or the disk solution of the Laplace equation for a series.")]
        public static Expression PoissonIntegral(Expression boundaryFunction, Expression r, Expression theta)
            => throw new NotSupportedException("Use PoissonIntegral(boundary, phi, r, theta) to evaluate the Poisson integral at a point.");

        /// <summary>The Poisson integral with the boundary variable as an object.</summary>
        public static Rational PoissonIntegral(Expression boundary, VariableExpression phi, Rational r, Rational theta, int points = 256,
            EvaluationContext? context = null)
            => SymbolIsolation.Run([boundary], phi, (e, name) => PoissonIntegral(e[0], name, r, theta, points, context), static (v, _, _) => v);

        /// <summary>
        /// Value of the solution of the Dirichlet problem in the unit disk at $re^{i\theta}$ ($0 \le r \lt 1$),
        /// $u(r, \theta) = \frac{1}{2\pi}\int_0^{2\pi}\frac{1 - r^2}{1 - 2r\cos(\theta - \varphi) + r^2}\,f(\varphi)\,d\varphi$,
        /// by the trapezoidal rule with $N$ points (for smooth periodic $f$ the error decreases like $r^{N}$). Approximate,
        /// computed in rational arithmetic to the context's digits.
        /// </summary>
        public static Rational PoissonIntegral(Expression boundary, string phi, Rational r, Rational theta, int points = 256,
            EvaluationContext? context = null)
        {
            if (r.IsNegative || r >= 1)
            {
                throw new ArgumentOutOfRangeException(nameof(r), "0 ≤ r < 1 is required.");
            }

            var ctx = context ?? EvaluationContext.Empty;
            int digits = ctx.Digits + 5;
            var pi = RationalMath.Pi(digits);
            var f = boundary.Compile(EvaluationContext.Empty.WithDigits(digits), phi).ToFunc1();
            var sum = Rational.Zero;
            var r2 = r * r;
            for (int j = 0; j < points; j++)
            {
                var p = 2 * pi * j / points;
                var kernel = (1 - r2) / (1 - 2 * r * RationalMath.Cos(theta - p, digits) + r2);
                sum = RationalMath.Round(sum + kernel * f(p), digits);
            }
            Steps.AddFormula("Poisson integral", "u(r,\\theta) = \\frac{1}{2\\pi}\\int_0^{2\\pi} \\frac{1 - r^2}{1 - 2r\\cos(\\theta - \\varphi) + r^2} f(\\varphi)\\,d\\varphi", "Poisson kernel");
            return RationalMath.Round(sum / points, ctx.Digits);
        }
    }

    internal static ComplexOf<Rational> Round(ComplexOf<Rational> z, int digits) => new(RationalMath.Round(z.Re, digits), RationalMath.Round(z.Im, digits));
}

/// <summary>Splitting expressions in $z$ into real and imaginary part, and zero tests.</summary>
internal static class ComplexParts
{
    private static readonly Expression Zero = Expression.Constant(Rational.Zero);
    private static readonly Expression One = Expression.Constant(Rational.One);

    public static Expression Normal(Expression e) => TrigRationalNormalizer.Normalize(e.Tidy()).Tidy();

    /// <summary>(is zero, decided rigorously).</summary>
    public static (bool IsZero, bool Exact) ZeroTest(Expression e)
    {
        if (e is ConstantExpression c)
        {
            return (c.Value.IsZero, true);
        }

        bool zero = SymbolicIdentity.IsZero(e);
        return (zero, !zero);
    }

    private static bool Free(Expression e, string z) => !e.GetVariables().Contains(z) && !e.GetVariables().Contains("i");

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>

    public static ComplexExpression Split(Expression e, VariableExpression z, Expression x, Expression y)

        => SymbolIsolation.Distinct([e, x, y], [z], static (a, v) => Split(a[0], v[0].Name, a[1], a[2]), static (r, back) => new(back(r.Real), back(r.Imaginary)));


    public static ComplexExpression Split(Expression e, string z, Expression x, Expression y)
    {
        if (Free(e, z))
        {
            return new ComplexExpression(e, Zero);
        }

        switch (e)
        {
            case VariableExpression v when v.Name == z: return new ComplexExpression(x, y);
            case VariableExpression { Name: "i" }: return new ComplexExpression(Zero, One);
            case NegateExpression n:
                {
                    var a = Split(n.Operand, z, x, y);
                    return new ComplexExpression(-a.Real, -a.Imaginary);
                }
            case AddExpression a: return Split(a.Left, z, x, y) + Split(a.Right, z, x, y);
            case SubtractExpression s: return Split(s.Left, z, x, y) - Split(s.Right, z, x, y);
            case MultiplyExpression m: return Split(m.Left, z, x, y) * Split(m.Right, z, x, y);
            case DivideExpression d: return Divide(Split(d.Left, z, x, y), Split(d.Right, z, x, y));
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.IsInteger && BigInteger.Abs(k.Numerator) <= 64:
                {
                    var b = Split(p.Base, z, x, y);
                    int n = (int)k.Numerator;
                    var result = new ComplexExpression(One, Zero);
                    var sq = b;
                    for (int m = Math.Abs(n); m > 0; m >>= 1)
                    {
                        if ((m & 1) == 1)
                        {
                            result = Tidy(result * sq);
                        }

                        if (m > 1)
                        {
                            sq = Tidy(sq * sq);
                        }
                    }
                    return n < 0 ? Divide(new ComplexExpression(One, Zero), result) : result;
                }
            case PowerExpression p:
                // w^a = exp(a Log w) on the principal branch
                return Exp(Split(p.Exponent, z, x, y) * Log(Split(p.Base, z, x, y)));
            case FunctionExpression f:
                {
                    var w = Split(f.Argument, z, x, y);
                    switch (f.FunctionName.ToLowerInvariant())
                    {
                        case "exp": return Exp(w);
                        case "sin":
                            return new ComplexExpression(Expression.Sin(w.Real) * Expression.Cosh(w.Imaginary),
                                Expression.Cos(w.Real) * Expression.Sinh(w.Imaginary));
                        case "cos":
                            return new ComplexExpression(Expression.Cos(w.Real) * Expression.Cosh(w.Imaginary),
                                -(Expression.Sin(w.Real) * Expression.Sinh(w.Imaginary)));
                        case "tan":
                            return Divide(Split(Expression.Sin(f.Argument), z, x, y), Split(Expression.Cos(f.Argument), z, x, y));
                        case "sinh":
                            return new ComplexExpression(Expression.Sinh(w.Real) * Expression.Cos(w.Imaginary),
                                Expression.Cosh(w.Real) * Expression.Sin(w.Imaginary));
                        case "cosh":
                            return new ComplexExpression(Expression.Cosh(w.Real) * Expression.Cos(w.Imaginary),
                                Expression.Sinh(w.Real) * Expression.Sin(w.Imaginary));
                        case "ln" or "log": return Log(w);
                        case "sqrt": return Exp(new ComplexExpression(Expression.Constant(new Rational(1, 2)), Zero) * Log(w));
                        case "conj": return new ComplexExpression(w.Real, -w.Imaginary);
                        case "re": return new ComplexExpression(w.Real, Zero);
                        case "im": return new ComplexExpression(w.Imaginary, Zero);
                        case "abs": return new ComplexExpression(Expression.Sqrt(w.Real * w.Real + w.Imaginary * w.Imaginary), Zero);
                    }
                    break;
                }
        }
        throw new NotSupportedException($"Cannot split {e} into real and imaginary part.");
    }

    private static ComplexExpression Tidy(ComplexExpression c) => new(c.Real.Tidy(), c.Imaginary.Tidy());

    private static ComplexExpression Divide(ComplexExpression a, ComplexExpression b)
    {
        if (b.Imaginary.Tidy().IsZero)
        {
            return new ComplexExpression(a.Real / b.Real, a.Imaginary / b.Real);
        }

        var den = b.Real * b.Real + b.Imaginary * b.Imaginary;
        return new ComplexExpression((a.Real * b.Real + a.Imaginary * b.Imaginary) / den, (a.Imaginary * b.Real - a.Real * b.Imaginary) / den);
    }

    private static ComplexExpression Exp(ComplexExpression w)
    {
        var re = w.Real.Tidy();
        var im = w.Imaginary.Tidy();
        var ea = re.IsZero ? One : Expression.Exp(re);
        if (im.IsZero)
        {
            return new ComplexExpression(ea, Zero);
        }

        return new ComplexExpression(ea * Expression.Cos(im), ea * Expression.Sin(im));
    }

    private static ComplexExpression Log(ComplexExpression w)
    {
        var re = w.Real.Tidy();
        var im = w.Imaginary.Tidy();
        if (im.IsZero)
        {
            return new ComplexExpression(Expression.Ln(re), Zero);
        }

        var half = Expression.Constant(new Rational(1, 2));
        return new ComplexExpression(half * Expression.Ln(re * re + im * im), Expression.Atan(im / re));
    }
}
