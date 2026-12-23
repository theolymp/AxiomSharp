namespace AxiomSharp.Geometry;

/// <summary>Line $A x + B y + C = 0$ with (possibly irrational) coefficients, e.g. a tangent, directrix or asymptote.</summary>
public sealed record ImplicitLine2D(Expression A, Expression B, Expression C)
{
    /// <summary>Line with rational coefficients.</summary>
    public ImplicitLine2D(Rational a, Rational b, Rational c) : this(Expression.Constant(a), Expression.Constant(b), Expression.Constant(c)) { }

    /// <summary>The expression $A x + B y + C$ (zero on the line).</summary>
    public Expression ToExpression(Expression x, Expression y) => (A * x + B * y + C).Simplify();

    /// <summary>True if the point lies on the line (exact zero test).</summary>
    public bool Contains(Expression x, Expression y, EvaluationContext? context = null) => ExactTests.IsZero(A * x + B * y + C, context);

    /// <summary>True if both lines are the same set (coefficients proportional; exact).</summary>
    public bool IsSameLineAs(ImplicitLine2D other, EvaluationContext? context = null)
        => ExactTests.IsZero(A * other.B - B * other.A, context) && ExactTests.IsZero(A * other.C - C * other.A, context)
           && ExactTests.IsZero(B * other.C - C * other.B, context);
}

/// <summary>
/// General conic $a x^2 + b xy + c y^2 + d x + e y + f = 0$ with rational coefficients, in any position and orientation.
/// In matrix form $Q(\mathbf x) = \mathbf x^{\mathsf T} A\mathbf x + 2\mathbf b^{\mathsf T}\mathbf x + f$ with
/// $A = \begin{pmatrix} a &amp; b/2\\ b/2 &amp; c\end{pmatrix}$ and $\mathbf b = \tfrac12(d, e)$.
/// </summary>
public sealed record GeneralConic(Rational XX, Rational XY, Rational YY, Rational X, Rational Y, Rational Constant)
{
    /// <summary>
    /// Reads the coefficients from a polynomial expression of degree at most two in <paramref name="x"/> and <paramref name="y"/>
    /// (exact, from the values at $0$, $\pm\mathbf e_i$ and $\mathbf e_1 + \mathbf e_2$; three further points check the degree).
    /// </summary>
    public static GeneralConic FromExpression(Expression polynomial, Expression x, Expression y, EvaluationContext? context = null)
    {
        var z = Expression.Variable("__conic_unused_z");
        var q = GeneralQuadric.FromExpression(polynomial, x, y, z, context);
        if (!(q.ZZ.IsZero && q.XZ.IsZero && q.YZ.IsZero && q.Z.IsZero))
        {
            throw new ArgumentException("The expression depends on more than the two given variables.", nameof(polynomial));
        }

        return new GeneralConic(q.XX, q.XY, q.YY, q.X, q.Y, q.Constant);
    }

    /// <summary>The symmetric matrix $A$ of the quadratic part (a new array).</summary>
    public Rational[,] QuadraticMatrix() => new Rational[,] { { XX, XY / 2 }, { XY / 2, YY } };

    /// <summary>The vector $\mathbf b = \tfrac12(d, e)$.</summary>
    public Rational[] HalfLinear() => [X / 2, Y / 2];

    /// <summary>The extended $3\times3$ matrix $\hat A = \begin{pmatrix} A &amp; \mathbf b\\ \mathbf b^{\mathsf T} &amp; f\end{pmatrix}$.</summary>
    public Rational[,] ExtendedMatrix() => QuadraticFormCore.Extended(QuadraticMatrix(), HalfLinear(), Constant);

    /// <summary>Value of the polynomial at a point.</summary>
    public Rational Evaluate(Rational x, Rational y) => XX * x * x + XY * x * y + YY * y * y + X * x + Y * y + Constant;

