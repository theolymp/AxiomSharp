using AxiomSharp.Core.Compilation;

namespace AxiomSharp.Physics;

/// <summary>One impact of a simulation run.</summary>
/// <param name="Time">The instant in seconds.</param>
/// <param name="Contact">The contact that was struck.</param>
/// <param name="ApproachSpeed">$-\dot g$ just before, in gap units per second.</param>
/// <param name="Impulse">$\lambda \ge 0$ in the jump of the generalised momenta $\Delta p = \lambda\,\nabla g$.</param>
/// <param name="EnergyLost">The mechanical energy lost; negative when a moving wall gives energy.</param>
/// <param name="CameToRest">The rebound was too slow: the contact stays closed until forces open it.</param>
public sealed record ContactImpact<T>(T Time, Contact Contact, T ApproachSpeed, T Impulse, T EnergyLost, bool CameToRest)
    where T : INumber<T>;

public sealed partial class MechanicalSimulator<T>
{
    private const int ImpactLimit = 1000;

    private ImmutableArray<Contact> _contacts = [];
    private CompiledFunction<T>[] _gaps = [];
    private T[] _gapValues = [];
    private T[] _floor = [];
    private bool[] _resting = [];
    private bool[] _crossing = [];
    private T[] _before = [];
    private T[] _gradient = [];
    private T[] _direction = [];
    private T[] _speed = [];
    // the resting contacts solved together: gradients, M^-1 gradients, the matrix G M^-1 G^T and its right side
    private T[] _rows = [];
    private T[] _columns = [];
    private T[] _coupling = [];
    private T[] _wanted = [];
    private T[] _lambda = [];
    private T[] _system = [];
    private int[] _active = [];
    private readonly List<ContactImpact<T>> _impacts = [];

    /// <summary>The impacts since <see cref="Start(ReadOnlySpan{T}, ReadOnlySpan{T})"/>, in order.</summary>
    public IReadOnlyList<ContactImpact<T>> Impacts => _impacts;

    /// <summary>
    /// The energy lost in impacts. For a system whose energy is otherwise conserved, <see cref="Energy"/> plus this stays at
    /// <see cref="InitialEnergy"/>; <see cref="EnergyDrift"/> measures the difference. A moving wall (a gap that depends on time)
    /// does work: an impact against it can raise the energy, and this is then negative.
    /// </summary>
    public T EnergyLostToImpacts { get; private set; } = T.Zero;

    /// <summary>Whether a contact is closed and resting.</summary>
    /// <exception cref="ArgumentException">The contact is not part of the system.</exception>
    public bool IsResting(Contact contact)
    {
        int i = _contacts.IndexOf(contact);
        return i < 0 ? throw new ArgumentException($"The contact {contact} is not part of the system.", nameof(contact)) : _resting[i];
    }

    /// <summary>The generalised momentum $p = \partial L/\partial\dot q$ of a coordinate at the current state.</summary>
    public T MomentumOf(VariableExpression coordinate)
    {
        var (index, _) = Slot(coordinate);
        if (_kind == Kind.Hamiltonian || (_kind == Kind.Lagrangian && !IsSeparable))
        {
            return _z[_n + index];
        }

        if (_kind == Kind.Constrained)
        {
            throw new NotSupportedException("Momenta are not available for constrained runs.");
        }

        Arguments(Time, _z);
        _mass!.InvokeInto(_arguments.AsSpan(0, _n + 1), _massValues);
        T p = _massValues[_n * _n + index];
        for (int j = 0; j < _n; j++)
        {
            p += _massValues[index * _n + j] * _z[_n + j];
        }

        return p;
    }

    internal MechanicalSimulator<T> WithContacts(ImmutableArray<Contact> contacts, CompiledFunction<T>[] gaps)
    {
        _contacts = contacts;
        _gaps = [.. gaps.Select(g => g.Prepare())];
        _gapValues = new T[_n + 4];
        _floor = new T[contacts.Length];
        _resting = new bool[contacts.Length];
        _crossing = new bool[contacts.Length];
        _before = new T[2 * _n];
        _gradient = new T[_n];
        _direction = new T[_n];
        _speed = new T[_n];
        int m = contacts.Length;
        _rows = new T[m * _n];
        _columns = new T[m * _n];
        _coupling = new T[m * m];
        _wanted = new T[m];
        _lambda = new T[m];
        _system = new T[m * (m + 1)];
        _active = new int[m];
        return this;
    }

