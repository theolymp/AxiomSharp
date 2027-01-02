namespace AxiomSharp.Circuits;

/// <summary>Whether a load can be matched with the chosen kind of network.</summary>
public enum MatchingStatus
{
    /// <summary>No such network exists; <see cref="MatchingResult{T}.Reason"/> says why.</summary>
    Impossible,

    /// <summary>The solutions are listed.</summary>
    Found,

    /// <summary>The load already equals the reference resistance: nothing has to be added.</summary>
    AlreadyMatched,
}

/// <summary>The answer of a matching problem.</summary>
public sealed partial record MatchingResult<T>(MatchingStatus Status, ImmutableArray<T> Solutions, string? Reason);

/// <summary>Which element of an L-section sits next to the load.</summary>
public enum LSectionTopology
{
    /// <summary>Load, series element, shunt element, source.</summary>
    SeriesAtLoad,

    /// <summary>Load, shunt element, series element, source.</summary>
    ShuntAtLoad,
}

/// <summary>Whether an element lies in the line or across it.</summary>
public enum MatchingPosition
{
    /// <summary>In series.</summary>
    Series,

    /// <summary>Across the line, to ground.</summary>
    Shunt,
}

/// <summary>How a stub ends.</summary>
public enum StubEnd
{
    /// <summary>Open end.</summary>
    Open,

    /// <summary>Shorted end.</summary>
    Shorted,
}

/// <summary>One lossless element of a matching network.</summary>
/// <param name="Position">Series or shunt.</param>
/// <param name="Immittance">The reactance $X$ in ohms (series) or the susceptance $B$ in siemens (shunt) at the design frequency.</param>
/// <param name="Capacitance">$C$ in farads when the element is a capacitor, else null.</param>
/// <param name="Inductance">$L$ in henries when the element is an inductor, else null.</param>
public sealed record MatchingElement(MatchingPosition Position, Expression Immittance, Expression? Capacitance, Expression? Inductance);

/// <summary>An L-section in front of a load.</summary>
/// <param name="Topology">Which element is next to the load.</param>
/// <param name="Elements">The elements from the load towards the source (a vanishing element is left out).</param>
/// <param name="Reflection">The reflection of the finished network, computed again from the element values.</param>
/// <param name="AngularFrequency">The design frequency.</param>
/// <param name="Load">The load.</param>
/// <param name="Reference">The resistance matched to.</param>
public sealed partial record MatchingNetwork(LSectionTopology Topology, ImmutableArray<MatchingElement> Elements, ReflectionFigures Reflection,
    Expression AngularFrequency, ComplexImpedance Load, Expression Reference)
{
    /// <summary>The node of <see cref="ToCircuit"/> where the source is connected.</summary>
    public static CircuitNode Input => new("in");

    /// <summary>
    /// The network with its load between <see cref="Input"/> and ground; the load's reactance is realised by the inductor or
    /// capacitor that has it at the design frequency.
    /// </summary>
    public Circuit ToCircuit()
    {
        var omega = AngularFrequency;
        List<CircuitElement> parts = [];
        var node = Input;

        foreach (var element in Elements.Reverse())
        {
            // at most one element is in series, so the node behind it is the load
            var to = element.Position == MatchingPosition.Series ? new CircuitNode("load") : CircuitNode.Ground;
            var name = $"{(element.Position == MatchingPosition.Series ? "s" : "p")}{parts.Count}";
            parts.Add(element.Capacitance is { } c
                ? new Capacitor("C" + name, node, to, c)
                : new Inductor("L" + name, node, to, element.Inductance!));
            if (element.Position == MatchingPosition.Series)
            {
                node = to;
            }
        }

        var x = Load.Value.Imaginary.Simplify();
        var reactive = x is not ConstantExpression { Value: var v } || v != Rational.Zero;
        var middle = reactive ? new CircuitNode("zzload") : CircuitNode.Ground;
        parts.Add(new Resistor("Rload", node, middle, Load.Value.Real));
        if (x is ConstantExpression { Value: var reactance } && reactance != Rational.Zero)
        {
            parts.Add(reactance > Rational.Zero
                ? new Inductor("Lload", middle, CircuitNode.Ground, (x / omega).Simplify())
                : new Capacitor("Cload", middle, CircuitNode.Ground, (-1 / (omega * x)).Simplify()));
        }

        return [.. parts];
    }
}

