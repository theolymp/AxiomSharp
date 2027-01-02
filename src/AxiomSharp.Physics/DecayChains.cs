namespace AxiomSharp.Physics;

/// <summary>Where the activity of a daughter goes compared with that of its parent after a long time.</summary>
public enum DecayEquilibrium
{
    /// <summary>No equilibrium: the daughter does not decay faster than the parent, or one of them is stable.</summary>
    None,

    /// <summary>The ratio of the activities tends to a constant above the branching fraction.</summary>
    Transient,

    /// <summary>Transient equilibrium with a parent so long-lived that the ratio is the branching fraction to within the chosen convention.</summary>
    Secular,
}

/// <summary>Where the amount of a nuclide is largest in $t\ge 0$.</summary>
public enum DecayMaximumStatus
{
    /// <summary>The largest value is not attained: the amount only approaches it (a stable end nuclide), or it is always zero.</summary>
    NoMaximum,

    /// <summary>The amount is largest at the start, $t = 0$ (a parent that only decays).</summary>
    AtStart,

    /// <summary>The time is given exactly.</summary>
    Exact,

    /// <summary>The time is enclosed numerically; <see cref="DecayMaximum.ErrorBound"/> is the half width of the interval.</summary>
    Approximated,
}

/// <summary>The time at which the amount of a nuclide is largest.</summary>
/// <param name="Status">Whether there is a time and how it is known.</param>
/// <param name="Time">The time, or <c>null</c> without a maximum.</param>
/// <param name="ErrorBound">Half width in seconds of the interval around <see cref="Time"/>; zero unless approximated.</param>
public sealed record DecayMaximum(DecayMaximumStatus Status, SiResult<Duration>? Time, Rational ErrorBound)
{
    /// <inheritdoc />
    public override string ToString() => Status switch
    {
        DecayMaximumStatus.NoMaximum => "no maximum",
        DecayMaximumStatus.AtStart => "maximum at t = 0",
        DecayMaximumStatus.Exact => $"maximum at t = {Time}",
        _ => $"maximum at t = {Time!.Value.Evaluate(12).ToDouble().ToString("G10", global::System.Globalization.CultureInfo.InvariantCulture)} s (approximated)",
    };
}

/// <summary>A branch of a decay: the parent turns into the daughter with the given fraction of its decays.</summary>
public sealed record DecayBranch(Nuclide Parent, Nuclide Daughter, Rational Fraction);

/// <summary>
/// A nuclide with its decay constant $\lambda$, either $\ln 2/T$ from a half-life $T$, a given number, or $0$ for a stable one.
/// Identity is the object. No nuclide data is shipped: the values are the caller's.
/// </summary>
public sealed class Nuclide
{
    private Nuclide(Rational coefficient, bool timesLn2, string? name)
    {
        (Coefficient, TimesLn2, Name) = (coefficient, timesLn2, name ?? "nuclide");
    }

    // lambda = Coefficient * (ln 2 if TimesLn2); ln 2 is irrational, so two nuclides have equal lambda exactly if both parts agree
    internal Rational Coefficient { get; }

    internal bool TimesLn2 { get; }

    /// <summary>A label.</summary>
    public string Name { get; }

    /// <summary>A nuclide with a half-life; a plain number means seconds.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The half-life is not a positive number.</exception>
    [CapturesName]
    public static Nuclide WithHalfLife(Si<Duration> halfLife, string? name = null)
        => new(Rational.One / Positive(halfLife.ValueOrNull, nameof(halfLife), "half-life"), true, name);

    /// <summary>A nuclide with a decay constant; a plain number means 1/s.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The constant is not a positive number.</exception>
    [CapturesName]
    public static Nuclide WithDecayConstant(Si<Frequency> decayConstant, string? name = null)
        => new(Positive(decayConstant.ValueOrNull, nameof(decayConstant), "decay constant"), false, name);

    /// <summary>A nuclide that does not decay.</summary>
    [CapturesName]
    public static Nuclide Stable(string? name = null) => new(Rational.Zero, false, name);

    /// <summary>Whether the nuclide does not decay.</summary>
    public bool IsStable => Coefficient.IsZero;

    /// <summary>The decay constant $\lambda$ in 1/s.</summary>
    public SiResult<Frequency> DecayConstant => new(Lambda);

