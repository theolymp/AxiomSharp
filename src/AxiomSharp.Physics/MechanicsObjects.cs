using AxiomSharp.Calculus;
namespace AxiomSharp.Physics;

/// <summary>
/// The velocities (or momenta) of a system by coordinate object, as handed to the formula of a Lagrangian or Hamiltonian:
/// <c>v => (v[x] * v[x] + v[y] * v[y]) / 2</c>.
/// </summary>
public sealed class CoordinateVariables
{
    private readonly ImmutableArray<VariableExpression> _coordinates;
    private readonly ImmutableArray<VariableExpression> _values;

    internal CoordinateVariables(ImmutableArray<VariableExpression> coordinates, ImmutableArray<VariableExpression> values)
        => (_coordinates, _values) = (coordinates, values);

    /// <summary>The velocity (momentum) that belongs to the coordinate.</summary>
    /// <exception cref="ArgumentException">The variable is not a coordinate of the system.</exception>
    public VariableExpression this[VariableExpression coordinate] => _values[IndexOf(_coordinates, coordinate)];

    internal static int IndexOf(ImmutableArray<VariableExpression> coordinates, VariableExpression coordinate)
    {
        ArgumentNullException.ThrowIfNull(coordinate);
        for (int i = 0; i < coordinates.Length; i++)
        {
            if (coordinates[i].Symbol.Equals(coordinate.Symbol))
            {
                return i;
            }
        }

        var names = string.Join(", ", coordinates.Select(q => q.Name));
        throw new ArgumentException(coordinates.Any(q => q.Name == coordinate.Name)
            ? $"'{coordinate.Name}' is another variable than the coordinate of that name; pass the variable the system was built with."
            : $"'{coordinate.Name}' is not a coordinate of this system (coordinates: {names}).", nameof(coordinate));
    }
}

public static partial class Mechanics
{
    /// <summary>
    /// One degree of freedom with a variable as coordinate; the parameter of the formula is its velocity:
    /// <c>Mechanics.Lagrangian(y, v => v * v / 2 - g * y)</c> is free fall.
    /// </summary>
    /// <param name="coordinate">The coordinate; it has no fixed unit, the formula gives it one (coherent SI).</param>
    /// <param name="lagrangian">$L = T - V$ as a function of the velocity.</param>
    /// <param name="time">The variable that stands for the time in s, if $L$ depends on it explicitly.</param>
    public static MechanicalSystem Lagrangian(VariableExpression coordinate, Func<VariableExpression, Expression> lagrangian,
        VariableExpression? time = null)
    {
        ArgumentNullException.ThrowIfNull(coordinate);
        ArgumentNullException.ThrowIfNull(lagrangian);
        return Lagrangian([coordinate], v => lagrangian(v[coordinate]), time);
    }

    /// <summary>
    /// Several coordinates; the parameter of the formula gives the velocity of a coordinate:
    /// <c>Mechanics.Lagrangian([r, phi], v => (v[r] * v[r] + r * r * v[phi] * v[phi]) / 2 + 1 / r)</c>.
    /// </summary>
    /// <param name="coordinates">Distinct variables with distinct names.</param>
    /// <param name="lagrangian">$L = T - V$.</param>
    /// <param name="time">The variable that stands for the time in s, if $L$ depends on it explicitly.</param>
    /// <exception cref="ArgumentException">Two different variables of one name, or a coordinate given twice.</exception>
    public static MechanicalSystem Lagrangian(IReadOnlyList<VariableExpression> coordinates, Func<CoordinateVariables, Expression> lagrangian,
        VariableExpression? time = null)
    {
        ArgumentNullException.ThrowIfNull(lagrangian);
        var (q, v, a) = Derived(coordinates, time);
        return Built(q, v, a, time, lagrangian(new CoordinateVariables(q, v)));
    }

