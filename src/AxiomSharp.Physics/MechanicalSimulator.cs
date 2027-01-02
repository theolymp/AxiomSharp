using System.Numerics;
using AxiomSharp.Core.Compilation;

namespace AxiomSharp.Physics;

/// <summary>
/// Fixed-step simulation of a mechanical system with a symplectic method: Störmer-Verlet if the kinetic and potential parts separate,
/// otherwise the implicit midpoint rule (in $(q, p)$; with constraints in $(q, \dot q)$). <see cref="Step"/> does not allocate, so it
/// can drive a real-time loop. The numbers are of the type <typeparamref name="T"/> and therefore approximate; watch
/// <see cref="EnergyDrift"/> and <see cref="ConstraintViolation"/>. For adaptive error control use <c>FirstOrder()</c>.
/// </summary>
public sealed partial class MechanicalSimulator<T> where T : INumber<T>
{
    private readonly int _n;
    private readonly int _multipliers;
    private readonly T _h;
    private readonly ImmutableArray<VariableExpression> _coordinates;
    // velocities, or momenta for a Hamiltonian system
    private readonly ImmutableArray<VariableExpression> _conjugates;
    private readonly T _half;
    private readonly T _tolerance;
    private readonly Kind _kind;

    // Lagrangian: (M, b, K) from (t, q) and (force) from (t, q, v); Hamiltonian: (dH/dp, dH/dq) from (t, q, p)
    private readonly CompiledFunction<T>? _mass;
    private readonly CompiledFunction<T> _force;
    private readonly CompiledFunction<T> _energy;
    private readonly CompiledFunction<T>? _constraint;

    private readonly T[] _z;
    private readonly T[] _next;
    private readonly T[] _guess;
    private readonly T[] _middle;
    private readonly T[] _rate;
    private readonly T[] _arguments;
    private readonly T[] _massValues;
    private readonly T[] _forceValues;
    private readonly T[] _matrix;
    private readonly T[] _solution;
    private readonly T[] _velocity;
    private readonly T[] _scalar = new T[1];
    private readonly T[] _violation;
    private long _steps;
    private bool _started;

    internal enum Kind { Lagrangian, Constrained, Hamiltonian }

    internal MechanicalSimulator(T step, Kind kind, int n, int multipliers, bool separable, CompiledFunction<T>? mass, CompiledFunction<T> force,
        CompiledFunction<T> energy, CompiledFunction<T>? constraint, ImmutableArray<VariableExpression> coordinates,
        ImmutableArray<VariableExpression> conjugates)
    {
        if (!T.IsFinite(step) || step <= T.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(step), "The step must be a positive number.");
        }

