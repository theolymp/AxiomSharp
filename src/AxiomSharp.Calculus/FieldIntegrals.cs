using System.Numerics;
using AxiomSharp.LinearAlgebra;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Calculus;

/// <summary>A parametrised curve $\mathbf r(t)$, $t$ from <see cref="Start"/> to <see cref="End"/> (the direction matters for
/// line integrals of vector fields; <see cref="Start"/> may be larger than <see cref="End"/>).</summary>
/// <param name="Point">Components of $\mathbf r(t)$ (2 or 3).</param>
/// <param name="Parameter">The parameter $t$.</param>
/// <param name="Start">Initial parameter value.</param>
/// <param name="End">Final parameter value.</param>
public sealed partial record ParametricCurve(IReadOnlyList<Expression> Point, VariableExpression Parameter, Expression Start, Expression End)
{
    /// <summary>The same curve traversed in the opposite direction.</summary>
    public ParametricCurve Reversed() => this with { Start = End, End = Start };
}

/// <summary>
/// A parametrised surface $\mathbf r(u, v)$ with $u\in[u_0,u_1]$ and $v\in[v_0(u), v_1(u)]$ (the $v$-bounds may depend on $u$).
/// With three components it is a surface in space oriented by the normal $\mathbf r_u\times\mathbf r_v$; with two
/// components it is a plane region with area element $\det\partial(x,y)/\partial(u,v)\,du\,dv$.
/// </summary>
public sealed partial record ParametricSurface(IReadOnlyList<Expression> Point,
    VariableExpression U, Expression UStart, Expression UEnd,
    VariableExpression V, Expression VStart, Expression VEnd)
{
    /// <summary>The plane region $a\le x\le b$, $g_1(x)\le y\le g_2(x)$ parametrised by $(x, y)$ itself.</summary>
    public static ParametricSurface PlaneRegion(VariableExpression x, Expression a, Expression b, VariableExpression y, Expression yLower, Expression yUpper)
        => new([x, y], x, a, b, y, yLower, yUpper);
}

/// <summary>
/// A parametrised solid $\mathbf r(u, v, w)$ with $u\in[u_0,u_1]$, $v\in[v_0(u),v_1(u)]$, $w\in[w_0(u,v),w_1(u,v)]$.
/// </summary>
public sealed partial record ParametricSolid(IReadOnlyList<Expression> Point,
    VariableExpression U, Expression UStart, Expression UEnd,
    VariableExpression V, Expression VStart, Expression VEnd,
    VariableExpression W, Expression WStart, Expression WEnd)
{
    /// <summary>The box $[x_0,x_1]\times[y_0,y_1]\times[z_0,z_1]$ parametrised by $(x, y, z)$ itself.</summary>
    public static ParametricSolid Box(VariableExpression x, Expression x0, Expression x1, VariableExpression y, Expression y0, Expression y1,
        VariableExpression z, Expression z0, Expression z1) => new([x, y, z], x, x0, x1, y, y0, y1, z, z0, z1);
}

/// <summary>Result of a line, surface or volume integral.</summary>
/// <param name="Integrand">The integrand of the iterated integral over the parameters (after inserting the parametrisation).</param>
/// <param name="Exact">The exact value (may contain $\pi$, roots or free symbols), or <c>null</c> if it was computed numerically.</param>
/// <param name="Value">The numerical value (exact when <paramref name="Exact"/> is rational); <c>null</c> when the exact result
/// contains free symbols.</param>
/// <param name="IsExact">True when <paramref name="Exact"/> was obtained symbolically and holds no approximate number
/// (<see cref="ConstantExpression.IsApproximate"/>).</param>
public sealed record FieldIntegralResult(Expression Integrand, Expression? Exact, Rational? Value, bool IsExact)
{
    /// <inheritdoc/>
    public override string ToString() => IsExact || Value is null ? $"{Exact}" : $"≈ {Value.Value.ToDouble()}";
}