    /// <summary>True if the point lies on the conic (exact).</summary>
    public bool Contains(Rational x, Rational y) => Evaluate(x, y).IsZero;

    /// <summary>The polynomial as an expression.</summary>
    public Expression ToExpression(Expression x, Expression y)
    {
        Expression K(Rational r) => Expression.Constant(r);
        return (K(XX) * x * x + K(XY) * x * y + K(YY) * y * y + K(X) * x + K(Y) * y + K(Constant)).Simplify();
    }

    /// <summary>
    /// Invariants under rotations and translations: $\operatorname{tr}A = a + c$, $\delta = \det A = ac - b^2/4$ and
    /// $\Delta = \det\hat A$.
    /// </summary>
    public (Rational Trace, Rational Delta2, Rational Delta3) Invariants()
        => (XX + YY, RationalLinear.Det(QuadraticMatrix()), RationalLinear.Det(ExtendedMatrix()));

    /// <summary>
    /// Tangent at a point of the conic, $(2ax_0 + by_0 + d)\,x + (bx_0 + 2cy_0 + e)\,y + dx_0 + ey_0 + 2f = 0$
    /// (the polar of the point), exact. Throws if the point is not on the conic or is singular (gradient zero).
    /// </summary>
    public ImplicitLine2D TangentAt(Rational x0, Rational y0)
    {
        if (!Contains(x0, y0))
        {
            throw new ArgumentException("The point does not lie on the conic.");
        }

        var a = 2 * XX * x0 + XY * y0 + X;
        var b = XY * x0 + 2 * YY * y0 + Y;
        if (a.IsZero && b.IsZero)
        {
            throw new ArgumentException("The point is a singular point of the conic; there is no tangent.");
        }

        var c = X * x0 + Y * y0 + 2 * Constant;
        Steps.AddFormula("Tangent (polar of the point)",
            $@"{LatexFormatter.Format(a)}x + {LatexFormatter.Format(b)}y + {LatexFormatter.Format(c)} = 0", "polar line");
        return new ImplicitLine2D(a, b, c);
    }

    /// <summary>
    /// Exact classification (rank of $A$ and $\hat A$, eigenvalue signs by Descartes' rule, constant at the centre); agrees with
    /// <see cref="ConicSection.Classify"/>.
    /// </summary>
    public ConicType Classify() => ConicAnalysis.TypeOf(new QuadraticFormCore(QuadraticMatrix(), HalfLinear(), Constant, "conic"));

    /// <summary>
    /// Full principal-axis analysis: type, centre or vertex, axes, normal form, semi-axes, eccentricity, foci, directrices and
    /// asymptotes, always exact: irrational eigenvalues $\lambda_{1,2} = \tfrac12\bigl(a + c \pm \sqrt{(a - c)^2 + b^2}\bigr)$ are
    /// carried through the computation in the field $\mathbb{Q}(\sqrt d)$, $d = (a - c)^2 + b^2$. Reports the steps.
    /// </summary>
    public ConicAnalysis Analyze(EvaluationContext? context = null)
    {
        using var _ = Steps.Section("Principal-axis transformation of the conic");
        var core = new QuadraticFormCore(QuadraticMatrix(), HalfLinear(), Constant, "conic");
        return ConicAnalysis.Create(this, core, context ?? EvaluationContext.Empty);
    }
}

/// <summary>
/// Result of <see cref="GeneralConic.Analyze"/>. With the origin $\mathbf x_0$ (centre or vertex) and the orthonormal axes
/// $\mathbf u_1, \mathbf u_2$ the substitution $\mathbf x = \mathbf x_0 + X\mathbf u_1 + Y\mathbf u_2$ gives the normal form
/// $\lambda_1X^2 + \lambda_2Y^2 + k = 0$ or, for the parabola, $\lambda_1 X^2 = 2qY$. For ellipses the first axis is the major
/// axis, for hyperbolas the transverse axis, for parabolas the second axis points into the parabola.
/// </summary>
public sealed class ConicAnalysis
{
    private ConicAnalysis() { }

