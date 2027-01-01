using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Circuits;

/// <summary>A parameter matrix of a two-port with the conditions under which it holds.</summary>
/// <param name="Values">The $2 \times 2$ matrix.</param>
/// <param name="Conditions">Conditions of the circuit and of the conversion.</param>
public sealed partial record TwoPortParameters(Matrix Values, ImmutableArray<Condition> Conditions)
{
    /// <summary>The entry in row and column 0 or 1.</summary>
    public Expression this[int row, int column] => Values[row, column];
}

/// <summary>
/// A linear two-port in the s-domain without independent sources, kept as the set of all port values $(V_1, V_2, I_1, I_2)$ it allows,
/// with both currents counted into the first terminal of their port. Each parameter set exists exactly when the two variables on its
/// right side can be chosen freely; otherwise it is an error, never an infinity.
/// </summary>
public sealed class TwoPort
{
    private readonly MultivariatePolynomialRing _ring;
    private readonly Ratio[][] _basis;    // two vectors (v1, v2, i1, i2)

    private TwoPort(MultivariatePolynomialRing ring, Ratio[][] basis, ImmutableArray<Condition> conditions) =>
        (_ring, _basis, Conditions) = (ring, basis, conditions);

    /// <summary>The conditions of the circuit solution the two-port was read from.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>$V = ZI$: the impedance parameters.</summary>
    /// <exception cref="InvalidOperationException">They do not exist.</exception>
    public TwoPortParameters Z() => Parameters("Z", (2, 1), (3, 1), (0, 1), (1, 1));

    /// <summary>$I = YV$: the admittance parameters.</summary>
    /// <exception cref="InvalidOperationException">They do not exist.</exception>
    public TwoPortParameters Y() => Parameters("Y", (0, 1), (1, 1), (2, 1), (3, 1));

    /// <summary>$(V_1, I_2) = H (I_1, V_2)$: the hybrid parameters.</summary>
    /// <exception cref="InvalidOperationException">They do not exist.</exception>
    public TwoPortParameters H() => Parameters("H", (2, 1), (1, 1), (0, 1), (3, 1));

    /// <summary>$(V_1, I_1) = M (V_2, -I_2)$ with $M = \begin{pmatrix} A &amp; B \\ C &amp; D \end{pmatrix}$: the chain parameters.</summary>
    /// <exception cref="InvalidOperationException">They do not exist (nothing is transmitted from port 1 to port 2).</exception>
    public TwoPortParameters Abcd() => Parameters("ABCD", (1, 1), (3, -1), (0, 1), (2, 1));

    /// <summary>The two-port with $V = ZI$.</summary>
    public static TwoPort FromZ(Matrix z) => From(z, (m, e) => [m[0, e], m[1, e], Unit(e, 0), Unit(e, 1)]);

    /// <summary>The two-port with $I = YV$.</summary>
    public static TwoPort FromY(Matrix y) => From(y, (m, e) => [Unit(e, 0), Unit(e, 1), m[0, e], m[1, e]]);

    /// <summary>The two-port with $(V_1, I_2) = H (I_1, V_2)$.</summary>
    public static TwoPort FromH(Matrix h) => From(h, (m, e) => [m[0, e], Unit(e, 1), Unit(e, 0), m[1, e]]);

    /// <summary>The two-port with $(V_1, I_1) = M (V_2, -I_2)$.</summary>
    public static TwoPort FromAbcd(Matrix abcd) => From(abcd, (m, e) => [m[0, e], Unit(e, 0), m[1, e], -Unit(e, 1)]);

    private static Expression Unit(int column, int which) => Expression.Constant(column == which ? Rational.One : Rational.Zero);