        _h = step;
        _coordinates = coordinates;
        _conjugates = conjugates;
        _half = T.One / (T.One + T.One);
        _kind = kind;
        _n = n;
        _multipliers = multipliers;
        IsSeparable = separable;
        _mass = mass?.Prepare();
        _force = force.Prepare();
        _energy = energy.Prepare();
        _constraint = constraint?.Prepare();
        _tolerance = typeof(T) == typeof(decimal) ? T.CreateChecked(0.000000000000000000000001m)
            : T.CreateChecked(typeof(T) == typeof(double) ? 1e-13 : typeof(T) == typeof(float) ? 1e-5 : 1e-2);
        _z = new T[2 * n];
        _next = new T[2 * n];
        _guess = new T[2 * n];
        _middle = new T[2 * n];
        _rate = new T[2 * n];
        _arguments = new T[2 * n + 1];
        int size = n + multipliers;
        _massValues = new T[mass is null ? 0 : mass.OutputCount];
        _forceValues = new T[force.OutputCount];
        _matrix = new T[size * size];
        _solution = new T[size];
        _velocity = new T[n];
        _violation = new T[2 * multipliers];
    }

    /// <summary>
    /// A further run of the same system, not yet started: it shares the compiled functions and has its own state, so
    /// that runs with different initial values cost no compilation and may proceed in parallel, one simulator per thread.
    /// </summary>
    public MechanicalSimulator<T> Fork()
        => new MechanicalSimulator<T>(_h, _kind, _n, _multipliers, IsSeparable, _mass, _force, _energy, _constraint,
            _coordinates, _conjugates).WithContacts(_contacts, _gaps);

    private bool IsSeparable { get; }

    /// <summary>The integration method.</summary>
    public SymplecticMethod Method => IsSeparable ? SymplecticMethod.StoermerVerlet : SymplecticMethod.ImplicitMidpoint;

    /// <summary>The step in seconds: the time that one <see cref="Step"/> advances.</summary>
    public T StepSize => _h;

    /// <summary>
    /// The present value of a coordinate, <c>run[a]</c>, of its velocity, <c>run[system.Velocity(a)]</c>, or for a Hamiltonian system
    /// of its momentum, <c>run[system.Momentum(a)]</c>. Reading does not allocate.
    /// </summary>
    /// <exception cref="ArgumentException">The variable does not belong to the system.</exception>
    public T this[VariableExpression variable]
    {
        get
        {
            var (index, conjugate) = Slot(variable);
            return !conjugate ? _z[index] : _kind == Kind.Hamiltonian ? _z[_n + index] : Velocity[index];
        }
    }

    /// <summary>The time in seconds: number of steps times the step.</summary>
    public T Time => T.CreateChecked(_steps) * _h;

    /// <summary>The coordinates; a view of the state.</summary>
    public ReadOnlySpan<T> Position => _z.AsSpan(0, _n);

    /// <summary>The velocities (for a Hamiltonian system $\partial H/\partial p$); a view that the next call overwrites.</summary>
    public ReadOnlySpan<T> Velocity
    {
        get
        {
            if (_kind == Kind.Constrained || (_kind == Kind.Lagrangian && IsSeparable))
            {
                return _z.AsSpan(_n, _n);
            }

            Rate(Time, _z, _rate);
            return _rate.AsSpan(0, _n);
        }
    }

    /// <summary>The energy function now.</summary>
    public T Energy { get; private set; } = T.Zero;

    /// <summary>The energy at the start.</summary>
    public T InitialEnergy { get; private set; } = T.Zero;

    /// <summary>The largest $|E - E_0|$ seen; meaningful if the energy is conserved.</summary>
    public T EnergyDrift { get; private set; } = T.Zero;

    /// <summary>The largest $|\varphi_k(q)|$ seen; the midpoint rule does not project back onto the constraints.</summary>
    public T ConstraintViolation { get; private set; } = T.Zero;

    /// <summary>
    /// Sets time 0 and the state by variable: <c>.Start((a, 2.0), (system.Velocity(a), 1.0), (b, 0.5))</c>. Every coordinate needs a
    /// value; a velocity (momentum for a Hamiltonian system) that is not given is zero. With constraints the values must satisfy them.
    /// </summary>
    /// <exception cref="ArgumentException">A coordinate has no value, a variable is given twice or does not belong to the system.</exception>
    public MechanicalSimulator<T> Start(params ReadOnlySpan<(VariableExpression Variable, T Value)> initial)
    {
        var position = new T[_n];
        var other = new T[_n];
        Array.Fill(other, T.Zero);
        var given = new bool[2 * _n];
        foreach (var (variable, value) in initial)
        {
            var (index, conjugate) = Slot(variable);
            int slot = conjugate ? _n + index : index;
            if (given[slot])
            {
                throw new ArgumentException($"{variable.Name} has two initial values.", nameof(initial));
            }

            given[slot] = true;
            (conjugate ? other : position)[index] = value;
        }

        int missing = Array.IndexOf(given, false, 0, _n);
        return missing >= 0
            ? throw new ArgumentException($"The coordinate {_coordinates[missing].Name} has no initial value.", nameof(initial))
            : Start(position, other);
    }

    private (int Index, bool Conjugate) Slot(VariableExpression variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        for (int i = 0; i < _n; i++)
        {
            if (_coordinates[i].Symbol.Equals(variable.Symbol))
            {
                return (i, false);
            }

            if (_conjugates[i].Symbol.Equals(variable.Symbol))
            {
                return (i, true);
            }
        }

        var what = _kind == Kind.Hamiltonian ? "momentum" : "velocity";
        throw new ArgumentException(
            $"'{variable.Name}' is neither a coordinate nor a {what} of this system (coordinates: {string.Join(", ", _coordinates.Select(q => q.Name))}).",
            nameof(variable));
    }

    /// <summary>
    /// Sets time 0, coordinates and velocities (momenta for a Hamiltonian system) in the order of the coordinates. With constraints the values must satisfy them.
    /// </summary>
    public MechanicalSimulator<T> Start(ReadOnlySpan<T> position, ReadOnlySpan<T> velocity)
    {
        if (position.Length != _n || velocity.Length != _n)
        {
            throw new ArgumentException($"{_n} coordinates need {_n} values and {_n} velocities.");
        }

        for (int i = 0; i < _n; i++)
        {
            if (!T.IsFinite(position[i]) || !T.IsFinite(velocity[i]))
            {
                throw new ArgumentException("The initial values must be finite.");
            }
        }

        _steps = 0;
        _started = false;
        position.CopyTo(_z);
        velocity.CopyTo(_z.AsSpan(_n));
        if (_kind == Kind.Lagrangian)
        {
            // checks the mass matrix; the midpoint rule then carries the momenta p = M v + b
            Arguments(T.Zero, _z);
            _mass!.InvokeInto(_arguments.AsSpan(0, _n + 1), _massValues);
            _force.InvokeInto(_arguments, _forceValues);
            Solve(_forceValues);
            if (!IsSeparable)
            {
                for (int i = 0; i < _n; i++)
                {
                    T p = _massValues[_n * _n + i];
                    for (int j = 0; j < _n; j++)
                    {
                        p += _massValues[i * _n + j] * velocity[j];
                    }

                    _z[_n + i] = p;
                }
            }
        }

        if (_constraint is not null)
        {
            Arguments(T.Zero, _z);
            _constraint.InvokeInto(_arguments, _violation);
            var limit = _tolerance * T.CreateChecked(typeof(T) == typeof(double) || typeof(T) == typeof(decimal) ? 100000 : 10);
            foreach (var v in _violation)
            {
                if (!(T.Abs(v) <= limit))
                {
                    throw new ArgumentException("The initial values do not satisfy the constraints and their time derivatives.");
                }
            }
        }

        StartContacts();
        _started = true;
        InitialEnergy = Energy = EnergyNow(T.Zero);
        EnergyDrift = T.Zero;
        ConstraintViolation = T.Zero;
        return this;
    }

    /// <summary>Advances by one step without allocating.</summary>
    public void Step()
    {
        if (!_started)
        {
            throw new InvalidOperationException("Call Start first.");
        }

        if (_contacts.Length == 0)
        {
            Advance(Time, _h);
        }
        else
        {
            ContactStep();
        }

        _steps++;
        Energy = EnergyNow(Time);
        EnergyDrift = T.Max(EnergyDrift, T.Abs(Energy - InitialEnergy + EnergyLostToImpacts));
        if (_constraint is not null)
        {
            Arguments(Time, _z);
            _constraint.InvokeInto(_arguments, _violation);
            for (int k = 0; k < _multipliers; k++)
            {
                ConstraintViolation = T.Max(ConstraintViolation, T.Abs(_violation[k]));
            }
        }
    }

    /// <summary>Advances by several steps.</summary>
    public MechanicalSimulator<T> Run(int steps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        for (int i = 0; i < steps; i++)
        {
            Step();
        }

        return this;
    }

    private void Arguments(T t, T[] z)
    {
        _arguments[0] = t;
        z.CopyTo(_arguments, 1);
    }

    // velocities from momenta: solves M v = p - b into _velocity
    private void FromMomenta(T t, T[] z)
    {
        Arguments(t, z);
        _mass!.InvokeInto(_arguments.AsSpan(0, _n + 1), _massValues);
        for (int i = 0; i < _n; i++)
        {
            _solution[i] = z[_n + i] - _massValues[_n * _n + i];
        }

        Eliminate(_n);
        _solution.AsSpan(0, _n).CopyTo(_velocity);
    }

    // solves M x = f (with the constraint rows) into _solution
    private void Solve(T[] rightSide)
    {
        int size = _n + _multipliers;
        rightSide.AsSpan(0, size).CopyTo(_solution);
        Eliminate(size);
    }

    // Gaussian elimination with partial pivoting of the matrix in _massValues against _solution
    private void Eliminate(int size)
    {
        _massValues.AsSpan(0, size * size).CopyTo(_matrix);
        for (int c = 0; c < size; c++)
        {
            int pivot = c;
            for (int r = c + 1; r < size; r++)
            {
                if (T.Abs(_matrix[r * size + c]) > T.Abs(_matrix[pivot * size + c]))
                {
                    pivot = r;
                }
            }

            if (_matrix[pivot * size + c] == T.Zero || !T.IsFinite(_matrix[pivot * size + c]))
            {
                throw new InvalidOperationException("The mass matrix is singular in this configuration.");
            }

            if (pivot != c)
            {
                for (int k = 0; k < size; k++)
                {
                    (_matrix[c * size + k], _matrix[pivot * size + k]) = (_matrix[pivot * size + k], _matrix[c * size + k]);
                }

                (_solution[c], _solution[pivot]) = (_solution[pivot], _solution[c]);
            }

            for (int r = c + 1; r < size; r++)
            {
                T factor = _matrix[r * size + c] / _matrix[c * size + c];
                for (int k = c; k < size; k++)
                {
                    _matrix[r * size + k] -= factor * _matrix[c * size + k];
                }

                _solution[r] -= factor * _solution[c];
            }
        }

        for (int r = size - 1; r >= 0; r--)
        {
            T sum = _solution[r];
            for (int k = r + 1; k < size; k++)
            {
                sum -= _matrix[r * size + k] * _solution[k];
            }

            _solution[r] = sum / _matrix[r * size + r];
        }
    }

    // dz/dt
    private void Rate(T t, T[] z, T[] rate)
    {
        switch (_kind)
        {
            case Kind.Hamiltonian:
                Arguments(t, z);
                _force.InvokeInto(_arguments, _forceValues);
                for (int i = 0; i < _n; i++)
                {
                    rate[i] = _forceValues[i];
                    rate[_n + i] = -_forceValues[_n + i];
                }

                break;
            case Kind.Lagrangian:
                FromMomenta(t, z);
                Arguments(t, z);
                _velocity.CopyTo(_arguments, _n + 1);
                _force.InvokeInto(_arguments, _forceValues);
                for (int i = 0; i < _n; i++)
                {
                    rate[i] = _velocity[i];
                    rate[_n + i] = _forceValues[_n + i];
                }

                break;
            default:
                Arguments(t, z);
                _mass!.InvokeInto(_arguments, _massValues);
                _force.InvokeInto(_arguments, _forceValues);
                Solve(_forceValues);
                for (int i = 0; i < _n; i++)
                {
                    rate[i] = z[_n + i];
                    rate[_n + i] = _solution[i];
                }

                break;
        }
    }

    // one step of length h from time t
    private void Advance(T t, T h)
    {
        if (IsSeparable)
        {
            Verlet(t, h);
        }
        else
        {
            Midpoint(t, h);
        }
    }

    private void Midpoint(T t, T h)
    {
        T middle = t + h * _half;
        Rate(t, _z, _rate);
        for (int i = 0; i < _z.Length; i++)
        {
            _guess[i] = _z[i] + h * _rate[i];
        }

        for (int iteration = 0; iteration < 100; iteration++)
        {
            for (int i = 0; i < _z.Length; i++)
            {
                _middle[i] = (_z[i] + _guess[i]) * _half;
            }

            Rate(middle, _middle, _rate);
            bool converged = true;
            for (int i = 0; i < _z.Length; i++)
            {
                _next[i] = _z[i] + h * _rate[i];
                if (!T.IsFinite(_next[i]))
                {
                    throw new InvalidOperationException("The simulation left the range of finite numbers: take a smaller step.");
                }

                converged &= T.Abs(_next[i] - _guess[i]) <= _tolerance * (T.One + T.Abs(_next[i]));
            }

            _next.CopyTo(_guess, 0);
            if (converged)
            {
                _next.CopyTo(_z, 0);
                return;
            }
        }

        throw new InvalidOperationException("The implicit midpoint iteration did not converge: take a smaller step.");
    }

    // kick, drift, kick; for a Hamiltonian system the second half of z holds p, otherwise v
    private void Verlet(T t, T h)
    {
        Kick(t, h);
        if (_kind == Kind.Hamiltonian)
        {
            Arguments(t + h * _half, _z);
            _force.InvokeInto(_arguments, _forceValues);
            for (int i = 0; i < _n; i++)
            {
                _z[i] += h * _forceValues[i];
            }
        }
        else
        {
            for (int i = 0; i < _n; i++)
            {
                _z[i] += h * _z[_n + i];
            }
        }

        Kick(t + h, h);
        for (int i = 0; i < _z.Length; i++)
        {
            if (!T.IsFinite(_z[i]))
            {
                throw new InvalidOperationException("The simulation left the range of finite numbers: take a smaller step.");
            }
        }
    }

    private void Kick(T t, T h)
    {
        Arguments(t, _z);
        _force.InvokeInto(_arguments, _forceValues);
        if (_kind == Kind.Hamiltonian)
        {
            for (int i = 0; i < _n; i++)
            {
                _z[_n + i] -= h * _half * _forceValues[_n + i];
            }

            return;
        }

        _mass!.InvokeInto(_arguments.AsSpan(0, _n + 1), _massValues);
        for (int i = 0; i < _n; i++)
        {
            _solution[i] = _forceValues[_n + i];
        }

        Eliminate(_n);
        for (int i = 0; i < _n; i++)
        {
            _z[_n + i] += h * _half * _solution[i];
        }
    }

    private T EnergyNow(T t)
    {
        if (_kind == Kind.Lagrangian && !IsSeparable)
        {
            FromMomenta(t, _z);
            Arguments(t, _z);
            _velocity.CopyTo(_arguments, _n + 1);
        }
        else
        {
            Arguments(t, _z);
        }

        _energy.InvokeInto(_arguments, _scalar);
        return _scalar[0];
    }
}