    /// <summary>The analysed conic.</summary>
    public GeneralConic Conic { get; private init; } = null!;
    /// <summary>The type.</summary>
    public ConicType Type { get; private init; }
    /// <summary>$\operatorname{tr}A$ of the original equation.</summary>
    public Rational Trace { get; private init; }
    /// <summary>$\delta = \det A$.</summary>
    public Rational Delta2 { get; private init; }
    /// <summary>$\Delta = \det\hat A$.</summary>
    public Rational Delta3 { get; private init; }
    /// <summary>True if the equation was multiplied by $-1$ to make the eigenvalues mostly positive.</summary>
    public bool Negated { get; private init; }
    /// <summary>The centre (exact); for parallel or double lines the point of the centre line closest to the origin; <c>null</c> for the parabola.</summary>
    public (Rational X, Rational Y)? Center { get; private init; }
    /// <summary>The vertex of a parabola (exact), otherwise <c>null</c>.</summary>
    public (Rational X, Rational Y)? Vertex { get; private init; }
    /// <summary>Eigenvalues $\lambda_1, \lambda_2$ in axis order.</summary>
    public ImmutableArray<Expression> Eigenvalues { get; private init; }
    /// <summary>Unit axes $\mathbf u_1, \mathbf u_2$ (exact; for irrational eigenvalues with denested square roots where possible).</summary>
    public ImmutableArray<(Expression X, Expression Y)> Axes { get; private init; }
    /// <summary>Orthogonal (not normalised) axis directions as rationals: exact for rational eigenvalues, otherwise rational
    /// approximations of <see cref="AxisVectors"/>.</summary>
    public ImmutableArray<(Rational X, Rational Y)> AxisDirections { get; private init; }
    /// <summary>Exact orthogonal (not normalised) eigenvectors $\mathbf v_1, \mathbf v_2$, components in $\mathbb{Q}(\sqrt d)$.</summary>
    public ImmutableArray<(Expression X, Expression Y)> AxisVectors { get; private init; }
    /// <summary>True if the whole analysis is exact (always for conics; also for irrational eigenvalues).</summary>
    public bool IsExact { get; private init; }
    /// <summary>True if the eigenvalues of $A$ are rational (then the rotation and the normal form have rational entries).</summary>
    public bool HasRationalEigenvalues { get; private init; }
    /// <summary>Normal form (zero on the curve) in the variables <c>X</c>, <c>Y</c>.</summary>
    public Expression NormalForm { get; private init; } = null!;
    /// <summary>Semi-major (transverse) axis $a$ of an ellipse/circle/hyperbola, otherwise <c>null</c>.</summary>
    public Expression? SemiMajorAxis { get; private init; }
    /// <summary>Semi-minor (conjugate) axis $b$, otherwise <c>null</c>.</summary>
    public Expression? SemiMinorAxis { get; private init; }
    /// <summary>Parabola parameter $p$ of $X^2 = 2pY$ (distance focus–directrix), otherwise <c>null</c>.</summary>
    public Expression? Parameter { get; private init; }
    /// <summary>Linear eccentricity $c$ (distance centre–focus) of ellipse and hyperbola.</summary>
    public Expression? LinearEccentricity { get; private init; }
    /// <summary>Numerical eccentricity $\varepsilon$: $0$ for the circle, $c/a \lt 1$ ellipse, $1$ parabola, $c/a \gt 1$ hyperbola.</summary>
    public Expression? Eccentricity { get; private init; }
    /// <summary>Foci in original coordinates (one for the parabola, two otherwise, the centre for the circle).</summary>
    public ImmutableArray<(Expression X, Expression Y)> Foci { get; private init; }
    /// <summary>Directrices in original coordinates (none for the circle).</summary>
    public ImmutableArray<ImplicitLine2D> Directrices { get; private init; }
    /// <summary>Asymptotes of a hyperbola (exact up to a square root of a rational), empty otherwise.</summary>
    public ImmutableArray<ImplicitLine2D> Asymptotes { get; private init; }

