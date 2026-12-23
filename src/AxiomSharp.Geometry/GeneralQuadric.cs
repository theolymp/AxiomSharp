namespace AxiomSharp.Geometry;

/// <summary>Plane $A x + B y + C z + D = 0$ with rational coefficients (for example a tangent plane).</summary>
public sealed record ImplicitPlane3D(Rational A, Rational B, Rational C, Rational D)
{
    /// <summary>Value $A x + B y + C z + D$ (zero on the plane).</summary>
    public Rational Evaluate(Rational x, Rational y, Rational z) => A * x + B * y + C * z + D;

    /// <summary>True if the point lies on the plane (exact).</summary>
    public bool Contains(Rational x, Rational y, Rational z) => Evaluate(x, y, z).IsZero;
}

/// <summary>
/// General quadric
/// $a_{xx}x^2 + a_{yy}y^2 + a_{zz}z^2 + a_{xy}xy + a_{xz}xz + a_{yz}yz + b_x x + b_y y + b_z z + c = 0$
/// with rational coefficients, in any position and orientation. In matrix form
/// $Q(\mathbf x) = \mathbf x^{\mathsf T} A\mathbf x + 2\mathbf b^{\mathsf T}\mathbf x + c$ with the symmetric matrix
/// $A = \begin{pmatrix} a_{xx} &amp; a_{xy}/2 &amp; a_{xz}/2\\ a_{xy}/2 &amp; a_{yy} &amp; a_{yz}/2\\ a_{xz}/2 &amp; a_{yz}/2 &amp; a_{zz}\end{pmatrix}$
/// and $\mathbf b = \tfrac12(b_x, b_y, b_z)$.
/// </summary>
public sealed record GeneralQuadric(
    Rational XX, Rational YY, Rational ZZ, Rational XY, Rational XZ, Rational YZ,
    Rational X, Rational Y, Rational Z, Rational Constant)
{
    /// <summary>
    /// Reads the coefficients from a polynomial expression of degree at most two in <paramref name="x"/>, <paramref name="y"/>,
    /// <paramref name="z"/> (for example <c>x*x + 2*x*y - 4*z + 1</c>). The coefficients are obtained exactly from the values at
    /// the points $0$, $\pm\mathbf e_i$ and $\mathbf e_i + \mathbf e_j$; three further points check that the expression really is
    /// of degree two (an <see cref="ArgumentException"/> otherwise).
    /// </summary>
    public static GeneralQuadric FromExpression(Expression polynomial, Expression x, Expression y, Expression z, EvaluationContext? context = null)
    {
        var names = new[] { Name(x), Name(y), Name(z) };
        var ctx = context ?? EvaluationContext.Empty;
        Rational Q(Rational a, Rational b, Rational c) => polynomial.Evaluate(ctx.With(names[0], a).With(names[1], b).With(names[2], c));
        Rational o = Rational.Zero, one = Rational.One, m = Rational.NegativeOne;
        var c0 = Q(o, o, o);
        Rational[] p = [Q(one, o, o), Q(o, one, o), Q(o, o, one)];
        Rational[] q = [Q(m, o, o), Q(o, m, o), Q(o, o, m)];
        var sq = new Rational[3];
        var lin = new Rational[3];
        for (int i = 0; i < 3; i++) { sq[i] = (p[i] + q[i]) / 2 - c0; lin[i] = (p[i] - q[i]) / 2; }
        Rational Mixed(Rational v, int i, int j) => v - sq[i] - sq[j] - lin[i] - lin[j] - c0;
        var result = new GeneralQuadric(sq[0], sq[1], sq[2],
            Mixed(Q(one, one, o), 0, 1), Mixed(Q(one, o, one), 0, 2), Mixed(Q(o, one, one), 1, 2),
            lin[0], lin[1], lin[2], c0);
        foreach (var (a, b, c) in new[] { (new Rational(2), new Rational(3), new Rational(5)), (new Rational(-3), new Rational(7), new Rational(1, 2)), (new Rational(5, 3), new Rational(-2), new Rational(11)) })
        {
            if (Q(a, b, c) != result.Evaluate(a, b, c))
            {
                throw new ArgumentException("The expression is not a polynomial of degree at most two in the given variables.", nameof(polynomial));
            }
        }

        return result;
    }

    internal static string Name(Expression v) => v is VariableExpression ve ? ve.Name : throw new ArgumentException("Expected a variable.", nameof(v));

    /// <summary>The symmetric $3\times3$ matrix $A$ of the quadratic part (a new array).</summary>
    public Rational[,] QuadraticMatrix() => new Rational[,]
    {
        { XX, XY / 2, XZ / 2 },
        { XY / 2, YY, YZ / 2 },
        { XZ / 2, YZ / 2, ZZ },
    };

    /// <summary>The vector $\mathbf b = \tfrac12(b_x, b_y, b_z)$ of the linear part.</summary>
    public Rational[] HalfLinear() => [X / 2, Y / 2, Z / 2];

    /// <summary>The symmetric $4\times4$ extended matrix $\hat A = \begin{pmatrix} A &amp; \mathbf b\\ \mathbf b^{\mathsf T} &amp; c\end{pmatrix}$.</summary>
    public Rational[,] ExtendedMatrix() => QuadraticFormCore.Extended(QuadraticMatrix(), HalfLinear(), Constant);

    /// <summary>Value of the defining polynomial at a point (zero on the surface).</summary>
    public Rational Evaluate(Rational x, Rational y, Rational z)
        => XX * x * x + YY * y * y + ZZ * z * z + XY * x * y + XZ * x * z + YZ * y * z + X * x + Y * y + Z * z + Constant;

    /// <summary>True if the point lies on the surface (exact).</summary>
    public bool Contains(Rational x, Rational y, Rational z) => Evaluate(x, y, z).IsZero;

    /// <summary>The defining polynomial as an expression in the given variables.</summary>
    public Expression ToExpression(Expression x, Expression y, Expression z)
    {
        Expression K(Rational r) => Expression.Constant(r);
        return (K(XX) * x * x + K(YY) * y * y + K(ZZ) * z * z + K(XY) * x * y + K(XZ) * x * z + K(YZ) * y * z
                + K(X) * x + K(Y) * y + K(Z) * z + K(Constant)).Simplify();
    }

    /// <summary>
    /// The invariants under rotations and translations: $I_1 = \operatorname{tr} A$, $I_2$ = sum of the principal $2\times2$ minors
    /// of $A$, $I_3 = \det A$ and $I_4 = \det\hat A$.
    /// </summary>
    public (Rational I1, Rational I2, Rational I3, Rational I4) Invariants()
    {
        var a = QuadraticMatrix();
        return (QuadraticFormCore.PrincipalMinorSum(a, 1), QuadraticFormCore.PrincipalMinorSum(a, 2),
                RationalLinear.Det(a), RationalLinear.Det(ExtendedMatrix()));
    }

    /// <summary>
    /// Tangent plane at a point of the surface: $(A\mathbf p + \mathbf b)\cdot\mathbf x + \mathbf b\cdot\mathbf p + c = 0$
    /// (the polar plane of $\mathbf p$), exact. Throws if the point is not on the surface or is a singular point
    /// (gradient zero, e.g. the apex of a cone).
    /// </summary>
    public ImplicitPlane3D TangentPlane(Rational px, Rational py, Rational pz)
    {
        if (!Contains(px, py, pz))
        {
            throw new ArgumentException("The point does not lie on the quadric.");
        }

        Rational[] p = [px, py, pz];
        var b = HalfLinear();
        var n = RationalLinear.MulVec(QuadraticMatrix(), p).Select((v, i) => v + b[i]).ToArray();
        if (RationalLinear.IsZero(n))
        {
            throw new ArgumentException("The point is a singular point of the quadric; there is no tangent plane.");
        }

        var d = RationalLinear.Dot(b, p) + Constant;
        Steps.AddFormula("Tangent plane (polar plane of the point)",
            $@"{LatexFormatter.Format(n[0])}x + {LatexFormatter.Format(n[1])}y + {LatexFormatter.Format(n[2])}z + {LatexFormatter.Format(d)} = 0", "polar plane");
        return new ImplicitPlane3D(n[0], n[1], n[2], d);
    }

    /// <summary>
    /// Exact classification from the ranks of $A$ and $\hat A$, the signs of the eigenvalues of $A$ (Descartes' rule on the
    /// characteristic polynomial, exact because all eigenvalues of a symmetric matrix are real) and the constant after moving the
    /// centre to the origin. No eigenvalue is computed.
    /// </summary>
    public QuadricType Classify()
    {
        var core = new QuadraticFormCore(QuadraticMatrix(), HalfLinear(), Constant, "quadric");
        return QuadricAnalysis.TypeOf(core);
    }

    /// <summary>
    /// Full principal-axis analysis: type, centre or vertex, principal axes (rotation), eigenvalues, normal form and semi-axes, exact
    /// in every case: rational eigenvalues stay rational, the roots of a quadratic factor of $\det(\lambda I - A)$ are computed in
    /// $\mathbb{Q}(\sqrt d)$, and a root of an irreducible cubic in $\mathbb{Q}(\theta)$ and mapped to its trigonometric closed form.
    /// Reports the steps.
    /// </summary>
    public QuadricAnalysis Analyze(EvaluationContext? context = null)
    {
        using var _ = Steps.Section("Principal-axis transformation of the quadric");
        var core = new QuadraticFormCore(QuadraticMatrix(), HalfLinear(), Constant, "quadric");
        return QuadricAnalysis.Create(this, core, context ?? EvaluationContext.Empty);
    }
}

