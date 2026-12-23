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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SymmetricBandDesignIsTheLowPassUnderZSquared(bool stop)
    {
        // Edges mirrored about 0.25 give Omega1 * Omega2 = 1. The band-stop then is the low-pass with z -> z^2 (frequency 2f, edges
        // 2 fp and 2 fs); the band-pass is the low-pass with z -> -z^2 (frequency |2f - 0.5|, edges 0.5 - 2 fp and 0.5 - 2 fs).
        double fp = stop ? 0.10 : 0.15, fs = stop ? 0.13 : 0.12;
        var band = stop
            ? EllipticFilter.BandStopAt(0.5, 40, fp, 0.5 - fp, fs, 0.5 - fs)
            : EllipticFilter.BandPassAt(0.5, 40, fp, 0.5 - fp, fs, 0.5 - fs);
        double lpPass = stop ? 2 * fp : 0.5 - 2 * fp, lpStop = stop ? 2 * fs : 0.5 - 2 * fs;
        var low = EllipticFilter.LowPassAt(0.5, 40, lpPass, lpStop);
        Assert.True(band.IsStable);
        Assert.Equal(2 * low.Denominator.Degree, band.Denominator.Degree);
        for (int i = 0; i <= 100; i++)
        {
            double f = 0.5 * i / 100;
            double g = stop ? Math.Min(2 * f, 1 - 2 * f) : Math.Abs(2 * f - 0.5);
            Assert.Equal(Mag(low, g), Mag(band, f), 7);
        }
    }

    [Theory]
    [InlineData(false, 0.10, 0.20, 0.07, 0.26)]
    [InlineData(false, 0.20, 0.30, 0.18, 0.31)]
    [InlineData(true, 0.08, 0.30, 0.12, 0.20)]
    [InlineData(true, 0.15, 0.25, 0.17, 0.22)]
    public void AsymmetricBandDesignMeetsTheSpecification(bool stop, double fp1, double fp2, double fs1, double fs2)
    {
        var f = stop ? EllipticFilter.BandStopAt(0.5, 40, fp1, fp2, fs1, fs2) : EllipticFilter.BandPassAt(0.5, 40, fp1, fp2, fs1, fs2);
        int n = stop ? EllipticFilter.BandStopOrder(0.5, 40, fp1, fp2, fs1, fs2) : EllipticFilter.BandPassOrder(0.5, 40, fp1, fp2, fs1, fs2);
        double level = Math.Pow(10, -0.5 / 20);
        Assert.True(f.IsStable);
        Assert.Equal(2 * n, f.Denominator.Degree);
        Assert.Equal(level, Mag(f, fp1), 7);
        Assert.Equal(level, Mag(f, fp2), 7);
        for (int i = 0; i <= 1000; i++)
        {
            double x = 0.5 * i / 1000, m = Mag(f, x);
            Assert.True(m <= 1 + 1e-7);
            if (stop ? x <= fp1 || x >= fp2 : x >= fp1 && x <= fp2)
            {
                Assert.True(m >= level - 1e-7, $"passband {m} at {x}");
            }

            if (stop ? x >= fs1 && x <= fs2 : x <= fs1 || x >= fs2)
            {
                Assert.True(m <= 0.01 + 1e-7, $"stopband {m} at {x}");
            }
        }
    }

    [Fact]
    public void BandEdgesMustBeOrdered()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.BandPassAt(0.5, 40, 0.1, 0.2, 0.12, 0.3));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.BandStopAt(0.5, 40, 0.1, 0.2, 0.05, 0.15));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.BandPassOrder(0.5, 40, 0.2, 0.1, 0.05, 0.3));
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
