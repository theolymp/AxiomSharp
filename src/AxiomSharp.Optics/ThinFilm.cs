namespace AxiomSharp.Optics;

/// <summary>A homogeneous layer: its index and either its phase thickness $\delta = 2\pi\tilde n d\cos\theta/\lambda$ or its thickness $d$.</summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain length is in metres and a plain angle is in radians.</remarks>
public sealed record FilmLayer
{
    private FilmLayer(RefractiveIndex index, Expression? phase, Expression? thickness) =>
        (Index, Phase, Thickness) = (index, phase is null ? null : new(phase), thickness is null ? null : new(thickness));

    /// <summary>The index.</summary>
    public RefractiveIndex Index { get; }

    /// <summary>The phase thickness, if the layer is given by it.</summary>
    public SiResult<AngleKind>? Phase { get; }

    /// <summary>The thickness in the unit of the wavelength of the stack, if the layer is given by it.</summary>
    public SiResult<LengthKind>? Thickness { get; }

    /// <summary>A layer with $\delta = \pi/2$ at the design wavelength and the angle of the stack; transparent material.</summary>
    public static FilmLayer QuarterWave(RefractiveIndex index) => OfPhase(index, (Fn.Pi / 2).Tidy());

    /// <summary>A layer with $\delta = \pi$; transparent material.</summary>
    public static FilmLayer HalfWave(RefractiveIndex index) => OfPhase(index, Fn.Pi);

    /// <summary>A transparent layer with the phase thickness <paramref name="phase"/>.</summary>
    public static FilmLayer OfPhase(RefractiveIndex index, Si<AngleKind> phase)
    {
        if (!index.IsTransparent)
        {
            throw new ArgumentException("An absorbing layer is given by its thickness.", nameof(index));
        }

        return new(index, OpticsMath.NotNegative(phase, nameof(phase)), null);
    }

    /// <summary>A layer of thickness $d$; the stack needs a wavelength in the same unit.</summary>
    public static FilmLayer OfThickness(RefractiveIndex index, Si<LengthKind> thickness) =>
        new(index, null, OpticsMath.NotNegative(thickness, nameof(thickness)));
}

/// <summary>
/// Layers between a transparent ambient medium and a substrate, evaluated with characteristic (transfer) matrices
/// $$M_j = \begin{pmatrix}\cos\delta_j &amp; -i\sin\delta_j/\eta_j\\ -i\eta_j\sin\delta_j &amp; \cos\delta_j\end{pmatrix},$$
/// $\eta = n\cos\theta$ for s and $n/\cos\theta$ for p. The first layer is the one next to the ambient medium. Absorbing
/// materials are supported at normal incidence; layers in which the wave would be evanescent are refused.
/// </summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain length is in metres and a plain angle is in radians.</remarks>
public sealed partial record ThinFilm
{
    // exact results are built for at most this many layers whose matrix is not made of numbers only
    private const int MaxSymbolicLayers = 8;
    private const int MaxDecay = 300;
    private readonly Expression? _wavelength;

    /// <summary>The stack.</summary>
    public ThinFilm(Expression ambient, IEnumerable<FilmLayer> layers, RefractiveIndex substrate)
    {
        Ambient = OpticsMath.Positive(ambient, nameof(ambient));
        ArgumentNullException.ThrowIfNull(layers);
        Layers = [.. layers];
        Substrate = substrate;
    }

    /// <summary>The index of the medium the light comes from.</summary>
    public Expression Ambient { get; }

    /// <summary>The layers, outermost first.</summary>
    public ImmutableArray<FilmLayer> Layers { get; }

    /// <summary>The index behind the last layer.</summary>
    public RefractiveIndex Substrate { get; }

    /// <summary>The angle of incidence in the ambient medium in radians; null for normal incidence.</summary>
    public Expression? Incidence { get; init; }

    /// <summary>The polarisation (matters at oblique incidence only).</summary>
    public Polarisation Polarisation { get; init; }