/// <summary>
/// Line integrals over parametrised curves, surface and flux integrals over parametrised surfaces and volume integrals over
/// parametrised solids, computed as iterated integrals over the parameters.
/// </summary>
/// <remarks>
/// <para>The integrals are reduced to ordinary integrals over the parameters:</para>
/// <list type="bullet">
/// <item>scalar line integral $\int_C f\,ds = \int_{t_0}^{t_1} f(\mathbf r(t))\,|\mathbf r'(t)|\,dt$;</item>
/// <item>vector line integral (work, circulation) $\int_C \mathbf F\cdot d\mathbf r = \int_{t_0}^{t_1}\mathbf F(\mathbf r(t))\cdot\mathbf r'(t)\,dt$;</item>
/// <item>scalar surface integral $\iint_S f\,dS = \iint f(\mathbf r(u,v))\,|\mathbf r_u\times\mathbf r_v|\,du\,dv$;</item>
/// <item>flux $\iint_S \mathbf F\cdot d\mathbf S = \iint \mathbf F(\mathbf r(u,v))\cdot(\mathbf r_u\times\mathbf r_v)\,du\,dv$;</item>
/// <item>volume integral $\iiint_V f\,dV = \iiint f(\mathbf r(u,v,w))\,|\det J|\,du\,dv\,dw$.</item>
/// </list>
/// <para>The integrand is brought into a normal form (with $\sin^2+\cos^2=1$), then each parameter is integrated
/// symbolically with the antiderivative engine (<see cref="Antiderivatives.TryIntegrate"/>, innermost parameter first) and the
/// bounds are inserted ($F(b)-F(a)$). The fundamental theorem requires the integrand to be continuous on the parameter domain.
/// When no antiderivative is found, the remaining parameters are integrated numerically with a nested adaptive Simpson rule in
/// rational arithmetic; the result is then flagged <see cref="FieldIntegralResult.IsExact"/> = <c>false</c>.</para>
/// <para>Lengths $|\mathbf r'|$, $|\mathbf r_u\times\mathbf r_v|$ and $|\det J|$ are simplified only when their square is a single
/// term (e.g. $\sqrt{\sin^2\theta} = \sin\theta$); the sign is checked at sample points of the parameter domain.</para>
/// </remarks>
public static class FieldIntegrals
{
    /// <summary>Default absolute tolerance of the numerical fallback, $10^{-10}$.</summary>
    public static Rational DefaultTolerance { get; } = new(1, BigInteger.Pow(10, 10));

    #region Line integrals

    /// <summary>Scalar line integral $\int_C f\,ds$.</summary>
    public static FieldIntegralResult LineIntegral(Expression f, ParametricCurve curve, params VariableExpression[] variables)
        => LineIntegral(f, curve, variables, null);

