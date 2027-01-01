namespace AxiomSharp.Dynamics;

/// <summary>The geometric type of a fixed point.</summary>
public enum FixedPointShape
{
    /// <summary>Not proved.</summary>
    Undecided,

    /// <summary>All solutions nearby run in (or out) without turning around the point.</summary>
    Node,

    /// <summary>Solutions nearby spiral in or out.</summary>
    Focus,

    /// <summary>Real eigenvalues of both signs, none with real part 0.</summary>
    Saddle,

    /// <summary>The linear part is a centre; the nonlinear terms may turn it into a focus.</summary>
    LinearCentre,

    /// <summary>A proved centre: closed orbits all around.</summary>
    Centre,

    /// <summary>A repeated eigenvalue, or an eigenvalue 0.</summary>
    Degenerate,
}

/// <summary>Stability in the sense of Lyapunov.</summary>
public enum FixedPointStability
{
    /// <summary>Not proved.</summary>
    Undecided,

    /// <summary>Solutions starting nearby stay nearby and tend to the point.</summary>
    AsymptoticallyStable,

    /// <summary>Solutions starting nearby stay nearby.</summary>
    Stable,

    /// <summary>Some solutions starting arbitrarily near leave a neighbourhood.</summary>
    Unstable,
}

/// <summary>An eigenvalue of the Jacobian, $\text{Real} + i \cdot \text{Imaginary}$.</summary>
/// <param name="Real">The real part.</param>
/// <param name="Imaginary">The imaginary part.</param>
public sealed record Eigenvalue(Expression Real, Expression Imaginary)
{
    /// <inheritdoc/>
    public override string ToString() => Imaginary is ConstantExpression { Value.IsZero: true } ? $"{Real}" : $"{Real} + ({Imaginary}) i";
}

/// <summary>
/// A fixed point with its linearisation. The type follows from proved signs of trace $\tau$, determinant $\Delta$ and
/// discriminant $\tau^2 - 4\Delta$ (plane), of the derivative (one state), or of the Hurwitz determinants (more states).
/// </summary>
public sealed partial class FixedPoint
{
    private const int MaxDimension = 6;
    private readonly DynamicalSystem _system;

    private FixedPoint(DynamicalSystem system, IImmutableDictionary<VariableExpression, Expression> values,
        ImmutableArray<Condition> conditions, bool isExact)
        => (_system, Values, Conditions, IsExact) = (system, values.Ordered(), conditions, isExact);

    /// <summary>The value of every state.</summary>
    public ImmutableSortedDictionary<VariableExpression, Expression> Values { get; }

    /// <summary>The value of the state.</summary>
    /// <exception cref="KeyNotFoundException">It is not a state of the system.</exception>
    public Expression this[VariableExpression state]
        => Values.FirstOrDefault(p => p.Key.Symbol == state.Symbol).Value ?? throw new KeyNotFoundException($"{state} is not a state of the system.");

    /// <summary>False for a numerical approximation, which is never classified.</summary>
    public bool IsExact { get; }

    /// <summary>What the parameters must satisfy for this to be a fixed point.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The Jacobian at the point; null if the point is approximate or the rates are not known to be differentiable there.</summary>
    public Matrix<Expression>? Jacobian { get; private set; }

    /// <summary>The trace of the Jacobian.</summary>
    public Expression? Trace { get; private set; }

    /// <summary>The determinant of the Jacobian.</summary>
    public Expression? Determinant { get; private set; }

    /// <summary>$\tau^2 - 4\Delta$ for two states, otherwise null.</summary>
    public Expression? Discriminant { get; private set; }

    /// <summary>
    /// The exact eigenvalues for one and two states; empty for more states (see <see cref="Spectrum"/>) or if the sign of the
    /// discriminant is unknown.
    /// </summary>
    public ImmutableArray<Eigenvalue> Eigenvalues { get; private set; } = [];

    /// <summary>The eigen analysis of a rational Jacobian, otherwise null.</summary>
    public EigenSystem? Spectrum
    {
        get
        {
            if (Jacobian is not { } j)
            {
                return null;
            }

            for (int r = 0; r < j.Rows; r++)
            {
                for (int c = 0; c < j.Columns; c++)
                {
                    if (j[r, c] is not ConstantExpression)
                    {
                        return null;
                    }
                }
            }

            return Spectral.Eigen(j);
        }
    }

