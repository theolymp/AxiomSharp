namespace AxiomSharp.Chemistry;

/// <summary>
/// An ideal aqueous solution (activities equal concentrations, one volume) solved by the charge balance
/// $h - K_w/h + \Delta + \sum_s c_s\,(z_s - \sum_j j\,\alpha_j(h)) = 0$ with $h = [H^+]$, $\Delta$ the charge of the
/// strong ions and $\alpha_j$ the fraction that has lost $j$ protons. The left side grows with $h$, so there is exactly
/// one positive root. All constants come from the caller; $K_w = 0$ neglects the water.
/// </summary>
public sealed class AqueousSolution
{
    private AqueousSolution(Expression kw, Expression strong, ImmutableArray<Solute> weak)
    {
        Kw = kw;
        Strong = strong;
        Weak = weak;
    }

    // top is the charge of the fully protonated form
    internal sealed record Solute(Expression Concentration, int Top, ImmutableArray<Expression> Constants);

    /// <summary>The ion product of water.</summary>
    public Expression Kw { get; }

    // strong cations minus strong anions
    internal Expression Strong { get; }

    internal ImmutableArray<Solute> Weak { get; }

    /// <summary>Water with the given ion product.</summary>
    public static AqueousSolution Water(Expression kw) => new(ChemistryMath.NotNegative(kw, nameof(kw)), 0, []);

    /// <summary>Adds a fully dissociated acid ($c$ counts the protons given off: $2c$ for a strong diprotic acid).</summary>
    public AqueousSolution StrongAcid(Si<Concentration> concentration) =>
        new(Kw, (Strong - StandardState.Relative(concentration, nameof(concentration))).Tidy(), Weak);

    /// <summary>Adds a fully dissociated base ($c$ counts the hydroxide ions).</summary>
    public AqueousSolution StrongBase(Si<Concentration> concentration) =>
        new(Kw, (Strong + StandardState.Relative(concentration, nameof(concentration))).Tidy(), Weak);

    /// <summary>Adds a weak acid $H_nA$ with its constants $K_{a1}, \dots, K_{an}$.</summary>
    public AqueousSolution Acid(Si<Concentration> concentration, params Expression[] ka)
    {
        ArgumentNullException.ThrowIfNull(ka);
        ArgumentOutOfRangeException.ThrowIfZero(ka.Length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ka.Length, 6);
        foreach (var k in ka)
        {
            ChemistryMath.Positive(k, nameof(ka));
        }

        var relative = StandardState.Relative(concentration, nameof(concentration));
        return new(Kw, Strong, Weak.Add(new(relative, 0, [.. ka])));
    }

    /// <summary>Adds a weak base B with $K_b$; its conjugate acid has $K_a = K_w/K_b$.</summary>
    public AqueousSolution Base(Si<Concentration> concentration, Expression kb)
    {
        var relative = StandardState.Relative(concentration, nameof(concentration));
        ChemistryMath.Positive(kb, nameof(kb));
        return ChemistryMath.Sign(Kw) == 0
            ? throw new InvalidOperationException("A weak base needs the ion product of water.")
            : new(Kw, Strong, Weak.Add(new(relative, 1, [(Kw / kb).Tidy()])));
    }

    /// <summary>The solution after adding water: every concentration times $V/V_\text{end}$.</summary>
    public AqueousSolution Diluted(Si<Volume> volume, Si<Volume> finalVolume)
    {
        ChemistryMath.Positive(volume.Value, nameof(volume));
        ChemistryMath.Positive(finalVolume.Value, nameof(finalVolume));
        if (ChemistryMath.Sign(finalVolume.Value - volume.Value) is -1)
        {
            throw new ArgumentOutOfRangeException(nameof(finalVolume), "Adding water does not reduce the volume.");
        }

        var factor = volume.Value / finalVolume.Value;
        return new(Kw, (Strong * factor).Tidy(),
            [.. Weak.Select(s => s with { Concentration = (s.Concentration * factor).Tidy() })]);
    }

