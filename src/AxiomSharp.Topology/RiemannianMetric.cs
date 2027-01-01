using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;
using AxiomSharp.LinearAlgebra;

using System.Collections;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Topology;

/// <summary>
/// A Riemannian metric $g_{ij}(x)$ in one coordinate chart with symbolic components, and the curvature quantities derived from it
/// (all as <see cref="Expression"/>s in the coordinates).
/// </summary>
/// <remarks>
/// With $g^{ij}$ the inverse metric the Levi-Civita connection is
/// $\Gamma^k_{ij} = \tfrac12 g^{kl}(\partial_i g_{jl} + \partial_j g_{il} - \partial_l g_{ij})$, the curvature tensor
/// $R^\rho{}_{\sigma\mu\nu} = \partial_\mu\Gamma^\rho_{\nu\sigma} - \partial_\nu\Gamma^\rho_{\mu\sigma} + \Gamma^\rho_{\mu\lambda}\Gamma^\lambda_{\nu\sigma} - \Gamma^\rho_{\nu\lambda}\Gamma^\lambda_{\mu\sigma}$,
/// the Ricci tensor $R_{\sigma\nu} = R^\rho{}_{\sigma\rho\nu}$ and the scalar curvature $R = g^{\sigma\nu}R_{\sigma\nu}$.
/// </remarks>
public sealed class RiemannianMetric
{
    private readonly Expression[,] _g;
    private Expression[,]? _inverse;
    private Expression[,,]? _gamma;

    private readonly VariableList _slots;
    private readonly Dictionary<Symbol, Expression> _toSlots = [];

    /// <summary>
    /// Creates the metric from the coordinate variables and the symmetric component matrix:
    /// <c>var (r, theta) = (Var.New(), Var.New()); new RiemannianMetric([r, theta], g)</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The matrix is not $n \times n$ or not symmetric.</exception>
    public RiemannianMetric(VariableList coordinates, Expression[,] components)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        ArgumentNullException.ThrowIfNull(components);
        var n = coordinates.Count;
        if (components.GetLength(0) != n || components.GetLength(1) != n)
        {
            throw new ArgumentException("The metric must be an n x n matrix for n coordinates.");
        }

        Variables = coordinates;
        Coordinates = coordinates.Names;
        // compiled code binds its parameters by name, so it gets one name per coordinate even if two of them are called alike
        _slots = VariableList.FromNames(Enumerable.Range(0, n).Select(i => $"__q{i}"));
        for (var i = 0; i < n; i++)
        {
            _toSlots[coordinates[i].Symbol] = _slots[i];
        }

