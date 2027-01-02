namespace AxiomSharp.Circuits;

/// <summary>Whether a conversion between network parameters exists.</summary>
public enum PortMatrixStatus
{
    /// <summary>The network has no parameters of this kind: the matrix to invert is singular.</summary>
    DoesNotExist,

    /// <summary>The parameters exist.</summary>
    Found,
}

/// <summary>An impedance, admittance or chain matrix, or the statement that there is none.</summary>
public sealed partial record PortMatrix(PortMatrixStatus Status, ImmutableArray<ImmutableArray<ComplexExpression>> Values)
{
    /// <summary>The entry in row <paramref name="row"/> and column <paramref name="column"/>, counted from 0.</summary>
    /// <exception cref="InvalidOperationException">The matrix does not exist.</exception>
    public ComplexExpression this[int row, int column] => Status == PortMatrixStatus.Found
        ? Values[row][column]
        : throw new InvalidOperationException("These network parameters do not exist: the network has no such representation.");
}

/// <summary>A reflection coefficient and the figures that follow from it.</summary>
/// <param name="Coefficient">$\Gamma$.</param>
/// <param name="SquaredMagnitude">$|\Gamma|^2$, the fraction of the power sent back.</param>
/// <param name="StandingWaveRatio">$(1+|\Gamma|)/(1-|\Gamma|)$; null when $|\Gamma| \ge 1$ or that cannot be decided.</param>
/// <param name="ReturnLoss">$-10 \log_{10} |\Gamma|^2$ in dB; null for $\Gamma = 0$, where it is unbounded.</param>
public sealed record ReflectionFigures(ComplexExpression Coefficient, Expression SquaredMagnitude, Expression? StandingWaveRatio, Expression? ReturnLoss)
{
    /// <summary>$|\Gamma|$.</summary>
    public Expression Magnitude => Expression.Sqrt(SquaredMagnitude).Simplify();

    /// <summary>The reflection of a load against a reference resistance, $\Gamma = (Z - Z_0)/(Z + Z_0)$.</summary>
    public static ReflectionFigures Of(ComplexImpedance load, Si<ElectricResistance> reference)
    {
        var z0 = ScatteringParameters.Positive(reference);
        var field = new ExactField(load.IsOpen ? [z0] : [z0, load.Value.Real, load.Value.Imaginary]);
        if (load.IsOpen)
        {
            return From(field, field.ComplexOne);
        }

        var z = field.Of(load.Value);
        var r = new Complex(field.Of(z0), field.Zero);
        var below = field.Add(z, r);
        return below.IsZero
            ? throw new InvalidOperationException($"The load {load} has no reflection coefficient against {z0} Ω: Z + Z0 is zero.")
            : From(field, field.Div(field.Sub(z, r), below));
    }

    internal static ReflectionFigures From(ExactField field, Complex gamma)
    {
        var squared = field.SquaredAbs(gamma);
        var value = field.Expr(squared);
        var magnitude = Expression.Sqrt(value).Simplify();
        var ratio = field.Sign(field.Sub(field.One, squared)) > 0 ? ((1 + magnitude) / (1 - magnitude)).Simplify() : null;
        var loss = squared.IsZero ? null : (-10 * Fn.Log10(value)).Simplify();
        return new(field.Expr(gamma), value, ratio, loss);
    }
}

/// <summary>A circle in the plane of a reflection coefficient.</summary>
public sealed record StabilityCircle(ComplexExpression Center, Expression Radius);

/// <summary>Stability of a two-port used as an amplifier.</summary>
/// <param name="Unconditional">Yes when no passive source and load make it oscillate: $K \gt 1$ and $|\Delta| \lt 1$.</param>
/// <param name="Determinant">$\Delta = S_{11} S_{22} - S_{12} S_{21}$.</param>
/// <param name="RolletFactor">$K = (1 - |S_{11}|^2 - |S_{22}|^2 + |\Delta|^2) / (2 |S_{12} S_{21}|)$; null (unbounded) when $S_{12} S_{21} = 0$.</param>
/// <param name="LoadCircle">Load reflections with $|\Gamma_{in}| = 1$; null when that set is no circle.</param>
/// <param name="SourceCircle">Source reflections with $|\Gamma_{out}| = 1$; null when that set is no circle.</param>
/// <param name="MaximumGain">The largest available power gain (a ratio, not dB) of an unconditionally stable two-port, else null.</param>
public sealed record StabilityAnalysis(PropertyVerdict Unconditional, ComplexExpression Determinant, Expression? RolletFactor,
    StabilityCircle? LoadCircle, StabilityCircle? SourceCircle, Expression? MaximumGain);

