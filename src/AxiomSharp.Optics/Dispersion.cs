namespace AxiomSharp.Optics;

/// <summary>
/// A refractive index as a function of the vacuum wavelength with coefficients given by the caller, in the unit the
/// coefficients belong to. No material data are built in.
/// </summary>
public sealed record Dispersion
{
    private readonly ImmutableArray<Expression> _cauchy;
    private readonly ImmutableArray<(Expression B, Expression C)> _terms;

    private Dispersion(ImmutableArray<Expression> cauchy, ImmutableArray<(Expression, Expression)> terms) =>
        (_cauchy, _terms) = (cauchy, terms);

    /// <summary>Cauchy: $n = A + B/\lambda^2 + C/\lambda^4 + \dots$</summary>
    public static Dispersion Cauchy(params Expression[] coefficients)
    {
        ArgumentNullException.ThrowIfNull(coefficients);
        return coefficients.Length == 0 || coefficients.Any(c => c is null)
            ? throw new ArgumentException("At least one coefficient is needed.", nameof(coefficients))
            : new([.. coefficients], []);
    }

    /// <summary>Sellmeier: $n^2 = 1 + \sum_i B_i\lambda^2/(\lambda^2 - C_i)$, $C_i$ the squared resonance wavelength.</summary>
    public static Dispersion Sellmeier(params (Expression B, Expression C)[] terms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        return terms.Length == 0 || terms.Any(t => t.B is null || t.C is null)
            ? throw new ArgumentException("At least one term is needed.", nameof(terms))
            : new([], [.. terms]);
    }

    /// <summary>The index at a wavelength.</summary>
    /// <exception cref="InvalidOperationException">A resonance, or $n^2 \le 0$ (no propagating wave).</exception>
    public Expression Index(Expression wavelength)
    {
        OpticsMath.Positive(wavelength, nameof(wavelength));
        var square = OpticsMath.Square(wavelength);
        if (!_cauchy.IsEmpty)
        {
            Expression sum = _cauchy[0];
            Expression power = 1;
            foreach (var c in _cauchy.Skip(1))
            {
                power *= square;
                sum += c / power;
            }

            var index = sum.Tidy();
            return OpticsMath.Sign(index) is 0 or -1
                ? throw new InvalidOperationException("The formula gives no positive index at this wavelength.")
                : index;
        }

        Expression n2 = 1;
        foreach (var (b, c) in _terms)
        {
            var denominator = (square - c).Tidy();
            if (OpticsMath.IsZero(denominator))
            {
                throw new InvalidOperationException("The wavelength is at a resonance of the Sellmeier formula.");
            }

            n2 += b * square / denominator;
        }

        n2 = n2.Tidy();
        return OpticsMath.Sign(n2) is 0 or -1
            ? throw new InvalidOperationException("n^2 is not positive at this wavelength: no wave propagates.")
            : Expression.Sqrt(n2).Tidy();
    }

    /// <summary>
    /// The index at a wavelength with a unit (a plain number means metres), for coefficients that belong to <paramref name="unit"/>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="unit"/> is not a length.</exception>
    public Expression Index(Si<LengthKind> wavelength, PhysicalUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        var metres = OpticsMath.Given(wavelength, nameof(wavelength));
        return unit.Dimensions == Dimensions.LengthDimension && unit.PiPower == 0
            ? Index((metres / Expression.Constant(unit.Factor)).Tidy())
            : throw new ArgumentException($"{unit.Symbol} is not a unit of length.", nameof(unit));
    }

    /// <summary>The Abbe number $V = (n_d - 1)/(n_F - n_C)$ for three wavelengths chosen by the caller (middle, short, long).</summary>
    public Expression AbbeNumber(Expression middle, Expression shortWavelength, Expression longWavelength) =>
        Abbe(Index(middle), Index(shortWavelength), Index(longWavelength));

    /// <summary>$V = (n_d - 1)/(n_F - n_C)$.</summary>
    /// <exception cref="InvalidOperationException">$n_F = n_C$: no dispersion.</exception>
    public static Expression Abbe(Expression nd, Expression nF, Expression nC)
    {
        ArgumentNullException.ThrowIfNull(nd);
        ArgumentNullException.ThrowIfNull(nF);
        ArgumentNullException.ThrowIfNull(nC);
        var difference = (nF - nC).Tidy();
        return OpticsMath.IsZero(difference)
            ? throw new InvalidOperationException("nF = nC: the material has no dispersion between these wavelengths.")
            : ((nd - 1) / difference).Tidy();
    }
}