    // closeness of a gap or an approach speed that counts as zero
    private T Touch => _tolerance * T.CreateChecked(100);

    // gap of contact c at (t, _z); the gradient, dg/dt, e and the rest speed stay in _gapValues
    private T Gap(int c, T t)
    {
        Arguments(t, _z);
        _gaps[c].InvokeInto(_arguments.AsSpan(0, _n + 1), _gapValues);
        return _gapValues[0];
    }

    private void LoadVelocity(T t)
    {
        if (IsSeparable)
        {
            _z.AsSpan(_n, _n).CopyTo(_speed);
        }
        else
        {
            FromMomenta(t, _z);
            _velocity.CopyTo(_speed, 0);
        }
    }

    // -dg/dt along the motion
    private T Approach(int c, T t)
    {
        LoadVelocity(t);
        Gap(c, t);
        T rate = _gapValues[_n + 1];
        for (int i = 0; i < _n; i++)
        {
            rate += _gapValues[1 + i] * _speed[i];
        }

        return -rate;
    }

    // M^-1 grad g into _direction, returns grad g . M^-1 grad g; _gradient holds grad g
    private T Direction(int c, T t)
    {
        Gap(c, t);
        _gapValues.AsSpan(1, _n).CopyTo(_gradient);
        Arguments(t, _z);
        _mass!.InvokeInto(_arguments.AsSpan(0, _n + 1), _massValues);
        _gradient.CopyTo(_solution, 0);
        Eliminate(_n);
        _solution.AsSpan(0, _n).CopyTo(_direction);
        T weight = T.Zero;
        for (int i = 0; i < _n; i++)
        {
            weight += _gradient[i] * _direction[i];
        }

        return weight > T.Zero ? weight
            : throw new InvalidOperationException($"The gap of the contact {_contacts[c]} does not depend on the coordinates here: no impulse can act.");
    }

    // changes dg/dt by (1 + e) * approach; returns the impulse
    private T Push(int c, T t, T approach, T e)
    {
        T lambda = (T.One + e) * approach / Direction(c, t);
        for (int i = 0; i < _n; i++)
        {
            _z[_n + i] += lambda * (IsSeparable ? _direction[i] : _gradient[i]);
        }

        return lambda;
    }

    private void StartContacts()
    {
        _impacts.Clear();
        EnergyLostToImpacts = T.Zero;
        for (int c = 0; c < _contacts.Length; c++)
        {
            T gap = Gap(c, T.Zero);
            T e = _gapValues[_n + 2], rest = _gapValues[_n + 3];
            if (!(e >= T.Zero && e <= T.One) || !(rest >= T.Zero))
            {
                throw new ArgumentException($"The contact {_contacts[c]} needs a restitution in [0, 1] and a rest speed that is not negative.");
            }

            if (!(gap >= -Touch))
            {
                throw new ArgumentException($"The initial values violate the contact {_contacts[c]}: the gap is {gap}.");
            }

            _resting[c] = gap <= Touch && T.Abs(Approach(c, T.Zero)) <= Touch;
        }
    }

