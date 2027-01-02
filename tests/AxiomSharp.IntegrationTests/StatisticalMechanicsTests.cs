using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;

namespace AxiomSharp.IntegrationTests;

public class StatisticalMechanicsTests
{
    private const double K = 1.380649e-23, H = 6.62607015e-34;

    private static double Number(Expression e) => e.Evaluate(60).ToDouble();

    // every state of the lattice, one by one
    private static Dictionary<(int, int), BigInteger> Enumerate(int rows, int columns, bool periodic)
    {
        var result = new Dictionary<(int, int), BigInteger>();
        for (var state = 0L; state < 1L << (rows * columns); state++)
        {
            int Spin(int r, int c) => ((state >> ((r * columns) + c)) & 1) == 1 ? 1 : -1;
            int bonds = 0, magnetisation = 0;
            for (var r = 0; r < rows; r++)
            {
                for (var c = 0; c < columns; c++)
                {
                    magnetisation += Spin(r, c);
                    if (c + 1 < columns || (periodic && columns > 1))
                    {
                        bonds += Spin(r, c) * Spin(r, (c + 1) % columns);
                    }

                    if (r + 1 < rows || (periodic && rows > 1))
                    {
                        bonds += Spin(r, c) * Spin((r + 1) % rows, c);
                    }
                }
            }

            result[(bonds, magnetisation)] = result.GetValueOrDefault((bonds, magnetisation)) + 1;
        }

        return result;
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(1, 8, false)]
    [InlineData(1, 7, true)]
    [InlineData(9, 1, true)]
    [InlineData(3, 3, false)]
    [InlineData(2, 5, false)]
    [InlineData(5, 3, false)]
    [InlineData(3, 3, true)]
    [InlineData(3, 5, true)]
    [InlineData(4, 4, true)]
    public void CountingAgreesWithEnumeration(int rows, int columns, bool periodic)
    {
        var lattice = IsingLattice.Rectangle(rows, columns, periodic ? LatticeBoundary.Periodic : LatticeBoundary.Open);
        var expected = Enumerate(rows, columns, periodic);
        var counted = lattice.States.ToDictionary(c => (c.BondSum, c.Magnetisation), c => c.States);

        Assert.Equal(expected.OrderBy(p => p.Key), counted.OrderBy(p => p.Key));
    }

    [Fact]
    public void AllStatesAreCounted() =>
        Assert.Equal(BigInteger.One << 64, IsingLattice.Rectangle(8, 8).States.Aggregate(BigInteger.Zero, (s, c) => s + c.States));

    // Z = l+^N + l-^N with l+- = e^{K} cosh b +- sqrt(e^{2K} sinh^2 b + e^{-2K})
    [Fact]
    public void RingAgainstTheTransferMatrix()
    {
        var z = Number(IsingLattice.Chain(10, LatticeBoundary.Periodic).PartitionFunction(1, new Rational(1, 2), new Rational(1, 5)));
        var root = Math.Sqrt((Math.Exp(1) * Math.Pow(Math.Sinh(0.2), 2)) + Math.Exp(-1));
        var middle = Math.Exp(0.5) * Math.Cosh(0.2);

        Assert.Equal(1, z / (Math.Pow(middle + root, 10) + Math.Pow(middle - root, 10)), 1e-12);
    }

    // open chain without field: Z = 2 (2 cosh K)^{N-1}, <H> = -J (N-1) tanh K
    [Fact]
    public void OpenChain()
    {
        var chain = IsingLattice.Chain(12);

        Assert.Equal(1, Number(chain.PartitionFunction(1, 1)) / (2 * Math.Pow(2 * Math.Cosh(1), 11)), 1e-12);
        Assert.Equal(-11 * Math.Tanh(1), Number(chain.MeanEnergy(1, 1).Value), 1e-10);
        Assert.Equal(0, Number(chain.Magnetisation(1, 1)), 1e-12);
    }

    // J = k T / 5 (weak coupling): the averages of the run lie within five errors of the exact values
    [Fact]
    public void MonteCarloAgreesWithCounting()
    {
        var lattice = IsingLattice.Rectangle(4, 4, LatticeBoundary.Periodic);
        var coupling = Expression.Constant(new Rational(1_380_649, BigInteger.Pow(10, 29)) * 60);
        var beta = Expression.Constant(new Rational(BigInteger.Pow(10, 29), 1_380_649) / 300);
        var run = lattice.Sample(coupling, 300, sweeps: 20_000, seed: 7);
        var again = lattice.Sample(coupling, 300, sweeps: 20_000, seed: 7);
        var exact = Number(lattice.MeanEnergy(beta, coupling).Value) / 16;

        Assert.Equal(run.EnergyPerSpin, again.EnergyPerSpin);
        Assert.Equal(exact, Number(run.EnergyPerSpin.Value), 5 * Number(run.EnergyError.Value));
        var absolute = lattice.States.Aggregate(0.0, (s, c) => s + ((double)c.States * Math.Exp(0.2 * c.BondSum) * Math.Abs(c.Magnetisation) / 16))
            / Number(lattice.PartitionFunction(beta, coupling));
        Assert.Equal(absolute, run.MeanAbsoluteMagnetisation.ToDouble(), 5 * run.MagnetisationError.ToDouble());
    }

