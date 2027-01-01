using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Audio.Tests;

/// <summary>Parameters that carry their unit give exactly the values of the numbers in SI units.</summary>
public class TypedParameterTests
{
    private static readonly Rational Fs = 8000;

    private static void Same(AudioBuffer<double> expected, AudioBuffer<double> actual)
    {
        Assert.Equal(expected.SampleRate, actual.SampleRate);
        Assert.Equal(expected.Frames, actual.Frames);
        Assert.Equal(expected[0].ToArray(), actual[0].ToArray());
    }

    private static void Same(AudioEffect<double> expected, AudioEffect<double> actual)
    {
        var input = ToneGenerator.Sine(Fs, 2000, 200, 0.9);
        var channels = expected is PingPongDelay<double> ? AudioBuffer<double>.Stereo(Fs, input[0], input[0]) : input;
        Assert.Equal(Render(expected, channels), Render(actual, channels));
    }

    private static double[] Render(AudioEffect<double> effect, AudioBuffer<double> source)
    {
        var input = new double[source.Frames * source.Channels];
        for (int c = 0; c < source.Channels; c++)
        {
            for (int n = 0; n < source.Frames; n++)
            {
                input[(n * source.Channels) + c] = source[c][n];
            }
        }

        var output = new double[effect.OutputCount(input.Length)];
        int written = effect.Process(input, output);
        return output[..written];
    }

    [Fact]
    public void GeneratorsGiveTheSameSamples()
    {
        Same(ToneGenerator.Sine(Fs, 100, 440), ToneGenerator.Sine(8.Kilohertz(), 100, 440.Hertz()));
        Same(ToneGenerator.Sawtooth(Fs, 100, 440), ToneGenerator.Sawtooth(8000, 100, 440.Hertz()));
        Same(ToneGenerator.Square(Fs, 100, 440), ToneGenerator.Square(Fs, 100, 0.44.Kilohertz()));
        Same(ToneGenerator.LinearSweep(Fs, 100, 100, 1000), ToneGenerator.LinearSweep(Fs, 100, 100.Hertz(), 1.Kilohertz()));
        Same(ToneGenerator.ExponentialSweep(Fs, 100, 100, 1000), ToneGenerator.ExponentialSweep(Fs, 100, 100.Hertz(), 1.Kilohertz()));
    }

    [Fact]
    public void EffectsGiveTheSameSamples()
    {
        Rational ms = new(1, 1000);
        Same(new DelayEffect<double>(Fs, 10 * ms, maxSeconds: 20 * ms), new DelayEffect<double>(Fs, 10.Milliseconds(), maxSeconds: 20.Milliseconds()));
        Same(new PingPongDelay<double>(Fs, 10 * ms), new PingPongDelay<double>(Fs, 10.Milliseconds()));
        Same(new FdnReverb<double>(Fs, 1), new FdnReverb<double>(Fs, 1.Seconds()));
        Same(new RoomReverb<double>(Fs, 1, 500 * ms, 5 * ms), new RoomReverb<double>(Fs, 1.Seconds(), 500.Milliseconds(), 5.Milliseconds()));
        Same(new Tremolo<double>(Fs, 5, new Rational(1, 2)), new Tremolo<double>(Fs, 5.Hertz(), new Rational(1, 2)));
        Same(new RingModulator<double>(Fs, 30), new RingModulator<double>(Fs, 30.Hertz()));
        Same(new AutoPan<double>(Fs, 2), new AutoPan<double>(Fs, 2.Hertz()));
        Same(new ModulatedDelay<double>(Fs, 10 * ms, 2 * ms, 3), new ModulatedDelay<double>(Fs, 10.Milliseconds(), 2.Milliseconds(), 3.Hertz()));
        Same(ModulatedDelays.Vibrato<double>(Fs, 5, 2 * ms), ModulatedDelays.Vibrato<double>(Fs, 5.Hertz(), 2.Milliseconds()));
        Same(ModulatedDelays.Chorus<double>(Fs, 1), ModulatedDelays.Chorus<double>(Fs, 1.Hertz()));
        Same(ModulatedDelays.Flanger<double>(Fs, 1), ModulatedDelays.Flanger<double>(Fs, 1.Hertz()));
        Same(new Phaser<double>(Fs, 1, 300, 1500), new Phaser<double>(Fs, 1.Hertz(), 300.Hertz(), 1.5.Kilohertz()));
        var curve = AxiomSharp.SignalProcessing.DynamicsCurve.Compressor(-20, 4);
        Same(new DynamicsProcessor<double>(Fs, curve, 5 * ms, 50 * ms), new DynamicsProcessor<double>(Fs, curve, 5.Milliseconds(), 50.Milliseconds()));
        Same(new LookAheadLimiter<double>(Fs, -6, 2 * ms, 50 * ms), new LookAheadLimiter<double>(Fs, -6, 2.Milliseconds(), 50.Milliseconds()));
        Assert.Equal(Phaser<double>.AllPassCoefficient(1000, Fs), Phaser<double>.AllPassCoefficient(1.Kilohertz(), Fs));
    }

    [Fact]
    public void MetersAndConversionsTakeUnits()
    {
        Assert.Equal(new StereoMeter(Fs, new Rational(1, 10)).Window, new StereoMeter(Fs, 100.Milliseconds()).Window);
        var tone = ToneGenerator.Sine(Fs, 800, 440);
        Same(tone.Resample(16000), tone.Resample(16.Kilohertz()));
        Assert.Throws<ArgumentException>(() => ToneGenerator.Sine(Fs, 1, new AxiomSharp.Units.Core.Quantity(5, AxiomSharp.Units.Core.PhysicalUnit.Parse("rad/s"))));
        Assert.Throws<InvalidOperationException>(() => new FdnReverb<double>(Fs, default(DurationValue)));
    }

    [Theory]
    [InlineData("ToneGenerator.Sine(48000, 10, 997)", null)]
    [InlineData("ToneGenerator.Sine(48.Kilohertz(), 10, 1.Kilohertz())", null)]
    [InlineData("new StereoMeter(48000)", null)]
    [InlineData("new StereoMeter(48000, null)", null)]
    [InlineData("new LevelMeter(48000, 2, null, null)", null)]
    [InlineData("new LevelMeter(48000, 100.Milliseconds())", null)]
    [InlineData("new RoomReverb<float>(48000, 2, null, null)", null)]
    [InlineData("new DelayEffect<float>(48000, 1, maxSeconds: null)", null)]
    [InlineData("ToneGenerator.Sine(48000, 10, 1.Seconds())", "CS1503")]
    [InlineData("new DelayEffect<float>(48000, 440.Hertz())", "CS1503")]
    [InlineData("ToneGenerator.Sine(48000, 10, 5.RadiansPerSecond())", "CS1503")]
    public void WhatCompiles(string expression, string? error) => Compiles(expression, error);

    private static void Compiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Audio;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run() => {{expression}};
            }
            """;
        var loaded = new[] { typeof(ToneGenerator), typeof(AxiomSharp.Core.NumberSystems.Rational), typeof(DurationValue) }.Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.True(error is null ? errors.Count == 0 : errors.Any(d => d.Id == error), string.Join(" | ", errors));
    }
}
