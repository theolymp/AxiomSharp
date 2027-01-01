using System.Globalization;

namespace AxiomSharp.Dynamics;

/// <summary>
/// An estimate of the largest Lyapunov exponent from a finite numerical run. It is no bound and no proof: both error
/// indications are statistics of the run and do not see the bias of a finite time, which falls off like one over the time.
/// </summary>
/// <param name="Value">The mean rate of growth of a small deviation.</param>
/// <param name="StandardError">The standard error of the means of 20 blocks of the run.</param>
/// <param name="Drift">The distance between the means of the first and the second half of the run.</param>
public sealed record LyapunovEstimate<T>(T Value, T StandardError, T Drift)
    where T : struct, IFloatingPointIeee754<T>
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"about {double.CreateSaturating(Value):G4} (standard error {double.CreateSaturating(StandardError):G2}, drift {double.CreateSaturating(Drift):G2}; numerical estimate)");
}

/// <summary>Numerical estimates of the largest Lyapunov exponent of flows and maps.</summary>
public static class LyapunovExponents
{
    private const int Blocks = 20;
    private const int PerBlock = 100;

    /// <summary>
    /// The largest Lyapunov exponent of a flow, per unit of time: the deviation $v' = J(x) v$ is integrated with the state and
    /// scaled back to length one 2000 times. <c>flow.LargestLyapunovExponent(1000, 50, (x, 1), (y, 1), (z, 1))</c>.
    /// </summary>
    /// <param name="flow">The flow.</param>
    /// <param name="duration">The time over which the growth is averaged.</param>
    /// <param name="transient">The time that runs before, to reach the attractor.</param>
    /// <param name="start">One value per state.</param>
    public static LyapunovEstimate<T> LargestLyapunovExponent<T>(this CompiledFlow<T> flow, T duration, T transient,
        params ReadOnlySpan<(VariableExpression State, T Value)> start)
        where T : struct, IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(flow);
        if (!(duration > T.Zero && T.IsFinite(duration)) || !(transient >= T.Zero && T.IsFinite(transient)))
        {
            throw new ArgumentException("The duration has to be positive and the transient not negative.", nameof(duration));
        }

        var initial = flow.Initial(start);
        int n = initial.Length;
        var state = new T[2 * n];
        initial.CopyTo(state, 0);
        Tangent(state.AsSpan(n));
        var rate = flow.Variational();
        var (relative, absolute, longest, most) = AdaptiveIntegrator.Limits(flow.Options);
        var interval = duration / T.CreateChecked(Blocks * PerBlock);
        T time = T.Zero;
        for (T left = transient; left > T.Zero; left -= interval)
        {
            var piece = T.Min(left, interval);
            state = AdaptiveIntegrator.Run(rate, time, state, time + piece, relative, absolute, longest, most, null);
            time += piece;
            Normalize(state.AsSpan(n));
        }

        var blocks = new T[Blocks];
        var elapsed = interval * T.CreateChecked(PerBlock);
        for (int b = 0; b < Blocks; b++)
        {
            var growth = T.Zero;
            for (int k = 0; k < PerBlock; k++)
            {
                // the system is autonomous: every interval starts at time zero and loses no digits of the time
                state = AdaptiveIntegrator.Run(rate, T.Zero, state, interval, relative, absolute, longest, most, null);
                growth += T.Log(Normalize(state.AsSpan(n)));
            }

            blocks[b] = growth / elapsed;
        }