    /// <summary>Scalar line integral $\int_C f\,ds = \int f(\mathbf r(t))\,|\mathbf r'(t)|\,dt$.</summary>
    public static FieldIntegralResult LineIntegral(Expression f, ParametricCurve curve, IReadOnlyList<VariableExpression> variables, EvaluationContext? context)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(curve);
        RequireVariables(curve.Point.Count, variables);
        var ctx = context ?? EvaluationContext.Empty;
        var t = curve.Parameter;
        var dims = new[] { (t, curve.Start, curve.End) };
        var d = curve.Point.Select(p => CoordinateSystem.D(p, t)).ToArray();
        var speed = Length(d.Aggregate((Expression)Expression.Constant(Rational.Zero), (s, x) => s + x * x), dims, ctx);
        Steps.AddFormula("Scalar line integral", $"\\int_C f\\,ds = \\int f(\\mathbf r(t))\\,|\\mathbf r'(t)|\\,dt,\\quad |\\mathbf r'({t.ToLatex()})| = {speed.ToLatex()}");
        var integrand = Insert(f, variables, curve.Point) * speed;
        return Iterated(integrand, dims, ctx);
    }

    /// <summary>Line integral of a vector field (work, circulation) $\int_C \mathbf F\cdot d\mathbf r$.</summary>
    public static FieldIntegralResult LineIntegral(Vector field, ParametricCurve curve, params VariableExpression[] variables)
        => LineIntegral(field, curve, variables, null);

    /// <summary>Line integral of a vector field $\int_C \mathbf F\cdot d\mathbf r = \int \mathbf F(\mathbf r(t))\cdot\mathbf r'(t)\,dt$.</summary>
    public static FieldIntegralResult LineIntegral(Vector field, ParametricCurve curve, IReadOnlyList<VariableExpression> variables, EvaluationContext? context)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(curve);
        RequireVariables(curve.Point.Count, variables);
        if (field.Dimension != curve.Point.Count)
        {
            throw new ArgumentException("Field and curve need the same number of components.", nameof(field));
        }

        var t = curve.Parameter;
        Expression integrand = Expression.Constant(Rational.Zero);
        for (int i = 0; i < field.Dimension; i++)
        {
            integrand += Insert(field[i], variables, curve.Point) * CoordinateSystem.D(curve.Point[i], t);
        }

        Steps.AddFormula("Line integral of a vector field", @"\int_C \mathbf F\cdot d\mathbf r = \int \mathbf F(\mathbf r(t))\cdot\mathbf r'(t)\,dt");
        return Iterated(integrand, [(t, curve.Start, curve.End)], context ?? EvaluationContext.Empty);
    }

    #endregion

    #region Surface integrals

    /// <summary>Scalar surface integral $\iint_S f\,dS$ (two components: area integral $\iint_D f\,dA$).</summary>
    public static FieldIntegralResult SurfaceIntegral(Expression f, ParametricSurface surface, params VariableExpression[] variables)
        => SurfaceIntegral(f, surface, variables, null);

    /// <summary>Scalar surface integral $\iint_S f\,dS = \iint f\,|\mathbf r_u\times\mathbf r_v|\,du\,dv$; for a plane region
    /// (two components) $\iint_D f\,dA = \iint f\,|\det\partial(x,y)/\partial(u,v)|\,du\,dv$.</summary>
    public static FieldIntegralResult SurfaceIntegral(Expression f, ParametricSurface surface, IReadOnlyList<VariableExpression> variables, EvaluationContext? context)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(surface);
        RequireVariables(surface.Point.Count, variables);
        var ctx = context ?? EvaluationContext.Empty;
        var dims = Dims(surface);
        Expression element;
        if (surface.Point.Count == 2)
        {
            var det = PlaneDeterminant(surface);
            element = Length(det * det, dims, ctx);
            Steps.AddFormula("Area integral", $"\\iint_D f\\,dA = \\iint f\\,\\left|\\frac{{\\partial(x,y)}}{{\\partial(u,v)}}\\right|\\,du\\,dv,\\quad dA = {element.ToLatex()}\\,du\\,dv");
        }
        else
        {
            var n = Normal(surface);
            element = Length(n[0] * n[0] + n[1] * n[1] + n[2] * n[2], dims, ctx);
            Steps.AddFormula("Surface integral", $"\\iint_S f\\,dS = \\iint f\\,|\\mathbf r_u\\times\\mathbf r_v|\\,du\\,dv,\\quad dS = {element.ToLatex()}\\,du\\,dv");
        }
        return Iterated(Insert(f, variables, surface.Point) * element, dims, ctx);
    }

    /// <summary>Flux $\iint_S \mathbf F\cdot d\mathbf S$ through a surface in space oriented by $\mathbf r_u\times\mathbf r_v$.</summary>
    public static FieldIntegralResult Flux(Vector field, ParametricSurface surface, params VariableExpression[] variables)
        => Flux(field, surface, variables, null);

    /// <summary>Flux $\iint_S \mathbf F\cdot d\mathbf S = \iint \mathbf F(\mathbf r(u,v))\cdot(\mathbf r_u\times\mathbf r_v)\,du\,dv$.</summary>
    public static FieldIntegralResult Flux(Vector field, ParametricSurface surface, IReadOnlyList<VariableExpression> variables, EvaluationContext? context)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(surface);
        if (surface.Point.Count != 3 || field.Dimension != 3)
        {
            throw new ArgumentException("The flux needs a surface and a field in space (three components).");
        }

        RequireVariables(3, variables);
        var n = Normal(surface);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Flux integral", $"\\iint_S \\mathbf F\\cdot d\\mathbf S = \\iint \\mathbf F(\\mathbf r)\\cdot(\\mathbf r_u\\times\\mathbf r_v)\\,du\\,dv,\\quad \\mathbf r_u\\times\\mathbf r_v = \\left({string.Join(",\\; ", n.Select(c => c.ToLatex()))}\\right)");
        }

        Expression integrand = Expression.Constant(Rational.Zero);
        for (int i = 0; i < 3; i++)
        {
            integrand += Insert(field[i], variables, surface.Point) * n[i];
        }

        return Iterated(integrand, Dims(surface), context ?? EvaluationContext.Empty);
    }

    #endregion

    #region Volume integrals

    /// <summary>Volume integral $\iiint_V f\,dV$.</summary>
    public static FieldIntegralResult VolumeIntegral(Expression f, ParametricSolid solid, params VariableExpression[] variables)
        => VolumeIntegral(f, solid, variables, null);

    /// <summary>Volume integral $\iiint_V f\,dV = \iiint f(\mathbf r(u,v,w))\,|\det J|\,du\,dv\,dw$.</summary>
    public static FieldIntegralResult VolumeIntegral(Expression f, ParametricSolid solid, IReadOnlyList<VariableExpression> variables, EvaluationContext? context)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(solid);
        RequireVariables(3, variables);
        var ctx = context ?? EvaluationContext.Empty;
        var dims = Dims(solid);
        var det = SolidDeterminant(solid);
        var element = Length(det * det, dims, ctx);
        Steps.AddFormula("Volume integral", $"\\iiint_V f\\,dV = \\iiint f\\,|\\det J|\\,du\\,dv\\,dw,\\quad dV = {element.ToLatex()}\\,du\\,dv\\,dw");
        return Iterated(Insert(f, variables, solid.Point) * element, dims, ctx);
    }

    #endregion

    #region Engine

    internal static (VariableExpression V, Expression Lo, Expression Hi)[] Dims(ParametricSurface s)
        => [(s.U, s.UStart, s.UEnd), (s.V, s.VStart, s.VEnd)];

    internal static (VariableExpression V, Expression Lo, Expression Hi)[] Dims(ParametricSolid s)
        => [(s.U, s.UStart, s.UEnd), (s.V, s.VStart, s.VEnd), (s.W, s.WStart, s.WEnd)];

    /// <summary>$\mathbf r_u\times\mathbf r_v$ in normal form.</summary>
    internal static Expression[] Normal(ParametricSurface s)
    {
        var ru = s.Point.Select(p => CoordinateSystem.D(p, s.U)).ToArray();
        var rv = s.Point.Select(p => CoordinateSystem.D(p, s.V)).ToArray();
        return
        [
            CoordinateSystem.Simplify(ru[1] * rv[2] - ru[2] * rv[1]),
            CoordinateSystem.Simplify(ru[2] * rv[0] - ru[0] * rv[2]),
            CoordinateSystem.Simplify(ru[0] * rv[1] - ru[1] * rv[0]),
        ];
    }

    /// <summary>Signed $\det\partial(x,y)/\partial(u,v)$ of a plane region.</summary>
    internal static Expression PlaneDeterminant(ParametricSurface s)
    {
        if (s.Point.Count != 2)
        {
            throw new ArgumentException("A plane region needs two components.");
        }

        var p = s.Point;
        return CoordinateSystem.Simplify(CoordinateSystem.D(p[0], s.U) * CoordinateSystem.D(p[1], s.V) - CoordinateSystem.D(p[0], s.V) * CoordinateSystem.D(p[1], s.U));
    }

    /// <summary>Signed Jacobian determinant of a parametrised solid.</summary>
    internal static Expression SolidDeterminant(ParametricSolid s)
    {
        if (s.Point.Count != 3)
        {
            throw new ArgumentException("A solid needs three components.");
        }

        var vars = new[] { s.U, s.V, s.W };
        var j = new Expression[3, 3];
        for (int i = 0; i < 3; i++)
        {
            for (int k = 0; k < 3; k++)
            {
                j[i, k] = CoordinateSystem.D(s.Point[i], vars[k]);
            }
        }

        return CoordinateSystem.Simplify(
            j[0, 0] * (j[1, 1] * j[2, 2] - j[1, 2] * j[2, 1])
            - j[0, 1] * (j[1, 0] * j[2, 2] - j[1, 2] * j[2, 0])
            + j[0, 2] * (j[1, 0] * j[2, 1] - j[1, 1] * j[2, 0]));
    }

    /// <summary>Substitutes the parametrisation into a field (simultaneously).</summary>
    internal static Expression Insert(Expression field, IReadOnlyList<VariableExpression> variables, IReadOnlyList<Expression> point)
    {
        var e = field;
        for (int i = 0; i < variables.Count; i++)
        {
            e = e.Substitute(variables[i].Name, Expression.Variable($"__field{i}"));
        }

        for (int i = 0; i < variables.Count; i++)
        {
            e = e.Substitute($"__field{i}", point[i]);
        }

        return e;
    }

    private static void RequireVariables(int count, IReadOnlyList<VariableExpression> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (variables.Count != count)
        {
            throw new ArgumentException($"{count} field variables are required (one per component of the parametrisation).", nameof(variables));
        }
    }

    /// <summary>
    /// $\sqrt{q}$ for a non-negative expression $q$: simplified when $q$ is a single squared term and the candidate root has one sign
    /// at sample points of the parameter domain; otherwise the root itself.
    /// </summary>
    internal static Expression Length(Expression squared, (VariableExpression V, Expression Lo, Expression Hi)[] dims, EvaluationContext ctx)
    {
        var q = CoordinateSystem.Simplify(squared);
        if (q is ConstantExpression c && TrigRationalNormalizer.ExactRoot(c.Value, 2) is { } exact)
        {
            return Expression.Constant(exact);
        }

        var candidate = TrigRationalNormalizer.MonomialSquareRoot(q);
        if (candidate is null)
        {
            return CoordinateSystem.Simplify(Expression.Sqrt(q));
        }

        int sign = SampleSign(candidate, dims, ctx);
        return sign switch
        {
            > 0 => candidate,
            < 0 => CoordinateSystem.Simplify(-candidate),
            _ => CoordinateSystem.Simplify(Expression.Sqrt(q)),
        };
    }

    /// <summary>+1 / -1 if the expression is non-negative / non-positive (and not identically 0) at interior sample points; 0 otherwise.</summary>
    private static int SampleSign(Expression e, (VariableExpression V, Expression Lo, Expression Hi)[] dims, EvaluationContext ctx)
    {
        var fractions = new[] { new Rational(1, 7), new Rational(3, 8), new Rational(5, 9), new Rational(6, 7) };
        var c = ctx.WithDigits(Math.Min(ctx.Digits, 20));
        bool pos = false, neg = false;
        try
        {
            Sample(0, c);
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException)
        {
            return 0;
        }
        return pos && !neg ? 1 : neg && !pos ? -1 : 0;

        void Sample(int level, EvaluationContext at)
        {
            if (level == dims.Length)
            {
                var v = e.Evaluate(at);
                if (v.IsNegative)
                {
                    neg = true;
                }
                else if (!v.IsZero)
                {
                    pos = true;
                }

                return;
            }
            var (variable, lo, hi) = dims[level];
            var a = lo.Evaluate(at);
            var b = hi.Evaluate(at);
            foreach (var f in fractions)
            {
                Sample(level + 1, at.With(variable.Name, a + (b - a) * f));
            }
        }
    }

    /// <summary>
    /// $\int_{a_1}^{b_1}\cdots\int_{a_k(\dots)}^{b_k(\dots)} f\,dv_k\cdots dv_1$: symbolic from the innermost parameter outwards,
    /// numeric (nested adaptive Simpson) for the parameters that have no antiderivative.
    /// </summary>
    internal static FieldIntegralResult Iterated(Expression integrand, (VariableExpression V, Expression Lo, Expression Hi)[] dims,
        EvaluationContext ctx, Rational? tolerance = null)
    {
        var f = CoordinateSystem.Simplify(integrand);
        if (Steps.IsRecording)
        {
            var sb = new StringBuilder();
            foreach (var (v, lo, hi) in dims)
            {
                sb.Append($"\\int_{{{lo.ToLatex()}}}^{{{hi.ToLatex()}}}");
            }

            sb.Append(f.ToLatex());
            for (int i = dims.Length - 1; i >= 0; i--)
            {
                sb.Append($"\\,d{dims[i].V.ToLatex()}");
            }

            Steps.AddFormula("Iterated integral over the parameters", sb.ToString());
        }
        var current = f;
        int done = 0;
        for (int i = dims.Length - 1; i >= 0; i--)
        {
            var (v, lo, hi) = dims[i];
            var cur = current;
            var F = CoordinateSystem.Quiet(() => Antiderivatives.TryIntegrate(cur, v)
                ?? Antiderivatives.TryIntegrate(TrigRationalNormalizer.Normalize(cur, eliminateSine: true), v.Name));
            if (F is null)
            {
                Steps.Add($"No antiderivative with respect to {v.Name} found; continue numerically");
                break;
            }
            var value = CoordinateSystem.Simplify(F.Substitute(v.Name, hi) - F.Substitute(v.Name, lo));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Integrate with respect to {v.Name}",
                    $"\\int_{{{lo.ToLatex()}}}^{{{hi.ToLatex()}}} {cur.ToLatex()}\\,d{v.ToLatex()} = \\left[{F.ToLatex()}\\right]_{{{lo.ToLatex()}}}^{{{hi.ToLatex()}}} = {value.ToLatex()}",
                    "fundamental theorem of calculus");
            }

            current = value;
            done++;
        }
        if (done == dims.Length)
        {
            Rational? numeric = null;
            if (current.GetVariables().Count == 0)
            {
                try { numeric = current.Evaluate(ctx); }
                catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException) { }
            }
            Steps.Add("Exact value", current);
            // simplification may drop the mark of approximate input: put it back
            bool approximate = Approximation.In(f) || dims.Any(d => Approximation.In(d.Lo) || Approximation.In(d.Hi));
            return new FieldIntegralResult(f, approximate ? Approximation.Result(current) : current, numeric, !approximate);
        }

        int remaining = dims.Length - done;
        var tol = tolerance ?? DefaultTolerance;
        var numCtx = ctx.WithDigits(Math.Max(20, Math.Min(ctx.Digits, 30)));
        var g = current;
        var result = Nested(g, dims, 0, remaining, numCtx, tol);
        Steps.AddValue("Numerical value (nested adaptive Simpson rule)", "I", result, approximate: true);
        return new FieldIntegralResult(f, null, result, false);
    }

    private static Rational Nested(Expression f, (VariableExpression V, Expression Lo, Expression Hi)[] dims, int level, int count,
        EvaluationContext ctx, Rational tol)
    {
        var (v, lo, hi) = dims[level];
        var a = lo.Evaluate(ctx);
        var b = hi.Evaluate(ctx);
        Func<Rational, Rational> g = level == count - 1
            ? t => f.Evaluate(ctx.With(v.Name, t))
            : t => Nested(f, dims, level + 1, count, ctx.With(v.Name, t), tol);
        return AdaptiveSimpson(g, a, b, tol, ctx.Digits);
    }

    /// <summary>Adaptive Simpson rule with Richardson correction in rational arithmetic (values rounded to <paramref name="digits"/> digits,
    /// counted relative to the size below about $10^{-5}$).</summary>
    internal static Rational AdaptiveSimpson(Func<Rational, Rational> f, Rational a, Rational b, Rational tol, int digits)
    {
        if (a == b)
        {
            return Rational.Zero;
        }

        var scale = Rational.Zero;
        Rational F(Rational x)
        {
            var value = RationalMath.RoundRelative(f(x), digits);
            scale = Rational.Abs(value) > scale ? Rational.Abs(value) : scale;
            return value;
        }

        var fa = F(a); var fb = F(b); var m = (a + b) / 2; var fm = F(m);
        var whole = (b - a) / 6 * (fa + 4 * fm + fb);
        var total = Recurse(a, b, fa, fm, fb, whole, tol, 0);
        // cancellation down to the rounding noise of the samples is 0; a small integral of small values keeps its digits
        var noise = scale * Rational.Abs(b - a) / Rational.Pow(10, digits);
        return Rational.Abs(total) <= noise ? Rational.Zero : RationalMath.RoundRelative(total, digits);

        Rational Recurse(Rational l, Rational r, Rational fl, Rational fmid, Rational fr, Rational s, Rational eps, int depth)
        {
            var mid = (l + r) / 2;
            var lm = (l + mid) / 2; var rm = (mid + r) / 2;
            var flm = F(lm); var frm = F(rm);
            var left = (mid - l) / 6 * (fl + 4 * flm + fmid);
            var right = (r - mid) / 6 * (fmid + 4 * frm + fr);
            var diff = left + right - s;
            if (depth >= 4 && (Rational.Abs(diff) <= 15 * eps || depth >= 40))
            {
                return left + right + diff / 15;
            }

            return Recurse(l, mid, fl, flm, fmid, left, eps / 2, depth + 1)
                 + Recurse(mid, r, fmid, frm, fr, right, eps / 2, depth + 1);
        }
    }

    /// <summary>Sum of several results (exact if all are exact).</summary>
    internal static FieldIntegralResult Sum(IReadOnlyList<FieldIntegralResult> parts, IReadOnlyList<int>? signs = null)
    {
        Expression integrand = Expression.Constant(Rational.Zero);
        Expression exact = Expression.Constant(Rational.Zero);
        Rational value = Rational.Zero;
        bool allExact = true, allValues = true;
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            int s = signs?[i] ?? 1;
            integrand = s > 0 ? integrand + p.Integrand : integrand - p.Integrand;
            if (p.IsExact)
            {
                exact = s > 0 ? exact + p.Exact! : exact - p.Exact!;
            }
            else
            {
                allExact = false;
            }

            if (p.Value is { } v)
            {
                value += s * v;
            }
            else
            {
                allValues = false;
            }
        }
        var e = allExact ? CoordinateSystem.Simplify(exact) : null;
        return new FieldIntegralResult(CoordinateSystem.Simplify(integrand), e, allValues ? value : null, e is not null && !Approximation.In(e));
    }

    #endregion
}