/// <summary>A quarter-wave line of impedance $Z_T = \sqrt{Z_0 R}$.</summary>
public sealed record QuarterWaveMatch(Expression Impedance, ReflectionFigures Reflection);

/// <summary>A single stub across the line.</summary>
/// <param name="Distance">Distance of the stub from the load in wavelengths, in $[0, 1/2)$.</param>
/// <param name="Length">Length of the stub in wavelengths, in $[0, 1/2)$.</param>
/// <param name="StubSusceptance">Susceptance of the stub times $Z_0$.</param>
/// <param name="End">Open or shorted.</param>
/// <param name="Reflection">The reflection of the finished line, computed again.</param>
public sealed record StubMatch(Expression Distance, Expression Length, Expression StubSusceptance, StubEnd End, ReflectionFigures Reflection);

/// <summary>
/// Lossless matching of a load to a real reference resistance. Loads and references are exact numbers, so every decision is
/// exact; the element values keep their square roots.
/// </summary>
public static class Matching
{
    private static Rational Number(Expression e, string what) => e.Simplify() is ConstantExpression { Value: var v }
        ? v
        : throw new ArgumentException($"Matching needs numbers; the {what} is {e}.");

    private static (Rational R, Rational X, Rational Z0, string? Reason) Read(ComplexImpedance load, Si<ElectricResistance> reference)
    {
        var z0 = Number(ScatteringParameters.Positive(reference), "reference resistance");
        if (load.IsOpen)
        {
            return (Rational.Zero, Rational.Zero, z0, "An open load takes no power: no lossless network can match it.");
        }

        var r = Number(load.Value.Real, "load resistance");
        var x = Number(load.Value.Imaginary, "load reactance");
        var reason = r == Rational.Zero ? "A load without resistance takes no power: no lossless network can match it."
            : r < Rational.Zero ? "A load with negative resistance gives power away and is not matched by this method."
            : null;
        return (r, x, z0, reason);
    }

    private static Expression Root(Rational value) => Expression.Sqrt(Expression.Constant(value)).Simplify();

    private static Expression Const(Rational value) => Expression.Constant(value);

    private static Expression Reduced(Expression e)
    {
        var field = new ExactField([e]);
        return field.Expr(field.Of(e));
    }

    /// <summary>
    /// All L-sections of two reactances. With the series element at the load $R + j(X + X_s)$ needs $R \le Z_0$:
    /// $X + X_s = \pm\sqrt{R (Z_0 - R)}$. With the shunt element at the load, $Y = G + j B_L$ needs $G \le 1/Z_0$:
    /// $B_L + B = \pm\sqrt{G (1/Z_0 - G)}$.
    /// </summary>
    /// <param name="angularFrequency">The design frequency; a value in hertz converts with $2\pi$.</param>
    /// <param name="load">The load at that frequency.</param>
    /// <param name="reference">The resistance to match to.</param>
    public static MatchingResult<MatchingNetwork> LSections(Si<AngularFrequency> angularFrequency, ComplexImpedance load,
        Si<ElectricResistance> reference)
    {
        var (r, x, z0, reason) = Read(load, reference);
        if (reason is not null)
        {
            return new(MatchingStatus.Impossible, [], reason);
        }

        var omega = angularFrequency.Value;
        if (omega.GetVariables().IsEmpty && new ExactField([omega]) is var check && check.Sign(check.Of(omega)) <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(angularFrequency), "The design frequency is positive.");
        }

        if (r == z0 && x == Rational.Zero)
        {
            return new(MatchingStatus.AlreadyMatched, [], null);
        }

        var solutions = new List<MatchingNetwork>();
        MatchingElement? Element(MatchingPosition position, Expression value)
        {
            var field = new ExactField([value]);
            if (field.Sign(field.Of(value)) is not { } sign || sign == 0)
            {
                return null;
            }

            var series = position == MatchingPosition.Series;
            var inductor = series ? sign > 0 : sign < 0;

            // X = wL or -1/(wC); B = wC or -1/(wL)
            var size = sign < 0 ? -value : value;
            var quantity = (series == inductor ? size / omega : 1 / (omega * size)).Simplify();
            return new(position, value, inductor ? null : quantity, inductor ? quantity : null);
        }

