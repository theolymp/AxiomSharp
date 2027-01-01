using AxiomSharp.Calculus;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Physics;

/// <summary>The linear equations $M \ddot x + C \dot x + K x = 0$ for small deviations $x$ from an equilibrium.</summary>
public sealed record Linearization(Matrix Mass, Matrix Damping, Matrix Stiffness);

/// <summary>
/// A normal mode $x = v\,(a \cos\omega t + b \sin\omega t)$ with $K v = \omega^2 M v$. A negative $\omega^2$ means the equilibrium is
/// unstable in this direction; zero means a free motion.
/// </summary>
/// <param name="SquaredFrequency">$\omega^2$, exact (radicals or <c>RootOf</c> where needed).</param>
/// <param name="Frequency">The angular frequency $\omega = \sqrt{\omega^2}$; <c>null</c> if $\omega^2$ is a negative number.
/// With letters it is real only where $\omega^2 \ge 0$.</param>
/// <param name="Shapes">A basis of the amplitude vectors $v$.</param>
public sealed record NormalMode(Expression SquaredFrequency, Expression? Frequency, ImmutableArray<ImmutableArray<Expression>> Shapes)
{
    internal ImmutableArray<VariableExpression> Coordinates { get; init; } = [];

    /// <summary>The amplitude of a coordinate in one of the shapes: <c>mode.Amplitude(b)</c>.</summary>
    /// <exception cref="ArgumentException">The variable is not a coordinate of the system.</exception>
    public Expression Amplitude(VariableExpression coordinate, int shape = 0) => Shapes[shape][CoordinateVariables.IndexOf(Coordinates, coordinate)];

    /// <summary>$\omega^2$ and the shapes.</summary>
    public override string ToString()
        => $"ω² = {SquaredFrequency}: {string.Join(", ", Shapes.Select(s => "(" + string.Join(", ", s) + ")"))}";
}

public sealed partial record MechanicalSystem
{
    // e at rest in the configuration q0: v = a = 0, q = q0
    private Expression Rest(Expression e, Expression[]? q0)
    {
        for (int i = 0; i < N; i++)
        {
            e = e.Substitute(Accelerations[i].Name, Zero).Substitute(Velocities[i].Name, Zero);
        }

        if (q0 is not null)
        {
            // through placeholders, so a value that names a coordinate is not substituted again
            for (int i = 0; i < N; i++)
            {
                e = e.Substitute(Coordinates[i].Name, Expression.Variable($"__q{i}"));
            }

            for (int i = 0; i < N; i++)
            {
                e = e.Substitute($"__q{i}", q0[i]);
            }
        }

        return Simple(e);
    }

    private void RequireUnconstrained(string what)
    {
        if (Constraints.Length > 0)
        {
            throw new InvalidOperationException($"{what} is not built for constrained systems: choose independent coordinates.");
        }
    }

    /// <summary>
    /// The equilibrium conditions (equations of motion at $\dot q = \ddot q = 0$) solved for the coordinates by <see cref="Solver"/>.
    /// Check <c>Status</c>: the list of points is complete only if it says so.
    /// </summary>
    public ProblemSolution Equilibria()
    {
        RequireUnconstrained("The equilibrium search");
        var forces = EquationsOfMotion().Equations.Select(e => Rest(e, null)).Where(e => !e.IsZero).ToArray();
        if (forces.Any(e => e.DependsOn(Time.Name)))
        {
            throw new InvalidOperationException("The forces depend on time: there is no equilibrium condition independent of t.");
        }

        return forces.Length == 0
            ? throw new InvalidOperationException("No force acts at rest: every configuration is an equilibrium.")
            : Solver.Solve([.. forces.Select(e => (e, Zero))], VariableList.Of([.. Coordinates]));
    }

