using AxiomSharp.Units.Quantities;
using AxiomSharp.Calculus;

namespace AxiomSharp.Circuits;

/// <summary>What the amplitude of a sinusoidal source and the magnitude of a phasor mean.</summary>
public enum AmplitudeScale
{
    /// <summary>Peak values: $x(t) = \operatorname{Re}(X e^{i\omega t})$ and $S = V \bar I / 2$.</summary>
    Peak,

    /// <summary>Root-mean-square values: $x(t) = \sqrt2 \operatorname{Re}(X e^{i\omega t})$ and $S = V \bar I$.</summary>
    Rms,
}

// a complex rational function; every letter is real
internal readonly record struct Complex(Ratio Re, Ratio Im)
{
    public bool IsZero => Re.IsZero && Im.IsZero;

    public static Complex operator +(Complex a, Complex b) => new(a.Re + b.Re, a.Im + b.Im);

    public static Complex operator -(Complex a) => new(-a.Re, -a.Im);

    public static Complex operator *(Complex a, Complex b) => new((a.Re * b.Re) - (a.Im * b.Im), (a.Re * b.Im) + (a.Im * b.Re));

    public static Complex operator /(Complex a, Complex b)
    {
        var norm = (b.Re * b.Re) + (b.Im * b.Im);
        var top = a * b.Conjugate();
        return new(top.Re / norm, top.Im / norm);
    }

    public Complex Conjugate() => new(Re, -Im);

    // p(j w): the powers of s (variable 0) become powers of j w
    public static Complex At(MultivariatePolynomial<Rational> p, Ratio omega)
    {
        var ring = p.Ring;
        var zero = new Ratio(ring.One - ring.One, ring.One);
        var powers = new List<Ratio> { new(ring.One, ring.One) };
        Ratio re = zero, im = zero;
        foreach (var (monomial, coefficient) in p.Terms)
        {
            var rest = ring.One * coefficient;
            for (int i = 1; i < ring.Variables.Count; i++)
            {
                if (monomial[i] > 0)
                {
                    rest *= ring.Variable(i).Power(monomial[i]);
                }
            }

            int k = monomial[0];
            while (powers.Count <= k)
            {
                powers.Add(powers[^1] * omega);
            }

            var term = new Ratio(rest, ring.One) * powers[k];
            switch (k % 4)
            {
                case 0: re += term; break;
                case 1: im += term; break;
                case 2: re -= term; break;
                default: im -= term; break;
            }
        }

        return new(re, im);
    }
}

public sealed partial record Circuit
{
    /// <summary>
    /// The sinusoidal steady state at the angular frequency <paramref name="angularFrequency"/>, exact: every independent source is
    /// $\hat x\cos(\omega t + \varphi)$ with its value as amplitude $\hat x$ (peak or RMS, see <paramref name="scale"/>) and its
    /// <c>Phase</c>. The letters are real. Initial values play no role. The result is the steady state the circuit settles in only if all
    /// natural modes are stable.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="angularFrequency"/> is a number that is not positive.</exception>
    /// <exception cref="InvalidOperationException">
    /// The determinant vanishes at $s = i\omega$ (resonance without loss), a source has another frequency, or there is no unique solution.
    /// </exception>
    /// <exception cref="NotSupportedException">A value is not a rational function.</exception>
    public AcSolution SolveAc(Si<AngularFrequency> angularFrequency, AmplitudeScale scale)
    {
        var omega = angularFrequency.Value;
        var sources = Elements.Where(e => e is VoltageSource or CurrentSource).ToList();
        foreach (var source in sources)
        {
            if (FrequencyOf(source) is { } f && !(f - omega).Simplify().IsZero)
            {
                throw new InvalidOperationException($"{source.Name} has the frequency {f}, not {omega}: use SolveAc(scale) for several frequencies.");
            }
        }

        return new AcSolution(this, omega, scale, sources);
    }

    /// <summary>
    /// The steady state with sources of several frequencies: each source gives its <c>Frequency</c>, each frequency is solved on its own
    /// with the other sources off, and time functions are the sum.
    /// </summary>
    /// <exception cref="InvalidOperationException">A source has no frequency, or <see cref="SolveAc(Si{AngularFrequency}, AmplitudeScale)"/> fails.</exception>
    public AcSuperposition SolveAc(AmplitudeScale scale)
    {
        var groups = new List<(Expression Omega, List<CircuitElement> Sources)>();
        foreach (var source in Elements.Where(e => e is VoltageSource or CurrentSource))
        {
            var f = FrequencyOf(source) ?? throw new InvalidOperationException($"{source.Name} has no AngularFrequency.");
            int i = groups.FindIndex(g => (g.Omega - f).Simplify().IsZero);
            if (i < 0)
            {
                groups.Add((f, [source]));
            }
            else
            {
                groups[i].Sources.Add(source);
            }
        }

        return groups.Count == 0
            ? throw new InvalidOperationException("The circuit has no independent source.")
            : new AcSuperposition([.. groups.Select(g => new AcSolution(this, g.Omega, scale, g.Sources))]);
    }
}