/// <summary>
/// Result of <see cref="GeneralQuadric.Analyze"/>. With the origin $\mathbf x_0$ (centre or vertex) and the orthonormal principal
/// axes $\mathbf u_1, \mathbf u_2, \mathbf u_3$ (columns of the rotation $R$, $\det R = 1$) the substitution
/// $\mathbf x = \mathbf x_0 + R\,(X, Y, Z)^{\mathsf T}$ turns the equation into the normal form
/// $\lambda_1 X^2 + \lambda_2 Y^2 + \lambda_3 Z^2 + k = 0$ (central quadrics and cylinders) or
/// $\lambda_1 X^2 + \lambda_2 Y^2 = 2pZ$ (paraboloids, $\lambda_2 = 0$ for the parabolic cylinder), possibly after multiplying the
/// equation by $-1$ (<see cref="Negated"/>).
/// </summary>
public sealed class QuadricAnalysis
{
    private QuadricAnalysis() { }

    /// <summary>The analysed quadric.</summary>
    public GeneralQuadric Quadric { get; private init; } = null!;
    /// <summary>The type of the surface.</summary>
    public QuadricType Type { get; private init; }
    /// <summary>$I_1 = \operatorname{tr}A$ of the original equation.</summary>
    public Rational I1 { get; private init; }
    /// <summary>$I_2$, the sum of the principal $2\times2$ minors of $A$.</summary>
    public Rational I2 { get; private init; }
    /// <summary>$I_3 = \det A$.</summary>
    public Rational I3 { get; private init; }
    /// <summary>$I_4 = \det\hat A$.</summary>
    public Rational I4 { get; private init; }
    /// <summary>Rank of $A$.</summary>
    public int Rank { get; private init; }
    /// <summary>Rank of $\hat A$.</summary>
    public int ExtendedRank { get; private init; }
    /// <summary>True if the equation was multiplied by $-1$ (more negative than positive eigenvalues).</summary>
    public bool Negated { get; private init; }
    /// <summary>The centre (exact); for cylinders and plane pairs the point of the centre line/plane closest to the origin. <c>null</c> for paraboloids.</summary>
    public ImmutableArray<Rational>? Center { get; private init; }
    /// <summary>The vertex of a paraboloid or parabolic cylinder (exact), otherwise <c>null</c>.</summary>
    public ImmutableArray<Rational>? Vertex { get; private init; }
    /// <summary>Origin $\mathbf x_0$ of the principal-axis frame (centre or vertex).</summary>
    public ImmutableArray<Rational> Origin { get; private init; }
    /// <summary>Eigenvalues $\lambda_1, \lambda_2, \lambda_3$ in the order of the axes (of the possibly negated equation).</summary>
    public ImmutableArray<Expression> Eigenvalues { get; private init; }
    /// <summary>Orthogonal (not normalised) directions of the axes as rationals: exact for rational eigenvalues, otherwise rational
    /// approximations of <see cref="AxisVectors"/>.</summary>
    public ImmutableArray<ImmutableArray<Rational>> AxisDirections { get; private init; }
    /// <summary>Exact orthogonal (not normalised) eigenvectors, components in the field of the eigenvalue.</summary>
    public ImmutableArray<ImmutableArray<Expression>> AxisVectors { get; private init; }
    /// <summary>Unit axes $\mathbf u_i$ (columns of $R$).</summary>
    public ImmutableArray<ImmutableArray<Expression>> Axes { get; private init; }
    /// <summary>True if the whole transformation is exact (eigenvalues rational, in $\mathbb{Q}(\sqrt d)$ or closed-form cubic roots).</summary>
    public bool IsExact { get; private init; }
    /// <summary>True if all eigenvalues are rational (then <see cref="Rotation"/> has entries in $\mathbb{Q}$ or with rational radicands).</summary>
    public bool HasRationalEigenvalues { get; private init; }
    /// <summary>Constant $k = Q(\mathbf x_0)$ of the normal form (central quadrics and cylinders), otherwise <c>null</c>.</summary>
    public Rational? ConstantTerm { get; private init; }
    /// <summary>Parameter $p = \lVert\mathbf b_{\ker}\rVert$ of the normal form $\lambda_1X^2 + \lambda_2Y^2 = 2pZ$, otherwise <c>null</c>.</summary>
    public Expression? Parameter { get; private init; }
    /// <summary>The normal form (an expression that is zero on the surface) in the variables <c>X</c>, <c>Y</c>, <c>Z</c>.</summary>
    public Expression NormalForm { get; private init; } = null!;
    /// <summary>
    /// Semi-axes: $\sqrt{\lvert k/\lambda_i\rvert}$ for central quadrics and cylinders with $k \ne 0$ (non-zero eigenvalues only),
    /// $\sqrt{2p/\lvert\lambda_i\rvert}$ for paraboloids ($Z = \pm X^2/a^2 \pm Y^2/b^2$); empty otherwise.
    /// </summary>
    public ImmutableArray<Expression> SemiAxes { get; private init; }