    // pairs by coordinate, in the order of the coordinates
    private Expression[] InOrder(ReadOnlySpan<(VariableExpression Coordinate, Expression Value)> at)
    {
        var values = new Expression?[N];
        foreach (var (coordinate, value) in at)
        {
            int i = CoordinateVariables.IndexOf(Coordinates, coordinate);
            values[i] = values[i] is null ? value : throw new ArgumentException($"{coordinate.Name} has two values.", nameof(at));
        }

        int missing = Array.IndexOf(values, null);
        return missing >= 0 ? throw new ArgumentException($"The coordinate {Coordinates[missing].Name} has no value.", nameof(at)) : values.Select(v => v!).ToArray();
    }

    /// <summary><see cref="IsEquilibrium(Expression[])"/> by coordinate: <c>system.IsEquilibrium((a, 0), (b, Fn.Pi))</c>.</summary>
    public bool IsEquilibrium(params ReadOnlySpan<(VariableExpression Coordinate, Expression Value)> at) => IsEquilibrium(InOrder(at));

    /// <summary><see cref="Linearize(Expression[])"/> by coordinate; the matrices are in the order of <see cref="Coordinates"/>.</summary>
    public Linearization Linearize(params ReadOnlySpan<(VariableExpression Coordinate, Expression Value)> at) => Linearize(InOrder(at));

    /// <summary><see cref="NormalModes(Expression[])"/> by coordinate: <c>system.NormalModes((a, 0), (b, 0))</c>.</summary>
    public ImmutableArray<NormalMode> NormalModes(params ReadOnlySpan<(VariableExpression Coordinate, Expression Value)> at) => NormalModes(InOrder(at));

    /// <summary>True if the system can rest in the configuration $q_0$ at all times.</summary>
    public bool IsEquilibrium(params Expression[] q0)
    {
        ArgumentNullException.ThrowIfNull(q0);
        if (q0.Length != N)
        {
            throw new ArgumentException($"{N} coordinates need {N} values, not {q0.Length}.", nameof(q0));
        }

        var equations = EquationsOfMotion().Equations;
        using (Steps.Suppress())
        {
            return Constraints.All(c => SymbolicIdentity.IsZero(Rest(c, q0)))
                && (Constraints.Length > 0 || equations.All(e => SymbolicIdentity.IsZero(Rest(e, q0))));
        }
    }

    /// <summary>Linearises the equations of motion about the equilibrium $q_0$.</summary>
    /// <exception cref="ArgumentException">$q_0$ is not an equilibrium.</exception>
    public Linearization Linearize(params Expression[] q0)
    {
        RequireUnconstrained("Linearisation");
        if (!IsEquilibrium(q0))
        {
            throw new ArgumentException("This configuration is not an equilibrium.", nameof(q0));
        }

        var equations = EquationsOfMotion().Equations;
        Matrix Jacobian(ImmutableArray<VariableExpression> by)
        {
            var m = new Expression[N, N];
            for (int i = 0; i < N; i++)
            {
                for (int j = 0; j < N; j++)
                {
                    m[i, j] = Rest(Partial(equations[i], by[j]), q0);
                    if (m[i, j].DependsOn(Time.Name))
                    {
                        throw new InvalidOperationException("The linearised equations have time-dependent coefficients.");
                    }
                }
            }

            return new Matrix(m);
        }

        return new Linearization(Jacobian(Accelerations), Jacobian(Velocities), Jacobian(Coordinates));
    }