    /// <summary>The geometric type.</summary>
    public FixedPointShape Shape { get; private set; }

    /// <summary>The stability.</summary>
    public FixedPointStability Stability { get; private set; }

    /// <summary>What the type rests on, or what is missing to decide it.</summary>
    public string Reason { get; private set; } = "";

    internal static FixedPoint Create(DynamicalSystem system, IImmutableDictionary<VariableExpression, Expression> values,
        ImmutableArray<Condition> conditions, bool isExact)
    {
        var p = new FixedPoint(system, values, conditions, isExact);
        if (!isExact)
        {
            p.Reason = "the point is a numerical approximation";
            return p;
        }

        using (Steps.Suppress())
        {
            p.Linearise();
        }

        return p;
    }

    private void Linearise()
    {
        if (!_system.Rates.All(f => _system.SmoothAt(f, Values)))
        {
            Reason = "the right-hand sides are not known to be differentiable at the point";
            return;
        }

        int n = _system.Dimension;
        var general = _system.Jacobian;
        var j = new Expression[n, n];
        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++)
            {
                j[r, c] = Proof.Normal(DynamicalSystem.At(general[r, c], Values));
            }
        }

        Jacobian = new Matrix<Expression>(j);
        Trace = Proof.Normal(Enumerable.Range(0, n).Select(i => j[i, i]).Aggregate((a, b) => a + b));
        if (n > MaxDimension)
        {
            Reason = $"more than {MaxDimension} states are not classified";
            return;
        }

        var coefficients = CharacteristicPolynomial(j);
        Determinant = n % 2 == 0 ? coefficients[n] : Proof.Normal(-coefficients[n]);
        switch (n)
        {
            case 1: One(j[0, 0]); break;
            case 2: Plane(_system.IsAffine(general)); break;
            default: Higher(coefficients); break;
        }
    }

    // det(s I - J) = s^n + c_1 s^(n-1) + ... + c_n (Faddeev-LeVerrier)
    internal static Expression[] CharacteristicPolynomial(Expression[,] a)
    {
        int n = a.GetLength(0);
        var c = new Expression[n + 1];
        c[0] = Expression.Constant(Rational.One);
        var m = new Expression[n, n];
        for (int r = 0; r < n; r++)
        {
            for (int s = 0; s < n; s++)
            {
                m[r, s] = a[r, s];
            }
        }

        for (int k = 1; k <= n; k++)
        {
            var trace = Enumerable.Range(0, n).Select(i => m[i, i]).Aggregate((x, y) => x + y);
            c[k] = Proof.Normal(Expression.Constant(new Rational(-1, k)) * trace);
            if (k == n)
            {
                break;
            }

            var next = new Expression[n, n];
            for (int r = 0; r < n; r++)
            {
                for (int s = 0; s < n; s++)
                {
                    next[r, s] = Proof.Normal(Enumerable.Range(0, n).Select(i => a[r, i] * (i == s ? m[i, s] + c[k] : m[i, s])).Aggregate((x, y) => x + y));
                }
            }

            m = next;
        }

        return c;
    }

    private void Set(FixedPointShape shape, FixedPointStability stability, string reason) => (Shape, Stability, Reason) = (shape, stability, reason);

    private void One(Expression derivative)
    {
        Eigenvalues = [new Eigenvalue(derivative, Proof.Zero)];
        switch (Proof.Sign(derivative))
        {
            case -1: Set(FixedPointShape.Node, FixedPointStability.AsymptoticallyStable, "the derivative is negative"); break;
            case 1: Set(FixedPointShape.Node, FixedPointStability.Unstable, "the derivative is positive"); break;
            case 0: Set(FixedPointShape.Degenerate, FixedPointStability.Undecided, "the derivative is 0: linearisation does not decide"); break;
            default: Reason = $"the sign of the derivative {derivative} is not known"; break;
        }
    }

    private void Plane(bool affine)
    {
        var (t, d) = (Trace!, Determinant!);
        Discriminant = Proof.Normal(t * t - Expression.Constant(new Rational(4)) * d);
        var (trace, det, disc) = (Proof.Sign(t), Proof.Sign(d), Proof.Sign(Discriminant));
        var half = Expression.Constant(new Rational(1, 2));
        if (disc is >= 0)
        {
            var root = Proof.Normal(Fn.Sqrt(Discriminant));
            Eigenvalues = [new((half * (t - root)).Simplify(), Proof.Zero), new((half * (t + root)).Simplify(), Proof.Zero)];
        }
        else if (disc < 0)
        {
            var real = Proof.Normal(half * t);
            var imaginary = (half * Fn.Sqrt(Proof.Normal(-Discriminant))).Simplify();
            Eigenvalues = [new(real, (-imaginary).Simplify()), new(real, imaginary)];
        }

        if (det is < 0)
        {
            Set(FixedPointShape.Saddle, FixedPointStability.Unstable, "the determinant is negative");
        }
        else if (det == 0)
        {
            Set(FixedPointShape.Degenerate, trace > 0 ? FixedPointStability.Unstable : FixedPointStability.Undecided,
                trace > 0 ? "an eigenvalue is 0 and the trace is positive" : "an eigenvalue is 0: linearisation does not decide");
        }
        else if (det > 0 && trace is 1 or -1)
        {
            var shape = disc switch { 1 => FixedPointShape.Node, -1 => FixedPointShape.Focus, 0 => FixedPointShape.Degenerate, _ => FixedPointShape.Undecided };
            Set(shape, trace < 0 ? FixedPointStability.AsymptoticallyStable : FixedPointStability.Unstable,
                $"the determinant is positive and the trace {(trace < 0 ? "negative" : "positive")}"
                + (disc is null ? $"; the sign of the discriminant {Discriminant} is not known" : ""));
        }
        else if (det > 0 && trace == 0)
        {
            if (affine)
            {
                Set(FixedPointShape.Centre, FixedPointStability.Stable, "a linear system with determinant > 0 and trace 0");
            }
            else
            {
                Set(FixedPointShape.LinearCentre, FixedPointStability.Undecided,
                    "linearisation does not decide a centre of the linear part; a first integral with a strict extremum does");
            }
        }
        else
        {
            var stability = trace > 0 ? FixedPointStability.Unstable : FixedPointStability.Undecided;
            Set(FixedPointShape.Undecided, stability, det is null ? $"the sign of the determinant {d} is not known" : $"the sign of the trace {t} is not known");
        }
    }

    // Routh: the first column 1, H1, H2/H1, ... changes its sign once for every eigenvalue with positive real part
    private void Higher(Expression[] c)
    {
        int n = c.Length - 1;
        if (Proof.Sign(Trace!) > 0 || c.Any(x => Proof.Sign(x) < 0))
        {
            var saddle = Proof.Sign(c[n]) is < 0;
            Set(FixedPointShape.Undecided, FixedPointStability.Unstable, "an eigenvalue has a positive real part"
                + (saddle ? "" : "; the other eigenvalues are not decided"));
        }

        var signs = new List<int>();
        for (int k = 1; k <= n; k++)
        {
            var minor = new Expression[k, k];
            for (int r = 0; r < k; r++)
            {
                for (int s = 0; s < k; s++)
                {
                    int i = 2 * r - s + 1;
                    minor[r, s] = i >= 0 && i <= n ? c[i] : Proof.Zero;
                }
            }

            var h = Proof.Normal(Laplace(minor));
            if (Proof.Sign(h) is not (1 or -1) and var sign)
            {
                if (Stability != FixedPointStability.Unstable)
                {
                    Reason = sign == 0 ? "a Hurwitz determinant is 0: eigenvalues may lie on the imaginary axis"
                        : $"the sign of the Hurwitz determinant {h} is not known";
                }

                return;
            }

            signs.Add(Proof.Sign(h)!.Value);
        }

        int changes = 0, last = 1, previous = 1;
        foreach (var h in signs)
        {
            int next = h * previous;
            changes += next != last ? 1 : 0;
            (last, previous) = (next, h);
        }

        var shape = FixedPointShape.Undecided;
        if (changes > 0 && changes < n)
        {
            shape = FixedPointShape.Saddle;
        }
        else if (n == 3)
        {
            // discriminant of s^3 + p s^2 + q s + r: positive for three distinct real roots, negative for a complex pair
            var (p, q, r) = (c[1], c[2], c[3]);
            Expression K(int v) => Expression.Constant(new Rational(v));
            var discriminant = K(18) * p * q * r - K(4) * p * p * p * r + p * p * q * q - K(4) * q * q * q - K(27) * r * r;
            shape = Proof.Sign(discriminant) switch { 1 => FixedPointShape.Node, -1 => FixedPointShape.Focus, 0 => FixedPointShape.Degenerate, _ => shape };
        }

        Set(shape, changes == 0 ? FixedPointStability.AsymptoticallyStable : FixedPointStability.Unstable,
            $"{changes} of {n} eigenvalues have a positive real part (Routh-Hurwitz)");
    }

    internal static Expression Laplace(Expression[,] m)
    {
        int n = m.GetLength(0);
        Expression Minor(int row, int columns)
        {
            if (row == n)
            {
                return Expression.Constant(Rational.One);
            }

            Expression sum = Proof.Zero;
            bool negative = false;
            for (int j = 0; j < n; j++)
            {
                if ((columns & (1 << j)) == 0)
                {
                    continue;
                }

                if (m[row, j] is not ConstantExpression { Value.IsZero: true })
                {
                    var term = m[row, j] * Minor(row + 1, columns & ~(1 << j));
                    sum = negative ? sum - term : sum + term;
                }

                negative = !negative;
            }

            return sum;
        }

        return Minor(0, (1 << n) - 1);
    }

    /// <summary>
    /// Decides with a first integral what linearisation cannot: if $h$ is a first integral that is smooth near the point with
    /// gradient 0 and a definite Hessian there, the point is stable, and a centre of the linear part is a centre. Otherwise
    /// the point is returned unchanged, with the reason.
    /// </summary>
    public FixedPoint Decide(Expression integral)
    {
        ArgumentNullException.ThrowIfNull(integral);
        var result = (FixedPoint)MemberwiseClone();
        using (Steps.Suppress())
        {
            if (Extremum(integral) is { } missing)
            {
                result.Reason = $"{Reason}; the first integral decides nothing: {missing}";
            }
            else if (Stability is FixedPointStability.Undecided)
            {
                result.Set(Shape == FixedPointShape.LinearCentre ? FixedPointShape.Centre : Shape, FixedPointStability.Stable,
                    "a first integral has a strict extremum at the point");
            }
        }

        return result;
    }

    /// <inheritdoc cref="Decide(Expression)"/>
    public FixedPoint Decide(FirstIntegral integral)
    {
        ArgumentNullException.ThrowIfNull(integral);
        return Decide(integral.Value);
    }

    private string? Extremum(Expression h)
    {
        if (!IsExact)
        {
            return "the point is approximate";
        }

        if (_system.Check(h) is { Verdict: not FlowVerdict.Holds } check)
        {
            return $"it is not proved to be one ({check.Reason})";
        }

        if (!_system.SmoothAt(h, Values))
        {
            return "it is not known to be smooth at the point";
        }

        int n = _system.Dimension;
        var gradient = _system.States.Select(x => Proof.Normal(h.Differentiate(x))).ToList();
        if (!gradient.All(g => Proof.IsZero(DynamicalSystem.At(g, Values))))
        {
            return "its gradient is not 0 at the point";
        }

        var hessian = new Expression[n, n];
        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++)
            {
                hessian[r, c] = Proof.Normal(DynamicalSystem.At(gradient[r].Differentiate(_system.States[c]), Values));
            }
        }

        // Sylvester: all leading minors positive (minimum) or alternating from negative (maximum)
        var signs = new List<int?>();
        for (int k = 1; k <= n; k++)
        {
            var minor = new Expression[k, k];
            for (int r = 0; r < k; r++)
            {
                for (int c = 0; c < k; c++)
                {
                    minor[r, c] = hessian[r, c];
                }
            }

            signs.Add(Proof.Sign(Laplace(minor)));
        }

        return signs.All(s => s == 1) || signs.Select((s, i) => s == (i % 2 == 0 ? -1 : 1)).All(x => x)
            ? null : "its Hessian is not proved to be definite";
    }

    /// <inheritdoc/>
    public override string ToString() => string.Join(", ", Values.Select(v => $"{v.Key} = {v.Value}")) + $": {Shape}, {Stability}{FixedPointSet.Given(Conditions)}";
}
