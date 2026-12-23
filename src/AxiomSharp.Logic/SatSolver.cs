namespace AxiomSharp.Logic;

/// <summary>
/// Satisfiability of clauses (SAT) by conflict-driven clause learning (CDCL): unit propagation with two watched literals,
/// a learned clause from the first unique implication point of every conflict, activity-based decisions and restarts.
/// Variables are the numbers $1, 2, \dots$; a literal is $v$ or $-v$ (negated), as in the DIMACS format.
/// </summary>
/// <remarks>
/// <code>
/// var sat = new SatSolver();
/// sat.AddClause(1, 2);      // a or b
/// sat.AddClause(-1);        // not a
/// sat.Solve();              // true
/// sat[2];                   // true
/// </code>
/// For formulas use <see cref="FindModel"/> and <see cref="Models"/>. Clauses can be added after a call of <see cref="Solve"/>.
/// The answer is always correct; the running time is exponential in the worst case.
/// </remarks>
public sealed class SatSolver
{
    // literal 2v is the variable v (from 0), 2v + 1 its negation
    private readonly List<int[]> _clauses = [];
    private readonly List<List<int[]>> _watches = [];       // clauses that watch the literal
    private readonly List<sbyte> _value = [];               // by variable: 1 true, -1 false, 0 open
    private readonly List<int> _level = [];
    private readonly List<int[]?> _reason = [];
    private readonly List<double> _activity = [];
    private readonly List<bool> _phase = [];
    private readonly List<int> _trail = [];
    private readonly List<int> _levelStart = [];
    private readonly PriorityQueue<int, double> _order = new();
    private bool[] _model = [];
    private int _propagated;
    private double _increment = 1;
    private bool _contradiction;

    /// <summary>The number of variables.</summary>
    public int VariableCount => _value.Count;

    /// <summary>The number of clauses that were added (without unit clauses and clauses that are always true).</summary>
    public int ClauseCount { get; private set; }

    /// <summary>The number of conflicts in all calls of <see cref="Solve"/>; each one gives a learned clause.</summary>
    public long Conflicts { get; private set; }

    /// <summary>Adds a variable and returns its number.</summary>
    public int AddVariable()
    {
        _value.Add(0);
        _level.Add(0);
        _reason.Add(null);
        _activity.Add(0);
        _phase.Add(false);
        _watches.Add([]);
        _watches.Add([]);
        _order.Enqueue(_value.Count - 1, 0);
        return _value.Count;
    }

    /// <summary>Adds the clause $l_1 \vee l_2 \vee \dots$; unknown variables are created.</summary>
    /// <exception cref="ArgumentException">A literal is 0.</exception>
    public void AddClause(params ReadOnlySpan<int> literals)
    {
        BackTo(0);
        var kept = new List<int>();
        bool satisfied = false;
        foreach (int l in literals)
        {
            if (l is 0 or int.MinValue)
            {
                throw new ArgumentException("A literal is a variable number or its negative, not 0.", nameof(literals));
            }

            while (VariableCount < Math.Abs(l))
            {
                AddVariable();
            }

            int code = Code(l);
            if (Value(code) > 0 || kept.Contains(code ^ 1))
            {
                satisfied = true;       // true for good, or p and not p
            }
            else if (Value(code) == 0 && !kept.Contains(code))
            {
                kept.Add(code);
            }
        }
        if (satisfied)
        {
            return;
        }

        if (kept.Count == 0)
        {
            _contradiction = true;
        }
        else if (kept.Count == 1)
        {
            Assign(kept[0], null);
        }
        else
        {
            ClauseCount++;
            Watch([.. kept]);
        }
    }

    /// <summary>At most one of the literals is true (one clause per pair).</summary>
    public void AddAtMostOne(params ReadOnlySpan<int> literals)
    {
        for (int i = 0; i < literals.Length; i++)
        {
            for (int j = i + 1; j < literals.Length; j++)
            {
                AddClause(-literals[i], -literals[j]);
            }
        }
    }

    /// <summary>Exactly one of the literals is true.</summary>
    public void AddExactlyOne(params ReadOnlySpan<int> literals)
    {
        AddClause(literals);
        AddAtMostOne(literals);
    }

    /// <summary>The value of the variable in the model of the last successful <see cref="Solve"/>.</summary>
    /// <exception cref="InvalidOperationException">There is no model for this variable.</exception>
    public bool this[int variable] => variable >= 1 && variable <= _model.Length ? _model[variable - 1]
        : throw new InvalidOperationException($"There is no model with the variable {variable}.");

