using System.Runtime.InteropServices;
using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>An exact steady-state Kalman filter for one output (entries may contain square roots).</summary>
/// <param name="Covariance">The error covariance $P$ (continuous), or the prior (predicted) covariance (discrete).</param>
/// <param name="Gain">The gain, one entry per state: $L = PC^T/r$ (continuous), or $M = PC^T/(CPC^T + r)$ of the measurement update (discrete).</param>
/// <param name="ErrorPolynomial">
/// The monic characteristic polynomial of the error dynamics, $A - LC$ or $A - AMC$, coefficients in descending powers; all its roots are
/// stable.
/// </param>
public sealed partial record ExactKalmanResult(Matrix Covariance, ImmutableArray<Expression> Gain, ImmutableArray<Expression> ErrorPolynomial);

/// <summary>A steady-state Kalman filter with rational covariance and gain.</summary>
/// <param name="Covariance">The error covariance $P$.</param>
/// <param name="Gain">The gain $L = PC^TR^{-1}$ ($n \times p$).</param>
public sealed record RationalKalmanResult(Matrix Covariance, Matrix Gain);

public sealed partial class KalmanFilter
{
    /// <summary>
    /// The exact continuous-time steady-state filter for $\dot x = Ax + w$, $y = Cx + v$ with one output and up to 8 states, noise
    /// intensities $Q$ and $r$: the dual of <see cref="Lqr.Continuous(StateSpace, Matrix, Rational)"/> for $(A^T, C^T)$. The covariance solves
    /// $AP + PA^T - PC^Tr^{-1}CP + Q = 0$, the gain is $L = PC^T/r$ and $A - LC$ is stable. For the double integrator with position
    /// measurement, $Q = \operatorname{diag}(0, 1)$, $r = 1$: $L = (\sqrt2, 1)$. The input matrix of <paramref name="system"/> plays no part.
    /// </summary>
    /// <exception cref="ArgumentException">A weight has the wrong size or sign, or there are more than 8 states.</exception>
    /// <exception cref="NotSupportedException">More than one output, or more than square roots are needed.</exception>
    /// <exception cref="InvalidOperationException">Not observable, or no stabilising solution.</exception>
    public static ExactKalmanResult Continuous(StateSpace system, Matrix q, Rational r)
    {
        var dual = OneOutputDual(system);
        var result = Lqr.Continuous(dual, q, r);
        Steps.Add("Duality: the filter of (A, C) is the regulator of (A^T, C^T); L = K^T");
        return new ExactKalmanResult(result.RiccatiMatrix!, result.K, result.ClosedLoopPolynomial);
    }

    /// <summary>
    /// The continuous-time steady-state filter with rational $P$ and $L$ for any number of outputs, or <c>null</c> when the error
    /// polynomial has irrational coefficients; the dual of <see cref="Lqr.ContinuousRational"/>. $P$ satisfies
    /// $AP + PA^T - PC^TR^{-1}CP + Q = 0$ exactly and $A - LC$ passes the Routh test.
    /// </summary>
    /// <exception cref="ArgumentException">A weight has the wrong size or sign, or there are more than 8 states.</exception>
    /// <exception cref="InvalidOperationException">No stabilising solution exists.</exception>
    public static RationalKalmanResult? ContinuousRational(StateSpace system, Matrix q, Matrix r)
    {
        ArgumentNullException.ThrowIfNull(system);
        var result = Lqr.ContinuousRational(Dual(system), q, r);
        return result is null ? null : new RationalKalmanResult(result.P, result.K.T);
    }

    /// <summary>
    /// The exact discrete-time steady-state filter for $x_{k+1} = Ax_k + w_k$, $y_k = Cx_k + v_k$ with one output, noise covariances
    /// $Q$ and $r$: the dual of <see cref="Lqr.Discrete(StateSpace, Matrix, Rational)"/> for $(A^T, C^T)$. The prior covariance solves
    /// $P = APA^T - APC^T(CPC^T + r)^{-1}CPA^T + Q$; the gain of the update is $M = PC^T/(CPC^T + r)$ and the predictor error
    /// $A - AMC$ has all eigenvalues inside the unit circle. For $A = C = Q = r = 1$: $P = (1+\sqrt5)/2$, $M = (\sqrt5-1)/2$.
    /// </summary>
    /// <exception cref="ArgumentException">A weight has the wrong size or sign, or there are too many states.</exception>
    /// <exception cref="NotSupportedException">More than one output, or the closed form is not available (see the regulator).</exception>
    /// <exception cref="InvalidOperationException">Not observable, or no stabilising solution.</exception>
    public static ExactKalmanResult Discrete(StateSpace system, Matrix q, Rational r)
    {
        var dual = OneOutputDual(system);
        var (p, _, phi, rho) = Lqr.SolveDiscreteClosedForm(dual, q, r);
        int n = dual.States;
        var h = RMat.From(system.C);
        var gain = new Expression[n];
        for (int i = 0; i < n; i++)
        {
            Expression sum = Expression.Constant(Rational.Zero);
            for (int j = 0; j < n; j++)
            {
                if (!h[0, j].IsZero)
                {
                    sum += p[i, j] * Expression.Constant(h[0, j]);
                }
            }

            gain[i] = (sum / rho).Tidy();
        }

        Steps.Add("Duality: the filter of (A, C) is the regulator of (A^T, C^T); M = P C^T / (C P C^T + r)");
        return new ExactKalmanResult(new Matrix(p), ImmutableCollectionsMarshal.AsImmutableArray(gain), ImmutableCollectionsMarshal.AsImmutableArray(phi));
    }

    private static StateSpace OneOutputDual(StateSpace system)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (system.Outputs != 1)
        {
            throw new NotSupportedException("The closed form is for one output; see ContinuousRational.");
        }

        return system.IsObservable ? Dual(system) : throw new InvalidOperationException("The system is not observable.");
    }

    private static StateSpace Dual(StateSpace system) =>
        new(system.A.T, system.C.T, system.B.T, system.D.T);
}
