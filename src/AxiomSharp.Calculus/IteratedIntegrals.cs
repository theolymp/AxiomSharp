using System.Text;

namespace AxiomSharp.Calculus;

/// <summary>Limits of one integration in an iterated integral; the bounds may depend on the variables of the outer integrals.</summary>
/// <param name="Variable">The integration variable.</param>
/// <param name="Lower">Lower bound.</param>
/// <param name="Upper">Upper bound.</param>
public sealed record IntegrationLimits(Expression Variable, Expression Lower, Expression Upper);

/// <summary>Value of a multiple integral.</summary>
/// <param name="Exact">The exact value, or <c>null</c> if an inner antiderivative was not found.</param>
/// <param name="Value">The value (40 digits if exact, otherwise a floating-point adaptive Gauss–Kronrod approximation).</param>
/// <param name="IsExact">True if <see cref="Exact"/> is set and holds no approximate number
/// (<see cref="ConstantExpression.IsApproximate"/>). <see cref="Value"/> is a rounding of an irrational <see cref="Exact"/>.</param>
/// <param name="ErrorEstimate">For an approximate value: the estimated absolute error (sum of the local Kronrod–Gauss differences
/// $|K_{15} - G_7|$ of all subintervals, including those of the inner integrals); <c>null</c> for an exact value.</param>
public sealed record MultipleIntegralResult(Expression? Exact, Rational Value, bool IsExact, Rational? ErrorEstimate = null);

/// <summary>Mass, centre of mass and moments of inertia of a plane region or a solid.</summary>
/// <param name="Mass">$m = \iint \rho\,dA$ (the area or volume for $\rho = 1$).</param>
/// <param name="Centroid">Centre of mass $\bar x_i = \frac1m \int x_i \rho\,dV$ (in Cartesian coordinates).</param>
/// <param name="MomentsOfInertia">Moments of inertia about the coordinate axes: in the plane $I_x = \iint y^2\rho\,dA$,
/// $I_y = \iint x^2\rho\,dA$ and the polar moment $I_0 = I_x + I_y$; in space $I_x = \iiint (y^2 + z^2)\rho\,dV$, $I_y$, $I_z$.</param>
public sealed partial record MassProperties(MultipleIntegralResult Mass, IReadOnlyList<MultipleIntegralResult> Centroid, IReadOnlyList<MultipleIntegralResult> MomentsOfInertia);

/// <summary>
/// Iterated (multiple) integrals with variable bounds, computed symbolically from the inside out, change of variables with
/// the Jacobian determinant, and areas, volumes, masses, centroids and moments of inertia.
/// </summary>
/// <remarks>
/// <para>For a normal region the multiple integral is an iterated integral (Fubini):
/// $\iint_B f\,dA = \int_a^b \int_{g(x)}^{h(x)} f(x, y)\,dy\,dx$. The limits are given from the innermost integral outwards;
/// the bounds of an inner integral may depend on the variables of the outer ones. Each integration uses the antiderivative
/// engine and substitutes the bounds (fundamental theorem); if an antiderivative is not found, the remaining integral is
/// evaluated by nested adaptive Gauss–Kronrod quadrature (floating point): on every level the 15-point Kronrod rule $K_{15}$ and
/// its embedded 7-point Gauss rule $G_7$ are applied, $|K_{15} - G_7|$ estimates the local error, and the interval with the
/// largest error (including the propagated error of the inner integrals) is halved until the total estimate is below
/// $10^{-10}$ relative. Kinks and steep parts of the integrand are thereby refined locally; the estimate is reported in
/// <see cref="MultipleIntegralResult.ErrorEstimate"/>.</para>
/// <para><b>Change of variables.</b> For $\mathbf x = \mathbf x(\mathbf u)$:
/// $\int_B f\,d\mathbf x = \int_{B'} f(\mathbf x(\mathbf u))\,|\det J|\,d\mathbf u$ with the Jacobian $J = \partial\mathbf x/\partial\mathbf u$:
/// $|\det J| = r$ for polar and cylindrical, $r^2\sin\theta$ for spherical coordinates. The integrand is given in Cartesian
/// variables and rewritten, or already in the new coordinates.</para>
/// </remarks>
public static class IteratedIntegrals
{
    /// <summary>$\int\cdots\int f$ over the limits, innermost first (see <see cref="IteratedIntegrals"/>).</summary>
    public static MultipleIntegralResult Integrate(Expression f, params IntegrationLimits[] limits)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (limits.Length == 0)
        {
            throw new ArgumentException("At least one integration is required.", nameof(limits));
        }

