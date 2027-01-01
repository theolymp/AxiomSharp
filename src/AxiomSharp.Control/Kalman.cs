using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

/// <summary>
/// A discrete Kalman filter for $x_{k+1} = F x_k + w_k$, $z_k = H x_k + v_k$ with $w \sim N(0, Q)$, $v \sim N(0, R)$ on <c>double</c> matrices.
/// </summary>
/// <remarks>
/// <see cref="Predict"/> computes $\hat x^- = F\hat x$, $P^- = F P F^T + Q$; <see cref="Update"/> computes the gain $K = P^- H^T (H P^- H^T + R)^{-1}$,
/// $\hat x = \hat x^- + K(z - H\hat x^-)$ and $P = (I - KH)P^-$. The state, covariance and the work buffers are allocated once;
/// only the small inverse of the innovation covariance allocates. The matrices are limited to 16 states.
/// </remarks>
public sealed partial class KalmanFilter
{
    private readonly double[,] _f, _h, _q, _r;
    private readonly int _n, _m;
    private readonly double[,] _ft, _ht;

    /// <summary>The state estimate (length $n$).</summary>
    public ReadOnlySpan<double> State => _state;

    private readonly double[] _state;

    /// <summary>The estimate covariance $P$ ($n \times n$).</summary>
    public double[,] Covariance { get; private set; }

    /// <summary>Creates the filter with the initial estimate <paramref name="x0"/> and covariance <paramref name="p0"/>.</summary>
    /// <exception cref="ArgumentException">The shapes do not fit or exceed 16 states.</exception>
    public KalmanFilter(double[,] f, double[,] h, double[,] q, double[,] r, double[] x0, double[,] p0)
    {
        ArgumentNullException.ThrowIfNull(f); ArgumentNullException.ThrowIfNull(h); ArgumentNullException.ThrowIfNull(q);
        ArgumentNullException.ThrowIfNull(r); ArgumentNullException.ThrowIfNull(x0); ArgumentNullException.ThrowIfNull(p0);
        _n = f.GetLength(0); _m = h.GetLength(0);
        if (_n < 1 || _n > DMat.Limit || f.GetLength(1) != _n)
        {
            throw new ArgumentException("F must be square with 1 to 16 rows.", nameof(f));
        }

        if (h.GetLength(1) != _n || _m < 1)
        {
            throw new ArgumentException("H must be (outputs x states).", nameof(h));
        }

        if (q.GetLength(0) != _n || q.GetLength(1) != _n)
        {
            throw new ArgumentException("Q must be n x n.", nameof(q));
        }

        if (r.GetLength(0) != _m || r.GetLength(1) != _m)
        {
            throw new ArgumentException("R must be m x m.", nameof(r));
        }

        if (x0.Length != _n)
        {
            throw new ArgumentException("x0 needs n entries.", nameof(x0));
        }

        if (p0.GetLength(0) != _n || p0.GetLength(1) != _n)
        {
            throw new ArgumentException("P0 must be n x n.", nameof(p0));
        }

        (_f, _h, _q, _r) = ((double[,])f.Clone(), (double[,])h.Clone(), (double[,])q.Clone(), (double[,])r.Clone());
        _ft = DMat.T(_f); _ht = DMat.T(_h);
        _state = (double[])x0.Clone();
        Covariance = (double[,])p0.Clone();
    }

    /// <summary>The time update $\hat x \leftarrow F\hat x$, $P \leftarrow F P F^T + Q$.</summary>
    public void Predict()
    {
        var x = new double[_n];
        for (int i = 0; i < _n; i++)
        {
            double s = 0;
            for (int j = 0; j < _n; j++)
            {
                s += _f[i, j] * State[j];
            }

            x[i] = s;
        }
        x.CopyTo(_state, 0);
        Covariance = DMat.Add(DMat.Mul(DMat.Mul(_f, Covariance), _ft), _q);
    }