    /// <summary>Port 2 of this two-port feeds port 1 of <paramref name="next"/>: the product of the chain matrices.</summary>
    /// <exception cref="InvalidOperationException">One of the two has no chain parameters.</exception>
    public TwoPort Cascade(TwoPort next)
    {
        ArgumentNullException.ThrowIfNull(next);
        var (a, b) = (Abcd(), next.Abcd());
        return With(FromAbcd(a.Values.Multiply(b.Values)), a, b);
    }

    /// <summary>The series connection $Z_1 + Z_2$, valid when each two-port still carries equal and opposite currents at its ports.</summary>
    /// <exception cref="InvalidOperationException">One of the two has no impedance parameters.</exception>
    public TwoPort Series(TwoPort other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var (a, b) = (Z(), other.Z());
        return With(FromZ(a.Values.Add(b.Values)), a, b);
    }

    /// <summary>The parallel connection $Y_1 + Y_2$, valid under the same port condition as <see cref="Series"/>.</summary>
    /// <exception cref="InvalidOperationException">One of the two has no admittance parameters.</exception>
    public TwoPort Parallel(TwoPort other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var (a, b) = (Y(), other.Y());
        return With(FromY(a.Values.Add(b.Values)), a, b);
    }

    /// <summary>Reciprocity: $V_1 I_1' + V_2 I_2' = V_1' I_1 + V_2' I_2$ for any two states, decided exactly (generically in the letters).</summary>
    public bool IsReciprocal
    {
        get
        {
            var (x, y) = (_basis[0], _basis[1]);
            return ((x[0] * y[2]) + (x[1] * y[3]) - (y[0] * x[2]) - (y[1] * x[3])).IsZero;
        }
    }

    /// <summary>Symmetry: swapping the two ports leaves the two-port unchanged.</summary>
    public bool IsSymmetric => _basis.All(v => InSpan([v[1], v[0], v[3], v[2]]));

    private bool InSpan(Ratio[] w)
    {
        var (x, y) = (_basis[0], _basis[1]);
        int[][] triples = [[0, 1, 2], [0, 1, 3], [0, 2, 3], [1, 2, 3]];
        return triples.All(t =>
        {
            Ratio Minor(int i, int j) => (x[i] * y[j]) - (x[j] * y[i]);
            return ((w[t[0]] * Minor(t[1], t[2])) - (w[t[1]] * Minor(t[0], t[2])) + (w[t[2]] * Minor(t[0], t[1]))).IsZero;
        });
    }

    private TwoPortParameters Parameters(string name, (int Index, int Sign) q1, (int Index, int Sign) q2, (int Index, int Sign) p1, (int Index, int Sign) p2)
    {
        Ratio Entry((int Index, int Sign) row, int column) => row.Sign < 0 ? -_basis[column][row.Index] : _basis[column][row.Index];
        Ratio a = Entry(q1, 0), b = Entry(q1, 1), c = Entry(q2, 0), d = Entry(q2, 1);
        var det = (a * d) - (b * c);
        if (det.IsZero)
        {
            throw new InvalidOperationException($"The {name} parameters of this two-port do not exist: their independent variables cannot be chosen freely.");
        }

        var values = new Expression[2, 2];
        var p = new[] { p1, p2 };
        for (int i = 0; i < 2; i++)
        {
            Ratio u = Entry(p[i], 0), v = Entry(p[i], 1);
            values[i, 0] = (((u * d) - (v * c)) / det).ToExpression();
            values[i, 1] = (((v * a) - (u * b)) / det).ToExpression();
        }

        var conditions = det.Numerator.IsConstant ? Conditions
            : [.. Conditions.Append(CircuitSystem.NotZero(det.Numerator.MakeMonic().ToExpression())).Distinct()];
        return new(new Matrix(values), conditions);
    }

    private static TwoPort With(TwoPort result, TwoPortParameters a, TwoPortParameters b) =>
        new(result._ring, result._basis, [.. a.Conditions.Concat(b.Conditions).Concat(result.Conditions).Distinct()]);

