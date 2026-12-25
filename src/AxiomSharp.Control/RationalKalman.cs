#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>
/// The linear Kalman filter in exact rational arithmetic for $x_{k+1} = Fx_k + w_k$, $z_k = Hx_k + v_k$ with noise
/// covariances $Q$, $R$. Prediction: $x^- = Fx$, $P^- = FPF^{T}+Q$; update: $S = HP^-H^{T}+R$, $K = P^-H^{T}S^{-1}$,
/// $x = x^- + K(z - Hx^-)$, $P = (I-KH)P^-$. No rounding takes place, so state and covariance are exact.
/// </summary>
public sealed class RationalKalmanFilter
{
    private readonly Rational[,] _f, _h, _q, _r;
    private Rational[,] _x, _p;

    /// <summary>Creates a filter from the model matrices, the initial state and its covariance.</summary>
    public RationalKalmanFilter(Rational[,] f, Rational[,] h, Rational[,] q, Rational[,] r, Rational[] x0, Rational[,] p0)
    {
        ArgumentNullException.ThrowIfNull(f); ArgumentNullException.ThrowIfNull(h); ArgumentNullException.ThrowIfNull(q);
        ArgumentNullException.ThrowIfNull(r); ArgumentNullException.ThrowIfNull(x0); ArgumentNullException.ThrowIfNull(p0);
        int n = f.GetLength(0), m = h.GetLength(0);
        if (f.GetLength(1) != n || h.GetLength(1) != n || q.GetLength(0) != n || q.GetLength(1) != n
            || r.GetLength(0) != m || r.GetLength(1) != m || x0.Length != n || p0.GetLength(0) != n || p0.GetLength(1) != n)
        {
            throw new ArgumentException("Dimensions: F, Q, P0 are n x n, H is m x n, R is m x m and x0 has n entries.");
        }

        (_f, _h, _q, _r) = ((Rational[,])f.Clone(), (Rational[,])h.Clone(), (Rational[,])q.Clone(), (Rational[,])r.Clone());
        _x = Column(x0);
        _p = (Rational[,])p0.Clone();
    }

    /// <summary>The current state estimate.</summary>
    public ImmutableArray<Rational> State => [.. Enumerable.Range(0, _x.GetLength(0)).Select(i => _x[i, 0])];

    /// <summary>The covariance of the current estimate (a copy).</summary>
    public Rational[,] Covariance => (Rational[,])_p.Clone();

    /// <summary>Prediction step.</summary>
    public void Predict()
    {
        _x = RMat.Mul(_f, _x);
        _p = RMat.Add(RMat.Mul(RMat.Mul(_f, _p), RMat.Transpose(_f)), _q);
    }

    /// <summary>Update with the measurement <paramref name="z"/>; returns the gain $K$.</summary>
    public Rational[,] Update(params Rational[] z)
    {
        ArgumentNullException.ThrowIfNull(z);
        if (z.Length != _h.GetLength(0))
        {
            throw new ArgumentException("The measurement has the wrong dimension.", nameof(z));
        }

        var pht = RMat.Mul(_p, RMat.Transpose(_h));
        var s = RMat.Add(RMat.Mul(_h, pht), _r);
        var k = RMat.Mul(pht, RMat.Inverse(s) ?? throw new InvalidOperationException("The innovation covariance is singular."));
        _x = RMat.Add(_x, RMat.Mul(k, RMat.Add(Column(z), RMat.Mul(_h, _x), subtract: true)));
        _p = RMat.Mul(RMat.Add(RMat.Identity(_f.GetLength(0)), RMat.Mul(k, _h), subtract: true), _p);
        return k;
    }

    /// <summary>
    /// The steady-state gain and prior covariance to about <paramref name="digits"/> decimal places (dual Riccati equation,
    /// doubling iteration). <paramref name="r"/> must be invertible.
    /// </summary>
    public static (Rational[,] Gain, Rational[,] PriorCovariance) SteadyState(
        Rational[,] f, Rational[,] h, Rational[,] q, Rational[,] r, int digits = RationalMath.DefaultDigits)
    {
        var p = ExactRiccati.Solve(RMat.Transpose(f), RMat.Transpose(h), q, r, digits + 5);
        var pht = RMat.Mul(p, RMat.Transpose(h));
        var inverse = RMat.Inverse(RMat.Add(RMat.Mul(h, pht), r)) ?? throw new InvalidOperationException("The innovation covariance is singular.");
        return (ExactRiccati.Round(RMat.Mul(pht, inverse), digits), ExactRiccati.Round(p, digits));
    }

    private static Rational[,] Column(Rational[] v)
    {
        var c = new Rational[v.Length, 1];
        for (int i = 0; i < v.Length; i++)
        {
            c[i, 0] = v[i];
        }

        return c;
    }
}