    /// <summary>The half-life $\ln 2/\lambda$.</summary>
    /// <exception cref="InvalidOperationException">The nuclide is stable.</exception>
    public SiResult<Duration> HalfLife => IsStable ? throw new InvalidOperationException($"{Name} is stable.")
        : new(TimesLn2 ? Expression.Constant(Coefficient.Reciprocal()) : (Fn.Ln(2) / Expression.Constant(Coefficient)).Simplify());

    internal Expression Lambda => TimesLn2 ? (Expression.Constant(Coefficient) * Fn.Ln(2)).Simplify() : Expression.Constant(Coefficient);

    internal (Rational, bool) Key => (Coefficient, TimesLn2);

    /// <summary>The age at which the given fraction of an original amount is left: $t = \ln(1/f)/\lambda$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The fraction is not in $(0,1]$.</exception>
    /// <exception cref="InvalidOperationException">The nuclide is stable.</exception>
    public SiResult<Duration> AgeFromRemaining(Rational fraction)
    {
        if (fraction <= Rational.Zero || fraction > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(fraction), $"The remaining fraction {fraction} is not in (0, 1].");
        }

        if (IsStable)
        {
            throw new InvalidOperationException($"{Name} is stable and dates nothing.");
        }

        var age = fraction == Rational.One ? Expression.Constant(Rational.Zero)
            : (Fn.Ln(Expression.Constant(fraction.Reciprocal())) / Lambda).Simplify();
        Steps.Add("age from the remaining fraction: t = ln(1/f)/lambda", age, "radioactive dating");
        return new(age);
    }

    /// <summary>A branch to a daughter with the given fraction of the decays.</summary>
    public DecayBranch To(Nuclide daughter, Rational fraction) => new(this, daughter, fraction);

    /// <summary>All decays lead to the daughter.</summary>
    public static DecayBranch operator >>(Nuclide parent, Nuclide daughter) => new(parent, daughter, Rational.One);

    /// <inheritdoc/>
    public override string ToString() => Name;

    private static Rational Positive(Expression? value, string parameter, string what)
    {
        if (value?.Simplify() is not ConstantExpression { Value: var number })
        {
            throw new ArgumentException($"The {what} must be a number.", parameter);
        }

        return number > Rational.Zero ? number : throw new ArgumentOutOfRangeException(parameter, $"The {what} {number} is not positive.");
    }
}

/// <summary>Nuclides wired by their branches. The decays not listed for a parent leave the chain.</summary>
public sealed class DecayChain
{
    private readonly ImmutableArray<DecayBranch> _branches;

    /// <summary>A chain of branches.</summary>
    /// <exception cref="ArgumentException">
    /// A fraction outside $(0,1]$, fractions of one parent above $1$, a branch given twice, a branch of a stable nuclide or a cycle.
    /// </exception>
    public DecayChain(params ReadOnlySpan<DecayBranch> branches)
    {
        _branches = [.. branches];
        if (_branches.Length == 0)
        {
            throw new ArgumentException("A chain needs at least one branch.", nameof(branches));
        }

        foreach (var branch in _branches)
        {
            ArgumentNullException.ThrowIfNull(branch, nameof(branches));
            ArgumentNullException.ThrowIfNull(branch.Parent, nameof(branches));
            ArgumentNullException.ThrowIfNull(branch.Daughter, nameof(branches));
            if (branch.Fraction <= Rational.Zero || branch.Fraction > Rational.One)
            {
                throw new ArgumentException($"The fraction {branch.Fraction} from {branch.Parent} is not in (0, 1].", nameof(branches));
            }

            if (branch.Parent.IsStable)
            {
                throw new ArgumentException($"{branch.Parent} is stable and cannot decay.", nameof(branches));
            }
        }

        foreach (var group in _branches.GroupBy(b => b.Parent))
        {
            var sum = group.Aggregate(Rational.Zero, (s, b) => s + b.Fraction);
            if (sum > Rational.One)
            {
                throw new ArgumentException($"The fractions of {group.Key} add up to {sum}, more than 1.", nameof(branches));
            }

            if (group.Select(b => b.Daughter).Distinct().Count() != group.Count())
            {
                throw new ArgumentException($"A branch of {group.Key} is given twice.", nameof(branches));
            }
        }

        // topological order; a nuclide left over lies on or behind a cycle
        var all = _branches.SelectMany(b => new[] { b.Parent, b.Daughter }).Distinct().ToList();
        var order = new List<Nuclide>();
        while (order.Count < all.Count)
        {
            var next = all.FirstOrDefault(n => !order.Contains(n) && _branches.Where(b => b.Daughter == n).All(b => order.Contains(b.Parent)))
                ?? throw new ArgumentException("The branches contain a cycle.", nameof(branches));
            order.Add(next);
        }

        Nuclides = [.. order];
    }