    /// <summary>
    /// Decides whether all clauses can be true together; with assumptions: whether they can be true if these literals are true.
    /// Assumptions hold for this call only.
    /// </summary>
    public bool Solve(params ReadOnlySpan<int> assumptions)
    {
        BackTo(0);
        _model = [];
        var assumed = new int[assumptions.Length];
        for (int i = 0; i < assumed.Length; i++)
        {
            while (VariableCount < Math.Abs(assumptions[i]))
            {
                AddVariable();
            }

            assumed[i] = Code(assumptions[i]);
        }
        int restarts = 1;
        long budget = 100;
        while (!_contradiction)
        {
            if (Propagate() is { } conflict)
            {
                Conflicts++;
                budget--;
                if (_levelStart.Count == 0) { _contradiction = true; break; }
                Learn(conflict);
                continue;
            }
            if (budget <= 0)
            {
                budget = 100L * Luby(++restarts);
                BackTo(0);
                continue;
            }
            int next = -1;
            while (_levelStart.Count < assumed.Length && next < 0)
            {
                int l = assumed[_levelStart.Count];
                if (Value(l) < 0) { BackTo(0); return false; }
                if (Value(l) > 0)
                {
                    _levelStart.Add(_trail.Count);        // already true: an empty level
                }
                else
                {
                    next = l;
                }
            }
            if (next < 0)
            {
                next = Decide();
            }

            if (next < 0)
            {
                _model = [.. _value.Select(v => v > 0)];
                BackTo(0);
                return true;
            }
            _levelStart.Add(_trail.Count);
            Assign(next, null);
        }
        return false;
    }

    private static int Code(int literal) => literal > 0 ? 2 * (literal - 1) : 2 * (-literal - 1) + 1;

    private int Value(int code) => (code & 1) == 0 ? _value[code >> 1] : -_value[code >> 1];

    private void Watch(int[] clause)
    {
        _clauses.Add(clause);
        _watches[clause[0]].Add(clause);
        _watches[clause[1]].Add(clause);
    }

    private void Assign(int code, int[]? reason)
    {
        int v = code >> 1;
        _value[v] = (sbyte)((code & 1) == 0 ? 1 : -1);
        _level[v] = _levelStart.Count;
        _reason[v] = reason;
        _trail.Add(code);
    }

    private void BackTo(int level)
    {
        if (_levelStart.Count <= level)
        {
            return;
        }

        int start = _levelStart[level];
        for (int i = _trail.Count - 1; i >= start; i--)
        {
            int v = _trail[i] >> 1;
            _phase[v] = _value[v] > 0;
            _value[v] = 0;
            _reason[v] = null;
            _order.Enqueue(v, -_activity[v]);
        }
        _trail.RemoveRange(start, _trail.Count - start);
        _levelStart.RemoveRange(level, _levelStart.Count - level);
        _propagated = Math.Min(_propagated, start);
    }

    private int Decide()
    {
        // the queue may hold a variable several times with old activities: that only affects the order
        while (_order.TryDequeue(out int v, out _))
        {
            if (_value[v] == 0)
            {
                return 2 * v + (_phase[v] ? 0 : 1);
            }
        }

        return -1;
    }

    // unit propagation; the first two literals of a clause are watched. Returns a clause that is false, or null
    private int[]? Propagate()
    {
        while (_propagated < _trail.Count)
        {
            int falsified = _trail[_propagated++] ^ 1;
            var watching = _watches[falsified];
            int keep = 0;
            for (int i = 0; i < watching.Count; i++)
            {
                var c = watching[i];
                if (c[0] == falsified)
                {
                    (c[0], c[1]) = (c[1], c[0]);
                }

                if (Value(c[0]) > 0) { watching[keep++] = c; continue; }
                int other = 2;
                while (other < c.Length && Value(c[other]) < 0)
                {
                    other++;
                }

                if (other < c.Length)
                {
                    (c[1], c[other]) = (c[other], c[1]);
                    _watches[c[1]].Add(c);
                    continue;
                }
                watching[keep++] = c;
                if (Value(c[0]) < 0)
                {
                    for (i++; i < watching.Count; i++)
                    {
                        watching[keep++] = watching[i];
                    }

                    watching.RemoveRange(keep, watching.Count - keep);
                    return c;
                }
                Assign(c[0], c);
            }
            watching.RemoveRange(keep, watching.Count - keep);
        }
        return null;
    }

