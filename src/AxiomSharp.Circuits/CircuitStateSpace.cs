using AxiomSharp.Control;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Circuits;

/// <summary>A state-space model of a circuit with the meaning of its states and inputs.</summary>
/// <param name="Model">$\dot x = Ax + Bu$, $y = Cx + Du$.</param>
/// <param name="States">The capacitor voltages <c>v(C)</c> and inductor currents <c>i(L)</c> chosen as states.</param>
/// <param name="Inputs">The names of the independent sources, in the order of $u$.</param>
/// <param name="InputShift">
/// The physical values named by <paramref name="States"/> are $x + Su$. $S$ is zero unless a loop of capacitors and voltage sources or a
/// cut set of inductors and current sources makes a state follow an input directly.
/// </param>
public sealed partial record CircuitStateSpace(StateSpace Model, ImmutableArray<string> States, ImmutableArray<string> Inputs, Matrix InputShift)
{
    internal Circuit? Circuit { get; init; }

    /// <summary>The index in $x$ of the voltage of a capacitor or the current of an inductor.</summary>
    /// <exception cref="ArgumentException">The part is no state: not in the circuit, or dependent on other states.</exception>
    public int State(Part part)
    {
        var name = NameOf(part);
        int i = States.IndexOf($"v({name})");
        i = i < 0 ? States.IndexOf($"i({name})") : i;
        return i >= 0 ? i : throw new ArgumentException($"{part} has no state of its own.", nameof(part));
    }

    /// <summary>The index in $u$ of an independent source.</summary>
    /// <exception cref="ArgumentException">The part is no input.</exception>
    public int Input(Part source)
    {
        var name = NameOf(source);
        int i = Inputs.IndexOf(name);
        return i >= 0 ? i : throw new ArgumentException($"{source} is not an input.", nameof(source));
    }

    private string NameOf(Part part) =>
        Circuit?.NameOf(part) ?? throw new InvalidOperationException("The model was not built from a circuit.");
}

public sealed partial record Circuit
{
    /// <summary>
    /// The state space model built from the equations of the circuit, not from a transfer function, so modes that no output shows stay
    /// in $A$. The inputs are all independent sources (their values play no role) and the outputs are the node voltages in
    /// <paramref name="voltages"/> followed by the element currents in <paramref name="currents"/>. A loop of capacitors (and voltage
    /// sources) or a cut set of inductors (and current sources) lowers the order.
    /// </summary>
    /// <exception cref="ArgumentException">There is no output, or an output is unknown.</exception>
    /// <exception cref="NotSupportedException">
    /// An element value is not a rational number, or an output needs the derivative of an input (the current of a capacitor across a
    /// voltage source).
    /// </exception>
    /// <exception cref="InvalidOperationException">No unique solution, no source, or no state.</exception>
    public CircuitStateSpace ToStateSpace(IReadOnlyList<CircuitNode> voltages, IReadOnlyList<string>? currents = null)
    {
        ArgumentNullException.ThrowIfNull(voltages);
        currents ??= [];
        if (voltages.Count + currents.Count == 0)
        {
            throw new ArgumentException("Name at least one output.", nameof(voltages));
        }

        if (Elements.Any(e => e is not (VoltageSource or CurrentSource) && ValueOf(e)?.GetVariables().IsEmpty == false))
        {
            throw new NotSupportedException("The state space model needs numbers as element values: insert values for the letters first.");
        }

        return StateSpaceBuilder.Build(this, voltages, currents) with { Circuit = this };
    }
}