    /// <summary>The nuclides, every parent before its daughters.</summary>
    public ImmutableArray<Nuclide> Nuclides { get; }

    /// <summary>The branches.</summary>
    public ImmutableArray<DecayBranch> Branches => _branches;

    /// <summary>The amounts over time from the given amounts at $t = 0$ (numbers of nuclei or moles); the others start at $0$.</summary>
    /// <exception cref="ArgumentException">A nuclide outside the chain or given twice, or a negative amount.</exception>
    public DecayRun Starting(params ReadOnlySpan<(Nuclide Nuclide, Rational Amount)> initial)
    {
        var amounts = new Dictionary<Nuclide, Rational>();
        foreach (var (nuclide, amount) in initial)
        {
            Member(nuclide);
            if (amount < Rational.Zero)
            {
                throw new ArgumentException($"The amount {amount} of {nuclide} is negative.", nameof(initial));
            }

            if (!amounts.TryAdd(nuclide, amount))
            {
                throw new ArgumentException($"{nuclide} is given twice.", nameof(initial));
            }
        }

        return new DecayRun(this, amounts);
    }

    /// <summary>
    /// The kind of equilibrium of a daughter with its parent: transient if $\lambda_d > \lambda_p$, secular if even
    /// $\lambda_d \ge r\,\lambda_p$ with the convention <paramref name="secularRatio"/> $r$ (default $1000$), else none.
    /// </summary>
    public DecayEquilibrium Equilibrium(Nuclide parent, Nuclide daughter, int secularRatio = 1000)
    {
        Branch(parent, daughter);
        ArgumentOutOfRangeException.ThrowIfLessThan(secularRatio, 2);
        return daughter.IsStable || !Exceeds(daughter, parent, Rational.One) ? DecayEquilibrium.None
            : Exceeds(daughter, parent, new Rational(secularRatio)) || daughter.Key == (parent.Coefficient * secularRatio, parent.TimesLn2)
                ? DecayEquilibrium.Secular : DecayEquilibrium.Transient;
    }

    /// <summary>The limit of the ratio of the activities $A_d/A_p = b\,\lambda_d/(\lambda_d-\lambda_p)$ for a daughter with a single parent.</summary>
    /// <exception cref="InvalidOperationException">There is no equilibrium, or the daughter or its parent is fed from elsewhere.</exception>
    public Expression ActivityRatioLimit(Nuclide parent, Nuclide daughter)
    {
        var branch = Branch(parent, daughter);
        if (Equilibrium(parent, daughter) == DecayEquilibrium.None)
        {
            throw new InvalidOperationException($"{daughter} reaches no equilibrium with {parent}.");
        }

        if (_branches.Any(b => b.Daughter == parent) || _branches.Any(b => b.Daughter == daughter && b.Parent != parent))
        {
            throw new InvalidOperationException("The limit holds for a parent at the head of the chain that is the only source of the daughter.");
        }

        return (Expression.Constant(branch.Fraction) * daughter.Lambda / (daughter.Lambda - parent.Lambda)).Simplify();
    }

    /// <summary>
    /// The age from the measured ratio of stable daughter to remaining parent, if there was no daughter at the start:
    /// $t = \ln(1 + r/b)/\lambda$ with the branching fraction $b$.
    /// </summary>
    /// <exception cref="ArgumentException">The daughter is not stable or fed from another nuclide, or the ratio is negative.</exception>
    public SiResult<Duration> AgeFromRatio(Nuclide parent, Nuclide daughter, Rational daughterPerParent)
    {
        var branch = Branch(parent, daughter);
        if (!daughter.IsStable || _branches.Any(b => b.Daughter == daughter && b.Parent != parent) || _branches.Any(b => b.Daughter == parent))
        {
            throw new ArgumentException("Dating needs a stable daughter fed only by this parent, at the head of the chain.", nameof(daughter));
        }

        if (daughterPerParent < Rational.Zero)
        {
            throw new ArgumentException($"The ratio {daughterPerParent} is negative.", nameof(daughterPerParent));
        }

        var age = daughterPerParent.IsZero ? Expression.Constant(Rational.Zero)
            : (Fn.Ln(Expression.Constant(Rational.One + daughterPerParent / branch.Fraction)) / parent.Lambda).Simplify();
        Steps.Add("age from the ratio of daughter to parent: t = ln(1 + r/b)/lambda", age, "radioactive dating");
        return new(age);
    }