        void Add(LSectionTopology topology, MatchingElement? first, MatchingElement? second)
        {
            var elements = new[] { first, second }.OfType<MatchingElement>().ToImmutableArray();
            if (!solutions.Any(s => s.Elements.SequenceEqual(elements)))
            {
                solutions.Add(new(topology, elements, Finished(elements, omega, r, x, z0), omega, load, Const(z0)));
            }
        }

        if (r <= z0)
        {
            var root = Root(r * (z0 - r));
            foreach (int sign in r == z0 ? [1] : (int[])[1, -1])
            {
                var total = sign * root;
                Add(LSectionTopology.SeriesAtLoad,
                    Element(MatchingPosition.Series, Reduced(total - Const(x))),
                    Element(MatchingPosition.Shunt, Reduced(total * Const(Rational.One / (r * z0)))));
            }
        }

        var norm = (r * r) + (x * x);
        Rational g = r / norm, bl = -x / norm;
        if (g <= Rational.One / z0)
        {
            var root = Root(g * ((Rational.One / z0) - g));
            foreach (int sign in g == Rational.One / z0 ? [1] : (int[])[1, -1])
            {
                var total = sign * root;
                Add(LSectionTopology.ShuntAtLoad,
                    Element(MatchingPosition.Shunt, Reduced(total - Const(bl))),
                    Element(MatchingPosition.Series, Reduced(total * Const(z0 / g))));
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Load and reference",
                $"Z_L = {load.Value.ToLatex()},\\ Z_0 = {Const(z0).ToLatex()},\\ Q^2 = \\frac{{R_>}}{{R_<}} - 1");
            foreach (var network in solutions)
            {
                var values = network.Elements.Select(e => $"{(e.Position == MatchingPosition.Series ? "X" : "B")} = {e.Immittance.ToLatex()}");
                Steps.AddFormula($"{network.Topology}", string.Join(",\\ ", values));
            }
        }