        Steps.AddFormula("Iterated integral", Latex(f, limits));
        var current = f;
        for (int k = 0; k < limits.Length; k++)
        {
            var (v, lo, hi) = (VariableNames.Of(limits[k].Variable), limits[k].Lower, limits[k].Upper);
            var F = Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(current, v) ?? Antiderivatives.TryIntegrate(PolynomialSystems.Normal(current), v));
            if (F is null)
            {
                Steps.Add($"No antiderivative with respect to {v}: numerical quadrature of the remaining integral", current);
                var (approx, error) = Numeric(current, limits[k..]);
                return new(null, approx, false, error);
            }
            var next = PolynomialSystems.Normal(F.Substitute(v, hi) - F.Substitute(v, lo));
            Steps.AddFormula($"Integrate with respect to {v}", $"\\int_{{{lo.ToLatex()}}}^{{{hi.ToLatex()}}} {current.ToLatex()}\\,d{v} = {next.ToLatex()}", "fundamental theorem");
            current = next;
        }
        if (LimitAlgebra.Approximate(current) is not { } value)
        {
            throw new ArgumentException("The outermost bounds must be numbers.", nameof(limits));
        }

        // the normal form is an exact algorithm and drops the mark of approximate input: put it back
        if (Approximation.In(f) || limits.Any(l => Approximation.In(l.Lower) || Approximation.In(l.Upper)))
        {
            return new(Approximation.Result(current), value, false);
        }

        return new(current, current is ConstantExpression c ? c.Value : value, true);
    }

    /// <summary>
    /// $\int f\,dV$ in the coordinates of <paramref name="system"/> (polar, cylindrical, spherical, …): the limits refer to the
    /// new coordinates and the volume element $|\det J|\,du_1\cdots du_n$ is used. A Cartesian integrand (in the system's
    /// <see cref="CoordinateSystem.CartesianVariables"/>) is rewritten in the new coordinates.
    /// </summary>
    public static MultipleIntegralResult Integrate(Expression f, CoordinateSystem system, params IntegrationLimits[] limits)
    {
        ArgumentNullException.ThrowIfNull(system);
        var g = f;
        for (int i = 0; i < system.Dimension; i++)
        {
            if (g.GetVariables().Contains(system.CartesianVariables[i].Name) && !system.Coordinates.Any(c => c.Name == system.CartesianVariables[i].Name))
            {
                g = g.Substitute(system.CartesianVariables[i].Name, system.ToCartesianMap[i]);
            }
        }

        var det = system.JacobianDeterminant;
        // |det J| on the region: the sign at an interior point decides (the determinant keeps its sign on standard domains)
        if (SampleSign(det, limits) < 0)
        {
            det = -det;
        }

        var integrand = PolynomialSystems.Normal(g * det);
        Steps.AddFormula($"Change of variables to {system.Name} coordinates", $"|\\det J| = {PolynomialSystems.Normal(det).ToLatex()}", "transformation formula");
        return Integrate(integrand, limits);
    }

    private static int SampleSign(Expression e, IntegrationLimits[] limits)
    {
        var ctx = EvaluationContext.Empty.WithDigits(30);
        try
        {
            for (int k = limits.Length - 1; k >= 0; k--)
            {
                var lo = limits[k].Lower.Evaluate(ctx);
                var hi = limits[k].Upper.Evaluate(ctx);
                ctx = ctx.With(VariableNames.Of(limits[k].Variable), lo + (hi - lo) * new Rational(3, 7));
            }
            return e.Evaluate(ctx).Numerator.Sign;
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException) { return 1; }
    }

    /// <summary>
    /// Mass, centroid and moments of inertia of the region given by the limits (Cartesian variables, innermost first) with the
    /// density $\rho$ (use $1$ for area, volume and geometric centroid). The region is plane for two limits and a solid for three.
    /// </summary>
    public static MassProperties Properties(Expression density, params IntegrationLimits[] limits) => Properties(density, null, limits);

    /// <summary>Mass properties with the limits given in <paramref name="system"/> coordinates; centroid and moments refer to the
    /// Cartesian axes (the density may use either set of variables).</summary>
    public static MassProperties Properties(Expression density, CoordinateSystem? system, params IntegrationLimits[] limits)
    {
        ArgumentNullException.ThrowIfNull(density);
        int dim = limits.Length;
        if (dim is not (2 or 3))
        {
            throw new ArgumentException("Two (plane region) or three (solid) integrations are required.", nameof(limits));
        }

        Expression[] xs = system is null
            ? [.. limits.Reverse().Select(l => l.Variable)]
            : [.. system.CartesianVariables];
        // order the Cartesian coordinates x, y, z by name when the limits are Cartesian
        if (system is null)
        {
            xs = [.. xs.OrderBy(v => VariableNames.Of(v), StringComparer.Ordinal)];
        }

        MultipleIntegralResult Run(Expression g)
        {
            using (Steps.Section($"Integral of {g}"))
            {
                return system is null ? Integrate(g, limits) : Integrate(g, system, limits);
            }
        }
        var mass = Run(density);
        var centroid = xs.Select(x => Divide(Run(x * density), mass)).ToList();
        var moments = new List<MultipleIntegralResult>();
        if (dim == 2)
        {
            var ix = Run(xs[1] * xs[1] * density);
            var iy = Run(xs[0] * xs[0] * density);
            moments.Add(ix);
            moments.Add(iy);
            moments.Add(Add(ix, iy));
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                var others = Enumerable.Range(0, 3).Where(j => j != i).Select(j => xs[j] * xs[j]).Aggregate((a, b) => a + b);
                moments.Add(Run(others * density));
            }
        }
        Steps.AddFormula("Mass", $"m = {Show(mass)}", "mass");
        Steps.AddFormula("Centre of mass", $"\\left({string.Join(", ", centroid.Select(Show))}\\right)", "centre of mass");
        return new MassProperties(mass, centroid, moments);
    }

    private static string Show(MultipleIntegralResult r) => r.Exact?.ToLatex() ?? $"\\approx {r.Value.ToDouble().ToString("G12", System.Globalization.CultureInfo.InvariantCulture)}";

    private static MultipleIntegralResult Divide(MultipleIntegralResult a, MultipleIntegralResult b)
    {
        if (a.Exact is not null && b.Exact is not null)
        {
            var q = PolynomialSystems.Normal(a.Exact / b.Exact);
            return new(q, q is ConstantExpression c ? c.Value : LimitAlgebra.Approximate(q) ?? a.Value / b.Value, !Approximation.In(q));
        }
        // relative errors add for a quotient
        Rational? error = a.ErrorEstimate is null && b.ErrorEstimate is null ? null
            : (a.ErrorEstimate ?? Rational.Zero) / Rational.Abs(b.Value) + Rational.Abs(a.Value) * (b.ErrorEstimate ?? Rational.Zero) / (b.Value * b.Value);
        return new(null, a.Value / b.Value, false, error);
    }

    private static MultipleIntegralResult Add(MultipleIntegralResult a, MultipleIntegralResult b)
    {
        if (a.Exact is not null && b.Exact is not null)
        {
            var s = PolynomialSystems.Normal(a.Exact + b.Exact);
            return new(s, s is ConstantExpression c ? c.Value : a.Value + b.Value, !Approximation.In(s));
        }
        Rational? error = a.ErrorEstimate is null && b.ErrorEstimate is null ? null : (a.ErrorEstimate ?? Rational.Zero) + (b.ErrorEstimate ?? Rational.Zero);
        return new(null, a.Value + b.Value, false, error);
    }

    private static string Latex(Expression f, IntegrationLimits[] limits)
    {
        var sb = new StringBuilder();
        foreach (var l in limits.Reverse())
        {
            sb.Append($"\\int_{{{l.Lower.ToLatex()}}}^{{{l.Upper.ToLatex()}}} ");
        }

        sb.Append(f.ToLatex()).Append("\\,");
        foreach (var l in limits)
        {
            sb.Append($"d{l.Variable.ToLatex()}\\,");
        }

        return sb.ToString().TrimEnd(',').TrimEnd('\\');
    }

    // nested adaptive Gauss–Kronrod quadrature (G7/K15, floating point) with an error estimate
    private static (Rational Value, Rational Error) Numeric(Expression f, IntegrationLimits[] limits)
    {
        int n = limits.Length;
        var names = limits.Select(l => VariableNames.Of(l.Variable)).ToArray();
        var ctx = EvaluationContext.Empty.WithDigits(20);
        var integrand = f.Compile(ctx, names);
        var lower = limits.Select(l => l.Lower.Compile(ctx, names)).ToArray();
        var upper = limits.Select(l => l.Upper.Compile(ctx, names)).ToArray();
        var point = new Rational[n];
        Array.Fill(point, Rational.Zero);
        // fewer subdivisions for the inner levels of nested integrals (the cost multiplies)
        int MaxIntervals(int k) => n == 1 ? 1000 : k == n - 1 ? 200 : n == 2 ? 100 : 25;
        (double Value, double Error) Level(int k)
        {
            double a = lower[k].Invoke(point).ToDouble(), b = upper[k].Invoke(point).ToDouble();
            return AdaptiveKronrod(x =>
            {
                // relative tolerance: a node close to an end-point singularity at 0 must not be rounded onto it
                point[k] = Rational.FromDouble(x, Math.Max(Math.Abs(x) * 1e-17, 1e-300));
                return k == 0 ? (integrand.Invoke(point).ToDouble(), 0.0) : Level(k - 1);
            }, a, b, MaxIntervals(k));
        }
        var (value, error) = Level(n - 1);
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new ArithmeticException("The quadrature of the integrand did not give a finite value.");
        }

        Steps.Add($"Adaptive Gauss–Kronrod quadrature: {value:G15} (estimated error {error:G3})", null, "Gauss–Kronrod quadrature");
        return (Rational.FromDouble(value, 1e-15), Rational.FromDouble(Math.Max(error, Math.Abs(value) * 1e-15), 1e-18));
    }

    private static readonly double[] KronrodNodes =
    [
        0.991455371120812639206854697526329, 0.949107912342758524526189684047851, 0.864864423359769072789712788640926,
        0.741531185599394439863864773280788, 0.586087235467691130294144845693013, 0.405845151377397166906606412076961,
        0.207784955007898467600689403773245, 0.0,
    ];

    private static readonly double[] KronrodWeights =
    [
        0.022935322010529224963732008058970, 0.063092092629978553290700663189204, 0.104790010322250183839876322541518,
        0.140653259715525918745189590510238, 0.169004726639267902826583426598550, 0.190350578064785409913256402421014,
        0.204432940075298892414161999234649, 0.209482141084727828012999174891714,
    ];

    // weights of the embedded 7-point Gauss rule at the Kronrod nodes 1, 3, 5, 7 (index into KronrodNodes)
    private static readonly double[] GaussWeights =
    [
        0.129484966168869693270611432679082, 0.279705391489276667901467771423780, 0.381830050505118944950369775488975,
        0.417959183673469387755102040816327,
    ];

    /// <summary>
    /// Global adaptive Gauss–Kronrod quadrature: the interval with the largest error $|K_{15} - G_7|$ (plus the propagated error
    /// of an inner integral) is halved until the total error is below $10^{-10}$ relative (or $10^{-13}$ absolute) or the
    /// interval budget is spent; returns the sum of the Kronrod values and of the error estimates.
    /// </summary>
    private static (double Value, double Error) AdaptiveKronrod(Func<double, (double Value, double Error)> g, double a, double b, int maxIntervals)
    {
        if (a == b)
        {
            return (0, 0);
        }

        (double K, double E) Rule(double lo, double hi)
        {
            double half = (hi - lo) / 2, mid = (hi + lo) / 2, k = 0, gauss = 0, inner = 0;
            for (int i = 0; i < KronrodNodes.Length; i++)
            {
                double[] nodes = i == KronrodNodes.Length - 1 ? [mid] : new[] { mid - half * KronrodNodes[i], mid + half * KronrodNodes[i] };
                foreach (var x in nodes)
                {
                    var (v, e) = g(x);
                    k += KronrodWeights[i] * v;
                    inner += KronrodWeights[i] * e;
                    if (i % 2 == 1)
                    {
                        gauss += GaussWeights[i / 2] * v;
                    }
                }
            }
            return (k * half, Math.Abs((k - gauss) * half) + Math.Abs(inner * half));
        }
        var intervals = new List<(double Lo, double Hi, double K, double E)>();
        var (k0, e0) = Rule(a, b);
        intervals.Add((a, b, k0, e0));
        double total = k0, error = e0;
        while (error > Math.Max(1e-13, 1e-10 * Math.Abs(total)) && intervals.Count < maxIntervals)
        {
            int worst = 0;
            for (int i = 1; i < intervals.Count; i++)
            {
                if (intervals[i].E > intervals[worst].E)
                {
                    worst = i;
                }
            }

            var (lo, hi, k, e) = intervals[worst];
            var mid = (lo + hi) / 2;
            var left = Rule(lo, mid);
            var right = Rule(mid, hi);
            intervals[worst] = (lo, mid, left.K, left.E);
            intervals.Add((mid, hi, right.K, right.E));
            total += left.K + right.K - k;
            error += left.E + right.E - e;
        }
        // recompute the sums (no accumulated cancellation)
        total = intervals.Sum(i => i.K);
        error = intervals.Sum(i => i.E);
        return (total, error);
    }
}