    /// <summary>Angle $\theta$ of the first axis with the $x$-axis, $\theta = \operatorname{atan2}(u_{1,y}, u_{1,x})$, as an expression.</summary>
    public Expression RotationAngle()
    {
        var (vx, vy) = AxisVectors[0];
        return Expression.Function("atan", (vy / vx).Simplify());
    }

    /// <summary>Original coordinates $\mathbf x_0 + X\mathbf u_1 + Y\mathbf u_2$ of principal-axis coordinates.</summary>
    public (Expression X, Expression Y) ToOriginal(Expression x, Expression y)
    {
        var (ox, oy) = Center ?? Vertex!.Value;
        return ((Expression.Constant(ox) + Axes[0].X * x + Axes[1].X * y).Simplify(),
                (Expression.Constant(oy) + Axes[0].Y * x + Axes[1].Y * y).Simplify());
    }

    /// <summary>
    /// The conic as a standard object in its principal-axis frame: <see cref="Circle2D"/>, <see cref="Ellipse2D"/> ($a \ge b$),
    /// <see cref="Hyperbola2D"/> or a vertical <see cref="Parabola2D"/> $X^2 = 2pY$; <c>null</c> for degenerate conics.
    /// </summary>
    public ConicSection? ToStandardForm()
    {
        var zero = Expression.Constant(Rational.Zero);
        return Type switch
        {
            ConicType.Circle => new Circle2D(zero, zero, SemiMajorAxis!),
            ConicType.Ellipse => new Ellipse2D(SemiMajorAxis!, SemiMinorAxis!, zero, zero),
            ConicType.Hyperbola => new Hyperbola2D(SemiMajorAxis!, SemiMinorAxis!, zero, zero),
            ConicType.Parabola => new Parabola2D(Parameter!, zero, zero, true),
            _ => null,
        };
    }

    internal static ConicType TypeOf(QuadraticFormCore core)
    {
        int neg = core.Negative;
        var k = core.CenterConstant;
        int alphaPos = k.IsNegative ? core.Positive : core.Negative;
        if (!core.HasCenter)
        {
            return ConicType.Parabola;
        }

        if (core.Rank == 2)
        {
            if (k.IsZero)
            {
                return neg == 0 ? ConicType.Point : ConicType.LinePair;
            }

            return alphaPos switch
            {
                2 => core.IsScalarMatrix() ? ConicType.Circle : ConicType.Ellipse,
                1 => ConicType.Hyperbola,
                _ => ConicType.Empty,
            };
        }
        if (k.IsZero)
        {
            return ConicType.DoubleLine;
        }

        return alphaPos == 1 ? ConicType.ParallelLines : ConicType.Empty;
    }

