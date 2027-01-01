using AxiomSharp.Units.Quantities;
using AxiomSharp.Calculus;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Physics;

/// <summary>
/// Analytical mechanics: a system is given by its Lagrangian $L = T - V$ in generalised coordinates (or by the positions of point masses),
/// and yields equations of motion, the Hamiltonian, conserved quantities, equilibria, normal modes and simulations.
/// <c>Mechanics.Lagrangian(a, v => m * l * l * v * v / 2 + m * g * l * Fn.Cos(a))</c> is the pendulum.
/// </summary>
/// <remarks>
/// Coordinates are variables, <c>Mechanics.Lagrangian(y, v => v * v / 2 - g * y)</c>; string names are the second choice for
/// coordinates read from a file or typed by a user. Every number is in coherent SI units: kg, m, s and what the formulas make of them.
/// A coordinate <c>q</c> has the velocity <c>dq</c>, the acceleration <c>d2q</c> and the momentum <c>p_q</c>; time is <c>t</c>.
/// Letters (masses, lengths) stay symbols. A letter with the name of one of these variables is refused. Units are not checked.
/// </remarks>
public static partial class Mechanics
{
    /// <summary>One degree of freedom with the coordinate <c>q</c>.</summary>
    public static MechanicalSystem Lagrangian(Func<Expression, Expression, Expression> lagrangian) => Lagrangian("q", lagrangian);

    /// <summary>One degree of freedom: <c>Mechanics.Lagrangian("x", (x, v) => m * v * v / 2 - k * x * x / 2)</c>.</summary>
    public static MechanicalSystem Lagrangian(string coordinate, Func<Expression, Expression, Expression> lagrangian)
    {
        ArgumentNullException.ThrowIfNull(lagrangian);
        return Lagrangian([coordinate], (_, q, v) => lagrangian(q[0], v[0]));
    }

    /// <summary>Several coordinates: <c>Mechanics.Lagrangian(["a", "b"], (q, v) => ...)</c>.</summary>
    public static MechanicalSystem Lagrangian(IReadOnlyList<string> coordinates, Func<IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression> lagrangian)
    {
        ArgumentNullException.ThrowIfNull(lagrangian);
        return Lagrangian(coordinates, (_, q, v) => lagrangian(q, v));
    }

    /// <summary>A Lagrangian that depends on time, $L(t, q, \dot q)$.</summary>
    public static MechanicalSystem Lagrangian(IReadOnlyList<string> coordinates, Func<Expression, IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression> lagrangian)
    {
        ArgumentNullException.ThrowIfNull(lagrangian);
        var (t, q, v, a) = Variables(coordinates);
        var l = lagrangian(t, [.. q], [.. v]);
        return new MechanicalSystem { Time = t, Coordinates = q, Velocities = v, Accelerations = a, Lagrangian = Checked(l, a) };
    }