    private static bool Exceeds(Nuclide a, Nuclide b, Rational factor)
    {
        if (a.TimesLn2 == b.TimesLn2)
        {
            return a.Coefficient > factor * b.Coefficient;
        }

        // ln 2 against a rational: never equal, so enough digits decide
        var ln2 = RationalMath.Ln(2, 60);
        return a.Coefficient * (a.TimesLn2 ? ln2 : Rational.One) > factor * b.Coefficient * (b.TimesLn2 ? ln2 : Rational.One);
    }

    internal void Member(Nuclide nuclide)
    {
        ArgumentNullException.ThrowIfNull(nuclide);
        if (!Nuclides.Contains(nuclide))
        {
            throw new ArgumentException($"{nuclide} is not part of this chain.");
        }
    }

    private DecayBranch Branch(Nuclide parent, Nuclide daughter)
    {
        Member(parent);
        Member(daughter);
        return _branches.FirstOrDefault(b => b.Parent == parent && b.Daughter == daughter)
            ?? throw new ArgumentException($"There is no branch from {parent} to {daughter}.");
    }

    // the name, with the position in the chain where the name does not tell the nuclides apart
    internal string Label(Nuclide nuclide)
        => nuclide.Name == "nuclide" || Nuclides.Count(n => n.Name == nuclide.Name) > 1 ? $"{nuclide.Name} {Nuclides.IndexOf(nuclide) + 1}" : nuclide.Name;

    /// <inheritdoc />
    public override string ToString() => string.Join(", ", _branches.Select(b => $"{Label(b.Parent)} -> {Label(b.Daughter)}" + (b.Fraction == Rational.One ? "" : $" ({b.Fraction})")));
}

/// <summary>The amounts of a chain over time, exact expressions in <see cref="Time"/> (seconds), also for equal decay constants.</summary>
public sealed class DecayRun
{
    private readonly Dictionary<Nuclide, Rational> _initial;
    private readonly Dictionary<Nuclide, Expression> _amounts = [];

    internal DecayRun(DecayChain chain, Dictionary<Nuclide, Rational> initial) => (Chain, _initial) = (chain, initial);

    /// <summary>The chain.</summary>
    public DecayChain Chain { get; }

    /// <summary>The time in seconds.</summary>
    public VariableExpression Time { get; } = Expression.Variable("t");

    /// <summary>The amount of a nuclide as an expression in <see cref="Time"/>.</summary>
    public Expression this[Nuclide nuclide]
    {
        get
        {
            Chain.Member(nuclide);
            if (!_amounts.TryGetValue(nuclide, out var found))
            {
                _amounts[nuclide] = found = Solve(nuclide);
                Steps.Add($"amount of {nuclide}: Bateman solution, the sum over all paths into it", found, "decay chain");
            }

            return found;
        }
    }

    /// <summary>The amount after a time; a plain number means seconds.</summary>
    public Expression Amount(Nuclide nuclide, Si<Duration> after) => At(this[nuclide], after);

    /// <summary>The activity $\lambda N(t)$ in decays per second (for amounts in nuclei).</summary>
    public Expression Activity(Nuclide nuclide)
    {
        Chain.Member(nuclide);
        return (nuclide.Lambda * this[nuclide]).Simplify();
    }

    /// <summary>The activity after a time.</summary>
    public SiResult<Frequency> Activity(Nuclide nuclide, Si<Duration> after) => new(At(Activity(nuclide), after));

    private Expression At(Expression value, Si<Duration> after)
    {
        var time = after.Value.Simplify();
        if (time is ConstantExpression { Value: var t } && t < Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(after), "The solution starts at t = 0.");
        }