/// <summary>
/// Scattering parameters with a real, positive reference resistance at every port: $b = S a$ with
/// $a_k = (V_k + z_k I_k)/(2 \sqrt{z_k})$, $b_k = (V_k - z_k I_k)/(2 \sqrt{z_k})$, currents into the ports. Indices count from 0.
/// </summary>
public sealed class ScatteringParameters
{
    private const int MaxPorts = 8;

    // S' of the voltage waves (V ± z I)/2, free of roots: S_ij = S'_ij sqrt(z_j / z_i)
    private readonly ComplexExpression[,] _waves;

    private ScatteringParameters(ComplexExpression[,] waves, ImmutableArray<Expression> references) => (_waves, References) = (waves, references);

    /// <summary>The number of ports.</summary>
    public int Ports => References.Length;

    /// <summary>The reference resistance of each port in ohms.</summary>
    public ImmutableArray<Expression> References { get; }

    /// <summary>$S_{ij}$ with indices from 0.</summary>
    public ComplexExpression this[int i, int j]
    {
        get
        {
            var value = _waves[i, j];
            if (References[i] == References[j])
            {
                return value;
            }

            var root = Expression.Sqrt((References[j] / References[i]).Simplify()).Simplify();
            var field = new ExactField([value.Real, value.Imaginary, root]);
            var factor = new Complex(field.Of(root), field.Zero);
            return field.Expr(field.Mul(field.Of(value), factor));
        }
    }

    /// <summary>Reflection at port 1.</summary>
    public ComplexExpression S11 => this[0, 0];

    /// <summary>Transmission from port 2 to port 1.</summary>
    public ComplexExpression S12 => this[0, 1];

    /// <summary>Transmission from port 1 to port 2.</summary>
    public ComplexExpression S21 => this[1, 0];

    /// <summary>Reflection at port 2.</summary>
    public ComplexExpression S22 => this[1, 1];

    internal static Expression Positive(Si<ElectricResistance> reference)
    {
        var value = reference.Value;
        return value is ConstantExpression { Value: var v } && v <= Rational.Zero
            ? throw new ArgumentOutOfRangeException(nameof(reference), v, "A reference resistance is positive.")
            : value;
    }

    private static ImmutableArray<Expression> Spread(Si<ElectricResistance>[] references, int ports)
    {
        if (ports is < 1 or > MaxPorts)
        {
            throw new ArgumentException($"Between 1 and {MaxPorts} ports are supported, not {ports}.");
        }

        if (references.Length != 1 && references.Length != ports)
        {
            throw new ArgumentException($"Give one reference resistance or one per port ({ports}), not {references.Length}.", nameof(references));
        }

        return [.. Enumerable.Range(0, ports).Select(i => Positive(references[references.Length == 1 ? 0 : i]))];
    }