    /// <summary>
    /// Point masses whose Cartesian positions are given in generalised coordinates: $T = \sum \frac m2 |\dot{\mathbf r}|^2$ with
    /// $\dot{\mathbf r} = \sum_i \frac{\partial \mathbf r}{\partial q_i} \dot q_i + \frac{\partial \mathbf r}{\partial t}$, minus the potential $V(q)$.
    /// </summary>
    public static MechanicalSystem Particles(IReadOnlyList<string> coordinates, Func<IReadOnlyList<Expression>, IReadOnlyList<PointMass>> points,
        Func<IReadOnlyList<Expression>, Expression> potential)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(potential);
        return Particles(coordinates, (_, q) => points(q), (_, q) => potential(q));
    }

    /// <summary>Point masses with positions $\mathbf r(t, q)$ and a potential $V(t, q)$.</summary>
    public static MechanicalSystem Particles(IReadOnlyList<string> coordinates, Func<Expression, IReadOnlyList<Expression>, IReadOnlyList<PointMass>> points,
        Func<Expression, IReadOnlyList<Expression>, Expression> potential)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(potential);
        var (t, q, v, a) = Variables(coordinates);
        var masses = points(t, [.. q]);
        var l = Kinetic(t, q, v, masses) - potential(t, [.. q]);
        return new MechanicalSystem
        {
            Time = t,
            Coordinates = q,
            Velocities = v,
            Accelerations = a,
            Lagrangian = Checked(l.Tidy(), a),
            Masses = [.. masses.Select(p => p.Mass)],
        };
    }

    // T = sum m/2 |dr/dt|^2
    private static Expression Kinetic(VariableExpression t, ImmutableArray<VariableExpression> q, ImmutableArray<VariableExpression> v,
        IReadOnlyList<PointMass> points)
    {
        Expression kinetic = MechanicalSystem.Zero;
        using (Steps.Suppress())
        {
            foreach (var point in points)
            {
                Expression square = MechanicalSystem.Zero;
                foreach (var x in point.Position)
                {
                    var velocity = MechanicalSystem.Partial(x, t);
                    for (int i = 0; i < q.Length; i++)
                    {
                        velocity += MechanicalSystem.Partial(x, q[i]) * v[i];
                    }

                    velocity = velocity.Tidy();
                    square += velocity * velocity;
                }

                kinetic += point.Mass * square / 2;
            }
        }

        return MechanicalSystem.Simple(kinetic);
    }

    /// <summary>A system given by its Hamiltonian $H(q, p)$: <c>Mechanics.Hamiltonian(["q"], (q, p) => p[0] * p[0] / 2 + q[0] * q[0] / 2)</c>.</summary>
    public static HamiltonianSystem Hamiltonian(IReadOnlyList<string> coordinates, Func<IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression> hamiltonian)
    {
        ArgumentNullException.ThrowIfNull(hamiltonian);
        var (t, q, _, _) = Variables(coordinates);
        var p = Momenta(q);
        return new HamiltonianSystem { Time = t, Coordinates = q, Momenta = p, Hamiltonian = hamiltonian([.. q], [.. p]).Tidy() };
    }

    internal static ImmutableArray<VariableExpression> Momenta(ImmutableArray<VariableExpression> q)
        => [.. q.Select(c => Expression.Variable("p_" + c.Name))];

    private static (VariableExpression T, ImmutableArray<VariableExpression> Q, ImmutableArray<VariableExpression> V, ImmutableArray<VariableExpression> A)
        Variables(IReadOnlyList<string> coordinates)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        ArgumentOutOfRangeException.ThrowIfLessThan(coordinates.Count, 1, nameof(coordinates));
        string[] all = ["t", .. coordinates, .. coordinates.Select(c => "d" + c), .. coordinates.Select(c => "d2" + c), .. coordinates.Select(c => "p_" + c)];
        if (all.Distinct(StringComparer.Ordinal).Count() != all.Length)
        {
            throw new ArgumentException($"The names of time, coordinates, velocities and momenta collide: {string.Join(", ", coordinates)}.", nameof(coordinates));
        }

        return (Expression.Variable("t"), [.. coordinates.Select(c => Expression.Variable(c))], [.. coordinates.Select(c => Expression.Variable("d" + c))],
            [.. coordinates.Select(c => Expression.Variable("d2" + c))]);
    }

    private static Expression Checked(Expression l, ImmutableArray<VariableExpression> a)
        => a.Any(x => l.DependsOn(x.Name)) ? throw new ArgumentException("The Lagrangian must not contain accelerations.") : l;
}

/// <summary>A point mass $m$ at a Cartesian position.</summary>
public sealed partial record PointMass(Expression Mass, ImmutableArray<Expression> Position)
{
    /// <summary>A point mass: <c>new PointMass(m, l * Fn.Sin(q), -l * Fn.Cos(q))</c>.</summary>
    public PointMass(Expression mass, params Expression[] position) : this(mass, ImmutableArray.Create(position)) { }

    /// <summary>A point mass given with its unit: <c>new PointMass(200.Grams(), l * Fn.Sin(a), -l * Fn.Cos(a))</c>; positions are in metres.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The mass is negative.</exception>
    public PointMass(Mass<double> mass, params Expression[] position) : this(Kilograms(mass.ToQuantity()), position) { }

    /// <summary>A point mass given exactly: <c>new PointMass(new Rational(1, 3).Kilograms(), x)</c>; positions are in metres.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The mass is negative.</exception>
    public PointMass(Mass<Rational> mass, params Expression[] position) : this(Kilograms(mass.ToQuantity()), position) { }

    /// <summary>A point mass given in decimals: <c>new PointMass(0.2m.Kilograms(), x)</c>; positions are in metres.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The mass is negative.</exception>
    public PointMass(Mass<decimal> mass, params Expression[] position) : this(Kilograms(mass.ToQuantity()), position) { }