/// <summary>Sinusoidal steady states of several frequencies, one <see cref="AcSolution"/> each.</summary>
public sealed partial class AcSuperposition
{
    internal AcSuperposition(ImmutableArray<AcSolution> solutions) => Solutions = solutions;

    /// <summary>One solution per frequency, in the order of the first source of each.</summary>
    public ImmutableArray<AcSolution> Solutions { get; }

    /// <summary>The node voltage against ground as a function of $t$: the sum over the frequencies.</summary>
    public Expression VoltageAt(CircuitNode node, VariableExpression t) => Sum(Solutions.Select(s => s.VoltageAt(node, t)));

    /// <summary>The element current as a function of $t$: the sum over the frequencies.</summary>
    public Expression CurrentAt(string element, VariableExpression t) => Sum(Solutions.Select(s => s.CurrentAt(element, t)));

    /// <summary>The average power the element absorbs: the sum over the (distinct) frequencies, whose cross terms average to zero.</summary>
    public Expression ActivePower(string element) => Sum(Solutions.Select(s => s.ActivePower(element)));

    private static Expression Sum(IEnumerable<Expression> terms) => terms.Aggregate((a, b) => a + b).Simplify();
}

/// <summary>
/// The phasors of the sinusoidal steady state at one frequency, as exact complex numbers $X = \mathrm{Re} + i\,\mathrm{Im}$, in the passive
/// sign convention of <see cref="CircuitElement"/>. <see cref="Scale"/> says whether magnitudes are peak or RMS values.
/// </summary>
public sealed partial class AcSolution
{
    private readonly Circuit _circuit;
    private readonly List<(CircuitSystem System, Complex Amplitude, Complex Determinant)> _parts = [];
    private readonly List<(string Letter, Expression Value)> _atoms = [];
    private readonly Ratio _omega;
    private readonly Ratio _zero;
    private readonly Ratio _one;

    internal AcSolution(Circuit circuit, Expression omega, AmplitudeScale scale, List<CircuitElement> sources)
    {
        if (!Enum.IsDefined(scale))
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        if (sources.Count == 0)
        {
            throw new InvalidOperationException("The circuit has no independent source.");
        }

        (_circuit, AngularFrequency, Scale) = (circuit, omega, scale);
        var values = sources.Select(s =>
        {
            var amplitude = Circuit.ValueOf(s)!;
            var phase = Circuit.PhaseOf(s);
            return phase is null
                ? (amplitude, Expression.Constant(Rational.Zero))
                : ((amplitude * Expression.Cos(phase)).Simplify(), (amplitude * Expression.Sin(phase)).Simplify());
        }).ToList();

        // parts of an amplitude that are no rational function (cos 1, sqrt 2) enter as letters of their own
        Expression Rationalised(Expression value)
        {
            if (IsRational(value))
            {
                return value;
            }

            var letter = $"Zphasor{_atoms.Count}";
            _atoms.Add((letter, value));
            return Expression.Variable(letter);
        }

        var parts = values.Select(v => (Re: Rationalised(v.Item1), Im: Rationalised(v.Item2))).ToList();

        // omega = q pi (50 Hz is 100 pi rad/s): pi enters as a letter of its own. It is transcendental, so a determinant
        // with rational coefficients vanishes at omega only if it vanishes identically in the letter.
        var given = omega;
        var positivePi = false;
        if (!IsRational(omega) && WithoutPi(omega, "ZphasorPi") is var lettered && IsRational(lettered))
        {
            // without letters omega is a real number such as 3 - pi, whose sign follows from its digits
            if (omega.GetVariables().IsEmpty && Real.TryCompare(Real.FromExpression(omega), Real.Zero, 100, out var sign))
            {
                if (sign < 0)
                {
                    throw new ArgumentException($"The angular frequency must be positive, not {given}; use SolveDc for 0.", nameof(omega));
                }

                positivePi = sign > 0;
            }

            _atoms.Add(("ZphasorPi", Expression.Pi));
            omega = lettered;
        }

        SymbolIsolation.RequireDistinctNames(circuit.Elements.Select(Circuit.ValueOf)
            .Concat([omega, .. parts.SelectMany(p => new[] { p.Re, p.Im })]));
        var letters = circuit.Elements.Where(e => e is not (VoltageSource or CurrentSource))
            .Select(Circuit.ValueOf)
            .Concat([omega, .. parts.SelectMany(p => new[] { p.Re, p.Im })])
            .SelectMany(e => e?.GetVariables() ?? [])
            .Distinct().Order(StringComparer.Ordinal).ToArray();
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, [Circuit.S.Name, .. letters]);
        ring.Resolve(circuit.Elements.Select(Circuit.ValueOf).Concat([omega, .. parts.SelectMany(p => new[] { p.Re, p.Im })])
            .SelectMany(e => e?.GetSymbols() ?? []));
        _zero = new(ring.One - ring.One, ring.One);
        _one = new(ring.One, ring.One);
        var (wn, wd) = MultivariatePolynomials.ToQuotient(ring, omega, []);
        _omega = Ratio.Of(wn, wd);
        if (_omega.Numerator.IsConstant && _omega.Denominator.IsConstant
            && (_omega.IsZero || (_omega.Numerator.LeadingCoefficient / _omega.Denominator.LeadingCoefficient).IsNegative))
        {
            throw new ArgumentException($"The angular frequency must be positive, not {omega}; use SolveDc for 0.", nameof(omega));
        }

