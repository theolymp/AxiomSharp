using AxiomSharp.Audio;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the effects section of docs/modules/audio.md.</summary>
public class AudioEffectExamples
{
    private static readonly double[] Click = [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    [Fact]
    public void Chains()
    {
        #region Chains
        Rational fs = 8000;
        var echo = new DelayEffect<double>(fs, new(4, 8000), feedback: new(1, 2), mix: new(1, 4));
        var h = echo.ImpulseResponse(12);             // exactly: 3/4, 0, 0, 0, 1/4, 0, 0, 0, 1/8, ...
        var z = echo.TransferFunction();              // the same as a rational function of z
        var chain = Drive<double>.SoftClip(fs, gain: 2).Then(echo).Mix(new(1, 2));
        var y = chain.Render(Click);                  // input length plus chain.Tail, latency removed
        #endregion

        Assert.Equal(new Rational(3, 4), h[0]);
        Assert.Equal(new Rational(1, 8), h[8]);
        Assert.Equal(h, z.ImpulseResponse(12));
        Assert.Equal(12 + chain.Tail, y.Length);
        Assert.Equal((0.5 * 1) + (0.5 * 0.75 * (2.0 / 3)), y[0], 1e-12);
    }

    [Fact]
    public void Modulation()
    {
        #region Modulation
        Rational fs = 8000;
        var tremolo = new Tremolo<double>(fs, rate: 1000, depth: 1, LfoShape.Triangle);
        var gain = tremolo.Gain(1);                   // exactly 3/4
        var phaser = new Phaser<double>(fs, rate: 1, low: 200, high: 1600, stages: 6, feedback: new(1, 2));
        var chorus = ModulatedDelays.Chorus<double>(fs, rate: 1);
        var y = tremolo.Then(phaser).Then(chorus).Render(Click);
        #endregion

        Assert.Equal("3/4", gain.ToString());
        Assert.All(y, v => Assert.True(double.IsFinite(v)));
    }

    [Fact]
    public void Stereo()
    {
        #region Stereo
        Rational fs = 8000;
        var (left, right) = Panner<double>.Gains(0);  // both sqrt(2)/2: constant power
        var wide = new Panner<double>(fs, new(-1, 2))
            .Then(new PingPongDelay<double>(fs, new(3, 8000), feedback: new(1, 2)))
            .Then(new StereoWidth<double>(fs, width: new(3, 2)));
        var frames = wide.Render(Click);              // interleaved left, right
        #endregion

        Assert.Equal(left.Evaluate(), right.Evaluate());
        Assert.Equal(2 * (12 + wide.Tail), frames.Length);
    }

    [Fact]
    public void Drive()
    {
        #region Drive
        Rational fs = 48000;
        var fuzz = Drive<double>.HardClip(fs, level: new(1, 2), gain: 1, oversampling: 4);
        var tone = fuzz.Harmonics(1);                 // exact: a sine clipped at half its peak
        var thd = tone.ThdRelativeToFundamental;
        var even = Drive<double>.Polynomial(fs, [0, 1, new(1, 4)]).Harmonics(1).ThdRelativeToFundamental; // 1/8
        var latency = fuzz.Latency;                   // 32 frames
        #endregion

        Assert.Equal(32, latency);
        Assert.Equal(0.125, even.Evaluate().ToDouble(), 1e-12);
        Assert.InRange(thd.Evaluate().ToDouble(), 0.232, 0.234);
    }

    [Fact]
    public void Reverb()
    {
        #region Reverb
        Rational fs = 8000;
        var room = new FdnReverb<double>(fs, seconds: new(1, 2), delays: [400, 500]);
        var g = room.LineGain(0);                     // 10^(-3/10), exact
        var wet = room.Mix(new(1, 4));
        var early = ConvolutionReverb<double>.Of(fs, Sequence.Of(1, new Rational(1, 2), new Rational(1, 4)), partition: 16);
        var y = early.Then(wet).Render(Click);
        var latency = early.Latency;                  // 16 frames
        #endregion

        Assert.Equal(Math.Pow(10, -0.3), g.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(16, latency);
        Assert.Equal(0.75, y[0], 1e-12);
        Assert.Equal(0.375, y[1], 1e-12);
    }

    [Fact]
    public void RoomReverb()
    {
        #region RoomReverb
        Rational fs = 48000;
        var hall = new RoomReverb<double>(fs, seconds: 2, highSeconds: new(1, 2), preDelay: new(1, 50));
        var pole = hall.LinePole(0);                  // (g - gh)/(g + gh), exact
        var stereo = hall.Mix(new(1, 4)).Render(Click); // interleaved left, right; dry signal on both sides
        hall.DecayTime = 1;                           // HighDecayTime follows: 1/4
        #endregion

        double g = Math.Pow(10, -3.0 * 601 / 96000), gh = Math.Pow(10, -3.0 * 601 / 24000);
        Assert.Equal((g - gh) / (g + gh), pole.Evaluate().ToDouble(), 1e-12);
        Assert.Equal(new Rational(1, 4), hall.HighDecayTime);
        Assert.Equal(0.75, stereo[0], 1e-12);
        Assert.Equal(0.75, stereo[1], 1e-12);
    }

    [Fact]
    public void Dynamics()
    {
        #region StreamingDynamics
        Rational fs = 48000;
        var glue = new DynamicsProcessor<float>(fs, DynamicsCurve.Compressor(-18, 4, knee: 6), attack: new(1, 100), release: new(1, 10), channels: 2);
        var ceiling = new LookAheadLimiter<float>(fs, ceilingDb: -1, lookAhead: new(1, 500), release: new(1, 20), channels: 2);
        var bus = glue.Then(ceiling);
        var latency = bus.Latency;                    // 96 frames
        var y = bus.Render([1f, 1f, -1f, -1f]);
        #endregion

        Assert.Equal(96, latency);
        Assert.All(y, v => Assert.True(MathF.Abs(v) <= MathF.Pow(10, -0.05f) + 1e-6f));
    }

    [Fact]
    public void Crusher()
    {
        #region Crusher
        Rational fs = 48000;
        var lofi = new Bitcrusher<double>(fs, bits: 4, reduction: 6, DitherKind.Triangular, shaping: [1]);
        var q = lofi.Quantizer!.Step;                 // 1/8
        var error = lofi.ErrorPower;                  // q^2/4 = 1/256 (model)
        var between = new Bitcrusher<double>(fs, bits: new(7, 2)).Step; // 2^(-5/2)
        #endregion

        Assert.Equal(new Rational(1, 8), q);
        Assert.Equal(new Rational(1, 256), error.Evaluate());
        Assert.Equal(Math.Pow(2, -2.5), between.Evaluate().ToDouble(), 1e-15);
    }
}