// the descriptor system E z' = A z + sum_d B_d u^(d) of the MNA unknowns, reduced to state space over the rationals
internal static class StateSpaceBuilder
{
    public static CircuitStateSpace Build(Circuit circuit, IReadOnlyList<CircuitNode> voltages, IReadOnlyList<string> currents)
    {
        var sources = circuit.Elements.Where(e => e is VoltageSource or CurrentSource).Select(e => e.Name).ToArray();
        if (sources.Length == 0)
        {
            throw new InvalidOperationException("The circuit has no independent source to serve as an input.");
        }

        _ = circuit.ModePolynomial();    // throws when there is no unique solution
        var systems = sources.Select(name => CircuitSystem.Solve(circuit, dc: false, name, new SystemOptions { AssembleOnly = true })).ToArray();
        var first = systems[0];
        int n = first.Unknowns, m = sources.Length;

        static (Rational Constant, Rational Linear) Split(Ratio q)
        {
            Rational c0 = Rational.Zero, c1 = Rational.Zero;
            var scale = q.Denominator.LeadingCoefficient;
            foreach (var (monomial, coefficient) in q.Numerator.Terms)
            {
                if (monomial[0] == 0)
                {
                    c0 += coefficient / scale;
                }
                else
                {
                    c1 += coefficient / scale;
                }
            }

            return (c0, c1);
        }

        // a row is [E (n) | A (n) | B_0 (m) | B_1 (m) | ...]
        var rows = new List<Rational[]>();
        int width = (2 * n) + (m * (n + 2));
        for (int r = 0; r < n; r++)
        {
            var row = new Rational[width];
            foreach (var (unknown, q) in first.Equations[r].Form.Terms)
            {
                var (constant, linear) = Split(q);
                row[unknown] = linear;
                row[n + unknown] = -constant;
            }

            for (int k = 0; k < m; k++)
            {
                if (systems[k].Equations[r].Form.Constant is { } c)
                {
                    row[(2 * n) + k] = -Split(c).Constant;
                }
            }

            rows.Add(row);
        }

        var constraints = new List<Rational[]>();    // [K (n) | H_0 | H_1 | ...] with K z = sum H_d u^(d)
        for (int pass = 0; ; pass++)
        {
            int rank = Reduce(rows, n);
            if (rank == n)
            {
                break;
            }

            if (pass > n)
            {
                throw new InvalidOperationException("The circuit equations are singular.");
            }

            for (int r = rank; r < n; r++)
            {
                var old = rows[r];
                var constraint = new Rational[width - n];
                var next = new Rational[width];
                for (int j = 0; j < n; j++)
                {
                    constraint[j] = old[n + j];
                    next[j] = old[n + j];
                }

                for (int j = 2 * n; j < width; j++)
                {
                    constraint[j - n] = -old[j];
                    if (!old[j].IsZero)
                    {
                        next[j + m] = -old[j];    // derived once: one order higher
                    }
                }

                constraints.Add(constraint);
                rows[r] = next;
            }
        }

        // rows are now [I | F | G_d]
        var fg = rows.Select(r => r[n..]).ToArray();
        var candidates = new List<(string Name, Rational[] Row)>();
        foreach (var c in circuit.Elements.OfType<Capacitor>())
        {
            candidates.Add(($"v({c.Name})", Dense(first.VoltageForm(c.First, c.Second), n)));
        }

        foreach (var l in circuit.Elements.OfType<Inductor>())
        {
            candidates.Add(($"i({l.Name})", Dense(first.CurrentForm(l), n)));
        }

        var independent = constraints.Select(c => c[..n]).ToList();
        int fixedRank = Reduce([.. independent.Select(r => (Rational[])r.Clone())], n);
        var states = new List<(string Name, Rational[] Row)>();
        foreach (var candidate in candidates)
        {
            independent.Add(candidate.Row);
            if (Reduce([.. independent.Select(r => (Rational[])r.Clone())], n) > fixedRank + states.Count)
            {
                states.Add(candidate);
            }
            else
            {
                independent.RemoveAt(independent.Count - 1);
            }
        }

        int order = states.Count;
        if (order == 0)
        {
            throw new InvalidOperationException("The circuit has no state: it is described by $y = Du$ alone.");
        }

        // solve [K; T] z = [H_d u^(d); x]; a row is [z (n) | x (order) | u (m per derivative)]
        int inputs = width - (2 * n);
        var system = new List<Rational[]>();
        foreach (var constraint in constraints)
        {
            var row = new Rational[n + order + inputs];
            constraint[..n].CopyTo(row, 0);
            constraint[n..].CopyTo(row, n + order);
            system.Add(row);
        }

        for (int i = 0; i < order; i++)
        {
            var row = new Rational[n + order + inputs];
            states[i].Row.CopyTo(row, 0);
            row[n + i] = Rational.One;
            system.Add(row);
        }

        if (Reduce(system, n) != n)
        {
            throw new InvalidOperationException("The capacitor voltages and inductor currents do not determine the circuit.");
        }

        var z = system.Take(n).Select(r => r[n..]).ToArray();    // z = z[.][..order] x + z[.][order..] u

        // z' = F z + G u
        Rational[] Compose(Rational[] overZ, Rational[] direct)
        {
            var result = new Rational[order + inputs];
            for (int j = 0; j < n; j++)
            {
                if (!overZ[j].IsZero)
                {
                    for (int k = 0; k < result.Length; k++)
                    {
                        result[k] += overZ[j] * z[j][k];
                    }
                }
            }

            for (int k = 0; k < direct.Length; k++)
            {
                result[order + k] += direct[k];
            }

            return result;
        }

        (Rational[] OverZ, Rational[] Direct) Derivative(Rational[] overZ)
        {
            var total = new Rational[width - n];
            for (int i = 0; i < n; i++)
            {
                if (!overZ[i].IsZero)
                {
                    for (int k = 0; k < total.Length; k++)
                    {
                        total[k] += overZ[i] * fg[i][k];
                    }
                }
            }

            return (total[..n], total[n..]);
        }

        var dynamics = states.Select(s => { var (overZ, direct) = Derivative(s.Row); return Compose(overZ, direct); }).ToArray();
        var a = dynamics.Select(r => r[..order]).ToArray();
        var b = Enumerable.Range(0, inputs / m)
            .Select(d => dynamics.Select(r => r[(order + (d * m))..(order + ((d + 1) * m))]).ToArray()).ToArray();

        // remove derivatives of the inputs: x = x~ + B_d u^(d-1) turns B_d u^(d) into A B_d u^(d-1)
        var shift = b.Select(_ => Zeros(order, m)).ToArray();
        for (int d = b.Length - 1; d > 0; d--)
        {
            for (int i = 0; i < order; i++)
            {
                for (int k = 0; k < m; k++)
                {
                    shift[d - 1][i][k] = b[d][i][k];
                    for (int j = 0; j < order; j++)
                    {
                        b[d - 1][i][k] += a[i][j] * b[d][j][k];
                    }
                }
            }
        }

        if (shift.Skip(1).Any(s => s.Any(r => r.Any(v => !v.IsZero))))
        {
            throw new NotSupportedException("A state depends on the derivative of a source: there is no such state space model.");
        }

        var outputRows = new List<(string Name, Rational[] C)>();
        var forms = voltages.Select(v => (Name: $"v({v})", Form: first.VoltageForm(v, CircuitNode.Ground), Element: (string?)null))
            .Concat(currents.Select(e => (Name: $"i({e})", Form: first.CurrentForm(circuit[e]), Element: (string?)e)));
        foreach (var (name, form, element) in forms)
        {
            var c0 = new Rational[n];
            var c1 = new Rational[n];
            foreach (var (unknown, q) in form.Terms)
            {
                (c0[unknown], c1[unknown]) = Split(q);
            }

            var (overZ, direct) = Derivative(c1);
            for (int j = 0; j < n; j++)
            {
                overZ[j] += c0[j];
            }

            for (int k = 0; element is not null && k < m; k++)
            {
                if (systems[k].CurrentForm(circuit[element]).Constant is { } c)
                {
                    direct[k] += Split(c).Constant;
                }
            }

            var row = Compose(overZ, direct);
            for (int d = 0; d < shift.Length; d++)
            {
                for (int k = 0; k < m; k++)
                {
                    for (int i = 0; i < order; i++)
                    {
                        row[order + (d * m) + k] += row[i] * shift[d][i][k];
                    }
                }
            }

            for (int k = order + m; k < row.Length; k++)
            {
                if (!row[k].IsZero)
                {
                    throw new NotSupportedException(
                        $"{name} depends on the derivative of {sources[(k - order) % m]}: a state space model cannot express that.");
                }
            }

            outputRows.Add((name, row));
        }

        var model = new StateSpace(
            ToMatrix(a),
            ToMatrix(b[0]),
            ToMatrix([.. outputRows.Select(o => o.C[..order])]),
            ToMatrix([.. outputRows.Select(o => o.C[order..(order + m)])]));
        return new CircuitStateSpace(model, [.. states.Select(s => s.Name)], [.. sources], ToMatrix(shift[0]));
    }