    /// <summary>The exact concentration $[H^+]$. With letters only if the equation has degree 1 or 2.</summary>
    public SiResult<Concentration> HydrogenIons() => StandardState.Concentration(RelativeHydrogenIons());

    // [H+] relative to 1 mol/L, the value the pH is the logarithm of
    private Expression RelativeHydrogenIons()
    {
        Expression[] product = [1];
        var denominators = Weak.Select(Terms).ToList();
        foreach (var t in denominators)
        {
            product = Polynomials.Product(product, t.Denominator);
        }

        var p = Polynomials.Product([-Kw, Strong, 1], product);
        for (var s = 0; s < Weak.Length; s++)
        {
            var term = Polynomials.Product([0, 1], denominators[s].Charge);
            for (var other = 0; other < Weak.Length; other++)
            {
                if (other != s)
                {
                    term = Polynomials.Product(term, denominators[other].Denominator);
                }
            }

            p = Polynomials.Sum(p, Polynomials.Times(Weak[s].Concentration, term));
        }

        p = Polynomials.Tidy(p);
        while (p.Length > 0 && ChemistryMath.Sign(p[0]) == 0)
        {
            p = p[1..];
        }

        if (p.Length < 2)
        {
            throw new InvalidOperationException("The charge balance has no positive root.");
        }

        Expression h;
        if (Polynomials.IsNumeric(p))
        {
            var lead = ((ConstantExpression)p[^1]).Value;
            var bound = (Rational)1 + p.Aggregate(Rational.Zero, (s, c) => s + Rational.Abs(((ConstantExpression)c).Value / lead));
            // zero is not a root any more, so the closed lower end is harmless
            h = Polynomials.Root(p, Rational.Zero, bound).Tidy();
        }
        else if (ChemistryMath.Sign(Kw) == 0 && ChemistryMath.Sign(Strong) != 0)
        {
            throw new NotSupportedException("With letters, strong ions need the ion product of water.");
        }
        else
        {
            h = Polynomials.IncreasingRoot(p);
        }

        if (ChemistryMath.Sign(h) is 0 or -1)
        {
            throw new InvalidOperationException("The charge balance has no positive root.");
        }

        Steps.Add("Charge balance", h, "positive root");
        return h;
    }

    /// <summary>$\mathrm{pH} = -\log_{10} h$.</summary>
    public Expression Ph() => -Fn.Log10(RelativeHydrogenIons());

    /// <summary>The pH as a number with the given number of digits.</summary>
    public Rational Ph(int digits)
    {
        ChemistryMath.Digits(digits);
        return Ph().Evaluate(digits);
    }

    /// <summary>
    /// The fractions $\alpha_0, \dots, \alpha_n$ of the forms of a weak solute (in the order added) from fully protonated to
    /// fully deprotonated, at the hydrogen ion concentration $h$.
    /// </summary>
    public ImmutableArray<Expression> Fractions(int solute, Si<Concentration> h) =>
        RelativeFractions(solute, StandardState.Relative(h, nameof(h), positive: true));

    private ImmutableArray<Expression> RelativeFractions(int solute, Expression h)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(solute);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(solute, Weak.Length);
        ChemistryMath.Positive(h, nameof(h));
        var k = Weak[solute].Constants;
        var terms = new Expression[k.Length + 1];
        Expression product = 1;
        for (var j = 0; j <= k.Length; j++)
        {
            terms[j] = product * Expression.Pow(h, k.Length - j);
            if (j < k.Length)
            {
                product *= k[j];
            }
        }

