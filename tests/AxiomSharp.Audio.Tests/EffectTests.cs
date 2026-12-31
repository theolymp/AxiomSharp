using System.Numerics;
using AxiomSharp.Audio;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Audio.Tests;

public class EffectTests
{
    private static readonly Rational Fs = 8000;

    private static Rational R(int n, int d = 1) => new(n, d);

    private static T[] Noise<T>(int count, int seed = 7)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        var random = new Random(seed);
        return [.. Enumerable.Range(0, count).Select(_ => T.CreateTruncating((random.NextDouble() * 2) - 1))];
    }

    private static List<(string Name, AudioEffect<T> Effect)> All<T>()
        where T : unmanaged, IBinaryFloatingPointIeee754<T> =>
    [
        ("delay", new DelayEffect<T>(Fs, R(123, 80000), R(1, 2))),
        ("pingpong", new PingPongDelay<T>(Fs, R(1, 200), R(1, 2))),
        ("vibrato", ModulatedDelays.Vibrato<T>(Fs, 5)),
        ("chorus", ModulatedDelays.Chorus<T>(Fs, 1)),
        ("flanger", ModulatedDelays.Flanger<T>(Fs, 1)),
        ("phaser", new Phaser<T>(Fs, 2, 200, 2000, 6, R(1, 2))),
        ("tremolo", new Tremolo<T>(Fs, 6, R(1, 2))),
        ("ring", new RingModulator<T>(Fs, 440)),
        ("autopan", new AutoPan<T>(Fs, 1)),
        ("panner", new Panner<T>(Fs, R(1, 3))),
        ("width", new StereoWidth<T>(Fs, 2)),
        ("hard", Drive<T>.HardClip(Fs, R(1, 2), 2)),
        ("soft4", Drive<T>.SoftClip(Fs, 2, 4)),
        ("poly", Drive<T>.Polynomial(Fs, [0, 1, R(1, 4)])),
        ("crusher", new Bitcrusher<T>(Fs, R(11, 2), R(5, 2), DitherKind.Triangular, 3, [1], true)),
        ("fdn", new FdnReverb<T>(Fs, R(1, 10))),
        ("convolution", new ConvolutionReverb<T>(Fs, Noise<T>(300, 5), 64)),
        ("room", new RoomReverb<T>(Fs, R(1, 10))),
        ("roommix", new RoomReverb<T>(Fs, R(1, 10)).Mix(R(1, 4))),
        ("dynamics", new DynamicsProcessor<T>(Fs, DynamicsCurve.Compressor(-20, 4), R(1, 1000), R(1, 100), 2)),
        ("unlinked", new DynamicsProcessor<T>(Fs, DynamicsCurve.Gate(-10, 60), R(1, 1000), R(1, 100), 2, false)),
        ("limiter", new LookAheadLimiter<T>(Fs, -6, R(1, 500), R(1, 100), 2)),
        ("chain", Drive<T>.SoftClip(Fs, 3, 2).Then(new DelayEffect<T>(Fs, R(1, 100))).Then(new ConvolutionReverb<T>(Fs, Noise<T>(40), 16).Mix(R(1, 4)))),
        ("parallel", Effects.Parallel(new ConvolutionReverb<T>(Fs, Noise<T>(10), 8), new Tremolo<T>(Fs, 3, 1))),
        ("stereo", Effects.Stereo(new Tremolo<T>(Fs, 3, 1), new Tremolo<T>(Fs, 4, 1))),
        ("cascade", new Tremolo<T>(Fs, 3, 1).Then(new BiquadCascade<T>(new BiquadCoefficients(0.5, 0, 0, -0.5, 0)))),
    ];

    private static T[] InBlocks<T>(AudioEffect<T> effect, T[] input, int frames)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        effect.Reset();
        var output = new T[effect.OutputCount(input.Length)];
        int at = 0;
        for (int i = 0; i < input.Length; i += frames * effect.InputChannels)
        {
            at += effect.Process(input.AsSpan(i, Math.Min(frames * effect.InputChannels, input.Length - i)), output.AsSpan(at));
        }

        return output;
    }

    private static void BlockSizes<T>()
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        var input = Noise<T>(2000);
        foreach (var (name, effect) in All<T>())
        {
            var whole = InBlocks(effect, input, 1000);
            foreach (int size in (int[])[1, 7, 300])
            {
                Assert.True(whole.SequenceEqual(InBlocks(effect, input, size)), $"{name}, block {size}");
            }

            Assert.All(whole, v => Assert.True(T.IsFinite(v), name));
        }
    }

    [Fact]
    public void BlockSizeDoesNotChangeTheOutput()
    {
        BlockSizes<double>();
        BlockSizes<float>();
    }

    [Fact]
    public void ProcessingAllocatesNothing()
    {
        var input = Noise<float>(1024);
        foreach (var (name, effect) in All<float>())
        {
            var output = new float[effect.OutputCount(input.Length)];
            effect.Process(input, output);
            Assert.True(Allocated.Bytes(() => effect.Process(input, output)) == 0, name);
        }
    }

    // fed back echo of 3.5 samples: the processor follows the exact recurrence and the transfer function
    [Fact]
    public void DelayMatchesItsExactResponse()
    {
        var delay = new DelayEffect<double>(Fs, R(7, 16000), R(1, 2), R(1, 4));
        var exact = delay.ImpulseResponse(40);
        Assert.Equal(exact, delay.TransferFunction().ImpulseResponse(40));
        Assert.Equal(R(3, 4), exact[0]);
        Assert.Equal(R(1, 8), exact[3]);
        var impulse = new double[40];
        impulse[0] = 1;
        var output = InBlocks(delay, impulse, 5);
        for (int n = 0; n < 40; n++)
        {
            Assert.Equal(exact[n].ToDouble(), output[n], 1e-12);
        }
    }

    // left after D, right after 2D times g, left after 3D times g^2; the input mean is (1 + 0)/2
    [Fact]
    public void PingPongAlternates()
    {
        var input = new double[64];
        input[0] = 1;
        var y = InBlocks(new PingPongDelay<double>(Fs, R(1, 2000), R(1, 2), 1), input, 9);
        Assert.Equal(0.5, y[2 * 4], 1e-12);
        Assert.Equal(0.25, y[(2 * 8) + 1], 1e-12);
        Assert.Equal(0.125, y[2 * 12], 1e-12);
        Assert.Equal(0.0, y[(2 * 4) + 1], 1e-12);
    }

    [Fact]
    public void TriangleModulationHasExactValues()
    {
        // rate fs/8: the triangle is 0, 1/2, 1, 1/2, 0, -1/2, -1, -1/2; gain 1 - (1 - s)/2
        var tremolo = new Tremolo<double>(Fs, 1000, 1, LfoShape.Triangle);
        var y = InBlocks(tremolo, [.. Enumerable.Repeat(1.0, 8)], 3);
        Rational[] gains = [R(1, 2), R(3, 4), 1, R(3, 4), R(1, 2), R(1, 4), 0, R(1, 4)];
        for (int n = 0; n < 8; n++)
        {
            Assert.Equal(Expression.Constant(gains[n]), tremolo.Gain(n));
            Assert.Equal(gains[n].ToDouble(), y[n], 1e-15);
        }

        // vibrato: the output at n is the input ramp read d(n) samples back
        var vibrato = new ModulatedDelay<double>(Fs, R(1, 1000), R(1, 2000), 250, 1, shape: LfoShape.Triangle);
        var ramp = InBlocks(vibrato, [.. Enumerable.Range(0, 100).Select(i => (double)i)], 7);
        for (int n = 20; n < 100; n++)
        {
            Assert.Equal((n - vibrato.DelayAt(n)).ToDouble(), ramp[n], 1e-9);
        }
    }

    // fixed all-pass at fs/4 has a = 0: two stages are a delay of two samples
    [Fact]
    public void PhaserAllPassCoefficient()
    {
        Assert.Equal(0.0, Phaser<double>.AllPassCoefficient(2000, Fs).Evaluate().ToDouble(), 1e-12);
        var y = InBlocks(new Phaser<double>(Fs, 1, 2000, 2000, 2, mix: 1), [1, 0, 0, 0], 4);
        Assert.Equal(1.0, y[2], 1e-12);
        Assert.Equal(0.0, y[0], 1e-12);
    }

    [Fact]
    public void PanAndWidth()
    {
        var (left, right) = Panner<double>.Gains(R(1, 3));
        Assert.Equal(1.0, Math.Pow(left.Evaluate().ToDouble(), 2) + Math.Pow(right.Evaluate().ToDouble(), 2), 1e-12);
        var y = InBlocks(new Panner<double>(Fs, R(1, 3)), [1], 1);
        Assert.Equal(left.Evaluate().ToDouble(), y[0], 1e-12);
        Assert.Equal(right.Evaluate().ToDouble(), y[1], 1e-12);
        var width = new StereoWidth<double>(Fs, 0);
        Assert.Equal((R(1, 2), R(1, 2)), width.Matrix);
        Assert.Equal([0.5, 0.5], InBlocks(width, [1, 0], 1));
    }

    [Fact]
    public void DriveShapesAndHarmonics()
    {
        var soft = Drive<double>.SoftClip(Fs, 2);
        var x = Noise<double>(50);
        var y = InBlocks(soft, x, 8);
        Assert.Equal(R(2, 3), soft.Shape(3));
        Assert.Equal(R(11, 24), soft.Shape(R(1, 4)));
        for (int n = 0; n < x.Length; n++)
        {
            double v = Math.Clamp(2 * x[n], -1, 1);
            Assert.Equal(v - (v * v * v / 3), y[n], 1e-12);
        }

        // sin^3 = (3 sin - sin 3)/4: the third harmonic of x - x^3/3 at amplitude 1 is 1/12, the fundamental 3/4
        var tone = Drive<double>.SoftClip(Fs).Harmonics(1);
        Assert.Equal(1.0 / 9, tone.ThdRelativeToFundamental.Evaluate().ToDouble(), 1e-9);
    }

    // a 3 kHz sine cubed has a harmonic at 9 kHz that folds to 1 kHz at 8 kHz; oversampling removes it
    [Fact]
    public void OversamplingReducesAliasing()
    {
        var x = Enumerable.Range(0, 4000).Select(n => Math.Sin(2 * Math.PI * 3000 * n / 8000.0)).ToArray();
        double At1000(Drive<double> drive)
        {
            var y = drive.Render(x);
            double re = 0, im = 0;
            for (int n = 800; n < 3200; n++)
            {
                re += y[n] * Math.Cos(Math.PI * n / 4);
                im += y[n] * Math.Sin(Math.PI * n / 4);
            }

            return 2 * Math.Sqrt((re * re) + (im * im)) / 2400;
        }

        Assert.Equal(0.25, At1000(Drive<double>.Polynomial(Fs, [0, 0, 0, 1])), 1e-9);
        Assert.True(At1000(Drive<double>.Polynomial(Fs, [0, 0, 0, 1], oversampling: 4)) < 0.001);
    }

    [Fact]
    public void OversamplingKeepsTheSignalAligned()
    {
        var x = Enumerable.Range(0, 400).Select(n => Math.Sin(2 * Math.PI * n / 40.0)).ToArray();
        var y = Drive<double>.Polynomial(Fs, [0, 1], oversampling: 8).Render(x);
        for (int n = 100; n < 300; n++)
        {
            Assert.Equal(x[n], y[n], 2e-3);
        }
    }

    [Fact]
    public void CrusherIsTheExactQuantiserWithShaping()
    {
        Rational[] input = [.. Enumerable.Range(0, 60).Select(n => R((n * 37 % 41) - 20, 64))];
        var quantizer = Quantizer.OfBits(4);
        var (exact, _) = new NoiseShaper(1).Apply(Sequence.Of(input), quantizer);
        var crusher = new Bitcrusher<double>(Fs, 4, shaping: [1]);
        var y = InBlocks(crusher, [.. input.Select(v => v.ToDouble())], 11);
        for (int n = 0; n < input.Length; n++)
        {
            Assert.Equal(exact[n].ToDouble(), y[n], 1e-12);
        }

        Assert.Equal(quantizer.Step, crusher.Quantizer!.Step);
        Assert.Equal(quantizer.NoisePower.ToDouble(), crusher.ErrorPower.Evaluate().ToDouble(), 1e-12);
    }

    // reduction 5/2: new samples at 0, 3, 5, 8, 10
    [Fact]
    public void CrusherHoldsSamplesAndTakesFractionalBits()
    {
        var hold = new Bitcrusher<double>(Fs, 16, R(5, 2));
        var y = InBlocks(hold, [.. Enumerable.Range(0, 11).Select(n => n / 16.0)], 4);
        Assert.Equal([0, 0, 0, 3, 3, 5, 5, 5, 8, 8, 10], y.Select(v => (int)Math.Round(v * 16)));

        var half = new Bitcrusher<double>(Fs, R(5, 2));
        Assert.Null(half.Quantizer);
        double q = half.Step.Evaluate().ToDouble();
        Assert.Equal(Math.Pow(2, -1.5), q, 1e-15);
        Assert.Equal(q, InBlocks(half, [0.3], 1)[0], 1e-15);
    }

    [Fact]
    public void ConvolutionEqualsDirectConvolution()
    {
        var h = Noise<double>(777, 1);
        var x = Noise<double>(1500, 2);
        var reverb = new ConvolutionReverb<double>(Fs, h, 64);
        Assert.Equal(64, reverb.Latency);
        var y = reverb.Render(x);
        Assert.Equal(x.Length + h.Length - 1, y.Length);
        for (int n = 0; n < y.Length; n++)
        {
            double sum = 0;
            for (int k = Math.Max(0, n - x.Length + 1); k <= Math.Min(n, h.Length - 1); k++)
            {
                sum += h[k] * x[n - k];
            }

            Assert.Equal(sum, y[n], 1e-10);
        }
    }

    // two lines of 10 samples, g = 10^(-30/(8000 T)): T = 1/80 s gives g = 1/10^(3/10)
    [Fact]
    public void NetworkReverbDecaysAsStated()
    {
        var reverb = new FdnReverb<double>(Fs, R(1, 80), [10, 10]);
        Assert.Equal(Math.Pow(10, -0.3), reverb.LineGain(0).Evaluate().ToDouble(), 1e-12);
        var impulse = new double[200];
        impulse[0] = 1;
        var y = InBlocks(reverb, impulse, 13);
        // both lines are equal: the matrix sends (v, v) to (-v, -v), so every round trip is -g
        for (int k = 1; k < 19; k++)
        {
            Assert.Equal(Math.Pow(-Math.Pow(10, -0.3), k - 1), y[10 * k], 1e-12);
        }

        // energy after T60 is 60 dB down for the default network
        var network = new FdnReverb<double>(Fs, R(1, 2));
        var one = new double[12000];
        one[0] = 1;
        var tail = InBlocks(network, one, 512);
        double Energy(int from) => tail.Skip(from).Take(2000).Sum(v => v * v);
        Assert.Equal(-30.0, 10 * Math.Log10(Energy(6000) / Energy(4000)), 6.0);
    }

    [Fact]
    public void DynamicsProcessorEqualsTheWholeSignalCall()
    {
        var curve = DynamicsCurve.Compressor(-20, 4, 6, 3);
        var x = Noise<double>(500);
        var expected = curve.Apply(x, 8000, 0.001, 0.01);
        var y = InBlocks(new DynamicsProcessor<double>(Fs, curve, R(1, 1000), R(1, 100)), x, 17);
        for (int n = 0; n < x.Length; n++)
        {
            Assert.Equal(expected[n], y[n], 1e-12);
        }
    }

    [Fact]
    public void LimiterNeverExceedsTheCeiling()
    {
        var limiter = new LookAheadLimiter<double>(Fs, -12, R(1, 1000), R(1, 50));
        Assert.Equal(8, limiter.Latency);
        double ceiling = Math.Pow(10, -12 / 20.0);
        var x = Noise<double>(4000).Select((v, n) => n % 500 == 0 ? 8 * v : v / 2).ToArray();
        Assert.All(limiter.Render(x), v => Assert.True(Math.Abs(v) <= ceiling + 1e-12));

        // below the ceiling nothing changes but the delay
        var quiet = Noise<double>(100).Select(v => v / 10).ToArray();
        var same = limiter.Render(quiet);
        for (int n = 0; n < quiet.Length; n++)
        {
            Assert.Equal(quiet[n], same[n], 1e-12);
        }
    }

    [Fact]
    public void ChainsAddLatencyAndTailAndAlignTheDryPath()
    {
        var a = new ConvolutionReverb<double>(Fs, [0, 1], 8);
        var b = new ConvolutionReverb<double>(Fs, [1, 0, 0], 16);
        var chain = a.Then(b);
        Assert.Equal(24, chain.Latency);
        Assert.Equal(3, chain.Tail);
        var mix = new ConvolutionReverb<double>(Fs, [0, 1], 8).Mix(R(1, 4));
        var y = mix.Render([1, 0, 0]);
        Assert.Equal([0.75, 0.25, 0, 0], y.Select(v => Math.Round(v, 12)));
        // from one to two channels the dry signal goes to both sides; a hard left panner leaves half of it on the right
        var panned = new Panner<double>(Fs, -1).Mix(R(1, 2)).Render([1.0]);
        Assert.Equal(1.0, panned[0], 1e-12);
        Assert.Equal(0.5, panned[1], 1e-12);
    }

    // a gain change over 10 ms = 80 samples moves a constant input by at most 1/80 per sample
    [Fact]
    public void ParameterChangesAreSmooth()
    {
        var tremolo = new Tremolo<double>(Fs, 0, 0);
        var pan = new Panner<double>(Fs, -1);
        var mix = new Tremolo<double>(Fs, 0, 1).Mix(0);
        var ones = Enumerable.Repeat(1.0, 200).ToArray();
        tremolo.Depth = 1;
        pan.Position = 1;
        mix.Wet = 1;
        foreach (var (effect, bound) in ((AudioEffect<double>, double)[])[(tremolo, 0.5 / 80), (pan, Math.PI / 2 / 80), (mix, 0.5 / 80)])
        {
            var output = new double[effect.OutputCount(ones.Length)];
            effect.Process(ones, output);
            int c = effect.OutputChannels;
            for (int i = c; i < output.Length; i++)
            {
                Assert.True(Math.Abs(output[i] - output[i - c]) <= bound + 1e-12);
            }

            Assert.NotEqual(output[0], output[^c]);
        }
    }

    [Fact]
    public void CrusherRecoversFromANonFiniteSample()
    {
        var crusher = new Bitcrusher<double>(48000, 16, 2, antiAlias: true);
        var output = new double[400];
        crusher.Process([double.NaN], output);
        // a constant 1/2 passes the low-pass filter unchanged once it has settled, and is a level of 16 bits
        crusher.Process(Enumerable.Repeat(0.5, 400).ToArray(), output);
        Assert.Equal(0.5, output[^1], 1e-4);
    }

    [Fact]
    public void BadParametersAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DelayEffect<double>(Fs, R(1, 100), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DelayEffect<double>(Fs, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FdnReverb<double>(Fs, 0));
        Assert.Throws<ArgumentException>(() => new StereoWidth<double>(Fs, 1).Process(new double[3], new double[3]));
        var t = new Tremolo<double>(Fs, 1, 1);
        Assert.Throws<ArgumentException>(() => t.Then(t));
    }
}