    /// <summary>The rotation $R$ (columns are the unit axes).</summary>
    public Expression[,] Rotation()
    {
        var r = new Expression[3, 3];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                r[i, j] = Axes[j][i];
            }
        }

        return r;
    }

    /// <summary>Original coordinates $\mathbf x = \mathbf x_0 + R\,(X, Y, Z)^{\mathsf T}$ of principal-axis coordinates.</summary>
    public (Expression X, Expression Y, Expression Z) ToOriginal(Expression x, Expression y, Expression z)
    {
        Expression C(int i) => (Expression.Constant(Origin[i]) + Axes[0][i] * x + Axes[1][i] * y + Axes[2][i] * z).Simplify();
        return (C(0), C(1), C(2));
    }

    /// <summary>
    /// The surface as a <see cref="QuadricSurface"/> (rational coefficients) in its principal-axis frame, or <c>null</c> if the surface
    /// is degenerate or a coefficient of the normal form is irrational (eigenvalues in $\mathbb{Q}(\sqrt d)$ or $\mathbb{Q}(\theta)$,
    /// or an irrational $p$); the exact normal form is then <see cref="NormalForm"/> with <see cref="Eigenvalues"/>.
    /// </summary>
    public QuadricSurface? ToPrincipalAxisForm()
    {
        if (!HasRationalEigenvalues)
        {
            return null;
        }

        Rational L(int i) => ((ConstantExpression)Eigenvalues[i]).Value;
        if (ConstantTerm is { } k)
        {
            return new QuadricSurface(L(0), L(1), L(2), k);
        }

        if (Parameter?.Simplify() is ConstantExpression p)
        {
            return QuadricSurface.Paraboloid(L(0) / (2 * p.Value), L(1) / (2 * p.Value));
        }

        return null;
    }

    internal static QuadricType TypeOf(QuadraticFormCore core)
    {
        int r = core.Rank, pos = core.Positive, neg = core.Negative;
        var k = core.CenterConstant;
        // number of positive coefficients of sum alpha_i X^2 = 1 with alpha = -lambda/k
        int alphaPos = k.IsNegative ? pos : neg;
        if (!core.HasCenter)
        {
            return r == 2 ? (neg == 0 ? QuadricType.EllipticParaboloid : QuadricType.HyperbolicParaboloid) : QuadricType.ParabolicCylinder;
        }

        switch (r)
        {
            case 3:
                if (k.IsZero)
                {
                    return neg == 0 ? QuadricType.Point : QuadricType.EllipticCone;
                }

                return alphaPos switch
                {
                    3 => core.IsScalarMatrix() ? QuadricType.Sphere : QuadricType.Ellipsoid,
                    2 => QuadricType.HyperboloidOneSheet,
                    1 => QuadricType.HyperboloidTwoSheets,
                    _ => QuadricType.Empty,
                };
            case 2:
                if (k.IsZero)
                {
                    return neg == 0 ? QuadricType.Line : QuadricType.IntersectingPlanes;
                }

                return alphaPos switch { 2 => QuadricType.EllipticCylinder, 1 => QuadricType.HyperbolicCylinder, _ => QuadricType.Empty };
            default:
                if (k.IsZero)
                {
                    return QuadricType.CoincidentPlanes;
                }

                return alphaPos == 1 ? QuadricType.ParallelPlanes : QuadricType.Empty;
        }
    }

    internal static QuadricAnalysis Create(GeneralQuadric q, QuadraticFormCore core, EvaluationContext context)
    {
        var type = TypeOf(core);
        var (i1, i2, i3, i4) = q.Invariants();
        var axes = core.PrincipalAxes(context);
        var eig = axes.Select(a => a.Eigenvalue).ToImmutableArray();
        var units = axes.Select(a => QuadraticFormCore.Unit(a, context)).ToImmutableArray();
        bool exact = axes.All(a => a.IsExact);
        var X = new[] { Expression.Variable("X"), Expression.Variable("Y"), Expression.Variable("Z") };

        Expression normal = Expression.Constant(Rational.Zero);
        for (int i = 0; i < 3; i++)
        {
            if (!(axes[i].IsRational && axes[i].Approx.IsZero))
            {
                normal = normal + eig[i] * X[i] * X[i];
            }
        }

        Rational? constant = null;
        Expression? p = null;
        var semi = ImmutableArray.CreateBuilder<Expression>();
        if (core.HasCenter)
        {
            constant = core.CenterConstant;
            normal = normal + Expression.Constant(core.CenterConstant);
            if (!core.CenterConstant.IsZero && type is not QuadricType.Empty)
            {
                for (int i = 0; i < core.Rank; i++)
                {
                    if (axes[i].Embedding is { } field)
                    {
                        // |k/λ| in the field of λ, then the (denested) root
                        semi.Add(field.Sqrt(field.Abs(field.Of(core.CenterConstant) / axes[i].Lambda)));
                        continue;
                    }
                    var ratio = Expression.Constant(core.CenterConstant) / eig[i];
                    semi.Add(RationalLinear.SqrtOf(axes[i].Approx * core.CenterConstant < 0 ? -ratio : ratio));
                }
            }
        }
        else
        {
            p = RationalLinear.SqrtOf(core.KernelSquared);
            normal = normal - Expression.Constant(new Rational(2)) * p * X[2];
            var pValue = RationalMath.Sqrt(core.KernelSquared);
            bool pRational = pValue * pValue == core.KernelSquared;
            for (int i = 0; i < core.Rank; i++)
            {
                if (pRational && axes[i].Embedding is { } field)
                {
                    semi.Add(field.Sqrt(field.Abs(field.Of(2 * pValue) / axes[i].Lambda)));
                    continue;
                }
                var ratio = Expression.Constant(new Rational(2)) * p / eig[i];
                semi.Add(RationalLinear.SqrtOf(axes[i].Approx.IsNegative ? -ratio : ratio));
            }
        }
        normal = normal.Simplify();

        Steps.Add("Normal form in principal-axis coordinates X, Y, Z", normal, "principal-axis transformation");
        Steps.Add($"Type: {type}");

        return new QuadricAnalysis
        {
            Quadric = q,
            Type = type,
            I1 = i1,
            I2 = i2,
            I3 = i3,
            I4 = i4,
            Rank = core.Rank,
            ExtendedRank = core.ExtendedRank,
            Negated = core.Negated,
            Center = core.HasCenter ? [.. core.Origin] : null,
            Vertex = core.HasCenter ? null : [.. core.Origin],
            Origin = [.. core.Origin],
            Eigenvalues = eig,
            AxisDirections = [.. axes.Select(a => a.Direction.ToImmutableArray())],
            AxisVectors = [.. axes.Select(a => a.VectorExpressions())],
            HasRationalEigenvalues = axes.All(a => a.IsRational),
            Axes = units,
            IsExact = exact,
            ConstantTerm = constant,
            Parameter = p,
            NormalForm = normal,
            SemiAxes = semi.ToImmutable(),
        };
    }
}
