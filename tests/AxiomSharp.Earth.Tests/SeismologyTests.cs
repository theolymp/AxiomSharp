namespace AxiomSharp.Earth.Tests;

public class SeismologyTests
{
    private static double D(Expression e) => e.Evaluate(40).ToDouble();

    private static readonly SeismicLayer Top = SeismicLayer.Of(2.Kilometers(), 3000, 1700);
    private static readonly SeismicLayer Middle = SeismicLayer.Of(5.Kilometers(), 4500, 2600);
    private static readonly SeismicLayer Bottom = SeismicLayer.HalfSpace(7000, 4000);

    private static double Ternary(Func<double, double> f, double high)
    {
        double low = 0;
        for (int i = 0; i < 200; i++)
        {
            var (a, b) = (low + (high - low) / 3, high - (high - low) / 3);
            (low, high) = f(a) < f(b) ? (low, b) : (a, high);
        }

        return (low + high) / 2;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3000)]
    [InlineData(20000)]
    [InlineData(100000)]
    public void ReflectionThroughTwoLayersIsTheShortestPath(int x)
    {
        var earth = LayeredEarth.Of(Top, Middle, Bottom);
        var arrival = earth.Reflected(x, Bottom);

        // Fermat: the horizontal way d in the top layer is free, the rest x/2 - d goes through the middle one
        double Time(double d) => 2 * (Math.Sqrt(2000.0 * 2000 + d * d) / 3000 + Math.Sqrt(5000.0 * 5000 + (x / 2.0 - d) * (x / 2.0 - d)) / 4500);
        var best = Time(Ternary(Time, x / 2.0));

        Assert.False(arrival.IsExact);
        Assert.Equal(best, D(arrival.Time!.Value), 1e-9);
    }

    [Theory]
    [InlineData(20000)]
    [InlineData(60000)]
    public void HeadWaveIsTheShortestPathAlongTheInterface(int x)
    {
        var earth = LayeredEarth.Of(Top, Middle, Bottom);
        var head = earth.HeadWave(x, Bottom);

        // the legs down and up are the same in each layer; the terms separate
        double Leg(double h, double v)
        {
            double Cost(double d) => Math.Sqrt(h * h + d * d) / v - d / 7000;
            return 2 * Cost(Ternary(Cost, x / 2.0));
        }

        Assert.Equal(x / 7000.0 + Leg(2000, 3000) + Leg(5000, 4500), D(head.Time!.Value), 1e-9);
        Assert.Equal(1.0 / 7000, D(head.RayParameter!), 1e-15);
    }

    [Fact]
    public void OneLayerHasTheClosedForms()
    {
        var earth = LayeredEarth.Of(SeismicLayer.Of(30.Kilometers(), 3000, 1800), SeismicLayer.HalfSpace(5000, 2900));

        // cos of the critical angle is 4/5: t = x/5000 + 2*30000*(4/5)/3000 = x/5000 + 16
        var head = earth.HeadWave(100.Kilometers());
        Assert.Equal(new Rational(36), head.Time!.Value.Evaluate(40));

        // 2 h sqrt((v2+v1)/(v2-v1)) = 120000
        var crossover = earth.CrossoverDistance();
        Assert.Equal(new Rational(120_000), crossover.Distance!.Value.Evaluate(40));
        Assert.Equal(D(earth.Direct(120_000).Time!.Value), D(earth.HeadWave(120_000).Time!.Value), 1e-12);
        Assert.Equal(SeismicPath.Direct, earth.FirstArrival(100_000).Path);
        Assert.Equal(SeismicPath.Head, earth.FirstArrival(130_000).Path);

        // reflection at offset 80 km: sqrt(80^2 + 60^2) = 100 km
        Assert.Equal(new Rational(100, 3), earth.Reflected(80_000).Time!.Value.Evaluate(40), new Tolerance());
        Assert.Equal(ArrivalStatus.BeforeCriticalDistance, earth.HeadWave(44_000).Status);
        Assert.Equal(ArrivalStatus.Arrives, earth.HeadWave(45_000).Status);
    }

    private sealed class Tolerance : IEqualityComparer<Rational>
    {
        public bool Equals(Rational x, Rational y) => Rational.Abs(x - y) < new Rational(1, 1_000_000_000_000);

        public int GetHashCode(Rational obj) => 0;
    }

    [Fact]
    public void MissingHeadWaveAndLiquidAreAnswers()
    {
        var slow = SeismicLayer.HalfSpace(2000, 1000);
        var water = SeismicLayer.Of(100, 1500, 0);
        var earth = LayeredEarth.Of(Top, slow);
        var sea = LayeredEarth.Of(water, Bottom);

        Assert.Equal(ArrivalStatus.NoCriticalRefraction, earth.HeadWave(1000).Status);
        Assert.Null(earth.HeadWave(1000).Time);
        Assert.Equal(ArrivalStatus.NoCriticalRefraction, earth.CrossoverDistance().Status);
        Assert.Equal(ArrivalStatus.NotCarried, sea.Direct(1000, SeismicWave.S).Status);
        Assert.Equal(ArrivalStatus.NotCarried, sea.HeadWave(1000, wave: SeismicWave.S).Status);
        Assert.Throws<ArgumentException>(() => LayeredEarth.Of(Bottom));
        Assert.Throws<ArgumentException>(() => LayeredEarth.Of(Bottom, Top));
        Assert.Throws<ArgumentException>(() => LayeredEarth.Of(Top, Top, Bottom));
        Assert.Throws<ArgumentException>(() => earth.HeadWave(1000, Bottom));
        Assert.Throws<ArgumentException>(() => SeismicLayer.HalfSpace(1000, 1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => earth.Direct(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => earth.Direct(1, default));
    }

    [Fact]
    public void LettersKeepTheHeadWaveExactWithConditions()
    {
        var h = Var.New();
        var earth = LayeredEarth.Of(SeismicLayer.Of(h, 3000, 1800), SeismicLayer.HalfSpace(5000, 2900));
        var head = earth.HeadWave(100_000);

        Assert.Equal(36, head.Time!.Value.Evaluate(("h", 30_000)).ToDouble(), 1e-12);
        Assert.Single(head.Conditions);
        Assert.Throws<NotSupportedException>(() => earth.FirstArrival(100_000));
    }

    [Fact]
    public void TwoLayersFromExactPicks()
    {
        var earth = LayeredEarth.Of(SeismicLayer.Of(30.Kilometers(), 3000, 1800), SeismicLayer.HalfSpace(5000, 2900));
        SeismicPick Direct(int x) => SeismicPick.Direct(x, earth.Direct(x).Time!.Value);
        SeismicPick Head(int x) => SeismicPick.Head(x, earth.HeadWave(x).Time!.Value);

        var fit = TwoLayerFit.Of(Direct(9000), Direct(30_000), Head(150_000), Head(200_000), Head(260_000));

        Assert.Equal(TwoLayerStatus.Exact, fit.Status);
        Assert.Equal(new Rational(30_000), fit.Thickness!.Value.Evaluate(40), new Tolerance());
        Assert.Equal(new Rational(3000), fit.UpperSpeed!.Value.Evaluate());
        Assert.Equal(new Rational(5000), fit.LowerSpeed!.Value.Evaluate());
    }

    [Fact]
    public void TwoLayersFromNoisyPicks()
    {
        var fit = TwoLayerFit.Of(SeismicPick.Direct(3000, 1), SeismicPick.Direct(6000, 2.1m), SeismicPick.Head(100_000, 36.1m),
            SeismicPick.Head(150_000, 45.9m), SeismicPick.Head(200_000, 56));

        Assert.Equal(TwoLayerStatus.LeastSquares, fit.Status);

        // the residuals of each line are orthogonal to its regressors
        double[] r = [.. fit.Residuals.Select(e => D(e.Value))];
        Assert.Equal(0, 3000 * r[0] + 6000 * r[1], 1e-9);
        Assert.Equal(0, r[2] + r[3] + r[4], 1e-12);
        Assert.Equal(0, 100_000 * r[2] + 150_000 * r[3] + 200_000 * r[4], 1e-7);

        Assert.Equal(TwoLayerStatus.NotFasterBelow,
            TwoLayerFit.Of(SeismicPick.Direct(5000, 1), SeismicPick.Head(3000, 1), SeismicPick.Head(6000, 2)).Status);
        Assert.Equal(TwoLayerStatus.NoIntercept,
            TwoLayerFit.Of(SeismicPick.Direct(3000, 1), SeismicPick.Head(10_000, 2), SeismicPick.Head(20_000, 4)).Status);
        Assert.Throws<ArgumentException>(() => TwoLayerFit.Of(SeismicPick.Direct(1, 1), SeismicPick.Head(2, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SeismicPick.Direct(1, 0));
    }

    [Fact]
    public void DistanceFromTheDelay()
    {
        // 10 s * 6000 * 3500 / 2500 = 84 km
        Assert.Equal(new Rational(84_000), Epicentre.DistanceFromDelay(10.Seconds(), 6000, 3500).Value.Evaluate());
        Assert.Throws<ArgumentOutOfRangeException>(() => Epicentre.DistanceFromDelay(1, 3000, 3000));
    }

    private static SeismicStation At(int x, int y) => SeismicStation.At(x, y);

    private static (double X, double Y) Place(EpicentreSolution s) => (D(s.X.Value), D(s.Y.Value));

    [Fact]
    public void ConsistentDistancesGiveTheExactPlace()
    {
        // the quake at (3, 4): distances 5, 5 and sqrt(49 + 16) = sqrt 65 to (0,0), (6,0), (10,8) shifted
        var result = Epicentre.FromDistances((At(0, 0), 5), (At(6, 0), 5), (At(3, 10), 6));

        Assert.Equal(EpicentreStatus.Exact, result.Status);
        Assert.False(result.Collinear);
        Assert.Equal(new Rational(3), result.Solutions[0].X.Value.Evaluate());
        Assert.Equal(new Rational(4), result.Solutions[0].Y.Value.Evaluate());
    }

    [Fact]
    public void StationsOnALineGiveTwoMirroredPlaces()
    {
        var result = Epicentre.FromDistances((At(0, 0), 5), (At(6, 0), 5), (At(3, 0), 4));

        Assert.Equal(EpicentreStatus.Ambiguous, result.Status);
        Assert.True(result.Collinear);
        Assert.Equal([-4, 4], result.Solutions.Select(s => Math.Round(Place(s).Y)).Order());
        Assert.All(result.Solutions, s => Assert.Equal(3, Place(s).X, 1e-12));

        var onLine = Epicentre.FromDistances((At(0, 0), 2), (At(6, 0), 4));
        Assert.Equal(EpicentreStatus.Exact, onLine.Status);
        Assert.Equal(2, Place(onLine.Solutions[0]).X, 1e-12);
        Assert.Throws<ArgumentException>(() => Epicentre.FromDistances((At(0, 0), 1), (At(0, 0), 1)));
    }

    private static double Range((int X, int Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // moving the solution must not lower the sum of squares
    private static void IsMinimum(Func<double[], double> cost, double[] best, double[] steps)
    {
        for (int k = 0; k < best.Length; k++)
        {
            foreach (var sign in new[] { -1.0, 1.0 })
            {
                var moved = (double[])best.Clone();
                moved[k] += sign * steps[k];
                Assert.True(cost(moved) > cost(best));
            }
        }
    }

    [Fact]
    public void InconsistentDistancesGiveLeastSquares()
    {
        (int X, int Y)[] stations = [(0, 0), (60_000, 0), (0, 80_000), (70_000, 70_000)];
        int[] distances = [50_100, 44_900, 50_000, 49_900];
        var result = Epicentre.FromDistances([.. stations.Select((s, i) => (At(s.X, s.Y), (Si<Length>)distances[i]))]);

        Assert.Equal(EpicentreStatus.LeastSquares, result.Status);
        var solution = Assert.Single(result.Solutions);
        var (x, y) = Place(solution);
        double Cost(double[] p) => stations.Select((s, i) => Math.Pow(distances[i] - Range(s, (p[0], p[1])), 2)).Sum();
        IsMinimum(Cost, [x, y], [0.01, 0.01]);
        Assert.Equal(distances[0] - Range(stations[0], (x, y)), D(solution.Residuals[0]), 1e-6);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    public void ArrivalsGiveThePlaceAndTheOriginTime(int count)
    {
        (int X, int Y)[] all = [(0, 0), (60_000, 0), (0, 80_000), (90_000, 70_000), (-20_000, 40_000)];
        var stations = all[..count];
        var truth = (X: 20_000.0, Y: 30_000.0);
        var observations = stations.Select(s => (At(s.X, s.Y), (Si<Duration>)(100 + Range(s, truth) / 6000))).ToArray();
        var result = Epicentre.FromArrivals(6000, observations);

        var best = result.Solutions.MinBy(s => Range((20_000, 30_000), Place(s)))!;
        Assert.Equal(truth.X, Place(best).X, 1e-3);
        Assert.Equal(truth.Y, Place(best).Y, 1e-3);
        Assert.Equal(100, D(best.OriginTime!.Value), 1e-6);
    }

    [Fact]
    public void ExactArrivalsAreExact()
    {
        // 3-4-5 triangles around (0, 0) with speed 5: every time is a whole number after the origin time 7
        var result = Epicentre.FromArrivals(5, (At(30, 40), 17), (At(-60, 80), 27), (At(-90, -120), 37), (At(120, -50), 33));

        Assert.Equal(EpicentreStatus.Exact, result.Status);
        var only = Assert.Single(result.Solutions);
        Assert.Equal(Rational.Zero, only.X.Value.Evaluate());
        Assert.Equal(new Rational(7), only.OriginTime!.Value.Evaluate());
    }

    [Fact]
    public void ThreeArrivalsOnALineAreMirrored()
    {
        var truth = (X: 20_000.0, Y: 30_000.0);
        var observations = new[] { 0, 50_000, 90_000 }.Select(x => (At(x, 0), (Si<Duration>)(10 + Range((x, 0), truth) / 6000))).ToArray();
        var result = Epicentre.FromArrivals(6000, observations);

        Assert.Equal(EpicentreStatus.Ambiguous, result.Status);
        Assert.True(result.Collinear);
        Assert.Equal([-30_000, 30_000], result.Solutions.Select(s => Math.Round(Place(s).Y)).Order());
    }

    [Fact]
    public void NoisyArrivalsGiveLeastSquaresWithResiduals()
    {
        (int X, int Y)[] stations = [(0, 0), (60_000, 0), (0, 80_000), (90_000, 70_000), (-20_000, 40_000)];
        double[] noise = [0.05, -0.03, 0.02, -0.04, 0.01];
        double[] times = [.. stations.Select((s, i) => 100 + Range(s, (20_000, 30_000)) / 6000 + noise[i])];
        var result = Epicentre.FromArrivals(6000, [.. stations.Select((s, i) => (At(s.X, s.Y), (Si<Duration>)times[i]))]);

        Assert.Equal(EpicentreStatus.LeastSquares, result.Status);
        var solution = Assert.Single(result.Solutions);
        var (x, y) = Place(solution);
        double Cost(double[] p) => stations.Select((s, i) => Math.Pow(times[i] - p[2] - Range(s, (p[0], p[1])) / 6000, 2)).Sum();
        IsMinimum(Cost, [x, y, D(solution.OriginTime!.Value)], [1, 1, 1e-4]);
        Assert.Equal(5, solution.Residuals.Length);
    }

    [Theory]
    [InlineData(-16233, -41839, 69, new[] { -39884, 10209, 31803, 10639, -16184, -20275, 26074, 21315 })]
    [InlineData(34706, -22836, 60, new[] { -25549, -48756, -11388, -26417, -41504, -10457, -30038, -14164 })]
    [InlineData(44595, 49955, 64, new[] { -5675, -32411, -3447, 10962, -11532, -9559, -36544, 26922 })]
    public void ArrivalsFindTheLowestMinimum(int qx, int qy, int t0, int[] at)
    {
        // the sum of squares of these four stations has a second, higher minimum tens of kilometres away
        var observations = Enumerable.Range(0, at.Length / 2).Select(i => (At(at[2 * i], at[2 * i + 1]),
            (Si<Duration>)(t0 + Range((at[2 * i], at[2 * i + 1]), (qx, qy)) / 6000))).ToArray();
        var result = Epicentre.FromArrivals(6000, observations);

        var only = Assert.Single(result.Solutions);
        Assert.Equal(qx, Place(only).X, 1e-3);
        Assert.Equal(qy, Place(only).Y, 1e-3);
        Assert.Equal(t0, D(only.OriginTime!.Value), 1e-6);
    }

    [Fact]
    public void DistancesFindTheSourceInRandomLayouts()
    {
        var random = new Random(108);
        int Next() => random.Next(-50_000, 50_000);
        for (int k = 0; k < 120; k++)
        {
            (double X, double Y) truth = (Next(), Next());
            (int X, int Y)[] stations = [.. Enumerable.Range(0, 3 + k % 4).Select(_ => (Next(), Next()))];
            var result = Epicentre.FromDistances([.. stations.Select(s => (At(s.X, s.Y), (Si<Length>)Range(s, truth)))]);

            Assert.True(result.Solutions.Any(s => Range(((int)truth.X, (int)truth.Y), Place(s)) < 1),
                $"layout {k}: {result}");
        }
    }

    [Fact]
    public void NoisyArrivalsReachTheLowestSumOfSquares()
    {
        (int X, int Y)[] stations = [(-39884, 10209), (31803, 10639), (-16184, -20275), (26074, 21315)];
        double[] noise = [0.08, -0.05, 0.06, -0.07];
        double[] times = [.. stations.Select((s, i) => 69 + Range(s, (-16233, -41839)) / 6000 + noise[i])];
        var result = Epicentre.FromArrivals(6000, [.. stations.Select((s, i) => (At(s.X, s.Y), (Si<Duration>)times[i]))]);

        // the best origin time of a place is the mean of time minus travel time
        double Cost(double x, double y)
        {
            double[] r = [.. stations.Select((s, i) => times[i] - Range(s, (x, y)) / 6000)];
            var mean = r.Average();
            return r.Sum(v => (v - mean) * (v - mean));
        }

        var grid = double.PositiveInfinity;
        for (int x = -150_000; x <= 150_000; x += 1000)
        {
            for (int y = -150_000; y <= 150_000; y += 1000)
            {
                grid = Math.Min(grid, Cost(x, y));
            }
        }

        var (bx, by) = Place(Assert.Single(result.Solutions));
        Assert.True(Cost(bx, by) <= grid, $"{Cost(bx, by):E3} against the grid {grid:E3}");
    }

    [Fact]
    public void ElasticSpeedsAndModuli()
    {
        // K = 5, G = 3, rho = 1: vP = 3, vS = sqrt 3
        var rock = ElasticMedium.FromModuli(5, 3, 1);
        Assert.Equal(new Rational(3), rock.PSpeed.Value.Evaluate());
        var back = ElasticMedium.FromSpeeds(rock.PSpeed.Value, rock.SSpeed.Value, 1);
        Assert.Equal(5, D(back.BulkModulus.Value), 1e-12);
        Assert.Equal(3, D(back.ShearModulus.Value), 1e-12);
        Assert.Equal(0.25, D(rock.PoissonRatio), 1e-12);
        Assert.Equal(0.25, D(ElasticMedium.PoissonFromSpeeds(3, Fn.Sqrt(3))), 1e-12);
        Assert.Equal(Math.Sqrt(3), D(ElasticMedium.SpeedRatio(new Rational(1, 4))), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => ElasticMedium.SpeedRatio(new Rational(1, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ElasticMedium.FromSpeeds(1, 1, 1));
    }

    [Fact]
    public void MomentAndMagnitude()
    {
        // 30 GPa * 1000 km^2 * 1 m = 3 * 10^19 N m
        var moment = SeismicSource.Moment(Rational.Parse("30000000000"), 1000.SquareKilometers(), 1.Meters());
        Assert.Equal(Rational.Parse("30000000000000000000"), moment.Value.Evaluate());
        Assert.Equal(2.0 / 3 * (Math.Log10(3e19) - 9.1), D(SeismicSource.Magnitude(moment.Value)), 1e-12);
        Assert.Equal(new Rational(33, 5), SeismicSource.Magnitude(Rational.Parse("10000000000000000000")).Evaluate());
        Assert.Equal(3e19, D(SeismicSource.MomentOf(SeismicSource.Magnitude(moment.Value)).Value), 1e6);
        Assert.Equal(new Rational(1000), SeismicSource.EnergyRatio(7, 5).Evaluate());
        Assert.Equal(Math.Pow(10, 1.5), D(SeismicSource.EnergyRatio(6, 5)), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => SeismicSource.Magnitude(0));
    }
}