    /// <summary>
    /// Point masses whose Cartesian positions (m) are formulas in the coordinate variables, minus the potential energy (J):
    /// <c>Mechanics.Particles([a], [new PointMass(1.Kilograms(), Fn.Sin(a), -Fn.Cos(a))], -g * Fn.Cos(a))</c>.
    /// </summary>
    /// <param name="coordinates">Distinct variables with distinct names.</param>
    /// <param name="points">The masses and their positions.</param>
    /// <param name="potential">$V$ in J.</param>
    /// <param name="time">The variable that stands for the time in s, if positions or potential depend on it explicitly.</param>
    /// <exception cref="ArgumentException">Two different variables of one name, or a coordinate given twice.</exception>
    public static MechanicalSystem Particles(IReadOnlyList<VariableExpression> coordinates, IReadOnlyList<PointMass> points,
        Expression potential, VariableExpression? time = null)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(potential);
        var (q, v, a) = Derived(coordinates, time);
        List<Expression> inputs = [potential, .. points.SelectMany(p => p.Position.Prepend(p.Mass))];
        RequireDistinct([.. q, .. v, .. a, .. Given(time)], inputs);
        var clock = time ?? Fresh("t", Names([.. q, .. v, .. a], inputs));
        return Built(q, v, a, clock, Kinetic(clock, q, v, points) - potential) with { Masses = [.. points.Select(p => p.Mass)] };
    }

    /// <summary>
    /// A system given by its Hamiltonian; the parameter of the formula is the momentum:
    /// <c>Mechanics.Hamiltonian(x, p => p * p / 2 + x * x / 2)</c>.
    /// </summary>
    public static HamiltonianSystem Hamiltonian(VariableExpression coordinate, Func<VariableExpression, Expression> hamiltonian,
        VariableExpression? time = null)
    {
        ArgumentNullException.ThrowIfNull(coordinate);
        ArgumentNullException.ThrowIfNull(hamiltonian);
        return Hamiltonian([coordinate], p => hamiltonian(p[coordinate]), time);
    }

    /// <summary>Several coordinates; <c>p[x]</c> is the momentum of the coordinate <c>x</c>.</summary>
    /// <exception cref="ArgumentException">Two different variables of one name, or a coordinate given twice.</exception>
    public static HamiltonianSystem Hamiltonian(IReadOnlyList<VariableExpression> coordinates, Func<CoordinateVariables, Expression> hamiltonian,
        VariableExpression? time = null)
    {
        ArgumentNullException.ThrowIfNull(hamiltonian);
        var (q, _, _) = Derived(coordinates, time);
        ImmutableArray<VariableExpression> p = [.. q.Select(c => New("p_" + c.Name))];
        var h = hamiltonian(new CoordinateVariables(q, p));
        RequireDistinct([.. q, .. p, .. Given(time)], [h]);
        return new HamiltonianSystem
        {
            Time = time ?? Fresh("t", Names([.. q, .. p], [h])),
            Coordinates = q,
            Momenta = p,
            Hamiltonian = h.Tidy(),
            ByObjects = true,
        };
    }

    private static VariableExpression[] Given(VariableExpression? time) => time is null ? [] : [time];

    private static VariableExpression New(string name) => new(Symbol.Create(name));

    private static HashSet<string> Names(IEnumerable<VariableExpression> own, IEnumerable<Expression> expressions)
        => [.. own.Select(v => v.Name), .. expressions.SelectMany(e => e.GetSymbols()).Select(s => s.ToString()!)];

    internal static VariableExpression Fresh(string name, HashSet<string> taken)
    {
        var candidate = name;
        for (int k = 2; taken.Contains(candidate); k++)
        {
            candidate = $"{name}_({k})";
        }

        return New(candidate);
    }

    // the machinery identifies variables by name: two different symbols of one name would be taken for one another
    internal static void RequireDistinct(IEnumerable<VariableExpression> own, IEnumerable<Expression> expressions)
    {
        var twice = own.Select(v => v.Symbol).Concat(expressions.SelectMany(e => e.GetSymbols())).Distinct()
            .GroupBy(s => s.ToString()).FirstOrDefault(g => g.Count() > 1);
        if (twice is not null)
        {
            throw new ArgumentException(
                $"Two different variables are named '{twice.Key}' (coordinates, velocities d..., momenta p_..., time and letters must differ);"
                + " rename one of them, or pass the time variable as time:.");
        }
    }

    private static (ImmutableArray<VariableExpression> Q, ImmutableArray<VariableExpression> V, ImmutableArray<VariableExpression> A)
        Derived(IReadOnlyList<VariableExpression> coordinates, VariableExpression? time)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        ArgumentOutOfRangeException.ThrowIfLessThan(coordinates.Count, 1, nameof(coordinates));
        ImmutableArray<VariableExpression> q = [.. coordinates];
        foreach (var c in q)
        {
            ArgumentNullException.ThrowIfNull(c, nameof(coordinates));
        }

        VariableExpression[] given = [.. q, .. Given(time)];
        if (given.Select(c => c.Symbol).Distinct().Count() != given.Length)
        {
            throw new ArgumentException($"A variable is given twice as coordinate or time: {string.Join(", ", given.Select(c => c.Name))}.",
                nameof(coordinates));
        }

        ImmutableArray<VariableExpression> v = [.. q.Select(c => New("d" + c.Name))];
        ImmutableArray<VariableExpression> a = [.. q.Select(c => New("d2" + c.Name))];
        RequireDistinct([.. given, .. v, .. a], []);
        return (q, v, a);
    }

    private static MechanicalSystem Built(ImmutableArray<VariableExpression> q, ImmutableArray<VariableExpression> v,
        ImmutableArray<VariableExpression> a, VariableExpression? time, Expression l)
    {
        var letters = Names([.. q, .. v, .. a], [l]);
        var system = new MechanicalSystem
        {
            Time = time ?? Fresh("t", letters),
            Coordinates = q,
            Velocities = v,
            Accelerations = a,
            Lagrangian = l,
            ByObjects = true,
            Conjugates = [.. q.Select(c => Fresh("p_" + c.Name, letters))],
        }.Verified();
        return system with { Lagrangian = Checked(l.Tidy(), a) };
    }
}

