using System.Collections.ObjectModel;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// An (orthogonal) curvilinear coordinate system in the plane or in space, defined by the map
/// $(u_1,\dots,u_n)\mapsto \mathbf{r}(u) = (x(u), y(u)[, z(u)])$ to Cartesian coordinates.
/// </summary>
/// <remarks>
/// <para>From the map the class derives symbolically</para>
/// <list type="bullet">
/// <item>the Jacobian matrix $J_{ij} = \partial x_i/\partial u_j$ and its determinant,</item>
/// <item>the metric tensor $g_{ij} = \frac{\partial\mathbf r}{\partial u_i}\cdot\frac{\partial\mathbf r}{\partial u_j} = (J^{T}J)_{ij}$,</item>
/// <item>the scale (Lamé) factors $h_i = \sqrt{g_{ii}} = \left|\partial\mathbf r/\partial u_i\right|$ and the unit vectors
/// $\mathbf e_i = \frac{1}{h_i}\,\partial\mathbf r/\partial u_i$.</item>
/// </list>
/// <para>The system is orthogonal when $g_{ij}=0$ for $i\ne j$. For orthogonal systems, with
/// $H = h_1h_2h_3$ (in the plane $H=h_1h_2$) and the field components $a_i$ taken in the local orthonormal basis $\mathbf e_i$,</para>
/// <para>$\nabla f = \sum_i \frac{1}{h_i}\frac{\partial f}{\partial u_i}\,\mathbf e_i$,
/// $\nabla\cdot\mathbf a = \frac{1}{H}\sum_i \frac{\partial}{\partial u_i}\Bigl(\frac{H}{h_i}\,a_i\Bigr)$,
/// $\Delta f = \frac{1}{H}\sum_i \frac{\partial}{\partial u_i}\Bigl(\frac{H}{h_i^{2}}\frac{\partial f}{\partial u_i}\Bigr)$ and
/// $(\nabla\times\mathbf a)_1 = \frac{1}{h_2h_3}\Bigl(\frac{\partial (h_3a_3)}{\partial u_2}-\frac{\partial (h_2a_2)}{\partial u_3}\Bigr)$ (cyclic).</para>
/// <para>All results are brought into a normal form (rational functions in the coordinates, $\pi$, $\sin$, $\cos$ and roots,
/// with $\sin^2+\cos^2=1$ applied). A scale factor $\sqrt{g_{ii}}$ is simplified when $g_{ii}$ is a single term
/// $c\,\prod a_k^{2m_k}$; the root is then taken as $\sqrt c\prod a_k^{m_k}$, which is correct in the standard domain of the
/// predefined systems ($r,\rho &gt; 0$, $0 &lt; \theta &lt; \pi$). Pass the scale factors explicitly for other domains.</para>
/// </remarks>
public sealed class CoordinateSystem
{
    private readonly Lazy<Expression[,]> _jacobian;
    private readonly Lazy<Expression[,]> _metric;
    private readonly Lazy<Expression[]> _scale;
    private readonly Lazy<Expression> _determinant;
    private readonly Lazy<Vector[]> _unit;
    private readonly Lazy<Expression[,]> _inverseMetric;
    private readonly Lazy<Expression[,,]> _christoffel;
    private readonly Func<Rational[], EvaluationContext, Rational[]>? _fromCartesian;

    /// <summary>
    /// Creates a coordinate system from the map to Cartesian coordinates.
    /// </summary>
    /// <param name="name">Display name.</param>
    /// <param name="coordinates">The curvilinear coordinates $u_1,\dots,u_n$ ($n = 2$ or $3$).</param>
    /// <param name="toCartesian">$x(u), y(u)[, z(u)]$; same length as <paramref name="coordinates"/>.</param>
    /// <param name="scaleFactors">Optional explicit scale factors $h_i$ (otherwise derived as $\sqrt{g_{ii}}$).</param>
    /// <param name="fromCartesian">Optional inverse map for points (used by <see cref="FromCartesianPoint"/>).</param>
    /// <param name="cartesianVariables">Names of the Cartesian variables (default $x, y[, z]$).</param>
    public CoordinateSystem(string name, IReadOnlyList<VariableExpression> coordinates, IReadOnlyList<Expression> toCartesian,
        IReadOnlyList<Expression>? scaleFactors = null, Func<Rational[], EvaluationContext, Rational[]>? fromCartesian = null,
        IReadOnlyList<VariableExpression>? cartesianVariables = null)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        ArgumentNullException.ThrowIfNull(toCartesian);
        if (coordinates.Count is < 2 or > 3)
        {
            throw new ArgumentException("Two or three coordinates are required.", nameof(coordinates));
        }

        if (toCartesian.Count != coordinates.Count)
        {
            throw new ArgumentException("The map needs one Cartesian component per coordinate.", nameof(toCartesian));
        }