    private void ContactStep()
    {
        T start = Time;
        T done = T.Zero;
        for (int events = 0; ; events++)
        {
            if (events > ImpactLimit)
            {
                throw Accumulation(start + done);
            }

            T t = start + done;
            T h = _h - done;
            _z.CopyTo(_before, 0);
            for (int c = 0; c < _contacts.Length; c++)
            {
                _floor[c] = T.Min(T.Zero, Gap(c, t));
            }

            Trial(t, h);
            if (!Crosses(t + h))
            {
                HoldResting(t + h);
                return;
            }

            // bisection: lo keeps every gap open, hi does not
            T lo = T.Zero, hi = h;
            for (int i = 0; i < 200; i++)
            {
                T middle = (lo + hi) * _half;
                if (middle <= lo || middle >= hi)
                {
                    break;
                }

                _before.CopyTo(_z, 0);
                Trial(t, middle);
                if (Crosses(t + middle))
                {
                    hi = middle;
                }
                else
                {
                    lo = middle;
                }
            }

            _before.CopyTo(_z, 0);
            Trial(t, hi);
            for (int c = 0; c < _contacts.Length; c++)
            {
                _crossing[c] = !_resting[c] && Gap(c, t + hi) < _floor[c];
            }

            _before.CopyTo(_z, 0);
            if (lo > T.Zero)
            {
                Trial(t, lo);
            }

            done += lo;
            Strike(start + done);
            if (done >= _h)
            {
                HoldResting(start + _h);
                return;
            }
        }
    }

    // one step with the resting contacts held: a body lying on a resting stack must not fall along with it, or its
    // contact would never be seen to close
    private void Trial(T t, T h)
    {
        Advance(t, h);
        Project(t + h, velocity: false);
        Project(t + h, velocity: true);
    }

    private bool Crosses(T t)
    {
        for (int c = 0; c < _contacts.Length; c++)
        {
            if (!_resting[c] && Gap(c, t) < _floor[c])
            {
                return true;
            }
        }

        return false;
    }

    // simultaneous and consequential impacts: one contact after the other, in the order of addition, until none approaches
    private void Strike(T t)
    {
        bool acted = false;
        int count = 0;
        bool again = true;
        while (again)
        {
            again = false;
            for (int c = 0; c < _contacts.Length; c++)
            {
                if (!_crossing[c] && !(Gap(c, t) <= Touch))
                {
                    continue;
                }

                T approach = Approach(c, t);
                Gap(c, t);
                T e = _gapValues[_n + 2], rest = _gapValues[_n + 3];
                // what is left below the rest speed at a resting contact is taken out together with the others
                if (!(approach > Touch) || (_resting[c] && approach <= rest))
                {
                    continue;
                }

                if (++count > ImpactLimit)
                {
                    throw Accumulation(t);
                }

                bool stops = e * approach <= rest;
                T energy = EnergyNow(t);
                T impulse = Push(c, t, approach, stops ? T.Zero : e);
                T lost = energy - EnergyNow(t);
                EnergyLostToImpacts += lost;
                _resting[c] = stops;
                _impacts.Add(new(t, _contacts[c], approach, impulse, lost, stops));
                again = acted = true;
            }
        }

        if (acted)
        {
            return;
        }

        // a gap closes although no speed is left to reverse
        for (int c = 0; c < _contacts.Length; c++)
        {
            if (_crossing[c])
            {
                Gap(c, t);
                _resting[c] = _gapValues[_n + 3] > T.Zero || _gapValues[_n + 2] == T.Zero ? true : throw Accumulation(t);
            }
        }
    }

    // keeps resting contacts closed and releases those that have opened. All resting contacts are solved at once, so a
    // stack holds whatever the ratio of its masses is.
    private void HoldResting(T t)
    {
        for (int sweep = 0; sweep < 20; sweep++)
        {
            int count = 0;
            for (int c = 0; c < _contacts.Length; c++)
            {
                if (!_resting[c])
                {
                    continue;
                }

                if (Gap(c, t) > Touch)
                {
                    _resting[c] = false;
                    continue;
                }

                count++;
            }

            if (count == 0)
            {
                return;
            }

            bool moved = Project(t, velocity: false);
            bool slowed = Project(t, velocity: true);
            if (!moved && !slowed)
            {
                return;
            }
        }
    }