        return Estimate(blocks);
    }

    /// <summary>
    /// The largest Lyapunov exponent of a map, per step: the mean growth of a deviation under the Jacobians along the orbit.
    /// <c>map.Compile&lt;double&gt;((r, 4)).LargestLyapunovExponent(100000, 1000, (x, 0.3))</c>. An orbit through a point
    /// where the derivative vanishes gives minus infinity.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="steps">The number of steps over which the growth is averaged, at least 20.</param>
    /// <param name="transient">The number of steps before, to reach the attractor.</param>
    /// <param name="start">One value per state.</param>
    public static LyapunovEstimate<T> LargestLyapunovExponent<T>(this CompiledMap<T> map, int steps, int transient,
        params ReadOnlySpan<(VariableExpression State, T Value)> start)
        where T : struct, IFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, Blocks);
        ArgumentOutOfRangeException.ThrowIfNegative(transient);
        var arguments = map.Arguments(start);
        var source = map.Map;
        int n = source.Dimension;
        Expression[] symbols = [.. source.States, .. source.Parameters];
        var jacobian = new Core.Compilation.CompiledFunction<T>[n, n];
        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++)
            {
                using (Steps.Suppress())
                {
                    jacobian[r, c] = source[source.States[r]].Differentiate(source.States[c]).Compile<T>(symbols);
                }
            }
        }

        var next = new T[n];
        var v = new T[n];
        var image = new T[n];
        Tangent(v);
        var sums = new T[Blocks];
        var counts = new int[Blocks];
        for (long k = -transient; k < steps; k++)
        {
            for (int r = 0; r < n; r++)
            {
                var sum = T.Zero;
                for (int c = 0; c < n; c++)
                {
                    sum += jacobian[r, c].Invoke(arguments) * v[c];
                }

                image[r] = sum;
            }

            var length = Normalize(image.AsSpan());
            if (length == T.Zero)
            {
                Tangent(v);
            }
            else
            {
                image.CopyTo(v, 0);
            }

            if (k >= 0)
            {
                int block = (int)(k * Blocks / steps);
                sums[block] += T.Log(length);
                counts[block]++;
            }

            map.Step(arguments, next);
            foreach (var value in next)
            {
                if (!T.IsFinite(value))
                {
                    throw new InvalidOperationException($"The orbit leaves the finite numbers at step {k + transient + 1}.");
                }
            }

            next.CopyTo(arguments, 0);
        }

        return Estimate([.. sums.Select((s, b) => s / T.CreateChecked(counts[b]))]);
    }

    // no component equal to another one: it does not lie in a symmetric subspace
    private static void Tangent<T>(Span<T> v)
        where T : struct, IFloatingPointIeee754<T>
    {
        for (int i = 0; i < v.Length; i++)
        {
            v[i] = T.One / T.CreateChecked(1.0 + 0.3 * i);
        }

        Normalize(v);
    }

    private static T Normalize<T>(Span<T> v)
        where T : struct, IFloatingPointIeee754<T>
    {
        var square = T.Zero;
        foreach (var w in v)
        {
            square += w * w;
        }

        var length = T.Sqrt(square);
        if (!T.IsFinite(length))
        {
            throw new InvalidOperationException("The deviation leaves the finite numbers.");
        }

        if (length > T.Zero)
        {
            for (int i = 0; i < v.Length; i++)
            {
                v[i] /= length;
            }
        }

        return length;
    }

    private static LyapunovEstimate<T> Estimate<T>(T[] blocks)
        where T : struct, IFloatingPointIeee754<T>
    {
        static T Mean(ReadOnlySpan<T> values)
        {
            var sum = T.Zero;
            foreach (var v in values)
            {
                sum += v;
            }

            return sum / T.CreateChecked(values.Length);
        }

        var mean = Mean(blocks);
        if (T.IsNegativeInfinity(mean))
        {
            return new(mean, T.Zero, T.Zero);
        }

        var spread = T.Zero;
        foreach (var b in blocks)
        {
            spread += (b - mean) * (b - mean);
        }

        var error = T.Sqrt(spread / T.CreateChecked(blocks.Length * (blocks.Length - 1)));
        var half = blocks.Length / 2;
        return new(mean, error, T.Abs(Mean(blocks.AsSpan(0, half)) - Mean(blocks.AsSpan(half))));
    }
}
