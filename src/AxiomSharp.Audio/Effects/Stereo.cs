using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Audio;

/// <summary>A mono input placed in a stereo field with constant power, $p$ from $-1$ (left) to 1 (right).</summary>
public sealed class Panner<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private Ramp _position;
    private Rational _p;

    /// <summary>A panner at <paramref name="position"/>.</summary>
    public Panner(Rational sampleRate, Rational position = default)
        : base(sampleRate, 1, 2)
    {
        _p = Checks.In(position, -1, 1, nameof(position));
        _position = new Ramp(_p.ToDouble());
    }

    /// <summary>The position.</summary>
    public Rational Position
    {
        get => _p;
        set
        {
            _position.Set(Checks.In(value, -1, 1, nameof(value)).ToDouble(), RampFrames);
            _p = value;
        }
    }

    /// <summary>The exact gains $\cos\theta$, $\sin\theta$ with $\theta = (p+1)\pi/4$; their squares add to 1.</summary>
    public static (Expression Left, Expression Right) Gains(Rational position)
    {
        var angle = Expression.Constant((Checks.In(position, -1, 1, nameof(position)) + 1) / 4) * Expression.Pi;
        return (Expression.Cos(angle).Simplify(), Expression.Sin(angle).Simplify());
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        double left = 0, right = 0;
        for (int n = 0; n < frames; n++)
        {
            if (n == 0 || _position.Moving)
            {
                double angle = (_position.Next() + 1) * (Math.PI / 4);
                (left, right) = (Math.Cos(angle), Math.Sin(angle));
            }

            double x = double.CreateTruncating(input[n]);
            output[2 * n] = T.CreateTruncating(left * x);
            output[(2 * n) + 1] = T.CreateTruncating(right * x);
        }
    }

    /// <inheritdoc/>
    public override void Reset() => _position.Finish();
}

/// <summary>
/// Stereo width by mid and side: $M = (L+R)/2$, $S = (L-R)/2$, output $M \pm wS$. Width 0 is mono, 1 unchanged, above 1 wider.
/// </summary>
public sealed class StereoWidth<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private Ramp _width;
    private Rational _w;

    /// <summary>A width control, <paramref name="width"/> from 0 to 16.</summary>
    public StereoWidth(Rational sampleRate, Rational width)
        : base(sampleRate, 2, 2)
    {
        _w = Checks.In(width, 0, 16, nameof(width));
        _width = new Ramp(_w.ToDouble());
    }

    /// <summary>The width.</summary>
    public Rational Width
    {
        get => _w;
        set
        {
            _width.Set(Checks.In(value, 0, 16, nameof(value)).ToDouble(), RampFrames);
            _w = value;
        }
    }

    /// <summary>The exact matrix: $L' = aL + bR$, $R' = bL + aR$ with $a = (1+w)/2$, $b = (1-w)/2$.</summary>
    public (Rational Direct, Rational Cross) Matrix => ((1 + _w) / 2, (1 - _w) / 2);

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double l = double.CreateTruncating(input[2 * n]);
            double r = double.CreateTruncating(input[(2 * n) + 1]);
            double mid = (l + r) / 2;
            double side = _width.Next() * ((l - r) / 2);
            output[2 * n] = T.CreateTruncating(mid + side);
            output[(2 * n) + 1] = T.CreateTruncating(mid - side);
        }
    }

    /// <inheritdoc/>
    public override void Reset() => _width.Finish();
}