    private static TwoPort From(Matrix matrix, Func<Matrix, int, Expression[]> column)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        if (matrix.Rows != 2 || matrix.Columns != 2)
        {
            throw new ArgumentException("A two-port parameter matrix is 2 by 2.", nameof(matrix));
        }

        SymbolIsolation.RequireDistinctNames([matrix[0, 0], matrix[0, 1], matrix[1, 0], matrix[1, 1]]);
        var letters = new[] { matrix[0, 0], matrix[0, 1], matrix[1, 0], matrix[1, 1] }.SelectMany(e => e.GetVariables())
            .Where(v => v != Circuit.S.Name).Distinct().Order(StringComparer.Ordinal);
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, [Circuit.S.Name, .. letters]);
        ring.Resolve(new[] { matrix[0, 0], matrix[0, 1], matrix[1, 0], matrix[1, 1] }.SelectMany(e => e.GetSymbols()));
        var divisors = new List<MultivariatePolynomial<Rational>>();
        Ratio Parse(Expression value)
        {
            var (n, d) = MultivariatePolynomials.ToQuotient(ring, value, divisors);
            return Ratio.Of(n, d);
        }

        Ratio[][] basis = [[.. column(matrix, 0).Select(Parse)], [.. column(matrix, 1).Select(Parse)]];
        return new(ring, basis, [.. divisors.Distinct().Select(d => CircuitSystem.NotZero(d.ToExpression()))]);
    }

    internal static TwoPort Read(Circuit circuit, (CircuitNode A, CircuitNode B) port1, (CircuitNode A, CircuitNode B) port2)
    {
        InvalidOperationException? failure = null;
        foreach (var (current1, current2) in new[] { (true, true), (false, false), (true, false), (false, true) })
        {
            CircuitElement Drive(string name, (CircuitNode A, CircuitNode B) port, bool current) =>
                current ? new CurrentSource(name, port.B, port.A, 1) : new VoltageSource(name, port.A, port.B, 1);
            var first = Drive("$port1", port1, current1);
            var second = Drive("$port2", port2, current2);
            var driven = circuit + first + second;
            try
            {
                var one = CircuitSystem.Solve(driven, dc: false, first.Name);
                var other = CircuitSystem.Solve(driven, dc: false, second.Name, new SystemOptions { Ring = one.Ring });
                Ratio[] Column(CircuitSystem system, bool isFirst)
                {
                    Ratio Into(CircuitElement drive, bool current, bool own) => current
                        ? own ? system.One : system.Zero
                        : -system.Value(system.CurrentForm(drive));
                    return
                    [
                        system.Value(system.VoltageForm(port1.A, port1.B)), system.Value(system.VoltageForm(port2.A, port2.B)),
                        Into(first, current1, isFirst), Into(second, current2, !isFirst),
                    ];
                }

                return new(one.Ring, [Column(one, true), Column(other, false)], one.Conditions);
            }
            catch (InvalidOperationException e)
            {
                failure = e;
            }
        }

        throw new InvalidOperationException($"The two-port has no solution for any way of driving its ports: {failure?.Message}", failure);
    }
}

public sealed partial record Circuit
{
    /// <summary>
    /// The two-port between the nodes <c>port1</c> and <c>port2</c> in the s-domain, with all independent sources switched off and
    /// initial values zero.
    /// </summary>
    /// <exception cref="ArgumentException">A port is not two different nodes of the circuit.</exception>
    /// <exception cref="InvalidOperationException">The circuit cannot be driven at these ports.</exception>
    public TwoPort TwoPort((CircuitNode A, CircuitNode B) port1, (CircuitNode A, CircuitNode B) port2)
    {
        port1 = (NodeOf(port1.A), NodeOf(port1.B));
        port2 = (NodeOf(port2.A), NodeOf(port2.B));
        CheckPort(port1.A, port1.B);
        CheckPort(port2.A, port2.B);
        return Circuits.TwoPort.Read(this, port1, port2);
    }
}
