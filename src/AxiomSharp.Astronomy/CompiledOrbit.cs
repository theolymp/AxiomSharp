namespace AxiomSharp.Astronomy;

/// <summary>
/// The position on an orbit after a time in the floating point type <typeparamref name="T"/>, for pictures and
/// animations; made by <see cref="Orbit.Compile{T}"/>. A call allocates nothing. The periapsis lies on the positive
/// $x$ axis, the motion is counterclockwise and time $0$ is the passage through the periapsis, as in
/// <see cref="Orbit.After"/>.
/// </summary>
/// <remarks>
/// <para>Ellipse and hyperbola solve Kepler's equation as $M = (1-e)E + e\,(E-\sin E)$ and
/// $N = (e-1)F + e\,(\sinh F - F)$: both terms are positive and $E - \sin E$, $\sinh F - F$ are summed as series near
/// $0$, so nothing cancels, also for $e$ close to $1$. The functions are convex, so Newton's method started above the
/// root falls monotonically onto it. The parabola needs no iteration: $D = 2\sinh(\operatorname{asinh}(3B/2)/3)$
/// solves $D^3 + 3D = 3B$.</para>
/// <para>Error: with $\varepsilon$ the machine epsilon of <typeparamref name="T"/>, $a$ the absolute semi-major axis
/// and $r$ the distance from the focus, parabola and hyperbola have a position error of a few
/// $\varepsilon\,(r + a)$ resp. $\varepsilon\, r$. On the ellipse the time is first reduced to one revolution, which
/// adds the rounding of the mean anomaly: the error is at most about
/// $8\,\varepsilon\,a\,(1 + |nt|\sqrt{(1+e)/(1-e)})$ with the mean motion $n$. Use <see cref="Orbit.After"/> for
/// guaranteed digits.</para>
/// </remarks>
public sealed class CompiledOrbit<T>
    where T : IFloatingPointIeee754<T>
{
    private const int MaxSteps = 100;

    private readonly OrbitKind _kind;
    private readonly T _q, _e, _gap, _a, _b, _rate;

    internal CompiledOrbit(OrbitKind kind, Rational mu, Rational q, Rational e)
    {
        _kind = kind;
        _q = T.CreateChecked(q);
        _e = T.CreateChecked(e);
        // 1 - e and e - 1 are formed exactly before rounding
        _gap = T.CreateChecked(Rational.Abs(Rational.One - e));
        var m = T.CreateChecked(mu);
        if (kind == OrbitKind.Parabola)
        {
            _a = T.Zero;
            _b = T.Zero;
            _rate = T.Sqrt(m / (_q * _q * _q * T.CreateChecked(2)));
        }
        else
        {
            _a = _q / _gap;
            _b = _a * T.Sqrt(_gap * T.CreateChecked(Rational.One + e));
            _rate = T.Sqrt(m / _a) / _a;
        }
    }

    /// <summary>The position after the time <paramref name="timeSincePeriapsis"/>, negative before the periapsis.</summary>
    public (T X, T Y) Position(T timeSincePeriapsis)
    {
        var m = _rate * timeSincePeriapsis;
        var two = T.CreateChecked(2);
        switch (_kind)
        {
            case OrbitKind.Parabola:
                var d = two * T.Sinh(T.Asinh(m * T.CreateChecked(1.5)) / T.CreateChecked(3));
                return (_q * (T.One - d * d), two * _q * d);

            case OrbitKind.Hyperbola:
                var f = T.CopySign(Hyperbolic(T.Abs(m)), m);
                var sinh = T.Sinh(f / two);
                return (_q - two * _a * sinh * sinh, _b * T.Sinh(f));

            default:
                // the remainder is in [-pi, pi]
                var reduced = T.Ieee754Remainder(m, T.Tau);
                var x = T.CopySign(Elliptic(T.Abs(reduced)), reduced);
                var sin = T.Sin(x / two);
                return (_q - two * _a * sin * sin, _b * T.Sin(x));
        }
    }

    // E - e sin E = M for M in [0, pi]: three upper bounds of the root, then Newton's method from above
    private T Elliptic(T m)
    {
        var x = T.Min(T.Pi, m + _e);
        x = T.Min(x, m / _gap);
        if (_e > T.Zero)
        {
            x = T.Min(x, T.Cbrt(T.Pi * T.Pi * m / _e)); // E - sin E >= E^3 / pi^2 on [0, pi]
        }

        for (var i = 0; i < MaxSteps; i++)
        {
            var half = T.Sin(x / T.CreateChecked(2));
            var value = _gap * x + _e * Excess(x, -T.One) - m;
            var next = x - value / (_gap + _e * T.CreateChecked(2) * half * half);
            if (!(next < x))
            {
                break;
            }

            x = next;
        }

        return x;
    }

    // e sinh F - F = N for N >= 0, from above as well
    private T Hyperbolic(T n)
    {
        var x = T.Min(T.Asinh(n / _gap), T.Cbrt(T.CreateChecked(6) * n / _e));
        for (var i = 0; i < MaxSteps; i++)
        {
            var half = T.Sinh(x / T.CreateChecked(2));
            var value = _gap * x + _e * Excess(x, T.One) - n;
            var next = x - value / (_gap + _e * T.CreateChecked(2) * half * half);
            if (!(next < x))
            {
                break;
            }

            x = next;
        }

        return x;
    }

    // x - sin x (sign -1) or sinh x - x (sign 1), by the series below 1
    private static T Excess(T x, T sign)
    {
        if (x >= T.One)
        {
            return sign < T.Zero ? x - T.Sin(x) : T.Sinh(x) - x;
        }

        var square = x * x;
        var term = x * square / T.CreateChecked(6);
        var sum = term;
        for (var k = 4; k < 60; k += 2)
        {
            term *= sign * square / T.CreateChecked(k * (k + 1));
            var next = sum + term;
            if (next == sum)
            {
                break;
            }

            sum = next;
        }

        return sum;
    }
}
