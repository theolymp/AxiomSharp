#nullable enable

using System.Numerics;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Certified evaluation of complex functions

    /// <summary>Largest number of digits of the functions of complex arguments.</summary>
    private const int MaxComplexDigits = 1000;

    /// <summary>Largest working precision (digits) before a computation is given up.</summary>
    private const int MaxWorkingDigits = 5000;

    /// <summary>
    /// Evaluates <paramref name="kernel"/> (argument: working digits) twice with different precision and accepts the result only if
    /// both agree to below $10^{-d-1}$; otherwise the working precision grows by the number of digits that were lost. Cancellation
    /// or a result of large size therefore costs more work instead of accuracy.
    /// </summary>
    /// <exception cref="NotSupportedException">The accuracy cannot be reached with <see cref="MaxWorkingDigits"/> digits.</exception>
    private static CQ Certify(int digits, Func<int, PC> kernel)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxComplexDigits);
        int w = digits + 10;

        // intermediate values beyond the range of the elementary functions are a limit of this evaluation, not a wrong argument
        PC Run(int work)
        {
            try
            {
                return kernel(work);
            }
            catch (Exception e) when (e is OverflowException or ArgumentOutOfRangeException { ParamName: "digits" })
            {
                throw new NotSupportedException("The intermediate values are too large or too small for these arguments.", e);
            }
        }

        var first = Run(w);
        while (w + 12 <= MaxWorkingDigits)
        {
            var second = Run(w + 12);
            double difference = (second - first).Log10Magnitude;
            if (difference < -(digits + 1.0))
            {
                var rounded = second.Round(digits + 3);
                return new CQ(rounded.Re, rounded.Im);
            }

            int lost = (int)Math.Ceiling(difference + digits + 1);
            if (lost <= 0)
            {
                lost = 1;
            }

            int next = w + 12 + lost;
            if (next + 12 > MaxWorkingDigits)
            {
                break;
            }

            first = next == w + 12 ? second : Run(next);
            w = next;
        }

        throw new NotSupportedException($"The function cannot be computed to {digits} decimals for these arguments (more than {MaxWorkingDigits} working digits needed).");
    }

    private static PC Parts(CQ z) => new(z.Re, z.Im);

    private static void CheckSize(PC value, int limit, string name)
    {
        if (value.NormSquared > new Rational((long)limit * limit))
        {
            throw new NotSupportedException($"|{name}| must not exceed {limit}.");
        }
    }

    private static bool IsNonPositiveInteger(PC z) => z.IsInteger && !z.Re.IsPositive;

    #endregion
}