public sealed partial record MechanicalSystem
{
    // built from variables: the names of all symbols are kept distinct
    internal bool ByObjects { get; init; }

    internal ImmutableArray<VariableExpression> Conjugates { get; init; } = [];

    private IEnumerable<Symbol> AllLetters()
        => new[] { Lagrangian, Dissipation }.Concat(Forces.IsEmpty ? [] : Forces).Concat(Constraints)
            .Concat(Contacts.Select(c => c.Gap)).SelectMany(e => e.GetSymbols());

    private void RequireNames(params Expression[] more)
    {
        if (ByObjects)
        {
            Mechanics.RequireDistinct([Time, .. Coordinates, .. Velocities, .. Accelerations],
                [Lagrangian, Dissipation, .. Forces, .. Constraints, .. Contacts.Select(c => c.Gap), .. more]);
        }
    }

    internal MechanicalSystem Verified()
    {
        RequireNames();
        return this;
    }

    private VariableExpression Multiplier(string name)
        => ByObjects ? Mechanics.Fresh(name, [.. AllLetters().Select(s => s.ToString()!), .. Coordinates.Select(q => q.Name)])
            : Expression.Variable(name);

    /// <summary>The velocity variable of a coordinate: <c>system.Velocity(a)</c>.</summary>
    /// <exception cref="ArgumentException">The variable is not a coordinate of this system.</exception>
    public VariableExpression Velocity(VariableExpression coordinate) => Velocities[CoordinateVariables.IndexOf(Coordinates, coordinate)];

    /// <summary>The acceleration variable of a coordinate.</summary>
    /// <exception cref="ArgumentException">The variable is not a coordinate of this system.</exception>
    public VariableExpression Acceleration(VariableExpression coordinate) => Accelerations[CoordinateVariables.IndexOf(Coordinates, coordinate)];

    /// <summary>The momentum $\partial L/\partial \dot q$ of a coordinate: <c>system.Momentum(a)</c>.</summary>
    /// <exception cref="ArgumentException">The variable is not a coordinate of this system.</exception>
    public Expression Momentum(VariableExpression coordinate) => Simple(Partial(Lagrangian, Velocity(coordinate)));

    /// <summary>The equation of motion (= 0) of a coordinate, one of <see cref="EquationsOfMotion"/>.</summary>
    /// <exception cref="ArgumentException">The variable is not a coordinate of this system.</exception>
    public Expression EquationOfMotion(VariableExpression coordinate)
    {
        int i = CoordinateVariables.IndexOf(Coordinates, coordinate);
        return EquationsOfMotion().Equations[i];
    }

    /// <summary>The system with a generalised force on one coordinate, added to those already there: <c>.WithForce(x, 4)</c>.</summary>
    /// <remarks>The force is in coherent SI units (N for a length, N m for an angle).</remarks>
    public MechanicalSystem WithForce(VariableExpression coordinate, Expression force)
    {
        ArgumentNullException.ThrowIfNull(force);
        int i = CoordinateVariables.IndexOf(Coordinates, coordinate);
        var forces = Forces.IsEmpty ? Enumerable.Repeat(Zero, N).ToArray() : [.. Forces];
        forces[i] = (forces[i] + force).Tidy();
        return (this with { Forces = [.. forces] }).Verified();
    }

    /// <summary>A generalised force that depends on velocities: <c>.WithForce(x, v => -c * v[x])</c>.</summary>
    public MechanicalSystem WithForce(VariableExpression coordinate, Func<CoordinateVariables, Expression> force)
    {
        ArgumentNullException.ThrowIfNull(force);
        return WithForce(coordinate, force(new CoordinateVariables(Coordinates, Velocities)));
    }

    /// <summary>The system with a Rayleigh dissipation function: <c>.WithDissipation(v => c * v[x] * v[x] / 2)</c>.</summary>
    public MechanicalSystem WithDissipation(Func<CoordinateVariables, Expression> rayleigh)
    {
        ArgumentNullException.ThrowIfNull(rayleigh);
        return (this with { Dissipation = (Dissipation + rayleigh(new CoordinateVariables(Coordinates, Velocities))).Tidy() }).Verified();
    }

    /// <summary>The system with a holonomic constraint $\varphi = 0$ in the coordinates (and time): <c>.WithConstraint(x * x + y * y - 1)</c>.</summary>
    public MechanicalSystem WithConstraint(Expression constraint)
    {
        ArgumentNullException.ThrowIfNull(constraint);
        return WithConstraint((_, _) => constraint);
    }
}