    private static Expression Kilograms(Quantity mass) => mass.SIValue < Rational.Zero
        ? throw new ArgumentOutOfRangeException(nameof(mass), $"A mass cannot be negative: {mass.SIValue} kg.")
        : Expression.Constant(mass.SIValue);
}

/// <summary>The accelerations of a <see cref="MechanicalSystem"/> and the multipliers of its constraints.</summary>
/// <param name="Accelerations">$\ddot q_i$ as expressions in $t$, $q$ and $\dot q$.</param>
/// <param name="Multipliers">$\lambda_k$; the constraint force in $q_i$ is $\sum_k \lambda_k \partial\varphi_k/\partial q_i$.</param>
/// <param name="Determinant">The determinant of the mass matrix, bordered by the constraint gradients: the formulas hold where it is
/// not zero.</param>
public sealed partial record MechanicalAccelerations(ImmutableArray<Expression> Accelerations, ImmutableArray<Expression> Multipliers, Expression Determinant)
{
    internal ImmutableArray<VariableExpression> Coordinates { get; init; } = [];

    /// <summary>The acceleration of a coordinate: <c>solved[a]</c>.</summary>
    public Expression this[VariableExpression coordinate] => Accelerations[CoordinateVariables.IndexOf(Coordinates, coordinate)];
}

/// <summary>
/// A mechanical system with Lagrangian $L(t, q, \dot q)$, optional generalised forces $Q$, Rayleigh dissipation function $R$
/// (force $-\partial R/\partial \dot q$) and holonomic constraints $\varphi_k(t, q) = 0$.
/// </summary>
public sealed partial record MechanicalSystem
{
    internal static readonly Expression Zero = Expression.Constant(Rational.Zero);

    /// <summary>Time <c>t</c>.</summary>
    public required VariableExpression Time { get; init; }

    /// <summary>The coordinates $q_i$.</summary>
    public required ImmutableArray<VariableExpression> Coordinates { get; init; }

    /// <summary>The velocities $\dot q_i$.</summary>
    public required ImmutableArray<VariableExpression> Velocities { get; init; }

    /// <summary>The accelerations $\ddot q_i$.</summary>
    public required ImmutableArray<VariableExpression> Accelerations { get; init; }

    /// <summary>$L = T - V$.</summary>
    public required Expression Lagrangian { get; init; }

    /// <summary>The generalised forces $Q_i$ beyond the potential ones, or empty.</summary>
    public ImmutableArray<Expression> Forces { get; init; } = [];

    /// <summary>The Rayleigh dissipation function $R$ (zero: no damping).</summary>
    public Expression Dissipation { get; init; } = Zero;

    /// <summary>The holonomic constraints $\varphi_k(t, q) = 0$.</summary>
    public ImmutableArray<Expression> Constraints { get; init; } = [];

    /// <summary>The contacts $g_k(t, q) \ge 0$ with their impact laws; only the simulator uses them.</summary>
    public ImmutableArray<Contact> Contacts { get; init; } = [];

    // the masses of the point masses the system was built from; a simulation refuses negative values for them
    internal ImmutableArray<Expression> Masses { get; init; } = [];

    internal static void RequireMasses(ImmutableArray<Expression> masses, EvaluationContext context)
    {
        foreach (var mass in masses)
        {
            var value = mass.Evaluate(context);
            if (value.IsNegative)
            {
                throw new ArgumentOutOfRangeException("parameters", $"A mass cannot be negative: {mass} = {value} kg.");
            }
        }
    }

    private int N => Coordinates.Length;

    /// <summary>The system with generalised forces, added to those already there: <c>.WithForces((q, v) => [-c * v[0]])</c>.</summary>
    public MechanicalSystem WithForces(Func<IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression[]> forces)
    {
        ArgumentNullException.ThrowIfNull(forces);
        return WithForces((_, q, v) => forces(q, v));
    }

    /// <summary>The system with time-dependent generalised forces $Q(t, q, \dot q)$, one per coordinate.</summary>
    public MechanicalSystem WithForces(Func<Expression, IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression[]> forces)
    {
        ArgumentNullException.ThrowIfNull(forces);
        var f = forces(Time, [.. Coordinates], [.. Velocities]);
        if (f.Length != N)
        {
            throw new ArgumentException($"{N} coordinates need {N} generalised forces, not {f.Length}.", nameof(forces));
        }

        return (this with { Forces = Forces.IsEmpty ? [.. f] : [.. Forces.Zip(f, (x, y) => (x + y).Tidy())] }).Verified();
    }