    private static int Size(ComplexExpression[,] matrix)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        return matrix.GetLength(0) == matrix.GetLength(1)
            ? matrix.GetLength(0)
            : throw new ArgumentException("The matrix is not square.", nameof(matrix));
    }

    private static ExactField Field(IEnumerable<ComplexExpression> values, IEnumerable<Expression> references) =>
        new(values.SelectMany(v => new[] { v.Real, v.Imaginary }).Concat(references));

    // P v + Q i = 0: with v = a + b and i = (a - b) / z, b = -(P - Q/z)^-1 (P + Q/z) a
    private static ScatteringParameters? FromRelation(ExactField f, Complex[,] p, Complex[,] q, ImmutableArray<Expression> references)
    {
        int n = references.Length;
        var minus = new Complex[n, n];
        var plus = new Complex[n, n];
        for (int j = 0; j < n; j++)
        {
            var g = new Complex(f.Div(f.One, f.Of(references[j])), f.Zero);
            for (int i = 0; i < n; i++)
            {
                var term = f.Mul(q[i, j], g);
                minus[i, j] = f.Sub(p[i, j], term);
                plus[i, j] = -f.Add(p[i, j], term);
            }
        }

        return f.TrySolve(minus, plus, out var s) ? new(Out(f, s), references) : null;
    }

    private static ComplexExpression[,] Out(ExactField f, Complex[,] s)
    {
        var result = new ComplexExpression[s.GetLength(0), s.GetLength(1)];
        for (int i = 0; i < s.GetLength(0); i++)
        {
            for (int j = 0; j < s.GetLength(1); j++)
            {
                result[i, j] = f.Expr(s[i, j]);
            }
        }

        return result;
    }

    private static Complex[,] In(ExactField f, ComplexExpression[,] m)
    {
        var result = new Complex[m.GetLength(0), m.GetLength(1)];
        for (int i = 0; i < m.GetLength(0); i++)
        {
            for (int j = 0; j < m.GetLength(1); j++)
            {
                result[i, j] = f.Of(m[i, j]);
            }
        }

        return result;
    }

    private static Complex[,] Unit(ExactField f, int n)
    {
        var result = new Complex[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                result[i, j] = i == j ? f.ComplexOne : f.ComplexZero;
            }
        }

        return result;
    }

    /// <summary>The parameters $S$ themselves, as given on a data sheet.</summary>
    /// <param name="matrix">$S$, square.</param>
    /// <param name="references">One reference resistance for all ports, or one per port.</param>
    public static ScatteringParameters Of(ComplexExpression[,] matrix, params Si<ElectricResistance>[] references)
    {
        int n = Size(matrix);
        var z = Spread(references, n);
        var waves = (ComplexExpression[,])matrix.Clone();
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (z[i] != z[j])
                {
                    var root = Expression.Sqrt((z[i] / z[j]).Simplify()).Simplify();
                    var f = new ExactField([waves[i, j].Real, waves[i, j].Imaginary, root]);
                    waves[i, j] = f.Expr(f.Mul(f.Of(waves[i, j]), new Complex(f.Of(root), f.Zero)));
                }
            }
        }

        return new(waves, z);
    }

    /// <summary>A two-port from its four parameters and one reference resistance for both ports.</summary>
    public static ScatteringParameters Of(ComplexExpression s11, ComplexExpression s12, ComplexExpression s21, ComplexExpression s22,
        Si<ElectricResistance> reference) => Of(new[,] { { s11, s12 }, { s21, s22 } }, reference);

    /// <summary>From $V = Z I$; null when these reference resistances give no scattering matrix.</summary>
    public static ScatteringParameters? FromImpedance(ComplexExpression[,] z, params Si<ElectricResistance>[] references)
    {
        int n = Size(z);
        var r = Spread(references, n);
        var f = Field(z.Cast<ComplexExpression>(), r);
        var q = In(f, z);
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                q[i, j] = -q[i, j];
            }
        }

        return FromRelation(f, Unit(f, n), q, r);
    }

    /// <summary>From $I = Y V$; null when these reference resistances give no scattering matrix.</summary>
    public static ScatteringParameters? FromAdmittance(ComplexExpression[,] y, params Si<ElectricResistance>[] references)
    {
        int n = Size(y);
        var r = Spread(references, n);
        var f = Field(y.Cast<ComplexExpression>(), r);
        var q = Unit(f, n);
        for (int i = 0; i < n; i++)
        {
            q[i, i] = -q[i, i];
        }

        return FromRelation(f, In(f, y), q, r);
    }

    /// <summary>
    /// From the chain parameters $V_1 = A V_2 - B I_2$, $I_1 = C V_2 - D I_2$; null when these reference resistances give no
    /// scattering matrix.
    /// </summary>
    public static ScatteringParameters? FromChain(ComplexExpression a, ComplexExpression b, ComplexExpression c, ComplexExpression d,
        params Si<ElectricResistance>[] references)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(c);
        ArgumentNullException.ThrowIfNull(d);
        var r = Spread(references, 2);
        var f = Field([a, b, c, d], r);
        Complex one = f.ComplexOne, zero = f.ComplexZero;
        var p = new[,] { { one, -f.Of(a) }, { zero, -f.Of(c) } };
        var q = new[,] { { zero, f.Of(b) }, { one, f.Of(d) } };
        return FromRelation(f, p, q, r);
    }

    private PortMatrix Solve(bool impedance)
    {
        var f = Field(_waves.Cast<ComplexExpression>(), References);
        var s = In(f, _waves);
        int n = Ports;
        var below = Unit(f, n);
        var above = Unit(f, n);
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                below[i, j] = impedance ? f.Sub(below[i, j], s[i, j]) : f.Add(below[i, j], s[i, j]);
                above[i, j] = impedance ? f.Add(above[i, j], s[i, j]) : f.Sub(above[i, j], s[i, j]);
            }
        }

        if (!f.TrySolve(below, above, out var x))
        {
            return new(PortMatrixStatus.DoesNotExist, []);
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var z = f.Of(References[impedance ? j : i]);
                var factor = new Complex(impedance ? z : f.Div(f.One, z), f.Zero);
                x[i, j] = f.Mul(x[i, j], factor);
            }
        }

        return Matrix(f, x);
    }

    private static PortMatrix Matrix(ExactField f, Complex[,] x) => new(PortMatrixStatus.Found,
        [.. Enumerable.Range(0, x.GetLength(0)).Select(i => Enumerable.Range(0, x.GetLength(1)).Select(j => f.Expr(x[i, j])).ToImmutableArray())]);

    /// <summary>The impedance matrix $Z$.</summary>
    public PortMatrix ToImpedance() => Solve(true);

    /// <summary>The admittance matrix $Y$.</summary>
    public PortMatrix ToAdmittance() => Solve(false);

    /// <summary>The chain matrix $\begin{pmatrix} A &amp; B \\ C &amp; D \end{pmatrix}$ of a two-port; it exists iff $S_{21} \ne 0$.</summary>
    public PortMatrix ToChain()
    {
        RequireTwoPort();
        var f = Field(_waves.Cast<ComplexExpression>(), References);
        var s = In(f, _waves);
        if (s[1, 0].IsZero)
        {
            return new(PortMatrixStatus.DoesNotExist, []);
        }

        var g1 = new Complex(f.Div(f.One, f.Of(References[0])), f.Zero);
        var g2 = new Complex(f.Div(f.One, f.Of(References[1])), f.Zero);
        var m1 = new Complex[2, 2];
        var m2 = new Complex[2, 2];

        // one column for each of (a2, b2) = (1, 0) and (0, 1)
        for (int k = 0; k < 2; k++)
        {
            var a2 = k == 0 ? f.ComplexOne : f.ComplexZero;
            var b2 = k == 1 ? f.ComplexOne : f.ComplexZero;
            var a1 = f.Div(f.Sub(b2, f.Mul(s[1, 1], a2)), s[1, 0]);
            var b1 = f.Add(f.Mul(s[0, 0], a1), f.Mul(s[0, 1], a2));
            m1[0, k] = f.Add(a1, b1);
            m1[1, k] = f.Mul(f.Sub(a1, b1), g1);
            m2[0, k] = f.Add(a2, b2);
            m2[1, k] = -f.Mul(f.Sub(a2, b2), g2);
        }

        // X m2 = m1, solved transposed
        var left = new[,] { { m2[0, 0], m2[1, 0] }, { m2[0, 1], m2[1, 1] } };
        var right = new[,] { { m1[0, 0], m1[1, 0] }, { m1[0, 1], m1[1, 1] } };
        return f.TrySolve(left, right, out var x)
            ? Matrix(f, new[,] { { x[0, 0], x[1, 0] }, { x[0, 1], x[1, 1] } })
            : new(PortMatrixStatus.DoesNotExist, []);
    }

    private void RequireTwoPort()
    {
        if (Ports != 2)
        {
            throw new InvalidOperationException($"This needs a two-port; the network has {Ports} ports.");
        }
    }

    /// <summary>
    /// Port 2 of this network joined to port 1 of <paramref name="next"/>; the reference resistances at the joint may differ.
    /// Null when the joined network has no scattering matrix.
    /// </summary>
    public ScatteringParameters? Cascade(ScatteringParameters next)
    {
        ArgumentNullException.ThrowIfNull(next);
        RequireTwoPort();
        next.RequireTwoPort();
        ImmutableArray<Expression> outer = [References[0], next.References[1]];
        var f = Field(_waves.Cast<ComplexExpression>().Concat(next._waves.Cast<ComplexExpression>()), References.Concat(next.References));

        // rows (I - S') v - (I + S') z i = 0 of both networks; unknowns b1, b4, V, I at the joint
        var matrix = new Complex[4, 4];
        var right = new Complex[4, 2];
        for (int network = 0; network < 2; network++)
        {
            var part = network == 0 ? this : next;
            var s = In(f, part._waves);
            for (int row = 0; row < 2; row++)
            {
                int equation = (2 * network) + row;
                for (int column = 0; column < 4; column++)
                {
                    matrix[equation, column] = f.ComplexZero;
                }

                right[equation, 0] = right[equation, 1] = f.ComplexZero;
                for (int port = 0; port < 2; port++)
                {
                    var delta = port == row ? f.ComplexOne : f.ComplexZero;
                    var z = new Complex(f.Of(part.References[port]), f.Zero);
                    var ofV = f.Sub(delta, s[row, port]);
                    var ofI = -f.Mul(f.Add(delta, s[row, port]), z);
                    bool joint = port != network;
                    if (joint)
                    {
                        matrix[equation, 2] = f.Add(matrix[equation, 2], ofV);
                        matrix[equation, 3] = network == 0 ? f.Add(matrix[equation, 3], ofI) : f.Sub(matrix[equation, 3], ofI);
                    }
                    else
                    {
                        // v = a + b, i = (a - b) / z
                        var over = f.Div(ofI, z);
                        matrix[equation, network] = f.Add(matrix[equation, network], f.Sub(ofV, over));
                        right[equation, network] = -f.Add(ofV, over);
                    }
                }
            }
        }

        if (!f.TrySolve(matrix, right, out var x))
        {
            return null;
        }

        return new(Out(f, new[,] { { x[0, 0], x[0, 1] }, { x[1, 0], x[1, 1] } }), outer);
    }

    /// <summary>Whether $S_{ij} = S_{ji}$.</summary>
    public PropertyVerdict IsReciprocal
    {
        get
        {
            var f = Field(_waves.Cast<ComplexExpression>(), References);
            var s = In(f, _waves);
            var differences = new List<Ratio>();
            for (int i = 0; i < Ports; i++)
            {
                for (int j = i + 1; j < Ports; j++)
                {
                    var d = f.Sub(f.Mul(s[i, j], new(f.Of(References[j]), f.Zero)), f.Mul(s[j, i], new(f.Of(References[i]), f.Zero)));
                    differences.Add(d.Re);
                    differences.Add(d.Im);
                }
            }

            return AllZero(f, differences);
        }
    }

    private static PropertyVerdict AllZero(ExactField f, IEnumerable<Ratio> values)
    {
        var verdicts = values.Select(f.IsZero).ToList();
        return verdicts.Contains(PropertyVerdict.No) ? PropertyVerdict.No
            : verdicts.Contains(PropertyVerdict.Undecided) ? PropertyVerdict.Undecided
            : PropertyVerdict.Yes;
    }

    // D - S'^H D S' with D = diag(1/z): the power absorbed by the network is a^H M a
    private Complex[,] Absorbed(ExactField f)
    {
        var s = In(f, _waves);
        var m = new Complex[Ports, Ports];
        var d = References.Select(z => new Complex(f.Div(f.One, f.Of(z)), f.Zero)).ToArray();
        for (int i = 0; i < Ports; i++)
        {
            for (int j = 0; j < Ports; j++)
            {
                var value = i == j ? d[i] : f.ComplexZero;
                for (int k = 0; k < Ports; k++)
                {
                    value = f.Sub(value, f.Mul(f.Mul(s[k, i].Conjugate(), d[k]), s[k, j]));
                }

                m[i, j] = value;
            }
        }

        return m;
    }

    /// <summary>Whether no power is lost: $S^H S = I$.</summary>
    public PropertyVerdict IsLossless
    {
        get
        {
            var f = Field(_waves.Cast<ComplexExpression>(), References);
            return AllZero(f, Absorbed(f).Cast<Complex>().SelectMany(c => new[] { c.Re, c.Im }));
        }
    }

    /// <summary>Whether no power is created: $I - S^H S$ is positive semidefinite (every principal minor is nonnegative).</summary>
    public PropertyVerdict IsPassive
    {
        get
        {
            var f = Field(_waves.Cast<ComplexExpression>(), References);
            var m = Absorbed(f);
            bool undecided = false;
            for (int set = 1; set < 1 << Ports; set++)
            {
                var chosen = Enumerable.Range(0, Ports).Where(i => (set & (1 << i)) != 0).ToArray();
                switch (f.Sign(Determinant(f, m, chosen, chosen).Re))
                {
                    case < 0:
                        return PropertyVerdict.No;
                    case null:
                        undecided = true;
                        break;
                }
            }

            return undecided ? PropertyVerdict.Undecided : PropertyVerdict.Yes;
        }
    }

    private static Complex Determinant(ExactField f, Complex[,] m, int[] rows, int[] columns)
    {
        if (rows.Length == 1)
        {
            return m[rows[0], columns[0]];
        }

        var sum = f.ComplexZero;
        for (int k = 0; k < columns.Length; k++)
        {
            if (m[rows[0], columns[k]].IsZero)
            {
                continue;
            }

            var term = f.Mul(m[rows[0], columns[k]], Determinant(f, m, rows[1..], [.. columns.Where((_, i) => i != k)]));
            sum = k % 2 == 0 ? f.Add(sum, term) : f.Sub(sum, term);
        }

        return sum;
    }

    /// <summary>
    /// The reflection at port 1 of a two-port whose port 2 is terminated in <paramref name="load"/> (the reference resistance
    /// of port 2 when omitted): $\Gamma_{in} = S_{11} + S_{12} S_{21} \Gamma_L / (1 - S_{22} \Gamma_L)$. For a one-port, $S_{11}$.
    /// </summary>
    public ReflectionFigures InputReflection(ComplexImpedance? load = null)
    {
        if (Ports == 1)
        {
            var one = Field(_waves.Cast<ComplexExpression>(), References);
            return ReflectionFigures.From(one, one.Of(_waves[0, 0]));
        }

        RequireTwoPort();
        var termination = load ?? ComplexImpedance.Of(References[1], 0);
        var f = Field(_waves.Cast<ComplexExpression>().Concat(termination.IsOpen ? [] : [termination.Value]), References);
        var s = In(f, _waves);
        var gamma = f.ComplexOne;
        if (!termination.IsOpen)
        {
            var z = f.Of(termination.Value);
            var r = new Complex(f.Of(References[1]), f.Zero);
            var sum = f.Add(z, r);
            gamma = sum.IsZero ? throw new InvalidOperationException("The load has no reflection coefficient: Z + Z0 is zero.")
                : f.Div(f.Sub(z, r), sum);
        }

        var below = f.Sub(f.ComplexOne, f.Mul(s[1, 1], gamma));
        return below.IsZero
            ? throw new InvalidOperationException("The input reflection is unbounded: 1 - S22 ΓL is zero.")
            : ReflectionFigures.From(f, f.Add(s[0, 0], f.Div(f.Mul(f.Mul(s[0, 1], s[1, 0]), gamma), below)));
    }

    /// <summary>
    /// $-10 \log_{10} |S_{21}|^2$ in dB between the reference resistances; null when nothing is transmitted.
    /// </summary>
    public Expression? InsertionLoss
    {
        get
        {
            RequireTwoPort();
            var f = Field(_waves.Cast<ComplexExpression>(), References);
            var squared = f.Mul(f.SquaredAbs(f.Of(_waves[1, 0])), f.Div(f.Of(References[0]), f.Of(References[1])));
            return squared.IsZero ? null : (-10 * Fn.Log10(f.Expr(squared))).Simplify();
        }
    }

    /// <summary>
    /// Determinant, factor $K$, stability circles and maximum available gain of a two-port. The load circle has centre
    /// $\overline{S_{22} - \Delta \overline{S_{11}}} / (|S_{22}|^2 - |\Delta|^2)$ and radius
    /// $|S_{12} S_{21}| / \big||S_{22}|^2 - |\Delta|^2\big|$; the source circle has ports 1 and 2 exchanged.
    /// </summary>
    public StabilityAnalysis Stability()
    {
        RequireTwoPort();
        var f = Field(_waves.Cast<ComplexExpression>(), References);
        var s = In(f, _waves);

        // S12 S21, S11 and S22 are the same for S and S'
        var through = f.Mul(s[0, 1], s[1, 0]);
        var delta = f.Sub(f.Mul(s[0, 0], s[1, 1]), through);
        Ratio s11 = f.SquaredAbs(s[0, 0]), s22 = f.SquaredAbs(s[1, 1]), d = f.SquaredAbs(delta), p = f.SquaredAbs(through);
        var numerator = f.Add(f.Sub(f.Sub(f.One, s11), s22), d);
        var root = Expression.Sqrt(f.Expr(p)).Simplify();
        var k = p.IsZero ? null : (f.Expr(numerator) / (2 * root)).Simplify();

        int?[] signs = p.IsZero
            ? [f.Sign(f.Sub(f.One, s11)), f.Sign(f.Sub(f.One, s22))]
            : [f.Sign(f.Sub(f.One, d)), f.Sign(numerator), f.Sign(f.Sub(f.Mul(numerator, numerator), f.Mul(f.Of(new Rational(4)), p)))];
        var verdict = signs.Any(x => x <= 0) ? PropertyVerdict.No
            : signs.Any(x => x is null) ? PropertyVerdict.Undecided
            : PropertyVerdict.Yes;

        Expression? gain = null;
        if (verdict == PropertyVerdict.Yes)
        {
            var ratio = f.Div(f.Of(References[0]), f.Of(References[1]));
            var forward = f.Mul(f.SquaredAbs(s[1, 0]), ratio);
            if (p.IsZero)
            {
                gain = f.Expr(f.Div(forward, f.Mul(f.Sub(f.One, s11), f.Sub(f.One, s22))));
            }
            else if (!s[0, 1].IsZero)
            {
                var backward = f.Div(f.SquaredAbs(s[0, 1]), ratio);
                gain = (Expression.Sqrt(f.Expr(f.Div(forward, backward))) * (k! - Expression.Sqrt((k! * k!) - 1))).Simplify();
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Determinant", $"\\Delta = S_{{11}} S_{{22}} - S_{{12}} S_{{21}} = {f.Expr(delta).ToLatex()}");
            if (k is not null)
            {
                Steps.AddFormula("Rollet factor",
                    $"K = \\frac{{1 - |S_{{11}}|^2 - |S_{{22}}|^2 + |\\Delta|^2}}{{2 |S_{{12}} S_{{21}}|}} = {k.ToLatex()}");
            }
        }

        StabilityCircle? Circle(Complex own, Complex other, Ratio ownSquared)
        {
            var below = f.Sub(ownSquared, d);
            if (below.IsZero)
            {
                return null;
            }

            var top = f.Sub(own, f.Mul(delta, other.Conjugate())).Conjugate();
            var center = f.Expr(f.Div(top, new(below, f.Zero)));
            return f.Sign(below) is { } sign ? new(center, (root * sign / f.Expr(below)).Simplify()) : null;
        }

        return new(verdict, f.Expr(delta), k, Circle(s[1, 1], s[0, 0], s22), Circle(s[0, 0], s[1, 1], s11), gain);
    }

    internal static ScatteringParameters FromWaves(ComplexExpression[,] waves, ImmutableArray<Expression> references) => new(waves, references);

    internal static ImmutableArray<Expression> CheckReferences(Si<ElectricResistance>[] references, int ports) => Spread(references, ports);
}
