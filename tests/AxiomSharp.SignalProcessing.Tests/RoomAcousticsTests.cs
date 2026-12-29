using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.SignalProcessing.Tests;

public class RoomAcousticsTests
{
    private static readonly RoomSurface[] Walls = [new(100, new Rational(1, 10)), new(60, new Rational(1, 2))];

    [Fact]
    public void ReverberationTimes()
    {
        Assert.Equal(40, RoomAcoustics.AbsorptionArea(Walls));
        var sabine = RoomAcoustics.Sabine(100, Walls, 343).Evaluate(30).ToDouble();
        Assert.Equal(24 * Math.Log(10) * 100 / (343 * 40), sabine, 1e-12);
        var eyring = RoomAcoustics.Eyring(100, Walls, 343).Evaluate(30).ToDouble();
        Assert.Equal(24 * Math.Log(10) * 100 / (343 * -160 * Math.Log(0.75)), eyring, 1e-12);
        Assert.True(eyring < sabine);
        Assert.Equal(new Rational(160, 3), RoomAcoustics.RoomConstant(Walls));
        Assert.Throws<ArgumentException>(() => RoomAcoustics.Eyring(100, [new RoomSurface(10, 1)], 343));
        Assert.Throws<ArgumentException>(() => RoomAcoustics.Sabine(100, [new RoomSurface(10, 0)], 343));
    }

    [Fact]
    public void DistancesAndLevels()
    {
        Assert.Equal(Math.Sqrt(2 * 40 / (16 * Math.PI)), RoomAcoustics.CriticalDistance(2, 40).Evaluate(30).ToDouble(), 1e-12);
        Assert.Equal(Math.Sqrt(Math.Pow(343, 3) * 0.5 / (4 * 100 * Math.Log(10))),
            RoomAcoustics.OverlapFrequency(100, new Rational(1, 2), 343).Evaluate(30).ToDouble(), 1e-9);
        Assert.Equal(90 + 10 * Math.Log10(1 / (4 * Math.PI)), RoomAcoustics.FreeFieldPressureLevel(90, 1, 1).Evaluate(30).ToDouble(), 1e-9);
        Assert.Equal(90 + 10 * Math.Log10(1 / (16 * Math.PI) + 0.1), RoomAcoustics.RoomPressureLevel(90, 2, 1, 40).Evaluate(30).ToDouble(), 1e-9);
        Assert.Equal(new Rational(1, 100), RoomAcoustics.Delay(new Rational(343, 100), 343));
        Assert.Equal(new Rational(343, 100), RoomAcoustics.Distance(new Rational(1, 100), 343));
    }

    [Fact]
    public void ModesAreSortedCompleteAndCounted()
    {
        var room = new RectangularRoom(5, 4, new Rational(5, 2));
        var modes = room.Modes(100, 343);
        Assert.Equal((1, 0, 0), (modes[0].Nx, modes[0].Ny, modes[0].Nz));
        Assert.Equal(34.3, modes[0].Frequency.Evaluate(20).ToDouble(), 1e-12);
        Assert.Equal(34.3, room.ModeFrequency(1, 0, 0, 343).Evaluate(20).ToDouble(), 1e-12);
        // (2,0,0) and (0,0,1) coincide at 68.6 Hz
        var pair = modes.Where(m => m.FrequencySquared == new Rational(686 * 686, 100)).ToList();
        Assert.Equal(2, pair.Count);
        Assert.All(pair, m => Assert.Equal(2, m.Degeneracy));
        Assert.All(pair, m => Assert.Equal(RoomModeKind.Axial, m.Kind));
        Assert.True(modes.Zip(modes.Skip(1)).All(p => p.First.FrequencySquared <= p.Second.FrequencySquared));
        int count = 0;
        for (int i = 0; i < 6; i++)
        {
            for (int j = 0; j < 6; j++)
            {
                for (int k = 0; k < 6; k++)
                {
                    var f = 343 / 2.0 * Math.Sqrt(Math.Pow(i / 5.0, 2) + Math.Pow(j / 4.0, 2) + Math.Pow(k / 2.5, 2));
                    count += f > 0 && f <= 100 ? 1 : 0;
                }
            }
        }

        Assert.Equal(count, modes.Count);
        // the bound belongs to the range
        Assert.Contains(room.Modes(new Rational(343, 10), 343), m => m.Nx == 1);
        var estimate = room.EstimatedModeCount(300, 343).Evaluate(20).ToDouble();
        Assert.InRange(room.Modes(300, 343).Count / estimate, 0.9, 1.1);
        Assert.Throws<ArgumentOutOfRangeException>(() => room.Modes(100000, 343));
    }
}