    /// <summary>The system with a Rayleigh dissipation function: <c>.WithDissipation((q, v) => c * v[0] * v[0] / 2)</c>.</summary>
    public MechanicalSystem WithDissipation(Func<IReadOnlyList<Expression>, IReadOnlyList<Expression>, Expression> rayleigh)
    {
        ArgumentNullException.ThrowIfNull(rayleigh);
        return (this with { Dissipation = (Dissipation + rayleigh([.. Coordinates], [.. Velocities])).Tidy() }).Verified();
    }

    /// <summary>The system with a holonomic constraint $\varphi(q) = 0$; initial values must satisfy it and its time derivative.</summary>
    public MechanicalSystem WithConstraint(Func<IReadOnlyList<Expression>, Expression> constraint)
    {
        ArgumentNullException.ThrowIfNull(constraint);
        return WithConstraint((_, q) => constraint(q));
    }

    /// <summary>The system with a time-dependent holonomic constraint $\varphi(t, q) = 0$.</summary>
    public MechanicalSystem WithConstraint(Func<Expression, IReadOnlyList<Expression>, Expression> constraint)
    {
        ArgumentNullException.ThrowIfNull(constraint);
        var phi = constraint(Time, [.. Coordinates]);
        RequireNames(phi);
        if (Velocities.Any(v => phi.DependsOn(v.Name)) || !Coordinates.Any(q => phi.DependsOn(q.Name)))
        {
            throw new ArgumentException("A holonomic constraint depends on the coordinates (and time) only.", nameof(constraint));
        }

        return this with { Constraints = Constraints.Add(phi.Tidy()) };
    }

    internal static Expression Partial(Expression e, VariableExpression v)
    {
        using (Steps.Suppress())
        {
            return e.DependsOn(v.Name) ? e.Differentiate(v.Name).Tidy() : Zero;
        }
    }

    internal static Expression Simple(Expression e) => LinearInHighest.Neat(e, LinearInHighest.SeveralAngles([e]));

    // d/dt of a function of t, q and v along a motion with the accelerations a
    private Expression Total(Expression e, IReadOnlyList<Expression> a)
    {
        var sum = Partial(e, Time);
        for (int i = 0; i < N; i++)
        {
            var dq = Partial(e, Coordinates[i]);
            var dv = Partial(e, Velocities[i]);
            if (!dq.IsZero)
            {
                sum += dq * Velocities[i];
            }

            if (!dv.IsZero)
            {
                sum += dv * a[i];
            }
        }

        return sum.Tidy();
    }

    /// <summary>The momenta $p_i = \partial L/\partial \dot q_i$.</summary>
    public ImmutableArray<Expression> Momenta => [.. Velocities.Select(v => Simple(Partial(Lagrangian, v)))];

    /// <summary>The mass matrix $M_{ij} = \partial^2 L / \partial \dot q_i \partial \dot q_j$.</summary>
    public Matrix MassMatrix
    {
        get
        {
            var m = new Expression[N, N];
            for (int i = 0; i < N; i++)
            {
                var p = Partial(Lagrangian, Velocities[i]);
                for (int j = 0; j < N; j++)
                {
                    m[i, j] = Simple(Partial(p, Velocities[j]));
                }
            }

            return new Matrix(m);
        }
    }

    // Q - ∂R/∂v
    internal Expression Applied(int i) => ((Forces.IsEmpty ? Zero : Forces[i]) - Partial(Dissipation, Velocities[i])).Tidy();

    internal ImmutableArray<VariableExpression> MultiplierVariables
        => [.. Enumerable.Range(1, Constraints.Length).Select(k => Multiplier(Constraints.Length == 1 ? "lambda" : $"lambda{k}"))];

