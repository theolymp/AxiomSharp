using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Calculus;

/// <summary>Both sides of an integral theorem, computed independently.</summary>
/// <param name="Theorem">Name of the theorem.</param>
/// <param name="BoundarySide">The boundary integral (line integral or flux), sum of <paramref name="BoundaryPieces"/>.</param>
/// <param name="InteriorSide">The integral over the region, surface or solid.</param>
/// <param name="BoundaryPieces">The contributions of the boundary pieces (edges or faces of the parameter domain, with orientation).</param>
/// <param name="Holds">True when both sides agree (exactly for exact results, otherwise within the numerical tolerance).</param>
public sealed partial record TheoremCheck(IntegralTheorem Theorem, FieldIntegralResult BoundarySide, FieldIntegralResult InteriorSide,
    IReadOnlyList<FieldIntegralResult> BoundaryPieces, bool Holds)
{
    /// <summary>Name of the theorem.</summary>
    public string Description => Theorem switch
    {
        IntegralTheorem.Green => "Green's theorem",
        IntegralTheorem.Stokes => "Stokes' theorem",
        _ => "Gauss' theorem",
    };
}

/// <summary>
/// Green's, Stokes' and Gauss' (divergence) theorem: computes both sides for a parametrised region and reports them as steps.
/// </summary>
/// <remarks>
/// <para>For a region, surface or solid given as the image of a parameter domain, the boundary is generated automatically
/// as the image of the boundary of the parameter domain, oriented positively (counterclockwise edges, outward faces):</para>
/// <list type="bullet">
/// <item>Green: $\oint_{\partial D} P\,dx + Q\,dy = \iint_D \Bigl(\frac{\partial Q}{\partial x}-\frac{\partial P}{\partial y}\Bigr)dA$;</item>
/// <item>Stokes: $\oint_{\partial S}\mathbf F\cdot d\mathbf r = \iint_S (\nabla\times\mathbf F)\cdot d\mathbf S$;</item>
/// <item>Gauss: $\oiint_{\partial V}\mathbf F\cdot d\mathbf S = \iiint_V \nabla\cdot\mathbf F\,dV$.</item>
/// </list>
/// <para>The parametrisation must be orientation preserving (positive Jacobian determinant in the interior of the parameter
/// domain). Degenerate edges or faces (e.g. the axis $\theta = 0$ of spherical coordinates) contribute zero, and pieces that
/// are traversed twice in opposite directions (the seam $\varphi = 0 \equiv 2\pi$) cancel. The interior integrals use the
/// signed determinant. Explicit boundary pieces can be passed instead of the generated ones.</para>
/// </remarks>
public static class IntegralTheorems
{
    #region Green

    /// <summary>
    /// Green's theorem for $P\,dx + Q\,dy$ over a plane region (a <see cref="ParametricSurface"/> with two components).
    /// </summary>
    /// <param name="P">$x$-component of the field.</param>
    /// <param name="Q">$y$-component of the field.</param>
    /// <param name="x">The Cartesian variable $x$.</param>
    /// <param name="y">The Cartesian variable $y$.</param>
    /// <param name="region">The region; e.g. <see cref="ParametricSurface.PlaneRegion"/> or <see cref="CoordinateSystem.Region"/>.</param>
    /// <param name="boundary">Optional explicit, positively oriented boundary curves (default: the image of the boundary of the parameter rectangle).</param>
    /// <param name="context">Digits for numerical values.</param>
    public static TheoremCheck Green(Expression P, Expression Q, VariableExpression x, VariableExpression y, ParametricSurface region,
        IReadOnlyList<ParametricCurve>? boundary = null, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(P);
        ArgumentNullException.ThrowIfNull(Q);
        ArgumentNullException.ThrowIfNull(region);
        if (region.Point.Count != 2)
        {
            throw new ArgumentException("Green's theorem needs a plane region (two components).", nameof(region));
        }

        var ctx = context ?? EvaluationContext.Empty;
        VariableExpression[] vars = [x, y];
        using var _ = Steps.Section("Green's theorem");
        Steps.AddFormula("Statement", @"\oint_{\partial D} P\,dx + Q\,dy = \iint_D \Bigl(\frac{\partial Q}{\partial x}-\frac{\partial P}{\partial y}\Bigr)dA", "Green's theorem");

        var curves = boundary ?? Edges(region);
        var field = new Vector(P, Q);
        var pieces = Boundary(curves, c => FieldIntegrals.LineIntegral(field, c, vars, ctx));
        var lhs = FieldIntegrals.Sum(pieces);
        Steps.Add("Boundary integral (sum of the pieces)", lhs.Exact);

        FieldIntegralResult rhs;
        using (Steps.Section("Double integral over the region"))
        {
            var rot = CoordinateSystem.Simplify(CoordinateSystem.D(Q, x) - CoordinateSystem.D(P, y));
            Steps.Add("Integrand Q_x - P_y", rot);
            var det = FieldIntegrals.PlaneDeterminant(region);
            rhs = FieldIntegrals.Iterated(FieldIntegrals.Insert(rot, vars, region.Point) * det, FieldIntegrals.Dims(region), ctx);
        }
        return Conclude(IntegralTheorem.Green, lhs, rhs, pieces);
    }