        _g = (Expression[,])components.Clone();
        for (var i = 0; i < n; i++)
        {
            for (var j = i + 1; j < n; j++)
            {
                if (!IsZero(_g[i, j] - _g[j, i]))
                {
                    throw new ArgumentException("The metric must be symmetric.");
                }
            }
        }
    }

    /// <summary>Creates the metric from coordinate names (for names read from input) and the symmetric component matrix.</summary>
    [OverloadResolutionPriority(1)]
    public RiemannianMetric(IReadOnlyList<string> coordinates, Expression[,] components)
        : this(Named(coordinates, components), components)
    {
    }

    // a name means the variable of that name in the expressions, so that results keep it
    private static VariableList Named(IReadOnlyList<string> names, IEnumerable expressions)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(expressions);
        Symbol[] symbols = [.. expressions.Cast<Expression>().SelectMany(e => e.GetSymbols()).Distinct()];
        return VariableList.Create([.. names.Select(n => SymbolIsolation.Meant(symbols, n))]);
    }

    /// <summary>The coordinate variables.</summary>
    public VariableList Variables { get; }

    /// <summary>Coordinate names.</summary>
    public IReadOnlyList<string> Coordinates { get; }

    /// <summary>Dimension $n$.</summary>
    public int Dimension => Coordinates.Count;

    private Expression Slot(Expression e) => e.ReplaceSymbols(_toSlots);

    /// <summary>Component $g_{ij}$.</summary>
    public Expression this[int i, int j] => _g[i, j];

    // Tidy form: the simplifier alone keeps terms such as (-0)/(r r), so the exact rational normal form with
    // sin^2 + cos^2 = 1 follows. It returns 0 only where the numerator cancels as a polynomial.
    private static Expression Simp(Expression e)
    {
        var s = e.SimplifyFully();
        return s is ConstantExpression or VariableExpression ? s : s.TrigSimplify();
    }

    private static bool IsZero(Expression e) => Simp(e) is ConstantExpression c && c.Value.IsZero;

    private static Expression C(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    /// <summary>Inverse metric $g^{ij}$.</summary>
    public Expression[,] Inverse()
    {
        if (_inverse is not null)
        {
            return _inverse;
        }

        var inv = new Matrix(_g).Inverse;
        var n = Dimension;
        var r = new Expression[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                r[i, j] = Simp(inv[i, j]);
            }
        }

        return _inverse = r;
    }

    private Expression D(Expression e, int coordinate) => Simp(e.Differentiate(Variables[coordinate]));

    /// <summary>Christoffel symbols of the second kind $\Gamma^k_{ij}$, indexed <c>[k, i, j]</c> (symmetric in $i, j$).</summary>
    public Expression[,,] Christoffel()
    {
        if (_gamma is not null)
        {
            return _gamma;
        }

        var n = Dimension;
        var inv = Inverse();
        var dg = new Expression[n, n, n]; // dg[l, i, j] = d_l g_ij
        for (var l = 0; l < n; l++)
        {
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    dg[l, i, j] = D(_g[i, j], l);
                }
            }
        }

        var gamma = new Expression[n, n, n];
        for (var k = 0; k < n; k++)
        {
            for (var i = 0; i < n; i++)
            {
                for (var j = i; j < n; j++)
                {
                    Expression sum = C(0);
                    for (var l = 0; l < n; l++)
                    {
                        sum += inv[k, l] * (dg[i, j, l] + dg[j, i, l] - dg[l, i, j]) / C(2);
                    }

                    gamma[k, i, j] = gamma[k, j, i] = Simp(sum);
                    Steps.Add($"Gamma^{Coordinates[k]}_{{{Coordinates[i]}{Coordinates[j]}}} = {gamma[k, i, j]}");
                }
            }
        }

        return _gamma = gamma;
    }

    /// <summary>Riemann curvature tensor $R^\rho{}_{\sigma\mu\nu}$, indexed <c>[rho, sigma, mu, nu]</c>.</summary>
    public Expression[,,,] Riemann()
    {
        var n = Dimension;
        var g = Christoffel();
        var r = new Expression[n, n, n, n];
        for (var rho = 0; rho < n; rho++)
        {
            for (var sigma = 0; sigma < n; sigma++)
            {
                for (var mu = 0; mu < n; mu++)
                {
                    // antisymmetric in the last two indices: compute nu > mu and negate
                    r[rho, sigma, mu, mu] = C(0);
                    for (var nu = mu + 1; nu < n; nu++)
                    {
                        var e = D(g[rho, nu, sigma], mu) - D(g[rho, mu, sigma], nu);
                        for (var lam = 0; lam < n; lam++)
                        {
                            e += g[rho, mu, lam] * g[lam, nu, sigma] - g[rho, nu, lam] * g[lam, mu, sigma];
                        }

                        r[rho, sigma, mu, nu] = Simp(e);
                        r[rho, sigma, nu, mu] = Simp(-r[rho, sigma, mu, nu]);
                    }
                }
            }
        }

        return r;
    }

    /// <summary>Ricci tensor $R_{\sigma\nu} = R^\rho{}_{\sigma\rho\nu}$.</summary>
    public Expression[,] Ricci()
    {
        var n = Dimension;
        var riem = Riemann();
        var ric = new Expression[n, n];
        for (var s = 0; s < n; s++)
        {
            for (var v = 0; v < n; v++)
            {
                Expression e = C(0);
                for (var rho = 0; rho < n; rho++)
                {
                    e += riem[rho, s, rho, v];
                }

                ric[s, v] = Simp(e);
            }
        }

        return ric;
    }

    /// <summary>Scalar curvature $R = g^{ij}R_{ij}$.</summary>
    public Expression ScalarCurvature()
    {
        var n = Dimension;
        var inv = Inverse();
        var ric = Ricci();
        Expression e = C(0);
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                e += inv[i, j] * ric[i, j];
            }
        }

        return Simp(e);
    }

    /// <summary>
    /// The same metric in new coordinates $y$ (a chart transition $x = \varphi(y)$): the pull-back
    /// $\tilde g_{ab}(y) = \sum_{i,j} \frac{\partial\varphi^i}{\partial y^a}\frac{\partial\varphi^j}{\partial y^b}\, g_{ij}(\varphi(y))$.
    /// Curvature scalars are invariant: $\tilde R(y) = R(\varphi(y))$.
    /// </summary>
    /// <param name="newCoordinates">Names of the new coordinates $y^a$.</param>
    /// <param name="oldInTermsOfNew">The old coordinates $x^i = \varphi^i(y)$, one expression per old coordinate.</param>
    [OverloadResolutionPriority(1)]
    public RiemannianMetric ChangeCoordinates(IReadOnlyList<string> newCoordinates, IReadOnlyList<Expression> oldInTermsOfNew)
        => ChangeCoordinates(Named(newCoordinates, oldInTermsOfNew.ToArray()), oldInTermsOfNew);

    /// <summary>The same with the new coordinates as variables: <c>metric.ChangeCoordinates([u, v], [u + v, u - v])</c>.</summary>
    /// <param name="newCoordinates">The new coordinates $y^a$.</param>
    /// <param name="oldInTermsOfNew">The old coordinates $x^i = \varphi^i(y)$, one expression per old coordinate.</param>
    public RiemannianMetric ChangeCoordinates(VariableList newCoordinates, IReadOnlyList<Expression> oldInTermsOfNew)
    {
        ArgumentNullException.ThrowIfNull(newCoordinates);
        ArgumentNullException.ThrowIfNull(oldInTermsOfNew);
        var n = Dimension;
        if (oldInTermsOfNew.Count != n || newCoordinates.Count != n)
        {
            throw new ArgumentException("A chart transition needs one expression per old coordinate and as many new coordinates.");
        }
        // one simultaneous substitution: old and new coordinates may overlap
        var chart = new Dictionary<Symbol, Expression>();
        for (var i = 0; i < n; i++)
        {
            chart[Variables[i].Symbol] = oldInTermsOfNew[i];
        }

        Expression Pull(Expression e) => e.ReplaceSymbols(chart);
        var jac = new Expression[n, n]; // jac[i, a] = d phi^i / d y^a
        for (var i = 0; i < n; i++)
        {
            for (var a = 0; a < n; a++)
            {
                jac[i, a] = Simp(oldInTermsOfNew[i].Differentiate(newCoordinates[a]));
            }
        }

        var pulled = new Expression[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                pulled[i, j] = Pull(_g[i, j]);
            }
        }

        var g = new Expression[n, n];
        for (var a = 0; a < n; a++)
        {
            for (var b = a; b < n; b++)
            {
                Expression sum = C(0);
                for (var i = 0; i < n; i++)
                {
                    for (var j = 0; j < n; j++)
                    {
                        sum += jac[i, a] * jac[j, b] * pulled[i, j];
                    }
                }

                g[a, b] = g[b, a] = Simp(sum);
                Steps.Add($"g~_{{{newCoordinates[a]}{newCoordinates[b]}}} = {g[a, b]}", rule: "pull-back under the chart transition");
            }
        }

        return new RiemannianMetric(newCoordinates, g);
    }

    /// <summary>
    /// The right-hand sides of the geodesic equations $\ddot x^k = -\Gamma^k_{ij}\,\dot x^i \dot x^j$, with the velocity components
    /// as variables named <paramref name="velocities"/>.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public Expression[] GeodesicAcceleration(IReadOnlyList<string> velocities)
    {
        ArgumentNullException.ThrowIfNull(velocities);
        Expression[] components = [.. _g.Cast<Expression>()];
        var symbols = components.SelectMany(e => e.GetSymbols()).Distinct().ToArray();
        return Acceleration([.. velocities.Select(v => SymbolIsolation.Meant(symbols, v))]);
    }

    /// <summary>The same with the velocity components as variables: <c>metric.GeodesicAcceleration([dr, dtheta])</c>.</summary>
    public Expression[] GeodesicAcceleration(VariableList velocities)
    {
        ArgumentNullException.ThrowIfNull(velocities);
        return Acceleration([.. velocities]);
    }

    private Expression[] Acceleration(VariableExpression[] velocities)
    {
        var n = Dimension;
        if (velocities.Length != n)
        {
            throw new ArgumentException("One velocity name per coordinate is needed.");
        }

        var gamma = Christoffel();
        var acc = new Expression[n];
        for (var k = 0; k < n; k++)
        {
            Expression sum = C(0);
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    if (!(gamma[k, i, j] is ConstantExpression c && c.Value.IsZero))
                    {
                        sum -= gamma[k, i, j] * velocities[i] * velocities[j];
                    }
                }
            }

            acc[k] = Simp(sum);
        }
        return acc;
    }

    /// <summary>
    /// Integrates the geodesic through $x(0) = x_0$ with $\dot x(0) = v_0$ up to $t_\text{end}$ by the classical Runge-Kutta method of
    /// order 4 on the first-order system $(\dot x, \dot v) = (v, -\Gamma(x)[v, v])$ with <paramref name="steps"/> equal steps
    /// (global error $O(h^4)$). The arithmetic is rational; every stage is rounded to <c>context.Digits</c> digits. Along a geodesic
    /// the speed $g(\dot x, \dot x)$ is constant, which <see cref="GeodesicPath.Speeds"/> lets you check.
    /// </summary>
    public GeodesicPath IntegrateGeodesic(IReadOnlyList<Rational> x0, IReadOnlyList<Rational> v0, Rational tEnd, int steps = 100,
        EvaluationContext? context = null)
    {
        var n = Dimension;
        if (x0.Count != n || v0.Count != n)
        {
            throw new ArgumentException("Start point and velocity need one component per coordinate.");
        }

        if (steps < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(steps));
        }

        var ctx = context ?? EvaluationContext.Empty;
        var digits = ctx.Digits;
        var velocityNames = Enumerable.Range(0, n).Select(i => $"__v{i}").ToArray();
        var parameters = _slots.Names.Concat(velocityNames).ToArray();
        var acc = GeodesicAcceleration(velocityNames).Select(e => Slot(e).Compile(ctx, parameters)).ToArray();
        var metric = new CompiledExpression[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                metric[i, j] = Slot(_g[i, j]).Compile(ctx, _slots);
            }
        }

        Rational[] F(Rational[] y)
        {
            var d = new Rational[2 * n];
            for (var i = 0; i < n; i++)
            {
                d[i] = y[n + i];
            }

            for (var k = 0; k < n; k++)
            {
                d[n + k] = RationalMath.Round(acc[k].Invoke(y), digits);
            }

            return d;
        }
        Rational[] Axpy(Rational[] y, Rational h, Rational[] k) =>
            y.Select((v, i) => RationalMath.Round(v + h * k[i], digits)).ToArray();
        var h = tEnd / steps;
        var state = x0.Concat(v0).ToArray();
        var times = new List<Rational> { Rational.Zero };
        var points = new List<Rational[]> { state[..n] };
        var velocities = new List<Rational[]> { state[n..] };
        for (var s = 0; s < steps; s++)
        {
            var k1 = F(state);
            var k2 = F(Axpy(state, h / 2, k1));
            var k3 = F(Axpy(state, h / 2, k2));
            var k4 = F(Axpy(state, h, k3));
            state = state.Select((v, i) => RationalMath.Round(v + h / 6 * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]), digits)).ToArray();
            times.Add(h * (s + 1));
            points.Add(state[..n]);
            velocities.Add(state[n..]);
        }
        var speeds = points.Select((p, idx) =>
        {
            var sum = Rational.Zero;
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    sum += metric[i, j].Invoke(p) * velocities[idx][i] * velocities[idx][j];
                }
            }

            return RationalMath.Round(sum, digits);
        }).ToList();
        Steps.Add($"Runge-Kutta 4 with {steps} steps of h = {h}: x({tEnd}) = ({string.Join(", ", points[^1].Select(v => v.ToDouble().ToString("G10")))})",
            rule: "geodesic equation");
        return new GeodesicPath(times, points, velocities, speeds);
    }

    /// <summary>
    /// Length $L = \int_a^b \sqrt{g_{ij}(x(t))\,\dot x^i \dot x^j}\,dt$ of the curve $x(t)$ given by one expression per coordinate in the
    /// parameter, by the composite Simpson rule with <paramref name="intervals"/> (even) subintervals (error $O(h^4)$; exact for a
    /// constant speed). The derivatives $\dot x^i$ are symbolic.
    /// </summary>
    public Rational CurveLength(IReadOnlyList<Expression> curve, Expression parameter, Rational a, Rational b, int intervals = 64,
        EvaluationContext? context = null)
    {
        var n = Dimension;
        if (curve.Count != n)
        {
            throw new ArgumentException("The curve needs one expression per coordinate.");
        }

        if (intervals < 2 || intervals % 2 != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(intervals), "Simpson's rule needs an even number of intervals.");
        }

        var ctx = context ?? EvaluationContext.Empty;
        var t = parameter is VariableExpression pv ? pv.Name : throw new ArgumentException("The parameter must be a variable.", nameof(parameter));
        var x = curve.Select(c => c.Compile(ctx, t)).ToArray();
        var dx = curve.Select(c => Simp(c.Differentiate(t)).Compile(ctx, t)).ToArray();
        var metric = new CompiledExpression[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                metric[i, j] = Slot(_g[i, j]).Compile(ctx, _slots);
            }
        }

        Rational Speed(Rational s)
        {
            var p = x.Select(f => f.Invoke(s)).ToArray();
            var v = dx.Select(f => f.Invoke(s)).ToArray();
            var q = Rational.Zero;
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    q += metric[i, j].Invoke(p) * v[i] * v[j];
                }
            }

            return RationalMath.Sqrt(q, ctx.Digits + 5);
        }
        var h = (b - a) / intervals;
        var sum = Speed(a) + Speed(b);
        for (var k = 1; k < intervals; k++)
        {
            sum += (k % 2 == 1 ? 4 : 2) * Speed(a + k * h);
        }

        // a tiny length keeps ctx.Digits digits relative to its size instead of being rounded to 0
        var length = sum * h / 3;
        var zeros = (int)(Math.Max(0L, length.Denominator.GetBitLength() - length.Numerator.GetBitLength()) * 0.30103);
        length = RationalMath.Round(length, ctx.Digits + zeros);
        Steps.Add($"Simpson's rule with {intervals} intervals: L = {length.ToDouble():G12}", rule: "arc length");
        return length;
    }

    /// <summary>
    /// The geodesic distance between <paramref name="p"/> and <paramref name="q"/> in this chart, by shooting: the initial velocity
    /// $v$ of the geodesic $x(t)$ with $x(0) = p$ is chosen such that $x(1) = q$ (Newton's method on the shooting map
    /// $S(v) = x(1; p, v) - q$, its Jacobian by central differences, the geodesic integrated by Runge–Kutta 4 with
    /// <paramref name="steps"/> steps). Since the speed is constant along a geodesic, the length is $L = \sqrt{g_{ij}(p)\,v^i v^j}$.
    /// </summary>
    /// <remarks>
    /// <para>Start values: the straight coordinate line ($v = q - p$) and every vector of <paramref name="initialVelocities"/>. When
    /// Newton's method does not converge from a start value, the end point is approached by continuation
    /// $q_s = p + s\,(q - p)$, $s = \tfrac1m, \tfrac2m, \dots, 1$, each stage started from the previous solution, so the geodesic
    /// is followed continuously from $p$. Of all converged geodesics the shortest is returned.</para>
    /// <para>Error: the problem is solved with $N$ and $2N$ steps; since RK4 has global error $O(h^4)$, the error of the
    /// $2N$-step length is estimated by Richardson's rule $\lvert L_{2N} - L_N\rvert / 15$ (plus the Newton tolerance), reported
    /// as <see cref="GeodesicDistanceResult.ErrorEstimate"/>. This is an asymptotic estimate, not a rigorous bound.</para>
    /// <para>Global minimality: the returned length is the minimum over the geodesics found. It is the distance when that geodesic
    /// is minimising, which holds before its first conjugate point on a simply connected chart of non-positive curvature
    /// (Cartan–Hadamard: geodesics are unique there), and on the sphere for points that are not antipodal when started from the
    /// straight line. Past the cut locus several geodesics join $p$ and $q$; supply start velocities for each candidate in
    /// <paramref name="initialVelocities"/> to compare them. At a conjugate point (antipodal points of the sphere) the Jacobian
    /// is singular and the method fails with <see cref="ArithmeticException"/>.</para>
    /// </remarks>
    /// <param name="p">Start point (one component per coordinate).</param>
    /// <param name="q">End point.</param>
    /// <param name="steps">Runge–Kutta steps $N$ on $[0, 1]$ (the refinement uses $2N$).</param>
    /// <param name="context">Accuracy of the rational arithmetic (<c>Digits</c>).</param>
    /// <param name="initialVelocities">Further start velocities for the shooting (other geodesics past the cut locus).</param>
    public GeodesicDistanceResult GeodesicDistance(IReadOnlyList<Rational> p, IReadOnlyList<Rational> q, int steps = 32,
        EvaluationContext? context = null, IEnumerable<IReadOnlyList<Rational>>? initialVelocities = null)
    {
        var n = Dimension;
        if (p.Count != n || q.Count != n)
        {
            throw new ArgumentException("Both points need one component per coordinate.");
        }

        if (steps < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(steps));
        }

        var ctx = context ?? EvaluationContext.Empty;
        var digits = Math.Max(ctx.Digits, 20);
        var shooter = new Shooter(this, ctx, digits);
        var x0 = p.ToArray();
        var target = q.ToArray();
        var starts = new List<Rational[]>();
        if (shooter.Relax(x0, target) is { } relaxed)
        {
            starts.Add(relaxed);
        }

        starts.Add(Enumerable.Range(0, n).Select(i => target[i] - x0[i]).ToArray());
        if (initialVelocities is not null)
        {
            foreach (var v in initialVelocities)
            {
                starts.Add(v.Count == n ? v.ToArray() : throw new ArgumentException("A start velocity needs one component per coordinate."));
            }
        }

        var tolerance = new Rational(1, System.Numerics.BigInteger.Pow(10, digits / 2 + 2));

        GeodesicDistanceResult? best = null;
        foreach (var start in starts)
        {
            var coarse = shooter.Solve(x0, target, start, steps, tolerance);
            if (coarse is null)
            {
                continue;
            }

            var fine = shooter.Solve(x0, target, coarse, 2 * steps, tolerance);
            if (fine is null)
            {
                continue;
            }

            var lCoarse = shooter.Speed(x0, coarse);
            var lFine = shooter.Speed(x0, fine);
            var error = RationalMath.Round(Rational.Abs(lFine - lCoarse) / 15 + tolerance, digits);
            if (best is null || lFine < best.Length)
            {
                best = new GeodesicDistanceResult(lFine, error, fine, IntegrateGeodesicCore(shooter, x0, fine, 2 * steps));
            }
        }
        if (best is null)
        {
            throw new ArithmeticException("No geodesic from p to q was found (conjugate point or a chart boundary in between).");
        }

        Steps.Add($"shooting with RK4 ({steps} and {2 * steps} steps): v = ({string.Join(", ", best.InitialVelocity.Select(v => v.ToDouble().ToString("G10")))}), " +
                  $"L = sqrt(g(p)(v, v)) = {best.Length.ToDouble():G12} ± {best.ErrorEstimate.ToDouble():G3}", rule: "geodesic distance");
        return best;
    }

    private GeodesicPath IntegrateGeodesicCore(Shooter shooter, Rational[] x0, Rational[] v0, int steps)
    {
        var (points, velocities) = shooter.Integrate(x0, v0, steps, record: true);
        var times = Enumerable.Range(0, steps + 1).Select(s => new Rational(s, steps)).ToList();
        var speeds = points.Select((pt, i) => shooter.SquaredSpeed(pt, velocities[i])).ToList();
        return new GeodesicPath(times, points, velocities, speeds);
    }

    /// <summary>RK4 integration of the geodesic equation and Newton's method on the shooting map.</summary>
    private sealed class Shooter
    {
        private readonly int _n;
        private readonly int _digits;
        private readonly CompiledExpression[] _acc;
        private readonly CompiledExpression[,] _metric;
        private readonly RiemannianMetric _g;
        private readonly EvaluationContext _ctx;
        private CompiledExpression[]? _relax;

        public Shooter(RiemannianMetric g, EvaluationContext ctx, int digits)
        {
            _n = g.Dimension;
            _digits = digits;
            var velocityNames = Enumerable.Range(0, _n).Select(i => $"__v{i}").ToArray();
            var parameters = g._slots.Names.Concat(velocityNames).ToArray();
            var c = ctx.WithDigits(digits);
            _acc = CompiledExpression.CompileGroup([.. g.GeodesicAcceleration(velocityNames).Select(g.Slot)], c, parameters);
            _metric = new CompiledExpression[_n, _n];
            for (var i = 0; i < _n; i++)
            {
                for (var j = 0; j < _n; j++)
                {
                    _metric[i, j] = g.Slot(g._g[i, j]).Compile(c, g._slots);
                }
            }

            _g = g;
            _ctx = c;
        }

        /// <summary>$g_{ij}(x)\,v^i v^j$.</summary>
        public Rational SquaredSpeed(Rational[] x, Rational[] v)
        {
            var q = Rational.Zero;
            for (var i = 0; i < _n; i++)
            {
                for (var j = 0; j < _n; j++)
                {
                    q += _metric[i, j].Invoke(x) * v[i] * v[j];
                }
            }

            return RationalMath.Round(q, _digits);
        }

        /// <summary>$\sqrt{g_{ij}(x)\,v^i v^j}$.</summary>
        public Rational Speed(Rational[] x, Rational[] v)
        {
            var q = SquaredSpeed(x, v);
            if (q.IsNegative)
            {
                throw new ArithmeticException("The metric is not positive definite along the geodesic.");
            }

            return RationalMath.Sqrt(q, _digits);
        }

        public (List<Rational[]> Points, List<Rational[]> Velocities) Integrate(Rational[] x0, Rational[] v0, int steps, bool record)
        {
            var n = _n;
            Rational[] F(Rational[] y)
            {
                var d = new Rational[2 * n];
                for (var i = 0; i < n; i++)
                {
                    d[i] = y[n + i];
                }

                for (var k = 0; k < n; k++)
                {
                    d[n + k] = RationalMath.Round(_acc[k].InvokeShared(y), _digits);
                }

                return d;
            }
            Rational[] Axpy(Rational[] y, Rational h, Rational[] k)
            {
                var r = new Rational[y.Length];
                for (var i = 0; i < y.Length; i++)
                {
                    r[i] = RationalMath.Round(y[i] + h * k[i], _digits);
                }

                return r;
            }
            var h = new Rational(1, steps);
            var state = x0.Concat(v0).ToArray();
            var points = new List<Rational[]> { state[..n] };
            var velocities = new List<Rational[]> { state[n..] };
            for (var s = 0; s < steps; s++)
            {
                var k1 = F(state);
                var k2 = F(Axpy(state, h / 2, k1));
                var k3 = F(Axpy(state, h / 2, k2));
                var k4 = F(Axpy(state, h, k3));
                var next = new Rational[2 * n];
                for (var i = 0; i < 2 * n; i++)
                {
                    next[i] = RationalMath.Round(state[i] + h / 6 * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]), _digits);
                }

                state = next;
                if (record || s == steps - 1)
                {
                    points.Add(state[..n]);
                    velocities.Add(state[n..]);
                }
            }
            return (points, velocities);
        }

        private Rational[]? Residual(Rational[] x0, Rational[] target, Rational[] v, int steps)
        {
            try
            {
                var end = Integrate(x0, v, steps, record: false).Points[^1];
                return end.Select((e, i) => e - target[i]).ToArray();
            }
            catch (Exception e) when (e is ArithmeticException or DivideByZeroException or ArgumentException)
            {
                return null;   // the integration left the chart (pole of a Christoffel symbol, domain error)
            }
        }

        private static Rational Norm(Rational[] r) => r.Aggregate(Rational.Zero, (s, x) => Rational.Max(s, Rational.Abs(x)));

        /// <summary>Damped Newton from <paramref name="start"/>; on failure continuation in the end point.</summary>
        /// <summary>
        /// Relaxation: minimises the discrete energy $E = M\sum_k g(m_k)(\Delta_k, \Delta_k)$ of a polygon $x_0 = p, x_1, \dots,
        /// x_M = q$ ($\Delta_k = x_{k+1} - x_k$, $m_k$ the midpoints) by Gauss–Seidel Newton sweeps, starting from the coordinate line,
        /// and returns the start velocity $M(x_1 - x_0)$ of the relaxed polygon (or <c>null</c> if it does not settle).
        /// </summary>
        public Rational[]? Relax(Rational[] x0, Rational[] target, int segments = 16, int sweeps = 400)
        {
            var n = _n;
            const int digits = 16;
            if (_relax is null)
            {
                // the derivatives and the metric components in one group: they share exponentials, roots and the like
                var parts = new List<Expression>();
                for (var l = 0; l < n; l++)
                {
                    for (var i = 0; i < n; i++)
                    {
                        for (var j = 0; j < n; j++)
                        {
                            parts.Add(_g.D(_g._g[i, j], l));
                        }
                    }
                }

                for (var i = 0; i < n; i++)
                {
                    for (var j = 0; j < n; j++)
                    {
                        parts.Add(_g._g[i, j]);
                    }
                }

                _relax = CompiledExpression.CompileGroup([.. parts.Select(_g.Slot)], _ctx, [.. _g._slots.Names]);
            }
            var m = segments;
            var x = new Rational[m + 1][];
            for (var k = 0; k <= m; k++)
            {
                x[k] = Enumerable.Range(0, n).Select(i => RationalMath.Round(x0[i] + new Rational(k, m) * (target[i] - x0[i]), digits)).ToArray();
            }

            var tol = new Rational(1, 100_000_000);
            try
            {
                for (var sweep = 0; sweep < sweeps; sweep++)
                {
                    var change = Rational.Zero;
                    for (var k = 1; k < m; k++)
                    {
                        // gradient of the two segment terms that contain x_k, and the Gauss-Newton matrix 2M(g(m_{k-1}) + g(m_k))
                        var grad = new Rational[n];
                        var h = new Rational[n, n];
                        for (var side = 0; side < 2; side++)
                        {
                            var a = side == 0 ? x[k - 1] : x[k];
                            var b = side == 0 ? x[k] : x[k + 1];
                            var mid = a.Select((v, i) => (v + b[i]) / 2).ToArray();
                            var delta = b.Select((v, i) => v - a[i]).ToArray();
                            var sign = side == 0 ? 1 : -1;
                            for (var l = 0; l < n; l++)
                            {
                                var dq = Rational.Zero;
                                for (var i = 0; i < n; i++)
                                {
                                    for (var j = 0; j < n; j++)
                                    {
                                        dq += _relax[(l * n + i) * n + j].InvokeShared(mid) * delta[i] * delta[j];
                                    }
                                }

                                var gd = Rational.Zero;
                                for (var j = 0; j < n; j++)
                                {
                                    var gij = _relax[(n * n * n) + (l * n) + j].InvokeShared(mid);
                                    gd += gij * delta[j];
                                    h[l, j] += 2 * m * gij;
                                }
                                grad[l] += m * (dq / 2 + 2 * sign * gd);
                            }
                        }
                        for (var i = 0; i < n; i++)
                        {
                            grad[i] = RationalMath.Round(-grad[i], digits);
                            for (var j = 0; j < n; j++)
                            {
                                h[i, j] = RationalMath.Round(h[i, j], digits);
                            }
                        }
                        var step = SolveLinear(h, grad);
                        if (step is null)
                        {
                            return null;
                        }

                        for (var i = 0; i < n; i++)
                        {
                            x[k][i] = RationalMath.Round(x[k][i] + step[i], digits);
                            change = Rational.Max(change, Rational.Abs(step[i]));
                        }
                    }
                    if (change < tol)
                    {
                        break;
                    }
                }
            }
            catch (Exception e) when (e is ArithmeticException or DivideByZeroException or ArgumentException)
            {
                return null;
            }
            return Enumerable.Range(0, n).Select(i => RationalMath.Round(m * (x[1][i] - x[0][i]), digits)).ToArray();
        }

        public Rational[]? Solve(Rational[] x0, Rational[] target, Rational[] start, int steps, Rational tolerance)
        {
            var v = Newton(x0, target, start, steps, tolerance);
            if (v is not null)
            {
                return v;
            }

            foreach (var m in new[] { 8 })
            {
                var current = start.Select(c => c / m).ToArray();
                var ok = true;
                for (var s = 1; s <= m && ok; s++)
                {
                    var qs = x0.Select((a, i) => a + new Rational(s, m) * (target[i] - a)).ToArray();
                    var next = Newton(x0, qs, current, steps, tolerance);
                    if (next is null)
                    {
                        ok = false;
                    }
                    else
                    {
                        current = s < m ? next.Select(c => c * (s + 1) / s).ToArray() : next;
                    }
                }
                if (ok)
                {
                    return current;
                }
            }
            return null;
        }

        private Rational[]? Newton(Rational[] x0, Rational[] target, Rational[] start, int steps, Rational tolerance)
        {
            var n = _n;
            var v = start.ToArray();
            var r = Residual(x0, target, v, steps);
            if (r is null)
            {
                return null;
            }

            var delta = new Rational(1, System.Numerics.BigInteger.Pow(10, _digits / 3));
            for (var iteration = 0; iteration < 20; iteration++)
            {
                var norm = Norm(r);
                if (norm <= tolerance)
                {
                    return v;
                }
                // Jacobian dS/dv by central differences
                var jac = new Rational[n, n];
                for (var j = 0; j < n; j++)
                {
                    var plus = v.ToArray();
                    var minus = v.ToArray();
                    plus[j] += delta;
                    minus[j] -= delta;
                    var rp = Residual(x0, target, plus, steps);
                    var rm = Residual(x0, target, minus, steps);
                    if (rp is null || rm is null)
                    {
                        return null;
                    }

                    for (var i = 0; i < n; i++)
                    {
                        jac[i, j] = RationalMath.Round((rp[i] - rm[i]) / (2 * delta), _digits);
                    }
                }
                var step = SolveLinear(jac, r.Select(x => -x).ToArray());
                if (step is null)
                {
                    return null;   // singular: conjugate point
                }
                // damping: halve the step until the residual decreases
                var lambda = Rational.One;
                Rational[]? accepted = null;
                Rational[]? acceptedResidual = null;
                for (var k = 0; k < 12; k++, lambda /= 2)
                {
                    var trial = v.Select((x, i) => RationalMath.Round(x + lambda * step[i], _digits)).ToArray();
                    var rt = Residual(x0, target, trial, steps);
                    if (rt is not null && Norm(rt) < norm) { accepted = trial; acceptedResidual = rt; break; }
                }
                if (accepted is null)
                {
                    return null;
                }

                v = accepted;
                r = acceptedResidual!;
            }
            return Norm(r) <= tolerance ? v : null;
        }

        private Rational[]? SolveLinear(Rational[,] a, Rational[] b)
        {
            var n = b.Length;
            var m = (Rational[,])a.Clone();
            var x = b.ToArray();
            for (var col = 0; col < n; col++)
            {
                var pivot = col;
                for (var row = col + 1; row < n; row++)
                {
                    if (Rational.Abs(m[row, col]) > Rational.Abs(m[pivot, col]))
                    {
                        pivot = row;
                    }
                }

                var scale = Rational.Zero;
                for (var j = 0; j < n; j++)
                {
                    scale = Rational.Max(scale, Rational.Abs(m[pivot, j]));
                }

                if (scale.IsZero || Rational.Abs(m[pivot, col]) * System.Numerics.BigInteger.Pow(10, _digits / 3) < scale)
                {
                    return null;
                }

                if (pivot != col)
                {
                    for (var j = 0; j < n; j++)
                    {
                        (m[col, j], m[pivot, j]) = (m[pivot, j], m[col, j]);
                    }

                    (x[col], x[pivot]) = (x[pivot], x[col]);
                }
                for (var row = col + 1; row < n; row++)
                {
                    var f = m[row, col] / m[col, col];
                    for (var j = col; j < n; j++)
                    {
                        m[row, j] = RationalMath.Round(m[row, j] - f * m[col, j], _digits);
                    }

                    x[row] = RationalMath.Round(x[row] - f * x[col], _digits);
                }
            }
            for (var row = n - 1; row >= 0; row--)
            {
                var s = x[row];
                for (var j = row + 1; j < n; j++)
                {
                    s -= m[row, j] * x[j];
                }

                x[row] = RationalMath.Round(s / m[row, row], _digits);
            }
            return x;
        }
    }

    /// <summary>Flat Euclidean metric $\delta_{ij}$ in Cartesian coordinates <c>x1..xn</c>.</summary>
    public static RiemannianMetric Euclidean(int n)
    {
        var g = new Expression[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                g[i, j] = C(i == j ? 1 : 0);
            }
        }

        return new RiemannianMetric(Enumerable.Range(1, n).Select(i => $"x{i}").ToArray(), g);
    }

    /// <summary>The Euclidean plane in polar coordinates $(r, t)$: $ds^2 = dr^2 + r^2 dt^2$.</summary>
    public static RiemannianMetric Polar()
    {
        var r = Expression.Variable("r");
        return new RiemannianMetric(["r", "t"], new[,] { { C(1), C(0) }, { C(0), r * r } });
    }

    /// <summary>The unit 2-sphere with colatitude $\theta$ and longitude $\varphi$: $ds^2 = d\theta^2 + \sin^2\theta\,d\varphi^2$ (variables <c>theta</c>, <c>phi</c>).</summary>
    public static RiemannianMetric UnitSphere()
    {
        var s = Expression.Sin(Expression.Variable("theta"));
        return new RiemannianMetric(["theta", "phi"], new[,] { { C(1), C(0) }, { C(0), s * s } });
    }

    /// <summary>The hyperbolic upper half-plane $ds^2 = (dx^2 + dy^2)/y^2$ (variables <c>x</c>, <c>y</c>).</summary>
    public static RiemannianMetric HyperbolicPlane()
    {
        var y = Expression.Variable("y");
        var f = C(1) / (y * y);
        return new RiemannianMetric(["x", "y"], new[,] { { f, C(0) }, { C(0), f } });
    }
}

/// <summary>A numerically integrated geodesic: parameter values, points, velocities and the speeds $g(\dot x, \dot x)$.</summary>
public sealed partial record GeodesicPath(
    IReadOnlyList<Rational> Times,
    IReadOnlyList<Rational[]> Points,
    IReadOnlyList<Rational[]> Velocities,
    IReadOnlyList<Rational> Speeds)
{
    /// <summary>The end point.</summary>
    public Rational[] End => Points[^1];
}

/// <summary>
/// Result of <see cref="RiemannianMetric.GeodesicDistance"/>: the length of the shortest geodesic found, the Richardson estimate
/// of its error, the initial velocity on $[0, 1]$ and the integrated geodesic.
/// </summary>
public sealed partial record GeodesicDistanceResult(
    Rational Length,
    Rational ErrorEstimate,
    Rational[] InitialVelocity,
    GeodesicPath Path);