    /// <summary>
    /// The equations of motion
    /// $\frac{d}{dt}\frac{\partial L}{\partial \dot q_i} - \frac{\partial L}{\partial q_i} - Q_i + \frac{\partial R}{\partial \dot q_i}
    /// - \sum_k \lambda_k \frac{\partial \varphi_k}{\partial q_i} = 0$, one expression per coordinate.
    /// </summary>
    public EulerLagrangeEquations EquationsOfMotion()
    {
        var captured = Steps.Capture(() =>
        {
            Steps.Add("Lagrangian L = T - V", Lagrangian, "given");
            var lambda = MultiplierVariables;
            var equations = new List<Expression>();
            for (int i = 0; i < N; i++)
            {
                var p = Partial(Lagrangian, Velocities[i]);
                Steps.Add($"momentum ∂L/∂{Velocities[i].Name}", Simple(p), "partial derivative");
                var e = Total(p, [.. Accelerations]) - Partial(Lagrangian, Coordinates[i]) - Applied(i);
                for (int k = 0; k < Constraints.Length; k++)
                {
                    e -= lambda[k] * Partial(Constraints[k], Coordinates[i]);
                }

                e = Simple(e);
                Steps.Add($"equation of motion for {Coordinates[i].Name} (= 0)", e, "d/dt ∂L/∂v - ∂L/∂q = Q");
                equations.Add(e);
            }

            return equations.ToImmutableArray();
        });
        return new EulerLagrangeEquations(captured.Value) { Steps = captured.Steps };
    }

    // the second time derivative of the constraints, linear in the accelerations
    internal IEnumerable<Expression> ConstraintAccelerations()
        => Constraints.Select(phi =>
        {
            var first = Total(phi, [.. Accelerations.Select(_ => (Expression)Zero)]);
            return Total(first, [.. Accelerations]);
        });

    /// <summary>
    /// The equations of motion solved for the accelerations (and the multipliers). The formulas hold where the determinant of the
    /// mass matrix (bordered by the constraint gradients), returned with them, is not zero.
    /// </summary>
    /// <exception cref="InvalidOperationException">That determinant vanishes identically: the mass matrix is singular (a coordinate
    /// without inertia) or the constraints are dependent.</exception>
    public MechanicalAccelerations Solve()
    {
        VariableExpression[] unknowns = [.. Accelerations, .. MultiplierVariables];
        List<Expression> equations = [.. EquationsOfMotion().Equations, .. ConstraintAccelerations()];
        var (values, coefficients) = LinearInHighest.Solve(equations, unknowns, "The mass matrix is singular");
        using var quiet = Steps.Suppress();
        return new MechanicalAccelerations([.. values.Take(N)], [.. values.Skip(N)], Simple(LinearSystems.Determinant(new Matrix(coefficients))))
        { Coordinates = Coordinates };
    }

    /// <summary>
    /// The system of first order in $(q, \dot q)$ for <see cref="DifferentialSystemSolver"/>: closed forms for linear systems,
    /// otherwise <c>.At(0, ...).ValueAt(t)</c> integrates with the adaptive Dormand-Prince method. The functions are $q$, then $\dot q$.
    /// </summary>
    public DifferentialSystemSolution FirstOrder()
    {
        if (ByObjects && AllLetters().Any(s => s.ToString() == "t" && !s.Equals(Time.Symbol)))
        {
            throw new InvalidOperationException("FirstOrder() calls its time t, and the system has a letter t; rename it or pass it as time:.");
        }

        var a = Solve().Accelerations;
        int n = N;
        return Solver.DifferentialSystem(2 * n, (t, u) => [.. u.Skip(n), .. a.Select(e => Placed(e, t, u, n))]);
    }

    private Expression Placed(Expression e, Expression t, IReadOnlyList<Expression> u, int n)
    {
        e = e.Substitute(Time.Name, Expression.Variable("__t"));
        for (int i = 0; i < n; i++)
        {
            e = e.Substitute(Velocities[i].Name, Expression.Variable($"__v{i}")).Substitute(Coordinates[i].Name, Expression.Variable($"__q{i}"));
        }

        for (int i = 0; i < n; i++)
        {
            e = e.Substitute($"__v{i}", u[n + i]).Substitute($"__q{i}", u[i]);
        }

        return e.Substitute("__t", t);
    }

    /// <summary>The energy function $h = \sum_i \dot q_i\,\partial L/\partial \dot q_i - L$; it is $T + V$ if $T$ is quadratic in the velocities.</summary>
    public Expression Energy
    {
        get
        {
            Expression h = -Lagrangian;
            for (int i = 0; i < N; i++)
            {
                h += Velocities[i] * Partial(Lagrangian, Velocities[i]);
            }

            return Simple(h);
        }
    }

    private bool TimeIndependent(Expression e) => !e.DependsOn(Time.Name);