        return value.Substitute(Time, time).Simplify();
    }

    /// <summary>
    /// When the amount of a nuclide is largest in $t\ge0$. Exact for a daughter of a single parent at the head of the chain
    /// with nothing of the daughter at the start, $t = \ln(\lambda_d/\lambda_p)/(\lambda_d-\lambda_p)$, and $t = 1/\lambda$ for
    /// equal constants. In every other case (branches, longer chains, daughter present at the start) the sign changes of the
    /// derivative are enclosed with 100-digit arithmetic and the largest of the local maxima and $t=0$ is taken.
    /// </summary>
    public DecayMaximum Maximum(Nuclide daughter)
    {
        Chain.Member(daughter);
        var feeding = Chain.Branches.Where(b => b.Daughter == daughter).ToList();
        var amount = Numeric(daughter);
        if (amount.IsZero)
        {
            return new(DecayMaximumStatus.NoMaximum, null, Rational.Zero);
        }

        var best = (Value: amount.Value(Rational.Zero), Time: Rational.Zero, HalfWidth: Rational.Zero);
        var changes = amount.Derivative().SignChanges();
        foreach (var (middle, halfWidth, before) in changes)
        {
            if (before > 0 && amount.Value(middle) is var value && value > best.Value)
            {
                best = (value, middle, halfWidth);
            }
        }

        var noise = new Rational(1, BigInteger.Pow(10, 50));
        if (amount.Limit > best.Value + noise || daughter.IsStable)
        {
            return new(DecayMaximumStatus.NoMaximum, null, Rational.Zero);
        }

        if (best.Time.IsZero)
        {
            return new(DecayMaximumStatus.AtStart, new(Expression.Constant(Rational.Zero)), Rational.Zero);
        }

        if (feeding.Count == 1 && !Chain.Branches.Any(b => b.Daughter == feeding[0].Parent) && _initial.GetValueOrDefault(daughter).IsZero)
        {
            var parent = feeding[0].Parent;
            var time = parent.Key == daughter.Key
                ? (1 / parent.Lambda).Simplify()
                : (Fn.Ln((daughter.Lambda / parent.Lambda).Simplify()) / (daughter.Lambda - parent.Lambda)).Simplify();
            return new(DecayMaximumStatus.Exact, new(time), Rational.Zero);
        }

        var shown = new Rational(BigInteger.Pow(10, 40));
        var rounded = new Rational((best.Time * shown).Numerator / (best.Time * shown).Denominator) / shown;
        return new(DecayMaximumStatus.Approximated, new(ConstantExpression.Approximately(rounded)),
            best.HalfWidth + Rational.Abs(best.Time - rounded));
    }

    // the amount as numbers: the same sum over paths and poles as Response, with rates to 120 digits
    private ExponentialPolynomial Numeric(Nuclide target)
    {
        var ln2 = RationalMath.Ln(2, 120);
        Rational Rate(Nuclide n) => n.TimesLn2 ? ExponentialPolynomial.Round(n.Coefficient * ln2) : n.Coefficient;
        var terms = new List<(Rational, Rational[])>();

        void Walk(Nuclide at, List<Nuclide> path, Rational weight)
        {
            if (at == target)
            {
                terms.AddRange(Poles(path.Select(Rate).ToList(), weight));
                return;
            }

            foreach (var branch in Chain.Branches.Where(b => b.Parent == at))
            {
                path.Add(branch.Daughter);
                Walk(branch.Daughter, path, ExponentialPolynomial.Round(weight * branch.Fraction * Rate(at)));
                path.RemoveAt(path.Count - 1);
            }
        }

        foreach (var (source, amount) in _initial)
        {
            if (!amount.IsZero)
            {
                Walk(source, [source], amount);
            }
        }

        return new(terms);
    }

    private static IEnumerable<(Rational, Rational[])> Poles(List<Rational> rates, Rational weight)
    {
        foreach (var pole in rates.GroupBy(r => r))
        {
            var (a, m) = (pole.Key, pole.Count());
            var series = new Rational[m];
            Array.Fill(series, Rational.Zero);
            series[0] = weight;
            foreach (var other in rates.Where(r => r != a))
            {
                // 1/(other - a + u) = sum (-u)^k / gap^(k+1)
                var inverse = ExponentialPolynomial.Round((other - a).Reciprocal());
                var next = new Rational[m];
                for (var k = 0; k < m; k++)
                {
                    next[k] = ExponentialPolynomial.Round((series[k] - (k > 0 ? next[k - 1] : Rational.Zero)) * inverse);
                }

                series = next;
            }

            var polynomial = new Rational[m];
            var factorial = Rational.One;
            for (var power = 0; power < m; power++)
            {
                factorial = factorial * new Rational(Math.Max(power, 1));
                polynomial[power] = series[m - 1 - power] / factorial;
            }

            yield return (a, polynomial);
        }
    }

    /// <summary>The amounts from $0$ to <paramref name="until"/> as an SVG drawing.</summary>
    public string ToSvg(Si<Duration> until, int samples = 120)
    {
        var end = SvgCanvas.Number(until.Value);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(end, nameof(until));
        ArgumentOutOfRangeException.ThrowIfLessThan(samples, 2);
        var curves = Chain.Nuclides.Select(n =>
        {
            var f = this[n].Compile<double>(Time);
            return Enumerable.Range(0, samples + 1).Select(i => (X: end * i / samples, Y: f.Invoke(end * i / samples))).ToList();
        }).ToList();
        var top = Math.Max(curves.Max(c => c.Max(p => p.Y)), 1e-300);
        var (unit, size) = end < 180 ? ("s", 1.0) : end < 10_800 ? ("min", 60.0) : end < 259_200 ? ("h", 3600.0)
            : end < 1000 * 86_400.0 ? ("d", 86_400.0) : ("a", 31_557_600.0);
        var last = end / size;

        // the legend stands right of the plot
        // large and small amounts in a power of ten, so that the labels stay short
        var power = top is < 1e5 and >= 1e-3 ? 0 : (int)Math.Floor(Math.Log10(top));
        var per = Math.Pow(10, power);
        var svg = new SvgCanvas(0, last * 1.3, 0, top / per, 600, 360);
        svg.XAxis(0, 0, last, $"t in {unit}");
        svg.YAxis(0, 0, top / per, power == 0 ? "amount" : $"amount in 1e{power}");
        for (var i = 0; i < curves.Count; i++)
        {
            svg.Polyline(curves[i].Select(p => (p.X / size, p.Y / per)), SvgCanvas.Colour(i));
            svg.Text(last * 1.05, top / per, Chain.Label(Chain.Nuclides[i]), SvgCanvas.Colour(i), dy: 16 * i + 10);
        }

        return svg.ToString();
    }

    private Expression Solve(Nuclide target)
    {
        Expression sum = 0;
        foreach (var (source, amount) in _initial)
        {
            if (!amount.IsZero)
            {
                sum += Paths(source, target, [source], amount);
            }
        }

        return sum.Simplify();
    }

    // every path contributes N0 * prod(b lambda) * inverse Laplace of prod 1/(s + lambda_i)
    private Expression Paths(Nuclide at, Nuclide target, List<Nuclide> path, Rational weight)
    {
        if (at == target)
        {
            var factor = (Expression)Expression.Constant(weight);
            foreach (var step in path.Take(path.Count - 1))
            {
                factor *= step.Lambda;
            }

            return factor * Response(path);
        }

        Expression sum = 0;
        foreach (var branch in Chain.Branches.Where(b => b.Parent == at))
        {
            path.Add(branch.Daughter);
            sum += Paths(branch.Daughter, target, path, weight * branch.Fraction);
            path.RemoveAt(path.Count - 1);
        }

        return sum;
    }

    // L^-1 prod (s + a_i)^-1 with repeated poles: at the pole -a of order m the other factors are expanded in u = s + a
    private Expression Response(List<Nuclide> path)
    {
        var poles = path.GroupBy(n => n.Key).Select(g => (g.First().Lambda, Order: g.Count())).ToList();
        Expression sum = 0;
        foreach (var (a, m) in poles)
        {
            var series = new Expression[m];
            series[0] = 1;
            for (var k = 1; k < m; k++)
            {
                series[k] = 0;
            }

            foreach (var (other, order) in poles)
            {
                if (ReferenceEquals(other, a))
                {
                    continue;
                }

                var gap = (other - a).Simplify();
                var factor = new Expression[m];
                var binomial = Rational.One;
                for (var n = 0; n < m; n++)
                {
                    factor[n] = Expression.Constant(binomial) * Expression.Pow(gap, -(order + n));
                    binomial = binomial * new Rational(-order - n) / new Rational(n + 1);
                }

                var product = new Expression[m];
                for (var k = 0; k < m; k++)
                {
                    Expression term = 0;
                    for (var n = 0; n <= k; n++)
                    {
                        term += series[n] * factor[k - n];
                    }

                    product[k] = term.Simplify();
                }

                series = product;
            }

            Expression polynomial = 0;
            var factorial = BigInteger.One;
            for (var power = 0; power < m; power++)
            {
                factorial *= Math.Max(power, 1);
                polynomial += series[m - 1 - power] / Expression.Constant(new Rational(factorial))
                    * (power == 0 ? (Expression)1 : Expression.Pow(Time, power));
            }

            sum += polynomial * (a is ConstantExpression { Value.IsZero: true } ? 1 : Fn.Exp((-a * Time).Simplify()));
        }

        return sum.Simplify();
    }

    /// <inheritdoc />
    public override string ToString() => $"{Chain}; at t = 0: {string.Join(", ", _initial.Select(p => $"{Chain.Label(p.Key)} = {p.Value}"))}";
}