    /// <summary>The vacuum wavelength, needed for layers given by their thickness.</summary>
    public Expression? Wavelength
    {
        get => _wavelength;
        init => _wavelength = value is null ? null : OpticsMath.Positive(value, nameof(Wavelength));
    }

    /// <summary>What letters have to satisfy at oblique incidence: the wave propagates in every medium.</summary>
    public ImmutableArray<Condition> Conditions
    {
        get
        {
            if (!IsOblique)
            {
                return [];
            }

            CheckAngle();
            var conditions = ImmutableArray.CreateBuilder<Condition>();
            if (Incidence!.GetVariables().Count > 0)
            {
                conditions.Add(Incidence >= 0);
                conditions.Add(Incidence < (Fn.Pi / 2).Tidy());
            }

            foreach (var n in Layers.Select(l => l.Index.N).Append(Substrate.N).Distinct())
            {
                var radicand = Radicand(n);
                if (radicand.GetVariables().Count > 0)
                {
                    conditions.Add(radicand > 0);
                }
            }

            return conditions.ToImmutable();
        }
    }

    /// <summary>
    /// This stack at another wavelength. Layers given by their phase hold it at one wavelength only: once that is set,
    /// use <see cref="Detuned"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The stack has layers given by their phase and no free wavelength.</exception>
    public ThinFilm AtWavelength(Si<LengthKind> wavelength)
    {
        if (Layers.Any(l => l.Phase is not null) && (Wavelength is not null || Layers.All(l => l.Phase is not null)))
        {
            throw new InvalidOperationException("Layers given by their phase have no thickness: change the wavelength with Detuned.");
        }

        return this with { Wavelength = OpticsMath.Positive(wavelength, nameof(wavelength)) };
    }

    /// <summary>This stack at an angle of incidence in the ambient medium.</summary>
    public ThinFilm AtIncidence(Si<AngleKind> incidence) => this with { Incidence = OpticsMath.Given(incidence, nameof(incidence)) };

    /// <summary>
    /// The stack at the wavelength $\lambda_0/r$: every phase is multiplied by $r = \lambda_0/\lambda$ and the wavelength,
    /// if set, is divided by it (indices kept). Layers given by their thickness need the wavelength first.
    /// </summary>
    public ThinFilm Detuned(Expression ratio)
    {
        OpticsMath.Positive(ratio, nameof(ratio));
        if (Wavelength is null && Layers.Any(l => l.Thickness is not null))
        {
            throw new InvalidOperationException("Layers given by their thickness need a wavelength (AtWavelength) before detuning.");
        }

        return new ThinFilm(Ambient,
            Layers.Select(l => l.Phase is null ? l : FilmLayer.OfPhase(l.Index, (Expression)(ratio * l.Phase.Value).Tidy())), Substrate)
        {
            Incidence = Incidence,
            Polarisation = Polarisation,
            Wavelength = Wavelength is null ? null : (Wavelength / ratio).Tidy(),
        };
    }

    private bool IsOblique => Incidence is not null && !OpticsMath.IsZero(Incidence);