        for (int k = 0; k < sources.Count; k++)
        {
            var system = CircuitSystem.Solve(circuit, dc: false, sources[k].Name, new SystemOptions { Ring = ring, Phasor = true });
            var determinant = Complex.At(system.Determinant, _omega);
            if (determinant.IsZero)
            {
                throw new InvalidOperationException(
                    $"Resonance without loss: the determinant of the circuit vanishes at omega = {given}, there is no sinusoidal steady state.");
            }

            _parts.Add((system, new Complex(system.Parse(parts[k].Re), system.Parse(parts[k].Im)), determinant));
        }

        var positive = letters.Where(v => !v.StartsWith("Zphasor", StringComparison.Ordinal))
            .Select(v => (Condition)new Condition.Relation(
                new FunctionExpression("Im", ring.VariableExpressionAt(ring.IndexOf(v))), RelationKind.Equal, Expression.Constant(Rational.Zero)));
        var conditions = _parts[0].System.Divisors.Select(d => CircuitSystem.NotZero(d.ToExpression())).ToList();
        conditions.AddRange(positive);
        if (!positivePi && (!_omega.Numerator.IsConstant || !_omega.Denominator.IsConstant))
        {
            conditions.Add(new Condition.Relation(given, RelationKind.Greater, Expression.Constant(Rational.Zero)));
        }

        var det = _parts[0].Determinant;
        if (!(det.Re.Numerator.IsConstant && det.Im.Numerator.IsConstant))
        {
            conditions.Add(Condition.Or(CircuitSystem.NotZero(Out(det.Re)), CircuitSystem.NotZero(Out(det.Im))));
        }