    private static Rational[][] Zeros(int rows, int columns) => [.. Enumerable.Range(0, rows).Select(_ => new Rational[columns])];

    private static Matrix ToMatrix(Rational[][] rows)
    {
        var elements = new Expression[rows.Length, rows[0].Length];
        for (int i = 0; i < rows.Length; i++)
        {
            for (int j = 0; j < rows[i].Length; j++)
            {
                elements[i, j] = Expression.Constant(rows[i][j]);
            }
        }

        return new Matrix(elements);
    }

    private static Rational[] Dense(LinearForm form, int n)
    {
        var row = new Rational[n];
        foreach (var (unknown, q) in form.Terms)
        {
            row[unknown] = q.Numerator.LeadingCoefficient / q.Denominator.LeadingCoefficient;
        }

        return row;
    }

    // Gauss-Jordan on the first `columns` columns; returns the rank, the pivot rows come first
    private static int Reduce(List<Rational[]> rows, int columns)
    {
        int rank = 0;
        for (int c = 0; c < columns && rank < rows.Count; c++)
        {
            int pivot = rows.FindIndex(rank, r => !r[c].IsZero);
            if (pivot < 0)
            {
                continue;
            }

            (rows[rank], rows[pivot]) = (rows[pivot], rows[rank]);
            var scale = Rational.One / rows[rank][c];
            rows[rank] = [.. rows[rank].Select(v => v * scale)];
            for (int i = 0; i < rows.Count; i++)
            {
                var factor = rows[i][c];
                if (i != rank && !factor.IsZero)
                {
                    rows[i] = [.. rows[i].Select((v, j) => v - (factor * rows[rank][j]))];
                }
            }

            rank++;
        }

        return rank;
    }
}