    [Fact]
    public void LatticeLimits()
    {
        Assert.Throws<ArgumentException>(() => IsingLattice.Rectangle(2, 5, LatticeBoundary.Periodic));
        Assert.Throws<ArgumentOutOfRangeException>(() => IsingLattice.Chain(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => IsingLattice.Chain(3, default));
        Assert.Throws<InvalidOperationException>(() => IsingLattice.Rectangle(9, 9).States);
        Assert.Throws<InvalidOperationException>(() => IsingLattice.Rectangle(7, 7, LatticeBoundary.Periodic).States);
        Assert.Throws<ArgumentOutOfRangeException>(() => IsingLattice.Chain(5).Sample(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => IsingLattice.Chain(5).Sample(1, 300, sweeps: 3));
    }

    // two levels 0 and E: U = E / (e^{bE} + 1), C = k (bE)^2 e^{bE} / (1 + e^{bE})^2
    [Fact]
    public void TwoLevelSystem()
    {
        var energy = new Rational(1, BigInteger.Pow(10, 21));
        var ensemble = ThermalEnsemble.Of((Expression.Constant(0), 1), (Expression.Constant(energy), 1));
        var state = ensemble.At(100);
        var x = 1e-21 / (K * 100);

        Assert.Equal(1e-21 / (Math.Exp(x) + 1), Number(state.MeanEnergy.Value), 1e-33);
        Assert.Equal(K * x * x * Math.Exp(x) / Math.Pow(1 + Math.Exp(x), 2), Number(state.HeatCapacity.Value), 1e-33);
        // at high temperature both levels are equally likely
        Assert.Equal(K * Math.Log(2), Number(ensemble.At(1_000_000_000).Entropy.Value), 1e-30);
    }

    [Fact]
    public void PartitionPolynomialInTheBoltzmannFactor()
    {
        var ensemble = ThermalEnsemble.Of((Expression.Constant(0), 1), (Expression.Constant(2), 3), (Expression.Constant(6), 5));

        Assert.Equal(new Rational[] { 1, 3, 0, 5 }, ensemble.PartitionPolynomial(2).Coefficients);
        Assert.Throws<ArgumentException>(() => ensemble.PartitionPolynomial(4));
        Assert.Throws<ArgumentException>(() => ThermalEnsemble.Of());
        Assert.Throws<ArgumentException>(() => ThermalEnsemble.Of((Expression.Constant(1), 0)));
        Assert.Throws<ArgumentException>(() => ThermalEnsemble.Of(default(EnsembleLevel)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ensemble.At(-1));
    }

    [Fact]
    public void IdealGases()
    {
        var mass = new Rational(1443, BigInteger.Pow(10, 28));
        var density = new Rational(25) * BigInteger.Pow(10, 17);
        const double Zeta = 2.6123753486854883;
        var critical = H * H / (2 * Math.PI * 1.443e-25 * K) * Math.Pow(2.5e18 / Zeta, 2.0 / 3);

        Assert.Equal(critical, Number(QuantumGas.CondensationTemperature(mass, density).Value), critical * 1e-10);
        Assert.Equal(new Rational(7, 8), QuantumGas.CondensedFraction(1, 4).Evaluate(30));
        Assert.Equal(Rational.Zero, QuantumGas.CondensedFraction(5, 4).Evaluate(30));
        var electron = new Rational(91_093_837, BigInteger.Pow(10, 38));
        var fermi = H * H / (8 * Math.PI * Math.PI * 9.1093837e-31) * Math.Pow(3 * Math.PI * Math.PI * 8.5e28, 2.0 / 3);
        var copper = new Rational(85) * BigInteger.Pow(10, 27);
        Assert.Equal(fermi, Number(QuantumGas.FermiEnergy(electron, copper).Value), fermi * 1e-10);
        Assert.Equal(fermi / K, Number(QuantumGas.FermiTemperature(electron, copper).Value), fermi / K * 1e-10);
    }

    [Fact]
    public void Occupations()
    {
        Expression At(ParticleStatistics statistics, Rational energy) => QuantumGas.Occupation(statistics, energy, 0, 1);
        var e = new Rational(1_380_649, BigInteger.Pow(10, 29));

        Assert.Equal(0.5, Number(At(ParticleStatistics.Fermi, 0)), 1e-15);
        Assert.Equal(1 / (Math.E - 1), Number(At(ParticleStatistics.Bose, e)), 1e-14);
        Assert.Equal(Math.Exp(-1), Number(At(ParticleStatistics.Boltzmann, e)), 1e-14);
        Assert.Throws<ArgumentOutOfRangeException>(() => At(ParticleStatistics.Bose, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => At(default, 1));
    }
}