    /// <summary>
    /// Quantities that are constant along every motion, recognised from the form of the system: momenta of cyclic coordinates and the
    /// energy function if nothing depends on time and there are no forces. Others exist; test one with <see cref="IsConserved"/>.
    /// </summary>
    public ImmutableArray<FirstIntegral> ConservedQuantities()
    {
        var found = ImmutableArray.CreateBuilder<FirstIntegral>();
        for (int i = 0; i < N; i++)
        {
            var q = Coordinates[i];
            if (!Lagrangian.DependsOn(q.Name) && Applied(i).IsZero && !Constraints.Any(c => c.DependsOn(q.Name)))
            {
                found.Add(new FirstIntegral(Simple(Partial(Lagrangian, Velocities[i])), $"{q.Name} is cyclic: its momentum is constant"));
            }
        }

        if (TimeIndependent(Lagrangian) && Dissipation.IsZero && Forces.All(f => f.IsZero) && Constraints.All(TimeIndependent))
        {
            found.Add(new FirstIntegral(Energy, "nothing depends on time: the energy function is constant"));
        }

        return found.ToImmutable();
    }

    /// <summary>True if $\frac{d}{dt} f(t, q, \dot q) = 0$ along every motion (accelerations from <see cref="Solve"/>).</summary>
    public bool IsConserved(Expression quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        RequireNames(quantity);
        var rate = Total(quantity, Solve().Accelerations);
        using (Steps.Suppress())
        {
            return SymbolicIdentity.IsZero(Simple(rate));
        }
    }

    /// <summary>
    /// The Legendre transform $H(q, p, t) = \sum p_i \dot q_i - L$ for $L$ quadratic in the velocities,
    /// $L = \frac12 \dot q^T M \dot q + b^T \dot q + L_0$, so $\dot q = M^{-1}(p - b)$ and $H = \frac12 (p - b)^T M^{-1} (p - b) - L_0$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$L$ is not quadratic in the velocities, $M$ is singular, or there are constraints or forces.</exception>
    public HamiltonianSystem Hamiltonian()
    {
        if (Constraints.Length > 0 || !Dissipation.IsZero || Forces.Any(f => !f.IsZero))
        {
            throw new InvalidOperationException("The Hamiltonian is built for systems without constraints, damping and external forces.");
        }

        var (mass, linear, rest) = Quadratic();
        var p = ByObjects ? Conjugates : Mechanics.Momenta(Coordinates);
        var equations = new List<Expression>();
        for (int i = 0; i < N; i++)
        {
            Expression e = linear[i] - p[i];
            for (int j = 0; j < N; j++)
            {
                e += mass[i, j] * Velocities[j];
            }

            equations.Add(e);
        }

        var (v, _) = LinearInHighest.Solve(equations, Velocities, "The mass matrix is singular");
        Expression h = Zero;
        for (int i = 0; i < N; i++)
        {
            h += (p[i] - linear[i]) * v[i] / 2;
        }

        h = Simple(h - rest);
        Steps.Add("Hamiltonian H (Legendre transform of L)", h, "H = p·v - L with v = M⁻¹(p - b)");
        return new HamiltonianSystem { Time = Time, Coordinates = Coordinates, Momenta = p, Hamiltonian = h, ByObjects = ByObjects, Masses = Masses };
    }

    // L = v·M v / 2 + b·v + L0
    internal (Expression[,] Mass, Expression[] Linear, Expression Free) Quadratic()
    {
        var m = new Expression[N, N];
        var b = new Expression[N];
        var massMatrix = MassMatrix;
        Expression AtRest(Expression e)
        {
            foreach (var v in Velocities)
            {
                e = e.Substitute(v.Name, Zero);
            }

            return Simple(e);
        }

        var rest = AtRest(Lagrangian);
        Expression check = Lagrangian - rest;
        for (int i = 0; i < N; i++)
        {
            b[i] = AtRest(Partial(Lagrangian, Velocities[i]));
            check -= b[i] * Velocities[i];
            for (int j = 0; j < N; j++)
            {
                m[i, j] = massMatrix[i, j];
                if (Velocities.Any(v => m[i, j].DependsOn(v.Name)))
                {
                    throw new InvalidOperationException("L is not quadratic in the velocities; the Legendre transform is not solved in general.");
                }

                check -= m[i, j] * Velocities[i] * Velocities[j] / 2;
            }
        }

        using (Steps.Suppress())
        {
            if (!SymbolicIdentity.IsZero(Simple(check)))
            {
                throw new InvalidOperationException("L is not quadratic in the velocities; the Legendre transform is not solved in general.");
            }
        }

        return (m, b, rest);
    }
}
