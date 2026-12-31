using AxiomSharp.Audio;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the live meters in docs/modules/audio.md.</summary>
public class LiveMeterExamples
{
    [Fact]
    public void Meters()
    {
        var sine = ToneGenerator.Sine(48000, 48000, 1000);         // one second at 1 kHz
        #region Meters
        var buffer = AudioBuffer<double>.Stereo(48000, sine[0], sine[0]);
        var loudness = new LiveLoudness(48000);
        var levels = new LevelMeter(48000);
        var stereo = new StereoMeter(48000);
        loudness.Process(buffer);                                  // block by block while audio runs
        levels.Process(buffer);
        stereo.Process(buffer);
        double integrated = loudness.Integrated;                   // about 0 LUFS for two full-scale sines
        double peak = levels[0].TruePeakDb;                        // about 0 dBTP
        double? correlation = stereo.Read().Correlation;           // 1: mono
        #endregion

        Assert.Equal(LoudnessMeter.Measure([sine[0].ToArray(), sine[0].ToArray()], 48000).Integrated, integrated, 1e-6);
        Assert.InRange(integrated, -0.1, 0.1);
        Assert.InRange(peak, -0.01, 0.2);
        Assert.Equal(1, correlation!.Value, 1e-6);
    }

    [Fact]
    public void GainReduction()
    {
        #region GainReduction
        var compressor = new DynamicsProcessor<double>(8000, DynamicsCurve.Compressor(-20, 4), attack: 0, release: 0);
        var block = new double[2];
        compressor.Process([1, 1], block);                         // 20 dB over the threshold at 4:1
        double now = compressor.GainReduction;                     // 15 dB
        double largest = compressor.ReadMaxGainReduction();        // since the last read
        #endregion

        Assert.Equal(15, now, 1e-9);
        Assert.Equal(15, largest, 1e-9);
    }
}
