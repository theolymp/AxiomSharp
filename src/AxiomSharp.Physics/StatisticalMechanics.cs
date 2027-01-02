using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Physics;

/// <summary>A level of an ensemble: its energy and the number of states with that energy.</summary>
public readonly record struct EnsembleLevel(Si<Energy> Energy, int Degeneracy = 1)
{
    /// <summary>A non-degenerate level.</summary>
    public static implicit operator EnsembleLevel(Si<Energy> energy) => new(energy);

    /// <summary>A level with its degeneracy.</summary>
    public static implicit operator EnsembleLevel((Si<Energy> Energy, int Degeneracy) level) => new(level.Energy, level.Degeneracy);
}

/// <summary>The thermodynamic values of an ensemble at one temperature, per system.</summary>
public sealed record ThermalState(
    SiResult<Temperature> Temperature, Expression PartitionFunction, SiResult<Energy> MeanEnergy,
    SiResult<HeatCapacity> HeatCapacity, SiResult<HeatCapacity> Entropy);

/// <summary>
/// The canonical ensemble of a system with finitely many levels $E_i$ with degeneracies $g_i$:
/// $Z = \sum g_i e^{-\beta E_i}$ with $\beta = 1/(kT)$.
/// </summary>
public sealed class ThermalEnsemble
{
    private ThermalEnsemble(ImmutableArray<(Expression Energy, int Degeneracy)> levels) => Levels = levels;

    /// <summary>The levels: energy in joules and degeneracy.</summary>
    public ImmutableArray<(Expression Energy, int Degeneracy)> Levels { get; }

    /// <summary>The ensemble of the levels.</summary>
    /// <exception cref="ArgumentException">No level, or a level without energy or with a degeneracy below 1.</exception>
    public static ThermalEnsemble Of(params ReadOnlySpan<EnsembleLevel> levels)
    {
        if (levels.IsEmpty)
        {
            throw new ArgumentException("An ensemble needs at least one level.", nameof(levels));
        }

        var list = ImmutableArray.CreateBuilder<(Expression, int)>(levels.Length);
        foreach (var level in levels)
        {
            if (level.Degeneracy < 1 || level.Energy.ValueOrNull is not { } energy)
            {
                throw new ArgumentException($"Every level needs an energy and a degeneracy of at least 1, not {level.Degeneracy}.", nameof(levels));
            }

            list.Add((energy.Simplify(), level.Degeneracy));
        }

        return new(list.MoveToImmutable());
    }

    private static Expression C(Rational value) => Expression.Constant(value);

    // sum of g E^k e^(-beta E)
    private Expression Moment(Expression beta, int k)
    {
        Expression sum = C(0);
        foreach (var (energy, g) in Levels)
        {
            var term = C(g) * Expression.Exp(-(beta * energy));
            for (var i = 0; i < k; i++)
            {
                term *= energy;
            }

            sum += term;
        }

        return sum.Simplify();
    }

    /// <summary>$Z(\beta)$; <paramref name="beta"/> in 1/J, a letter is allowed.</summary>
    public Expression PartitionFunction(Expression beta)
    {
        ArgumentNullException.ThrowIfNull(beta);
        return Moment(beta, 0);
    }

    /// <summary>$U(\beta) = -\partial\ln Z/\partial\beta = \sum g E e^{-\beta E} / Z$.</summary>
    public SiResult<Energy> MeanEnergy(Expression beta)
    {
        ArgumentNullException.ThrowIfNull(beta);
        return new((Moment(beta, 1) / Moment(beta, 0)).Simplify());
    }

    /// <summary>
    /// The values at a temperature: $C = k\beta^2(\langle E^2\rangle - \langle E\rangle^2)$ and $S = k(\ln Z + \beta U)$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A numeric temperature is not positive.</exception>
    public ThermalState At(Si<Temperature> temperature)
    {
        var t = temperature.Value.Simplify();
        Thermo.RequirePositive(t, nameof(temperature), "temperature");
        var k = C(PhysicalConstants.Boltzmann);
        var beta = (C(1) / (k * t)).Simplify();
        var z = Moment(beta, 0);
        var u = (Moment(beta, 1) / z).Simplify();
        var variance = (Moment(beta, 2) / z) - (u * u);
        return new(new(t), z, new(u), new((k * beta * beta * variance).Simplify()),
            new((k * (Expression.Log(z) + (beta * u))).Simplify()));
    }

    /// <summary>
    /// $Z$ as a polynomial in the Boltzmann factor $x = e^{-\beta q}$, when every energy is a non-negative whole multiple of
    /// <paramref name="quantum"/> $q$ (at most 10000).
    /// </summary>
    /// <exception cref="ArgumentException">Some energy is no such multiple.</exception>
    public Polynomial<Rational> PartitionPolynomial(Si<Energy> quantum)
    {
        var q = quantum.Value.Simplify();
        var terms = new Dictionary<int, long>();
        foreach (var (energy, g) in Levels)
        {
            if ((energy / q).Simplify() is not ConstantExpression { IsApproximate: false } ratio || !ratio.Value.Denominator.IsOne
                || ratio.Value.IsNegative || ratio.Value > 10_000)
            {
                throw new ArgumentException($"The energy {energy} is not 0..10000 times the quantum {q}.", nameof(quantum));
            }

            var power = (int)ratio.Value.Numerator;
            terms[power] = terms.GetValueOrDefault(power) + g;
        }

        var coefficients = new Rational[terms.Keys.Max() + 1];
        foreach (var (power, count) in terms)
        {
            coefficients[power] = count;
        }

        return Polynomial.Of(coefficients);
    }
}

