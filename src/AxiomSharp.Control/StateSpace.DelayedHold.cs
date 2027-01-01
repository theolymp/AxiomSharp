using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>
/// The exact discrete model of a continuous one with the input delayed by $T = dT_s + f$, $0 \le f &lt; T_s$, behind a zero-order hold
/// (see <see cref="StateSpace.ZeroOrderHoldSymbolic(Rational, Rational)"/>):
/// $x_{k+1} = e^{AT_s}x_k + \Gamma_1u_{k-d-1} + \Gamma_0u_{k-d}$, $y_k = Cx_k + Du(kT_s - T)$, and the same as a model
/// $\tilde x_{k+1} = \mathcal{A}\tilde x_k + \mathcal{B}u_k$, $y_k = \mathcal{C}\tilde x_k + \mathcal{D}u_k$ with
/// $\tilde x_k = (x_k, u_{k-L}, \dots, u_{k-1})$, where $L = d + 1$ for $f &gt; 0$ and $L = d$ otherwise.
/// </summary>
/// <param name="A">$\mathcal{A}$ of the augmented model.</param>
/// <param name="B">$\mathcal{B}$.</param>
/// <param name="C">$\mathcal{C}$.</param>
/// <param name="D">$\mathcal{D}$, zero when the input is delayed at all.</param>
/// <param name="Gamma0">$\Gamma_0 = \int_0^{T_s - f}e^{A\tau}d\tau\,B$, the weight of $u_{k-d}$.</param>
/// <param name="Gamma1">$\Gamma_1 = \int_{T_s - f}^{T_s}e^{A\tau}d\tau\,B$, the weight of $u_{k-d-1}$; zero for $f = 0$.</param>
/// <param name="WholePeriods">$d$.</param>
/// <param name="Fraction">$f$.</param>
/// <param name="SampleTime">$T_s$.</param>
public sealed record DelayedZeroOrderHold(
    Matrix A, Matrix B, Matrix C, Matrix D, Matrix Gamma0, Matrix Gamma1, int WholePeriods, Rational Fraction, Rational SampleTime);

public sealed partial class StateSpace
{
    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DelayedZeroOrderHold ZeroOrderHoldSymbolic(DurationValue sampleTime, DurationValue delay) =>
        ZeroOrderHoldSymbolic(sampleTime.Seconds, delay.Seconds);

    /// <summary>
    /// The exact zero-order hold with all inputs delayed by <paramref name="delay"/> in continuous time, a multiple of the sample time or not,
    /// with the same symbolic entries as <see cref="ZeroOrderHoldSymbolic(Rational)"/>. The output is sampled at $kT_s$.
    /// </summary>
    /// <exception cref="ArgumentException">The sample time is not positive, the delay is negative or longer than 64 sample times, or the model has more than 16 states.</exception>
    /// <exception cref="NotSupportedException">The model has no states.</exception>
    public DelayedZeroOrderHold ZeroOrderHoldSymbolic(Rational sampleTime, Rational delay)
    {
        if (delay < Rational.Zero)
        {
            throw new ArgumentException("The delay must not be negative.", nameof(delay));
        }

        var full = ZeroOrderHoldSymbolic(sampleTime);   // checks the sample time and the size
        var periods = Rational.Floor(delay / sampleTime);
        if (periods > 64)
        {
            throw new ArgumentException("The delay is longer than 64 sampling periods.", nameof(delay));
        }

        int whole = (int)periods.Numerator;
        var fraction = delay - (periods * sampleTime);
        int n = States, m = Inputs, p = Outputs;
        var gamma0 = fraction.IsZero ? full.Bd : ZeroOrderHoldSymbolic(sampleTime - fraction).Bd;
        var gamma1 = Fill(n, m, (i, j) => fraction.IsZero ? Expression.Constant(Rational.Zero) : (full.Bd[i, j] - gamma0[i, j]).Simplify());

        // the state (x, u_{k-L}, ..., u_{k-1}); "input(lag)" is the column of u_{k-lag}, past the state for the current input
        int held = whole + (fraction.IsZero ? 0 : 1);
        int size = n + (held * m);
        int Column(int lag) => n + ((held - lag) * m);
        var a = Zeros(size, size);
        var b = Zeros(size, m);
        var c = Zeros(p, size);
        var d = Zeros(p, m);
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = full.Ad[i, j];
            }

            for (int j = 0; j < m; j++)
            {
                Enter(a, b, i, whole, j, gamma0[i, j]);
                if (!fraction.IsZero)
                {
                    Enter(a, b, i, whole + 1, j, gamma1[i, j]);
                }
            }
        }

        // the delay line: every block moves up by one, the current input enters at the end
        for (int i = 0; i < held * m; i++)
        {
            if (i < (held - 1) * m)
            {
                a[n + i, n + i + m] = Expression.Constant(Rational.One);
            }
            else
            {
                b[n + i, i - ((held - 1) * m)] = Expression.Constant(Rational.One);
            }
        }

        for (int i = 0; i < p; i++)
        {
            for (int j = 0; j < n; j++)
            {
                c[i, j] = C[i, j];
            }

            for (int j = 0; j < m; j++)
            {
                Enter(c, d, i, held, j, D[i, j]);
            }
        }

        Steps.Add($"Input delay {delay} = {whole} T + {fraction}: {held} held input samples join the state");
        return new(new Matrix(a), new Matrix(b), new Matrix(c), new Matrix(d), gamma0, gamma1, whole, fraction, sampleTime);

        // the weight of u_{k-lag}: a column of the state matrix, or of the input matrix for the current sample
        void Enter(Expression[,] state, Expression[,] input, int row, int lag, int j, Expression value)
        {
            if (lag == 0)
            {
                input[row, j] = value;
            }
            else
            {
                state[row, Column(lag) + j] = value;
            }
        }

        static Expression[,] Zeros(int rows, int columns)
        {
            var result = new Expression[rows, columns];
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < columns; j++)
                {
                    result[i, j] = Expression.Constant(Rational.Zero);
                }
            }

            return result;
        }

        static Matrix Fill(int rows, int columns, Func<int, int, Expression> entry)
        {
            var result = new Expression[rows, columns];
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < columns; j++)
                {
                    result[i, j] = entry(i, j);
                }
            }

            return new Matrix(result);
        }
    }
}