        Conditions = [.. conditions.Distinct()];
    }

    /// <summary>The angular frequency $\omega$.</summary>
    public Expression AngularFrequency { get; }

    /// <summary>Peak or RMS.</summary>
    public AmplitudeScale Scale { get; }

    /// <summary>Real letters, $\omega \gt 0$, no vanishing resistance or denominator, and $\det(i\omega) \ne 0$.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>The phasor of the voltage of a node against ground.</summary>
    public ComplexExpression Voltage(CircuitNode node) => Voltage(node, CircuitNode.Ground);

    /// <summary>The phasor of $v_a - v_b$.</summary>
    public ComplexExpression Voltage(CircuitNode a, CircuitNode b) => Out(Across(a, b));

    /// <summary>The phasor of the element current.</summary>
    public ComplexExpression Current(string element) => Out(Through(_circuit[element]));

    /// <summary>$Z = V/I$ of an element.</summary>
    /// <exception cref="InvalidOperationException">No current flows.</exception>
    public ComplexExpression Impedance(string element)
    {
        var found = _circuit[element];
        return Quotient(Across(found.First, found.Second), Through(found), element);
    }

    /// <summary>$Z = -V/I$ seen by the source at its terminals, with all other sources as they are; use it with one source.</summary>
    /// <exception cref="ArgumentException">The element is not an independent source.</exception>
    /// <exception cref="InvalidOperationException">No current flows, or there is more than one source.</exception>
    public ComplexExpression InputImpedance(string source)
    {
        var found = _circuit[source];
        if (found is not (VoltageSource or CurrentSource))
        {
            throw new ArgumentException($"{source} is not an independent source.", nameof(source));
        }

        return _circuit.Elements.Count(e => e is VoltageSource or CurrentSource) > 1
            ? throw new InvalidOperationException("The impedance at a source is defined with one source only: use Thevenin for the others.")
            : Quotient(-Across(found.First, found.Second), Through(found), source);
    }

    /// <summary>The complex power $S$ the element absorbs, $V \bar I / 2$ for peak and $V \bar I$ for RMS values; over all elements it sums to zero.</summary>
    public ComplexExpression ComplexPower(string element) => Out(Power(_circuit[element]));

    /// <summary>The active (average) power $P = \operatorname{Re} S$.</summary>
    public Expression ActivePower(string element) => Out(Power(_circuit[element]).Re);

    /// <summary>The reactive power $Q = \operatorname{Im} S$, positive for an inductor.</summary>
    public Expression ReactivePower(string element) => Out(Power(_circuit[element]).Im);

    /// <summary>The apparent power $|S| = \sqrt{P^2 + Q^2}$.</summary>
    public Expression ApparentPower(string element)
    {
        var s = Power(_circuit[element]);
        return Expression.Sqrt(Out((s.Re * s.Re) + (s.Im * s.Im))).Simplify();
    }

    /// <summary>The power factor $P/|S|$; its sign is that of $P$ (negative for a source).</summary>
    /// <exception cref="InvalidOperationException">The element takes no power at all.</exception>
    public Expression PowerFactor(string element) => Power(_circuit[element]).IsZero
        ? throw new InvalidOperationException($"{element} takes no power: it has no power factor.")
        : (ActivePower(element) / ApparentPower(element)).Simplify();

    /// <summary>$|X|$ of a phasor.</summary>
    public static Expression Magnitude(ComplexExpression phasor)
    {
        ArgumentNullException.ThrowIfNull(phasor);
        return Expression.Sqrt((phasor.Real * phasor.Real) + (phasor.Imaginary * phasor.Imaginary)).Simplify();
    }

    /// <summary>The node voltage as a function of $t$, $\mathrm{Re}\cos\omega t - \mathrm{Im}\sin\omega t$ (times $\sqrt2$ for RMS values).</summary>
    public Expression VoltageAt(CircuitNode node, VariableExpression t) => Time(Voltage(node), t);

    /// <summary>The element current as a function of $t$.</summary>
    public Expression CurrentAt(string element, VariableExpression t) => Time(Current(element), t);

    private Expression Time(ComplexExpression x, VariableExpression t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var angle = AngularFrequency * t;
        var sum = (x.Real * Expression.Cos(angle)) - (x.Imaginary * Expression.Sin(angle));
        return (Scale == AmplitudeScale.Rms ? Expression.Sqrt(2) * sum : sum).Simplify();
    }

    private Complex Sum(Func<CircuitSystem, LinearForm> output)
    {
        var sum = new Complex(_zero, _zero);
        foreach (var (system, amplitude, _) in _parts)
        {
            var h = system.Value(output(system));
            sum += Complex.At(h.Numerator, _omega) / Complex.At(h.Denominator, _omega) * amplitude;
        }

        return sum;
    }

    private Complex Across(CircuitNode a, CircuitNode b) => Sum(s => s.VoltageForm(a, b));

    private Complex Through(CircuitElement element) => Sum(s => s.CurrentForm(element));

    private Complex Power(CircuitElement element)
    {
        var s = Across(element.First, element.Second) * Through(element).Conjugate();
        if (element is IdealTransformer t)
        {
            var ratio = new Complex(_parts[0].System.Parse(t.Ratio), _zero);
            s += Across(t.SecondaryFirst, t.SecondarySecond) * (-(ratio * Through(element))).Conjugate();
        }

        return Scale == AmplitudeScale.Rms ? s : s * new Complex(_one / (_one + _one), _zero);
    }

    private ComplexExpression Quotient(Complex v, Complex i, string element) => i.IsZero
        ? throw new InvalidOperationException($"No current flows through {element}: the impedance is infinite.")
        : Out(v / i);

    private Expression Out(Ratio value) =>
        _atoms.Aggregate(value.ToExpression(), (e, atom) => e.Substitute(atom.Letter, atom.Value)) is var result && _atoms.Count > 0
            ? result.Simplify() : value.ToExpression();

    private ComplexExpression Out(Complex value) => new(Out(value.Re), Out(value.Im));

    private static Expression WithoutPi(Expression value, string letter) => value == Expression.Pi
        ? Expression.Variable(letter)
        : value.GetChildren() is { Count: > 0 } children
            ? value.WithChildren([.. children.Select(c => WithoutPi(c, letter))])
            : value;

    private static bool IsRational(Expression value)
    {
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, [.. value.GetVariables().DefaultIfEmpty("_")]);
        try
        {
            MultivariatePolynomials.ToQuotient(ring, value, []);
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }
}