        if (scaleFactors is not null && scaleFactors.Count != coordinates.Count)
        {
            throw new ArgumentException("One scale factor per coordinate is required.", nameof(scaleFactors));
        }

        Name = name;
        Coordinates = [.. coordinates];
        ToCartesianMap = [.. toCartesian];
        CartesianVariables = cartesianVariables is null
            ? [.. new[] { "x", "y", "z" }.Take(coordinates.Count).Select(n => new VariableExpression(n))]
            : [.. cartesianVariables];
        _fromCartesian = fromCartesian;
        int n = Dimension;
        _jacobian = new(() =>
        {
            var j = new Expression[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < n; k++)
                {
                    j[i, k] = Simplify(D(ToCartesianMap[i], Coordinates[k]));
                }
            }

            return j;
        });
        _metric = new(() =>
        {
            var j = _jacobian.Value;
            var g = new Expression[n, n];
            for (int a = 0; a < n; a++)
            {
                for (int b = 0; b < n; b++)
                {
                    Expression s = Expression.Constant(Rational.Zero);
                    for (int i = 0; i < n; i++)
                    {
                        s += j[i, a] * j[i, b];
                    }

                    g[a, b] = Simplify(s);
                }
            }

            return g;
        });
        _scale = new(() => scaleFactors is not null
            ? [.. scaleFactors.Select(Simplify)]
            : [.. Enumerable.Range(0, n).Select(i =>
                ScaleFactor(_metric.Value[i, i]))]);
        _determinant = new(() =>
        {
            var j = _jacobian.Value;
            var det = n == 2
                ? j[0, 0] * j[1, 1] - j[0, 1] * j[1, 0]
                : j[0, 0] * (j[1, 1] * j[2, 2] - j[1, 2] * j[2, 1])
                  - j[0, 1] * (j[1, 0] * j[2, 2] - j[1, 2] * j[2, 0])
                  + j[0, 2] * (j[1, 0] * j[2, 1] - j[1, 1] * j[2, 0]);
            return Simplify(det);
        });
        _inverseMetric = new(() => Inverse(_metric.Value, MetricDeterminant));
        _christoffel = new(() =>
        {
            var g = _metric.Value;
            var gi = _inverseMetric.Value;
            var dg = new Expression[n, n, n];   // dg[l, i, j] = ∂_l g_ij
            for (int l = 0; l < n; l++)
            {
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        dg[l, i, j] = D(g[i, j], Coordinates[l]);
                    }
                }
            }

            var gamma = new Expression[n, n, n];
            for (int k = 0; k < n; k++)
            {
                for (int i = 0; i < n; i++)
                {
                    for (int j = i; j < n; j++)
                    {
                        Expression s = Expression.Constant(Rational.Zero);
                        for (int l = 0; l < n; l++)
                        {
                            s += gi[k, l] * (dg[i, j, l] + dg[j, i, l] - dg[l, i, j]);
                        }

                        gamma[k, i, j] = gamma[k, j, i] = Simplify(s / 2);
                    }
                }
            }

            return gamma;
        });
        _unit = new(() =>
        {
            var j = _jacobian.Value;
            var h = _scale.Value;
            return [.. Enumerable.Range(0, n).Select(k =>
                new Vector([.. Enumerable.Range(0, n).Select(i => Simplify(j[i, k] / h[k]))]))];
        });
    }

    /// <summary>Display name of the system.</summary>
    public string Name { get; }

    /// <summary>Number of coordinates (2 or 3).</summary>
    public int Dimension => Coordinates.Length;

    /// <summary>The curvilinear coordinates $u_1,\dots,u_n$.</summary>
    public ImmutableArray<VariableExpression> Coordinates { get; }

    /// <summary>The Cartesian variables $x, y[, z]$ used by <see cref="FromCartesianField"/> and <see cref="FromCartesianComponents"/>.</summary>
    public ImmutableArray<VariableExpression> CartesianVariables { get; }

    /// <summary>The map $x(u), y(u)[, z(u)]$.</summary>
    public ImmutableArray<Expression> ToCartesianMap { get; }

    /// <summary>Jacobian matrix $J_{ij} = \partial x_i/\partial u_j$.</summary>
    public Matrix Jacobian => new(_jacobian.Value);

    /// <summary>Jacobian determinant $\det J$ (positive for the predefined systems in their standard domain).</summary>
    public Expression JacobianDeterminant => _determinant.Value;

    /// <summary>Metric tensor $g_{ij} = (J^{T}J)_{ij}$.</summary>
    public Matrix MetricTensor => new(_metric.Value);

    /// <summary>True when the metric tensor is diagonal ($g_{ij}=0$ for $i\ne j$), decided exactly by the normal form.</summary>
    public bool IsOrthogonal
    {
        get
        {
            var g = _metric.Value;
            for (int i = 0; i < Dimension; i++)
            {
                for (int k = i + 1; k < Dimension; k++)
                {
                    if (!TrigRationalNormalizer.IsZero(g[i, k]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    // √g: the root of a single term, with the sign that follows from the declared domains of the coordinates. Coordinates without a
    // declared domain are taken from the standard one (r > 0, 0 < θ < π).
    private static Expression ScaleFactor(Expression g)
    {
        if (TrigRationalNormalizer.MonomialSquareRoot(g) is not { } root)
        {
            return Simplify(Assumptions.Refine(Expression.Sqrt(g)));
        }

        if (root.GetSymbols().All(s => Assumptions.DomainOf(s).IsDynamic) || Assumptions.IsNonNegative(root))
        {
            return root;
        }

        if (Assumptions.IsNonPositive(root))
        {
            return Simplify(-root);
        }

        return Assumptions.IsReal(root) ? Assumptions.Refine(Expression.Abs(root)) : root;
    }

    /// <summary>Scale (Lamé) factors $h_i = \sqrt{g_{ii}}$.</summary>
    public ReadOnlyCollection<Expression> ScaleFactors => Array.AsReadOnly(_scale.Value);

    /// <summary>Unit vectors $\mathbf e_i = \frac{1}{h_i}\partial\mathbf r/\partial u_i$ in Cartesian components, as functions of $u$.</summary>
    public ReadOnlyCollection<Vector> UnitVectors => Array.AsReadOnly(_unit.Value);

    /// <summary>Volume element factor $dV = h_1h_2h_3\,du_1du_2du_3$ (in the plane: area element $dA = h_1h_2\,du_1du_2$); for a
    /// non-orthogonal system $\sqrt g = \det J$ (positive for an orientation-preserving map).</summary>
    public Expression VolumeElement
    {
        get
        {
            if (!IsOrthogonal)
            {
                return _determinant.Value;
            }

            return Simplify(_scale.Value.Aggregate((Expression)Expression.Constant(Rational.One), (a, h) => a * h));
        }
    }

    /// <summary>
    /// Surface element factor of the coordinate surface $u_i = \text{const}$: $dS = h_jh_k\,du_j\,du_k$ (3D only;
    /// <paramref name="i"/> is zero-based); for a non-orthogonal system $\sqrt{g_{jj}g_{kk} - g_{jk}^2}$.
    /// </summary>
    public Expression SurfaceElement(int i)
    {
        if (Dimension != 3)
        {
            throw new InvalidOperationException("Surface elements exist in three dimensions only.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(i);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(i, 2);
        if (!IsOrthogonal)
        {
            var g = _metric.Value;
            int j = (i + 1) % 3, k = (i + 2) % 3;
            var gram = Simplify(g[j, j] * g[k, k] - g[j, k] * g[j, k]);
            return ScaleFactor(gram);
        }
        var h = _scale.Value;
        return Simplify(h[(i + 1) % 3] * h[(i + 2) % 3]);
    }

    /// <summary>
    /// Squared line element $ds^2 = \sum_{i,j} g_{ij}\,du_i\,du_j$; the differentials are variables named
    /// <c>d</c> + coordinate name (e.g. <c>dr</c>, <c>dtheta</c>).
    /// </summary>
    public Expression LineElementSquared
    {
        get
        {
            var g = _metric.Value;
            Expression s = Expression.Constant(Rational.Zero);
            for (int i = 0; i < Dimension; i++)
            {
                for (int k = 0; k < Dimension; k++)
                {
                    s += g[i, k] * Expression.Variable("d" + Coordinates[i].Name) * Expression.Variable("d" + Coordinates[k].Name);
                }
            }

            return Simplify(s);
        }
    }

    #region Differential operators

    /// <summary>Gradient $\nabla f = \sum_i \frac{1}{h_i}\frac{\partial f}{\partial u_i}\mathbf e_i$ (components in the local basis).</summary>
    public Vector Gradient(Expression f)
    {
        ArgumentNullException.ThrowIfNull(f);
        RequireOrthogonal();
        var h = _scale.Value;
        var result = new Vector([.. Enumerable.Range(0, Dimension).Select(i => Simplify(D(f, Coordinates[i]) / h[i]))]);
        Report("Gradient", @"\nabla f = \sum_i \frac{1}{h_i}\frac{\partial f}{\partial u_i}\,\mathbf e_i", $"\\nabla\\left({f.ToLatex()}\\right)", result);
        return result;
    }

    /// <summary>Divergence $\nabla\cdot\mathbf a = \frac1H\sum_i \partial_{u_i}\bigl(\frac{H}{h_i}a_i\bigr)$, $H=\prod h_i$, of a field given in the local basis.</summary>
    public Expression Divergence(Vector field)
    {
        ArgumentNullException.ThrowIfNull(field);
        RequireOrthogonal();
        RequireDimension(field);
        var h = _scale.Value;
        var H = Product(h);
        Expression sum = Expression.Constant(Rational.Zero);
        for (int i = 0; i < Dimension; i++)
        {
            sum += D(Simplify(H / h[i] * field[i]), Coordinates[i]);
        }

        var result = Simplify(sum / H);
        Report("Divergence", @"\nabla\cdot\mathbf a = \frac{1}{H}\sum_i \frac{\partial}{\partial u_i}\Bigl(\frac{H}{h_i}\,a_i\Bigr),\quad H = \prod_i h_i",
            @"\nabla\cdot\mathbf a", result);
        return result;
    }

    /// <summary>Curl $(\nabla\times\mathbf a)_i = \frac{1}{h_jh_k}\bigl(\partial_{u_j}(h_ka_k) - \partial_{u_k}(h_ja_j)\bigr)$ ($i,j,k$ cyclic), 3D only.</summary>
    public Vector Curl(Vector field)
    {
        ArgumentNullException.ThrowIfNull(field);
        RequireOrthogonal();
        if (Dimension != 3)
        {
            throw new InvalidOperationException("The curl is defined in three dimensions only.");
        }

        RequireDimension(field);
        var h = _scale.Value;
        var c = new Expression[3];
        for (int i = 0; i < 3; i++)
        {
            int j = (i + 1) % 3, k = (i + 2) % 3;
            var diff = D(Simplify(h[k] * field[k]), Coordinates[j]) - D(Simplify(h[j] * field[j]), Coordinates[k]);
            c[i] = Simplify(diff / (h[j] * h[k]));
        }
        var result = new Vector(c);
        Report("Curl", @"(\nabla\times\mathbf a)_i = \frac{1}{h_jh_k}\Bigl(\frac{\partial (h_ka_k)}{\partial u_j}-\frac{\partial (h_ja_j)}{\partial u_k}\Bigr)",
            @"\nabla\times\mathbf a", result);
        return result;
    }

    /// <summary>Laplacian $\Delta f = \frac1H\sum_i \partial_{u_i}\bigl(\frac{H}{h_i^2}\partial_{u_i}f\bigr)$; for a non-orthogonal
    /// system the Laplace–Beltrami form $\Delta f = \frac{1}{\sqrt g}\partial_i\bigl(\sqrt g\,g^{ij}\partial_jf\bigr)$.</summary>
    public Expression Laplacian(Expression f)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (!IsOrthogonal)
        {
            // Laplace–Beltrami operator: Δf = (1/√g) ∂_i(√g g^{ij} ∂_j f), √g = det J
            var gi = _inverseMetric.Value;
            var jd = _determinant.Value;
            var grad = Coordinates.Select(c => D(f, c)).ToArray();
            Expression total = Expression.Constant(Rational.Zero);
            for (int i = 0; i < Dimension; i++)
            {
                Expression flux = Expression.Constant(Rational.Zero);
                for (int j = 0; j < Dimension; j++)
                {
                    flux += gi[i, j] * grad[j];
                }

                total += D(Simplify(jd * flux), Coordinates[i]);
            }
            var general = Simplify(total / jd);
            ReportGeneral("Laplacian", @"\Delta f = \frac{1}{\sqrt g}\frac{\partial}{\partial u_i}\Bigl(\sqrt g\,g^{ij}\frac{\partial f}{\partial u_j}\Bigr)",
                $"\\Delta\\left({f.ToLatex()}\\right)", general);
            return general;
        }
        var h = _scale.Value;
        var H = Product(h);
        Expression sum = Expression.Constant(Rational.Zero);
        for (int i = 0; i < Dimension; i++)
        {
            sum += D(Simplify(H / (h[i] * h[i]) * D(f, Coordinates[i])), Coordinates[i]);
        }

        var result = Simplify(sum / H);
        Report("Laplacian", @"\Delta f = \frac{1}{H}\sum_i \frac{\partial}{\partial u_i}\Bigl(\frac{H}{h_i^{2}}\frac{\partial f}{\partial u_i}\Bigr)",
            $"\\Delta\\left({f.ToLatex()}\\right)", result);
        return result;
    }

    #endregion

    #region General (non-orthogonal) systems

    /// <summary>Determinant $g = \det(g_{ij}) = (\det J)^2$ of the metric tensor.</summary>
    public Expression MetricDeterminant => Simplify(_determinant.Value * _determinant.Value);

    /// <summary>Inverse metric tensor $g^{ij}$ ($g^{ij}g_{jk} = \delta^i_k$), from the adjugate: $g^{-1} = \operatorname{adj}(g)/\det g$.</summary>
    public Matrix InverseMetricTensor => new(_inverseMetric.Value);

    /// <summary>
    /// Christoffel symbol of the second kind
    /// $\Gamma^k_{ij} = \frac12 g^{kl}\bigl(\partial_i g_{jl} + \partial_j g_{il} - \partial_l g_{ij}\bigr)$ (indices zero-based);
    /// symmetric in $i, j$ and zero for Cartesian coordinates.
    /// </summary>
    public Expression Christoffel(int k, int i, int j)
    {
        foreach (var index in new[] { k, i, j })
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Dimension);
        }
        return _christoffel.Value[k, i, j];
    }

    /// <summary>
    /// Contravariant components $a^i = (J^{-1}\mathbf A)^i$ of a vector field with Cartesian components $\mathbf A$, i.e.
    /// $\mathbf A = \sum_i a^i\,\partial\mathbf r/\partial u_i$ (any system, orthogonal or not).
    /// </summary>
    public Vector ToContravariantComponents(Vector cartesian)
    {
        ArgumentNullException.ThrowIfNull(cartesian);
        RequireDimension(cartesian);
        var A = cartesian.Elements.Select(SubstituteAll).ToArray();
        var j = _jacobian.Value;
        var gi = _inverseMetric.Value;
        // J^{-1} = g^{-1} J^T
        return new Vector([.. Enumerable.Range(0, Dimension).Select(i =>
        {
            Expression s = Expression.Constant(Rational.Zero);
            for (int l = 0; l < Dimension; l++) { for (int m = 0; m < Dimension; m++) { s += gi[i, l] * j[m, l] * A[m]; } } return Simplify(s);
        })]);
    }

    /// <summary>Cartesian components $\mathbf A = J\mathbf a = \sum_i a^i\,\partial\mathbf r/\partial u_i$ of contravariant components $a^i$.</summary>
    public Vector FromContravariantComponents(Vector contravariant)
    {
        ArgumentNullException.ThrowIfNull(contravariant);
        RequireDimension(contravariant);
        var j = _jacobian.Value;
        return new Vector([.. Enumerable.Range(0, Dimension).Select(m =>
        {
            Expression s = Expression.Constant(Rational.Zero);
            for (int i = 0; i < Dimension; i++) { s += j[m, i] * contravariant[i]; } return Simplify(s);
        })]);
    }

    /// <summary>Covariant components $a_i = g_{ij}a^j$ (lowering the index with the metric).</summary>
    public Vector LowerIndex(Vector contravariant)
    {
        ArgumentNullException.ThrowIfNull(contravariant);
        RequireDimension(contravariant);
        return Contract(_metric.Value, contravariant);
    }

    /// <summary>Contravariant components $a^i = g^{ij}a_j$ (raising the index with the inverse metric).</summary>
    public Vector RaiseIndex(Vector covariant)
    {
        ArgumentNullException.ThrowIfNull(covariant);
        RequireDimension(covariant);
        return Contract(_inverseMetric.Value, covariant);
    }

    /// <summary>
    /// Contravariant gradient $(\nabla f)^i = g^{ij}\,\partial_j f$ (its covariant components are the partial derivatives
    /// $\partial_i f$); valid in every system.
    /// </summary>
    public Vector ContravariantGradient(Expression f)
    {
        ArgumentNullException.ThrowIfNull(f);
        var result = RaiseIndex(new Vector([.. Coordinates.Select(c => D(f, c))]));
        ReportGeneral("Gradient", @"(\nabla f)^i = g^{ij}\,\frac{\partial f}{\partial u_j}", $"\\nabla\\left({f.ToLatex()}\\right)", result);
        return result;
    }

    /// <summary>
    /// Divergence of a field with contravariant components $a^i$:
    /// $\nabla\cdot\mathbf a = \frac{1}{\sqrt g}\partial_i\bigl(\sqrt g\,a^i\bigr) = \partial_ia^i + \Gamma^i_{ij}a^j$, with
    /// $\sqrt g = \det J$ (the sign cancels); valid in every system.
    /// </summary>
    public Expression ContravariantDivergence(Vector contravariant)
    {
        ArgumentNullException.ThrowIfNull(contravariant);
        RequireDimension(contravariant);
        var jd = _determinant.Value;
        Expression sum = Expression.Constant(Rational.Zero);
        for (int i = 0; i < Dimension; i++)
        {
            sum += D(Simplify(jd * contravariant[i]), Coordinates[i]);
        }

        var result = Simplify(sum / jd);
        ReportGeneral("Divergence", @"\nabla\cdot\mathbf a = \frac{1}{\sqrt g}\frac{\partial}{\partial u_i}\bigl(\sqrt g\,a^i\bigr)", @"\nabla\cdot\mathbf a", result);
        return result;
    }

    /// <summary>
    /// Curl of a field with contravariant components $a^i$ (3D): $(\nabla\times\mathbf a)^i = \frac{1}{\det J}\,\varepsilon^{ijk}\,\partial_j a_k$
    /// with the covariant components $a_k = g_{kl}a^l$; the result is again contravariant. $\det J$ carries the orientation
    /// (positive for a right-handed system).
    /// </summary>
    public Vector ContravariantCurl(Vector contravariant)
    {
        ArgumentNullException.ThrowIfNull(contravariant);
        if (Dimension != 3)
        {
            throw new InvalidOperationException("The curl is defined in three dimensions only.");
        }

        RequireDimension(contravariant);
        var low = LowerIndex(contravariant);
        var jd = _determinant.Value;
        var c = new Expression[3];
        for (int i = 0; i < 3; i++)
        {
            int j = (i + 1) % 3, k = (i + 2) % 3;
            c[i] = Simplify((D(low[k], Coordinates[j]) - D(low[j], Coordinates[k])) / jd);
        }
        var result = new Vector(c);
        ReportGeneral("Curl", @"(\nabla\times\mathbf a)^i = \frac{1}{\sqrt g}\,\varepsilon^{ijk}\frac{\partial a_k}{\partial u_j},\quad a_k = g_{kl}a^l",
            @"\nabla\times\mathbf a", result);
        return result;
    }

    private Vector Contract(Expression[,] m, Vector v) => new([.. Enumerable.Range(0, Dimension).Select(i =>
    {
        Expression s = Expression.Constant(Rational.Zero);
        for (int k = 0; k < Dimension; k++) { s += m[i, k] * v[k]; } return Simplify(s);
    })]);

    private static Expression[,] Inverse(Expression[,] m, Expression det)
    {
        int n = m.GetLength(0);
        var inv = new Expression[n, n];
        if (n == 2)
        {
            inv[0, 0] = Simplify(m[1, 1] / det);
            inv[1, 1] = Simplify(m[0, 0] / det);
            inv[0, 1] = Simplify(Expression.Constant(-Rational.One) * m[0, 1] / det);
            inv[1, 0] = Simplify(Expression.Constant(-Rational.One) * m[1, 0] / det);
            return inv;
        }
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                // adj(m)_{ij} = cofactor C_{ji}
                int r0 = (j + 1) % 3, r1 = (j + 2) % 3, c0 = (i + 1) % 3, c1 = (i + 2) % 3;
                inv[i, j] = Simplify((m[r0, c0] * m[r1, c1] - m[r0, c1] * m[r1, c0]) / det);
            }
        }

        return inv;
    }

    private void ReportGeneral(string what, string generalFormula, string lhs, object result)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        Steps.AddFormula($"{what} in {Name} coordinates (general metric)", generalFormula, what.ToLowerInvariant() + " with the metric tensor");
        var r = result is Vector v ? $"\\left({string.Join(",\\; ", v.Elements.Select(x => x.ToLatex()))}\\right)" : ((Expression)result).ToLatex();
        Steps.AddFormula("Result", $"{lhs} = {r}");
    }

    #endregion

    #region Transformations

    /// <summary>Rewrites a field given in Cartesian variables in this system's coordinates ($x\to x(u)$, ...).</summary>
    public Expression FromCartesianField(Expression cartesianField)
    {
        ArgumentNullException.ThrowIfNull(cartesianField);
        return Simplify(SubstituteAll(cartesianField));
    }

    /// <summary>Local components $a_i = \mathbf e_i\cdot\mathbf A$ of a vector field with Cartesian components $\mathbf A$
    /// (which may depend on the Cartesian variables; they are rewritten in $u$).</summary>
    public Vector FromCartesianComponents(Vector cartesian)
    {
        ArgumentNullException.ThrowIfNull(cartesian);
        RequireOrthogonal();
        RequireDimension(cartesian);
        var A = cartesian.Elements.Select(SubstituteAll).ToArray();
        var e = _unit.Value;
        return new Vector([.. Enumerable.Range(0, Dimension).Select(i =>
        {
            Expression s = Expression.Constant(Rational.Zero);
            for (int k = 0; k < Dimension; k++) { s += e[i][k] * A[k]; } return Simplify(s);
        })]);
    }

    /// <summary>Cartesian components $\mathbf A = \sum_i a_i\,\mathbf e_i$ of a field given in the local basis (as functions of $u$).</summary>
    public Vector ToCartesianComponents(Vector local)
    {
        ArgumentNullException.ThrowIfNull(local);
        RequireOrthogonal();
        RequireDimension(local);
        var e = _unit.Value;
        return new Vector([.. Enumerable.Range(0, Dimension).Select(k =>
        {
            Expression s = Expression.Constant(Rational.Zero);
            for (int i = 0; i < Dimension; i++) { s += local[i] * e[i][k]; } return Simplify(s);
        })]);
    }

    /// <summary>Cartesian coordinates of the point with coordinates <paramref name="point"/> (exact where the map is rational there,
    /// otherwise to <see cref="EvaluationContext.Digits"/> digits).</summary>
    public Rational[] ToCartesianPoint(EvaluationContext? context, params ReadOnlySpan<Rational> point)
    {
        if (point.Length != Dimension)
        {
            throw new ArgumentException($"{Dimension} coordinates are required.", nameof(point));
        }

        var ctx = context ?? EvaluationContext.Empty;
        for (int i = 0; i < Dimension; i++)
        {
            ctx = ctx.With(Coordinates[i].Name, point[i]);
        }

        return [.. ToCartesianMap.Select(m => TrigRationalNormalizer.Normalize(m).Evaluate(ctx))];
    }

    /// <summary>Same as <see cref="ToCartesianPoint(EvaluationContext?, ReadOnlySpan{Rational})"/> with the default context.</summary>
    public Rational[] ToCartesianPoint(params ReadOnlySpan<Rational> point) => ToCartesianPoint(null, point);

    /// <summary>Coordinates of the point with Cartesian coordinates <paramref name="point"/>; needs the inverse map
    /// (available for the predefined systems).</summary>
    public Rational[] FromCartesianPoint(EvaluationContext? context, params ReadOnlySpan<Rational> point)
    {
        if (_fromCartesian is null)
        {
            throw new NotSupportedException($"The system '{Name}' has no inverse map.");
        }

        if (point.Length != Dimension)
        {
            throw new ArgumentException($"{Dimension} coordinates are required.", nameof(point));
        }

        return _fromCartesian(point.ToArray(), context ?? EvaluationContext.Empty);
    }

    /// <summary>Same as <see cref="FromCartesianPoint(EvaluationContext?, ReadOnlySpan{Rational})"/> with the default context.</summary>
    public Rational[] FromCartesianPoint(params ReadOnlySpan<Rational> point) => FromCartesianPoint(null, point);

    /// <summary>Transforms a point from this system into <paramref name="target"/> (via Cartesian coordinates).</summary>
    public Rational[] TransformPoint(CoordinateSystem target, EvaluationContext? context, params ReadOnlySpan<Rational> point)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.FromCartesianPoint(context, ToCartesianPoint(context, point));
    }

    /// <summary>The solid $u_i \in [a_i, b_i]$ of this (three-dimensional) system as a <see cref="ParametricSolid"/>;
    /// the bounds of $u_2$ may depend on $u_1$, those of $u_3$ on $u_1, u_2$.</summary>
    public ParametricSolid Solid((Expression Lower, Expression Upper) u1, (Expression Lower, Expression Upper) u2, (Expression Lower, Expression Upper) u3)
    {
        if (Dimension != 3)
        {
            throw new InvalidOperationException("Solids need a three-dimensional system.");
        }

        return new ParametricSolid([.. ToCartesianMap], Coordinates[0], u1.Lower, u1.Upper, Coordinates[1], u2.Lower, u2.Upper, Coordinates[2], u3.Lower, u3.Upper);
    }

    /// <summary>The plane region $u_i\in[a_i,b_i]$ of this (two-dimensional) system as a <see cref="ParametricSurface"/>
    /// with two components; the bounds of $u_2$ may depend on $u_1$.</summary>
    public ParametricSurface Region((Expression Lower, Expression Upper) u1, (Expression Lower, Expression Upper) u2)
    {
        if (Dimension != 2)
        {
            throw new InvalidOperationException("Plane regions need a two-dimensional system.");
        }

        return new ParametricSurface([.. ToCartesianMap], Coordinates[0], u1.Lower, u1.Upper, Coordinates[1], u2.Lower, u2.Upper);
    }

    #endregion

    #region Predefined systems

    private static VariableExpression V(string n) => new(n);

    /// <summary>Cartesian coordinates $(x, y)$ in the plane, $h = (1, 1)$.</summary>
    public static CoordinateSystem Cartesian2D { get; } = new("Cartesian (plane)", [V("x"), V("y")], [V("x"), V("y")],
        fromCartesian: (p, _) => p);

    /// <summary>Cartesian coordinates $(x, y, z)$, $h = (1, 1, 1)$.</summary>
    public static CoordinateSystem Cartesian { get; } = new("Cartesian", [V("x"), V("y"), V("z")], [V("x"), V("y"), V("z")],
        fromCartesian: (p, _) => p);

    /// <summary>Polar coordinates $(r, \varphi)$: $x = r\cos\varphi$, $y = r\sin\varphi$, $h = (1, r)$.</summary>
    public static CoordinateSystem Polar { get; } = new("Polar", [V("r"), V("phi")],
        [V("r") * Expression.Cos(V("phi")), V("r") * Expression.Sin(V("phi"))],
        fromCartesian: (p, c) => [RationalMath.Sqrt(p[0] * p[0] + p[1] * p[1], c.Digits), Azimuth(p[0], p[1], c.Digits)]);

    /// <summary>Cylindrical coordinates $(\rho, \varphi, z)$: $x = \rho\cos\varphi$, $y = \rho\sin\varphi$, $z = z$, $h = (1, \rho, 1)$.</summary>
    public static CoordinateSystem Cylindrical { get; } = new("Cylindrical", [V("rho"), V("phi"), V("z")],
        [V("rho") * Expression.Cos(V("phi")), V("rho") * Expression.Sin(V("phi")), V("z")],
        fromCartesian: (p, c) => [RationalMath.Sqrt(p[0] * p[0] + p[1] * p[1], c.Digits), Azimuth(p[0], p[1], c.Digits), p[2]]);

    /// <summary>Spherical coordinates $(r, \theta, \varphi)$ with polar angle $\theta$ from the $z$-axis:
    /// $x = r\sin\theta\cos\varphi$, $y = r\sin\theta\sin\varphi$, $z = r\cos\theta$, $h = (1, r, r\sin\theta)$.</summary>
    public static CoordinateSystem Spherical { get; } = new("Spherical", [V("r"), V("theta"), V("phi")],
        [V("r") * Expression.Sin(V("theta")) * Expression.Cos(V("phi")),
         V("r") * Expression.Sin(V("theta")) * Expression.Sin(V("phi")),
         V("r") * Expression.Cos(V("theta"))],
        fromCartesian: (p, c) =>
        {
            var r = RationalMath.Sqrt(p[0] * p[0] + p[1] * p[1] + p[2] * p[2], c.Digits);
            var theta = r.IsZero ? Rational.Zero : PolarAngle(p[2] / r, c.Digits);
            return [r, theta, Azimuth(p[0], p[1], c.Digits)];
        });

    /// <summary>Azimuth in $[0, 2\pi)$; exact on the axes.</summary>
    private static Rational Azimuth(Rational x, Rational y, int digits)
    {
        var pi = RationalMath.Pi(digits);
        if (y.IsZero)
        {
            return x.IsNegative ? pi : Rational.Zero;
        }

        if (x.IsZero)
        {
            return y.IsNegative ? 3 * pi / 2 : pi / 2;
        }

        var a = RationalMath.Atan2(y, x, digits);
        return a.IsNegative ? a + 2 * pi : a;
    }

    private static Rational PolarAngle(Rational cos, int digits)
    {
        if (cos.IsOne)
        {
            return Rational.Zero;
        }

        if (cos == new Rational(-1))
        {
            return RationalMath.Pi(digits);
        }

        if (cos.IsZero)
        {
            return RationalMath.Pi(digits) / 2;
        }

        return RationalMath.Acos(cos, digits);
    }

    #endregion

    #region Helpers

    internal static Expression Simplify(Expression e) => TrigRationalNormalizer.Normalize(e) switch
    {
        NegateExpression { Operand: ConstantExpression c } => Expression.Constant(-c.Value),
        var r => r,
    };

    internal static Expression D(Expression f, VariableExpression v)
        => Quiet(() => f.Differentiate(v));

    internal static T Quiet<T>(Func<T> f) => Steps.IsRecording ? Steps.Capture(f).Value : f();

    private Expression SubstituteAll(Expression e)
    {
        // Simultaneous substitution via temporary names (the Cartesian names may coincide with coordinate names).
        for (int i = 0; i < Dimension; i++)
        {
            e = e.Substitute(CartesianVariables[i].Name, Expression.Variable($"__cart{i}"));
        }

        for (int i = 0; i < Dimension; i++)
        {
            e = e.Substitute($"__cart{i}", ToCartesianMap[i]);
        }

        return e;
    }

    private static Expression Product(IEnumerable<Expression> h)
        => Simplify(h.Aggregate((Expression)Expression.Constant(Rational.One), (a, b) => a * b));

    private void RequireOrthogonal()
    {
        if (!IsOrthogonal)
        {
            throw new InvalidOperationException($"The system '{Name}' is not orthogonal; the components in the orthonormal basis e_i need g_ij = 0 for i != j; use the contravariant operators (ContravariantGradient, ContravariantDivergence, ContravariantCurl).");
        }
    }

    private void RequireDimension(Vector v)
    {
        if (v.Dimension != Dimension)
        {
            throw new ArgumentException($"The field needs {Dimension} components.");
        }
    }

    private void Report(string what, string generalFormula, string lhs, object result)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        Steps.AddFormula($"{what} in {Name} coordinates", generalFormula, what.ToLowerInvariant() + " in orthogonal coordinates");
        Steps.AddFormula("Scale factors", string.Join(",\\; ", Enumerable.Range(0, Dimension).Select(i => $"h_{{{Coordinates[i].ToLatex()}}} = {_scale.Value[i].ToLatex()}")));
        var r = result is Vector v ? $"\\left({string.Join(",\\; ", v.Elements.Select(x => x.ToLatex()))}\\right)" : ((Expression)result).ToLatex();
        Steps.AddFormula("Result", $"{lhs} = {r}");
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Name} ({string.Join(", ", Coordinates.Select(c => c.Name))})";

    #endregion
}