    /// <summary>The measurement update with the measurement <paramref name="z"/> (length $m$); returns the Kalman gain used ($n \times m$).</summary>
    public double[,] Update(double[] z)
    {
        ArgumentNullException.ThrowIfNull(z);
        if (z.Length != _m)
        {
            throw new ArgumentException("z needs one entry per output.", nameof(z));
        }

        var pht = DMat.Mul(Covariance, _ht);
        var s = DMat.Add(DMat.Mul(_h, pht), _r);
        var gain = DMat.Mul(pht, DMat.Inv(s));
        var innovation = new double[_m];
        for (int i = 0; i < _m; i++)
        {
            double v = z[i];
            for (int j = 0; j < _n; j++)
            {
                v -= _h[i, j] * State[j];
            }

            innovation[i] = v;
        }
        for (int i = 0; i < _n; i++)
        {
            for (int j = 0; j < _m; j++)
            {
                _state[i] += gain[i, j] * innovation[j];
            }
        }

        var ikh = DMat.Add(DMat.Identity(_n), DMat.Mul(gain, _h), -1);
        Covariance = DMat.Mul(ikh, Covariance);
        return gain;
    }

    /// <summary>
    /// The steady-state Kalman gain by the dual Riccati equation: the prior covariance $P^-$ solves the discrete Riccati equation
    /// for $(F^T, H^T, Q, R)$ and $K = P^- H^T (H P^- H^T + R)^{-1}$. Returns the gain ($n \times m$) and the prior covariance.
    /// </summary>
    /// <exception cref="InvalidOperationException">The Riccati iteration does not converge (undetectable pair).</exception>
    public static (double[,] Gain, double[,] PriorCovariance) SteadyState(double[,] f, double[,] h, double[,] q, double[,] r)
    {
        ArgumentNullException.ThrowIfNull(f); ArgumentNullException.ThrowIfNull(h); ArgumentNullException.ThrowIfNull(q); ArgumentNullException.ThrowIfNull(r);
        int n = f.GetLength(0), m = h.GetLength(0);
        if (n < 1 || n > DMat.Limit || f.GetLength(1) != n || h.GetLength(1) != n || m < 1 || m > DMat.Limit
            || q.GetLength(0) != n || q.GetLength(1) != n || r.GetLength(0) != m || r.GetLength(1) != m)
        {
            throw new ArgumentException("The shapes of F, H, Q, R do not fit (1 to 16 states).");
        }

        var p = Lqr.SolveDare(DMat.T(f), DMat.T(h), q, r, 1e-12, 200);
        var pht = DMat.Mul(p, DMat.T(h));
        var gain = DMat.Mul(pht, DMat.Inv(DMat.Add(DMat.Mul(h, pht), r)));
        return (gain, p);
    }

    /// <summary>
    /// The exact scalar steady state for $x_{k+1} = f x_k + w$, $z = h x + v$ ($\mathrm{Var}\,w = q$, $\mathrm{Var}\,v = r$): the prior variance $p$ solves
    /// $p = f^2 p r/(r + h^2 p) + q$, i.e. $h^2 p^2 + (r(1 - f^2) - q h^2)\,p - q r = 0$, so
    /// $p = \dfrac{(q h^2 - r(1 - f^2)) + \sqrt{(r(1-f^2) - q h^2)^2 + 4 h^2 q r}}{2 h^2}$ and the gain is $K = p h/(h^2 p + r)$.
    /// For $f = h = q = r = 1$: $p = (1+\sqrt5)/2$ and $K = p/(p+1) = (\sqrt5 - 1)/2$.
    /// </summary>
    /// <exception cref="ArgumentException">$h = 0$, $q &lt; 0$ or $r \le 0$.</exception>
    public static (Expression PriorVariance, Expression Gain) ScalarSteadyState(Rational f, Rational h, Rational q, Rational r)
    {
        if (h.IsZero)
        {
            throw new ArgumentException("h must not be zero.", nameof(h));
        }

        if (q.IsNegative || !(r > Rational.Zero))
        {
            throw new ArgumentException("q must not be negative and r must be positive.", nameof(q));
        }

        var b = r * (Rational.One - f * f) - q * h * h;
        var root = Expression.Sqrt(Expression.Constant(b * b + 4 * h * h * q * r));
        var p = ((Expression.Constant(-b) + root) / Expression.Constant(2 * h * h)).Tidy();
        var k = (Expression.Constant(h) * p / (Expression.Constant(h * h) * p + Expression.Constant(r))).Tidy();
        return (p, k);
    }
}