    // closes the gaps (velocity: false) or stops the approach (true) of the resting contacts with multipliers that only push
    private bool Project(T t, bool velocity)
    {
        int count = 0;
        bool needed = false;
        for (int c = 0; c < _contacts.Length; c++)
        {
            if (!_resting[c] || Gap(c, t) > Touch)
            {
                continue;
            }

            T wanted = velocity ? Approach(c, t) : -Gap(c, t);
            needed |= wanted > Touch;
            _active[count] = c;
            _wanted[count++] = wanted;
        }

        if (!needed)
        {
            return false;
        }

        int m = _contacts.Length;
        for (int i = 0; i < count; i++)
        {
            Direction(_active[i], t);
            _gradient.CopyTo(_rows, i * _n);
            _direction.CopyTo(_columns, i * _n);
        }

        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < count; j++)
            {
                T sum = T.Zero;
                for (int k = 0; k < _n; k++)
                {
                    sum += _rows[i * _n + k] * _columns[j * _n + k];
                }

                _coupling[i * m + j] = sum;
            }
        }

        // drop the contact that would have to pull most, until all push
        Span<bool> used = count <= 64 ? stackalloc bool[count] : new bool[count];
        used.Fill(true);
        while (true)
        {
            SolveCoupling(count, used);
            int worst = -1;
            for (int i = 0; i < count; i++)
            {
                if (used[i] && _lambda[i] < T.Zero && (worst < 0 || _lambda[i] < _lambda[worst]))
                {
                    worst = i;
                }
            }

            if (worst < 0)
            {
                break;
            }

            used[worst] = false;
        }

        // with momenta as state the velocity is kept while the position is corrected
        if (!velocity && !IsSeparable)
        {
            LoadVelocity(t);
        }

        bool acted = false;
        int offset = velocity ? _n : 0;
        T[] change = velocity && !IsSeparable ? _rows : _columns;
        for (int i = 0; i < count; i++)
        {
            if (!(_lambda[i] > T.Zero))
            {
                continue;
            }

            for (int k = 0; k < _n; k++)
            {
                _z[offset + k] += _lambda[i] * change[i * _n + k];
            }

            acted = true;
        }

        if (!velocity && !IsSeparable)
        {
            SetVelocity(t);
        }

        return acted;
    }

    // solves the used rows of _coupling x = _wanted into _lambda; a redundant contact gets 0
    private void SolveCoupling(int count, ReadOnlySpan<bool> used)
    {
        int m = _contacts.Length, width = m + 1;
        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < count; j++)
            {
                _system[i * width + j] = used[i] && used[j] ? _coupling[i * m + j] : T.Zero;
            }

            _system[i * width + m] = used[i] ? _wanted[i] : T.Zero;
        }

        // the matrix is symmetric and positive semidefinite: elimination without exchanges is stable
        for (int c = 0; c < count; c++)
        {
            T pivot = _system[c * width + c];
            if (!(pivot > _coupling[c * m + c] * _tolerance))
            {
                for (int k = 0; k < width; k++)
                {
                    _system[c * width + k] = T.Zero;
                }

                continue;
            }

            for (int r = c + 1; r < count; r++)
            {
                T factor = _system[r * width + c] / pivot;
                for (int k = c; k < count; k++)
                {
                    _system[r * width + k] -= factor * _system[c * width + k];
                }

                _system[r * width + m] -= factor * _system[c * width + m];
            }
        }

        for (int r = count - 1; r >= 0; r--)
        {
            T sum = _system[r * width + m];
            for (int k = r + 1; k < count; k++)
            {
                sum -= _system[r * width + k] * _lambda[k];
            }

            _lambda[r] = _system[r * width + r] == T.Zero ? T.Zero : sum / _system[r * width + r];
        }
    }

    // p = M v + b from the velocities in _speed
    private void SetVelocity(T t)
    {
        Arguments(t, _z);
        _mass!.InvokeInto(_arguments.AsSpan(0, _n + 1), _massValues);
        for (int i = 0; i < _n; i++)
        {
            T p = _massValues[_n * _n + i];
            for (int j = 0; j < _n; j++)
            {
                p += _massValues[i * _n + j] * _speed[j];
            }

            _z[_n + i] = p;
        }
    }

    private static InvalidOperationException Accumulation(T t)
        => new($"Impacts accumulate without end at t = {t} s (Zeno): give the contact a rest speed.");
}