        var sum = terms.Aggregate((a, b) => a + b);
        return [.. terms.Select(t => (t / sum).Tidy())];
    }

    // the charge the solutes add to the balance, as a function of h
    internal Expression SoluteCharge(Expression h) => Weak.Select((s, i) =>
        s.Concentration * (s.Top - RelativeFractions(i, h).Select((a, j) => j * a).Aggregate((a, b) => a + b)))
        .Aggregate(Strong, (a, b) => a + b);

    // denominator and charge (times the denominator) as polynomials in h
    private static (Expression[] Denominator, Expression[] Charge) Terms(Solute solute)
    {
        var n = solute.Constants.Length;
        var denominator = new Expression[n + 1];
        var charge = new Expression[n + 1];
        Expression product = 1;
        for (var j = 0; j <= n; j++)
        {
            denominator[n - j] = product;
            charge[n - j] = (solute.Top - j) * product;
            if (j < n)
            {
                product *= solute.Constants[j];
            }
        }

        return (denominator, charge);
    }
}

/// <summary>
/// The titration of a sample with a strong acid or base. The added volume is an explicit expression of $h$,
/// $V = -V_0 (h - K_w/h + S_a(h))/(h - K_w/h \pm c_t)$, and the pH at a volume is the root of the mixture.
/// </summary>
public sealed record Titration(AqueousSolution Sample, Si<Volume> SampleVolume, Si<Concentration> Titrant, bool WithBase)
{
    /// <summary>The solution after adding the volume $V$ of titrant.</summary>
    public AqueousSolution At(Si<Volume> volume)
    {
        ChemistryMath.NotNegative(volume.Value, nameof(volume));
        var total = SampleVolume.Value + volume.Value;
        var diluted = Sample.Diluted(SampleVolume.Value, total);
        var added = StandardState.Concentration(StandardState.Relative(Titrant, nameof(Titrant), positive: true) * volume.Value / total);
        return WithBase ? diluted.StrongBase(added) : diluted.StrongAcid(added);
    }

    /// <summary>The pH after adding the volume $V$.</summary>
    public Expression PhAt(Si<Volume> volume) => At(volume).Ph();

    /// <summary>
    /// The volume of titrant that gives the hydrogen ion concentration $h$, for example as a curve over the pH with
    /// $h = 10^{-\mathrm{pH}}$. Values outside the range of the titration come out negative.
    /// </summary>
    public SiResult<Volume> VolumeAt(Si<Concentration> h)
    {
        var x = StandardState.Relative(h, nameof(h), positive: true);
        Check();
        var water = x - Sample.Kw / x;
        var added = StandardState.Relative(Titrant, nameof(Titrant));
        var titrant = WithBase ? added : -added;
        return new((-SampleVolume.Value * (water + Sample.SoluteCharge(x)) / (water + titrant)).Tidy());
    }

    /// <summary>
    /// The volumes at which whole numbers of protons are neutralised: for a base as titrant
    /// $V_j = V_0 (-\Delta + c (j - z))/c_t$, for an acid $V_j = V_0 (\Delta + c (z - j))/c_t$, $j = 0, \dots, n$, with the
    /// charge $\Delta$ of the strong ions and the top charge $z$ of at most one weak solute. Only positive volumes are
    /// listed; with letters the sign of each must be decidable.
    /// </summary>
    public ImmutableArray<SiResult<Volume>> EquivalenceVolumes()
    {
        if (Sample.Weak.Length > 1)
        {
            throw new NotSupportedException("Equivalence volumes are given for at most one weak solute.");
        }

        Check();
        var found = new List<Expression>();
        var weak = Sample.Weak.Length == 1 ? Sample.Weak[0] : null;
        for (var j = 0; j <= (weak?.Constants.Length ?? 0); j++)
        {
            var protons = weak is null ? -Sample.Strong : -Sample.Strong + weak.Concentration * (j - weak.Top);
            var volume = (SampleVolume.Value * (WithBase ? protons : -protons) / StandardState.Relative(Titrant, nameof(Titrant))).Tidy();
            var sign = ChemistryMath.Sign(volume)
                ?? throw new NotSupportedException($"Whether the volume {volume} is positive cannot be decided.");
            if (sign == 1)
            {
                found.Add(volume);
            }
        }

        if (!WithBase)
        {
            found.Reverse();
        }

        return [.. found.Select(v => new SiResult<Volume>(v))];
    }