    // resolve the conflict backwards along the trail until one literal of the current level is left (first UIP)
    private void Learn(int[] conflict)
    {
        int current = _levelStart.Count, open = 0, at = _trail.Count - 1, uip = -1;
        var seen = new HashSet<int>();
        var learned = new List<int> { 0 };
        int[]? clause = conflict;
        do
        {
            foreach (int l in clause!)
            {
                int v = l >> 1;
                if (l == uip || _level[v] == 0 || !seen.Add(v))
                {
                    continue;
                }

                Bump(v);
                if (_level[v] == current)
                {
                    open++;
                }
                else
                {
                    learned.Add(l);
                }
            }
            while (!seen.Contains(_trail[at] >> 1))
            {
                at--;
            }

            uip = _trail[at--];
            clause = _reason[uip >> 1];
            open--;
        }
        while (open > 0);
        learned[0] = uip ^ 1;
        _increment /= 0.95;

        int back = 0;
        for (int i = 1; i < learned.Count; i++)
        {
            if (_level[learned[i] >> 1] > back)
            {
                back = _level[learned[i] >> 1];
                (learned[1], learned[i]) = (learned[i], learned[1]);
            }
        }

        BackTo(back);
        var result = learned.ToArray();
        if (result.Length > 1)
        {
            Watch(result);
        }

        Assign(result[0], result.Length > 1 ? result : null);
    }

    private void Bump(int v)
    {
        if ((_activity[v] += _increment) <= 1e100)
        {
            return;
        }

        for (int i = 0; i < _activity.Count; i++)
        {
            _activity[i] *= 1e-100;
        }

        _increment *= 1e-100;
    }

    // 1, 1, 2, 1, 1, 2, 4, 1, ...
    private static int Luby(int i)
    {
        int size = 1, power = 0;
        while (size < i) { size = 2 * size + 1; power++; }
        while (size != i)
        {
            size = (size - 1) / 2;
            power--;
            if (i > size)
            {
                i -= size;
            }
        }
        return 1 << power;
    }

    // ---- formulas ---------------------------------------------------------------------------------

    /// <summary>
    /// Adds a formula as clauses and returns the literal that is equivalent to it (Tseitin transformation): one new variable per
    /// connective, so the number of clauses grows linearly with the formula. The names get numbers in <paramref name="variables"/>.
    /// </summary>
    public int AddDefinition(BooleanExpression formula, IDictionary<string, int> variables)
    {
        ArgumentNullException.ThrowIfNull(formula);
        ArgumentNullException.ThrowIfNull(variables);
        switch (formula)
        {
            case BooleanConstant c:
                int constant = AddVariable();
                AddClause(c.Value ? constant : -constant);
                return constant;
            case BooleanVariable v:
                if (!variables.TryGetValue(v.Name, out int number))
                {
                    variables[v.Name] = number = AddVariable();
                }

                return number;
            case NotExpression n: return -AddDefinition(n.Operand, variables);
            case AndExpression a: return And(AddDefinition(a.Left, variables), AddDefinition(a.Right, variables));
            case OrExpression o: return -And(-AddDefinition(o.Left, variables), -AddDefinition(o.Right, variables));
            case ImpliesExpression i: return -And(AddDefinition(i.Antecedent, variables), -AddDefinition(i.Consequent, variables));
            case XorExpression x: return Xor(AddDefinition(x.Left, variables), AddDefinition(x.Right, variables));
            case IffExpression e: return -Xor(AddDefinition(e.Left, variables), AddDefinition(e.Right, variables));
            default: throw new NotSupportedException($"Not a propositional formula: {formula}");
        }

        int And(int p, int q)
        {
            int r = AddVariable();
            AddClause(-r, p);
            AddClause(-r, q);
            AddClause(r, -p, -q);
            return r;
        }

        int Xor(int p, int q)
        {
            int r = AddVariable();
            AddClause(-r, p, q);
            AddClause(-r, -p, -q);
            AddClause(r, -p, q);
            AddClause(r, p, -q);
            return r;
        }
    }

    /// <summary>An assignment that makes the formula true, or <c>null</c> if there is none.</summary>
    public static IReadOnlyDictionary<string, bool>? FindModel(BooleanExpression formula) => Models(formula).FirstOrDefault();

    /// <summary>
    /// All assignments of the variables of the formula that make it true, found one after the other (after each model a clause
    /// excludes it). There can be $2^n$ of them: take as many as needed.
    /// </summary>
    public static IEnumerable<IReadOnlyDictionary<string, bool>> Models(BooleanExpression formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        return Enumerate();

        IEnumerable<IReadOnlyDictionary<string, bool>> Enumerate()
        {
            var sat = new SatSolver();
            var variables = new Dictionary<string, int>();
            sat.AddClause(sat.AddDefinition(formula, variables));
            while (sat.Solve())
            {
                var model = variables.ToDictionary(p => p.Key, p => sat[p.Value]);
                yield return model;
                sat.AddClause([.. variables.Select(p => model[p.Key] ? -p.Value : p.Value)]);
            }
        }
    }
}