    internal static ConicAnalysis Create(GeneralConic conic, QuadraticFormCore core, EvaluationContext context)
    {
        var type = TypeOf(core);
        var (trace, d2, d3) = conic.Invariants();
        var axes = core.PrincipalAxes(context);
        var eig = axes.Select(a => a.Eigenvalue).ToImmutableArray();
        var units = axes.Select(a => QuadraticFormCore.Unit(a, context)).Select(u => (u[0], u[1])).ToImmutableArray();
        Expression K(Rational r) => Expression.Constant(r);
        var two = K(new Rational(2));
        Expression Xv = Expression.Variable("X"), Yv = Expression.Variable("Y");
        var (ox, oy) = (core.Origin[0], core.Origin[1]);

        Expression normal = eig[0] * Xv * Xv;
        if (core.Rank == 2)
        {
            normal = normal + eig[1] * Yv * Yv;
        }

        Expression? a = null, b = null, p = null, c = null, e = null;
        var foci = ImmutableArray.CreateBuilder<(Expression, Expression)>();
        var directrices = ImmutableArray.CreateBuilder<ImplicitLine2D>();
        var asymptotes = ImmutableArray.CreateBuilder<ImplicitLine2D>();
        var (u1x, u1y) = units[0];
        var (u2x, u2y) = units[1];

        if (core.HasCenter)
        {
            var k = core.CenterConstant;
            normal = normal + K(k);
            if (type is ConicType.Circle or ConicType.Ellipse or ConicType.Hyperbola && axes.All(x => x.Embedding is not null))
            {
                // exact in the field K of the eigenvalues (Q or Q(sqrt d); both eigenvalues lie in the same field):
                // a^2 = |k/λ1|, b^2 = |k/λ2|, c^2 = a^2 ∓ b^2
                var field = axes[0].Embedding!;
                var kk = field.Of(k);
                var a2 = field.Abs(kk / axes[0].Lambda);
                var b2 = field.Abs(kk / axes[1].Lambda);
                var c2 = type == ConicType.Hyperbola ? a2 + b2 : a2 - b2;
                a = field.Sqrt(a2);
                b = field.Sqrt(b2);
                c = field.Sqrt(c2);
                e = field.Sqrt(c2 / a2);
                Steps.AddFormula("Semi-axes and eccentricity",
                    $@"a^2 = \left|\frac{{k}}{{\lambda_1}}\right| = {field.ToLatex(a2)},\ b^2 = \left|\frac{{k}}{{\lambda_2}}\right| = {field.ToLatex(b2)},\ a = {a.ToLatex()},\ b = {b.ToLatex()},\ c = \sqrt{{a^2 {(type == ConicType.Hyperbola ? "+" : "-")} b^2}} = {c.ToLatex()},\ \varepsilon = \frac{{c}}{{a}} = {e.ToLatex()}",
                    "semi-axes");
                if (type == ConicType.Circle)
                {
                    foci.Add((K(ox), K(oy)));
                }
                else
                {
                    // with the eigenvector v of λ1 (u1 = v/|v|): F = x0 ± (c/|v|) v and the directrices
                    // u1·(x - x0) = ± a^2/c, i.e. v·x - v·x0 ∓ |v| a^2/c = 0
                    var v = axes[0].Vector!;
                    var n2 = field.Dot(v, v);
                    var scale = field.Sqrt(c2 / n2);
                    var dist = field.Sqrt(a2 * a2 * n2 / c2);
                    var vx = field.ToExpression(v[0]);
                    var vy = field.ToExpression(v[1]);
                    var vDotX0 = field.ToExpression(field.Of(ox) * v[0] + field.Of(oy) * v[1]);
                    foreach (var s in new[] { -1, 1 })
                    {
                        var sc = s < 0 ? -scale : scale;
                        foci.Add(((K(ox) + sc * vx).Simplify(), (K(oy) + sc * vy).Simplify()));
                        directrices.Add(new ImplicitLine2D(vx, vy, (-vDotX0 - (s < 0 ? -dist : dist)).Simplify()));
                    }
                    Steps.AddFormula("Foci and directrices from the eigenvector of the major (transverse) axis",
                        $@"\mathbf v_1 = \left({vx.ToLatex()}, {vy.ToLatex()}\right),\ F_{{1,2}} = \mathbf x_0 \pm \frac{{c}}{{\lVert\mathbf v_1\rVert}}\mathbf v_1,\ \frac{{c}}{{\lVert\mathbf v_1\rVert}} = {scale.ToLatex()},\ \mathbf v_1\cdot(\mathbf x - \mathbf x_0) = \pm\frac{{a^2\lVert\mathbf v_1\rVert}}{{c}} = \pm {dist.ToLatex()}",
                        "foci and directrices");
                }
                if (type == ConicType.Hyperbola)
                {
                    AddAsymptotes(conic, ox, oy, asymptotes);
                }
            }
        }
        else
        {
            // λ1 X^2 - 2q Y = 0, q = |b_ker|  =>  X^2 = 2pY with p = q/λ1
            var q = RationalLinear.SqrtOf(core.KernelSquared);
            normal = normal - two * q * Yv;
            p = (q / eig[0]).Simplify();
            e = K(Rational.One);
            var half = (p / two).Simplify();
            foci.Add(((K(ox) + half * u2x).Simplify(), (K(oy) + half * u2y).Simplify()));
            directrices.Add(new ImplicitLine2D(u2x, u2y, (-(u2x * K(ox) + u2y * K(oy)) + half).Simplify()));
            Steps.AddFormula("Parabola parameter, focus and directrix",
                $@"X^2 = 2pY,\ p = \frac{{\lVert\mathbf b_{{\ker}}\rVert}}{{\lambda_1}} = {p.ToLatex()},\ F = \mathbf x_V + \tfrac p2\mathbf u_2", "parabola");
        }
        normal = normal.Simplify();
        Steps.Add("Normal form in principal-axis coordinates X, Y", normal, "principal-axis transformation");
        Steps.Add($"Type: {type}");

        return new ConicAnalysis
        {
            Conic = conic,
            Type = type,
            Trace = trace,
            Delta2 = d2,
            Delta3 = d3,
            Negated = core.Negated,
            Center = core.HasCenter ? (ox, oy) : null,
            Vertex = core.HasCenter ? null : (ox, oy),
            Eigenvalues = eig,
            Axes = units,
            AxisDirections = [.. axes.Select(x => (x.Direction[0], x.Direction[1]))],
            AxisVectors = [.. axes.Select(x => x.VectorExpressions()).Select(v => (v[0], v[1]))],
            IsExact = axes.All(x => x.IsExact),
            HasRationalEigenvalues = axes.All(x => x.IsRational),
            NormalForm = normal,
            SemiMajorAxis = a,
            SemiMinorAxis = b,
            Parameter = p,
            LinearEccentricity = c,
            Eccentricity = type == ConicType.Circle ? K(Rational.Zero) : e,
            Foci = foci.ToImmutable(),
            Directrices = directrices.ToImmutable(),
            Asymptotes = asymptotes.ToImmutable(),
        };
    }