    private void CheckAngle()
    {
        if (!IsOblique)
        {
            return;
        }

        OpticsMath.NotNegative(Incidence!, nameof(Incidence));
        if (OpticsMath.Sign((Incidence! - Fn.Pi / 2).Tidy()) >= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Incidence), "The angle of incidence lies below pi/2.");
        }

        if (!Substrate.IsTransparent || Layers.Any(l => !l.Index.IsTransparent))
        {
            throw new NotSupportedException("Absorbing materials are supported at normal incidence only.");
        }
    }

    // cos of the angle in a medium of index n
    private Expression Cosine(Expression n)
    {
        if (!IsOblique)
        {
            return 1;
        }

        var radicand = Radicand(n);
        if (OpticsMath.Decided(radicand) is 0 or -1)
        {
            throw new InvalidOperationException("The wave is evanescent in a medium of the stack (total internal reflection); this is not supported.");
        }

        return Expression.Sqrt(radicand).Tidy();
    }

    // cos^2 of the angle in a medium of index n
    private Expression Radicand(Expression n) =>
        (1 - OpticsMath.Square((Ambient * OpticsMath.CosSin(Incidence!).Sin / n).Tidy())).Tidy();

    private ComplexExpression Admittance(RefractiveIndex index)
    {
        if (!IsOblique)
        {
            return index.Complex;
        }

        var cosine = Cosine(index.N);
        return OpticsMath.Real((Polarisation == Polarisation.S ? index.N * cosine : index.N / cosine).Tidy());
    }

    private Expression LambdaRequired() => Wavelength
        ?? throw new InvalidOperationException("Layers given by their thickness need a wavelength (AtWavelength).");

    // cos and sin of the complex phase (2 pi d cos(theta)/lambda)(n + i k)
    private (ComplexExpression Cos, ComplexExpression Sin) Trig(FilmLayer layer)
    {
        Expression a, b;
        if (layer.Phase is { } phase)
        {
            (a, b) = (phase.Value, 0);
        }
        else
        {
            var scale = 2 * Fn.Pi * layer.Thickness!.Value / LambdaRequired();
            if (IsOblique)
            {
                scale *= Cosine(layer.Index.N);
            }

            (a, b) = ((scale * layer.Index.N).Tidy(), layer.Index.IsTransparent ? 0 : (scale * layer.Index.Extinction).Tidy());
        }

        // a quarter or half of a wave gives numbers, so that long mirrors stay exact and small
        var (cos, sin) = OpticsMath.QuarterTurns(a) switch
        {
            0 => ((Expression)1, (Expression)0),
            1 => (0, 1),
            2 => (-1, 0),
            3 => (0, -1),
            _ => (Fn.Cos(a), Fn.Sin(a)),
        };
        if (OpticsMath.IsZero(b))
        {
            return (OpticsMath.Real(cos), OpticsMath.Real(sin));
        }

        var cosh = Fn.Cosh(b);
        var sinh = Fn.Sinh(b);
        return (new((cos * cosh).Tidy(), (-sin * sinh).Tidy()), new((sin * cosh).Tidy(), (cos * sinh).Tidy()));
    }

    // (B, C) = M1 ... Mk (1, eta_s), from the substrate outwards
    private (ComplexExpression B, ComplexExpression C) Fields()
    {
        CheckAngle();
        var b = OpticsMath.Real(1);
        var c = Admittance(Substrate);
        int symbolic = 0;
        for (int i = Layers.Length - 1; i >= 0; i--)
        {
            var (cos, sin) = Trig(Layers[i]);
            var eta = Admittance(Layers[i].Index);
            var upper = OpticsMath.Divide(sin, eta).TimesI();
            var lower = (eta * sin).TimesI();
            if (!IsNumber(cos) || !IsNumber(upper) || !IsNumber(lower))
            {
                if (++symbolic > MaxSymbolicLayers)
                {
                    throw new InvalidOperationException($"More than {MaxSymbolicLayers} layers without quarter or half wave phases: use the overloads with digits.");
                }
            }

            (b, c) = ((cos * b - upper * c).Tidy(), (cos * c - lower * b).Tidy());
        }

        return (b, c);
    }

    private static bool IsNumber(ComplexExpression z) =>
        z.Real.Tidy() is ConstantExpression && z.Imaginary.Tidy() is ConstantExpression;

    /// <summary>The amplitude reflection coefficient; p has the sign of <see cref="FresnelCoefficients"/>.</summary>
    public ComplexExpression Reflection()
    {
        var (b, c) = Fields();
        var eta = Admittance(Ambient);
        var r = OpticsMath.Divide(eta * b - c, eta * b + c);
        return IsOblique && Polarisation == Polarisation.P ? new((-r.Real).Tidy(), (-r.Imaginary).Tidy()) : r;
    }

    /// <summary>$R = |r|^2$, exact.</summary>
    public Expression Reflectance() => OpticsMath.NormSquared(Reflection());

    /// <summary>$T = 4\eta_0\operatorname{Re}\eta_s/|\eta_0 B + C|^2$, exact.</summary>
    public Expression Transmittance()
    {
        var (b, c) = Fields();
        var eta = Admittance(Ambient);
        var substrate = Admittance(Substrate);
        return (4 * eta.Real * substrate.Real / OpticsMath.NormSquared(eta * b + c)).Tidy();
    }

    /// <summary>The absorbed part $1 - R - T$.</summary>
    public Expression Absorptance() => (1 - Reflectance() - Transmittance()).Tidy();

    /// <summary>The reflectance to <paramref name="digits"/> decimals; any number of layers.</summary>
    public Rational Reflectance(int digits)
    {
        OpticsMath.Check(digits);
        return RationalMath.Round(Numbers(digits).Reflectance, digits);
    }

    /// <summary>The transmittance to <paramref name="digits"/> decimals.</summary>
    public Rational Transmittance(int digits)
    {
        OpticsMath.Check(digits);
        return RationalMath.Round(Numbers(digits).Transmittance, digits);
    }

    // the same product in rounded complex rationals, with guard digits for the growth in absorbing layers
    private (Rational Reflectance, Rational Transmittance) Numbers(int digits)
    {
        CheckAngle();
        Rational decay = 0;
        foreach (var layer in Layers.Where(l => !l.Index.IsTransparent))
        {
            decay += OpticsMath.Value(2 * Fn.Pi * layer.Thickness!.Value * layer.Index.Extinction / LambdaRequired(), 10);
        }

        if (decay > MaxDecay)
        {
            throw new InvalidOperationException($"The absorbing layers damp by more than exp(-{MaxDecay}): treat the first of them as the substrate.");
        }

        int w = digits + 30 + (Layers.Length / 2) + (int)Rational.Ceiling(decay).Numerator;
        ComplexOf<Rational> Number(ComplexExpression z) => new(OpticsMath.Value(z.Real, w), OpticsMath.Value(z.Imaginary, w));
        static ComplexOf<Rational> Cut(ComplexOf<Rational> z, int w) => new(RationalMath.Round(z.Re, w), RationalMath.Round(z.Im, w));

        var b = ComplexOf<Rational>.One;
        var c = Number(Admittance(Substrate));
        var i = ComplexOf<Rational>.I;
        for (int j = Layers.Length - 1; j >= 0; j--)
        {
            var layer = Layers[j];
            Rational a, extinction = 0;
            if (layer.Phase is { } phase)
            {
                a = OpticsMath.Value(phase.Value, w);
            }
            else
            {
                var scale = OpticsMath.Value(2 * Fn.Pi * layer.Thickness!.Value * Cosine(layer.Index.N) / LambdaRequired(), w);
                a = RationalMath.Round(scale * OpticsMath.Value(layer.Index.N, w), w);
                extinction = RationalMath.Round(scale * OpticsMath.Value(layer.Index.Extinction, w), w);
            }

            var cos = RationalMath.Cos(a, w);
            var sin = RationalMath.Sin(a, w);
            var grow = RationalMath.Exp(extinction, w);
            var fade = RationalMath.Exp(-extinction, w);
            var cosh = (grow + fade) / 2;
            var sinh = (grow - fade) / 2;
            var cosine = new ComplexOf<Rational>(cos * cosh, -sin * sinh);
            var sine = new ComplexOf<Rational>(sin * cosh, cos * sinh);
            var eta = Number(Admittance(layer.Index));
            (b, c) = (Cut(cosine * b - i * sine / eta * c, w), Cut(cosine * c - i * eta * sine * b, w));
        }

        var eta0 = Number(Admittance(Ambient));
        var substrate = Number(Admittance(Substrate));
        var denominator = (eta0 * b + c).NormSquared;
        if (denominator.IsZero)
        {
            throw new InvalidOperationException("Division by zero in the stack.");
        }

        return ((eta0 * b - c).NormSquared / denominator, 4 * eta0.Re * substrate.Re / denominator);
    }
}