    /// <summary>Green's theorem for the region $a\le x\le b$, $g_1(x)\le y\le g_2(x)$.</summary>
    public static TheoremCheck Green(Expression P, Expression Q, VariableExpression x, VariableExpression y,
        Expression a, Expression b, Expression yLower, Expression yUpper, EvaluationContext? context = null)
        => Green(P, Q, x, y, ParametricSurface.PlaneRegion(x, a, b, y, yLower, yUpper), null, context);

    #endregion

    #region Stokes

    /// <summary>Stokes' theorem for a field $\mathbf F$ and a surface oriented by $\mathbf r_u\times\mathbf r_v$.</summary>
    /// <param name="field">The field $\mathbf F(x, y, z)$.</param>
    /// <param name="variables">The Cartesian variables $x, y, z$.</param>
    /// <param name="surface">The surface (three components).</param>
    /// <param name="boundary">Optional explicit boundary curves (default: the image of the boundary of the parameter rectangle).</param>
    /// <param name="context">Digits for numerical values.</param>
    public static TheoremCheck Stokes(Vector field, IReadOnlyList<VariableExpression> variables, ParametricSurface surface,
        IReadOnlyList<ParametricCurve>? boundary = null, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(surface);
        if (surface.Point.Count != 3 || field.Dimension != 3 || variables.Count != 3)
        {
            throw new ArgumentException("Stokes' theorem needs a surface, a field and variables in space (three components).");
        }

        var ctx = context ?? EvaluationContext.Empty;
        using var _ = Steps.Section("Stokes' theorem");
        Steps.AddFormula("Statement", @"\oint_{\partial S}\mathbf F\cdot d\mathbf r = \iint_S (\nabla\times\mathbf F)\cdot d\mathbf S", "Stokes' theorem");

        var curves = boundary ?? Edges(surface);
        var pieces = Boundary(curves, c => FieldIntegrals.LineIntegral(field, c, variables, ctx));
        var lhs = FieldIntegrals.Sum(pieces);
        Steps.Add("Circulation (sum of the pieces)", lhs.Exact);

        FieldIntegralResult rhs;
        using (Steps.Section("Flux of the curl"))
        {
            var curl = CoordinateSystem.Quiet(() => VectorCalculus.Curl(field, variables[0], variables[1], variables[2]));
            curl = new Vector([.. curl.Elements.Select(CoordinateSystem.Simplify)]);
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Curl", $"\\nabla\\times\\mathbf F = \\left({string.Join(",\\; ", curl.Elements.Select(c => c.ToLatex()))}\\right)");
            }

            rhs = FieldIntegrals.Flux(curl, surface, variables, ctx);
        }
        return Conclude(IntegralTheorem.Stokes, lhs, rhs, pieces);
    }

    #endregion

    #region Gauss

    /// <summary>Gauss' (divergence) theorem for a field $\mathbf F$ and a parametrised solid.</summary>
    /// <param name="field">The field $\mathbf F(x, y, z)$.</param>
    /// <param name="variables">The Cartesian variables $x, y, z$.</param>
    /// <param name="solid">The solid, e.g. <see cref="ParametricSolid.Box"/> or <see cref="CoordinateSystem.Solid"/>.</param>
    /// <param name="boundary">Optional explicit, outward oriented boundary surfaces (default: the six faces of the parameter box).</param>
    /// <param name="context">Digits for numerical values.</param>
    public static TheoremCheck Gauss(Vector field, IReadOnlyList<VariableExpression> variables, ParametricSolid solid,
        IReadOnlyList<ParametricSurface>? boundary = null, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(solid);
        if (field.Dimension != 3 || variables.Count != 3)
        {
            throw new ArgumentException("Gauss' theorem needs a field and variables in space.");
        }

        var ctx = context ?? EvaluationContext.Empty;
        using var _ = Steps.Section("Gauss' divergence theorem");
        Steps.AddFormula("Statement", @"\oint_{\partial V}\mathbf F\cdot d\mathbf S = \iiint_V \nabla\cdot\mathbf F\,dV", "divergence theorem");

        var faces = boundary is null ? Faces(solid) : [.. boundary.Select(b => (b, 1))];
        var pieces = new List<FieldIntegralResult>();
        var signs = new List<int>();
        for (int i = 0; i < faces.Count; i++)
        {
            var (face, sign) = faces[i];
            using (Steps.Section($"Boundary face {i + 1}{(sign < 0 ? " (orientation reversed)" : "")}"))
            {
                pieces.Add(FieldIntegrals.Flux(field, face, variables, ctx));
            }

            signs.Add(sign);
        }
        var lhs = FieldIntegrals.Sum(pieces, signs);
        Steps.Add("Total flux (sum of the faces)", lhs.Exact);

        FieldIntegralResult rhs;
        using (Steps.Section("Volume integral of the divergence"))
        {
            var div = CoordinateSystem.Simplify(CoordinateSystem.Quiet(() => VectorCalculus.Divergence(field, [.. variables])));
            Steps.Add("Divergence", div);
            var det = FieldIntegrals.SolidDeterminant(solid);
            rhs = FieldIntegrals.Iterated(FieldIntegrals.Insert(div, variables, solid.Point) * det, FieldIntegrals.Dims(solid), ctx);
        }
        var signed = pieces.Select((p, i) => signs[i] > 0 ? p : Negate(p)).ToList();
        return Conclude(IntegralTheorem.Gauss, lhs, rhs, signed);
    }

    #endregion

    #region Boundaries

    /// <summary>
    /// Edges of the parameter domain $u\in[u_0,u_1]$, $v\in[v_0(u),v_1(u)]$, mapped by the parametrisation and oriented
    /// counterclockwise in the $(u, v)$-plane.
    /// </summary>
    public static IReadOnlyList<ParametricCurve> Edges(ParametricSurface s)
    {
        ArgumentNullException.ThrowIfNull(s);
        IReadOnlyList<Expression> At(VariableExpression v, Expression value) => [.. s.Point.Select(p => p.Substitute(v.Name, value))];
        var vLowAtU = s.VStart; var vHighAtU = s.VEnd;
        var bottom = new ParametricCurve(At(s.V, vLowAtU), s.U, s.UStart, s.UEnd);
        var right = new ParametricCurve(At(s.U, s.UEnd), s.V, s.VStart.Substitute(s.U.Name, s.UEnd), s.VEnd.Substitute(s.U.Name, s.UEnd));
        var top = new ParametricCurve(At(s.V, vHighAtU), s.U, s.UEnd, s.UStart);
        var left = new ParametricCurve(At(s.U, s.UStart), s.V, s.VEnd.Substitute(s.U.Name, s.UStart), s.VStart.Substitute(s.U.Name, s.UStart));
        return [bottom, right, top, left];
    }

    /// <summary>
    /// The six faces of the parameter box of a solid with the sign that makes $\mathbf r_a\times\mathbf r_b$ point outward
    /// (for an orientation-preserving parametrisation).
    /// </summary>
    public static IReadOnlyList<(ParametricSurface Face, int Sign)> Faces(ParametricSolid s)
    {
        ArgumentNullException.ThrowIfNull(s);
        IReadOnlyList<Expression> At(VariableExpression v, Expression value) => [.. s.Point.Select(p => p.Substitute(v.Name, value))];
        Expression Sub(Expression e, VariableExpression v, Expression value) => e.Substitute(v.Name, value);
        return
        [
            // w = w1(u, v) and w = w0(u, v), parameters (u, v)
            (new ParametricSurface(At(s.W, s.WEnd), s.U, s.UStart, s.UEnd, s.V, s.VStart, s.VEnd), 1),
            (new ParametricSurface(At(s.W, s.WStart), s.U, s.UStart, s.UEnd, s.V, s.VStart, s.VEnd), -1),
            // u = u1 and u = u0, parameters (v, w)
            (new ParametricSurface(At(s.U, s.UEnd), s.V, Sub(s.VStart, s.U, s.UEnd), Sub(s.VEnd, s.U, s.UEnd),
                s.W, Sub(s.WStart, s.U, s.UEnd), Sub(s.WEnd, s.U, s.UEnd)), 1),
            (new ParametricSurface(At(s.U, s.UStart), s.V, Sub(s.VStart, s.U, s.UStart), Sub(s.VEnd, s.U, s.UStart),
                s.W, Sub(s.WStart, s.U, s.UStart), Sub(s.WEnd, s.U, s.UStart)), -1),
            // v = v1(u) and v = v0(u), parameters (u, w)
            (new ParametricSurface(At(s.V, s.VEnd), s.U, s.UStart, s.UEnd, s.W, Sub(s.WStart, s.V, s.VEnd), Sub(s.WEnd, s.V, s.VEnd)), -1),
            (new ParametricSurface(At(s.V, s.VStart), s.U, s.UStart, s.UEnd, s.W, Sub(s.WStart, s.V, s.VStart), Sub(s.WEnd, s.V, s.VStart)), 1),
        ];
    }

    private static List<FieldIntegralResult> Boundary(IReadOnlyList<ParametricCurve> curves, Func<ParametricCurve, FieldIntegralResult> integrate)
    {
        var pieces = new List<FieldIntegralResult>();
        for (int i = 0; i < curves.Count; i++)
        {
            using (Steps.Section($"Boundary piece {i + 1}"))
            {
                pieces.Add(integrate(curves[i]));
            }
        }

        return pieces;
    }

    #endregion

    private static FieldIntegralResult Negate(FieldIntegralResult r)
        => new(CoordinateSystem.Simplify(-r.Integrand), r.Exact is null ? null : CoordinateSystem.Simplify(-r.Exact), r.Value is { } v ? -v : null, r.IsExact);

    private static TheoremCheck Conclude(IntegralTheorem theorem, FieldIntegralResult lhs, FieldIntegralResult rhs, IReadOnlyList<FieldIntegralResult> pieces)
    {
        bool holds;
        if (lhs.IsExact && rhs.IsExact)
        {
            holds = TrigRationalNormalizer.IsZero(lhs.Exact! - rhs.Exact!);
        }
        else if (lhs.Value is { } a && rhs.Value is { } b)
        {
            holds = Rational.Abs(a - b) <= 100 * FieldIntegrals.DefaultTolerance;
        }
        else
        {
            holds = false;
        }

        var check = new TheoremCheck(theorem, lhs, rhs, pieces, holds);
        if (Steps.IsRecording)
        {
            string Show(FieldIntegralResult r) => r.IsExact ? r.Exact!.ToLatex() : r.Value is { } v ? $"\\approx {LatexFormatter.Format(RationalMath.Round(v, 12))}" : "?";
            Steps.AddFormula(holds ? $"{check.Description} verified: both sides agree" : $"{check.Description}: the two sides differ",
                $"{Show(lhs)} {(holds ? "=" : "\\neq")} {Show(rhs)}", approximate: !(lhs.IsExact && rhs.IsExact));
        }
        return check;
    }
}
