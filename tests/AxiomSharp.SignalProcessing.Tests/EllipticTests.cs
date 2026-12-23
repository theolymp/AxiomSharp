namespace AxiomSharp.SignalProcessing.Tests;

public class EllipticTests
{
    private static double Mag(DigitalFilter f, double cyclesPerSample) => f.ResponseAt(2 * Math.PI * cyclesPerSample).Magnitude;

    private static readonly (double Rp, double As, double Fp, double Fs)[] Specs =
    {
        (0.5, 40, 0.10, 0.15),
        (1.0, 60, 0.20, 0.25),
        (0.1, 30, 0.08, 0.12),
        (0.2, 50, 0.15, 0.22),
        (0.5, 45, 0.05, 0.09),
    };

    [Theory]
    [MemberData(nameof(SpecIndices))]
    public void LowPassIsEquirippleInPassbandAndStopband(int index)
    {
        var (rp, asDb, fp, fs) = Specs[index];
        var f = EllipticFilter.LowPassAt(rp, asDb, fp, fs);
        double level = Math.Pow(10, -rp / 20), stop = Math.Pow(10, -asDb / 20);
        int n = EllipticFilter.Order(rp, asDb, fp, fs);
        Assert.True(f.IsStable);
        // passband: between the ripple level and the peak, the ripple level reached at the edge and the peak 1 (odd) or at DC (even)
        var pass = Enumerable.Range(0, 401).Select(i => Mag(f, fp * i / 400.0)).ToArray();
        Assert.True(pass.Min() >= level - 1e-9);
        Assert.True(pass.Max() <= 1 + 1e-9);
        Assert.Equal(level, Mag(f, fp), 8);
        Assert.Equal(level, pass.Min(), 2);
        Assert.Equal(n % 2 == 1 ? 1.0 : level, Mag(f, 0), 9);
        // stopband: at or beyond the requested edge the attenuation holds
        double maxStop = Enumerable.Range(0, 400).Max(i => Mag(f, fs + (0.5 - fs) * i / 399.0));
        Assert.True(maxStop <= stop + 1e-9, $"stopband max {maxStop} above {stop}");
    }

    public static IEnumerable<object[]> SpecIndices() => Enumerable.Range(0, Specs.Length).Select(i => new object[] { i });

    [Fact]
    public void HighPassMirrorsTheLowPass()
    {
        var (rp, asDb, fp, fs) = (0.5, 40.0, 0.15, 0.10);
        var f = EllipticFilter.HighPassAt(rp, asDb, fp, fs);
        double level = Math.Pow(10, -rp / 20), stop = Math.Pow(10, -asDb / 20);
        Assert.True(f.IsStable);
        Assert.Equal(level, Mag(f, fp), 8);
        var pass = Enumerable.Range(0, 401).Select(i => Mag(f, fp + (0.5 - fp) * i / 400.0)).ToArray();
        Assert.True(pass.Min() >= level - 1e-9 && pass.Max() <= 1 + 1e-9);
        double maxStop = Enumerable.Range(0, 400).Max(i => Mag(f, fs * i / 399.0));
        Assert.True(maxStop <= stop + 1e-9, $"stopband max {maxStop} above {stop}");
    }

    [Fact]
    public void SharperTransitionNeedsHigherOrder()
    {
        int wide = EllipticFilter.Order(0.5, 40, 0.10, 0.20);
        int narrow = EllipticFilter.Order(0.5, 40, 0.10, 0.12);
        Assert.True(narrow > wide);
        Assert.True(EllipticFilter.Order(0.5, 40, 0.10, 0.12) <= EllipticFilter.MaxOrder);
    }

    [Fact]
    public void EdgeOrderAndRangeChecksThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassAt(0.5, 40, 0.2, 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.HighPassAt(0.5, 40, 0.1, 0.2));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassAt(0, 40, 0.1, 0.2));
    }
}