        return new(MatchingStatus.Found, [.. solutions], null);
    }

    // the input reflection from the element values alone
    private static ReflectionFigures Finished(ImmutableArray<MatchingElement> elements, Expression omega, Rational r, Rational x, Rational z0)
    {
        var immittances = elements.Select(e => e.Capacitance is { } c
            ? e.Position == MatchingPosition.Series ? -1 / (omega * c) : omega * c
            : e.Position == MatchingPosition.Series ? omega * e.Inductance! : -1 / (omega * e.Inductance!)).ToList();
        var f = new ExactField(immittances);
        var z = new Complex(f.Of(r), f.Of(x));
        for (int i = 0; i < elements.Length; i++)
        {
            var j = new Complex(f.Zero, f.Of(immittances[i]));
            z = elements[i].Position == MatchingPosition.Series ? f.Add(z, j) : f.Div(f.ComplexOne, f.Add(f.Div(f.ComplexOne, z), j));
        }

        var reference = new Complex(f.Of(z0), f.Zero);
        return ReflectionFigures.From(f, f.Div(f.Sub(z, reference), f.Add(z, reference)));
    }

    /// <summary>A quarter-wave transformer; it matches a purely resistive load only.</summary>
    public static MatchingResult<QuarterWaveMatch> QuarterWave(ComplexImpedance load, Si<ElectricResistance> reference)
    {
        var (r, x, z0, reason) = Read(load, reference);
        if (reason is null && x != Rational.Zero)
        {
            reason = "A quarter-wave line matches a resistance only; first cancel the reactance or put the line at a voltage extremum.";
        }

        if (reason is not null)
        {
            return new(MatchingStatus.Impossible, [], reason);
        }

        if (r == z0)
        {
            return new(MatchingStatus.AlreadyMatched, [], null);
        }

        var impedance = Root(z0 * r);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Quarter-wave line", $"Z_T = \\sqrt{{Z_0 R}} = {impedance.ToLatex()}");
        }

        var f = new ExactField([impedance]);
        var zt = f.Of(impedance);
        var input = f.Div(f.Mul(zt, zt), f.Of(r));
        var gamma = new Complex(f.Div(f.Sub(input, f.Of(z0)), f.Add(input, f.Of(z0))), f.Zero);
        return new(MatchingStatus.Found, [new(impedance, ReflectionFigures.From(f, gamma))], null);
    }

    /// <summary>
    /// A stub across a line of impedance $Z_0$: at the distance where the normalised admittance is $1 + j b_1$ the stub adds
    /// $-j b_1$. With $t = \tan(2 \pi d / \lambda)$ and $y_L = g + j b$: $(b^2 + g^2 - g) t^2 - 2 b t + (1 - g) = 0$.
    /// </summary>
    /// <param name="load">The load.</param>
    /// <param name="reference">The impedance of the line and the stub.</param>
    /// <param name="end">Open or shorted stub.</param>
    public static MatchingResult<StubMatch> SingleStub(ComplexImpedance load, Si<ElectricResistance> reference, StubEnd end)
    {
        var (r, x, z0, reason) = Read(load, reference);
        if (reason is not null)
        {
            return new(MatchingStatus.Impossible, [], reason);
        }

        if (r == z0 && x == Rational.Zero)
        {
            return new(MatchingStatus.AlreadyMatched, [], null);
        }

        var norm = (r * r) + (x * x);
        Rational g = z0 * r / norm, b = -z0 * x / norm, lead = (b * b) + (g * g) - g;

        // null stands for d = lambda/4, where tan has its pole
        List<Expression?> tangents = [];
        if (lead == Rational.Zero)
        {
            tangents.Add(Const((Rational.One - g) / (2 * b)));
            tangents.Add(null);
        }
        else
        {
            var square = g * (((Rational.One - g) * (Rational.One - g)) + (b * b));
            foreach (int sign in (int[])[1, -1])
            {
                tangents.Add(Reduced((Const(b) + (sign * Root(square))) * Const(Rational.One / lead)));
            }
        }

        var solutions = tangents.Select(t => Stub(t, g, b, end)).ToImmutableArray();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Normalised load admittance", $"y_L = {Const(g).ToLatex()} + j\\left({Const(b).ToLatex()}\\right)");
            foreach (var t in tangents)
            {
                Steps.AddFormula("Stub position", t is null ? "d = \\lambda / 4" : $"\\tan(2 \\pi d / \\lambda) = {t.ToLatex()}");
            }
        }

        return new(MatchingStatus.Found, solutions, null);
    }

    private static StubMatch Stub(Expression? t, Rational g, Rational b, StubEnd end)
    {
        var f = new ExactField([t]);
        var load = new Complex(f.Of(g), f.Of(b));

        // admittance seen at distance d: (y + jt) / (1 + j y t), or 1/y at a quarter wave
        var moved = t is null
            ? f.Div(f.ComplexOne, load)
            : f.Div(f.Add(load, new(f.Zero, f.Of(t))), f.Add(f.ComplexOne, f.Mul(load, new(f.Zero, f.Of(t)))));
        var susceptance = f.Sub(f.Zero, moved.Im);
        var total = f.Add(moved, new(f.Zero, susceptance));
        var gamma = f.Div(f.Sub(f.ComplexOne, total), f.Add(f.ComplexOne, total));
        var bs = f.Expr(susceptance);
        var distance = t is null ? Const(new Rational(1, 4)) : Turns(t, f.Sign(f.Of(t))!.Value);
        var sign = f.Sign(susceptance)!.Value;
        Expression length;
        if (end == StubEnd.Open)
        {
            length = Turns(bs, sign);
        }
        else if (sign == 0)
        {
            length = Const(new Rational(1, 4));
        }
        else
        {
            var inverse = f.Expr(f.Div(f.Sub(f.Zero, f.One), susceptance));
            length = Turns(inverse, -sign);
        }

        return new(distance, length, bs, end, ReflectionFigures.From(f, gamma));
    }

    // atan(t) / (2 pi), moved into [0, 1/2)
    private static Expression Turns(Expression t, int sign)
    {
        if (sign == 0)
        {
            return Const(Rational.Zero);
        }

        var turns = Fn.Atan(t) / (2 * Fn.Pi);
        return (sign < 0 ? turns + Const(new Rational(1, 2)) : turns).Simplify();
    }
}
