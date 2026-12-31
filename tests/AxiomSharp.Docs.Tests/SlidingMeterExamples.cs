using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the sliding measures in docs/modules/signal-processing.md.</summary>
public class SlidingMeterExamples
{
    [Fact]
    public void SlidingMeasures()
    {
        #region SlidingMeasures
        var meter = new SlidingMeter(4);
        meter.Process<double>([9, 3, -4, 3, -4]);                  // the window holds the last four
        var meanSquare = meter.MeanSquare;                         // (9 + 16 + 9 + 16) / 4 = 25/2
        var pair = new SlidingCorrelation(4);
        pair.Process<double>([0, 1, 0, -1], [1, 0, -1, 0]);        // a quarter period apart: 0
        var exact = SlidingCorrelation.Of(Sequence.Of(3, 4), Sequence.Of(1, 0));   // exactly 3/5
        #endregion

        Assert.Equal(12.5, meanSquare);
        Assert.Equal(0, pair.Coefficient);
        Assert.Equal("3/5", exact!.ToString());
    }
}