internal static class Thermo
{
    // letters pass, numbers must be positive
    public static void RequirePositive(Expression value, string parameter, string what)
    {
        if (value.IsConstant && !(value.Evaluate(30) > Rational.Zero))
        {
            throw new ArgumentOutOfRangeException(parameter, $"The {what} must be positive, not {value}.");
        }
    }
}

/// <summary>The statistics of the particles that fill a state.</summary>
public enum ParticleStatistics
{
    /// <summary>Distinguishable particles, classical limit.</summary>
    Boltzmann = 1,

    /// <summary>Integer spin: any number per state.</summary>
    Bose,

    /// <summary>Half-integer spin: at most one per state.</summary>
    Fermi,
}

/// <summary>Ideal Bose and Fermi gases in a box in three dimensions, in the limit of many particles. The particle mass is given by the caller.</summary>
public static class QuantumGas
{
    private static Expression C(Rational value) => Expression.Constant(value);

    /// <summary>
    /// The mean number of particles in a state of energy $E$: $1/(e^{x} - 1)$ (Bose), $1/(e^{x} + 1)$ (Fermi) or $e^{-x}$
    /// with $x = (E - \mu)/(kT)$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The temperature is not positive, or a boson state does not lie above $\mu$.</exception>
    public static Expression Occupation(ParticleStatistics statistics, Si<Energy> energy, Si<Energy> chemicalPotential, Si<Temperature> temperature)
    {
        if (!Enum.IsDefined(statistics))
        {
            throw new ArgumentOutOfRangeException(nameof(statistics), $"No statistics was given ({statistics}).");
        }

        var t = temperature.Value.Simplify();
        Thermo.RequirePositive(t, nameof(temperature), "temperature");
        var difference = (energy.Value - chemicalPotential.Value).Simplify();
        if (statistics == ParticleStatistics.Bose)
        {
            Thermo.RequirePositive(difference, nameof(energy), "energy above the chemical potential of bosons");
        }

        var x = (difference / (C(PhysicalConstants.Boltzmann) * t)).Simplify();
        return statistics == ParticleStatistics.Boltzmann
            ? Expression.Exp(-x).Simplify()
            : (C(1) / (Expression.Exp(x) + C(statistics == ParticleStatistics.Bose ? -1 : 1))).Simplify();
    }

    private static (Expression Mass, Expression Density) Check(Si<Mass> mass, Si<NumberDensity> density, int degeneracy)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(degeneracy, 1);
        var (m, n) = (mass.Value.Simplify(), density.Value.Simplify());
        Thermo.RequirePositive(m, nameof(mass), "mass");
        Thermo.RequirePositive(n, nameof(density), "number density");
        return (m, n);
    }

    /// <summary>
    /// The temperature below which an ideal Bose gas condenses:
    /// $T_c = \frac{h^2}{2\pi m k}\left(\frac{n}{g\,\zeta(3/2)}\right)^{2/3}$.
    /// </summary>
    public static SiResult<Temperature> CondensationTemperature(Si<Mass> mass, Si<NumberDensity> density, int degeneracy = 1)
    {
        var (m, n) = Check(mass, density, degeneracy);
        var ratio = n / (C(degeneracy) * Fn.Zeta(C(new(3, 2))));
        var h = PhysicalConstants.Planck;
        return new((C(h * h / (2 * PhysicalConstants.Boltzmann)) / (Expression.Pi * m) * Expression.Pow(ratio, C(new(2, 3)))).Simplify());
    }

    /// <summary>The fraction of the bosons in the ground state, $1 - (T/T_c)^{3/2}$ below $T_c$ and 0 above.</summary>
    public static Expression CondensedFraction(Si<Temperature> temperature, Si<Temperature> critical)
    {
        var (t, tc) = (temperature.Value.Simplify(), critical.Value.Simplify());
        Thermo.RequirePositive(tc, nameof(critical), "critical temperature");
        var ratio = (t / tc).Simplify();
        if (!ratio.IsConstant)
        {
            throw new ArgumentException($"The ratio {ratio} of the temperatures must be a number: above T_c another formula holds.", nameof(temperature));
        }

        var value = ratio.Evaluate(50);
        if (value.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(temperature), $"The temperature {t} is negative.");
        }

        return value >= 1 ? C(0) : value.IsZero ? C(1) : (C(1) - Expression.Pow(ratio, C(new(3, 2)))).Simplify();
    }

    /// <summary>
    /// The Fermi energy of an ideal Fermi gas with $g$ spin states (2 for spin one half):
    /// $E_F = \frac{h^2}{8\pi^2 m}\left(\frac{6\pi^2 n}{g}\right)^{2/3}$.
    /// </summary>
    public static SiResult<Energy> FermiEnergy(Si<Mass> mass, Si<NumberDensity> density, int degeneracy = 2)
    {
        var (m, n) = Check(mass, density, degeneracy);
        var pi2 = Expression.Pi * Expression.Pi;
        var inner = C(new(6, degeneracy)) * pi2 * n;
        var h = PhysicalConstants.Planck;
        return new((C(h * h / 8) / (pi2 * m) * Expression.Pow(inner, C(new(2, 3)))).Simplify());
    }

    /// <summary>$T_F = E_F / k$.</summary>
    public static SiResult<Temperature> FermiTemperature(Si<Mass> mass, Si<NumberDensity> density, int degeneracy = 2) =>
        new((FermiEnergy(mass, density, degeneracy).Value / C(PhysicalConstants.Boltzmann)).Simplify());
}