    private void Check()
    {
        ChemistryMath.Positive(SampleVolume.Value, nameof(SampleVolume));
        ChemistryMath.Positive(Titrant.Value, nameof(Titrant));
    }

    /// <summary>The Henderson-Hasselbalch approximation $pK_a + \log_{10}(c_b/c_a)$ of a buffer.</summary>
    public static Expression HendersonHasselbalch(Expression ka, Si<Concentration> acid, Si<Concentration> conjugateBase) =>
        -Fn.Log10(ChemistryMath.Positive(ka, nameof(ka)))
        + Fn.Log10(ChemistryMath.Positive(conjugateBase.Value, nameof(conjugateBase)) / ChemistryMath.Positive(acid.Value, nameof(acid)));
}

/// <summary>The solubility of a salt $M_mA_n$ with $K_{sp} = [M]^m [A]^n$, ideal and without side reactions.</summary>
public static class Solubility
{
    private static void Check(int cations, int anions)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cations, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(anions, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cations, 6);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(anions, 6);
    }

    /// <summary>The molar solubility in pure water: $s = (K_{sp}/(m^m n^n))^{1/(m+n)}$.</summary>
    public static SiResult<Concentration> Molar(Expression ksp, int cations, int anions)
    {
        Check(cations, anions);
        ChemistryMath.NotNegative(ksp, nameof(ksp));
        var factor = Rational.Pow(cations, cations) * Rational.Pow(anions, anions);
        return StandardState.Concentration(Expression.Pow(ksp / ChemistryMath.N(factor), ChemistryMath.N(new Rational(1, cations + anions))).Tidy());
    }

    /// <summary>
    /// The molar solubility with ions already present: the root of $(ms + c_M)^m (ns + c_A)^n = K_{sp}$. With letters it
    /// holds if $c_M^m c_A^n \le K_{sp}$.
    /// </summary>
    public static SiResult<Concentration> Molar(Expression ksp, int cations, int anions, Si<Concentration> cationPresent, Si<Concentration> anionPresent)
    {
        Check(cations, anions);
        ChemistryMath.Positive(ksp, nameof(ksp));
        var presentCations = StandardState.Relative(cationPresent, nameof(cationPresent));
        var presentAnions = StandardState.Relative(anionPresent, nameof(anionPresent));
        Expression[] p = [1];
        for (var i = 0; i < cations + anions; i++)
        {
            p = Polynomials.Product(p, i < cations ? [presentCations, cations] : [presentAnions, anions]);
        }

        p[0] -= ksp;
        p = Polynomials.Tidy(p);
        var excess = ChemistryMath.Sign(p[0]);
        if (excess == 1)
        {
            throw new InvalidOperationException("The ion product already exceeds Ksp: a precipitate forms.");
        }

        if (excess is null && p[0].GetVariables().Count == 0)
        {
            throw new NotSupportedException("Whether the ion product exceeds Ksp cannot be decided.");
        }

        if (!Polynomials.IsNumeric(p))
        {
            return StandardState.Concentration(Polynomials.IncreasingRoot(p));
        }

        var lead = ((ConstantExpression)p[^1]).Value;
        var bound = (Rational)1 + p.Aggregate(Rational.Zero, (s, c) => s + Rational.Abs(((ConstantExpression)c).Value / lead));
        return StandardState.Concentration(Polynomials.Root(p, Rational.Zero, bound).Tidy());
    }

    /// <summary>Whether the ion product $[M]^m [A]^n$ exceeds $K_{sp}$; null if it cannot be decided.</summary>
    public static bool? Precipitates(Expression ksp, int cations, int anions, Si<Concentration> cation, Si<Concentration> anion)
    {
        Check(cations, anions);
        ChemistryMath.NotNegative(ksp, nameof(ksp));
        var x = StandardState.Relative(cation, nameof(cation));
        var y = StandardState.Relative(anion, nameof(anion));
        return ChemistryMath.Sign(Expression.Pow(x, cations) * Expression.Pow(y, anions) - ksp) is { } s ? s > 0 : null;
    }
}