    /// <summary>
    /// Asymptotes through the centre: the quadratic part $a\,u^2 + b\,uv + c\,v^2 = 0$ ($u = x - x_0$, $v = y - y_0$) factors into
    /// two lines; with $D = b^2 - 4ac \gt 0$ the slopes are $m = (-b \pm \sqrt D)/(2c)$ (for $c = 0$: $u = 0$ and $a u + b v = 0$).
    /// </summary>
    private static void AddAsymptotes(GeneralConic q, Rational x0, Rational y0, ImmutableArray<ImplicitLine2D>.Builder result)
    {
        Expression K(Rational r) => Expression.Constant(r);
        var disc = q.XY * q.XY - 4 * q.XX * q.YY;
        var root = RationalLinear.SqrtOf(disc);
        if (q.YY.IsZero)
        {
            // u (a u + b v) = 0
            result.Add(new ImplicitLine2D(Rational.One, Rational.Zero, -x0));
            result.Add(new ImplicitLine2D(q.XX, q.XY, -(q.XX * x0 + q.XY * y0)));
        }
        else
        {
            foreach (var s in new[] { -1, 1 })
            {
                // v = m u  <=>  m x - y + (y0 - m x0) = 0
                var m = ((K(-q.XY) + (s < 0 ? -root : root)) / K(2 * q.YY)).Simplify();
                result.Add(new ImplicitLine2D(m, K(Rational.NegativeOne), (K(y0) - m * K(x0)).Simplify()));
            }
        }
        Steps.AddFormula("Asymptotes: factor the quadratic part at the centre",
            $@"D = b^2 - 4ac = {LatexFormatter.Format(disc)}", "asymptotes");
    }
}