    /// <summary>
    /// The normal modes about the equilibrium $q_0$: the roots of $\det(K - \omega^2 M) = 0$ with their amplitude vectors. Rational
    /// matrices give rationals, square roots or <c>RootOf</c>; with letters the closed forms of the eigenvalue solver are used.
    /// </summary>
    /// <exception cref="InvalidOperationException">The linearisation has velocity terms or unsymmetric matrices, the mass matrix is
    /// singular, or not all roots are found with letters.</exception>
    public ImmutableArray<NormalMode> NormalModes(params Expression[] q0)
    {
        var (mass, damping, stiffness) = Linearize(q0);
        using var quiet = Steps.Suppress();
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j < N; j++)
            {
                if (!SymbolicIdentity.IsZero(damping[i, j]))
                {
                    throw new InvalidOperationException("Damping or gyroscopic terms: there are no real normal modes. Use Linearize(q0).");
                }

                if (!SymbolicIdentity.IsZero(Simple(mass[i, j] - mass[j, i])) || !SymbolicIdentity.IsZero(Simple(stiffness[i, j] - stiffness[j, i])))
                {
                    throw new InvalidOperationException("The forces are not conservative: M and K must be symmetric for normal modes.");
                }
            }
        }

        var det = Simple(LinearSystems.Determinant(mass));
        if (SymbolicIdentity.IsZero(det))
        {
            throw new InvalidOperationException("The mass matrix is singular at this equilibrium.");
        }

        var lambda = Expression.Variable("__w2");
        var pencil = new Expression[N, N];
        bool numbers = true;
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j < N; j++)
            {
                pencil[i, j] = stiffness[i, j] - lambda * mass[i, j];
                numbers &= mass[i, j] is ConstantExpression && stiffness[i, j] is ConstantExpression;
            }
        }

        var roots = numbers ? NumberRoots(new Matrix(pencil), lambda) : LetterRoots(mass, stiffness);
        return [.. roots.Select(r => Mode(mass, stiffness, r.Value, r.Multiplicity) with { Coordinates = Coordinates })];
    }

    private static List<(Expression Value, int Multiplicity)> NumberRoots(Matrix pencil, VariableExpression lambda)
    {
        var characteristic = Simple(LinearSystems.Determinant(pencil));
        var found = new List<(Expression, int)>();
        foreach (var factor in PolynomialRoots.Factor(PolynomialRoots.CoefficientsOf(characteristic, lambda.Name)).Factors)
        {
            var c = factor.Factor.Coefficients.ToArray();
            if (c.Length == 2)
            {
                found.Add((Expression.Constant(-c[0] / c[1]), factor.Multiplicity));
            }
            else if (c.Length == 3 && c[1] * c[1] - 4 * c[2] * c[0] > 0)
            {
                var centre = Expression.Constant(-c[1] / (2 * c[2]));
                var spread = Fn.Sqrt(Expression.Constant((c[1] * c[1] - 4 * c[2] * c[0]) / (4 * c[2] * c[2])));
                found.Add(((centre - spread).Simplify(), factor.Multiplicity));
                found.Add(((centre + spread).Simplify(), factor.Multiplicity));
            }
            else
            {
                // symmetric K with positive definite M has real roots only; an indefinite M can have others
                var all = RootOfExpression.AllRoots([.. c]);
                if (all.Any(r => !r.IsReal))
                {
                    throw new InvalidOperationException("ω² is not real: the mass matrix is not positive definite.");
                }

                found.AddRange(all.Select(r => ((Expression)r, factor.Multiplicity)));
            }
        }

        // ascending; the order only, so approximated values are good enough
        var none = new Dictionary<string, Rational>();
        return [.. found.OrderBy(r => r.Item1.Evaluate(none))];
    }

    private List<(Expression Value, int Multiplicity)> LetterRoots(Matrix mass, Matrix stiffness)
    {
        var unknowns = Enumerable.Range(0, N).Select(i => Expression.Variable($"__x{i}")).ToArray();
        var reduced = new Expression[N, N];
        for (int j = 0; j < N; j++)
        {
            // column j of M⁻¹K
            var equations = Enumerable.Range(0, N).Select(i =>
            {
                Expression sum = -stiffness[i, j];
                for (int k = 0; k < N; k++)
                {
                    sum += mass[i, k] * unknowns[k];
                }

                return sum;
            }).ToList();
            var column = LinearInHighest.Solve(equations, unknowns, "The mass matrix is singular").Values;
            for (int i = 0; i < N; i++)
            {
                reduced[i, j] = column[i];
            }
        }

        var spectrum = Decompositions.SymbolicEigenvalues(new Matrix(reduced));
        return spectrum.IsComplete
            ? [.. spectrum.Eigenvalues.Select(e => Simple(SquareRoots(Simple(e)))).GroupBy(e => e).Select(g => (g.Key, g.Count()))]
            : throw new InvalidOperationException("The frequencies have no closed form with these letters: give them values.");
    }

    // sqrt(8 g^2) -> sqrt(8) g. The sign of g is unknown, but the quadratic formula yields both ±: as a set the roots are unchanged
    private static Expression SquareRoots(Expression e) => e switch
    {
        PowerExpression { Exponent: ConstantExpression { Value: var half } } p when half == new Rational(1, 2) => MonomialRoot(p.Base) ?? p,
        PowerExpression p => Expression.Pow(SquareRoots(p.Base), p.Exponent),
        AddExpression a => SquareRoots(a.Left) + SquareRoots(a.Right),
        SubtractExpression s => SquareRoots(s.Left) - SquareRoots(s.Right),
        MultiplyExpression m => SquareRoots(m.Left) * SquareRoots(m.Right),
        DivideExpression d => SquareRoots(d.Left) / SquareRoots(d.Right),
        NegateExpression n => -SquareRoots(n.Operand),
        _ => e,
    };

    private static Expression? MonomialRoot(Expression e) => e switch
    {
        ConstantExpression { Value: var c } when c > Rational.Zero => Fn.Sqrt(e).Simplify(),
        PowerExpression { Exponent: ConstantExpression { Value: var n } } p when n.Denominator == 1 && n.Numerator.IsEven
            => Expression.Pow(p.Base, Expression.Constant(n / 2)),
        MultiplyExpression m when MonomialRoot(m.Left) is { } l && MonomialRoot(m.Right) is { } r => l * r,
        DivideExpression d when MonomialRoot(d.Left) is { } l && MonomialRoot(d.Right) is { } r => l / r,
        _ => null,
    };

    private NormalMode Mode(Matrix mass, Matrix stiffness, Expression value, int multiplicity)
    {
        var a = new Expression[N, N];
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j < N; j++)
            {
                a[i, j] = Simple(stiffness[i, j] - value * mass[i, j]);
            }
        }

        Expression? frequency = value is ConstantExpression { Value: var w } && w < Rational.Zero ? null : Fn.Sqrt(value).Simplify();
        if (multiplicity > 1)
        {
            var basis = LinearSystems.NullSpace(new Matrix(a));
            return new NormalMode(value, frequency, [.. basis.Select(v => Enumerable.Range(0, N).Select(i => v[i]).ToImmutableArray())]);
        }

        // for a simple root every non-zero row of the adjugate spans the kernel
        for (int row = N - 1; row >= 0; row--)
        {
            var v = Enumerable.Range(0, N).Select(i => Simple(Cofactor(a, row, i))).ToArray();
            int lead = Array.FindIndex(v, e => !SymbolicIdentity.IsZero(e));
            if (lead >= 0)
            {
                return new NormalMode(value, frequency, [[.. v.Select((e, i) => i == lead ? Expression.Constant(Rational.One) : Simple(e / v[lead]))]]);
            }
        }

        throw new InvalidOperationException($"No amplitude vector found for ω² = {value}.");
    }

    private Expression Cofactor(Expression[,] a, int row, int column)
    {
        if (N == 1)
        {
            return Expression.Constant(Rational.One);
        }

        var minor = new Expression[N - 1, N - 1];
        for (int i = 0, r = 0; i < N; i++)
        {
            if (i == row)
            {
                continue;
            }

            for (int j = 0, c = 0; j < N; j++)
            {
                if (j != column)
                {
                    minor[r, c++] = a[i, j];
                }
            }

            r++;
        }

        var det = LinearSystems.Determinant(new Matrix(minor));
        return (row + column) % 2 == 0 ? det : -det;
    }
}
